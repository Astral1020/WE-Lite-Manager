using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

public partial class App
{
    class ScanEntry
    {
        public string Key, Id, Engine, Outcome;
        public long Utc;
    }

    static readonly object scanLock = new object();
    static string historyFile;
    static List<ScanEntry> scanLog = new List<ScanEntry>();
    static volatile bool scanSaveError;

    static string ScanKey(string dir)
    {
        using (var hash = SHA256.Create())
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(
                Path.GetFullPath(dir).TrimEnd('\\').ToUpperInvariant())));
    }

    static string ScanField(string value)
    {
        if (String.IsNullOrWhiteSpace(value) || value.IndexOfAny(new[] { '\\', '/', '\r', '\n' }) >= 0) return "—";
        return value.Substring(0, Math.Min(96, value.Length));
    }

    static string ScanSummary(ScanEntry item)
    {
        string outcome;
        switch (item.Outcome)
        {
            case "clean": outcome = Caption("未发现威胁", "No threats found"); break;
            case "skipped": outcome = Caption("跳过杀毒扫描", "Antivirus skipped"); break;
            case "files": outcome = Caption("仅检查文件", "File checks only"); break;
            case "failed": outcome = Caption("扫描未完成", "Incomplete"); break;
            case "blocked": outcome = Caption("已阻止", "Blocked"); break;
            default: outcome = item.Outcome; break;
        }
        return new DateTime(item.Utc, DateTimeKind.Utc).ToLocalTime().ToString("g") +
            "  ·  " + item.Engine + "  ·  " + outcome;
    }

    static List<ScanEntry> ReadScans(string file)
    {
        if (!File.Exists(file)) return new List<ScanEntry>();
        var info = new FileInfo(file);
        if (info.Length > 1000000 || (info.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException();
        var entries = new JavaScriptSerializer().Deserialize<List<ScanEntry>>(File.ReadAllText(file));
        if (entries == null || entries.Any(x => x == null || x.Key == null || x.Key.Length != 44 ||
            x.Utc <= 0 || x.Utc > DateTime.MaxValue.Ticks || x.Engine != ScanField(x.Engine) ||
            x.Outcome != ScanField(x.Outcome) || (x.Id != null && !Workshop.Valid(x.Id))))
            throw new InvalidDataException();
        return entries.Take(500).ToList();
    }

    static void SaveScans()
    {
        if (historyFile == null) return;
        try
        {
            LocalStore.CheckPath(Path.GetDirectoryName(historyFile));
            SaveFolderJson(historyFile, scanLog);
            scanSaveError = false;
        }
        catch (Exception) { scanSaveError = true; }
    }

    internal static void RecordScan(string directory, string engine, string outcome)
    {
        lock (scanLock)
        {
            if (historyFile == null) return;
            try
            {
                string id = Path.GetFileName(directory);
                scanLog.Insert(0, new ScanEntry { Key = ScanKey(directory), Id = Workshop.Valid(id) ? id : null,
                    Engine = ScanField(engine), Outcome = ScanField(outcome), Utc = DateTime.UtcNow.Ticks });
                if (scanLog.Count > 500) scanLog.RemoveAt(500);
                SaveScans();
            }
            catch (Exception) { scanSaveError = true; }
        }
    }

    internal static void ImportScanHistory(string source, string id)
    {
        lock (scanLock)
        {
            if (historyFile == null || !Workshop.Valid(id)) return;
            string key = ScanKey(source);
            var item = scanLog.FirstOrDefault(x => x.Key == key);
            if (item == null) return;
            item.Key = ScanKey(Path.Combine(Workshop.Backup, id));
            SaveScans();
        }
    }

    void ShowScanHistory(Wall w)
    {
        var label = T("ScanHistoryNote");
        label.Visibility = Visibility.Collapsed;
        if (historyFile == null || w == null || (w.Project == null && !Workshop.Has(w.Id))) return;
        string key = ScanKey(w.Project == null ? Path.Combine(Workshop.Backup, w.Id) : Path.GetDirectoryName(w.Project));
        ScanEntry entry;
        lock (scanLock) entry = scanLog.FirstOrDefault(x => x.Key == key);
        label.Text = entry == null ? Caption("暂无扫描记录", "No scan history") :
            Caption("上次记录  ", "Last record  ") + ScanSummary(entry);
        label.ToolTip = Caption("仅代表当时该目录的记录，文件可能已改变。", "Historical result only. Folder contents may have changed.");
        label.Visibility = Visibility.Visible;
    }

    void InitScanHistory(bool test)
    {
        if (!test)
        {
            historyFile = Path.Combine(Workshop.Data, "scan-history.json");
            try { scanLog = ReadScans(historyFile); }
            catch (Exception) { scanSaveError = true; }
        }
        B("ScanBatch").Click += delegate
        {
            if (busy || editing) { Status(Strings.T("请先等待当前操作结束。")); return; }
            try { ScanWindow().ShowDialog(); }
            catch (Exception ex) { ShowError(ex); }
            finally { ShowScanHistory(selected); }
        };
    }

    static Wall[] ScanTargets(IEnumerable<Wall> items)
    {
        return items.Where(w => w.Local != null && !w.Local.Trash)
            .GroupBy(w => w.Local.Dir, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToArray();
    }

    Window ScanWindow()
    {
        StackPanel body;
        TextBlock foot;
        var dialog = ToolWindow(Caption("批量扫描与记录", "Batch scans and history"), out body, out foot);
        var section = Section(body, Caption("本机壁纸", "Local wallpapers"));
        section.Children.Add(Note(Caption("全部包含本机项目和下载缓存，不含回收站。按顺序处理，可在本项完成后停止。",
            "All includes local projects and cached downloads outside the trash. Stop after any item.")));
        var picked = ScanTargets(marked);
        var all = ScanTargets(localRows ?? new List<Wall>());
        var buttons = Buttons(section);
        var runPicked = ToolButton(buttons, Caption("扫描勾选项 ", "Selected ") + picked.Length, () => {}, picked.Length > 0);
        var runAll = ToolButton(buttons, Caption("扫描全部 ", "All ") + all.Length, () => {}, all.Length > 0);
        bool running = false, stop = false;
        var cancel = ToolButton(buttons, Caption("停止后续", "Stop after item"), () => stop = true, false);
        var progress = Note("");
        section.Children.Add(progress);
        var records = Section(body, Caption("最近 500 条 · 仅本机", "Latest 500 · local only"));
        records.Children.Add(Note(Caption("记录按目录关联。文件可能已改变，请按需复扫。", "History is linked to folders. Rescan if files change.")));
        var list = new StackPanel();
        var titles = all.ToLookup(w => ScanKey(w.Local.Dir));
        int pageIndex = 0;
        Action display = () =>
        {
            list.Children.Clear();
            if (scanSaveError) list.Children.Add(Note(Caption("记录读写失败。", "History read/write failed."), "#FFABAA"));
            var rows = scanLog.Skip(pageIndex * 15).Take(15);
            foreach (var entry in rows)
            {
                var item = titles[entry.Key].FirstOrDefault();
                list.Children.Add(Note((item != null ? item.Title : entry.Id ?? "—") + "\n" + ScanSummary(entry)));
            }
            if (scanLog.Count == 0) list.Children.Add(Note(Caption("暂无记录", "No history")));
        };
        var nav = Buttons(records);
        ToolButton(nav, Caption("上一页", "Previous"), () => { if (pageIndex > 0) pageIndex--; display(); });
        ToolButton(nav, Caption("下一页", "Next"), () => { if ((pageIndex + 1) * 15 < scanLog.Count) pageIndex++; display(); });
        ToolButton(nav, Caption("清空记录", "Clear history"), () => {
            if (!Confirm(dialog, Caption("清空扫描记录？壁纸不受影响。", "Clear scan history? Wallpapers are unaffected."))) return;
            lock (scanLock) { scanLog.Clear(); SaveScans(); }
            pageIndex = 0;
            display();
        });
        records.Children.Add(list);
        display();
        dialog.Closing += (s,e) => { if (running) { stop = true; e.Cancel = true; } };
        Func<Wall[],Task> run = async items =>
        {
            if (running || items.Length == 0 || !Confirm(dialog, String.Format(Caption("按当前策略检查 {0} 项？", "Check {0} items with current policy?"), items.Length))) return;
            running = true;
            stop = false;
            runAll.IsEnabled = runPicked.IsEnabled = nav.IsEnabled = false;
            cancel.IsEnabled = true;
            int count = 0, failed = 0;
            try
            {
                foreach (var item in items)
                {
                    if (stop) break;
                    progress.Text = (++count) + " / " + items.Length + "    " + item.Title;
                    try { foot.Text = await Task.Run(() => WallpaperScanner.Scan(item.Local.Dir)); }
                    catch (Exception ex) { failed++; foot.Text = ex.Message; }
                }
            }
            finally
            {
                running = cancel.IsEnabled = false;
                nav.IsEnabled = true;
                runAll.IsEnabled = all.Length > 0;
                runPicked.IsEnabled = picked.Length > 0;
                progress.Text = String.Format(Caption("已处理 {0} / {1} 项，失败或阻止 {2} 项。请核对各项记录。",
                    "Processed {0} / {1}. Failed or blocked: {2}. Review individual results."), count, items.Length, failed);
                pageIndex = 0;
                display();
            }
        };
        runPicked.Click += async delegate { await run(picked); };
        runAll.Click += async delegate { await run(all); };
        return dialog;
    }
}
