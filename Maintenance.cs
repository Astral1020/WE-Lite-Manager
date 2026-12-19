using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

public partial class App
{
    sealed class UpdatePolicy
    {
        public bool Enabled;
        public long Last;
        public bool Due(long now)
        {
            return Enabled && !Workshop.Offline && (Last <= 0 || Last > now || now - Last >= TimeSpan.TicksPerDay);
        }
    }

    static string UpdatePolicyFile { get { return Path.Combine(Workshop.Data, "release-check.json"); } }

    static UpdatePolicy ReadPolicy()
    {
        try
        {
            if (File.Exists(UpdatePolicyFile) && new FileInfo(UpdatePolicyFile).Length < 4096)
                return new JavaScriptSerializer().Deserialize<UpdatePolicy>(File.ReadAllText(UpdatePolicyFile)) ?? new UpdatePolicy();
        }
        catch (Exception) { }
        return new UpdatePolicy();
    }

    static bool AutoEnabled() { return ReadPolicy().Enabled; }

    static async Task<Version> LatestRelease(CancellationToken token)
    {
        if (Workshop.Offline) throw new InvalidOperationException(OfflineHint());
        using (var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        using (var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(12) })
        using (var request = new HttpRequestMessage(HttpMethod.Head, ReleasePage + "/latest"))
        using (var response = await client.SendAsync(request, token))
        {
            if ((int)response.StatusCode != 302 && (int)response.StatusCode != 301)
                throw new HttpRequestException("GitHub HTTP " + (int)response.StatusCode);
            return PublishedVersion(response.Headers.Location);
        }
    }

    async void CheckAtStartup()
    {
        var policy = ReadPolicy();
        long now = DateTime.UtcNow.Ticks;
        if (!policy.Due(now)) return;
        var cancel = new CancellationTokenSource();
        EventHandler stop = delegate { cancel.Cancel(); };
        win.Closed += stop;
        try
        {
            policy.Last = now;
            SaveFolderJson(UpdatePolicyFile, policy);
            var version = await LatestRelease(cancel.Token);
            if (version > CurrentVersion && win.IsVisible && !Workshop.Offline && AutoEnabled())
            {
                var button = B("ReleaseNotice");
                button.Content = "↑ v" + version;
                button.Visibility = Visibility.Visible;
                button.Click += delegate {
                    try
                    {
                        if (Workshop.Offline) { Status(OfflineHint()); return; }
                        System.Diagnostics.Process.Start(ReleasePage + "/tag/v" + version);
                    }
                    catch (Exception e) { ShowError(e); }
                };
            }
        }
        catch (Exception)
        {
            if (!cancel.IsCancellationRequested && !Workshop.Offline)
                Status(Caption("版本检查未完成，可在设置中重试。", "Update check unavailable. Retry in Settings."));
        }
        finally { win.Closed -= stop; cancel.Dispose(); }
    }

    static void CheckMaintenance()
    {
        var p = new UpdatePolicy { Last = TimeSpan.TicksPerDay };
        long now = 2 * TimeSpan.TicksPerDay;
        if (p.Due(now)) throw new Exception("Default update consent");
        bool offline = Workshop.Offline;
        try
        {
            p.Enabled = true;
            Workshop.Offline = true;
            if (p.Due(now)) throw new Exception("Offline update check");
            Workshop.Offline = false;
            if (!p.Due(now) || p.Due(now - 1)) throw new Exception("Update interval");
        }
        finally { Workshop.Offline = offline; }
        Languages.Check();
    }
}
