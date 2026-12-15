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
    public const int TopSettings = 1, TopPlayers = 2, TopSearch = 3, TopRefresh = 4, TopWindow = 5, TopSort = 6, TopMin = 7, TopMax = 8, TopClose = 9, TopGames = 10, TopUpdate = 11, TopNote = 12;
    public bool Maximized;
    public string PlayerName = "";
    public bool Windowed, UpdateWaiting;
    /// a new Oasis Play found as the games opened (LibraryJobs.cs): "Update ready" in the top bar, it opens the question
    public string? UpdateLine;
    /// a notice from the start's jobs at the bottom (LibraryJobs.cs Notify); NoteAction: a click does what it says
    public string? StartNote; public bool StartNoteWarn, StartNoteAction;
    /// a handheld's own screen (ROG Ally, Steam Deck: the ten-ally / ten-deck mock-ups) or a small window: the top bar with round
    /// buttons (search, the player's picture) and the games at full size
    public bool Handheld;
    bool Compact => Handheld || W < 1400;
    public string? Query;        // the search: null when not searching
    public LibSystem? Found;     // its results (a list of every device, not in Systems)
    public int Hover = -1;       // the round button the mouse is over (its name over it)
    Bitmap? brand; string? brandOf;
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
    bool TopOn(int code) => Hover == 10000 + code || (Area == Zone.Top && AreaCode == code);
    /// a sand ring with a soft glow a little outside what has the arrows, like the chosen game's
    void FocusRing(DrawingContext dc)
    {
        if (Area == Zone.Row) return;
        foreach (var (box, zone, code, corner) in Spots)
        {
            if (zone != Area || code != (Area == Zone.Chips ? Sys : AreaCode)) continue;
            var ring = box.Inflate(5 * U); double r = corner + 5 * U;
            for (int k = 3; k >= 1; k--) dc.DrawRectangle(null, new Pen(Br(A(Th.Selected, 0.08 * k)), 6 * U * k), ring, r, r);
            dc.DrawRectangle(null, new Pen(Br(Th.Selected), 3 * U), ring, r, r);
        }
    }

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
            dc.DrawGeometry(fill ? Br(c) : null, new Pen(Br(c), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), g);
        return true;
    }

    void TopBar(DrawingContext dc)
    {
        var bar = new Rect(0, 0, W, 100 * U);
        dc.DrawRectangle(Br(A(Th.Background, 0.55)), null, bar);
        dc.DrawRectangle(Br(A(Th.Text, 0.08)), null, new Rect(0, bar.Bottom - Math.Max(1, U), W, Math.Max(1, U)));
        // the mark: a night sky on the dark look, a day sky on the light one
        var bf = Th.Id.EndsWith("-light") ? "brand-day" : "brand-night";
        if (brandOf != bf) { brandOf = bf; try { brand = new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri($"avares://oasis-play/Setup/{bf}.png"))); } catch { brand = null; } }
        var ic = S(36, 22, 56, 56);
        if (brand != null) using (dc.PushClip(new RoundedRect(ic, 13 * U))) dc.DrawImage(brand, new Rect(brand.Size), ic);
        Line(dc, "Oasis Play", 27 * UT, Th.Text, S(104, 16, 240, 40), Bold);
        Line(dc, Version + "  ·  " + (OperatingSystem.IsWindows() ? Lang.Tr("ويندوز", "Windows") : Lang.Tr("لينكس", "Linux")), 16 * UT, Th.Text2, S(104, 54, 240, 28), Medium);

        // Games (here) and Settings
        if (!LibData.KidsOnly)
        {
            var grp = S(296, 20, 316, 60);
            dc.DrawRectangle(Br(A(Th.Text, 0.06)), new Pen(Br(A(Th.Text, 0.1)), 1), grp, 30 * U, 30 * U);
            var games = S(302, 26, 150, 48); var sets = S(456, 26, 150, 48);
            dc.DrawRectangle(Br(Th.Selected), null, SettingsOn ? sets : games, 24 * U, 24 * U);   // (Settings shown: Settings lit, Games takes you back)
            Labelled(dc, "", Lang.Tr("الألعاب", "Games"), games, SettingsOn ? Th.Text2 : Th.SelectedText, SettingsOn ? Medium : Bold);
            Labelled(dc, "", Lang.Tr("الإعدادات", "Settings"), sets, SettingsOn ? Th.SelectedText : Th.Text2, SettingsOn ? Bold : Medium);
            if (SettingsOn) Hit(games, HitKind.Top, TopGames);
            else { Hit(sets, HitKind.Top, TopSettings); Spot(sets, Zone.Top, TopSettings, 24 * U); }
        }

        // the end side: refresh, the player (full screen or a window: F11, no button on the screen)
        double x = 36;
        // a window: its own small buttons at the far end, as Lichii draws them: 34-unit rounded squares (corner 8) 4 apart, no
        // background until the mouse is over one (a faint fill; close: red with a white mark); thin line marks (minus, square,
        // two squares when maximized, an x). The bar's empty places move the window.
        if (Windowed)
        {
            foreach (var code in new[] { TopClose, TopMax, TopMin })
            {
                var b = E(x, 33, 34, 34); bool hov = TopOn(code); x += 38;
                bool day = Th.Id.EndsWith("-light");
                if (hov) dc.DrawRectangle(Br(code == TopClose ? Color.Parse(day ? "#A62C35" : "#E5484D") : A(Th.Text, 0.08)), null, b, 8 * U, 8 * U);
                var ink = hov ? (code == TopClose ? Colors.White : Th.Text) : A(Th.Text, 0.72);
                var pen = new Pen(Br(ink), 1.5 * U, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round); var c = b.Center; double h = 6 * U;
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
            }
            var sep = E(x + 4, 34, 1.5, 32); dc.DrawRectangle(Br(A(Th.Text, 0.14)), null, sep); x += 22;
        }
        // full screen / a window: the mockups' sand outline pill (F11, the menu's row and Settings > Look do the same; remembered,
        // LibraryWindow.SaveFull); a handheld or a narrow window: a round button with the same mark
        {
            bool won = TopOn(TopWindow); var ink = Th.Selected; var glyph = Windowed ? "" : "";
            var word = Windowed ? Lang.Tr("الشاشة الكاملة", "Full screen") : Lang.Tr("نافذة", "Window");
            if (Compact)
            {
                var wb = E(x, 23, 54, 54); x += 54 + 14;
                dc.DrawEllipse(won ? Br(A(ink, 0.14)) : null, new Pen(Br(A(ink, 0.75)), 1.5 * U), wb.Center, 27 * U, 27 * U);
                IconAt(dc, glyph, 18 * U, ink, wb.Center);
                Hit(wb, HitKind.Top, TopWindow); Spot(wb, Zone.Top, TopWindow, 27 * U);
                if (won) Tip(dc, word, wb, false);
            }
            else
            {
                var wt = T(word, Ds.Label * UT, ink, 0, 1, Medium); var wi = Icon(glyph, 18 * U, ink);
                double ww = (wt.Width + wi.Width) / U + 66; var wb = E(x, 23, ww, 54); x += ww + 22;
                dc.DrawRectangle(won ? Br(A(ink, 0.14)) : null, new Pen(Br(A(ink, 0.75)), 1.5 * U), wb, 27 * U, 27 * U);
                // (the mark first, then the word: on the right of it in Arabic, as the mockup draws it)
                double ix = Rtl ? wb.Right - 24 * U - wi.Width : wb.X + 24 * U, tx = Rtl ? ix - 12 * U - wt.Width : ix + wi.Width + 12 * U;
                dc.DrawText(wi, new Point(ix, wb.Center.Y - wi.Height / 2)); dc.DrawText(wt, new Point(tx, wb.Center.Y - wt.Height / 2));
                Hit(wb, HitKind.Top, TopWindow); Spot(wb, Zone.Top, TopWindow, 27 * U);
            }
        }
        // (Settings shown: the same bar, the update and the player too, as the mockups draw it; only the search is the games' own)
        var rb = E(x, 23, 54, 54); x += 54 + 22;
        dc.DrawEllipse(Br(A(Th.Text, 0.06)), new Pen(Br(A(Th.Text, 0.12)), 1), rb.Center, 27 * U, 27 * U);
        IconAt(dc, "", 18 * U, Th.Text, rb.Center);
        if (UpdateWaiting) { var dot = new Point(rb.Right - 6 * U, rb.Y + 6 * U); dc.DrawEllipse(Br(Color.Parse("#E5484D")), null, dot, 11 * U, 11 * U); IconAt(dc, "", 11 * U, Colors.White, dot); }
        Hit(rb, HitKind.Top, TopRefresh); Spot(rb, Zone.Top, TopRefresh, 27 * U);
        if (TopOn(TopRefresh)) Tip(dc, UpdateWaiting ? Lang.Tr("نسخة جديدة جاهزة: ثبّتها", "A new version is ready: install it") : SettingsOn ? Lang.Tr("التحديثات", "Updates") : Lang.Tr("اقرا الألعاب من جديد", "Read the games again"), rb, false);
        // a new Oasis Play: one small line beside it, in sand; nothing goes in until it is pressed and "Update now" chosen
        if (UpdateLine != null && !SettingsOn)
        {
            var ut = T(UpdateLine, Ds.Small * UT, Th.SelectedText, 0, 1, Bold); var ui = Icon("", 14 * U, Th.SelectedText);
            double uw = (ut.Width + ui.Width) / U + 48; var ub = E(x, 30, uw, 40); x += uw + 14;
            dc.DrawRectangle(Br(Th.Selected), TopOn(TopUpdate) ? new Pen(Br(Th.Text), 2 * U) : null, ub, 20 * U, 20 * U);
            double ix = Rtl ? ub.Right - 18 * U - ui.Width : ub.X + 18 * U, tx = Rtl ? ix - 8 * U - ut.Width : ix + ui.Width + 8 * U;
            dc.DrawText(ui, new Point(ix, ub.Center.Y - ui.Height / 2)); dc.DrawText(ut, new Point(tx, ub.Center.Y - ut.Height / 2));
            Hit(ub, HitKind.Top, TopUpdate); Spot(ub, Zone.Top, TopUpdate, 20 * U);
            if (TopOn(TopUpdate)) Tip(dc, Lang.Tr("نسخة جديدة من Oasis Play: شوف الجديد وحدّث", "A new Oasis Play: see what's new and update"), ub, false);
        }

        if (PlayerName != "" && Compact)
        {
            // just the player's picture, round
            var pb = E(x, 23, 54, 54); x += 54 + 22;
            dc.DrawEllipse(Br(Th.Selected), new Pen(Br(A(Th.Text, 0.12)), 1), pb.Center, 27 * U, 27 * U);
            IconAt(dc, "\uf007", 18 * U, Th.SelectedText, pb.Center);
            Hit(pb, HitKind.Top, TopPlayers); Spot(pb, Zone.Top, TopPlayers, 27 * U);
            if (TopOn(TopPlayers)) Tip(dc, PlayerName, pb, false);
        }
        if (SettingsOn && Compact) return;
        if (Query == null && Compact)
        {
            // the search: a round button (the box opens in its place when typing)
            var qb = E(x, 23, 54, 54);
            dc.DrawEllipse(Br(A(Th.Text, 0.06)), new Pen(Br(A(Th.Text, 0.12)), 1), qb.Center, 27 * U, 27 * U);
            IconAt(dc, "\uf002", 17 * U, Th.Text, qb.Center);
            Hit(qb, HitKind.Top, TopSearch); Spot(qb, Zone.Top, TopSearch, 27 * U);
            if (TopOn(TopSearch)) Tip(dc, Lang.Tr("ابحث عن لعبة أو جهاز", "Search a game or a system"), qb, false);
            return;
        }
        if (PlayerName != "" && !Compact)
        {
            var nt = T(PlayerName, Ds.Label * UT, Th.Text, 240 * U, 1, Medium); double pw = nt.Width / U + 80;
            var chip = E(x, 23, pw, 54);
            dc.DrawRectangle(Br(A(Th.Text, 0.06)), new Pen(Br(A(Th.Text, 0.12)), 1), chip, 27 * U, 27 * U);
            var av = new Rect(Rtl ? chip.Right - 47 * U : chip.X + 7 * U, chip.Y + 7 * U, 40 * U, 40 * U);
            dc.DrawEllipse(Br(Th.Selected), null, av.Center, 20 * U, 20 * U);
            IconAt(dc, "", 17 * U, Th.SelectedText, av.Center);
            dc.DrawText(nt, new Point(Rtl ? av.X - 12 * U - nt.Width : av.Right + 12 * U, chip.Center.Y - nt.Height / 2));
            Hit(chip, HitKind.Top, TopPlayers); Spot(chip, Zone.Top, TopPlayers, 27 * U);
        }
        double endUsed = x + 20 + (PlayerName != "" && !Compact ? T(PlayerName, Ds.Label * UT, Th.Text, 240 * U, 1, Medium).Width / U + 80 : 0);
        if (SettingsOn) return;

        // the search box, in the middle
        // (between the two sides: the middle of the screen when there is room, narrower on a narrow screen, never over them)
        double startEnd = LibData.KidsOnly ? 300 : 640, room = W / U - startEnd - endUsed, sw = Math.Min(580, room - 40);
        if (sw < 180) return;
        double sx = Math.Clamp(W / U / 2 - sw / 2, startEnd + 20, W / U - endUsed - 20 - sw);
        bool on = Query != null; var sb = S(sx, 22, sw, 56);
        dc.DrawRectangle(Br(A(Th.Text, on ? 0.1 : 0.06)), new Pen(Br(on ? Th.Selected : A(Th.Text, 0.12)), on ? 2 * U : 1), sb, 28 * U, 28 * U);
        IconAt(dc, "", 19 * U, Th.Text2, new Point(Rtl ? sb.Right - 34 * U : sb.X + 34 * U, sb.Center.Y));
        var q = on && Query != "" ? T(Query! + "|", Ds.Label * UT, Th.Text, (sw - 110) * U, 1, Medium)
            : T(on ? Lang.Tr("اكتب اسم اللعبة أو الجهاز...", "Type a game or a system...") + "|" : Lang.Tr("ابحث عن لعبة أو جهاز...", "Search a game or a system..."), Ds.Label * UT, A(Th.Text, 0.5), (sw - 110) * U, 1);
        dc.DrawText(q, new Point(Rtl ? sb.Right - 62 * U - q.Width : sb.X + 62 * U, sb.Center.Y - q.Height / 2));
        if (KeyMode && !on && sw > 420) { var k = T("Ctrl+F", Ds.Caption * UT, A(Th.Text, 0.45), 0, 1, Medium); dc.DrawText(k, new Point(Rtl ? sb.X + 22 * U : sb.Right - 22 * U - k.Width, sb.Center.Y - k.Height / 2)); }
        Hit(sb, HitKind.Top, TopSearch); Spot(sb, Zone.Top, TopSearch, 28 * U);

    }

    /// a notice from the start's jobs (LibraryJobs.cs): a pill under the chips, in the middle; a warning has its own colour, one with
    /// something to do is in the top row for the arrows too
    void NoteBar(DrawingContext dc)
    {
        if (StartNote == null) return;
        var c = StartNoteWarn ? Color.Parse(Th.Id.EndsWith("-light") ? "#B4471B" : "#FF8A65") : Th.Selected;
        var t = T(StartNote, Ds.Body * UT, Th.Text, W * 0.62, 1, Medium); var ic = Icon(StartNoteWarn ? "" : "", 18 * U, c);
        double h = 48 * U, w = t.Width + ic.Width + 60 * U;
        var box = new Rect(W / 2 - w / 2, 196 * U, w, h);   // (under the chips, over the row: the game's story is at the bottom)
        bool on = TopOn(TopNote);
        dc.DrawRectangle(Br(A(Th.HelpBar, 0.96)), new Pen(Br(on ? Th.Selected : A(c, 0.7)), on ? 2.5 * U : 1.2 * U), box, h / 2, h / 2);
        double ix = Rtl ? box.Right - 22 * U - ic.Width : box.X + 22 * U, tx = Rtl ? ix - 12 * U - t.Width : ix + ic.Width + 12 * U;
        dc.DrawText(ic, new Point(ix, box.Center.Y - ic.Height / 2)); dc.DrawText(t, new Point(tx, box.Center.Y - t.Height / 2));
        Hit(box, HitKind.Top, TopNote); if (StartNoteAction) Spot(box, Zone.Top, TopNote, h / 2);
    }

    /// an icon and a word, centred together in a box
    void Labelled(DrawingContext dc, string glyph, string word, Rect box, Color c, Typeface face)
    {
        var t = T(word, Ds.Tab * UT, c, 0, 1, face); var i = Icon(glyph, 18 * U, c); double gap = 10 * U, w = t.Width + gap + i.Width;
        double x0 = box.Center.X - w / 2;
        double ix = Rtl ? x0 + w - i.Width : x0, tx = Rtl ? x0 : x0 + i.Width + gap;
        Mark(dc, glyph, i, 18 * U, c, new Point(ix, box.Center.Y - i.Height / 2)); dc.DrawText(t, new Point(tx, box.Center.Y - t.Height / 2));
    }

    /// a small dark label over (or under) a button: what it does
    void Tip(DrawingContext dc, string text, Rect over, bool above = true)
    {
        var t = T(text, Ds.Small * UT, Colors.White, 0, 1, Medium); double pw = t.Width + 28 * U, ph = 38 * U;
        double px = Math.Clamp(over.Center.X - pw / 2, 8 * U, W - pw - 8 * U);
        var r = new Rect(px, above ? over.Y - ph - 10 * U : over.Bottom + 10 * U, pw, ph);
        dc.DrawRectangle(Br(Color.FromArgb(235, 20, 18, 16)), new Pen(Br(A(Colors.White, 0.12)), 1), r, 10 * U, 10 * U);
        dc.DrawText(t, new Point(r.X + 14 * U, r.Center.Y - t.Height / 2));
    }

    /// the lists as chips in one band under the top bar: name or logo and how many; the open one in sand, kept in sight
    readonly Dictionary<int, FormattedText> chipIcons = new(); readonly Dictionary<int, string> chipGlyphs = new();
    void Chips(DrawingContext dc)
    {
        double y = 122, h = 54, gap = 6, pad = 20, logoW = 100, logoH = 24, band = 8;
        var items = new List<(int i, double w, FormattedText count, FormattedText? name, string? logo)>();
        for (int i = 0; i < Systems.Count; i++)
        {
            var s = Systems[i]; if (s.Tile || s.Name == "bench") continue;
            bool sel = i == Sys && Found == null;
            var logo = Th.Picture("logos/" + s.Name + ".png");
            var name = logo == null ? T(s.Name == "multiplayer" ? Lang.Tr("جماعية", "Multiplayer") : s.FullName, Ds.Label * UT, sel ? Th.SelectedText : Th.Text2, 260 * U, 1, Medium) : null;   // (the others in the second text colour, as the mockup)
            var glyph = s.Name switch { LibData.All => "\uf11b", LibData.Fav => "\uf005", LibData.Recent => "\uf017", "multiplayer" => "\uf0c0", _ => null };
            var count = T(s.Games.Count.ToString(), Ds.Caption * UT, sel ? A(Th.SelectedText, 0.75) : Th.Text2, 0, 1, Medium);
            var gi = glyph != null && name != null ? Icon(glyph, 17 * U, sel ? Th.SelectedText : Th.Text2) : null;
            if (gi != null) { chipIcons[i] = gi; chipGlyphs[i] = glyph!; } else chipIcons.Remove(i);
            double w = pad * 2 + (name != null ? name.Width / U : logoW) + 10 + count.Width / U + (gi != null ? gi.Width / U + 10 : 0);
            items.Add((i, w, count, name, logo));
        }
        double room = W / U - 72, total = items.Sum(it => it.w + gap) - gap + band * 2, selAt = 0, run = 0, before = 0;
        foreach (var it in items) { if (it.i == Sys) { selAt = run; break; } before = it.w + gap; run += it.w + gap; }
        bool fits = total <= room;
        var bandBox = fits ? S((W / U - total) / 2, y - band, total, h + band * 2) : S(36, y - band, room, h + band * 2);
        dc.DrawRectangle(Br(A(Th.Text, 0.05)), new Pen(Br(A(Th.Text, 0.09)), 1), bandBox, (h / 2 + band) * U, (h / 2 + band) * U);
        double x = fits ? (W / U - total) / 2 + band : 36 + band - Math.Clamp(selAt - before - 20, 0, total - room);
        using (dc.PushClip(new RoundedRect(bandBox, (h / 2 + band) * U)))
            foreach (var (i, w, count, name, logo) in items)
            {
                if (x > W / U) break;
                var box = S(x, y, w, h); bool sel = i == Sys && Found == null; x += w + gap;
                if (box.Right < 0 || box.X > W) continue;
                if (sel) dc.DrawRectangle(Br(Th.Selected), null, box, h / 2 * U, h / 2 * U);
                Hit(box, HitKind.Chip, i); Spot(box, Zone.Chips, i, h / 2 * U);
                double iw = chipIcons.TryGetValue(i, out var gi) ? gi.Width + 10 * U : 0;
                if (gi != null) Mark(dc, chipGlyphs[i], gi, 17 * U, sel ? Th.SelectedText : Th.Text2, new Point(Rtl ? box.Right - pad * U - gi.Width : box.X + pad * U, box.Center.Y - gi.Height / 2));
                double cw = name != null ? name.Width : logoW * U;
                double lx = Rtl ? box.Right - pad * U - iw - cw : box.X + pad * U + iw;   // (in Arabic the icon and name first from the right, the count after them)
                if (name != null) dc.DrawText(name, new Point(lx, box.Center.Y - name.Height / 2));
                else if (Images.Get(logo, (int)(logoW * U * Px)) is { } lb)
                {
                    // every logo the same area (a wide one is not tiny, a square one not huge); on the sand in the dark text colour
                    double k = lb.Size.Width / lb.Size.Height, lh = Math.Clamp(Math.Sqrt(1500 / k), 14, logoH) * U, lw = Math.Min(lh * k, cw); lh = lw / k;
                    var r = new Rect(lx + (cw - lw) / 2, box.Center.Y - lh / 2, lw, lh);
                    if (sel) { if (Tinted(logo!, lb, Th.SelectedText) is { } tb) dc.DrawImage(tb, new Rect(tb.Size), r); }   // (an opacity mask drew nothing on some graphics cards: a dark copy instead)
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
