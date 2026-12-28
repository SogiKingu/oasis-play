// «اختر لي لعبة» / "Pick a game for me": one game suggested from the player's own games, on a card over the games screen.
//   from: the list that is open (a system's games, the favourites, the search's results, with "favourites only" / "multiplayer only"
//         as they are), or every game when the systems' own screen is shown (the shelves)
//   how:  the top bar's dice button, the ☰ menu's first row, L3 on a controller, R on the keyboard
//   card: the cover, the name, its device and facts, the story; ✕ Play, □ Another one, ○ Back. No game comes twice until all were shown.
// A child's account only ever gets the games it is allowed (LibData.Load leaves the others out of every list), and the favourites and
// "last played" are the playing player's own, so nothing else is asked here.
// Pictures and tests: library --pick (the card open at the start), OASIS_PICK_SEED=<n> the same games in the same order every time.
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    /// the game suggested now (the card is open), where it was picked from (the card's first line), and whether another one can come
    public LibGame? Pick; public string PickFrom = ""; public bool PickMore;
    /// the top bar's dice button
    public const int TopPick = 17, TopSound = 18, TopFriends = 19, TopBack = 20, TopSearchOff = 21, TopSearchKeys = 22;   // (TopBack: from a system's games to all the systems, before the chips; the two in the open search: close, the keyboard on the screen)
    /// where the card is (as drawn last): a click beside it puts it away
    public Rect PickBox;

    StateCard PickCard()
    {
        var c = new StateCard { Buttons = { ("✕", Lang.Tr("العب", "Play"), true) } };
        if (PickMore) c.Buttons.Add(("□", Lang.Tr("غيرها", "Another one"), false));
        c.Buttons.Add(("○", Lang.Tr("رجوع", "Back"), false));
        return c;
    }

    void DrawPick(DrawingContext dc, LibGame g)
    {
        Hits.Clear();   // (nothing under the card is clicked or lit; the bar's buttons are drawn after it)
        using var grow = CardIn(dc, 0.72);
        double pad = 34, gap = 30, cvW = 250, cvH = 330, cw = Math.Min(900, W / U - 40), chH = pad * 2 + cvH;
        var card = new Rect((W - cw * U) / 2, Math.Max(10 * U, (H - Ds.HintBarH * U - chH * U) / 2), cw * U, chH * U); PickBox = card;
        dc.DrawRectangle(Br(A(Day ? Colors.White : Color.Parse("#1A1D25"), 0.97)), Ds.Pen(Br(A(Th.Text, 0.12)), Math.Max(1, U)), card, Ds.RBox * 1.3 * U, Ds.RBox * 1.3 * U);

        // the cover at the start side, at its own shape inside its room
        var slot = new Rect(Rtl ? card.Right - (pad + cvW) * U : card.X + pad * U, card.Y + pad * U, cvW * U, cvH * U);
        double k = Shape(g), w = Math.Min(cvW, cvH * k), h = w / k, rc = Ds.RCard * U;
        var cv = new Rect(slot.Center.X - w * U / 2, slot.Center.Y - h * U / 2, w * U, h * U);
        dc.DrawRectangle(Br(Color.FromArgb(80, 0, 0, 0)), null, cv.Translate(new Vector(0, 8 * U)).Inflate(2 * U), rc, rc);
        if ((g.Cover ?? g.Shot ?? g.Title) is { } pic) Picture(dc, pic, cv, fill: true, corner: rc, at: 260 * U, placeholder: A(Th.Text, 0.07));
        else { dc.DrawRectangle(Br(A(Th.Text, 0.07)), null, cv, rc, rc); Text(dc, T(Named(g), Ds.Button * UT, Th.Text, cv.Width * 0.85, 4, Medium, TextAlignment.Center), cv, 1, true); }
        Mark(dc, g, cv, rc);

        // the words beside it: where it was picked from, the name, its device and facts, the story, when it was played last, the buttons
        double colW = card.Width - (pad * 2 + cvW + gap) * U, colX = Rtl ? card.X + pad * U : slot.Right + gap * U, y = slot.Y;
        y += Line(dc, PickFrom, Ds.Small * UT, AccText, new Rect(colX, y, colW, 26 * U), Medium) + 10 * U;
        double ts = Ds.BoxTitle * 1.25 * UT;
        y += Para(dc, Named(g), ts, Th.Text, new Rect(colX, y, colW, 0), 2, Bold, ts * 1.22) + 6 * U;
        var dev = g.Group ?? g.From ?? (Found == null ? Cur : null);
        y += Line(dc, Join("  ·  ", dev != null && LibData.Real(dev) ? dev.FullName : "", g.Year, GenreText(g.Genre), PlayersText(g.Players)), Ds.Small * UT, Th.Text2, new Rect(colX, y, colW, 26 * U), Medium) + 14 * U;
        double btnTop = slot.Bottom - Ds.PillH * U;
        var played = T(g.LastPlayed != "" ? Lang.Tr("آخر مرة لعبتها: ", "Last played: ") + LastPlayed(g.LastPlayed) : Lang.Tr("ما لعبتها للحين", "You haven't played it yet"), Ds.Small * UT, Th.Text2, colW, 1, Medium);
        double py = btnTop - 16 * U - played.Height; Text(dc, played, new Rect(colX, py, colW, played.Height));
        double lineH = Ds.Body * UT * 1.6; int lines = (int)((py - 10 * U - y) / lineH);
        if (g.Desc != "" && lines > 0) Para(dc, Fit(g.Desc, Ds.Body * UT, colW, Math.Min(lines, 5), lineH), Ds.Body * UT, A(Th.Text, 0.75), new Rect(colX, y, colW, 0), 0, Regular, lineH);
        var sc = PickCard(); StateButtons(dc, sc, 0, btnTop / U, false, Rtl ? colX + colW - ButtonsWidth(sc) : colX);
    }
}

public sealed partial class LibraryWindow
{
    static readonly Random pickRnd = int.TryParse(Environment.GetEnvironmentVariable("OASIS_PICK_SEED"), out var seed) ? new Random(seed) : new Random();
    /// the games still to suggest (shuffled), and whether they are every game (the systems' screen) or the open list's
    readonly List<LibGame> pickBag = new(); bool pickAll;

    /// the games a suggestion comes from now, and their name on the card
    (List<LibGame> games, string from, bool all) PickScope()
    {
        static bool Game(LibGame g) => !g.Name.StartsWith("━━");   // (a title row of an old multiplayer list is not a game)
        if (v.InGames)
        {
            var here = v.List.Where(Game).ToList();
            if (here.Count > 0)
            {
                var s = v.CurSystem!;
                string name = v.Found != null ? Lang.Tr("نتايج البحث", "the search's results") : s.Name switch
                {
                    LibData.All => Lang.Tr("كل ألعابك", "all your games"), LibData.Fav => Lang.Tr("المفضلة", "your favourites"), LibData.Recent => Lang.Tr("آخر ما لعبت", "what you played last"),
                    "multiplayer" => Lang.Tr("الألعاب الجماعية", "the multiplayer games"), _ => Lang.Tr("ألعاب ", "the games of ") + s.FullName,
                };
                if (v.Found == null && v.FavOnly && s.Name != LibData.Fav) name += Lang.Tr("، المفضلة بس", ", favourites only");
                if (v.Found == null && v.MultiOnly && s.Name != "multiplayer") name += Lang.Tr("، الجماعية بس", ", multiplayer only");
                return (here, name, false);
            }
        }
        var every = (v.Systems.FirstOrDefault(s => s.Name == LibData.All)?.Games ?? v.Systems.Where(LibData.Real).SelectMany(s => s.Games).ToList()).Where(Game).ToList();
        return (every, Lang.Tr("كل ألعابك", "all your games"), true);
    }

    /// the card opens with a first game (not the one the choice is on now, when there is another)
    void PickGame()
    {
        if (running != null || v.Busy != null || v.Systems.Count == 0 || v.Alert != null || settingsShown) return;
        var (games, from, all) = PickScope(); if (games.Count == 0) return;
        HideTopCard(); if (updCard.IsVisible) HideUpdates();
        v.MenuOpen = false; pickAll = all; pickBag.Clear(); pickBag.AddRange(games);
        for (int i = pickBag.Count - 1; i > 0; i--) { int j = pickRnd.Next(i + 1); (pickBag[i], pickBag[j]) = (pickBag[j], pickBag[i]); }
        if (!all && v.CurGame is { } cur && pickBag.Count > 1 && pickBag[^1] == cur) (pickBag[0], pickBag[^1]) = (pickBag[^1], pickBag[0]);
        v.PickFrom = Lang.Tr("اخترنا لك من ", "Picked for you from ") + from; v.PickMore = games.Count > 1;
        v.Pick = pickBag[^1]; pickBag.RemoveAt(pickBag.Count - 1);
        Ui.Log($"library: pick a game: {games.Count} to pick from ({(all ? "every game" : "the open list")}): {v.Pick.Name}");
        SetHelp(); v.InvalidateVisual();
    }

    /// another one: the next of the shuffled games; all shown: shuffled again (never the same one twice in a row)
    void PickNext()
    {
        if (v.Pick is not { } was || !v.PickMore) return;
        if (pickBag.Count == 0)
        {
            pickBag.AddRange(PickScope().games.Where(g => g != was));
            for (int i = pickBag.Count - 1; i > 0; i--) { int j = pickRnd.Next(i + 1); (pickBag[i], pickBag[j]) = (pickBag[j], pickBag[i]); }
            if (pickBag.Count == 0) return;
        }
        v.Pick = pickBag[^1]; pickBag.RemoveAt(pickBag.Count - 1); v.InvalidateVisual();
        Ui.Log("library: pick a game: another one: " + v.Pick.Name);
    }

    void ClosePick() { v.Pick = null; pickBag.Clear(); SetHelp(); v.InvalidateVisual(); }

    /// Play: the choice goes to that game in its list (the player comes back to it after the game), then it starts as ✕ on it does
    void PickPlay()
    {
        if (v.Pick is not { } g) return;
        v.Pick = null; pickBag.Clear(); v.Area = LibraryView.Zone.Row;
        if (v.InPage) LeavePage();
        if (pickAll || !v.InGames || v.List.IndexOf(g) < 0)
        {
            // picked from every game (the systems' screen): the "All" list opens on it
            if (v.Query != null) EndSearch();
            int all = v.Systems.FindIndex(s => s.Name == LibData.All);
            if (all >= 0) { v.Sys = all; v.FavOnly = v.MultiOnly = false; v.ListChanged(); Open(v.Systems[all]); }
        }
        if (v.InGames && v.List.IndexOf(g) is >= 0 and var at) { v.Game = at; v.GameSince = DateTime.Now; v.GamePos = v.GameTarget(); }
        SetHelp(); v.InvalidateVisual();
        Ui.Log("library: pick a game: play");
        Play(v.InGames ? v.Systems[v.Sys] : g.From ?? v.Systems[v.Sys], g);
    }

    /// a button while the card is open: ✕ plays, □ (or L3 again) another one, ○ or ☰ puts it away; nothing else moves under it
    bool PickPress(int b)
    {
        if (v.Pick == null) return false;
        if (b == Pads.South) PickPlay();
        else if (b is Pads.West or Pads.L3) PickNext();
        else if (b is Pads.East or Pads.Start) ClosePick();
        return true;
    }
}
