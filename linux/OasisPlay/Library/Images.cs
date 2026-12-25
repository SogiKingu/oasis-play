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
    static readonly ConcurrentDictionary<string, int[]> sizes = new();   // a file's sizes that are here
    static long tick;
    public static int Limit = 400;            // pictures kept in memory
    public static long Budget = 128L << 20;   // and at most this much of it (a 768 x 1080 picture is 3 MB); more on a 4K screen (Screen)
    /// this screen's size in pixels: room for a few pictures as large as it, less on a PC with 16 GB or under (the handhelds: the game needs
    /// it more). One screen's covers and its background take 30 to 60 MB; what goes comes back from the disk's small copies in a few ms
    public static void Screen(double w, double h) => Budget = Math.Clamp((long)(w * h * 4 * 5), 80L << 20, (Mem.Small ? 112L : 168L) << 20);
    static long shown;   // (the count when the screen was last drawn: everything used after it is on the screen now)
    public static void NewFrame() { shown = Interlocked.Read(ref tick); }
    /// a game is running over the browser: only what its own screen shows stays, so coming back shows it at once
    public static void OnlyShown() => Out(_ => true);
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
    /// This size not here yet: another size of the same picture until it is (a picture that grows as it moves never blinks)
    public static Bitmap? Get(string? file, int width, bool peek = false)
    {
        if (file == null || width < 8) return null;
        int w = (width + 63) / 64 * 64; var key = w + "|" + file;
        if (peek) { if (cache.TryGetValue(key, out var pe)) { pe.Used = Interlocked.Increment(ref tick); if (pe.Bmp != null) return pe.Bmp; } return Other(file, w); }
        var e = cache.GetOrAdd(key, _ => new Entry());
        e.Used = Interlocked.Increment(ref tick);
        if (e.Bmp != null || e.Loading) return e.Bmp ?? Other(file, w);
        e.Loading = true;
        _ = Task.Run(async () =>
        {
            await slots.WaitAsync();
            try
            {
                // asked for a while ago and not drawn since (scrolled past): left for later
                if (Interlocked.Read(ref tick) - e.Used > 300) { e.Loading = false; cache.TryRemove(key, out _); Interlocked.Increment(ref Skipped); return; }
                var b = Load(file, w); e.Bytes = (long)b.PixelSize.Width * b.PixelSize.Height * 4; Interlocked.Add(ref bytes, e.Bytes); e.Bmp = b;
                sizes.AddOrUpdate(file, _ => new[] { w }, (_, l) => l.Append(w).Distinct().Order().ToArray());
            }
            catch (Exception x) { Interlocked.Increment(ref Failed); Ui.Log($"picture {file}: {x.Message}"); }
            finally { slots.Release(); }
            Dispatcher.UIThread.Post(() => { Trim(); Ready?.Invoke(); }, DispatcherPriority.Background);
        });
        return Other(file, w);
    }
    /// the same picture in another size that is here: the next larger one, else the largest
    static Bitmap? Other(string file, int w)
    {
        if (!sizes.TryGetValue(file, out var l)) return null;
        foreach (var s in l.Where(x => x > w).Concat(l.Where(x => x < w).Reverse())) if (cache.TryGetValue(s + "|" + file, out var e) && e.Bmp != null) { e.Used = Interlocked.Increment(ref tick); return e.Bmp; }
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
        // a picture smaller than it is shown: made bigger here once, sharper than the screen's own stretching (Bigger)
        int real = 0; try { using var hs = File.OpenRead(file); using var codec = SkiaSharp.SKCodec.Create(hs); real = codec?.Info.Width ?? 0; } catch { }
        if (real > 0 && w > real * 1.15) try { var up = Bigger(file, real, w); if (up != null) { Interlocked.Increment(ref Decoded); Interlocked.Add(ref DecodeMs, sw.ElapsedMilliseconds); return up; } } catch (Exception x) { Ui.Log($"picture {file}: bigger: {x.Message}"); }
        using var s = File.OpenRead(file);
        var b = real > 0 && real <= w ? new Bitmap(s) : Bitmap.DecodeToWidth(s, w, BitmapInterpolationMode.MediumQuality);
        Interlocked.Increment(ref Decoded); Interlocked.Add(ref DecodeMs, sw.ElapsedMilliseconds);
        if (thumb != null && real > w) try { b.Save(thumb + ".tmp"); File.Move(thumb + ".tmp", thumb, true); } catch { }
        return b;
    }
    /// an old console's screenshot (up to 400 wide): every dot whole times bigger, so it stays sharp as on the console; anything else: a
    /// smooth bigger copy, a little sharpened. (A 320-wide picture stretched by the screen over most of it was only a blur.)
    static Bitmap? Bigger(string file, int real, int w)
    {
        using var src = SkiaSharp.SKBitmap.Decode(file); if (src == null || src.Width < 8 || src.Height < 8) return null;
        w = Math.Min(w, 2560);
        bool dots = real <= 400 && (file.Contains("screenshots", StringComparison.OrdinalIgnoreCase) || file.Contains("titlescreens", StringComparison.OrdinalIgnoreCase));
        int nw = dots ? src.Width * (int)Math.Ceiling(w / (double)src.Width) : w, nh = (int)Math.Round(src.Height * (nw / (double)src.Width));
        var info = new SkiaSharp.SKImageInfo(nw, nh, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul);
        using var big = src.Resize(info, dots ? SkiaSharp.SKFilterQuality.None : SkiaSharp.SKFilterQuality.High); if (big == null) return null;
        var shown = big; SkiaSharp.SKBitmap? sharp = null;
        if (!dots)
        {
            sharp = new SkiaSharp.SKBitmap(info); using var cv = new SkiaSharp.SKCanvas(sharp); cv.Clear(SkiaSharp.SKColors.Transparent);
            const float a = 0.28f; float[] k = { 0, -a, 0, -a, 1 + 4 * a, -a, 0, -a, 0 };
            using var f = SkiaSharp.SKImageFilter.CreateMatrixConvolution(new SkiaSharp.SKSizeI(3, 3), k, 1, 0, new SkiaSharp.SKPointI(1, 1), SkiaSharp.SKShaderTileMode.Clamp, false, null, null);
            using var p = new SkiaSharp.SKPaint { ImageFilter = f }; cv.DrawBitmap(big, 0, 0, p); cv.Flush(); shown = sharp;
        }
        try { return new Bitmap(Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul, shown.GetPixels(), new Avalonia.PixelSize(nw, nh), new Avalonia.Vector(96, 96), shown.RowBytes); }
        finally { sharp?.Dispose(); }
    }
    static string Hash(string s) { unchecked { ulong h = 14695981039346656037; foreach (var c in s) { h ^= c; h *= 1099511628211; } return h.ToString("x16"); } }
    /// the oldest pictures out when there are too many; freed 3 seconds later (a frame being drawn may still hold one)
    static void Trim()
    {
        if (cache.Count <= Limit && Bytes <= Budget) return;
        Out(null);
    }
    static void Out(Func<Entry, bool>? which)
    {
        var gone = new List<Bitmap>(); int n = cache.Count;
        foreach (var kv in cache.Where(k => k.Value.Bmp != null).OrderBy(k => k.Value.Used).ToList())
        {
            if (kv.Value.Used > shown) break;   // (on the screen now: never, also when they are more than the limit: they came and went without end)
            if (which != null ? !which(kv.Value) : n <= Limit * 0.9 && Bytes <= Budget * 0.9) break;   // (oldest first: the first one that stays is the end)
            if (cache.TryRemove(kv.Key, out var e) && e.Bmp != null) 
            {
                gone.Add(e.Bmp); Interlocked.Add(ref bytes, -e.Bytes); n--;
                int bar = kv.Key.IndexOf('|'), gw = int.Parse(kv.Key[..bar]); sizes.AddOrUpdate(kv.Key[(bar + 1)..], _ => Array.Empty<int>(), (_, l) => l.Where(x => x != gw).ToArray());
            }
        }
        if (gone.Count > 0) DispatcherTimer.RunOnce(() => { foreach (var b in gone) b.Dispose(); }, TimeSpan.FromSeconds(3));
    }
    /// a picture changed on the disk under the same name: its copies in memory go (the disk's small copies follow its size and date)
    public static void Forget(string? file)
    {
        if (file == null) return;
        foreach (var k in cache.Keys.Where(k => k.EndsWith("|" + file, StringComparison.Ordinal)).ToList()) if (cache.TryRemove(k, out var e) && e.Bmp != null) { Interlocked.Add(ref bytes, -e.Bytes); var b = e.Bmp; DispatcherTimer.RunOnce(() => b.Dispose(), TimeSpan.FromSeconds(3)); }
        sizes.TryRemove(file, out _); Forgot?.Invoke(file);
    }
    /// a picture forgotten: what was kept about it elsewhere goes too (a cover's shape: LibraryRow.cs)
    public static event Action<string>? Forgot;
    public static int InMemory => cache.Count(k => k.Value.Bmp != null);
}
