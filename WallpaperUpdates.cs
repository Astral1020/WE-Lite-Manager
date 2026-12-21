using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

public partial class App
{
    class UpdateEnvelope
    {
        public UpdateResponse response { get; set; }
    }

    class UpdateResponse
    {
        public UpdateDetail[] publishedfiledetails { get; set; }
    }

    class WorkshopTag { public string tag { get; set; } }

    class UpdateDetail
    {
        public string publishedfileid { get; set; }
        public int result { get; set; }
        public int consumer_app_id { get; set; }
        public WorkshopTag[] tags { get; set; }
        public long time_updated { get; set; }
    }

    static bool AllowedDownload(string json, string id)
    {
        var data = new JavaScriptSerializer { MaxJsonLength = 12000000 }.Deserialize<UpdateEnvelope>(json);
        var item = data.response.publishedfiledetails.SingleOrDefault();
        if (item == null || item.result != 1 || item.consumer_app_id != 431960 ||
            item.publishedfileid != id || item.tags == null) return false;
        var risk = Risk(new Wall { Tags = item.tags.Select(t => t.tag).ToArray() });
        return risk == Exposure.Video || risk == Exposure.Scene;
    }

    static async System.Threading.Tasks.Task CheckDownloadType(string id)
    {
        var form = new Dictionary<string, string> { { "itemcount", "1" }, { "publishedfileids[0]", id } };
        using (var content = new FormUrlEncodedContent(form))
        using (var response = await Workshop.Net.PostAsync("https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/", content))
        {
            response.EnsureSuccessStatusCode();
            if (!AllowedDownload(await response.Content.ReadAsStringAsync(), id))
                throw new InvalidOperationException(Caption("已禁止网页或类型不明的下载。", "Web and unverified downloads are blocked."));
        }
    }

    static void ReadUpdates(string json, Dictionary<string, DateTime> times, string[] ids)
    {
        var data = new JavaScriptSerializer { MaxJsonLength = 12000000 }.Deserialize<UpdateEnvelope>(json);
        foreach (var item in data.response.publishedfiledetails)
        {
            if (item == null || item.result != 1 || item.consumer_app_id != 431960 ||
                !ids.Contains(item.publishedfileid) || item.time_updated <= 0 || item.time_updated > 253402300799L) continue;
            times[item.publishedfileid] = DateTimeOffset.FromUnixTimeSeconds(item.time_updated).UtcDateTime;
        }
    }

    static int UpdateRank(Wall w, Dictionary<string, DateTime> times)
    {
        DateTime remote;
        if (!times.TryGetValue(w.Id, out remote)) return 1;
        return remote > w.Local.Date ? 0 : 2;
    }

    static void CheckUpdateResults()
    {
        var times = new Dictionary<string, DateTime>();
        ReadUpdates(@"{""response"":{""publishedfiledetails"":[
            {""result"":1,""consumer_app_id"":431960,""publishedfileid"":""42"",""time_updated"":100},
            {""result"":1,""consumer_app_id"":42,""publishedfileid"":""43"",""time_updated"":100},
            {""result"":9,""publishedfileid"":""44""},
            {""result"":1,""consumer_app_id"":431960,""publishedfileid"":""45"",""time_updated"":100}]}}",
            times, new[] { "42", "43", "44" });
        var w = new Wall { Id = "42", Local = new LocalEntry() };
        if (times.Count != 1 || UpdateRank(w, times) != 0) throw new Exception("Update response");
        w.Local.Date = DateTimeOffset.FromUnixTimeSeconds(100).UtcDateTime;
        if (UpdateRank(w, times) != 2) throw new Exception("Same timestamp");
        w.Id = "43";
        if (UpdateRank(w, times) != 1) throw new Exception("Unknown item");
    }

    void ShowUpdates()
    {
        if (Workshop.Offline) { MessageBox.Show(win, OfflineHint()); return; }
        var rows = (localRows ?? new List<Wall>()).Where(w => !w.Local.Trash && w.Local.Source == "已导入" && Workshop.Valid(w.Id)).ToArray();
        if (rows.Length == 0)
        {
            MessageBox.Show(win, Caption("没有可检查的已导入壁纸。", "No imported Workshop items to check."));
            return;
        }
        if (!Confirm(win, String.Format(Caption("向 Steam 查询全部 {0} 张已导入壁纸的更新时间？仅提交作品 ID，不下载或替换文件。",
            "Check all {0} imported wallpapers with Steam? Only item IDs are submitted. No downloads or replacements."), rows.Length))) return;
        StackPanel body;
        TextBlock foot;
        var dialog = ToolWindow(Strings.T("检查壁纸更新"), out body, out foot);
        var cancel = new CancellationTokenSource();
        dialog.Closed += delegate { cancel.Cancel(); };
        dialog.Loaded += async delegate
        {
            var times = new Dictionary<string, DateTime>();
            try
            {
                for (int i = 0; i < rows.Length; i += 50)
                {
                    if (Workshop.Offline || cancel.IsCancellationRequested) return;
                    foot.Text = Caption("正在查询 ", "Checking ") + i + " / " + rows.Length;
                    string[] ids = rows.Skip(i).Take(50).Select(w => w.Id).ToArray();
                    var form = new Dictionary<string, string> { { "itemcount", ids.Length.ToString() } };
                    for (int n = 0; n < ids.Length; n++) form["publishedfileids[" + n + "]"] = ids[n];
                    using (var content = new FormUrlEncodedContent(form))
                    using (var response = await Workshop.Net.PostAsync("https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/", content, cancel.Token))
                    {
                        response.EnsureSuccessStatusCode();
                        ReadUpdates(await response.Content.ReadAsStringAsync(), times, ids);
                    }
                }
            }
            catch (Exception)
            {
                if (cancel.IsCancellationRequested) return;
                body.Children.Add(Note(Caption("查询中断，请检查网络或代理后重试。", "Request interrupted. Check the network or proxy and retry.")));
            }
            if (cancel.IsCancellationRequested) return;
            body.Children.Add(Note(Caption("以本机 project.json 修改时间估算。复制或编辑文件可能影响判断。",
                "Estimated from the local project.json modification time. Copies or edits can affect results.")));
            var labels = new[] { Caption("可能有更新", "Possibly newer"), Caption("未知", "Unknown"), Caption("未发现较新时间", "No newer timestamp") };
            var sorted = rows.OrderBy(w => UpdateRank(w, times)).ToArray();
            foot.Text = String.Join("    ", Enumerable.Range(0, 3).Select(n => labels[n] + " " + rows.Count(w => UpdateRank(w, times) == n)));
            var results = new StackPanel();
            body.Children.Add(results);
            int offset = 0;
            Action render = null;
            render = delegate
            {
                results.Children.Clear();
                foreach (var w in sorted.Skip(offset).Take(20))
                {
                    int rank = UpdateRank(w, times);
                    var block = Section(results, labels[rank] + "  ·  " + w.Title);
                    block.Children.Add(Note(Caption("本机 ", "Local ") + w.Local.Date.ToLocalTime().ToString("g") +
                        "    Steam " + (rank == 1 ? "—" : times[w.Id].ToLocalTime().ToString("g"))));
                    ToolButton(Buttons(block), Strings.T("原作页面"), () => {
                        try { System.Diagnostics.Process.Start(w.Link); } catch (Exception ex) { ShowError(ex); }
                    });
                }
                if (rows.Length > 20)
                {
                    var nav = Buttons(results);
                    ToolButton(nav, Caption("上一页", "Previous"), () => { offset -= 20; render(); }, offset > 0);
                    ToolButton(nav, Caption("下一页", "Next"), () => { offset += 20; render(); }, offset + 20 < rows.Length);
                }
                results.BringIntoView(new Rect(0,0,1,1));
            };
            render();
        };
        dialog.ShowDialog();
    }
}
