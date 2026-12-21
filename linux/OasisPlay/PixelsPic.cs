// "Sharp pixels" on a picture from one of the player's own games (Settings > Playing > Picture; Setup/GameShots.cs): the game on a TV with
// the option off (as tall as the screen, its squares not all the same size) and on (every square the same, so sharper; a little smaller, a
// black border around it), each with a close look at its squares. The one that is on now is framed.
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OasisPlay;

public sealed class PixelsView : Control
{
    public bool On; public IBrush Words = Brushes.White, Dim = Brushes.Gray, Acc = Brushes.Orange; public double TextPx = 15;
    PixelsView() { FlowDirection = FlowDirection.LeftToRight; }

    Bitmap? whole, even, uneven;
    public PixelsView(Setup.GameShots.Px p) : this() { whole = Setup.GameShots.Whole(p); even = Setup.GameShots.Close(p, true); uneven = Setup.GameShots.Close(p, false); RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality); }

    public override void Render(DrawingContext dc)
    {
        double capH = TextPx * 3.4, h = Bounds.Height - capH, gap = 44, tw = h * 16 / 9, mid = 12, one = tw + mid + h;
        double all = 2 * one + gap, x = Lang.En ? 0 : Bounds.Width - all;   // (it starts where the words start)
        for (int i = 0; i < 2; i++)
        {
            bool on = i == 1, now = on == On;
            var col = new Rect(x + (Lang.En ? i : 1 - i) * (one + gap), 0, one, h);   // (Arabic: "off" first, at the right)
            var pen = new Pen(now ? Acc : Dim, now ? 3 : 1.5); double e = 2;
            // the TV, and beside it a close look at its squares
            var tv = new Rect(Lang.En ? col.X : col.X + h + mid, 0, tw, h).Deflate(e); var c = new Rect(Lang.En ? col.X + tw + mid : col.X, 0, h, h).Deflate(e); var rr = new RoundedRect(tv, 8); var rc = new RoundedRect(c, 8);
            dc.DrawRectangle(Brushes.Black, null, rr);
            double ph = on ? tv.Height * 0.8 : tv.Height, pw = ph * 4 / 3; var pic = new Rect(tv.Center.X - pw / 2, tv.Center.Y - ph / 2, pw, ph);
            using (dc.PushClip(rr)) if (whole != null) dc.DrawImage(whole, pic);
            dc.DrawRectangle(null, pen, rr);
            using (dc.PushClip(rc)) if ((on ? even : uneven) is { } cl) dc.DrawImage(cl, c);
            dc.DrawRectangle(null, pen, rc);
            void Say(string t, double px, FontWeight wt, IBrush b, double y)
            {
                FormattedText F(double q) => new(t, CultureInfo.CurrentUICulture, Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, new Typeface(Ui.Font, FontStyle.Normal, wt), q, b);
                var f = F(px); if (f.Width > one) f = F(px * one / f.Width); dc.DrawText(f, new Point(col.Center.X - f.Width / 2, h + y));
            }
            Say(on ? Lang.Tr("شغّال", "On") : Lang.Tr("مطفي", "Off"), TextPx * 1.1, FontWeight.Medium, now ? Acc : Words, TextPx * 0.35);
            Say(on ? Lang.Tr("أصغر، ومربعاتها كلها قد بعض", "Smaller, every square the same") : Lang.Tr("أكبر، ومربعاتها عريضة ونحيفة", "Bigger, some squares wide, some thin"), TextPx, FontWeight.Normal, Words, TextPx * 1.85);
        }
    }
}
