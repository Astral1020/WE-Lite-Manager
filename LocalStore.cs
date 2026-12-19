using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

public class LocalEntry
{
    public string Dir, Source, Usage;
    public DateTime Date;
    public bool Trash;
    public bool IsCache
    {
        get
        {
            return Source == "下载缓存";
        }
    }

    public bool Managed
    {
        get
        {
            return Source == "已导入" || IsCache;
        }
    }

    public string Label
    {
        get
        {
            return Trash ? Strings.T("回收站 · ") + Strings.T(Source) : Strings.T(Source);
        }
    }
}

public static class LocalStore
{
    public static string Cache
    {
        get
        {
            return Path.Combine(Workshop.Data, "SteamCMD", "steamapps", "workshop", "content", "431960");
        }
    }

    static string Base(bool cache)
    {
        return cache ? Workshop.Data : Workshop.Root;
    }

    static string Folder(bool cache, bool trash)
    {
        return trash ? Path.Combine(Base(cache), ".we-lite-trash") : cache ? Cache : Workshop.Backup;
    }

    public static string Format(long bytes)
    {
        if (bytes >= 1073741824)
            return (bytes / 1073741824d).ToString("0.##") + " GB";
        if (bytes >= 1048576)
            return (bytes / 1048576d).ToString("0.#") + " MB";
        return bytes == 0 ? "0 B" : Math.Ceiling(bytes / 1024d) + " KB";
    }

    static void Plain(FileSystemInfo x)
    {
        if ((x.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException(Strings.T("已跳过链接目录或文件。"));
    }

    internal static long Size(DirectoryInfo dir)
    {
        Plain(dir);
        long bytes = 0;
        foreach (var child in dir.EnumerateFileSystemInfos())
        {
            Plain(child);
            bytes += child is DirectoryInfo ? Size((DirectoryInfo)child) : ((FileInfo)child).Length;
        }

        return bytes;
    }

    internal static void CheckPath(string path)
    {
        for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
        {
            if (dir.Exists)
                Plain(dir);
        }
    }

    static bool Same(string a, string b)
    {
        return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
    }

    static string Validate(Wall item)
    {
        LocalEntry entry = item.Local;
        if (entry == null || !entry.Managed || !Workshop.Valid(item.Id))
            throw new IOException(Strings.T("仅支持管理数字 ID 的导入壁纸和下载缓存。"));
        var path = Path.Combine(Folder(entry.IsCache, entry.Trash), item.Id);
        if (!Same(path, entry.Dir) || !Same(item.Project, Path.Combine(path, "project.json")))
            throw new IOException(Strings.T("目录不匹配，请刷新。"));
        CheckPath(path);
        if (!File.Exists(item.Project))
            throw new IOException(Strings.T("项目文件已变化，请刷新。"));
        var info = new DirectoryInfo(path);
        if (Size(info) != item.Bytes || File.GetLastWriteTimeUtc(item.Project) != entry.Date)
            throw new IOException(Strings.T("文件已变化，请刷新后重试。"));
        return path;
    }

    public static void Transfer(Wall item)
    {
        string from = Validate(item);
        var entry = item.Local;
        var parent = Folder(entry.IsCache, !entry.Trash);
        CheckPath(parent);
        Directory.CreateDirectory(parent);
        var to = Path.Combine(parent, item.Id);
        if (Directory.Exists(to) || File.Exists(to))
            throw new IOException(Strings.T("目标中已有相同 ID，未覆盖。请先处理已有副本。"));
        Directory.Move(from, to);
    }

    public static void Purge(Wall item)
    {
        if (item.Local == null || !item.Local.Trash)
            throw new IOException(Strings.T("只能彻底删除回收站中的项目。"));
        string path = Validate(item);
        Directory.Delete(path, true);
    }

    public static string RecoverCache(Wall item)
    {
        if (item.Local == null || !item.Local.IsCache || item.Local.Trash)
            throw new IOException(Strings.T("请选择下载缓存。"));
        Validate(item);
        return ImportDownload(item.Id);
    }

    // 仅清理 SteamCMD 作品目录下以数字 ID 命名的直接子目录。
    public static string ImportDownload(string id)
    {
        if (!Workshop.Valid(id))
            throw new IOException(Strings.T("作品 ID 无效。"));
        var source = Path.Combine(Cache, id);
        var dest = Path.Combine(Workshop.Backup, id);
        CheckPath(source);
        CheckPath(Workshop.Backup);
        if (!Directory.Exists(Workshop.Backup) || !Directory.Exists(source))
            throw new IOException(Strings.T("未找到壁纸库或下载目录。"));
        if (Directory.Exists(dest) || File.Exists(dest))
            throw new IOException(Strings.T("本机已有该作品，未覆盖，缓存已保留。"));
        if (Same(Path.GetPathRoot(source), Path.GetPathRoot(dest)))
        {
            Workshop.ValidateTree(source);
            Directory.Move(source, dest);
            return Strings.T("已导入 ") + id + Strings.T("，缓存已移入壁纸库，只保留一份。");
        }

        return CopyAndClean(id);
    }

    internal static string CopyAndClean(string id)
    {
        if (!Workshop.Valid(id))
            throw new IOException(Strings.T("作品 ID 无效。"));
        var source = Path.Combine(Cache, id);
        CheckPath(source);
        CheckPath(Workshop.Backup);
        Workshop.Import(source, id);
        try
        {
            CleanVerified(id);
            return Strings.T("已导入 ") + id + Strings.T("，已校验并清理下载缓存。");
        }
        catch (Exception ex)
        {
            return Strings.T("已导入 ") + id + Strings.T("，缓存未完全清理：") + ex.Message;
        }
    }

    internal static void CompareTree(DirectoryInfo source, DirectoryInfo dest, List<FileSystemInfo> verified)
    {
        Plain(source);
        Plain(dest);
        var entries = source.GetFileSystemInfos();
        if (entries.Length != dest.GetFileSystemInfos().Length)
            throw new IOException(Strings.T("目录内容不一致。"));
        foreach (var entry in entries)
        {
            Plain(entry);
            var target = Path.Combine(dest.FullName, entry.Name);
            if (entry is DirectoryInfo)
                CompareTree((DirectoryInfo)entry, new DirectoryInfo(target), verified);
            else
            {
                var file = new FileInfo(target);
                Plain(file);
                using (var a = File.OpenRead(entry.FullName))
                using (var b = File.OpenRead(target))
                using (var hash = System.Security.Cryptography.SHA256.Create())
                {
                    if (a.Length != b.Length || !hash.ComputeHash(a).SequenceEqual(hash.ComputeHash(b)))
                        throw new IOException(Strings.T("文件校验不一致。"));
                }

                verified.Add(entry);
            }
        }

        verified.Add(source);
    }

    static List<FileSystemInfo> VerifiedFiles(string id)
    {
        if (!Workshop.Valid(id))
            throw new IOException(Strings.T("作品 ID 无效。"));
        var source = Path.Combine(Cache, id);
        var dest = Path.Combine(Workshop.Backup, id);
        CheckPath(source);
        CheckPath(dest);
        if (Same(source, dest))
            throw new IOException(Strings.T("缓存与壁纸目录重合。"));
        Workshop.Local(dest);
        var verified = new List<FileSystemInfo>();
        CompareTree(new DirectoryInfo(source), new DirectoryInfo(dest), verified);
        return verified;
    }

    internal static void CheckDuplicate(Wall item)
    {
        if (!item.Local.IsCache || item.Local.Trash)
            throw new IOException(Strings.T("不是下载缓存。"));
        Validate(item);
        VerifiedFiles(item.Id);
    }

    internal static void CleanVerified(string id)
    {
        var verified = VerifiedFiles(id);
        // 只删除已核验的文件，保留核验后新增的内容。
        foreach (var entry in verified)
        {
            var file = entry as FileInfo;
            if (file != null)
            {
                var current = new FileInfo(file.FullName);
                Plain(current);
                if (current.Length != file.Length || current.LastWriteTimeUtc != file.LastWriteTimeUtc)
                    throw new IOException(Strings.T("校验后缓存发生变化。"));
            }

            entry.Delete();
        }
    }

    static Map Child(Map m, string key)
    {
        object o;
        return m != null && m.TryGetValue(key, out o) ? o as Map : null;
    }

    internal static bool IsInUse(string path)
    {
        return InUse(true).ContainsKey(Path.GetFullPath(path));
    }

    static Dictionary<string, string> InUse(bool strict = false)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var config = new JavaScriptSerializer
            {
                MaxJsonLength = 32000000
            }.Deserialize<Map>(File.ReadAllText(Path.Combine(Workshop.Root, "config.json")));
            foreach (var user in config.Values.OfType<Map>())
            {
                foreach (string section in new[]
                {
                    "wallpaperconfig",
                    "wallpaperconfigscreensaver"
                }

                )
                {
                    var selections = Child(Child(Child(user, "general"), section), "selectedwallpapers");
                    if (selections == null)
                        continue;
                    foreach (var monitor in selections.Values.OfType<Map>())
                    {
                        object file;
                        if (!monitor.TryGetValue("file", out file) || !(file is string) || !Path.IsPathRooted((string)file))
                            continue;
                        string dir = Path.GetDirectoryName(Path.GetFullPath((string)file));
                        if (String.IsNullOrEmpty(dir))
                            continue;
                        var label = section == "wallpaperconfig" ? Strings.T("桌面") : Strings.T("屏保");
                        if (!result.ContainsKey(dir))
                            result[dir] = label;
                        else if (!result[dir].Contains(label))
                            result[dir] += "、" + label;
                    }
                }
            }
        }
        catch (Exception)
        {
            if (strict && File.Exists(Path.Combine(Workshop.Root, "config.json")))
                throw new IOException(Strings.English ? "Cannot verify active wallpapers. Retry when WE has finished saving." : "无法验证正在使用的壁纸，请等待 WE 保存设置后重试。");
            // WE 保存设置时可能暂时锁定配置文件。
        }

        return result;
    }

    public static List<Wall> Read(out int skipped)
    {
        var all = new List<Wall>();
        skipped = 0;
        var used = InUse();
        var roots = new[]
        {
            Tuple.Create(Workshop.Backup, "已导入", false),
            Tuple.Create(Path.Combine(Workshop.Root, "projects", "myprojects"), "自建项目", false),
            Tuple.Create(Path.Combine(Workshop.Root, "projects", "defaultprojects"), "内置壁纸", false),
            Tuple.Create(Cache, "下载缓存", false),
            Tuple.Create(Folder(false, true), "已导入", true),
            Tuple.Create(Folder(true, true), "下载缓存", true)
        };
        foreach (var root in roots)
        {
            if (!Directory.Exists(root.Item1))
                continue;
            string[] dirs;
            try
            {
                CheckPath(root.Item1);
                dirs = Directory.GetDirectories(root.Item1);
            }
            catch
            {
                skipped++;
                continue;
            }

            foreach (string dir in dirs)
            {
                try
                {
                    long bytes = Size(new DirectoryInfo(dir));
                    var w = Workshop.Local(dir);
                    w.Video = VideoInfo.Read(w);
                    if (w.Video != null)
                    {
                        var size = w.Video.Width + "×" + w.Video.Height;
                        w.Tags = new[] { "video", size }.Concat(w.Tags.Skip(1)).Distinct().ToArray();
                        w.SizeSource = Strings.T("视频轨道");
                    }
                    string use;
                    used.TryGetValue(dir, out use);
                    w.Local = new LocalEntry
                    {
                        Dir = dir,
                        Source = root.Item2,
                        Trash = root.Item3,
                        Usage = use,
                        Date = File.GetLastWriteTimeUtc(w.Project)
                    };
                    w.Bytes = bytes;
                    string label = w.Local.Label;
                    if (w.Local.IsCache && !w.Local.Trash)
                        label = Workshop.Has(w.Id) ? Strings.T("已有本机副本") : Strings.T("仅有缓存");
                    w.Info = label + "  ·  " + Format(bytes) + (use == null ? "" : "  ·  " + use);
                    all.Add(w);
                }
                catch
                {
                    skipped++;
                }
            }
        }

        return all;
    }
}
