// The games screen's other views (the full-screen mockups fs.py: «صف / شبكة / منصة / رفوف / عجلة»; R3, the top bar's selector or
// Settings > Look «طريقة العرض» go through them, remembered in the user's state folder):
//   row      the games in a row of covers (LibraryRow.cs)
//   grid     the games as covers in rows, the chosen one's picture, words and Play in a panel at the end side (the mockup 2-grid)
//   stage    the systems first: a strip of tiles, the chosen one's story and its games (Systems.cs)
//   shelves  the systems first: big glass tiles in rows, each with its white logo and "year · N games", the chosen one in the sand ring
//   wheel    the systems first: their logos down the start side, the chosen one big in the middle of it, its story beside it and
//            pictures of its games (last played first) at the end side
// Every size is on the one scale (Design.cs); left is left on the screen in both languages; a click chooses, a click on the chosen one opens.
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    /// how many covers a row of the grid has, and how many tiles a row of the shelves (as drawn last: the arrows go by them)
    public int GridCols = 5, ShelfCols = 5;
    public double GridShape = 0.75;   // the grid's cells: width / height (the list's usual cover shape, GamesGrid)
    bool gridWide; double gridScroll, shelfScroll, shelfRow, shelfAt; int shelfCols; bool shelfMoving;

    // ================= grid: the games as covers in rows
    void GamesGrid(DrawingContext dc)
    {
        var s = Cur!; var games = List; var game = CurGame!; DrewSettled = Settled;
        Backdrop(dc, Th.GamesBackground, Math.Max(Th.GamesDim, 0.35));
        TopBar(dc); Chips(dc);
        double cw = W / U, ch = H / U, top = ChipsY + Ds.TopPillH + 6 + 30, bottom = ch - Ds.HintBarH - 24, m = 40;
        double detW = Math.Clamp(cw * 0.27, 420, 560), gapX = 22, gapY = 24;

        // ---- the panel at the end side: the chosen one's picture, its name and system, the facts, the story, Play
        var det = E(m, top, detW, bottom - top);
        dc.DrawRectangle(Br(A(Th.Background, Day ? 0.7 : 0.62)), Ds.Pen(Br(A(Th.Text, 0.08)), Math.Max(1, U)), det, Ds.RBox * U, Ds.RBox * U);
        var inner = det.Deflate(Ds.S5 * U); double y = inner.Y;
        // (the picture at its own shape, 4:3 for most consoles, 16:9 for the wide ones and when the panel is short)
        var main = game.Shot ?? game.Title; if (main != null && Images.Get(main, (int)(inner.Width * Px)) is { } mb) gridWide = mb.Size.Width / mb.Size.Height > 1.55;
        var shotR = new Rect(inner.X, y, inner.Width, inner.Width * (gridWide || inner.Height < 700 * U ? 9.0 / 16 : 3.0 / 4));
        if ((game.Shot ?? game.Title ?? game.Cover) is { } pic) { using (dc.PushClip(new RoundedRect(shotR, Ds.RCard * U))) Faded(dc, "grid " + s.Name, pic, shotR, fill: true); }
        else dc.DrawRectangle(Br(A(Th.Text, 0.06)), null, shotR, Ds.RCard * U, Ds.RCard * U);
        double clipOn = 0; using (dc.PushClip(new RoundedRect(shotR, Ds.RCard * U))) clipOn = GameVideo(dc, game, shotR);   // (LibraryVideo.cs)
        // (as the mockup: the cover on the picture's bottom corner at the start side, when the picture is another one; wholly INSIDE the
        // picture: it hung under it before and the game's name, under the picture at the same side, was written over it)
        double picBottom = shotR.Bottom;
        if (game.Cover is { } gc && (game.Shot ?? game.Title) != null && clipOn < 1)   // (it goes away while a video plays: it covered a corner of it)
        {
            using var going = clipOn > 0 ? dc.PushOpacity(1 - clipOn) : default(DrawingContext.PushedState?);
            double inset = 12 * U, cvh = shotR.Width * 0.34, cvw = cvh * 0.75;
            var cvr = new Rect(Rtl ? shotR.Right - inset - cvw : shotR.X + inset, shotR.Bottom - inset - cvh, cvw, cvh);
            dc.DrawRectangle(Br(Color.FromArgb(110, 0, 0, 0)), null, cvr.Translate(new Vector(0, 4 * U)).Inflate(2 * U), 9 * U, 9 * U);
            Picture(dc, gc, cvr, fill: true, corner: 8 * U, at: cvw, placeholder: A(Th.Text, 0.07));
            dc.DrawRectangle(null, Ds.Pen(Br(A(Colors.White, 0.22)), Math.Max(1, U)), cvr, 8 * U, 8 * U);
            picBottom = Math.Max(picBottom, cvr.Bottom);
        }
        // the name and the system in their own room under the picture block: never over a picture; two lines at most, then "…"
        y = picBottom + Ds.S5 * U;
        double titleSize = Ds.BoxTitle * 1.2 * UT;
        y += Para(dc, Named(game), titleSize, Th.Text, new Rect(inner.X, y, inner.Width, 0), 2, Bold, titleSize * 1.22) + 4 * U;
        y += Line(dc, WithWords((game.Group ?? game.From ?? s).FullName, game), Ds.Button * UT, AccText, new Rect(inner.X, y, inner.Width, 28 * U), Medium) + Ds.S4 * U;
        // the facts as small chips (year, kind, players, the maker), as the mockup; they wrap
        var chips = new[] { game.Year, GenreText(game.Genre), PlayersText(game.Players), game.Developer }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        if (chips.Count > 0)
        {
            double chH = 34 * U, cx = 0, cyy = y, gap = 8 * U;
            foreach (var c in chips)
            {
                var ct = T(c, Ds.Small * UT, Th.Text2, inner.Width * 0.9, 1, Medium); double cwid = ct.Width + 28 * U;
                if (cx > 0 && cx + cwid > inner.Width) { cx = 0; cyy += chH + gap; }
                if (cyy + chH > inner.Bottom - (Ds.PlayH + 12) * U) break;   // (a big size: no chip behind Play)
                var cr = new Rect(Rtl ? inner.Right - cx - cwid : inner.X + cx, cyy, cwid, chH);
                dc.DrawRectangle(Br(A(Th.Text, Day ? 0.06 : 0.05)), Ds.Pen(Br(A(Th.Text, 0.12)), Math.Max(1, U)), cr, chH / 2, chH / 2);
                Text(dc, ct, cr, 1, true); cx += cwid + gap;
            }
            y = cyy + chH + Ds.S5 * U;
        }
        double playTop = inner.Bottom - Ds.PlayH * U;
        // last played and how many times, as two small boxes above Play (the mockup's info boxes)
        {
            double bh = 84 * U, bw = (inner.Width - 12 * U) / 2, by = playTop - Ds.S5 * U - bh;
            string last = game.LastPlayed is { Length: >= 8 } lp && DateTime.TryParseExact(lp[..8], "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var ld)
                ? ((DateTime.Today - ld.Date).TotalDays switch { 0 => Lang.Tr("اليوم", "Today"), 1 => Lang.Tr("أمس", "Yesterday"), 2 => Lang.Tr("قبل يومين", "2 days ago"), var dd and <= 10 => Lang.Tr($"قبل {dd:0} أيام", $"{dd:0} days ago"), var dd and < 30 => Lang.Tr($"قبل {dd:0} يوم", $"{dd:0} days ago"), _ => ld.ToString("d/M/yyyy", System.Globalization.CultureInfo.InvariantCulture) })
                : Lang.Tr("ما لعبتها", "Not yet");
            string times = game.PlayCount > 0 ? (game.PlayCount == 1 ? Lang.Tr("مرة وحدة", "Once") : game.PlayCount == 2 ? Lang.Tr("مرتين", "Twice") : Lang.Tr($"{game.PlayCount} مرات", $"{game.PlayCount} times")) : "—";
            if (by > y + 40 * U)
            {
                int k = 0;
                foreach (var (lab, val) in new[] { (Lang.Tr("آخر مرة", "Last played"), last), (Lang.Tr("مرات اللعب", "Times played"), times) })
                {
                    var br = new Rect(Rtl ? inner.Right - (k + 1) * bw - k * 12 * U : inner.X + k * (bw + 12 * U), by, bw, bh); k++;
                    dc.DrawRectangle(Br(A(Th.Text, Day ? 0.05 : 0.04)), Ds.Pen(Br(A(Th.Text, 0.10)), Math.Max(1, U)), br, Ds.RCard * U, Ds.RCard * U);
                    var lt = T(lab, Ds.Caption * UT, Th.Text2, bw - 32 * U, 1, Medium); var vt = T(val, Ds.Button * 1.1 * UT, Th.Text, bw - 32 * U, 1, Bold);
                    double tx = Rtl ? br.Right - 16 * U : br.X + 16 * U;
                    dc.DrawText(lt, new Point(Rtl ? tx - lt.Width : tx, br.Y + 14 * U)); dc.DrawText(vt, new Point(Rtl ? tx - vt.Width : tx, br.Y + 14 * U + lt.Height + 6 * U));
                }
                playTop = by;   // (the story ends above the boxes)
            }
        }
        int lines = (int)((playTop - Ds.S5 * U - y) / (Ds.Body * UT * 1.6));
        // (the story whole when it fits; else cut at a word with "…" and drawn uncut: the text's own cut dropped a middle line of an
        // Arabic story, its first line ending in "…" and the last one after it)
        if (game.Desc != "" && lines > 0) y += Para(dc, Fit(game.Desc, Ds.Body * UT, inner.Width, Math.Min(lines, 8), Ds.Body * UT * 1.6), Ds.Body * UT, A(Th.Text, 0.75), new Rect(inner.X, y, inner.Width, 0), 0, Regular, Ds.Body * UT * 1.6);
        // room left under a short story: the game's title screen (it was an empty half of the panel)
        double left = playTop - 2 * Ds.S5 * U - y;
        if (left > 130 * U && game.Shot != null && game.Title is { } title && title != game.Shot)
        {
            double th2 = Math.Min(left, inner.Width * (gridWide ? 9.0 / 16 : 3.0 / 4)), tw2 = Math.Min(inner.Width, th2 * (gridWide ? 16.0 / 9 : 4.0 / 3));
            var tr = new Rect(inner.Center.X - tw2 / 2, playTop - Ds.S5 * U - left / 2 - th2 / 2, tw2, th2);
            using (dc.PushClip(new RoundedRect(tr, Ds.RCard * U))) { dc.DrawRectangle(Br(A(Th.Text, 0.05)), null, tr); Faded(dc, "grid title " + s.Name, title, tr, fill: true); }
        }
        // Play, Settings (the game's page) and the favourite star, as the row's buttons: with only Play here, a mouse had no way to the
        // game's settings (a click on the chosen cover plays it). Settings always there, so Play keeps its size from game to game
        double bh2 = Ds.PlayH * U, bg = 10 * U; double SetW(string w) => T(w, Ds.Button * UT, Th.Text, 0, 1, Medium).Width + (Ds.IconM + Ds.S3) * U + 40 * U;
        string setWord = Lang.Tr("إعدادات اللعبة", "Game settings"); if (SetW(setWord) > inner.Width * 0.44) setWord = Lang.Tr("إعدادات", "Settings"); double setW = Math.Min(inner.Width * 0.44, SetW(setWord));
        double playW = inner.Width - setW - bh2 - 2 * bg, bTop = inner.Bottom - bh2;
        Rect Btn(double from, double w) => new(Rtl ? inner.Right - from - w : inner.X + from, bTop, w, bh2);
        void GridBtn(Rect r, string glyph, string word, int code, bool main = false)
        {
            bool on = Area == Zone.Buttons && AreaCode == code;
            if (word != "") PillButton(dc, r, glyph, word, main, on);
            else
            {
                dc.DrawEllipse(Br(A(Th.Text, on || Hover == code ? 0.12 : 0.06)), Ds.Pen(Br(A(Th.Text, 0.16)), Math.Max(1, U)), r.Center, r.Width / 2, r.Height / 2);
                IconAt(dc, glyph, Ds.IconM * U, game.Favorite ? Color.Parse("#FFD166") : Th.Text, r.Center, game.Favorite);
            }
            if (Hover == code && !on) Ring(dc, r, r.Height / 2, Ds.RingHover);
            Hit(r, HitKind.Button, code); Spot(r, Zone.Buttons, code, r.Height / 2);
        }
        GridBtn(Btn(0, playW), "\uf04b", Lang.Tr("العب", "Play"), Pads.South, true);
        GridBtn(Btn(playW + bg, setW), "\uf1de", setWord, RowSettings);
        GridBtn(Btn(playW + setW + 2 * bg, bh2), "\uf005", "", Pads.North);

        // ---- the covers: as many in a row as fit at about 190 wide, the chosen one's row kept in sight
        double areaW = cw - 2 * m - detW - 32, ax = m;
        var head = T(Place(s), Ds.BoxTitle * UT, Th.Text, areaW * U * 0.7, 1, Bold);
        Text(dc, head, S(ax, top - 4, areaW, 34));
        var cnt = T(LibData.Count(games.Count), Ds.Small * UT, Th.Text2, 0, 1, Medium);
        dc.DrawText(cnt, new Point(Rtl ? S(ax, 0, areaW, 0).X : S(ax, 0, areaW, 0).Right - cnt.Width, (top - 4) * U + (head.Height - cnt.Height) / 2));
        double gTop = top + 48;
        // the covers' size (CoverSize, a step of CoverWidths). While it changes (Ds.MsUi, eased) the grid zooms about the chosen cover:
        // the old layout grows / shrinks to the new size and fades out, the new one comes from the old size and fades in, the chosen cover
        // gliding from its old place to its new one (covers sliding one by one to new rows crossed over each other). Its row in sight in both
        // (GamePos counts rows in the grid, GameTarget: a new count in a row (the first frame, another size, another window) puts it on
        // the chosen game's row at once, never a glide from a row of the old count)
        // the covers at their own shapes: the cells take the list's usual shape when its covers are wide or square (Super Nintendo,
        // Nintendo 64, Japanese boxes: known only once read, 3:4 until then), and each cover is drawn whole inside its cell
        {
            var known = new List<double>(); int seen = 0;
            foreach (var g0 in games) { if (++seen > 60) break; if ((g0.Cover ?? g0.Shot) is { } f0 && shapes.TryGetValue(f0, out var k0)) known.Add(k0); }
            known.Sort(); double mid = known.Count >= 3 ? known[known.Count / 2] : 0.75;
            GridShape = mid > 0.95 ? Math.Min(mid, 1.45) : 0.75;
        }
        int colsWas = GridCols; GridCols = GridGeo(CoverSize, areaW, gapX, gapY, bottom - gTop, games.Count, 0).cols;
        if (GridCols != colsWas) GamePos = GameTarget();
        var now = GridGeo(CoverSize, areaW, gapX, gapY, bottom - gTop, games.Count, GamePos);
        double mk = Ds.MotionNow ? Ds.Ease((DateTime.Now - coverAt).TotalMilliseconds / Ds.MsUi) : 1;
        var was = mk < 1 ? GridGeo(coverFrom, areaW, gapX, gapY, bottom - gTop, games.Count, -1) : now;
        if (mk < 1) MoreFrames = true;
        { int rowsAll = (games.Count + GridCols - 1) / GridCols; double fitRows = (bottom - gTop) / now.pitch; rowAbove = (int)Math.Max(0, Math.Floor((fitRows - 1) / 2)); rowsEnd = (int)Math.Max(0, Math.Ceiling(rowsAll - fitRows + 0.15 - 0.001)); }   // (as GridGeo: how far the wheel goes)
        gridScroll = now.scroll;
        Rect At(in GridLayout l, int i) => S(ax + i % l.cols * (l.tw + gapX), gTop + (i / l.cols - l.scroll) * l.pitch, l.tw, l.th);
        var clip = S(ax - 12, gTop - 12, areaW + 24, bottom - gTop + 12);
        using (dc.PushClip(clip))
        {
            if (mk >= 1) Covers(now, 1, null, true);
            else
            {
                int gi = Math.Clamp(Game, 0, games.Count - 1);
                Point c0 = At(was, gi).Center, c1 = At(now, gi).Center, cm = new(c0.X + (c1.X - c0.X) * mk, c0.Y + (c1.Y - c0.Y) * mk);
                double f = now.tw / was.tw, so = 1 + (f - 1) * mk, sn = 1 / f + (1 - 1 / f) * mk;
                Matrix Zoom(Point from, double sc) => Matrix.CreateTranslation(-from.X, -from.Y) * Matrix.CreateScale(sc, sc) * Matrix.CreateTranslation(cm.X, cm.Y);
                // (the new one over the old: the old stays whole for the first half and goes in the second, so the two are never both faint)
                Covers(was, Math.Clamp((1 - mk) / 0.5, 0, 1), Zoom(c0, so), false);
                Covers(now, Math.Clamp(mk / 0.6, 0, 1), Zoom(c1, sn), true);
            }
        }
        // the covers of one layout, at a strength and moved by m (the zoom); hits: where they are clicked (the new layout's places)
        void Covers(in GridLayout l, double op, Matrix? m, bool hits)
        {
            if (hits) for (int i = l.first; i <= l.last && i < games.Count; i++) { var fin = At(l, i); if (fin.Bottom > clip.Y && fin.Y < clip.Bottom) Hit(fin, HitKind.Game, i); }
            if (op <= 0.01) return;
            using var _o = op < 1 ? dc.PushOpacity(op) : default(DrawingContext.PushedState?);
            using var _m = m is { } mm ? dc.PushTransform(mm) : default(DrawingContext.PushedState?);
            bool small = l.tw < 170, tiny = l.tw < 135;
            double nameSize = (small ? Ds.Small : Ds.Button) * UT, rc = (small ? Ds.RCard * 0.75 : Ds.RCard) * U;
            for (int i = l.first; i <= l.last && i < games.Count; i++)
            {
                var g = games[i]; bool sel = i == Game; var cell = At(l, i); var box = cell;
                if ((g.Cover ?? g.Shot) != null)   // (its own shape, whole, standing on the cell's bottom so the names stay in a line)
                { double k = Shape(g), w = Math.Min(cell.Width, cell.Height * k), h = w / k; box = new Rect(cell.X + (cell.Width - w) / 2, cell.Bottom - h, w, h); }
                dc.DrawRectangle(Br(Color.FromArgb(80, 0, 0, 0)), null, box.Translate(new Vector(0, (small ? 5 : 8) * U)).Inflate(2 * U), rc, rc);
                if ((g.Cover ?? g.Shot ?? g.Title) is { } cv) Picture(dc, cv, box, fill: true, corner: rc, at: l.tw * U, placeholder: A(Th.Text, 0.07));
                else { dc.DrawRectangle(Br(A(Th.Text, 0.07)), null, box, rc, rc); Text(dc, T(Named(g), (small ? Ds.Caption : Ds.Button) * UT, Th.Text, box.Width * 0.85, 4, Medium, TextAlignment.Center), box, 1, true); }
                var dev = Badged(s) ? g.Group ?? g.From : null; bool badge = dev != null && !small; double sr = (small ? 10 : 13) * U;
                Mark(dc, g, box, rc, badge ? 24 * U : 0, g.Favorite ? sr * 3 : 0);
                if (Over(HitKind.Game, i)) Soft(dc, box, rc); if (sel) Ring(dc, box, rc);
                if (g.Favorite) { Star(dc, new Point(Rtl ? box.X + sr * 1.7 : box.Right - sr * 1.7, box.Bottom - sr * 1.7), sr); }
                // a list of many devices (Favorites, All, Recent …): the device's logo badge on the cover's bottom edge, as on the row (the
                // name pushed below it); small covers keep the device's name in words under the game's
                if (badge) Badge(dc, dev!, box, sel);
                double ny = box.Bottom + (badge ? 26 : small ? 7 : 10) * U;
                var nm = T(Named(g), nameSize, sel ? AccText : Th.Text, cell.Width, 1, Bold);
                Text(dc, nm, new Rect(cell.X, ny, cell.Width, nm.Height));
                var sub = badge ? g.Year : dev != null ? dev.FullName : g.Year;
                if (Below(g)) MarkBelow(dc, g, cell.Center.X, ny + nm.Height + 1 * U, cell.Width, Ds.Caption * UT, badge || tiny ? "" : dev?.FullName ?? "", true);
                else if (sub != "" && !tiny) Text(dc, T(sub, Ds.Caption * UT, Th.Text2, cell.Width, 1, Medium), new Rect(cell.X, ny + nm.Height + 2 * U, cell.Width, 20 * U));
            }
        }
        FocusRing(dc);
    }

    /// a paragraph broken into lines here, word by word (one line measured at a time), at most this many lines, the last one ending in
    /// "…" when the rest does not fit. (The text's own wrapping of an Arabic story at this width lost words: the first line ran past the
    /// edge and was cut with "…" and the middle of the story was gone, "باز يطير ... جامع ألعاب…" then the last line)
    string Fit(string s, double size, double w, int lines, double lineH)
    {
        var rows = new List<string> { "" }; bool cut = false;
        foreach (var word in s.Replace('\n', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string more = rows[^1] == "" ? word : rows[^1] + " " + word;
            if (rows[^1] == "" || T(more, size, Th.Text, 0, 1, Regular).Width <= w * 0.98) { rows[^1] = more; continue; }
            if (rows.Count == lines) { cut = true; break; }
            rows.Add(word);
        }
        if (cut)
        {
            string last = rows[^1];
            while (last.Contains(' ') && T(last + "…", size, Th.Text, 0, 1, Regular).Width > w * 0.98) last = last[..last.LastIndexOf(' ')];
            rows[^1] = last.TrimEnd('،', ',', '.', ' ') + "…";
        }
        return string.Join('\n', rows);
    }

    // ---------------- the grid's cover size: five steps, the middle one as before 0.27.1 (about 190 wide: 9 in a row on a 1920 desk)
    /// the covers' width (design px) of each step; the row's count follows from the room (2 to 12 in a row)
    public static readonly double[] CoverWidths = { 120, 150, 190, 260, 380 };
    public const int CoverDefault = 2;
    public static string CoverName(int k) => k switch
    {
        0 => Lang.Tr("صغير جداً", "Very small"), 1 => Lang.Tr("صغير", "Small"), 3 => Lang.Tr("كبير", "Large"), 4 => Lang.Tr("كبير جداً", "Very large"), _ => Lang.Tr("متوسط", "Medium"),
    };
    /// the step shown, the one before it and when it changed (the covers slide from one to the other)
    public int CoverSize = CoverDefault; int coverFrom = CoverDefault; DateTime coverAt = DateTime.MinValue;
    /// another size (clamped); false when it is already the smallest / the biggest
    public bool SetCover(int k)
    {
        k = Math.Clamp(k, 0, CoverWidths.Length - 1); if (k == CoverSize) return false;
        coverFrom = CoverSize; CoverSize = k; coverAt = DateTime.Now; InvalidateVisual(); return true;
    }
    readonly record struct GridLayout(int cols, double tw, double th, double pitch, double scroll, int first, int last);
    /// the grid at a size step: how many in a row, a cover's width and height, a row's pitch, the first row drawn (the chosen one's row in
    /// the middle when it can be) and the first / last game on the screen. A cover never taller than the room (a small window, the biggest
    /// step: one row still shows whole)
    /// rowPos: the row in sight (GamePos, gliding); -1: the chosen game's own row in this layout (the size before, while it zooms)
    /// the room of the names under the covers (very small ones have one line: two where the words stand under the name. There the console's
    /// badge, which moves the name down, needs its own room too: the next row's cover stood on the words)
    double NameH(double tw) => tw < 135 && CoverMarks.UnderName ? 52 : tw < 170 ? 40 : CoverMarks.UnderName && Badged(Cur) ? 66 : 50;
    GridLayout GridGeo(int step, double areaW, double gapX, double gapY, double room, int count, double rowPos)
    {
        double want = CoverWidths[Math.Clamp(step, 0, CoverWidths.Length - 1)];
        double nameH = NameH(want), maxTw = Math.Max(90, (room - nameH - gapY - 8) * GridShape);
        want = Math.Min(want, maxTw);
        int cols = Math.Clamp((int)((areaW + gapX) / (want + gapX)), 2, 12);
        double tw = (areaW - (cols - 1) * gapX) / cols;
        if (tw > maxTw && cols < 12) { cols = Math.Clamp((int)Math.Ceiling((areaW + gapX) / (maxTw + gapX)), 2, 12); tw = (areaW - (cols - 1) * gapX) / cols; }
        double th = tw / GridShape, pitch = th + NameH(tw) + gapY;
        int rows = (count + cols - 1) / cols; double fit = room / pitch;
        if (rowPos < 0) rowPos = Math.Clamp(Game, 0, Math.Max(0, count - 1)) / cols;
        // whole rows above the chosen one (none when fewer than three fit: the chosen row on top), so at rest the first row in sight
        // always starts whole at the top: no strip of the row above (its covers' bottoms and names over the covers), the part row only
        // at the bottom. The end: the last row whole, on a whole row too
        double above = Math.Max(0, Math.Floor((fit - 1) / 2)), end = Math.Max(0, Math.Ceiling(rows - fit + 0.15 - 0.001));
        double scroll = Math.Clamp(rowPos - above, 0, end);
        int r0 = Math.Max(0, (int)Math.Floor(scroll)), r1 = Math.Min(rows - 1, (int)Math.Ceiling(scroll + fit));
        return new GridLayout(cols, tw, th, pitch, scroll, r0 * cols, Math.Min(count - 1, r1 * cols + cols - 1));
    }

    // ================= shelves: the systems as big glass tiles in rows
    void SystemsShelves(DrawingContext dc)
    {
        var cur = Cur!; int n = Systems.Count; double cw = W / U, ch = H / U;
        Backdrop(dc, SysBackground, Math.Max(Th.SystemsDim, 0.45));
        TopBar(dc);
        double m = Math.Max(Ds.Margin, 60), top = Ds.TopBarH + 50, bottom = ch - Ds.HintBarH - 30, gap = 26;
        // as many in a row as makes the tiles the biggest with every row in sight; too many systems for that: 300 wide, as many whole rows
        // as the screen has room for
        double roomH = bottom - top; double Tw(int c) => (cw - 2 * m - (c - 1) * gap) / c; int cols = 0; double most = 0;
        for (int c = 3; c <= 9; c++)
        {
            double w = Tw(c), h = Math.Min(Math.Min(470, w * 1.1), (roomH - ((n + c - 1) / c - 1) * gap) / ((n + c - 1) / c));
            if (h >= Math.Max(220, w * 0.62) && w >= 230 && Math.Min(w, h / 0.85) is var size && size >= most) { most = size; cols = c; }
        }
        if (cols == 0) cols = Math.Clamp((int)((cw - 2 * m + gap) / (300 + gap)), 2, 8);
        ShelfCols = cols; double tw = Tw(cols); int rows = (n + cols - 1) / cols;
        double th = Math.Min(Math.Min(470, tw * 1.1), (roomH - (rows - 1) * gap) / rows);
        if (th < Math.Max(220, tw * 0.62) - 0.01) { int see = Math.Clamp((int)(roomH / (Math.Max(220, tw * 0.8) + gap)), 1, rows); th = Math.Min((roomH - (see - 1) * gap) / see, tw * 1.1); }
        double pitch = th + gap, fit = (bottom - top + gap) / pitch;
        // (all of them in the middle when they fit; else the chosen one's row kept in sight)
        double y0 = rows <= fit + 0.01 ? top + (bottom - top - rows * pitch + gap) / 2 * 0.6 : top;
        // (by the chosen one's ROW, gliding on its own: it went by SysPos / the row's count, so a step to the side moved the rows up or
        // down a part of a row; whole rows above it, as the grid, GridGeo)
        rowAbove = (int)Math.Max(0, Math.Floor((fit - 1) / 2)); rowsEnd = rows <= fit + 0.01 ? 0 : (int)Math.Max(0, Math.Ceiling(rows - fit + 0.1 - 0.001));
        double rowTo = HeldRow(Systems, Sys, cols) ?? Math.Clamp(Sys, 0, Math.Max(0, n - 1)) / cols, nowT = Environment.TickCount64;
        if (shelfCols != cols || !Ds.MotionNow) shelfRow = rowTo;
        else if (Math.Abs(shelfRow - rowTo) > 0.002) { shelfRow += (rowTo - shelfRow) * (1 - Math.Exp(-(shelfMoving ? Math.Clamp(nowT - shelfAt, 0, 50) : 16) / 1000 * 16)); MoreFrames = shelfMoving = true; }
        else { shelfRow = rowTo; shelfMoving = false; }
        shelfCols = cols; shelfAt = nowT;
        shelfScroll = rows <= fit + 0.01 ? 0 : Math.Clamp(shelfRow - Math.Max(0, Math.Floor((fit - 1) / 2)), 0, Math.Max(0, Math.Ceiling(rows - fit + 0.1 - 0.001)));
        using (dc.PushClip(new Rect(0, (top - 20) * U, W, (bottom - top + 44) * U)))
            for (int i = 0; i < n; i++)
            {
                int r = i / cols, c = i % cols; double yy = y0 + (r - shelfScroll) * pitch;
                if (yy + th < top - 40 || yy > bottom + 10) continue;
                bool sel = i == Sys && !MouseMode; var s = Systems[i];   // (the mouse: a click opens a tile, so none stays lit as chosen)
                var box = S(m + c * (tw + gap), yy, tw, th); double rc = 24 * U;
                if (sel) box = box.Inflate(new Thickness(tw * 0.02 * U, th * 0.02 * U));
                dc.DrawRectangle(Br(Day ? A(Colors.White, sel ? 0.75 : 0.5) : A(Colors.White, sel ? 0.09 : 0.04)), sel ? null : Ds.Pen(Br(A(Th.Text, Day ? 0.10 : 0.07)), Math.Max(1, U)), box, rc, rc);
                if (sel && Area != Zone.Top) Ring(dc, box, rc);   // (the arrows up in the top bar: its ring there, FocusRing)
                // the logo (a list: its icon and name) on top, how many games under it, and covers of its games standing on the tile's bottom,
                // the one played last bigger in the middle (the tiles were logos alone, his screens' weakest: 5 of 10)
                var pics = s.Tile ? new List<LibGame>() : TileGames(s); double headH = pics.Count > 0 ? box.Height * 0.27 : box.Height * 0.42, headY = box.Y + box.Height * (pics.Count > 0 ? 0.07 : 0.2);
                var lb = new Rect(box.X + box.Width * 0.17, headY, box.Width * 0.66, headH);
                if (SysGlyph(s) is { } glyph && Th.Picture("logos/" + s.Name + ".png") == null) { if (pics.Count > 0) ListHead(dc, s, glyph, lb, sel); else ListTile(dc, s, glyph, box, sel); }
                else SysLogo(dc, s, lb, pics.Count > 0 ? 6200 : 9000, sel);
                var sub = LibData.Real(s) ? Join("  ·  ", s.Year, LibData.Count(s.Games.Count)) : s.Tile ? "" : LibData.Count(s.Games.Count);
                if (LibData.Real(s) && Th.Picture("logos/" + s.Name + ".png") == null) sub = LibData.Count(s.Games.Count);
                var st = T(sub, Ds.Small * UT, sel ? Th.Text : Th.Text2, box.Width - 30 * U, 1, Medium);
                dc.DrawText(st, new Point(box.Center.X - st.Width / 2, pics.Count > 0 ? headY + headH + 2 * U : box.Y + box.Height * 0.72));
                if (pics.Count > 0) TileCovers(dc, pics, box, headY + headH + st.Height + 14 * U, rc, sel);
                Hit(box, HitKind.System, i); Soft(dc, box, rc, HitKind.System, i);
            }
        FocusRing(dc);   // (the top bar's ring when the arrows went up to it)
    }

    readonly Dictionary<LibSystem, (DateTime at, List<LibGame> l)> tileGames = new();
    /// the games on a system's tile (the ones with a cover first): asked once, and again after a while (a game played moves to the front)
    List<LibGame> TileGames(LibSystem s)
    {
        if (tileGames.TryGetValue(s, out var c) && (DateTime.Now - c.at).TotalSeconds < 20) return c.l;
        if (tileGames.Count > 60) tileGames.Clear();
        var l = BoxGames(s, 12).Where(g => g.Cover != null).Take(5).ToList(); if (l.Count == 0) l = s.Games.Where(g => g.Cover != null).Take(5).ToList();
        tileGames[s] = (DateTime.Now, l); return l;
    }
    /// covers standing on the bottom of a tile: the first in the middle, bigger, over one on each side, and two more in a wide tile
    void TileCovers(DrawingContext dc, List<LibGame> l, Rect box, double top, double corner, bool sel)
    {
        double room = box.Bottom - top, bigH = room * 1.04; if (room < 50 * U) return;
        using (dc.PushClip(new RoundedRect(box, corner)))
        using (sel ? default(DrawingContext.PushedState?) : dc.PushOpacity(0.86))
        {
            double Wide(LibGame g, double h) => h * Math.Min(1.25, Shape(g)); double mid = Wide(l[0], bigH), lowH = bigH * 0.8;
            for (int i = l.Count - 1; i >= 0; i--)
            {
                double h = i == 0 ? bigH : i < 3 ? lowH : bigH * 0.66, w = Wide(l[i], h), most = box.Width / 2 - w / 2 - 14 * U, side = Math.Min(most, mid / 2 + w * 0.40), r = 8 * U;
                if (i > 2) { double inner = Math.Min(box.Width / 2 - Wide(l[i - 2], lowH) / 2 - 14 * U, mid / 2 + Wide(l[i - 2], lowH) * 0.40) + Wide(l[i - 2], lowH) / 2; side = Math.Min(most, inner + w * 0.18); if (side + w / 2 - inner < w * 0.4) continue; }
                double x = box.Center.X + (i == 0 ? 0 : i % 2 == 1 ? -side : side);
                if (l.Count == 2) x = box.Center.X + (i == 0 ? -1 : 1) * w * 0.36;
                var b = new Rect(x - w / 2, box.Bottom + bigH * 0.06 - h, w, h);
                dc.DrawRectangle(Br(Color.FromArgb(100, 0, 0, 0)), null, b.Inflate(3 * U), r + 2 * U, r + 2 * U);
                Picture(dc, l[i].Cover, b, fill: true, corner: r, at: 190 * U, placeholder: Skin.Parse(Day ? "#D9D2C6" : "#232833"));
                if (i > 0) dc.DrawRectangle(Br(Color.FromArgb((byte)(sel ? 40 : 70), 0, 0, 0)), null, b, r, r);
            }
        }
    }
    /// a list's icon and name side by side, where a system's logo is
    void ListHead(DrawingContext dc, LibSystem s, string glyph, Rect box, bool sel)
    {
        var name = T(s.Name == "multiplayer" ? Lang.Tr("جماعية", "Multiplayer") : s.FullName, Ds.BoxTitle * UT, sel ? Th.Text : A(Th.Text, 0.9), box.Width * 1.2, 1, Bold);
        double isz = Ds.IconL * U, gap = Ds.S3 * U, all = isz + gap + name.Width, x = box.Center.X - all / 2, y = box.Center.Y;
        IconAt(dc, glyph, isz / 1.1, sel ? AccText : A(AccText, 0.9), new Point(Rtl ? x + all - isz / 2 : x + isz / 2, y));
        dc.DrawText(name, new Point(Rtl ? x : x + isz + gap, y - name.Height / 2));
    }

    /// a list tile of the shelves (All, Favourites, Last played, Multiplayer) built like a system's tile: its line icon big in a soft
    /// sand circle where a logo is, its name under it, the count on the same line as a system's "year · N games" (drawn by the caller)
    void ListTile(DrawingContext dc, LibSystem s, string glyph, Rect box, bool sel)
    {
        double d = Math.Min(box.Height * 0.32, box.Width * 0.30);
        var name = T(s.Name == "multiplayer" ? Lang.Tr("جماعية", "Multiplayer") : s.FullName, Ds.Label * 1.15 * UT, sel ? Th.Text : A(Th.Text, 0.9), box.Width - 30 * U, 1, sel ? Bold : Medium);
        double gap = Ds.S3 * U, hh = d + gap + name.Height;
        // (the circle and the name as one group, centred where a logo's middle is; the count stays at the systems' line under it)
        double cy0 = box.Y + box.Height * 0.41 - hh / 2;
        var c = new Point(box.Center.X, cy0 + d / 2);
        var sand = AccText;
        var rg = new RadialGradientBrush();
        rg.GradientStops.Add(new GradientStop(A(sand, Day ? (sel ? 0.26 : 0.18) : (sel ? 0.24 : 0.15)), 0));
        rg.GradientStops.Add(new GradientStop(A(sand, Day ? (sel ? 0.16 : 0.10) : (sel ? 0.12 : 0.07)), 1));
        dc.DrawEllipse(rg, Ds.Pen(Br(A(sand, sel ? 0.55 : 0.32)), Math.Max(1, 1.5 * U)), c, d / 2, d / 2);
        IconAt(dc, glyph, d * 0.46 / 1.2, sel ? sand : A(sand, 0.9), c);
        dc.DrawText(name, new Point(box.Center.X - name.Width / 2, cy0 + d + gap));
    }

    // ================= wheel: the systems' logos down the start side, the chosen one big; its story at the end side
    void SystemsWheel(DrawingContext dc)
    {
        var cur = Cur!; int n = Systems.Count; double cw = W / U, ch = H / U;
        Backdrop(dc, SysBackground, Math.Max(Th.SystemsDim, 0.4));
        Shade(dc, (0, Day ? 0.35 : 0.4), (0.45, Day ? 0.2 : 0.3), (1, Day ? 0.4 : 0.55));
        TopBar(dc);
        double top = Ds.TopBarH + 20, bottom = ch - Ds.HintBarH - 10, cy = (top + bottom) / 2;
        double listW = Math.Min(460, cw * 0.25), lx = Math.Max(Ds.Margin, 100), small = 76, big = 150, gap = 16, pitch = small + gap;
        using (dc.PushClip(new Rect(0, top * U, W, (bottom - top) * U)))
            for (int i = 0; i < n; i++)
            {
                // round and round, as a wheel: the last ones above the first (the list ran only downwards from "All")
                double d = i - SysPos; if (n > 7) d -= n * Math.Round(d / n);
                double ad = Math.Abs(d); if (ad > 5.5) continue;
                double grow = Math.Max(0, 1 - ad), h = small + (big - small) * grow;
                double yc = cy + d * pitch + Math.Sign(d) * Math.Min(ad, 1) * (big - small) / 2;
                var box = S(lx, yc - h / 2, listW, h); bool sel = i == Sys;
                double op = ad < 1 ? 1 - ad * 0.08 : Math.Max(0.45, 1 - ad * 0.1);
                using (dc.PushOpacity(op))
                {
                    if (grow > 0.02) dc.DrawRectangle(Br(A(Colors.White, (Day ? 0.6 : 0.08) * grow)), null, box, 28 * U, 28 * U);
                    if (sel && ad < 0.3) Ring(dc, box, 28 * U); Soft(dc, box, 28 * U, HitKind.System, i);
                    var lb = box.Deflate(new Thickness(listW * 0.15 * U, h * 0.18 * U));
                    SysLogo(dc, Systems[i], lb, 3400 + 3200 * grow, sel || ad < 1.5, 1.1 + 0.8 * grow);
                }
                Hit(box, HitKind.System, i);
            }

        // the chosen one, in the room beside the wheel (it was the words alone in the middle of an empty screen): its name, year · maker ·
        // kind, the story and how many games at the start side; at the end side pictures of its games, last played first: a big one and
        // two under it. A click on a picture opens the system on that game
        double endM = Math.Max(Ds.Margin, 90), x0 = lx + listW + 70, avail = cw - x0 - endM;
        var games = cur.Tile ? new List<LibGame>() : BoxGames(cur, 3);
        double mw = games.Count == 0 ? 0 : Math.Min(Math.Min(Math.Min(980, avail * 0.62), Math.Max(avail * 0.48, avail - 500)), (bottom - top - 60) / (9.0 / 16 * (games.Count > 1 ? 1.5 : 1) + 0.02));
        if (avail - mw - 60 < 400 || mw < 300) mw = 0;
        BoxCount = mw > 0 ? games.Count : 0;
        if (mw > 0)
        {
            double g2 = 18, bigH = mw * 9 / 16, smallW = (mw - g2) / 2, smallH = smallW * 9 / 16, allH = bigH + (games.Count > 1 ? g2 + smallH : 0), my = cy - allH / 2;
            var head = T(games.Any(g => g.LastPlayed != "") ? Lang.Tr("آخر ما لعبت", "Last played") : Lang.Tr("من ألعابه", "Some of its games"), Ds.Small * UT, Th.Text2, 0, 1, Medium);
            var bigR = E(endM, my, mw, bigH);
            if (my - 34 > top) dc.DrawText(head, new Point(Rtl ? bigR.Right - head.Width : bigR.X, (my - 34) * U));
            ArtCard(dc, "wheel 0", games[0], bigR, Ds.RBox * U, true, video: true); Hit(bigR, HitKind.SysGame, 0); Soft(dc, bigR, Ds.RBox * U, HitKind.SysGame, 0);
            for (int i = 1; i < games.Count; i++)
            {
                // (the second one under the big one's start side, the third beside it)
                var sb = E(endM + (i == 1 ? smallW + g2 : 0), my + bigH + g2, smallW, smallH);
                ArtCard(dc, "wheel " + i, games[i], sb, Ds.RCard * U, true); Hit(sb, HitKind.SysGame, i); Soft(dc, sb, Ds.RCard * U, HitKind.SysGame, i);
            }
        }
        double iw = Math.Min(760, avail - (mw > 0 ? mw + 60 : 0));
        var col = S(x0, 0, iw, 0);
        var name = cur.Name == "multiplayer" ? Lang.Tr("ألعاب جماعية", "Multiplayer games") : cur.FullName;
        var meta = LibData.Real(cur) ? Join("  ·  ", cur.Year, cur.Maker, cur.Kind) : "";
        var story = cur.Desc != "" ? cur.Desc : cur.Name switch
        {
            LibData.All => Lang.Tr("كل ألعابك من كل الأجهزة في قائمة وحدة، مرتبة بالاسم.", "All your games from every system in one list, by name."),
            LibData.Recent => Lang.Tr("الألعاب اللي لعبتها مؤخرًا، آخرها أول.", "The games you played lately, the last one first."),
            LibData.Fav => Lang.Tr("الألعاب اللي حطيتها في المفضلة. اضغط △ على أي لعبة عشان تضيفها.", "The games you marked as favourites. Press △ on a game to add it."),
            "multiplayer" => Lang.Tr("ألعاب تقدر تلعبها مع أصحابك على نفس الشاشة.", "Games you can play with friends on the same screen."),
            _ => "",
        };
        var nt = T(name, Ds.Hero * (iw < 560 ? 0.9 : 1.1) * UT, Th.Text, col.Width, 1, Bold);
        double lineH = Ds.Body * UT * 1.75; var fitted = story != "" ? Fit(story, Ds.Body * UT, col.Width, 7, lineH) : "";
        double storyH = fitted == "" ? 0 : (fitted.Count(ch2 => ch2 == '\n') + 1) * lineH;
        double total = nt.Height + 4 * U + (meta != "" ? 40 * U : 0) + Ds.S4 * U + (storyH > 0 ? storyH + Ds.S6 * U : 0) + Ds.PillH * U;
        double y = cy * U - total / 2;
        Text(dc, nt, new Rect(col.X, y, col.Width, nt.Height)); y += nt.Height + 4 * U;
        if (meta != "") { Line(dc, meta, Ds.Tab * UT, Th.Text2, new Rect(col.X, y, col.Width, 34 * U)); y += 40 * U; }
        y += Ds.S4 * U;
        if (fitted != "") { Para(dc, fitted, Ds.Body * UT, A(Th.Text, 0.82), new Rect(col.X, y, col.Width, 0), 0, Regular, lineH); y += storyH + Ds.S6 * U; }
        var what = cur.Tile ? Lang.Tr("افتح", "Open") : LibData.Count(cur.Games.Count);
        var ft = T(what, Ds.Tab * UT, Ds.AccInkColor, 0, 1, Bold); double pw = ft.Width + 52 * U, ph = Ds.PillH * U;
        var pill = new Rect(Rtl ? col.Right - pw : col.X, y, pw, ph);
        dc.DrawRectangle(Ds.AccGrad, null, pill, ph / 2, ph / 2); Text(dc, ft, pill, 1, true); Hit(pill, HitKind.System, Sys);
    }
}

public sealed partial class LibraryWindow
{
    /// the view in use (the user's state folder: view.txt; --look <view> for pictures)
    static string LookFile => Path.Combine(Paths.UserState, "view.txt");
    public static void SaveLook(string k) { try { Directory.CreateDirectory(Paths.UserState); File.WriteAllText(LookFile, k); } catch (Exception e) { Ui.Log("library: view: " + e.Message); } }
    public static string SavedLook()
    {
        if (Arg("--look") is { Length: > 0 } a && (LibraryView.Looks.Contains(a) || LibraryView.Hidden.Contains(a))) return a;
        // (a saved «stage» or «wheel», hidden since 0.27: the row)
        try { var t = File.ReadAllText(LookFile).Trim(); return LibraryView.Looks.Contains(t) ? t : "row"; } catch { return "row"; }
    }
    /// another view: the games' (row, grid) or the systems' first (stage, shelves, wheel); remembered
    public void SetLook(string k, bool save = true)
    {
        if (!(LibraryView.Looks.Contains(k) || (LibraryView.Hidden.Contains(k) && Arg("--look") == k)) || v.Systems.Count == 0) return;
        v.Look = k; v.Area = LibraryView.Zone.Row; v.MenuOpen = false;
        if (save && !Offscreen && !App.Args.Contains("--shot")) try { Directory.CreateDirectory(Paths.UserState); File.WriteAllText(LookFile, k); } catch (Exception e) { Ui.Log("library: view: " + e.Message); }
        if (v.Query != null) EndSearch();
        if (v.SystemsLook) { v.InGames = false; v.InPage = false; v.SysZone = 0; }
        else
        {
            if (v.Systems[v.Sys].Tile) { var f = v.Systems.FindIndex(x => !x.Tile && x.Name != "bench"); if (f >= 0) v.Sys = f; }
            v.InGames = !v.Systems[v.Sys].Tile; v.InPage = false; v.ListChanged(); v.GamePos = v.GameTarget();
        }
        v.SysPos = v.Sys; Ui.Log("library: view " + k);
        SetHelp(); v.InvalidateVisual();
    }
    void NextLook() { int i = Array.IndexOf(LibraryView.Looks, v.Look); SetLook(LibraryView.Looks[(Math.Max(i, -1) + 1) % LibraryView.Looks.Length]); }

    /// the covers' size of a view (only the grid has one now: the row's covers grow with the room, under them Play and the story), a
    /// "view=step" line each in the user's state folder (cover-size.txt), as view.txt; --cover-size <0..4> for pictures. A test with
    /// OASIS_TEST_STORE keeps it in that folder, never in the user's own
    static string CoverFile => Path.Combine(GameSetting.TestStore ?? Paths.UserState, "cover-size.txt");
    public static int SavedCoverSize(string look = "grid")
    {
        if (Arg("--cover-size") is { Length: > 0 } a && int.TryParse(a, out var n)) return Math.Clamp(n, 0, LibraryView.CoverWidths.Length - 1);
        try
        {
            foreach (var line in File.ReadAllLines(CoverFile))
                if (line.Split('=') is [var lk, var lv] && lk.Trim() == look && int.TryParse(lv.Trim(), out var s)) return Math.Clamp(s, 0, LibraryView.CoverWidths.Length - 1);
        }
        catch { }
        return LibraryView.CoverDefault;
    }
    /// the order the games open in (Settings > Look and layout; the top bar's "Order" changes it until the window closes): "sort" in the same file
    public static int SavedSort()
    {
        try { foreach (var line in File.ReadAllLines(CoverFile)) if (line.Split('=') is [var lk, var lv] && lk.Trim() == "sort" && int.TryParse(lv.Trim(), out var s)) return Math.Clamp(s, 0, LibraryView.SortNames.Length - 1); }
        catch { }
        return 0;
    }
    public static void SaveSort(int s) => SaveCoverSize(s, "sort");
    public static void SaveCoverSize(int step, string look = "grid")
    {
        try
        {
            var lines = File.Exists(CoverFile) ? File.ReadAllLines(CoverFile).Where(l => l.Split('=')[0].Trim() != look && l.Trim() != "").ToList() : new List<string>();
            lines.Add($"{look}={step}");
            Directory.CreateDirectory(Path.GetDirectoryName(CoverFile)!); File.WriteAllLines(CoverFile, lines);
        }
        catch (Exception e) { Ui.Log("library: cover size: " + e.Message); }
    }
    /// the grid's covers a step bigger (+1) or smaller (-1): Ctrl + the wheel, Ctrl + / -, L2 / R2, the top bar's - / +, the menu.
    /// Kept for the next time (a test's picture: only with OASIS_TEST_STORE, there); at the smallest / biggest a short notice says so
    void CoverStep(int by)
    {
        if (v.Look != "grid" || !v.InGames || v.InPage) return;
        int to = v.CoverSize + by;
        if (!v.SetCover(to))
        {
            var say = by > 0 ? Lang.Tr("هذا أكبر حجم للأغلفة", "The covers are at their biggest") : Lang.Tr("هذا أصغر حجم للأغلفة", "The covers are at their smallest");
            if (v.StartNote != say) Notify(say, ms: 2500);
            return;
        }
        if (!(Offscreen || App.Args.Contains("--shot")) || GameSetting.TestStore != null) SaveCoverSize(v.CoverSize);
        Ui.Log($"library: covers step {v.CoverSize} of {LibraryView.CoverWidths.Length - 1} ({LibraryView.CoverWidths[v.CoverSize]:0} wide)");
        SetHelp(); v.InvalidateVisual();
    }

    /// the top bar (the logo, Settings, the search, the view, the player …) from the systems' own screens: up from the stage's strip, the
    /// shelves' first row, the wheel's first one; its buttons with the arrows, as on the games' screens (LibraryZones.cs)
    bool TopFromSystems(int b)
    {
        if (v.Area == LibraryView.Zone.Top) { ZonePress(b, _ => 0); SetHelp(); return true; }
        if (b != Pads.Up || v.SysZone == 1 || v.Look == "shelves" && v.Sys >= v.ShelfCols || v.Look == "wheel" && v.Sys > 0 || Along(LibraryView.Zone.Top).Count == 0) return false;
        ToTop(); return true;
    }
    /// a button on the shelves or the wheel (the stage: SystemsPress in Systems.cs)
    bool ShelvesPress(int b, Func<int, int> side, Func<int, int> across)
    {
        if (v.Look is not ("shelves" or "wheel")) return false;
        // the wheel: a click on one of the chosen system's pictures (Click sets the zone and presses ✕): the system opens on that game
        if (v.SysZone == 1)
        {
            var ws = v.Systems[v.Sys]; var wg = LibraryView.BoxGames(ws, v.BoxCount); var pick = v.SysPick < wg.Count ? wg[v.SysPick] : null; v.SysZone = 0;
            if (b == Pads.South && !ws.Tile) { Open(ws); if (pick != null && v.List.IndexOf(pick) is >= 0 and var gi) { v.Game = gi; v.GamePos = v.GameTarget(); } SetHelp(); return true; }
        }
        int n = v.Systems.Count, to = v.Sys, step = side(b) != 0 ? side(b) : across(b);
        if (v.Look == "shelves") to += step + (b == Pads.Down ? v.ShelfCols : b == Pads.Up ? -v.ShelfCols : 0);
        else to += (b == Pads.Down ? 1 : b == Pads.Up ? -1 : 0) + (b is Pads.L1 or Pads.R1 ? (b == Pads.R1 ? 1 : -1) : 0);
        to = Math.Clamp(to, 0, n - 1);
        if (to != v.Sys) v.Sys = to;
        else if (b == Pads.South) Open(v.Systems[v.Sys]);
        SetHelp(); return true;
    }
    /// Up / Down on the grid: a row up or down; up from the first row to the chips (LibraryZones.cs)
    bool GridPress(int b)
    {
        if (v.Look != "grid" || v.Area != LibraryView.Zone.Row || b is not (Pads.Up or Pads.Down) || v.Query != null) return false;
        int cols = Math.Max(1, v.GridCols), g = v.Game, count = v.List.Count;
        if (b == Pads.Up && g < cols) return false;   // (the chips and the top bar)
        int to = b == Pads.Up ? g - cols : Math.Min(count - 1, g + cols);
        if (b == Pads.Down && g / cols == (count - 1) / cols) { ZonePress(b, _ => 0); return true; }   // (the last row: to Play)
        if (to != g) { v.Game = to; v.GameSince = DateTime.Now; SetHelp(); }
        return true;
    }
}
