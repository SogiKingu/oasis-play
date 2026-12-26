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
    public const int TopSettings = 1, TopPlayers = 2, TopSearch = 3, TopRefresh = 4, TopWindow = 5, TopSort = 6, TopMin = 7, TopMax = 8, TopClose = 9, TopGames = 10, TopUpdate = 11, TopNote = 12, TopTheme = 13, TopLang = 14, TopCoverLess = 15, TopCoverMore = 16;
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
        if (moving) return;   // (LibraryMotion.cs: it stands still, drawn after)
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
    public const int TopLook = 20;   // (TopLook + the view's place in Looks)
    public string Look = "row";
    /// the systems come first in this view (their own screen, a system's games open from it)
    public bool SystemsLook => Look is "stage" or "shelves" or "wheel";
    /// the update button's dot: something to put in (Oasis Play or an emulator); UpdOpen: its card is down
    public bool UpdateDot => UpdateWaiting || NewVersion != null || EmuWaiting.Count > 0;
    public string? NewVersion; public List<string> EmuWaiting = new(); public bool UpdOpen;
    /// where the update button is (as drawn last): its card drops under it
    public Rect UpdButton;

    void TopBar(DrawingContext dc)
    {
        if (moving) return;
        double bh = Ds.TopBarH, py = (bh - Ds.TopPillH) / 2, ph = Ds.TopPillH, rr = ph / 2 * U;
        var bar = new Rect(0, 0, W, bh * U);
        dc.DrawRectangle(Br(A(Th.Background, 0.55)), null, bar);
        dc.DrawRectangle(Br(A(Th.Text, 0.08)), null, new Rect(0, bar.Bottom - Math.Max(1, U), W, Math.Max(1, U)));
        // the brand: the app's icon (a night sky on the dark look, a day sky on the light one), our wordmark beside it (light letters on
        // the dark look, ink on the light one: Ds.Wordmark, drawn from its big bitmap with high quality: sharp on 4K), the version under it
        var bf = Day ? "brand-day" : "brand-night";
        if (brandOf != bf) { brandOf = bf; try { brand = new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri($"avares://oasis-play/Setup/{bf}.webp"))); } catch { brand = null; } }
        double icS = 52, icY = (bh - icS) / 2; var ic = S(30, icY, icS, icS);
        if (brand != null) using (dc.PushClip(new RoundedRect(ic, 12 * U))) dc.DrawImage(brand, new Rect(brand.Size), ic);
        double mx = 30 + icS + 14, mh = 24, brandEnd = mx + 150;
        if (Ds.Wordmark(Day) is { } wm)
        {
            double mw = mh * wm.Size.Width / wm.Size.Height; brandEnd = mx + Math.Max(mw, 120);
            dc.DrawImage(wm, new Rect(wm.Size), S(mx, icY + 1, mw, mh));
        }
        else Line(dc, "Oasis Play", 22 * UT, Th.Text, S(mx, icY - 2, 200, 30), Bold);
        Line(dc, Version + "  ·  " + (OperatingSystem.IsWindows() ? Lang.Tr("ويندوز", "Windows") : Lang.Tr("لينكس", "Linux")), Ds.Caption * UT, Th.Text2, S(mx, icY + mh + 6, Math.Max(brandEnd - mx, 160), 22), Medium);
        double startEnd = brandEnd + 28;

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
            startEnd += gw + sw2 + 12 + 24;
        }

        // the end side: the window's buttons, full screen / window, the updates, the player
        double x = 30;
        // a window: its own small buttons at the far end, as Lichii draws them: 34-unit rounded squares (corner 8) 4 apart, no
        // background until the mouse is over one (a faint fill; close: red with a white mark); thin line marks (minus, square,
        // two squares when maximized, an x). The bar's empty places move the window.
        if (Windowed)
        {
            double wy = (bh - 34) / 2;
            foreach (var code in new[] { TopClose, TopMax, TopMin })
            {
                var b = E(x, wy, 34, 34); bool hov = TopOn(code); x += 38;
                if (hov) dc.DrawRectangle(Br(code == TopClose ? Color.Parse(Day ? "#A62C35" : "#E5484D") : A(Th.Text, 0.08)), null, b, 8 * U, 8 * U);
                var ink = hov ? (code == TopClose ? Colors.White : Th.Text) : A(Th.Text, 0.72);
                var pen = Ds.Pen(Br(ink), Math.Max(1, 1.5 * U), lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round); var c = b.Center; double h = 6 * U;
                if (code == TopMin) dc.DrawLine(pen, new Point(c.X - h, c.Y), new Point(c.X + h, c.Y));
                else if (code == TopClose) { dc.DrawLine(pen, new Point(c.X - h, c.Y - h), new Point(c.X + h, c.Y + h)); dc.DrawLine(pen, new Point(c.X + h, c.Y - h), new Point(c.X - h, c.Y + h)); }
                else if (!Maximized) dc.DrawRectangle(null, pen, new Rect(c.X - 5.5 * U, c.Y - 5.5 * U, 11 * U, 11 * U), 1.5 * U, 1.5 * U);
                else
                {
                    dc.DrawRectangle(null, pen, new Rect(c.X - 6 * U, c.Y - 3.5 * U, 9.5 * U, 9.5 * U), 1.5 * U, 1.5 * U);
                    dc.DrawLine(pen, new Point(c.X - 3 * U, c.Y - 6.5 * U), new Point(c.X + 6.5 * U, c.Y - 6.5 * U));
                    dc.DrawLine(pen, new Point(c.X + 6.5 * U, c.Y - 6.5 * U), new Point(c.X + 6.5 * U, c.Y + 3 * U));
                }
                Hit(b, HitKind.Top, code); Spot(b, Zone.Top, code, 8 * U);
                if (hov) Tip(dc, code == TopClose ? Lang.Tr("اقفل", "Close") : code == TopMin ? Lang.Tr("صغّر النافذة", "Minimise") : Maximized ? Lang.Tr("رجّع حجم النافذة", "Restore") : Lang.Tr("كبّر النافذة", "Maximise"), b, false);
            }
            var sep = E(x + 4, (bh - 32) / 2, 1.5, 32); dc.DrawRectangle(Br(A(Th.Text, 0.14)), null, sep); x += 22;
        }
        // full screen / a window: the mockups' sand outline pill (F11, the menu's row and Settings > Look do the same; remembered,
        // LibraryWindow.SaveFull); a handheld or a narrow window: a round button with the same mark
        {
            bool won = TopOn(TopWindow); var ink = AccText; var glyph = Windowed ? "\uf065" : "\uf066";
            var word = Windowed ? Lang.Tr("الشاشة الكاملة", "Full screen") : Lang.Tr("نافذة", "Window");
            if (Compact)
            {
                var wb = E(x, py, ph, ph); x += ph + 12;
                dc.DrawEllipse(won ? Br(A(ink, 0.14)) : null, Ds.Pen(Br(A(ink, 0.75)), Math.Max(1, 1.5 * U)), wb.Center, rr, rr);
                IconAt(dc, glyph, Ds.IconM * U, ink, wb.Center);
                Hit(wb, HitKind.Top, TopWindow); Spot(wb, Zone.Top, TopWindow, rr);
                if (won) Tip(dc, word, wb, false);
            }
            else
            {
                var wt = T(word, Ds.TopText * UT, ink, 0, 1, Medium); var wi = Icon(glyph, Ds.IconM * U, ink);
                double ww = (wt.Width + wi.Width) / U + 56; var wb = E(x, py, ww, ph); x += ww + 14;
                dc.DrawRectangle(won ? Br(A(ink, 0.14)) : null, Ds.Pen(Br(A(ink, 0.75)), Math.Max(1, 1.5 * U)), wb, rr, rr);
                // (the mark first, then the word: on the right of it in Arabic, as the mockup draws it)
                double ix = Rtl ? wb.Right - 20 * U - wi.Width : wb.X + 20 * U, tx = Rtl ? ix - 10 * U - wt.Width : ix + wi.Width + 10 * U;
                dc.DrawText(wi, new Point(ix, wb.Center.Y - wi.Height / 2)); dc.DrawText(wt, new Point(tx, wb.Center.Y - wt.Height / 2));
                Hit(wb, HitKind.Top, TopWindow); Spot(wb, Zone.Top, TopWindow, rr);
            }
        }
        // the updates: one round button, the same in Games and in Settings: its card drops under it (LibraryWindow.UpdatesCard);
        // its dot: something to put in (a new Oasis Play, an emulator's new version)
        {
            var rb = E(x, py, ph, ph); x += ph + 14; UpdButton = rb; bool on = TopOn(TopRefresh) || UpdOpen;
            dc.DrawEllipse(Br(A(Th.Text, on ? 0.12 : 0.06)), Ds.Pen(Br(on ? Th.Selected : A(Th.Text, 0.12)), Math.Max(1, on ? 1.5 * U : 1)), rb.Center, rr, rr);
            IconAt(dc, "\uf2f1", Ds.IconM * U, Th.Text, rb.Center);
            if (UpdateDot) { var dot = new Point(rb.Right - 7 * U, rb.Y + 7 * U); dc.DrawEllipse(Br(Color.Parse("#E5484D")), Ds.Pen(Br(Th.Background), 2 * U), dot, 7 * U, 7 * U); }
            Hit(rb, HitKind.Top, TopRefresh); Spot(rb, Zone.Top, TopRefresh, rr);
            if (TopOn(TopRefresh) && !UpdOpen) Tip(dc, UpdateDot ? Lang.Tr("التحديثات: فيه شي جديد", "Updates: something new") : Lang.Tr("التحديثات", "Updates"), rb, false);
        }

        // the quick switches: dark ⇄ light (the mark of the look it goes to) and Arabic ⇄ English (the other language's letter), round
        // buttons as the updates' one, the same in Games and Settings (Ctrl+T, Ctrl+L; the ☰ menu; LibraryQuick.cs)
        foreach (var code in new[] { TopTheme, TopLang })
        {
            var qb = E(x, py, ph, ph); x += ph + 10; bool on = TopOn(code);
            dc.DrawEllipse(Br(A(Th.Text, on ? 0.12 : 0.06)), Ds.Pen(Br(on ? Th.Selected : A(Th.Text, 0.12)), Math.Max(1, on ? 1.5 * U : 1)), qb.Center, rr, rr);
            if (code == TopTheme) IconAt(dc, Day ? "\uf186" : "\uf185", Ds.IconM * U, Th.Text, qb.Center);
            else { var lt = T(Lang.En ? "ع" : "EN", (Lang.En ? Ds.TopTab : Ds.TopText) * UT, Th.Text, 0, 1, Bold); dc.DrawText(lt, new Point(qb.Center.X - lt.Width / 2, qb.Center.Y - lt.Height / 2)); }
            Hit(qb, HitKind.Top, code); Spot(qb, Zone.Top, code, rr);
            if (on) Tip(dc, code == TopTheme ? (Day ? Lang.Tr("الوضع الداكن", "Dark look") : Lang.Tr("الوضع الفاتح", "Light look")) + (KeyMode ? " · Ctrl+T" : "")
                : Lang.Tr("English", "العربية") + (KeyMode ? " · Ctrl+L" : ""), qb, false);
        }

        // the videos' sound off / on, only for someone who has videos (Ctrl+M, Select + □; LibraryQuick.cs)
        if (!SettingsOn && Videos.On && Videos.Any(Systems))
        {
            var mb = E(x, py, ph, ph); x += ph + 10; bool on = TopOn(TopSound), quiet = !Videos.Sound;
            dc.DrawEllipse(Br(A(Th.Text, on ? 0.12 : 0.06)), Ds.Pen(Br(on ? Th.Selected : A(Th.Text, 0.12)), Math.Max(1, on ? 1.5 * U : 1)), mb.Center, rr, rr);
            IconAt(dc, quiet ? "\uf6a9" : "\uf028", Ds.IconM * U, quiet ? AccText : Th.Text, mb.Center);
            Hit(mb, HitKind.Top, TopSound); Spot(mb, Zone.Top, TopSound, rr);
            if (on) Tip(dc, (quiet ? Lang.Tr("شغّل صوت الفيديوهات", "Videos' sound on") : Lang.Tr("اكتم صوت الفيديوهات", "Mute the videos")) + " · " + (KeyMode ? "Ctrl+M" : "\u2066" + PadWord("Select") + " + " + PadWord("□") + "\u2069"), mb, false);
        }

        // the friends: two people; a dot when somebody asks or invites (the ☰ menu; LibraryFriends.cs)
        if (!SettingsOn && FriendsBtn)
        {
            var fb = E(x + 4, py, ph, ph); x += ph + 14; bool on = TopOn(TopFriends);
            dc.DrawEllipse(Br(A(Th.Text, on ? 0.12 : 0.06)), Ds.Pen(Br(on ? Th.Selected : A(Th.Text, 0.12)), Math.Max(1, on ? 1.5 * U : 1)), fb.Center, rr, rr);
            IconAt(dc, "\uf500", Ds.IconM * U, Th.Text, fb.Center);
            if (FriendsDot) { var dot = new Point(fb.Right - 7 * U, fb.Y + 7 * U); dc.DrawEllipse(Br(Color.Parse("#E5484D")), Ds.Pen(Br(Th.Background), 2 * U), dot, 7 * U, 7 * U); }
            Hit(fb, HitKind.Top, TopFriends); Spot(fb, Zone.Top, TopFriends, rr);
            if (on) Tip(dc, FriendsTip, fb, false);
        }

        // «اختر لي لعبة»: a dice, round as the others (L3, R on the keyboard, the ☰ menu's first row; LibraryPick.cs)
        if (!SettingsOn && Systems.Count > 0 && !NoGames)
        {
            var db = E(x + 4, py, ph, ph); x += ph + 14; bool on = TopOn(TopPick);
            dc.DrawEllipse(Br(A(Th.Text, on ? 0.12 : 0.06)), Ds.Pen(Br(on ? Th.Selected : A(Th.Text, 0.12)), Math.Max(1, on ? 1.5 * U : 1)), db.Center, rr, rr);
            IconAt(dc, "\uf522", Ds.IconM * U, Th.Text, db.Center);
            Hit(db, HitKind.Top, TopPick); Spot(db, Zone.Top, TopPick, rr);
            if (on) Tip(dc, Lang.Tr("اختر لي لعبة", "Pick a game for me") + " · " + (KeyMode ? "R" : PadWord("L3")), db, false);
        }

        if (PlayerName != "" && Compact)
        {
            // just the player's picture, round
            var pb = E(x, py, ph, ph); x += ph + 14;
            dc.DrawEllipse(Ds.AccGrad, null, pb.Center, rr, rr);
            IconAt(dc, "\uf007", Ds.IconM * U, Ds.AccInkColor, pb.Center);
            Hit(pb, HitKind.Top, TopPlayers); Spot(pb, Zone.Top, TopPlayers, rr);
            if (TopOn(TopPlayers)) Tip(dc, PlayerName, pb, false);
        }
        if (SettingsOn && Compact) return;
        if (Query == null && Compact)
        {
            // the search: a round button (the box opens in its place when typing)
            var qb = E(x, py, ph, ph); x += ph + 14;
            dc.DrawEllipse(Br(A(Th.Text, 0.06)), Ds.Pen(Br(A(Th.Text, 0.12)), 1), qb.Center, rr, rr);
            IconAt(dc, "\uf002", Ds.IconM * U, Th.Text, qb.Center);
            Hit(qb, HitKind.Top, TopSearch); Spot(qb, Zone.Top, TopSearch, rr);
            if (TopOn(TopSearch)) Tip(dc, Lang.Tr("ابحث عن لعبة أو جهاز", "Search a game or a system"), qb, false);
            return;
        }
        if (PlayerName != "" && !Compact)
        {
            var nt = T(PlayerName, Ds.TopText * UT, Th.Text, 220 * U, 1, Medium); double pw = nt.Width / U + 70;
            var chip = E(x, py, pw, ph); x += pw + 14;
            dc.DrawRectangle(Br(A(Th.Text, 0.06)), Ds.Pen(Br(A(Th.Text, 0.12)), 1), chip, rr, rr);
            double avS = ph - 14; var av = new Rect(Rtl ? chip.Right - (7 + avS) * U : chip.X + 7 * U, chip.Y + 7 * U, avS * U, avS * U);
            dc.DrawEllipse(Ds.AccGrad, null, av.Center, av.Width / 2, av.Width / 2);
            IconAt(dc, "\uf007", Ds.IconS * U, Ds.AccInkColor, av.Center);
            dc.DrawText(nt, new Point(Rtl ? av.X - 10 * U - nt.Width : av.Right + 10 * U, chip.Center.Y - nt.Height / 2));
            Hit(chip, HitKind.Top, TopPlayers); Spot(chip, Zone.Top, TopPlayers, rr);
        }
        if (SettingsOn) return;

        // the views (R3 goes through them): a segmented pill at the end of the room, the chosen one in the sand gradient
        double endUsed = x + 10, room0 = W / U - startEnd - endUsed;
        if (room0 > 760 && Systems.Count > 0)
        {
            var words = Looks.Select(k => T(LookName(k), Ds.TopText * UT, Th.Text2, 0, 1, Medium)).ToList();
            var key = KeyMode ? T("V", Ds.Caption * UT, A(Th.Text, 0.6), 0, 1, Bold) : null;
            double segH = ph - 8, keyW = 34, vw = 8 + keyW + words.Sum(t => t.Width / U + 30);
            var vb = E(endUsed, py, vw, ph); endUsed += vw + 18;
            dc.DrawRectangle(Br(A(Th.Text, 0.05)), Ds.Pen(Br(A(Th.Text, 0.09)), 1), vb, rr, rr);
            // the button that switches them: R3's picture (the controller) or the V key (the keyboard), at the start of the pill
            double kx = Rtl ? vb.Right - (6 + keyW) * U : vb.X + 6 * U; var kr = new Rect(kx, vb.Y, keyW * U, vb.Height);
            if (key != null) { var cap = kr.Deflate(new Thickness(5 * U, 12 * U)); dc.DrawRectangle(null, Ds.Pen(Br(A(Th.Text, 0.3)), Math.Max(1, U)), cap, 5 * U, 5 * U); dc.DrawText(key, new Point(cap.Center.X - key.Width / 2, cap.Center.Y - key.Height / 2)); }
            else if (Prompts.Get("r3") is { } r3) { var bm = Ds.Tint(r3, A(Th.Text, 0.7)) ?? r3; double s = Ds.KeyCap * 0.85 * U; dc.DrawImage(bm, new Rect(bm.Size), new Rect(kr.Center.X - s / 2, kr.Center.Y - s / 2, s, s)); }
            double sx0 = 6 + keyW;
            for (int i = 0; i < Looks.Length; i++)
            {
                double sw = words[i].Width / U + 30; var sb = Rtl ? new Rect(vb.Right - (sx0 + sw) * U, vb.Y + 4 * U, sw * U, segH * U) : new Rect(vb.X + sx0 * U, vb.Y + 4 * U, sw * U, segH * U); sx0 += sw;
                bool sel = Looks[i] == Look, hov = TopOn(TopLook + i);
                if (sel) dc.DrawRectangle(Ds.AccGrad, null, sb, segH / 2 * U, segH / 2 * U);
                else if (hov) dc.DrawRectangle(Br(A(Th.Text, 0.08)), null, sb, segH / 2 * U, segH / 2 * U);
                var wt = sel ? T(LookName(Looks[i]), Ds.TopText * UT, Ds.AccInkColor, 0, 1, Bold) : hov ? T(LookName(Looks[i]), Ds.TopText * UT, Th.Text, 0, 1, Medium) : words[i];
                dc.DrawText(wt, new Point(sb.Center.X - wt.Width / 2, sb.Center.Y - wt.Height / 2));
                Hit(sb, HitKind.Top, TopLook + i); Spot(sb, Zone.Top, TopLook + i, segH / 2 * U);
            }
        }

        // the grid's covers' size, beside the views: [-] its name [+], - on the left and + on the right in both languages (as L2 / R2 on
        // the controller); the end one dim at the smallest / the biggest (Ctrl + the wheel, Ctrl + / -, the menu, Settings > Look the same)
        if (InGames && !InPage && Look == "grid" && Systems.Count > 0)
        {
            double bs = ph - 8, nw = Enumerable.Range(0, CoverWidths.Length).Max(i => T(CoverName(i), Ds.Caption * UT, Th.Text2, 0, 1, Medium).Width) / U + 16;
            double zw = 8 + bs + nw + bs;
            // (when the search box still has its smallest width beside it, measured: a fixed number left it out on Linux, whose letters are wider)
            if (W / U - startEnd - endUsed - zw - 18 >= 220) {
            var zb = E(endUsed, py, zw, ph); endUsed += zw + 18;
            dc.DrawRectangle(Br(A(Th.Text, 0.05)), Ds.Pen(Br(A(Th.Text, 0.09)), 1), zb, rr, rr);
            var less = new Rect(zb.X + 4 * U, zb.Y + 4 * U, bs * U, bs * U); var more = new Rect(zb.Right - (4 + bs) * U, zb.Y + 4 * U, bs * U, bs * U);
            foreach (var (b, code, glyph, can) in new[] { (less, TopCoverLess, "", CoverSize > 0), (more, TopCoverMore, "", CoverSize < CoverWidths.Length - 1) })
            {
                bool on = TopOn(code) && can;
                if (on) dc.DrawEllipse(Br(A(Th.Text, 0.1)), null, b.Center, b.Width / 2, b.Height / 2);
                IconAt(dc, glyph, Ds.IconS * U, can ? (on ? Th.Text : A(Th.Text, 0.85)) : A(Th.Text, 0.28), b.Center);
                Hit(b, HitKind.Top, code); Spot(b, Zone.Top, code, b.Width / 2);
                if (TopOn(code)) Tip(dc, (code == TopCoverLess ? Lang.Tr("أغلفة أصغر", "Smaller covers") : Lang.Tr("أغلفة أكبر", "Bigger covers")) + " · " + (KeyMode ? (code == TopCoverLess ? "Ctrl −" : "Ctrl +") : PadWord(code == TopCoverLess ? "L2" : "R2")), b, false);
            }
            var zt = T(CoverName(CoverSize), Ds.Caption * UT, Th.Text2, 0, 1, Medium);
            dc.DrawText(zt, new Point(zb.Center.X - zt.Width / 2, zb.Center.Y - zt.Height / 2));
            }
        }

        // the search box, in the middle
        // (between the two sides: the middle of the screen when there is room, narrower on a narrow screen, never over them)
        double room = W / U - startEnd - endUsed, sw0 = Math.Min(560, room - 40);
        if (sw0 < 180)
        {
            // (a bigger size of the player's own, not the compact bar: no room for the box, so the search is a round button here too)
            if (Query != null || SettingsOn || room < ph + 16) { if (Query == null || room < 120) return; sw0 = room - 20; }
            else
            {
                var qb = E(endUsed + 14, py, ph, ph);
                dc.DrawEllipse(Br(A(Th.Text, 0.06)), Ds.Pen(Br(A(Th.Text, 0.12)), 1), qb.Center, rr, rr); IconAt(dc, "\uf002", Ds.IconM * U, Th.Text, qb.Center);
                Hit(qb, HitKind.Top, TopSearch); Spot(qb, Zone.Top, TopSearch, rr);
                if (TopOn(TopSearch)) Tip(dc, Lang.Tr("ابحث عن لعبة أو جهاز", "Search a game or a system"), qb, false);
                return;
            }
        }
        double sx = Math.Clamp(W / U / 2 - sw0 / 2, startEnd + 10, W / U - endUsed - 10 - sw0);
        bool qon = Query != null; var sbx = S(sx, py, sw0, ph);
        dc.DrawRectangle(Br(A(Th.Text, qon ? 0.1 : 0.06)), Ds.Pen(Br(qon ? Th.Selected : A(Th.Text, 0.12)), qon ? 2 * U : 1), sbx, rr, rr);
        IconAt(dc, "\uf002", Ds.IconM * U, Th.Text2, new Point(Rtl ? sbx.Right - 28 * U : sbx.X + 28 * U, sbx.Center.Y));
        var q = qon && Query != "" ? T(Query! + "|", Ds.TopText * UT, Th.Text, (sw0 - 100) * U, 1, Medium)
            : T(qon ? Lang.Tr("اكتب اسم اللعبة أو الجهاز...", "Type a game or a system...") + "|" : Lang.Tr("ابحث عن لعبة أو جهاز...", "Search a game or a system..."), Ds.TopText * UT, A(Th.Text, 0.5), (sw0 - 100) * U, 1);
        dc.DrawText(q, new Point(Rtl ? sbx.Right - 52 * U - q.Width : sbx.X + 52 * U, sbx.Center.Y - q.Height / 2));
        if (KeyMode && !qon && sw0 > 400) { var k = T("Ctrl+F", Ds.Caption * UT, A(Th.Text, 0.45), 0, 1, Medium); dc.DrawText(k, new Point(Rtl ? sbx.X + 20 * U : sbx.Right - 20 * U - k.Width, sbx.Center.Y - k.Height / 2)); }
        Hit(sbx, HitKind.Top, TopSearch); Spot(sbx, Zone.Top, TopSearch, rr);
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
            var count = T(filt ? $"{(FavOnly ? "★ " : "")}{List.Count} / {s.Games.Count}" : s.Games.Count.ToString(), Ds.Caption * UT, sel ? A(Ds.AccInkColor, 0.7) : Day ? Th.Text : Th.Text2, 0, 1, Medium);   // (light: the band over the desert is mid-tone, Text2 was 3.8:1 there)
            var gi = glyph != null && name != null ? Icon(glyph, Ds.IconS * U, sel ? Ds.AccInkColor : Th.Text2) : null;
            if (gi != null) { chipIcons[i] = gi; chipGlyphs[i] = glyph!; } else chipIcons.Remove(i);
            double w = pad * 2 + (name != null ? name.Width / U : logoW) + 10 + count.Width / U + (gi != null ? gi.Width / U + 10 : 0);
            items.Add((i, w, count, name, logo));
        }
        double room = W / U - 72, total = items.Sum(it => it.w + gap) - gap + band * 2, selAt = 0, run = 0, before = 0;
        foreach (var it in items) { if (it.i == Sys) { selAt = run; break; } before = it.w + gap; run += it.w + gap; }
        bool fits = total <= room;
        var bandBox = fits ? S((W / U - total) / 2, y - band, total, h + band * 2) : S(36, y - band, room, h + band * 2);
        dc.DrawRectangle(Br(A(Th.Text, 0.05)), Ds.Pen(Br(A(Th.Text, 0.09)), 1), bandBox, (h / 2 + band) * U, (h / 2 + band) * U);
        double x = fits ? (W / U - total) / 2 + band : 36 + band - Math.Clamp(selAt - before - 20, 0, total - room);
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
