using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

internal static partial class VersionStore
{
    static readonly object gate = new object();

    static string Label(string zh, string en)
    {
        return Strings.English ? en : zh;
    }

    static string Folder(string id)
    {
        if (!Workshop.Valid(id)) throw new IOException(Strings.T("作品 ID 无效。"));
        string path = Path.Combine(Path.GetDirectoryName(Workshop.Backup), ".we-lite-versions", id);
        LocalStore.CheckPath(path);
        return path;
    }

    static long LastVersion(string path)
    {
        if (!Directory.Exists(path)) return 0;
        long number = 0;
        foreach (var dir in Directory.EnumerateDirectories(path))
        {
            string name = Path.GetFileName(dir);
            long serial;
            if (name.Length == 12 && Int64.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out serial))
                number = Math.Max(number, serial);
        }
        return number;
    }

    static string VersionPath(string path, long number)
    {
        if (number < 1 || number > 999999999999L)
            throw new IOException(Label("没有可用的备份版本。", "No backup version available."));
        return Path.Combine(path, number.ToString("D12", CultureInfo.InvariantCulture));
    }

    internal static bool HasBackup(string id)
    {
        try
        {
            string path = Folder(id);
            var last = LastVersion(path);
            if (last == 0) return false;
            var dir = VersionPath(path, last);
            LocalStore.CheckPath(dir);
            return File.Exists(Path.Combine(dir, "project.json"));
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    static void EnsureUnused(string directory)
    {
        LocalStore.CheckPath(directory);
        if (LocalStore.IsInUse(directory))
            throw new IOException(Label("作品正在使用，请先切换桌面和屏保壁纸。",
                "This wallpaper is in use. Change your desktop and screen saver first."));
    }

    // Each rename stays on the library volume. Never overwrite a directory
    // that appeared between validation and promotion.
    static void Promote(string incoming, string current, string backup)
    {
        EnsureUnused(current);
        EnsureUnused(incoming);
        LocalStore.CheckPath(Path.GetDirectoryName(backup));
        Directory.Move(current, backup);
        try { Directory.Move(incoming, current); }
        catch (Exception installError)
        {
            try { Directory.Move(backup, current); }
            catch (Exception restoreError)
            {
                throw new IOException(Label("自动恢复失败，原壁纸保存在 ", "Automatic recovery failed. Previous wallpaper saved at ") + backup,
                    new AggregateException(installError, restoreError));
            }
            throw;
        }
    }

    internal static string Replace(string id)
    {
        lock (gate) return SwitchVersion(id, false, false);
    }

    internal static string ScanAndRollback(string id)
    {
        lock (gate)
        {
            string folder = Folder(id);
            long last = LastVersion(folder);
            string verdict = WallpaperScanner.BeforeImport(VersionPath(folder, last));
            if (last != LastVersion(folder)) throw new IOException("Backup changed");
            string result = Rollback(id);
            App.ImportScanHistory(VersionPath(folder, last), id);
            return verdict + " · " + result;
        }
    }

    internal static string Rollback(string id)
    {
        lock (gate) return SwitchVersion(id, true, false);
    }

    static string SwitchVersion(string id, bool rollback, bool forceCopy)
    {
        string folder = Folder(id);
        long last = LastVersion(folder);
        string incoming = rollback ? VersionPath(folder, last) : Path.Combine(LocalStore.Cache, id);
        string current = Path.Combine(Workshop.Backup, id);
        string backup = VersionPath(folder, last + 1);
        EnsureUnused(current);
        EnsureUnused(incoming);
        Workshop.ValidateTree(current);
        Workshop.ValidateTree(incoming);
        Directory.CreateDirectory(folder);
        string message = rollback
            ? Label("已回滚，切换前的版本已备份。", "Rolled back. The previous version was backed up.")
            : Label("已更新，原版本已备份。", "Updated. The old version was backed up.");
        if (!forceCopy && String.Equals(Path.GetPathRoot(incoming), Path.GetPathRoot(current), StringComparison.OrdinalIgnoreCase))
        {
            Promote(incoming, current, backup);
            return message;
        }

        string stage = Path.Combine(folder, ".stage-" + Guid.NewGuid().ToString("N"));
        try
        {
            Workshop.CheckTree(incoming, stage);
            Workshop.ValidateTree(stage);
            LocalStore.CompareTree(new DirectoryInfo(incoming), new DirectoryInfo(stage), new List<FileSystemInfo>());
            EnsureUnused(incoming);
            Promote(stage, current, backup);
        }
        finally
        {
            if (Directory.Exists(stage))
            {
                LocalStore.CheckPath(stage);
                Directory.Delete(stage, true);
            }
        }
        try
        {
            EnsureUnused(incoming);
            LocalStore.CleanVerified(id);
        }
        catch (Exception ex)
        {
            return message + " " + Label("缓存未完全清理。", "Cache cleanup incomplete. ") + ex.Message;
        }
        return message;
    }
}
