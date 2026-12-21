using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public partial class App
{
    void CheckFit()
    {
        if (Get<ComboBox>("ResourceFilter").SelectedItem.ToString() != Caption("不限资源", "All resources") ||
            Get<ComboBox>("VideoFilter").SelectedItem.ToString() != Caption("不限视频参数", "Any video settings"))
            throw new Exception("Filter language");
        var remote = new Wall { Id = "123", Tags = new string[0], Info = "", Image = "local.png" };
        if (!Workshop.ValidRemote(remote) || remote.Image != null || Workshop.PreviewHost("https://example.invalid/img") ||
            !Workshop.PreviewHost("https://images.steamusercontent.com/ugc/demo")) throw new Exception("Preview source");
        remote.Project = "project.json";
        if (Workshop.ValidRemote(remote)) throw new Exception("Remote project");
        CheckSecurity();
        CheckScanHistory();
        CheckPolicy();
        CheckRecovery();
        CheckDiagnostics();
        CheckPortable();
        CheckMaintenance();
        CheckStorage();
        VersionStore.Check();
        CheckRanking();
        CheckBrowse();
        CheckGallery();
        VideoInfo.Check();
        CheckDisplayPreview();
        ResourceFilter.Check();
        CheckFolders();
        CheckUpdateResults();
        CheckManifests();
        SteamBootstrap.Check();
        var log = new List<string>
        {
            "Detected: " + screen
        };
        int skipped;
        var library = Workshop.Library(out skipped);
        log.Add("Local: " + library.Count + " skipped=" + skipped);
        foreach (var group in library.GroupBy(w => ScreenFit.Rate(w, screen).Label))
            log.Add(group.Key + " " + group.Count());
        foreach (var w in library.Where(x => Workshop.Valid(x.Id)))
            log.Add(ScreenFit.Rate(w, screen).Reason);
        var laptop = new DisplaySize(2880, 1800);
        if (laptop.Ratio != "16:10" || new DisplaySize(1920, 1080).Ratio != "16:9")
            throw new Exception("Ratio");
        string[] sizes =
        {
            "2880 x 1800",
            "3840 x 2400",
            "3840 x 2160",
            "2560 x 1600",
            "2560 x 1440",
            "1920 x 1080",
            "Portrait 1080 x 1920",
            "Dynamic resolution",
            "unknown"
        };
        string[] labels =
        {
            "完美适配",
            "完美适配",
            "推荐",
            "推荐",
            "可用",
            "不推荐",
            "不推荐",
            "动态适配",
            "未知"
        };
        mode = "Offline";
        screen = laptop;
        candidates = new List<Wall>();
        for (int i = 0; i < sizes.Length; i++)
        {
            var sample = new Wall
            {
                Title = "Sample",
                Id = "sample",
                Info = "Scene",
                Tags = new[]
                {
                    sizes[i]
                }
            };
            var fit = ScreenFit.Rate(sample, screen);
            if (fit.Label != Strings.T(labels[i]))
                throw new Exception(sizes[i] + " " + fit.Label);
            candidates.Add(sample);
        }

        var choice = Get<ComboBox>("FitFilter");
        int[] expected =
        {
            9,
            5,
            2,
            3,
            3,
            0,
            0,
            1,
            1,
            2,
            5,
            7
        };
        ShowResults(1);
        for (int i = 0; i < expected.Length; i++)
        {
            choice.SelectedIndex = i;
            if (pics.Count != expected[i])
                throw new Exception(choice.Text + " " + pics.Count);
        }

        choice.SelectedIndex = 1;
        screen = new DisplaySize(1080, 1920);
        ShowResults(1);
        if (pics.Count != 2)
            throw new Exception("Portrait");
        screen = laptop;
        candidates = Enumerable.Range(0, 42).Select(i => new Wall { Title = "Photo " + i, Info = "Scene", Tags = new[] { i < 7 ? "1080x1920" : "2880x1800" } }).ToList();
        ShowResults(2);
        if (pics.Count != 5 || pages != 2)
            throw new Exception("Pagination");
        var title = ScreenFit.Rate(new Wall { Title = "Sunset [3200×2000]" }, screen);
        if (!title.Perfect)
            throw new Exception("Title");
        log.Add("PASS filters=12 portrait pagination title");
        File.WriteAllLines("bin/fit-test.log", log);
    }

    void LayoutTest()
    {
        var panel = (DockPanel)win.Content;
        panel.Background = win.Background;
        var dirs = Directory.GetDirectories(Path.Combine(Workshop.Root, "projects", "defaultprojects"));
        for (int i = 0; i < 24; i++)
        {
            var w = Workshop.Local(dirs[i % dirs.Length]);
            var preview = w.Image;
            w.Image = null;
            if (i == 0)
                w.Title = "山海之间 · 远方的星光与森林 | Nightfall in the Valley";
            string size = new[]
            {
                "2880 x 1800",
                "3840 x 2160",
                "2560 x 1440",
                "Dynamic resolution",
                "1920 x 1080",
                "Unspecified"
            }[i % 6];
            w.Info = "107.5 MB   ·   Scene   " + size + "   ★ 5";
            w.Tags = new[]
            {
                "Scene",
                "Landscape",
                "Wallpaper",
                size,
                "Everyone"
            };
            Card(w, epoch);
            if (preview != null)
                pics[w].Source = Task.Run(() => Workshop.Thumb(preview)).Result;
        }

        Select(selected, active);
        T("Page").Text = Strings.English ? "Offline 1 / 12 · 24" : "离线缓存   1   /   12     ·     24 张";
        Status(Strings.English ? "Layout test" : "本地布局测试");
        Get<ComboBox>("Age").SelectedIndex = 2;
        Get<ComboBox>("Resolution").SelectedIndex = 4;
        foreach (var size in new[]
        {
            new Size(840, 560),
            new Size(940, 580),
            new Size(1260, 780),
            new Size(1440, 855)
        }

        )
        {
            for (int k = 0; k < 3; k++)
            {
                panel.Measure(size);
                panel.Arrange(new Rect(size));
                panel.UpdateLayout();
                FitCards();
            }

            if (Get<TextBox>("Query").ActualWidth < 135 || Get<WrapPanel>("Cards").ActualWidth < 280)
                throw new Exception("Insufficient workspace at " + size);
            var shot = new System.Windows.Media.Imaging.RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
            shot.Render(panel);
            if (size.Width == 940)
            {
                foreach (double factor in new[] { 1.25, 1.5, 2.0 })
                {
                    var scaled = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(size.Width * factor), (int)(size.Height * factor), 96 * factor, 96 * factor, PixelFormats.Pbgra32);
                    scaled.Render(panel);
                    if (scaled.PixelWidth != (int)(size.Width * factor) || scaled.PixelHeight != (int)(size.Height * factor))
                        throw new Exception("DPI rendering");
                }
            }
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(shot));
            using (var file = File.Create("bin/ui-" + size.Width + ".png"))
                encoder.Save(file);
            foreach (string key in new[]
            {
                "FilterScroll",
                "DetailScroll",
                "Scroll"
            }

            )
            {
                var scroll = Get<ScrollViewer>(key);
                if (scroll.ExtentWidth > scroll.ViewportWidth + 1)
                    throw new Exception(key + " horizontal overflow");
            }
        }
    }

    void CheckSearch(bool ci)
    {
        string dir = Path.Combine(Environment.CurrentDirectory, "bin", "cache-test-" + Guid.NewGuid().ToString("N"));
        Workshop.Data = dir;
        Directory.CreateDirectory(dir);
        try
        {
            int pages;
            var sample = Workshop.Read(File.ReadAllText(Path.Combine("tests", "fixtures", "workshop.html")), out pages, 1);
            if (pages != 1 || sample.Count != 3 || sample[0].Bytes != 1048576)
                throw new Exception("Unexpected workshop fixture data");
            Workshop.Remember(sample);
            var cache = Workshop.Cached();
            if (cache.Count != sample.Count || cache[0].Bytes != sample[0].Bytes)
                throw new Exception("Cache mismatch");
            var labels = new[]
            {
                "Everyone",
                "Questionable",
                "Mature"
            };
            for (int i = 0; i < labels.Length; i++)
            {
                Get<ComboBox>("Age").SelectedIndex = i + 1;
                string value = Pick("Age");
                if (cache.Count(w => w.Tags.Contains(labels[i])) != 1)
                    throw new Exception("Unexpected fixture age rating");
                if (value != labels[i] || !Workshop.Url(1, "trend", "", new[] { value }).Contains("requiredtags%5B0%5D=" + value))
                    throw new Exception("Wrong age request");
                var testWall = new Wall
                {
                    Title = "Ocean",
                    Tags = new[]
                    {
                        value
                    }
                };
                if (!Workshop.Matches(testWall, "ocean", new[] { value }) || Workshop.Matches(testWall, "ocean", new[] { labels[(i + 1) % 3] }))
                    throw new Exception("Age match failed");
            }

            var result = "age=3/3 cached=" + cache.Count + " keyword=" + cache.Count(x => Workshop.Matches(x, cache[0].Title, new string[0]));
            foreach (var w in cache)
                w.Image = null;
            Workshop.Remember(cache);
            Get<CheckBox>("OnlyCache").IsChecked = true;
            Get<ComboBox>("Age").SelectedIndex = 1;
            Load(1).GetAwaiter().GetResult();
            int everyone = cache.Count(w => w.Tags.Contains("Everyone"));
            if (pics.Count != everyone || everyone == 0 || pics.Keys.Any(w => !w.Tags.Contains("Everyone")))
                throw new Exception("UI age filter failed");
            Get<TextBox>("Query").Text = pics.Keys.First().Id;
            Load(1).GetAwaiter().GetResult();
            if (pics.Count != 1 || !T("Page").Text.Contains(Strings.T("离线缓存   ").Trim()))
                throw new Exception("UI cache search failed");
            var language = Get<ComboBox>("Language");
            int original = language.SelectedIndex;
            var theme = Get<ComboBox>("Theme");
            int previous = theme.SelectedIndex;
            var query = Text("Query");
            foreach (var i in new[] { 1 - original, original })
            {
                language.SelectedIndex = i;
                if (B("Search").Content.ToString() != (i == 1 ? "Search" : "搜索") ||
                    Pick("Age") != "Everyone" || Text("Query") != query || pics.Count != 1)
                    throw new Exception("Language switch failed");
            }
            foreach (var i in new[] { 1, 0, 2, previous })
            {
                theme.SelectedIndex = i;
                if (Appearance.Theme != Appearance.Themes[i] || pics.Count != 1 ||
                    (i < 2 && ((SolidColorBrush)win.Background).Color != (Color)ColorConverter.ConvertFromString(i == 1 ? "#F1F5FA" : "#10151E")))
                    throw new Exception("Theme switch failed");
            }
            Appearance.Save();
            Strings.English = original == 0;
            Appearance.Theme = "";
            Appearance.Read(false, new string[0]);
            if (Strings.English != (original == 1) || Appearance.Theme != Appearance.Themes[previous])
                throw new Exception("Appearance settings were not restored");
            result += " appearance=passed";
            result += " uiEveryone=" + everyone + " uiSearch=passed";
            if (ci) { File.WriteAllText("bin/search-test.log", result); return; }
            try
            {
                var html = Workshop.Fetch(Workshop.Url(1, "trend", "nature", new[] { "Everyone" })).GetAwaiter().GetResult();
                var items = Workshop.Read(html, out pages);
                result += " live=" + items.Count + " everyone=" + items.Count(x => x.Tags.Contains("Everyone"));
                foreach (var w in items)
                    w.Image = null;
                candidates = items;
                sourceProblem = null;
                Get<ComboBox>("FitFilter").SelectedIndex = 1;
                int expected = items.Count(x => ScreenFit.Rate(x, screen).Accept("适合我的屏幕"));
                if (pics.Count != expected)
                    throw new InvalidOperationException("Live filter mismatch");
                result += " suitable=" + pics.Count;
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception ex)
            {
                result += " live_error=" + Workshop.Explain(ex);
            }

            File.WriteAllText("bin/search-test.log", result);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    void Check()
    {
        int n;
        var list = Workshop.Read(Workshop.Fetch(Workshop.Url(1, "trend", "", new[] { "Scene" })).Result, out n);
        if (!list.Any() || !list.All(w => w.Tags.Contains("Scene")))
            throw new Exception("Online filter failed");
        var img = Task.Run(() => Workshop.Thumb(list[0].Image)).Result;
        int skip;
        var locals = Workshop.Library(out skip);
        if (img == null || locals.Count == 0 || Workshop.Valid("../01"))
            throw new Exception("Test failure");
        string root = Workshop.Root;
        string temp = Path.Combine(Environment.CurrentDirectory, "bin", "test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Workshop.Root = temp;
            Directory.CreateDirectory(Workshop.Backup);
            var dir = Directory.CreateDirectory(Path.Combine(temp, "sample")).FullName;
            File.WriteAllText(Path.Combine(dir, "project.json"), "{\"title\":\"Demo\",\"type\":\"scene\",\"file\":\"scene.json\"}");
            File.WriteAllText(Path.Combine(dir, "scene.pkg"), "test");
            Workshop.Import(dir, "123456789");
            if (!Workshop.Has("123456789"))
                throw new Exception("Test import failed");
            bool refused = false;
            try
            {
                Workshop.Import(dir, "123456789");
            }
            catch
            {
                refused = true;
            }

            if (!refused)
                throw new Exception("Overwrite protection failed");
            File.WriteAllText(Path.Combine(dir, "bad.cmd"), "");
            refused = false;
            try
            {
                Workshop.Import(dir, "123456788");
            }
            catch
            {
                refused = true;
            }

            if (!refused || Workshop.Has("123456788"))
                throw new Exception("Unsafe file accepted");
        }
        finally
        {
            Workshop.Root = root;
            if (Directory.Exists(temp))
                Directory.Delete(temp, true);
        }

        var thumbnails = Task.Run(() => Task.WhenAll(list.Take(6).Select(w => Workshop.Thumb(w.Image)))).Result;
        int k = 0;
        foreach (var sample in list.Take(6))
        {
            sample.Image = null;
            Card(sample, epoch);
            pics[sample].Source = thumbnails[k++];
        }

        Select(selected, active);
        var panel = (DockPanel)win.Content;
        panel.Background = win.Background;
        panel.Measure(new Size(1260, 810));
        panel.Arrange(new Rect(0, 0, 1260, 810));
        panel.UpdateLayout();
        var shot = new System.Windows.Media.Imaging.RenderTargetBitmap(1260, 810, 96, 96, PixelFormats.Pbgra32);
        shot.Render(panel);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(shot));
        using (var file = File.Create("bin/layout.png"))
            encoder.Save(file);
        File.WriteAllText("test.log", "Online=" + list.Count + " pages=" + n + " image=" + img.PixelWidth + " local=" + locals.Count + " skipped=" + skip + " importTests=passed bootstrap=" + File.Exists(Workshop.Bootstrap));
    }
}
