// Settings > Playing > Picture: what each choice does, shown on a picture from inside one of the player's own games (the screenshots the
// lists already have: ES-DE/downloaded_media/<system>/screenshots), so no game's picture ships with Oasis Play. A well-known, colourful
// game first, else the most colourful one there; none there: the choices show with their words only.
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace OasisPlay.Setup;

public static class GameShots
{
    /// a picture's pixels (BGRA in an int)
    public sealed record Px(int W, int H, int[] C, string From);

    // never a Nintendo game, in anyone's library (the user, 2026-12-21): none of its consoles, and none of its names on another one (Donkey Kong is on MSX)
    static readonly string[] Old = { "genesis", "megadrive", "mastersystem", "sega32x", "segacd", "msx", "arcade" }, Poly = { "dreamcast", "saturn", "psx" };
    static readonly Regex Nintendo = new("Mario|Zelda|Donkey Kong|Kirby|Metroid|Pok.mon|Yoshi|Wario|Nintendo", RegexOptions.IgnoreCase);
    // (games anyone may look at, children too; the clearest picture first: a character in the middle, little around it)
    static readonly string[] Known2D = { "^Aladdin", "^Sonic", "^Beyond Oasis", "^Ristar", "^Alex Kidd", "Knuckles", "^Dynamite Headdy", "^QuackShot", "Illusion", "^Rocket Knight", "^Mega Man" },
        Known3D = { "^Crash Bandicoot \\(", "^Spyro the Dragon", "^Toy Commander", "^Crash", "^Spyro", "^Sonic", "^NiGHTS" };

    static bool Flat2D(int w, int h) => w is >= 240 and <= 340 && h is >= 190 and <= 250;
    static Px? flat, poly, low; static bool flatRead, polyRead, lowRead; static readonly object gate = new(); static readonly Dictionary<string, Px?> two = new();
    public static Px? Flat() { lock (gate) { if (!flatRead) { flatRead = true; flat = Find(Old, Known2D, Flat2D); } return flat; } }
    public static Px? Poly3D() { lock (gate) { if (!polyRead) { polyRead = true; poly = Own3D() ?? Find(Poly, Known3D, (w, h) => w is >= 300 and <= 1300 && Math.Abs(w * 3.0 / h - 4) < 0.45); } return poly; } }
    /// the player's own picture for the 3D looks, when there is one: exactly the part shown (84 x 34 of the game's lines, any size), taken from a
    /// game running at a high resolution. It stays on that computer; none ships with Oasis Play
    static Px? Own3D() { try { var f = Path.Combine(Paths.Root, "Tools", "pictures", "look-3d.png"); return File.Exists(f) && Read(f, (_, _) => true) is { } p ? p with { From = Own } : null; } catch { return null; } }
    const string Own = "(own)"; const int SmoothW = 84, SmoothH = 34;
    // DS and 3DS games whose publisher is not Nintendo, by name (the user, 2026-12-21: real DS or 3DS games there, never one Nintendo published, and
    // it published some of other companies' too, in some countries: Professor Layton, Dragon Quest, some of Capcom's and Square Enix's): only these are ever shown
    static readonly Regex Others = new("^(Castlevania|Contra 4|Sonic|Shantae|Puyo Puyo|Rayman)", RegexOptions.IgnoreCase);
    /// a DS or 3DS game's own picture with its two screens, one over the other (a 3DS without one of its own: another DS game's)
    static (Px top, Px bottom)? Dual(string core)
    {
        if (Library.LibData.KidsOnly) return null;
        List<Px> All(string system, double tall)
        {
            var l = new List<Px>(); var d = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "downloaded_media", system, "screenshots"); if (!Directory.Exists(d)) return l;
            foreach (var f in Directory.EnumerateFiles(d).Where(f => Others.IsMatch(Path.GetFileName(f)) && !Nintendo.IsMatch(Path.GetFileName(f))).OrderByDescending(f => Path.GetFileName(f).StartsWith("Castlevania", StringComparison.OrdinalIgnoreCase)).ThenBy(f => f))
            { if (l.Count == 2) break; if (Read(f, (w, h) => Math.Abs((double)h / w - tall) < 0.03) is { } p) l.Add(p); }
            return l;
        }
        try
        {
            var own = core == "azahar" ? All("n3ds", 1.2) : new(); bool ds = own.Count == 0; var g = ds ? All("nds", 1.5) : own; if (g.Count == 0) return null;
            var p = g[ds && core == "azahar" ? g.Count - 1 : 0]; int h = p.H / 2, cut = ds ? 0 : p.W / 10; var a = Part(p, 0, 0, p.W, h); var b = Part(p, cut, h, p.W - 2 * cut, h);
            // (Castlevania plays on the lower screen, its map on the upper one: turned around, so that the big screen shows the game, as in most games)
            return p.From.StartsWith("Castlevania", StringComparison.OrdinalIgnoreCase) ? (b, a) : (a, b);
        }
        catch (Exception e) { Ui.Log("two-screen pictures: " + e.Message); return null; }
    }
    static Px Part(Px p, int x0, int y0, int w, int h) { var c = new int[w * h]; for (int y = 0; y < h; y++) Array.Copy(p.C, (y0 + y) * p.W + x0, c, y * w, w); return new Px(w, h, c, p.From); }

    /// for the DS and 3DS layouts: a DS or 3DS game's two screens, else two games' pictures, one over the other (told apart at a glance)
    public static Px? Two(string core)
    {
        lock (gate)
        {
            if (two.TryGetValue(core, out var had)) return had; two[core] = null;
            Px a, b; if (Dual(core) is { } du) (a, b) = du;
            else
            {
                if (Flat() is not { } fa) return null; a = fa;
                if (!lowRead) { lowRead = true; low = Find(Old, Known2D, Flat2D, a.From[..Math.Min(5, a.From.Length)]); }   // (another game, not its second part)
                if (low is not { } lb) return null; b = lb;
            }
            const int Z = 3; int w = core == "azahar" ? 400 : 256, bw = core == "azahar" ? 320 : 256, h = core == "azahar" ? 240 : 192; var o = new int[w * Z * h * 2 * Z]; Array.Fill(o, unchecked((int)0xFF000000));
            void Put(Px p, int x0, int y0, int tw, int th)   // (fills its screen, cut at the edges, smooth)
            {
                double k = Math.Min((double)p.W / tw, (double)p.H / th), sx = (p.W - tw * k) / 2, sy = (p.H - th * k) / 2;
                for (int y = 0; y < th; y++) for (int x = 0; x < tw; x++)
                {
                    if (Math.Abs(1 / k - Math.Round(1 / k)) < 0.001) { o[(y0 + y) * w * Z + x0 + x] = p.C[Math.Min(p.H - 1, (int)(sy + (y + 0.5) * k)) * p.W + Math.Min(p.W - 1, (int)(sx + (x + 0.5) * k))] | unchecked((int)0xFF000000); continue; }   // (a whole number of times its size: its own squares, sharp)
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
    static readonly (string name, int x, int y)[] Faces = { ("^Aladdin", 143, 113), ("^NiGHTS", 152, 108), ("^Crash Bandicoot \\(", 150, 165), ("^Spyro the Dragon", 155, 95) };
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
    /// (smooth: the 3D ones, whose games run smooth: a wider part, no squares; the old tube still softens it to the game's own lines)
    public static WriteableBitmap Look(Px p, string look, bool smooth)
    {
        int W = smooth ? SmoothW : 57, H = smooth ? SmoothH : 23, K = smooth ? 12 : 16;   // (the shape of the choice's picture, so nothing is cut again there; the game's own pixels shown, and how many of ours each one gets)
        bool own = p.From == Own; double k = own ? (double)p.H / H : p.H / (p.H > 260 ? 240.0 : p.H); int w = W * K, h = H * K;   // (a picture taken at twice the size: counted in the game's own lines)
        var (bx, by) = own ? (0, 0) : Best(p, (int)(W * k), (int)(H * k), k); var o = new int[w * h];
        // (between the picture's own pixels: the mix of the four around)
        int Mix(double x, double y)
        {
            x = Math.Clamp(x - 0.5, 0, p.W - 1.001); y = Math.Clamp(y - 0.5, 0, p.H - 1.001); int xi = (int)x, yi = (int)y, c = 0; double fx = x - xi, fy = y - yi; int a = p.C[yi * p.W + xi], b = p.C[yi * p.W + xi + 1], d = p.C[(yi + 1) * p.W + xi], e = p.C[(yi + 1) * p.W + xi + 1];
            for (int s = 0; s < 24; s += 8) c |= (int)(((a >> s & 255) * (1 - fx) + (b >> s & 255) * fx) * (1 - fy) + ((d >> s & 255) * (1 - fx) + (e >> s & 255) * fx) * fy + 0.5) << s; return c;
        }
        // (one of the game's own pixels: from a bigger picture, the mean of the part it covers)
        int Mean(int x, int y)
        {
            int r = 0, g = 0, b = 0, n = 0; for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) { int v = Mix(bx + (x + (i + 0.5) / 4) * k, by + (y + (j + 0.5) / 4) * k); r += v >> 16 & 255; g += v >> 8 & 255; b += v & 255; n++; }
            return r / n << 16 | g / n << 8 | b / n;
        }
        int At(int x, int y) => smooth ? Mean(x, y) : p.C[Math.Clamp((int)(by + (y + 0.5) * k), 0, p.H - 1) * p.W + Math.Clamp((int)(bx + (x + 0.5) * k), 0, p.W - 1)];
        static int C(double v) => (int)Math.Clamp(v, 0, 255); static int Rgb(double r, double g, double b) => unchecked((int)0xFF000000) | C(r) << 16 | C(g) << 8 | C(b);
        if (look != "crt")
        {
            for (int y = 0; y < h; y++)
            {
                double d = look == "scanlines" ? 0.925 + 0.15 * Math.Sin(2 * Math.PI * (y + 0.5) / K) : 1;
                for (int x = 0; x < w; x++) { int v = smooth ? Mix(bx + (x + 0.5) / K * k, by + (y + 0.5) / K * k) : p.C[Math.Clamp((int)(by + (y + 0.5) / K * k), 0, p.H - 1) * p.W + Math.Clamp((int)(bx + (x + 0.5) / K * k), 0, p.W - 1)]; o[y * w + x] = Rgb((v >> 16 & 255) * d, (v >> 8 & 255) * d, (v & 255) * d); }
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
    /// a TV with the game on it at 4:3, as tall as the screen or a part of it (0.83: a 224-line game four times its size on a 1080p TV), black around it
    public static Viewbox Tv(Bitmap whole, double part)
    {
        const double H = 540, W = 960; var im = new Image { Source = whole, Width = H * part * 4 / 3, Height = H * part, Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapInterpolationMode(im, BitmapInterpolationMode.HighQuality);
        var tv = new Border { Width = W + 28, Height = H + 28, Background = Brushes.Black, BorderBrush = new SolidColorBrush(Color.Parse("#5B6170")), BorderThickness = new Thickness(14), CornerRadius = new CornerRadius(26), Child = im };
        var all = new StackPanel { Margin = new Thickness(0, 24, 0, 20) }; all.Children.Add(tv);
        all.Children.Add(new Border { Width = 260, Height = 18, Background = tv.BorderBrush, CornerRadius = new CornerRadius(0, 0, 12, 12), HorizontalAlignment = HorizontalAlignment.Center });   // (its stand)
        return new Viewbox { Child = all, Stretch = Stretch.Uniform };
    }
}
