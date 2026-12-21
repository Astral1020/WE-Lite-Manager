using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal static partial class WallpaperScanner
{
    static string Label(string zh, string en) { return Strings.English ? en : zh; }

    static int Run(string directory)
    {
        string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "Windows Defender", "MpCmdRun.exe");
        if (!File.Exists(exe) || AntivirusEngines.DefenderInactive())
            throw new InvalidOperationException(Label("Microsoft Defender 不可用，无法扫描。", "Microsoft Defender is unavailable."));
        var info = new ProcessStartInfo(exe, "-Scan -ScanType 3 -File \"" + directory + "\" -DisableRemediation")
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(exe)
        };
        Process launched;
        try { launched = Process.Start(info); }
        catch (System.ComponentModel.Win32Exception ex) { throw new InvalidOperationException(ex.Message, ex); }
        using (var process = launched)
        {
            try
            {
                if (process == null || !process.WaitForExit(600000))
                    throw new IOException(Label("未能确认扫描完成。请稍后重新扫描。", "Scan completion unknown. Retry later."));
                return process.ExitCode;
            }
            catch (InvalidOperationException ex) { throw new IOException(ex.Message, ex); }
        }
    }

    internal static void Verify(string directory, Func<string,int> scan)
    {
        directory = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar);
        if (directory.StartsWith(@"\\") || directory.Contains("\"") || !Directory.Exists(directory) ||
            directory.Length <= 3 || new DriveInfo(Path.GetPathRoot(directory)).DriveType == DriveType.Network)
            throw new IOException(Label("仅扫描本地壁纸目录。", "A local wallpaper directory is required."));
        LocalStore.CheckPath(directory);
        Workshop.CheckTree(directory, null);
        var before = StorageFiles.Signature(directory);
        int result = scan(directory);
        if (result != 0)
            throw new IOException(Label("发现威胁或扫描失败，已阻止操作。请复查杀毒软件记录。返回码 ",
                "Threat or scan failure. Operation blocked. Check antivirus logs. Exit code ") + result);
        Workshop.CheckTree(directory, null);
        if (before != StorageFiles.Signature(directory))
            throw new IOException(Label("扫描期间文件发生变化，已阻止操作。", "Files changed during scanning. Operation blocked."));
    }
}

public partial class App
{
    enum Exposure { Video, Scene, Web, Blocked, Unknown }

    static Exposure Risk(Wall w)
    {
        var tags = w.Tags ?? new string[0];
        if (tags.Contains("Application", StringComparer.OrdinalIgnoreCase)) return Exposure.Blocked;
        if (tags.Contains("Web", StringComparer.OrdinalIgnoreCase)) return Exposure.Web;
        if (tags.Contains("Scene", StringComparer.OrdinalIgnoreCase)) return Exposure.Scene;
        if (tags.Contains("Video", StringComparer.OrdinalIgnoreCase)) return Exposure.Video;
        return Exposure.Unknown;
    }

    static string RiskName(Exposure risk)
    {
        switch (risk)
        {
            case Exposure.Video: return Caption("低风险", "Low risk");
            case Exposure.Scene: return Caption("中风险", "Moderate");
            case Exposure.Web: return Caption("高风险", "High risk");
            case Exposure.Blocked: return Caption("禁止导入", "Blocked");
            default: return Caption("风险未知", "Unknown");
        }
    }

    static string RiskReason(Exposure risk)
    {
        switch (risk)
        {
            case Exposure.Video: return Caption("视频需要解码，仍需留意附带文件。", "Video decoding and bundled files carry some risk.");
            case Exposure.Scene: return Caption("场景可包含脚本和打包资源。", "Scenes may contain scripts and packed assets.");
            case Exposure.Web: return Caption("网页可运行 JavaScript 并访问远程内容。", "Web wallpapers can run JavaScript and access remote content.");
            case Exposure.Blocked: return Caption("不支持应用程序壁纸。", "Application wallpapers are unsupported.");
            default: return Caption("缺少可靠的类型信息。", "No reliable type information.");
        }
    }

    static Brush RiskColor(Exposure risk)
    {
        return ColorOf(risk == Exposure.Video ? "#7FE3D1" : risk == Exposure.Scene ? "#FFD08A" : "#FFABAA");
    }

    void AddRisk(Grid cover, Wall w)
    {
        var risk = Risk(w);
        cover.Children.Add(new Border {
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Background = ColorOf("#E5101824"), Padding = new Thickness(6,3,6,3), Margin = new Thickness(7),
            CornerRadius = new CornerRadius(5), ToolTip = RiskReason(risk),
            Child = new TextBlock { Text = RiskName(risk), Foreground = RiskColor(risk), FontSize = 11 }
        });
    }

    void SecurityDetails(Wall w)
    {
        var note = T("RiskNote");
        note.Visibility = Visible(w != null);
        var scan = B("ScanItem");
        scan.Visibility = Visible(w != null && (w.Project != null || Workshop.Has(w.Id)));
        scan.IsEnabled = !busy && !editing;
        ShowScanHistory(w);
        if (w == null) return;
        var risk = Risk(w);
        note.Foreground = RiskColor(risk);
        note.Text = RiskName(risk) + "  ·  " + RiskReason(risk) +
            Caption(" 类型评级不代表扫描结果。", " Type estimate only, not a scan result.");
    }

    async void ScanSelected()
    {
        var w = selected;
        if (w == null || busy || editing) return;
        editing = true;
        win.IsEnabled = false;
        try
        {
            string path = w.Project == null ? Path.Combine(Workshop.Backup, w.Id) : Path.GetDirectoryName(w.Project);
            Status(Caption("正在扫描壁纸目录…", "Scanning wallpaper folder…"));
            string result = await Task.Run(() => WallpaperScanner.Scan(path));
            Status(w.Title + " · " + result);
        }
        catch (Exception ex) { Status(ex.Message); ShowError(ex); }
        finally { editing = false; win.IsEnabled = true; SecurityDetails(selected); }
    }

    static void CheckSecurity()
    {
        if (Risk(new Wall { Tags = new[] { "VIDEO" } }) != Exposure.Video ||
            Risk(new Wall { Tags = new[] { "scene" } }) != Exposure.Scene ||
            Risk(new Wall { Tags = new[] { "video", "Web" } }) != Exposure.Web ||
            Risk(new Wall { Tags = new[] { "Application" } }) != Exposure.Blocked ||
            Risk(new Wall()) != Exposure.Unknown) throw new Exception("Risk ratings");
        string dir = Path.GetFullPath(Path.Combine("bin", "scan-" + Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(dir);
        try
        {
            string file = Path.Combine(dir, "sample.txt");
            File.WriteAllText(file, "first");
            WallpaperScanner.Verify(dir, path => 0);
            MustRefuse(() => WallpaperScanner.Verify(dir, path => 2));
            MustRefuse(() => WallpaperScanner.Verify(dir, path => -1));
            MustRefuse(() => WallpaperScanner.Verify(dir, path => { File.WriteAllText(file, "other"); return 0; }));
            File.WriteAllText(Path.Combine(dir, "sample.cmd"), "");
            bool called = false;
            MustRefuse(() => WallpaperScanner.Verify(dir, path => { called = true; return 0; }));
            if (called) throw new Exception("Unsafe file reached scanner");
        }
        finally { Directory.Delete(dir, true); }
    }
}
