using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public partial class App
{
    void CheckFolders()
    {
        var root = Path.Combine(Path.GetTempPath(), "we-folders-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var app = new App {
            folderFile = Path.Combine(root, "favorite-folders.json"),
            favoriteFile = Path.Combine(root, "favorites.json")
        };
        try
        {
            var first = new Wall { Id = "1234567890", Title = "Test", Tags = new string[0] };
            var second = new Wall { Id = "1234567891", Title = "Other", Tags = new string[0] };
            app.stars.Add(second);
            var map = app.CopyFolders();
            map.Add("海", new List<string>());
            map.Add("Sky", new List<string>());
            app.SetMembership(first, map, map.Keys, true);
            app.folders = ReadFolders(app.folderFile, app.stars);
            app.currentFolder = "";
            if (app.FolderItems().Single() != second) throw new Exception("Unfiled favorites");
            app.currentFolder = "Sky";
            if (app.FolderItems().Single() != first) throw new Exception("Saved folders");
            app.SetMembership(first, app.CopyFolders(), new[] { "海" }, true);
            if (app.FolderItems().Count != 0 || app.folders["海"].Single() != first.Id || app.stars.Count != 2)
                throw new Exception("Reassign favorite");
            app.SetMembership(first, app.CopyFolders(), null, false);
            if (app.stars.Single() != second || ReadFolders(app.folderFile, app.stars)["海"].Count != 0)
                throw new Exception("Remove favorite");
            var file = app.favoriteFile;
            try
            {
                app.favoriteFile = Path.Combine(root, "missing", "favorites.json");
                app.SetMembership(first, app.CopyFolders(), new[] { "Sky" }, true);
                throw new Exception("Expected write failure");
            }
            catch (DirectoryNotFoundException) { }
            finally { app.favoriteFile = file; }
            if (app.stars.Count != 1 || ReadFolders(app.folderFile, new List<Wall> { first, second })["Sky"].Count != 0)
                throw new Exception("Restore folders on write failure");
            first.Project = "dummy-project";
            first.Image = "dummy-image";
            app.SetMembership(first, app.CopyFolders(), new[] { "Sky" }, true);
            if (File.ReadAllText(file).Contains("dummy-") || first.Project == null)
                throw new Exception("Local favorite snapshot");
            app.SetMembership(first, app.CopyFolders(), null, false);
            SaveFolderJson(app.folderFile, new Dictionary<string, string[]> { { "Sky", new[] { first.Id, second.Id, second.Id } } });
            if (ReadFolders(app.folderFile, app.stars)["Sky"].Single() != second.Id)
                throw new Exception("Stale membership");
        }
        finally
        {
            File.Delete(app.folderFile);
            File.Delete(app.favoriteFile);
            Directory.Delete(root);
        }
    }
}
