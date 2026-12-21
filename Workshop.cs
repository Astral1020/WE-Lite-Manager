using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Map = System.Collections.Generic.Dictionary<string, object>;

public class Wall
{
    [ScriptIgnore]
    public LocalEntry Local { get; set; }
    internal VideoInfo Video;
    public string AuthorId { get; set; }
    public int Stars { get; set; }
    public string SizeSource { get; set; }
    public string Id { get; set; }
    public string Title { get; set; }
    public string Info { get; set; }
    public string Description { get; set; }
    public string Image { get; set; }
    public string Project { get; set; }
    public string[] Tags { get; set; }

    public long Bytes;
    public string Label
    {
        get
        {
            return Local != null ? Local.Label : Project != null ? Strings.T("本机") : Workshop.Has(Id) ? Strings.T("已导入") : Strings.T("创意工坊");
        }
    }

    public string Link
    {
        get
        {
            return "https://steamcommunity.com/sharedfiles/filedetails/?id=" + Id;
        }
    }
}

public static class Workshop
{
    public static string Root = Path.Combine((string)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders", "Local AppData", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)), "Programs", "Wallpaper Engine");
    public static string Backup
    {
        get
        {
            return Path.Combine(Root, "projects", "backup");
        }
    }

    public static string Data = Portable.Resolve();
    public static string Bootstrap = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\SteamCMD\steamcmd.exe"));
    public static string Cmd = Path.Combine(Data, "SteamCMD", "steamcmd.exe");
    public static volatile bool Offline;

    public static void Prepare()
    {
        SteamBootstrap.PrepareLocal();
    }
    public static HttpClient Net = Client("");
    public static HttpClient Client(string proxy)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate
        };
        if (proxy != "")
        {
            Uri endpoint;
            if (!Uri.TryCreate(proxy.Contains("://") ? proxy : "http://" + proxy, UriKind.Absolute, out endpoint) || endpoint.Scheme != "http" || endpoint.UserInfo != "" || endpoint.PathAndQuery != "/" || endpoint.Fragment != "" || endpoint.Port < 1)
                throw new Exception(Strings.T("请填写 HTTP 代理地址和端口，或留空跟随系统。"));
            handler.Proxy = new System.Net.WebProxy(endpoint);
        }
        else
            handler.Proxy = System.Net.WebRequest.GetSystemWebProxy();
        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(12),
            MaxResponseContentBufferSize = 12000000
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 WE-Lite/1.1");
        return client;
    }

    public static void Reconnect(string proxy)
    {
        var previous = Net;
        Net = Client(proxy);
        previous.Dispose();
    }

    public static async Task<string> Fetch(string url, System.Threading.CancellationToken token = default(System.Threading.CancellationToken))
    {
        if (Offline) throw new InvalidOperationException(Strings.T("已选择离线模式"));
        var client = Net;
        for (int attempt = 0;; attempt++)
        {
            try
            {
                using (var response = await client.GetAsync(url, token).ConfigureAwait(false))
                {
                    if ((int)response.StatusCode == 429)
                        throw new InvalidOperationException(Strings.T("Steam 限制了请求频率，请稍后继续"));
                    response.EnsureSuccessStatusCode();
                    return Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
                }
            }
            catch (HttpRequestException)
            {
                if (attempt > 0 || client != Net || token.IsCancellationRequested)
                    throw;
            }

            await Task.Delay(650, token).ConfigureAwait(false);
        }
    }

    public static string Explain(Exception e)
    {
        for (Exception cause = e; cause != null; cause = cause.InnerException)
        {
            if (cause is TaskCanceledException)
                return Strings.T("Steam 社区连接超时");
            if (cause is System.Security.Authentication.AuthenticationException || cause is IOException)
                return Strings.T("Steam 社区 HTTPS 连接中断，请检查社区加速后点重新连接");
            var web = cause as System.Net.WebException;
            if (web != null && web.Status == System.Net.WebExceptionStatus.TrustFailure)
                return Strings.T("Steam 社区证书验证失败");
        }

        return e.GetBaseException().Message;
    }

    internal static string CacheFile
    {
        get
        {
            return Path.Combine(Data, "browse-cache.json");
        }
    }

    public static List<Wall> Cached()
    {
        try
        {
            if (File.Exists(CacheFile))
            {
                var rows = new JavaScriptSerializer { MaxJsonLength = 12000000 }.Deserialize<List<Wall>>(File.ReadAllText(CacheFile));
                if (rows != null) return rows.Where(ValidRemote).ToList();
            }
        }
        catch (Exception)
        {
        }

        return new List<Wall>();
    }

    public static void Remember(List<Wall> fresh)
    {
        if (fresh.Count == 0)
            return;
        try
        {
            var old = File.Exists(CacheFile) ? Cached() : new List<Wall>();
            var all = fresh.Concat(old).GroupBy(x => x.Id).Select(g => g.First()).Take(600).ToList();
            var json = new JavaScriptSerializer
            {
                MaxJsonLength = 12000000
            }.Serialize(all);
            File.WriteAllText(CacheFile + ".tmp", json);
            if (File.Exists(CacheFile))
                File.Replace(CacheFile + ".tmp", CacheFile, null);
            else
                File.Move(CacheFile + ".tmp", CacheFile);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public static bool Matches(Wall w, string query, string[] tags)
    {
        return tags.Where(t => t != "").All(t => w.Tags.Contains(t, StringComparer.OrdinalIgnoreCase)) && (w.Title + " " + w.Description + " " + w.Id + " " + String.Join(" ", w.Tags)).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static bool Valid(string id)
    {
        return id != null && Regex.IsMatch(id, @"\A[1-9][0-9]{0,18}\z");
    }

    internal static bool PreviewHost(string address)
    {
        Uri uri;
        return Uri.TryCreate(address, UriKind.Absolute, out uri) && uri.Scheme == "https" && uri.IsDefaultPort &&
            uri.UserInfo.Length == 0 && (uri.Host.EndsWith(".steamusercontent.com", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.EndsWith(".steamstatic.com", StringComparison.OrdinalIgnoreCase));
    }

    internal static bool ValidRemote(Wall item)
    {
        if (item == null || !Valid(item.Id) || item.Tags == null || item.Info == null || item.Project != null) return false;
        if (!PreviewHost(item.Image)) item.Image = null;
        return true;
    }

    public static bool Has(string id)
    {
        return Valid(id) && File.Exists(Path.Combine(Backup, id, "project.json"));
    }

    static Map Parse(string json)
    {
        return new JavaScriptSerializer
        {
            MaxJsonLength = 12000000
        }.Deserialize<Map>(json);
    }

    static string S(Map m, string k)
    {
        return m.ContainsKey(k) ? Convert.ToString(m[k]) : "";
    }

    static IEnumerable<Map> Rows(Map m, string k)
    {
        return m.ContainsKey(k) && m[k] is System.Collections.IEnumerable ? ((System.Collections.IEnumerable)m[k]).OfType<Map>() : Enumerable.Empty<Map>();
    }

    public static List<Wall> Read(string html, out int pages, int expectedPage = 0)
    {
        var match = Regex.Match(html, "id=\"valve-ssr-data\"[^>]*>(.*?)</script>", RegexOptions.Singleline);
        if (!match.Success)
            throw new Exception(Strings.T("没有找到 Steam 公开数据，请检查网络或打开网页查看。"));
        Map context = (Map)Parse(match.Groups[1].Value)["renderContext"];
        foreach (Map q in Rows(Parse(S(context, "queryData")), "queries"))
        {
            var data = ((Map)q["state"])["data"] as Map;
            if (data == null || !data.ContainsKey("total_count") || !data.ContainsKey("current_page"))
                continue;
            if (expectedPage > 0 && Convert.ToInt32(data["current_page"]) != expectedPage && Convert.ToInt32(data["total_count"]) > 0)
                throw new InvalidOperationException(Strings.T("Steam 返回的页码不符，已保留现有结果"));
            pages = data.ContainsKey("total_pages") ? Math.Max(1, Convert.ToInt32(data["total_pages"])) : 1;
            var list = new List<Wall>();
            foreach (Map m in Rows(data, "results"))
            {
                string id = S(m, "publishedfileid");
                if (!Valid(id) || S(m, "consumer_appid") != "431960" || S(m, "banned") == "True")
                    continue;
                long size;
                long.TryParse(S(m, "file_size"), out size);
                var tags = Rows(m, "tags").Select(t => S(t, "tag")).ToArray();
                if (tags.Contains("Application") || tags.Contains("Asset"))
                    continue;
                string res = tags.FirstOrDefault(t => t.Contains(" x ")) ?? "";
                int rating;
                Int32.TryParse(S(m, "star_rating"), out rating);
                string creator = S(m, "creator");
                list.Add(new Wall { Id = id, AuthorId = Valid(creator) ? creator : null, Stars = rating, Image = S(m, "preview_url"), Title = S(m, "title"), Description = S(m, "short_description"), Tags = tags, Bytes = size, Info = String.Format("{0:0.#} MB   ·   {1}   {2}   ★ {3}", size / 1048576d, tags.FirstOrDefault(), res, S(m, "star_rating")) });
            }

            return list.Where(ValidRemote).ToList();
        }

        throw new Exception(Strings.T("未识别到结果列表，请在网页核对筛选条件。"));
    }

    public static string Url(int page, string sort, string query, IEnumerable<string> tags)
    {
        string url = "https://steamcommunity.com/workshop/browse/?appid=431960&l=" + (Strings.English ? "english" : "schinese") + "&p=" + page + "&browsesort=" + sort + "&actualsort=" + sort + "&searchtext=" + Uri.EscapeDataString(query);
        int n = 0;
        foreach (string t in tags.Where(t => t != ""))
            url += "&requiredtags%5B" + (n++) + "%5D=" + Uri.EscapeDataString(t);
        return url;
    }

    static string Child(string root, string name)
    {
        if (String.IsNullOrWhiteSpace(name) || name.Contains(":") || Path.IsPathRooted(name))
            return null;
        var path = Path.GetFullPath(Path.Combine(root, name));
        if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return null;
        LocalStore.CheckPath(Path.GetDirectoryName(path));
        return (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0 ? path : null;
    }

    // 仅读取 v25 包索引中的场景元数据，不解包资源。
    static string PackedScene(string path)
    {
        if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            return null;
        using (var reader = new BinaryReader(File.OpenRead(path)))
        {
            if (reader.ReadInt32() != 8 || Encoding.ASCII.GetString(reader.ReadBytes(8)) != "PKGV0025")
                return null;
            int count = reader.ReadInt32(), offset = -1, length = 0;
            if (count < 1 || count > 50000)
                return null;
            for (int i = 0; i < count; i++)
            {
                int size = reader.ReadInt32();
                if (size < 1 || size > 1024 || reader.BaseStream.Position > 4194304)
                    return null;
                string entry = Encoding.UTF8.GetString(reader.ReadBytes(size));
                int pos = reader.ReadInt32(), len = reader.ReadInt32();
                if (entry == "scene.json")
                {
                    offset = pos;
                    length = len;
                }
            }

            if (offset < 0 || length < 2 || length > 2097152 || reader.BaseStream.Position + offset + length > reader.BaseStream.Length)
                return null;
            reader.BaseStream.Seek(offset, SeekOrigin.Current);
            return Encoding.UTF8.GetString(reader.ReadBytes(length));
        }
    }

    static string CanvasSize(string dir, string file)
    {
        try
        {
            string json = file == null ? PackedScene(Path.Combine(dir, "scene.pkg")) : file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && new FileInfo(file).Length <= 2097152 ? File.ReadAllText(file) : null;
            if (json == null)
                return null;
            var scene = Parse(json);
            object general, projection;
            if (!scene.TryGetValue("general", out general) || !(general is Map) || !((Map)general).TryGetValue("orthogonalprojection", out projection) || !(projection is Map))
                return null;
            var view = (Map)projection;
            int width, height;
            if (!int.TryParse(S(view, "width"), out width) || !int.TryParse(S(view, "height"), out height) || width < 100 || height < 100)
                return null;
            return width + " x " + height;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static Wall Local(string dir)
    {
        var path = Path.Combine(dir, "project.json");
        LocalStore.CheckPath(dir);
        var project = new FileInfo(path);
        if ((project.Attributes & FileAttributes.ReparsePoint) != 0 || project.Length > 12000000) throw new InvalidDataException();
        var m = Parse(File.ReadAllText(path));
        string type = S(m, "type").ToLowerInvariant();
        if (type == "" && S(m, "file").EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            type = "scene";
        if (!new[]
        {
            "scene",
            "video",
            "web"
        }.Contains(type))
            throw new Exception(Strings.T("仅支持场景、视频和网页壁纸。"));
        string file = Child(dir, S(m, "file"));
        if (file == null && !(type == "scene" && File.Exists(Path.Combine(dir, "scene.pkg"))))
            throw new Exception(Strings.T("壁纸资源不完整。"));
        string id = Path.GetFileName(dir);
        var tags = new List<string>
        {
            type
        };
        if (m.ContainsKey("tags") && m["tags"] is System.Collections.IEnumerable)
            tags.AddRange(((System.Collections.IEnumerable)m["tags"]).OfType<string>());
        string size = type == "scene" ? CanvasSize(dir, file) : null;
        if (size != null)
            tags.Insert(1, size);
        else if (S(m, "resolution") != "")
            tags.Add(S(m, "resolution"));
        return new Wall
        {
            Title = S(m, "title") == "" ? id : S(m, "title"),
            Id = id,
            Project = path,
            Image = Child(dir, S(m, "preview")),
            Info = type + "   ·   " + (size ?? id),
            Description = S(m, "description"),
            Tags = tags.ToArray(),
            SizeSource = size == null ? null : Strings.T("场景画布")
        };
    }

    public static List<Wall> Library(out int skipped)
    {
        var list = new List<Wall>();
        skipped = 0;
        foreach (var folder in new[]
        {
            "backup",
            "myprojects",
            "defaultprojects"
        }

        )
        {
            var root = Path.Combine(Root, "projects", folder);
            if (!Directory.Exists(root))
                continue;
            foreach (string dir in Directory.GetDirectories(root))
            {
                try
                {
                    list.Add(Local(dir));
                }
                catch
                {
                    skipped++;
                }
            }
        }

        var known = Cached().Where(x => Valid(x.Id) && x.Tags != null).ToLookup(x => x.Id);
        foreach (var w in list.Where(x => Valid(x.Id) && x.SizeSource == null))
        {
            var online = known[w.Id].FirstOrDefault();
            if (online != null)
                w.Tags = w.Tags.Concat(online.Tags).Distinct().ToArray();
        }

        return list;
    }

    internal static void CheckTree(string source, string dest)
    {
        var d = new DirectoryInfo(source);
        if ((d.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new Exception(Strings.T("不支持链接目录。"));
        if (dest != null)
            Directory.CreateDirectory(dest);
        foreach (var f in d.GetFiles())
        {
            if ((f.Attributes & FileAttributes.ReparsePoint) != 0 || Regex.IsMatch(f.Extension, @"^\.(exe|scr|bat|cmd|ps1|lnk|msi|com|vbs|dll|hta|pif|cpl|msp|msix|vbe|wsf|wsh|jse|reg|url|scf|sys|jar)$", RegexOptions.IgnoreCase))
                throw new IOException(Strings.T("发现可执行文件或链接，导入已停止。"));
            if (dest != null)
                f.CopyTo(Path.Combine(dest, f.Name));
        }

        foreach (var sub in d.GetDirectories())
            CheckTree(sub.FullName, dest == null ? null : Path.Combine(dest, sub.Name));
    }

    internal static void ValidateTree(string source)
    {
        CheckTree(source, null);
        Local(source);
    }

    public static void Import(string source, string id)
    {
        if (!Valid(id) || !Directory.Exists(Backup))
            throw new Exception(Strings.T("请检查作品 ID 和 WE 的 projects\\backup 目录。"));
        var dest = Path.Combine(Backup, id);
        if (Directory.Exists(dest))
            throw new IOException(Strings.T("本机已有同名目录，未覆盖。"));
        var stage = Path.Combine(Root, ".we-stage-" + Guid.NewGuid().ToString("N"));
        try
        {
            CheckTree(source, stage);
            Local(stage);
            // A scanner can briefly hold a newly copied directory. Never retry a collision.
            for (int attempt = 0; ; attempt++)
            {
                try { Directory.Move(stage, dest); break; }
                catch (IOException e)
                {
                    int code = e.HResult & 65535;
                    if (attempt >= 3 || (code != 5 && code != 32) || !Directory.Exists(stage) ||
                        File.Exists(dest) || Directory.Exists(dest)) throw;
                    System.Threading.Thread.Sleep(80 << attempt);
                    LocalStore.CheckPath(stage);
                    LocalStore.CheckPath(Backup);
                    ValidateTree(stage);
                }
            }
        }
        finally
        {
            if (Directory.Exists(stage))
                Directory.Delete(stage, true);
        }
    }

    public static async Task<BitmapImage> Thumb(string url, System.Threading.CancellationToken token = default(System.Threading.CancellationToken))
    {
        if (String.IsNullOrEmpty(url))
            return null;
        byte[] bytes;
        bool fetched = false;
        if (Path.IsPathRooted(url))
        {
            if (url.StartsWith(@"\\") || !File.Exists(url)) return null;
            bytes = await Task.Run(() => {
                LocalStore.CheckPath(Path.GetDirectoryName(url));
                var file = new FileInfo(url);
                if (file.Length > 32 * 1024 * 1024 || (file.Attributes & FileAttributes.ReparsePoint) != 0) return null;
                return File.ReadAllBytes(url);
            }, token).ConfigureAwait(false);
            if (bytes == null) return null;
        }
        else
        {
            if (!PreviewHost(url))
                return null;
            bytes = await Task.Run(() => StorageThumb.Read(url), token).ConfigureAwait(false);
            if (bytes == null)
            {
                if (Offline) return null;
                using (var response = await Net.GetAsync(url + "?imw=480&imh=270&ima=fit", token).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                    fetched = true;
                }
            }
        }

        token.ThrowIfCancellationRequested();
        var image = new BitmapImage();
        using (var s = new MemoryStream(bytes))
        {
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 480;
            image.StreamSource = s;
            image.EndInit();
            image.Freeze();
        }

        if (fetched) await Task.Run(() => StorageThumb.Save(url, bytes), token).ConfigureAwait(false);
        return image;
    }
}
