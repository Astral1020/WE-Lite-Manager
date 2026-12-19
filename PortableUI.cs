using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;

public partial class App
{
    bool portableTest;

    void InitPortable(bool test)
    {
        portableTest = test;
    }

    Portable.Settings CurrentSettings()
    {
        return new Portable.Settings {
            Version = 1,
            Language = Languages.Id, Theme = Appearance.Theme,
            Width = ranking.Width, Weights = ranking.Weights, Sort = ranking.Sort
        };
    }

    void OpenDataTools()
    {
        DataWindow().ShowDialog();
    }

    Window DataWindow()
    {
        StackPanel body;
        TextBlock foot;
        var dialog = ToolWindow(Caption("数据与备份", "Data and backups"), out body, out foot);
        var mode = Section(body, Portable.Active ? Caption("便携模式", "Portable mode") : Caption("标准模式", "Standard mode"));
        mode.Children.Add(Note(portableTest ? @"%LOCALAPPDATA%\WE Lite Manager" : Workshop.Data));
        mode.Children.Add(Note(Caption("退出程序后，在 WE-Lite.exe 旁新建空文件 portable.flag，下次启动将使用同目录的 Data 文件夹。移除标志文件后恢复标准模式。切换前请先导出设置。",
            "Exit and create an empty portable.flag next to WE-Lite.exe to use the adjacent Data folder. Remove the flag to return to standard mode. Export settings before switching.")));
        mode.Children.Add(Note(Caption("数据目录可能包含 SteamCMD 会话和私人信息。请勿公开或分享该目录。壁纸仍由 Wallpaper Engine 管理。",
            "The data folder may contain SteamCMD sessions and private information. Keep it private. Wallpapers remain in Wallpaper Engine."), "#FFD08A"));
        ToolButton(Buttons(mode), Caption("打开数据目录", "Open data folder"), () => OpenDir(Workshop.Data));

        var options = Section(body, Caption("迁移显示设置", "Transfer display settings"));
        options.Children.Add(Note(Caption("仅包含界面语言、主题、卡片大小、推荐排序和权重。不含账号、收藏、历史、路径、壁纸和下载队列。",
            "Includes language, theme, card size, ranking order and weights. Excludes accounts, favorites, history, paths, wallpapers and downloads.")));
        string previous = Path.Combine(Workshop.Data, Portable.Previous);
        string pending = Path.Combine(Workshop.Data, Portable.Pending);
        string staged = Caption("已安排下次启动时恢复设置。", "Settings will be restored on next launch.");
        if (File.Exists(pending)) foot.Text = staged;
        Action<string> stage = path => {
            var data = Portable.Read(path);
            if (Confirm(dialog, Caption("下次启动时应用这些设置？将保留导入前的显示设置，替换待处理的恢复请求。",
                "Apply on next launch? Current display settings will be backed up. Any pending restore will be replaced.")))
            {
                Portable.Stage(Workshop.Data, data);
                foot.Text = staged;
            }
        };
        var row = Buttons(options);
        ToolButton(row, Caption("导出设置", "Export settings"), () => {
            var picker = new Microsoft.Win32.SaveFileDialog {
                FileName = "WE-Lite-settings-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json",
                Filter = "JSON (*.json)|*.json", DefaultExt = ".json"
            };
            if (picker.ShowDialog(dialog) != true) return;
            if (File.Exists(picker.FileName)) { foot.Text = Caption("请选择新文件名。", "Choose a new file name."); return; }
            var json = CurrentSettings().Json();
            using (var writer = new StreamWriter(new FileStream(picker.FileName, FileMode.CreateNew, FileAccess.Write)))
                writer.Write(json);
            foot.Text = Caption("已导出显示设置。", "Display settings exported.");
        }, !portableTest);
        ToolButton(row, Caption("导入设置", "Import settings"), () => {
            var picker = new Microsoft.Win32.OpenFileDialog { Filter = "JSON (*.json)|*.json" };
            if (picker.ShowDialog(dialog) == true) stage(picker.FileName);
        }, !portableTest);
        ToolButton(row, Caption("恢复导入前设置", "Undo last import"), () => stage(previous), !portableTest && File.Exists(previous));
        return dialog;
    }
}
