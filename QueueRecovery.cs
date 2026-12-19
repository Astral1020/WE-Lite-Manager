using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;

public partial class App
{
    sealed class QueueEntry
    {
        public string Id, Title;
        public long Bytes;
        public bool Update, Failed;
    }

    string queueFile;
    bool queueWarning;

    void PersistJobs()
    {
        if (queueFile == null) return;
        try
        {
            var rows = jobs.Where(j => j.Active || j.State == Stage.Failed).Select(j =>
                new QueueEntry { Id = j.Item.Id, Title = ShortTitle(j.Item), Bytes = j.Item.Bytes,
                    Update = j.Update, Failed = j.State == Stage.Failed }).ToList();
            SaveFolderJson(queueFile, rows);
            BackupQueue(rows);
            queueWarning = false;
        }
        catch (Exception ex)
        {
            if (!queueWarning) { queueWarning = true; ShowError(ex); }
        }
    }

    static List<Job> ReadJobs(string file)
    {
        var data = new JavaScriptSerializer { MaxJsonLength = 12000000 }.Deserialize<List<QueueEntry>>(File.ReadAllText(file));
        if (data == null || data.Any(r => r == null || !Workshop.Valid(r.Id) || r.Bytes < 0 || r.Title == null))
            throw new InvalidDataException("queue.json");
        var seen = new HashSet<string>();
        var list = new List<Job>();
        foreach (var r in data)
        {
            if (!seen.Add(r.Id) || (!r.Update && Workshop.Has(r.Id))) continue;
            // An interrupted replacement may already have completed. Require explicit reconfirmation.
            list.Add(new Job {
                Item = new Wall { Id = r.Id, Title = ShortTitle(new Wall { Title = r.Title }), Bytes = r.Bytes },
                Update = r.Update, State = r.Update || r.Failed ? Stage.Failed : Stage.Waiting,
                Detail = r.Update ? Caption("请核对本机版本后重新确认更新。", "Check the installed version before retrying this update.") :
                    Caption("上次运行保留的任务", "Saved from a previous session")
            });
        }
        return list;
    }

    void RestoreJobs()
    {
        queueFile = Path.Combine(Workshop.Data, "queue.json");
        if (!File.Exists(queueFile)) return;
        try
        {
            jobs.AddRange(ReadJobs(queueFile));
            paused = jobs.Any(j => j.Active);
            NotifyQueue();
        }
        catch (Exception ex)
        {
            queueFile = null;
            queueWarning = true;
            ShowError(ex);
        }
    }

    void TogglePause()
    {
        if (busy) { paused = !paused; NotifyQueue(); return; }
        if (Workshop.Offline) { MessageBox.Show(win, OfflineHint()); return; }
        if (editing || preferencesOpen) return;
        if (!File.Exists(Workshop.Cmd)) ShowInstaller();
        if (!File.Exists(Workshop.Cmd)) return;
        if (!ValidName(loginName) && BuildLoginDialog(true).ShowDialog() != true) return;
        if (!Confirm(win, Caption("通过 SteamCMD 重新尝试等待中的下载？可能需要重新登录和下载文件。",
            "Resume waiting SteamCMD tasks? You may need to sign in and download files again."))) return;
        paused = false;
        StartQueue();
    }

    void CheckQueueRecovery(string root)
    {
        var file = Path.Combine(root, "queue.json");
        var previous = queueFile;
        try
        {
            queueFile = file;
            jobs.Add(new Job { Item = new Wall { Id = "123", Title = "Example", Project = "private-path" }, State = Stage.Steam });
            jobs.Add(new Job { Item = new Wall { Id = "234", Title = "Done" }, State = Stage.Done });
            PersistJobs();
            var entries = ReadJobs(file);
            if (entries.Count != 1 || entries[0].State != Stage.Waiting || File.ReadAllText(file).Contains("private-path"))
                throw new Exception("Interrupted queue");
        }
        finally { jobs.Clear(); queueFile = previous; }
        SaveFolderJson(file, new[] {
            new QueueEntry { Id = "123", Title = "Example", Bytes = 1234 },
            new QueueEntry { Id = "123", Title = "Duplicate" },
            new QueueEntry { Id = "456", Title = "Update", Update = true },
            new QueueEntry { Id = "789", Title = "Failed", Failed = true }
        });
        var restored = ReadJobs(file);
        if (restored.Count != 3 || restored[0].State != Stage.Waiting || restored[0].Item.Bytes != 1234 ||
            !restored[1].Update || restored[1].Active || !restored[2].Retryable) throw new Exception("Queue recovery");
        SaveFolderJson(file, new[] { new QueueEntry { Id = "../", Title = "Invalid" } });
        try { ReadJobs(file); throw new Exception("Unsafe queue entry"); }
        catch (InvalidDataException) { }
    }
}
