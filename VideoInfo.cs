using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

internal sealed partial class VideoInfo
{
    internal int Width { get; private set; }
    internal int Height { get; private set; }
    internal double Fps { get; private set; }
    internal long Bitrate { get; private set; }
    internal double DurationSeconds { get; private set; }
    internal string Codec { get; private set; }

    internal string Describe()
    {
        bool en = Strings.English;
        string unknown = en ? "Unknown" : "未知";
        return String.Join("  ·  ", Width + " × " + Height, Codec ?? (en ? "Unknown codec" : "编码未知"),
            Fps > 0 ? Fps.ToString("0.##") + " fps" : (en ? "FPS unknown" : "帧率未知"),
            (en ? "Overall bitrate " : "总码率 ") + (Bitrate > 0 ? "≈ " + (Bitrate / 1000000d).ToString("0.###") + " Mbps" : unknown),
            (en ? "Duration " : "时长 ") + (DurationSeconds > 0 ? DurationSeconds.ToString("0.##") + " s" : unknown));
    }

    static bool PlainFile(string path)
    {
        var root = Path.GetPathRoot(path);
        if (root.Length != 3 || root[1] != ':')
            return false;
        var drive = new DriveInfo(root).DriveType;
        if (drive != DriveType.Fixed && drive != DriveType.Removable)
            return false;
        var current = root;
        foreach (var part in path.Substring(root.Length).Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, part);
            if ((File.GetAttributes(current) & (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0)
                return false;
        }
        return File.Exists(path);
    }

    internal static VideoInfo Read(Wall w)
    {
        if (w == null || w.Project == null || w.Tags == null || w.Tags.FirstOrDefault() != "video")
            return null;
        try
        {
            string project = Path.GetFullPath(w.Project);
            if (!PlainFile(project) || new FileInfo(project).Length > 1024 * 1024)
                return null;
            var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(project));
            object value;
            if (data == null || !data.TryGetValue("file", out value))
                return null;
            string name = value as string;
            if (String.IsNullOrWhiteSpace(name) || name.Contains(":") || Path.IsPathRooted(name))
                return null;
            string root = Path.GetDirectoryName(project) + Path.DirectorySeparatorChar;
            string path = Path.GetFullPath(Path.Combine(root, name));
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
                !new[] { ".mp4", ".m4v", ".mov" }.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase) || !PlainFile(path))
                return null;
            using (var stream = File.OpenRead(path))
                return new Movie(stream).ReadTrack();
        }
        catch (Exception)
        {
            // Missing, unsupported or corrupt media must not prevent library browsing.
            return null;
        }
    }

    // ISO BMFF. Seek over payloads and cap the work even for sparse files.
    sealed class Movie
    {
        readonly BinaryReader reader;
        int remaining = 2048;

        internal Movie(Stream stream)
        {
            reader = new BinaryReader(stream);
        }

        sealed class Box
        {
            internal string Type;
            internal long Start, End;
        }

        uint Number(int bytes = 4)
        {
            uint value = 0;
            while (bytes-- > 0)
                value = (value << 8) | reader.ReadByte();
            return value;
        }

        ulong Wide()
        {
            return ((ulong)Number() << 32) | Number();
        }

        string Code()
        {
            return Encoding.ASCII.GetString(reader.ReadBytes(4));
        }

        void Seek(Box box, int offset, int count)
        {
            if (box == null || box.End - box.Start < offset + count)
                throw new InvalidDataException();
            reader.BaseStream.Position = box.Start + offset;
        }

        List<Box> Children(Box parent, int offset = 0)
        {
            Seek(parent, offset, 0);
            var boxes = new List<Box>();
            for (long pos = parent.Start + offset; pos < parent.End;)
            {
                long available = parent.End - pos;
                if (--remaining < 0 || available < 8)
                    throw new InvalidDataException();
                reader.BaseStream.Position = pos;
                ulong size = Number();
                string type = Code();
                if (size == 1)
                {
                    if (available < 16)
                        throw new InvalidDataException();
                    size = Wide();
                }
                else if (size == 0)
                    size = (ulong)available;
                if (size > (ulong)available || size < (ulong)(reader.BaseStream.Position - pos))
                    throw new InvalidDataException();
                pos += (long)size;
                boxes.Add(new Box { Type = type, Start = reader.BaseStream.Position, End = pos });
            }
            return boxes;
        }

        internal VideoInfo ReadTrack()
        {
            var root = new Box { End = reader.BaseStream.Length };
            var movie = Children(root).FirstOrDefault(b => b.Type == "moov");
            foreach (var track in Children(movie).Where(b => b.Type == "trak"))
            {
                var parts = Children(track);
                var media = Children(parts.FirstOrDefault(b => b.Type == "mdia"));
                Seek(media.FirstOrDefault(b => b.Type == "hdlr"), 8, 4);
                if (Code() != "vide")
                    continue;
                var info = Children(media.FirstOrDefault(b => b.Type == "minf"));
                var table = Children(info.FirstOrDefault(b => b.Type == "stbl"));
                var description = table.FirstOrDefault(b => b.Type == "stsd");
                Seek(description, 0, 8);
                if (Number() != 0 || Number() != 1)
                    return null;
                var entry = Children(description, 8).Single();
                var result = new VideoInfo();
                switch (entry.Type)
                {
                    case "avc1": case "avc3": result.Codec = "H.264"; break;
                    case "hev1": case "hvc1": result.Codec = "H.265"; break;
                    case "av01": result.Codec = "AV1"; break;
                    case "vp09": result.Codec = "VP9"; break;
                    case "mp4v": result.Codec = "MPEG-4 Visual"; break;
                }
                Seek(entry, 24, 54);
                result.Width = (int)Number(2);
                result.Height = (int)Number(2);
                if (result.Width == 0 || result.Height == 0)
                    return null;
                if (SwapsAxes(parts.FirstOrDefault(b => b.Type == "tkhd")))
                {
                    int width = result.Width;
                    result.Width = result.Height;
                    result.Height = width;
                }
                Timing(result, media.FirstOrDefault(b => b.Type == "mdhd"), table.FirstOrDefault(b => b.Type == "stts"));
                return result;
            }
            return null;
        }

        // A quarter-turn track matrix changes the displayed aspect ratio.
        bool SwapsAxes(Box header)
        {
            if (header == null)
                return false;
            Seek(header, 0, 1);
            int version = reader.ReadByte();
            if (version > 1)
                throw new InvalidDataException();
            Seek(header, version == 0 ? 40 : 52, 44);
            uint a = Number(), b = Number();
            Number();
            uint c = Number(), d = Number();
            return a == 0 && d == 0 && b != 0 && c != 0;
        }

        void Timing(VideoInfo result, Box header, Box timing)
        {
            Seek(header, 0, 1);
            int version = reader.ReadByte();
            if (version > 1)
                throw new InvalidDataException();
            Seek(header, version == 0 ? 12 : 20, version == 0 ? 8 : 12);
            uint scale = Number();
            ulong ticks = version == 0 ? Number() : Wide();
            if (scale == 0)
                return;
            if (ticks > 0 && ticks != (version == 0 ? uint.MaxValue : ulong.MaxValue))
            {
                result.DurationSeconds = ticks / (double)scale;
                double rate = reader.BaseStream.Length * 8d / result.DurationSeconds;
                if (rate < long.MaxValue)
                    result.Bitrate = (long)rate;
            }
            if (timing == null)
                return;
            Seek(timing, 0, 8);
            if (Number() != 0)
                throw new InvalidDataException();
            uint count = Number();
            if (timing.End - timing.Start - 8 != count * 8L)
                throw new InvalidDataException();
            if (count > 65536)
                return;
            double frames = 0, duration = 0;
            for (int i = 0; i < count; i++)
            {
                uint samples = Number(), delta = Number();
                if (samples == 0 || delta == 0)
                    return;
                frames += samples;
                duration += samples * (double)delta;
            }
            if (duration > 0)
                result.Fps = frames * scale / duration;
        }
    }
}
