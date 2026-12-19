using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

// SteamCMD owns the interactive console. File lengths are a hint, never proof of completion.
internal sealed class DownloadMeter
{
    readonly long expected;
    readonly string[] folders;
    readonly Stopwatch clock = Stopwatch.StartNew();
    long previous = -1;
    double lastTime;
    int increases;

    public double? Percent { get; private set; }

    public DownloadMeter(string id, long expectedBytes)
        : this(Path.Combine(Workshop.Data, "SteamCMD", "steamapps", "workshop"), id, expectedBytes) { }

    DownloadMeter(string root, string id, long expectedBytes)
    {
        if (!Workshop.Valid(id)) throw new ArgumentException(Strings.T("作品 ID 无效。"));
        expected = expectedBytes;
        folders = new[] {
            Path.Combine(root, "downloads", "431960", id),
            Path.Combine(root, "temp", "431960", id),
            Path.Combine(root, "content", "431960", id)
        };
    }

    static string Text(string zh, string en) { return Strings.English ? en : zh; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool GetDiskFreeSpaceEx(string directory, out ulong available, out ulong total, out ulong free);

    static void RequireSpace(string volume, long expectedBytes, ulong available)
    {
        if (available > 0 && (expectedBytes <= 0 || (ulong)expectedBytes <= available)) return;
        throw new IOException(volume + Text(" 空间不足，可用 ", " has insufficient space. Available ") +
            LocalStore.Format((long)available) + (expectedBytes <= 0 ? "" :
            Text("，作品预计 ", ", estimated item size ") + LocalStore.Format(expectedBytes)));
    }

    public static void CheckSpace(long expectedBytes)
    {
        // Same-volume imports are directory moves. A cross-volume copy needs space on both drives.
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in new[] { LocalStore.Cache, Workshop.Backup })
        {
            LocalStore.CheckPath(path);
            string root = Path.GetPathRoot(Path.GetFullPath(path));
            if (!roots.Add(root)) continue;
            ulong available, total, free;
            if (!GetDiskFreeSpaceEx(root.TrimEnd('\\') + "\\", out available, out total, out free))
                throw new IOException(Text("无法检查磁盘空间 ", "Could not check free space on ") + root);
            RequireSpace(root, expectedBytes, available);
        }
    }

    // Count only one item and bound each pass even for unusually large directory trees.
    long Scan()
    {
        long largest = 0;
        int budget = 4096;
        var watch = Stopwatch.StartNew();
        var pending = new Stack<DirectoryInfo>();
        foreach (var path in folders)
        {
            if (!Directory.Exists(path)) continue;
            long size = 0;
            pending.Push(new DirectoryInfo(path));
            while (pending.Count > 0)
            {
                var parent = pending.Pop();
                LocalStore.CheckPath(parent.FullName);
                foreach (var entry in parent.EnumerateFileSystemInfos())
                {
                    if (--budget < 0 || watch.ElapsedMilliseconds > 150) return -1;
                    if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    var sub = entry as DirectoryInfo;
                    if (sub != null) pending.Push(sub);
                    else size = checked(size + ((FileInfo)entry).Length);
                }
            }
            // The same files may be visible in two locations during a move.
            largest = Math.Max(largest, size);
        }
        return largest;
    }

    public string Sample()
    {
        long bytes;
        try { bytes = Scan(); }
        catch (IOException) { bytes = -1; }
        catch (UnauthorizedAccessException) { bytes = -1; }
        catch (OverflowException) { bytes = -1; }
        catch (System.Security.SecurityException) { bytes = -1; }
        return Describe(bytes, clock.Elapsed.TotalSeconds);
    }

    string Describe(long bytes, double now)
    {
        Percent = null;
        double interval = now - lastTime;
        long delta = previous > 0 ? bytes - previous : 0;
        bool growing = delta > 0 && interval >= 0.5 && interval <= 10 && bytes < expected;
        increases = growing ? increases + 1 : 0;
        previous = bytes;
        lastTime = now;

        if (bytes < 0) return Text("无法估算进度，请查看 SteamCMD。", "Progress unavailable. See SteamCMD.");
        if (bytes == 0) return Text("等待登录或文件写入…", "Waiting for sign-in or files…");
        string size = Text("文件大小 ", "File size ") + LocalStore.Format(bytes);
        if (expected <= 0) return size + Text(" · 总大小未知", " · Total unknown");
        if (bytes >= expected) return size + Text(" · 可能已预分配，等待 SteamCMD", " · Possibly preallocated, awaiting SteamCMD");
        if (!growing) return size + " / " + LocalStore.Format(expected);

        Percent = Math.Min(99, Math.Floor(100d * bytes / expected));
        string status = Text("估算 ", "Est. ") + Percent.Value + "% · " + size + " / " + LocalStore.Format(expected);
        if (increases < 2) return status;
        double rate = delta / interval;
        double seconds = (expected - bytes) / rate;
        if (rate < 1024 || seconds > 86400) return status;
        string eta = seconds < 60 ? Math.Ceiling(seconds) + "s" : Math.Ceiling(seconds / 60) + " min";
        return status + Text(" · 文件增长约 ", " · File growth ~") + LocalStore.Format((long)rate) +
            Text("/s · 剩余约 ", "/s · ETA ~") + eta;
    }

    public static void Check()
    {
        RequireSpace("test", 10, 10);
        RequireSpace("test", 0, 1);
        try { RequireSpace("test", 10, 9); throw new Exception("Space check failed"); }
        catch (IOException) { }
        string root = Path.GetFullPath(Path.Combine("bin", "meter-" + Guid.NewGuid().ToString("N")));
        var meter = new DownloadMeter(root, "123456789", 8192);
        if (Directory.Exists(root)) throw new IOException("Test folder already exists");
        Directory.CreateDirectory(root);
        try
        {
            foreach (string dir in meter.folders)
            {
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, "test"), new byte[1024]);
            }
            File.WriteAllBytes(Path.Combine(root, "other"), new byte[8000]);
            if (meter.Scan() != 1024) throw new Exception("Duplicate or unrelated files counted");
            meter.Describe(1024, 1);
            meter.Describe(2048, 2);
            if (meter.Percent != 25 || !meter.Describe(4096, 3).Contains("/s")) throw new Exception("Growth sampling");
            foreach (long n in new long[] { 4096, 0, -1, 8192, 10000 })
            {
                meter.Describe(n, 4);
                if (meter.Percent.HasValue) throw new Exception("Unreliable estimate");
            }
            var unknown = new DownloadMeter(root, "123456789", 0);
            unknown.Sample();
            unknown.Describe(2048, 3);
            if (unknown.Percent.HasValue) throw new Exception("Unknown size");
        }
        finally
        {
            foreach (string dir in meter.folders)
            {
                File.Delete(Path.Combine(dir, "test"));
                Directory.Delete(dir);
                Directory.Delete(Path.GetDirectoryName(dir));
                Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(dir)));
            }
            File.Delete(Path.Combine(root, "other"));
            Directory.Delete(root);
        }
    }
}
