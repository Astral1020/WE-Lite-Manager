using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public partial class App
{
    void CheckDisplayPreview()
    {
        var laptop = CustomSize("2880x1800");
        if (laptop == null || laptop.Ratio != "16:10" || CustomSize("99x500") != null
            || CustomSize("1920x0") != null || CustomSize("1920x1080x1") != null
            || CustomSize("auto") != null || CustomSize("100000x500") != null)
            throw new Exception("Custom display dimensions");
        var wide = CropBounds(1920, 1080, laptop);
        var tall = CropBounds(1080, 1920, new DisplaySize(1000, 1000));
        var exact = CropBounds(1440, 900, laptop);
        if (wide.Left != 96 || wide.Right != 1824 || wide.Height != 1080
            || tall.Top != 420 || tall.Bottom != 1500 || tall.Width != 1080
            || exact.Left != 0 || exact.Top != 0 || exact.Width != 1440 || exact.Height != 900)
            throw new Exception("Centered fill geometry");
        var previous = targetKey;
        try
        {
            targetKey = "2880x1800";
            if (TargetSize().Width != 2880 || TargetSize().Height != 1800)
                throw new Exception("Custom display selection");
            CaptureWindow(TargetDialog(true), "target-display");
            targetKey = @"\\.\DISPLAY999999";
            var fallback = TargetSize();
            var current = DisplaySize.Read(win);
            if (current.Width != fallback.Width || current.Height != fallback.Height || targetKey == "auto")
                throw new Exception("Detached display fallback");
        }
        finally
        {
            targetKey = previous;
            TargetSize();
        }
        var pixels = new byte[144];
        for (int i = 0; i < pixels.Length; ++i) pixels[i] = (byte)(90 + (i % 16) * 10);
        var image = BitmapSource.Create(16, 9, 96, 96, PixelFormats.Gray8, null, pixels, 16);
        var wall = new Wall { Tags = new[] { "1920x1080" } };
        var fit = ScreenFit.Rate(wall, laptop);
        if (!MatchesSource(image, fit) || MatchesSource(null, fit)
            || MatchesSource(image, new ScreenFit { W = 1600, H = 1000 }))
            throw new Exception("Thumbnail aspect check");
        CaptureWindow(PreviewDialog(wall, image, laptop), "crop-preview");
        PreviewDialog(new Wall { Tags = new[] { "Dynamic resolution" } }, null, laptop);
        PreviewDialog(wall, null, laptop);
    }
}
