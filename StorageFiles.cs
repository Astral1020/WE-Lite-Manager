using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

internal static class StorageFiles
{
    internal static string Setting { get { return Path.Combine(Workshop.Data, "archive-root.txt"); } }

    internal static void WriteSetting(string path, string value)
    {
        LocalStore.CheckPath(Path.GetDirectoryName(path));
        string temp = path + "." + Guid.NewGuid().ToString("N");
        using (var writer = new StreamWriter(new FileStream(temp, FileMode.CreateNew, FileAccess.Write)))
            writer.Write(value);
        try
        {
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    static string Canonical(string path)
    {
        return Path.GetFullPath(path).TrimEnd('\\') + "\\";
    }

    internal static string Archive(string parent)
    {
        if (String.IsNullOrWhiteSpace(parent) || parent.Length < 3 || parent[1] != ':' || parent[2] != '\\' ||
            !Directory.Exists(parent))
            throw new IOException(Strings.English ? "Archive drive or folder unavailable." : "存档位置不可用。");
        string path = Path.Combine(Path.GetFullPath(parent), "WE-Lite-Archive");
        LocalStore.CheckPath(path);
        foreach (string managed in new[] { Workshop.Root, Workshop.Data })
            if (Canonical(path).StartsWith(Canonical(managed), StringComparison.OrdinalIgnoreCase) ||
                Canonical(managed).StartsWith(Canonical(path), StringComparison.OrdinalIgnoreCase))
                throw new IOException(Strings.English ? "Choose a folder outside the application and wallpaper folders." : "请选择程序和壁纸库以外的位置。");
        if (new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network)
            throw new IOException(Strings.English ? "Choose a local drive." : "请选择本地磁盘。");
        return path;
    }

    static IEnumerable<string> Tree(DirectoryInfo root, string prefix, string copy)
    {
        if ((root.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException(Strings.T("不支持链接目录。"));
        if (copy != null) Directory.CreateDirectory(copy);
        using (var sha = SHA256.Create())
            foreach (var child in root.GetFileSystemInfos().OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                if ((child.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException(Strings.T("已跳过链接目录或文件。"));
                string target = copy == null ? null : Path.Combine(copy, child.Name);
                string name = prefix + child.Name;
                var file = child as FileInfo;
                if (file != null)
                {
                    if (target != null) file.CopyTo(target);
                    using (var input = file.OpenRead())
                        yield return name + "|" + BitConverter.ToString(sha.ComputeHash(input));
                }
                else
                {
                    yield return name + "\\";
                    foreach (var entry in Tree((DirectoryInfo)child, name + "\\", target)) yield return entry;
                }
            }
    }

    internal static string Signature(string path, string copy = null)
    {
        LocalStore.CheckPath(path);
        var manifest = String.Join("\n", Tree(new DirectoryInfo(path), "", copy));
        using (var sha = SHA256.Create())
            return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(manifest)));
    }

    internal static List<List<Wall>> Duplicates(IEnumerable<Wall> rows, out int errors)
    {
        int skipped = 0;
        var table = new Dictionary<string, List<Wall>>();
        foreach (var group in rows.Where(w => !w.Local.Trash).GroupBy(w => w.Bytes).Where(g => g.Count() > 1))
            foreach (var item in group)
            {
                try
                {
                    var digest = Signature(item.Local.Dir);
                    if (!table.ContainsKey(digest)) table[digest] = new List<Wall>();
                    table[digest].Add(item);
                }
                catch (Exception) { skipped++; }
            }
        errors = skipped;
        return table.Values.Where(g => g.Count > 1).ToList();
    }

    internal static void Copy(string parent, string id, bool restore)
    {
        if (!Workshop.Valid(id) || !Directory.Exists(Workshop.Backup)) throw new IOException(Strings.T("请检查作品 ID 和 WE 的 projects\\backup 目录。"));
        string archive = Archive(parent);
        string source = Path.Combine(restore ? archive : Workshop.Backup, id);
        string dest = restore ? Workshop.Backup : archive;
        string final = Path.Combine(dest, id);
        LocalStore.CheckPath(dest);
        LocalStore.CheckPath(source);
        if (Directory.Exists(final) || File.Exists(final))
            throw new IOException(Strings.T("目标中已有相同 ID，未覆盖。请先处理已有副本。"));
        Workshop.ValidateTree(source);
        Directory.CreateDirectory(dest);
        var stage = Path.Combine(dest, ".we-copy-" + Guid.NewGuid().ToString("N"));
        try
        {
            string expected = Signature(source, stage);
            Workshop.ValidateTree(stage);
            if (Signature(stage) != expected || Signature(source) != expected)
                throw new IOException(Strings.English ? "Content changed during copy." : "复制期间内容发生变化。");
            Directory.Move(stage, final);
        }
        finally
        {
            if (Directory.Exists(stage))
            {
                LocalStore.CheckPath(stage);
                Directory.Delete(stage, true);
            }
        }
    }
}
