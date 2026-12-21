using System;
using System.IO;
using System.Collections.Generic;

public partial class App
{
    void CheckScanHistory()
    {
        string dir = Path.GetFullPath(Path.Combine("bin", "sh-" + Guid.NewGuid().ToString("N").Substring(0, 8)));
        var old = historyFile;
        var data = scanLog;
        bool warn = scanSaveError;
        if (Directory.Exists(dir)) throw new IOException();
        Directory.CreateDirectory(dir);
        try
        {
            historyFile = Path.Combine(dir, "scan-history.json");
            scanLog = new List<ScanEntry>();
            string path = Path.Combine(dir, "private-test");
            RecordScan(path, "Defender", "clean");
            RecordScan(Path.Combine(LocalStore.Cache, "123"), "Defender", "skipped");
            ImportScanHistory(Path.Combine(LocalStore.Cache, "123"), "123");
            var saved = ReadScans(historyFile);
            if (saved.Count != 2 || saved[0].Key != ScanKey(Path.Combine(Workshop.Backup, "123")) ||
                saved[0].Outcome != "skipped" || File.ReadAllText(historyFile).Contains("private-test"))
                throw new Exception("Scan history persistence");
            var item = new Wall { Local = new LocalEntry { Dir = path } };
            var trash = new Wall { Local = new LocalEntry { Trash = true, Dir = "dir" } };
            if (ScanTargets(new[] { item, item, trash }).Length != 1) throw new Exception("Scan targets");
            var dlg = ScanWindow();
            CaptureWindow(dlg, "scan-history");
            dlg.Close();
            scanLog.Clear();
            SaveScans();
            if (ReadScans(historyFile).Count != 0) throw new Exception("Scan history clear");
        }
        finally
        {
            historyFile = old;
            scanLog = data;
            scanSaveError = warn;
            Directory.Delete(dir, true);
        }
    }
}
