// «تكبير وتصغير» / Bigger or smaller, on any screen: Select (▣) on the controller, F3 on the keyboard or the ☰ menu's row opens a small
// panel at the bottom of the games window, and everything behind it (the games in any view, a game's page, Settings) changes its size at
// once with every press (L2 smaller and R2 bigger, or the arrows; held, it goes on), so the player picks what suits their seat by looking. The panel itself keeps its size: only what is behind it moves.
// ScaleBar: the bar both the panel and Settings > Look draw (a thick bar with the sizes under it, a small letter at the small end and a big
// one at the big end).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay;

/// the bar of sizes, in percent, 5 at a time. It draws itself left to right in both languages and turns by itself: small at the side the
/// language starts from
public sealed class ScaleBar : RangeBase
{
    readonly double k; readonly bool day, rtl = !Lang.En; bool drag; int over;
    public const double Tall = 84;
    public ScaleBar(double k, bool day)
    {
        this.k = k; this.day = day; Height = Tall * k; MinWidth = 320 * k; SmallChange = 5; LargeChange = 25; Focusable = true; FlowDirection = FlowDirection.LeftToRight;
        CornerRadius = new CornerRadius(16 * k); Cursor = new Cursor(StandardCursorType.Hand); Background = Brushes.Transparent;
        PropertyChanged += (_, e) => { if (e.Property == ValueProperty || e.Property == MaximumProperty || e.Property == MinimumProperty) InvalidateVisual(); };
    }
    /// one step to the right (1) or the left (-1) as seen on the screen
    public void Go(int side) => Step(rtl ? -side : side);
    /// one step bigger (1) or smaller (-1)
    public void Step(int by) => Value = Math.Clamp(Math.Round(Value / 5) * 5 + by * 5, Minimum, Maximum);

    double Ends => 62 * k;   // (the letters' room at each end: a press there is one step)
    double At(double v) { double t = Maximum <= Minimum ? 0 : (v - Minimum) / (Maximum - Minimum), w = Bounds.Width - Ends * 2; return rtl ? Bounds.Width - Ends - t * w : Ends + t * w; }
    double From(double x) { double w = Math.Max(1, Bounds.Width - Ends * 2), t = rtl ? (Bounds.Width - Ends - x) / w : (x - Ends) / w; return Minimum + Math.Clamp(t, 0, 1) * (Maximum - Minimum); }
    int EndAt(double x) => x < Ends * 0.72 ? (rtl ? 1 : -1) : x > Bounds.Width - Ends * 0.72 ? (rtl ? -1 : 1) : 0;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e); e.Handled = true; double x = e.GetPosition(this).X;
        if (EndAt(x) is not 0 and var s) { Step(s); return; }
        drag = true; e.Pointer.Capture(this); To(x);
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e); double x = e.GetPosition(this).X; if (drag) { To(x); return; }
        int o = EndAt(x); if (o != over) { over = o; InvalidateVisual(); }
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); drag = false; e.Pointer.Capture(null); }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { base.OnPointerCaptureLost(e); drag = false; }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); if (over != 0) { over = 0; InvalidateVisual(); } }
    void To(double x) => Value = Math.Clamp(Math.Round(From(x) / 5) * 5, Minimum, Maximum);
    /// being dragged now (Settings changes its own size only when the hand lets go)
    public bool Held => drag;

    public override void Render(DrawingContext dc)
    {
        Color ink = Color.Parse(day ? "#1A1D25" : "#F4F1EC"), ink2 = Color.Parse(day ? "#5E574D" : "#B9B4AC");
        IBrush B(Color c, double a = 1) => new SolidColorBrush(Color.FromArgb((byte)(255 * a), c.R, c.G, c.B));
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        double y = 30 * k, h = 12 * k, a = At(Minimum), b = At(Maximum), v = At(Value);
        // the bar, and the filled part from the small end
        var all = new Rect(Math.Min(a, b) - h / 2, y - h / 2, Math.Abs(b - a) + h, h); dc.DrawRectangle(B(ink, day ? 0.13 : 0.16), null, all, h / 2, h / 2);
        var on = new Rect(Math.Min(a, v) - h / 2, y - h / 2, Math.Abs(v - a) + h, h); dc.DrawRectangle(Ds.AccGrad, null, on, h / 2, h / 2);
        FormattedText T(string s, double size, IBrush br, bool bold) => new(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Ui.Font, FontStyle.Normal, bold ? FontWeight.Bold : Ds.Medium), size, br);
        // the sizes under it, every 25 (every 50 when they would touch); 100 is the original
        double each = Math.Abs(At(25) - At(0)) > 64 * k ? 25 : 50;
        for (double m = Math.Ceiling(Minimum / each) * each; m <= Maximum + 0.1; m += each)
        {
            double x = At(m); bool here = Math.Abs(m - Value) < 0.1;
            dc.DrawEllipse(m <= Value ? B(Ds.AccInkColor, 0.55) : B(ink, 0.45), null, new Point(x, y), 2.2 * k, 2.2 * k);
            var t = T($"{m:0}", Ds.Small * k, B(here ? ink : ink2), here || m == 100); dc.DrawText(t, new Point(x - t.Width / 2, y + 24 * k));
        }
        // the knob
        dc.DrawEllipse(B(Colors.Black, 0.22), null, new Point(v, y + 2 * k), 17 * k, 17 * k);
        dc.DrawEllipse(Brushes.White, Ds.Pen(new SolidColorBrush(Ds.RingColor(day)), 3.5 * k), new Point(v, y), 15 * k, 15 * k);
        // a small and a big letter at the ends
        void Letter(double x, double size, int side)
        {
            var t = T(Lang.Tr("أب", "A"), size, B(over == side ? ink : ink2), true);
            if (over == side) dc.DrawEllipse(B(ink, 0.10), null, new Point(x, y), 24 * k, 24 * k);
            dc.DrawText(t, new Point(x - t.Width / 2, y - t.Height / 2));
        }
        Letter(rtl ? Bounds.Width - 24 * k : 24 * k, 17 * k, -1); Letter(rtl ? 24 * k : Bounds.Width - 24 * k, 30 * k, 1);
    }
}

public sealed class SizePanel : Border
{
    /// open now: the controller's presses are its own (LibraryWindow.Press, PadNav)
    public static SizePanel? On { get; private set; }
    readonly ScaleBar bar; readonly Action<int, bool> set; readonly Func<int, bool>? others; readonly Action? done, sound; Action? close;

    /// set: this size now (percent; true: kept, the panel closes). others: a press the panel leaves to the screen behind it (the next view,
    /// the next system), true when it took it. sound: □, the videos' sound off / on (the panel closes)
    public static void Open(Window w, int now, int top, bool day, Action<int, bool> set, Func<int, bool>? others = null, Action? done = null, Action? sound = null)
    {
        if (On != null || ScreenKeys.On != null || OverlayLayer.GetOverlayLayer(w) is not { } layer) return;
        double W = w.ClientSize.Width, H = w.ClientSize.Height;
        double k = Math.Min(Ds.Plain(W, H, MenuWindow.SmallScreen()) * 1.12, (W - 24) / 900);   // (the size as designed, a little up: the same however big the rest gets)
        var p = new SizePanel(k, now, top, day, set, others, done, sound) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 18 * k) };
        var hold = new Panel { Background = Brushes.Transparent, Children = { p } };   // (a click beside it closes it, the size stays)
        void Size() { hold.Width = w.ClientSize.Width; hold.Height = w.ClientSize.Height; }
        void Sized(object? s, AvaloniaPropertyChangedEventArgs e) { if (e.Property == TopLevel.ClientSizeProperty) Size(); }
        void Gone(object? s, EventArgs e) => p.Shut();
        void Down(object? s, KeyEventArgs e) { if (!e.Handled) p.KeyIn(e); }
        hold.PointerPressed += (_, e) => { if (ReferenceEquals(e.Source, hold)) { e.Handled = true; p.Shut(); } };
        hold.PointerWheelChanged += (_, e) => { e.Handled = true; if (e.Delta.Y != 0) p.bar.Step(e.Delta.Y > 0 ? 1 : -1); };
        Size(); w.PropertyChanged += Sized; w.Closed += Gone; w.AddHandler(KeyDownEvent, Down, RoutingStrategies.Tunnel); layer.Children.Add(hold); On = p;
        p.close = () => { w.PropertyChanged -= Sized; w.Closed -= Gone; w.RemoveHandler(KeyDownEvent, Down); layer.Children.Remove(hold); };
        Ui.Log("size panel: opened");
    }

    SizePanel(double k, int now, int top, bool day, Action<int, bool> set, Func<int, bool>? others, Action? done, Action? sound)
    {
        this.set = set; this.others = others; this.done = done; this.sound = sound;
        IBrush P(string dark, string light) => new SolidColorBrush(Color.Parse(day ? light : dark));
        IBrush ink = P("#F4F1EC", "#1A1D25"), ink2 = P("#B9B4AC", "#5E574D");
        Background = P("#161A21", "#F7F3EC"); BorderBrush = P("#26FFFFFF", "#22000000"); BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(26 * k); Padding = new Thickness(30 * k, 20 * k, 30 * k, 18 * k);
        BoxShadow = BoxShadows.Parse($"0 {10 * k:0} {40 * k:0} 0 #70000000"); Width = 860 * k; Focusable = false; FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
        var sp = new StackPanel { Spacing = 14 * k }; Child = sp;
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }; sp.Children.Add(head);
        head.Children.Add(new TextBlock { Text = Lang.Tr("تكبير وتصغير", "Bigger or smaller"), FontSize = Ds.Tab * k, FontWeight = Ds.Medium, Foreground = ink, VerticalAlignment = VerticalAlignment.Center });
        var val = new TextBlock { FontSize = Ds.Tab * 1.35 * k, FontWeight = FontWeight.Bold, Foreground = P("#FFB062", "#B85A0C"), VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(val, 1); head.Children.Add(val);
        bar = new ScaleBar(k, day) { Minimum = (int)Math.Round(Ds.ScaleMin * 100), Maximum = top, Value = now }; sp.Children.Add(bar);
        void Say() => val.Text = Percent((int)bar.Value);
        bar.PropertyChanged += (_, e) => { if (e.Property != RangeBase.ValueProperty) return; Say(); set((int)bar.Value, false); }; Say();
        var hints = Ds.Keys((others != null ? Lang.Tr("⓶ أكبر      ⓵ أصغر      △ الأصلي      ◑ شكل ثاني      ✕ تم", "⓵ Smaller      ⓶ Bigger      △ Original      ◑ Another view      ✕ Done") : Lang.Tr("⓶ أكبر      ⓵ أصغر      △ الأصلي      ✕ تم", "⓵ Smaller      ⓶ Bigger      △ Original      ✕ Done"))
                .Replace("      ✕", sound != null ? Lang.Tr("      □ الصوت      ✕", "      □ Sound      ✕") : "      ✕"),
            ink, ink2, !Lang.En, k * 0.92, others != null ? Lang.Tr("[→] [←] الحجم      [F] الحجم الأصلي      [V] شكل ثاني      [Enter] تم", "[←] [→] Size      [F] Original size      [V] Another view      [Enter] Done")
                : Lang.Tr("[→] [←] الحجم      [F] الحجم الأصلي      [Enter] تم", "[←] [→] Size      [F] Original size      [Enter] Done"));
        hints.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(hints);
    }
    public static string Percent(int v) => Lang.En ? $"{v}%" : $"{v}٪";
    public void Shut() { if (On != this) return; On = null; close?.Invoke(); set((int)bar.Value, true); Ui.Log($"size panel: closed at {bar.Value:0}%"); done?.Invoke(); }

    /// the controller's press (its button's number, or PadNav's word for it)
    public void Press(int b)
    {
        switch (b)
        {
            case Pads.Left: bar.Go(-1); return;
            case Pads.Right: bar.Go(1); return;
            case Pads.Up: case Library.LibraryWindow.PadR2: bar.Step(1); return;
            case Pads.Down: case Library.LibraryWindow.PadL2: bar.Step(-1); return;
            case Pads.North: bar.Value = 100; return;
            case Pads.West: if (sound != null) { Shut(); sound(); } return;   // (Select + □: the videos' sound off / on, LibraryWindow.SwitchSound)
            case Pads.South: case Pads.East: case Pads.Back: case Pads.Start: Shut(); return;
            default: others?.Invoke(b); return;
        }
    }
    public void Press(string p)
    {
        int b = p switch { "up" => Pads.Up, "down" => Pads.Down, "left" => Pads.Left, "right" => Pads.Right, "a" => Pads.South, "b" => Pads.East, "y" => Pads.North, "x" => Pads.West, "select" => Pads.Back, "start" => Pads.Start, "l2" => Library.LibraryWindow.PadL2, "r2" => Library.LibraryWindow.PadR2, _ => -1 };
        if (b >= 0) Press(b);
    }
    public void KeyIn(KeyEventArgs e)
    {
        int b = e.Key switch
        {
            Key.Left => Pads.Left, Key.Right => Pads.Right, Key.Up or Key.OemPlus or Key.Add => Pads.Up, Key.Down or Key.OemMinus or Key.Subtract => Pads.Down, Key.F => Pads.North, Key.D0 or Key.NumPad0 => Pads.North,
            Key.Enter or Key.Escape or Key.F3 or Key.Space => Pads.South, Key.V => Pads.R3, Key.M => Pads.West, Key.Q => Pads.L1, Key.E => Pads.R1, _ => -1
        };
        if (e.Key == Key.F4 && e.KeyModifiers.HasFlag(KeyModifiers.Alt)) return;   // (Alt+F4 still closes Oasis Play)
        e.Handled = true; if (b >= 0) Press(b);
    }
}
