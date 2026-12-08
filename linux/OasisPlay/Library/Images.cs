// Pictures for the game browser, fast with thousands of games: each one is decoded at the size it is drawn (a 512 x 720 cover
// shown 200 px wide costs a fifth of the memory), off the screen's thread, and the newest few hundred are kept. Small copies
// (covers in a grid) are also kept on the disk (<root>/Tools/cache/thumbs, or the temp folder), so the next time is quicker.
// Asked for and not ready yet: null now, the browser draws a plain panel, and Ready() redraws when it comes.
using System.Collections.Concurrent;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace OasisPlay.Library;

public static class Images
{
    sealed class Entry { public Bitmap? Bmp; public long Used, Bytes; public bool Loading; }
    static readonly ConcurrentDictionary<string, Entry> cache = new();
    static long tick;
    public static int Limit = 400;            // pictures kept in memory
    public static long Budget = 192L << 20;   // and at most this much of it (a 768 x 1080 picture is 3 MB)
    static long bytes;
    public static Action? Ready;              // a picture came: draw again
    public static int Decoded, FromDisk, Failed;   // (the speed test reports these)
    public static long DecodeMs;
    static readonly SemaphoreSlim slots = new(Math.Max(2, Environment.ProcessorCount / 2));
    static string ThumbDir
    {
        get
        {
            var d = Path.Combine(Paths.Root, "Tools", "cache", "thumbs");
            try { Directory.CreateDirectory(d); return d; } catch { d = Path.Combine(Path.GetTempPath(), "oasis-thumbs"); Directory.CreateDirectory(d); return d; }
        }
    }
    static string? thumbDir;

    /// the picture at (about) this width in pixels; sizes are rounded up to steps of 64 so a little resize reuses it.
    /// peek: only if it is here already (while the choice is still moving fast: nothing loaded for games passed by)
    public static Bitmap? Get(string? file, int width, bool peek = false)
    {
        if (file == null || width < 8) return null;
        int w = (width + 63) / 64 * 64; var key = w + "|" + file;
        if (peek) { if (cache.TryGetValue(key, out var pe)) { pe.Used = Interlocked.Increment(ref tick); return pe.Bmp; } return null; }
        var e = cache.GetOrAdd(key, _ => new Entry());
        e.Used = Interlocked.Increment(ref tick);
        if (e.Bmp != null || e.Loading) return e.Bmp;
        e.Loading = true;
        _ = Task.Run(async () =>
        {
            await slots.WaitAsync();
            try
            {
                // asked for a while ago and not drawn since (scrolled past): left for later
                if (Interlocked.Read(ref tick) - e.Used > 300) { e.Loading = false; cache.TryRemove(key, out _); Interlocked.Increment(ref Skipped); return; }
                var b = Load(file, w); e.Bytes = (long)b.PixelSize.Width * b.PixelSize.Height * 4; Interlocked.Add(ref bytes, e.Bytes); e.Bmp = b;
            }
            catch (Exception x) { Interlocked.Increment(ref Failed); Ui.Log($"picture {file}: {x.Message}"); }
            finally { slots.Release(); }
            Dispatcher.UIThread.Post(() => { Trim(); Ready?.Invoke(); }, DispatcherPriority.Background);
        });
        return null;
    }
    public static int Skipped;
    public static long Bytes => Interlocked.Read(ref bytes);
    static Bitmap Load(string file, int w)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        bool small = w <= 512;
        string? thumb = null;
        if (small)
        {
            thumbDir ??= ThumbDir;
            var fi = new FileInfo(file);
            thumb = Path.Combine(thumbDir, $"{Hash(file)}-{fi.Length}-{fi.LastWriteTimeUtc.Ticks % 100000000}-{w}.png");
            if (File.Exists(thumb))
            {
                try { using var ts = File.OpenRead(thumb); var tb = new Bitmap(ts); Interlocked.Increment(ref FromDisk); Interlocked.Add(ref DecodeMs, sw.ElapsedMilliseconds); return tb; } catch { }
            }
        }
        // never larger than the picture itself (a 512-wide cover drawn 724 wide: kept 512 wide, the screen stretches it)
        int real = 0; try { using var hs = File.OpenRead(file); using var codec = SkiaSharp.SKCodec.Create(hs); real = codec?.Info.Width ?? 0; } catch { }
        using var s = File.OpenRead(file);
        var b = real > 0 && real <= w ? new Bitmap(s) : Bitmap.DecodeToWidth(s, w, BitmapInterpolationMode.MediumQuality);
        Interlocked.Increment(ref Decoded); Interlocked.Add(ref DecodeMs, sw.ElapsedMilliseconds);
        if (thumb != null && real > w) try { b.Save(thumb + ".tmp"); File.Move(thumb + ".tmp", thumb, true); } catch { }
        return b;
    }
    static string Hash(string s) { unchecked { ulong h = 14695981039346656037; foreach (var c in s) { h ^= c; h *= 1099511628211; } return h.ToString("x16"); } }
    /// the oldest pictures out when there are too many; freed 3 seconds later (a frame being drawn may still hold one)
    static void Trim()
    {
        if (cache.Count <= Limit && Bytes <= Budget) return;
        var gone = new List<Bitmap>(); int n = cache.Count;
        foreach (var kv in cache.Where(k => k.Value.Bmp != null).OrderBy(k => k.Value.Used).ToList())
        {
            if (n <= Limit * 0.9 && Bytes <= Budget * 0.9) break;
            if (cache.TryRemove(kv.Key, out var e) && e.Bmp != null) { gone.Add(e.Bmp); Interlocked.Add(ref bytes, -e.Bytes); n--; }
        }
        if (gone.Count > 0) DispatcherTimer.RunOnce(() => { foreach (var b in gone) b.Dispose(); }, TimeSpan.FromSeconds(3));
    }
    public static int InMemory => cache.Count(k => k.Value.Bmp != null);
}
