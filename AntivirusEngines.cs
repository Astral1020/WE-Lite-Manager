using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

internal sealed class AntivirusEngines
{
    // IWSCProductList exposes product status, not a standard command to scan a directory.
    [ComImport, Guid("722A338C-6E8E-4E72-AC27-1417FB0C81C2"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface ProductList
    {
        void Initialize(uint provider);
        int get_Count();
        [return: MarshalAs(UnmanagedType.Interface)] Product get_Item(int index);
    }

    [ComImport, Guid("8C38232E-3A45-4A27-92B0-1A16A975F669"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface Product
    {
        [return: MarshalAs(UnmanagedType.BStr)] string get_ProductName();
        int get_ProductState();
    }

    sealed class Entry
    {
        internal string Name;
        internal int State;
        internal bool Defender { get { return Regex.IsMatch(Name, @"\bDefender\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); } }
    }

    static Entry[] Inventory()
    {
        try
        {
            var list = (ProductList)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("17072F7B-9ABE-4A74-A261-1EB76B55107A")));
            try
            {
                list.Initialize(4); // WSC_SECURITY_PROVIDER_ANTIVIRUS
                var entries = new List<Entry>();
                int count = list.get_Count();
                for (int i = 0; i < count; ++i)
                {
                    var product = list.get_Item(i);
                    try { entries.Add(new Entry { Name = product.get_ProductName() ?? "", State = product.get_ProductState() }); }
                    finally { Marshal.ReleaseComObject(product); }
                }
                return entries.ToArray();
            }
            finally { Marshal.ReleaseComObject(list); }
        }
        catch (Exception) { return new Entry[0]; } // WSC may be unavailable on Windows Server.
    }

    static string Text(string zh, string en) { return Strings.English ? en : zh; }

    internal static string[] Registered()
    {
        var labels = Strings.English ? new[] { "On", "Off", "Snoozed", "Expired", "Unknown" }
                                     : new[] { "已开启", "已关闭", "已暂停", "已过期", "状态未知" };
        return Inventory().Select(p => p.Name + " · " + labels[p.State >= 0 && p.State < 4 ? p.State : 4]).ToArray();
    }

    internal static bool DefenderInactive()
    {
        var products = Inventory();
        return !products.Any(p => p.Defender && p.State == 0) &&
            products.Any(p => p.Defender ? p.State >= 1 && p.State <= 3 : p.State == 0);
    }

    internal static AntivirusEngines[] Detect()
    {
        var result = new List<AntivirusEngines>();
        if (Inventory().Any(p => p.State == 0 && p.Name.StartsWith("ESET ", StringComparison.OrdinalIgnoreCase)))
        {
            var roots = new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) };
            foreach (string root in roots.Where(r => !String.IsNullOrEmpty(r)).Distinct(StringComparer.OrdinalIgnoreCase))
            foreach (string edition in new[] { "ESET Security", "ESET Endpoint Security", "ESET Endpoint Antivirus" })
            {
                var path = Path.Combine(root, "ESET", edition, "ecls.exe");
                if (!File.Exists(path)) continue;
                try { result.Add(new AntivirusEngines(path, "/clean-mode=none {folder}", edition)); }
                catch (Exception) { continue; } // Never launch an unverified scanner automatically.
            }
        }
        return result.ToArray();
    }

    internal readonly string Name;
    readonly string executable, template;
    readonly byte[] fingerprint;

    static string Format(string arguments, string folder)
    {
        var tokens = (arguments ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Count(t => t == "{folder}") != 1 ||
            tokens.Any(t => t != "{folder}" && !Regex.IsMatch(t, @"\A[A-Za-z0-9/:._=-]+\z")))
            throw new InvalidOperationException(Text("参数必须包含一个独立的 {folder}，无需引号。其他参数仅限字母、数字及 / : . _ = -。",
                "Include exactly one separate {folder} without quotes. Other arguments allow letters, digits and / : . _ = - only."));
        return String.Join(" ", tokens.Select(t => t == "{folder}" ? "\"" + folder + "\"" : t));
    }

    static FileStream OpenScanner(string path)
    {
        if (String.IsNullOrEmpty(path) || !Regex.IsMatch(path, @"\A[A-Za-z]:\\") ||
            !String.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase) ||
            path.IndexOf(':', 2) >= 0 || new DriveInfo(path.Substring(0, 1)).DriveType != DriveType.Fixed ||
            (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException(Text("请选择本机磁盘上的扫描程序。", "Choose a scanner executable on a local fixed drive."));
        LocalStore.CheckPath(Path.GetDirectoryName(path));
        return File.OpenRead(path);
    }

    AntivirusEngines(string path, string arguments, string edition)
    {
        Format(arguments, "test");
        template = arguments;
        using (var file = OpenScanner(path))
        using (var sha = SHA256.Create())
        {
            executable = file.Name;
            if (edition != null) VerifyPublisher(executable);
            fingerprint = sha.ComputeHash(file);
            Name = edition ?? Path.GetFileName(executable);
        }
    }

    // Only called after explicit selection. No command or executable is read from settings.
    internal static AntivirusEngines Custom(string exe, string arguments)
    {
        return new AntivirusEngines(exe, arguments, null);
    }

    internal int Run(string directory)
    {
        bool started = false;
        try
        {
            string folder = Path.GetFullPath(directory).TrimEnd('\\', '/');
            if (folder.Length <= 2 || !Directory.Exists(folder)) throw new DirectoryNotFoundException();
            LocalStore.CheckPath(folder);
            using (var file = OpenScanner(executable))
            using (var sha = SHA256.Create())
            {
                if (!fingerprint.SequenceEqual(sha.ComputeHash(file)))
                    throw new InvalidOperationException(Text("扫描程序已更改，请重新选择。", "Scanner changed. Select it again."));
                using (var scan = new Process())
                {
                    scan.StartInfo = new ProcessStartInfo(executable, Format(template, folder)) {
                        UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(executable)
                    };
                    started = scan.Start();
                    if (!started) throw new InvalidOperationException();
                    if (!scan.WaitForExit(600000))
                    {
                        try { scan.Kill(); } catch (Exception) { }
                        throw new TimeoutException();
                    }
                    return scan.ExitCode;
                }
            }
        }
        catch (Exception error)
        {
            if (started) throw new IOException(Text("扫描超时或中断，已阻止操作。", "Scan timed out or was interrupted. Operation blocked."), error);
            throw new InvalidOperationException(Text("无法启动扫描程序。", "Could not start scanner.") + " " + error.Message, error);
        }
    }

    internal static void Check()
    {
        if (Format("/scan {folder}", @"C:\A B") != "/scan \"C:\\A B\"") throw new Exception("Scanner quoting");
        foreach (string bad in new[] { "", "{folder} {folder}", "/scan={folder}", "{folder} &", "\"{folder}\"" })
        {
            try { Format(bad, "test"); }
            catch (InvalidOperationException) { continue; }
            throw new Exception("Invalid scanner template accepted");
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
                    throw new InvalidDataException(Text("Windows 无法验证 ESET 签名。", "Windows could not verify the ESET signature."));
            }
            finally { Marshal.DestroyStructure(data.file, typeof(TrustFile)); }
        }
        finally { Marshal.FreeHGlobal(data.file); }
        using (var signed = X509Certificate.CreateFromSignedFile(path))
        using (var cert = new X509Certificate2(signed))
            if (cert.GetNameInfo(X509NameType.SimpleName, false) != "ESET, spol. s r.o.")
                throw new InvalidDataException(Text("签名者不是 ESET, spol. s r.o.。", "Unexpected signer. Expected ESET, spol. s r.o.."));
    }
}
