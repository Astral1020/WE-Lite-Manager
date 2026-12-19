using System;
using System.IO;
using System.Linq;
using System.Text;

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
}
