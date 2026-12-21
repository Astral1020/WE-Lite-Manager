using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

public partial class App
{
    void InitStorage(bool test)
    {
        StorageThumb.Start(test);
        if (!test) Task.Run(() => { try { StorageThumb.Trim(false); } catch (Exception) { } });
        B("StorageTools").Click += async delegate
        {
            if (busy || editing) { Status(Strings.T("请等当前下载或导入完成后再管理。")); return; }
            StopWarm();
            try
            {
                StackPanel body;
                TextBlock foot;
                var window = ToolWindow(Caption("存储管理", "Storage"), out body, out foot);
                window.Loaded += async delegate { await StorageView(window, body, foot); };
                window.ShowDialog();
                if (mode == "Offline") await Load(page);
                else BeginWarm();
            }
            catch (Exception e) { ShowError(e); }
        };
    }

    static void UsageBar(StackPanel panel, string label, long value, long total)
    {
        panel.Children.Add(Note(label + "    " + LocalStore.Format(value)));
        var bar = new ProgressBar { Minimum = 0, Maximum = Math.Max(total, 1), Value = value, Height = 7,
            Foreground = ColorOf("#65DECB"), Background = ColorOf("#344258"), BorderThickness = new Thickness(0),
            Margin = new Thickness(0, 0, 0, 5) };
        panel.Children.Add(bar);
    }

    async Task StorageView(Window dialog, StackPanel body, TextBlock foot, Action work = null)
    {
        if (!body.IsEnabled) return;
        body.IsEnabled = false;
        System.ComponentModel.CancelEventHandler guard = (s, e) => e.Cancel = true;
        dialog.Closing += guard;
        foot.Text = Caption("正在处理，请稍候…", "Working…");
        try
        {
            if (work != null) await Task.Run(work);
            int skipped = 0;
            var rows = await Task.Run(() => LocalStore.Read(out skipped));
            long thumbs = await Task.Run(() => StorageThumb.Trim(false));
            body.Children.Clear();
            string versions = Path.Combine(Path.GetDirectoryName(Workshop.Backup), ".we-lite-versions");
            long versionBytes = 0;
            try
            {
                if (Directory.Exists(versions))
                {
                    LocalStore.CheckPath(versions);
                    versionBytes = await Task.Run(() => LocalStore.Size(new DirectoryInfo(versions)));
                }
            }
            catch (IOException) { skipped++; }
            catch (UnauthorizedAccessException) { skipped++; }
            var total = rows.Sum(w => w.Bytes) + thumbs + versionBytes;
            var disk = Section(body, Caption("可识别项目    ", "Recognized items    ") + LocalStore.Format(total));
            foreach (var group in rows.GroupBy(w => w.Local.Label).OrderByDescending(g => g.Sum(w => w.Bytes)))
                UsageBar(disk, group.Key, group.Sum(w => w.Bytes), total);
            UsageBar(disk, Caption("缩略图", "Thumbnails"), thumbs, total);

            if (versionBytes > 0)
            {
                UsageBar(disk, Caption("更新备份", "Version backups"), versionBytes, total);
                ToolButton(Buttons(disk), Caption("打开备份目录", "Open backups"), () => OpenDir(versions));
            }
            var cache = Section(body, Caption("缩略图缓存", "Thumbnail cache"));
            cache.Children.Add(Note(Caption("超过上限自动删除最早保存的缩略图。选择关闭会清空已有缩略图缓存。", "Oldest entries expire first. Turning off the cache removes saved thumbnails.")));
            var row = Buttons(cache);
            var limits = new ComboBox { Width = 110, Margin = new Thickness(0, 6, 8, 0),
                ItemsSource = StorageThumb.Choices.Select(i => i == 0 ? Caption("关闭", "Off") : i + " MB").ToArray(),
                SelectedIndex = Array.IndexOf(StorageThumb.Choices, StorageThumb.Limit) };
            row.Children.Add(limits);
            ToolButton(row, Caption("应用上限", "Set limit"), async () => {
                int limit = StorageThumb.Choices[limits.SelectedIndex];
                if (limit < StorageThumb.Limit && !Confirm(dialog, Caption("按新上限清理缩略图缓存？", "Trim cached thumbnails to this limit?"))) return;
                await StorageView(dialog, body, foot, () => StorageThumb.Configure(limit));
            });
            ToolButton(row, Caption("清空缓存", "Clear cache"), async () => {
                if (Confirm(dialog, Caption("清空所有已缓存的缩略图？", "Clear all cached thumbnails?")))
                    await StorageView(dialog, body, foot, () => StorageThumb.Trim(true));
            }, thumbs > 0);

            var archive = Section(body, Caption("外部归档库", "External archive"));
            archive.Children.Add(Note(Caption("复制并核验后保留原件。可尝试直接应用可信存档或恢复到壁纸库。恢复不覆盖已有 ID。",
                "Verified copies retain originals. Apply trusted archives directly or restore them to the library. Restore never overwrites existing IDs.")));
            ToolButton(Buttons(archive), Caption("选择存储位置", "Choose location"), async () => {
                try
                {
                    using (var picker = new System.Windows.Forms.FolderBrowserDialog())
                    {
                        if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                        string parent = picker.SelectedPath;
                        string dir = StorageFiles.Archive(parent);
                        if (Confirm(dialog, Caption("将此目录设为归档库？已有归档不会移动。\n", "Use this archive? Existing archives stay in place.\n") + dir))
                            await StorageView(dialog, body, foot, () => StorageFiles.WriteSetting(StorageFiles.Setting, parent));
                    }
                }
                catch (Exception ex) { foot.Text = ex.Message; }
            });
            try
            {
                if (File.Exists(StorageFiles.Setting))
                {
                    var parent = File.ReadAllText(StorageFiles.Setting);
                    string dir = StorageFiles.Archive(parent);
                    archive.Children.Add(Note(dir));
                    var ids = Directory.Exists(dir) ? Directory.GetDirectories(dir).Select(Path.GetFileName).Where(Workshop.Valid).OrderBy(id => id).ToArray() : new string[0];
                    var added = rows.Where(w => !w.Local.Trash && w.Local.Source == "已导入" && Workshop.Valid(w.Id)).ToArray();
                    ArchivePicker(dialog, body, foot, archive, parent, false, added.Select(w => w.Id).ToArray(),
                        added.Select(w => w.Id + "  " + w.Title).ToArray());
                    ArchivePicker(dialog, body, foot, archive, parent, true, ids, ids);
                    ToolButton(Buttons(archive), Strings.T("打开文件夹"), () => OpenDir(dir), Directory.Exists(dir));
                }
            }
            catch (Exception ex) { archive.Children.Add(Note(ex.Message)); }

            var duplicates = Section(body, Caption("查找完全重复的壁纸", "Exact duplicates"));
            duplicates.Children.Add(Note(Caption("按目录结构和所有文件的 SHA-256 比较，包含下载缓存，忽略回收站。仅列出结果，不会删除文件。",
                "Compares folder structure and SHA-256 of every file, including download caches but excluding trash. Read only.")));
            var result = new StackPanel();
            ToolButton(Buttons(duplicates), Caption("开始比对", "Compare"), async () => {
                body.IsEnabled = false;
                foot.Text = Caption("正在逐个校验文件…", "Comparing files…");
                result.Children.Clear();
                try
                {
                    int failed = 0;
                    var groups = await Task.Run(() => StorageFiles.Duplicates(rows, out failed));
                    foreach (var group in groups)
                        result.Children.Add(Note(LocalStore.Format(group[0].Bytes) + " × " + group.Count + "\n" +
                            String.Join("\n", group.Select(w => w.Local.Label + " · " + w.Id + " · " + w.Title))));
                    foot.Text = Caption("重复组 ", "Duplicate groups ") + groups.Count + Caption("    跳过 ", "    Skipped ") + (failed + skipped);
                }
                catch (Exception ex) { foot.Text = ex.Message; }
                finally { body.IsEnabled = true; }
            });
            duplicates.Children.Add(result);
            foot.Text = (work == null ? "" : Caption("已完成    ", "Done    ")) + Caption("跳过 ", "Skipped ") + skipped;
        }
        catch (Exception ex) { foot.Text = ex.GetBaseException().Message; }
        finally
        {
            body.IsEnabled = true;
            dialog.Closing -= guard;
        }
    }

    void ArchivePicker(Window dialog, StackPanel body, TextBlock foot, StackPanel host, string parent, bool restore, string[] ids, string[] labels)
    {
        var row = Buttons(host);
        var choices = new ComboBox { ItemsSource = labels, SelectedIndex = ids.Length == 0 ? -1 : 0,
            Width = 275, Margin = new Thickness(0, 6, 10, 0) };
        row.Children.Add(choices);
        if (restore) ToolButton(row, Caption("应用存档", "Apply archive"), () => {
            if (choices.SelectedIndex < 0) return;
            string id = ids[choices.SelectedIndex];
            if (!Workshop.Valid(id)) throw new InvalidDataException();
            string path = Path.Combine(StorageFiles.Archive(parent), id);
            LocalStore.CheckPath(path);
            Workshop.ValidateTree(path);
            if (Confirm(dialog, Caption("从外部目录直接应用？请保持磁盘连接。", "Apply directly from the archive? Keep the drive connected.") + "\n" + id))
                Apply(Workshop.Local(path));
        }, ids.Length > 0);
        var verb = restore ? Caption("恢复", "Restore") : Caption("归档", "Archive");
        ToolButton(row, verb, async () => {
            if (choices.SelectedIndex < 0) return;
            string id = ids[choices.SelectedIndex];
            if (Confirm(dialog, verb + " " + id + "?"))
                await StorageView(dialog, body, foot, () => {
                    if (restore) WallpaperScanner.BeforeImport(Path.Combine(StorageFiles.Archive(parent), id));
                    StorageFiles.Copy(parent, id, restore);
                    if (restore) ImportScanHistory(Path.Combine(StorageFiles.Archive(parent), id), id);
                });
        }, ids.Length > 0);
    }
}
