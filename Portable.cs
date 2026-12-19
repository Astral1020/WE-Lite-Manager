using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;

internal static class Portable
{
    internal const string Pending = "restore-settings.json";
    internal const string Previous = "previous-settings.json";
    const string Journal = "restore-in-progress.json";
    const string AppearanceFile = "appearance.txt";
    const string RankingFile = "ranking.json";

    internal sealed class Settings
    {
        public int Version;
        public string Language, Theme;
        public int Width;
        public int[] Weights;
        public bool Sort;

        internal void Validate()
        {
            if (Version != 1 || (!System.Text.RegularExpressions.Regex.IsMatch(Language ?? "", @"\A[a-z]{2,3}(-[A-Za-z0-9]{2,8})?\z")) || !Appearance.Themes.Contains(Theme) ||
                Width < 150 || Width > 360 || Weights == null || Weights.Length != 5 ||
                Weights.Any(x => x < 0 || x > 100) || Weights.Sum() == 0)
                throw new InvalidDataException(Strings.English ? "Invalid or incompatible settings." : "设置文件无效或版本不兼容。");
        }

        internal string Json()
        {
            Validate();
            return new JavaScriptSerializer().Serialize(this);
        }
    }

    internal static string Resolve()
    {
        return Resolve(AppDomain.CurrentDomain.BaseDirectory,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WE Lite Manager"));
    }

    internal static string Resolve(string folder, string normal)
    {
        return File.Exists(Path.Combine(folder, "portable.flag")) ? Path.Combine(folder, "Data") : normal;
    }

    internal static bool Active
    {
        get { return String.Equals(Workshop.Data, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data"), StringComparison.OrdinalIgnoreCase); }
    }

    static void Guard(string path)
    {
        LocalStore.CheckPath(Path.GetDirectoryName(Path.GetFullPath(path)));
        if (Directory.Exists(path) || (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0))
            throw new IOException(Strings.T("已跳过链接目录或文件。"));
    }

    static string SmallFile(string path)
    {
        Guard(path);
        if (new FileInfo(path).Length > 16384) throw new InvalidDataException();
        return File.ReadAllText(path);
    }

    internal static Settings Read(string path)
    {
        var data = new JavaScriptSerializer().Deserialize<Settings>(SmallFile(path));
        if (data == null) throw new InvalidDataException();
        data.Validate();
        return data;
    }

    static Settings Before(string root)
    {
        string appearance = Path.Combine(root, AppearanceFile), ranking = Path.Combine(root, RankingFile);
        Guard(appearance);
        Guard(ranking);
        var data = File.Exists(ranking) ? new JavaScriptSerializer().Deserialize<Settings>(SmallFile(ranking))
            : new Settings { Width = 194, Weights = new[] { 25, 25, 15, 15, 20 } };
        if (data == null) throw new InvalidDataException();
        data.Version = 1;

        var lines = File.Exists(appearance) ? SmallFile(appearance).TrimEnd('\r','\n').Replace("\r","").Split('\n') : new[] { "zh", "dark" };
        if (lines.Length != 2) throw new InvalidDataException();
        data.Language = lines[0];
        data.Theme = lines[1];
        data.Validate();
        return data;
    }

    static void Write(string path, string value)
    {
        Guard(path);
        StorageFiles.WriteSetting(path, value);
    }

    static void Apply(string root, Settings data)
    {
        data.Validate();
        Write(Path.Combine(root, AppearanceFile), data.Language + "\r\n" + data.Theme + "\r\n");
        Write(Path.Combine(root, RankingFile), new JavaScriptSerializer().Serialize(
            new { data.Width, data.Weights, data.Sort }));
    }

    internal static void Stage(string root, Settings data)
    {
        Write(Path.Combine(root, Pending), data.Json());
    }

    internal static bool Recover(string root)
    {
        string journal = Path.Combine(root, Journal), pending = Path.Combine(root, Pending);
        bool rollback = File.Exists(journal);
        if (!rollback && !File.Exists(pending)) return false;
        LocalStore.CheckPath(root);
        using (var claim = new FileStream(Path.Combine(root, "restore.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            if (File.Exists(journal))
            {
                Apply(root, Read(journal));
                if (File.Exists(pending)) File.Move(pending, pending + ".failed-" + Guid.NewGuid().ToString("N"));
                File.Delete(journal);
                return true;
            }
            if (!File.Exists(pending)) return false;
            var next = Read(pending);

            var previous = Before(root);
            Write(Path.Combine(root, Previous), previous.Json());
            Write(journal, previous.Json());
            try
            {
                Apply(root, next);
                File.Delete(pending);
                File.Delete(journal);
            }
            catch
            {
                Apply(root, previous);
                throw;
            }
            return false;
        }
    }

    internal static void Prepare()
    {
        string root = Workshop.Data;
        if (Active)
        {
            LocalStore.CheckPath(root);
            Directory.CreateDirectory(root);
            string probe = Path.Combine(root, "write-" + Guid.NewGuid().ToString("N") + ".tmp");
            using (File.Open(probe, FileMode.CreateNew, FileAccess.Write)) { }
            File.Delete(probe);
        }
        try
        {
            if (Recover(root))
                MessageBox.Show("已恢复上次导入前的设置。\nRecovered settings after an interrupted import.", "WE Lite");
        }
        catch (Exception e)
        {
            MessageBox.Show("设置恢复未完成。请检查数据目录。\nSettings recovery incomplete. Check the data folder.\n" +
                root + "\n" + e.Message, "WE Lite", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
