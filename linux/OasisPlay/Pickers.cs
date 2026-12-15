// Before a game, like the Windows launcher (Launch.ps1):
//   "Which version?"  when "<game> - AR" (translated) or "<game> - Mod" (modded), or the same game from another region, sits next to the game (ES-DE shows only the game itself)
//   "Who's playing?"  with 2 or more pads: each player presses a button in turn, ✕ / Options plays, ○ undoes, Select starts over
// In the in-game menu's style (like Windows MenuLooks.cs PaintQuestion; the menu's "card" look): a dark card in the middle over what was
// on the screen, shaded (when the desktop lets a window see through; else the night oasis behind it), one language (Arabic from the right),
// glass rows with the chosen one white, the menu's bar at the bottom (the buttons, the chosen row's hint).
// With the menu's "list" look: the list's own colours, English on the left and Arabic on the right, the chosen row blue.
// Laid out at 1920 x 1080 and scaled to the screen in one piece: the text and the lines are drawn at the screen's own pixels (sharp on 4K).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace OasisPlay;

public static class Pickers
{
    static Window Screen()
    {
        var w = new Window { Background = Brushes.Transparent, TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent }, FontFamily = Ui.Font, SystemDecorations = SystemDecorations.None, WindowState = WindowState.FullScreen, Topmost = true, CanResize = false, Title = "Oasis Play" };
        w.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.None);
        M = MenuWindow.LookSaved != "list";
        // no see-through window (no compositor): the night oasis behind the card
        w.Opened += (_, _) => { if (w.ActualTransparencyLevel == WindowTransparencyLevel.None && CardArt() is { } bg) w.Background = new ImageBrush(bg) { Stretch = Stretch.UniformToFill }; };
        Shot.Away(w);   // (--offscreen: a picture outside the screen)
        return w;
    }

    // ---------------- the card
    static readonly Color Cream = Color.Parse("#F3F7F7"), Teal = Color.Parse("#FFB062"), Navy = Color.Parse("#1A1D25");
    static readonly IBrush Ink = Ui.B("#15171D"), Dim = Ui.B("#B9B2A8"), Glass = Ui.B("#17FFFFFF"), Blue = Ui.B("#6E4824"), SandFill = Ui.B("#2AFFB062"), Sand = Ui.B("#FFB062");
    static IBrush A(Color c, double a) => new SolidColorBrush(c, a);
    /// the in-game menu's style (every look but "list"), read when a question opens
    static bool M = true;
    static bool Rtl => !Lang.En;
    /// the English beside the Arabic: off since the 2026 redesign (one language per screen, as the in-game menu)
    static bool Both => false;
    static readonly IBrush EnDim = Ui.B("#C8B9B2A8"), EnOn = Ui.B("#FFC98C");
    /// an English line beside the Arabic (Mark colours it: tagged "en")
    static TextBlock En(string text, double size, IBrush fg) { var t = T(text, size, fg); t.Tag = "en"; return t; }
    /// the two meeting in the middle with a dot between
    static Control Meet(string ar, string en, double size, double sizeEn, IBrush fg, IBrush fgEn)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
        if (en != "") { sp.Children.Add(En(en, sizeEn, fgEn)); if (ar != "") sp.Children.Add(En("·", sizeEn, fgEn)); }
        if (ar != "") sp.Children.Add(T(ar, size, fg, false, true));
        return sp;
    }
    static Bitmap? cardArt; static bool cardArtTried;
    static Bitmap? CardArt()
    {
        if (cardArtTried) return cardArt; cardArtTried = true;
        try { cardArt = new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://oasis-play/Setup/splash-bg.jpg"))); } catch { cardArt = null; }
        return cardArt;
    }
    /// a line of text; rtl: Arabic, at the right
    static TextBlock T(string text, double size, IBrush fg, bool bold = false, bool rtl = false) => new()
    {
        Text = text, FontSize = size, Foreground = fg, FontWeight = bold ? FontWeight.Medium : FontWeight.Normal, VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left, FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
        TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap
    };
    /// English on the left and Arabic on the right of one line (English only in English)
    static Grid Two(string en, string ar, double size, IBrush fg, bool bold = false)
    {
        if (Both) { var o = new Grid(); o.Children.Add(new TwoLine(T(ar, size, fg, bold, true), En(en, size * 0.78, EnDim))); return o; }   // the menu's style, Arabic: the English beside it
        if (M) { var o = new Grid(); o.Children.Add(T(Rtl ? ar : en, size, fg, bold, Rtl)); return o; }   // the menu's style: one language
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };   // the Arabic takes what it needs, the English the rest
        g.Children.Add(T(en, size, fg, bold));
        if (!Lang.En) { var a = T(ar, size, fg, bold, true); a.Margin = new Thickness(24, 0, 0, 0); Grid.SetColumn(a, 1); g.Children.Add(a); }
        return g;
    }
    /// what it is about (Ask) or a hint: English on its line, Arabic on the next at the right
    static StackPanel Lines(string en, string ar, double size, IBrush fg)
    {
        var sp = new StackPanel { Spacing = 2 };
        if (Both && ar != "" && en != "") { sp.Children.Add(new TwoLine(T(ar, size, fg, true, true), En(en, size * 0.86, fg is ISolidColorBrush c ? new SolidColorBrush(c.Color, 0.78) : fg))); return sp; }
        if (M) { var one = Rtl && ar != "" ? ar : en; if (one != "") sp.Children.Add(T(one, size, fg, true, Rtl)); return sp; }
        if (en != "") sp.Children.Add(T(en, size, fg));
        if (!Lang.En && ar != "") sp.Children.Add(T(ar, size, fg, false, true));
        return sp;
    }
    /// a row to choose: Mark(row, true) shows it chosen (the menu's style: white with dark text; the list: blue)
    static Border Row(string en, string ar) => M
        ? new() { CornerRadius = new CornerRadius(16), Height = 76, Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(30, 0), Child = Two(en, ar, 27, Brushes.White, true) }
        : new() { CornerRadius = new CornerRadius(14), Height = 60, Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(18, 0), Child = Two(en, ar, 27, Brushes.White) };
    static void Mark(Border row, bool on)
    {
        row.Background = M ? (on ? SandFill : Glass) : on ? Blue : Brushes.Transparent;   // (not null: the mouse finds it)
        row.BorderBrush = M && on ? Sand : null; row.BorderThickness = new Thickness(M && on ? 2.5 : 0);   // the chosen row: a sand ring (the 2026 redesign)
        foreach (var t in row.GetLogicalDescendants().OfType<TextBlock>()) t.Foreground = M ? (t.Tag is "en" ? (on ? EnOn : EnDim) : Brushes.White) : Brushes.White;
    }
    /// a pad button in cream with its sign in navy (✕ ○ drawn; an Xbox pad's A / B)
    static Control Btn(bool ok)
    {
        var g = new Grid { Width = 30, Height = 30, VerticalAlignment = VerticalAlignment.Center };
        g.Children.Add(new Avalonia.Controls.Shapes.Ellipse { Fill = A(Cream, 0.9) });
        var ink = new SolidColorBrush(Navy);
        if (Prompts.Set == "xbox") g.Children.Add(new TextBlock { Text = ok ? "A" : "B", FontSize = 17, FontWeight = FontWeight.SemiBold, Foreground = ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        else if (ok) g.Children.Add(new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M 8.4 8.4 L 21.6 21.6 M 8.4 21.6 L 21.6 8.4"), Stroke = ink, StrokeThickness = 2.2, StrokeLineCap = PenLineCap.Round });
        else g.Children.Add(new Avalonia.Controls.Shapes.Ellipse { Width = 14.5, Height = 14.5, Stroke = ink, StrokeThickness = 2.2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        return g;
    }
    /// ✕ Select  ○ Back on the left, the Arabic on the right
    static Control Foot(string okEn = "Select", string okAr = "اختيار")
    {
        if (M) return FootText($"✕ {okEn}      ○ Back", $"✕ {(okAr == "اختيار" ? "اختر" : okAr)}      ○ رجوع");
        StackPanel Side(bool ar)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, FlowDirection = ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, HorizontalAlignment = ar ? HorizontalAlignment.Right : HorizontalAlignment.Left };
            sp.Children.Add(Btn(true)); sp.Children.Add(T(ar ? okAr : okEn, 22, A(Cream, 0.75), false, ar));
            sp.Children.Add(new Border { Width = 14 });
            sp.Children.Add(Btn(false)); sp.Children.Add(T(ar ? "رجوع" : "Back", 22, A(Cream, 0.75), false, ar));
            return sp;
        }
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), Height = 44 };
        g.Children.Add(Side(false));
        if (!Lang.En) { var a = Side(true); Grid.SetColumn(a, 1); g.Children.Add(a); }
        return g;
    }
    /// a footer of its own (who's playing, a code): the pad's button pictures in the text. long: English on its line, Arabic under it
    static Control FootText(string en, string ar, bool longer = false)
    {
        if (Both)   // the Arabic keys at the right, the English ones at the left (the bar: the hint between them)
        {
            var g2 = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center };
            var ke = Prompts.Rich(en, 21, Dim, false); ke.HorizontalAlignment = HorizontalAlignment.Left;
            var ka = Prompts.Rich(ar, 24, Brushes.White, true); ka.HorizontalAlignment = HorizontalAlignment.Right;
            g2.Children.Add(ke); g2.Children.Add(ka); return g2;
        }
        if (M) { var k = Prompts.Rich(Rtl ? ar : en, 26, Brushes.White, Rtl); k.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left; k.VerticalAlignment = VerticalAlignment.Center; return k; }
        var e = Prompts.Rich(en, 22, A(Cream, 0.75), false); e.HorizontalAlignment = HorizontalAlignment.Left;
        if (Lang.En) return new Border { MinHeight = 44, Child = e };
        var a = Prompts.Rich(ar, 22, A(Cream, 0.75), true); a.HorizontalAlignment = HorizontalAlignment.Right;
        if (longer) { var sp = new StackPanel { Spacing = 6 }; sp.Children.Add(e); sp.Children.Add(a); return sp; }
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), MinHeight = 44 };
        g.Children.Add(e); Grid.SetColumn(a, 1); g.Children.Add(a);
        return g;
    }
    /// the card on the window: title, the body, the foot (the menu's style: in the bar at the bottom, with hint at the other end).
    /// title: set it again later (who's playing: "All set?")
    static Grid Card(Window w, string titleEn, string titleAr, double width, Control body, Control foot, out ContentControl title, Control? hint = null)
    {
        bool small = M && MenuWindow.SmallScreen();   // a handheld's own screen: everything bigger, like the menu's card (MenuLooks.cs Board)
        var stage = new Grid { Width = small ? 1480 : 1920, Height = small ? 832.5 : 1080 };
        var root = new Grid();
        var stack = new StackPanel();
        if (M)
        {
            // the menu's "card" look (MenuLooks.cs LookCard): over the screen shaded, a dark card above the bar, the bar at the bottom
            root.Children.Add(new Border { Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#B30D0F13"), 0), new GradientStop(Color.Parse("#CC0D0F13"), 1) } } });
            stack.Margin = new Thickness(34, 30, 34, 24);
            title = new ContentControl { Height = 54, Margin = new Thickness(2, 0, 2, 22), Content = Two(titleEn, titleAr, 34, Brushes.White, true) };
            stack.Children.Add(title); stack.Children.Add(body);
            var card = new Border { Width = 900, Background = Ui.B("#F215171D"), CornerRadius = new CornerRadius(30), BoxShadow = BoxShadows.Parse("0 30 80 0 #CC000000"), Child = stack,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = small ? default : new Thickness(0, 40, 0, 76 + 40) };
            stage.Children.Add(small ? new Viewbox { StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(0, 12, 0, 76 + 12), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = card } : card);   // (a long list: a little smaller, whole)
            if (Both)   // the English keys at the left, the Arabic at the right, the hint in both in the middle
            {
                var bar2 = new Grid { Background = Ui.B("#E60D0F13"), Height = 76, VerticalAlignment = VerticalAlignment.Bottom };
                foot.Margin = new Thickness(48, 0); foot.HorizontalAlignment = HorizontalAlignment.Stretch; foot.VerticalAlignment = VerticalAlignment.Center; bar2.Children.Add(foot);
                if (hint != null) { hint.HorizontalAlignment = HorizontalAlignment.Center; hint.VerticalAlignment = VerticalAlignment.Center; bar2.Children.Add(hint); }
                stage.Children.Add(bar2);
                root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, Child = stage }); w.Content = root; return stage;
            }
            var bar = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), Background = Ui.B("#E60D0F13"), Height = 76, VerticalAlignment = VerticalAlignment.Bottom, FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            foot.Margin = new Thickness(56, 0); foot.FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; foot.HorizontalAlignment = HorizontalAlignment.Left; bar.Children.Add(foot);   // (the bar is mirrored in Arabic: Left is the right)
            if (hint != null) { hint.Margin = new Thickness(56, 0); hint.HorizontalAlignment = HorizontalAlignment.Right; hint.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(hint, 1); bar.Children.Add(hint); }
            stage.Children.Add(bar);
        }
        else
        {
            // the menu's "list" look (MenuWindow.cs): its dark grey, English on the left and Arabic on the right, a line under the title
            root.Children.Add(new Border { Background = A(Colors.Black, 0.45) });   // what was on the screen, dimmed
            stack.Margin = new Thickness(32, 18, 32, 14);
            title = new ContentControl { Height = 64, Content = Two(titleEn, titleAr, 34, Brushes.White, true) };
            stack.Children.Add(title);
            stack.Children.Add(new Border { Height = 2, Background = Ui.B("#46FFFFFF"), Margin = new Thickness(0, 0, 0, 16) });
            stack.Children.Add(body);
            if (hint != null) { hint.Margin = new Thickness(0, 4, 0, 0); stack.Children.Add(hint); }
            foot.Margin = new Thickness(0, 14, 0, 0); stack.Children.Add(foot);
            stage.Children.Add(new Border { MinWidth = width, MaxWidth = 1300, CornerRadius = new CornerRadius(18), Background = Ui.B("#10121A"), BorderThickness = new Thickness(1), BorderBrush = Ui.B("#46FFFFFF"),
                Child = stack, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, BoxShadow = BoxShadows.Parse("0 10 40 0 #99000000") });
        }
        root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, Child = stage });
        w.Content = root;
        return stage;
    }
    static Grid Card(Window w, string titleEn, string titleAr, double width, Control body, Control foot) => Card(w, titleEn, titleAr, width, body, foot, out _);

    /// English, then Arabic under it at 0.7 of the size; ✕ ○ ▣ ☰ become button pictures
    static StackPanel Bi(string en, string ar, double size, IBrush fg, bool bold = false, double arScale = 0.7, HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var sp = new StackPanel { HorizontalAlignment = align };
        var a = Prompts.Rich(en, size, fg, false); a.HorizontalAlignment = align; sp.Children.Add(a);
        if (!Lang.En && ar != en) { var b = Prompts.Rich(ar, size * arScale, fg, true); b.HorizontalAlignment = align; sp.Children.Add(b); }   // English: no Arabic line under it (nor when both say the same: a player's name)
        if (bold) foreach (var t in sp.GetLogicalDescendants().OfType<TextBlock>()) t.FontWeight = FontWeight.SemiBold;
        return sp;
    }

    /// a short notice at the top of the screen over the game, not taking the focus (like Windows Notice: e.g. play time almost over)
    public static void Notice(string en, string ar, int ms, Battery? batt = null)
    {
        try
        {
            if (batt != null) { BattNotice(en, ar, ms, batt); return; }
            var w = new Window { Background = Ui.B("#1A1D25"), FontFamily = Ui.Font, SystemDecorations = SystemDecorations.None, Topmost = true, CanResize = false, ShowActivated = false, ShowInTaskbar = false, Title = "Oasis Play",
                SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.Manual, BorderBrush = Ui.B("#FFB062"), BorderThickness = new Thickness(4) };
            var sp = Bi(en, ar, 34, Brushes.White, true, 0.9); sp.Margin = new Thickness(40, 18); w.Content = sp;
            w.Opened += (_, _) => { var s = w.Screens.Primary?.Bounds ?? new PixelRect(0, 0, 1920, 1080); var sc = w.Screens.Primary?.Scaling ?? 1; w.Position = new PixelPoint(s.X + (int)((s.Width - w.Bounds.Width * sc) / 2), s.Y + (int)(s.Height * 0.04)); };
            w.Show();
            DispatcherTimer.RunOnce(() => w.Close(), TimeSpan.FromMilliseconds(ms));
            Test(w, "notice");
        }
        catch (Exception x) { Ui.Log("notice: " + x.Message); }
    }

    /// a low battery: a rounded panel in the menu's colours, the badge at the start side and the words beside it (as on Windows: Menu.cs BattPicture)
    static void BattNotice(string en, string ar, int ms, Battery batt)
    {
        bool rtl = !Lang.En;
        var w = new Window { Background = Brushes.Transparent, TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent }, FontFamily = Ui.Font, SystemDecorations = SystemDecorations.None, Topmost = true, CanResize = false, ShowActivated = false, ShowInTaskbar = false, Title = "Oasis Play",
            SizeToContent = SizeToContent.Manual, WindowStartupLocation = WindowStartupLocation.Manual };
        var s = w.Screens.Primary?.Bounds ?? new PixelRect(0, 0, 1920, 1080); double sc = w.Screens.Primary?.Scaling ?? 1, k = s.Height / sc / 1080;   // (the same part of every screen)
        w.Width = Math.Min(806 * k, s.Width / sc); w.Height = 81 * k;
        var t = new TextBlock { Text = rtl ? ar : en, FontSize = 25 * k, FontWeight = FontWeight.Medium, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Start, FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var badge = BattBadge.Make(batt, 40 * k); var g = new Grid { ColumnDefinitions = new ColumnDefinitions(rtl ? "*,Auto" : "Auto,*"), FlowDirection = FlowDirection.LeftToRight };
        Grid.SetColumn(badge, rtl ? 1 : 0); Grid.SetColumn(t, rtl ? 0 : 1); t.Margin = new Thickness(rtl ? 0 : 28 * k, 0, rtl ? 28 * k : 0, 0); g.Children.Add(badge); g.Children.Add(t);
        w.Content = new Border { Background = Ui.B("#F8171A20"), CornerRadius = new CornerRadius(22 * k), Padding = new Thickness(28 * k, 0), Child = g };
        w.Position = new PixelPoint(s.X + (int)((s.Width - w.Width * sc) / 2), s.Y + (int)(s.Height * 0.04));
        w.Show(); DispatcherTimer.RunOnce(() => w.Close(), TimeSpan.FromMilliseconds(ms)); Test(w, "notice");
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
    /// the mouse on a picker's rows: pointing selects one, a click chooses it (a player with no controller)
    static void Mouse(List<Border> rows, Action<int> point, Action<int> click)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            int k = i;
            rows[k].PointerEntered += (_, _) => point(k);
            rows[k].PointerPressed += (_, e) => { e.Handled = true; click(k); };
        }
    }
    /// a choice on the controller (titled "Which version?" unless another title is given: "Online", "Who are you?")
    public static void PickVersion(List<(string file, string en, string ar)> v, Action<int> done, string titleEn = "Which version?", string titleAr = "أي نسخة؟")
    {
        var w = Screen(); int sel = 0; bool closed = false;
        var body = new StackPanel { Margin = new Thickness(12, 0) }; var rows = new List<Border>();
        foreach (var (_, en, ar) in v) { var b = Row(en, ar); rows.Add(b); body.Children.Add(b); }
        // many rows (Who are you?, many players): the list scrolls, the chosen one in sight (wider than the rows: their outline is not cut)
        var list = new ScrollViewer { Content = body, MaxHeight = M ? 7 * 88 : 8 * 66, Margin = new Thickness(-12, 0), VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden };
        Card(w, titleEn, titleAr, 800, list, Foot());
        void Paint() { for (int i = 0; i < rows.Count; i++) Mark(rows[i], i == sel); rows[sel].BringIntoView(); }
        Paint();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(int r) { if (closed) return; closed = true; t.Stop(); w.Close(); Ui.Log("version picker: " + (r < 0 ? "back" : v[r].en)); done(r); }
        t.Tick += (_, _) =>
        {
            int hit = Pads.Poll(); if (hit < 0) return; int btn = hit % 100;
            if (btn is Pads.Up) { sel = (sel + rows.Count - 1) % rows.Count; Paint(); }
            else if (btn is Pads.Down) { sel = (sel + 1) % rows.Count; Paint(); }
            else if (btn is Pads.South or Pads.Start) Finish(sel);
            else if (btn is Pads.East) Finish(-1);
        };
        w.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Up) { sel = (sel + rows.Count - 1) % rows.Count; Paint(); } else if (e.Key == Avalonia.Input.Key.Down) { sel = (sel + 1) % rows.Count; Paint(); } else if (e.Key is Avalonia.Input.Key.Enter or Avalonia.Input.Key.Space) Finish(sel); else if (e.Key is Avalonia.Input.Key.Escape or Avalonia.Input.Key.Back) Finish(-1); };
        Mouse(rows, i => { sel = i; Paint(); }, Finish);
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); Shot.Activate(w);
        Test(w, "version");
    }

    /// a question before a game starts (e.g. its BIOS is missing), like Windows InGameMenu.Ask: what it is about in gold on top,
    /// then the choices, with the selected one's hint (English, Arabic) under them. done gets the choice, or -1 for ○ (back).
    public static void Ask(string titleEn, string titleAr, string infoEn, string infoAr, (string en, string ar, string hintEn, string hintAr)[] opts, Action<int> done)
    {
        var w = Screen(); int sel = 0; bool closed = false;
        var body = new StackPanel();
        var info = Lines(infoEn, infoAr, M ? 22 : 24, new SolidColorBrush(Teal)); info.Margin = new Thickness(2, M ? -18 : 0, 2, M ? 22 : 14); body.Children.Add(info);   // what it is about
        var rows = new List<Border>();
        foreach (var o in opts) { var b = Row(o.en, o.ar); rows.Add(b); body.Children.Add(b); }
        bool hints = opts.Any(o => o.hintEn != "");
        var hintBox = new ContentControl { MinHeight = M || !hints ? 0 : Lang.En ? 40 : 76 };   // the chosen row's hint (the menu's style: in the bar)
        Card(w, titleEn, titleAr, 1000, body, Foot(), out _, hintBox);
        void Paint()
        {
            for (int i = 0; i < rows.Count; i++) Mark(rows[i], i == sel);
            hintBox.Content = Both ? Meet(opts[sel].hintAr, opts[sel].hintEn, 20, 17, Dim, EnDim) : M ? T(Rtl && opts[sel].hintAr != "" ? opts[sel].hintAr : opts[sel].hintEn, 22, Dim, false, Rtl) : Lines(opts[sel].hintEn, opts[sel].hintAr, 21, A(Cream, 0.75));
        }
        Paint();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(int r) { if (closed) return; closed = true; t.Stop(); w.Close(); Ui.Log($"ask ({titleEn}): " + (r < 0 ? "back" : opts[r].en)); done(r); }
        t.Tick += (_, _) =>
        {
            int hit = Pads.Poll(); if (hit < 0) return; int btn = hit % 100;
            if (btn is Pads.Up) { sel = (sel + rows.Count - 1) % rows.Count; Paint(); }
            else if (btn is Pads.Down) { sel = (sel + 1) % rows.Count; Paint(); }
            else if (btn is Pads.South) Finish(sel);
            else if (btn is Pads.East) Finish(-1);
        };
        w.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Up) { sel = (sel + rows.Count - 1) % rows.Count; Paint(); } else if (e.Key == Avalonia.Input.Key.Down) { sel = (sel + 1) % rows.Count; Paint(); } else if (e.Key is Avalonia.Input.Key.Enter or Avalonia.Input.Key.Space) Finish(sel); else if (e.Key is Avalonia.Input.Key.Escape or Avalonia.Input.Key.Back) Finish(-1); };
        Mouse(rows, i => { sel = i; Paint(); }, Finish);
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); Shot.Activate(w);
        Test(w, "ask");
    }

    // ---------------- who's playing
    public static void PickPlayers(int max, Action<List<int>> done, int demo = 0)   // demo: rows to show with no controllers (picker-demo)
    {
        int n = Math.Max(Math.Min(Pads.List.Count, max), demo); var order = new List<int>(); bool confirm = false, closed = false; var started = DateTime.Now; DateTime? doneAt = null;
        var w = Screen();
        // the redesign's look (as "Who are you?"): the night oasis behind, a circle per player in their controller's colour with their
        // number; the one to press now bigger with the sand ring, the ones in with a tick and their controller's name, the rest faint
        string[] colors = { "#4A8CFF", "#FF6B6B", "#4FD18B", "#F2C94C" };
        // (a picture with no controllers: picker-demo players, OASIS_FAKE_JOINED=n shows the first n in)
        string[] demoPads = { "DualSense Wireless Controller", "Xbox Wireless Controller", "DualShock 4", "Xbox Series Controller" };
        if (demo > 0 && Pads.List.Count == 0 && int.TryParse(Environment.GetEnvironmentVariable("OASIS_FAKE_JOINED"), out var fj)) for (int k = 0; k < Math.Min(fj, n); k++) order.Add(k);
        string PadName(int pad) => pad < Pads.List.Count ? Pads.List[pad].Name : demoPads[pad % demoPads.Length];
        var stage = new Grid { Width = 1920, Height = 1080, ClipToBounds = true };
        if (CardArt() is { } art) stage.Children.Add(new Border { Margin = new Thickness(-30), Background = new ImageBrush(art) { Stretch = Stretch.UniformToFill }, Effect = new BlurEffect { Radius = 7 } });
        stage.Children.Add(new Border { Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#9A0D0F13"), 0), new GradientStop(Color.Parse("#C40D0F13"), 1) } } });
        var col = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 120) };
        var head = new TextBlock { FontSize = 60, FontWeight = FontWeight.SemiBold, Foreground = Ui.B("#F4F1EC"), HorizontalAlignment = HorizontalAlignment.Center };
        var sub = new TextBlock { FontSize = 24, Foreground = Dim, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 60), FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        col.Children.Add(head); col.Children.Add(sub);
        const double d = 150; double step = Math.Min(330, 1760.0 / Math.Max(1, n));
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var cells = new List<(Border circle, TextBlock mark, Border ring, TextBlock name, TextBlock tag)>();
        for (int i = 0; i < n; i++)
        {
            var mark = new TextBlock { FontSize = 64, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
            // (the tick drawn, not a font's ✓: the Arabic font has none)
            var tick = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M2,9 L7,14 L16,3"), Stroke = Ui.B("#15171D"), StrokeThickness = 8, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, Stretch = Stretch.Uniform, Width = 58, Height = 46, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var face = new Grid(); face.Children.Add(mark); face.Children.Add(tick);
            var circle = new Border { Width = d, Height = d, CornerRadius = new CornerRadius(d), BorderThickness = new Thickness(3), Child = face, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var ring = new Border { CornerRadius = new CornerRadius(400), BorderBrush = Sand, BorderThickness = new Thickness(5), Padding = new Thickness(5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Child = new Border { CornerRadius = new CornerRadius(400), Background = Ui.B("#14161C"), Padding = new Thickness(3), Child = new Border { Width = d * 1.18 - 8, Height = d * 1.18 - 8 } } };
            var holder = new Grid { Width = d * 1.18 + 26, Height = d * 1.18 + 26, HorizontalAlignment = HorizontalAlignment.Center }; holder.Children.Add(ring); holder.Children.Add(circle);
            var name = new TextBlock { Text = Lang.Tr($"اللاعب {i + 1}", $"Player {i + 1}"), FontSize = 30, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0), FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            var tag = new TextBlock { FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = step - 30, Margin = new Thickness(0, 6, 0, 0), FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            var sp = new StackPanel(); sp.Children.Add(holder); sp.Children.Add(name); sp.Children.Add(tag);
            row.Children.Add(new Border { Width = step, Child = sp, FlowDirection = FlowDirection.LeftToRight }); cells.Add((circle, mark, ring, name, tag));
        }
        col.Children.Add(row); stage.Children.Add(new LayoutTransformControl { LayoutTransform = new ScaleTransform(PickK, PickK), Child = col, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });   // (medium leaning small, as the games screen)
        var bar = new Grid { Background = Ui.B("#E60D0F13"), Height = 76, VerticalAlignment = VerticalAlignment.Bottom }; stage.Children.Add(bar);
        w.Content = new Viewbox { Stretch = Stretch.Uniform, Child = stage };
        void Refresh()
        {
            head.Text = confirm ? Lang.Tr("كذا تمام؟", "All set?") : Lang.Tr("مين يلعب؟", "Who's playing?");
            sub.Text = confirm ? Lang.Tr("هذا ترتيب اللاعبين في اللعبة.", "This is the players' order in the game.") : Lang.Tr("كل لاعب يضغط أي زر في يده، بالدور.", "Each player presses a button on their controller, in turn.");
            bar.Children.Clear();
            var keys = Prompts.Rich(confirm ? Lang.Tr("✕ ابدأ اللعب      ○ تراجع      ▣ من جديد", "✕ Play      ○ Back      ▣ Start over") : Lang.Tr("○ تراجع      ▣ من جديد      ☰ العب باللي دخلوا", "○ Back      ▣ Start over      ☰ Play with who's in"), 20, Brushes.White, Rtl);
            keys.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left; keys.VerticalAlignment = VerticalAlignment.Center; keys.Margin = new Thickness(56, 0); bar.Children.Add(keys);
            for (int i = 0; i < n; i++)
            {
                var (circle, mark, ring, name, tag) = cells[i]; var c = Color.Parse(colors[i % 4]);
                bool inn = i < order.Count, now = !confirm && i == order.Count; double dd = now ? d * 1.18 : d;
                circle.Width = circle.Height = dd; circle.Opacity = 1;
                ring.IsVisible = now; ring.BoxShadow = now ? BoxShadows.Parse("0 0 34 6 #66FFB062") : default;
                var tk = ((Grid)circle.Child!).Children[1]; tk.IsVisible = inn; mark.IsVisible = !inn;
                if (inn) { circle.Background = new SolidColorBrush(c); circle.BorderBrush = Brushes.Transparent; mark.Foreground = Ui.B("#15171D"); tag.Text = PadName(order[i]); tag.Foreground = Dim; name.Foreground = Ui.B("#F4F1EC"); }
                else if (now) { circle.Background = new SolidColorBrush(c); circle.BorderBrush = Brushes.Transparent; mark.Text = $"{i + 1}"; mark.Foreground = Ui.B("#15171D"); tag.Text = Lang.Tr("اضغط أي زر…", "Press any button…"); tag.Foreground = Sand; name.Foreground = Ui.B("#F4F1EC"); }
                else { circle.Background = new SolidColorBrush(Color.FromArgb(0x14, c.R, c.G, c.B)); circle.BorderBrush = new SolidColorBrush(Color.FromArgb(0x88, c.R, c.G, c.B)); mark.Text = $"{i + 1}"; mark.Foreground = new SolidColorBrush(c);
                       tag.Text = confirm ? Lang.Tr("ما دخل", "Not in") : Lang.Tr("ينتظر…", "Waiting…"); tag.Foreground = Ui.B("#66F4F1EC"); name.Foreground = Ui.B("#99F4F1EC"); }
                name.FontSize = now ? 34 : 30;
            }
        }
        Refresh();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish() { if (closed) return; closed = true; t.Stop(); w.Close(); var r = order.Count > 0 ? order : new List<int> { 0 }; Ui.Log("players: " + string.Join(" > ", r.Select(PadName))); done(r); }
        t.Tick += (_, _) =>
        {
            if (doneAt != null && DateTime.Now >= doneAt) { Finish(); return; }
            if ((DateTime.Now - started).TotalSeconds > 60) { Finish(); return; }   // nobody pressed: the first pad is player 1
            int hit = Pads.Poll(); if (hit < 0 || doneAt != null) return;
            int pad = hit / 100, btn = hit % 100; bool joined = order.Contains(pad);
            if (btn == Pads.Back) { order.Clear(); confirm = false; Refresh(); return; }                                   // Select: start over
            if (btn == Pads.East && joined) { order.RemoveAt(order.Count - 1); confirm = false; Refresh(); return; }        // ○: undo the last one
            if (confirm)
            {
                if (joined && btn is Pads.South or Pads.Start) { doneAt = DateTime.Now.AddMilliseconds(150); return; }
                if (!joined && order.Count < n) { order.Add(pad); Refresh(); }                                             // a late player joins while there is room
                return;
            }
            if (btn == Pads.Start && joined) { confirm = true; Refresh(); return; }                                         // play with the ones who joined
            if (!joined) { order.Add(pad); if (order.Count == n) confirm = true; Refresh(); }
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
        // one line under each circle: admin, a child's time today (out of time: faded, in red), or own saves (like Windows players.ps1)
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
        void Ask() => Who(tiles, sel, i =>
        {
            if (i < 0) { if (must) Ask(); else done(false); return; }
            var p = here[i]; sel = i;
            void Keep() { var (o, _, l) = Players.Load(); Players.Save(o, p.id, l); Ui.Log("player: " + p.name); done(true); }
            if (p.code == "") Keep();
            else EnterCode(p.name + "'s code", "رمز " + p.name, presses => Players.CodeHash(p.id, presses) == p.code, ok => { if (ok) Keep(); else Ask(); });
        });
        Ask();
    }

    // ---------------- "Who are you?" in the redesign's look (the n3 picture; Windows MenuLooks.cs PaintWho): a big round circle per player
    // in their own colour with their first letter, the name and one line under it, the chosen one bigger with a sand ring and a glow
    public class WhoTile { public string Name = "", En = "", Ar = "", Color = ""; public bool Faded, Locked; }
    static readonly string[] WhoColors = { "#FFB062", "#FF6B93", "#2F7A6E", "#8A93AA", "#6E8BFF", "#C98BFF" };
    /// medium leaning small (0.8), as the games screen; a handheld's own screen (MenuWindow.SmallScreen): as drawn
    static double PickK => MenuWindow.SmallScreen() ? 1 : 0.8;
    public static void Who(List<WhoTile> tiles, int sel, Action<int> done)
    {
        var w = Screen(); bool closed = false; int n = tiles.Count; sel = Math.Clamp(sel, 0, Math.Max(0, n - 1));
        var stage = new Grid { Width = 1920, Height = 1080, ClipToBounds = true };
        // the night oasis behind it, slightly blurred (the redesign's picture), not what was on the screen: it opens over the desktop too
        if (CardArt() is { } art) stage.Children.Add(new Border { Margin = new Thickness(-30), Background = new ImageBrush(art) { Stretch = Stretch.UniformToFill }, Effect = new BlurEffect { Radius = 7 } });
        stage.Children.Add(new Border { Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#9A0D0F13"), 0), new GradientStop(Color.Parse("#C40D0F13"), 1) } } });
        var col = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 120) };
        col.Children.Add(new TextBlock { Text = Lang.Tr("مين أنت؟", "Who are you?"), FontSize = 60, FontWeight = FontWeight.SemiBold, Foreground = Ui.B("#F4F1EC"), HorizontalAlignment = HorizontalAlignment.Center });
        col.Children.Add(new TextBlock { Text = Lang.Tr("كل لاعب له ملفات حفظه، ويكمل من مكانه.", "Every player has their own saves and goes on where they left off."), FontSize = 24, Foreground = Dim, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 50), FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight });
        double d = n <= 4 ? 170 : n <= 6 ? 150 : 120, step = Math.Min(290, 1760.0 / Math.Max(1, n)); if (step < d + 40) d = step - 40;
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var cells = new List<(Border cell, Border circle, Border ring, TextBlock name)>();
        for (int i = 0; i < n; i++)
        {
            var it = tiles[i]; IBrush fill; try { fill = Ui.B(it.Color != "" ? it.Color : WhoColors[i % WhoColors.Length]); } catch { fill = Ui.B(WhoColors[i % WhoColors.Length]); }
            var letter = new TextBlock { Text = it.Name.Trim().Length > 0 ? it.Name.Trim()[..1] : "?", FontSize = d * 0.47, Foreground = Ui.B("#15171D"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -d * 0.06, 0, 0) };
            var circle = new Border { Width = d, Height = d, CornerRadius = new CornerRadius(d), Background = fill, Opacity = it.Faded ? 0.6 : 1, Child = letter, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var ring = new Border { CornerRadius = new CornerRadius(400), BorderBrush = Sand, BorderThickness = new Thickness(5), Padding = new Thickness(5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Child = new Border { CornerRadius = new CornerRadius(400), Background = Ui.B("#14161C"), Padding = new Thickness(3), Child = new Border { Width = d, Height = d } } };
            var holder = new Grid { Width = d * 1.18 + 26, Height = d * 1.18 + 26 }; holder.Children.Add(ring); holder.Children.Add(circle);
            if (it.Locked)   // a code to type: a small lock at the circle's lower end side
            {
                double ld = d * 0.31; var lk = new Border { Width = ld, Height = ld, CornerRadius = new CornerRadius(ld), Background = Ui.B("#1E263C"), HorizontalAlignment = Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = Rtl ? new Thickness((holder.Width - d) / 2 - ld * 0.2, 0, 0, (holder.Height - d) / 2 + d * 0.07) : new Thickness(0, 0, (holder.Width - d) / 2 - ld * 0.2, (holder.Height - d) / 2 + d * 0.07),
                    Child = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M3,7 L3,5 A3,3 0 0 1 9,5 L9,7 M1.5,7 L10.5,7 L10.5,13 L1.5,13 Z"), Stroke = Ui.B("#C8CDDC"), StrokeThickness = 1.3, Stretch = Stretch.Uniform, Width = ld * 0.42, Height = ld * 0.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                holder.Children.Add(lk);
            }
            var name = new TextBlock { Text = it.Name, FontSize = 30, FontWeight = FontWeight.SemiBold, Foreground = it.Faded ? Ui.B("#82F4F1EC") : Ui.B("#F4F1EC"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            var tag = new TextBlock { Text = Rtl ? it.Ar : it.En, FontSize = 20, Foreground = it.Faded ? Ui.B("#FF8A5C") : Dim, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
            var sp = new StackPanel(); sp.Children.Add(holder); sp.Children.Add(name); sp.Children.Add(tag);
            var cell = new Border { Width = step, Background = Brushes.Transparent, Child = sp, FlowDirection = FlowDirection.LeftToRight };
            if (Rtl) { name.FlowDirection = tag.FlowDirection = FlowDirection.RightToLeft; }
            row.Children.Add(cell); cells.Add((cell, circle, ring, name));
        }
        col.Children.Add(row);
        // medium leaning small, as "Who's playing?" and the games screen: the whole column at 0.8
        stage.Children.Add(new LayoutTransformControl { LayoutTransform = new ScaleTransform(PickK, PickK), Child = col, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        // the menu's bar at the bottom: the buttons at the start side
        var bar = new Grid { Background = Ui.B("#E60D0F13"), Height = 76, VerticalAlignment = VerticalAlignment.Bottom };
        var keys = Prompts.Rich(Rtl ? "✕ هذا أنا      ◀ ▶ غيّر      ○ رجوع" : "✕ That's me      ◀ ▶ Change      ○ Back", 20, Brushes.White, Rtl);
        keys.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left; keys.VerticalAlignment = VerticalAlignment.Center; keys.Margin = new Thickness(56, 0);
        bar.Children.Add(keys); stage.Children.Add(bar);
        w.Content = new Viewbox { Stretch = Stretch.Uniform, Child = stage };
        void Paint()
        {
            for (int i = 0; i < n; i++)
            {
                var (_, circle, ring, name) = cells[i]; bool on = i == sel; double dd = on ? d * 1.18 : d;
                circle.Width = circle.Height = dd; ((TextBlock)circle.Child!).FontSize = dd * 0.47;
                ring.IsVisible = on; ((Border)((Border)ring.Child!).Child!).Width = ((Border)((Border)ring.Child!).Child!).Height = dd - 8;
                ring.BoxShadow = on ? BoxShadows.Parse("0 0 34 6 #66FFB062") : default;
                name.FontSize = on ? 34 : 30;
            }
        }
        Paint();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(int r) { if (closed) return; closed = true; t.Stop(); w.Close(); Ui.Log("who: " + (r < 0 ? "back" : tiles[r].Name)); done(r); }
        void Move(int by) { if (n == 0) return; sel = (sel + by + n) % n; Paint(); }
        // left / right as they look (Arabic: the first player at the right), up / down too
        t.Tick += (_, _) =>
        {
            int hit = Pads.Poll(); if (hit < 0) return; int btn = hit % 100;
            if (btn == Pads.Up || btn == (Rtl ? Pads.Right : Pads.Left)) Move(-1);
            else if (btn == Pads.Down || btn == (Rtl ? Pads.Left : Pads.Right)) Move(1);
            else if (btn is Pads.South or Pads.Start) Finish(sel);
            else if (btn is Pads.East) Finish(-1);
        };
        w.KeyDown += (_, e) =>
        {
            var k = e.Key;
            if (k == Avalonia.Input.Key.Up || k == (Rtl ? Avalonia.Input.Key.Right : Avalonia.Input.Key.Left)) Move(-1);
            else if (k == Avalonia.Input.Key.Down || k == (Rtl ? Avalonia.Input.Key.Left : Avalonia.Input.Key.Right)) Move(1);
            else if (k is Avalonia.Input.Key.Enter or Avalonia.Input.Key.Space) Finish(sel);
            else if (k is Avalonia.Input.Key.Escape or Avalonia.Input.Key.Back) Finish(-1);
        };
        Mouse(cells.Select(c => c.cell).ToList(), i => { sel = i; Paint(); }, Finish);
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); Shot.Activate(w);
        Test(w, "who");
    }
    /// a player's code: 4 presses of ✕ ○ ▢ △ and the D-pad, shown as dots; Select starts it again, Start goes back
    public static void EnterCode(string titleEn, string titleAr, Func<string[], bool> check, Action<bool> done)
    {
        var w = Screen(); bool closed = false; var got = new List<string>();
        var names = new Dictionary<int, string> { [Pads.South] = "cross", [Pads.East] = "circle", [Pads.West] = "square", [Pads.North] = "triangle", [Pads.Up] = "up", [Pads.Down] = "down", [Pads.Left] = "left", [Pads.Right] = "right" };
        var body = new StackPanel();
        var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22, HorizontalAlignment = HorizontalAlignment.Center, Height = 60 }; body.Children.Add(dots);
        var info = new ContentControl { HorizontalAlignment = HorizontalAlignment.Center, Height = 60 }; body.Children.Add(info);
        // the same code is typed as numbers in Settings: each button's number (like Windows)
        // (the pad's own pictures, the D-pad too; left to right in Arabic too, like every button combo)
        var keys = Prompts.Rich("✕ 1    ○ 2    □ 3    △ 4    ⇧ 5    ⇩ 6    ◀ 7    ▶ 8", 30, Dim, false); keys.HorizontalAlignment = HorizontalAlignment.Center; keys.Height = 60; keys.Margin = new Thickness(0, 4, 0, 0); body.Children.Add(keys);
        Card(w, titleEn, titleAr, 800, body, FootText("▣ Start again     ☰ Back", "▣ من جديد     ☰ رجوع"));
        void Paint(bool wrong = false)
        {
            dots.Children.Clear();
            for (int i = 0; i < 4; i++) dots.Children.Add(new Avalonia.Controls.Shapes.Ellipse { Width = 24, Height = 24, VerticalAlignment = VerticalAlignment.Center, Fill = i < got.Count ? Brushes.White : null, Stroke = i < got.Count ? null : Dim, StrokeThickness = 3 });
            string ar = wrong ? "الرمز غلط. جرّب مرة ثانية" : "اضغط أزرار رمزك", en = wrong ? "Wrong code. Try again" : "Press your code's buttons";
            info.Content = Both ? Meet(ar, en, 24, 20, new SolidColorBrush(Teal), new SolidColorBrush(Teal, 0.78))
                : new TextBlock { Text = Lang.Tr(ar, en), FontSize = 25, Foreground = new SolidColorBrush(Teal), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        }
        Paint();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(bool ok) { if (closed) return; closed = true; t.Stop(); w.Close(); done(ok); }
        t.Tick += (_, _) =>
        {
            int hit = Pads.Poll(); if (hit < 0) return; int btn = hit % 100;
            if (btn == Pads.Start) { Finish(false); return; }
            if (btn == Pads.Back) { got.Clear(); Paint(); return; }
            if (!names.TryGetValue(btn, out var n)) return;
            got.Add(n); Paint();
            if (got.Count < 4) return;
            if (check(got.ToArray())) Finish(true); else { got.Clear(); Paint(true); }
        };
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); Shot.Activate(w);
        Test(w, "code");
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
