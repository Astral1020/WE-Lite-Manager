using System;
using System.IO;
using System.Threading;

public partial class App
{
    void CheckGallery()
    {
        if (!SteamPreview(new Uri("https://images.steamusercontent.com/ugc/123/abc/")) ||
            SteamPreview(new Uri("http://images.steamusercontent.com/ugc/123/abc/")) ||
            SteamPreview(new Uri("https://images.steamusercontent.com.example.org/ugc/123/abc/")) ||
            SteamPreview(new Uri("https://images.steamusercontent.com/other/abc/")))
            throw new Exception("Preview origin");
        // Two independent 1 x 1 frames, black then white.
        byte[] bytes = { 71,73,70,56,57,97,1,0,1,0,128,0,0,0,0,0,255,255,255,
            33,249,4,0,5,0,0,0,44,0,0,0,0,1,0,1,0,0,2,2,68,1,0,
            33,249,4,0,10,0,0,0,44,0,0,0,0,1,0,1,0,0,2,2,76,1,0,59 };
        var clip = DecodePreview(bytes, true, CancellationToken.None);
        if (clip == null || clip.Frames.Length != 2 || clip.Delays[0] != 50 || clip.Delays[1] != 100)
            throw new Exception("GIF timing");
        var pixels = new byte[4];
        clip.Frames[0].CopyPixels(pixels, 4, 0);
        if (pixels[0] != 0) throw new Exception("GIF first frame");
        clip.Frames[1].CopyPixels(pixels, 4, 0);
        if (pixels[0] != 255) throw new Exception("GIF second frame");
        bytes[7] = bytes[9] = 255;
        if (DecodePreview(bytes, true, CancellationToken.None) != null)
            throw new Exception("GIF dimensions");
        var dialog = GalleryWindow(new [] { new Wall { Title = "Sample" } }, 0);
        CaptureWindow(dialog, "gallery");
        dialog.Close();
    }
}
