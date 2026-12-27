// The keyboard on the screen (his ask, 0.32.0): every box to write in can be filled with the controller, the mouse or a finger. It opens
// with ✕ / A on a box (PadNav), a touch on it, or the small keyboard at its end; the games' search opens it too. What is written shows on
// its own line over the keys (the box may be behind it) and in the box at once. Arabic, English and symbols; a real keyboard still writes.
// In a big window it is a layer over the window's bottom; for a small dialog, a window of its own at the bottom of the same screen.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace OasisPlay;

public sealed class ScreenKeys : Border
{
    /// the one that is open now: the controller's presses are its own then (PadNav.Act, LibraryWindow.Press)
    public static ScreenKeys? On { get; private set; }

    // the rows as on a real keyboard, left to right in both languages. Shift: capitals; the Arabic letters' other shapes
    static readonly string[] En = { "1234567890-_", "qwertyuiop@.", "asdfghjkl'", "zxcvbnm,&!" };
    static readonly string[] Ar = { "1234567890أإ", "ضصثقفغعهخحجد", "شسيبلاتنمكط", "ئءؤرىةوزظذآ" };
    static readonly string[] Sym = { "1234567890", "!@#$%^&*()", "-_=+/\\|~`\"", ":;,.?'<>[]{}" };
    const string ArFrom = "جكبفز", ArTo = "چگپڤژ";

    readonly TextBox? box; readonly Action<string>? changed; readonly Action? done;
    readonly Border line; readonly TextBlock shown; readonly StackPanel rows; readonly double u; readonly bool day;
    readonly List<List<(Border b, Action press)>> keys = new();
    string text; string layout; string letters; bool shift, peek; int r = 2, c; Action? close;

    IBrush P(string dark, string light) => new SolidColorBrush(Color.Parse(day ? light : dark));
    IBrush Ink => P("#F4F1EC", "#1D1A16"); IBrush Ink2 => P("#B9B4AC", "#5E574D"); IBrush Key => P("#14FFFFFF", "#0F000000"); IBrush KeyDark => P("#08FFFFFF", "#1C000000"); IBrush Edge => P("#22FFFFFF", "#22000000");

    ScreenKeys(TextBox? box, string start, string title, bool latin, double u, bool day, Action<string>? changed, Action? done)
    {
        this.box = box; this.changed = changed; this.done = done; this.u = u; this.day = day; text = start;
        layout = letters = latin || Lang.En ? "en" : "ar";
        Background = P("#161A21", "#F7F3EC"); BorderBrush = Edge; BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(24 * u); Padding = new Thickness(20 * u, 16 * u);
        FlowDirection = FlowDirection.LeftToRight; Focusable = false; Width = 1180 * u;
        var sp = new StackPanel { Spacing = 10 * u }; Child = sp;
        if (title != "") sp.Children.Add(new TextBlock { Text = title, FontSize = Ds.Small * u, Foreground = Ink2, HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right });
        shown = new TextBlock { FontSize = Ds.Tab * u * 1.15, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.None };
        line = new Border { Height = 54 * u, CornerRadius = new CornerRadius(14 * u), Background = P("#40000000", "#FFFFFFFF"), BorderBrush = new SolidColorBrush(Ds.RingColor(day)), BorderThickness = new Thickness(2 * u), Padding = new Thickness(16 * u, 0), ClipToBounds = true, Child = shown };
        sp.Children.Add(line);
        rows = new StackPanel { Spacing = 8 * u }; sp.Children.Add(rows);
        var hints = Ds.Keys(Lang.Tr("✕ اكتب      □ امسح حرف      △ مسافة      Ⓛ حروف ثانية      Ⓡ اللغة      ☰ تم      ○ اقفل", "✕ Type      □ Delete      △ Space      Ⓛ Shift      Ⓡ Language      ☰ Done      ○ Close"),
            Ink, Ink2, !Lang.En, u * 0.86, Lang.Tr("[Enter] تم      [Esc] اقفل", "[Enter] Done      [Esc] Close"));
        hints.HorizontalAlignment = Lang.En ? HorizontalAlignment.Right : HorizontalAlignment.Left; sp.Children.Add(hints);
        Fill(); Say();
    }

    // ---------------- opening
    /// for a box to write in (w: its window)
    public static void For(Window w, TextBox t)
    {
        if (On != null || t.IsReadOnly || !t.IsEffectivelyEnabled) return;
        bool latin = t.FlowDirection == FlowDirection.LeftToRight && (t.Parent as StyledElement)?.GetValue(FlowDirectionProperty) != FlowDirection.LeftToRight || t.PasswordChar != default;
        Open(w, t, t.Text ?? "", (t.Watermark ?? "").Trim('\u200E', '\u200F'), latin, Ui.Day, null, null);
    }
    /// for something that is no box (the games' search): every change is told
    public static void For(Window w, string start, string title, bool day, Action<string> changed, Action? done = null)
    { if (On == null) Open(w, null, start, title, true, day, changed, done); }   // (the games' names are English)

    static void Open(Window w, TextBox? box, string start, string title, bool latin, bool day, Action<string>? changed, Action? done)
    {
        double W = w.ClientSize.Width, H = w.ClientSize.Height;
        if (W >= 900 && H >= 560 && OverlayLayer.GetOverlayLayer(w) is { } layer)
        {
            // a big window: a layer over its bottom (over the hint bar), nothing else in the window takes a click while it is open
            double u = Math.Min(Ds.Unit(W, H, MenuWindow.SmallScreen()), Math.Min((W - 24) / 1180, H * 0.62 / 480));
            var k = new ScreenKeys(box, start, title, latin, u, day, changed, done);
            var hold = new Panel { Background = Brushes.Transparent, Children = { k } };   // (a click beside it closes it, what is written stays)
            k.HorizontalAlignment = HorizontalAlignment.Center; k.VerticalAlignment = VerticalAlignment.Bottom; k.Margin = new Thickness(0, 0, 0, 14 * u);
            void Size() { hold.Width = w.ClientSize.Width; hold.Height = w.ClientSize.Height; }
            void Sized(object? s, AvaloniaPropertyChangedEventArgs e) { if (e.Property == TopLevel.ClientSizeProperty) Size(); }
            hold.PointerPressed += (_, e) => { if (ReferenceEquals(e.Source, hold)) { e.Handled = true; k.Shut(); } };
            Size(); w.PropertyChanged += Sized; layer.Children.Add(hold); On = k;
            w.FocusManager?.ClearFocus();   // (nothing writes in the box twice, and no keyboard of the system's comes up beside this one)
            void Down(object? s, KeyEventArgs e) { if (!e.Handled) k.KeyIn(e); }
            void Typed(object? s, TextInputEventArgs e) { if (!e.Handled) k.TextIn(e); }
            void Gone(object? s, EventArgs e) => k.Shut();
            w.AddHandler(KeyDownEvent, Down, RoutingStrategies.Tunnel); w.AddHandler(TextInputEvent, Typed, RoutingStrategies.Tunnel); w.Closed += Gone;
            k.close = () => { w.RemoveHandler(KeyDownEvent, Down); w.RemoveHandler(TextInputEvent, Typed); w.Closed -= Gone; w.PropertyChanged -= Sized; layer.Children.Remove(hold); };
            if (box != null) Reveal(box, w, H - k480(u));
        }
        else
        {
            // a small dialog: a window of its own at the bottom of that screen (always on top: over a games window that is on top itself, the
            // dialog is too without saying so, and the keys opened under both)
            var sc = w.Screens.ScreenFromWindow(w) ?? w.Screens.Primary; double s = sc?.Scaling ?? 1, sw = (sc?.Bounds.Width ?? 1920) / s, sh = (sc?.Bounds.Height ?? 1080) / s;
            double u = Math.Min(Ds.Unit(sw, sh, MenuWindow.SmallScreen()), Math.Min((sw - 24) / 1180, sh * 0.62 / 480));
            var k = new ScreenKeys(box, start, title, latin, u, day, changed, done);
            var d = new Window { Title = "Oasis Play", SystemDecorations = SystemDecorations.None, ShowInTaskbar = false, CanResize = false, SizeToContent = SizeToContent.WidthAndHeight, Background = Brushes.Transparent,
                TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent }, FontFamily = w.FontFamily, Content = k, WindowStartupLocation = WindowStartupLocation.Manual, Topmost = true, RequestedThemeVariant = w.ActualThemeVariant };
            void Place() { if (sc != null) d.Position = new PixelPoint(sc.Bounds.X + (int)((sc.Bounds.Width - d.Bounds.Width * s) / 2), sc.Bounds.Y + sc.Bounds.Height - (int)((d.Bounds.Height + 20 * u) * s)); }
            d.Opened += (_, _) => Place(); d.SizeChanged += (_, _) => Place();
            d.AddHandler(KeyDownEvent, (_, e) => k.KeyIn(e), RoutingStrategies.Tunnel); d.AddHandler(TextInputEvent, (_, e) => k.TextIn(e), RoutingStrategies.Tunnel);
            On = k; bool shut = false; k.close = () => { if (!shut) { shut = true; d.Close(); } };
            d.Closed += (_, _) =>
            {
                shut = true; k.Shut(); if (box == null) return;
                // (the dialog comes to the front again and takes back what had the focus before the keys: the highlight stays on this box)
                var at = DateTime.Now; Setup.PadNav.StayOn(w, box);
                void Front(object? s, EventArgs e) { w.Activated -= Front; if ((DateTime.Now - at).TotalSeconds < 2) Setup.PadNav.StayOn(w, box); }
                if (!w.IsActive) w.Activated += Front;
            };
            _ = d.ShowDialog(w);
        }
        Ui.Log("keyboard on the screen: opened" + (box == null ? " (search)" : ""));
        static double k480(double u) => 480 * u;
    }
    /// the box scrolled into the part of the window over the keys
    static void Reveal(TextBox t, Window w, double under)
    {
        if (t.TranslatePoint(new Point(0, t.Bounds.Height), w) is not { } p || p.Y < under - 20) return;
        if (t.FindAncestorOfType<ScrollViewer>() is not { } sv) return;
        double k = t.TranslatePoint(new Point(0, 0), w) is { } a && t.Bounds.Height > 0 ? (p.Y - a.Y) / t.Bounds.Height : 1;
        sv.Offset = new Vector(sv.Offset.X, sv.Offset.Y + (p.Y - under + 40) / Math.Max(0.1, k));
    }
    void Shut()
    {
        if (On != this) return; On = null; close?.Invoke(); Ui.Log("keyboard on the screen: closed"); done?.Invoke();
    }

    /// the small keyboard at the end of every box to write in, and a finger on a box (once, at the program's start)
    public static void Everywhere()
    {
        Control.LoadedEvent.AddClassHandler<TextBox>((t, _) =>
        {
            if (t.IsReadOnly || t.TemplatedParent != null || t.InnerRightContent != null) return;
            var b = new Border { Background = Brushes.Transparent, Padding = new Thickness(8, 0), Cursor = new Cursor(StandardCursorType.Hand), Child = Mark(18, t.Foreground ?? Brushes.Gray), VerticalAlignment = VerticalAlignment.Stretch, Opacity = 0.7 };
            ToolTip.SetTip(b, Lang.Tr("كيبورد على الشاشة", "Keyboard on the screen"));
            b.PointerPressed += (_, e) => { e.Handled = true; if (TopLevel.GetTopLevel(t) is Window w) For(w, t); };
            t.InnerRightContent = b;
        });
        InputElement.PointerReleasedEvent.AddClassHandler<TextBox>((t, e) =>
        {
            if (e.Pointer.Type == PointerType.Touch && !t.IsReadOnly && t.TemplatedParent == null && TopLevel.GetTopLevel(t) is Window w) Dispatcher.UIThread.Post(() => For(w, t));
        }, handledEventsToo: true);
    }
    /// a small keyboard, drawn
    static Control Mark(double size, IBrush ink) => new Viewbox { Width = size * 1.25, Height = size, VerticalAlignment = VerticalAlignment.Center, Child = new Avalonia.Controls.Shapes.Path
    { Data = Geometry.Parse("M3 5h18a2 2 0 0 1 2 2v10a2 2 0 0 1 -2 2H3a2 2 0 0 1 -2 -2V7a2 2 0 0 1 2 -2Z M5.5 9h0.01 M9 9h0.01 M12 9h0.01 M15 9h0.01 M18.5 9h0.01 M5.5 12h0.01 M9 12h0.01 M12 12h0.01 M15 12h0.01 M18.5 12h0.01 M8 15.5h8"), Stroke = ink, StrokeThickness = 1.8, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round } };

    // ---------------- the keys
    void Fill()
    {
        rows.Children.Clear(); keys.Clear();
        var set = layout == "ar" ? Ar : layout == "en" ? En : Sym;
        foreach (var l in set) Row(l.Select(ch => { var s = Shifted(ch); return (s, 1.0, (Action)(() => Type(s)), false); }).ToList());
        var last = new List<(string, double, Action, bool)>
        {
            ("⇧", 1.3, Shift, shift),
            (layout == "sym" ? (letters == "ar" ? "أ ب ج" : "abc") : "?!#", 1.3, () => Layout(layout == "sym" ? letters : "sym"), false),
            (letters == "ar" ? "English" : "عربي", 1.6, Language, false),
            (Lang.Tr("مسافة", "Space"), 3.6, () => Type(" "), false),
            ("⌫", 1.3, Delete, false),
            (Lang.Tr("امسح الكل", "Clear"), 1.6, Clear, false),
        };
        if (box is { } t && t.PasswordChar != default) last.Add((peek ? Lang.Tr("أخفها", "Hide") : Lang.Tr("أظهرها", "Show"), 1.3, () => { peek = !peek; Fill(); Say(); }, peek));
        last.Add((Lang.Tr("تم", "Done"), 1.8, Shut, true)); Row(last);
        r = Math.Clamp(r, 0, keys.Count - 1); c = Math.Clamp(c, 0, keys[r].Count - 1); Paint();
    }
    void Row(List<(string word, double w, Action press, bool lit)> list)
    {
        var g = new Grid { Height = 54 * u }; var at = new List<(Border, Action)>(); int row = keys.Count;
        for (int i = 0; i < list.Count; i++)
        {
            var (word, w, press, lit) = list[i]; g.ColumnDefinitions.Add(new ColumnDefinition(w, GridUnitType.Star)); int ci = i;
            bool wide = word.Length > 1;
            var b = new Border { Margin = new Thickness(3 * u, 0), CornerRadius = new CornerRadius(12 * u), BorderThickness = new Thickness(3 * u), Background = lit ? Ds.AccGrad : wide ? KeyDark : Key, Cursor = new Cursor(StandardCursorType.Hand), Tag = lit,
                Child = new TextBlock { Text = word, FontSize = (wide ? Ds.Label : Ds.Tab * 1.15) * u, FontWeight = Ds.Medium, Foreground = lit ? Ds.AccInk : Ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            MouseMoved.Over(b, () => { r = row; c = ci; Paint(); });
            b.PointerPressed += (_, e) => { e.Handled = true; r = row; c = ci; Paint(); press(); };
            Grid.SetColumn(b, i); g.Children.Add(b); at.Add((b, press));
        }
        rows.Children.Add(g); keys.Add(at);
    }
    void Paint()
    {
        var ring = new SolidColorBrush(Ds.RingColor(day));
        for (int i = 0; i < keys.Count; i++) for (int j = 0; j < keys[i].Count; j++) { var b = keys[i][j].b; bool on = i == r && j == c; b.BorderBrush = on ? (b.Tag is true ? Ink : ring) : Brushes.Transparent; }
    }
    string Shifted(char ch) => !shift ? ch.ToString() : layout == "ar" ? (ArFrom.IndexOf(ch) is >= 0 and var i ? ArTo[i] : ch).ToString() : layout == "en" ? char.ToUpperInvariant(ch).ToString() : ch.ToString();
    void Shift() { shift = !shift; Fill(); }
    void Layout(string l) { layout = l; if (l != "sym") letters = l; shift = false; Fill(); }
    void Language() => Layout(letters == "ar" ? "en" : "ar");

    // ---------------- what is written
    void Type(string s) { if (box is { MaxLength: > 0 and var m } && text.Length + s.Length > m) return; text += s; Tell(); if (shift) { shift = false; Fill(); } }
    void Delete() { if (text.Length == 0) return; int n = text.Length > 1 && char.IsLowSurrogate(text[^1]) ? 2 : 1; text = text[..^n]; Tell(); }
    void Clear() { if (text == "") return; text = ""; Tell(); }
    void Tell() { if (box != null) { box.Text = text; box.CaretIndex = text.Length; } changed?.Invoke(text); Say(); }
    void Say()
    {
        var t = box is { } b && b.PasswordChar != default && !peek ? new string('•', text.Length) : text;
        // (the line runs as its first letter does; nothing yet: as the letters on the keys)
        bool rtl = t.FirstOrDefault(char.IsLetter) is { } f && f != default ? f is >= '\u0590' and <= '\u08FF' : letters == "ar" && box?.PasswordChar is null or (char)0;
        shown.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; shown.HorizontalAlignment = rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        shown.Text = (t.Length > 60 ? "…" + t[^60..] : t) + "|";
    }

    // ---------------- the controller and a real keyboard
    /// a press of the controller's: up down left right, a, b, x, y, l1, r1, start
    public void Press(string p)
    {
        switch (p)
        {
            case "left": c = (c - 1 + keys[r].Count) % keys[r].Count; break;
            case "right": c = (c + 1) % keys[r].Count; break;
            case "up": case "down":
            {
                // to the key over / under it as they are seen (the rows have different numbers of keys)
                double at = Mid(keys[r][c].b); r = (r + (p == "down" ? 1 : -1) + keys.Count) % keys.Count;
                c = Enumerable.Range(0, keys[r].Count).MinBy(i => Math.Abs(Mid(keys[r][i].b) - at)); break;
            }
            case "a": keys[r][c].press(); return;
            case "b": Shut(); return;
            case "x": Delete(); return;
            case "y": Type(" "); return;
            case "l1": Shift(); return;
            case "r1": Language(); return;
            case "start": Shut(); return;
        }
        Paint();
        static double Mid(Border b) => b.Bounds.Center.X;
    }
    /// the games window reads the controller itself: its button numbers
    public void Press(int b)
    {
        var p = b switch { Pads.Up => "up", Pads.Down => "down", Pads.Left => "left", Pads.Right => "right", Pads.South => "a", Pads.East => "b", Pads.West => "x", Pads.North => "y", Pads.L1 => "l1", Pads.R1 => "r1", Pads.Start => "start", _ => "" };
        if (p != "") Press(p);
    }
    public void KeyIn(KeyEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt) || e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;
        switch (e.Key)
        {
            case Avalonia.Input.Key.Enter: case Avalonia.Input.Key.Escape: e.Handled = true; Shut(); return;
            case Avalonia.Input.Key.Back: e.Handled = true; Delete(); return;
            case Avalonia.Input.Key.Left: case Avalonia.Input.Key.Right: case Avalonia.Input.Key.Up: case Avalonia.Input.Key.Down: e.Handled = true; Press(e.Key.ToString().ToLowerInvariant()); return;
            case Avalonia.Input.Key.Tab: e.Handled = true; return;
        }
    }
    public void TextIn(TextInputEventArgs e) { if (string.IsNullOrEmpty(e.Text) || char.IsControl(e.Text[0])) return; e.Handled = true; Type(e.Text); }
}
