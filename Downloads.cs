using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;


public partial class App
{
    enum Stage { Waiting, Preparing, Steam, Scanning, Importing, Done, Failed, Canceled, Skipped }

    sealed class Job
    {
        internal Wall Item;
        internal Stage State;
        internal string Detail = "";
        internal double? Percent;
        internal bool CancelRequested, Update;
        internal Process Child;
        internal bool Active { get { return State == Stage.Waiting || State == Stage.Preparing || State == Stage.Steam || State == Stage.Scanning || State == Stage.Importing; } }
        internal bool Retryable { get { return State == Stage.Failed || State == Stage.Canceled; } }
        internal bool CanCancel { get { return Active && !CancelRequested && State != Stage.Importing && State != Stage.Scanning; } }
    }

    readonly List<Job> jobs = new List<Job>();
    Job currentJob;
    bool paused;
    Action refreshDownloads;
    Action refreshReading;
    async void StartQueue()
    {
        try { await RunQueue(Transfer); }
        catch (Exception ex) { ShowError(ex); }
    }

    bool Pending(string id)
    {
        return jobs.Any(j => j.Active && j.Item.Id == id);
    }

    List<Wall> MissingJobs(IEnumerable<Wall> items)
    {
        var seen = new HashSet<string>(jobs.Where(j => j.Active).Select(j => j.Item.Id));
        return items.Where(w => w != null && Workshop.Valid(w.Id) && seen.Add(w.Id) && !Workshop.Has(w.Id)).ToList();
    }

    void QueueItems(IEnumerable<Wall> items)
    {
        try
        {
            if (Workshop.Offline) { Status(OfflineHint()); return; }
            if (editing || preferencesOpen) { Status(Strings.T("请先等待当前操作结束。")); return; }
            var batch = MissingJobs(items);
            if (batch.Count == 0)
            {
                Status(Caption("作品已在本机或队列中。", "Already in the library or queue."));
                return;
            }
            if (!Directory.Exists(Workshop.Backup))
                throw new IOException(Caption("未找到壁纸库。请在 WE 设置中选择安装目录并创建壁纸目录。", "Select an installation and create the library in WE settings."));
            if (!File.Exists(Workshop.Cmd)) ShowInstaller();
            if (!File.Exists(Workshop.Cmd)) return;
            if (!ValidName(loginName) && BuildLoginDialog(true).ShowDialog() != true) return;
            var names = batch.Take(5).Select(w => w.Id + "  " + ShortTitle(w));
            int unknown = batch.Count(w => w.Bytes <= 0);
            var prompt = Caption("依次下载并导入 ", "Download and import ") + batch.Count +
                Caption(" 项？已知大小约 ", " items? Known size ~") +
                LocalStore.Format(batch.Sum(w => Math.Max(0L, w.Bytes))) +
                (unknown == 0 ? "" : Caption("，大小未知 ", ", unknown sizes: ") + unknown) +
                "\n\n" + String.Join("\n", names) + (batch.Count > 5 ? "\n…" : "") +
                Caption("\n\n导入前执行安全中心所选策略。只在 SteamCMD 窗口登录，可能需要重新登录桌面 Steam。导入成功后清理本次缓存，不更改订阅。",
                    "\n\nThe selected security policy applies before import. Sign in only in the SteamCMD window. You may need to sign back into Steam. Imported downloads are cleared from the cache. Subscriptions stay unchanged.");
            if (MessageBox.Show(prompt, Strings.T("确认下载"), MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
            Enqueue(MissingJobs(batch));
            if (!busy && !paused && jobs.Any(j => j.Active)) StartQueue();
            if (refreshDownloads == null && jobs.Any(j => j.Active)) ShowDownloads();
        }
        catch (Exception e) { ShowError(e); }
    }

    static string ShortTitle(Wall w)
    {
        string title = (w.Title ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();
        return title.Length > 72 ? title.Substring(0, 71) + "…" : title;
    }

    void Enqueue(List<Wall> batch)
    {
        var ids = new HashSet<string>(batch.Select(w => w.Id));
        jobs.RemoveAll(j => !j.Active && ids.Contains(j.Item.Id));
        jobs.AddRange(batch.Select(item => new Job { Item = new Wall {
            Id = item.Id, Title = ShortTitle(item), Bytes = Math.Max(0L, item.Bytes) } }));
        NotifyQueue();
    }

    void NotifyQueue()
    {
        PersistJobs();
        int count = jobs.Count(j => j.Active);
        if (!busy && count == 0) paused = false;
        B("Downloads").Content = Strings.T("下载队列") + (count == 0 ? (jobs.Any(j => j.State == Stage.Failed) ? "  !" : "") : "  " + count);
        B("Downloads").ToolTip = currentJob != null && currentJob.Active ? currentJob.Item.Title : QueueSummary();
        B("Account").IsEnabled = !busy;
        foreach (var pick in downloadPicks)
        {
            pick.Value.IsEnabled = !Pending(pick.Key.Id) && !Workshop.Has(pick.Key.Id);
            if (!pick.Value.IsEnabled) pick.Value.IsChecked = false;
        }
        UpdateMarks();
        if (selected != null) Select(selected, active);
        if (refreshDownloads != null) refreshDownloads();
    }

    void SetStage(Job job, Stage state, string detail = "")
    {
        job.State = state;
        job.Detail = detail;
        job.Percent = null;
        NotifyQueue();
    }

    async Task RunQueue(Func<Job, Task<string>> transfer)
    {
        if (busy) return;
        busy = true;
        int failures = 0;
        try
        {
            while (jobs.Any(j => j.State == Stage.Waiting))
            {
                if (paused) { await Task.Delay(200); continue; }
                var job = jobs.First(j => j.State == Stage.Waiting);
                currentJob = job;
                try
                {
                    if (!job.Update && Workshop.Has(job.Item.Id))
                    {
                        SetStage(job, Stage.Skipped, Strings.T("已经导入"));
                        continue;
                    }
                    SetStage(job, Stage.Preparing);
                    var result = await WithRetry(job, transfer);
                    SetStage(job, job.CancelRequested ? Stage.Canceled : Stage.Done, result);
                    failures = 0;
                }
                catch (Exception e)
                {
                    if (job.CancelRequested)
                        SetStage(job, Stage.Canceled, Caption("可能保留部分下载文件。", "Partial files may remain."));
                    else
                    {
                        if (++failures >= 3 && jobs.Any(j => j.State == Stage.Waiting)) paused = true;
                        SetStage(job, Stage.Failed, e.Message);
                    }
                }
                finally { currentJob = null; }
            }
        }
        finally
        {
            busy = paused = false;
            NotifyQueue();
            Status(QueueSummary());
        }
        if (mode == "Offline" && !editing) await Load(page);
    }

    static void CheckCanceled(Job job)
    {
        if (job.CancelRequested) throw new OperationCanceledException();
    }

    void Cancel(Job job)
    {
        if (!job.CanCancel) return;
        if (job.State == Stage.Waiting) { SetStage(job, Stage.Canceled); return; }
        // Only the process handle returned by this task is eligible for cancellation.
        var process = job.Child;
        if (process != null && !process.HasExited)
        {
            try { process.Kill(); }
            catch (InvalidOperationException) { if (!process.HasExited) throw; }
        }
        job.CancelRequested = true;
        NotifyQueue();
    }

    async Task<string> Transfer(Job job)
    {
        var id = job.Item.Id;
        var dir = Path.GetDirectoryName(Workshop.Cmd);
        if (Workshop.Offline || !ValidName(loginName) || !Workshop.Valid(id))
            throw new InvalidOperationException(Caption("请检查网络模式、账号与作品 ID。", "Check network mode, login and item ID."));
        if (WallpaperScanner.BlockWeb) await CheckDownloadType(id);
        CheckCanceled(job);
        LocalStore.CheckPath(dir);
        using (var claim = new FileStream(Path.Combine(dir, "we-lite.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            await Task.Run(() =>
            {
                if (!Directory.Exists(Workshop.Backup)) throw new IOException(Strings.T("未找到壁纸库或下载目录。"));
                DownloadMeter.CheckSpace(job.Item.Bytes);
                Workshop.Prepare();
            });
            CheckCanceled(job);
            var source = Path.Combine(LocalStore.Cache, id);
            LocalStore.CheckPath(source);
            if (Directory.Exists(source))
                Directory.Move(source, Path.Combine(dir, "previous-" + id + "-" + Guid.NewGuid().ToString("N")));

            var meter = new DownloadMeter(id, job.Item.Bytes);
            var info = new ProcessStartInfo(Workshop.Cmd, "+login " + loginName + " +workshop_download_item 431960 " + id + " validate +quit")
            {
                WorkingDirectory = dir,
                UseShellExecute = true
            };
            var trace = new TransferLog(dir);
            using (var child = Process.Start(info))
            {
                if (child == null) throw new IOException(Caption("SteamCMD 未启动。", "SteamCMD did not start."));
                job.Child = child;
                try
                {
                    SetStage(job, Stage.Steam, Strings.T("等待 SteamCMD 登录与下载…"));
                    var exit = Task.Run(() => child.WaitForExit());
                    while (await Task.WhenAny(exit, Task.Delay(1800)) != exit)
                    {
                        if (job.CancelRequested) continue;
                        var detail = await Task.Run(() => meter.Sample());
                        job.Detail = detail;
                        job.Percent = meter.Percent;
                        B("Downloads").ToolTip = job.Item.Title + "\n" + detail;
                        if (refreshReading != null) refreshReading();
                    }
                    await exit;
                    CheckCanceled(job);
                    if (child.ExitCode != 0 || !File.Exists(Path.Combine(source, "project.json")))
                        throw trace.Failure();
                }
                finally { job.Child = null; }
            }
            SetStage(job, Stage.Scanning, Caption("正在按安全策略检查文件…", "Checking files under the selected policy…"));
            string verdict = await Task.Run(() => WallpaperScanner.BeforeImport(source));
            SetStage(job, Stage.Importing);
            string message = await Task.Run(() => job.Update ? VersionStore.Replace(id) : LocalStore.ImportDownload(id));
            ImportScanHistory(source, id);
            return verdict + " · " + message;
        }
    }
}
