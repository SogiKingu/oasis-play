// Before a game, in a window of its own over what is on the screen (Linux's launcher, Windows' questions over the games window):
//   "Which version?"  when "<game> - AR" (translated) or "<game> - Mod" (modded), or the same game from another region, sits next to the game
//   "Who's playing?"  with 2 or more pads: each player presses a button in turn, ✕ / ☰ plays, ○ undoes (with nobody in: back, nothing starts)
//   a question (a missing BIOS, play time, online), "Who are you?" and a player's code
// Since 0.27 every one of them is the games window's «مين يلعب؟» card (Library/LibraryWho.cs WhoLook): one card in the middle in the
// dark or the light look, its title, its rows or circles, the buttons' pictures in one line and pills for the mouse, over the screen
// dimmed (a window that cannot see through: the desert of the games and Settings behind it, not the old moon picture). ○ / Esc / the
// «رجوع» pill / a click outside the card go back on every one of them (the code: ☰, as ○ is one of its buttons).
// Laid out on a 1920 x 1080 stage (Ds.Fit): a PC's desktop at the desktop's fixed sizes, a TV, Steam or a handheld scaled to the screen.
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using WhoLook = OasisPlay.Library.WhoLook;

namespace OasisPlay;

public static class Pickers
{
    static WhoLook L = new(false);
    static bool Rtl => !Lang.En;
    static bool DayNow() { try { return Library.Theme.DayLook(); } catch { return false; } }

    static Window Screen()
    {
        L = new WhoLook(DayNow());
        var w = new Window { Background = Brushes.Transparent, TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent }, FontFamily = Ui.Font, SystemDecorations = SystemDecorations.None, WindowState = WindowState.FullScreen, Topmost = true, CanResize = false, Title = "Oasis Play" };
        // no pointer in the middle of the screen until the mouse moves (a controller is the usual way here)
        w.Cursor = new Cursor(StandardCursorType.None);
        w.PointerMoved += (_, _) => { if (w.Cursor?.ToString() != "Arrow") w.Cursor = new Cursor(StandardCursorType.Arrow); };
        // the hints in the keys of what was used last, as the games' bar (Ds.KeyMode; on Windows the games window's own choice to start
        // with, as these questions are in its program): the keyboard or the mouse moved on purpose, or the controller (PadPoll)
        if (!Pads.Ok || Pads.List.Count == 0) Ds.SetKeyMode(true);   // (no controller: the keys from the start)
        Point? was = null;
        w.PointerMoved += (_, e) => { var p = e.GetPosition(w); if (was is { } o && Math.Abs(p.X - o.X) + Math.Abs(p.Y - o.Y) >= 3) Ds.SetKeyMode(true); was = p; };   // (the first: the window appearing under the pointer)
        w.AddHandler(InputElement.PointerPressedEvent, (_, _) => Ds.SetKeyMode(true), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        w.AddHandler(InputElement.KeyDownEvent, (_, _) => Ds.SetKeyMode(true), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        // no see-through window (no compositor), or a picture: the desert of the games and Settings behind the card
        w.Opened += (_, _) => { if ((w.ActualTransparencyLevel == WindowTransparencyLevel.None || Shot.Off) && Art() is { } bg) w.Background = new ImageBrush(bg) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Bottom }; };
        Displays.Aim(w); Shot.Away(w);   // (--offscreen: a picture outside the screen)
        return w;
    }
    /// the controllers read once (a question's timer): a press shows the controller's buttons again (Ds.KeyMode)
    static int PadPoll() { int hit = Pads.Poll(); if (hit >= 0) Ds.SetKeyMode(false); return hit; }
    static readonly Dictionary<bool, Bitmap?> art = new();
    static Bitmap? Art()
    {
        bool day = L.Day; if (art.TryGetValue(day, out var b)) return b;
        try { b = new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri($"avares://oasis-play/Setup/pics/{(day ? "background-day.jpg" : "background-desert.jpg")}"))); } catch { b = null; }
        return art[day] = b;
    }
    /// the card in the middle of the window over the screen dimmed (a click outside it: away)
    static void Put(Window w, Border card, Action away)
    {
        var stage = new Grid { Width = 1920, Height = 1080 };
        card.HorizontalAlignment = HorizontalAlignment.Center; card.VerticalAlignment = VerticalAlignment.Center;
        stage.Children.Add(card);
        var scrim = L.Scrim(); scrim.PointerPressed += (_, e) => { e.Handled = true; away(); };
        card.PointerPressed += (_, e) => e.Handled = true;   // (a click on the card itself is not outside)
        w.Content = new Grid { Children = { scrim, new Border { Child = Ds.Fit(stage), IsHitTestVisible = true } } };
        stage.PointerPressed += (_, e) => { if (!e.Handled) { e.Handled = true; away(); } };
    }
    /// a row to choose (the rows of Settings' lists): glass, the chosen one with the sand ring
    static Border Row(string en, string ar) => new()
    {
        Height = Ds.RowH, CornerRadius = new CornerRadius(Ds.RCard), Padding = new Thickness(22, 0), Margin = new Thickness(0, 0, 0, Ds.S2), Cursor = new Cursor(StandardCursorType.Hand),
        Child = new TextBlock { Text = Lang.Tr(ar, en), FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = L.Text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis },
    };
    static void Mark(Border row, bool on)
    {
        row.Background = on ? L.SandFill : L.Glass;
        row.BorderBrush = on ? L.Sand : L.Line; row.BorderThickness = new Thickness(on ? 2 : 1);
    }
    /// the mouse on a picker's rows: pointing selects one, a click chooses it
    static void Mouse(List<Border> rows, Action<int> point, Action<int> click)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            int k = i;
            MouseMoved.Over(rows[k], () => point(k));
            rows[k].PointerPressed += (_, e) => { e.Handled = true; click(k); };
        }
    }

    // ---------------- a short notice at the top of the screen over the game, not taking the focus (e.g. play time almost over)
    /// (the window, to close it before its time: IdlePads)
    public static Window? Notice(string en, string ar, int ms, Battery? batt = null)
    {
        try { return Panel(en, ar, ms, batt); }
        catch (Exception x) { Ui.Log("notice: " + x.Message); return null; }
    }
    /// the card's look as a rounded panel at the top (a low battery: the badge at the start side)
    static Window Panel(string en, string ar, int ms, Battery? batt)
    {
        var look = new WhoLook(DayNow());
        var w = new Window { Background = Brushes.Transparent, TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent }, FontFamily = Ui.Font, SystemDecorations = SystemDecorations.None, Topmost = true, CanResize = false, ShowActivated = false, ShowInTaskbar = false, Title = "Oasis Play",
            SizeToContent = SizeToContent.Manual, WindowStartupLocation = WindowStartupLocation.Manual };
        var on = Displays.Screen(w); var s = on?.Area ?? new PixelRect(0, 0, 1920, 1080); double sc = on?.Scale ?? 1, k = s.Height / sc / 1080;   // (the same part of every screen)
        w.Height = 81 * k;
        var t = new TextBlock { FontFamily = Ui.Font, Text = Rtl ? ar : en, FontSize = 25 * k, FontWeight = Ds.Medium, Foreground = look.Text, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Start, FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        Control inner = t;
        if (batt != null)
        {
            var badge = BattBadge.Make(batt, 40 * k); var g = new Grid { ColumnDefinitions = new ColumnDefinitions(Rtl ? "*,Auto" : "Auto,*"), FlowDirection = FlowDirection.LeftToRight };
            Grid.SetColumn(badge, Rtl ? 1 : 0); Grid.SetColumn(t, Rtl ? 0 : 1); t.Margin = new Thickness(Rtl ? 0 : 28 * k, 0, Rtl ? 28 * k : 0, 0); g.Children.Add(badge); g.Children.Add(t); inner = g;
        }
        else t.HorizontalAlignment = HorizontalAlignment.Center;
        // as wide as its words need (a long Arabic line that did not fit showed nothing but "…"); wider than the screen: smaller words
        double most = s.Width / sc * 0.94, pad = 58 * k;
        double Need() { inner.InvalidateMeasure(); inner.Measure(Size.Infinity); return Math.Ceiling(inner.DesiredSize.Width) + pad + 2; }
        double need = Need(); if (need > most) { t.FontSize *= (most - pad) / (need - pad) * 0.98; need = Need(); }
        w.Width = Math.Min(Math.Max(806 * k, need), most);
        w.Content = new Border { Background = look.CardBg, BorderBrush = look.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Ds.RBox * k * 1.2), Padding = new Thickness(28 * k, 0), Child = inner };
        w.Position = new PixelPoint(s.X + (int)((s.Width - w.Width * sc) / 2), s.Y + (int)(s.Height * 0.04));
        if (OperatingSystem.IsLinux()) OverGame(w);
        w.Show(); DispatcherTimer.RunOnce(() => w.Close(), TimeSpan.FromMilliseconds(ms)); Test(w, "notice"); return w;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct XAttrs { public nuint BackPixmap, BackPixel, BorderPixmap, BorderPixel; public int BitGravity, WinGravity, BackingStore; public nuint BackingPlanes, BackingPixel; public int SaveUnder; public nint EventMask, DoNotPropagate; public int OverrideRedirect; public nuint Colormap, Cursor; }
    [DllImport("libX11.so.6")] static extern IntPtr XOpenDisplay(IntPtr name);
    [DllImport("libX11.so.6")] static extern int XCloseDisplay(IntPtr d);
    [DllImport("libX11.so.6")] static extern int XChangeWindowAttributes(IntPtr d, nuint w, nuint mask, ref XAttrs a);
    /// Steam's Game Mode (gamescope) shows one window, blown up to the whole screen: the notice took the game's place, only a piece of it to be
    /// seen. As a pop-up (override-redirect, set before it shows) it is drawn over the game, in its own size and place (Steam Deck, 2026-12-22).
    /// On a desktop (KDE) it took the front from the game, and the taskbar came up over it until the notice went: a pop-up never does
    static void OverGame(Window w)
    {
        try
        {
            if (w.TryGetPlatformHandle() is not { Handle: not 0 } h) return;
            var d = XOpenDisplay(IntPtr.Zero); if (d == IntPtr.Zero) return;
            var a = new XAttrs { OverrideRedirect = 1 }; XChangeWindowAttributes(d, (nuint)h.Handle, 1 << 9 /* CWOverrideRedirect */, ref a); XCloseDisplay(d);
        }
        catch (Exception x) { Ui.Log("notice over the game: " + x.Message); }
    }

    // ---------------- which version
    /// the other versions of a game next to it: (file, English, Arabic), the game itself first
    public static List<(string file, string en, string ar)> Versions(string rom)
    {
        // the same game from other regions (Setup/Regions.cs: ES-DE shows one of them): a row each, this one first
        var l = Setup.Regions.Copies(rom, Setup.Regions.Exts(rom)); if (l.Count == 0) l.Add((rom, "Original", "الأصلية"));
        var dir = Path.GetDirectoryName(rom)!; var name = Path.GetFileNameWithoutExtension(rom);
        foreach (var (suffix, en, ar) in new[] { (" - AR", "Translated", "مترجمة"), (" - Mod", "Modded", "معدّلة") })
            foreach (var x in new[] { ".m3u", ".cue", Path.GetExtension(rom), ".chd", ".iso", ".pbp" })   // a .cue first: its .bin may sit next to an older copy
            { var q = Path.Combine(dir, name + suffix + x); if (File.Exists(q)) { l.Add((q, en, ar)); break; } }
        return l;
    }
    /// a choice on the controller (titled "Which version?" unless another title is given: "Online", play time). done(-1): back
    public static void PickVersion(List<(string file, string en, string ar)> v, Action<int> done, string titleEn = "Which version?", string titleAr = "أي نسخة؟", (string ar, string en) note = default)
    {
        var w = Screen(); int sel = 0; bool closed = false;
        var sp = new StackPanel { Spacing = Ds.S3 }; L.Head(sp, Lang.Tr(titleAr, titleEn), Lang.Tr(note.ar ?? "", note.en ?? ""));
        var body = new StackPanel { Margin = new Thickness(0, Ds.S3, 0, 0) }; var rows = new List<Border>();
        foreach (var (_, en, ar) in v) { var b = Row(en, ar); rows.Add(b); body.Children.Add(b); }
        sp.Children.Add(new ScrollViewer { Content = body, MaxHeight = 7 * (Ds.RowH + Ds.S2), VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden });
        sp.Children.Add(L.Keys(Lang.Tr("✕ اختر      ○ رجوع", "✕ Select      ○ Back")));
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(int r) { if (closed) return; closed = true; t.Stop(); w.Close(); Ui.Log("version picker: " + (r < 0 ? "back" : v[r].en)); done(r); }
        sp.Children.Add(L.Pills(L.Pill(Lang.Tr("رجوع", "Back"), false, () => Finish(-1))));
        Put(w, L.Card(sp), () => Finish(-1));
        void Paint() { for (int i = 0; i < rows.Count; i++) Mark(rows[i], i == sel); rows[sel].BringIntoView(); }
        Paint();
        t.Tick += (_, _) =>
        {
            int hit = PadPoll(); if (hit < 0) return; int btn = hit % 100;
            if (btn is Pads.Up) { sel = (sel + rows.Count - 1) % rows.Count; Paint(); }
            else if (btn is Pads.Down) { sel = (sel + 1) % rows.Count; Paint(); }
            else if (btn is Pads.South or Pads.Start) Finish(sel);
            else if (btn is Pads.East) Finish(-1);
        };
        w.KeyDown += (_, e) => { if (e.Key == Key.Up) { sel = (sel + rows.Count - 1) % rows.Count; Paint(); } else if (e.Key == Key.Down) { sel = (sel + 1) % rows.Count; Paint(); } else if (e.Key is Key.Enter or Key.Space) Finish(sel); else if (e.Key is Key.Escape or Key.Back) Finish(-1); };
        Mouse(rows, i => { sel = i; Paint(); }, Finish);
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); Shot.Activate(w);
        Test(w, "version");
    }

    /// a question before a game starts (e.g. its BIOS is missing): what it is about under the title, the choices, the chosen one's hint
    /// under them. done gets the choice, or -1 for ○ (back).
    public static void Ask(string titleEn, string titleAr, string infoEn, string infoAr, (string en, string ar, string hintEn, string hintAr)[] opts, Action<int> done, Action<Action>? closer = null, Func<string>? live = null)
    {
        var w = Screen(); int sel = 0; bool closed = false; TextBlock? said = null;
        var sp = new StackPanel { Spacing = Ds.S3 }; L.Head(sp, Lang.Tr(titleAr, titleEn), "");
        var info = Rtl && infoAr != "" ? infoAr : infoEn;
        if (info != "") { var it = L.Tx(info, Ds.Small, L.Text2, Ds.Medium); it.Margin = new Thickness(0, 0, 0, Ds.S2); sp.Children.Add(it); said = it; }
        var body = new StackPanel(); var rows = new List<Border>();
        foreach (var o in opts) { var b = Row(o.en, o.ar); rows.Add(b); body.Children.Add(b); }
        sp.Children.Add(body);
        var hint = L.Tx("", Ds.Caption, L.Text2, Ds.Medium, true); hint.MinHeight = opts.Any(o => o.hintEn != "") ? 22 : 0; sp.Children.Add(hint);
        sp.Children.Add(L.Keys(Lang.Tr("✕ اختر      ○ رجوع", "✕ Select      ○ Back")));
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(int r) { if (closed) return; closed = true; t.Stop(); w.Close(); Ui.Log($"ask ({titleEn}): " + (r < 0 ? "back" : opts[r].en)); done(r); }
        closer?.Invoke(() => { if (closed) return; closed = true; t.Stop(); w.Close(); });   // (closed from outside, with no answer: Busy)
        sp.Children.Add(L.Pills(L.Pill(Lang.Tr("رجوع", "Back"), false, () => Finish(-1))));
        Put(w, L.Card(sp, 760), () => Finish(-1));
        void Paint() { for (int i = 0; i < rows.Count; i++) Mark(rows[i], i == sel); hint.Text = Rtl && opts[sel].hintAr != "" ? opts[sel].hintAr : opts[sel].hintEn; }
        Paint();
        t.Tick += (_, _) =>
        {
            if (live != null && said != null) { var now = info + live(); if (said.Text != now) said.Text = now; }   // (how far it is: Busy)
            int hit = PadPoll(); if (hit < 0) return; int btn = hit % 100;
            if (btn is Pads.Up) { sel = (sel + rows.Count - 1) % rows.Count; Paint(); }
            else if (btn is Pads.Down) { sel = (sel + 1) % rows.Count; Paint(); }
            else if (btn is Pads.South) Finish(sel);
            else if (btn is Pads.East) Finish(-1);
        };
        w.KeyDown += (_, e) => { if (e.Key == Key.Up) { sel = (sel + rows.Count - 1) % rows.Count; Paint(); } else if (e.Key == Key.Down) { sel = (sel + 1) % rows.Count; Paint(); } else if (e.Key is Key.Enter or Key.Space) Finish(sel); else if (e.Key is Key.Escape or Key.Back) Finish(-1); };
        Mouse(rows, i => { sel = i; Paint(); }, Finish);
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); Shot.Activate(w);
        Test(w, "ask");
    }

    /// something that takes minutes before a game (NewConsoles.cs): what it is, with a way out. Gives back what closes it
    public static Action Busy(string en, string ar, Action stop)
    {
        Action close = () => { };
        Ask("Getting the game ready", "نجهّز اللعبة", en, ar, new[] { ("Stop and go back", "وقّف وارجع للألعاب", "", "") }, _ => stop(), c => close = c, () => NewConsoles.Percent is >= 0 and var p ? $" {p}%" : "");
        return close;
    }

    // ---------------- a handheld on a TV with only its own buttons (Handheld.OnTv): connect a controller. The card waits; the moment one
    // more controller is there it closes by itself (done(1): ask who's playing now). done(0): play with the device's buttons, done(-1): back.
    public static void WaitForPad(Action<int> done)
    {
        var w = Screen(); bool closed = false; int start = Pads.List.Count; bool other = Pads.List.Any(p => !Pads.DevicePad(p));
        if (start > 0) Prompts.Set = Pads.PromptSet(Pads.List[0]);
        var sp = new StackPanel { Spacing = Ds.S3 };
        L.Head(sp, Lang.Tr("وصّل يد التحكم", "Connect your controller"), "");
        var it = L.Tx(Lang.Tr("الجهاز على شاشة كبيرة. شغّل يد التحكم أو وصّلها، وأول ما تتصل نكمّل.", "The device is on a big screen. Turn your controller on or plug it in: we carry on as soon as it connects."), Ds.Small, L.Text2, Ds.Medium);
        it.TextAlignment = TextAlignment.Center; it.HorizontalAlignment = HorizontalAlignment.Center; it.Margin = new Thickness(0, 0, 0, Ds.S2); sp.Children.Add(it);
        var row = Row("Play with the device's buttons", "العب بأزرار الجهاز"); Mark(row, true); sp.Children.Add(row);
        sp.Children.Add(L.Keys(Lang.Tr("✕ العب بأزرار الجهاز      ○ رجوع", "✕ Play with the device's buttons      ○ Back")));
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(int r) { if (closed) return; closed = true; t.Stop(); w.Close(); Ui.Log("connect a controller: " + (r == 1 ? $"one more connected ({Pads.List.Count})" : r == 0 ? "the device's buttons" : "back")); done(r); }
        sp.Children.Add(L.Pills(L.Pill(Lang.Tr("رجوع", "Back"), false, () => Finish(-1))));
        Put(w, L.Card(sp, 760), () => Finish(-1));
        t.Tick += (_, _) =>
        {
            int hit = PadPoll();
            // (Poll reopens the list within a second of a controller coming; Steam may put it in the device's own one's place: one that is not
            // the device's counts too)
            var come = other ? null : Pads.List.FirstOrDefault(p => !Pads.DevicePad(p));
            if (Pads.List.Count > start || come != null) { if (come != null) Prompts.Set = Pads.PromptSet(come); Finish(1); return; }
            if (hit < 0) return; int btn = hit % 100;
            if (btn is Pads.South) Finish(0); else if (btn is Pads.East) Finish(-1);
        };
        w.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Space) Finish(0); else if (e.Key == Key.Escape) Finish(-1); };
        row.PointerPressed += (_, _) => Finish(0);
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); Shot.Activate(w);
        Test(w, "connect-pad");
    }

    // ---------------- who's playing (the controllers' order; the games window has the same card in itself: Library/LibraryJoin.cs)
    /// done gets the order (the pads' numbers), or an empty list: ○ with nobody in, Esc, «رجوع», a click outside: back, nothing starts
    public static void PickPlayers(int max, Action<List<int>> done, int demo = 0)   // demo: places to show with no controllers (picker-demo)
    {
        int n = Math.Max(1, Math.Max(Math.Min(Pads.List.Count, max), demo)); var order = new List<int>(); bool confirm = false, closed = false, keys = false; int btnSel = 0;
        var started = DateTime.Now; DateTime? doneAt = null;
        var w = Screen();
        string[] colors = { "#4A8CFF", "#FF6B6B", "#4FD18B", "#F2C94C" };
        string[] demoPads = { "DualSense Wireless Controller", "Xbox Wireless Controller", "DualShock 4", "Xbox Series Controller" };
        if (demo > 0 && Pads.List.Count == 0 && int.TryParse(Environment.GetEnvironmentVariable("OASIS_FAKE_JOINED"), out var fj)) for (int k = 0; k < Math.Min(fj, n); k++) order.Add(k);
        string PadName(int pad) => pad < Pads.List.Count ? Pads.List[pad].Name : demoPads[pad % demoPads.Length];
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        var pills = new List<Border>();
        void Finish(bool play)
        {
            if (closed) return; closed = true; t.Stop(); w.Close();
            var r = !play ? new List<int>() : order.Count > 0 ? order : new List<int> { 0 };
            Ui.Log("players: " + (r.Count == 0 ? "back, nothing starts" : string.Join(" > ", r.Select(PadName)))); done(r);
        }
        void Build()
        {
            var sp = new StackPanel { Spacing = Ds.S3 };
            L.Head(sp, confirm ? Lang.Tr("كذا تمام؟", "All set?") : Lang.Tr("مين يلعب؟", "Who's playing?"),
                confirm ? Lang.Tr("هذا ترتيب اللاعبين في اللعبة.", "This is the players' order in the game.") : Lang.Tr("كل لاعب يضغط أي زر في يده، بالدور.", "Each player presses a button on their controller, in turn."));
            var row = L.Row();
            for (int i = 0; i < n; i++)
            {
                var c = Color.Parse(colors[i % colors.Length]); bool inn = i < order.Count, now = !confirm && i == order.Count;
                var ringed = inn ? L.Circle(null, new SolidColorBrush(c)) : now ? L.Circle($"{i + 1}", new SolidColorBrush(c))
                    : L.Circle($"{i + 1}", new SolidColorBrush(Color.FromArgb(0x14, c.R, c.G, c.B)), false, new SolidColorBrush(Color.FromArgb(0x88, c.R, c.G, c.B)), new SolidColorBrush(c));
                string tag = inn ? PadName(order[i]) : now ? Lang.Tr("اضغط أي زر…", "Press any button…") : confirm ? Lang.Tr("ما دخل", "Not in") : Lang.Tr("ينتظر…", "Waiting…");
                var cell = L.Cell(ringed, Lang.Tr($"اللاعب {i + 1}", $"Player {i + 1}"), tag, false, false, now ? L.Sand : null);
                if (!inn && !now) cell.Opacity = 0.7;
                cell.Cursor = Cursor.Default; L.PaintCell(cell, now); row.Children.Add(cell);
            }
            sp.Children.Add(row);
            sp.Children.Add(L.Keys(confirm ? Lang.Tr("✕ ابدأ اللعب      ○ تراجع      ▣ من جديد", "✕ Play      ○ Back      ▣ Start over")
                : order.Count == 0 ? Lang.Tr("أي زر يدخّلك      ○ رجوع للألعاب", "Any button joins      ○ Back to the games")
                : Lang.Tr("☰ العب باللي دخلوا      ○ تراجع      ▣ من جديد", "☰ Play with who's in      ○ Back      ▣ Start over"),
                Lang.Tr("[Enter] العب      [Esc] رجوع للألعاب", "[Enter] Play      [Esc] Back to the games")));   // (the keyboard: Enter the pill, Esc back)
            pills.Clear();
            Border P(string word, bool main, Action act) { var b = L.Pill(word, main, act); MouseMoved.Over(b, () => { keys = true; btnSel = pills.IndexOf(b); Paint(); }); pills.Add(b); return b; }
            sp.Children.Add(L.Pills(P(Lang.Tr("العب", "Play"), true, () => Finish(true)), P(Lang.Tr("رجوع", "Back"), false, () => Finish(false))));
            Put(w, L.Card(sp, 700), () => Finish(false));
            Paint();
        }
        void Paint() { for (int i = 0; i < pills.Count; i++) L.PaintPill(pills[i], keys && i == btnSel); }
        Build();
        t.Tick += (_, _) =>
        {
            if (doneAt != null && DateTime.Now >= doneAt) { Finish(true); return; }
            if ((DateTime.Now - started).TotalSeconds > 60) { Finish(order.Count > 0); return; }   // nobody pressed for a minute: nothing starts by itself
            int hit = PadPoll(); if (hit < 0 || doneAt != null) return;
            int pad = hit / 100, btn = hit % 100; bool joined = order.Contains(pad); started = DateTime.Now; keys = false;
            if (btn == Pads.Back) { order.Clear(); confirm = false; Build(); return; }                                       // Select: start over
            if (btn == Pads.East) { if (order.Count == 0) { Finish(false); return; } order.RemoveAt(order.Count - 1); confirm = false; Build(); return; }   // ○: undo the last one; nobody in: back
            if (confirm)
            {
                if (joined && btn is Pads.South or Pads.Start) { doneAt = DateTime.Now.AddMilliseconds(150); return; }
                if (!joined && order.Count < n) { order.Add(pad); Build(); }                                                // a late player joins while there is room
                return;
            }
            if (joined) { if (btn is Pads.Start or Pads.South) { confirm = true; Build(); } return; }                          // play with the ones who joined
            order.Add(pad); if (order.Count >= n) confirm = true; Build();
        };
        w.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Escape or Key.Back) Finish(false);
            else if (e.Key is Key.Left or Key.Right or Key.Tab) { keys = true; btnSel = (btnSel + 1) % pills.Count; Paint(); }
            else if (e.Key is Key.Enter or Key.Space) Finish(btnSel == 0);
        };
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); Shot.Activate(w);
        Test(w, "players");
    }

    // ---------------- who are you (Settings > Players, "every player has their own saves" on): when Oasis Play opens, before ES-DE
    /// done(true) once a player is chosen (and their code was right), done(false) for back (the last player stays)
    public static void PickWho(Action<bool> done)
    {
        var (own, cur, list) = Players.Load(); var here = list.Where(p => p.where != "online").ToList(); var now = DateTime.Now;
        WhoTile Tile(Player p)
        {
            var t = new WhoTile { Name = p.name, Color = p.color, Locked = p.code != "" };
            var k = Players.Kind(p);
            if (k == "admin") { t.En = "Admin"; t.Ar = "مسؤول"; }
            else if (k == "child")
            {
                var a = Players.Allowance(p, now);
                if (!a.ok) { t.Faded = true; t.En = a.why == "hours" ? "Not play time now" : "No time left today"; t.Ar = a.why == "hours" ? "مو وقت لعبه الحين" : "خلص وقته"; }
                else if (a.left >= 0) { t.En = $"{Players.Minutes(a.left, true)} left"; t.Ar = $"باقي {Players.Minutes(a.left, false)}"; }
            }
            else if (own) { t.En = "Own saves"; t.Ar = "ملفات حفظه لحاله"; }
            return t;
        }
        var tiles = here.Select(Tile).ToList(); int sel = Math.Max(0, here.FindIndex(p => p.id == cur));
        // with a child on this PC someone has to be picked (back would leave a child on the last grown-up's account)
        bool must = Players.HasChild(list);
        void Ask() => Who(tiles, sel, !must, i =>
        {
            if (i < 0) { done(false); return; }
            var p = here[i]; sel = i;
            void Keep() { var (o, _, l) = Players.Load(); Players.Save(o, p.id, l); Ui.Log("player: " + p.name); done(true); }
            if (p.code == "") Keep();
            else EnterCode(p.name + "'s code", "رمز " + p.name, presses => Players.CodeHash(p.id, presses) == p.code, ok => { if (ok) Keep(); else Ask(); });
        });
        Ask();
    }

    // ---------------- "Who are you?": the whole screen over the desert of the games, a big circle per player in their colour with their first
    // letter, the name and one line under it, the chosen one bigger in the sand ring. The same on Windows and Linux (the owner, 2026-12-29: until
    // 0.33 Windows drew it by itself, Menu.cs PickWho, and Linux had a small card); a button to go back for the mouse
    public class WhoTile { public string Name = "", En = "", Ar = "", Color = ""; public bool Faded, Locked; }
    /// back: false = someone has to be picked (no button and no key to go back)
    public static void Who(List<WhoTile> tiles, int sel, bool back, Action<int> done)
    {
        var w = Screen(); bool closed = false; int n = tiles.Count; sel = Math.Clamp(sel, 0, Math.Max(0, n - 1));
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(int r) { if (closed || r < 0 && !back) return; closed = true; t.Stop(); w.Close(); Ui.Log("who: " + (r < 0 ? "back" : tiles[r].Name)); done(r); }
        // up to 6 in a row; more: smaller circles closer together
        double d = n <= 4 ? 136 : n <= 6 ? 120 : 96, step = Math.Min(232, 1760.0 / Math.Max(1, n)); if (step < d + 32) d = step - 32;
        const double big = 1.18; double box = d * big + 40;
        var sp = new StackPanel { FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, MinWidth = 900 };
        sp.Children.Add(L.Tx(Lang.Tr("مين أنت؟", "Who are you?"), 48, L.Text, Ds.Strong, true));
        var sub = L.Tx(Lang.Tr("كل لاعب له ملفات حفظه، ويكمل من مكانه.", "Every player has their own saves and goes on where they left off."), Ds.Small, L.Text2, Ds.Medium, true); sub.Margin = new Thickness(0, 6, 0, 28); sp.Children.Add(sub);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; var cells = new List<Border>(); var paint = new List<Action<bool>>();
        for (int i = 0; i < n; i++)
        {
            var it = tiles[i]; IBrush fill; try { fill = Ui.B(it.Color != "" ? it.Color : WhoLook.Colors[i % WhoLook.Colors.Length]); } catch { fill = Ui.B(WhoLook.Colors[i % WhoLook.Colors.Length]); }
            var letter = new TextBlock { Text = it.Name.Trim().Length > 0 ? it.Name.Trim()[..1].ToUpperInvariant() : "?", Foreground = Ui.B("#15171D"), FontWeight = Ds.Medium, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
            var circle = new Border { Background = fill, Opacity = it.Faded ? 0.55 : 1, Child = letter };
            var ring = new Border { Padding = new Thickness(5), BorderThickness = new Thickness(4), BorderBrush = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var face = new Grid { Children = { circle } }; ring.Child = face; Border? badge = null;
            if (it.Locked)   // a code to type: a small lock at the circle's lower end side
            {
                var ic = Setup.SettingsView.Ico(0xf023, Ds.IconS, Ui.B("#C8CDDC")); ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center;
                badge = new Border { Background = Ui.B("#1E263C"), Child = ic, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom }; face.Children.Add(badge);
            }
            var name = L.Tx(it.Name, 24, it.Faded ? L.Text2 : L.Text, Ds.Strong, true); name.Height = 42; name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis;
            var tag = L.Tx(Rtl ? it.Ar : it.En, Ds.Caption, it.Faded ? L.Warn : L.Text2, Ds.Medium, true);
            var cell = new Border { Width = step, Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand), Child = new StackPanel { Spacing = 4, Margin = new Thickness(6, 0), Children = { new Border { Height = box, Child = ring }, name, tag } } };
            row.Children.Add(cell); cells.Add(cell);
            paint.Add(on =>
            {
                double c = on ? d * big : d; circle.Width = circle.Height = c; circle.CornerRadius = new CornerRadius(c / 2); letter.FontSize = c * 0.44; ring.CornerRadius = new CornerRadius(c / 2 + 9);
                ring.BorderBrush = on ? L.Sand : Brushes.Transparent; ring.BoxShadow = on ? new BoxShadows(new BoxShadow { Blur = 26, Spread = 3, Color = Color.FromArgb(0x55, L.SandColor.R, L.SandColor.G, L.SandColor.B) }) : default;
                if (badge != null) { badge.Width = badge.Height = c * 0.3; badge.CornerRadius = new CornerRadius(c * 0.15); }
                name.FontSize = on ? 27 : 24;
            });
        }
        sp.Children.Add(row);
        if (back) { var pill = L.Pills(L.Pill(Lang.Tr("رجوع", "Back"), false, () => Finish(-1))); pill.Margin = new Thickness(0, 36, 0, 0); sp.Children.Add(pill); }
        w.Content = Setup.Dlg.Stage(sp, Lang.Tr("✕ هذا أنا      ◀ ▶ غيّر", "✕ That's me      ◀ ▶ Change") + (back ? Lang.Tr("      ○ رجوع", "      ○ Back") : ""), small: false);
        void Paint() { for (int i = 0; i < n; i++) paint[i](i == sel); }
        Paint();
        void Move(int by) { if (n == 0) return; sel = (sel + by + n) % n; Paint(); }
        // left / right as they look (Arabic: the first player at the right), up / down too
        t.Tick += (_, _) =>
        {
            int hit = PadPoll(); if (hit < 0) return; int btn = hit % 100;
            if (btn == Pads.Up || btn == (Rtl ? Pads.Right : Pads.Left)) Move(-1);
            else if (btn == Pads.Down || btn == (Rtl ? Pads.Left : Pads.Right)) Move(1);
            else if (btn is Pads.South or Pads.Start) Finish(sel);
            else if (btn is Pads.East) Finish(-1);
        };
        w.KeyDown += (_, e) =>
        {
            var k = e.Key;
            if (k == Key.Up || k == (Rtl ? Key.Right : Key.Left)) Move(-1);
            else if (k == Key.Down || k == (Rtl ? Key.Left : Key.Right)) Move(1);
            else if (k is Key.Enter or Key.Space) Finish(sel);
            else if (k is Key.Escape or Key.Back) Finish(-1);
        };
        Mouse(cells, i => { sel = i; Paint(); }, Finish);
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); Shot.Activate(w);
        Test(w, "who");
    }

    /// a player's code: 4 presses of ✕ ○ ▢ △ and the D-pad (or the keys 1-8), shown as dots; Select starts it again, ☰ / Esc / «رجوع» go back
    /// (○ is one of the code's buttons here)
    public static void EnterCode(string titleEn, string titleAr, Func<string[], bool> check, Action<bool> done)
    {
        var w = Screen(); bool closed = false; var got = new List<string>();
        var names = new Dictionary<int, string> { [Pads.South] = "cross", [Pads.East] = "circle", [Pads.West] = "square", [Pads.North] = "triangle", [Pads.Up] = "up", [Pads.Down] = "down", [Pads.Left] = "left", [Pads.Right] = "right" };
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(bool ok) { if (closed) return; closed = true; t.Stop(); w.Close(); done(ok); }
        var sp = new StackPanel { Spacing = Ds.S3 }; L.Head(sp, Lang.Tr(titleAr, titleEn), "");
        var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, Ds.S4, 0, Ds.S2), FlowDirection = FlowDirection.LeftToRight }; sp.Children.Add(dots);
        var info = L.Tx("", Ds.Label, L.Text, Ds.Medium, true); sp.Children.Add(info);
        var keys = L.Tx("✕ 1    ○ 2    □ 3    △ 4    ⇧ 5    ⇩ 6    ◀ 7    ▶ 8", Ds.Small, L.Text2, Ds.Medium, true); keys.FlowDirection = FlowDirection.LeftToRight; sp.Children.Add(keys);
        sp.Children.Add(L.Keys(Lang.Tr("▣ من جديد      ☰ رجوع", "▣ Start again      ☰ Back"), Lang.Tr("[Backspace] من جديد      [Esc] رجوع", "[Backspace] Start again      [Esc] Back")));
        void Paint(bool wrong = false)
        {
            dots.Children.Clear();
            for (int i = 0; i < 4; i++) dots.Children.Add(new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = i < got.Count ? L.Text : null, BorderBrush = L.Text2, BorderThickness = new Thickness(i < got.Count ? 0 : 1.5) });
            info.Text = wrong ? Lang.Tr("الرمز غلط. جرّب مرة ثانية", "Wrong code. Try again") : Lang.Tr("اضغط أزرار رمزك", "Press your code's buttons");
            info.Foreground = wrong ? L.Warn : L.Text;
        }
        void Press(string n) { got.Add(n); Paint(); if (got.Count < 4) return; if (check(got.ToArray())) Finish(true); else { got.Clear(); Paint(true); } }
        sp.Children.Add(L.Pills(L.Pill(Lang.Tr("من جديد", "Start again"), false, () => { got.Clear(); Paint(); }), L.Pill(Lang.Tr("رجوع", "Back"), false, () => Finish(false))));
        Put(w, L.Card(sp), () => Finish(false));
        Paint();
        t.Tick += (_, _) =>
        {
            int hit = PadPoll(); if (hit < 0) return; int btn = hit % 100;
            if (btn == Pads.Start) { Finish(false); return; }
            if (btn == Pads.Back) { got.Clear(); Paint(); return; }
            if (names.TryGetValue(btn, out var n)) Press(n);
        };
        w.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Escape) { Finish(false); return; }
            if (e.Key == Key.Back) { got.Clear(); Paint(); return; }
            if (e.Key is >= Key.D1 and <= Key.D8 or >= Key.NumPad1 and <= Key.NumPad8)
                Press(new[] { "cross", "circle", "square", "triangle", "up", "down", "left", "right" }[e.Key >= Key.NumPad1 ? e.Key - Key.NumPad1 : e.Key - Key.D1]);
        };
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); Shot.Activate(w);
        Test(w, "code");
    }

    // ---------------- a game with a friend outside the home (Online.cs): the code to send, and the friend's code typed in
    static TextBlock CodeLine(string shown) { var t = L.Tx(shown, 44, L.Text, Ds.Strong, true); t.FlowDirection = FlowDirection.LeftToRight; t.Margin = new Thickness(0, Ds.S4, 0, Ds.S3); t.TextWrapping = TextWrapping.NoWrap; return t; }
    /// the host's code, to send to the friend. done(true): start the game; false: back
    public static void FriendCodeShow(string code, Action<bool> done)
    {
        var w = Screen(); bool closed = false; var shown = FriendCode.Show(code);
        var sp = new StackPanel { Spacing = Ds.S3 }; L.Head(sp, Lang.Tr("أرسل هالرمز لصاحبك", "Send this code to your friend"), "");
        sp.Children.Add(CodeLine(shown));
        var info = L.Tx(Lang.Tr("صاحبك يفتح نفس اللعبة عنده، يختار «ادخل رمز صاحبك» ويكتب الرمز. الرمز لهاللعبة بس، ويشتغل لين تقفلها.", "Your friend opens the same game, picks \"Enter a friend's code\" and types it. The code is for this game only, and works until you close it."), Ds.Small, L.Text2, Ds.Medium, true);
        sp.Children.Add(info);
        sp.Children.Add(L.Keys(Lang.Tr("✕ ابدأ اللعبة      ○ رجوع", "✕ Start the game      ○ Back"), Lang.Tr("[Enter] ابدأ اللعبة      [C] انسخ الرمز      [Esc] رجوع", "[Enter] Start the game      [C] Copy the code      [Esc] Back")));
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(bool go) { if (closed) return; closed = true; t.Stop(); w.Close(); Ui.Log("friend code shown: " + (go ? "start" : "back")); done(go); }
        async void Copy()
        {
            try { if (w.Clipboard is { } cb) { await cb.SetTextAsync(shown); info.Text = Lang.Tr("انسخ الرمز. الصقه في رسالة لصاحبك.", "The code is copied. Paste it in a message to your friend."); } }
            catch (Exception e) { Ui.Log("friend code copy: " + e.Message); }
        }
        sp.Children.Add(L.Pills(L.Pill(Lang.Tr("ابدأ اللعبة", "Start the game"), true, () => Finish(true)), L.Pill(Lang.Tr("انسخ الرمز", "Copy the code"), false, Copy), L.Pill(Lang.Tr("رجوع", "Back"), false, () => Finish(false))));
        Put(w, L.Card(sp, 860), () => { });   // (a click outside does nothing here: the code would be lost)
        t.Tick += (_, _) => { int hit = PadPoll(); if (hit < 0) return; int btn = hit % 100; if (btn is Pads.South or Pads.Start) Finish(true); else if (btn is Pads.East) Finish(false); };
        w.KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Space) Finish(true); else if (e.Key == Key.C) Copy(); else if (e.Key is Key.Escape or Key.Back) Finish(false); };
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); Shot.Activate(w);
        Test(w, "friendcode");
    }
    /// the friend's code: its 32 letters and numbers on the screen for the controller and the mouse (✕ adds, ▢ takes one back),
    /// typed or pasted with a keyboard. A whole right code goes on by itself. wrong: why the last one found no game ("nogame", "net").
    /// done(null): back
    public static void FriendCodeEnter(string? wrong, Action<string?> done)
    {
        var w = Screen(); bool closed = false; string got = ""; int sel = 0; const int cols = 8;
        var sp = new StackPanel { Spacing = Ds.S3 }; L.Head(sp, Lang.Tr("ادخل رمز صاحبك", "Enter your friend's code"), "");
        var line = CodeLine(""); sp.Children.Add(line);
        var info = L.Tx("", Ds.Small, L.Text2, Ds.Medium, true); info.MinHeight = 44; sp.Children.Add(info);
        var grid = new Avalonia.Controls.Primitives.UniformGrid { Columns = cols, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, Ds.S2, 0, 0) };
        var keys = new List<Border>();
        foreach (var ch in FriendCode.Letters)
        {
            var b = new Border { Width = 76, Height = 62, Margin = new Thickness(5), CornerRadius = new CornerRadius(Ds.RCard), Cursor = new Cursor(StandardCursorType.Hand),
                Child = new TextBlock { Text = ch.ToString(), FontSize = Ds.Label, FontWeight = Ds.Strong, Foreground = L.Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            keys.Add(b); grid.Children.Add(b);
        }
        sp.Children.Add(grid);
        sp.Children.Add(L.Keys(Lang.Tr("✕ اكتب      ▢ امسح      ○ رجوع", "✕ Type      ▢ Delete      ○ Back"), Lang.Tr("[Ctrl+V] الصق الرمز      [Backspace] امسح      [Esc] رجوع", "[Ctrl+V] Paste the code      [Backspace] Delete      [Esc] Back")));
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(string? code) { if (closed) return; closed = true; t.Stop(); w.Close(); Ui.Log("friend code entered: " + (code == null ? "back" : "a whole code")); done(code); }
        void Paint(string? warn = null)
        {
            line.Text = FriendCode.Show(got.PadRight(FriendCode.Length, '•'));
            for (int i = 0; i < keys.Count; i++) Mark(keys[i], i == sel);
            info.Text = warn ?? Lang.Tr("الرمز 20 خانة، صاحبك يشوفه لما يفتح اللعبة لك.", "The code is 20 letters and numbers. Your friend sees it when they open the game for you.");
            info.Foreground = warn != null ? L.Warn : L.Text2;
        }
        void Set(string s)
        {
            got = FriendCode.Clean(s); if (got.Length > FriendCode.Length) got = got[..FriendCode.Length];
            if (got.Length < FriendCode.Length) { Paint(); return; }
            if (FriendCode.TryParse(got, out _, out _)) { Paint(); Finish(got); }
            else Paint(Lang.Tr("الرمز مو صحيح. راجعه مع صاحبك، حرف حرف.", "The code is not right. Check it with your friend, letter by letter."));
        }
        async void Paste() { try { if (w.Clipboard is { } cb && await cb.GetTextAsync() is { Length: > 0 } s) Set(s); } catch (Exception e) { Ui.Log("friend code paste: " + e.Message); } }
        sp.Children.Add(L.Pills(L.Pill(Lang.Tr("الصق", "Paste"), false, Paste), L.Pill(Lang.Tr("امسح", "Delete"), false, () => { if (got.Length > 0) Set(got[..^1]); }), L.Pill(Lang.Tr("رجوع", "Back"), false, () => Finish(null))));
        Put(w, L.Card(sp, 860), () => { });
        Paint(wrong == "net" ? Lang.Tr("ما قدرت أوصل لسيرفر اللعب. تأكد من الإنترنت على هالجهاز وجرّب مرة ثانية.", "Couldn't reach the play server. Check the internet on this PC, then try again.")
            : wrong != null ? Lang.Tr("ما لقيت لعبة بهالرمز. يمكن صاحبك قفلها أو الرمز قديم: اطلب منه رمز جديد.", "No game found with this code. Your friend may have closed it, or the code is old: ask them for a new one.") : null);
        t.Tick += (_, _) =>
        {
            int hit = PadPoll(); if (hit < 0) return; int btn = hit % 100, n = keys.Count;
            if (btn is Pads.Left) sel = sel % cols == 0 ? sel + cols - 1 : sel - 1;
            else if (btn is Pads.Right) sel = sel % cols == cols - 1 ? sel - cols + 1 : sel + 1;
            else if (btn is Pads.Up) sel = (sel + n - cols) % n;
            else if (btn is Pads.Down) sel = (sel + cols) % n;
            else if (btn is Pads.South) { Set(got + FriendCode.Letters[sel]); return; }
            else if (btn is Pads.West) { if (got.Length > 0) Set(got[..^1]); return; }
            else if (btn is Pads.East) { Finish(null); return; }
            else return;
            Paint();
        };
        w.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Finish(null);
            else if (e.Key == Key.Back) { if (got.Length > 0) Set(got[..^1]); }
            else if (e.Key == Key.V && e.KeyModifiers.HasFlag(KeyModifiers.Control)) Paste();
            else if (e.Key == Key.Left) { sel = sel % cols == 0 ? sel + cols - 1 : sel - 1; Paint(); }
            else if (e.Key == Key.Right) { sel = sel % cols == cols - 1 ? sel - cols + 1 : sel + 1; Paint(); }
            else if (e.Key == Key.Up) { sel = (sel + keys.Count - cols) % keys.Count; Paint(); }
            else if (e.Key == Key.Down) { sel = (sel + cols) % keys.Count; Paint(); }
            else if (e.Key == Key.Enter) Set(got + FriendCode.Letters[sel]);
        };
        w.TextInput += (_, e) => { if (!string.IsNullOrEmpty(e.Text) && FriendCode.Clean(e.Text).Length > 0) Set(got + e.Text); };
        Mouse(keys, i => { sel = i; Paint(); }, i => { sel = i; Set(got + FriendCode.Letters[i]); });
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); Shot.Activate(w);
        Test(w, "friendenter");
    }

    // OASIS_PICKER_SHOT=<file>: the screen saves a picture of itself (to check the look)
    static void Test(Window w, string what)
    {
        var f = Environment.GetEnvironmentVariable("OASIS_PICKER_SHOT"); if (string.IsNullOrEmpty(f)) return;
        if (Pads.Faking)   // with made-up presses: a picture after each one ({} = what-step)
        {
            int last = -1; DateTime? at = null; var st = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            st.Tick += (_, _) =>
            {
                if (Pads.FakeStep != last) { last = Pads.FakeStep; at = DateTime.Now; }
                else if (at != null && (DateTime.Now - at.Value).TotalMilliseconds > 450) { at = null; try { Shot.Save(w, f.Replace("{}", $"{what}-{last}")); } catch (Exception e) { Ui.Log("shot: " + e.Message); } }
            };
            st.Start(); w.Closed += (_, _) => st.Stop(); return;
        }
        DispatcherTimer.RunOnce(() =>
        {
            // (the picture is the window at its own size: 1920 x 1080 on a 4K screen at 200%. Under KDE at 200% a new full-screen window
            // is twice the screen for its first moments (3840 x 2160 at 2) and then right: the picture waits 3 s)
            var sc = w.Screens.ScreenFromWindow(w); Ui.Log($"picker shot {what}: window {w.Bounds.Width}x{w.Bounds.Height} at {w.RenderScaling}, screen {sc?.Bounds.Width}x{sc?.Bounds.Height}");
            Shot.SaveLater(w, f.Replace("{}", what));
        }, TimeSpan.FromMilliseconds(3000));
    }
}
