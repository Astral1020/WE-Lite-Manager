using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Monitor = System.Windows.Forms.Screen;

public partial class App
{
    string targetKey = "auto";
    static string TargetFile { get { return Path.Combine(Workshop.Data, "display-target.txt"); } }

    void InitDisplayPreview(bool test)
    {
        if (!test && File.Exists(TargetFile))
        {
            try
            {
                var key = File.ReadAllText(TargetFile).Trim();
                if (key.StartsWith(@"\\.\DISPLAY", StringComparison.Ordinal) || CustomSize(key) != null)
                    targetKey = key;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        B("TargetDisplay").Click += delegate { TargetDialog(test).ShowDialog(); };
        B("CropPreview").Click += delegate
        {
            if (selected == null) return;
            PreviewDialog(selected, Get<Image>("Preview").Source as BitmapSource, TargetSize()).ShowDialog();
        };
    }

    static DisplaySize CustomSize(string key)
    {
        int w, h;
        var values = key.Split('x');
        if (values.Length != 2 || !Int32.TryParse(values[0], out w) || !Int32.TryParse(values[1], out h)
            || w < 100 || h < 100 || w > 99999 || h > 99999) return null;
        return new DisplaySize(w, h);
    }

    DisplaySize TargetSize()
    {
        var size = CustomSize(targetKey);
        var hint = Caption("跟随窗口", "Follow window");
        if (size != null)
            hint = Caption("自定义", "Custom");
        else if (targetKey != "auto")
        {
            var monitor = Monitor.AllScreens.FirstOrDefault(m => m.DeviceName == targetKey);
            if (monitor != null) size = DisplaySize.ReadMonitor(monitor);
            if (size == null || size.Width == 0)
            {
                size = null;
                hint = Caption("目标屏幕不可用，暂时跟随窗口", "Target unavailable. Following window temporarily.");
            }
            else hint = monitor.DeviceName;
        }
        size = size ?? DisplaySize.Read(win);
        B("TargetDisplay").ToolTip = hint + "  ·  " + size;
        return size;
    }

    Window TargetDialog(bool test)
    {
        StackPanel body;
        TextBlock foot;
        var dialog = ToolWindow(Caption("目标屏幕", "Target display"), out body, out foot);
        dialog.Height = Math.Min(440, dialog.Height);
        var section = Section(body, Caption("用于适配评分、筛选和裁切预览", "Used for fit ratings, filters and crop previews"));
        var options = new ComboBox();
        options.Items.Add(Caption("跟随窗口", "Follow window") + "  ·  " + DisplaySize.Read(win));
        var monitors = Monitor.AllScreens;
        int index = 0;
        foreach (var monitor in monitors)
        {
            options.Items.Add(monitor.DeviceName + "  ·  " + DisplaySize.ReadMonitor(monitor)
                + (monitor.Primary ? Caption("  主屏幕", "  Primary") : ""));
            if (targetKey == monitor.DeviceName) index = options.Items.Count - 1;
        }
        int custom = options.Items.Add(Caption("自定义分辨率", "Custom resolution"));
        var initial = CustomSize(targetKey) ?? TargetSize();
        if (CustomSize(targetKey) != null) index = custom;
        section.Children.Add(options);
        section.Children.Add(Note(Caption("宽 × 高（像素）", "Width × height (pixels)")));
        var row = Buttons(section);
        var width = new TextBox { Width = 100, Text = initial.Width.ToString(), MaxLength = 5 };
        var height = new TextBox { Width = 100, Text = initial.Height.ToString(), MaxLength = 5 };
        row.Children.Add(width);
        row.Children.Add(Note("   ×   "));
        row.Children.Add(height);
        ToolButton(row, Caption("交换宽高", "Swap"), delegate
        {
            string oldWidth = width.Text;
            width.Text = height.Text;
            height.Text = oldWidth;
        });
        options.SelectionChanged += delegate { row.IsEnabled = options.SelectedIndex == custom; };
        options.SelectedIndex = index;
        section.Children.Add(Note(Caption("只影响管理器，不会修改系统显示设置。断开所选屏幕后会暂时跟随窗口。",
            "Only affects the manager. If the selected display disconnects, the target temporarily follows the window.")));
        foot.Text = B("TargetDisplay").ToolTip as string;
        ToolButton(Buttons(body), Caption("保存并应用", "Save and apply"), delegate
        {
            int choice = options.SelectedIndex;
            if (choice < 0) return;
            var key = choice == 0 ? "auto" : choice == custom ? width.Text.Trim() + "x" + height.Text.Trim()
                : monitors[choice - 1].DeviceName;
            if (choice == custom)
            {
                var size = CustomSize(key);
                if (size == null)
                {
                    foot.Text = Caption("宽高请输入 100 到 99999 的整数。", "Enter integers from 100 to 99999 for both dimensions.");
                    return;
                }
                key = size.Width + "x" + size.Height;
            }
            if (!test)
            {
                Directory.CreateDirectory(Workshop.Data);
                File.WriteAllText(TargetFile, key);
            }
            targetKey = key;
            dialog.Close();
            ReadDisplay();
        });
        return dialog;
    }

    // Source coordinates retained after a centered uniform fill.
    static Rect CropBounds(int width, int height, DisplaySize target)
    {
        double scale = Math.Max((double)target.Width / width, (double)target.Height / height);
        double w = Math.Min(width, target.Width / scale), h = Math.Min(height, target.Height / scale);
        return new Rect((width - w) / 2, (height - h) / 2, w, h);
    }

    static bool MatchesSource(BitmapSource image, ScreenFit fit)
    {
        return image != null && image.PixelHeight > 0 && fit.W > 0 && fit.H > 0
            && Math.Abs((double)image.PixelWidth * fit.H / (image.PixelHeight * (double)fit.W) - 1) <= 0.01;
    }

    static Viewbox CropDiagram(BitmapSource image, ScreenFit fit, Rect crop, bool filled)
    {
        var frame = filled ? crop : new Rect(0, 0, fit.W, fit.H);
        var canvas = new Canvas { Width = frame.Width, Height = frame.Height, ClipToBounds = true,
            Background = ColorOf("#36475C") };
        if (image != null)
        {
            var picture = new Image { Width = fit.W, Height = fit.H, Source = image, Stretch = Stretch.Fill };
            Canvas.SetLeft(picture, -frame.X);
            Canvas.SetTop(picture, -frame.Y);
            canvas.Children.Add(picture);
        }
        if (!filled)
        {
            var mask = new GeometryGroup { FillRule = FillRule.EvenOdd };
            mask.Children.Add(new RectangleGeometry(frame));
            mask.Children.Add(new RectangleGeometry(crop));
            canvas.Children.Add(new System.Windows.Shapes.Path { Data = mask,
                Fill = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)) });
            double stroke = Math.Max(fit.W / 300.0, fit.H / 105.0);
            var outline = new Border { Width = crop.Width, Height = crop.Height,
                BorderBrush = ColorOf("#65DECB"), BorderThickness = new Thickness(stroke) };
            Canvas.SetLeft(outline, crop.Left);
            Canvas.SetTop(outline, crop.Top);
            canvas.Children.Add(outline);
        }
        return new Viewbox { Height = 172, Stretch = Stretch.Uniform, Child = canvas };
    }

    Window PreviewDialog(Wall wall, BitmapSource image, DisplaySize target)
    {
        StackPanel body;
        TextBlock foot;
        var dialog = ToolWindow(Caption("裁切预览", "Crop preview"), out body, out foot);
        var fit = ScreenFit.Rate(wall, target);
        foot.Text = Caption("目标屏幕  ", "Target  ") + target;
        body.Children.Add(Note(fit.Label + "  ·  " + fit.Reason, fit.Color));
        if (fit.W == 0 || fit.H == 0 || target.Width == 0 || target.Height == 0)
        {
            body.Children.Add(Note(Caption("缺少固定尺寸，无法估算裁切。缩略图仅供参考。",
                "Crop unavailable without fixed dimensions. The thumbnail is for reference only."), "#FFD08A"));
            if (image != null) body.Children.Add(new Image { Source = image, Height = 300, Stretch = Stretch.Uniform });
            return dialog;
        }
        var crop = CropBounds(fit.W, fit.H, target);
        if (!MatchesSource(image, fit))
        {
            body.Children.Add(Note(image == null
                ? Caption("暂无缩略图。仅按标注尺寸绘制示意图。", "No thumbnail. Diagram based on listed dimensions only.")
                : Caption("缩略图比例与作品不符。仅按标注尺寸绘制示意图。", "Thumbnail aspect ratio differs. Diagram based on listed dimensions only."), "#FFD08A"));
            image = null;
        }
        var original = Section(body, Caption("原始构图 · 暗区将被裁去", "Original framing · shaded areas are cropped"));
        original.Children.Add(CropDiagram(image, fit, crop, false));
        var result = Section(body, Caption("居中等比铺满", "Centered fill") + "  ·  " + target.Ratio);
        result.Children.Add(CropDiagram(image, fit, crop, true));
        body.Children.Add(Note(Caption("按作品标注和缩略图估算，实际画面取决于壁纸内容与播放设置。",
            "Estimate based on listed dimensions and thumbnail. Actual framing depends on content and playback settings.")));
        return dialog;
    }
}
