using System;
using System.IO;
using System.Linq;
using System.Text;

internal sealed partial class VideoInfo
{
    static byte[] BigEndian(int n)
    {
        return new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n };
    }

    static byte[] Atom(string type, params byte[][] parts)
    {
        var payload = parts.SelectMany(p => p).ToArray();
        return BigEndian(8 + payload.Length).Concat(Encoding.ASCII.GetBytes(type)).Concat(payload).ToArray();
    }

    static byte[] Sample(string codec, int entries, bool rotate = false)
    {
        var header = Atom("mdhd", new byte[12], BigEndian(600), BigEndian(1200), new byte[4]);
        var handler = Atom("hdlr", new byte[8], Encoding.ASCII.GetBytes("vide"), new byte[12]);
        var entry = Atom(codec, new byte[24], BigEndian((2560 << 16) | 1600), new byte[50]);
        var description = Atom("stsd", BigEndian(0), BigEndian(1), entry);
        var timing = Atom("stts", BigEndian(0), BigEndian(entries), BigEndian(30), BigEndian(20), BigEndian(60), BigEndian(10));
        var media = Atom("mdia", header, handler, Atom("minf", Atom("stbl", description, timing)));
        var matrix = rotate ? Atom("tkhd", new byte[44], BigEndian(65536), BigEndian(0), BigEndian(-65536), new byte[28]) : new byte[0];
        return Atom("mdat", new byte[1024]).Concat(Atom("moov", Atom("trak", matrix, media))).ToArray();
    }

    internal static void Check()
    {
        var sample = Sample("avc1", 2);
        using (var stream = new MemoryStream(sample))
        {
            var info = new Movie(stream).ReadTrack();
            if (info.Width != 2560 || info.Height != 1600 || info.Codec != "H.264" || info.Fps != 45 ||
                info.DurationSeconds != 2 || info.Bitrate != sample.Length * 4 || !info.Describe().Contains("45 fps"))
                throw new Exception("Video metadata mismatch");
            var wall = new Wall { Video = info };
            if (ResourceFilter.VideoMatches(wall, 1) || !ResourceFilter.VideoMatches(wall, 2) || !ResourceFilter.VideoMatches(wall, 3))
                throw new Exception("Local video filtering");
        }
        using (var stream = new MemoryStream(Sample("hvc1", 2, true)))
        {
            var info = new Movie(stream).ReadTrack();
            if (info.Width != 1600 || info.Height != 2560 || info.Codec != "H.265")
                throw new Exception("Rotated video metadata mismatch");
        }
        using (var stream = new MemoryStream(Sample("test", 2)))
            if (new Movie(stream).ReadTrack().Codec != null)
                throw new Exception("Unknown video codec");
        foreach (var bad in new[] { sample.Take(sample.Length - 1).ToArray(), Sample("av01", int.MaxValue),
            Atom("moov", BigEndian(-1), BigEndian(0)), Atom("moov", BigEndian(1), BigEndian(0)) })
        {
            try
            {
                using (var stream = new MemoryStream(bad))
                    if (new Movie(stream).ReadTrack() != null)
                        throw new Exception("Invalid video accepted");
            }
            catch (InvalidDataException) { }
        }
    }
}
