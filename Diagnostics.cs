using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

public partial class App
{
    bool diagnosticsTest;

    void InitDiagnostics(bool test)
    {
        diagnosticsTest = test;
    }

    void OpenDiagnostics()
    {
        DiagnosticWindow(DiagnosticText(), diagnosticsTest).ShowDialog();
    }

    static string NumericSetting(string key, string name)
    {
        try
        {
            int value;
            if (Int32.TryParse(Convert.ToString(Registry.GetValue(key, name, null)), out value) && value > 0)
                return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (Exception) { }
        return "unknown";
    }

    static string LocalComponent(string path, bool folder = false)
    {
        try
        {
            if (String.IsNullOrEmpty(path) || path.Length < 3 || path[1] != ':' || path[2] != '\\')
                return "unknown";
            var drive = new DriveInfo(Path.GetPathRoot(path));
            if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable)
                return "unknown";
            LocalStore.CheckPath(folder ? path : Path.GetDirectoryName(path));
            return (folder ? Directory.Exists(path) : File.Exists(path)) ? "present" : "not-detected";
        }
        catch (Exception) { return "unknown"; }
    }

    // Build from fixed keys and constrained values. Never include raw settings, paths, logs or exceptions.
    string DiagnosticText()
    {
        const string machine = @"HKEY_LOCAL_MACHINE\SOFTWARE\";
        var source = PresentationSource.FromVisual(win);
        string scale = source == null || source.CompositionTarget == null ? "unknown" :
            (int)Math.Round(source.CompositionTarget.TransformToDevice.M11 * 100) + "%";
        return String.Join(Environment.NewLine, new[] {
            "WE-Lite=" + typeof(App).Assembly.GetName().Version,
            "WindowsBuild=" + NumericSetting(machine + @"Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber"),
            "FrameworkRelease=" + NumericSetting(machine + @"Microsoft\NET Framework Setup\NDP\v4\Full", "Release"),
            "Process=" + (Environment.Is64BitProcess ? "x64" : "x86"),
            "Language=" + (Languages.Index > 1 ? "pack" : Strings.English ? "en" : "zh"),
            "Theme=" + (Appearance.Theme == "light" ? "light" : Appearance.Theme == "system" ? "system" : "dark"),
            "Scale=" + scale,
            "TargetPixels=" + (screen == null || screen.Width == 0 ? "unknown" : screen.Width + "x" + screen.Height),
            "Browsing=" + (Workshop.Offline ? "offline" : On("OnlyCache") ? "cached" : "online"),
            "WorkshopProxy=" + (Text("Proxy").Length == 0 ? "system" : "custom"),
            "WE64=" + LocalComponent(Path.Combine(Workshop.Root, "wallpaper64.exe")),
            "WE32=" + LocalComponent(Path.Combine(Workshop.Root, "wallpaper32.exe")),
            "WEUI=" + LocalComponent(Path.Combine(Workshop.Root, "bin", "wallpaperui.exe")),
            "Library=" + LocalComponent(Workshop.Backup, true),
            "NoSteamMarker=" + LocalComponent(Path.Combine(Workshop.Root, "bin", "nosteam.txt")),
            "SteamCMDBootstrap=" + LocalComponent(Workshop.Bootstrap),
            "SteamCMD=" + LocalComponent(Workshop.Cmd)
        });
    }

    Window DiagnosticWindow(string report, bool test)
    {
        StackPanel body;
        TextBlock foot;
        var dialog = ToolWindow(Caption("脱敏诊断报告", "Redacted diagnostics"), out body, out foot);
        body.Children.Add(Note(Caption("仅在本机生成。报告包含版本、显示和网络模式、组件文件检测结果。请先检查下方全文，再决定是否分享。",
            "Generated locally. Review the versions, display and network modes and component checks below before sharing.")));
        var row = Buttons(body);
        ToolButton(row, Caption("复制报告", "Copy report"), () => {
            Clipboard.SetText(report);
            foot.Text = Caption("已复制到剪贴板。", "Copied to clipboard.");
        }, !test);
        ToolButton(row, Caption("保存为文本", "Save text"), () => {
            var picker = new SaveFileDialog { FileName = "WE-Lite-diagnostics.txt", DefaultExt = ".txt",
                Filter = "Text (*.txt)|*.txt", OverwritePrompt = true };
            if (picker.ShowDialog(dialog) != true) return;
            File.WriteAllText(picker.FileName, report, new UTF8Encoding(false));
            foot.Text = Caption("已保存到所选文件。", "Saved to the selected file.");
        }, !test);
        var panel = Section(body, Caption("报告全文", "Full report"));
        var preview = Note(report, "#EDF2FB");
        preview.FontFamily = new System.Windows.Media.FontFamily("Consolas");
        panel.Children.Add(preview);
        body.Children.Add(Note(Caption("未检测到文件时请检查目录和访问权限。此报告不测试网络连接，也不验证登录状态。",
            "For missing files check folders and permissions. This report does not test connectivity or verify sign-in.")));
        foot.Text = Caption("未包含账号、路径、代理地址、作品或日志。", "No account, path, proxy address, items or logs.");
        return dialog;
    }
}
