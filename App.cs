using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Reflection;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Web.Script.Serialization;

public partial class App
{
    Window win;
    T Get<T>(string key)
        where T : class
    {
        return (T)win.FindName(key);
    }

    Button B(string key)
    {
        return Get<Button>(key);
    }

    TextBlock T(string key)
    {
        return Get<TextBlock>(key);
    }

    string Text(string key)
    {
        return Get<TextBox>(key).Text.Trim();
    }

    bool On(string key)
    {
        return Get<CheckBox>(key).IsChecked == true;
    }

    int Index(string key)
    {
        return Get<ComboBox>(key).SelectedIndex;
    }

    string Pick(string key)
    {
        return Index(key) <= 0 ? "" : choiceKeys[key][Index(key)].Split('|').Last().Trim();
    }

    void Choices(string key, string items)
    {
        var c = Get<ComboBox>(key);
        choiceKeys[key] = items.Split(';');
        c.ItemsSource = Strings.T(items).Split(';');
        c.SelectedIndex = 0;
    }

    void Status(string s)
    {
        T("Status").Text = s;
    }

    int page = 1, pages = 1, epoch;
    string mode = "Online";
    DisplaySize screen;
    List<Wall> candidates;
    WorkshopPages onlinePages;
    CancellationTokenSource scanning;
    int resumePage;
    string sourceProblem;
    int sourceSkipped;
    Func<List<Wall>> offlineFallback;
    Func<WorkshopPages, CancellationToken, Task> readSource = ReadSource;
    bool suppressFit;
    System.Windows.Threading.DispatcherTimer monitorTimer;
    bool busy;
    Wall selected;
    Border active;
    Dictionary<Wall, Image> pics = new Dictionary<Wall, Image>();
    Dictionary<Wall, ImageSource> loadedThumbs = new Dictionary<Wall, ImageSource>();
    List<Wall> stars = new List<Wall>();
    string favoriteFile = Path.Combine(Workshop.Data, "favorites.json");
    SemaphoreSlim slots = new SemaphoreSlim(5);
    static SolidColorBrush ColorOf(string hex)
    {
        return Palette.Brush(hex);
    }

    static void ShowError(Exception ex)
    {
        MessageBox.Show(ex.GetBaseException().Message, "WE Lite", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    [STAThread]
    static int Main(string[] args)
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        ServicePointManager.DnsRefreshTimeout = 15000;
        ServicePointManager.DefaultConnectionLimit = 8;
        bool test = args.Contains("--showcase") || args.Contains("--test") || args.Contains("--check-search") || args.Contains("--layout") || args.Contains("--fit") || args.Contains("--paging");
        try
        {
            var app = new Application();
            bool ci = args.Contains("--ci");
            var testing = test || args.Contains("--library");
            if (ci)
            {
                if (!testing || args.Contains("--live") || args.Contains("--test")) return 2;
                var fixture = Path.GetFullPath(Path.Combine("bin", "test-" + Guid.NewGuid().ToString("N").Substring(0, 10)));
                if (Directory.Exists(fixture)) return 2;
                Workshop.Data = Path.Combine(fixture, "data");
                Workshop.Root = Path.Combine(fixture, "root");
                Workshop.Cmd = Path.Combine(Workshop.Data, "SteamCMD", "steamcmd.exe");
                Directory.CreateDirectory(Workshop.Data);
                Demo(Path.Combine(Workshop.Root, "projects", "defaultprojects"), "901", 128);
            }
            if (!testing) Portable.Prepare();
            var ui = new App();
            Languages.Load(testing && !args.Contains("--spanish"));
            Appearance.Read(testing, args);
            if (testing && args.Contains("--spanish"))
            {
                Languages.Select("es");
                if (Strings.T("搜索") != "Buscar") throw new InvalidDataException("Spanish language pack unavailable");
            }
            Palette.Apply(Appearance.Theme, true);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                ui.win = (Window)XamlReader.Load(stream);
            if (args.Contains("--library"))
                return ui.LibraryTest(app);
            if (args.Contains("--paging"))
                return ui.TestPaging(app, args.Contains("--live"));
            if (test)
            {
                ui.Init(true);
                if (args.Contains("--showcase")) ui.Showcase(Strings.English);
                else if (args.Contains("--fit"))
                    ui.CheckFit();
                else if (args.Contains("--layout"))
                    ui.LayoutTest();
                else if (args.Contains("--check-search"))
                    ui.CheckSearch(ci);
                else
                    ui.Check();
                return 0;
            }

            Directory.CreateDirectory(Workshop.Data);
            ui.Init(false);
            ui.win.Loaded += async delegate
            {
                ui.ReadDisplay();
                await ui.StartManager();
                ui.CheckAtStartup();
            };
            app.Run(ui.win);
            return 0;
        }
        catch (Exception e)
        {
            if (test || args.Contains("--library"))
                File.WriteAllText("test.log", e.ToString());
            else
                ShowError(e);
            return 1;
        }
    }

    void Init(bool test)
    {
        InitAppearance(test);
        InitWorkspace();
        InitCenters(test);
        InitPreferences();
        InitPortable(test);
        InitDiagnostics(test);
        InitDownloads();
        InitSecurity(test);
        InitScanHistory(test);
        B("ScanItem").Click += delegate { ScanSelected(); };
        InitStorage(test);
        InitVersions();
        InitGallery(test);
        InitRanking(test);
        InitLibrary();
        if (!test)
            ReadName();
        B("Account").Click += delegate
        {
            BuildLoginDialog(false).ShowDialog();
        };
        Get<CheckBox>("Prefetch").Checked += delegate
        {
            BeginWarm();
        };
        Get<CheckBox>("Prefetch").Unchecked += delegate
        {
            StopWarm();
        };
        win.Closed += delegate
        {
            CancelScan();
        };
        InitDisplayPreview(test);
        ReadDisplay();
        Choices("ResourceFilter", "不限资源;轻量 ≤ 50 MB;大小 ≤ 100 MB;排除视频;视频 ≤ 1080p");
        Get<ComboBox>("ResourceFilter").SelectionChanged += delegate
        {
            if (!suppressFit && !settingView) Refilter();
        };
        Choices("FitFilter", "全部适配程度;适合我的屏幕;仅完美适配;16:10;16:9;21:9 超宽屏;32:9 超宽屏;9:16 竖屏;动态分辨率;4K 及以上;2K 及以上;1080p 及以上");
        Get<ComboBox>("FitFilter").SelectionChanged += delegate
        {
            if (!suppressFit)
                Refilter();
        };
        B("PauseScan").Click += async delegate
        {
            if (scanning != null)
            {
                scanning.Cancel();
                return;
            }

            if (onlinePages != null)
                await FillPage(resumePage);
        };
        if (!test)
        {
            monitorTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            monitorTimer.Tick += delegate
            {
                if (win.WindowState != WindowState.Minimized)
                    ReadDisplay();
                Palette.Apply(Appearance.Theme);
            };
            monitorTimer.Start();
            win.Closed += delegate
            {
                monitorTimer.Stop();
            };
            var area = SystemParameters.WorkArea;
            win.MinWidth = Math.Min(win.MinWidth, area.Width);
            win.MinHeight = Math.Min(win.MinHeight, area.Height);
            win.Width = Math.Min(win.Width, area.Width - 16);
            win.Height = Math.Min(win.Height, area.Height - 16);
        }

        Get<WrapPanel>("Cards").SizeChanged += delegate
        {
            FitCards();
        };
        Choices("Sort", "本周热门;最新发布;最近更新;订阅最多;评分最高");
        Choices("RiskFilter", "全部风险等级;仅低风险;隐藏高风险");
        Choices("Kind", "全部类型;场景 | Scene;视频 | Video;网页 | Web");
        Choices("Age", "全部公开分级;所有人 | Everyone;有争议 | Questionable;成人 | Mature");
        B("Retry").Click += async delegate
        {
            Get<CheckBox>("OnlyCache").IsChecked = false;
            await Load(1);
        };
        Choices("Resolution", "所有分辨率;1920 x 1080;2560 x 1440;3840 x 2160;Ultrawide 3440 x 1440;Dual 3840 x 1080;Portrait 1080 x 1920;Dynamic resolution");
        Choices("Genre", "全部题材;风景 | Landscape;自然 | Nature;动漫 | Anime;游戏 | Game;科技 | Technology;抽象 | Abstract;科幻 | Sci-Fi;赛博朋克 | Cyberpunk;像素 | Pixel art;放松 | Relaxing;奇幻 | Fantasy;音乐 | Music;动物 | Animal;车辆 | Vehicle;复古 | Retro");
        if (!test) InitRecovery();
        if (!test && File.Exists(favoriteFile))
        {
            try
            {
                stars = new JavaScriptSerializer { MaxJsonLength = 12000000 }.Deserialize<List<Wall>>(File.ReadAllText(favoriteFile));
                if (stars == null || stars.Any(w => !Workshop.ValidRemote(w)))
                    throw new InvalidDataException("favorites.json");
            }
            catch (Exception ex)
            {
                stars = new List<Wall>();
                foldersLocked = true;
                ShowError(ex);
            }
        }
        InitFolders(test);
        foreach (var key in new[]
        {
            "Online",
            "Offline",
            "Saved"
        }

        )
            B(key).Click += async delegate
            {
                mode = key;
                Get<TextBox>("Query").Clear();
                await Load(1);
            };
        B("Filter").Click += async delegate
        {
            await Load(1);
        };
        B("Reset").Click += async delegate
        {
            suppressFit = true;
            Get<ComboBox>("ResourceFilter").SelectedIndex = 0;
            Get<ComboBox>("FitFilter").SelectedIndex = 0;
            suppressFit = false;
            foreach (var c in Get<StackPanel>("Filters").Children)
            {
                if (c is ComboBox)
                    ((ComboBox)c).SelectedIndex = 0;
                if (c is TextBox)
                    ((TextBox)c).Clear();
                if (c is CheckBox)
                    ((CheckBox)c).IsChecked = false;
            }

            Get<TextBox>("Query").Clear();
            await Load(1);
        };
        B("Next").Click += async delegate
        {
            await Navigate(page + 1);
        };
        B("Prev").Click += async delegate
        {
            await Navigate(page - 1);
        };
        B("Search").Click += async delegate
        {
            await Search();
        };
        Get<TextBox>("Query").KeyDown += async (s, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter)
                await Search();
        };
        B("Action").Click += async delegate
        {
            var item = selected;
            if (item == null)
                return;
            if (item.Local != null && (item.Local.Trash || item.Local.IsCache))
            {
                await Manage(new[] { item }, false, !item.Local.Trash);
                return;
            }

            if (item.Project != null || Workshop.Has(item.Id))
                Apply(item);
            else
                QueueItems(new[] { item });
        };
        B("Fav").Click += delegate
        {
            try { ToggleFavorite(selected); }
            catch (Exception ex) { ShowError(ex); }
        };
        B("AssignFolder").Click += delegate
        {
            try { AssignFolders(selected); }
            catch (Exception ex) { ShowError(ex); }
        };
        B("CheckUpdates").Click += delegate { ShowUpdates(); };
        B("Open").Click += delegate
        {
            try
            {
                if (selected != null && Workshop.Valid(selected.Id))
                    Process.Start(selected.Link);
            }
            catch (Exception e)
            {
                ShowError(e);
            }
        };
        B("Folder").Click += delegate
        {
            try
            {
                string folder = selected != null && selected.Local != null ? selected.Local.Dir : Workshop.Backup;
                if (!Directory.Exists(folder))
                    throw new IOException(Strings.T("目录已变化，请重新扫描。"));
                Process.Start("explorer.exe", "\"" + folder + "\"");
            }
            catch (Exception e)
            {
                ShowError(e);
            }
        };
        win.Closing += (s, e) =>
        {
            if ((busy && !(paused && currentJob == null && queueFile != null && !queueWarning)) || editing)
            {
                e.Cancel = true;
                Status(busy ? Caption("请在下载队列取消剩余任务，或等待导入完成。", "Cancel pending tasks in Downloads or wait for import to finish.") : Strings.T("请先等待当前操作结束。"));
            }
        };
        Select(null, null);
        InitBrowse(test);
        if (!test) RestoreJobs();
    }

    async Task Search()
    {
        string q = Text("Query");
        if (mode == "Offline")
        {
            if (localRows != null)
                FilterLocal(1);
            return;
        }

        var m = Regex.Match(q, @"^https?://steamcommunity\.com/(?:sharedfiles|workshop)/filedetails/\?(?:[^#]*&)?id=([0-9]+)(?:[&#].*)?$");
        if (m.Success || Regex.IsMatch(q, @"^\d{8,19}$"))
        {
            string id = m.Success ? m.Groups[1].Value : q;
            if (Workshop.Has(id))
            {
                suppressFit = true;
                Get<ComboBox>("ResourceFilter").SelectedIndex = 0;
                Get<ComboBox>("FitFilter").SelectedIndex = 0;
                suppressFit = false;
                Get<ComboBox>("LocalSource").SelectedIndex = 0;
                Get<ComboBox>("LocalType").SelectedIndex = 0;
                Get<ComboBox>("VideoFilter").SelectedIndex = 0;
                mode = "Offline";
                Get<TextBox>("Query").Text = id;
                await Load(1);
            }
            else
                QueueItems(new[] { new Wall { Id = id, Title = Strings.T("工坊作品 ") + id } });
        }
        else
            await Load(1);
    }

    async Task Navigate(int requested)
    {
        if (onlinePages != null)
            await FillPage(requested);
        else if (candidates != null)
            ShowResults(requested);
    }

    async void Refilter()
    {
        if (onlinePages != null)
        {
            onlinePages.Refit(screen, FitChoice(), Index("ResourceFilter"));
            await FillPage(1);
        }
        else if (candidates != null)
            ShowResults(1);
    }

    void CancelScan()
    {
        StopWarm();
        if (scanning != null)
            scanning.Cancel();
        scanning = null;
        B("PauseScan").Visibility = Visibility.Collapsed;
    }

    void ScanProgress(WorkshopPages data, int requested)
    {
        int found = Math.Min(30, Math.Max(0, data.Count - (requested - 1) * 30));
        T("Page").Text = Strings.T("第 ") + requested + Strings.T(" 页   ·   ") + found + Strings.T(" / 30 张");
        T("Tip").Text = Strings.T("已查工坊 ") + data.Scanned + Strings.T(" 页   ·   共匹配 ") + data.Count + Strings.T(" 张");
    }

    static async Task ReadSource(WorkshopPages data, CancellationToken token)
    {
        if (data.Scanned > 0)
            await Task.Delay(480, token);
        string html = await Workshop.Fetch(data.NextUrl, token);
        token.ThrowIfCancellationRequested();
        int total = 0;
        int expected = data.Scanned + 1;
        var fresh = await Task.Run(() => Workshop.Read(html, out total, expected), token);
        token.ThrowIfCancellationRequested();
        data.Append(fresh, total);
        await Task.Run(() =>
        {
            lock (cacheLock)
                Workshop.Remember(fresh);
        });
    }

    async Task FillPage(int requested)
    {
        CancelScan();
        var data = onlinePages;
        var run = scanning = new CancellationTokenSource();
        int version = ++epoch;
        string failure = null;
        try
        {
            B("Prev").IsEnabled = B("Next").IsEnabled = false;
            B("PauseScan").Content = Strings.T("暂停");
            B("PauseScan").Visibility = data.NeedsMore(requested) ? Visibility.Visible : Visibility.Collapsed;
            Select(null, null);
            Get<WrapPanel>("Cards").Children.Clear();
            ClearDownloadPicks();
            pics.Clear();
            Get<ScrollViewer>("Scroll").ScrollToTop();
            while (true)
            {
                ScanProgress(data, requested);
                foreach (var w in data.Slice(requested).Skip(pics.Count))
                    Card(w, version);
                if (!data.NeedsMore(requested))
                    break;
                Status(Strings.T("正在读取工坊第 ") + (data.Scanned + 1) + Strings.T(" 页，匹配满 30 张后自动停止。"));
                await readSource(data, run.Token);
                run.Token.ThrowIfCancellationRequested();
            }
        }
        catch (Exception e)
        {
            failure = run.IsCancellationRequested ? Strings.T("已暂停") : Workshop.Explain(e);
        }
        finally
        {
            if (scanning == run)
                scanning = null;
            run.Dispose();
        }

        if (version != epoch || data != onlinePages)
            return;
        bool paused = failure != null;
        resumePage = requested;
        B("PauseScan").Visibility = paused ? Visibility.Visible : Visibility.Collapsed;
        B("PauseScan").Content = Strings.T("继续");
        if (requested > data.LastPage)
        {
            requested = data.LastPage;
            foreach (var w in data.Slice(requested))
                Card(w, version);
        }

        EmptyState();
        RankPage();
        page = requested;
        ScanProgress(data, page);
        T("Page").Text = Strings.T("第 ") + page + Strings.T(" 页") + (data.End ? Strings.T(" / 共 ") + data.LastPage + Strings.T(" 页") : "") + "   ·   " + pics.Count + Strings.T(" 张");
        B("Prev").IsEnabled = page > 1;
        B("Next").IsEnabled = page < data.LastPage || (!data.End && !paused);
        if (paused && data.Scanned == 0 && failure != Strings.T("已暂停") && offlineFallback != null)
        {
            onlinePages = null;
            sourceProblem = failure;
            sourceSkipped = 0;
            candidates = offlineFallback();
            B("PauseScan").Visibility = Visibility.Collapsed;
            ShowResults(1);
        }
        else if (paused)
            Status(failure + Strings.T("。已保留找到的作品，点击「继续」接着搜索。"));
        else if (data.Conflict)
            Status(Caption("资源限制与壁纸类型或分辨率冲突，请调整筛选。", "Resource filter conflicts with type or resolution. Adjust the filters."));
        else if (data.End && page == data.LastPage)
            Status(Strings.T("已到工坊结果末尾，共匹配 ") + data.Count + Strings.T(" 张。"));
        else
            Status(Strings.T("已凑满 30 张。下一页会先显示已找到的剩余作品。"));
        if (!paused && !data.Conflict)
            BeginWarm();
    }

    async Task Load(int requested)
    {
        CancelScan();
        onlinePages = null;
        offlineFallback = null;
        localRows = null;
        marks.Clear();
        marked.Clear();
        UpdateMarks();
        candidates = null;
        loadedThumbs.Clear();
        thumbOrder.Clear();
        localNext = null;
        int version = ++epoch;
        string q = Text("Query");
        string problem = null;
        try
        {
            foreach (var key in new[]
            {
                "Online",
                "Offline",
                "Saved"
            }

            )
                B(key).Background = ColorOf(mode == key ? "#286E86" : "#283345");
            Get<DockPanel>("FilterPane").IsEnabled = mode == "Online";
            Get<Border>("LocalPanel").Visibility = Visible(mode == "Offline");
            Get<Border>("WorkshopPanel").Visibility = Visible(mode == "Online");
            Get<Border>("FolderPane").Visibility = Visible(mode == "Saved");
            Get<TextBox>("Query").ToolTip = mode == "Offline" ? Strings.T("按名称、标签或作品 ID 搜索本机壁纸") : Strings.T("输入关键词搜索，或粘贴创意工坊链接 / 数字 ID 下载");
            T("Empty").Visibility = Visibility.Collapsed;
            B("Next").IsEnabled = B("Prev").IsEnabled = false;
            Status(Strings.T("正在读取壁纸…"));
            Select(null, null);
            Get<WrapPanel>("Cards").Children.Clear();
            ClearDownloadPicks();
            pics.Clear();
            Get<ScrollViewer>("Scroll").ScrollToTop();
            List<Wall> items;
            int skipped = 0;
            if (mode == "Online")
            {
                string sort = new[]
                {
                    "trend",
                    "mostrecent",
                    "lastupdated",
                    "totaluniquesubscribers",
                    "toprated"
                }[Index("Sort")];
                if (!Workshop.Offline) Workshop.Reconnect(Text("Proxy"));
                string age = Pick("Age");
                var tags = new[]
                {
                    Pick("Kind"),
                    Pick("Genre"),
                    Pick("Resolution"),
                    age,
                    On("Audio") ? "Audio responsive" : "",
                    On("Custom") ? "Customizable" : "",
                    On("Approved") ? "Approved" : ""
                };
                int max;
                int.TryParse(Text("Limit"), out max);
                bool hide = On("Hide");
                var excluded = Text("Exclude").Split(',', '，').Select(x => x.Trim()).Where(x => x != "").ToArray();
                int riskSelection = Index("RiskFilter");
                if ((riskSelection == 1 && tags[0] != "" && tags[0] != "Video") || (riskSelection == 2 && tags[0] == "Web"))
                {
                    candidates = new List<Wall>();
                    ShowResults(1);
                    Status(Caption("类型和风险筛选冲突。", "Type and risk filters conflict."));
                    return;
                }
                if (riskSelection == 1) tags[0] = "Video";
                Func<Wall, bool> allowed = x => MatchesRisk(x, riskSelection) && !Blocked(x) && (age == "" || x.Tags.Contains(age, StringComparer.OrdinalIgnoreCase)) && (max <= 0 || x.Bytes <= max * 1048576L) && (!hide || !Workshop.Has(x.Id)) && !excluded.Any(t => (x.Title + " " + String.Join(" ", x.Tags)).IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0);
                offlineFallback = () => Workshop.Cached().Where(w => Workshop.Matches(w, q, tags) && allowed(w)).ToList();
                if (!Workshop.Offline && !On("OnlyCache"))
                {
                    onlinePages = new WorkshopPages(p => Workshop.Url(p, sort, q, tags), allowed, Pick("Kind"));
                    onlinePages.Refit(screen, FitChoice(), Index("ResourceFilter"));
                    await FillPage(requested);
                    return;
                }

                problem = Strings.T("已选择离线模式");
                items = offlineFallback();
            }
            else if (mode == "Offline")
            {
                var rows = await Task.Run(() => LocalStore.Read(out skipped));
                if (version != epoch)
                    return;
                localRows = rows;
                sourceProblem = null;
                sourceSkipped = skipped;
                FilterLocal(requested);
                return;
            }
            else
            {
                items = FolderItems();
                items.RemoveAll(x => (x.Title + " " + x.Id).IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0);
            }

            candidates = items;
            sourceProblem = problem;
            sourceSkipped = skipped;
            ShowResults(requested);
        }
        catch (Exception ex)
        {
            if (version == epoch)
            {
                EmptyState();
                Status(Strings.T("读取失败 · ") + ex.GetBaseException().Message);
                T("Page").Text = Strings.T("请重新搜索");
            }
        }
    }

    void ReadDisplay()
    {
        var next = TargetSize();
        if (screen != null && screen.Width == next.Width && screen.Height == next.Height)
            return;
        screen = next;
        T("ScreenInfo").Text = screen.Width > 0 ? Caption("目标屏幕  ", "Target  ") + screen : Strings.T("未识别屏幕尺寸");
        Refilter();
    }

    void ShowResults(int requested)
    {
        StopWarm();
        marks.Clear();
        marked.Clear();
        int version = ++epoch;
        string problem = sourceProblem;
        int skipped = sourceSkipped;
        string choice = FitChoice();
        int resource = Index("ResourceFilter");
        var items = candidates.Where(w => ResourceFilter.Matches(w, resource) && ScreenFit.Rate(w, screen).Accept(choice)).ToList();
        T("Tip").Text = (mode == "Offline" ? Strings.T("本机壁纸") : mode == "Saved" ? Strings.T("本地收藏") : Strings.T("浏览缓存")) + Strings.T("  ·  匹配 ") + items.Count + " / " + candidates.Count + Strings.T(" 张");
        int count = Math.Max(1, (items.Count + 29) / 30);
        requested = Math.Min(count, requested);
        localNext = items.Skip(requested * 30).Take(30).ToList();
        items = items.Skip((requested - 1) * 30).Take(30).ToList();
        Select(null, null);
        Get<WrapPanel>("Cards").Children.Clear();
        ClearDownloadPicks();
        pics.Clear();
        Get<ScrollViewer>("Scroll").ScrollToTop();
        page = requested;
        pages = count;
        T("Page").Text = (problem == null ? "" : Strings.T("离线缓存   ")) + page + "   /   " + pages + "     ·     " + items.Count + Strings.T(" 张");
        B("Prev").IsEnabled = page > 1;
        B("Next").IsEnabled = page < pages;
        foreach (var w in items)
            Card(w, version);
        EmptyState();
        RankPage();
        UpdateMarks();
        BeginWarm();
        if (mode == "Offline")
        {
            Status((items.Count == 0 ? Strings.T("当前范围没有匹配的项目，请检查筛选条件。") : Strings.T("点击卡片查看详情，勾选右上角可批量管理。")) + (skipped == 0 ? "" : Strings.T(" 已跳过 ") + skipped + Strings.T(" 个不可读或不支持的项目。")));
            return;
        }

        if (problem != null)
        {
            Status(problem + Strings.T("。当前只搜索本地缓存，未获取在线结果。"));
            return;
        }

        if (items.Count == 0 && candidates.Count > 0)
        {
            Status(Strings.T("未匹配当前适配条件，请换一页或选择「全部适配程度」。"));
            return;
        }

        if (mode == "Online" && items.Count == 0 && Pick("Age") != "")
        {
            Status(Strings.T("本页没有匹配该分级的公开作品。工坊浏览未登录，部分内容可能不可见。"));
            return;
        }

        Status((items.Count == 0 ? Strings.T("本页没有匹配作品，可尝试下一页或清空筛选。") : Strings.T("点击作品查看详情。收藏仅保存在本机。")) + (skipped > 0 ? Strings.T("  跳过 ") + skipped + Strings.T(" 个不支持的项目。") : "") + (busy ? Strings.T("  SteamCMD 正在运行。") : ""));
    }

    void FitCards()
    {
        var panel = Get<WrapPanel>("Cards");
        if (panel.ActualWidth < 1)
            return;
        int columns = Math.Max(1, (int)((panel.ActualWidth + 10) / ranking.Width));
        panel.ItemWidth = Math.Floor(panel.ActualWidth / columns);
        foreach (var image in pics.Values)
            image.Height = Math.Max(64, Math.Floor((panel.ItemWidth - 14) * 9 / 16));
    }

    async void Card(Wall w, int v)
    {
        var image = new Image
        {
            Stretch = Stretch.UniformToFill,
            Height = 113
        };
        pics[w] = image;
        var content = new StackPanel();
        var fit = ScreenFit.Rate(w, screen);
        var cover = new Grid
        {
            Background = ColorOf("#111824")
        };
        cover.Children.Add(image);
        cover.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Background = ColorOf("#E5101824"), CornerRadius = new CornerRadius(5), Margin = new Thickness(7), Padding = new Thickness(7, 3, 7, 3), ToolTip = fit.Reason, Child = new TextBlock { Text = fit.Label, Foreground = ColorOf(fit.Color), FontSize = 11, FontWeight = FontWeights.SemiBold } });
        string explanation;
        string score = ScoreText(w, fit, out explanation);
        cover.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
            Background = ColorOf("#E5101824"), CornerRadius = new CornerRadius(5), Margin = new Thickness(7), Padding = new Thickness(7,3,7,3),
            ToolTip = explanation, Child = new TextBlock { Text = score, Foreground = ColorOf("#FFD08A"), FontSize = 11, FontWeight = FontWeights.Bold } });
        if (mode == "Offline") MakeMark(cover, w);
        else MakeDownloadPick(cover, w);
        AddRisk(cover, w);
        content.Children.Add(cover);
        content.Children.Add(new TextBlock { Text = w.Title, Margin = new Thickness(9, 8, 9, 4), TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeights.SemiBold });
        string info = Regex.Replace(w.Info.Replace(" x ", "×").Replace("Scene", Strings.T("场景")).Replace("Video", Strings.T("视频")), @"\s+", " ");
        content.Children.Add(new TextBlock { Text = info, Margin = new Thickness(9, 0, 7, 9), FontSize = 11, Foreground = ColorOf("#ABC2D9"), TextTrimming = TextTrimming.CharacterEllipsis });
        var tile = new Border
        {
            Margin = new Thickness(5),
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(2),
            Background = ColorOf("#202B3B"),
            Child = content,
            ToolTip = new TextBlock
            {
                Text = w.Title + "\n" + w.Info,
                MaxWidth = 360,
                TextWrapping = TextWrapping.Wrap
            },
            Cursor = System.Windows.Input.Cursors.Hand
        };
        tile.Tag = w;
        WireCard(tile, w);
        WireGallery(w, tile, image);
        tile.MouseLeftButtonUp += delegate
        {
            RememberVisit(w);
            tile.Focus();
            Select(w, tile);
        };
        Get<WrapPanel>("Cards").Children.Add(tile);
        FitCards();
        if (selected == null)
            Select(w, tile);
        ImageSource cached;
        if (loadedThumbs.TryGetValue(w, out cached))
        {
            image.Source = cached;
            if (w == selected)
                Get<Image>("Preview").Source = cached;
            return;
        }

        await slots.WaitAsync();
        try
        {
            if (v != epoch)
                return;
            ImageSource thumb;
            if (!loadedThumbs.TryGetValue(w, out thumb))
                thumb = await Workshop.Thumb(FavoriteImage(w));
            if (v != epoch)
                return;
            if (thumb != null)
                KeepThumb(w, thumb);
            image.Source = thumb;
            if (w == selected)
                Get<Image>("Preview").Source = thumb;
        }
        catch
        {
            image.ToolTip = Strings.T("预览暂不可用");
        }
        finally
        {
            slots.Release();
        }
    }

    void Select(Wall w, Border tile)
    {
        if (w != selected)
            Get<ScrollViewer>("DetailScroll").ScrollToTop();
        if (active != null)
            active.BorderBrush = null;
        active = tile;
        selected = w;
        if (tile != null)
            tile.BorderBrush = ColorOf("#65DECB");
        T("TitleText").Text = w == null ? Strings.T("请选择一张壁纸") : w.Title;
        T("Meta").Text = w == null ? "" : w.Label + "   ·   " + Regex.Replace(w.Info.Replace(" x ", "×"), @"\s+", " ");
        Get<Border>("FitBox").Visibility = w == null ? Visibility.Collapsed : Visibility.Visible;
        if (w != null)
        {
            var fit = ScreenFit.Rate(w, screen);
            T("FitGrade").Text = fit.Label;
            T("FitGrade").Foreground = ColorOf(fit.Color);
            T("FitReason").Text = fit.Reason;
        }

        B("CropPreview").IsEnabled = w != null;
        T("VideoDetails").Visibility = Visible(w != null && w.Video != null);
        T("VideoDetails").Text = w != null && w.Video != null ? w.Video.Describe() : "";
        T("Tags").Text = w == null ? "" : String.Join("  /  ", w.Tags);
        T("Description").Text = w == null ? "" : w.Description;
        Get<Image>("Preview").Source = w == null ? null : pics[w].Source;
        B("Open").IsEnabled = !Workshop.Offline && w != null && Workshop.Valid(w.Id) && w.Project == null;
        B("AssignFolder").IsEnabled = !foldersLocked && w != null && Workshop.Valid(w.Id) &&
            (w.Project == null || (w.Local != null && !w.Local.Trash && w.Local.Managed));
        B("Fav").IsEnabled = !foldersLocked && w != null && w.Project == null;
        B("Fav").Content = w != null && stars.Any(x => x.Id == w.Id) ? Strings.T("取消收藏") : Strings.T("本地收藏");
        bool queued = w != null && Pending(w.Id);
        B("Action").IsEnabled = w != null && !queued && !editing;
        B("Action").Content = queued ? Caption("已在下载队列", "Queued") : w != null && (w.Project != null || Workshop.Has(w.Id)) ? Strings.T("应用到桌面") : Strings.T("下载到本机");
        LocalDetails(w);
        SecurityDetails(w);
    }

    void Apply(Wall item)
    {
        try
        {
            string name = EngineSetup.Running().Where(p => !String.IsNullOrEmpty(p) && EngineSetup.SameRoot(Path.GetDirectoryName(p), Workshop.Root)).Select(p => Path.GetFileNameWithoutExtension(p)).FirstOrDefault();
            if (name == null)
                throw new Exception(Strings.T("请先启动独立版 Wallpaper Engine。"));
            string path = item.Project ?? Path.Combine(Workshop.Backup, item.Id, "project.json");
            if (!File.Exists(path))
                throw new Exception(Strings.T("未找到壁纸文件。"));
            var local = Workshop.Local(Path.GetDirectoryName(path));
            if (Risk(local) == Exposure.Web && !Confirm(win, RiskReason(Exposure.Web) +
                Caption(" 即使杀毒扫描通过也无法保证安全。确定信任并应用？", " A scan cannot guarantee safety. Trust and apply?"))) return;
            Process.Start(new ProcessStartInfo(Path.Combine(Workshop.Root, name + ".exe"), "-control openWallpaper -file \"" + path + "\"") { WorkingDirectory = Workshop.Root });
            Status(Strings.T("已发送切换请求，请查看桌面。"));
        }
        catch (Exception e)
        {
            ShowError(e);
        }
    }
}
