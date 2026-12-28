// The picture from inside the game on its page: the arrows and the mouse reach it, and a press makes it bigger over the page, with the game's
// video playing in it when it has one (also where videos don't play by themselves: it was asked for). ✕, ○ or a click: small again.
// Under the bigger video: change it, or take it away (the card and the picker of LibraryVideo.cs).
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    public const int FocusShot = 6, HoverShot = 50005;
    public bool ShotBig, FilmOn;  // (FilmOn: the page has the video's own button now, GamePage.cs)
    public int ShotSel;          // made bigger: 0 the picture, 1 change the video, 2 take it away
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
        var room = new Rect(0, Ds.TopBarH * U, W, H - (Ds.TopBarH + Ds.HintBarH) * U); bool video = ShotVideo; double under = video ? (Ds.PillH + Ds.S5) * U : 0;
        double w = Math.Min(W * 0.64, (room.Height - 2 * Ds.S7 * U - under) * 16 / 9), h = w * 9 / 16; var to = new Rect(room.Center.X - w / 2, room.Center.Y - (h + under) / 2, w, h);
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
        if (ShotBig && KeyMode) using (dc.PushOpacity(bigK)) BackPill(dc, backTop, true);   // (and a button that says so)
        if (!video) { ShotSel = 0; return; }
        if (ShotBig && ShotSel == 0) Ring(dc, box, Ds.RBox * U, bigK);
        using var come = dc.PushOpacity(bigK); double gap = Ds.S4 * U, ph2 = Ds.PillH * U;
        var words = new[] { ("\uf03d", Lang.Tr("غيّر الفيديو", "Change the video")), ("\uf2ed", Lang.Tr("شيل الفيديو", "Take it away")) };
        var ws = words.Select(x => T(x.Item2, Ds.Button * UT, Th.Text, 0, 1, Medium).Width + (Ds.IconM + Ds.S3 + 2 * 26) * U).ToArray(); double at = box.Center.X + (Rtl ? 1 : -1) * (ws.Sum() + gap) / 2;
        for (int i = 0; i < words.Length; i++)
        {
            var b = new Rect(Rtl ? at - ws[i] : at, box.Bottom + Ds.S5 * U, ws[i], ph2); at += (Rtl ? -1 : 1) * (ws[i] + gap);
            dc.DrawRectangle(Br(Th.Background), null, b, ph2 / 2, ph2 / 2);   // (nothing of the page shows through it)
            PillButton(dc, b, words[i].Item1, words[i].Item2, false, ShotBig && ShotSel == i + 1); if (Hover == HoverShot + 1 + i) dc.DrawRectangle(Br(A(Th.Text, 0.10)), null, b, ph2 / 2, ph2 / 2);
            if (ShotBig) Hit(b, HitKind.PageButton, 7 + i);
        }
    }
}

public sealed partial class LibraryWindow
{
    void ShowShot(bool big) { v.PageFocus = LibraryView.FocusShot; v.ShotBig = big; v.ShotSel = 0; SetHelp(); v.InvalidateVisual(); }
    /// made bigger: ▲ ▼ between the video and the buttons under it, ◀ ▶ along them
    void ShotPress(int b, int sd)
    {
        if (b == Pads.East || b == Pads.South && v.ShotSel == 0) { ShowShot(false); return; }
        if (b == Pads.South) { ShotDo(v.ShotSel); return; }
        if (b == Pads.Up) v.ShotSel = 0;
        else if (b == Pads.Down && v.ShotVideo) v.ShotSel = Math.Max(1, v.ShotSel);
        else if (sd != 0 && v.ShotSel > 0) v.ShotSel = Math.Clamp(v.ShotSel + sd, 1, 2);
        SetHelp(); v.InvalidateVisual();
    }
    void ShotDo(int what) { ShowShot(false); ShowVideo(); if (!videoCard || !CoverOpen) return; if (what == 1) PickVideo(); else TakeVideo(); }
    /// the button beside «الغلاف غلط؟» went away with the arrows on it (a video was added): on to the box that has the video now
    void FilmGone() { if (v.InPage && v.PageFocus == LibraryView.FocusVideo && !v.FilmOn) { v.PageFocus = v.ShotAt != null ? LibraryView.FocusShot : LibraryView.FocusCover; SetHelp(); v.InvalidateVisual(); } }
}
