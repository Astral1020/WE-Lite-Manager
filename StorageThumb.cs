using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

internal static class StorageThumb
{
    static readonly object gate = new object();
    internal static readonly int[] Choices = { 0, 64, 128, 256, 512 };
    internal static int Limit { get; private set; }
    static string root;
    static long current = -1;
    const int MB = 1048576;
    static string Setting { get { return Path.Combine(Workshop.Data, "thumb-limit.txt"); } }

    internal static void Start(bool test)
    {
        lock (gate)
        {
            root = null;
            Limit = 128;
            current = -1;
            if (test) return;
            try
            {
                LocalStore.CheckPath(Workshop.Data);
                int saved;
                if (File.Exists(Setting) && Int32.TryParse(File.ReadAllText(Setting), out saved) && Choices.Contains(saved))
                    Limit = saved;
                root = Path.Combine(Workshop.Data, "thumbnails");
            }
            catch (Exception) { }
        }
    }

    internal static void Configure(int limit)
    {
        lock (gate)
        {
            if (root == null || !Choices.Contains(limit)) throw new IOException();
            LocalStore.CheckPath(root);
            StorageFiles.WriteSetting(Setting, limit.ToString());
            Limit = limit;
            Trim(false);
        }
    }

    static string FileName(string url)
    {
        using (var sha = SHA256.Create())
            return Path.Combine(root, BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(url))).Replace("-", "") + ".thumb");
    }

    internal static byte[] Read(string url)
    {
        lock (gate)
        {
            if (root == null || Limit == 0) return null;
            try
            {
                LocalStore.CheckPath(root);
                var file = new FileInfo(FileName(url));
                if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0) return null;
                if (file.Length <= 32 || file.Length > 12 * MB + 32)
                {
                    file.Delete();
                    current = -1;
                    return null;
                }
                using (var stream = new BinaryReader(file.OpenRead()))
                using (var sha = SHA256.Create())
                {
                    var digest = stream.ReadBytes(32);
                    var data = stream.ReadBytes((int)file.Length - 32);
                    if (sha.ComputeHash(data).SequenceEqual(digest)) return data;
                }
                file.Delete();
                current = -1;
            }
            catch (Exception) { }
            return null;
        }
    }

    internal static void Save(string url, byte[] bytes)
    {
        lock (gate)
        {
            if (root == null || Limit == 0 || bytes == null || bytes.Length == 0 || bytes.Length > 12 * MB) return;
            try
            {
                LocalStore.CheckPath(root);
                Directory.CreateDirectory(root);
                var path = FileName(url);
                if (File.Exists(path)) return;
                using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var sha = SHA256.Create())
                {
                    output.Write(sha.ComputeHash(bytes), 0, 32);
                    output.Write(bytes, 0, bytes.Length);
                }
                if (current >= 0) current += bytes.Length + 32;
                if (current < 0 || current > (long)Limit * MB) Trim(false);
            }
            catch (Exception) { current = -1; }
        }
    }

    // Only the manager's hash-named files, never user images or Workshop metadata.
    internal static long Trim(bool clear)
    {
        lock (gate)
        {
            if (root == null || !Directory.Exists(root)) return 0;
            LocalStore.CheckPath(root);
            var files = new DirectoryInfo(root).GetFiles("*.thumb")
                .Where(f => Regex.IsMatch(f.Name, @"\A[0-9A-F]{64}\.thumb\z") &&
                    (f.Attributes & FileAttributes.ReparsePoint) == 0)
                .OrderBy(f => f.LastWriteTimeUtc).ToArray();
            current = files.Sum(f => f.Length);
            long cap = clear ? 0 : (long)Limit * MB;
            // Leave headroom to avoid rescanning on every newly fetched preview.
            if (current > cap) cap = cap * 9 / 10;
            foreach (var file in files)
            {
                if (!clear && current <= cap && file.Length > 32 && file.Length <= 12 * MB + 32) continue;
                long size = file.Length;
                file.Delete();
                current -= size;
            }
            return current;
        }
    }
}
