// The picture from inside the game on its page: the arrows and the mouse reach it, and a press makes it bigger over the page, with the game's
// video playing in it when it has one (also where videos don't play by themselves: it was asked for). ✕, ○ or a click: small again.
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    public const int FocusShot = 6, HoverShot = 50005;
    public bool ShotBig;
    public Rect? ShotAt;         // where it is on the page now, null: none to press
    bool shotPlain;              // drawn as it is (two screens, or a game with nothing to set), not the way the settings show it
    bool bigWas; DateTime bigAt; double bigK;
    public bool ShotVideo => CurGame is { } g && Videos.Of(Cur, g) is { } f && !vidBad.Contains(f);

    /// before the page is drawn: how big it is now
    void ShotStart()
    {
        ShotAt = null; shotPlain = false;
        if (ShotBig != bigWas) { bigWas = ShotBig; bigAt = DateTime.Now; }
        double k = Way(bigAt, ShotBig ? Ds.MsUi : Ds.MsFast); bigK = ShotBig ? k : 1 - k;
    }
    /// the small one can be pressed: its ring, and a mark in its corner (bigger; or play, where its video waits for a press)
    void ShotMark(DrawingContext dc, Rect box, double cr, bool plain)
    {
        ShotAt = box; shotPlain = plain; bool on = PageFocus == FocusShot && !ShotBig, over = Hover == HoverShot;
        double r = 17 * U, m = 10 * U; var c = new Point(Rtl ? box.X + m + r : box.Right - m - r, box.Bottom - m - r);
        dc.DrawEllipse(Br(Color.FromArgb(on || over ? (byte)215 : (byte)150, 0, 0, 0)), null, c, r, r);
        IconAt(dc, ShotVideo && (plain || !Videos.On) ? "\uf04b" : "\uf065", Ds.IconM * U / 1.4, Colors.White, c);
        if (on) Ring(dc, box, cr);
        Hit(box, HitKind.PageButton, 5);
    }
    /// over the page, once pressed: it grows from its place to the middle
    void ShotOver(DrawingContext dc)
    {
        if (View == PageView.Manual || ShotAt is not { } from || CurGame is not { } game) { ShotBig = bigWas = false; bigK = 0; return; }
        if (bigK <= 0) return;
        var room = new Rect(0, Ds.TopBarH * U, W, H - (Ds.TopBarH + Ds.HintBarH) * U);
        double w = Math.Min(W * 0.64, (room.Height - 2 * Ds.S7 * U) * 16 / 9), h = w * 9 / 16; var to = new Rect(room.Center.X - w / 2, room.Center.Y - h / 2, w, h);
        double Mid(double a, double b) => a + (b - a) * bigK;
        var box = new Rect(Mid(from.X, to.X), Mid(from.Y, to.Y), Mid(from.Width, to.Width), Mid(from.Height, to.Height));
        dc.DrawRectangle(Br(A(Th.Background, 0.8 * bigK)), null, room);
        if (!shotPlain) Preview(dc, game, box, Ds.RBox * U, true);
        else
        {
            using var clip = dc.PushClip(new RoundedRect(box, Ds.RBox * U)); dc.DrawRectangle(Brushes.Black, null, box);
            if (Images.Get(game.Shot ?? game.Title, (int)(to.Width * Px)) is { } bmp)
            {
                double k = Math.Min(box.Width / bmp.Size.Width, box.Height / bmp.Size.Height), pw = bmp.Size.Width * k, ph = bmp.Size.Height * k;
                dc.DrawImage(bmp, new Rect(bmp.Size), new Rect(box.Center.X - pw / 2, box.Center.Y - ph / 2, pw, ph));
            }
            GameVideo(dc, game, box, true);
        }
        if (ShotBig) Hit(room, HitKind.PageButton, 6);   // (a click anywhere: small again)
    }
}

public sealed partial class LibraryWindow
{
    void ShowShot(bool big) { v.PageFocus = LibraryView.FocusShot; v.ShotBig = big; SetHelp(); v.InvalidateVisual(); }
}
