using System;
using System.IO;

public partial class App
{
    void CheckPortable()
    {
        var temp = Path.Combine(Path.GetTempPath(), "we-portable-" + Guid.NewGuid().ToString("N"));
        if (Directory.Exists(temp)) throw new IOException();
        var original = Workshop.Data;
        try
        {
            Directory.CreateDirectory(temp);
            var normal = Path.Combine(temp, "standard");
            if (Portable.Resolve(temp, normal) != normal) throw new Exception("Standard mode");
            File.WriteAllText(Path.Combine(temp, "portable.flag"), "");
            var root = Portable.Resolve(temp, normal);
            if (root != Path.Combine(temp, "Data")) throw new Exception("Portable mode");
            Workshop.Data = root;
            Directory.CreateDirectory(root);
            var settings = CurrentSettings();
            settings.Width = 303;
            settings.Language = "en";
            settings.Theme = "light";
            var theme = Path.Combine(root, "appearance.txt");
            var secret = Path.Combine(root, "steam-login.txt");
            File.WriteAllText(theme, "zh\r\ndark\r\n");
            File.WriteAllText(secret, "synthetic-secret");
            Portable.Stage(root, settings);
            if (Portable.Recover(root) || File.ReadAllLines(theme)[0] != "en") throw new Exception("Restore");
            var previous = Path.Combine(root, Portable.Previous);
            if (Portable.Read(previous).Language != "zh" || File.ReadAllText(previous).Contains("synthetic-secret"))
                throw new Exception("Private data");
            File.Copy(previous, Path.Combine(root, "restore-in-progress.json"));
            if (!Portable.Recover(root) || File.ReadAllLines(theme)[0] != "zh" || File.ReadAllText(secret) != "synthetic-secret")
                throw new Exception("Interrupted import");
            settings.Width = -1;
            try { Portable.Stage(root, settings); throw new Exception("Invalid width"); }
            catch (InvalidDataException) { }
            if (Directory.Exists(normal) || File.Exists(Path.Combine(root, Portable.Pending)))
                throw new Exception("Settings isolation");
            CaptureWindow(DataWindow(), "portable");
        }
        finally
        {
            Workshop.Data = original;
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }
}
