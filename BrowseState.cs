using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

public partial class App
{
    class BrowseFilter
    {
        public string Name, Mode, Query, Exclude, Limit;
        public int[] Choices;
        public bool[] Flags;
        public int Page, RiskFilter;
        public double Offset;
    }

    class BrowseEntry
    {
        public string Id, Title;
    }

    class BrowseData
    {
        public bool Record = true, Resume = true;
        public BrowseFilter Last;
        public List<BrowseFilter> Presets = new List<BrowseFilter>();
        public List<BrowseEntry> Recent = new List<BrowseEntry>();
        public List<string> Items = new List<string>(), Authors = new List<string>(), Words = new List<string>();

        public void Visit(Wall item)
        {
            if (!Record || item == null || !Workshop.Valid(item.Id)) return;
            Recent.RemoveAll(x => x.Id == item.Id);
            string title = item.Title ?? item.Id;
            Recent.Insert(0, new BrowseEntry { Id = item.Id, Title = title.Substring(0, Math.Min(180, title.Length)) });
            if (Recent.Count > 100) Recent.RemoveRange(100, Recent.Count - 100);
        }
    }

    static readonly string[] browseChoices = { "Sort", "Kind", "Age", "Resolution", "Genre", "FitFilter", "ResourceFilter", "LocalSource", "LocalType", "VideoFilter", "LocalSort" };
    static readonly string[] browseFlags = { "Audio", "Custom", "Approved", "Hide", "OnlyCache" };
    BrowseData browse = new BrowseData();
    string browsePath;
    bool browseLocked;

    bool Blocked(Wall w)
    {
        if (browse.Items.Contains(w.Id) || browse.Authors.Contains(w.AuthorId)) return true;
        if (browse.Words.Count == 0) return false;
        string text = w.Title + " " + String.Join(" ", w.Tags ?? new string[0]);
        return browse.Words.Any(word => text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    void RememberVisit(Wall w)
    {
        if (mode != "Offline" || (w.Local != null && w.Local.Managed && !w.Local.Trash))
            browse.Visit(w);
    }

    BrowseFilter Snapshot(string name)
    {
        string query = Text("Query");
        if (query.Length > 250 || query.Contains("://") || query.Contains("\\") || Workshop.Valid(query)) query = "";
        return new BrowseFilter {
            RiskFilter = Index("RiskFilter"), Name = name, Mode = mode, Query = query, Limit = Text("Limit"),
            Exclude = Text("Exclude").Substring(0, Math.Min(Text("Exclude").Length, 2000)),
            Choices = browseChoices.Select(Index).ToArray(), Flags = browseFlags.Select(On).ToArray(),
            Page = name == null ? page : 1,
            Offset = name == null ? Get<ScrollViewer>("Scroll").VerticalOffset : 0
        };
    }

    bool Usable(BrowseFilter view)
    {
        return view != null && (view.Mode == "Online" || view.Mode == "Offline" || view.Mode == "Saved") &&
            view.RiskFilter >= 0 && view.RiskFilter <= 2 && view.Page > 0 && view.Page <= 100000 && view.Offset >= 0 && view.Offset < 100000 &&
            view.Query != null && view.Query.Length <= 250 && view.Limit != null && view.Exclude != null &&
            view.Choices != null && view.Choices.Length == browseChoices.Length &&
            view.Flags != null && view.Flags.Length == browseFlags.Length &&
            browseChoices.Select((key,i) => view.Choices[i] >= 0 && view.Choices[i] < choiceKeys[key].Length).All(ok => ok);
    }

    void ApplyBrowse(BrowseFilter view)
    {
        mode = view.Mode;
        suppressFit = settingView = true;
        try
        {
            Get<ComboBox>("RiskFilter").SelectedIndex = view.RiskFilter;
            for (int i = 0; i < browseChoices.Length; ++i)
                Get<ComboBox>(browseChoices[i]).SelectedIndex = view.Choices[i];
            for (int i = 0; i < browseFlags.Length; ++i)
                Get<CheckBox>(browseFlags[i]).IsChecked = view.Flags[i];
            if (Workshop.Offline) Get<CheckBox>("OnlyCache").IsChecked = true;
            Get<TextBox>("Query").Text = view.Query;
            Get<TextBox>("Exclude").Text = view.Exclude;
            Get<TextBox>("Limit").Text = view.Limit;
        }
        finally { suppressFit = settingView = false; }
    }

    async Task RestoreBrowse()
    {
        var last = browse.Last;
        if (!browse.Resume || !Usable(last) || last.Mode != mode)
        {
            await Load(1);
            return;
        }
        bool filtered = last.RiskFilter != 0 || last.Page > 1 || last.Query.Length > 0 || last.Limit.Length > 0 || last.Exclude.Length > 0 ||
            last.Flags.Any(x => x) || last.Choices.Take(7).Any(x => x != 0) ||
            browse.Items.Count + browse.Authors.Count + browse.Words.Count > 0;
        if (mode == "Online" && !Workshop.Offline && !last.Flags[4] && filtered &&
            !Confirm(win, String.Format(Caption("恢复上次的搜索条件并联网加载第 {0} 页？可能连续请求多个工坊页面。选择否将只查看浏览缓存。",
                "Resume your search on page {0} online? This can request multiple Workshop pages. Choose No to use cache only."), last.Page)))
        {
            ApplyBrowse(last);
            Get<CheckBox>("OnlyCache").IsChecked = true;
        }
        else ApplyBrowse(last);
        var pending = Load(last.Page);
        // The local scan builds its cards in a separate render pass after the worker returns.
        int version = epoch + (mode == "Offline" && !pending.IsCompleted ? 1 : 0);
        await pending;
        if (epoch == version && page == last.Page && mode == last.Mode)
        {
            var scroll = Get<ScrollViewer>("Scroll");
            scroll.UpdateLayout();
            scroll.ScrollToVerticalOffset(last.Offset);
        }
    }

    void SaveBrowse()
    {
        if (browseLocked || browsePath == null) return;
        SaveFolderJson(browsePath, browse);
        BackupBrowse();
    }

    BrowseData ReadBrowse(string path)
    {
        var data = new JavaScriptSerializer().Deserialize<BrowseData>(File.ReadAllText(path));
        if (data == null || data.Recent == null || data.Presets == null || data.Authors == null ||
            data.Items == null || data.Words == null || !data.Authors.All(Workshop.Valid) ||
            !data.Items.All(Workshop.Valid) || data.Words.Any(String.IsNullOrWhiteSpace) ||
            data.Recent.Any(r => r == null || !Workshop.Valid(r.Id) || r.Title == null) ||
            data.Presets.Any(p => !Usable(p) || String.IsNullOrWhiteSpace(p.Name)))
            throw new InvalidDataException("browse.json");
        return data;
    }

    void InitBrowse(bool test)
    {
        if (!test)
        {
            browsePath = Path.Combine(Workshop.Data, "browse.json");
            try { if (File.Exists(browsePath)) browse = ReadBrowse(browsePath); }
            catch (Exception ex) { browseLocked = true; ShowError(ex); }
            win.Closed += delegate
            {
                try
                {
                    browse.Last = browse.Resume ? Snapshot(null) : null;
                    SaveBrowse();
                }
                catch (Exception ex) { ShowError(ex); }
            };
        }
        B("BrowseTools").Click += async delegate
        {
            if (browseLocked) { Status(Caption("请检查 browse.json 文件。", "Check browse.json.")); return; }
            if (editing) { Status(Strings.T("请先等待当前操作结束。")); return; }
            StopWarm();
            bool reload = false;
            BrowseFilter next = null;
            try
            {
                BrowseDialog(() => reload = true, view => next = view).ShowDialog();
                SaveBrowse();
                if (next != null) ApplyBrowse(next);
                if (next != null || (reload && mode == "Online")) await Load(1);
                else BeginWarm();
            }
            catch (Exception ex) { ShowError(ex); }
        };
    }
}
