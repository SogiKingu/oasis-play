// Oasis Play's one design system: every screen (the games, a game's page, the top bar, the hint bars, Settings and its boxes, the
// in-app windows, the start card, the setup pages, the in-game menu) takes its sizes from here, so a word, a button or a bar is the same
// size everywhere. The numbers are design pixels of the agreed "ten" mockups (plexmango-mango-ten-*, make.py / ten.py CSS) drawn at
// 1920x1080; every screen multiplies them by the same unit (Ds.Unit): fixed on a PC's desktop (Desk: Mango's sizes), the window's
// height over 1160 on a ten-foot screen (a TV, Steam's Big Picture; a handheld over 1080).
// Weights as Mango: SemiBold (600) for titles and chosen things, Medium (500) for labels, Regular for reading text. English is Segoe UI
// Variable at those weights; Arabic is Vazirmatn (Oasis Sans), never thicker than Medium (App.cs Ui.OwnFonts).
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OasisPlay;

public static class Ds
{
    // ---------------- the unit: ONE rule for every screen
    // A PC's desktop (a window or full screen on a monitor, any size, any Windows scale): fixed logical sizes like a desktop app
    // (Mango at 1x times about 1.18 for Arabic: tabs 16.5, body 13.5, hints 13.5, top pills 37.5, Play 48), so a bigger window
    // shows more, never bigger words. Before 0.27 every screen grew with the window's height (height / 1160): on a 4K screen at 150%
    // the full screen was 1.24x, about twice Mango ("made for someone with weak eyesight").
    // A ten-foot screen (a TV picked in Settings > Look, Steam's Big Picture / Game Mode, a handheld's own screen): the whole design
    // grows with the height (height / 1160; a handheld or a small screen / 1080), read from the sofa.
    /// design units in the height of a ten-foot screen, and of a small window or a handheld's screen
    public const double Tall = 1160, Short = 1080;
    /// below this width (design px of the window) a screen counts as small: the 1080 unit and the compact top bar
    public const double SmallWidth = 1400;
    /// logical pixels per design pixel on a PC's desktop (the design numbers below are the mockups' 1920x1080 pixels)
    public const double Desk = 0.75;
    /// the screen is read from far away (set by the games window and Settings' own window: TenFootNow)
    public static bool TenFoot;
    /// how many pixels one design pixel is in a window this big (on a desktop never more than a 1080-high canvas needs: a small
    /// window keeps the whole layout in it)
    /// (times the player's own size, Scale, as far as the window has room for it)
    public static double Unit(double w, double h, bool handheld = false) => h <= 0 ? 1 : BaseUnit(w, h, handheld) * Math.Min(Scale, ScaleTop(w, h, handheld));
    /// the same without the player's own size (the panel that changes it stays as it is: SizePanel.cs)
    public static double Plain(double w, double h, bool handheld = false) => h <= 0 ? 1 : BaseUnit(w, h, handheld);
    static double BaseUnit(double w, double h, bool handheld) => TenFoot || handheld ? h / (w >= SmallWidth && !handheld ? Tall : Short) : Math.Min(Desk, h / Short);
    /// the design canvas of a window this big (its width and height in design pixels)
    public static (double w, double h) Canvas(double w, double h, bool handheld = false) { var u = Unit(w, h, handheld); return (w / u, h / u); }
    /// Settings > Look «Screen size»: auto (a TV only from Steam's Big Picture / Game Mode or on a handheld), desk, tv; the user's state folder
    public static string SizeFile => Path.Combine(Paths.UserState, "ui-size.txt");
    public static string SizeChoice { get { try { var t = File.ReadAllText(SizeFile).Trim(); return t is "desk" or "tv" ? t : "auto"; } catch { return "auto"; } } }
    public static void SaveSize(string v) { try { Directory.CreateDirectory(Paths.UserState); File.WriteAllText(SizeFile, v); } catch (Exception e) { Ui.Log("ui size: " + e.Message); } }
    // ---- Settings > Look «Bigger or smaller»: the player's own size of everything (1 = as designed), over the rule above; the user's state
    // folder. A TV across the room, or a TV used as the PC's screen, needs more than any rule can guess
    public const double ScaleMin = 0.7, ScaleMax = 2.5;
    /// the smallest canvas (design px) every screen still fits in: nothing grows past it
    const double RoomH = 772, RoomW = 1340;
    static double scale = -1;
    public static string ScaleFile => Path.Combine(Paths.UserState, "ui-scale.txt");
    public static double Scale
    {
        get
        {
            if (scale > 0) return scale;
            var t = App.Args.SkipWhile(a => a != "--ui-scale").Skip(1).FirstOrDefault(); try { t ??= File.ReadAllText(ScaleFile).Trim(); } catch { }   // (--ui-scale: pictures)
            return scale = int.TryParse(t, out var p) ? Math.Clamp(p / 100.0, ScaleMin, ScaleMax) : 1;
        }
    }
    public static void SaveScale(int percent) { scale = Math.Clamp(percent / 100.0, ScaleMin, ScaleMax); try { Directory.CreateDirectory(Paths.UserState); File.WriteAllText(ScaleFile, percent.ToString()); } catch (Exception e) { Ui.Log("ui scale: " + e.Message); } }
    /// shown now, not kept (while it is being picked)
    public static void TryScale(int percent) => scale = Math.Clamp(percent / 100.0, ScaleMin, ScaleMax);
    /// how big everything can get in a window this big, in percent (steps of 5)
    public static int TopPercent(double w, double h, bool handheld = false) => w < 10 || h < 10 ? (int)(ScaleMax * 100) : Math.Max(105, (int)Math.Floor(ScaleTop(w, h, handheld) * 20 + 0.01) * 5);
    /// the size now as the bar shows it: a step of 5, never past what this window has room for
    public static int NowPercent(int top) => Math.Clamp((int)Math.Round(Scale * 20) * 5, (int)Math.Round(ScaleMin * 100), top);
    /// how big everything can get in a window this big
    public static double ScaleTop(double w, double h, bool handheld = false) => h <= 0 ? 1 : Math.Clamp(Math.Min(h / RoomH, w / RoomW) / BaseUnit(w, h, handheld), 1, ScaleMax);
    /// the desktop unit with the player's size, for the small windows and boxes (each is made smaller again when its screen has no room)
    public static double DeskNow => Desk * Math.Min(Scale, 2);

    /// a ten-foot screen now: --tv / --desk (pictures), the player's choice, else Steam's Big Picture (SteamTenfoot) or Game Mode
    /// (gamescope, SteamDeck, SteamGamepadUI), or a handheld's own screen
    public static bool TenFootNow(bool handheld)
    {
        if (App.Args.Contains("--tv")) return true;
        if (App.Args.Contains("--desk")) return false;
        var c = SizeChoice; if (c != "auto") return c == "tv";
        static bool Env(string n) => Environment.GetEnvironmentVariable(n) is { Length: > 0 } v && v != "0";
        return handheld || Env("SteamTenfoot") || Env("SteamGamepadUI") || Env("SteamDeck") || Env("OASIS_TV")
            || (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("gamescope", StringComparison.OrdinalIgnoreCase);
    }

    /// nothing written under Caption (12 px on a desktop): every text under root that is smaller grows to it (the setup's pages were
    /// written with 13 and 14 before the one design system; a picture's own small marks, inside a Viewbox that shrinks, are left)
    public static void MinText(Avalonia.Controls.Control root)
    {
        foreach (var t in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(root).OfType<Avalonia.Controls.TextBlock>())
            if (t.FontSize < Caption - 0.01 && !Avalonia.VisualTree.VisualExtensions.GetVisualAncestors(t).TakeWhile(a => !ReferenceEquals(a, root)).Any(a => a is Avalonia.Controls.Viewbox)) t.FontSize = Caption;
    }

    // ---------------- the small screens (who's playing, a code, a question, the pad check, the update question...): drawn on a 1920 x 1080
    // stage. A ten-foot screen (a TV, Steam, a handheld) scales the whole stage to the screen; a PC's desktop shows it at the desktop's
    // fixed unit (Desk, like Settings and the games), the stage growing to the window's shape so the picture and the bar still fill it
    /// the small screens at the desktop's sizes now (not a TV, Steam or a handheld's own screen)
    public static bool DeskStage => !TenFootNow(false) && !MenuWindow.SmallScreen() && !(SizeChoice == "auto" && OnTv);
    /// a handheld on a TV (Handheld.OnTv), asked again every 10 seconds: its questions are read from the sofa
    static bool OnTv { get { if (DateTime.UtcNow > tvAt) { onTv = Handheld.OnTv(); tvAt = DateTime.UtcNow.AddSeconds(10); } return onTv; } }
    static bool onTv; static DateTime tvAt;
    /// a stage's bar and words: 1 on a desktop stage (the stage is already at Desk), else StageK
    public static double StageBarK(bool handheld, double stageH = 1080) => DeskStage ? 1 : StageK(handheld, stageH);
    /// the stage in its window: a desktop stage at the fixed unit (a grid made as big as the window in design pixels), else scaled whole
    public static Avalonia.Controls.Control Fit(Avalonia.Controls.Control stage)
    {
        if (!DeskStage) return new Avalonia.Controls.Viewbox { Stretch = Stretch.Uniform, Child = stage };
        stage.Width = stage.Height = double.NaN;
        return new DeskFit { Child = stage };
    }
    /// lays its child out at (its size / u) and draws it u times bigger, u = the desktop unit (smaller in a window under 1080 design px high)
    public sealed class DeskFit : Avalonia.Controls.Decorator
    {
        static double U(Avalonia.Size s) => Math.Max(0.2, Math.Min(DeskNow, Math.Min(s.Height / Short, s.Width / 1280)));
        protected override Avalonia.Size MeasureOverride(Avalonia.Size a)
        {
            var s = new Avalonia.Size(double.IsInfinity(a.Width) ? 1920 * Desk : a.Width, double.IsInfinity(a.Height) ? 1080 * Desk : a.Height);
            double u = U(s); Child?.Measure(new Avalonia.Size(s.Width / u, s.Height / u)); return s;
        }
        protected override Avalonia.Size ArrangeOverride(Avalonia.Size f)
        {
            if (Child is { } c)
            {
                double u = U(f); c.Arrange(new Avalonia.Rect(0, 0, f.Width / u, f.Height / u));
                c.RenderTransformOrigin = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Absolute); c.RenderTransform = new ScaleTransform(u, u);
            }
            return f;
        }
    }

    // ---------------- the focus ring: ONE look for what has the controller's or the keyboard's highlight on every screen (covers, tiles,
    // rows, pills, switches, tabs, the setup's tiles, a dialog's buttons): a sand line a little outside it with a soft glow; the mouse
    // over something: the same ring, lighter. Design px (times the screen's unit): 4 on a desktop (3 px), 5 on a ten-foot screen
    public static double RingW => TenFoot ? 5 : 4;
    /// how far outside the thing the ring sits (design px)
    public const double RingGap = 5;
    /// the ring's colour: the sand on the dark look, a deeper sand on the light one (3:1 or more against the paper)
    /// the accent for words in the light look
    public static Color AccTextDay => Skin.Parse("#8A4207");
    public static Color RingColor(bool day) => day ? Skin.Parse("#B85A0C") : Skin.Parse("#FFB062");
    /// the mouse over it: this much of the ring
    public const double RingHover = 0.45;
    /// the ring for a control (PadNav's highlight and the keyboard's focus): a border just outside it, the glow as a shadow
    public static Avalonia.Controls.Border RingBorder(double corner, bool day, double k = 1)
    {
        var c = RingColor(day); double w = RingW * k, gap = RingGap * k;
        return new Avalonia.Controls.Border
        {
            BorderBrush = new SolidColorBrush(c), BorderThickness = new Avalonia.Thickness(w), CornerRadius = new Avalonia.CornerRadius(corner + gap),
            Margin = new Avalonia.Thickness(-gap), IsHitTestVisible = false,
            BoxShadow = new BoxShadows(new BoxShadow { Blur = 14 * k, Spread = 1 * k, Color = Color.FromArgb(day ? (byte)0x55 : (byte)0x66, c.R, c.G, c.B) }),
        };
    }

    // ---------------- motion: one set of times and one easing for every screen (all of it off with Settings > Look «motion», and never on
    // a window's first frame)
    /// a small change (a focus ring moving, a switch, a card dropping, a view changing)
    public const double MsUi = 200;
    /// a quick one (a picture fading into the next, a hover)
    public const double MsFast = 160;
    /// a page coming in, a pill's shine running across it
    public const double MsPage = 320;
    /// ease out (fast, then slowing): k from 0 to 1
    public static double Ease(double k) { k = Math.Clamp(k, 0, 1); return 1 - Math.Pow(1 - k, 3); }
    static readonly System.Diagnostics.Stopwatch since = System.Diagnostics.Stopwatch.StartNew();
    /// motion now: the player's switch, and not in the program's first moment (nothing moves on the first frame)
    public static bool MotionNow => Library.LibraryView.Motion && since.ElapsedMilliseconds > 700 && !App.Args.Contains("--shot");

    // ---------------- the accent as the mockups draw a chosen thing (.acc, Play, a dialog's main button): sand, light to dark at 135
    // degrees, dark words on it. Every chosen tab, chip or pill and every main button of every screen uses these (dark and light looks)
    // (in the theme picked: Skin.cs)
    public static Color AccFrom => Skin.Parse("#FFC27A"); public static Color AccTo => Skin.Parse("#F08A3E"); public static Color AccInkColor => Skin.Parse("#1B1208");
    /// a line for the drawn screens. Unchangeable, and its brush too: Avalonia (11.2) follows a changeable pen on the drawing's side and never lets
    /// go of it while its brush lives. Ours live as long as the window and the pens were made again on every frame: 14 million of them, 1.6 GB,
    /// after some hours on the screen (0.32.0)
    public static IPen Pen(IBrush b, double w, IDashStyle? dash = null, PenLineCap lineCap = PenLineCap.Flat, PenLineJoin lineJoin = PenLineJoin.Miter) =>
        new Avalonia.Media.Immutable.ImmutablePen(b.ToImmutable(), w, dash == null ? null : new Avalonia.Media.Immutable.ImmutableDashStyle(dash.Dashes, dash.Offset), lineCap, lineJoin);

    // (kept until the theme or the look changes: the drawn screens ask for them on every frame)
    static (int skin, bool day) accOf = (-1, false); static IBrush? accGrad, accInk;
    static void AccReady() { if (accOf == (Skin.Version, Ui.Day)) return; accOf = (Skin.Version, Ui.Day); accInk = new SolidColorBrush(AccInkColor).ToImmutable(); accGrad = AccMade(); }
    public static IBrush AccGrad { get { AccReady(); return accGrad!; } }
    public static IBrush AccInk { get { AccReady(); return accInk!; } }
    static IBrush AccMade() => new LinearGradientBrush
    {
        StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative), EndPoint = new Avalonia.RelativePoint(1, 1, Avalonia.RelativeUnit.Relative),
        GradientStops = { new GradientStop(AccFrom, 0), new GradientStop(AccTo, 1) },
    }.ToImmutable();

    // ---------------- Oasis Play's wordmark (the palm in the O): light letters on the dark look, ink on the light one; kept per look,
    // drawn from its own big bitmap scaled down with high quality (sharp on 4K)
    public static Bitmap? Wordmark(bool day) => Skin.Wordmark(day);   // (in the theme's colours)
    /// the wordmark as a control this high (its own width), for the top bars made of controls (Settings' own window, the setup)
    public static Avalonia.Controls.Image? WordmarkImage(bool day, double h)
    {
        if (Wordmark(day) is not { } bmp) return null;
        var img = new Avalonia.Controls.Image { Source = bmp, Height = h, Width = h * bmp.Size.Width / bmp.Size.Height, Stretch = Stretch.Uniform, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        RenderOptions.SetBitmapInterpolationMode(img, BitmapInterpolationMode.HighQuality);
        return img;
    }
    /// a top bar's brand: the app's icon, the wordmark beside it, a small line under the wordmark (the version · the system). In Arabic
    /// the icon is at the right, the wordmark to its left (the wordmark itself always reads left to right)
    public static Avalonia.Controls.Control Brand(bool day, string line, IBrush ink2, double iconH = 44, double markH = 22)
    {
        var sp = new Avalonia.Controls.StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 12, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        try
        {
            var ic = new Avalonia.Controls.Image { Source = Skin.Brand(day), Width = iconH, Height = iconH };
            RenderOptions.SetBitmapInterpolationMode(ic, BitmapInterpolationMode.HighQuality);
            sp.Children.Add(new Avalonia.Controls.Border { CornerRadius = new Avalonia.CornerRadius(iconH * 0.23), ClipToBounds = true, Child = ic, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
        }
        catch { }
        var col = new Avalonia.Controls.StackPanel { VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Spacing = 4 };
        if (WordmarkImage(day, markH) is { } wm) { wm.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left; col.Children.Add(wm); }
        else col.Children.Add(new Avalonia.Controls.TextBlock { Text = "Oasis Play", FontSize = markH, FontWeight = Strong });
        if (line != "") col.Children.Add(new Avalonia.Controls.TextBlock { Text = line, FontSize = Caption, FontWeight = Medium, Foreground = ink2, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left });
        sp.Children.Add(col);
        return sp;
    }

    // ---------------- type ramp (px at 1920x1080)
    public const double Caption = 16;     // counts, paths, small tags (12 px on a desktop: nothing is written smaller)
    public const double Small = 17;       // the line under a name, notes, helper text
    public const double Body = 18;        // descriptions and paragraphs
    public const double Hint = 18;        // the words in the bottom bars
    public const double Button = 19;      // the words in pills, chips, page tabs and in-window buttons
    public const double Label = 20;       // a row's, a card's or a side item's name; a fact's value
    public const double Tab = 22;         // a game's name over its cover, a page's facts line
    // the top bar and the chips under it, at Mango's own size (1x: on a desktop 14 px tabs, 13 px search and pills, 12 px chips)
    public const double TopTab = 18.67;   // Games / Settings
    public const double TopText = 17.33;  // the search box, the views pill, full screen, the player's name
    public const double ChipText = 16;    // a list chip's name and count
    public const double BoxTitle = 24;    // a box's title, a window's title
    public const double PageTitle = 34;   // a page's title (Settings, a game's settings, a dialog's big line)
    public const double Hero = 52;        // the one big name of a screen (a game's page, the chosen system)
    public const double PlayText = 25;    // the words of the Play button
    public static readonly FontWeight Regular = FontWeight.Normal, Medium = FontWeight.Medium, Strong = FontWeight.SemiBold;
    public const double LineK = 1.55;     // a paragraph's line height over its size

    // ---------------- control heights
    public const double ChipH = 42;       // a small pill (a choice in a row, an action chip)
    public const double PillH = 48;       // a button pill (Settings' and the windows' buttons, a page's tabs)
    public const double TopPillH = 44;    // the top bar's pills and round buttons, the chips band
    public const double RoundH = 44;      // a round button with an icon (top bar)
    public const double ActionH = 64;     // the round buttons under a game (and a list row)
    public const double PlayH = 64;       // Play
    public const double RowH = 64;        // a row of a list (a game setting, a cheat, a menu line)
    public const double SwitchW = 58, SwitchH = 32;
    public const double TopBarH = 80;     // the top bar
    public const double HintBarH = 64;    // the bottom bar
    public const double KeyCap = 26;      // a controller button's picture or a key in the bottom bar
    public const double KeyCapInline = 22; // the same inside a button

    // ---------------- spacing, radii, padding, icons
    public const double S1 = 4, S2 = 8, S3 = 12, S4 = 16, S5 = 24, S6 = 32, S7 = 48;
    public const double Margin = 90;      // a full-screen page's side margin
    public const double RSmall = 10, RCard = 16, RBox = 18;   // (7.5, 12, 13.5 px on a desktop: no big rounded slabs)
    public const double BoxPadX = 26, BoxPadY = 22, BoxGap = 14;
    public const double IconS = 16, IconM = 18, IconL = 22;

    // ---------------- a white picture (the controller's buttons, the systems' logos) in one colour
    // (made from its pixels once and kept: an opacity mask drew nothing on some graphics cards, the user's NVIDIA among them, so the
    // bottom bars showed only the words with gaps where the buttons should be)
    static readonly Dictionary<(Bitmap, uint, bool), Bitmap?> tints = new();
    /// all: every pixel takes the colour (a wordmark drawn in a colour of its own), else coloured parts stay as they are
    public static Bitmap? Tint(Bitmap src, Color c, bool all = false)
    {
        var key = (src, c.ToUInt32(), all); if (tints.TryGetValue(key, out var b)) return b;
        try
        {
            var ps = src.PixelSize; int stride = ps.Width * 4; var px = new byte[stride * ps.Height];
            var mem = System.Runtime.InteropServices.Marshal.AllocHGlobal(px.Length);
            try { src.CopyPixels(new Avalonia.PixelRect(ps), mem, px.Length, stride); System.Runtime.InteropServices.Marshal.Copy(mem, px, 0, px.Length); }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(mem); }
            // (its alpha is kept and the grey parts take the colour; a coloured part stays as it is: the D-pad's red arm says which way.
            // The pixels come in the bitmap's own order, BGRA or RGBA: the colour test reads both the same way)
            bool rgba = src.Format is { } f && f == Avalonia.Platform.PixelFormat.Rgba8888;
            for (int i = 0; i < px.Length; i += 4)
            {
                int a0 = px[i + 3], r = px[i + (rgba ? 0 : 2)], g = px[i + 1], bl = px[i + (rgba ? 2 : 0)];
                if (!all && a0 > 40 && Math.Max(r, Math.Max(g, bl)) - Math.Min(r, Math.Min(g, bl)) > a0 * 0.35)
                { if (rgba) { px[i] = (byte)bl; px[i + 2] = (byte)r; } int ka = c.A; px[i] = (byte)(px[i] * ka / 255); px[i + 1] = (byte)(px[i + 1] * ka / 255); px[i + 2] = (byte)(px[i + 2] * ka / 255); px[i + 3] = (byte)(a0 * ka / 255); continue; }
                int a = a0 * c.A / 255; px[i] = (byte)(c.B * a / 255); px[i + 1] = (byte)(c.G * a / 255); px[i + 2] = (byte)(c.R * a / 255); px[i + 3] = (byte)a;
            }
            var wb = new WriteableBitmap(ps, src.Dpi, Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
            using (var fb = wb.Lock()) System.Runtime.InteropServices.Marshal.Copy(px, 0, fb.Address, px.Length);
            b = wb;
        }
        catch (Exception e) { Ui.Log("tint: " + e.Message); b = null; }
        if (tints.Count > 400) tints.Clear();
        return tints[key] = b;
    }
    // ---------------- the bottom bar of a window drawn on a 1920 x 1080 stage (the questions, who's playing, the pad check, the in-game menu):
    // the games' own bar (LibraryView.HelpBar) at the same size, colours and place: the buttons' pictures in the text colour, the words in
    // the second text colour, all at the end side (the left in Arabic), the first item nearest the start
    /// the stage's scale for design pixels: the window's height over 1160 on a PC or TV screen, over 1080 on a handheld's own screen
    /// stageH: the stage's own height (1080, or the menu's small 832.5)
    public static double StageK(bool handheld, double stageH = 1080) => stageH / (handheld ? Short : Tall);
    // ---------------- the keyboard or the controller: the hints follow what was used last (the games window's bar: LibraryWindow.SetHelp)
    /// the keyboard or the mouse was used last (true), or the controller: every line of Keys shows its keys or its buttons. The games window
    /// sets it (KeysUsed), so do the questions before a game (Pickers.cs); a line on the screen follows at once (KeyModeChanged)
    public static bool KeyMode { get; private set; }
    public static event Action? KeyModeChanged;
    /// a window of its own (not the games window): the keyboard used in it, or no controller there at all: the keys' names from then on
    public static void KeysFollow(Avalonia.Controls.Window w)
    {
        if (!Pads.Ok || Pads.List.Count == 0) SetKeyMode(true);
        w.AddHandler(Avalonia.Input.InputElement.KeyDownEvent, (_, _) => SetKeyMode(true), Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }
    public static void SetKeyMode(bool keys) { if (KeyMode == keys) return; KeyMode = keys; KeyModeChanged?.Invoke(); }
    /// a line of controller marks as the keyboard's keys, as the games' bar has them: ✕ Enter, ○ Esc, □ Space, △ F and the arrows
    /// (a mark with no key of its own, L1 R1 ☰ ▣, stays the controller's picture; a line with its own keys passes them to Keys)
    public static string KeysOf(string text)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in text)
            sb.Append(c switch { '✕' => "[Enter]", '○' => "[Esc]", '□' => "[Space]", '△' => "[F]", '◀' => "[←]", '▶' => "[→]", '⇧' => "[↑]", '⇩' => "[↓]", _ => c.ToString() });
        return sb.ToString();
    }
    /// one row of "✕ word      ◀ ▶ word      ○ word" (items 3 spaces or more apart; the button marks of Prompts at an item's start, or keys
    /// "[Enter] word"). With the keyboard used last (KeyMode): keys instead (keys: this line's own, else KeysOf), and it changes with it.
    public static Avalonia.Controls.StackPanel Keys(string text, IBrush ink, IBrush ink2, bool rtl, double k, string? keys = null)
    {
        var row = new Avalonia.Controls.StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 34 * k, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            FlowDirection = rtl ? Avalonia.Media.FlowDirection.RightToLeft : Avalonia.Media.FlowDirection.LeftToRight };
        bool filled = false;
        void Fill()
        {
            row.Children.Clear(); filled = KeyMode;
            var line = KeyMode ? keys ?? KeysOf(text) : text;
            foreach (var item in System.Text.RegularExpressions.Regex.Split(line.Trim(), @"\s{3,}"))
            {
                var one = new Avalonia.Controls.StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = Hint * k * 0.3, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Background = Brushes.Transparent };
                var caps = new List<(Avalonia.Controls.Control cap, string key)>();
                int at = 0; var tint = ColorOf(ink);
                while (at < item.Length && (item[at] is ' ' or '[' || Prompts.NameOf(item[at]) != null))
                {
                    if (item[at] == '[' && item.IndexOf(']', at) is var end and > 0)   // (a key: its name in a key's outline, as the games' bar draws it)
                    {
                        one.Children.Add(new Avalonia.Controls.Border { MinWidth = KeyCap * k, Height = KeyCap * k, CornerRadius = new Avalonia.CornerRadius(KeyCap * k * 0.26), Padding = new Avalonia.Thickness(Hint * k * 0.45, 0),
                            Background = new SolidColorBrush(Color.FromArgb(15, tint.R, tint.G, tint.B)), BorderBrush = new SolidColorBrush(Color.FromArgb(71, tint.R, tint.G, tint.B)), BorderThickness = new Avalonia.Thickness(Math.Max(1, k)), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                            Child = new Avalonia.Controls.TextBlock { Text = item[(at + 1)..end], FontSize = Math.Max(Hint * k * 0.74, Math.Min(12, Hint * k * 0.9)), FontWeight = Medium, Foreground = ink, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, FlowDirection = Avalonia.Media.FlowDirection.LeftToRight } });
                        caps.Add((one.Children[^1], item[(at + 1)..end])); at = end + 1; continue;
                    }
                    if (item[at] == '[') break;
                    if (item[at] != ' ' && Prompts.Get(Prompts.NameOf(item[at])!) is { } bmp) one.Children.Add(new Avalonia.Controls.Image { Source = Tint(bmp, tint) ?? bmp, Width = KeyCap * k, Height = KeyCap * k, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
                    at++;
                }
                var word = item[at..].Trim();
                if (word != "") one.Children.Add(new Avalonia.Controls.TextBlock { Text = word, FontSize = Hint * k, FontWeight = Medium, Foreground = ink2, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, Margin = new Avalonia.Thickness(Hint * k * 0.2, 0, 0, 0) });
                // (the mouse: a click on it does what its key does; two keys, "[←] [→]": each its own. Before, "[Esc] رجوع" was only words)
                if (caps.Count == 1) KeyButton(one, caps[0].key, one.Children[^1] as Avalonia.Controls.TextBlock, ink, ink2); else foreach (var (cap, key) in caps) KeyButton(cap, key, null, ink, ink2);
                if (one.Children.Count > 0) row.Children.Add(one);
            }
        }
        Fill();
        void Changed() => Avalonia.Threading.Dispatcher.UIThread.Post(Fill);
        row.AttachedToVisualTree += (_, _) => { KeyModeChanged += Changed; if (filled != KeyMode) Fill(); };   // (it changed between the line's making and the window's opening)
        row.DetachedFromVisualTree += (_, _) => KeyModeChanged -= Changed;
        return row;
    }
    static Avalonia.Input.Key KeyNamed(string s) => s switch
    {
        "Enter" => Avalonia.Input.Key.Enter, "Esc" => Avalonia.Input.Key.Escape, "Backspace" => Avalonia.Input.Key.Back, "Space" => Avalonia.Input.Key.Space, "Tab" => Avalonia.Input.Key.Tab,
        "←" => Avalonia.Input.Key.Left, "→" => Avalonia.Input.Key.Right, "↑" => Avalonia.Input.Key.Up, "↓" => Avalonia.Input.Key.Down,
        _ => s.Length is 1 or 2 && char.IsAsciiLetterUpper(s[0]) && Enum.TryParse<Avalonia.Input.Key>(s, out var k) ? k : Avalonia.Input.Key.None
    };
    static void KeyButton(Avalonia.Controls.Control c, string name, Avalonia.Controls.TextBlock? word, IBrush ink, IBrush ink2)
    {
        bool ctrl = name.StartsWith("Ctrl+"); var key = KeyNamed(ctrl ? name[5..] : name); if (key == Avalonia.Input.Key.None) return;
        c.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
        if (word != null) { c.PointerEntered += (_, _) => word.Foreground = ink; c.PointerExited += (_, _) => word.Foreground = ink2; }
        c.PointerPressed += (_, e) => { if (!e.GetCurrentPoint(c).Properties.IsLeftButtonPressed) return; e.Handled = true; MouseMoved.SendKey(c, key, ctrl ? Avalonia.Input.KeyModifiers.Control : Avalonia.Input.KeyModifiers.None); };
    }
    /// the bar: HintBarH high (times k) over the whole width, a hairline on top, the keys at the end side; note: a word at the start side
    public static Avalonia.Controls.Control Bar(string keys, bool rtl, IBrush ink, IBrush ink2, IBrush bg, IBrush line, double k, Avalonia.Controls.Control? note = null)
    {
        var g = new Avalonia.Controls.Grid { Height = HintBarH * k, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom, FlowDirection = Avalonia.Media.FlowDirection.LeftToRight, Background = bg };
        g.Children.Add(new Avalonia.Controls.Border { Height = Math.Max(1, k), Background = line, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top });
        var kr = Keys(keys, ink, ink2, rtl, k); kr.HorizontalAlignment = rtl ? Avalonia.Layout.HorizontalAlignment.Left : Avalonia.Layout.HorizontalAlignment.Right; kr.Margin = new Avalonia.Thickness(40 * k, 0);
        g.Children.Add(kr);
        if (note != null) { note.HorizontalAlignment = rtl ? Avalonia.Layout.HorizontalAlignment.Right : Avalonia.Layout.HorizontalAlignment.Left; note.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center; note.Margin = new Avalonia.Thickness(40 * k, 0); g.Children.Add(note); }
        return g;
    }

    /// the colour of a plain brush (a picture tinted with it), else white
    public static Color ColorOf(IBrush? b) => b is ISolidColorBrush s ? Color.FromArgb((byte)(s.Color.A * s.Opacity), s.Color.R, s.Color.G, s.Color.B) : Colors.White;
    /// a white picture as a control in one colour (in place of a Border with an opacity mask)
    public static Avalonia.Controls.Control TintedImage(Bitmap bmp, IBrush brush, double w, double h)
        => new Avalonia.Controls.Image { Source = Tint(bmp, ColorOf(brush)) ?? bmp, Width = w, Height = h, Stretch = Stretch.Uniform, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
}
