using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Map = System.Collections.Generic.Dictionary<string, object>;

internal static class WallpaperManifest
{
    const int MaxItems = 1000;
    const int MaxBytes = 2 * 1024 * 1024;
    const long MaxItemBytes = 1099511627776L;
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    static readonly Regex UnsafeText = new Regex(@"[\\/@\p{Cc}\p{Cf}]|[a-zA-Z]:\\|www\.|76561[0-9]{12}", RegexOptions.IgnoreCase);

    static InvalidDataException Invalid()
    {
        return new InvalidDataException(Strings.English
            ? "Expected a WE Lite v1 list with 1–1,000 Workshop items (up to 2 MiB)."
            : "需要 WE Lite v1 清单，包含 1–1,000 个工坊作品，文件不超过 2 MiB。");
    }

    static string Clean(string value, int max)
    {
        if (String.IsNullOrWhiteSpace(value) || value.Length > max || UnsafeText.IsMatch(value))
            return "";
        return value.Trim();
    }

    static Wall Project(string id, string title, IEnumerable<string> tags, long bytes)
    {
        if (!Workshop.Valid(id) || bytes < 0 || bytes > MaxItemBytes)
            throw Invalid();
        title = Clean(title, 180);
        return new Wall
        {
            Id = id,
            Title = title == "" ? id : title,
            Tags = tags.Select(t => Clean(t, 64)).Where(t => t.Length != 0).Distinct().Take(20).ToArray(),
            Bytes = bytes
        };
    }

    internal static List<Wall> Collect(IEnumerable<Wall> source)
    {
        return source.Where(w => w != null && Workshop.Valid(w.Id))
            .GroupBy(w => w.Id).Select(group => group.First())
            .Select(w => Project(w.Id, w.Title, w.Tags ?? new string[0], w.Bytes)).ToList();
    }

    internal static List<Wall> Missing(IEnumerable<Wall> selected, Func<string, bool> installed)
    {
        return selected.Where(w => Workshop.Valid(w.Id)).GroupBy(w => w.Id)
            .Where(group => !installed(group.Key)).Select(group => group.First()).ToList();
    }

    static JavaScriptSerializer Serializer()
    {
        return new JavaScriptSerializer { MaxJsonLength = MaxBytes, RecursionLimit = 8 };
    }

    internal static byte[] Encode(IEnumerable<Wall> source)
    {
        var rows = Collect(source);
        if (rows.Count == 0 || rows.Count > MaxItems)
            throw Invalid();
        var payload = new
        {
            version = 1,
            appId = 431960,
            items = rows.Select(w => new { id = w.Id, title = w.Title, tags = w.Tags, bytes = w.Bytes }).ToArray()
        };
        var bytes = Utf8.GetBytes(Serializer().Serialize(payload));
        if (bytes.Length > MaxBytes)
            throw Invalid();
        return bytes;
    }

    internal static List<Wall> Decode(Stream file)
    {
        if (file.Length <= 0 || file.Length > MaxBytes)
            throw Invalid();
        var raw = new BinaryReader(file).ReadBytes((int)file.Length);
        var doc = Serializer().DeserializeObject(Utf8.GetString(raw).TrimStart('\uFEFF')) as Map;
        if (doc == null || doc.Count != 3 || !Equals(doc["version"], 1) || !Equals(doc["appId"], 431960))
            throw Invalid();
        var items = doc["items"] as object[];
        if (items == null || items.Length == 0 || items.Length > MaxItems)
            throw Invalid();

        var rows = new List<Wall>();
        var seen = new HashSet<string>();
        foreach (var entry in items)
        {
            var row = entry as Map;
            if (row == null || row.Count != 4 || !(row["title"] is string) ||
                !(row["bytes"] is int || row["bytes"] is long))
                throw Invalid();
            var tags = row["tags"] as object[];
            if (tags == null || tags.Length > 20 || tags.Any(t => !(t is string)))
                throw Invalid();
            var item = Project(row["id"] as string, (string)row["title"], tags.Cast<string>(), Convert.ToInt64(row["bytes"]));
            if (seen.Add(item.Id))
                rows.Add(item);
        }
        return rows;
    }
}

public partial class App
{
    static string ManifestLabel(string zh, string en)
    {
        return Strings.English ? en : zh;
    }

    void OpenManifests()
    {
        if (editing)
        {
            Status(Strings.T("请先等待当前操作结束。"));
            return;
        }
        StackPanel body;
        TextBlock footer;
        var dialog = ToolWindow(ManifestLabel("壁纸清单", "Wallpaper lists"), out body, out footer);
        dialog.Resources[typeof(CheckBox)] = win.Resources[typeof(CheckBox)];
        var sources = Section(body, ManifestLabel("选择清单来源", "Choose a source"));
        sources.Children.Add(Note(ManifestLabel(
            "只导出作品 ID、标题、标签和大小。分享前请检查内容。打开清单仅预览，不更改收藏、订阅或本机文件。",
            "Exports only item IDs, titles, tags and sizes. Check before sharing. Opening a list leaves favorites, subscriptions and files unchanged.")));
        var actions = Buttons(sources);
        var view = new StackPanel();
        body.Children.Add(view);
        footer.Text = ManifestLabel("支持 v1 JSON 清单，最多 1,000 项、2 MiB。", "v1 JSON lists · up to 1,000 items and 2 MiB.");
        List<Wall> request = null;
        Action<List<Wall>> preview = rows =>
        {
            view.Children.Clear();
            footer.Text = rows.Count == 0 ? ManifestLabel("没有可导出的工坊作品。", "No Workshop items to export.") :
                ManifestLabel("大小、标题和适配信息仅供参考。请先核实作品来源。", "Estimates only. Verify the source before downloading.");
            if (Workshop.Offline) footer.Text = ManifestLabel("离线模式下仅可预览和导出。", "Offline mode: preview and export only.");
            if (rows.Count > 0)
                ManifestPreview(dialog, view, rows, footer, pending =>
                {
                    if (Workshop.Offline || editing) return;
                    request = pending;
                    dialog.Close();
                });
        };

        ToolButton(actions, ManifestLabel("打开 JSON 清单", "Open JSON"), () =>
        {
            var picker = new OpenFileDialog { Filter = "JSON (*.json)|*.json", CheckFileExists = true };
            if (picker.ShowDialog(dialog) != true)
                return;
            List<Wall> rows;
            try
            {
                using (var file = File.OpenRead(picker.FileName))
                    rows = WallpaperManifest.Decode(file);
            }
            catch (Exception)
            {
                view.Children.Clear();
                footer.Text = ManifestLabel("无法读取清单。请检查 v1 格式、作品 ID 和文件大小。", "Cannot open list. Check v1 format, IDs and file size.");
                return;
            }
            preview(rows);
        });
        ToolButton(actions, Strings.T("本地收藏"), () => preview(WallpaperManifest.Collect(stars)));
        Action<bool> scan = async includeStars =>
        {
            actions.IsEnabled = false;
            view.Children.Clear();
            footer.Text = ManifestLabel("正在扫描已导入作品…", "Scanning imported items…");
            try
            {
                int skipped = 0;
                var library = await Task.Run(() => LocalStore.Read(out skipped));
                if (!dialog.IsVisible) return;
                var items = library.Where(w => !w.Local.Trash && w.Local.Managed && !w.Local.IsCache);
                preview(WallpaperManifest.Collect(includeStars ? items.Concat(stars) : items));
                if (skipped > 0)
                    footer.Text += ManifestLabel(" 扫描跳过 ", " Skipped while scanning: ") + skipped;
            }
            catch (Exception ex) { footer.Text = ex.Message; }
            finally { actions.IsEnabled = true; }
        };
        ToolButton(actions, Strings.T("已导入"), () => scan(false));
        ToolButton(actions, ManifestLabel("合并两者", "Combine both"), () => scan(true));
        dialog.ShowDialog();
        if (request != null && !Workshop.Offline && !editing)
            QueueItems(request);
    }

    void ManifestPreview(Window dialog, StackPanel view, List<Wall> items, TextBlock footer, Action<List<Wall>> download)
    {
        var present = new HashSet<string>(items.Where(w => Workshop.Has(w.Id)).Select(w => w.Id));
        var grades = items.ToDictionary(w => w.Id, w => ScreenFit.Rate(w, screen));
        var choices = new HashSet<string>();
        var summary = Section(view, Summary(items));
        var filters = Buttons(summary);
        var missing = new CheckBox { Content = ManifestLabel("仅缺少项", "Missing only"), Margin = new Thickness(0, 5, 18, 5) };
        var fits = new CheckBox { Content = Strings.T("适合我的屏幕") };
        filters.Children.Add(missing);
        filters.Children.Add(fits);
        var stats = Note("");
        summary.Children.Add(stats);
        var selection = Buttons(summary);
        var pageBar = Buttons(summary);
        var cards = new StackPanel();
        view.Children.Add(cards);
        const int perPage = 8;
        int index = 0;
        var list = new List<Wall>();
        Action render = null;
        Action<IEnumerable<Wall>> enqueue = selected =>
        {
            if (Workshop.Offline || editing) return;
            // The queue may have imported items since this preview opened.
            var pending = WallpaperManifest.Missing(selected, Workshop.Has);
            if (pending.Count > 0)
                download(pending);
            else
            {
                present.UnionWith(selected.Select(w => w.Id));
                render();
                footer.Text = ManifestLabel("所选作品已全部导入。", "All selected items are already imported.");
            }
        };
        var prev = ToolButton(pageBar, Strings.T("‹   上一页"), () => { index--; render(); });
        var next = ToolButton(pageBar, Strings.T("下一页   ›"), () => { index++; render(); });
        var pageLabel = Note("");
        pageLabel.VerticalAlignment = VerticalAlignment.Center;
        pageBar.Children.Add(pageLabel);
        ToolButton(selection, ManifestLabel("全选匹配项", "Select matches"), () =>
        {
            choices.UnionWith(list.Select(w => w.Id));
            render();
        });
        ToolButton(selection, Strings.T("取消勾选"), () => { choices.Clear(); render(); });
        var save = ToolButton(selection, ManifestLabel("导出所选", "Export selected"), () =>
        {
            var bytes = WallpaperManifest.Encode(items.Where(w => choices.Contains(w.Id)));
            var picker = new SaveFileDialog { FileName = "wallpapers.json", DefaultExt = ".json", Filter = "JSON (*.json)|*.json", OverwritePrompt = true };
            if (picker.ShowDialog(dialog) != true) return;
            if (!String.Equals(Path.GetExtension(picker.FileName), ".json", StringComparison.OrdinalIgnoreCase))
                throw new IOException(ManifestLabel("请使用 .json 扩展名。", "Use the .json extension."));
            File.WriteAllBytes(picker.FileName, bytes);
            footer.Text = ManifestLabel("已导出 ", "Exported ") + choices.Count + " · " + Path.GetFileName(picker.FileName);
        });
        var queue = ToolButton(selection, ManifestLabel("下载所选缺少项", "Queue missing"),
            () => enqueue(items.Where(w => choices.Contains(w.Id))));
        queue.ToolTip = ManifestLabel("仅将所选作品中尚未导入的项目加入下载队列。",
            "Only queue selected items that are missing from this library.");
        Action update = () =>
        {
            var selected = items.Where(w => choices.Contains(w.Id)).ToList();
            var pending = selected.Where(w => !present.Contains(w.Id)).ToList();
            save.IsEnabled = choices.Count > 0;
            queue.IsEnabled = !Workshop.Offline && pending.Count > 0;
            stats.Text = ManifestLabel("匹配 ", "Matches ") + list.Count + "   ·   " +
                Strings.T("已选 ") + Summary(selected);
            if (selected.Count > 0)
            {
                int unknown = pending.Count(w => w.Bytes <= 0);
                stats.Text += ManifestLabel("\n待下载 ", "\nMissing ") + pending.Count +
                    ManifestLabel("   ·   跳过已导入 ", "   ·   Skipping imported ") + (selected.Count - pending.Count);
                if (pending.Count > 0)
                    stats.Text += ManifestLabel("   ·   预计 ", "   ·   Estimated ") +
                        (unknown == pending.Count ? Strings.T("未知") : LocalStore.Format(pending.Sum(w => w.Bytes))) +
                        (unknown > 0 && unknown < pending.Count ? " + " + unknown + ManifestLabel(" 项大小未知", " unknown") : "");
            }
        };
        render = () =>
        {
            cards.Children.Clear();
            prev.IsEnabled = index > 0;
            next.IsEnabled = (index + 1) * perPage < list.Count;
            pageLabel.Text = (list.Count == 0 ? 0 : index + 1) + " / " + ((list.Count + perPage - 1) / perPage);
            update();
            foreach (var item in list.Skip(index * perPage).Take(perPage))
            {
                var card = Section(cards, item.Title);
                var grade = grades[item.Id];
                bool has = present.Contains(item.Id);
                var label = (has ? Strings.T("已导入") : ManifestLabel("本机缺少", "Missing")) + " · " + item.Id + " · " +
                    grade.Label + " · " + (item.Bytes > 0 ? LocalStore.Format(item.Bytes) : Strings.T("未知"));
                card.Children.Add(Note(label));
                var row = Buttons(card);
                var check = new CheckBox { Content = ManifestLabel("选中", "Select"), IsChecked = choices.Contains(item.Id), Margin = new Thickness(0, 5, 15, 0) };
                check.Checked += delegate { choices.Add(item.Id); update(); };
                check.Unchecked += delegate { choices.Remove(item.Id); update(); };
                row.Children.Add(check);
                ToolButton(row, Strings.T("原作页面"), () => System.Diagnostics.Process.Start(item.Link), !Workshop.Offline);
                if (!has)
                    ToolButton(row, Strings.T("下载到本机"), () => enqueue(new[] { item }), !Workshop.Offline);
            }
        };
        Action filter = () =>
        {
            index = 0;
            list = items.Where(w => (missing.IsChecked != true || !present.Contains(w.Id)) &&
                (fits.IsChecked != true || grades[w.Id].Accept("适合我的屏幕"))).ToList();
            choices.Clear();
            render();
        };
        missing.Click += delegate { filter(); };
        fits.Click += delegate { filter(); };
        filter();
    }
}
