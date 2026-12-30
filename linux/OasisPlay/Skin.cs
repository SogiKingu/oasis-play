// The themes the player picks in Settings > Look (2026-12-30): eight looks, any colour on top of one, no picture, or a picture of the player's own.
// The program is written in the desert's colours (sand on a warm black, or on paper in the light look). Every one of them is read through
// Skin.Parse, which gives the same colour in the theme picked: what is sand becomes the theme's accent, the blue-blacks and the papers take its
// tint. The colours that mean something (red, the warning amber, a player's own colour) are written with Color.Parse and never change.
//   <user state>/theme.txt           id=, accent=, picture= (own / none), own= (the tint of the player's picture). No file: the desert
//   <user state>/theme-own*.jpg      the player's picture as it is shown, dark and light
//   <user state>/theme-map.txt       the same colours for what is not in this program: the in-game menu and the small windows on Windows
// The pictures: payload/Tools/Themes/looks (made with Google Gemini, 2560x1440).
using System.Collections.Concurrent;
using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace OasisPlay;

public static class Skin
{
    /// Hue under 0: the blue-blacks and papers as they are. Black: no picture, and what is behind everything is off on an OLED screen
    public sealed record Look(string Id, string Ar, string En, string Accent, double Hue, double Sat, double Dark, bool Black = false);
    public static readonly Look[] All =
    {
        new("desert", "الصحراء", "Desert", "#FFB062", -1, 0, 1), new("sea", "البحر", "Sea", "#6CC4FF", 212, .38, 1), new("forest", "الغابة", "Forest", "#8FDD82", 172, .26, .95), new("sunset", "الغروب", "Sunset", "#FF9C8A", 305, .20, 1),
        new("aurora", "الشفق", "Aurora", "#4FE3C1", 205, .38, .95), new("galaxy", "المجرّة", "Galaxy", "#B79CFF", 245, .27, 1), new("retro", "ريترو", "Retro", "#FF80B4", 268, .30, 1), new("black", "أسود", "Black", "#ECE7DF", 30, 0, 1, true),
    };
    /// its name: the black one is white on the light look
    public static string Name(Look l) => l.Black && Ui.Day ? Lang.Tr("أبيض", "White") : Lang.Tr(l.Ar, l.En);
    /// a colour as it is shown to pick: white is ink on the light look
    public static Color Shown(string hex) { var c = Color.Parse(hex); return Ui.Day && Plain(c) ? Color.Parse("#2B2825") : c; }
    static bool Plain(Color a) => Math.Max(a.R, Math.Max(a.G, a.B)) - Math.Min(a.R, Math.Min(a.G, a.B)) < 26;
    /// the colours offered on their own: the themes', and eight more
    public static readonly (string hex, string ar, string en)[] Accents =
        All.Select(l => (l.Accent, l.Id == "black" ? "أبيض" : l.Ar, l.Id == "black" ? "White" : l.En)).Concat(new[] { ("#FFD54A", "أصفر", "Yellow"), ("#FF9D4D", "برتقالي", "Orange"), ("#FF7568", "أحمر", "Red"), ("#C6E05A", "ليموني", "Lime"),
            ("#8AA4FF", "أزرق", "Blue"), ("#DE95FF", "بنفسجي", "Violet"), ("#A9BACB", "رمادي", "Grey"), ("#D8AF86", "بيج", "Beige") }).ToArray();

    // ---------------- what is picked
    public static Look Base { get; private set; } = All[0];
    /// the player's own colour over the theme's ("": the theme's)
    public static string Accent { get; private set; } = "";
    /// "": the theme's, "none", "own"
    public static string Picture { get; private set; } = "";
    static (double hue, double sat) own = (-1, 0); static string ownStamp = "";
    public static bool On => Base.Id != "desert" || Accent != "" || Picture != "";
    public static bool Custom => Accent != "" || Picture != "";
    /// one more with every change: what keeps its colours made ready makes them again
    public static int Version { get; private set; }
    static string Folder => GameSetting.TestStore ?? Paths.UserState;
    static string File_ => Path.Combine(Folder, "theme.txt");
    static Skin() { try { Read(); } catch (Exception e) { Ui.Log("theme: " + e.Message); } Ready(); }
    static void Read()
    {
        Base = All[0]; Accent = Picture = ownStamp = ""; own = (-1, 0);
        if (!File.Exists(File_)) return;
        var d = File.ReadAllLines(File_).Select(l => l.Split('=', 2)).Where(p => p.Length == 2).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.First()[1].Trim());
        Base = All.FirstOrDefault(l => l.Id == d.GetValueOrDefault("id")) ?? All[0];
        Accent = Color.TryParse(d.GetValueOrDefault("accent") ?? "", out var c) ? Hex(c) : "";
        var o = (d.GetValueOrDefault("own") ?? "").Split(',');
        if (o.Length == 3 && double.TryParse(o[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var h) && double.TryParse(o[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var s) && File.Exists(OwnFile(false, o[2])) && File.Exists(OwnFile(true, o[2]))) { own = (h, s); ownStamp = o[2]; }
        Picture = d.GetValueOrDefault("picture") switch { "none" => "none", "own" when HasOwn => "own", _ => "" };
    }
    static void Save()
    {
        Ready();
        try
        {
            Directory.CreateDirectory(Folder);
            var t = File_ + ".new"; File.WriteAllLines(t, new[] { "id=" + Base.Id, "accent=" + Accent, "picture=" + Picture, HasOwn ? FormattableString.Invariant($"own={own.hue:0.#},{own.sat:0.###},{ownStamp}") : "own=" }); File.Move(t, File_, true);
            // (the player's pictures from before, only now that the new choice is on disk)
            foreach (var f in Directory.GetFiles(Folder, "theme-own-*.jpg")) if (!HasOwn || !Path.GetFileName(f).StartsWith("theme-own-" + ownStamp)) try { File.Delete(f); } catch { }
            WriteMap();
        }
        catch (Exception e) { Ui.Log("theme: not kept: " + e.Message); }
        Ui.Log($"theme: {Base.Id}{(Accent != "" ? ", colour " + Accent : "")}{(Picture != "" ? ", picture " + Picture : "")}");
    }
    // (read again first: Settings can be a program of its own on Linux, beside the games)
    static void Again() { try { Read(); } catch (Exception e) { Ui.Log("theme: " + e.Message); } }
    /// a theme as it is (its own colour and picture)
    public static void Pick(string id) { Again(); Base = All.First(l => l.Id == id); Accent = ""; Picture = ""; Save(); }
    public static void PickAccent(string hex) { Again(); Accent = string.Equals(hex, Base.Accent, StringComparison.OrdinalIgnoreCase) ? "" : Hex(Color.Parse(hex)); Save(); }
    public static void PickPicture(string what) { Again(); Picture = what is "none" && !Base.Black || what == "own" && HasOwn ? what : ""; Save(); }
    /// the picture TakePicture made is the background from now on
    public static void PickTaken() { Again(); (own, ownStamp) = taken; Picture = "own"; Save(); }
    static ((double hue, double sat) own, string stamp) taken;
    static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    // ---------------- the colours
    static HslColor acc; static bool accOn, plain; static double hue, sat, dark; static bool black;
    static readonly ConcurrentDictionary<(uint, bool), Color> kept = new();
    static void Ready()
    {
        var a = Color.Parse(Accent != "" ? Accent : Base.Accent); acc = a.ToHsl(); accOn = Hex(a) != All[0].Accent;
        plain = Plain(a);   // (white, on the light look: ink instead)
        (hue, sat, dark, black) = Picture == "own" ? (own.hue, own.sat, 1, false) : (Base.Hue, Base.Sat, Base.Dark, Base.Black);
        kept.Clear(); art.Clear(); logos.Clear(); Version++;
    }
    public static Color Parse(string s) => Map(Color.Parse(s), Ui.Day);
    public static bool TryParse(string s, out Color c, bool? day = null) { if (!Color.TryParse(s, out c)) return false; c = Map(c, day ?? Ui.Day); return true; }
    // the sand, in every strength it is written in, and the words on it
    static readonly HashSet<string> Sand = new() { "FFB062", "FFC98C", "FFC27A", "F08A3E", "F09A4A", "FFD6A0", "FFBE78", "FFF4DE", "F0A055", "1B1208" },
        SandDay = new() { "D2711A", "E8892F", "B85A0C", "8A4207", "D9761F", "FBEBDD" };
    public static Color Map(Color c, bool day) => !On ? c : kept.GetOrAdd((c.ToUInt32(), day), k => Made(c, day));
    static Color Made(Color c, bool day)
    {
        var h = c.ToHsl(); var key = Hex(c)[1..]; bool sand = Sand.Contains(key);
        if (sand || SandDay.Contains(key))
        {
            if (!accOn) return c;
            if (day && plain) { var p = key switch { "1B1208" => Colors.White, "FFC27A" or "FFC98C" => Color.Parse("#55504A"), "FFF4DE" or "FFD6A0" or "FFBE78" => c, "FBEBDD" => Color.Parse("#E8E5E0"), _ => Color.Parse("#2B2825") }; return Color.FromArgb(c.A, p.R, p.G, p.B); }
            double turn = (acc.H + (h.H - 30) * 0.8 + 360) % 360;
            if (!sand)   // (words and lines on paper: the accent as dark as the sand's was, so they read as well)
            {
                double want = Lum(c), lo = 0, hi = 1, s = Math.Clamp(acc.S * Math.Min(1, h.S + 0.1), 0, .9);
                for (int i = 0; i < 18; i++) { double m = (lo + hi) / 2; if (Lum(new HslColor(1, turn, s, m).ToRgb()) < want) lo = m; else hi = m; }
                return new HslColor(h.A, turn, s, lo).ToRgb();
            }
            double k = h.L >= 0.69 ? 1 - (1 - h.L) / 0.31 : 0;   // (0 at the accent itself, 1 at white)
            double l = h.L >= 0.69 ? acc.L + (1 - acc.L) * k : h.L < 0.15 ? 0.06 : h.L * acc.L / 0.69;
            return new HslColor(h.A, turn, Math.Clamp(h.L < 0.15 ? acc.S * 0.5 : acc.S * Math.Min(1, h.S + 0.1), 0, 1), Math.Clamp(l, 0, 1)).ToRgb();
        }
        if (hue < 0) return c;
        // the blue-blacks: what is behind, the cards, the lines
        if (h.L < 0.36 && h.S < 0.45 && h.H is > 190 and < 260) return new HslColor(h.A, hue, sat, black && !day ? Math.Max(0, (h.L - 0.082) * 1.1) : h.L * dark).ToRgb();
        // the papers and the warm greys: the words on dark, everything behind on light
        if (Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) is > 0 and <= 24 && h.H is > 15 and < 60) return new HslColor(h.A, hue, Math.Min(.45, h.S) * Math.Min(1, sat * 3), h.L).ToRgb();
        return c;
    }
    static double Lum(Color c)
    {
        static double L(byte v) { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
    }

    // ---------------- the picture behind
    static string ThemesDir => Path.Combine(Paths.Root, "Tools", "Themes");
    static string Rel(string id, bool day) => id == "desert" ? day ? "desert-light/desert-day-games.jpg" : "desert/desert-night-games.jpg" : $"looks/{id}{(day ? "-light" : "")}.jpg";
    static string? FileOf(string id, bool day) { var f = Path.Combine(ThemesDir, Rel(id, day)); return File.Exists(f) ? f : null; }
    static string OwnFile(bool day, string stamp) => Path.Combine(Folder, $"theme-own-{stamp}{(day ? "-light" : "")}.jpg");
    public static bool HasOwn => ownStamp != "";
    /// the picture in use (when On), or null: none
    public static string? PictureFile(bool day) => Picture == "none" || Picture == "" && Base.Black ? null : Picture == "own" ? OwnFile(day, ownStamp) : FileOf(Base.Id, day);
    static readonly ConcurrentDictionary<bool, Bitmap?> art = new();
    /// what the windows of their own have behind them; the desert when nothing was picked. null: no picture
    public static Bitmap? Art(bool day) => art.GetOrAdd(day, d =>
    {
        try
        {
            if (!On || Base.Id == "desert" && Picture == "") return new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri($"avares://oasis-play/Setup/pics/{(d ? "background-day.jpg" : "background-desert.jpg")}")));
            return PictureFile(d) is { } f ? new Bitmap(f) : null;
        }
        catch (Exception e) { Ui.Log("theme: picture: " + e.Message); return null; }
    });
    // ---------------- Oasis Play's logo in the theme's colours
    static readonly ConcurrentDictionary<string, Bitmap?> logos = new();
    static Bitmap? Logo(string file, Func<SKBitmap, SKBitmap> paint) => logos.GetOrAdd(file, _ =>
    {
        try
        {
            using var s = Avalonia.Platform.AssetLoader.Open(new Uri("avares://oasis-play/Setup/" + file)); if (!On) return new Bitmap(s);
            using var m = new MemoryStream(Png(s, paint)); return new Bitmap(m);
        }
        catch (Exception e) { Ui.Log("theme: logo: " + e.Message); return null; }
    });
    static byte[] Png(Stream s, Func<SKBitmap, SKBitmap> paint)
    {
        using var from = SKBitmap.Decode(s); using var to = paint(from); using var img = SKImage.FromBitmap(to); using var png = img.Encode(SKEncodedImageFormat.Png, 100); return png.ToArray();
    }
    /// the icon: the sand is the accent, the pond and the palm stay teal (or move away from an accent near teal), the sky is what is behind everything
    public static Bitmap? Brand(bool day) => Logo(day ? "brand-day.webp" : "brand-night.webp", b => Icon(b, day));
    static SKBitmap Icon(SKBitmap b, bool day)
    {
        var to = new SKBitmap(new SKImageInfo(b.Width, b.Height, SKColorType.Bgra8888, SKAlphaType.Unpremul));
        double near = Math.Abs((acc.H - 175 + 540) % 360 - 180), pond = near < 55 ? acc.H + (acc.H < 175 ? 65 : -65) - 175 : 0;
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++)
        {
            var p = b.GetPixel(x, y); if (p.Alpha == 0) { to.SetPixel(x, y, p); continue; }
            var h = Color.FromRgb(p.Red, p.Green, p.Blue).ToHsl(); double H = h.H, S = h.S, V = h.L;
            if (V > .8 && (H is > 185 and < 230 or > 20 and < 70)) { if (hue >= 0) (H, S) = (hue, S * Math.Min(1, sat * 2)); }   // (the day's sky)
            else if (V < .25 && H is > 190 and < 260) { if (hue >= 0) (H, S, V) = (hue, sat, black && !day ? V * .5 : V); }   // (the night's)
            else if (accOn && S > .2 && H is > 5 and < 60)
            {
                if (plain) (S, V) = (S * .08, day ? V * .45 : Math.Min(.9, V * 1.25));
                else (H, S, V) = (acc.H + (H - 30) * .8, S * Math.Min(1, acc.S + .05), Math.Min(.92, V * acc.L / .69));
            }
            else if (accOn && S > .1 && H is > 140 and < 230) { if (plain) (S, V) = (S * .08, !day || y < b.Height * .48 ? V * .55 : Math.Min(.9, V * 1.5)); else H += pond; }
            var c = new HslColor(1, (H + 720) % 360, Math.Clamp(S, 0, 1), Math.Clamp(V, 0, 1)).ToRgb(); to.SetPixel(x, y, new SKColor(c.R, c.G, c.B, p.Alpha));
        }
        return to;
    }
    /// the name: the letters in the colour the program's words have
    public static Bitmap? Wordmark(bool day) => Logo(day ? "wordmark-en-ink.webp" : "pics/wordmark-en.webp", b =>
    {
        double t = accOn ? acc.H : hue; var c = !day ? Map(Color.Parse("#F4F1EC"), false) : plain || t < 0 && hue >= 0 ? Color.Parse("#2B2825") : new HslColor(1, accOn ? acc.H : 27, .5, .13).ToRgb();
        var to = new SKBitmap(new SKImageInfo(b.Width, b.Height, SKColorType.Bgra8888, SKAlphaType.Premul)); using var cv = new SKCanvas(to); cv.Clear(SKColors.Transparent);
        using var p = new SKPaint { ColorFilter = SKColorFilter.CreateBlendMode(new SKColor(c.R, c.G, c.B), SKBlendMode.SrcIn) }; cv.DrawBitmap(b, 0, 0, p); return to;
    });
    static readonly ConcurrentDictionary<string, Bitmap?> small = new();
    /// a theme's picture, small, for its card. null: none (black)
    public static Bitmap? Small(string id, bool day) => small.GetOrAdd(id + (id == "own" ? ownStamp : "") + day, _ =>
    {
        try
        {
            var f = id == "own" ? OwnFile(day, ownStamp) : FileOf(id, day);
            using var s = f != null ? File.OpenRead(f) : Setup.ThemeFiles.Open(Rel(id, day)); return s == null ? null : Bitmap.DecodeToWidth(s, 520, BitmapInterpolationMode.MediumQuality);
        }
        catch (Exception e) { Ui.Log("theme: small picture: " + e.Message); return null; }
    });

    /// a picture of the player's own, made to go behind words: cut to the screen's shape, softened, never brighter than a limit (dark look) or a
    /// pale mist of itself on paper (light look), and the program tinted as it is. PickTaken then uses it. False: it can't be read. Slow (about a second): not on the window's thread
    public static bool TakePicture(string file)
    {
        try
        {
            using var codec = SKCodec.Create(file); if (codec == null || codec.Info.Width < 64 || codec.Info.Height < 64) return false;
            var from = codec.EncodedOrigin; using var raw = SKBitmap.Decode(file); if (raw == null) return false;
            bool side = from is SKEncodedOrigin.RightTop or SKEncodedOrigin.LeftBottom or SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightBottom;
            double w = side ? raw.Height : raw.Width, h = side ? raw.Width : raw.Height, cw = Math.Min(w, h * 2.4), ch = Math.Min(h, w * 0.75), k = Math.Min(1, Math.Max(2560 / cw, 1440 / ch));
            int W = Math.Max(2, (int)(cw * k)), H = Math.Max(2, (int)(ch * k)); float soft = (float)(3.0 * W / 2560);
            using var bmp = new SKBitmap(new SKImageInfo(W, H, SKColorType.Bgra8888, SKAlphaType.Opaque));
            using (var cv = new SKCanvas(bmp)) using (var p = new SKPaint { FilterQuality = SKFilterQuality.High, ImageFilter = SKImageFilter.CreateBlur(soft, soft, SKShaderTileMode.Clamp) })
            {
                cv.Clear(SKColors.Black); cv.Translate(W / 2f, H / 2f);
                cv.RotateDegrees(from switch { SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom => 90, SKEncodedOrigin.LeftBottom or SKEncodedOrigin.LeftTop => 270, SKEncodedOrigin.BottomRight => 180, _ => 0 });
                float rw = (float)(raw.Width * k), rh = (float)(raw.Height * k); cv.DrawBitmap(raw, new SKRect(-rw / 2, -rh / 2, rw / 2, rh / 2), p);
            }
            var px = bmp.Bytes; int n = W * H; double sr = 0, sg = 0, sb = 0; var hist = new int[256];
            for (int i = 0; i < n; i++) { int o = i * 4; double b = px[o], g = px[o + 1], r = px[o + 2]; sr += r; sg += g; sb += b; hist[(int)(.30 * r + .59 * g + .11 * b)]++; }
            int At(double part) { double left = n * part; int v = 0; while (v < 255 && (left -= hist[v]) > 0) v++; return v; }
            double lo = At(.02), hi = Math.Max(lo + 40, At(.995));
            var mean = Color.FromRgb((byte)(sr / n), (byte)(sg / n), (byte)(sb / n)).ToHsl(); double sat = Math.Min(.36, mean.S * .8);
            // (dark: how bright a point may be; the light parts are pressed down, the dark ones stay as they are)
            var press = new double[256]; for (int i = 1; i < 256; i++) { double x = i * .85; press[i] = x / Math.Pow(1 + Math.Pow(x / 104, 2.2), 1 / 2.2) / i; }
            var night = new byte[px.Length]; var light = new byte[px.Length];
            Parallel.For(0, H, y =>
            {
                for (int o = y * W * 4, e = o + W * 4; o < e; o += 4)
                {
                    double b = px[o], g = px[o + 1], r = px[o + 2], l = .30 * r + .59 * g + .11 * b, m = press[(int)Math.Max(r, Math.Max(g, b))];
                    night[o] = (byte)(b * m); night[o + 1] = (byte)(g * m); night[o + 2] = (byte)(r * m); night[o + 3] = light[o + 3] = 255;
                    double t = Math.Pow(Math.Clamp((l - lo) / (hi - lo), 0, 1), .7), most = Math.Max(Math.Abs(r - l), Math.Max(Math.Abs(g - l), Math.Abs(b - l))), c = Math.Min(most, 60) / Math.Max(most, 24) * .42 * (1 - .35 * t), up = 212 + 36 * t;
                    light[o] = (byte)Math.Clamp(up + (b - l) * c, 0, 255); light[o + 1] = (byte)Math.Clamp(up + (g - l) * c, 0, 255); light[o + 2] = (byte)Math.Clamp(up + (r - l) * c, 0, 255);
                }
            });
            var stamp = DateTime.Now.ToString("yyMMddHHmmss", CultureInfo.InvariantCulture); Directory.CreateDirectory(Folder);
            foreach (var (day, data) in new[] { (false, night), (true, light) })
            {
                using var outB = new SKBitmap(bmp.Info); System.Runtime.InteropServices.Marshal.Copy(data, 0, outB.GetPixels(), data.Length);
                using var img = SKImage.FromBitmap(outB); using var jpg = img.Encode(SKEncodedImageFormat.Jpeg, 88); using var f = File.Create(OwnFile(day, stamp)); jpg.SaveTo(f);
            }
            taken = ((sat < .05 ? -1 : mean.H, sat), stamp);
            Ui.Log($"theme: own picture {raw.Width}x{raw.Height} -> {W}x{H}, tint {mean.H:0} {sat:0.00}"); return true;
        }
        catch (Exception e) { Ui.Log("theme: own picture: " + e.Message); return false; }
    }

    // ---------------- for what is not in this program (Windows: Menu.cs, MenuLooks.cs, Launch.ps1, Show-WhatsNew.ps1, uninstall.ps1)
    static readonly string[] Shared = { "FFB062", "FFC98C", "FFC27A", "F08A3E", "1B1208", "B85A0C", "D2711A", "F4F1EC", "B9B2A8", "4A443D", "FBEBDD", "111318", "0D0F13", "1A1D25", "16181E", "14161C", "141820", "15171D" };
    /// "n:FFB062=6CC4FF" dark, "d:..." light; "n:picture=<file>" ("none": no picture). No file: the desert
    static void WriteMap()
    {
        var f = Path.Combine(Folder, "theme-map.txt");
        var logo = Path.Combine(Folder, "theme-logo.png"); if (!On) { File.Delete(f); File.Delete(logo); return; }
        var l = new List<string>();
        foreach (var day in new[] { false, true })
        {
            var p = day ? "d:" : "n:"; foreach (var h in Shared) l.Add($"{p}{h}={Hex(Map(Color.Parse("#" + h), day))[1..]}");
            l.Add(p + "picture=" + (PictureFile(day) ?? "none"));
        }
        l.Add("logo=" + logo); var t = string.Join("\n", l) + "\n"; if (File.Exists(f) && File.Exists(logo) && File.ReadAllText(f) == t) return;
        using (var s = Avalonia.Platform.AssetLoader.Open(new Uri("avares://oasis-play/Setup/brand-night.webp"))) File.WriteAllBytes(logo, Png(s, b => Icon(b, false)));
        File.WriteAllText(f + ".new", t); File.Move(f + ".new", f, true);
    }
    /// at the games' start: the map as this version makes it (an update may change a theme's colours, Oasis Play may have moved)
    public static void Refresh() { try { if (On || File.Exists(Path.Combine(Folder, "theme-map.txt"))) WriteMap(); } catch (Exception e) { Ui.Log("theme: map: " + e.Message); } }

    /// test (oasis-play skin-check, OASIS_TEST_STORE): the words on what is behind them, in every theme and colour, dark and light.
    /// skin-check picture <file>: a picture of the player's own, taken as Settings takes it; skin-check pick <theme>: that theme
    public static int Check(string[] a0)
    {
        if (GameSetting.TestStore == null) { Console.WriteLine("OASIS_TEST_STORE first"); return 1; }
        if (a0.Length > 2 && a0[1] == "pick") { Pick(a0[2]); return 0; }
        if (a0.Length > 2 && a0[1] == "picture") { var sw = System.Diagnostics.Stopwatch.StartNew(); bool ok = TakePicture(a0[2]); if (ok) PickTaken(); Console.WriteLine($"{(ok ? "taken" : "refused")} {sw.ElapsedMilliseconds} ms, tint {own.hue:0} {own.sat:0.00}"); return ok ? 0 : 1; }
        int bad = 0; void See(string what, string fg, string bg, bool day, double min)
        {
            var f = Color.Parse("#" + fg); var b = Color.Parse("#" + bg); double was = Library.Theme.Contrast(f, b), now = Library.Theme.Contrast(Map(f, day), Map(b, day));
            if (now >= min || now >= was * .97) return; bad++; Console.WriteLine($"{Base.Id,-8}{(Accent == "" ? "-" : Accent),-9}{(day ? "light" : "dark"),-6}{what,-16}{now:0.0} (desert {was:0.0})");
        }
        foreach (var l in All) foreach (var a in Accents)
        {
            Pick(l.Id); PickAccent(a.hex);
            See("words", "F4F1EC", "111318", false, 12); See("words 2", "B9B2A8", "1A1D25", false, 6); See("accent words", "FFB062", "1A1D25", false, 6); See("ink on accent", "1B1208", "FFB062", false, 6); See("ink on deep", "1B1208", "F08A3E", false, 4.5);
            See("words", "1A1D25", "F4F1EC", true, 12); See("words 2", "4A443D", "F4F1EC", true, 7); See("accent words", "8A4207", "F4F1EC", true, 6); See("ring", "B85A0C", "F4F1EC", true, 3.5); See("ink on accent", "1B1208", "FFC27A", true, 6); See("ink on deep", "1B1208", "F08A3E", true, 4.5);
        }
        Pick("desert"); Console.WriteLine(bad == 0 ? "all read" : bad + " too faint"); return bad == 0 ? 0 : 1;
    }
}
