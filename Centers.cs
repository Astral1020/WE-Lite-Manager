using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

public partial class App
{
    static readonly string standardEngine = Workshop.Root;
    void InitCenters(bool test)
    {
        if (!test && File.Exists(EngineSetup.PathSetting))
        {
            try
            {
                var saved = File.ReadAllText(EngineSetup.PathSetting).Trim();
                if (Path.IsPathRooted(saved))
                    Workshop.Root = saved;
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        B("CacheCenter").Click += async delegate
        {
            await Center(true);
        };
        B("EngineCenter").Click += async delegate
        {
            await Center(false);
        };
    }

    static TextBlock Note(string text, string color = "#B4C5DB", int size = 13)
    {
        return new TextBlock
        {
            Text = text,
            Foreground = ColorOf(color),
            FontSize = size,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 4)
        };
    }

    static StackPanel Section(StackPanel host, string title)
    {
        var panel = new StackPanel();
        host.Children.Add(new Border { Background = ColorOf("#1B2636"), Padding = new Thickness(15, 11, 15, 12), Margin = new Thickness(0, 0, 5, 10), CornerRadius = new CornerRadius(9), Child = panel });
        panel.Children.Add(Note(title, "#7FE3D1", 15));
        return panel;
    }

    static Button ToolButton(Panel row, string caption, Action action, bool enabled = true)
    {
        var b = new Button
        {
            Content = caption,
            IsEnabled = enabled,
            Margin = new Thickness(0, 6, 7, 0),
            Padding = new Thickness(12, 7, 12, 7)
        };
        b.Click += delegate
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        };
        row.Children.Add(b);
        return b;
    }

    static WrapPanel Buttons(StackPanel host)
    {
        var row = new WrapPanel();
        host.Children.Add(row);
        return row;
    }

    static void OpenDir(string dir)
    {
        if (!Directory.Exists(dir))
            throw new IOException(Strings.T("未找到目录，请重新检测。"));
        Process.Start("explorer.exe", "\"" + dir + "\"");
    }

    static bool Confirm(Window parent, string prompt)
    {
        return MessageBox.Show(parent, prompt, parent.Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    Window ToolWindow(string title, out StackPanel body, out TextBlock foot)
    {
        var dialog = new Window
        {
            Title = title,
            Width = Math.Min(640, SystemParameters.WorkArea.Width - 16),
            Height = Math.Min(728, SystemParameters.WorkArea.Height - 18),
            MinWidth = 420,
            MinHeight = 370,
            Background = ColorOf("#10151E"),
            Foreground = ColorOf("#EDF2FB"),
            FontFamily = win.FontFamily,
            FontSize = 13,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            UseLayoutRounding = true
        };
        if (win.IsVisible)
            dialog.Owner = win;
        foreach (Type type in new[]
        {
            typeof(Button), typeof(Slider), typeof(ComboBox), typeof(ComboBoxItem), typeof(CheckBox), typeof(TextBox),
            typeof(System.Windows.Controls.Primitives.ScrollBar)
        }

        )
            dialog.Resources[type] = win.Resources[type];
        var dock = new DockPanel
        {
            Margin = new Thickness(19, 16, 12, 14)
        };
        dialog.Content = dock;
        var head = Note(title, "#F2F6FF", 20);
        head.Margin = new Thickness(0, 0, 0, 12);
        head.FontWeight = FontWeights.SemiBold;
        DockPanel.SetDock(head, Dock.Top);
        dock.Children.Add(head);
        var footer = new DockPanel
        {
            Margin = new Thickness(0, 6, 6, 0)
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        dock.Children.Add(footer);
        var close = ToolButton(footer, Strings.T("关闭"), () => dialog.Close());
        DockPanel.SetDock(close, Dock.Right);
        foot = Note("");
        foot.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(foot);
        body = new StackPanel();
        dock.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        return dialog;
    }

    async Task Center(bool cache)
    {
        if (editing)
            return;
        if (busy)
        {
            Status(Strings.T("请等当前下载或导入完成后再管理。"));
            return;
        }

        StopWarm();
        int go = -1;
        string original = Workshop.Root;
        try
        {
            StackPanel body;
            TextBlock foot;
            var dialog = ToolWindow(cache ? Strings.T("缓存管理") : Strings.T("Wallpaper Engine 设置"), out body, out foot);
            if (cache)
            {
                dialog.Loaded += async delegate
                {
                    await CacheView(dialog, body, foot, index =>
                    {
                        go = index;
                        dialog.Close();
                    });
                };
            }
            else
                EngineView(dialog, body, foot);
            dialog.ShowDialog();
            if (go >= 0)
            {
                mode = "Offline";
                settingView = true;
                suppressFit = true;
                Get<TextBox>("Query").Clear();
                Get<ComboBox>("LocalSource").SelectedIndex = go;
                Get<ComboBox>("LocalType").SelectedIndex = Get<ComboBox>("FitFilter").SelectedIndex = 0;
                settingView = suppressFit = false;
                await Load(1);
            }
            else if (mode == "Offline" || !EngineSetup.SameRoot(original, Workshop.Root))
                await Load(1);
            else
                BeginWarm();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    void EngineView(Window dialog, StackPanel body, TextBlock foot)
    {
        body.Children.Clear();
        var state = EngineSetup.Inspect(Workshop.Root);
        Action refresh = () => EngineView(dialog, body, foot);
        var install = Section(body, state.Installed ? Strings.T("已检测到程序文件  ·  ") + state.Version : Strings.T("未找到完整程序文件"));
        install.Children.Add(Note(state.Root, "#E7F0FA"));
        var current = state.Processes.FirstOrDefault(p => p != "" && EngineSetup.SameRoot(Path.GetDirectoryName(p), state.Root));
        string running = current != null ? Strings.T("当前目录的 WE 正在运行") : state.Processes.Length == 0 ? Strings.T("未检测到运行中的 WE") : Strings.T("发现其他路径或无法读取路径的 WE 进程");
        install.Children.Add(Note(running + "   ·   " + (state.BackupExists ? Strings.T("壁纸目录已就绪") : Strings.T("缺少 projects\\backup"))));
        var row = Buttons(install);
        Action<string> choose = path =>
        {
            if (!Confirm(dialog, Strings.T("将管理器的 WE 路径切换至以下目录？\n") + path + Strings.T("\n不会搬移程序或壁纸。")))
                return;
            EngineSetup.SelectRoot(path);
            refresh();
        };
        ToolButton(row, Strings.T("选择目录"), () =>
        {
            using (var picker = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = Strings.T("选择 Wallpaper Engine 根目录"),
                SelectedPath = state.Root,
                ShowNewFolderButton = false
            }

            )
            {
                if (picker.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    choose(picker.SelectedPath);
            }
        });
        ToolButton(row, Strings.T("打开目录"), () => OpenDir(state.Root), Directory.Exists(state.Root));
        ToolButton(row, Strings.T("重新检测"), refresh);
        if (!EngineSetup.SameRoot(standardEngine, state.Root))
            ToolButton(row, Strings.T("默认目录"), () => choose(standardEngine));
        if (!state.BackupExists && state.Installed)
            ToolButton(row, Strings.T("创建壁纸目录"), () =>
            {
                EngineSetup.CreateBackup(state.Root);
                refresh();
            });
        var alternatives = state.Processes.Where(p => p != "").Select(p => Path.GetDirectoryName(p)).Concat(EngineSetup.Libraries().Select(p => Path.Combine(p, "common", "wallpaper_engine")));
        foreach (var path in alternatives.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!EngineSetup.SameRoot(path, state.Root) && Directory.Exists(path))
            {
                install.Children.Add(Note(path));
                ToolButton(Buttons(install), Strings.T("使用这个目录"), () => choose(path));
            }
        }

        var flag = Section(body, !state.Installed ? Strings.T("独立模式  ·  未确认") : state.Problem != null ? Strings.T("独立模式  ·  需要检查") : state.Disabled ? Strings.T("独立模式  ·  已配置") : state.AnyMarker ? Strings.T("独立模式  ·  标记不一致") : Strings.T("独立模式  ·  未配置"));
        foreach (string path in state.Markers)
            flag.Children.Add(Note((File.Exists(path) ? Strings.T("已存在    ") : Strings.T("未检测到    ")) + path.Substring(state.Root.TrimEnd('\\').Length + 1), "#DEE8F5"));
        flag.Children.Add(Note(state.Problem ?? Strings.T("启用后，WE 不再连接 Steam 创意工坊。管理器仍可使用 SteamCMD 单独下载。更改后请完全退出并重新启动 WE。")));
        var switches = Buttons(flag);
        Action<bool> change = enable =>
        {
            string prompt = enable ? Strings.T("创建缺失的空白 nosteam.txt 标记，禁用 WE 的 Steam 集成？") : Strings.T("将 nosteam.txt 改名为 nosteam.txt.we-lite-off，允许 WE 再次连接 Steam？\n如 Steam 已安装此应用，可能触发订阅下载。");
            if (!Confirm(dialog, prompt + "\n\n" + state.Root))
                return;
            EngineSetup.SetOffline(state.Root, enable);
            refresh();
            foot.Text = Strings.T("标记已复核。请重新启动 WE 后检查实际效果。");
        };
        bool valid = state.Installed && state.Problem == null;
        ToolButton(switches, Strings.T("启用或补齐标记"), () => change(true), valid && !state.Disabled);
        ToolButton(switches, Strings.T("恢复 Steam 集成"), () => change(false), valid && state.AnyMarker);
        var steam = Section(body, Strings.T("Steam 安装记录"));
        steam.Children.Add(Note(state.Manifest == null ? Strings.T("已知 Steam 库中未找到 appmanifest_431960.acf。") : Strings.T("检测到安装记录：") + state.Manifest));
        steam.Children.Add(Note(Strings.T("nosteam.txt 只控制 WE 本身，不能阻止 Steam 客户端下载它所管理的订阅。"), "#EEC58C"));
        foot.Text = Strings.T("此页只检查本机文件与进程，不会安装或卸载软件。");
    }
}
