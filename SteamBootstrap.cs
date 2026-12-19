using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

internal static class SteamBootstrap
{
    internal const string DownloadUrl = "https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip";
    const string ExpectedHash = "FC103A323D70CAAAC475AE1CFCACFD8EEC4C6B1E130005C4793F2013B4B019F8";
    const int MaxBytes = 4 * 1024 * 1024;

    static string Text(string zh, string en) { return Strings.English ? en : zh; }

    internal static string State()
    {
        if (File.Exists(Workshop.Cmd))
            return Text("已安装", "Installed");
        return File.Exists(Workshop.Bootstrap)
            ? Text("检测到本地安装文件，等待核验", "Local installer found, verification pending")
            : Text("未安装", "Not installed");
    }

    // Existing SteamCMD copies self-update and do not have the bootstrap hash.
    internal static void PrepareLocal()
    {
        if (!File.Exists(Workshop.Cmd))
            Install(ReadLocal(), Workshop.Cmd, CancellationToken.None);
    }

    internal static async Task InstallAsync(IProgress<string> progress, CancellationToken token)
    {
        if (File.Exists(Workshop.Cmd)) return;
        token.ThrowIfCancellationRequested();
        bool local = File.Exists(Workshop.Bootstrap);
        if (progress != null)
            progress.Report(local ? Text("读取本地安装文件…", "Reading local installer…")
                                  : Text("从 Valve 下载 SteamCMD…", "Downloading SteamCMD from Valve…"));
        var bytes = local ? await Task.Run(() => ReadLocal(), token) : await Download(token);
        if (progress != null)
            progress.Report(Text("核验 SHA-256 和 Valve 数字签名…", "Checking SHA-256 and Valve signature…"));
        await Task.Run(() => Install(bytes, Workshop.Cmd, token), token);
    }

    static byte[] ReadLocal()
    {
        LocalStore.CheckPath(Path.GetDirectoryName(Workshop.Bootstrap));
        if ((File.GetAttributes(Workshop.Bootstrap) & FileAttributes.ReparsePoint) != 0)
            throw new IOException(Text("安装文件不能是链接。", "Installer links are not allowed."));
        using (var file = File.OpenRead(Workshop.Bootstrap))
            return ReadBounded(file, file.Length);
    }

    static async Task<byte[]> Download(CancellationToken token)
    {
        using (var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        using (var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = MaxBytes })
        using (var response = await client.GetAsync(DownloadUrl, HttpCompletionOption.ResponseContentRead, token))
        {
            if (response.StatusCode != HttpStatusCode.OK)
                throw new HttpRequestException(Text("Valve 下载请求失败，HTTP ", "Valve download failed, HTTP ") + (int)response.StatusCode);
            token.ThrowIfCancellationRequested();
            using (var stream = await response.Content.ReadAsStreamAsync())
                return ReadArchive(stream);
        }
    }

    static byte[] ReadArchive(Stream stream)
    {
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            if (archive.Entries.Count != 1 || archive.Entries[0].FullName != "steamcmd.exe")
                throw new InvalidDataException(Text("SteamCMD 压缩包内容异常。", "Unexpected SteamCMD ZIP contents."));
            var entry = archive.Entries[0];
            using (var input = entry.Open())
                return ReadBounded(input, entry.Length);
        }
    }

    static byte[] ReadBounded(Stream input, long length)
    {
        if (length < 1 || length > MaxBytes)
            throw new InvalidDataException(Text("安装文件大小异常。", "Unexpected installer size."));
        using (var reader = new BinaryReader(input))
        {
            var bytes = reader.ReadBytes((int)length);
            if (bytes.Length != length || input.ReadByte() != -1)
                throw new InvalidDataException(Text("安装文件长度不符。", "Installer length mismatch."));
            return bytes;
        }
    }

    static void Install(byte[] bytes, string destination, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using (var sha = SHA256.Create())
            if (BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "") != ExpectedHash)
                throw new InvalidDataException(Text("SteamCMD 哈希不匹配，请核对官方版本。", "SteamCMD hash mismatch. Check the official version."));

        string parent = Path.GetDirectoryName(destination);
        LocalStore.CheckPath(parent);
        Directory.CreateDirectory(parent);
        LocalStore.CheckPath(parent);
        string temp = Path.Combine(parent, "setup-" + Guid.NewGuid().ToString("N") + ".exe");
        bool created = false;
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                output.Write(bytes, 0, bytes.Length);
            }
            using (var locked = File.OpenRead(temp))
                VerifyPublisher(temp);
            token.ThrowIfCancellationRequested();
            File.Move(temp, destination);
            created = false;
        }
        finally
        {
            if (created) File.Delete(temp);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct TrustFile
    {
        public uint size;
        [MarshalAs(UnmanagedType.LPWStr)] public string path;
        public IntPtr file, subject;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct TrustData
    {
        public uint size;
        public IntPtr policy, client;
        public uint ui, revocation, choice;
        public IntPtr file;
        public uint stateAction;
        public IntPtr state, url;
        public uint flags, context;
        public IntPtr settings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true)]
    static extern int WinVerifyTrust(IntPtr owner, ref Guid policy, ref TrustData data);

    static void VerifyPublisher(string path)
    {
        Guid policy = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
        var file = new TrustFile { size = (uint)Marshal.SizeOf(typeof(TrustFile)), path = path };
        var data = new TrustData
        {
            size = (uint)Marshal.SizeOf(typeof(TrustData)),
            ui = 2, choice = 1, flags = 0x1000, // No UI, file input, cached trust data only.
            file = Marshal.AllocHGlobal((int)file.size)
        };
        try
        {
            Marshal.StructureToPtr(file, data.file, false);
            try
            {
                if (WinVerifyTrust(new IntPtr(-1), ref policy, ref data) != 0)
                    throw new InvalidDataException(Text("Windows 无法验证 SteamCMD 签名。", "Windows could not verify the SteamCMD signature."));
            }
            finally { Marshal.DestroyStructure(data.file, typeof(TrustFile)); }
        }
        finally { Marshal.FreeHGlobal(data.file); }
        using (var signed = X509Certificate.CreateFromSignedFile(path))
        using (var cert = new X509Certificate2(signed))
            if (cert.GetNameInfo(X509NameType.SimpleName, false) != "Valve")
                throw new InvalidDataException(Text("签名者不是 Valve。", "Unexpected signer. Expected Valve."));
    }

    internal static void Check()
    {
        using (var zip = new MemoryStream())
        {
            using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, true))
                archive.CreateEntry("../steamcmd.exe");
            zip.Position = 0;
            try { ReadArchive(zip); throw new Exception("Unsafe archive accepted"); }
            catch (InvalidDataException) { }
        }
        try { Install(new byte[1], null, CancellationToken.None); throw new Exception("Wrong hash accepted"); }
        catch (InvalidDataException) { }
        try { ReadBounded(Stream.Null, MaxBytes + 1); throw new Exception("Size limit failed"); }
        catch (InvalidDataException) { }
        try { Install(null, null, new CancellationToken(true)); throw new Exception("Cancellation ignored"); }
        catch (OperationCanceledException) { }
    }
}
