using System;
using System.Linq;
using System.Collections.Generic;

internal static class ResourceFilter
{
    internal static bool Matches(Wall w, int index)
    {
        if (index <= 0) return true;
        bool video = (w.Tags ?? new string[0]).Contains("video", StringComparer.OrdinalIgnoreCase);
        switch (index)
        {
            case 1: return !video && w.Bytes > 0 && w.Bytes <= 50L * 1024 * 1024;
            case 2: return w.Bytes > 0 && w.Bytes <= 100L * 1024 * 1024;
            case 3: return !video;
            case 4:
                if (!video) return false;
                var fit = ScreenFit.Rate(w, new DisplaySize(0, 0));
                return fit.W > 0 && fit.H > 0 && Math.Max(fit.W, fit.H) <= 1920 && Math.Min(fit.W, fit.H) <= 1080;
            default: return false;
        }
    }

    internal static bool VideoMatches(Wall w, int index)
    {
        if (index <= 0) return true;
        var v = w.Video;
        if (v == null) return false;
        switch (index)
        {
            case 1: return v.Fps > 0 && v.Fps <= 30;
            case 2: return v.Bitrate > 0 && v.Bitrate <= 10000000;
            case 3: return v.Codec == "H.264";
            default: return false;
        }
    }

    internal static void Check()
    {
        var portrait = new Wall { Id = "1", Tags = new[] { "Video", "1080x1920" }, Bytes = 50L * 1048576 };
        var scene = new Wall { Id = "2", Tags = new[] { "scene" }, Bytes = portrait.Bytes };
        var unknown = new Wall { Id = "3", Tags = new[] { "video" } };
        if (Matches(portrait, 1) || !Matches(scene, 1) || !Matches(portrait, 4) ||
            Matches(unknown, 2) || Matches(unknown, 4) || VideoMatches(unknown, 1))
            throw new Exception("Resource limits");
        var conflict = new WorkshopPages(p => "", w => true, "Video");
        conflict.Refit(new DisplaySize(2880, 1800), "", 3);
        if (conflict.NeedsMore(1)) throw new Exception("Conflicting resource filters");
        conflict.Refit(new DisplaySize(2880, 1800), "", 0);
        if (!conflict.NeedsMore(1)) throw new Exception("Clearing resource conflict");
        var pages = new WorkshopPages(p => "", w => true);
        var screen = new DisplaySize(2880, 1800);
        pages.Refit(screen, "", 1);
        pages.Append(new List<Wall> { portrait, scene, unknown }, 2);
        if (pages.Count != 1 || pages.Slice(1)[0] != scene || !pages.NeedsMore(1))
            throw new Exception("Filtered page");
        pages.Refit(screen, "", 4);
        if (pages.Count != 1 || pages.Slice(1)[0] != portrait) throw new Exception("Resource refilter");
    }
}
