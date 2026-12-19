using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public partial class App
{
    // Offline release artwork. The gallery and the crop dialog use the production controls.
    void Showcase(bool english)
    {
        var dir = Directory.CreateDirectory(english ? "bin/demo-en" : "bin/demo-zh").FullName;
        var real = Workshop.Root;
        try
        {
            Workshop.Root = Path.Combine(dir, Guid.NewGuid().ToString("N"));
            mode = "Online";
            targetKey = "2880x1800";
            ReadDisplay();
            screen = new DisplaySize(2880, 1800);
            T("ScreenInfo").Text = Caption("目标屏幕  ", "Target  ") + screen;
            var titles = english ?
                new[] { "Ember Lake", "Northern Lights", "Orbit No. 7", "Indigo District", "Dune Bloom", "Cold Summit", "Glass Tide", "Crimson Hour", "Pine Hollow", "Meridian", "Star Garden", "Afterglow" } :
                new[] { "落日镜湖", "极光之夜", "第七轨道", "靛蓝街区", "沙丘花开", "雪岭晨光", "琉璃潮汐", "赤色黄昏", "松林幽谷", "子午线", "星河花园", "余晖" };
            int[] sizes = { 24, 108, 38, 145, 42, 32, 76, 19, 28, 36, 92, 45 };
            candidates = new List<Wall>();
            for (int i = 0; i < titles.Length; i++)
            {
                bool wide = i % 3 != 1;
                string dimensions = wide ? "3840 x 2160" : "2880 x 1800";
                string type = sizes[i] > 60 ? "Video" : "Scene";
                var w = new Wall {
                    Id = (81000000 + i).ToString(), Title = titles[i], Bytes = sizes[i] * 1048576L, Stars = i % 3 == 1 ? 4 : 5,
                    Tags = new[] { type, i % 4 == 2 ? "Abstract" : "Landscape", dimensions, "Everyone" },
                    Info = sizes[i] + " MB  ·  " + dimensions + "  ★ " + (i % 3 == 1 ? 4 : 5)
                };
                loadedThumbs[w] = Poster.Paint(i, wide);
                candidates.Add(w);
            }
            var main = (DockPanel)win.Content;
            main.Background = win.Background;
            ShowResults(1);
            B("Online").Background = ColorOf("#286E86");
            var first = ShowcaseShot(main, null);
            Get<ComboBox>("ResourceFilter").SelectedIndex = 1;
            if (pics.Count != 8) throw new InvalidOperationException("Showcase filter");
            var filtered = ShowcaseShot(main, null);
            var dialog = PreviewDialog(selected, (BitmapSource)loadedThumbs[selected], screen);
            var crop = ShowcaseShot(main, dialog);
            var frames = new[] { first, filtered, crop };
            var names = new[] { "main.png", "filtered.png", "crop.png" };
            for (int i = 0; i < frames.Length; ++i)
            {
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(frames[i]));
                using (var file = File.Create(Path.Combine(dir, names[i]))) png.Save(file);
            }
            SaveTour(Path.Combine(dir, "demo.gif"), frames);
        }
        finally { Workshop.Root = real; }
    }

    BitmapSource ShowcaseShot(DockPanel panel, Window dialog)
    {
        var size = new Size(1260, 780);
        for (int i = 0; i < 3; ++i)
        {
            panel.Measure(size);
            panel.Arrange(new Rect(size));
            panel.UpdateLayout();
            FitCards();
        }
        var bitmap = new RenderTargetBitmap(1260, 780, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(panel);
        if (dialog != null)
        {
            var child = (DockPanel)dialog.Content;
            child.Background = dialog.Background;
            var inner = new Size(656, 722);
            child.Measure(inner);
            child.Arrange(new Rect(inner));
            child.UpdateLayout();
            var modal = new RenderTargetBitmap(656, 722, 96, 96, PixelFormats.Pbgra32);
            modal.Render(child);
            var layer = new DrawingVisual();
            using (var dc = layer.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(157, 5, 9, 21)), null, new Rect(size));
                dc.DrawRoundedRectangle(dialog.Background, null, new Rect(302, 29, 656, 722), 12, 12);
                dc.DrawImage(modal, new Rect(302, 29, 656, 722));
            }
            bitmap.Render(layer);
        }
        bitmap.Freeze();
        return bitmap;
    }

    // WPF writes a global palette for each single frame. Give each slide its own
    // local palette to preserve color and specify the loop and hold time explicitly.
    static void SaveTour(string path, BitmapSource[] frames)
    {
        using (var output = new BinaryWriter(File.Create(path)))
        {
            output.Write("GIF89a".ToCharArray());
            output.Write((ushort)frames[0].PixelWidth);
            output.Write((ushort)frames[0].PixelHeight);
            output.Write(new byte[] { 0x70,0,0,0x21,0xff,11 });
            output.Write("NETSCAPE2.0".ToCharArray());
            output.Write(new byte[] { 3,1,0,0,0 });
            foreach (var frame in frames)
            {
                var gif = new GifBitmapEncoder();
                gif.Frames.Add(BitmapFrame.Create(frame));
                using (var file = new MemoryStream())
                {
                    gif.Save(file);
                    var data = file.ToArray();
                    int table = 13, packed = data[10], pos = table + ((packed & 128) == 0 ? 0 : 6 << (packed & 7));
                    while (data[pos] == 0x21)
                    {
                        pos += 2;
                        while (data[pos] != 0) pos += 1 + data[pos];
                        pos++;
                    }
                    if (data[pos] != 0x2c || data[data.Length - 1] != 0x3b) throw new InvalidDataException("GIF slide");
                    output.Write(new byte[] { 0x21,0xf9,4,4,0x2c,1,0,0 });
                    output.Write(data, pos, 9);
                    int flags = data[pos + 9];
                    pos += 10;
                    if ((flags & 128) != 0) output.Write((byte)flags);
                    else
                    {
                        if ((packed & 128) == 0) throw new InvalidDataException("GIF palette");
                        output.Write((byte)(128 | flags | (packed & 7)));
                        output.Write(data, table, 6 << (packed & 7));
                    }
                    output.Write(data, pos, data.Length - pos - 1);
                }
            }
            output.Write((byte)0x3b);
        }
    }

    static class Poster
    {
        static Color C(string hex) { return (Color)ColorConverter.ConvertFromString("#" + hex); }
        static Brush Solid(string hex) { return new SolidColorBrush(C(hex)); }
        static Brush Fade(string upper, string lower) { return new LinearGradientBrush(C(upper), C(lower), 90); }
        static void Shape(DrawingContext dc, Brush fill, params Point[] points)
        {
            var geo = new StreamGeometry();
            using (var path = geo.Open())
            {
                path.BeginFigure(points[0], true, true);
                path.PolyLineTo(points.Skip(1).ToArray(), true, false);
            }
            dc.DrawGeometry(fill, null, geo);
        }

        static readonly string[] Palettes = {
            "58346C FFAD79 FFF1AF DB6058 852E52 321B42 102038",
            "040F3C 36E7BE FCFFDA 2283A9 144A75 072854 020D32",
            "260C61 EC6DAB FFF3D1 ED8CBD 791BA5 3E1772 120F3F",
            "0D1564 D961A2 FFD36D AA54AC 542377 222167 0B123D",
            "FE7B5B FDEAA5 FFEFD5 FF996F D65854 B33254 601D43",
            "17619B E3FAFF FDFED8 F1FCFF 78B3DC 245C93 122E62",
            "072562 77E6EA CFFFFD 2E99F2 136FCC 2035BD 091661",
            "8F012A FF6223 FFD679 DC291C 83191B 4D142B 100D20",
            "144253 BEE9AF FFFDD9 71BB94 39897C 174B50 0B2334",
            "35235B FF9D93 FFFFFF F08E92 75567D 443870 1D174A",
            "030A29 7B5DDA E6FFD3 C67AFF 7043D9 3039A9 080C50",
            "690D50 FFD57C FCE8CD F4735B AA3356 50134E 180A3B"
        };

        internal static BitmapSource Paint(int index, bool wide)
        {
            var visual = new DrawingVisual();
            var p = Palettes[index].Split(' ');
            var r = new Random(911 + index * 137);
            int height = wide ? 360 : 400;
            using (var d = visual.RenderOpen())
            {
                d.DrawRectangle(Fade(p[0], p[1]), null, new Rect(0, 0, 640, 245));
                d.DrawRectangle(Fade(p[1], p[6]), null, new Rect(0, 244, 640, height - 244));
                for (int i = 0; i < 150; ++i)
                    d.DrawEllipse(Solid("ABFFFCDC"), null, new Point(r.Next(640), r.Next(200)), r.Next(1,3) * .7, .85);
                if (index == 1 || index == 8)
                {
                    for (int k = 0; k < 255; ++k)
                    {
                        double y = 32 + 53 * Math.Sin(k * .025) + k * .39 + 22 * Math.Cos(k * .048);
                        d.DrawRectangle(Fade("0013BBA3", "9DF1FFC7"), null, new Rect(k * 2.6, y - 84 - r.Next(30), 3, 129));
                    }
                }
                double xSun = index == 0 ? 375 : 210 + r.Next(308);
                double ySun = index == 1 ? 74 : 103 + r.Next(47);
                var center = new Point(xSun, ySun);
                double radius = index == 1 ? 24 : index == 2 || index == 10 ? 96 : 47 + r.Next(31);
                d.DrawEllipse(new RadialGradientBrush(C("DD" + p[2]), C("00" + p[2])), null, center, radius * 2.4, radius * 2.4);
                d.DrawEllipse(Fade(p[2], p[1]), null, center, radius, radius);
                if (index == 2 || index == 10)
                {
                    d.PushTransform(new RotateTransform(-18, xSun, ySun));
                    for (int n = 0; n < 9; n++)
                        d.DrawEllipse(null, new Pen(Solid("C6" + p[2]), n == 0 ? 6 : 1), center, 142 + n * 10, 17 + n * 2);
                    d.Pop();
                }
                if (index == 6 || index == 10)
                {
                    for (int k = 0; k < 112; ++k)
                    {
                        var line = new StreamGeometry();
                        using (var curve = line.Open())
                        {
                            curve.BeginFigure(new Point(-2, 80 + k * 3), false, false);
                            curve.BezierTo(new Point(203, 442 - k * 2), new Point(480, -114 + k * 6),
                                new Point(644, 104 + k * 2), true, false);
                        }
                        d.DrawGeometry(null, new Pen(Solid("D0" + p[2 + k / 23]), 3), line);
                    }
                }
                else if (index == 3 || index == 9)
                {
                    for (int level = 0; level < 3; level++)
                    {
                        for (int x = -5; x < 640; x += 23)
                        {
                            int y = 87 + r.Next(130) + level * 28;
                            d.DrawRectangle(Solid(p[3 + level]), null, new Rect(x, y, 26, 310-y));
                            if (r.Next(3) == 0) d.DrawRectangle(Solid(p[4]), null, new Rect(x+8, y-27, 2, 27));
                            for (int yy = y+5; yy < 300; yy += 8)
                                if (r.Next(3) == 1) d.DrawRectangle(Solid(p[2]), null, new Rect(x+3, yy, r.Next(4,18), 2));
                        }
                    }
                }
                else
                {
                    for (int level = 0; level < 4; level++)
                    {
                        var ridge = new List<Point> { new Point(0, height) };
                        double phase = r.NextDouble() * 6;
                        for (int x = 0; x <= 640; x += 4)
                        {
                            double y = 154 + level * 34 + 26 * Math.Cos(x / 71.0 + phase) + 22 * Math.Sin(x / 93.0 + index + level);
                            if (index == 5) y -= 90 * Math.Max(0, 1 - Math.Abs(x - 274) / 152.0);
                            if (index != 4 && index != 6) y += r.Next(13) + 7 * Math.Sin(x * .073);
                            ridge.Add(new Point(x, y));
                        }
                        ridge.Add(new Point(640, height));
                        Shape(d, Fade(p[3+level], p[4+Math.Min(2,level)]), ridge.ToArray());
                    }
                }
                int water = index == 3 || index == 9 ? 282 : index == 4 || index == 6 || index == 10 ? height : 242;
                d.DrawRectangle(Fade(p[4], p[6]), null, new Rect(0, water, 640, height-water));
                for (int n = 0; water < height && n < 620; ++n)
                {
                    int x = r.Next(640), y = r.Next(water, height);
                    bool glint = Math.Abs(x - xSun) < r.Next(8, 67);
                    d.DrawRectangle(Solid((glint ? "A7" + p[2] : "3D" + p[1])), null, new Rect(x, y, r.Next(3, 39), r.Next(1, 4)));
                }
                for (int side = 0; water < height && side < 2; side++)
                {
                    d.PushTransform(new ScaleTransform(side == 0 ? 1 : -1, 1, 320, 0));
                    int length = r.Next(106, 311);
                    var dark = Solid(p[6]);
                    Shape(d, dark, new Point(0, 237), new Point(length, height - 17), new Point(370,height), new Point(0,height));
                    if (index % 3 != 0 || index == 0)
                    {
                        for (int n = 0; n < 32; n++)
                        {
                            double x = r.Next(length);
                            double y = 238 + x / length * (height - 254);
                            double h = (1 - x / length) * r.Next(23, 156);
                            for (int j = 0; j < 4; j++)
                            {
                                double top = y - h + j * h * .18, w = h * (.06 + j * .025);
                                Shape(d, dark, new Point(x-w, top+h*.46), new Point(x, top), new Point(x+w, top+h*.46));
                            }
                        }
                    }
                    d.Pop();
                }
            }
            var frame = new RenderTargetBitmap(640, height, 96, 96, PixelFormats.Pbgra32);
            frame.Render(visual);
            frame.Freeze();
            return frame;
        }
    }
}
