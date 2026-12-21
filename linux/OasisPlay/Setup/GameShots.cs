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

    // never a Nintendo game, in anyone's library (the user, 2026-12-21): none of its consoles, and none of its names on another one (Donkey Kong is on MSX)
    static readonly string[] Old = { "genesis", "megadrive", "mastersystem", "sega32x", "segacd", "msx" }, Poly = { "dreamcast", "saturn", "psx" };
    static readonly Regex Nintendo = new("Mario|Zelda|Donkey Kong|Kirby|Metroid|Pok.mon|Yoshi|Wario|Nintendo", RegexOptions.IgnoreCase);
    // (games anyone may look at, children too; the clearest picture first: a character in the middle, little around it)
    static readonly string[] Known2D = { "^Aladdin", "^Sonic", "^Beyond Oasis", "^Ristar", "^Alex Kidd", "Knuckles", "^Dynamite Headdy", "^QuackShot", "Illusion", "^Rocket Knight", "^Mega Man" },
        Known3D = { "^NiGHTS", "^Sonic", "^Toy Commander", "^Crash", "^Spyro" };

    static bool Flat2D(int w, int h) => w is >= 240 and <= 340 && h is >= 190 and <= 250;
    static Px? flat, poly, low; static bool flatRead, polyRead, lowRead; static readonly object gate = new(); static readonly Dictionary<string, Px?> two = new();
    public static Px? Flat() { lock (gate) { if (!flatRead) { flatRead = true; flat = Find(Old, Known2D, Flat2D); } return flat; } }
    public static Px? Poly3D() { lock (gate) { if (!polyRead) { polyRead = true; poly = Find(Poly, Known3D, (w, h) => w is >= 300 and <= 1300 && Math.Abs(w * 3.0 / h - 4) < 0.35); } return poly; } }
    /// for the DS and 3DS layouts: two games' pictures, one over the other, where a DS or 3DS has its two screens (told apart at a glance)
    public static Px? Two(string core)
    {
        lock (gate)
        {
            if (two.TryGetValue(core, out var had)) return had; two[core] = null;
            if (Flat() is not { } a) return null;
            if (!lowRead) { lowRead = true; low = Find(Old, Known2D, Flat2D, a.From[..Math.Min(5, a.From.Length)]); }   // (another game, not its second part)
            if (low is not { } b) return null;
            const int Z = 2; int w = core == "azahar" ? 400 : 256, bw = core == "azahar" ? 320 : 256, h = core == "azahar" ? 240 : 192; var o = new int[w * Z * h * 2 * Z]; Array.Fill(o, unchecked((int)0xFF000000));
            void Put(Px p, int x0, int y0, int tw, int th)   // (fills its screen, cut at the edges, smooth)
            {
                double k = Math.Min((double)p.W / tw, (double)p.H / th), sx = (p.W - tw * k) / 2, sy = (p.H - th * k) / 2;
                for (int y = 0; y < th; y++) for (int x = 0; x < tw; x++)
                {
                    double u = Math.Max(0, sx + (x + 0.5) * k - 0.5), v = Math.Max(0, sy + (y + 0.5) * k - 0.5); int xi = (int)u, yi = (int)v; double fx = u - xi, fy = v - yi; int c = 0;
                    int P(int i, int j) => p.C[Math.Min(j, p.H - 1) * p.W + Math.Min(i, p.W - 1)];
                    int p1 = P(xi, yi), p2 = P(xi + 1, yi), p3 = P(xi, yi + 1), p4 = P(xi + 1, yi + 1);
                    for (int s = 0; s < 24; s += 8) c |= (int)(((p1 >> s & 255) * (1 - fx) + (p2 >> s & 255) * fx) * (1 - fy) + ((p3 >> s & 255) * (1 - fx) + (p4 >> s & 255) * fx) * fy) << s;
                    o[(y0 + y) * w * Z + x0 + x] = c | unchecked((int)0xFF000000);
                }
            }
            Put(a, 0, 0, w * Z, h * Z); Put(b, (w - bw) * Z / 2, h * Z, bw * Z, h * Z);
            return two[core] = new Px(w * Z, h * 2 * Z, o, a.From + " + " + b.From);
        }
    }

    static Px? Find(string[] systems, string[] known, Func<int, int, bool> fits, string? not = null)
    {
        try
        {
            var media = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "downloaded_media");
            var all = systems.Select(s => Path.Combine(media, s, "screenshots")).Where(Directory.Exists).SelectMany(d => Directory.EnumerateFiles(d, "*.*", SearchOption.TopDirectoryOnly).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".png" or ".jpg" && !Nintendo.IsMatch(Path.GetFileName(f)) && (not == null || !Path.GetFileName(f).StartsWith(not, StringComparison.OrdinalIgnoreCase))).OrderBy(f => f)).ToList();
            foreach (var f in known.SelectMany(k => all.Where(f => Regex.IsMatch(Path.GetFileName(f), k, RegexOptions.IgnoreCase)).Take(3)).Distinct()) if (Read(f, fits) is { } p) return p;
            if (Library.LibData.KidsOnly) return null;   // (a child's account: only the ones known to be for everyone)
            Px? best = null; double top = 0; int left = 16;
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

    // where to look closely in the well-known ones, in the game's own pixels (a character's face, as in the picture the lists get for it)
    static readonly (string name, int x, int y)[] Faces = { ("^Aladdin", 143, 113), ("^NiGHTS", 152, 108) };
    /// the corner of the part of the picture shown big: the face in a well-known one, else around its middle, where the colours and the edges are
    static (int x, int y) Best(Px p, int w, int h, double k)
    {
        foreach (var (n, fx, fy) in Faces) if (Regex.IsMatch(p.From, n, RegexOptions.IgnoreCase)) return (Math.Clamp((int)(fx * k) - w / 2, 0, p.W - w), Math.Clamp((int)(fy * k) - h / 2, 0, p.H - h));
        (int, int) at = ((p.W - w) / 2, (p.H - h) / 2); double top = -1; int st = Math.Max(2, h / 12);
        for (int y0 = p.H * 3 / 10; y0 + h <= p.H * 7 / 10; y0 += st) for (int x0 = p.W / 4; x0 + w <= p.W * 3 / 4; x0 += st)
        {
            double s = 0; for (int y = y0; y < y0 + h - 1; y += Math.Max(1, h / 20)) for (int x = x0; x < x0 + w - 1; x += Math.Max(1, w / 20))
            {
                int v = p.C[y * p.W + x], u = p.C[y * p.W + x + 1], r = v >> 16 & 255, g = v >> 8 & 255, b = v & 255; int hi = Math.Max(r, Math.Max(g, b));
                s += hi * 0.6 + hi - Math.Min(r, Math.Min(g, b)) + 2 * (Math.Abs(r - (u >> 16 & 255)) + Math.Abs(g - (u >> 8 & 255)) + Math.Abs(b - (u & 255)));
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

    /// a close look at the picture, as RetroArch draws it with each look, so that what each one does is seen at a glance (a whole picture this
    /// small shows no difference: the user, 2026-12-21). The sums are the shaders' own, with the settings Oasis Play leaves them at: off (the
    /// game's squares), scanlines/scanline.slang (light lines), crt/crt-lottes-fast.slang (soft, darker lines, the tube's colour stripes)
    public static WriteableBitmap Look(Px p, string look)
    {
        const int W = 57, H = 23, K = 16;   // (the shape of the choice's picture, so nothing is cut again there; the game's own pixels shown, and how many of ours each one gets)
        double k = p.H / (p.H > 260 ? 240.0 : p.H); int w = W * K, h = H * K;   // (a picture taken at twice the size: counted in the game's own lines)
        var (bx, by) = Best(p, (int)(W * k), (int)(H * k), k); var o = new int[w * h];
        int At(int x, int y) => p.C[Math.Clamp((int)(by + (y + 0.5) * k), 0, p.H - 1) * p.W + Math.Clamp((int)(bx + (x + 0.5) * k), 0, p.W - 1)];
        static int C(double v) => (int)Math.Clamp(v, 0, 255); static int Rgb(double r, double g, double b) => unchecked((int)0xFF000000) | C(r) << 16 | C(g) << 8 | C(b);
        if (look != "crt")
        {
            for (int y = 0; y < h; y++)
            {
                double d = look == "scanlines" ? 0.925 + 0.15 * Math.Sin(2 * Math.PI * (y + 0.5) / K) : 1;
                for (int x = 0; x < w; x++) { int v = p.C[Math.Clamp((int)(by + (y + 0.5) / K * k), 0, p.H - 1) * p.W + Math.Clamp((int)(bx + (x + 0.5) / K * k), 0, p.W - 1)]; o[y * w + x] = Rgb((v >> 16 & 255) * d, (v >> 8 & 255) * d, (v & 255) * d); }
            }
            return Bmp(w, h, o);
        }
        var lin = new double[256]; for (int i = 0; i < 256; i++) { double c = i / 255.0; lin[i] = c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        // each of the game's lines, softened across (one more above and below: a line's light reaches the next one)
        var ln = new double[H + 2, w, 3];
        for (int x = 0; x < w; x++)
        {
            double u = (x + 0.5) / K, x0 = Math.Floor(u - 1.5) + 0.5; var q = new double[4]; double t = 0; for (int i = 0; i < 4; i++) { double d = u - x0 - i; t += q[i] = Math.Pow(2, -2.5 * d * d); }
            for (int y = -1; y <= H; y++) for (int i = 0; i < 4; i++) { int v = At((int)Math.Floor(x0) + i, y); double m = q[i] / t; ln[y + 1, x, 0] += lin[v >> 16 & 255] * m; ln[y + 1, x, 1] += lin[v >> 8 & 255] * m; ln[y + 1, x, 2] += lin[v & 255] * m; }
        }
        const double Thin = 0.75, Dark = 0.5, Mid = 0.18; double midOut = Mid / ((1.5 - Thin) * (0.5 * (0.5 + Dark * 0.5) + 0.5)), ty = (midOut - Mid) / ((1 - Mid) * midOut), tz = (Mid - Mid * midOut) / (midOut - Mid * midOut);
        for (int y = 0; y < h; y++)
        {
            double v = (y + 0.5) / K, y0 = Math.Floor(v - 0.5) + 0.5, off = v - y0; int l = (int)Math.Floor(y0) + 1;
            double a = Math.Cos(Math.Min(0.5, off * Thin) * 2 * Math.PI) / 2 + 0.5, b = Math.Cos(Math.Min(0.5, (1 - off) * Thin) * 2 * Math.PI) / 2 + 0.5;
            for (int x = 0; x < w; x++)
            {
                int dim = (int)((x + 0.5) / K * 4.5) % 3;   // (the stripes are as wide as a pixel of the TV: 4.5 of them to one of the game's, on a 1080p one)
                double R = (ln[l, x, 0] * a + ln[l + 1, x, 0] * b) * (dim == 0 ? Dark : 1), G = (ln[l, x, 1] * a + ln[l + 1, x, 1] * b) * (dim == 1 ? Dark : 1), B = (ln[l, x, 2] * a + ln[l + 1, x, 2] * b) * (dim == 2 ? Dark : 1);
                double pk = Math.Max(1e-7, Math.Max(R, Math.Max(G, B))), f = 1 / (pk * ty + tz);
                static double S(double c) => 255 * (c < 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 0.41666) - 0.055); o[y * w + x] = Rgb(S(R * f), S(G * f), S(B * f));
            }
        }
        return Bmp(w, h, o);
    }
    /// a few of the game's squares, each one apart from the next: every one the same size, or one in two wider and taller (more than on a real
    /// screen, to be seen). From a bright part with more than one colour: on a dark one the squares do not show
    public static WriteableBitmap Close(Px p, bool even)
    {
        const int N = 7, S = 420, Gap = 5; double k = p.H / (p.H > 260 ? 240.0 : p.H); int At(int x, int y) => p.C[Math.Min(p.H - 1, (int)((y + 0.5) * k)) * p.W + Math.Min(p.W - 1, (int)((x + 0.5) * k))];
        int gw = (int)(p.W / k), gh = (int)(p.H / k), x0 = 0, y0 = 0; double top = double.MinValue; var seen = new HashSet<int>();
        for (int y = gh / 5; y + N < gh * 4 / 5; y++) for (int x = gw / 5; x + N < gw * 4 / 5; x++)
        {
            double s = 0; seen.Clear(); for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int v = At(x + i, y + j), hi = Math.Max(v >> 16 & 255, Math.Max(v >> 8 & 255, v & 255)); s += hi < 90 ? -300 : Math.Min(hi, 200); seen.Add(v >> 5 & 0x070707); }
            s += 700 * Math.Min(6, seen.Count); if (s > top) { top = s; (x0, y0) = (x, y); }
        }
        var e = new double[N + 1]; for (int i = 0; i < N; i++) e[i + 1] = e[i] + (even || i % 2 == 0 ? 1 : 2.2); var o = new int[S * S]; Array.Fill(o, unchecked((int)0xFF0C0C10));
        int E(int i) => (int)Math.Round(e[i] * S / e[N]);
        for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int c = At(x0 + i, y0 + j) | unchecked((int)0xFF000000); for (int y = E(j) + Gap; y < E(j + 1) - Gap; y++) for (int x = E(i) + Gap; x < E(i + 1) - Gap; x++) o[y * S + x] = c; }
        return Bmp(S, S, o);
    }
}
