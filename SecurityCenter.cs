using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

internal static partial class WallpaperScanner
{
    internal enum Mode { Compatible, Strict, FilesOnly }
    internal sealed class Policy
    {
        public Mode ScanMode { get; set; }
        public bool BlockWeb { get; set; }
    }

    internal static Policy Settings = new Policy();
    internal static bool BlockWeb { get { return Settings.BlockWeb; } }
    internal static AntivirusEngines Custom;
    internal static Func<string, string, bool> Ask;

    internal static string Scan(string directory) { return Inspect(directory, false); }
    internal static string BeforeImport(string directory) { return Inspect(directory, true); }

    static string Inspect(string directory, bool importing)
    {
        var engine = Custom;
        if (engine == null && !(importing && Settings.ScanMode == Mode.FilesOnly))
            engine = AntivirusEngines.Detect().FirstOrDefault();
        return InspectWith(directory, importing, Settings, engine == null ? "Microsoft Defender" : engine.Name,
            engine == null ? (Func<string,int>)Run : engine.Run, Ask);
    }

    internal static string InspectWith(string directory, bool importing, Policy policy, string engine,
        Func<string,int> scan, Func<string,string,bool> ask)
    {
        string outcome = "blocked";
        try
        {
            string completed = "clean";
            Verify(directory, path => {
                if (importing && policy.BlockWeb && Workshop.Local(path).Tags[0] == "web")
                    throw new IOException(Label("已禁止导入网页壁纸。", "Web imports are blocked."));
                if (importing && policy.ScanMode == Mode.FilesOnly)
                {
                    engine = "WE Lite";
                    completed = "files";
                    return 0;
                }
                try { return scan(path); }
                catch (InvalidOperationException ex)
                {
                    if (!importing || policy.ScanMode != Mode.Compatible || ask == null || !ask(path, engine + " · " + ex.Message))
                    {
                        outcome = "failed";
                        throw new IOException(engine + " · " + ex.Message, ex);
                    }
                    completed = "skipped";
                    return 0;
                }
            });
            outcome = completed;
            if (completed == "files") return Label("仅检查文件", "File checks only");
            if (completed == "skipped") return Label("已跳过杀毒扫描", "Antivirus skipped");
            return engine + Label(" 未发现威胁", " found no threats");
        }
        finally { App.RecordScan(directory, engine, outcome); }
    }
}

public partial class App
{
    static bool MatchesRisk(Wall item, int filter)
    {
        var risk = Risk(item);
        if (filter == 1) return risk == Exposure.Video;
        return filter != 2 || (risk != Exposure.Web && risk != Exposure.Blocked);
    }

    static string PolicyPath { get { return Path.Combine(Workshop.Data, "security.json"); } }

    void InitSecurity(bool test)
    {
        if (!test && File.Exists(PolicyPath))
        {
            try
            {
                var json = File.ReadAllText(PolicyPath);
                var policy = new JavaScriptSerializer().Deserialize<WallpaperScanner.Policy>(json);
                if (policy == null || !Enum.IsDefined(typeof(WallpaperScanner.Mode), policy.ScanMode) ||
                    !json.Contains("\"ScanMode\"") || !json.Contains("\"BlockWeb\"")) throw new InvalidDataException();
                WallpaperScanner.Settings = policy;
            }
            catch (Exception)
            {
                WallpaperScanner.Settings = new WallpaperScanner.Policy { ScanMode = WallpaperScanner.Mode.Strict, BlockWeb = true };
            }
        }
        WallpaperScanner.Ask = (path, reason) => win.Dispatcher.Invoke(new Func<bool>(() => {
            string prompt = reason + "\n\n" + path + "\n\n" + Caption(
                "杀毒扫描未启动，无法确认文件安全。仅对这张壁纸跳过杀毒扫描并继续导入？仍会执行文件检查。",
                "Antivirus did not start. Safety is unknown. Skip antivirus for this item and continue importing? File checks still apply.");
            var owner = Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsEnabled);
            return (owner == null ? MessageBox.Show(prompt, Strings.T("安全中心"), MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) : MessageBox.Show(owner, prompt, Strings.T("安全中心"),
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)) == MessageBoxResult.Yes;
        }));
        B("Security").Click += delegate { OpenSecurity(); };
    }

    void OpenSecurity()
    {
        if (busy || editing) { Status(Strings.T("请先等待当前操作结束。")); return; }
        SecurityWindow(AntivirusEngines.Registered()).ShowDialog();
    }

    Window SecurityWindow(string[] products)
    {
        StackPanel body;
        TextBlock foot;
        var dialog = ToolWindow(Strings.T("安全中心"), out body, out foot);
        var section = Section(body, Caption("导入前检查", "Before import"));
        var mode = new ComboBox {
            ItemsSource = Strings.English ? new[] { "Compatible (default)", "Strict", "File checks only" }
                : new[] { "兼容模式（默认）", "严格模式", "仅文件检查" },
            SelectedIndex = (int)WallpaperScanner.Settings.ScanMode
        };
        section.Children.Add(mode);
        section.Children.Add(Note(Caption(
            "兼容模式仅在扫描无法启动时逐张询问。严格模式要求扫描通过。仅文件检查会关闭自动杀毒扫描。所有模式都会阻止禁止文件、链接和检查期间的文件变化。",
            "Compatible asks per item if the scanner cannot start. Strict requires a successful scan. File checks only disables automatic antivirus. All modes block prohibited files, links and changes during checks.")));
        var web = new CheckBox { IsChecked = WallpaperScanner.BlockWeb, Margin = new Thickness(0,9,0,4),
            Content = Caption("禁止下载和导入网页壁纸", "Block web downloads and imports") };
        section.Children.Add(web);
        section.Children.Add(Note(Caption("启用后会向 Steam 核实作品 ID，类型无法确认时停止下载。",
            "Checks item IDs with Steam and stops downloads if the type cannot be verified.")));
        var av = Section(body, Caption("杀毒软件", "Antivirus"));
        av.Children.Add(Note(products.Length == 0 ? Caption("未读取到注册信息", "No registration information available") : String.Join("\n", products)));
        av.Children.Add(Note(Caption("自动尝试已启用的 ESET 命令行工具或 Microsoft Defender。其他产品可能只提供状态。",
            "Auto tries an active ESET command-line scanner or Microsoft Defender. Other products may provide status only.")));
        var chosen = WallpaperScanner.Custom;
        var label = Note(chosen == null ? Caption("自动选择", "Automatic") : chosen.Name);
        av.Children.Add(label);
        string exe = null;
        var args = new TextBox { Text = "{folder}", Margin = new Thickness(0,6,0,6), Visibility = Visibility.Collapsed };
        av.Children.Add(args);
        var buttons = Buttons(av);
        ToolButton(buttons, Caption("选择扫描程序", "Choose scanner"), () => {
            var picker = new Microsoft.Win32.OpenFileDialog { Filter = "EXE|*.exe" };
            if (picker.ShowDialog(dialog) != true) return;
            exe = picker.FileName;
            label.Text = exe;
            args.Visibility = Visibility.Visible;
        });
        ToolButton(buttons, Caption("恢复自动选择", "Use automatic"), () => {
            chosen = null;
            exe = null;
            label.Text = Caption("自动选择", "Automatic");
            args.Visibility = Visibility.Collapsed;
        });
        av.Children.Add(Note(Caption("自选程序仅本次运行有效。参数用独立的 {folder} 表示目录，程序须等待完整扫描结束，且仅无威胁时返回 0。",
            "Custom scanner applies to this session. Use a separate {folder} argument. The program must wait for completion and return 0 only for clean scans.")));
        ToolButton(Buttons(body), Caption("保存设置", "Save settings"), () => {
            if (busy || editing || mode.SelectedIndex < 0) return;
            var policy = new WallpaperScanner.Policy { ScanMode = (WallpaperScanner.Mode)mode.SelectedIndex, BlockWeb = web.IsChecked == true };
            if (policy.ScanMode == WallpaperScanner.Mode.FilesOnly && !Confirm(dialog, Caption(
                "以后导入时将不再自动调用杀毒软件。确认仅检查文件？", "Disable automatic antivirus for future imports and use file checks only?"))) return;
            if (exe != null)
            {
                if (!Confirm(dialog, Caption("确认这是可信的杀毒程序，且仅扫描通过时返回 0？", "Trust this antivirus and confirm 0 means clean only?") + "\n" + exe + "\n" + args.Text)) return;
                chosen = AntivirusEngines.Custom(exe, args.Text);
            }
            SaveFolderJson(PolicyPath, policy);
            WallpaperScanner.Custom = chosen;
            WallpaperScanner.Settings = policy;
            dialog.Close();
        });
        foot.Text = Caption("手动扫描和批量扫描始终要求杀毒软件完成扫描。", "Manual and batch scans always require antivirus.");
        return dialog;
    }

    void CheckPolicy()
    {
        var dialog = SecurityWindow(new[] { "Microsoft Defender" });
        CaptureWindow(dialog, "security");
        dialog.Close();
        AntivirusEngines.Check();
        const string json = @"{""response"":{""publishedfiledetails"":[{""result"":1,""consumer_app_id"":431960,""publishedfileid"":""42"",""tags"":[{""tag"":""Video""}]}]}}";
        if (!AllowedDownload(json,"42") || AllowedDownload(json,"41") || AllowedDownload(json.Replace("Video","Web"),"42") ||
            AllowedDownload(json.Replace("Video","Other"),"42") || MatchesRisk(new Wall {Tags=new[]{"Web"}},2) ||
            MatchesRisk(new Wall {Tags=new[]{"Scene"}},1)) throw new Exception("Risk filter");
        string dir = Path.GetFullPath(Path.Combine("bin","policy-" + Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir,"sample.txt"),"fixture");
            var policy = new WallpaperScanner.Policy();
            int prompts = 0;
            Func<string,int> missing = path => { throw new InvalidOperationException(); };
            Func<bool,Func<string,int>,string> run = (import, scan) =>
                WallpaperScanner.InspectWith(dir,import,policy,"fixture",scan,(path,reason) => { prompts++; return true; });
            run(true, missing);
            MustRefuse(() => run(false, missing));
            MustRefuse(() => run(true, path => 2));
            MustRefuse(() => run(true, path => { throw new IOException(); }));
            MustRefuse(() => WallpaperScanner.InspectWith(dir,true,policy,"fixture",missing,(path,reason) => false));
            policy.ScanMode = WallpaperScanner.Mode.Strict;
            MustRefuse(() => run(true,missing));
            run(true,path => 0);
            policy.ScanMode = WallpaperScanner.Mode.FilesOnly;
            run(true,path => { throw new Exception("Unexpected scan"); });
            MustRefuse(() => run(false,path => 2));
            if (prompts != 1) throw new Exception("Skip prompt");
            File.WriteAllText(Path.Combine(dir,"project.json"),@"{""type"":""web"",""file"":""sample.txt""}");
            policy.BlockWeb = true;
            MustRefuse(() => run(true,missing));
            File.WriteAllText(Path.Combine(dir,"bad.exe"),"");
            MustRefuse(() => run(true,missing));
        }
        finally { Directory.Delete(dir,true); }
    }
}
