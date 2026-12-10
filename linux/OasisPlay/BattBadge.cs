// The battery badge of a controller or the device (the owner's choice 2026-12-10), as on Windows (Menu.cs BattBadge): a ring round the pad's or
// device's picture, filled up to the level in its colour; beside it the percent with P1 under it (the device has none), a bolt while charging.
// A pad on a cable says USB, one that gives no level a dash (both an empty ring). Arabic: the mirror image. In the menu and in the low battery notice.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace OasisPlay;

public static class BattBadge
{
    /// the ring's size beside the badge's height
    public const double Ring = 1.28;
    /// turquoise, orange at 25% or less, red at 10% or less; grey when the pad gives no level
    static string Level(Battery b) => b.Pct < 0 ? "#BFD3D6" : b.State == 3 || b.Pct > 25 ? "#5FE0D2" : b.Pct <= 10 ? "#FF6E62" : "#FFB062";

    /// the device's own battery first (a handheld or laptop), then each controller's
    public static List<Battery> All()
    {
        var list = new List<Battery>();
        try { if (Handheld.HasBattery() && Device() is { } d) list.Add(d); } catch { }
        try { list.AddRange(Pads.Batteries()); } catch { }
        return list;
    }
    public static Battery? Device() => Handheld.ReadBattery(out int p, out bool ac) ? new Battery("device", 0, p, ac ? (p >= 100 ? 4 : 3) : 1) : null;

    /// all of them side by side, the first at the start side (Arabic: the right)
    public static StackPanel Row(double h)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = h * 0.5, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
        var l = All(); if (!Lang.En) l.Reverse();
        foreach (var b in l) sp.Children.Add(Make(b, h));
        return sp;
    }
    static TextBlock Word(string s, double px, string col) => new() { Text = s, FontSize = px, FontFamily = Ui.Font, FontWeight = FontWeight.SemiBold, Foreground = Ui.B(col), FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    static double Wide(string s, double px) { var t = Word(s, px, "#FFFFFF"); t.Measure(Size.Infinity); return t.DesiredSize.Width; }

    /// one badge for a height h (the ring is Ring x h tall)
    public static Control Make(Battery b, double h)
    {
        bool rtl = !Lang.En, known = b.Pct >= 0, chg = b.State == 3, low = known && !chg && b.Pct <= 25; var col = Level(b);
        double d = h * Ring, t = h * 0.1, lv = known ? Math.Clamp(b.Pct / 100.0, 0.06, 1) : 0;
        var ring = new Panel { Width = d, Height = d, FlowDirection = FlowDirection.LeftToRight };
        ring.Children.Add(new Ellipse { Width = d, Height = d, Stroke = Ui.B("#30FFFFFF"), StrokeThickness = t });
        if (known && lv >= 1) ring.Children.Add(new Ellipse { Width = d, Height = d, Stroke = Ui.B(col), StrokeThickness = t });
        else if (known) ring.Children.Add(new Arc { Width = d, Height = d, Stroke = Ui.B(col), StrokeThickness = t, StrokeLineCap = PenLineCap.Round, StartAngle = -90, SweepAngle = (rtl ? -360 : 360) * lv });
        var u = new Uri($"avares://oasis-play/Assets/pads/{b.Kind}.png");
        if (AssetLoader.Exists(u))
        {
            // (the pictures are white. An Image, not a brush's mask: the mask is made small without smoothing, its edges were steps)
            var pic = new Image { Source = new Bitmap(AssetLoader.Open(u)), Width = d * 0.66, Height = d * 0.66, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            RenderOptions.SetBitmapInterpolationMode(pic, BitmapInterpolationMode.HighQuality); ring.Children.Add(pic);
        }
        // the words are placed on their middle line, so the percent is level with the ring's middle (or a bit above it with P1 under it)
        string pc = known ? b.Pct + "%" : b.State == 2 ? "USB" : "—", pl = b.Player > 0 ? "P" + b.Player : "";
        double pw = Math.Ceiling(Math.Max(Math.Max(Wide(pc, h * 0.46), Wide("64%", h * 0.46)), pl == "" ? 0 : Wide(pl, h * 0.32))), up = pl == "" ? 0 : h * 0.18;
        var words = new Panel { Width = pw, Height = d };
        void At(Control c, double off) { c.VerticalAlignment = VerticalAlignment.Center; c.RenderTransform = new TranslateTransform(0, off); words.Children.Add(c); }
        At(Word(pc, h * 0.46, low ? col : "#F3F7F7"), -up); if (pl != "") At(Word(pl, h * 0.32, "#BFD3D6"), h * 0.28);
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
        var parts = new List<Control> { ring, new Border { Width = h * 0.24 }, words };
        if (chg)
        {
            double s = h * 0.36; var z = new Polygon { Fill = Ui.B(col), Points = new List<Point> { new(0.65 * s, 0), new(0.2 * s, 0.58 * s), new(0.48 * s, 0.58 * s), new(0.35 * s, s), new(0.8 * s, 0.4 * s), new(0.52 * s, 0.4 * s) } };
            parts.Add(new Border { Width = h * 0.34, Height = s, Child = z, VerticalAlignment = VerticalAlignment.Center, RenderTransform = new TranslateTransform(0, -up) });
        }
        if (rtl) parts.Reverse();
        row.Children.AddRange(parts); return row;
    }
}
