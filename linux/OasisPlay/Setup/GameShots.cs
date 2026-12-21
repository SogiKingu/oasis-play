// Settings > Playing > Picture: what each choice does, shown on a picture from inside one of the player's own games (the screenshots the
// lists already have: ES-DE/downloaded_media/<system>/screenshots), so no game's picture ships with Oasis Play. A well-known, colourful
// game first, else the most colourful one there; none there: the choices show with their words only.
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace OasisPlay.Setup;

public static class GameShots
{
    /// a picture's pixels (BGRA in an int)
    public sealed record Px(int W, int H, int[] C, string From);

    static readonly string[] Old = { "snes", "sfc", "genesis", "megadrive", "nes", "famicom", "mastersystem", "sega32x", "segacd", "msx" }, Poly = { "n64", "dreamcast", "saturn" };
    // (games anyone may look at, children too)
    static readonly string[] Known2D = { "^Donkey Kong Country(?! [23])", "^Super Mario World", "Yoshi's Island", "^Sonic", "^Aladdin", "^Donkey Kong Country", "^Super Mario", "^Kirby", "^Mega Man", "Zelda" },
        Known3D = { "^Mario Kart", "^Super Mario", "^Sonic", "^Banjo", "^Yoshi", "Zelda", "^NiGHTS", "^Diddy", "^Toy Commander" }, KnownTwo = { "Zelda", "^Mario", "^New Super Mario", "^Super Mario", "^Kirby", "^Animal Crossing", "^Yoshi", "^Pokemon" };

    static Px? flat, poly, ds, tds; static bool flatRead, polyRead, dsRead, tdsRead; static readonly object gate = new();
    public static Px? Flat() { lock (gate) { if (!flatRead) { flatRead = true; flat = Find(Old, Known2D, (w, h) => w is >= 240 and <= 340 && h is >= 190 and <= 250); } return flat; } }
    public static Px? Poly3D() { lock (gate) { if (!polyRead) { polyRead = true; poly = Find(Poly, Known3D, (w, h) => w is >= 300 and <= 1300 && Math.Abs(w * 3.0 / h - 4) < 0.35); } return poly; } }
    /// both screens in one picture, one over the other
    public static Px? Two(string core)
    {
        lock (gate)
        {
            if (core == "azahar") { if (!tdsRead) { tdsRead = true; tds = Find(new[] { "n3ds", "3ds" }, KnownTwo, (w, h) => Math.Abs((double)h / w - 1.2) < 0.03); } return tds; }
            if (!dsRead) { dsRead = true; ds = Find(new[] { "nds", "ds" }, KnownTwo, (w, h) => Math.Abs((double)h / w - 1.5) < 0.03); } return ds;
        }
    }

    static Px? Find(string[] systems, string[] known, Func<int, int, bool> fits)
    {
        try
        {
            var media = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "downloaded_media");
            var all = systems.Select(s => Path.Combine(media, s, "screenshots")).Where(Directory.Exists).SelectMany(d => Directory.EnumerateFiles(d, "*.*", SearchOption.TopDirectoryOnly).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".png" or ".jpg").OrderBy(f => f)).ToList();
            Px? best = null; double top = 0; int left = 16; bool inOrder = known != Known2D;   // (3D and two screens: the first one known; the colours say less there)
            foreach (var f in known.SelectMany(k => all.Where(f => Regex.IsMatch(Path.GetFileName(f), k, RegexOptions.IgnoreCase)).Take(4)).Distinct().Take(16)) if (Read(f, fits) is { } p && (!inOrder || best == null) && Colour(p) is var c && c > top) { top = c; best = p; }
            if (best != null || Library.LibData.KidsOnly) return best;   // (a child's account: only the ones known to be for everyone)
            foreach (var f in all) { if (left == 0) break; if (Read(f, fits) is not { } p) continue; left--; if (Colour(p) is var c && c > top) { top = c; best = p; } }
            return best;
        }
        catch (Exception e) { Ui.Log("game pictures: " + e.Message); return null; }
    }
    static Px? Read(string f, Func<int, int, bool> fits)
    {
        try
        {
            using var s = File.OpenRead(f); using var b = WriteableBitmap.Decode(s); var z = b.PixelSize; if (!fits(z.Width, z.Height)) return null;
            using var l = b.Lock(); if (l.Format != PixelFormat.Bgra8888 && l.Format != PixelFormat.Rgba8888) return null;
            var c = new int[z.Width * z.Height]; for (int y = 0; y < z.Height; y++) Marshal.Copy(l.Address + y * l.RowBytes, c, y * z.Width, z.Width);
            if (l.Format == PixelFormat.Rgba8888) for (int i = 0; i < c.Length; i++) { int v = c[i]; c[i] = (v & unchecked((int)0xFF00FF00)) | (v & 0xFF) << 16 | (v >> 16) & 0xFF; }
            return new Px(z.Width, z.Height, c, Path.GetFileName(f));
        }
        catch { return null; }
    }
    /// how colourful and how bright (a night, a map or a page of words comes last)
    static double Colour(Px p)
    {
        double sum = 0; int n = 0; for (int i = 0; i < p.C.Length; i += 37) { int v = p.C[i], r = v >> 16 & 255, g = v >> 8 & 255, b = v & 255; int hi = Math.Max(r, Math.Max(g, b)); sum += hi - Math.Min(r, Math.Min(g, b)) + hi * 0.6; n++; }
        return n == 0 ? 0 : sum / n;
    }

    /// where in the picture a part this big shows the most: colours, and edges between them (never a plain sky or a dark corner)
    static (int x, int y) Best(Px p, int w, int h, double edges)
    {
        (int, int) at = ((p.W - w) / 2, (p.H - h) / 2); double top = -1; int st = Math.Max(2, h / 12);
        for (int y0 = p.H / 12; y0 + h <= p.H * 11 / 12; y0 += st) for (int x0 = p.W / 16; x0 + w <= p.W * 15 / 16; x0 += st)
        {
            double s = 0; for (int y = y0; y < y0 + h - 1; y += Math.Max(1, h / 20)) for (int x = x0; x < x0 + w - 1; x += Math.Max(1, w / 20))
            {
                int v = p.C[y * p.W + x], u = p.C[y * p.W + x + 1], r = v >> 16 & 255, g = v >> 8 & 255, b = v & 255; int hi = Math.Max(r, Math.Max(g, b));
                s += hi * 0.6 + hi - Math.Min(r, Math.Min(g, b)) + edges * (Math.Abs(r - (u >> 16 & 255)) + Math.Abs(g - (u >> 8 & 255)) + Math.Abs(b - (u & 255)));
            }
            if (s > top) { top = s; at = (x0, y0); }
        }
        return at;
    }
    public static WriteableBitmap Bmp(int w, int h, int[] c)
    {
        var b = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        using var l = b.Lock(); for (int y = 0; y < h; y++) Marshal.Copy(c, y * w, l.Address + y * l.RowBytes, w); return b;
    }
    public static WriteableBitmap Whole(Px p) => Bmp(p.W, p.H, p.C);

    /// the middle of the picture, big, as each look draws it: off (clean), scanlines (a dark line under each of the game's lines), crt (the
    /// lines, the colour stripes of an old tube and its soft edges). 3D games are smooth between their pixels, 2D ones are squares
    public static WriteableBitmap Look(Px p, string look, bool smooth)
    {
        const int K = 6, W = 208, H = 112;   // (the game's own pixels shown, and how many of ours each one gets)
        double k = p.H / (p.H > 260 ? 240.0 : p.H);   // (a picture taken at twice the size: counted in the game's own lines)
        var (bx, by) = smooth ? ((int)(p.W - W * k) / 2, (int)((p.H - H * k) * 0.62)) : Best(p, (int)(W * k), (int)(H * k), 0.4);   // (3D: the player is in the middle, a bit low)
        double x0 = Math.Round(bx / k), y0 = Math.Round(by / k); var o = new int[W * K * H * K];
        (double r, double g, double b) At(double x, double y)
        {
            (double, double, double) P(int a, int c) { int v = p.C[Math.Clamp(c, 0, p.H - 1) * p.W + Math.Clamp(a, 0, p.W - 1)]; return (v >> 16 & 255, v >> 8 & 255, v & 255); }
            x *= k; y *= k; if (!smooth && look != "crt") return P((int)Math.Floor(x), (int)Math.Floor(y));
            x -= 0.5; if (smooth) y -= 0.5; int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y); double fx = x - xi, fy = smooth ? y - yi : 0;
            var (a1, a2, a3) = P(xi, yi); var (b1, b2, b3) = P(xi + 1, yi); var (c1, c2, c3) = P(xi, yi + 1); var (d1, d2, d3) = P(xi + 1, yi + 1);
            double M(double a, double b, double c, double d) => (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy;
            return (M(a1, b1, c1, d1), M(a2, b2, c2, d2), M(a3, b3, c3, d3));
        }
        for (int y = 0; y < H * K; y++) for (int x = 0; x < W * K; x++)
        {
            var (r, g, b) = At(x0 + (x + 0.5) / K, y0 + (y + 0.5) / K); int sy = y % K, sx = x / K % 3;   // (a stripe as wide as a pixel: thinner ones make a pattern of their own at this size)
            if (look == "scanlines") { double d = sy >= 4 ? 0.5 : 1.04; r *= d; g *= d; b *= d; }
            else if (look == "crt") { double d = sy >= 4 ? 0.5 : sy is 0 or 3 ? 1.1 : 1.28; r *= d * (sx == 0 ? 1.06 : 0.9); g *= d * (sx == 1 ? 1.06 : 0.9); b *= d * (sx == 2 ? 1.06 : 0.9); }
            static int C(double v) => (int)Math.Clamp(v, 0, 255); o[y * W * K + x] = unchecked((int)0xFF000000) | C(r) << 16 | C(g) << 8 | C(b);
        }
        return Bmp(W * K, H * K, o);
    }
    /// a few of the game's squares from its middle: every one the same size, or one in two wider and taller (more than on a real screen, to be seen)
    public static WriteableBitmap Close(Px p, bool even)
    {
        const int N = 20, S = 360; var (x0, y0) = Best(p, N, N, 2); var at = new int[S]; double sum = 0; for (int i = 0; i < N; i++) sum += even || i % 2 == 0 ? 1 : 1.7;
        double e = 0; for (int i = 0; i < N; i++) { double to = e + S * (even || i % 2 == 0 ? 1 : 1.7) / sum; for (int q = (int)Math.Round(e); q < Math.Min(S, (int)Math.Round(to)); q++) at[q] = i; e = to; }
        var o = new int[S * S]; for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) o[y * S + x] = p.C[(y0 + at[y]) * p.W + x0 + at[x]]; return Bmp(S, S, o);
    }
}
