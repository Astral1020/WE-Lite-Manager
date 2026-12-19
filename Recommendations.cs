using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Web.Script.Serialization;

public partial class App
{
    sealed class RankingOptions
    {
        public int[] Weights = { 25, 25, 15, 15, 20 };
        public bool Sort;
        public int Width = 194;
    }

    RankingOptions ranking = new RankingOptions();
    static string RankingFile { get { return Path.Combine(Workshop.Data, "ranking.json"); } }

    static string[] Factors()
    {
        return Strings.English ? new[] { "Aspect ratio", "Resolution", "Retained area", "Small file", "Community" }
            : new[] { "屏幕比例", "分辨率", "画面保留", "小文件", "社区评分" };
    }

    static double[] Scores(Wall item, ScreenFit fit, DisplaySize target)
    {
        double[] values = { -1, -1, -1, -1, -1 };
        if (fit.W > 0 && fit.H > 0 && target.Width > 0 && target.Height > 0)
        {
            double x = (double)fit.W / target.Width, y = (double)fit.H / target.Height;
            double kept = Math.Min(x, y) / Math.Max(x, y);
            values[0] = Math.Max(0, 1 - 3 * (1 - kept));
            values[1] = Math.Min(1, Math.Min(x, y));
            values[2] = kept;
        }
        else if (fit.Dynamic) values[0] = values[2] = 1;
        if (item.Bytes > 0) values[3] = 1 / (1 + item.Bytes / 104857600d);
        if (item.Stars >= 1 && item.Stars <= 5) values[4] = item.Stars / 5d;
        return values;
    }

    static int Points(double[] values, int[] weights)
    {
        double sum = 0;
        bool known = false;
        for (int i = 0; i < values.Length; i++)
        {
            if (weights[i] > 0 && values[i] >= 0) known = true;
            sum += weights[i] * (values[i] < 0 ? .5 : values[i]);
        }
        return known ? (int)Math.Round(100 * sum / weights.Sum()) : -1;
    }

    string ScoreText(Wall item, ScreenFit fit, out string explanation)
    {
        var values = Scores(item, fit, screen);
        int score = Points(values, ranking.Weights);
        explanation = String.Join("\n", Factors().Select((name,i) => name + "   " +
            (values[i] < 0 ? Strings.T("未知") : Math.Round(values[i] * 100) + "/100") + "   × " + ranking.Weights[i]));
        return score < 0 ? "—" : score + Caption(" 分", " pts");
    }

    void RankPage()
    {
        if (!ranking.Sort) return;
        var panel = Get<WrapPanel>("Cards");
        var tiles = panel.Children.OfType<Border>().OrderByDescending(tile => {
            var item = (Wall)tile.Tag;
            return Points(Scores(item, ScreenFit.Rate(item, screen), screen), ranking.Weights);
        }).ToList();
        var initial = panel.Children.Count > 0 && panel.Children[0] == active;
        panel.Children.Clear();
        foreach (var tile in tiles) panel.Children.Add(tile);
        if (initial && tiles.Count > 0) Select((Wall)tiles[0].Tag, tiles[0]);
    }

    void InitRanking(bool test)
    {
        if (!test && File.Exists(RankingFile))
        {
            try
            {
                var saved = new JavaScriptSerializer().Deserialize<RankingOptions>(File.ReadAllText(RankingFile));
                if (saved != null && saved.Width >= 150 && saved.Width <= 360 && saved.Weights != null &&
                    saved.Weights.Length == 5 && saved.Weights.All(v => v >= 0 && v <= 100) && saved.Weights.Sum() > 0)
                    ranking = saved;
            }
            catch (Exception ex) { ShowError(ex); }
        }
        var slider = Get<Slider>("TileWidth");
        slider.Value = ranking.Width;
        slider.ValueChanged += delegate { ranking.Width = (int)slider.Value; FitCards(); };
        if (!test) win.Closed += delegate {
            try { SaveFolderJson(RankingFile, ranking); } catch (Exception e) { ShowError(e); }
        };
        B("Ranking").Click += delegate
        {
            StackPanel body;
            TextBlock foot;
            var dialog = ToolWindow(Caption("智能推荐与显示", "Recommendations and display"), out body, out foot);
            var display = Section(body, Caption("浏览选项", "Browsing"));
            var sort = new CheckBox { Content = Caption("按推荐分排列当前页", "Rank the current page by score"), IsChecked = ranking.Sort };
            var hover = new CheckBox { Content = Caption("悬停播放 GIF 预览", "Play GIF previews on hover"), IsChecked = HoverPreview };
            display.Children.Add(sort);
            display.Children.Add(hover);
            display.Children.Add(Note(Caption("双击卡片查看大图，用左右键切换。在线动图会额外使用流量。",
                "Double-click for a larger preview. Use arrow keys to navigate. Online GIFs use extra data.")));
            var section = Section(body, Caption("评分权重", "Score weights"));
            var sliders = Factors().Select((name,i) => {
                var label = Note("");
                var s = new Slider { Minimum = 0, Maximum = 100, Value = ranking.Weights[i], IsSnapToTickEnabled = true, TickFrequency = 1 };
                Action update = () => label.Text = name + "    " + s.Value;
                s.ValueChanged += delegate { update(); };
                update();
                section.Children.Add(label);
                section.Children.Add(s);
                return s;
            }).ToArray();
            section.Children.Add(Note(Caption("各项按权重取平均，未知项按 50 分计算，全部未知时不评分。文件大小仅表示存储成本。",
                "Weighted average. Missing factors get 50 points. No score when all are unknown. File size measures storage only.")));
            if (selected != null)
            {
                string details;
                string score = ScoreText(selected, ScreenFit.Rate(selected, screen), out details);
                section.Children.Add(Note(selected.Title + "   ·   " + score + "\n" + details));
            }
            var row = Buttons(body);
            ToolButton(row, Caption("恢复默认权重", "Default weights"), () => {
                var defaults = new RankingOptions();
                for (int i = 0; i < sliders.Length; i++) sliders[i].Value = defaults.Weights[i];
            });
            ToolButton(row, Caption("应用", "Apply"), () => {
                var weights = sliders.Select(s => (int)s.Value).ToArray();
                if (weights.Sum() == 0) { foot.Text = Caption("至少设置一个正权重。", "Set at least one positive weight."); return; }
                HoverPreview = hover.IsChecked == true;
                ranking.Weights = weights;
                ranking.Sort = sort.IsChecked == true;
                if (!test) SaveFolderJson(RankingFile, ranking);
                dialog.Close();
                if (onlinePages != null || candidates != null) RefreshRanking();
            });
            dialog.ShowDialog();
        };
    }

    async void RefreshRanking() { await Navigate(page); }

    static void CheckRanking()
    {
        var target = new DisplaySize(2880, 1800);
        var item = new Wall { Stars = 5, Bytes = 104857600 };
        var values = Scores(item, new ScreenFit { W = 2880, H = 1800 }, target);
        var weights = new RankingOptions().Weights;
        if (values[3] != .5 || values[4] != 1 ||
            Points(values, weights) <= Points(Scores(item, new ScreenFit { W = 1920, H = 1080 }, target), weights) ||
            Points(Scores(new Wall(), new ScreenFit(), target), weights) != -1 ||
            Points(values, new[] { 0,0,0,1,0 }) != 50) throw new Exception("Ranking");
    }
}
