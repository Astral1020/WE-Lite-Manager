using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

public partial class App
{
    void CheckManifests()
    {
        var item = new Wall
        {
            Id = "1234567890",
            Title = "Ocean 🌊",
            Description = "private notes",
            Image = "https://example.invalid/private",
            Project = @"C:\private\project.json",
            Tags = new[] { "Scene", "2880 x 1800", "Scene", @"C:\private" },
            Bytes = 3500000000L
        };
        var other = new Wall { Id = "1234567891", Title = @"C:\private\project.json" };
        var data = WallpaperManifest.Encode(new[] { item, item, other, new Wall { Id = "../123" } });
        var json = Encoding.UTF8.GetString(data);
        if (json.Contains("private") || json.Contains("example.invalid"))
            throw new Exception("List contains private metadata");
        var list = WallpaperManifest.Decode(new MemoryStream(data));
        if (list.Count != 2 || list[0].Title != item.Title || list[0].Tags.Length != 2 ||
            list[0].Bytes != item.Bytes || list[1].Title != other.Id || list[0].Project != null ||
            !ScreenFit.Rate(list[0], new DisplaySize(2880, 1800)).Perfect)
            throw new Exception("List round trip");
        if (WallpaperManifest.Decode(new MemoryStream(Encoding.UTF8.GetBytes(json.Replace(other.Id, item.Id)))).Count != 1)
            throw new Exception("List duplicates");
        CheckManifestSelection(list);
        foreach (var invalid in new[]
        {
            json.Replace("431960", "123"),
            json.Replace(item.Id, "../123"),
            json.Replace(item.Id, "01"),
            json.Replace("3500000000", "-1"),
            json.Replace("\"tags\":", "\"Image\":\"bad\",\"tags\":"),
            new string('x', 2097153)
        })
        {
            try { WallpaperManifest.Decode(new MemoryStream(Encoding.UTF8.GetBytes(invalid))); }
            catch (InvalidDataException) { continue; }
            throw new Exception("Invalid list was accepted");
        }
    }

    static IEnumerable<Button> ManifestButtons(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is Button) yield return (Button)child;
            else foreach (var button in ManifestButtons(child)) yield return button;
        }
    }

    void CheckManifestSelection(List<Wall> items)
    {
        var selected = WallpaperManifest.Missing(items.Concat(items), id => id == items[1].Id);
        if (selected.Count != 1 || selected[0] != items[0] || WallpaperManifest.Missing(items, id => true).Count != 0)
            throw new Exception("Manifest download selection");

        string original = Workshop.Root;
        bool offline = Workshop.Offline;
        try
        {
            Workshop.Root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            foreach (bool disabled in new[] { true, false })
            {
                Workshop.Offline = disabled;
                var panel = new StackPanel();
                List<Wall> pending = null;
                ManifestPreview(null, panel, items, new TextBlock(), rows => pending = rows);
                Func<string, Button> find = title => ManifestButtons(panel).First(b => (string)b.Content == title);
                var queue = find(ManifestLabel("下载所选缺少项", "Queue missing"));
                if (queue.IsEnabled) throw new Exception("Empty download selection");
                find(ManifestLabel("全选匹配项", "Select matches")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (queue.IsEnabled == disabled || !find(ManifestLabel("导出所选", "Export selected")).IsEnabled)
                    throw new Exception("Manifest action availability");
                queue.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (disabled ? pending != null : pending == null || !pending.SequenceEqual(items))
                    throw new Exception("Manifest queue callback");
                find(Strings.T("取消勾选")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (queue.IsEnabled) throw new Exception("Manifest selection not cleared");
            }
        }
        finally
        {
            Workshop.Root = original;
            Workshop.Offline = offline;
        }
    }
}
