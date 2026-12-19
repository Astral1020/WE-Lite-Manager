using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

internal sealed class EngineSetup
{
    public string Root, Version, Exe, Manifest, Problem;
    public string[] Markers, Processes;
    public bool Installed, BackupExists;
    public bool Disabled
    {
        get
        {
            return Markers.Length > 0 && Markers.All(File.Exists);
        }
    }

    public bool AnyMarker
    {
        get
        {
            return Markers.Any(File.Exists);
        }
    }

    public static string PathSetting
    {
        get
        {
            return Path.Combine(Workshop.Data, "engine-path.txt");
        }
    }

    public static bool SameRoot(string first, string second)
    {
        return string.Equals(Path.GetFullPath(first).TrimEnd('\\'), Path.GetFullPath(second).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    }

    public static List<string> Running()
    {
        var list = new List<string>();
        foreach (var name in new[]
        {
            "wallpaper64",
            "wallpaper32"
        }

        )
        {
            foreach (var p in Process.GetProcessesByName(name))
            {
                using (p)
                {
                    try
                    {
                        list.Add(p.MainModule.FileName);
                    }
                    catch
                    {
                        list.Add("");
                    }
                }
            }
        }

        return list;
    }

    public static IEnumerable<string> Libraries()
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
        try
        {
            string path = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (!String.IsNullOrWhiteSpace(path))
                roots.Add(path.Replace('/', '\\'));
        }
        catch
        {
        }

        foreach (var root in roots.ToArray())
        {
            try
            {
                string vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s*\"([^\"]+)\""))
                    {
                        var path = m.Groups[1].Value.Replace(@"\\", @"\");
                        if (Regex.IsMatch(path, @"^[A-Za-z]:\\"))
                            roots.Add(path);
                    }
            }
            catch
            {
            }
        }

        return roots.Select(r => Path.Combine(r, "steamapps"));
    }

    public static EngineSetup Inspect(string folder)
    {
        var e = new EngineSetup
        {
            Root = Path.GetFullPath(folder),
            Processes = Running().ToArray()
        };
        e.Exe = new[]
        {
            "wallpaper64.exe",
            "wallpaper32.exe"
        }.Select(x => Path.Combine(e.Root, x)).FirstOrDefault(File.Exists);
        e.Installed = e.Exe != null && File.Exists(Path.Combine(e.Root, "bin", "wallpaperui.exe")) && Directory.Exists(Path.Combine(e.Root, "projects"));
        e.BackupExists = Directory.Exists(Path.Combine(e.Root, "projects", "backup"));
        e.Manifest = Libraries().Select(p => Path.Combine(p, "appmanifest_431960.acf")).FirstOrDefault(File.Exists);
        e.Version = Strings.T("版本未知");
        try
        {
            var m = Regex.Match(File.ReadAllText(Path.Combine(e.Root, "version.json")), "\"version\"\\s*:\\s*\"([0-9.]+)\"");
            if (m.Success)
                e.Version = m.Groups[1].Value;
        }
        catch
        {
        }

        var markers = new List<string>
        {
            Path.Combine(e.Root, "bin", "nosteam.txt")
        };
        string dist = Path.Combine(e.Root, "distribution", "bin");
        if (Directory.Exists(dist))
            markers.Add(Path.Combine(dist, "nosteam.txt"));
        e.Markers = markers.ToArray();
        try
        {
            LocalStore.CheckPath(e.Root);
            foreach (string path in markers)
            {
                LocalStore.CheckPath(Path.GetDirectoryName(path));
                foreach (var file in new[]
                {
                    path,
                    path + ".we-lite-off"
                }

                )
                {
                    if (Directory.Exists(file) || File.Exists(file) && (new FileInfo(file).Length != 0 || (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0))
                        throw new IOException(Strings.T("发现非空文件、目录或链接，已保护原文件。"));
                }

                if (File.Exists(path) && File.Exists(path + ".we-lite-off"))
                    throw new IOException(Strings.T("标记与停用备份同时存在，请检查目录。"));
            }
        }
        catch (Exception ex)
        {
            e.Problem = ex.Message;
        }

        return e;
    }

    public static void SelectRoot(string path)
    {
        var e = Inspect(path);
        if (!e.Installed)
            throw new IOException(Strings.T("请选择同时包含 wallpaper64.exe 或 wallpaper32.exe、bin 和 projects 的 WE 根目录。"));
        Directory.CreateDirectory(Workshop.Data);
        File.WriteAllText(PathSetting, e.Root);
        Workshop.Root = e.Root;
    }

    public static void SetOffline(string root, bool enable)
    {
        var e = Inspect(root);
        if (!e.Installed || e.Problem != null)
            throw new IOException(e.Problem ?? Strings.T("未检测到完整的 WE 程序目录。"));
        var undo = new Stack<Action>();
        try
        {
            foreach (var marker in e.Markers)
            {
                string off = marker + ".we-lite-off";
                if (enable && !File.Exists(marker))
                {
                    if (File.Exists(off))
                    {
                        File.Move(off, marker);
                        undo.Push(() => File.Move(marker, off));
                    }
                    else
                    {
                        using (File.Open(marker, FileMode.CreateNew, FileAccess.Write))
                        {
                        }

                        undo.Push(() =>
                        {
                            if (new FileInfo(marker).Length == 0)
                                File.Delete(marker);
                        });
                    }
                }
                else if (!enable && File.Exists(marker))
                {
                    File.Move(marker, off);
                    undo.Push(() => File.Move(off, marker));
                }
            }

            if (e.Markers.Any(p => File.Exists(p) != enable))
                throw new IOException(Strings.T("标记状态未通过复查。"));
        }
        catch
        {
            while (undo.Count > 0)
                undo.Pop()();
            throw;
        }
    }

    public static void CreateBackup(string root)
    {
        var e = Inspect(root);
        if (!e.Installed)
            throw new IOException(Strings.T("请选择正确的 WE 根目录。"));
        var backup = Path.Combine(e.Root, "projects", "backup");
        LocalStore.CheckPath(backup);
        Directory.CreateDirectory(backup);
    }
}
