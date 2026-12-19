using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public partial class App
{
    static void CaptureWindow(Window dialog, string name)
    {
        var panel = (DockPanel)dialog.Content;
        panel.Background = dialog.Background;
        panel.Measure(new Size(640, 682));
        panel.Arrange(new Rect(0, 0, 640, 682));
        panel.UpdateLayout();
        var frame = new RenderTargetBitmap(640, 682, 96, 96, PixelFormats.Pbgra32);
        frame.Render(panel);
        var image = new PngBitmapEncoder();
        image.Frames.Add(BitmapFrame.Create(frame));
        using (var file = File.Create("bin/" + name + ".png")) image.Save(file);
    }

    void CheckPreferences(List<string> log)
    {
        if (PublishedVersion(new Uri(ReleasePage + "/tag/v0.3.0")) != new Version(0, 3, 0))
            throw new Exception("Incorrect version");
        try { PublishedVersion(new Uri("https://example.invalid/tag/v1.0.0")); throw new Exception("Foreign tag"); }
        catch (InvalidDataException) { }
        var setup = SettingsWindow(true, 0, i => {}, route => {});
        CaptureWindow(setup, "setup");
        setup.Close();
        SetStartup(2);
        if (!Workshop.Offline || B("Retry").IsEnabled || !On("OnlyCache"))
            throw new Exception("Offline controls");
        if (Workshop.Thumb("https://example.invalid/thumb").GetAwaiter().GetResult() != null ||
            Probe(true, "", new System.Threading.CancellationToken()).GetAwaiter().GetResult() != OfflineHint())
            throw new Exception("Offline access");
        bool blocked = false;
        try { Workshop.Fetch("https://example.invalid/page").GetAwaiter().GetResult(); }
        catch (InvalidOperationException) { blocked = true; }
        if (!blocked) throw new Exception("Offline fetch");
        var settings = SettingsWindow(false, 2, i => {}, route => {});
        CaptureWindow(settings, "settings");
        settings.Close();
        SetStartup(0);
        if (Workshop.Offline || !B("Retry").IsEnabled || On("OnlyCache"))
            throw new Exception("Online controls");

        StackPanel body;
        TextBlock foot;
        var lists = ToolWindow(Strings.T("壁纸清单"), out body, out foot);
        var sample = new List<Wall>();
        for (int i = 0; i < 10; i++)
            sample.Add(new Wall { Id = (90000001 + i).ToString(), Title = "Test wallpaper " + i,
                Tags = new[] { "Scene", "2880 x 1800" }, Bytes = 1024 });
        ManifestPreview(lists, body, sample, foot, id => { throw new Exception("Unexpected download"); });
        CaptureWindow(lists, "lists");
        lists.Close();
        log.Add("PASS setup, offline network guards, settings and list preview");
    }
}
