using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;

public partial class App
{
    void InitVersions()
    {
        B("UpdateItem").Click += delegate { RequestUpdate(selected); };
        B("RollbackItem").Click += async delegate
        {
            var item = selected;
            if (item == null || busy || editing || !VersionStore.HasBackup(item.Id)) return;
            if (!Confirm(win, item.Title + "\n" + Caption("回滚到最近一次备份？当前版本将保留为新备份。",
                "Roll back to the last backup? The current version will be backed up first."))) return;
            editing = true;
            UpdateMarks();
            try
            {
                string status = await Task.Run(() => VersionStore.ScanAndRollback(item.Id));
                editing = false;
                await Load(page);
                Status(status);
            }
            catch (Exception ex) { ShowError(ex); }
            finally { editing = false; UpdateMarks(); }
        };
    }

    void RequestUpdate(Wall item)
    {
        try
        {
            if (item == null || !Workshop.Valid(item.Id) || Pending(item.Id) || busy || editing || preferencesOpen)
                throw new InvalidOperationException(Strings.T("请先等待当前操作结束。"));
            if (Workshop.Offline) throw new InvalidOperationException(OfflineHint());
            var path = Path.Combine(Workshop.Backup, item.Id);
            if (!Workshop.Has(item.Id) || LocalStore.IsInUse(path))
                throw new IOException(Caption("请先切换当前壁纸，并确认该项目仍在本机库中。",
                    "Switch away from this wallpaper and check that it is still installed."));
            if (!File.Exists(Workshop.Cmd)) ShowInstaller();
            if (!File.Exists(Workshop.Cmd)) return;
            if (!ValidName(loginName) && BuildLoginDialog(true).ShowDialog() != true) return;
            if (!Confirm(win, ShortTitle(item) + "   ·   " + item.Id + "\n\n" +
                Caption("使用 SteamCMD 重新下载并替换此作品？即使版本相同也会重新下载。旧版和本机修改保留在 projects\\.we-lite-versions 中，需额外磁盘空间。",
                    "Download and replace this item via SteamCMD even if unchanged? The old version and local edits are kept in projects\\.we-lite-versions and need extra space."))) return;
            jobs.RemoveAll(j => !j.Active && j.Item.Id == item.Id);
            jobs.Add(new Job { Update = true, Item = new Wall { Id = item.Id, Title = ShortTitle(item), Bytes = item.Bytes } });
            NotifyQueue();
            if (!paused) StartQueue();
            if (refreshDownloads == null) ShowDownloads();
        }
        catch (Exception ex) { ShowError(ex); }
    }
}
