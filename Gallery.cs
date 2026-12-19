using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;
using Imaging = System.Drawing.Imaging;

public partial class App
{
    const int PreviewBytes = 4 * 1024 * 1024;
    const int PreviewPixels = 12000000;
    readonly SemaphoreSlim previewSlot = new SemaphoreSlim(1);
    bool hoverPreview, galleryTest;
    CancellationTokenSource previewRequest;
    Action restorePreview;
    static string GallerySetting { get { return Path.Combine(Workshop.Data, "hover-preview.txt"); } }

    bool HoverPreview
    {
        get { return hoverPreview; }
        set
        {
            hoverPreview = value;
            if (!value && hoverTile != null) StopPreview();
            if (galleryTest) return;
            try { File.WriteAllText(GallerySetting, value ? "1" : "0"); }
            catch (Exception ex) { ShowError(ex); }
        }
    }

    void InitGallery(bool test)
    {
        galleryTest = test;
        if (!test)
        {
            try { hoverPreview = File.Exists(GallerySetting) && File.ReadAllText(GallerySetting).Trim() == "1"; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        win.Deactivated += delegate { StopPreview(); };
        win.Closed += delegate { StopPreview(); };
    }

    static bool SteamPreview(Uri uri)
    {
        return uri.IsAbsoluteUri && uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo == "" &&
            (uri.Host.EndsWith(".steamusercontent.com", StringComparison.OrdinalIgnoreCase) ||
             uri.Host.EndsWith(".steamstatic.com", StringComparison.OrdinalIgnoreCase)) &&
            uri.AbsolutePath.StartsWith("/ugc/", StringComparison.Ordinal);
    }

    static async Task<byte[]> PreviewData(string url, CancellationToken token)
    {
        Uri uri;
        if (Workshop.Offline || !Uri.TryCreate(url, UriKind.Absolute, out uri) || !SteamPreview(uri)) return null;
        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            deadline.CancelAfter(10000);
            using (var reply = await Workshop.Net.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false))
            {
                if (!reply.IsSuccessStatusCode || !SteamPreview(reply.RequestMessage.RequestUri) ||
                    reply.Content.Headers.ContentLength > PreviewBytes) return null;
                using (var stream = await reply.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var abort = deadline.Token.Register(() => stream.Dispose()))
                using (var buffer = new MemoryStream())
                {
                    byte[] chunk = new byte[32768];
                    int count;
                    while ((count = await stream.ReadAsync(chunk, 0, chunk.Length, deadline.Token).ConfigureAwait(false)) > 0)
                    {
                        if (buffer.Length + count > PreviewBytes) return null;
                        buffer.Write(chunk, 0, count);
                    }
                    return buffer.ToArray();
                }
            }
        }
    }

    class PreviewClip
    {
        public BitmapSource[] Frames;
        public int[] Delays;
    }

    static PreviewClip DecodePreview(byte[] bytes, bool hover, CancellationToken token)
    {
        if (bytes == null || bytes.Length < 10 || bytes.Length > PreviewBytes) return null;
        bool gif = bytes[0] == 'G' && bytes[1] == 'I' && bytes[2] == 'F';
        bool jpeg = bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255;
        bool png = bytes[0] == 137 && bytes[1] == 'P' && bytes[2] == 'N' && bytes[3] == 'G';
        if (!gif && (hover || !(jpeg || png))) return null;
        if (gif && (long)BitConverter.ToUInt16(bytes, 6) * BitConverter.ToUInt16(bytes, 8) > PreviewPixels) return null;
        using (var stream = new MemoryStream(bytes, false))
        using (var source = Drawing.Image.FromStream(stream, false, false))
        {
            long pixels = (long)source.Width * source.Height;
            if (pixels > PreviewPixels || source.Width > 8192 || source.Height > 8192) return null;
            var time = Imaging.FrameDimension.Time;
            int count = gif && source.FrameDimensionsList.Contains(time.Guid) ? source.GetFrameCount(time) : 1;
            if (count > 180 || count * pixels > PreviewPixels) count = 1;
            if (hover && count <= 1) return null;
            byte[] delays = count > 1 && source.PropertyIdList.Contains(0x5100)
                ? source.GetPropertyItem(0x5100).Value : new byte[0];
            var clip = new PreviewClip { Frames = new BitmapSource[count], Delays = new int[count] };
            double scale = Math.Min(1, (hover ? 480d : 1920d) / Math.Max(source.Width, source.Height));
            int width = Math.Max(1, (int)(source.Width * scale)), height = Math.Max(1, (int)(source.Height * scale));
            using (var frame = new Drawing.Bitmap(width, height, Imaging.PixelFormat.Format32bppPArgb))
            {
                for (int n = 0; n < count; ++n)
                {
                    token.ThrowIfCancellationRequested();
                    if (count > 1) source.SelectActiveFrame(time, n);
                    int delay = delays.Length >= (n + 1) * 4 ? BitConverter.ToInt32(delays, n * 4) : 10;
                    clip.Delays[n] = Math.Max(4, Math.Min(1000, delay)) * 10;
                    using (var g = Drawing.Graphics.FromImage(frame))
                    {
                        g.Clear(Drawing.Color.Transparent);
                        g.DrawImage(source, 0, 0, width, height);
                    }
                    var data = frame.LockBits(new Drawing.Rectangle(0, 0, width, height), Imaging.ImageLockMode.ReadOnly, frame.PixelFormat);
                    try
                    {
                        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null,
                            data.Scan0, data.Stride * height, data.Stride);
                        bitmap.Freeze();
                        clip.Frames[n] = bitmap;
                    }
                    finally { frame.UnlockBits(data); }
                }
            }
            return clip;
        }
    }

    void StopPreview()
    {
        var old = previewRequest;
        previewRequest = null;
        if (old != null) old.Cancel();
        if (restorePreview != null) restorePreview();
        restorePreview = null;
    }

    async void PlayPreview(Wall wall, Image target, bool hover, TextBlock state)
    {
        StopPreview();
        var request = previewRequest = new CancellationTokenSource();
        var token = request.Token;
        try
        {
            if (hover) await Task.Delay(450, token);
            PreviewClip clip;
            await previewSlot.WaitAsync(token);
            try
            {
                byte[] bytes = await PreviewData(wall.Image, token);
                clip = await Task.Run(() => DecodePreview(bytes, hover, token), token);
            }
            finally { previewSlot.Release(); }
            token.ThrowIfCancellationRequested();
            if (clip == null) return;
            if (hover)
            {
                var original = target.Source;
                restorePreview = delegate
                {
                    ImageSource thumb;
                    target.Source = loadedThumbs.TryGetValue(wall, out thumb) ? thumb : original;
                };
            }
            if (state != null) state.Text = "";
            for (int n = 0; ; n = (n + 1) % clip.Frames.Length)
            {
                target.Source = clip.Frames[n];
                if (clip.Frames.Length == 1) return;
                await Task.Delay(clip.Delays[n], token);
                token.ThrowIfCancellationRequested();
            }
        }
        catch (Exception)
        {
            // Keep the thumbnail when offline or when a preview cannot be decoded.
        }
        finally
        {
            if (previewRequest == request)
            {
                if (state != null && target.Source == null) state.Text = Strings.T("预览暂不可用");
                StopPreview();
            }
            request.Dispose();
        }
    }

    Border hoverTile;

    void WireGallery(Wall w, Border tile, Image image)
    {
        tile.MouseEnter += delegate
        {
            if (!HoverPreview || Workshop.Offline || !win.IsActive || w.Project != null) return;
            hoverTile = tile;
            PlayPreview(w, image, true, null);
        };
        RoutedEventHandler leave = delegate
        {
            if (hoverTile != tile) return;
            hoverTile = null;
            StopPreview();
        };
        tile.MouseLeave += (sender, args) => leave(sender, args);
        tile.Unloaded += leave;
        tile.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2) return;
            e.Handled = true;
            hoverTile = null;
            StopPreview();
            var walls = Get<WrapPanel>("Cards").Children.OfType<Border>().Select(t => t.Tag).OfType<Wall>().ToArray();
            int index = Array.IndexOf(walls, w);
            if (index >= 0) GalleryWindow(walls, index).ShowDialog();
        };
    }

    Window GalleryWindow(Wall[] walls, int index)
    {
        StackPanel unused;
        TextBlock footer;
        var dialog = ToolWindow(Caption("大图预览", "Preview"), out unused, out footer);
        dialog.Width = Math.Min(1080, SystemParameters.WorkArea.Width - 20);
        dialog.Height = Math.Min(790, SystemParameters.WorkArea.Height - 20);
        var dock = new DockPanel { Margin = new Thickness(15) };
        dialog.Content = dock;
        var title = Note("", "#EDF2FB", 16);
        title.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        DockPanel.SetDock(title, Dock.Top);
        dock.Children.Add(title);
        var controls = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        DockPanel.SetDock(controls, Dock.Bottom);
        dock.Children.Add(controls);
        var picture = new Image { Stretch = Stretch.Uniform };
        var state = Note("");
        state.HorizontalAlignment = HorizontalAlignment.Center;
        state.VerticalAlignment = VerticalAlignment.Center;
        var area = new Grid();
        area.Children.Add(picture);
        area.Children.Add(state);
        dock.Children.Add(area);
        Action<int> show = delegate(int delta)
        {
            index = (index + delta + walls.Length) % walls.Length;
            var w = walls[index];
            title.Text = (index + 1) + " / " + walls.Length + "    " + w.Title;
            Image image;
            picture.Source = pics.TryGetValue(w, out image) ? image.Source : null;
            state.Text = picture.Source == null ? Caption("正在加载…", "Loading…") : "";
            PlayPreview(w, picture, false, state);
            if (delta != 0) RememberVisit(w);
        };
        ToolButton(controls, Caption("← 上一张", "← Previous"), () => show(-1), walls.Length > 1);
        ToolButton(controls, Caption("下一张 →", "Next →"), () => show(1), walls.Length > 1);
        var check = new CheckBox {
            Content = Caption("悬停播放 GIF", "Play GIFs on hover"), IsChecked = HoverPreview,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 6, 16, 0)
        };
        check.Click += delegate { HoverPreview = check.IsChecked == true; };
        controls.Children.Add(check);
        ToolButton(controls, Caption("关闭 (Esc)", "Close (Esc)"), dialog.Close);
        dialog.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) dialog.Close();
            else if (walls.Length > 1 && (e.Key == Key.Left || e.Key == Key.Right)) show(e.Key == Key.Left ? -1 : 1);
            else return;
            e.Handled = true;
        };
        dialog.Loaded += delegate { show(0); };
        dialog.Closed += delegate { StopPreview(); };
        return dialog;
    }
}
