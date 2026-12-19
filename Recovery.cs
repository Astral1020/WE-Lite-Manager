using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;

public partial class App
{
    string recoveryRoot;
    bool recoveryWarning;
    const string SavedItems = "favorites.json", Groups = "favorite-folders.json";
    const string SavedBrowse = "browse.json", SavedQueue = "queue.json";

    static void CheckRecoveryFile(string path)
    {
        LocalStore.CheckPath(Path.GetDirectoryName(path));
        if (Directory.Exists(path) || (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0))
            throw new IOException(Strings.T("已跳过链接目录或文件。"));
    }

    // A single atomic snapshot keeps memberships and favorites on the same revision.
    sealed class SavedPair
    {
        public List<Wall> Items;
        public Dictionary<string,List<string>> Groups;
        public void Validate()
        {
            if (Items == null || Items.Any(w => !Workshop.ValidRemote(w))
                || Groups == null || Groups.Any(x => !ValidFolderName(x.Key) || x.Value == null)
                || Groups.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != Groups.Count)
                throw new InvalidDataException(SavedItems);
        }
    }

    static BrowseData WithoutHistory(BrowseData original)
    {
        return new BrowseData {
            Record = original.Record, Resume = original.Resume, Items = original.Items,
            Authors = original.Authors, Words = original.Words, Presets = original.Presets
        };
    }

    void KeepSnapshot(string name, object data)
    {
        if (recoveryRoot == null) return;
        try
        {
            string target = Path.Combine(recoveryRoot, name);
            CheckRecoveryFile(target);
            Directory.CreateDirectory(recoveryRoot);
            SaveFolderJson(target, data);
        }
        catch (Exception ex)
        {
            if (recoveryWarning) return;
            recoveryWarning = true;
            MessageBox.Show(Caption("无法更新恢复快照。", "Could not refresh the recovery snapshot.") + "\n" + ex.Message,
                "WE Lite", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    void BackupFavorites()
    {
        if (!foldersLocked) KeepSnapshot(SavedItems, new SavedPair { Items = stars, Groups = folders });
    }

    void BackupBrowse()
    {
        if (!browseLocked) KeepSnapshot(SavedBrowse, WithoutHistory(browse));
    }

    void BackupQueue(List<QueueEntry> rows)
    {
        KeepSnapshot(SavedQueue, rows);
    }

    static T RecoveryJson<T>(string file)
    {
        CheckRecoveryFile(file);
        return new JavaScriptSerializer { MaxJsonLength = 12000000 }.Deserialize<T>(File.ReadAllText(file));
    }

    object VerifiedData(string root, string key, bool snapshot)
    {
        var path = Path.Combine(root, key);
        CheckRecoveryFile(path);
        if (key == SavedItems)
        {
            SavedPair pair;
            if (snapshot) pair = RecoveryJson<SavedPair>(path);
            else
            {
                string foldersPath = Path.Combine(root, Groups);
                CheckRecoveryFile(foldersPath);
                pair = new SavedPair {
                    Items = File.Exists(path) ? RecoveryJson<List<Wall>>(path) : new List<Wall>(),
                    Groups = File.Exists(foldersPath) ? RecoveryJson<Dictionary<string,List<string>>>(foldersPath)
                        : new Dictionary<string,List<string>>()
                };
                if (!File.Exists(path) && pair.Groups != null && pair.Groups.Values.Any(list => list != null && list.Count > 0))
                    throw new InvalidDataException(path);
            }
            if (pair == null) throw new InvalidDataException(path);
            pair.Validate();
            return pair;
        }
        if (key == SavedBrowse) return WithoutHistory(ReadBrowse(path));
        ReadJobs(path);
        return RecoveryJson<List<QueueEntry>>(path);
    }

    static void RestoreGroup(string root, string archive, string key, object data)
    {
        var files = new Dictionary<string,object>();
        if (key == SavedItems)
        {
            var pair = (SavedPair)data;
            files.Add(SavedItems, pair.Items);
            files.Add(Groups, pair.Groups);
        }
        else files.Add(key, data);
        LocalStore.CheckPath(archive);
        Directory.CreateDirectory(archive);
        var changed = new List<string>();
        foreach (var entry in files)
        {
            string original = Path.Combine(root, entry.Key);
            CheckRecoveryFile(original);
            if (File.Exists(original)) File.Copy(original, Path.Combine(archive, entry.Key));
            File.WriteAllText(Path.Combine(archive, entry.Key + ".ready"), new JavaScriptSerializer { MaxJsonLength = 12000000 }.Serialize(entry.Value));
        }
        try
        {
            foreach (string name in files.Keys)
            {
                string path = Path.Combine(root, name), ready = Path.Combine(archive, name + ".ready");
                if (File.Exists(Path.Combine(archive, name))) File.Replace(ready, path, null);
                else File.Move(ready, path);
                changed.Add(name);
            }
        }
        catch
        {
            foreach (var name in changed)
            {
                string original = Path.Combine(root, name), backup = Path.Combine(archive, name);
                CheckRecoveryFile(original);
                if (File.Exists(backup)) File.Copy(backup, original, true);
                else File.Move(original, backup + ".reverted");
            }
            throw;
        }
    }

    void CheckData(string root, string key, Func<string,bool> approve)
    {
        string file = Path.Combine(root, key);
        if (!File.Exists(file) && (key != SavedItems || !File.Exists(Path.Combine(root, Groups)))) return;
        try
        {
            KeepSnapshot(key, VerifiedData(root, key, false));
            return;
        }
        catch (Exception ex)
        {
            if (!(ex is InvalidDataException || ex is ArgumentException || ex is InvalidOperationException ||
                  ex is FormatException || ex is OverflowException)) return;
        }
        object valid;
        try { valid = VerifiedData(recoveryRoot, key, true); }
        catch (Exception) { return; }
        string archive = Path.Combine(recoveryRoot, "original-" + Guid.NewGuid().ToString("N").Substring(0, 16));
        var label = key == SavedItems ? SavedItems + " + " + Groups : key;
        string warning = key == SavedBrowse ? Caption("\n快照不含浏览历史和上次搜索。受损原文件可能仍含隐私信息，请在恢复后妥善处理。",
            "\nSnapshots exclude history and the last search. The damaged original may still contain private data. Handle it separately.") : "";
        if (!approve(label + Caption("\n数据损坏。恢复最近的有效快照？选择否保留现状。原文件将另存至\n",
            "\nData is damaged. Restore the last valid snapshot? Choose No to leave files unchanged. Originals will be kept at\n") + archive + warning)) return;
        try { RestoreGroup(root, archive, key, valid); }
        catch (Exception ex) { ShowError(ex); }
    }

    void InitRecovery()
    {
        recoveryRoot = Path.Combine(Workshop.Data, "recovery");
        foreach (var key in new[] { SavedItems, SavedBrowse, SavedQueue })
            CheckData(Workshop.Data, key, prompt => MessageBox.Show(prompt, "WE Lite",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes);
    }
}
