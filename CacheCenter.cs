using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

public partial class App
{
    sealed class Inventory
    {
        public List<Wall> Downloads, Trash, Only, Duplicates = new List<Wall>();
        public int Skipped, Unverified;
        public long BrowseBytes;
        public static Inventory Scan()
        {
            var report = new Inventory();
            var rows = LocalStore.Read(out report.Skipped);
            report.Downloads = rows.Where(w => w.Local.IsCache && !w.Local.Trash).ToList();
            report.Trash = rows.Where(w => w.Local.Trash).ToList();
            report.Only = report.Downloads.Where(w => !Workshop.Has(w.Id)).ToList();
            foreach (var w in report.Downloads.Except(report.Only))
            {
                try
                {
                    LocalStore.CheckDuplicate(w);
                    report.Duplicates.Add(w);
                }
                catch (Exception)
                {
                    report.Unverified++;
                }
            }

            lock (cacheLock)
            {
                if (File.Exists(Workshop.CacheFile))
                    report.BrowseBytes = new FileInfo(Workshop.CacheFile).Length;
            }

            return report;
        }
    }

    static void ClearBrowse()
    {
        lock (cacheLock)
        {
            LocalStore.CheckPath(Workshop.Data);
            var file = Workshop.CacheFile;
            if (!File.Exists(file))
                return;
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                throw new IOException(Strings.T("浏览缓存为链接，未清理。"));
            File.Delete(file);
        }
    }

    static string RemoveDuplicates(List<Wall> rows)
    {
        int removed = 0;
        long bytes = 0;
        foreach (var w in rows)
        {
            try
            {
                if (w.Local == null || !w.Local.IsCache || w.Local.Trash)
                    continue;
                LocalStore.CleanVerified(w.Id);
                removed++;
                bytes += w.Bytes;
            }
            catch (Exception)
            {
                // 跳过核验失败的副本，下一项独立核验。
            }
        }

        return Strings.T("已清理 ") + removed + Strings.T(" 项（") + LocalStore.Format(bytes) + Strings.T("），未完成 ") + (rows.Count - removed) + Strings.T(" 项。");
    }

    async Task CacheView(Window dialog, StackPanel body, TextBlock foot, Action<int> browse, Func<string> operation = null)
    {
        bool running = true;
        System.ComponentModel.CancelEventHandler guard = (s, e) =>
        {
            if (running && operation != null)
                e.Cancel = true;
        };
        dialog.Closing += guard;
        body.IsEnabled = false;
        foot.Text = operation == null ? Strings.T("正在读取目录并校验重复文件…") : Strings.T("正在处理，请稍候…");
        try
        {
            string status = operation == null ? null : await Task.Run(operation);
            var report = await Task.Run(() => Inventory.Scan());
            body.Children.Clear();
            var down = Section(body, Strings.T("SteamCMD 下载缓存    ") + Summary(report.Downloads));
            down.Children.Add(Note(Strings.T("仅有缓存    ") + Summary(report.Only) + Strings.T("    ·    未通过比对 ") + report.Unverified + Strings.T(" 项")));
            down.Children.Add(Note(Strings.T("可以单独查看、导入或移至回收站。这里不包含 SteamCMD 程序、登录信息或历史 previous- 目录。")));
            var links = Buttons(down);
            ToolButton(links, Strings.T("管理下载缓存"), () => browse(4));
            ToolButton(links, Strings.T("仅有缓存"), () => browse(6), report.Only.Count > 0);
            ToolButton(links, Strings.T("打开文件夹"), () => OpenDir(LocalStore.Cache), Directory.Exists(LocalStore.Cache));
            var dup = Section(body, Strings.T("已核验的重复副本    ") + Summary(report.Duplicates));
            dup.Children.Add(Note(Strings.T("已对比壁纸库和缓存的目录结构及每个文件的 SHA-256。清理时只删除内容完全一致的缓存，保留已导入壁纸。")));
            var actions = Buttons(dup);
            ToolButton(actions, Strings.T("查看同 ID 副本"), () => browse(7), report.Duplicates.Count + report.Unverified > 0);
            var remove = ToolButton(actions, Strings.T("清理已核验副本"), async () =>
            {
                if (!Confirm(dialog, Strings.T("永久清理 ") + Summary(report.Duplicates) + Strings.T(" 的重复缓存？\n将再次核验内容。此操作不经过回收站，不会删除壁纸库中的文件。")))
                    return;
                await CacheView(dialog, body, foot, browse, () => RemoveDuplicates(report.Duplicates));
            }, report.Duplicates.Count > 0);
            remove.Foreground = ColorOf("#FFBCB5");
            remove.Background = ColorOf("#412A34");
            var history = Section(body, Strings.T("工坊浏览缓存    ") + LocalStore.Format(report.BrowseBytes));
            history.Children.Add(Note(Strings.T("包含离线搜索的作品信息。清除后需重新联网浏览。当前页仍可查看，收藏、登录名和壁纸不变。")));
            var hr = Buttons(history);
            ToolButton(hr, Strings.T("清除浏览缓存"), async () =>
            {
                if (Confirm(dialog, Strings.T("确认清除本机的工坊浏览缓存？")))
                    await CacheView(dialog, body, foot, browse, () =>
                    {
                        ClearBrowse();
                        return Strings.T("浏览缓存已清除。");
                    });
            }, report.BrowseBytes > 0 && scanning == null);
            var trash = Section(body, Strings.T("管理器回收站    ") + Summary(report.Trash));
            trash.Children.Add(Note(Strings.T("回收站中的壁纸和缓存仍占用磁盘空间，可在本机管理中还原或彻底删除。")));
            var tr = Buttons(trash);
            ToolButton(tr, Strings.T("管理回收站"), () => browse(5));
            ToolButton(tr, Strings.T("重新扫描"), async () => await CacheView(dialog, body, foot, browse));
            foot.Text = status ?? (report.Skipped == 0 ? Strings.T("仅统计可识别的作品目录，大小按文件内容计算。") : Strings.T("已跳过 ") + report.Skipped + Strings.T(" 个无法读取的项目。"));
        }
        catch (Exception ex)
        {
            foot.Text = Strings.T("操作未完成：") + ex.GetBaseException().Message;
        }
        finally
        {
            running = false;
            dialog.Closing -= guard;
            body.IsEnabled = true;
        }
    }
}
