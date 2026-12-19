using System;
using System.IO;
using System.Web.Script.Serialization;

internal static partial class VersionStore
{
    static string Sample(string root, string id, string content)
    {
        string dir = Path.Combine(root, id);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "project.json"), "{\"type\":\"scene\",\"file\":\"scene.json\"}");
        File.WriteAllText(Path.Combine(dir, "scene.pkg"), content);
        return dir;
    }

    static void Reject(Action operation)
    {
        try { operation(); }
        catch (Exception) { return; }
        throw new Exception("Unexpected version change");
    }

    internal static void Check()
    {
        string root = Workshop.Root, data = Workshop.Data;
        string sandbox = Path.Combine(Path.GetTempPath(), "we-ver-" + Guid.NewGuid().ToString("N"));
        const string id = "100100";
        try
        {
            Workshop.Root = Path.Combine(sandbox, "app");
            Workshop.Data = Path.Combine(sandbox, "data");
            string current = Sample(Workshop.Backup, id, "local edits");
            string file = Path.Combine(current, "scene.pkg");
            string cache = Sample(LocalStore.Cache, id, "new");
            string config = Path.Combine(Workshop.Root, "config.json");
            if (HasBackup(id) || HasBackup("..")) throw new Exception("Unexpected backup");
            Reject(() => Replace("../" + id));
            Reject(() => Rollback(id));
            File.WriteAllText(config, new JavaScriptSerializer().Serialize(new {
                demo = new { general = new { wallpaperconfig = new { selectedwallpapers = new { monitor = new { file } } } } }
            }));
            Reject(() => Replace(id));
            File.WriteAllText(config, "{");
            Reject(() => Replace(id));
            File.WriteAllText(config, "{}");
            string blocked = Path.Combine(cache, "sample.cmd");
            File.WriteAllText(blocked, "");
            Reject(() => Replace(id));
            File.Delete(blocked);
            Reject(() => Promote(Path.Combine(cache, "missing"), current, Path.Combine(sandbox, "restore")));
            if (File.ReadAllText(file) != "local edits" || !Directory.Exists(cache))
                throw new Exception("Lost local edits during failed promotion");
            Replace(id);
            if (!HasBackup(id) || File.ReadAllText(file) != "new" || Directory.Exists(cache))
                throw new Exception("Version promotion");
            File.WriteAllText(file, "new edits");
            Rollback(id);
            if (File.ReadAllText(file) != "local edits") throw new Exception("Rollback");
            Rollback(id);
            if (File.ReadAllText(file) != "new edits") throw new Exception("Preserve current edits");
            Sample(LocalStore.Cache, id, "copied");
            SwitchVersion(id, false, true);
            if (File.ReadAllText(file) != "copied" || Directory.Exists(cache)) throw new Exception("Copy promotion");
            Rollback(id);
            if (File.ReadAllText(file) != "new edits") throw new Exception("Copied backup");
        }
        finally
        {
            Workshop.Root = root;
            Workshop.Data = data;
            if (Directory.Exists(sandbox)) Directory.Delete(sandbox, true);
        }
    }
}
