using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

public partial class App
{
    void InitDownloads()
    {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("WE-Lite.ico"))
        {
            var icons = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var logo = icons.Frames.OrderByDescending(x => x.PixelWidth).First();
            win.Icon = logo;
            Get<Image>("Brand").Source = logo;
        }
        B("Downloads").Click += delegate { ShowDownloads(); };
        B("QueueSelected").Click += delegate { QueueItems(downloadPicks.Where(p => p.Value.IsChecked == true).Select(p => p.Key).ToList()); };
    }

    readonly Dictionary<Wall, CheckBox> downloadPicks = new Dictionary<Wall, CheckBox>();

    void ClearDownloadPicks()
    {
        downloadPicks.Clear();
        B("QueueSelected").Visibility = Visibility.Collapsed;
    }

    void MakeDownloadPick(Grid cover, Wall item)
    {
        if (Workshop.Offline || item.Project != null || !Workshop.Valid(item.Id) || Workshop.Has(item.Id)) return;
        var box = new CheckBox
        {
            ToolTip = Caption("勾选后批量加入下载队列", "Select to queue multiple downloads"),
            Margin = new Thickness(7, 7, 0, 7),
            IsEnabled = !Pending(item.Id)
        };
        downloadPicks[item] = box;
        box.Checked += delegate { UpdatePickCount(); };
        box.Unchecked += delegate { UpdatePickCount(); };
        cover.Children.Add(new Border { Child = box, Background = ColorOf("#E5101824"),
            Margin = new Thickness(6), CornerRadius = new CornerRadius(5),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top });
    }

    void UpdatePickCount()
    {
        var count = downloadPicks.Values.Count(box => box.IsChecked == true);
        B("QueueSelected").Content = Caption("下载所选 · ", "Queue selected · ") + count;
        B("QueueSelected").Visibility = Visible(count != 0);
    }

    string QueueSummary()
    {
        return Caption("等待 ", "Waiting ") + jobs.Count(j => j.State == Stage.Waiting) +
            Caption("    已完成 ", "    Done ") + jobs.Count(j => j.State == Stage.Done) +
            Caption("    失败 ", "    Failed ") + jobs.Count(j => j.State == Stage.Failed) +
            Caption("    已取消 ", "    Canceled ") + jobs.Count(j => j.State == Stage.Canceled);
    }

    static string StageTitle(Job job)
    {
        if (job.CancelRequested && job.Active) return Caption("取消中", "Canceling");
        switch (job.State)
        {
            case Stage.Preparing: return Caption("检查磁盘与文件", "Checking space and files");
            case Stage.Steam: return Caption("SteamCMD 运行中", "SteamCMD running");
            case Stage.Scanning: return Caption("正在扫描", "Scanning");
            case Stage.Importing: return Caption("正在核验并导入", "Verifying and importing");
            case Stage.Failed: return Caption("失败", "Failed");
            case Stage.Skipped: return Caption("已跳过", "Skipped");
            case Stage.Done: return Caption("已导入", "Imported");
            case Stage.Canceled: return Caption("已取消", "Canceled");
            default: return Caption("等待下载", "Waiting");
        }
    }

    void ShowDownloads()
    {
        if (refreshDownloads != null) return;
        try { DownloadWindow().ShowDialog(); }
        catch (Exception ex) { ShowError(ex); }
        finally { refreshDownloads = refreshReading = null; }
    }

    Window DownloadWindow()
    {
        StackPanel body;
        TextBlock foot;
        var dialog = ToolWindow(Strings.T("下载队列"), out body, out foot);
        foot.Text = Caption("关闭此窗口不影响下载。记录仅在本次运行保留。",
            "Closing this panel keeps downloads running. History is session-only.");
        int pageIndex = 0;
        const int limit = 8;
        refreshDownloads = delegate
        {
            body.Children.Clear();
            refreshReading = null;
            var header = Section(body, QueueSummary());
            var waiting = jobs.Where(j => j.State == Stage.Waiting).ToArray();
            var actions = Buttons(header);
            ToolButton(actions, paused ? Caption("继续队列", "Resume queue") : Caption("本项完成后暂停", "Pause after item"), () =>
            {
                TogglePause();
            }, waiting.Length > 0);
            ToolButton(actions, Caption("取消等待项", "Cancel waiting"), () =>
            {
                if (!Confirm(dialog, Caption("取消所有等待项？当前任务将继续。", "Cancel waiting items? The current task will continue."))) return;
                foreach (var item in waiting.Where(j => j.State == Stage.Waiting)) item.State = Stage.Canceled;
                paused = false;
                NotifyQueue();
            }, waiting.Length > 0);
            ToolButton(actions, Caption("重试失败项", "Retry failed"), () =>
                QueueItems(jobs.Where(j => !j.Update && j.State == Stage.Failed).Select(j => j.Item)),
                !Workshop.Offline && jobs.Any(j => !j.Update && j.State == Stage.Failed));
            ToolButton(actions, Caption("清除记录", "Clear history"), () =>
            {
                jobs.RemoveAll(j => !j.Active);
                NotifyQueue();
            }, jobs.Any(j => !j.Active));
            if (queueWarning)
                header.Children.Add(Note(Caption("队列保存不可用，请检查 queue.json。", "Queue storage unavailable. Check queue.json."), "#FFD08A"));
            if (paused)
                header.Children.Add(Note(Caption("等待项已暂停。连续失败三次也会暂停队列。", "Queue paused. Three consecutive failures also pause it."), "#FFD08A"));
            if (jobs.Count == 0)
                header.Children.Add(Note(Caption("勾选工坊或收藏卡片右上角后，点击「下载所选」。也可从清单加入，或直接搜索作品 ID。",
                    "Check cards in Workshop or Favorites, then click Queue selected. You can also add from Lists or search by ID.")));

            var running = currentJob;
            if (running != null && running.Active)
            {
                var panel = Section(body, StageTitle(running));
                panel.Children.Add(Note(running.Item.Id + "   " + running.Item.Title, "#EDF2FB", 14));
                var progress = new ProgressBar { Minimum = 0, Maximum = 100, Height = 7,
                    Foreground = ColorOf("#65DECB"), Background = ColorOf("#344258"),
                    BorderThickness = new Thickness(0), Margin = new Thickness(0, 8, 0, 5) };
                panel.Children.Add(progress);
                var label = Note("");
                panel.Children.Add(label);
                refreshReading = delegate
                {
                    progress.IsIndeterminate = !running.Percent.HasValue;
                    progress.Value = running.Percent ?? 0;
                    label.Text = running.Detail;
                };
                refreshReading();
                ToolButton(Buttons(panel), Caption("取消当前任务", "Cancel task"), () =>
                {
                    if (Confirm(dialog, Caption("停止本任务启动的 SteamCMD？可能留下部分缓存，后续任务仍会继续。",
                        "Stop this task's SteamCMD process? Partial files may remain. Other tasks will continue.")))
                        Cancel(running);
                }, running.CanCancel);
            }

            var rows = waiting.Concat(jobs.Where(j => !j.Active).Reverse()).ToList();
            pageIndex = Math.Min(pageIndex, Math.Max(0, (rows.Count - 1) / limit));
            if (rows.Count > limit)
            {
                var pager = Buttons(header);
                ToolButton(pager, Strings.T("‹   上一页"), () => { pageIndex--; refreshDownloads(); }, pageIndex > 0);
                ToolButton(pager, Strings.T("下一页   ›"), () => { pageIndex++; refreshDownloads(); }, (pageIndex + 1) * limit < rows.Count);
                pager.Children.Add(Note((pageIndex + 1) + " / " + ((rows.Count + limit - 1) / limit)));
            }
            foreach (var job in rows.Skip(pageIndex * limit).Take(limit))
            {
                var item = Section(body, (job.Update ? Caption("更新 · ", "Update · ") : "") + job.Item.Title);
                item.Children.Add(Note(StageTitle(job) + "   ·   " + job.Item.Id + "   ·   " +
                    (job.Item.Bytes > 0 ? LocalStore.Format(job.Item.Bytes) : Caption("大小未知", "Size unknown"))));
                if (job.Detail != "") item.Children.Add(Note(job.Detail, job.State == Stage.Failed ? "#FFBCB5" : "#B4C5DB"));
                if (job.Retryable)
                    ToolButton(Buttons(item), Caption("重新加入", "Retry"), () => { if (job.Update) RequestUpdate(job.Item); else QueueItems(new[] { job.Item }); }, !Workshop.Offline && (!job.Update || !busy));
                else if (job.CanCancel)
                    ToolButton(Buttons(item), Strings.T("取消"), () => Cancel(job));
            }
        };
        refreshDownloads();
        return dialog;
    }
}
