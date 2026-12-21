using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using System.Windows;
using System.Windows.Controls;

public partial class App
{
    static string Caption(string zh, string en) { return Languages.Text(zh, Strings.English ? en : zh); }
    static string OfflineHint() { return Caption("请在设置中关闭离线模式。", "Turn off offline mode in Settings."); }
    static string StartupFile { get { return Path.Combine(Workshop.Data, "startup.txt"); } }
    static readonly Version CurrentVersion = Assembly.GetExecutingAssembly().GetName().Version;
    static readonly string[] StartModes = { "online", "library", "offline" };
    bool preferencesOpen, started;
    int launchMode;

    void InitPreferences()
    {
        B("Preferences").Click += async delegate
        {
            if (busy || editing || preferencesOpen) { Status(Strings.T("请先等待当前操作结束。")); return; }
            await Preferences(false);
        };
        B("Lists").Click += delegate
        {
            StopWarm();
            try { OpenManifests(); }
            catch (Exception e) { ShowError(e); }
            finally { BeginWarm(); }
        };
    }

    async Task StartManager()
    {
        if (started) return;
        started = true;
        int saved = -1;
        try
        {
            if (File.Exists(StartupFile))
                saved = Array.IndexOf(StartModes, File.ReadAllText(StartupFile).Trim());
        }
        catch (Exception e) { ShowError(e); }
        if (saved < 0) { await Preferences(true); return; }
        SetStartup(saved);
        mode = launchMode == 0 ? "Online" : "Offline";
        await RestoreBrowse();
    }

    void SetStartup(int value)
    {
        bool previous = Workshop.Offline;
        launchMode = value;
        Workshop.Offline = value == 2;
        B("Retry").IsEnabled = B("LocalLink").IsEnabled = !Workshop.Offline;
        Get<TextBox>("Proxy").IsEnabled = !Workshop.Offline;
        var cache = Get<CheckBox>("OnlyCache");
        cache.IsEnabled = !Workshop.Offline;
        if (previous != Workshop.Offline) cache.IsChecked = Workshop.Offline;
        UpdateSettingsLabel();
        if (Workshop.Offline)
        {
            CancelScan();
            Workshop.Net.CancelPendingRequests();
        }
    }

    void UpdateSettingsLabel()
    {
        B("Preferences").Content = Workshop.Offline ? Caption("设置 · 离线", "Settings · Offline") : Strings.T("设置");
    }

    async Task Preferences(bool first)
    {
        StopWarm();
        preferencesOpen = true;
        bool offline = Workshop.Offline, english = Strings.English;
        string root = Workshop.Root, proxy = Text("Proxy");
        int next = launchMode;
        string route = "";
        try
        {
            do
            {
                route = "";
                var dialog = SettingsWindow(first, next, i => next = i, s => route = s);
                dialog.ShowDialog();
                if (route == "language") Get<ComboBox>("Language").SelectedIndex = Strings.English ? 0 : 1;
            } while (route == "language");
            if (route == "save")
            {
                File.WriteAllText(StartupFile, StartModes[next]);
                SetStartup(next);
            }
            else if (first) SetStartup(2);
        }
        catch (Exception ex)
        {
            if (first) SetStartup(2);
            ShowError(ex);
        }
        finally { preferencesOpen = false; }
        if (first || offline != Workshop.Offline)
            mode = launchMode == 0 ? "Online" : "Offline";
        if (first || offline != Workshop.Offline || english != Strings.English || root != Workshop.Root || proxy != Text("Proxy"))
            await Load(1);
        else BeginWarm();
        if (route == "security") OpenSecurity();
        if (route == "diagnostics") OpenDiagnostics();
        if (route == "data") OpenDataTools();
        if (route == "cache") await Center(true);
        if (route == "lists") B("Lists").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    Window SettingsWindow(bool first, int selectedMode, Action<int> choose, Action<string> navigate)
    {
        StackPanel body;
        TextBlock foot;
        var dialog = ToolWindow(first ? Caption("欢迎使用 WE Lite", "Welcome to WE Lite") :
            Caption("设置中心", "Settings"), out body, out foot);
        var footer = (DockPanel)foot.Parent;
        var close = (Button)footer.Children[0];
        if (first) close.Content = Caption("暂时离线", "Offline for now");
        foot.Text = "WE Lite  " + CurrentVersion.ToString(3) + "   ·   " + screen;

        var general = Section(body, Caption("界面与启动", "Appearance and startup"));
        var row = Buttons(general);
        ToolButton(row, Strings.English ? "简体中文" : "English", () => { navigate("language"); dialog.Close(); });
        var theme = new ComboBox { Width = 132, ItemsSource = Get<ComboBox>("Theme").ItemsSource,
            SelectedIndex = Index("Theme"), Margin = new Thickness(0, 6, 0, 0) };
        theme.SelectionChanged += delegate { Get<ComboBox>("Theme").SelectedIndex = theme.SelectedIndex; };
        row.Children.Add(theme);
        var startup = new ComboBox
        {
            ItemsSource = Strings.English ?
                new[] { "Start in Workshop", "Start in Library", "Offline only" } :
                new[] { "启动时打开创意工坊", "启动时打开本机壁纸", "完全离线使用" },
            SelectedIndex = selectedMode, Margin = new Thickness(0, 9, 0, 4)
        };
        general.Children.Add(startup);
        var warning = Note("", "#F3C38B");
        general.Children.Add(warning);

        var engine = Section(body, "Wallpaper Engine");
        var state = Note("");
        engine.Children.Add(state);
        Action inspect = () =>
        {
            var info = EngineSetup.Inspect(Workshop.Root);
            state.Text = !info.Installed ? Caption("未检测到完整安装。仍可浏览工坊。", "Installation not found. You can still browse.") :
                info.Version + "   ·   " + (info.Disabled && String.IsNullOrEmpty(info.Problem) ?
                Caption("独立模式", "Standalone") : Caption("请核对 Steam 集成", "Check Steam integration")) +
                "   ·   " + (info.BackupExists ? Caption("壁纸目录就绪", "Library ready") : Caption("缺少壁纸目录", "Library missing"));
        };
        inspect();
        var engineRow = Buttons(engine);
        ToolButton(engineRow, Caption("选择目录与配置", "Folder and integration"), () =>
        {
            StackPanel content;
            TextBlock note;
            var child = ToolWindow(Strings.T("Wallpaper Engine 设置"), out content, out note);
            child.Owner = dialog;
            EngineView(child, content, note);
            child.ShowDialog();
            inspect();
        });
        ToolButton(engineRow, Strings.T("重新检测"), inspect);

        var cmd = Section(body, "SteamCMD");
        var cmdStatus = Note(SteamBootstrap.State());
        cmd.Children.Add(cmdStatus);
        var cmdRow = Buttons(cmd);
        var install = ToolButton(cmdRow, Caption("配置 SteamCMD", "Set up SteamCMD"), () =>
        {
            ShowInstaller(dialog);
            cmdStatus.Text = SteamBootstrap.State();
        });
        install.Click += delegate { install.IsEnabled = !File.Exists(Workshop.Cmd); };
        ToolButton(cmdRow, Strings.T("设置 Steam 登录名"), () =>
        {
            var child = BuildLoginDialog(false);
            child.Owner = dialog;
            child.ShowDialog();
        });

        var net = Section(body, Caption("网络与更新", "Network and updates"));
        var automatic = new CheckBox { Content = Caption("启动时检查 GitHub 正式版（每天至多一次）", "Check GitHub releases at startup (once daily)"), IsChecked = AutoEnabled() };
        net.Children.Add(automatic);
        var proxy = new TextBox { Text = Text("Proxy"), ToolTip = Get<TextBox>("Proxy").ToolTip };
        net.Children.Add(Note(Caption("工坊 HTTP 代理（可选，仅本次使用）", "Workshop HTTP proxy (optional, session only)")));
        net.Children.Add(proxy);
        var report = Note(Caption("自动检查默认关闭，离线时跳过。不会自动安装。", "Automatic checks are opt-in, skipped offline and never install software."));
        var probes = Buttons(net);
        var check = ToolButton(probes, Caption("测试工坊连接", "Test Workshop"), () => {});
        var updates = ToolButton(probes, Caption("检查更新", "Check updates"), () => {});
        var releases = ToolButton(probes, "GitHub", () => Process.Start(ReleasePage));
        net.Children.Add(report);
        bool checking = false;
        Action permissions = () =>
        {
            bool allowed = !Workshop.Offline && startup.SelectedIndex != 2;
            automatic.IsEnabled = startup.SelectedIndex != 2;
            check.IsEnabled = updates.IsEnabled = allowed && !checking;
            releases.IsEnabled = proxy.IsEnabled = allowed;
            install.IsEnabled = allowed && !File.Exists(Workshop.Cmd);
            warning.Text = startup.SelectedIndex == 2 ? Caption("仅使用本机文件和缓存，不联网读取预览或下载。",
                "Local files and cache only. Online previews and downloads are disabled.") :
                Workshop.Offline ? Caption("保存后恢复联网。", "Save to enable online access.") :
                Caption("工坊会联网及自动补页。请先阅读 README 中的 Steam 自动化条款提示。",
                "Workshop browsing fetches pages automatically. Review Steam automation terms in the README first.");
        };
        startup.SelectionChanged += delegate { choose(startup.SelectedIndex); permissions(); };
        permissions();
        var cancel = new CancellationTokenSource();
        dialog.Closed += delegate { cancel.Cancel(); };
        Func<bool, Task> probe = async github =>
        {
            checking = true;
            permissions();
            report.Text = Caption("正在检查…", "Checking…");
            try { report.Text = await Probe(github, proxy.Text.Trim(), cancel.Token); }
            catch (Exception ex) { report.Text = github ? ex.GetBaseException().Message : Workshop.Explain(ex); }
            finally { checking = false; permissions(); }
        };
        check.Click += async delegate { await probe(false); };
        updates.Click += async delegate { await probe(true); };
        if (!first)
        {
            var tools = Section(body, Caption("本机数据", "Local data"));
            var actions = Buttons(tools);
            ToolButton(actions, Strings.T("安全中心"), () => { navigate("security"); dialog.Close(); });
            ToolButton(actions, Caption("数据与备份", "Data & backups"), () => { navigate("data"); dialog.Close(); });
            ToolButton(actions, Caption("诊断报告", "Diagnostics"), () => { navigate("diagnostics"); dialog.Close(); });
            foreach (var key in new[] { "cache", "lists" })
                ToolButton(actions, Strings.T(key == "cache" ? "缓存管理" : "壁纸清单"), () => { navigate(key); dialog.Close(); });
            ToolButton(actions, Caption("打开数据目录", "Open data folder"), () => OpenDir(Workshop.Data));
        }
        var apply = ToolButton(footer, first ? Caption("开始使用", "Get started") : Caption("保存", "Save"), () =>
        {
            if (proxy.IsEnabled)
            {
                using (Workshop.Client(proxy.Text.Trim())) { }
                Get<TextBox>("Proxy").Text = proxy.Text.Trim();
            }
            if (automatic.IsChecked == true || AutoEnabled())
                SaveFolderJson(UpdatePolicyFile, new UpdatePolicy { Enabled = automatic.IsChecked == true, Last = ReadPolicy().Last });
            navigate("save");
            dialog.Close();
        });
        footer.Children.Remove(apply);
        footer.Children.Insert(0, apply);
        DockPanel.SetDock(apply, Dock.Right);
        apply.Background = ColorOf("#65DECB");
        apply.Foreground = ColorOf("#102530");
        return dialog;
    }

    const string ReleasePage = "https://github.com/Astral1020/WE-Lite-Manager/releases";

    static Version PublishedVersion(Uri location)
    {
        Version version;
        const string prefix = ReleasePage + "/tag/v";
        if (location == null || !location.IsAbsoluteUri ||
            !location.AbsoluteUri.StartsWith(prefix, StringComparison.Ordinal) ||
            !Version.TryParse(location.AbsoluteUri.Substring(prefix.Length), out version))
            throw new InvalidDataException(Caption("无法解析版本号，请到 GitHub 查看。", "Unknown release tag. Check GitHub."));
        return version;
    }

    static async Task<string> Probe(bool github, string proxy, CancellationToken token)
    {
        if (Workshop.Offline) return OfflineHint();
        if (github)
        {
            var latest = await LatestRelease(token);
            return latest > CurrentVersion ?
                    Caption("发现新版本，请前往 GitHub 下载。", "New release on GitHub: ") + latest :
                    Caption("没有更新版本。当前公开版 ", "No newer release. Latest public version: ") + latest;
        }
        using (var client = Workshop.Client(proxy))
        using (var response = await client.GetAsync("https://steamcommunity.com/workshop/browse/?appid=431960", token))
        {
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync();
            return content.Contains("valve-ssr-data") ?
                Caption("已连接到创意工坊。", "Workshop reachable.") :
                Caption("已连接，但未识别到工坊数据。", "Connected, but Workshop data was not recognized.");
        }
    }
    void ShowInstaller(Window owner = null)
    {
        if (Workshop.Offline) { Status(OfflineHint()); return; }
        StackPanel body;
        TextBlock foot;
        var dialog = ToolWindow(Caption("配置 SteamCMD", "Set up SteamCMD"), out body, out foot);
        dialog.Height = Math.Min(440, SystemParameters.WorkArea.Height - 12);
        if (owner != null) dialog.Owner = owner;
        var cancelButton = (Button)((DockPanel)foot.Parent).Children[0];
        var box = Section(body, File.Exists(Workshop.Bootstrap) ?
            Caption("核验本地安装文件", "Verify local installer") : Caption("从 Valve 下载", "Download from Valve"));
        box.Children.Add(Note(File.Exists(Workshop.Bootstrap) ? Workshop.Bootstrap : SteamBootstrap.DownloadUrl));
        box.Children.Add(Note(Caption("核验 SHA-256 和 Valve 数字签名后，复制到本机数据目录。不会启动 SteamCMD 或登录账号。",
            "Checks SHA-256 and the Valve signature before copying to local app data. Does not start SteamCMD or sign in.")));
        box.Children.Add(Note(Workshop.Cmd));
        var row = Buttons(box);
        var action = ToolButton(row, Caption("核验并安装", "Verify and install"), () => {});
        ToolButton(row, Caption("官方说明", "Valve documentation"), () => Process.Start("https://developer.valvesoftware.com/wiki/SteamCMD"));
        CancellationTokenSource running = null;
        dialog.Closing += (s, e) => { if (running != null) { running.Cancel(); e.Cancel = true; } };
        action.Click += async delegate
        {
            if (running != null) return;
            running = new CancellationTokenSource();
            cancelButton.Content = Strings.T("取消");
            action.IsEnabled = false;
            bool ok = false;
            try
            {
                await SteamBootstrap.InstallAsync(new Progress<string>(text => foot.Text = text), running.Token);
                ok = true;
            }
            catch (OperationCanceledException) { foot.Text = Caption("安装已取消或超时。", "Setup canceled or timed out."); }
            catch (Exception ex) { foot.Text = ex.GetBaseException().Message; }
            finally { running.Dispose(); running = null; action.IsEnabled = true; cancelButton.Content = Strings.T("关闭"); }
            if (ok) dialog.Close();
        };
        dialog.ShowDialog();
    }
}
