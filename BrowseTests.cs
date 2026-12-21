using System;
using System.IO;
using System.Linq;
using System.Windows.Controls;

public partial class App
{
    void CheckBrowse()
    {
        var original = browse;
        var view = Snapshot(null);
        string path = Path.Combine(Path.GetTempPath(), "we-browse-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            browse = new BrowseData();
            var sample = new Wall { Id = "101", Title = "Ocean", AuthorId = "202", Tags = new[] { "Nature" } };
            for (int i = 1; i <= 101; ++i) browse.Visit(new Wall { Id = i.ToString(), Title = "History" });
            browse.Visit(sample);
            browse.Record = false;
            browse.Visit(new Wall { Id = "201" });
            if (browse.Recent.Count != 100 || browse.Recent[0].Title != sample.Title || browse.Recent.Any(x => x.Id == "1"))
                throw new Exception("History ordering");
            browse.Authors.Add("202");
            if (!Blocked(sample)) throw new Exception("Author block");
            browse.Authors.Clear();
            browse.Words.Add("NAT");
            if (!Blocked(sample)) throw new Exception("Tag block");
            browse.Words.Clear();
            browse.Items.Add("101");
            if (!Blocked(sample) || Blocked(new Wall { Id = "200" })) throw new Exception("Item block");
            var preset = Snapshot("Test");
            preset.RiskFilter = 2;
            preset.Query = "ocean";
            preset.Choices[1] = 1;
            browse.Presets.Add(preset);
            SaveFolderJson(path, browse);
            browse = ReadBrowse(path);
            ApplyBrowse(browse.Presets.Single());
            if (browse.Record || !Blocked(sample) || Text("Query") != "ocean" || Index("Kind") != 1 || Index("RiskFilter") != 2)
                throw new Exception("Filter preset");
            Get<TextBox>("Query").Text = sample.Link;
            if (Snapshot(null).Query != "") throw new Exception("Link retention");
            CaptureWindow(BrowseDialog(() => {}, s => {}), "browse");
        }
        finally
        {
            browse = original;
            ApplyBrowse(view);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
