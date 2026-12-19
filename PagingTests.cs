using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

public partial class App
{
    int TestPaging(Application app, bool live)
    {
        int result = 1;
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        app.Startup += async delegate
        {
            try
            {
                Init(true);
                var log = new List<string>();
                await CheckDownloads(log);
                await CheckPaging(log, live);
                File.WriteAllLines("bin/paging.log", log);
                result = 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText("bin/paging.log", ex.ToString());
            }
            finally
            {
                app.Shutdown();
            }
        };
        app.Run();
        return result;
    }

    async Task CheckPaging(List<string> log, bool live)
    {
        Func<int, Wall> wall = i => new Wall
        {
            Id = i.ToString(),
            Title = "Item " + i,
            Tags = new[]
            {
                "Scene",
                "3840 x 2160"
            },
            Info = "Scene",
            Bytes = i % 3 == 0 ? 2000000 : 1000
        };
        Get<TextBox>("Limit").Text = "1";
        bool interrupt = true;
        readSource = async (data, token) =>
        {
            await Task.Yield();
            token.ThrowIfCancellationRequested();
            if (data.Scanned == 1 && interrupt)
            {
                interrupt = false;
                throw new IOException("Test interruption");
            }

            int start = data.Scanned * 29 + 1;
            data.Append(Enumerable.Range(start, data.Scanned == 3 ? 10 : 30).Select(wall).ToList(), 4);
        };
        await Load(1);
        if (pics.Count != 20 || B("PauseScan").Content.ToString() != Strings.T("继续"))
            throw new Exception("Lost partial results");
        await FillPage(resumePage);
        if (pics.Count != 30 || onlinePages.Scanned != 2)
            throw new Exception("First page not stopped at 30");
        var found = onlinePages.Slice(1);
        await Navigate(2);
        if (pics.Count != 30 || onlinePages.Scanned != 4)
            throw new Exception("Second page");
        found.AddRange(onlinePages.Slice(2));
        await Navigate(3);
        found.AddRange(onlinePages.Slice(3));
        if (pics.Count != 5 || B("Next").IsEnabled || !found.Select(x => x.Id).SequenceEqual(Enumerable.Range(1, 97).Where(i => i % 3 != 0).Select(i => i.ToString())))
            throw new Exception("Duplicate, missing or misordered results");
        await Navigate(1);
        if (onlinePages.Scanned != 4 || pics.Count != 30)
            throw new Exception("Back navigation");
        Get<ComboBox>("FitFilter").SelectedIndex = 3;
        if (pics.Count != 0 || B("Next").IsEnabled)
            throw new Exception("Empty results");
        Get<ComboBox>("FitFilter").SelectedIndex = 0;
        readSource = async (data, token) =>
        {
            await Task.Delay(2000, token);
            throw new Exception("Not cancelled");
        };
        var task = Load(1);
        scanning.Cancel();
        await task;
        if (B("PauseScan").Visibility != Visibility.Visible || !T("Status").Text.Contains(Strings.T("已暂停")))
            throw new Exception("Pause");
        var old = Load(1);
        readSource = (data, token) =>
        {
            data.Append(new List<Wall> { wall(101) }, 1);
            return Task.FromResult(0);
        };
        await Load(1);
        await old;
        if (pics.Count != 1 || selected.Id != "101")
            throw new Exception("Stale query");
        log.Add("PASS 30/30/5 unique ordered; overlap, overflow, end, previous, empty, interruption, pause, replaced query");
        await CheckWarm(log);
        CheckAccount(log);
        if (!live)
            return;
        onlinePages = null;
        screen = new DisplaySize(2880, 1800);
        Get<TextBox>("Limit").Clear();
        Get<TextBox>("Query").Text = "nature";
        Get<ComboBox>("Age").SelectedIndex = 1;
        Get<ComboBox>("FitFilter").SelectedIndex = 1;
        readSource = async (data, token) =>
        {
            if (data.Scanned >= 10)
                throw new Exception("Live test budget");
            if (data.Scanned > 0)
                await Task.Delay(480, token);
            var html = await Workshop.Fetch(data.NextUrl, token);
            int total;
            var items = Workshop.Read(html, out total, data.Scanned + 1);
            data.Append(items, total);
            log.Add("Source " + data.Scanned + " raw=" + items.Count + " cumulative=" + data.Count);
        };
        await Load(1);
        if (onlinePages == null || pics.Count != 30)
            throw new Exception(T("Status").Text);
        var first = onlinePages.Slice(1);
        Get<CheckBox>("Prefetch").IsChecked = true;
        await warmTask;
        int sources = onlinePages.Scanned;
        log.Add("Next page metadata=" + onlinePages.Slice(2).Count + " thumbnails=" + onlinePages.Slice(2).Count(w => loadedThumbs.ContainsKey(w)));
        if (page != 1 || pics.Count != 30 || onlinePages.Slice(2).Count != 30)
            throw new Exception("Live preload failed");
        Get<CheckBox>("Prefetch").IsChecked = false;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        await Navigate(2);
        log.Add("Page switch ms=" + clock.ElapsedMilliseconds + " immediate images=" + pics.Values.Count(p => p.Source != null));
        if (onlinePages.Scanned != sources)
            throw new Exception("Duplicate fetch on navigation");
        var both = first.Concat(onlinePages.Slice(2)).ToList();
        if (pics.Count != 30 || both.Select(w => w.Id).Distinct().Count() != 60 || both.Any(w => !w.Tags.Contains("Everyone") || !ScreenFit.Rate(w, screen).Accept("适合我的屏幕")))
            throw new Exception(T("Status").Text);
        log.Add("PASS live: 2 x 30 unique matching wallpapers");
    }

    async Task CheckWarm(List<string> log)
    {
        var toggle = Get<CheckBox>("Prefetch");
        if (toggle.IsChecked != false)
            throw new Exception("Preload default");
        Get<TextBox>("Limit").Clear();
        Get<ComboBox>("FitFilter").SelectedIndex = 1;
        screen = new DisplaySize(2880, 1800);
        var preview = Path.GetFullPath(@"bin\ui-940.png");
        readSource = async (data, token) =>
        {
            await Task.Delay(5, token);
            var rows = Enumerable.Range(data.Scanned * 30 + 1, 30).Select(i => new Wall { Id = i.ToString(), Title = "Example", Info = "Scene", Tags = new[] { i % 2 == 1 ? "3840 x 2160" : "1080 x 1920" }, Image = File.Exists(preview) ? preview : null }).ToList();
            data.Append(rows, 7);
        };
        await Load(1);
        if (onlinePages.Scanned != 2)
            throw new Exception("Default scanned too far");
        var before = selected;
        toggle.IsChecked = true;
        await warmTask;
        if (selected != before || pics.Count != 30 || onlinePages.Scanned != 4 || page != 1)
            throw new Exception("Wrong preload scope");
        if (File.Exists(preview) && onlinePages.Slice(2).Any(w => !loadedThumbs.ContainsKey(w)))
            throw new Exception("Missing preview");
        await Navigate(2);
        if (File.Exists(preview) && pics.Values.Any(p => p.Source == null))
            throw new Exception("Did not use preview cache");
        toggle.IsChecked = false;
        await warmTask;
        if (onlinePages.Scanned != 4 || page != 2)
            throw new Exception("Cancel failed");
        toggle.IsChecked = true;
        await warmTask;
        await Navigate(3);
        await warmTask;
        if (onlinePages.Scanned != 7 || onlinePages.Slice(4).Count != 15)
            throw new Exception("Partial last page");
        await Navigate(4);
        await warmTask;
        if (B("Next").IsEnabled || pics.Count != 15)
            throw new Exception("End");
        toggle.IsChecked = false;
        log.Add("PASS preload off by default, 30 matching, cancel, reuse, last 15");
    }

    void CheckAccount(List<string> log)
    {
        var original = Workshop.Data;
        var dir = Path.GetFullPath(Path.Combine("bin", "account-test-" + Guid.NewGuid().ToString("N")));
        try
        {
            Workshop.Data = dir;
            ReadName();
            if (loginName != "" || ValidName("invalid +quit"))
                throw new Exception("Name validation");
            var dialog = BuildLoginDialog(true);
            var panel = (StackPanel)dialog.Content;
            if (!((TextBlock)panel.Children[0]).Text.Contains(Strings.English ? "before downloading" : "下载前"))
                throw new Exception("Prompt");
            dialog.Close();
            SaveName("Example_123", true);
            ReadName();
            if (loginName != "Example_123" || B("Account").Content.ToString().Contains("Example_123"))
                throw new Exception("Remember");
            SaveName("Example_456", false);
            if (File.Exists(LoginFile) || loginName != "Example_456")
                throw new Exception("Session");
            SaveName("", false);
            if (loginName != "")
                throw new Exception("Forget");
            log.Add("PASS login dialog, validation, remember, masked name, session only, clear");
        }
        finally
        {
            Workshop.Data = original;
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }
}
