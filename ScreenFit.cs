using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

public sealed class DisplaySize
{
    public readonly int Width, Height;
    public DisplaySize(int w, int h)
    {
        Width = w;
        Height = h;
    }

    public string Ratio
    {
        get
        {
            int a = Width, b = Height;
            while (b != 0)
            {
                int r = a % b;
                a = b;
                b = r;
            }

            if (a == 0)
                return "未知";
            if (Width / a == 8 && Height / a == 5)
                return "16:10";
            if (Width / a == 5 && Height / a == 8)
                return "10:16";
            return (Width / a) + ":" + (Height / a);
        }
    }

    public override string ToString()
    {
        return Width + "×" + Height + "  ·  " + Ratio;
    }

    // EnumDisplaySettings 返回物理像素，不受 DPI 缩放影响。
    [StructLayout(LayoutKind.Explicit, Size = 220)]
    struct Mode
    {
        [FieldOffset(68)]
        public ushort Size;
        [FieldOffset(172)]
        public int Width;
        [FieldOffset(176)]
        public int Height;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string device, int number, ref Mode mode);
    public static DisplaySize Read(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        var screen = handle == IntPtr.Zero ? System.Windows.Forms.Screen.PrimaryScreen : System.Windows.Forms.Screen.FromHandle(handle);
        var mode = new Mode
        {
            Size = 220
        };
        if (screen != null && EnumDisplaySettings(screen.DeviceName, -1, ref mode) && mode.Width > 0 && mode.Height > 0)
            return new DisplaySize(mode.Width, mode.Height);
        return new DisplaySize(0, 0);
    }
}

public sealed class ScreenFit
{
    public string Label = "未知", Color = "#CAD4E4", Reason = "没有可靠的作品尺寸";
    public int W, H;
    public bool Dynamic, Perfect, Recommended;
    static readonly Regex SizePattern = new Regex(@"(?<!\d)([1-9]\d{2,4})\s*[xX×＊*]\s*([1-9]\d{2,4})(?!\d)", RegexOptions.Compiled);
    public static ScreenFit Rate(Wall w, DisplaySize screen)
    {
        var f = new ScreenFit();
        var tags = w.Tags ?? new string[0];
        f.Dynamic = tags.Any(t => String.Equals(t, "Dynamic resolution", StringComparison.OrdinalIgnoreCase));
        if (f.Dynamic)
        {
            f.Label = "动态适配";
            f.Color = "#BDADFF";
            f.Reason = "支持动态分辨率，实际布局取决于作品";
            return f;
        }

        string source = w.SizeSource ?? "作品标签";
        var match = SizePattern.Match(String.Join(" ", tags));
        if (!match.Success)
        {
            source = "标题标注";
            var sizes = SizePattern.Matches(w.Title ?? "");
            if (sizes.Count != 1)
                return f;
            match = sizes[0];
        }

        f.W = int.Parse(match.Groups[1].Value);
        f.H = int.Parse(match.Groups[2].Value);
        if (screen.Width == 0 || screen.Height == 0)
        {
            f.Reason = "当前屏幕尺寸不可用";
            return f;
        }

        double sx = (double)screen.Width / f.W, sy = (double)screen.Height / f.H;
        double scale = Math.Max(sx, sy), crop = 1 - Math.Min(sx, sy) / scale;
        f.Perfect = crop <= 0.001 && scale <= 1;
        f.Recommended = !f.Perfect && crop <= 0.120001 && scale <= 1.150001;
        if (f.Perfect)
        {
            f.Label = "完美适配";
            f.Color = "#72EAD0";
        }
        else if (f.Recommended)
        {
            f.Label = "推荐";
            f.Color = "#8AC8FF";
        }
        else if (crop <= 0.25 && scale <= 1.5)
        {
            f.Label = "可用";
            f.Color = "#FFD08A";
        }
        else
        {
            f.Label = "不推荐";
            f.Color = "#FFABAA";
        }

        string edges = sx < sy ? "左右" : "上下";
        f.Reason = source + " " + new DisplaySize(f.W, f.H) + "\n铺满时" + (crop <= 0.001 ? "无明显裁切" : edges + "各裁约 " + (crop * 50).ToString("0.#") + "%") + (scale <= 1 ? "，无需放大" : "，放大约 " + ((scale - 1) * 100).ToString("0.#") + "%");
        return f;
    }

    public bool Accept(string option)
    {
        double ratio = H == 0 ? 0 : (double)W / H;
        int shortSide = Math.Min(W, H), longSide = Math.Max(W, H);
        switch (option)
        {
            case "适合我的屏幕":
                return Perfect || Recommended || Dynamic;
            case "仅完美适配":
                return Perfect;
            case "16:10":
                return Math.Abs(ratio - 1.6) < 0.005;
            case "16:9":
                return Math.Abs(ratio - 16d / 9) < 0.005;
            case "21:9 超宽屏":
                return ratio >= 2.3 && ratio <= 2.42;
            case "32:9 超宽屏":
                return Math.Abs(ratio - 32d / 9) < 0.01;
            case "9:16 竖屏":
                return Math.Abs(ratio - 9d / 16) < 0.005;
            case "动态分辨率":
                return Dynamic;
            case "4K 及以上":
                return shortSide >= 2160 && longSide >= 3840;
            case "2K 及以上":
                return shortSide >= 1440 && longSide >= 2560;
            case "1080p 及以上":
                return shortSide >= 1080 && longSide >= 1920;
            default:
                return true;
        }
    }
}
