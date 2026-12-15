// Oasis Play's one design system: every screen (the games, a game's page, the top bar, the hint bars, Settings and its boxes, the
// in-app windows, the start card, the setup pages, the in-game menu) takes its sizes from here, so a word, a button or a bar is the same
// size everywhere. The numbers are design pixels of the agreed "ten" mockups (plexmango-mango-ten-*, make.py / ten.py CSS) drawn at
// 1920x1080; every screen multiplies them by the same unit (Ds.Unit): the window's height over 1160 on a PC or TV screen ("medium
// leaning small", the size of the first redesign's games row), over 1080 on a small window or a handheld's own screen.
// Weights as Mango: SemiBold (600) for titles and chosen things, Medium (500) for labels, Regular for reading text. English is Segoe UI
// Variable at those weights; Arabic is IBM Plex Sans Arabic, never thicker than Medium (App.cs Ui.PlexFonts).
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OasisPlay;

public static class Ds
{
    // ---------------- the unit
    /// design units in the height of a PC or TV screen, and of a small window or a handheld's screen
    public const double Tall = 1160, Short = 1080;
    /// below this width (design px of the window) a screen counts as small: the 1080 unit and the compact top bar
    public const double SmallWidth = 1400;
    /// how many pixels one design pixel is in a window this big
    public static double Unit(double w, double h, bool handheld = false) => h <= 0 ? 1 : h / (w >= SmallWidth && !handheld ? Tall : Short);
    /// the design canvas of a window this big (its width and height in design pixels)
    public static (double w, double h) Canvas(double w, double h, bool handheld = false) { var u = Unit(w, h, handheld); return (w / u, h / u); }

    // ---------------- type ramp (px at 1920x1080)
    public const double Caption = 15;     // counts, paths, small tags
    public const double Small = 17;       // the line under a name, notes, helper text
    public const double Body = 18;        // descriptions and paragraphs
    public const double Hint = 19;        // the words in the bottom bars
    public const double Button = 19;      // the words in pills, chips, page tabs and in-window buttons
    public const double Label = 20;       // a row's, a card's or a side item's name; a fact's value
    public const double Tab = 22;         // the top bar's Games / Settings and its pills
    public const double BoxTitle = 24;    // a box's title, a window's title
    public const double PageTitle = 34;   // a page's title (Settings, a game's settings, a dialog's big line)
    public const double Hero = 52;        // the one big name of a screen (a game's page, the chosen system)
    public const double PlayText = 28;    // the words of the Play button
    public static readonly FontWeight Regular = FontWeight.Normal, Medium = FontWeight.Medium, Strong = FontWeight.SemiBold;
    public const double LineK = 1.55;     // a paragraph's line height over its size

    // ---------------- control heights
    public const double ChipH = 42;       // a small pill (a choice in a row, an action chip)
    public const double PillH = 48;       // a button pill (Settings' and the windows' buttons, a page's tabs)
    public const double TopPillH = 54;    // the top bar's pills and round buttons, the chips band
    public const double RoundH = 54;      // a round button with an icon (top bar)
    public const double ActionH = 64;     // the round buttons under a game (and a list row)
    public const double PlayH = 72;       // Play
    public const double RowH = 64;        // a row of a list (a game setting, a cheat, a menu line)
    public const double SwitchW = 58, SwitchH = 32;
    public const double TopBarH = 100;    // the top bar
    public const double HintBarH = 64;    // the bottom bar
    public const double KeyCap = 26;      // a controller button's picture or a key in the bottom bar
    public const double KeyCapInline = 22; // the same inside a button

    // ---------------- spacing, radii, padding, icons
    public const double S1 = 4, S2 = 8, S3 = 12, S4 = 16, S5 = 24, S6 = 32, S7 = 48;
    public const double Margin = 90;      // a full-screen page's side margin
    public const double RSmall = 10, RCard = 14, RBox = 20;
    public const double BoxPadX = 26, BoxPadY = 22, BoxGap = 14;
    public const double IconS = 16, IconM = 18, IconL = 22;

    // ---------------- a white picture (the controller's buttons, the systems' logos) in one colour
    // (made from its pixels once and kept: an opacity mask drew nothing on some graphics cards, the user's NVIDIA among them, so the
    // bottom bars showed only the words with gaps where the buttons should be)
    static readonly Dictionary<(Bitmap, uint), Bitmap?> tints = new();
    public static Bitmap? Tint(Bitmap src, Color c)
    {
        var key = (src, c.ToUInt32()); if (tints.TryGetValue(key, out var b)) return b;
        try
        {
            var ps = src.PixelSize; int stride = ps.Width * 4; var px = new byte[stride * ps.Height];
            var mem = System.Runtime.InteropServices.Marshal.AllocHGlobal(px.Length);
            try { src.CopyPixels(new Avalonia.PixelRect(ps), mem, px.Length, stride); System.Runtime.InteropServices.Marshal.Copy(mem, px, 0, px.Length); }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(mem); }
            for (int i = 0; i < px.Length; i += 4)   // (only its alpha is kept: the 4th byte in BGRA and RGBA alike; written BGRA, premultiplied)
            { int a = px[i + 3] * c.A / 255; px[i] = (byte)(c.B * a / 255); px[i + 1] = (byte)(c.G * a / 255); px[i + 2] = (byte)(c.R * a / 255); px[i + 3] = (byte)a; }
            var wb = new WriteableBitmap(ps, src.Dpi, Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
            using (var fb = wb.Lock()) System.Runtime.InteropServices.Marshal.Copy(px, 0, fb.Address, px.Length);
            b = wb;
        }
        catch (Exception e) { Ui.Log("tint: " + e.Message); b = null; }
        if (tints.Count > 400) tints.Clear();
        return tints[key] = b;
    }
    /// the colour of a plain brush (a picture tinted with it), else white
    public static Color ColorOf(IBrush? b) => b is ISolidColorBrush s ? Color.FromArgb((byte)(s.Color.A * s.Opacity), s.Color.R, s.Color.G, s.Color.B) : Colors.White;
    /// a white picture as a control in one colour (in place of a Border with an opacity mask)
    public static Avalonia.Controls.Control TintedImage(Bitmap bmp, IBrush brush, double w, double h)
        => new Avalonia.Controls.Image { Source = Tint(bmp, ColorOf(brush)) ?? bmp, Width = w, Height = h, Stretch = Stretch.Uniform, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
}
