// How the two screens of a DS or 3DS game sit on the TV, drawn small beside "Two screens" and "Main screen" (a game's page and the
// in-game Game Settings), so the player sees each layout before picking it. The places are the emulators' own with the setup's options:
//   melonDS DS  hybrid, ratio 3, one small screen: under the big top one, at the right edge; over it when the big one is the bottom one
//   Azahar      "large_screen", proportion 4: the small one at the bottom right, whichever is the big one
// Drawn from lines and colours (sharp on any screen); the game's own picture fills the screens when it shows both, one over the other.
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OasisPlay;

public static class ScreensPic
{
    static readonly Color TopC = Color.Parse("#6FC3FF"), BottomC = Color.Parse("#FFB062"), Ink = Color.Parse("#10131A");

    /// where the two screens are on this TV (null: not shown)
    public static (Rect? top, Rect? bottom) Place(string core, string layout, bool bottomMain, Rect tv)
    {
        bool ds = core == "melondsds"; Size top = ds ? new(256, 192) : new(400, 240), bot = ds ? new(256, 192) : new(320, 240);
        Size a = bottomMain ? bot : top, b = bottomMain ? top : bot;   // a: the big or first one
        Rect ra, rb = default;
        switch (layout)
        {
            case "single": ra = new Rect(a); break;
            case "side": ra = new Rect(a); rb = new Rect(new Point(a.Width, 0), b); break;
            case "stack": { double w = Math.Max(a.Width, b.Width); ra = new Rect(new Point((w - a.Width) / 2, 0), a); rb = new Rect(new Point((w - b.Width) / 2, a.Height), b); break; }
            default: { double k = ds ? 3 : 4; var s = b / k; ra = new Rect(a); rb = new Rect(new Point(a.Width, ds && bottomMain ? 0 : a.Height - s.Height), s); break; }
        }
        bool one = layout == "single"; var all = one ? ra : ra.Union(rb);
        double z = Math.Min(tv.Width / all.Width, tv.Height / all.Height), x = tv.Center.X - all.Width * z / 2, y = tv.Center.Y - all.Height * z / 2;
        Rect On(Rect r) => new(x + r.X * z, y + r.Y * z, r.Width * z, r.Height * z);
        Rect? pa = On(ra), pb = one ? null : On(rb);
        return bottomMain ? (pb, pa) : (pa, pb);
    }

    /// the picture: a black 16:9 TV in the middle of the box, the screens on it, each with its name
    public static void Draw(DrawingContext dc, Rect box, string core, string layout, bool bottomMain, Bitmap? shot, double textPx)
    {
        double w = Math.Min(box.Width, box.Height * 16 / 9); var tv = new Rect(box.Center.X - w / 2, box.Center.Y - w * 9 / 32, w, w * 9 / 16);
        dc.DrawRectangle(Brushes.Black, null, tv);
        var (top, bottom) = Place(core, layout, bottomMain, tv);
        // the game's picture has both screens, one over the other (DS 256 x 384, 3DS 400 x 480 with the narrower one under): each half on its screen
        double tall = core == "melondsds" ? 384 / 256.0 : 480 / 400.0; bool real = shot != null && Math.Abs(shot.Size.Height / shot.Size.Width - tall) < 0.03;
        void One(Rect? at, bool isTop)
        {
            if (at is not { } r) return;
            var c = isTop ? TopC : BottomC; double line = Math.Max(1.5, tv.Width / 320); var inner = r.Deflate(line / 2);
            if (real)
            {
                double sw = shot!.Size.Width, sh = shot.Size.Height, cut = isTop || core == "melondsds" ? 0 : sw * 0.1;
                dc.DrawImage(shot, new Rect(cut, isTop ? 0 : sh / 2, sw - 2 * cut, sh / 2), r);
            }
            else dc.DrawRectangle(new SolidColorBrush(c, 0.32), null, r);
            dc.DrawRectangle(null, new Pen(new SolidColorBrush(c), line), inner);
            // its name, in a pill of its colour at the middle of its lower edge; smaller on a small screen
            FormattedText Name(double px) => new(isTop ? Lang.Tr("اللي فوق", "Top") : Lang.Tr("اللي تحت", "Bottom"), CultureInfo.CurrentUICulture, Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft,
                new Typeface(Ui.Font, FontStyle.Normal, FontWeight.Medium), px, new SolidColorBrush(Ink));
            var ft = Name(textPx); double pad = textPx * 0.6, room = r.Width - 4 * line; if (ft.Width + 2 * pad > room) { double k = room / (ft.Width + 2 * pad); ft = Name(textPx * k); pad *= k; }
            double pw = ft.Width + 2 * pad, ph = ft.Height + pad * 0.3; var pill = new Rect(r.Center.X - pw / 2, r.Bottom - ph - Math.Max(2 * line, r.Height * 0.04), pw, ph);
            dc.DrawRectangle(new SolidColorBrush(c), null, pill, ph / 2, ph / 2); dc.DrawText(ft, new Point(pill.X + pad, pill.Center.Y - ft.Height / 2));
        }
        One(top, true); One(bottom, false);
    }
}

/// the same picture as a control (the in-game menu)
public sealed class ScreensView : Control
{
    public string Core = "", Layout = "large"; public bool BottomMain; public Bitmap? Shot; public double TextPx = 20;
    public ScreensView() { FlowDirection = FlowDirection.LeftToRight; RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality); }
    public override void Render(DrawingContext dc) => ScreensPic.Draw(dc, new Rect(Bounds.Size), Core, Layout, BottomMain, Shot, TextPx);
}
