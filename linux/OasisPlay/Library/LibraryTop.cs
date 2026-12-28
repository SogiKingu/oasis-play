// The top of the games screen, as the redesign's mockup (1-row) draws it: Oasis Play's mark, name and version, Games / Settings, the
// search box (the keyboard: Ctrl+F or /, or a click), the player, a refresh button (a new version waiting: its dot) and the window
// button. Under it every list as a chip in one band: All, Favourites, Last played, then each system (its white logo and how many);
// the open one in sand. L1 / R1 go from one to the next (LibraryWindow), a click opens it. A child's account has no Settings.
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    public const int TopSettings = 1, TopPlayers = 2, TopSearch = 3, TopWindow = 5, TopSort = 6, TopMin = 7, TopMax = 8, TopClose = 9, TopGames = 10, TopUpdate = 11, TopNote = 12, TopBrand = 13, TopView = 14;
    public bool Maximized;
    public string PlayerName = "";
    public bool Windowed, UpdateWaiting;
    /// a notice from the start's jobs at the bottom (LibraryJobs.cs Notify); NoteAction: a click does what it says
    public string? StartNote; public bool StartNoteWarn, StartNoteAction;
    /// a handheld's own screen (ROG Ally, Steam Deck: the ten-ally / ten-deck mock-ups) or a small window: the top bar with round
    /// buttons (search, the player's picture) and the games at full size
    public bool Handheld;
    bool Compact => Handheld || W < 1400;
    public string? Query;        // the search: null when not searching
    public LibSystem? Found;     // its results (a list of every device, not in Systems)
    public int Hover = -1;       // the round button the mouse is over (its name over it)
    public int TipQuiet = -1;    // a top button whose tip stays hidden (its card was just put away) until the mouse or a key moves on
    Bitmap? brand; string? brandOf;
    /// the chips' band under the top bar (design px from the top)
    public static double ChipsY => Ds.TopBarH + 16 + OfflineH;   // (no internet: under its line, LibraryStates.cs)
    static readonly string Version = Setup.SelfUpdate.Version;

    // ---------------- where the arrows are on the games screen (LibraryWindow.ZonePress): the row of games, the chips over it, the
    // top bar, or the round buttons under the row. Up and Down go from one to the next, Left and Right along it, ○ back to the games.
    public enum Zone { Row, Chips, Top, Buttons }
    public Zone Area;
    /// in the top bar: its Top code; under the row: the button's code (Pads.South = Play, RowSettings ...); the chips: the chosen system
    public int AreaCode;
    /// what the arrows can reach, as drawn last (box, zone, code, the corner of its ring)
    public readonly List<(Rect box, Zone zone, int code, double corner)> Spots = new();
    void Spot(Rect box, Zone zone, int code, double corner) { if (box.Width > 0 && box.Height > 0) Spots.Add((box, zone, code, corner)); }
    /// the top bar's button has the arrows (as if the mouse were over it: its tip shows)
    bool TopOn(int code) => code != TipQuiet && (Hover == 10000 + code || (Area == Zone.Top && AreaCode == code));
    /// the one sand ring (Ring) a little outside what has the arrows, like the chosen game's; it glides from the last one (Ds.MsUi);
    /// the mouse over a spot: the same ring, lighter
    void FocusRing(DrawingContext dc)
    {
        if (moving || TopCard != null && !CardGlance) return;   // (LibraryMotion.cs: it stands still, drawn after; a card of the bar down: the ring is in it)
        foreach (var (box, zone, code, corner) in Spots)
            if (Hover == 10000 + code && zone == Zone.Top && !(Area == zone && AreaCode == code)) Ring(dc, box, corner, Ds.RingHover);
        if (Area == Zone.Row) { ringTo = default; return; }
        foreach (var (box, zone, code, corner) in Spots)
        {
            if (zone != Area || code != (Area == Zone.Chips ? Sys : AreaCode)) continue;
            Ring(dc, Glide(box), corner);
            break;
        }
    }
    Rect ringFrom, ringTo; DateTime ringAt;
    /// where the ring is drawn now: on its way from the last place to this one (Ds.MsUi, eased), or there
    Rect Glide(Rect to)
    {
        if (to != ringTo) { ringFrom = ringTo == default || !Ds.MotionNow ? to : Lerp(ringFrom, ringTo, RingK()); ringTo = to; ringAt = DateTime.Now; }
        double k = RingK(); if (k < 1) MoreFrames = true;
        return Lerp(ringFrom, ringTo, k);
    }
    double RingK() => Ds.MotionNow ? Ds.Ease((DateTime.Now - ringAt).TotalMilliseconds / Ds.MsUi) : 1;
    static Rect Lerp(Rect a, Rect b, double k) => new(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k, a.Width + (b.Width - a.Width) * k, a.Height + (b.Height - a.Height) * k);
    /// a move of the motion is not over: the next frame is asked for (Render)
    public bool MoreFrames;

    FormattedText Icon(string glyph, double size, Color c) => new(glyph, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Icons, size, Br(c));
    void IconAt(DrawingContext dc, string glyph, double size, Color c, Point center, bool fill = false)
    {
        if (LineIcon(dc, glyph, size, c, center, fill)) return;
        var t = Icon(glyph, size, c); dc.DrawText(t, new Point(center.X - t.Width / 2, center.Y - t.Height / 2));
    }
    /// a mark drawn where a measured Font Awesome mark would be (its box: t at topLeft): the line icon when there is one
    void Mark(DrawingContext dc, string glyph, FormattedText t, double size, Color c, Point topLeft)
    {
        if (!LineIcon(dc, glyph, size, c, new Point(topLeft.X + t.Width / 2, topLeft.Y + t.Height / 2))) dc.DrawText(t, topLeft);
    }

    bool LineIcon(DrawingContext dc, string glyph, double size, Color c, Point center, bool fill = false)
    {
        // (the mockups' line icons in place of Font Awesome's solid marks: LineIcons.cs; any other mark stays Font Awesome's)
        if (glyph.Length != 1 || LineIcons.Get(glyph[0]) is not { } g) return false;
        double k = size * 1.2 / 24;   // (a Font Awesome mark of that size looks about this big)
        using (dc.PushTransform(Matrix.CreateTranslation(-12, -12) * Matrix.CreateScale(k, k) * Matrix.CreateTranslation(center.X, center.Y)))
            dc.DrawGeometry(fill ? Br(c) : null, Ds.Pen(Br(c), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), g);
        return true;
    }

    /// the views of the games screen (R3, the top bar's selector, Settings > Look): two of the games, three of the systems. («stage» and
    /// «wheel» were hidden from 0.27 to 0.30 and came back rebuilt in 0.31: Systems.cs, LibraryViews.cs.) Hidden: none now
    public static readonly string[] Looks = { "row", "grid", "stage", "shelves", "wheel" };
    public static readonly string[] Hidden = { };
    public static string LookName(string k) => k switch { "grid" => Lang.Tr("شبكة", "Grid"), "stage" => Lang.Tr("منصة", "Stage"), "shelves" => Lang.Tr("رفوف", "Shelves"), "wheel" => Lang.Tr("عجلة", "Wheel"), _ => Lang.Tr("صف", "Row") };
    public string Look = "row";
    /// the systems come first in this view (their own screen, a system's games open from it)
    public bool SystemsLook => Look is "stage" or "shelves" or "wheel";
    /// the logo's dot: something to put in (Oasis Play or an emulator); UpdOpen: the updates' card is down (LibraryUpdates.cs)
    public bool UpdateDot => UpdateWaiting || NewVersion != null || EmuWaiting.Count > 0;
    public string? NewVersion; public List<string> EmuWaiting = new(); public bool UpdOpen;

    // the bar: every button with what it belongs to (0.33; before, 16 round buttons in a row). The logo: Oasis Play itself (the updates,
    // what is new, the look, the language, a problem, exit); Games / Settings: where you are; the search with the dice in it, and the view
    // beside it: the games; the friends and the player: you; then the window's own marks. The order is in the bar at the bottom, the
    // videos' sound on the video itself (LibraryVideo.cs). The logo's and the view's cards: LibraryTopCard.cs.
    void TopBar(DrawingContext dc)
    {
        if (moving) return;
        double bh = Ds.TopBarH, py = (bh - Ds.TopPillH) / 2, ph = Ds.TopPillH, rr = ph / 2 * U;
        var bar = new Rect(0, 0, W, bh * U);
        dc.DrawRectangle(Br(A(Th.Background, 0.55)), null, bar);
        dc.DrawRectangle(Br(A(Th.Text, 0.08)), null, new Rect(0, bar.Bottom - Math.Max(1, U), W, Math.Max(1, U)));
        // a round button: its mark, a dot (somebody asks), its name under it when the mouse or the arrows are on it
        void Round(Rect b, int code, string glyph, string tip, bool dot = false)
        {
            bool on = TopOn(code);
            dc.DrawEllipse(Br(A(Th.Text, on ? 0.12 : 0.06)), Ds.Pen(Br(on ? Th.Selected : A(Th.Text, 0.12)), Math.Max(1, on ? 1.5 * U : 1)), b.Center, rr, rr);
            IconAt(dc, glyph, Ds.IconM * U, Th.Text, b.Center); if (dot) RedDot(dc, new Point(b.Right - 7 * U, b.Y + 7 * U));
            Hit(b, HitKind.Top, code); Spot(b, Zone.Top, code, rr); if (on) Tip(dc, tip, b, false);
        }
        // the logo: the app's icon (a night sky on the dark look, a day sky on the light one), our wordmark beside it (light letters on
        // the dark look, ink on the light one: Ds.Wordmark, drawn from its big bitmap with high quality: sharp on 4K), and a small arrow:
        // one button, its card drops under it; a dot: something to put in (a new Oasis Play, an emulator's new version)
        var bf = Day ? "brand-day" : "brand-night";
        if (brandOf != bf) { brandOf = bf; try { brand = new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri($"avares://oasis-play/Setup/{bf}.webp"))); } catch { brand = null; } }
        double icS = 52, icY = (bh - icS) / 2, mx = 30 + icS + 14, mh = 24; var wm = Ds.Wordmark(Day);
        double mw = wm != null ? mh * wm.Size.Width / wm.Size.Height : 120, brandEnd = mx + Math.Max(mw, 120) + 36;
        BrandBox = S(22, (bh - 60) / 2, brandEnd - 22, 60); bool bon = TopOn(TopBrand) || TopCard is "brand" or "report" || UpdOpen;
        if (bon) dc.DrawRectangle(Br(A(Th.Text, 0.07)), Ds.Pen(Br(Th.Selected), Math.Max(1, 1.5 * U)), BrandBox, 18 * U, 18 * U);
        var ic = S(30, icY, icS, icS);
        if (brand != null) using (dc.PushClip(new RoundedRect(ic, 12 * U))) dc.DrawImage(brand, new Rect(brand.Size), ic);
        if (wm != null) dc.DrawImage(wm, new Rect(wm.Size), S(mx, (bh - mh) / 2, mw, mh)); else Line(dc, "Oasis Play", 22 * UT, Th.Text, S(mx, (bh - 30) / 2, 200, 30), Bold);
        Chevron(dc, S(brandEnd - 28, (bh - 20) / 2, 20, 20).Center);
        if (UpdateDot) RedDot(dc, new Point(Rtl ? ic.X + 3 * U : ic.Right - 3 * U, ic.Y + 4 * U));
        Hit(BrandBox, HitKind.Top, TopBrand); Spot(BrandBox, Zone.Top, TopBrand, 18 * U);
        double startEnd = brandEnd + (Compact ? 12 : 18);

        // Games (here) and Settings: the chosen one in the sand gradient (Ds.AccGrad), as every chosen button
        if (!LibData.KidsOnly)
        {
            var gt = T(Lang.Tr("الألعاب", "Games"), Ds.TopTab * UT, Th.Text, 0, 1, Bold); var st = T(Lang.Tr("الإعدادات", "Settings"), Ds.TopTab * UT, Th.Text, 0, 1, Bold);
            double gw = Math.Max(110, gt.Width / U + 52), sw2 = Math.Max(110, st.Width / U + 52), ih = ph - 8;
            var grp = S(startEnd, py, gw + sw2 + 12, ph);
            dc.DrawRectangle(Br(A(Th.Text, 0.06)), Ds.Pen(Br(A(Th.Text, 0.1)), 1), grp, rr, rr);
            var games = S(startEnd + 4, py + 4, gw, ih); var sets = S(startEnd + 8 + gw, py + 4, sw2, ih);
            dc.DrawRectangle(Ds.AccGrad, null, SettingsOn ? sets : games, ih / 2 * U, ih / 2 * U);   // (Settings shown: Settings lit, Games takes you back)
            Labelled(dc, "\uf11b", Lang.Tr("الألعاب", "Games"), games, SettingsOn ? Th.Text2 : Ds.AccInkColor, SettingsOn ? Medium : Bold);
            Labelled(dc, "\uf013", Lang.Tr("الإعدادات", "Settings"), sets, SettingsOn ? Ds.AccInkColor : Th.Text2, SettingsOn ? Bold : Medium);
            if (SettingsOn) { Hit(games, HitKind.Top, TopGames); Spot(games, Zone.Top, TopGames, ih / 2 * U); }   // (the arrows reach it from Settings too: up at their top, LibrarySettings.cs)
            else { Hit(sets, HitKind.Top, TopSettings); Spot(sets, Zone.Top, TopSettings, ih / 2 * U); if (InPage) Hit(games, HitKind.Top, TopGames); }   // (a game's page: a click on Games goes back to them)
            startEnd += gw + sw2 + 12;
        }

        // the end side: the window's marks, as Lichii draws them: 34-unit rounded squares (corner 8) 4 apart, no background until the
        // mouse is over one (a faint fill; close: red with a white mark); thin line marks (an x, a square, two squares when maximized, a
        // minus), and full screen beside them (F11, the menu's row and Settings > Look do the same; remembered, LibraryWindow.SaveFull).
        // Full screen: only its own mark, bigger (a finger). The bar's empty places move the window.
        double x = Windowed ? 30 : 24;
        foreach (var code in Windowed ? new[] { TopClose, TopMax, TopMin, TopWindow } : new[] { TopWindow })
        {
            double s = Windowed ? 34 : ph; var b = E(x, (bh - s) / 2, s, s); bool hov = TopOn(code); x += s + 4;
            if (hov) dc.DrawRectangle(Br(code == TopClose ? Color.Parse(Day ? "#A62C35" : "#E5484D") : A(Th.Text, 0.08)), null, b, 8 * U, 8 * U);
            var ink = hov ? (code == TopClose ? Colors.White : Th.Text) : A(Th.Text, 0.72);
            var pen = Ds.Pen(Br(ink), Math.Max(1, 1.5 * U), lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round); var c = b.Center; double h = 6 * U;
            if (code == TopMin) dc.DrawLine(pen, new Point(c.X - h, c.Y), new Point(c.X + h, c.Y));
            else if (code == TopClose) { dc.DrawLine(pen, new Point(c.X - h, c.Y - h), new Point(c.X + h, c.Y + h)); dc.DrawLine(pen, new Point(c.X + h, c.Y - h), new Point(c.X - h, c.Y + h)); }
            else if (code == TopWindow) IconAt(dc, Windowed ? "\uf065" : "\uf066", (Windowed ? 14 : Ds.IconM) * U, ink, c);
            else if (!Maximized) dc.DrawRectangle(null, pen, new Rect(c.X - 5.5 * U, c.Y - 5.5 * U, 11 * U, 11 * U), 1.5 * U, 1.5 * U);
            else
            {
                dc.DrawRectangle(null, pen, new Rect(c.X - 6 * U, c.Y - 3.5 * U, 9.5 * U, 9.5 * U), 1.5 * U, 1.5 * U);
                dc.DrawLine(pen, new Point(c.X - 3 * U, c.Y - 6.5 * U), new Point(c.X + 6.5 * U, c.Y - 6.5 * U));
                dc.DrawLine(pen, new Point(c.X + 6.5 * U, c.Y - 6.5 * U), new Point(c.X + 6.5 * U, c.Y + 3 * U));
            }
            Hit(b, HitKind.Top, code); Spot(b, Zone.Top, code, 8 * U);
            if (hov) Tip(dc, code switch
            {
                TopClose => Lang.Tr("اقفل", "Close"), TopMin => Lang.Tr("صغّر النافذة", "Minimise"),
                TopMax => Maximized ? Lang.Tr("رجّع حجم النافذة", "Restore") : Lang.Tr("كبّر النافذة", "Maximise"),
                _ => (Windowed ? Lang.Tr("الشاشة الكاملة", "Full screen") : Lang.Tr("نافذة", "Window")) + (KeyMode ? " · F11" : "")
            }, b, false);
        }
        dc.DrawRectangle(Br(A(Th.Text, 0.14)), null, E(x + 4, (bh - 32) / 2, 1.5, 32)); x += Compact ? 18 : 22;

        // the player: the picture and the name; a handheld or a narrow window: just the picture
        if (PlayerName != "" && Compact)
        {
            var pb = E(x, py, ph, ph); x += ph + 12;
            dc.DrawEllipse(Ds.AccGrad, null, pb.Center, rr, rr);
            IconAt(dc, "\uf007", Ds.IconM * U, Ds.AccInkColor, pb.Center);
            Hit(pb, HitKind.Top, TopPlayers); Spot(pb, Zone.Top, TopPlayers, rr);
            if (TopOn(TopPlayers)) Tip(dc, PlayerName, pb, false);
        }
        else if (PlayerName != "")
        {
            var nt = T(PlayerName, Ds.TopText * UT, Th.Text, 220 * U, 1, Medium); double pw = nt.Width / U + 70;
            var chip = E(x, py, pw, ph); x += pw + 12;
            dc.DrawRectangle(Br(A(Th.Text, 0.06)), Ds.Pen(Br(A(Th.Text, 0.12)), 1), chip, rr, rr);
            double avS = ph - 14; var av = new Rect(Rtl ? chip.Right - (7 + avS) * U : chip.X + 7 * U, chip.Y + 7 * U, avS * U, avS * U);
            dc.DrawEllipse(Ds.AccGrad, null, av.Center, av.Width / 2, av.Width / 2);
            IconAt(dc, "\uf007", Ds.IconS * U, Ds.AccInkColor, av.Center);
            dc.DrawText(nt, new Point(Rtl ? av.X - 10 * U - nt.Width : av.Right + 10 * U, chip.Center.Y - nt.Height / 2));
            Hit(chip, HitKind.Top, TopPlayers); Spot(chip, Zone.Top, TopPlayers, rr);
        }
        if (SettingsOn) { ViewBox = default; return; }
        // the friends: two people; a dot when somebody asks or invites (the ☰ menu; LibraryFriends.cs)
        if (FriendsBtn) { Round(E(x, py, ph, ph), TopFriends, "\uf500", FriendsTip, FriendsDot); x += ph + 12; }

        // the middle: the search (the dice in its end: a game by its name, or one picked for you) and the view beside it. The box gets
        // narrower with the window; under its smallest width all three are round buttons, on the end side
        bool dice = Systems.Count > 0 && !NoGames, view = Systems.Count > 0 && !NoGames, qon = Query != null;
        string diceTip = Lang.Tr("اختر لي لعبة", "Pick a game for me") + " · " + (KeyMode ? "R" : PadWord("L3")), findTip = Lang.Tr("ابحث عن لعبة أو جهاز", "Search a game or a system");
        double room = W / U - startEnd - x - 40, word = Looks.Max(k => T(LookName(k), Ds.TopText * UT, Th.Text, 0, 1, Medium).Width) / U;
        double small = 16 + 36 + 34, big = small + word + 12, vw = !view ? 0 : room - big - 12 >= 380 ? big : small, sw0 = Math.Min(520, room - (vw > 0 ? vw + 12 : 0));
        if (sw0 < (qon ? 120 : 220))
        {
            if (qon) { vw = 0; sw0 = room; if (sw0 < 100) { ViewBox = default; return; } }   // (typing: the box, in all the room there is)
            else
            {
                if (view && 2 * (ph + 12) + small <= room + 30) { ViewButton(dc, E(x, py, small, ph), false); x += small + 12; } else ViewBox = default;
                if (dice) { Round(E(x, py, ph, ph), TopPick, "\uf522", diceTip); x += ph + 12; }
                Round(E(x, py, ph, ph), TopSearch, "\uf002", findTip); return;
            }
        }
        double all = sw0 + (vw > 0 ? vw + 12 : 0), sx = Math.Clamp(W / U / 2 - all / 2, startEnd + 20, Math.Max(startEnd + 20, W / U - x - 20 - all));
        if (vw > 0) ViewButton(dc, S(sx + sw0 + 12, py, vw, ph), vw > small); else ViewBox = default;
        var sbx = S(sx, py, sw0, ph); double dw = dice && !qon ? ph + 4 : 0;
        dc.DrawRectangle(Br(A(Th.Text, qon ? 0.1 : 0.06)), Ds.Pen(Br(qon ? Th.Selected : A(Th.Text, 0.12)), qon ? 2 * U : 1), sbx, rr, rr);
        IconAt(dc, "\uf002", Ds.IconM * U, Th.Text2, new Point(Rtl ? sbx.Right - 28 * U : sbx.X + 28 * U, sbx.Center.Y));
        // the open search: close it, and the keyboard on the screen, in the box's end (only Esc closed it, and only a real keyboard wrote in it)
        bool both = qon && sw0 >= 300; if (qon) dw = both ? 2 * 44 + 2 : 44;
        double qw = (sw0 - 72 - dw) * U;
        var q = qon && Query != "" ? T(Query! + "|", Ds.TopText * UT, Th.Text, qw, 1, Medium)
            : T(qon ? Lang.Tr("اكتب اسم اللعبة أو الجهاز...", "Type a game or a system...") + "|" : Lang.Tr("ابحث عن لعبة أو جهاز...", "Search a game or a system..."), Ds.TopText * UT, A(Th.Text, 0.5), qw, 1);
        dc.DrawText(q, new Point(Rtl ? sbx.Right - 52 * U - q.Width : sbx.X + 52 * U, sbx.Center.Y - q.Height / 2));
        if (KeyMode && !qon) { var k = T("Ctrl+F", Ds.Caption * UT, A(Th.Text, 0.45), 0, 1, Medium); if (q.Width + k.Width + (90 + dw) * U < sbx.Width) dc.DrawText(k, new Point(Rtl ? sbx.X + (16 + dw) * U : sbx.Right - (16 + dw) * U - k.Width, sbx.Center.Y - k.Height / 2)); }
        Hit(sbx, HitKind.Top, TopSearch); Spot(sbx, Zone.Top, TopSearch, rr);
        if (qon)
        {
            void Small(int n, string glyph, int code, string tip)
            {
                var b = S(sx + sw0 - 4 - 44 * n - 40, sbx.Y / U + (ph - 40) / 2, 40, 40); bool on = TopOn(code);
                if (on) dc.DrawEllipse(Br(A(Th.Text, 0.12)), null, b.Center, 20 * U, 20 * U);
                IconAt(dc, glyph, Ds.IconM * U, on ? Th.Text : Th.Text2, b.Center); Hit(b, HitKind.Top, code); if (on) Tip(dc, tip, b, false);
            }
            Small(0, "\uf00d", TopSearchOff, Lang.Tr("اقفل البحث", "Close the search")); if (both) Small(1, "\uf11c", TopSearchKeys, Lang.Tr("اكتب بالماوس", "Type with the mouse")); return;
        }
        if (dw == 0) return;
        var db = S(sx + sw0 - ph, py, ph, ph); bool don = TopOn(TopPick);
        dc.DrawRectangle(Br(A(Th.Text, 0.14)), null, new Rect(Rtl ? db.Right + 2 * U : db.X - 2 * U, db.Y + 11 * U, Math.Max(1, U), db.Height - 22 * U));
        if (don) dc.DrawEllipse(Br(A(Th.Text, 0.1)), null, db.Center, rr - 3 * U, rr - 3 * U);
        IconAt(dc, "\uf522", Ds.IconM * U, Th.Text, db.Center);
        Hit(db, HitKind.Top, TopPick); Spot(db, Zone.Top, TopPick, rr); if (don) Tip(dc, diceTip, db, false);
    }
    void RedDot(DrawingContext dc, Point p) => dc.DrawEllipse(Br(Color.Parse("#E5484D")), Ds.Pen(Br(Th.Background), 2 * U), p, 7 * U, 7 * U);
    /// a small arrow down: a card drops from this button
    void Chevron(DrawingContext dc, Point c)
    {
        var pen = Ds.Pen(Br(Th.Text2), Math.Max(1, 1.8 * U), lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round); double s = 5 * U;
        dc.DrawLine(pen, new Point(c.X - s, c.Y - s / 2), new Point(c.X, c.Y + s / 2)); dc.DrawLine(pen, new Point(c.X, c.Y + s / 2), new Point(c.X + s, c.Y - s / 2));
    }

    /// a notice from the start's jobs (LibraryJobs.cs): a pill under the chips, in the middle; a warning has its own colour, one with
    /// something to do is in the top row for the arrows too
    void NoteBar(DrawingContext dc)
    {
        if (StartNote == null) return;
        var c = StartNoteWarn ? Color.Parse(Th.Id.EndsWith("-light") ? "#B4471B" : "#FF8A65") : AccText;
        var t = T(StartNote, Ds.Body * UT, Th.Text, W * 0.62, 1, Medium); var ic = Icon(StartNoteWarn ? "" : "", 18 * U, c);
        double h = Ds.PillH * U, w = t.Width + ic.Width + 60 * U;
        var box = new Rect(W / 2 - w / 2, (ChipsY + Ds.TopPillH + 22) * U, w, h);   // (under the chips, over the row: the game's story is at the bottom)
        bool on = TopOn(TopNote);
        dc.DrawRectangle(Br(A(Th.HelpBar, 0.96)), Ds.Pen(Br(on ? Th.Selected : A(c, 0.7)), on ? 2.5 * U : 1.2 * U), box, h / 2, h / 2);
        double ix = Rtl ? box.Right - 22 * U - ic.Width : box.X + 22 * U, tx = Rtl ? ix - 12 * U - t.Width : ix + ic.Width + 12 * U;
        dc.DrawText(ic, new Point(ix, box.Center.Y - ic.Height / 2)); dc.DrawText(t, new Point(tx, box.Center.Y - t.Height / 2));
        Hit(box, HitKind.Top, TopNote); if (StartNoteAction) Spot(box, Zone.Top, TopNote, h / 2);
    }

    /// an icon and a word, centred together in a box
    void Labelled(DrawingContext dc, string glyph, string word, Rect box, Color c, Typeface face)
    {
        var t = T(word, Ds.TopTab * UT, c, 0, 1, face); var i = Icon(glyph, Ds.IconM * U, c); double gap = 10 * U, w = t.Width + gap + i.Width;
        double x0 = box.Center.X - w / 2;
        double ix = Rtl ? x0 + w - i.Width : x0, tx = Rtl ? x0 : x0 + i.Width + gap;
        Mark(dc, glyph, i, Ds.IconM * U, c, new Point(ix, box.Center.Y - i.Height / 2)); dc.DrawText(t, new Point(tx, box.Center.Y - t.Height / 2));
    }

    /// a small dark label over (or under) a button: what it does. Drawn last (Tips, from Render), over everything: a top button's
    /// label under it was covered by the chips' band, drawn after the bar (the chosen chip in sand over its words)
    void Tip(DrawingContext dc, string text, Rect over, bool above = true) => tips.Add((text, over, above));
    readonly List<(string text, Rect over, bool above)> tips = new();
    void Tips(DrawingContext dc) { foreach (var (text, over, above) in tips) DrawTip(dc, text, over, above); tips.Clear(); }
    void DrawTip(DrawingContext dc, string text, Rect over, bool above)
    {
        // (Arabic with a key's name after it: the line's own width leaves the spaces at its end out, and the words stood out of the pill)
        var t = T(text, Ds.Small * UT, Colors.White, 0, 1, Medium); double tw = Math.Max(t.Width, t.WidthIncludingTrailingWhitespace), pw = tw + 28 * U, ph = 36 * U;
        double px = Math.Clamp(over.Center.X - pw / 2, 8 * U, W - pw - 8 * U);
        var r = new Rect(px, above ? over.Y - ph - 10 * U : over.Bottom + 10 * U, pw, ph);
        dc.DrawRectangle(Br(Color.FromArgb(235, 20, 18, 16)), Ds.Pen(Br(A(Colors.White, 0.12)), 1), r, 10 * U, 10 * U);
        dc.DrawText(t, new Point(r.X + (pw - tw) / 2, r.Center.Y - t.Height / 2));
    }

    /// the lists as chips in one band under the top bar: name or logo and how many; the open one in sand, kept in sight
    readonly Dictionary<int, FormattedText> chipIcons = new(); readonly Dictionary<int, string> chipGlyphs = new();
    void Chips(DrawingContext dc)
    {
        if (moving) return;
        double y = ChipsY, h = Ds.TopPillH, gap = 6, pad = 18, logoW = 96, logoH = 23, band = 6;
        var items = new List<(int i, double w, FormattedText count, FormattedText? name, string? logo)>();
        for (int i = 0; i < Systems.Count; i++)
        {
            var s = Systems[i]; if (s.Tile || s.Name == "bench") continue;
            bool sel = i == Sys && Found == null;
            var logo = Th.Picture("logos/" + s.Name + ".png");
            var name = logo == null ? T(s.Name == "multiplayer" ? Lang.Tr("جماعية", "Multiplayer") : s.FullName, Ds.ChipText * UT, sel ? Ds.AccInkColor : Th.Text2, 260 * U, 1, sel ? Bold : Medium) : null;   // (the others in the second text colour, as the mockup)
            var glyph = s.Name switch { LibData.All => "\uf11b", LibData.Fav => "\uf005", LibData.Recent => "\uf017", "multiplayer" => "\uf0c0", _ => null };
            // (the chosen one with favourites / multiplayer only: how many are shown, marked, so the filter is in sight: "★ 2 / 540")
            bool filt = sel && InGames && (FavOnly || MultiOnly);
            var count = T(filt ? $"{(FavOnly ? "★ " : "")}{List.Count} / {s.Games.Count}" : sel ? s.Games.Count.ToString() : "", Ds.Caption * UT, A(Ds.AccInkColor, 0.7), 0, 1, Medium);   // (only the open one: a number on every chip was a row of numbers nobody reads)
            var gi = glyph != null && name != null ? Icon(glyph, Ds.IconS * U, sel ? Ds.AccInkColor : Th.Text2) : null;
            if (gi != null) { chipIcons[i] = gi; chipGlyphs[i] = glyph!; } else chipIcons.Remove(i);
            double w = pad * 2 + (name != null ? name.Width / U : logoW) + (count.Width > 0 ? 10 + count.Width / U : 0) + (gi != null ? gi.Width / U + 10 : 0);
            items.Add((i, w, count, name, logo));
        }
        // the views with a screen of all the systems: back to it, a round button before the chips (it was only Esc or ○)
        double lead = 0;
        if (SystemsLook && Found == null)
        {
            double d = h + band * 2; lead = d + 12; var bb = S(36, y - band, d, d); bool on = TopOn(TopBack);
            dc.DrawEllipse(Br(A(Th.Text, on ? 0.12 : 0.05)), Ds.Pen(Br(on ? Th.Selected : A(Th.Text, 0.09)), Math.Max(1, on ? 1.5 * U : 1)), bb.Center, d / 2 * U, d / 2 * U);
            IconAt(dc, Rtl ? "\uf061" : "\uf060", Ds.IconM * U, Th.Text, bb.Center); Hit(bb, HitKind.Top, TopBack); if (on) Tip(dc, Lang.Tr("كل الأجهزة", "All systems"), bb, false);
        }
        double room = W / U - 72 - lead, total = items.Sum(it => it.w + gap) - gap + band * 2, selAt = 0, run = 0, before = 0;
        foreach (var it in items) { if (it.i == Sys) { selAt = run; break; } before = it.w + gap; run += it.w + gap; }
        bool fits = total <= room;
        double bx = fits ? Math.Max(36 + lead, (W / U - total) / 2) : 36 + lead; var bandBox = S(bx, y - band, fits ? total : room, h + band * 2); ChipsBox = bandBox;
        dc.DrawRectangle(Br(A(Th.Text, 0.05)), Ds.Pen(Br(A(Th.Text, 0.09)), 1), bandBox, (h / 2 + band) * U, (h / 2 + band) * U);
        double x = fits ? bx + band : bx + band - Math.Clamp(selAt - before - 20, 0, total - room);
        using (dc.PushClip(new RoundedRect(bandBox, (h / 2 + band) * U)))
            foreach (var (i, w, count, name, logo) in items)
            {
                if (x > W / U) break;
                var box = S(x, y, w, h); bool sel = i == Sys && Found == null; x += w + gap;
                if (box.Right < 0 || box.X > W) continue;
                if (sel) dc.DrawRectangle(Ds.AccGrad, null, box, h / 2 * U, h / 2 * U);
                Hit(box, HitKind.Chip, i); Spot(box, Zone.Chips, i, h / 2 * U);
                double iw = chipIcons.TryGetValue(i, out var gi) ? gi.Width + 10 * U : 0;
                if (gi != null) Mark(dc, chipGlyphs[i], gi, Ds.IconS * U, sel ? Ds.AccInkColor : Th.Text2, new Point(Rtl ? box.Right - pad * U - gi.Width : box.X + pad * U, box.Center.Y - gi.Height / 2));
                double cw = name != null ? name.Width : logoW * U;
                double lx = Rtl ? box.Right - pad * U - iw - cw : box.X + pad * U + iw;   // (in Arabic the icon and name first from the right, the count after them)
                if (name != null) dc.DrawText(name, new Point(lx, box.Center.Y - name.Height / 2));
                else if (Images.Get(logo, (int)(logoW * U * Px)) is { } lb)
                {
                    // every logo the same area (a wide one is not tiny, a square one not huge); on the sand in the dark text colour
                    double k = lb.Size.Width / lb.Size.Height, lh = Math.Clamp(Math.Sqrt(1500 / k), 14, logoH) * U, lw = Math.Min(lh * k, cw); lh = lw / k;
                    var r = new Rect(lx + (cw - lw) / 2, box.Center.Y - lh / 2, lw, lh);
                    if (sel) { if (Tinted(logo!, lb, Ds.AccInkColor) is { } tb) dc.DrawImage(tb, new Rect(tb.Size), r); }   // (an opacity mask drew nothing on some graphics cards: a dark copy instead)
                    else using (dc.PushOpacity(0.85)) dc.DrawImage(lb, new Rect(lb.Size), r);
                }
                double cx = Rtl ? lx - 10 * U - count.Width : lx + cw + 10 * U;
                dc.DrawText(count, new Point(cx, box.Center.Y - count.Height / 2));
            }
    }
    /// a logo in one colour (its own shape, the colour given): made once from its pixels, kept per file and colour
    readonly Dictionary<string, Bitmap?> tinted = new();
    Bitmap? Tinted(string file, Bitmap src, Color c)
    {
        var key = file + "|" + c; if (tinted.TryGetValue(key, out var b)) return b;
        try
        {
            var ps = src.PixelSize; int stride = ps.Width * 4; var px = new byte[stride * ps.Height];
            var mem = System.Runtime.InteropServices.Marshal.AllocHGlobal(px.Length);
            try { src.CopyPixels(new PixelRect(ps), mem, px.Length, stride); System.Runtime.InteropServices.Marshal.Copy(mem, px, 0, px.Length); }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(mem); }
            for (int i = 0; i < px.Length; i += 4)   // (only its alpha is kept: the 4th byte in BGRA and RGBA alike; written BGRA, premultiplied)
            { int a = px[i + 3]; px[i] = (byte)(c.B * a / 255); px[i + 1] = (byte)(c.G * a / 255); px[i + 2] = (byte)(c.R * a / 255); }
            var wb = new WriteableBitmap(ps, src.Dpi, Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Premul);
            using (var fb = wb.Lock()) System.Runtime.InteropServices.Marshal.Copy(px, 0, fb.Address, px.Length);
            b = wb;
        }
        catch (Exception e) { Ui.Log("library: logo colour: " + e.Message); b = null; }
        return tinted[key] = b;
    }

}
