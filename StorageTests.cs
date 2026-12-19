using System;
using System.IO;
using System.Linq;

public partial class App
{
    void CheckStorage()
    {
        string root = Workshop.Root, data = Workshop.Data;
        string temp = Path.GetFullPath(Path.Combine("bin", "st-" + Guid.NewGuid().ToString("N").Substring(0, 10)));
        if (Directory.Exists(temp)) throw new IOException();
        try
        {
            Workshop.Root = Path.Combine(temp, "we");
            Workshop.Data = Path.Combine(temp, "data");
            Directory.CreateDirectory(Workshop.Data);
            string parent = Directory.CreateDirectory(Path.Combine(temp, "archive")).FullName;
            const string id = "1111";
            Demo(Workshop.Backup, id, 1024);
            MustRefuse(() => StorageFiles.Archive(Workshop.Backup));
            MustRefuse(() => StorageFiles.Copy(parent, "../", false));
            StorageFiles.Copy(parent, id, false);
            MustRefuse(() => StorageFiles.Copy(parent, id, true));
            MustRefuse(() => StorageFiles.Copy(parent, id, false));
            string one = Path.Combine(Workshop.Backup, id), other = Path.Combine(Workshop.Backup, "2222");
            Directory.Move(one, other);
            StorageFiles.Copy(parent, id, true);
            var rows = new[] { one, other }.Select(p => new Wall { Local = new LocalEntry { Dir = p }, Bytes = 1024 }).ToArray();
            int errors;
            if (StorageFiles.Duplicates(rows, out errors).Count != 1 || errors != 0) throw new Exception("Restored files differ");
            using (var stream = File.OpenWrite(Path.Combine(other, "scene.pkg"))) stream.WriteByte(1);
            if (StorageFiles.Duplicates(rows, out errors).Count != 0 || errors != 0) throw new Exception("Duplicate by size alone");

            StorageThumb.Start(false);
            StorageThumb.Configure(64);
            StorageThumb.Save("sample", new byte[] { 1, 2, 3 });
            if (!StorageThumb.Read("sample").SequenceEqual(new byte[] { 1, 2, 3 })) throw new Exception("Thumbnail miss");
            var folder = Path.Combine(Workshop.Data, "thumbnails");
            using (var f = File.OpenWrite(Directory.GetFiles(folder).Single())) f.SetLength(33);
            if (StorageThumb.Read("sample") != null) throw new Exception("Corrupted cached thumbnail");
            StorageThumb.Save("sample", new byte[] { 1, 2, 3 });
            var unrelated = Path.Combine(folder, "keep.thumb");
            File.WriteAllBytes(unrelated, new byte[1]);
            for (int n = 0; n < 7; n++)
            {
                string name = Path.Combine(folder, n.ToString("D64") + ".thumb");
                using (var f = File.Create(name)) f.SetLength(10 * 1048576);
                File.SetLastWriteTimeUtc(name, DateTime.UtcNow.AddDays(n - 8));
            }
            StorageThumb.Start(false);
            if (StorageThumb.Trim(false) > 64 * 1048576 || StorageThumb.Read("sample") == null)
                throw new Exception("Thumbnail cap");
            StorageThumb.Configure(0);
            if (StorageThumb.Read("sample") != null || Directory.GetFiles(folder).Single() != unrelated)
                throw new Exception("Cache scope");
        }
        finally
        {
            StorageThumb.Start(true);
            Workshop.Root = root;
            Workshop.Data = data;
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }
}
