// The game's page (□), as the mockup n2-gamepage draws it: the top bar, the cover at the start side with Play under it, then the
// game's name, its facts and story, and under them the page's tabs (Game settings, Cheats, Game manual: only the ones the game has)
// over one panel: the tab's rows at the start side (a setting's value in a pill between two arrows, a cheat's switch), the game as it
// will look (or a word about cheats, or the manual) at the end side. A change is kept at once, for this game only.
// The arrows: Play or the rows (PageFocus); L1 / R1 the tabs; ○ back one step (the rows to Play, Play to the games).
// The manual opens over the whole screen (ManualPage). What it shows and saves: GameInfo.cs. The buttons pressed in it: GamePagePress.cs.
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public enum PageView { Main, Settings, Cheats, Manual, Mods }

public sealed partial class LibraryView
{
    public bool InPage; public int PageSel;
    /// View: the page (Main) or the manual over the whole screen; Tab: the tab shown on the page (Settings, Cheats or Manual)
    public PageView View, Tab = PageView.Settings; public GameInfo? Info;
    /// where the arrows are: Play, the tab's rows, the tab pills or Favourite
    public int PageFocus;
    public const int FocusPlay = 0, FocusRows = 1, FocusTabs = 2, FocusFav = 3, FocusCover = 4, FocusVideo = 5, FocusFriend = 7;   // (FocusCover: «الغلاف غلط؟», LibraryCover.cs)
    /// the arrow last pressed on a row (lit for a moment): its row, -1 the one before / 1 the next one, when
    public int ArrowRow = -1, ArrowDir; public DateTime ArrowAt;
    public int OptSel;                     // the chosen row of the tab
    public bool ModSide; public int ModSideSel; int modFirst, modTop, modEnd;   // the Mods tab: in the box beside the list, on the chosen mod's choices
    public string ModType = "";            // the Mods tab: the store's mods of one kind only ("" = every kind)
    public string Said = "";               // "saved" for a moment under the rows
    public List<string> Pages = new(); public int PageNo; public bool Zoomed; public double ZoomY; public string PagesWhy = "";   // the manual
    int optFirst;
    // the wheel on the page: the list under the pointer moves, the chosen row stays (it moved the choice, which the mouse does not show, and
    // the list only once the choice had passed its end). Until another row is chosen, or the keys or a controller are used
    public Rect ListBox, SideBox, ChipsBox;   // (as drawn last: the tab's list when it is longer than its panel, a mod's choices, the chips: LibraryTop.cs)
    (LibGame? game, PageView tab, int sel) listHeld, sideHeld; int listFit = 1;
    bool ListHeld => MouseMode && CurGame != null && listHeld == (CurGame, TabNow, OptSel);
    bool SideHeld => MouseMode && CurGame != null && sideHeld == (CurGame, TabNow, OptSel * 1000 + ModSideSel);
    readonly List<(Rect box, int i)> switches = new();
    /// a click on a row's own switch (it acts at once; a click elsewhere on the row chooses it first)
    public bool OnSwitch(Point p, int i) => switches.Exists(s => s.i == i && s.box.Contains(p));
    public void WheelPage(int by)
    {
        if (SideBox.Width > 0 && MouseAt is { } p && SideBox.Contains(p)) { sideHeld = (CurGame, TabNow, OptSel * 1000 + ModSideSel); modFirst += by; return; }
        if (ListBox.Width <= 0) return;
        listHeld = (CurGame, TabNow, OptSel); by *= Math.Max(1, listFit / 4); if (IsMods(TabNow)) modTop = Math.Max(0, modTop + by); else optFirst += by;
    }
    /// a list longer than its panel: how much of it is in sight, and where, at the panel's end edge
    void ListMark(DrawingContext dc, Rect panel, double from, double part)
    {
        double w = 4 * U, m = 18 * U, tall = panel.Height - 2 * m, ph = Math.Max(28 * U, tall * part), x = Rtl ? panel.X + 5 * U : panel.Right - 5 * U - w;
        dc.DrawRectangle(Br(A(Th.Text, 0.07)), null, new Rect(x, panel.Y + m, w, tall), w / 2, w / 2);
        dc.DrawRectangle(Br(A(Th.Text, 0.32)), null, new Rect(x, panel.Y + m + (tall - ph) * Math.Clamp(from, 0, 1), w, ph), w / 2, w / 2);
    }

    /// the tabs this game has, in the mockup's order (from the start side)
    public List<PageView> Tabs()
    {
        var l = new List<PageView>(); if (Info == null) return l;
        if (Info.Settings.Count > 0) l.Add(PageView.Settings); if (Info.Cheats != null) l.Add(PageView.Cheats);
        // «المودات», one tab: the player's own mods (a Switch game always: «أضف مود من جهازك» is there), under them the store's / Cemu's
        // community packs / RPCS3's patches; or only his texture packs (PS1, PS2, GameCube, Wii, 3DS, PSP). A game with none has no tab
        if (Info.TitleId != "" ? Info.Emu == "lichii" || Info.Mods is not { Count: 0 } : Info.Mods is { Count: > 0 }) l.Add(PageView.Mods);
        if (Info.Manual != null) l.Add(PageView.Manual);
        return l;
    }
    /// the tab shown: the chosen one when the game has it, else its first
    public PageView TabNow { get { var t = Tabs(); return t.Contains(Tab) ? Tab : t.Count > 0 ? t[0] : PageView.Main; } }

    static readonly Typeface Icons = new(new FontFamily("avares://oasis-play/Assets/fa#Font Awesome 7 Free"), FontStyle.Normal, FontWeight.Black);

    void PageBack(DrawingContext dc, LibGame game, double dim)
    {
        dc.DrawRectangle(Br(Th.Background), null, new Rect(0, 0, W, H));
        if ((game.Shot ?? game.Title) is { } bg) { Picture(dc, bg, new Rect(0, 0, W, H), fill: true, peek: !Settled); dc.DrawRectangle(Br(A(Th.Background, dim)), null, new Rect(0, 0, W, H)); }
        else Backdrop(dc, Th.GamesBackground, Math.Max(Th.GamesDim, 0.5));
    }

    /// «رجوع» at the end side of the page's top, as Settings have theirs (for the mouse: before, only Esc, ○ or the bar's small key left the page)
    double backTop = Ds.TopBarH + Ds.S7;   // (where the page has it: the bigger picture's own is over it, LibraryShot.cs)
    double BackPill(DrawingContext dc, double top, bool over = false)
    {
        if (View != PageView.Manual) backTop = top;
        var word = Lang.Tr("رجوع", "Back"); double w = T(word, Ds.Button * UT, Th.Text, 0, 1, Medium).Width / U + Ds.IconM + Ds.S3 + 2 * 26;
        var b = S(W / U - Ds.Margin - w, top, w, Ds.PillH); bool hov = Hover == HoverBack; if (over) dc.DrawRectangle(Br(Th.Background), null, b, b.Height / 2, b.Height / 2);
        PillButton(dc, b, Rtl ? "\uf061" : "\uf060", word, false, false); if (hov) dc.DrawRectangle(Br(A(Th.Text, 0.10)), null, b, b.Height / 2, b.Height / 2);
        Hit(b, HitKind.PageButton, 3); return w;
    }
    public const int HoverBefore = 50020, HoverNext = 50021, HoverBack = 50003, HoverFilm = 50004;

    /// a pill button: Play (the sand gradient) or an outlined one; on: the arrows are on it (a ring)
    void PillButton(DrawingContext dc, Rect b, string glyph, string word, bool play, bool on, Color? iconColor = null, bool fillIcon = false)
    {
        double r = b.Height / 2;
        if (play)
        {
            dc.DrawRectangle(Ds.AccGrad, null, b, r, r);   // (the one sand gradient of every main button: Design.cs)
        }
        else dc.DrawRectangle(Br(A(Th.Text, on ? 0.12 : 0.06)), Ds.Pen(Br(A(Th.Text, 0.16)), Math.Max(1, U)), b, r, r);
        if (on) Ring(dc, b, r);
        var color = play ? Ds.AccInkColor : Th.Text;
        var ft = T(word, (play ? Ds.PlayText : Ds.Button) * UT, color, 0, 1, play ? Bold : Medium);
        double isz = (play ? Ds.IconL : Ds.IconM) * U, gap = Ds.S3 * U, inner = isz + gap + ft.Width;
        double at = Rtl ? b.Right - (b.Width - inner) / 2 : b.X + (b.Width - inner) / 2;
        IconAt(dc, glyph, isz / 1.2, iconColor ?? color, new Point(Rtl ? at - isz / 2 : at + isz / 2, b.Center.Y), fillIcon);
        at += (Rtl ? -1 : 1) * (isz + gap);
        dc.DrawText(ft, new Point(Rtl ? at - ft.Width : at, b.Center.Y - ft.Height / 2));
    }

    void Page(DrawingContext dc)
    {
        DrewSettled = Settled;
        if (View == PageView.Manual) { ManualPage(dc); return; }
        var s = Cur!; var game = CurGame!; PageBack(dc, game, Day ? 0.8 : 0.86);
        TopBar(dc);
        double cr = Ds.RCard * U, cw = W / U, ch = H / U, top = Ds.TopBarH + 44, coverW = Math.Min(400, cw * 0.2);
        double bottom = ch - Ds.HintBarH - 36;

        // ---- the start side: the cover, Favourite and Play under it
        var play = S(Ds.Margin, bottom - Ds.PlayH, coverW, Ds.PlayH);
        PillButton(dc, play, "\uf04b", Lang.Tr("العب", "Play"), true, PageFocus == 0); Hit(play, HitKind.PageButton, 0);
        // (a game that can be played with a friend outside the home: «العب مع صاحبك» here, the star alone beside it. LibraryFriends.cs)
        string favWord = game.Favorite ? Lang.Tr("شيلها من المفضلة", "Unfavourite") : Lang.Tr("أضف للمفضلة", "Favourite"); FriendOn = FriendsBtn && CanFriend?.Invoke(s, game) == true;
        double favY = bottom - Ds.PlayH - Ds.S4 - Ds.PillH;
        var fav = FriendOn ? S(Ds.Margin + coverW - Ds.PillH, favY, Ds.PillH, Ds.PillH) : S(Ds.Margin, favY, coverW, Ds.PillH);
        if (FriendOn)
        {
            var fr = S(Ds.Margin, favY, coverW - Ds.PillH - Ds.S3, Ds.PillH);
            PillButton(dc, fr, "\uf500", Lang.Tr("العب مع صاحبك", "Play with a friend"), false, PageFocus == FocusFriend); Hit(fr, HitKind.PageButton, 9);
            dc.DrawRectangle(Br(A(Th.Text, PageFocus == FocusFav ? 0.12 : 0.06)), Ds.Pen(Br(A(Th.Text, 0.16)), Math.Max(1, U)), fav, fav.Height / 2, fav.Height / 2);
            IconAt(dc, "\uf005", Ds.IconM * U / 1.2, game.Favorite ? Color.Parse("#FFD166") : Th.Text, fav.Center, game.Favorite);
            if (PageFocus == FocusFav) Tip(dc, favWord, fav);
        }
        else PillButton(dc, fav, "\uf005", favWord, false, false, game.Favorite ? Color.Parse("#FFD166") : null, game.Favorite);
        if (PageFocus == FocusFav) Ring(dc, fav, fav.Height / 2);
        Hit(fav, HitKind.PageButton, 1);
        // «الغلاف غلط؟» over Favourite: its pictures looked for again on its own system (LibraryCover.cs); not for the multiplayer list's title rows
        // (beside it a button for a game with no video, to add one. A game with a video has it in the box beside its settings, and changes it
        // or takes it away there, made bigger: LibraryShot.cs. No such box, on a narrow screen: the button stays, in the sand colour)
        double wide = cw - 2 * Ds.Margin - coverW - 60; bool has = Videos.Of(s, game) != null, inBox = Tabs().Contains(PageView.Settings) && wide - Math.Min(800, wide * 0.6) - 28 >= 240;
        FilmOn = !has || !inBox;
        var wrong = S(Ds.Margin, bottom - Ds.PlayH - 2 * Ds.S4 - 2 * Ds.PillH, FilmOn ? coverW - Ds.PillH - Ds.S3 : coverW, Ds.PillH);
        PillButton(dc, wrong, "\uf03e", Lang.Tr("الغلاف غلط؟", "Wrong cover?"), false, PageFocus == FocusCover);
        Hit(wrong, HitKind.PageButton, 2);
        if (FilmOn)   // (LibraryVideo.cs)
        {
        var film = S(Ds.Margin + coverW - Ds.PillH, bottom - Ds.PlayH - 2 * Ds.S4 - 2 * Ds.PillH, Ds.PillH, Ds.PillH); bool filmOn = PageFocus == FocusVideo;
        dc.DrawRectangle(Br(A(Th.Text, filmOn ? 0.12 : 0.06)), Ds.Pen(Br(A(Th.Text, 0.16)), Math.Max(1, U)), film, film.Height / 2, film.Height / 2); if (filmOn) Ring(dc, film, film.Height / 2);
        IconAt(dc, "\uf03d", Ds.IconM * U / 1.2, has ? AccText : Th.Text, film.Center);
        Hit(film, HitKind.PageButton, 4); if (filmOn || Hover == HoverFilm) Tip(dc, has ? Lang.Tr("فيديو اللعبة", "The game's video") : Lang.Tr("أضف فيديو", "Add a video"), film);
        }
        double coverH = bottom - Ds.PlayH - 2 * Ds.S4 - 2 * Ds.PillH - Ds.S6 - top;
        var cov = S(Ds.Margin, top, coverW, coverH);
        if (game.Cover is { } c && Images.Get(c, (int)(cov.Width * Px), !Settled) is { } bmp)
        {
            double k = Math.Min(cov.Width / bmp.Size.Width, cov.Height / bmp.Size.Height), bw = bmp.Size.Width * k, bh = bmp.Size.Height * k;
            var dst = pageCover = new Rect(cov.Center.X - bw / 2, cov.Y, bw, bh);
            dc.DrawRectangle(Br(Color.FromArgb(110, 0, 0, 0)), null, dst.Translate(new Vector(0, 12 * U)).Inflate(4 * U), cr, cr);
            if (!(moving && go == Go.Page && flying != null))   // (on its way here: LibraryMotion.cs)
            { using (dc.PushClip(new RoundedRect(dst, cr))) dc.DrawImage(bmp, new Rect(bmp.Size), dst); Mark(dc, game, dst, cr); }
        }
        else
        {
            var ph = new Rect(cov.X, cov.Y, cov.Width, Math.Min(cov.Height, cov.Width * 1.4));
            dc.DrawRectangle(Br(A(Th.Text, 0.07)), Ds.Pen(Br(A(Th.Text, 0.12)), 1), ph, cr, cr);
            Text(dc, T(Named(game), Ds.Label * UT, Th.Text, ph.Width * 0.85, 4, Medium, TextAlignment.Center), ph, 1, true);
        }

        // ---- the words: after the cover, as wide as the screen allows
        double ix = Ds.Margin + coverW + 60, iw = cw - ix - Ds.Margin; var col = S(ix, 0, iw, 0); double y = top * U;
        // ---- a big size of the player's own: at least 4 of the tab's rows have to show (it was 1 of 7 at 200%). The story goes first, then the
        // stars, then the head is one line and the panel gets the whole height (the grid's own panel has the rest)
        var tabs = Tabs(); var tab = TabNow; int rows = tab == PageView.Manual ? 1 : Options; double starsH = game.Rating >= 0 ? 32 * U : 0; int tight = 0;
        {
            double head = Ds.Label * UT * 1.4 + 12 * U + Ds.Hero * UT * 1.15 * (T(Named(game), Ds.Hero * UT, Th.Text, 0, 1, Bold).Width > col.Width - 200 * U ? 2 : 1), factsH = (Ds.Caption + Ds.Label) * UT * 1.4 + Ds.S5 * U;
            int In(int t) => (int)((bottom * U - y - head - (t < 1 && game.Desc != "" ? Ds.Body * UT * 1.6 + 2 * Ds.S5 * U : 0) - (t < 2 ? starsH : 0) - factsH - (Ds.PillH + 12 + Ds.S5 + 2 * Ds.S4 + 40 + (tab == PageView.Settings ? 70 : 0)) * U) / (Ds.RowH * U));
            if (tabs.Count > 0) while (tight < 3 && In(tight) < Math.Min(rows, 4)) tight++;
        }
        bool compact = pageCompact = tight == 3; if (compact) { top = Ds.TopBarH + 16; bottom += 24; y = top * U; }
        double back = (BackPill(dc, top) + Ds.S5) * U;   // (the title keeps clear of it)
        if (compact)
        {
            var sy = T(CoverMarks.UnderName ? WithWords((game.From ?? s).FullName, game) : (game.From ?? s).FullName, Ds.Small * UT, AccText, 0, 1, Medium); double nw = col.Width - back - sy.Width - Ds.S4 * U; var nm = T(Named(game), Ds.BoxTitle * 1.2 * UT, Th.Text, nw, 1, Bold);
            dc.DrawText(nm, new Point(Rtl ? col.Right - nm.Width : col.X, y + (Ds.PillH * U - nm.Height) / 2)); double sx = Math.Min(nm.Width, nw) + Ds.S4 * U;
            dc.DrawText(sy, new Point(Rtl ? col.Right - sx - sy.Width : col.X + sx, y + (Ds.PillH * U - sy.Height) / 2)); y += (Ds.PillH + Ds.S3) * U;
        }
        else
        {
        y += Line(dc, WithWords((game.From ?? s).FullName, game), Ds.Label * UT, AccText, new Rect(col.X, y, col.Width, 32 * U), Medium) + 2 * U;
        y += Para(dc, Named(game), Ds.Hero * UT, Th.Text, new Rect(Rtl ? col.X + back : col.X, y, col.Width - back, 0), 2, Bold, Ds.Hero * UT * 1.15) + 10 * U;
        if (game.Rating >= 0 && tight < 2) { StarsFrom(dc, new Rect(col.X, y, col.Width, 20 * U), 9 * U, game.Rating); y += 32 * U; }
        // the facts: a small label over each value, side by side, only the ones the game has
        var facts = new List<(string label, string value)>();
        void Fact(string ar, string en, string v) { if (!string.IsNullOrWhiteSpace(v)) facts.Add((Lang.Tr(ar, en), v)); }
        Fact("المطوّر", "Developer", game.Developer); Fact("السنة", "Year", game.Year); Fact("النوع", "Genre", GenreText(game.Genre));
        Fact("اللاعبين", "Players", PlayersText(game.Players)); if (game.LastPlayed != "") Fact("آخر مرة لعبتها", "Last played", LastPlayed(game.LastPlayed));
        if (facts.Count > 0)
        {
            double fx = 0, rowH = 0;
            foreach (var (label, value) in facts)
            {
                var lt = T(label, Ds.Caption * UT, A(Th.Text, 0.6), 0, 1); var vt = T(value, Ds.Label * UT, Th.Text, 300 * U, 1, Medium);
                double w = Math.Max(lt.Width, vt.Width);
                if (fx > 0 && fx + w > col.Width) { y += rowH + Ds.S4 * U; fx = 0; }
                double at = Rtl ? col.Right - fx : col.X + fx;
                dc.DrawText(lt, new Point(Rtl ? at - lt.Width : at, y)); dc.DrawText(vt, new Point(Rtl ? at - vt.Width : at, y + lt.Height + 2 * U));
                rowH = lt.Height + vt.Height + 2 * U; fx += w + Ds.S7 * U;
            }
            y += rowH + Ds.S5 * U;
        }
        }
        // the tabs and their panel at the bottom, as tall as their rows (or the picture beside them) need; the story takes the room over them
        bool story = game.Desc != "" && tight < 1;
        double lineH = Ds.Body * UT * 1.6, tabsH = (compact ? Ds.PillH + 8 : Ds.PillH + 12) * U, tabGap = (compact ? Ds.S3 : Ds.S5) * U, listW = Math.Min(800 * U, col.Width * 0.6), gapP = 28 * U, sideW = col.Width - listW - gapP;
        double rowsH = (Math.Min(Math.Max(rows, 1), 6) * Ds.RowH + 2 * Ds.S4) * U + (tab == PageView.Settings ? 110 * U : tab == PageView.Cheats ? 44 * U : 0);
        if (IsMods(tab)) rowsH = Math.Min(ModLines().Sum(l => ModLineH(l, listW - 2 * Ds.S4 * U)), 7 * Ds.RowH * U) + 2 * Ds.S4 * U + 44 * U;   // (its two sections: titles and words among the rows)
        double sideNeed = tab == PageView.Settings && sideW >= 240 * U ? sideW * 9 / 16 + 44 * U : 0;
        double panelH = Math.Max(Math.Max(rowsH, sideNeed), 220 * U), storyMin = story ? lineH + Ds.S5 * U : 0;
        panelH = Math.Max(Math.Min(200 * U, bottom * U - y - tabsH - tabGap), Math.Min(panelH, bottom * U - y - storyMin - tabsH - tabGap));
        double tabsY = bottom * U - panelH - tabGap - tabsH;
        int lines = tabs.Count == 0 ? 6 : Math.Clamp((int)((tabsY - Ds.S5 * U - y) / lineH), 1, 5);
        if (story) y += Para(dc, Fit(game.Desc, Ds.Body * UT, col.Width, lines, lineH), Ds.Body * UT, A(Th.Text, 0.82), new Rect(col.X, y, col.Width, 0), 0, Regular, lineH) + Ds.S5 * U;
        // (the tabs right under the story and the panel down to the bottom: no empty band between the words and the tabs)

        if (tabs.Count == 0)
        {
            // nothing to set for this game: its picture fills the room under the words
            if ((game.Shot ?? game.Title) is { } pic && bottom * U - y > 160 * U)
            {
                double phh = bottom * U - y, pww = Math.Min(col.Width, phh * 16 / 9);
                Picture(dc, pic, new Rect(Rtl ? col.Right - pww : col.X, y, pww, phh), fill: true, peek: !Settled, corner: Ds.RBox * U);
                ShotMark(dc, new Rect(Rtl ? col.Right - pww : col.X, y, pww, phh), Ds.RBox * U, true);
            }
            return;
        }
        // ---- the tabs: one group of pills from the start side
        {
            double pad = compact ? 4 : 6, x = pad; var parts = new List<(PageView t, string g, string w, double width)>();
            foreach (var t in tabs)
            {
                var (g, ar, en) = t switch { PageView.Settings => ("\uf1de", "إعدادات اللعبة", "Game settings"), PageView.Cheats => ("\ue2ca", "أكواد الغش", "Cheats"), PageView.Mods => ("\uf12e", "المودات", "Mods"), _ => ("\uf02d", "دليل اللعبة", "Game manual") };
                var ft = T(Lang.Tr(ar, en), Ds.Button * UT, Th.Text, 0, 1, Bold); parts.Add((t, g, Lang.Tr(ar, en), ft.Width / U + Ds.IconM + Ds.S3 + 2 * 26));
            }
            double gw = parts.Sum(p => p.width) + pad * 2 + (parts.Count - 1) * 4;
            var grp = new Rect(Rtl ? col.Right - gw * U : col.X, y, gw * U, tabsH);
            if (parts.Count > 1) dc.DrawRectangle(Br(A(Th.Text, 0.05)), Ds.Pen(Br(A(Th.Text, 0.09)), Math.Max(1, U)), grp, tabsH / 2, tabsH / 2);   // (one alone: a heading, nothing to choose)
            for (int i = 0; i < parts.Count; i++)
            {
                var (t, g, word, width) = parts[i]; bool on = t == tab;
                var b = new Rect(Rtl ? grp.Right - (x + width) * U : grp.X + x * U, grp.Y + pad * U, width * U, Ds.PillH * U); x += width + 4;
                // (the open tab: a quiet fill, never the sand gradient: that is Play's alone on this page)
                if (on && parts.Count > 1) dc.DrawRectangle(Br(A(Th.Text, 0.14)), null, b, b.Height / 2, b.Height / 2);
                if (on && PageFocus == FocusTabs) Ring(dc, b, b.Height / 2);
                var color = on ? Th.Text : Th.Text2; var ft = T(word, Ds.Button * UT, color, 0, 1, on ? Bold : Medium);
                double isz = Ds.IconM * U, gap = Ds.S3 * U, inner = isz + gap + ft.Width, at = Rtl ? b.Right - (b.Width - inner) / 2 : b.X + (b.Width - inner) / 2;
                IconAt(dc, g, isz / 1.2, color, new Point(Rtl ? at - isz / 2 : at + isz / 2, b.Center.Y)); at += (Rtl ? -1 : 1) * (isz + gap);
                dc.DrawText(ft, new Point(Rtl ? at - ft.Width : at, b.Center.Y - ft.Height / 2));
                Hit(b, HitKind.PageTab, (int)t);
            }
            y += tabsH + tabGap;
        }
        // ---- the panel: the rows at the start side, the picture or a word at the end side
        panelH = bottom * U - y;
        var list = new Rect(Rtl ? col.Right - listW : col.X, y, listW, panelH);
        var side = new Rect(Rtl ? col.X : col.X + listW + gapP, y, col.Width - listW - gapP, panelH);
        dc.DrawRectangle(PanelFill, Ds.Pen(Br(A(Th.Text, 0.08)), Math.Max(1, U)), list, Ds.RBox * U, Ds.RBox * U);
        TabRows(dc, list, tab);
        if (side.Width < 240 * U) return;
        if (tab == PageView.Settings)
        {
            // DS, 3DS: the two screens where the game will have them, and what the button changes them to
            if (Info!.Settings.Any(s => s.Id == "screens"))
            {
                ScreensPic.Both(dc, new Rect(side.X, side.Y, side.Width, Math.Min(panelH, (side.Width * 9 / 16 + 60 * U) * 2)), Info.Core, Info.Screens, Images.Get(game.Shot ?? game.Title, (int)(side.Width * Px)), Ds.Small * UT, Br(Th.Text2), Ds.RCard * U);
                if (ShotVideo || (game.Shot ?? game.Title) != null) ShotMark(dc, new Rect(side.X, side.Y, side.Width, Math.Min(panelH, (side.Width * 9 / 16 + 60 * U) * 2)), Ds.RCard * U, true);
                return;
            }
            // (only what is inside the game: its picture, and its video over it once it plays; never the cover, which says nothing about the settings)
            bool shows = (game.Shot ?? game.Title) != null || ShotVideo; double by = side.Y;
            var box = new Rect(side.X, side.Y, side.Width, Math.Min(side.Width * 9 / 16, panelH - 44 * U));
            if (!shows)
            {
                dc.DrawRectangle(PanelFill, Ds.Pen(Br(A(Th.Text, 0.08)), Math.Max(1, U)), box, Ds.RBox * U, Ds.RBox * U);
                var none = T(Lang.Tr("ما لها صورة من داخل اللعبة", "No picture from inside the game"), Ds.Small * UT, Th.Text2, box.Width - 40 * U, 2, Medium, TextAlignment.Center);
                double isz = Ds.IconL * U, ny = box.Center.Y - (isz + Ds.S3 * U + none.Height) / 2; IconAt(dc, "\uf03e", isz / 1.2, A(Th.Text, 0.45), new Point(box.Center.X, ny + isz / 2));
                dc.DrawText(none, new Point(box.X + 20 * U, ny + isz + Ds.S3 * U));
            }
            else
            {
                Preview(dc, game, box, Ds.RBox * U); ShotMark(dc, box, Ds.RBox * U, false); by = box.Bottom + Ds.S3 * U;
                var cap = T(Lang.Tr("كذا بتطلع اللعبة بهالإعدادات", "How the game will look with these settings"), Ds.Small * UT, Th.Text2, side.Width, 1, Medium);
                Text(dc, cap, new Rect(side.X, by, side.Width, cap.Height)); by += cap.Height + Ds.S4 * U;
            }
        }
        else
        {
            // a word about the tab, in a box as tall as the rows' panel
            dc.DrawRectangle(PanelFill, Ds.Pen(Br(A(Th.Text, 0.08)), Math.Max(1, U)), side, Ds.RBox * U, Ds.RBox * U);
            double px = Ds.BoxPadX * U, by = side.Y + Ds.BoxPadY * U; var inner = side.Deflate(new Thickness(px, 0));
            var title = tab == PageView.Cheats ? Lang.Tr("عن الأكواد", "About cheats") : IsMods(tab) ? ModTitle() : Lang.Tr("عن الدليل", "About the manual");
            var tt = T(title, Ds.BoxTitle * UT, Th.Text, inner.Width - 40 * U, 1, Bold); double isz = Ds.IconL * U;
            IconAt(dc, "\uf129", isz / 1.2, Th.Text, new Point(Rtl ? inner.Right - isz / 2 : inner.X + isz / 2, by + tt.Height / 2));
            dc.DrawText(tt, new Point(Rtl ? inner.Right - isz - Ds.S3 * U - tt.Width : inner.X + isz + Ds.S3 * U, by)); by += tt.Height + Ds.S3 * U;
            if (IsMods(tab) && PageFocus == FocusRows && ModNow is { Opts.Count: > 0 } om) { ModOpts(dc, inner, by, side, om); return; }
            // a store mod's own picture over its words, when it has one
            if (IsMods(tab) && PageFocus == FocusRows && ModNow is { Pic: not "" } pm)
            {
                var pf = OasisPlay.ModStore.Picture(pm, () => Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual));
                double ph = Math.Min(inner.Width * 9 / 16, side.Height * 0.46), pw = Math.Min(inner.Width, ph * 16 / 9); var pb = new Rect(Rtl ? inner.Right - pw : inner.X, by, pw, ph);
                if (pf != null) Picture(dc, pf, pb, fill: true, corner: Ds.RCard * U);
                else if (OasisPlay.ModStore.PictureComing(pm)) dc.DrawRectangle(Br(A(Th.Text, 0.06)), null, pb, Ds.RCard * U, Ds.RCard * U);
                if (pf != null || OasisPlay.ModStore.PictureComing(pm)) by = pb.Bottom + Ds.S4 * U;
            }
            var words = IsMods(tab) ? ModWords() : tab == PageView.Cheats
                ? Lang.Tr("الكود يشتغل مع اللعبة من أول ما تفتحها، ويبقى لهاللعبة بس. بعض الأكواد تخرّب ملف الحفظ لو تركتها شغّالة، فاطفها قبل ما تحفظ. لو صار شي غريب في اللعبة وقّفه من هنا.",
                          "A cheat works from the moment the game starts, for this game only. Some cheats can break a save if left on, so turn them off before you save. If the game acts strangely, turn it off here.")
                : Lang.Tr("كتيّب اللعبة الأصلي، صفحة صفحة. الأسهم تقلّب الصفحات، و✕ يكبّر الصفحة.", "The game's own booklet, page by page. The arrows turn the pages and ✕ zooms in.");
            Para(dc, words, Ds.Small * UT, A(Th.Text, 0.75), new Rect(inner.X, by, inner.Width, 0), 0, Regular, Ds.Small * UT * 1.7);
        }
    }

    /// the tab's rows inside the panel: a setting's name and its value between two arrows, a cheat's switch, the manual's one row
    bool pageCompact;   // (a big size of the player's own: lower rows, one line under them)
    void TabRows(DrawingContext dc, Rect panel, PageView tab)
    {
        double pad = (pageCompact ? Ds.S3 : Ds.S4) * U, rh = (pageCompact ? 54 : Ds.RowH) * U, r = Ds.RCard * U; bool focus = PageFocus == 1; switches.Clear();
        var area = panel.Deflate(pad);
        if (tab == PageView.Manual)
        {
            var b = new Rect(area.X, area.Y, area.Width, rh); bool on = focus;
            if (on) { dc.DrawRectangle(Br(A(Th.Selected, 0.10)), null, b, r, r); Ring(dc, b, r); }
            Hit(b, HitKind.Option, 0); double isz = Ds.IconM * U;
            IconAt(dc, "\uf02d", isz / 1.2, Th.Text, new Point(Rtl ? b.Right - 24 * U - isz / 2 : b.X + 24 * U + isz / 2, b.Center.Y));
            var ft = T(Lang.Tr("افتح دليل اللعبة", "Open the game manual"), Ds.Label * UT, Th.Text, b.Width - 120 * U, 1, Medium);
            dc.DrawText(ft, new Point(Rtl ? b.Right - 24 * U - isz - Ds.S3 * U - ft.Width : b.X + 24 * U + isz + Ds.S3 * U, b.Center.Y - ft.Height / 2));
            Chevron(dc, Rtl ? b.X + 24 * U : b.Right - 24 * U - 7 * U, b.Center.Y, 7 * U, Rtl, A(Th.Text, 0.6));
            return;
        }
        bool set = tab == PageView.Settings; int n = Options;
        double noteH = (pageCompact && set ? 0 : 40) * U, about = set ? (pageCompact ? 40 : 70) * U : 0; bool low = pageCompact && set; int fit = Math.Max(1, (int)((area.Height - noteH - about) / rh));
        int last = Math.Clamp(OptSel, 0, Math.Max(0, n - 1));
        optFirst = n <= fit ? 0 : ListHeld ? Math.Clamp(optFirst, 0, n - fit) : Math.Clamp(optFirst, Math.Max(0, last - fit + 1), Math.Min(n - fit, last));
        double y = area.Y; var shown = new List<(int i, double y, bool first)>();   // (first: no line over it)
        if (IsMods(tab)) ModSections(dc, new Rect(area.X, area.Y, area.Width, area.Height - noteH), last, shown, out fit);
        else for (int k = optFirst; k < Math.Min(n, optFirst + fit); k++, y += rh) shown.Add((k, y, k == optFirst));
        listFit = Math.Max(1, shown.Count); if (n > shown.Count) { ListBox = panel; if (IsMods(tab)) ListMark(dc, panel, modEnd > 0 ? (double)modTop / modEnd : 0, (double)shown.Count / n); else ListMark(dc, panel, (double)optFirst / (n - fit), (double)fit / n); }
        foreach (var (i, ry, first) in shown)
        {
            var card = IsMods(tab) && ModList![i] is { Source: "fps60", Tag: StoreMod } cm ? cm : null;
            var row = Row(i); var b = new Rect(area.X, ry, area.Width, card != null ? ModCardH * U : rh); bool on = focus && i == OptSel; Hit(b, HitKind.Option, i);
            if (card != null) { }
            else if (on) { dc.DrawRectangle(Br(A(Th.Selected, 0.10)), null, b, r, r); Ring(dc, b, r); }
            else if (!first && !(focus && i - 1 == OptSel) && !(i > 0 && ModCardAt(tab, i - 1))) dc.DrawRectangle(Br(A(Th.Text, 0.08)), null, new Rect(b.X + 12 * U, b.Y, b.Width - 24 * U, Math.Max(1, U)));
            double ip = 24 * U, cy = b.Center.Y;
            if (card != null)
            {
                // «60 إطار بضغطة وحدة»: the store's 60 FPS mod as one card: what it is, whether it is written for this copy of the game, a switch
                var fm = (StoreMod)card.Tag!; var cb = new Rect(b.X, b.Y + 4 * U, b.Width, b.Height - 12 * U); cy = cb.Center.Y;
                dc.DrawRectangle(Br(A(Th.Selected, on ? 0.16 : 0.08)), Ds.Pen(Br(A(Th.Selected, on ? 0.0 : 0.38)), Math.Max(1, U)), cb, r, r); if (on) Ring(dc, cb, r);
                double isz = Ds.IconL * U; IconAt(dc, "\uf0e7", isz / 1.2, AccText, new Point(Rtl ? cb.Right - ip - isz / 2 : cb.X + ip + isz / 2, cy));
                double tw = cb.Width - 2 * ip - isz - Ds.S4 * U - Ds.SwitchW * U - Ds.S5 * U, tx = ip + isz + Ds.S4 * U;
                var t1 = T(Lang.Tr("60 إطار بضغطة وحدة", "60 FPS in one press"), Ds.Label * UT, Th.Text, tw, 1, Bold);
                var t2 = T(ModFit(fm, false), Ds.Caption * UT, fm.Fit == 2 ? Th.Text2 : AccText, tw, 1, Medium); double th = t1.Height + 4 * U + t2.Height;
                dc.DrawText(t1, new Point(Rtl ? cb.Right - tx - t1.Width : cb.X + tx, cy - th / 2));
                dc.DrawText(t2, new Point(Rtl ? cb.Right - tx - t2.Width : cb.X + tx, cy - th / 2 + t1.Height + 4 * U));
                bool onV = fm.Installed; double sw = Ds.SwitchW * U, sh = Ds.SwitchH * U, ex = Rtl ? cb.X + ip : cb.Right - ip; var st = new Rect(Rtl ? ex : ex - sw, cy - sh / 2, sw, sh); switches.Add((st.Inflate(14 * U), i));
                dc.DrawRectangle(onV ? Ds.AccGrad : Br(A(Th.Text, 0.18)), null, st, sh / 2, sh / 2);
                double kr2 = sh / 2 - 4 * U, kx2 = (onV != Rtl) ? st.Right - sh / 2 : st.X + sh / 2; dc.DrawEllipse(Br(onV ? Ds.AccInkColor : Th.Text), null, new Point(kx2, cy), kr2, kr2);
                continue;
            }
            if (IsMods(tab) && ModList![i].Source == "add")
            {
                // «أضف مود من جهازك…»: a plus, the words and a chevron, like the manual's row
                double isz = Ds.IconM * U; IconAt(dc, "\u002b", isz / 1.2, AccText, new Point(Rtl ? b.Right - ip - isz / 2 : b.X + ip + isz / 2, cy));
                var at = T(Lang.Tr(row.ar, row.en), Ds.Label * UT, Th.Text, b.Width - 140 * U, 1, on ? Bold : Medium);
                dc.DrawText(at, new Point(Rtl ? b.Right - ip - isz - Ds.S3 * U - at.Width : b.X + ip + isz + Ds.S3 * U, cy - at.Height / 2));
                Chevron(dc, Rtl ? b.X + ip : b.Right - ip - 7 * U, cy, 7 * U, Rtl, A(Th.Text, 0.6)); continue;
            }
            bool choice = IsMods(tab) && ModList![i].Source == "choice"; double ind = choice ? 30 * U : 0;   // (a pack's choice: in from its pack, quieter)
            var name = T(Lang.Tr(row.ar, row.en), (choice ? Ds.Small : Ds.Label) * UT, choice ? Th.Text2 : Th.Text, (IsMods(tab) && !choice ? b.Width - 2 * ip - Ds.SwitchW * U - Ds.S5 * U - (ModList![i].Opts.Count > 0 ? 100 * U : 0) : b.Width * 0.5) - ind, 1, on ? Bold : Medium);   // (a mod's switch is narrow: its name gets the rest)
            dc.DrawText(name, new Point(Rtl ? b.Right - ip - ind - name.Width : b.X + ip + ind, cy - name.Height / 2));
            double endX = Rtl ? b.X + ip : b.Right - ip;   // (the end side of the row: the value from here inwards)
            if (!set && row.optAr.Length == 2 && !choice)
            {
                // a cheat with on and off: a switch
                bool onV = row.value == 1; double sw = Ds.SwitchW * U, sh = Ds.SwitchH * U; var t = new Rect(Rtl ? endX : endX - sw, cy - sh / 2, sw, sh); switches.Add((t.Inflate(14 * U), i));
                dc.DrawRectangle(onV ? Ds.AccGrad : Br(A(Th.Text, 0.18)), null, t, sh / 2, sh / 2);
                double kr = sh / 2 - 4 * U, kx = (onV != Rtl) ? t.Right - sh / 2 : t.X + sh / 2;
                dc.DrawEllipse(Br(onV ? Ds.AccInkColor : Th.Text), null, new Point(kx, cy), kr, kr);
                if (IsMods(tab) && ModList![i].Opts is { Count: > 0 } ol && (ol.Count > 1 ? ol.Count : ol[0].Choices.Count) is var oc)   // (its choices are in the box beside: how many, and the way there)
                {
                    var ot = T(OptsWord(oc), Ds.Caption * UT, Th.Text2, 0, 1, Medium); double cw = 6 * U, g = Ds.S3 * U;
                    double ox = Rtl ? t.Right + Ds.S4 * U + cw + g : t.X - Ds.S4 * U - cw - g - ot.Width;
                    dc.DrawText(ot, new Point(ox, cy - ot.Height / 2));
                    Chevron(dc, Rtl ? t.Right + Ds.S4 * U : t.X - Ds.S4 * U - cw, cy, cw * 0.7, Rtl, A(Th.Text, 0.45), 2);
                }
                continue;
            }
            // the value between two arrows. Left as in Settings: the value Settings has (the words «مثل الإعدادات» beside it on the chosen row
            // only: on every row they said nothing); this game's own: what Settings has beside it
            var val = Lang.En ? row.optEn[row.value] : row.optAr[row.value]; string tag = "";
            if (set)
            {
                var st = Info!.Settings[i]; int bk = Array.IndexOf(st.Values, Info.Basic[i]); string basic = bk >= 0 ? (Lang.En ? st.OptEn : st.OptAr)[bk + 1] : "";
                if (st.Value == 0 && basic != "") { val = basic; tag = on ? Lang.Tr("مثل الإعدادات", "Default") : ""; }
                else if (st.Value > 0 && basic != "") tag = Lang.Tr("في الإعدادات: ", "Default: ") + basic;
            }
            var vt = T(val, Ds.Label * UT, Th.Text, 300 * U, 1, Bold); double aw = 6 * U, ag = 12 * U;
            double vx = Rtl ? endX + aw + ag : endX - aw - ag - vt.Width; dc.DrawText(vt, new Point(vx, cy - vt.Height / 2));
            // the two arrows: the one towards the end side is the next value (left in Arabic); lit for a moment when pressed, a button for the mouse
            bool lit = (DateTime.Now - ArrowAt).TotalMilliseconds < 240 && ArrowRow == i;
            void Arrow(double x, bool left)
            {
                int by = left == Rtl ? 1 : -1; bool press = lit && ArrowDir == by, hover = Hover == 30000 + i * 2 + (by > 0 ? 1 : 0);
                var c = press ? AccText : hover ? A(AccText, 0.9) : A(Th.Text, on ? 0.8 : 0.45);
                if (press) dc.DrawEllipse(Br(A(Th.Selected, 0.18)), null, new Point(x + aw / 2, cy), 15 * U, 15 * U);
                Chevron(dc, x, cy, aw, left, c, press ? 3.4 : 2.5);
                Hit(new Rect(x + aw / 2 - 20 * U, b.Y, 40 * U, rh), HitKind.OptArrow, i * 2 + (by > 0 ? 1 : 0));
            }
            Arrow(vx - ag - aw, true); Arrow(vx + vt.Width + ag, false);
            if (tag != "")
            {
                var tt = T(tag, Ds.Caption * UT, Th.Text2, 0, 1, Medium); double tx = Rtl ? vx + vt.Width + ag + aw + Ds.S5 * U : vx - ag - aw - Ds.S5 * U - tt.Width;
                dc.DrawText(tt, new Point(tx, cy - tt.Height / 2));
            }
        }
        // under the rows: a word about the chosen setting, then where they are kept, how many are on, "saved" for a moment
        if (low)
        {
            // (one line: "saved" for a moment, else what the setting does)
            var lt = T((n > fit ? Lang.Tr($"{last + 1} من {n}  ·  ", $"{last + 1} of {n}  ·  ") : "") + (Said != "" ? Said : Note()), Ds.Caption * UT, Said != "" ? AccText : Th.Text2, area.Width - 24 * U, 1, Medium);
            dc.DrawText(lt, new Point(Rtl ? area.Right - 12 * U - lt.Width : area.X + 12 * U, area.Bottom - (about + lt.Height) / 2)); return;
        }
        if (set && Note() is { Length: > 0 } note)
        {
            dc.DrawRectangle(Br(A(Th.Text, 0.08)), null, new Rect(area.X + 12 * U, y + 6 * U, area.Width - 24 * U, Math.Max(1, U)));
            Para(dc, note, Ds.Small * UT, A(Th.Text, 0.72), new Rect(area.X + 12 * U, y + 16 * U, area.Width - 24 * U, 0), 2, Regular, Ds.Small * UT * 1.55);
            y += about;
        }
        string under = Said != "" ? Said : IsMods(tab) ? ModsUnder(n) : set ? Lang.Tr("تنحفظ لهاللعبة بس، على طول. «مثل الإعدادات» يمشي على اختيارك في الإعدادات.", "Kept for this game only, at once. “Default” is what you picked in Settings.")
            : Lang.Tr($"تنحفظ لهاللعبة بس، وتشتغل من أول ما تفتحها. {Info!.CheatVals.Count(v => v > 0)} من {n} شغّالة.", $"Kept for this game only; they work when you start it. {Info!.CheatVals.Count(v => v > 0)} of {n} on.");
        int at0 = last, of = n;   // (a mod: its place in its own section; «أضف مود…» is not one of them)
        if (IsMods(tab)) { var sec = ModNow is { Source: not "add" } sm && !Extra(sm) ? ModList!.Where(m => m.Source != "add" && !Extra(m) && Mine(m) == Mine(sm)).ToList() : new(); at0 = sec.Count == 0 ? -1 : sec.IndexOf(ModNow!); of = sec.Count; }
        if (n > fit && at0 >= 0) under = Lang.Tr($"{at0 + 1} من {of}  ·  ", $"{at0 + 1} of {of}  ·  ") + under;
        var ut = T(under, Ds.Caption * UT, Said != "" ? AccText : Th.Text2, area.Width - 24 * U, 1, Medium);
        dc.DrawText(ut, new Point(Rtl ? area.Right - 12 * U - ut.Width : area.X + 12 * U, area.Bottom - noteH + (noteH - ut.Height) / 2));
    }

    /// a game's kind in the screen's language: the common English words of the game lists in Arabic (a word with no Arabic stays)
    static readonly Dictionary<string, string> GenresAr = new(StringComparer.OrdinalIgnoreCase)
    {
        ["action"] = "أكشن", ["adventure"] = "مغامرة", ["platform"] = "منصات", ["platformer"] = "منصات", ["racing"] = "سباق", ["driving"] = "سباق",
        ["sports"] = "رياضة", ["sport"] = "رياضة", ["puzzle"] = "ألغاز", ["fighting"] = "قتال", ["beat'em up"] = "قتال شوارع", ["beat 'em up"] = "قتال شوارع",
        ["shooter"] = "تصويب", ["shoot'em up"] = "تصويب", ["shoot 'em up"] = "تصويب", ["role-playing"] = "تقمّص أدوار", ["role playing"] = "تقمّص أدوار",
        ["rpg"] = "تقمّص أدوار", ["strategy"] = "استراتيجية", ["simulation"] = "محاكاة", ["music"] = "موسيقى", ["rhythm"] = "إيقاع",
        ["party"] = "حفلات", ["board"] = "ألعاب لوحية", ["card"] = "ورق", ["horror"] = "رعب", ["survival"] = "بقاء", ["stealth"] = "تخفّي",
        ["arcade"] = "أركيد", ["pinball"] = "فليبرز", ["educational"] = "تعليمية", ["quiz"] = "أسئلة", ["compilation"] = "مجموعة", ["open world"] = "عالم مفتوح",
        ["sandbox"] = "عالم مفتوح", ["light-gun"] = "مسدس ضوئي", ["lightgun"] = "مسدس ضوئي", ["flight"] = "طيران", ["maze"] = "متاهات", ["breakout"] = "تكسير الطوب",
        ["first-person"] = "منظور أول", ["third-person"] = "منظور ثالث", ["visual novel"] = "رواية مصوّرة", ["metroidvania"] = "مترويدفانيا", ["casual"] = "خفيفة",
    };
    static string GenreText(string g)
    {
        if (Lang.En || g == "" || !English(g)) return g;
        var parts = System.Text.RegularExpressions.Regex.Split(g, @"\s*[/,;]\s*|\s+-\s+").Where(p => p != "").Select(p => GenresAr.TryGetValue(p.Trim(), out var a) ? a : p.Trim()).Distinct().ToList();
        return string.Join("، ", parts);
    }

    // ================= the tab's rows
    (string ar, string en, string[] optAr, string[] optEn, int value) Row(int i)
    {
        if (TabNow == PageView.Settings) { var s = Info!.Settings[i]; return (s.Ar, s.En, s.OptAr, s.OptEn, s.Value); }
        if (IsMods(TabNow))
        {
            // a mod: its name with what kind it is, and a switch (in Lichii or not)
            var m = ModList![i];
            if (m.Source == "add") return ("أضف مود من جهازك…", "Add a mod from this PC…", Array.Empty<string>(), Array.Empty<string>(), 0);
            if (m.Source == "filter")   // (the store's mods by kind: «الكل» and each kind the store has for this game, between two arrows)
            {
                var kinds = ModTypes(); int all = kinds.Sum(k => k.n);
                return ("النوع", "Type", new[] { $"الكل ({all})" }.Concat(kinds.Select(k => $"{ModKind(k.kind).ar} ({k.n})")).ToArray(), new[] { $"All ({all})" }.Concat(kinds.Select(k => $"{ModKind(k.kind).en} ({k.n})")).ToArray(), Math.Max(0, kinds.FindIndex(k => k.kind == ModType) + 1));
            }
            if (m is { Source: "fps60", Tag: StoreMod f6 }) return ("60 إطار بضغطة وحدة", "60 FPS in one press", new[] { "مو مثبّت", "مثبّت" }, new[] { "Not installed", "Installed" }, f6.Installed ? 1 : 0);
            if (m.Source == "choice")   // (a choice inside the Wii U pack above it: its presets between two arrows)
            {
                string cn = m.Cat == "" ? "" : Iso(m.Cat);
                return (cn == "" ? "الخيار" : cn, cn == "" ? "Preset" : cn, m.Choices.Select(Iso).ToArray(), m.Choices.ToArray(), m.Pick);
            }
            if (m is { Source: "own", Type: "cheats" })   // (a cheat's folder: its name says so in the list too)
                return (Iso(CheatName(m)) + "  ·  كود غش", CheatName(m) + "  ·  cheat", new[] { "مطفّي", "شغّال" }, new[] { "Off", "On" }, m.Installed ? 1 : 0);
            if (Mine(m)) return (Iso(m.Name), m.Name, new[] { "مطفّي", "شغّال" }, new[] { "Off", "On" }, m.Installed ? 1 : 0);   // (all of them his: no kind word)
            var (ka, ke) = ModKind(m.Type); string name = Iso(m.Name) + "  ·  ";
            return (name + ka, name + ke, new[] { "مو مثبّت", "مثبّت" }, new[] { "Not installed", "Installed" }, m.Installed ? 1 : 0);   // (a switch: the words are not shown)
        }
        var c = Info!.Cheats!.items[i]; int v = i < Info.CheatVals.Length ? Info.CheatVals[i] : 0;
        return (c.ar, c.en, c.opts.Select(o => o.ar).ToArray(), c.opts.Select(o => o.en).ToArray(), Math.Clamp(v, 0, Math.Max(0, c.opts.Count - 1)));
    }
    public int Options => Info == null ? 0 : TabNow switch { PageView.Settings => Info.Settings.Count, PageView.Cheats => Info.Cheats?.items.Count ?? 0, PageView.Manual => 1, PageView.Mods => ModList?.Count ?? 0, _ => 0 };
    public int[] OptNow() => TabNow == PageView.Settings ? Info!.Settings.Select(s => s.Value).ToArray() : IsMods(TabNow) ? ModList?.Select(m => m.Source == "choice" ? m.Pick : m.Installed ? 1 : 0).ToArray() ?? Array.Empty<int>() : (int[])Info!.CheatVals.Clone();

    // ================= the mods (ModStore.cs: Lichii's catalog)
    static (string ar, string en) ModKind(string t) => t switch
    {
        "fps" => ("الإطارات", "Frame rate"), "graphics" => ("الصورة", "Picture"), "gameplay" => ("اللعب", "Gameplay"), "translation" => ("ترجمة", "Translation"), "cheats" => ("أكواد", "Cheats"), "own" => ("مودك", "Yours"), "patch" => ("باتش", "Patch"),
        "arabic" => ("تعريب", "Arabic"), "other" => ("غيرها", "Other"), _ => ("مود", "Mod"),
    };
    /// rows of the store's part that are not mods: the «60 إطار» card and the kind filter
    public static bool Extra(StoreMod m) => m.Source is "fps60" or "filter";
    const double ModCardH = 96;
    bool ModCardAt(PageView tab, int i) => IsMods(tab) && ModList is { } l && i >= 0 && i < l.Count && l[i].Source == "fps60";
    /// the kinds the store has for this game (the catalog's own types, only the ones with mods), in the list's order, and how many of each
    public List<(string kind, int n)> ModTypes() => (Info?.Mods ?? new()).Where(m => !Mine(m) && !Extra(m)).GroupBy(OasisPlay.ModStore.Kind).Select(g => (g.Key, g.Count())).OrderBy(g => OasisPlay.ModStore.KindRank(g.Key)).ToList();
    /// whether the card's mod is written for this copy of the game, said as it is: only "for your version" when its file names the build
    /// Lichii last loaded; the short line on the card, or the whole of it for the box beside
    static string ModFit(StoreMod m, bool whole)
    {
        string v = m.Ver != "" ? "\u200E" + m.Ver + "\u200E" : "", pv = v != "" ? $" ({v})" : "";
        string name = System.Text.RegularExpressions.Regex.IsMatch(m.Name, @"(?i)^\s*60\s*fps\s*$") ? "" : Iso(m.Name) + "  ·  ";
        if (m.Fit == 2) return whole ? Lang.Tr($"مكتوب لنسخة لعبتك{pv}، حسب آخر مرة شغّلتها.", $"Written for your copy of the game{pv}, as it last started.")
            : name + Lang.Tr($"✓ لنسخة لعبتك{(v != "" ? " " + v : "")}", $"✓ For your game version{(v != "" ? " " + v : "")}");
        if (m.Fit == 0) return whole ? Lang.Tr($"⚠ مكتوب لنسخة ثانية غير نسخة لعبتك{pv}، وغالباً ما يشتغل معها.", $"⚠ Written for another version than your copy of the game{pv}; it will most likely not work with it.")
            : name + Lang.Tr($"⚠ لنسخة غير نسخة لعبتك{pv}", $"⚠ For another version than yours{pv}");
        if (!m.Known) return whole ? Lang.Tr("⚠ ما نعرف نسخة لعبتك للحين، فما نقدر نقول إنه لها. شغّل اللعبة مرة وارجع هنا، ونتأكد لك.", "⚠ Your game's version is not known yet, so we cannot say it is written for it. Start the game once and come back here: then we can check.")
            : name + Lang.Tr("⚠ ما نعرف نسخة لعبتك للحين", "⚠ Your game's version is not known yet");
        return whole ? Lang.Tr($"⚠ ما نقدر نتأكد إنه لنسخة لعبتك{pv}: ملفه ما يقول لأي نسخة هو.", $"⚠ We cannot tell whether it is written for your copy of the game{pv}: its file does not say which version it is for.")
            : name + Lang.Tr("⚠ ما نقدر نتأكد إنه لنسختك", "⚠ Cannot tell if it is for your version");
    }
    List<StoreMod>? modView, modViewOf; string modViewType = ""; int modViewN;
    public static bool IsMods(PageView t) => t == PageView.Mods;
    /// the player's own: a Switch mod folder or a Wii U pack he put there, the «أضف مود من جهازك» row, a choice of one of his packs
    public static bool Mine(StoreMod m) => m.Source is "own" or "add" or "tex" || m is { Source: "cemu", Type: "own" } || m.Parent is { } p && Mine(p);
    /// the tab's rows: his own first, then the store's (GameInfo.Mods is kept in that order: SetMods, GamePagePress.cs)
    /// (with a kind picked: his own, the card and the filter stay, the store's mods of that kind only)
    public List<StoreMod>? ModList
    {
        get
        {
            var all = Info?.Mods; if (all == null || ModType == "") return all;
            if (!ReferenceEquals(all, modViewOf) || modViewType != ModType || modViewN != all.Count || modView == null)
            { modView = all.Where(m => Mine(m) || Extra(m) || OasisPlay.ModStore.Kind(m) == ModType).ToList(); modViewOf = all; modViewType = ModType; modViewN = all.Count; }
            return modView;
        }
    }
    public StoreMod? ModNow => ModList is { } l && OptSel >= 0 && OptSel < l.Count ? l[OptSel] : null;
    /// (an English name or line inside Arabic: kept in its own direction, "20 FPS" not "FPS 20")
    static string Iso(string s) => Lang.En || !English(s) ? s : "\u200E" + s + "\u200E";
    static string CheatName(StoreMod m) => m.Name.StartsWith("[Cheat] ", StringComparison.OrdinalIgnoreCase) ? m.Name[8..] : m.Name;
    string ModTitle() => ModNow is { Source: "fps60" } && PageFocus == FocusRows ? Lang.Tr("60 إطار بضغطة وحدة", "60 FPS in one press") : ModNow is { Source: "filter" } && PageFocus == FocusRows ? Lang.Tr("مودات المتجر حسب النوع", "Store mods by type") : ModNow is { Source: "add" } && PageFocus == FocusRows ? Lang.Tr("مودك من جهازك", "Your own mod") : ModNow is { } m && PageFocus == FocusRows ? Iso(m.Parent?.Name ?? (m.Source == "own" ? CheatName(m) : m.Name)) : Info?.Emu == "rpcs3" ? Lang.Tr("عن الباتشات", "About patches") : Lang.Tr("عن المودات", "About mods");
    static string EmptyMod => Lang.Tr("⚠ ما فيه مجلد romfs أو exefs أو cheats، فـ Lichii ما يقرا منه شي. غالباً المود داخل مجلد زيادة.", "⚠ It has no romfs, exefs or cheats folder, so Lichii reads nothing from it. Most often the mod is one folder too deep.");
    /// beside the rows: the chosen mod (what it does, who made it, where it comes from), else what the tab is
    string ModWords()
    {
        if (Info!.Mods?.FirstOrDefault(m => m.Source == "tex") is { } tx)
            return tx.Summary + "\n\n" + (tx.Pack == "pads" ? Lang.Tr("صور أزرار يدك بدال أزرار نينتندو داخل اللعبة.", "Your controller's buttons in the game, in place of Nintendo's.") : Lang.Tr("صور بديلة حطّيتها أنت لهاللعبة في مجلد المحاكي.", "Pictures you put in the emulator's folder for this game."))
                + " " + Lang.Tr("✕ يشغّلها أو يطفّيها لهاللعبة بس، من أول ما تفتحها، وملفاتها ما تنمسح.", "✕ turns them on or off for this game only, from its next start; the files are never deleted.");
        if (Info!.Emu == "rpcs3" && (ModNow is not { } p3 || PageFocus != FocusRows))
            return Lang.Tr("باتشات RPCS3 لهاللعبة، من مجتمع RPCS3 (قاعدة باتشاته الرسمية): تفك قفل الإطارات أو تحسّن الصورة أو تصلّح مشاكل. تشغّلها أو تطفّيها لهاللعبة بس، وتشتغل من أول ما تفتحها. هي نفسها اللي في «ملفات اللعبة».",
                "RPCS3's patches for this game, by the RPCS3 community (its official patch list): they unlock the frame rate, improve the picture or fix problems. Turn them on or off for this game; they work from the next start. They are the same ones as in Game files.");
        if (ModNow is { Source: "choice" } ch && PageFocus == FocusRows)
            return (ch.Summary != "" ? Iso(ch.Summary) + "\n\n" : "") + Lang.Tr($"خيار من الحزمة. ◀ ▶ أو ✕ يغيّره ({ch.Pick + 1} من {ch.Choices.Count})، ويشتغل من أول ما تفتح اللعبة. بعض الخيارات تطلّع خيارات ثانية، زي ما يسوي Cemu.",
                $"A choice of the pack. ◀ ▶ or ✕ changes it ({ch.Pick + 1} of {ch.Choices.Count}); it works from the next start of the game. Some choices bring more choices, as in Cemu.");
        if (Info!.Emu == "cemu" && (ModNow is not { } pm || PageFocus != FocusRows))
            return Lang.Tr("حزم Cemu للصورة والسرعة والتعديلات، من مجتمع Cemu (cemu_graphic_packs). موجودة في جهازك، تشغّلها أو تطفّيها لهاللعبة بس، وتشتغل من أول ما تفتح اللعبة.",
                "Cemu's packs for the picture, the speed and changes to the game, by the Cemu community (cemu_graphic_packs). They are on your PC already: turn them on or off for this game; they work from the next start.")
                + (Info.Mods?.Any(Mine) == true ? "\n\n" + Lang.Tr("و«موداتك» هي الحزم اللي حطّيتها أنت في مجلد graphicPacks، وملفاتها ما تنمسح.", "“Your mods” are the packs you put in the graphicPacks folder; their files are never deleted.") : "");
        string about = Lang.Tr("«موداتك» اللي حطّيتها أنت لهاللعبة، تشغّلها أو تطفّيها وملفاتها ما تنمسح.", "“Your mods” are the ones you put in for this game: turn them on or off, their files are never deleted.") + "\n\n"
            + Lang.Tr("و«مودات المتجر» من متجر Lichii نفسه، شكراً لـ zortos293 وفريق Lichii: تنزل لهاللعبة بس، وتشيلها من هنا متى ما بغيت.",
                "“Store mods” come from Lichii's own store (thanks to zortos293 and the Lichii team): they are for this game only and come out from here whenever you like.");
        if (ModNow is { Source: "fps60", Tag: StoreMod fm } && PageFocus == FocusRows)
            return Lang.Tr("يثبّت مود الـ60 إطار من المتجر لهاللعبة بضغطة وحدة، ونفس الضغطة تشيله. يشتغل من أول ما تفتح اللعبة.", "Installs the store's 60 FPS mod for this game in one press; the same press takes it out. It works from the next start of the game.")
                + "\n\n" + ModFit(fm, true) + "\n\n"
                + Lang.Tr("المود: ", "The mod: ") + Iso(fm.Name) + (fm.Author != "" ? Lang.Tr("  ·  من: ", "  ·  By: ") + Iso(fm.Author) : "") + "  ·  " + (fm.Source == "github" ? "GitHub" : fm.Source == "gamebanana" ? "GameBanana" : Lang.Tr("متجر Lichii", "Lichii's store")) + Lang.Tr("، عن طريق متجر Lichii", ", through Lichii's store") + "\n\n"
                + Lang.Tr("وأكواد الإطارات حقت المجتمع (Community) تنطفي معه، عشان ما يشتغلون الاثنين مع بعض. لو صار شي غريب في اللعبة طفّه من هنا.", "The community's frame-rate cheats (Community) are switched off with it, so the two never run together. If the game looks wrong, turn it off here.");
        if (ModNow is { Source: "filter" } && PageFocus == FocusRows)
            return Lang.Tr("يبيّن مودات المتجر من نوع واحد بس. ◀ ▶ أو ✕ يغيّر النوع، و«الكل» يرجّعها كلها. الأنواع هي اللي عند المتجر لهاللعبة، وموداتك تبقى فوق دايم.",
                "Shows the store's mods of one type only. ◀ ▶ or ✕ changes the type; All brings every one back. The types are the ones the store has for this game, and your own mods always stay on top.");
        if (ModNow is { Source: "add" } && PageFocus == FocusRows)
            return Lang.Tr("عندك مود في ملف (zip أو rar أو 7z)؟ اختره من جهازك ويصير مع مودات هاللعبة. لازم يكون فيه مجلد exefs أو romfs. وتقدر تطفّيه بعدين من هنا وملفاته تبقى.",
                "Have a mod in a file (zip, rar or 7z)? Pick it on this PC and it joins this game's mods. It needs an exefs or romfs folder inside. You can turn it off here later and its files stay.");
        if (ModNow is { Source: "own", Type: "cheats" } oc && PageFocus == FocusRows)
            return Lang.Tr("كود غش في مجلد مودات Lichii لهاللعبة. ✕ يشغّله أو يطفّيه، وملفاته ما تنمسح.", "A cheat in Lichii's mods folder for this game. ✕ turns it on or off; its files are never deleted.")
                + (oc.CatAr != "" ? "\n\n" + Lang.Tr($"هو نفسه اللي في «أكواد الغش» باسم «{oc.CatAr}»، وأي تغيير هنا يبان هناك.", $"The same one as “{oc.Cat}” in Cheats: a change here shows there too.") : "")
                + (oc.Choices.Count == 0 ? "\n\n" + EmptyMod : "");
        if (ModNow is { Source: "own" } om && PageFocus == FocusRows)
            return (om.Id.Equals("TKMM", StringComparison.OrdinalIgnoreCase) ? Lang.Tr("هذا اللي يطلّعه برنامج TKMM: كل المودات اللي ركّبتها فيه مدموجة في مجلد واحد. تضيف أو تشيل واحد منها من TKMM نفسه.", "What the TKMM program makes: every mod you put in it, merged into one folder. Add or take one out in TKMM itself.") + "\n\n" : "")
                + (om.Choices.Count == 0 ? EmptyMod + "\n\n" : "") + Lang.Tr("مود حطّيته أنت في مجلد مودات Lichii لهاللعبة. ✕ يشغّله أو يطفّيه، وملفاته ما تنمسح.", "A mod you put in Lichii's mods folder for this game. ✕ turns it on or off; its files are never deleted.");
        if (ModNow is not { } m || PageFocus != FocusRows) return about;
        var from = m.Source switch { "github" => "GitHub", "gamebanana" => "GameBanana", "cemu" => Lang.Tr("حزم Cemu (cemu_graphic_packs)", "Cemu graphic packs"), "rpcs3" => Lang.Tr("باتشات RPCS3", "RPCS3's patches"), _ => Lang.Tr("متجر Lichii", "Lichii's store") };
        var s = (m.Summary != "" ? Iso(m.Summary) + "\n\n" : "") + (m.Author != "" ? Lang.Tr("من: ", "By: ") + Iso(m.Author) + "  ·  " : Lang.Tr("من: ", "From: ")) + from
            + (m.Source is not ("cemu" or "rpcs3") ? Lang.Tr("، عن طريق متجر Lichii", ", through Lichii's store") : "");
        if (m is { Source: "cemu", Type: "own" })
            s = (m.Summary != "" ? Iso(m.Summary) + "\n\n" : "") + Lang.Tr("حزمة حطّيتها أنت في مجلد graphicPacks حق Cemu. ✕ يشغّلها أو يطفّيها، وملفاتها ما تنمسح.", "A pack you put in Cemu's graphicPacks folder. ✕ turns it on or off; its files are never deleted.");
        if (m.Source == "cemu" && ModList!.Any(c => c.Parent == m)) return s + "\n" + Lang.Tr("خياراته تحته. لو صار شي غريب في اللعبة طفّه من هنا.", "Its choices are under it. If the game looks wrong, turn it off here.");
        if (m.Source is "cemu" or "rpcs3") return s + "\n" + Lang.Tr("لو صار شي غريب في اللعبة طفّه من هنا.", "If the game looks wrong, turn it off here.");
        return s + "\n" + Lang.Tr("ما أحد يضمن إنه يشتغل مع نسختك من اللعبة. لو صار شي غريب شيله من هنا.", "Nobody promises it works with your copy of the game. If something looks wrong, take it out here.");
    }
    string ModsUnder(int n)
    {
        if (ModNow is not { } m || m.Source == "add") return "";
        if (m.Source == "filter") return Lang.Tr("◀ ▶ يغيّر النوع.", "◀ ▶ changes the type.");
        if (m.Source == "fps60") return Lang.Tr("✕ يثبّته أو يشيله.", "✕ installs it or takes it out.");
        if (m.Source == "own" && ModList!.Count(x => x is { Source: "own", Type: "cheats" }) is > 0 and var ck)
        {
            int own = ModList!.Count(x => x.Source == "own");
            return Lang.Tr($"كل اللي في مجلد اللعبة: {own} (المودات {own - ck}، وأكواد الغش {ck}).", $"Everything in the game's folder: {own} (mods {own - ck}, cheats {ck}).");
        }
        return Mine(m) || Info!.Emu != "lichii" ? Lang.Tr("✕ يشغّله أو يطفّيه لهاللعبة بس.", "✕ turns it on or off, for this game only.") : Lang.Tr("✕ يثبّته أو يشيله.", "✕ installs it or takes it out.");
    }

    // ---- the tab's two sections, one list: a title over each, a word where a section has nothing (or the store is still coming / not
    // reached: only its own section says so), and the rows. The arrows go over the rows only, from one section to the next
    /// kind: 'h' a title, 'n' a word, 'r' the row i; right: at the title's other end (how many are on)
    readonly record struct ModLine(char Kind, int I, string Text = "", string Right = "");
    List<ModLine> ModLines()
    {
        var o = new List<ModLine>(); var l = ModList; bool li = Info!.Emu == "lichii", ps3 = Info.Emu == "rpcs3";
        if (l == null) { o.Add(new('n', -1, Info.ModsWhy != "" ? Info.ModsWhy : ps3 ? Lang.Tr("يدوّر على باتشات RPCS3…", "Looking for RPCS3's patches…") : li ? Lang.Tr("يشوف موداتك…", "Looking at your mods…") : Lang.Tr("يدوّر على حزم Cemu…", "Looking for Cemu's packs…"))); return o; }
        void Section(bool mine, string title)
        {
            var s = l.Where(m => Mine(m) == mine && m.Source != "add" && !Extra(m)).ToList(); int on = s.Count(m => m.Installed);
            o.Add(new('h', -1, title, s.Count == 0 ? "" : li && !mine ? Lang.Tr($"{on} من {s.Count} مثبّتة", $"{on} of {s.Count} installed") : Lang.Tr($"{on} من {s.Count} شغّالة", $"{on} of {s.Count} on")));
            if (mine && s.Count == 0) o.Add(new('n', -1, Lang.Tr("ما عندك مودات لهاللعبة للحين.", "No mods of yours for this game yet.")));
            if (!mine && li && s.Count == 0) o.Add(new('n', -1, Info.ModsComing ? Lang.Tr("يجيب المودات من متجر Lichii…", "Getting the mods from Lichii's store…") : Info.ModsWhy != "" ? Info.ModsWhy : Lang.Tr("ما فيه مودات لهاللعبة في متجر Lichii للحين.", "Lichii's store has no mods for this game yet.")));
            for (int i = 0; i < l.Count; i++) if (Mine(l[i]) == mine) o.Add(new('r', i));
        }
        if (l.Any(Mine)) Section(true, Lang.Tr("موداتك", "Your mods"));
        if (li || l.Any(m => !Mine(m))) Section(false, ps3 ? Lang.Tr("باتشات RPCS3", "RPCS3's patches") : li ? Lang.Tr("مودات المتجر", "Store mods") : Lang.Tr("حزم Cemu", "Cemu's packs"));
        return o;
    }
    const double ModTitleH = 50;   // (room under the words for the ring of a chosen row)
    double ModLineH(ModLine l, double width) => l.Kind == 'r' ? (ModCardAt(PageView.Mods, l.I) ? ModCardH : Ds.RowH) * U : l.Kind == 'h' ? ModTitleH * U : NoteText(l.Text, width).Height + 18 * U;
    FormattedText NoteText(string s, double width) => T(s, Ds.Small * UT, Th.Text2, width - 48 * U, 2, Regular);
    /// the lines that fit, with the chosen row (and the title over it, when it is a section's first) among them; shown: the rows and where they go
    void ModSections(DrawingContext dc, Rect area, int sel, List<(int i, double y, bool first)> shown, out int fit)
    {
        var l = ModLines(); var h = l.Select(x => ModLineH(x, area.Width)).ToList(); int at = Math.Max(0, l.FindIndex(x => x.Kind == 'r' && x.I == sel)), lo = at, hi = at;
        while (lo > 0 && l[lo - 1].Kind != 'r') lo--;
        if (!l.Skip(at + 1).Any(x => x.Kind == 'r')) hi = l.Count - 1;   // (the last row: the words after it too, the store's "not reached")
        // (inside a long section its title stays at the top, when there is room for it)
        bool pins = area.Height > ModTitleH * U + 3 * Ds.RowH * U; double Pin(int t) => pins && l.Count > 0 && l[t].Kind != 'h' && l.Take(t).Any(x => x.Kind == 'h') ? ModTitleH * U : 0;
        double Need(int a, int b) { double s = Pin(a); for (int k = a; k <= b; k++) s += h[k]; return s; }
        bool own = ListHeld; modTop = Math.Clamp(modTop, 0, Math.Max(0, l.Count - 1)); if (!own && modTop > lo) modTop = lo;
        while (!own && modTop < at && Need(modTop, hi) > area.Height + 1) modTop++;
        while (modTop > 0 && Need(modTop - 1, l.Count - 1) <= area.Height + 1) modTop--;   // (no empty room at the end)
        modEnd = Math.Max(0, l.Count - 1); while (modEnd > 0 && Need(modEnd - 1, l.Count - 1) <= area.Height + 1) modEnd--;   // (how far it goes: ListMark)
        double y = area.Y; fit = 0;
        void Title(ModLine t)
        {
            var ft = T(t.Text, Ds.Label * UT, Day ? Th.Text : Th.Selected, area.Width * 0.6, 1, Bold); double x = 24 * U, cy = y + 21 * U;
            dc.DrawText(ft, new Point(Rtl ? area.Right - x - ft.Width : area.X + x, cy - ft.Height / 2));
            if (t.Right != "") { var rt = T(t.Right, Ds.Caption * UT, Th.Text2, 0, 1, Medium); dc.DrawText(rt, new Point(Rtl ? area.X + x : area.Right - x - rt.Width, cy - rt.Height / 2)); }
            y += ModTitleH * U;
        }
        if (l.Count > 0 && Pin(modTop) > 0) Title(l.Take(modTop).Last(x => x.Kind == 'h'));
        bool first = true;
        for (int k = modTop; k < l.Count && y + h[k] <= area.Bottom + 1; k++)
        {
            var x = l[k];
            if (x.Kind == 'h') { if (k + 1 < l.Count && y + h[k] + h[k + 1] > area.Bottom + 1) break; if (k > modTop) dc.DrawRectangle(Br(A(Th.Text, 0.14)), null, new Rect(area.X + 12 * U, y, area.Width - 24 * U, Math.Max(1, U))); Title(x); first = true; continue; }
            if (x.Kind == 'n') { var nt = NoteText(x.Text, area.Width); dc.DrawText(nt, new Point(Rtl ? area.Right - 24 * U - nt.Width : area.X + 24 * U, y + 6 * U)); y += h[k]; first = true; continue; }
            shown.Add((x.I, y, first)); first = false; fit++; y += h[k];
        }
    }

    /// the box beside the list for a mod with choices: two lines about it, then its choices, each between two arrows (◀ to come in)
    void ModOpts(DrawingContext dc, Rect inner, double by, Rect side, StoreMod m)
    {
        if (m.Summary != "") by += Para(dc, Iso(m.Summary), Ds.Small * UT, A(Th.Text, 0.72), new Rect(inner.X, by, inner.Width, 0), 2, Regular, Ds.Small * UT * 1.6) + Ds.S4 * U;
        bool live = m.Installed; double rh = 46 * U, r = Ds.RCard * U, end = side.Bottom - Ds.BoxPadY * U - (live ? 0 : 34 * U);
        int n = m.Opts.Count, sel = Math.Clamp(ModSideSel, 0, n - 1), fit = Math.Max(1, (int)((end - by) / rh));
        modFirst = n <= fit ? 0 : SideHeld ? Math.Clamp(modFirst, 0, n - fit) : Math.Clamp(modFirst, Math.Max(0, sel - fit + 1), Math.Min(n - fit, sel));
        if (n > fit) { SideBox = side; ListMark(dc, side, (double)modFirst / (n - fit), (double)fit / n); }
        double a = live ? 1 : 0.4;
        for (int i = modFirst; i < Math.Min(n, modFirst + fit); i++, by += rh)
        {
            var c = m.Opts[i]; var b = new Rect(side.X + Ds.S3 * U, by, side.Width - 2 * Ds.S3 * U, rh); bool on = ModSide && i == sel, lit = on && live; Hit(b, HitKind.ModOpt, i);
            if (lit) { dc.DrawRectangle(Br(A(Th.Selected, 0.10)), null, b, r, r); Ring(dc, b, r); }
            else if (i > modFirst && !(ModSide && i - 1 == sel)) dc.DrawRectangle(Br(A(Th.Text, 0.08)), null, new Rect(b.X + 12 * U, b.Y, b.Width - 24 * U, Math.Max(1, U)));
            double ip = Ds.S4 * U, cy = b.Center.Y;
            string cat = c.Cat == "" ? Lang.Tr("الخيار", "Preset") : Lang.En ? c.Cat : c.CatAr != "" ? c.CatAr : Iso(c.Cat);
            var lt = T(cat, Ds.Small * UT, A(Th.Text2, a), b.Width * 0.42, 1, Medium);
            dc.DrawText(lt, new Point(Rtl ? b.Right - ip - lt.Width : b.X + ip, cy - lt.Height / 2));
            var vt = T(Iso(c.Choices[Math.Clamp(c.Pick, 0, c.Choices.Count - 1)]), Ds.Small * UT, A(Th.Text, a), b.Width * 0.58 - ip - 50 * U, 1, Bold); double aw = 5 * U, ag = 10 * U;
            double endX = Rtl ? b.X + ip : b.Right - ip, vx = Rtl ? endX + aw + ag : endX - aw - ag - vt.Width; dc.DrawText(vt, new Point(vx, cy - vt.Height / 2));
            void Arrow(double x, bool left)
            {
                int to = left == Rtl ? 1 : -1; bool hover = Hover == 40000 + i * 2 + (to > 0 ? 1 : 0);
                Chevron(dc, x, cy, aw, left, hover ? AccText : A(Th.Text, (on ? 0.8 : 0.45) * a), 2.3);
                Hit(new Rect(x + aw / 2 - 18 * U, b.Y, 36 * U, rh), HitKind.ModOptArrow, i * 2 + (to > 0 ? 1 : 0));
            }
            Arrow(vx - ag - aw, true); Arrow(vx + vt.Width + ag, false);
        }
        if (!live)
        {
            var nt = T(Lang.Tr("شغّله أول عشان تغيّر خياراته.", "Turn it on first to change its choices."), Ds.Small * UT, Th.Text2, inner.Width, 1, Medium);
            Text(dc, nt, new Rect(inner.X, side.Bottom - Ds.BoxPadY * U - nt.Height, inner.Width, nt.Height));
        }
    }
    static string OptsWord(int n) => Lang.En ? (n == 1 ? "1 choice" : $"{n} choices") : n == 1 ? "خيار" : n == 2 ? "خيارين" : n <= 10 ? $"{n} خيارات" : $"{n} خيار";

    void Chevron(DrawingContext dc, double x, double cy, double w, bool left, Color c, double thick = 2.5)
    {
        var pen = Ds.Pen(Br(c), thick * U, lineCap: PenLineCap.Round); double h = w * 0.95;
        var tip = new Point(left ? x : x + w, cy); double back = left ? x + w : x;
        dc.DrawLine(pen, new Point(back, cy - h), tip); dc.DrawLine(pen, tip, new Point(back, cy + h));
    }
    /// a word about the chosen setting (beside the picture of the game)
    string Note()
    {
        if (TabNow != PageView.Settings || OptSel >= Info!.Settings.Count) return "";
        var s = Info!.Settings[OptSel];
        return s.Id switch
        {
            "res" => Lang.Tr("الدقة: كل ما زادت صارت الصورة أوضح وزاد الشغل على الكمبيوتر. لو صارت اللعبة ثقيلة نزّلها درجة.", "Resolution: higher is sharper and more work for the PC. If the game runs slowly, go one step down."),
            "wide" => Lang.Tr("شاشة عريضة: اللعبة تملي الشاشة وتشوف أكثر من الجوانب. لو طلع شي مكانه غلط في اللعبة، اختر «إطفاء».", "Widescreen: the game fills the screen and shows more at the sides. If something looks out of place, choose Off."),
            "aspect" => Lang.Tr("نسبة العرض: 4:3 مثل التلفزيون أيام زمان (موصى به)، «بكسل مربع» أدق شوي، و16:9 تمدّ الصورة على الشاشة كلها.", "Aspect ratio: 4:3 is like the old TVs (recommended), Square pixel is a little sharper, and 16:9 stretches the picture over the whole screen."),
            "resume" => Lang.Tr("تكمّل من وين وقفت: اللعبة ترجعك لآخر مكان وقفت فيه. «إطفاء» تبدأ من أول كل مرة.", "Continue where you left off: the game takes you back to your last spot. Off always starts from the beginning."),
            "rewind" => Lang.Tr("الترجيع: ترجع اللعبة ثواني لورا من القائمة لو غلطت. «إطفاء» يخفّف الشغل على الجهاز شوي.", "Rewind: take the game a few seconds back from the menu when you make a mistake. Off is a little lighter on the PC."),
            "runahead" => Lang.Tr("تقليل تأخير الأزرار: اللعبة تستجيب لضغطتك أسرع بإطار. ينفع للألعاب السريعة، ويزيد الشغل على الجهاز.", "Less input delay: the game answers your press one frame sooner. Good for fast games; more work for the PC."),
            "integer" => Lang.Tr("صورة حادة بالبكسل: تكبّر الصورة أضعاف كاملة فكل البكسلات بنفس الحجم. تطلع حادة، بس يبقى حولها إطار أسود.", "Sharp pixels: the picture grows by whole steps, so every pixel is the same size. Sharp, with a black border around it."),
            "hardcore" => Lang.Tr("وضع التحدي: الإنجازات تنحسب أعلى، بس ما فيه حفظ مكان ولا ترجيع ولا أكواد غش في هاللعبة.", "Hardcore mode: achievements count for more, but no save states, rewind or cheats in this game."),
            "screens" => Lang.Tr("شكل الشاشتين: «كبيرة وصغيرة» شاشة كبيرة وجنبها الثانية صغيرة، «فوق وتحت» مثل الجهاز، «جنب بعض» الثنتين بنفس الحجم، و«شاشة وحدة» تبيّن الرئيسية بس.", "Two screens: Big + small puts the other one small beside it, Top and bottom is like the console, Side by side makes them the same size, One screen shows only the main one."),
            "mainscreen" when Info.Core == "azahar" => Lang.Tr("الشاشة الرئيسية: أي شاشة تصير الكبيرة (أو الأولى). وأنت تلعب، ضغطة العصا اليسار (L3) تبدّل بين الشاشتين.", "Main screen: which screen is the big (or first) one. While you play, pressing the left stick (L3) swaps the two."),
            "mainscreen" => Lang.Tr("الشاشة الرئيسية: أي شاشة تصير الكبيرة (أو الأولى). «اللي تحت» تنفع للألعاب اللي أغلبها باللمس.", "Main screen: which screen is the big (or first) one. The bottom one suits games played mostly by touch."),
            "screens2" => Lang.Tr("الشكل الثاني: اضغط العصا اليمين (R3) وأنت تلعب وتنتقل له، واضغطها مرة ثانية وترجع للأول.", "Second layout: press the right stick (R3) while you play to go to it, and again to go back to the first."),
            "mainscreen2" => Lang.Tr("الرئيسية في الشكل الثاني: أي شاشة تصير الكبيرة (أو الأولى) لما تنتقل له بضغطة R3.", "Its main screen: which screen is the big (or first) one in the second layout, the one R3 goes to."),
            "touchsel" => Lang.Tr("Select على التاتش باد: التاتش باد الكبير يصير زر Select (−) حق اللعبة، وقائمة Oasis Play تنفتح بضغطة سريعة على Select (Create). بس في الأيادي اللي فيها تاتش باد.", "Select on the touchpad: the big touchpad becomes the game's Select (−), and the Oasis Play menu opens with a quick press of Select (Create). Only on controllers with a touchpad."),
            "menubtn" => Lang.Tr("زر القائمة: لو اللعبة تحتاج نفس الضغطة اللي تفتح القائمة، اختر لها طريقة وحدة بس: «العصاتين بس» أو «Select وStart بس» أو «زر الهوم بس». «مثل الإعدادات» يمشي على اختيارك في الإعدادات.", "Menu button: does this game need the press that opens the menu? Pick one way only. Default: your pick in Settings."),
            "wiipad" => WiiPads.Word(s.Value > 0 ? s.Saved : Info.Basic[OptSel]),
            "fps" => Lang.Tr("عدّاد الفريمات: رقم صغير في زاوية الشاشة يبيّن سرعة اللعبة وأنت تلعب.", "Frame counter: a small number in a corner showing how fast the game runs while you play."),
            _ when s.Values.Contains("lcd") => Lang.Tr("شكل الشاشة: «شاشة LCD» ترسم شبكة شاشة الجهاز المحمول الأصلية، و«بدون» يطلع الصورة صافية.", "Screen look: LCD draws the grid of the handheld's own screen, Off keeps the picture clean."),
            _ when s.Values.Contains("scanlines") => Lang.Tr("شكل الشاشة: يرسم خطوط وانحناءة التلفزيون القديم. «بدون» يطلع الصورة صافية، و«سكان لاين» خطوط بس.", "Screen look: draws the lines and the curve of an old TV. Off keeps the picture clean, Scanlines is the lines only."),
            _ => Lang.Tr("شكل الشاشة: «شاشة CRT» ترسم خطوط وانحناءة التلفزيون القديم، و«بدون» يطلع الصورة صافية.", "Screen look: CRT draws the lines and the curve of an old TV, Off keeps the picture clean."),
        };
    }
    /// the game's own picture the way the settings show it: wide or 4:3, with the old TV's lines or without
    void Preview(DrawingContext dc, LibGame game, Rect box, double cr, bool big = false)
    {
        dc.DrawRectangle(Br(Color.FromArgb(110, 0, 0, 0)), null, box.Translate(new Vector(0, 10 * U)).Inflate(5 * U), cr, cr);
        using var clip = dc.PushClip(new RoundedRect(box, cr)); dc.DrawRectangle(Brushes.Black, null, box);
        bool old = Info!.Settings.Any(s => s.Id == "aspect"); double ratio = 16 / 9.0;
        if (old) ratio = Info.Now("aspect") switch { "16:9" => 16 / 9.0, "pixel" => Info.Core switch { "genesis_plus_gx" or "picodrive" => 320 / 224.0, "snes9x" => 256 / 224.0, "mesen" => 256 / 240.0, _ => 4 / 3.0 }, _ => 4 / 3.0 };
        else if (Info.Settings.Any(s => s.Id == "wide")) ratio = Info.Now("wide") == "on" ? 16 / 9.0 : 4 / 3.0;
        else if (Info.Emu == "retroarch") ratio = 4 / 3.0;
        double w = Math.Min(box.Width, box.Height * ratio); var pic = new Rect(box.Center.X - w / 2, box.Y, w, box.Height);
        var file = game.Shot ?? game.Title;
        // an old game: its whole picture, made as wide as the choice says; the others fill the shape (a wider screen shows more, nothing is stretched)
        if (old && file != null) { if (Images.Get(file, (int)(box.Width * Px)) is { } bmp) dc.DrawImage(bmp, new Rect(bmp.Size), pic); } else Picture(dc, file, pic, fill: true);
        if (big || bigK <= 0) GameVideo(dc, game, pic, big);   // (under the lines of the old TV, as the game is; one place at a time)
        var shader = Info.Now("shader"); if (shader is not ("scanlines" or "crt")) return;
        double line = Math.Max(1, Math.Round(2 * U * Px)) / Px; var dark = Br(Color.FromArgb(shader == "crt" ? (byte)105 : (byte)90, 0, 0, 0));   // (whole pixels: even lines on every screen)
        for (double y = Math.Round(pic.Y * Px) / Px; y < pic.Bottom; y += line * 2) dc.DrawRectangle(dark, null, new Rect(pic.X, y, pic.Width, line));
        if (shader != "crt") return;
        var rg = new RadialGradientBrush { RadiusX = new RelativeScalar(0.75, RelativeUnit.Relative), RadiusY = new RelativeScalar(0.75, RelativeUnit.Relative) };
        rg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.5)); rg.GradientStops.Add(new GradientStop(Color.FromArgb(200, 0, 0, 0), 1));
        dc.DrawRectangle(rg, null, pic);
    }

    // ================= the manual's pages
    void ManualPage(DrawingContext dc)
    {
        ManualSheet(dc); if (!KeyMode) return; BackPill(dc, Ds.S5);   // (for the mouse; with a controller nothing lies over the page)
        // the page before and the next one, at the sides (they turn as an English book does, whatever the language: ManualPress)
        void Side(bool next)
        {
            if (Pages.Count == 0 || (next ? PageNo >= Pages.Count - 1 : PageNo <= 0)) return;
            double r = 28 * U; var c = new Point(next ? W - 44 * U : 44 * U, H * 0.47); var b = new Rect(c.X - r, c.Y - r, 2 * r, 2 * r); bool on = Hover == (next ? HoverNext : HoverBefore);
            dc.DrawEllipse(Br(Color.FromArgb(on ? (byte)235 : (byte)170, 24, 24, 30)), Ds.Pen(Br(A(Colors.White, on ? 0.6 : 0.25)), Math.Max(1, U)), c, r, r);
            IconAt(dc, next ? "\uf054" : "\uf053", Ds.IconM * U, Colors.White, c); Hit(b, HitKind.PageButton, next ? 11 : 10);
        }
        Side(false); Side(true);
    }
    void ManualSheet(DrawingContext dc)
    {
        dc.DrawRectangle(Br(Color.Parse("#121216")), null, new Rect(0, 0, W, H)); double room = H * 0.94;
        if (Pages.Count == 0) { Text(dc, T(Lang.Pick(PagesWhy), Ds.BoxTitle * UT, Th.Text, face: Medium), new Rect(0, 0, W, room), 1, true); return; }
        int no = Math.Clamp(PageNo, 0, Pages.Count - 1); if (no + 1 < Pages.Count) Images.Get(Pages[no + 1], 3840);   // (the next one ready)
        if (Images.Get(Pages[no], 3840) is not { } bmp) return;   // (as it was made, 2160 lines tall)
        double k = Zoomed ? W * 0.96 / bmp.Size.Width : Math.Min(W * 0.96 / bmp.Size.Width, room / bmp.Size.Height), w = bmp.Size.Width * k, h = bmp.Size.Height * k;
        ZoomY = Math.Clamp(ZoomY, 0, Math.Max(0, h - room) / room);
        using (dc.PushClip(new Rect(0, 0, W, room))) dc.DrawImage(bmp, new Rect(bmp.Size), new Rect((W - w) / 2, h > room ? -ZoomY * room : (room - h) / 2, w, h));
    }
}
