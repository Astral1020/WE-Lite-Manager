using System;
using System.Collections.Generic;
using System.Linq;

// Scanned 记录已读取的工坊页数，筛选结果按 matches 单独分页。
sealed class WorkshopPages
{
    public const int Size = 30;
    readonly HashSet<string> seen = new HashSet<string>();
    readonly List<Wall> pool = new List<Wall>();
    readonly List<Wall> matches = new List<Wall>();
    readonly Func<Wall, bool> allowed;
    readonly Func<int, string> url;
    Func<Wall, bool> fits;
    public int Scanned { get; private set; }
    public bool End { get; private set; }

    public int Count
    {
        get
        {
            return matches.Count;
        }
    }

    public int LastPage
    {
        get
        {
            return Math.Max(1, (Count + Size - 1) / Size);
        }
    }

    public string NextUrl
    {
        get
        {
            return url(Scanned + 1);
        }
    }

    public WorkshopPages(Func<int, string> address, Func<Wall, bool> filter)
    {
        url = address;
        allowed = filter;
    }

    public void Refit(DisplaySize screen, string choice)
    {
        fits = w => ScreenFit.Rate(w, screen).Accept(choice);
        matches.Clear();
        matches.AddRange(pool.Where(fits));
    }

    public void Append(List<Wall> source, int total)
    {
        foreach (var w in source)
        {
            if (!seen.Add(w.Id) || !allowed(w))
                continue;
            pool.Add(w);
            if (fits(w))
                matches.Add(w);
        }

        Scanned++;
        End = Scanned >= total;
    }

    public bool NeedsMore(int page)
    {
        return !End && Count < page * Size;
    }

    public List<Wall> Slice(int page)
    {
        return matches.Skip((page - 1) * Size).Take(Size).ToList();
    }
}
