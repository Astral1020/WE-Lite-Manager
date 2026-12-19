using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

public partial class App
{
    async Task CheckDownloads(List<string> log)
    {
        DownloadMeter.Check();
        var originalRoot = Workshop.Root;
        string testRoot = Path.GetFullPath(Path.Combine("bin", "queue-" + Guid.NewGuid().ToString("N")));
        if (Directory.Exists(testRoot)) throw new IOException("Test directory exists");
        Directory.CreateDirectory(testRoot);
        Workshop.Root = testRoot;
        var seen = new List<string>();
        Func<int, Wall> sample = n => new Wall {
            Id = (90000000 + n).ToString(), Title = "Landscape " + n, Bytes = 256 * 1048576L
        };
        try
        {
            CheckQueueRecovery(testRoot);
            await CheckTransferRecovery(testRoot);
            log.Add("PASS queue restoration, retry limit, login and permission classification");
            var batch = Enumerable.Range(1, 6).Select(sample).ToList();
            Demo(Workshop.Backup, batch.Last().Id, 64);
            foreach (var item in batch)
                MakeDownloadPick(new System.Windows.Controls.Grid(), item);
            if (downloadPicks.Count != 5) throw new Exception("Download selection");
            foreach (var box in downloadPicks.Values) box.IsChecked = true;
            if (B("QueueSelected").Visibility != Visibility.Visible) throw new Exception("Batch action missing");
            Enqueue(MissingJobs(batch.Concat(new[] { sample(1), new Wall { Id = "../" } })));
            if (jobs.Count != 5 || MissingJobs(batch).Any()) throw new Exception("Queue filtering");
            if (B("QueueSelected").Visibility == Visibility.Visible || downloadPicks.Values.Any(b => b.IsEnabled))
                throw new Exception("Queued items still selectable");
            ClearDownloadPicks();
            Cancel(jobs[1]);
            var gate = new TaskCompletionSource<bool>();
            var run = RunQueue(async j =>
            {
                seen.Add(j.Item.Id);
                SetStage(j, Stage.Steam);
                if (j == jobs[0])
                {
                    j.Percent = 40;
                    j.Detail = Caption("估算 40% · 文件大小 102 MB / 256 MB", "Est. 40% · File size 102 MB / 256 MB");
                    await gate.Task;
                    CheckCanceled(j);
                }
                if (j == jobs[2]) throw new IOException("Sample failure");
                SetStage(j, Stage.Importing);
                Cancel(j);
                if (j.CancelRequested) throw new Exception("Interrupted import");
                return "OK";
            });
            if (!busy || seen.Count != 1) throw new Exception("Serialization");
            var dialog = DownloadWindow();
            CaptureWindow(dialog, "downloads");
            dialog.Close();
            refreshDownloads = refreshReading = null;
            Cancel(jobs[0]);
            paused = true;
            gate.SetResult(true);
            await Task.Delay(25);
            if (!busy || seen.Count != 1) throw new Exception("Pause");
            Demo(Workshop.Backup, jobs[4].Item.Id, 64);
            Enqueue(MissingJobs(new[] { sample(7) }));
            paused = false;
            await run;
            if (busy || !seen.SequenceEqual(new[] { sample(1).Id, sample(3).Id, sample(4).Id, sample(7).Id }) ||
                !jobs.Select(j => j.State).SequenceEqual(new[] { Stage.Canceled, Stage.Canceled, Stage.Failed, Stage.Done, Stage.Skipped, Stage.Done }))
                throw new Exception("Queue order or state");
            Enqueue(MissingJobs(jobs.Where(j => j.Retryable).Select(j => j.Item)));
            await RunQueue(j => Task.FromResult("OK"));
            if (jobs.Count != 6 || jobs.Any(j => j.Retryable || j.Active)) throw new Exception("Retry");
            Enqueue(MissingJobs(Enumerable.Range(10, 4).Select(sample)));
            var failed = RunQueue(j => { throw new IOException("Sample failure"); });
            bool autoPaused = paused && busy;
            Cancel(jobs.Last());
            await failed;
            if (!autoPaused || busy || paused) throw new Exception("Failure guard");
            log.Add("PASS queue ordering, deduplication, cancel, pause, retry, skip, space checks and progress sampling");
        }
        finally
        {
            jobs.Clear();
            Workshop.Root = originalRoot;
            Directory.Delete(testRoot, true);
        }
    }
}
