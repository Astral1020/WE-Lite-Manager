using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public partial class App
{
    void CheckRecovery()
    {
        string root = Path.Combine(Path.GetFullPath("bin"), "r-" + Guid.NewGuid().ToString("N").Substring(0, 10));
        string original = recoveryRoot;
        if (Directory.Exists(root)) throw new IOException();
        Directory.CreateDirectory(root);
        try
        {
            recoveryRoot = Path.Combine(root, "recovery");
            var source = new BrowseData();
            source.Visit(new Wall { Id = "1000", Title = "private-title" });
            source.Last = Snapshot(null);
            source.Last.Query = "private-search";
            var group = new Dictionary<string,List<string>> { { "Nature", new List<string> { "1000" } } };
            SaveFolderJson(Path.Combine(root, SavedBrowse), source);
            SaveFolderJson(Path.Combine(root, SavedItems), new[] { new Wall { Id = "1000", Tags = new string[0], Info = "Test" } });
            SaveFolderJson(Path.Combine(root, Groups), group);
            SaveFolderJson(Path.Combine(root, SavedQueue), new[] { new QueueEntry { Id = "1000", Title = "Sample" } });
            foreach (string key in new[] { SavedBrowse, SavedItems, SavedQueue })
            {
                CheckData(root, key, p => { throw new Exception("Unexpected restore"); });
                var path = Path.Combine(root, key == SavedItems ? Groups : key);
                File.WriteAllText(path, "{broken");
                bool asked = false;
                CheckData(root, key, p => { asked = true; return false; });
                if (!asked || File.ReadAllText(path) != "{broken") throw new Exception("Restore consent " + key);
                CheckData(root, key, p => true);
                var data = VerifiedData(root, key, false);
                if (key == SavedItems && ((SavedPair)data).Groups["Nature"].Single() != "1000") throw new Exception("Favorite membership");
                if (key == SavedBrowse && File.ReadAllText(path).Contains("private-")) throw new Exception("History leak");
                if (!Directory.GetDirectories(recoveryRoot).Any(d => File.Exists(Path.Combine(d, Path.GetFileName(path))) &&
                    File.ReadAllText(Path.Combine(d, Path.GetFileName(path))) == "{broken")) throw new Exception("Missing original");
            }
            File.WriteAllText(Path.Combine(recoveryRoot, SavedBrowse), "null");
            File.WriteAllText(Path.Combine(root, SavedBrowse), "null");
            CheckData(root, SavedBrowse, p => { throw new Exception("Invalid backup offered"); });
        }
        finally
        {
            recoveryRoot = original;
            Directory.Delete(root, true);
        }
    }
}
