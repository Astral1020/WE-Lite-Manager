using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public partial class App
{
    static readonly object cacheLock = new object ();
    CancellationTokenSource warming;
    Task warmTask = Task.FromResult(0);
    readonly Queue<Wall> thumbOrder = new Queue<Wall>();
    readonly SemaphoreSlim warmSlots = new SemaphoreSlim(2);
    List<Wall> localNext;
    void KeepThumb(Wall item, ImageSource image)
    {
        if (!loadedThumbs.ContainsKey(item))
            thumbOrder.Enqueue(item);
        loadedThumbs[item] = image;
        while (thumbOrder.Count > 90)
            loadedThumbs.Remove(thumbOrder.Dequeue());
    }

    void WarmLabel(string text)
    {
        T("WarmState").Text = text;
        T("WarmState").Visibility = text == "" ? Visibility.Collapsed : Visibility.Visible;
    }

    void StopWarm()
    {
        var old = warming;
        warming = null;
        if (old != null)
            old.Cancel();
        WarmLabel("");
    }

    void BeginWarm()
    {
        StopWarm();
        if (!On("Prefetch") || scanning != null || !B("Next").IsEnabled || B("PauseScan").Visibility == Visibility.Visible)
            return;
        if (onlinePages == null && localNext == null)
            return;
        var run = warming = new CancellationTokenSource();
        warmTask = WarmNext(run, onlinePages, page + 1);
    }

    async Task WarmNext(CancellationTokenSource run, WorkshopPages data, int next)
    {
        var token = run.Token;
        try
        {
            if (data != null)
            {
                while (data.NeedsMore(next))
                {
                    WarmLabel(Strings.T("匹配 ") + data.Slice(next).Count + " / 30");
                    await readSource(data, token);
                    token.ThrowIfCancellationRequested();
                }

                if (data.End && data.LastPage < next)
                {
                    B("Next").IsEnabled = false;
                    WarmLabel(Strings.T("已到末页"));
                    return;
                }
            }

            var list = data == null ? localNext : data.Slice(next);
            int done = 0;
            WarmLabel(Strings.T("预览 0 / ") + list.Count);
            await Task.WhenAll(list.Select(async item =>
            {
                if (!loadedThumbs.ContainsKey(item) && !String.IsNullOrEmpty(item.Image))
                {
                    await warmSlots.WaitAsync(token);
                    try
                    {
                        await slots.WaitAsync(token);
                        try
                        {
                            token.ThrowIfCancellationRequested();
                            var img = await Workshop.Thumb(item.Image, token);
                            token.ThrowIfCancellationRequested();
                            if (img != null)
                                KeepThumb(item, img);
                        }
                        finally
                        {
                            slots.Release();
                        }
                    }
                    catch (Exception)
                    {
                        token.ThrowIfCancellationRequested();
                    }
                    finally
                    {
                        warmSlots.Release();
                    }
                }

                token.ThrowIfCancellationRequested();
                WarmLabel(Strings.T("预览 ") + (++done) + " / " + list.Count);
            }));
            token.ThrowIfCancellationRequested();
            int ready = list.Count(w => loadedThumbs.ContainsKey(w));
            WarmLabel(ready == list.Count ? Strings.T("已就绪 · ") + ready + Strings.T(" 张") : Strings.T("列表就绪 · ") + ready + Strings.T(" 图"));
        }
        catch (Exception)
        {
            if (!token.IsCancellationRequested)
                WarmLabel(Strings.T("翻页时重试"));
        }
        finally
        {
            if (warming == run)
                warming = null;
            run.Dispose();
        }
    }
}
