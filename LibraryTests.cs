using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.Collections.Generic;

public partial class App
{
    static void MustRefuse(Action operation)
    {
        try
        {
            operation();
        }
        catch (IOException)
        {
            return;
        }

        throw new Exception("Unsafe action allowed");
    }

    static void Demo(string root, string id, int length)
    {
        var d = Path.Combine(root, id);
        Directory.CreateDirectory(d);
        File.WriteAllText(Path.Combine(d, "project.json"), "{\"title\":\"Sample " + id + "\",\"type\":\"scene\",\"file\":\"scene.json\"}");
        File.WriteAllBytes(Path.Combine(d, "scene.pkg"), new byte[length]);
    }

    int LibraryTest(Application application)
    {
        int result = 1;
        application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        application.Startup += async delegate
        {
            var real = Workshop.Root;
            var realData = Workshop.Data;
            var fixture = Path.GetFullPath(Path.Combine("bin", "library-test-" + Guid.NewGuid().ToString("N")));
            try
            {
                Init(true);
                int skipped;
                var actual = LocalStore.Read(out skipped);
                var log = new List<string>(actual.GroupBy(x => x.Local.Label).Select(g => g.Key + " " + Summary(g)));
                log.Add("in use=" + actual.Count(x => x.Local.Usage != null) + " skipped=" + skipped);
                await InspectCenters(log);
                CheckPreferences(log);
                Workshop.Root = Path.Combine(fixture, "WE");
                Workshop.Data = Path.Combine(fixture, "data");
                CheckCenters(log, fixture);
                for (int i = 0; i < 32; i++)
                    Demo(Workshop.Backup, (10000000 + i).ToString(), 100 + i);
                Demo(LocalStore.Cache, "10000000", 100);
                Demo(LocalStore.Cache, "99999999", 104);
                Demo(Path.Combine(Workshop.Root, "projects", "defaultprojects"), "23456", 130);
                Demo(Path.Combine(Workshop.Root, "projects", "myprojects"), "34567", 170);
                File.WriteAllText(Path.Combine(Workshop.Root, "config.json"), "{\"demo\":{\"general\":{\"wallpaperconfig\":{\"selectedwallpapers\":{\"Monitor0\":{\"file\":\"" + Workshop.Backup.Replace('\\', '/') + "/10000000/scene.pkg\"}}}}}}");
                mode = "Offline";
                await Load(1);
                if (localRows == null || localRows.Count != 36 || pics.Count != 30 || pages != 2)
                    throw new Exception("Inventory " + T("Status").Text);
                var layout = (DockPanel)win.Content;
                Action arrange = () => {
                    var size = new Size(1000, 650);
                    layout.Measure(size);
                    layout.Arrange(new Rect(size));
                    layout.UpdateLayout();
                };
                arrange();
                browse.Last = Snapshot(null);
                browse.Last.Offset = 120;
                await RestoreBrowse();
                arrange();
                if (Get<ScrollViewer>("Scroll").VerticalOffset < 100)
                    throw new Exception("Local scroll restoration");
                log.Add("PASS local scroll restoration");
                Get<ComboBox>("LocalSort").SelectedIndex = 1;
                if (selected.Bytes != candidates.Max(x => x.Bytes))
                    throw new Exception("Sort");
                Get<ComboBox>("LocalSource").SelectedIndex = 1;
                B("PickPage").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (marked.Count != 30)
                    throw new Exception("Select page");
                await Navigate(2);
                if (marked.Count != 0 || pics.Count != 2)
                    throw new Exception("Selection leak");
                Get<TextBox>("Query").Text = "10000000";
                await Search();
                if (pics.Count != 1 || selected.Local.Usage != Strings.T("桌面"))
                    throw new Exception("Active or search");
                var first = selected;
                foreach (var w in localRows.Where(x => !x.Local.Managed))
                    MustRefuse(() => LocalStore.Transfer(w));
                MustRefuse(() => LocalStore.Purge(first));
                var path = first.Project;
                first.Project = Path.Combine(fixture, "wrong.json");
                MustRefuse(() => LocalStore.Transfer(first));
                first.Project = path;
                var pair = localRows.Where(x => x.Local.Source == "已导入").Take(2).ToList();
                foreach (var w in pair)
                    LocalStore.Transfer(w);
                await Load(1);
                Get<ComboBox>("LocalSource").SelectedIndex = 5;
                if (pics.Count != 2 || !B("Action").IsEnabled || B("Action").Content.ToString() != Strings.T("还原到原目录"))
                    throw new Exception("Trash");
                var restore = candidates.First();
                string collision = Path.Combine(Workshop.Backup, restore.Id);
                Directory.CreateDirectory(collision);
                MustRefuse(() => LocalStore.Transfer(restore));
                Directory.Delete(collision);
                LocalStore.Transfer(restore);
                LocalStore.Purge(candidates.Last());
                await Load(1);
                Get<ComboBox>("LocalSource").SelectedIndex = 4;
                if (pics.Count != 2)
                    throw new Exception("Cache");
                var cached = candidates.First(x => x.Id == "99999999");
                Get<ComboBox>("LocalSource").SelectedIndex = 6;
                if (!candidates.Contains(cached))
                    throw new Exception("Cache-only filter");
                LocalStore.RecoverCache(cached);
                if (!Workshop.Has(cached.Id) || Directory.Exists(cached.Local.Dir))
                    throw new Exception("Import retained download cache");
                if (!File.Exists(Path.Combine(LocalStore.Cache, "10000000", "scene.pkg")))
                    throw new Exception("Other cache changed");
                Demo(LocalStore.Cache, cached.Id, 104);
                await Load(1);
                Get<ComboBox>("LocalSource").SelectedIndex = 7;
                cached = candidates.First(x => x.Id == "99999999");
                MustRefuse(() => LocalStore.RecoverCache(cached));
                LocalStore.Transfer(cached);
                await Load(1);
                Get<ComboBox>("LocalSource").SelectedIndex = 5;
                if (pics.Count != 1 || !selected.Local.IsCache || !Workshop.Has(cached.Id))
                    throw new Exception("Cache isolation");
                LocalStore.Transfer(selected);
                if (!File.Exists(cached.Project))
                    throw new Exception("Restore cache");
                log.Add("PASS search / sort / select page / protected sources / path guards / move / restore / conflict / purge / cache import and restore");
                CheckCleanup(log);
                await Load(1);
                Get<ComboBox>("LocalSource").SelectedIndex = 0;
                var panel = (DockPanel)win.Content;
                panel.Background = win.Background;
                foreach (int width in new[]
                {
                    940,
                    1260
                }

                )
                {
                    int height = width == 940 ? 580 : 785;
                    for (int i = 0; i < 3; i++)
                    {
                        panel.Measure(new Size(width, height));
                        panel.Arrange(new Rect(0, 0, width, height));
                        panel.UpdateLayout();
                        FitCards();
                    }

                    var shot = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                    shot.Render(panel);
                    var png = new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(shot));
                    using (var file = File.Create("bin/local-" + width + ".png"))
                        png.Save(file);
                }

                File.WriteAllLines("bin/library.log", log);
                result = 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText("bin/library.log", ex.ToString());
            }
            finally
            {
                Workshop.Root = real;
                Workshop.Data = realData;
                if (Directory.Exists(fixture))
                    Directory.Delete(fixture, true);
                application.Shutdown();
            }
        };
        application.Run();
        return result;
    }

    async Task InspectCenters(List<string> log)
    {
        var scan = Inventory.Scan();
        var e = EngineSetup.Inspect(Workshop.Root);
        log.Add("WE=" + e.Installed + " " + e.Version + " markers=" + e.Markers.Count(File.Exists) + "/" + e.Markers.Length + " running=" + e.Processes.Length + " manifest=" + (e.Manifest != null));
        log.Add("Verified=" + Summary(scan.Duplicates) + " only=" + Summary(scan.Only) + " unverified=" + scan.Unverified);
        foreach (bool cache in new[]
        {
            true,
            false
        }

        )
        {
            StackPanel body;
            TextBlock foot;
            var window = ToolWindow(Strings.T(cache ? "缓存管理" : "Wallpaper Engine 设置"), out body, out foot);
            if (cache)
                await CacheView(window, body, foot, index =>
                {
                });
            else
                EngineView(window, body, foot);
            if (body.Children.Count < 3)
                throw new Exception("Missing panel: " + foot.Text);
            var root = (DockPanel)window.Content;
            root.Background = window.Background;
            root.Measure(new Size(640, 682));
            root.Arrange(new Rect(0, 0, 640, 682));
            root.UpdateLayout();
            var shot = new RenderTargetBitmap(640, 682, 96, 96, PixelFormats.Pbgra32);
            shot.Render(root);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(shot));
            using (var file = File.Create(cache ? "bin/cache-center.png" : "bin/engine-center.png"))
                png.Save(file);
            window.Close();
        }
    }

    static void CheckCenters(List<string> log, string fixture)
    {
        string original = Workshop.Root;
        string sample = Path.Combine(fixture, "sample");
        if (EngineSetup.Inspect(sample).Installed)
            throw new Exception("Missing program");
        MustRefuse(() => EngineSetup.SetOffline(sample, true));
        Directory.CreateDirectory(Path.Combine(sample, "bin"));
        Directory.CreateDirectory(Path.Combine(sample, "distribution", "bin"));
        Directory.CreateDirectory(Path.Combine(sample, "projects"));
        File.WriteAllText(Path.Combine(sample, "wallpaper64.exe"), "");
        File.WriteAllText(Path.Combine(sample, "bin", "wallpaperui.exe"), "");
        EngineSetup.SelectRoot(sample);
        EngineSetup.CreateBackup(sample);
        var state = EngineSetup.Inspect(sample);
        if (state.AnyMarker || !state.Installed || !state.BackupExists || File.ReadAllText(EngineSetup.PathSetting) != sample)
            throw new Exception("Detection");
        EngineSetup.SetOffline(sample, true);
        if (!state.Disabled)
            throw new Exception("Enable");
        EngineSetup.SetOffline(sample, false);
        if (state.AnyMarker || !state.Markers.All(p => File.Exists(p + ".we-lite-off")))
            throw new Exception("Disable");
        EngineSetup.SetOffline(sample, true);
        File.WriteAllText(state.Markers[0], "keep");
        MustRefuse(() => EngineSetup.SetOffline(sample, false));
        if (!state.Disabled || File.ReadAllText(state.Markers[0]) != "keep")
            throw new Exception("Marker protection");
        Workshop.Data = Path.Combine(fixture, "scratch");
        string id = "43210001";
        Demo(LocalStore.Cache, id, 99);
        Demo(Workshop.Backup, id, 99);
        Demo(LocalStore.Cache, "43210002", 99);
        var report = Inventory.Scan();
        if (report.Only.Count != 1 || report.Duplicates.Count != 1)
            throw new Exception("Cache classification");
        var changed = Path.Combine(Workshop.Backup, id, "scene.pkg");
        var b = new byte[99];
        b[0] = 1;
        File.WriteAllBytes(changed, b);
        RemoveDuplicates(report.Duplicates);
        if (Inventory.Scan().Unverified != 1)
            throw new Exception("Changed cache");
        File.WriteAllBytes(changed, new byte[99]);
        RemoveDuplicates(report.Duplicates);
        if (Directory.Exists(Path.Combine(LocalStore.Cache, id)) || !Workshop.Has(id) || Inventory.Scan().Only.Count != 1)
            throw new Exception("Duplicate removal");
        File.WriteAllText(Workshop.CacheFile, "[]");
        File.WriteAllText(Path.Combine(Workshop.Data, "favorites.json"), "[]");
        ClearBrowse();
        if (File.Exists(Workshop.CacheFile) || !File.Exists(Path.Combine(Workshop.Data, "favorites.json")) || Workshop.Cached().Count != 0)
            throw new Exception("Browser cache");
        Workshop.Root = original;
        Workshop.Data = Path.Combine(fixture, "data");
        log.Add("PASS WE detection, folder selection, reversible nosteam, nonempty guard, duplicate recheck and isolated cache clear");
    }

    static void CheckCleanup(List<string> log)
    {
        MustRefuse(() => LocalStore.ImportDownload("../10000000"));
        const string move = "99000001", copy = "99000002", bad = "99000003", changed = "99000004";
        foreach (var id in new[]
        {
            move,
            copy,
            bad,
            changed
        }

        )
        {
            Demo(LocalStore.Cache, id, 128);
            var folder = Directory.CreateDirectory(Path.Combine(LocalStore.Cache, id, "nested"));
            File.WriteAllText(Path.Combine(folder.FullName, "data.txt"), "sample");
        }

        LocalStore.ImportDownload(move);
        LocalStore.CopyAndClean(copy);
        foreach (var id in new[]
        {
            move,
            copy
        }

        )
        {
            if (Directory.Exists(Path.Combine(LocalStore.Cache, id)) || File.ReadAllText(Path.Combine(Workshop.Backup, id, "nested", "data.txt")) != "sample" || Workshop.Local(Path.Combine(Workshop.Backup, id)).Id != id)
                throw new Exception("Cache cleanup failed");
        }

        var invalid = Path.Combine(LocalStore.Cache, bad);
        File.WriteAllText(Path.Combine(invalid, "invalid.cmd"), "");
        bool rejected = false;
        try
        {
            LocalStore.ImportDownload(bad);
        }
        catch
        {
            rejected = true;
        }

        if (!rejected || !File.Exists(Path.Combine(invalid, "project.json")) || Workshop.Has(bad))
            throw new Exception("Unsafe import");
        var original = Path.Combine(LocalStore.Cache, changed);
        Workshop.Import(original, changed);
        File.WriteAllText(Path.Combine(Workshop.Backup, changed, "nested", "data.txt"), "alter!");
        MustRefuse(() => LocalStore.CleanVerified(changed));
        if (File.ReadAllText(Path.Combine(original, "nested", "data.txt")) != "sample" || !File.Exists(Path.Combine(original, "project.json")) || !File.Exists(Path.Combine(original, "scene.pkg")))
            throw new Exception("Mismatch lost files");
        log.Add("PASS same-volume move, verified copy cleanup, nested content, unsafe file, collision, invalid ID, same-size mismatch and sibling isolation");
    }
}
