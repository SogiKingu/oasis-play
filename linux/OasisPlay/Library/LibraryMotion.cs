// The games window's screens coming and going (Ds.MsUi / MsPage, eased as every motion; nothing with Tools/motion-off.txt):
//   the game's page: the chosen cover flies from where it stands to its place on the page (and back), the rest comes up behind it
//   a device opened (stage, shelves, wheel): its games come from a little behind; back to the devices: from a little in front
//   another view picked: it fades in; the menu (☰): from its side of the screen, and back; a card over the games: grows a little
// What the window does is not touched: a press counts at once, also in the middle of a move. Seen here by what is on the screen now and what
// was on the last frame, so every way in or out has it (the controller, the mouse, the keyboard).
// Test: --moment 0.4 holds every one of them at that part of its way (with --shot, for a picture).
using System.Globalization;
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    enum Go { None, Page, Leave, In, Out, Look }
    Go go; DateTime goAt; bool seenOne, wasPage, wasGames; string wasLook = "";
    Rect coverNow, flyFrom, pageCover; string? flying;   // where the chosen cover stands (the last one drawn), where it set out from, the picture in the air
    bool moving;   // the screen's own part is being drawn in its move: the top bar and the devices' strip stand still (drawn after it)
    static readonly double? Moment = double.TryParse(App.Args.SkipWhile(a => a != "--moment").Skip(1).FirstOrDefault(), NumberStyles.Float, CultureInfo.InvariantCulture, out var mm) ? mm : null;

    /// how much of its way something that set out then has gone, eased: 0 .. 1
    double Way(DateTime at, double ms)
    {
        if (at == default) return 1;
        double k = Moment ?? (Ds.MotionNow ? Math.Clamp((DateTime.Now - at).TotalMilliseconds / ms, 0, 1) : 1); if (k < 1) MoreFrames = true;
        return Ds.Ease(k);
    }
    readonly struct Pushed(DrawingContext.PushedState a, DrawingContext.PushedState b) : IDisposable { public void Dispose() { b.Dispose(); a.Dispose(); } }
    /// drawn at this strength, this much smaller or larger around the middle, this far off its place
    Pushed Push(DrawingContext dc, double strength, double size, Point mid, Vector off = default) =>
        new(dc.PushTransform(Matrix.CreateTranslation(-mid.X, -mid.Y) * Matrix.CreateScale(size, size) * Matrix.CreateTranslation(mid.X + off.X, mid.Y + off.Y)), dc.PushOpacity(strength));

    /// the screen's own part (a view, the devices, a game's page), in its move when it has just come
    void Moved(DrawingContext dc, Action draw)
    {
        bool page = InPage && InGames;
        if (!seenOne) seenOne = true;
        else if (page != wasPage) { go = page ? Go.Page : Go.Leave; goAt = DateTime.Now; flyFrom = page ? coverNow : pageCover; flying = CurGame?.Cover; }
        else if (Look != wasLook) { go = Go.Look; goAt = DateTime.Now; }
        else if (InGames != wasGames) { go = InGames ? Go.In : Go.Out; goAt = DateTime.Now; }
        wasPage = page; wasGames = InGames; wasLook = Look;
        double k = go == Go.None ? 1 : Way(goAt, go is Go.Page or Go.Leave ? Ds.MsPage : Ds.MsUi);
        if (k >= 1) { go = Go.None; flying = null; draw(); return; }

        Backdrop(dc, Th.GamesBackground, Math.Max(Th.GamesDim, 0.35));
        var mid = new Point(W / 2, H / 2); moving = true;
        // (the page's own words and rows stay a moment behind the cover;
        // going back: the games come up late, so the cover is not seen twice, in the air and in its place)
        double strength = go == Go.Page ? Math.Clamp((k - 0.15) / 0.85, 0, 1) : go == Go.Leave && flying != null ? k * k * k : k, size = go == Go.In ? 0.96 + 0.04 * k : go == Go.Out ? 1.04 - 0.04 * k : 1;
        using (Push(dc, strength, size, mid, new Vector(0, go == Go.Page ? 26 * U * (1 - k) : 0))) draw();
        moving = false;
        TopBar(dc); if (InGames && !page) Chips(dc); if (!page) FocusRing(dc);
        var to = page ? pageCover : coverNow;
        if (go is Go.Page or Go.Leave && flying != null && flyFrom.Width > 4 && to.Width > 4) Picture(dc, flying, Lerp(flyFrom, to, k), fill: true, corner: Ds.RCard * U, at: Math.Max(flyFrom.Width, to.Width));
    }

    // ---------------- the menu (☰): in from its side, out the same way after it is closed
    bool menuWas; DateTime menuAt;
    void MenuMove(DrawingContext dc)
    {
        if (MenuOpen != menuWas) { menuWas = MenuOpen; menuAt = DateTime.Now; }
        double k = Way(menuAt, MenuOpen ? Ds.MsUi : Ds.MsFast); if (!MenuOpen) k = 1 - k;
        if (k <= 0 || !MenuOpen && (Menu.Count == 0 || Moment != null)) return;
        int hits = Hits.Count; MenuPanel(dc, k); if (!MenuOpen) Hits.RemoveRange(hits, Hits.Count - hits);
    }

    // ---------------- a card over the games («اختر لي لعبة», a game that did not start): it grows into its place, and fades when closed
    LibGame? pickWas; bool alertWas; DateTime cardAt; LibGame? pickGone; DateTime goneAt;
    void Cards(DrawingContext dc)
    {
        if ((Alert != null) != alertWas || (Pick != null) != (pickWas != null)) { if (Pick == null && pickWas != null && Alert == null) { pickGone = pickWas; goneAt = DateTime.Now; } else pickGone = null; cardAt = DateTime.Now; }
        alertWas = Alert != null; pickWas = Pick;
        cardK = Way(cardAt, Ds.MsUi);
        if (Alert is { } alert) DrawAlert(dc, alert);   // (a game that did not start: a card over the games)
        else if (Pick is { } pick) DrawPick(dc, pick);   // («اختر لي لعبة»: LibraryPick.cs)
        else if (pickGone is { } old)
        {
            double k = 1 - Way(goneAt, Ds.MsFast); if (k <= 0 || Moment != null || Busy != null) { pickGone = null; return; }
            var keep = Hits.ToList(); int state = StateHits.Count; var box = PickBox; cardK = k; DrawPick(dc, old); PickBox = box; Hits.Clear(); Hits.AddRange(keep); StateHits.RemoveRange(state, StateHits.Count - state);
        }
    }
    double cardK = 1;   // how far the card has come
    /// the dark behind a card, then the card itself in its move
    Pushed CardIn(DrawingContext dc, double dark)
    {
        dc.DrawRectangle(Br(A(Th.Background, dark * cardK)), null, new Rect(0, 0, W, H));
        return Push(dc, cardK, 0.95 + 0.05 * cardK, new Point(W / 2, (H - Ds.HintBarH * U) / 2));
    }
}
