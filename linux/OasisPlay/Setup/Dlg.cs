// The small windows' one look (the redesign's n4 pictures: update question, pad check, Steam help, uninstall ...), on Windows and Linux alike:
// the night oasis behind, slightly blurred and shaded; one card in the middle with an icon in a sand tile, the title, a line under it,
// the body (a box with notes, choices as cards: the chosen one sand with a filled ring), and the controller's keys in the bar at the bottom.
// Laid out at 1920 x 1080 and scaled to the window in one piece (sharp on 4K).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OasisPlay.Setup;

public static class Dlg
{
    static IBrush P(string night, string day) => new SolidColorBrush(Skin.Parse(Ui.Day ? day : night));
    // (the games' own colours, as Settings: warm text, the same sand)
    public static IBrush Text => P("#F4F1EC", "#1A1D25");
    public static IBrush Text2 => P("#B9B2A8", "#4A443D");
    public static IBrush Acc => P("#FFB062", "#E8892F");
    public static IBrush Teal => P("#5FE0D2", "#11998A");
    public static IBrush Warn => P("#F2B35B", "#B8650F");
    public static IBrush CardBg => P("#FC1A1D25", "#FCFFFFFF");
    public static IBrush Line => P("#1FFFFFFF", "#1A000000");
    public static IBrush BoxBg => P("#0AFFFFFF", "#08000000");
    public static IBrush OnBg => P("#24FFB062", "#1FE8892F");
    /// the bottom bar's colour (as the games' HelpBar)
    public static IBrush BarBg => P("#E60D0F13", "#E6FBF8F3");

    /// the small windows are drawn at these sizes and shown at K of them: medium leaning small, the size of the games screen (his choice,
    /// 2026-12-15: the first redesign's games screen is the size to keep). A window that holds Small(...) is K times its old width.
    public static double K => MenuWindow.SmallScreen() ? 1 : Math.Min(Ds.DeskStage ? Ds.DeskNow : 0.78 * Ds.Scale, 1.3);   // (a PC's desktop: the one desktop unit, Design.cs)   // (a handheld's own screen: as drawn, like the menu's SmallScreen)
    public static Control Small(Control c, bool centre = false) => new LayoutTransformControl { LayoutTransform = new ScaleTransform(K, K), Child = c,
        HorizontalAlignment = centre ? HorizontalAlignment.Center : HorizontalAlignment.Stretch, VerticalAlignment = centre ? VerticalAlignment.Center : VerticalAlignment.Stretch };

    /// a window that grows with its words never goes past the screen's end: it moves up, and is never taller than the screen (what is inside scrolls then)
    public static void OnScreen(Window w)
    {
        PixelRect Area() => (w.Screens.ScreenFromWindow(w) ?? w.Screens.Primary)?.WorkingArea ?? default;
        double Edge() => w.FrameSize is { } f && f.Height > w.ClientSize.Height ? f.Height - w.ClientSize.Height : 36;   // (the title bar; not known yet when the window opens: as App.FitScreen)
        w.Opened += (_, _) => { var a = Area(); if (a.Height > 0) w.MaxHeight = Math.Max(240, a.Height / w.RenderScaling - Edge()); };
        w.SizeChanged += (_, e) =>
        {
            var a = Area(); if (a.Height <= 0 || !w.IsVisible) return;
            int h = (int)Math.Ceiling((e.NewSize.Height + Edge()) * w.RenderScaling);
            if (w.Position.Y + h > a.Bottom) w.Position = new PixelPoint(w.Position.X, Math.Max(a.Y, a.Bottom - h));
        };
    }

    /// a few line icons (24 x 24, drawn with a 2 px line)
    static readonly Dictionary<string, string> Icons = new()
    {
        ["download"] = "M12 4 L12 15 M7 10 L12 15 L17 10 M4 15 L4 19 L20 19 L20 15",
        ["lock"] = "M7 11 L7 8 A5 5 0 0 1 17 8 L17 11 M5 11 L19 11 L19 21 L5 21 Z",
        ["pad"] = "M7 8 L17 8 A5 5 0 0 1 21.5 15 L20.5 18 A2 2 0 0 1 17 18.5 L15 15.5 L9 15.5 L7 18.5 A2 2 0 0 1 3.5 18 L2.5 15 A5 5 0 0 1 7 8 Z M7 11 L7 13.5 M5.8 12.2 L8.3 12.2 M16 11.5 L16.1 11.5 M17.8 13 L17.9 13",
        ["trash"] = "M4 7 L20 7 M9 7 L9 4 L15 4 L15 7 M6 7 L7 20 L17 20 L18 7 M10 11 L10 16 M14 11 L14 16",
        ["info"] = "M12 3 A9 9 0 1 1 11.99 3 Z M12 11 L12 16 M12 7.5 L12.01 7.5",
        ["bug"] = "M9 7 A3 3 0 0 1 15 7 M7 10 A5 5 0 0 1 17 10 L17 14 A5 5 0 0 1 7 14 Z M12 10 L12 19 M3 12 L7 12 M17 12 L21 12 M4 7 L7 9 M20 7 L17 9 M4 18 L7 16 M20 18 L17 16",
        ["cloud"] = "M7 18 A4 4 0 0 1 6.5 10 A6 6 0 0 1 18 9 A4.5 4.5 0 0 1 17.5 18 Z",
        ["lang"] = "M4 5 L14 5 M9 3 L9 5 M11.5 5 C11 9 8 13 4.5 15 M6.5 9 C8 11.5 10 13 12.5 14 M13 21 L17 11 L21 21 M14.5 17.5 L19.5 17.5",
        ["steam"] = "M12 3 A9 9 0 1 1 11.99 3 Z M15.5 8.5 A2 2 0 1 1 15.49 8.5 Z M14 10 L9.5 14 M9.5 14 A2 2 0 1 1 7.6 16.2 M3.6 13.8 L7.6 15.4",
        ["shield"] = "M12 3 L20 6 L20 11 C20 16 16.5 19.5 12 21 C7.5 19.5 4 16 4 11 L4 6 Z M9 12 L11 14 L15 10",
        ["close"] = "M6 6 L18 18 M18 6 L6 18",
        ["sparkle"] = "M12 3 L13.8 9.2 L20 11 L13.8 12.8 L12 19 L10.2 12.8 L4 11 L10.2 9.2 Z M19 3 L19 7 M17 5 L21 5",
        ["star"] = "M12 3 L14.6 8.9 L21 9.5 L16.2 13.7 L17.6 20 L12 16.7 L6.4 20 L7.8 13.7 L3 9.5 L9.4 8.9 Z",
    };
    public static Control Icon(string id, double size, IBrush fg)
    {
        var p = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(Icons.TryGetValue(id, out var d) ? d : Icons["info"]), Stroke = fg, StrokeThickness = 2, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round };
        return new Viewbox { Width = size, Height = size, Child = new Canvas { Width = 24, Height = 24, Children = { p } } };
    }

    static Bitmap? Art() => Skin.Art(false);

    /// the card: the icon tile, the title, the line under it; body: where the rest goes. width: the card's (the stage is 1920 x 1080)
    public static Border Card(string icon, string title, string sub, out StackPanel body, double width = 820)
    {
        bool rtl = !Lang.En;
        var sp = new StackPanel { FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        if (icon != "")
            sp.Children.Add(new Border { Width = 76, Height = 76, CornerRadius = new CornerRadius(20), Background = OnBg, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 26),
                Child = new Border { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = Icon(icon, 36, Acc) } });
        sp.Children.Add(new TextBlock { Text = title, FontSize = 40, FontWeight = FontWeight.SemiBold, Foreground = Text, TextWrapping = TextWrapping.Wrap });
        if (sub != "") sp.Children.Add(new TextBlock { Text = sub, FontSize = 23, Foreground = Text2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), LineHeight = 36 });
        body = new StackPanel { Margin = new Thickness(0, 24, 0, 0) }; sp.Children.Add(body);
        return new Border { Width = width, CornerRadius = new CornerRadius(30), Background = CardBg, BorderBrush = Line, BorderThickness = new Thickness(1.5), Padding = new Thickness(50, 44),
            BoxShadow = Shade, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = sp };
    }

    /// the card's shadow (not by day: cut off at the card's own corners, it showed there as grey squares)
    public static BoxShadows Shade => Ui.Day ? default : BoxShadows.Parse("0 30 80 0 #99000000");

    /// a box with a heading and lines (what is new, what goes, ...)
    public static Border Box(string head, IEnumerable<string> lines, string mark = "✨")
    {
        var sp = new StackPanel { Spacing = 6 };
        if (head != "") sp.Children.Add(new TextBlock { Text = head, FontSize = 22, FontWeight = FontWeight.Medium, Foreground = Text, Margin = new Thickness(0, 0, 0, 4) });
        foreach (var l in lines)
        {
            var row = new DockPanel();
            if (mark != "") { var m = new TextBlock { Text = mark, FontSize = 19, Foreground = Acc, Margin = new Thickness(0, 2, 0, 0), Width = 32 }; DockPanel.SetDock(m, Dock.Left); row.Children.Add(m); }
            row.Children.Add(new TextBlock { Text = l, FontSize = 21, Foreground = Text2, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(row);
        }
        return new Border { CornerRadius = new CornerRadius(18), Background = BoxBg, BorderBrush = Line, BorderThickness = new Thickness(1), Padding = new Thickness(26, 20), Margin = new Thickness(0, 0, 0, 22), Child = sp };
    }

    /// a choice as a card: a ring at the start, the title and a line under it; Mark paints it chosen or not
    public static Border Choice(string title, string note)
    {
        var ring = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2.5), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 20, 0),
            Child = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        DockPanel.SetDock(ring, Dock.Left);
        var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        st.Children.Add(new TextBlock { Text = title, FontSize = 25, FontWeight = FontWeight.Medium, Foreground = Text, TextWrapping = TextWrapping.Wrap });
        if (note != "") st.Children.Add(new TextBlock { Text = note, FontSize = 18, Foreground = Text2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
        var row = new DockPanel(); row.Children.Add(ring); row.Children.Add(st);
        var b = new Border { CornerRadius = new CornerRadius(18), Padding = new Thickness(24, 16), Margin = new Thickness(0, 0, 0, 12), BorderThickness = new Thickness(1.5), Child = row, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
        Mark(b, false); return b;
    }
    public static void Mark(Border b, bool on)
    {
        var row = (DockPanel)b.Child!; var ring = (Border)row.Children[0]; var dot = (Border)ring.Child!;
        b.Background = on ? OnBg : Brushes.Transparent; b.BorderBrush = on ? Acc : Brushes.Transparent;
        ring.BorderBrush = on ? Acc : Text2; dot.Background = on ? Acc : Brushes.Transparent;
    }

    // ---------- a small window on the desktop (opened from Settings: uninstall, Steam help): the card is the window itself
    public static IBrush WinBg => P("#1A1D25", "#FFFFFF");
    public static IBrush FootBg => P("#141820", "#F4F1EC");
    public static IBrush Red => P("#E5534B", "#D23F37");
    /// the icon tile and the title in one row (red: a removal)
    public static DockPanel Head(string icon, string title, bool red = false)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
        var tile = new Border { Width = 60, Height = 60, CornerRadius = new CornerRadius(16), Background = red ? P("#2EE5534B", "#1FD23F37") : OnBg, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = new Border { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = Icon(icon, 28, red ? Red : Acc) } };
        DockPanel.SetDock(tile, Dock.Left); row.Children.Add(tile);
        row.Children.Add(new TextBlock { Text = title, FontSize = 34, FontWeight = FontWeight.SemiBold, Foreground = Text, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        return row;
    }
    /// a line in a quiet box with a small icon at its start (what else happens)
    public static Border Note(string icon, string text)
    {
        var row = new DockPanel(); var ic = Icon(icon, 20, Text2); ic.Margin = new Thickness(0, 2, 12, 0); ic.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(ic, Dock.Left); row.Children.Add(ic);
        row.Children.Add(new TextBlock { Text = text, FontSize = 18, Foreground = Text2, TextWrapping = TextWrapping.Wrap });
        return new Border { CornerRadius = new CornerRadius(14), Background = BoxBg, BorderBrush = Line, BorderThickness = new Thickness(1), Padding = new Thickness(20, 14), Margin = new Thickness(0, 8, 0, 0), Child = row };
    }
    /// a round button (the redesign's pills): icon "" for none; click: what it does. Enabled(false) greys it
    public static Border Pill(string text, string icon, IBrush bg, IBrush fg, Action click)
    {
        // (the accent: the one sand gradient with dark words, as every main button: Design.cs)
        if (bg is ISolidColorBrush sb && Acc is ISolidColorBrush ab && sb.Color == ab.Color) { bg = Ds.AccGrad; fg = Ds.AccInk; }
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (icon != "") sp.Children.Add(Icon(icon, 20, fg));
        sp.Children.Add(new TextBlock { Text = text, FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = fg, VerticalAlignment = VerticalAlignment.Center });
        var b = new Border { Height = 50, MinWidth = 130, CornerRadius = new CornerRadius(25), Background = bg, Padding = new Thickness(26, 0), Child = sp, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
        b.PointerPressed += (_, e) => { if (b.IsEnabled) { e.Handled = true; click(); } };
        b.PropertyChanged += (_, e) => { if (e.Property == Avalonia.Input.InputElement.IsEnabledProperty) b.Opacity = b.IsEnabled ? 1 : 0.45; };
        SettingsView.AddShine(b);   // (the shine over it on the mouse or the highlight, as Settings' pills)
        return b;
    }
    public static void PillText(Border pill, string text) { if ((pill.Child is Panel p && p.Children.FirstOrDefault() is StackPanel s1 ? s1 : pill.Child as StackPanel) is { } sp && sp.Children.OfType<TextBlock>().LastOrDefault() is { } t) t.Text = text; }

    /// the window's content: the night oasis behind (blurred), the card in the middle, the keys in the bar ("✕ اختر      ○ رجوع").
    /// The picture fills any screen shape (16:10 too); the card and the bar are laid out at 1920 wide and scaled in one piece.
    public static Control Stage(Control card, string keys, bool small = true)   // small false: a page laid out at its own sizes (the pad check)
    {
        bool rtl = !Lang.En;
        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), ClipToBounds = true, Background = P("#0D0F13", "#F4F1EC") };
        if (!Ui.Day && Art() is { } a) { var pic = new Border { Margin = new Thickness(-30), Background = new ImageBrush(a) { Stretch = Stretch.UniformToFill }, Effect = new BlurEffect { Radius = 7 } }; Grid.SetRowSpan(pic, 2); root.Children.Add(pic); }
        var shade = new Border { Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Skin.Parse(Ui.Day ? "#00F4F1EC" : "#8C0D0F13"), 0), new GradientStop(Skin.Parse(Ui.Day ? "#00F4F1EC" : "#B80D0F13"), 1) } } };
        Grid.SetRowSpan(shade, 2); root.Children.Add(shade);
        // the one size rule (Design.cs): on a PC's desktop the card and the bar at the desktop's fixed sizes (a bigger screen shows more
        // room around them, never bigger words); on a TV, Steam's Big Picture or a handheld the 1920 x 1080 stage scaled to the screen
        if (!Ds.TenFootNow(false) && !MenuWindow.SmallScreen())
        {
            var fit = new Viewbox { StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(24), Child = new LayoutTransformControl { LayoutTransform = new ScaleTransform(Ds.DeskNow, Ds.DeskNow), Child = card } };
            root.Children.Add(fit);
            var dbar = Ds.Bar(keys, rtl, Text, Text2, BarBg, Line, Math.Min(Ds.DeskNow, 1.2)); Grid.SetRow(dbar, 1); root.Children.Add(dbar);
            return root;
        }
        var mid = new Grid { Width = 1920, Height = 1004 }; mid.Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(40, 30), Child = small ? Small(card, true) : card });
        root.Children.Add(new Viewbox { Stretch = Stretch.Uniform, Child = mid });
        // (the games' and Settings' bar: the same see-through colour, height and words' size)
        // (the games' own bar: Ds.Bar, the keys at the end side)
        var bar = Ds.Bar(keys, rtl, Text, Text2, BarBg, Line, Ds.StageK(MenuWindow.SmallScreen())); bar.Width = 1920;
        var barBox = new Viewbox { Stretch = Stretch.Uniform, Child = bar }; Grid.SetRow(barBox, 1); root.Children.Add(barBox);
        return root;
    }
}
