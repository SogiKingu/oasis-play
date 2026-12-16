// The games screen's other views (the full-screen mockups fs.py: «صف / شبكة / منصة / رفوف / عجلة»; R3, the top bar's selector or
// Settings > Look «طريقة العرض» go through them, remembered in the user's state folder):
//   row      the games in a row of covers (LibraryRow.cs)
//   grid     the games as covers in rows, the chosen one's picture, words and Play in a panel at the end side (the mockup 2-grid)
//   stage    the systems first: a strip of tiles, the chosen one's story and its games (Systems.cs)
//   shelves  the systems first: big glass tiles in rows, each with its white logo and "year · N games", the chosen one in the sand ring
//   wheel    the systems first: their logos down the start side, the chosen one big in the middle of it, its story at the end side
// Every size is on the one scale (Design.cs); left is left on the screen in both languages; a click chooses, a click on the chosen one opens.
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    /// how many covers a row of the grid has, and how many tiles a row of the shelves (as drawn last: the arrows go by them)
    public int GridCols = 5, ShelfCols = 5;
    double gridScroll, shelfScroll;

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
        dc.DrawRectangle(Br(A(Th.Background, Day ? 0.7 : 0.62)), new Pen(Br(A(Th.Text, 0.08)), Math.Max(1, U)), det, Ds.RBox * U, Ds.RBox * U);
        var inner = det.Deflate(Ds.S5 * U); double y = inner.Y;
        var shotR = new Rect(inner.X, y, inner.Width, inner.Width * 9 / 16);
        if ((game.Shot ?? game.Title ?? game.Cover) is { } pic) { using (dc.PushClip(new RoundedRect(shotR, Ds.RCard * U))) Faded(dc, "grid " + s.Name, pic, shotR, fill: true); }
        else dc.DrawRectangle(Br(A(Th.Text, 0.06)), null, shotR, Ds.RCard * U, Ds.RCard * U);
        // (as the mockup: the cover over the picture's bottom corner at the end side, when the picture is another one)
        if (game.Cover is { } gc && (game.Shot ?? game.Title) != null)
        {
            double cvh = shotR.Height * 0.62, cvw = cvh * 0.75;
            var cvr = new Rect(Rtl ? shotR.Right - 14 * U - cvw : shotR.X + 14 * U, shotR.Bottom - cvh * 0.72, cvw, cvh);
            dc.DrawRectangle(Br(Color.FromArgb(110, 0, 0, 0)), null, cvr.Translate(new Vector(0, 6 * U)).Inflate(3 * U), 10 * U, 10 * U);
            Picture(dc, gc, cvr, fill: true, corner: 8 * U, at: cvw, placeholder: A(Th.Text, 0.07));
        }
        y = shotR.Bottom + Ds.S5 * U;
        y += Para(dc, Named(game), Ds.BoxTitle * 1.25 * UT, Th.Text, new Rect(inner.X, y, inner.Width, 0), 2, Bold, Ds.BoxTitle * 1.25 * UT * 1.2) + 2 * U;
        y += Line(dc, (game.Group ?? game.From ?? s).FullName, Ds.Button * UT, Th.Selected, new Rect(inner.X, y, inner.Width, 28 * U), Medium) + Ds.S4 * U;
        // the facts as small chips (year, kind, players, the maker), as the mockup; they wrap
        var chips = new[] { game.Year, GenreText(game.Genre), PlayersText(game.Players), game.Developer }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        if (chips.Count > 0)
        {
            double chH = 34 * U, cx = 0, cyy = y, gap = 8 * U;
            foreach (var c in chips)
            {
                var ct = T(c, Ds.Small * UT, Th.Text2, inner.Width * 0.9, 1, Medium); double cwid = ct.Width + 28 * U;
                if (cx > 0 && cx + cwid > inner.Width) { cx = 0; cyy += chH + gap; }
                var cr = new Rect(Rtl ? inner.Right - cx - cwid : inner.X + cx, cyy, cwid, chH);
                dc.DrawRectangle(Br(A(Th.Text, Day ? 0.06 : 0.05)), new Pen(Br(A(Th.Text, 0.12)), Math.Max(1, U)), cr, chH / 2, chH / 2);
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
                    dc.DrawRectangle(Br(A(Th.Text, Day ? 0.05 : 0.04)), new Pen(Br(A(Th.Text, 0.10)), Math.Max(1, U)), br, Ds.RCard * U, Ds.RCard * U);
                    var lt = T(lab, Ds.Caption * UT, Th.Text2, bw - 32 * U, 1, Medium); var vt = T(val, Ds.Button * 1.1 * UT, Th.Text, bw - 32 * U, 1, Bold);
                    double tx = Rtl ? br.Right - 16 * U : br.X + 16 * U;
                    dc.DrawText(lt, new Point(Rtl ? tx - lt.Width : tx, br.Y + 14 * U)); dc.DrawText(vt, new Point(Rtl ? tx - vt.Width : tx, br.Y + 14 * U + lt.Height + 6 * U));
                }
                playTop = by;   // (the story ends above the boxes)
            }
        }
        int lines = (int)((playTop - Ds.S5 * U - y) / (Ds.Body * UT * 1.6));
        if (game.Desc != "" && lines > 0) Para(dc, game.Desc, Ds.Body * UT, A(Th.Text, 0.75), new Rect(inner.X, y, inner.Width, 0), Math.Min(lines, 8), Regular, Ds.Body * UT * 1.6);
        var play = new Rect(inner.X, inner.Bottom - Ds.PlayH * U, inner.Width, Ds.PlayH * U);
        PillButton(dc, play, "", Lang.Tr("العب", "Play"), true, Area == Zone.Buttons && AreaCode == Pads.South);
        Hit(play, HitKind.Button, Pads.South); Spot(play, Zone.Buttons, Pads.South, play.Height / 2);

        // ---- the covers: as many in a row as fit at about 190 wide, the chosen one's row kept in sight
        double areaW = cw - 2 * m - detW - 32, ax = m;
        var head = T(Place(s), Ds.BoxTitle * UT, Th.Text, areaW * U * 0.7, 1, Bold);
        Text(dc, head, S(ax, top - 4, areaW, 34));
        var cnt = T(LibData.Count(games.Count), Ds.Small * UT, Th.Text2, 0, 1, Medium);
        dc.DrawText(cnt, new Point(Rtl ? S(ax, 0, areaW, 0).X : S(ax, 0, areaW, 0).Right - cnt.Width, (top - 4) * U + (head.Height - cnt.Height) / 2));
        double gTop = top + 48;
        int cols = Math.Max(2, (int)((areaW + gapX) / (190 + gapX))); GridCols = cols;
        double tw = (areaW - (cols - 1) * gapX) / cols, th = tw * 4 / 3, nameH = 50, pitch = th + nameH + gapY;
        int rows = (games.Count + cols - 1) / cols; double fit = (bottom - gTop) / pitch;
        double want = Math.Clamp(GamePos / cols - (fit - 1) / 2, 0, Math.Max(0, rows - fit + 0.15));
        gridScroll = want;
        var clip = S(ax - 12, gTop - 12, areaW + 24, bottom - gTop + 12);
        using (dc.PushClip(clip))
        {
            int r0 = Math.Max(0, (int)Math.Floor(gridScroll)), r1 = Math.Min(rows - 1, (int)Math.Ceiling(gridScroll + fit));
            for (int r = r0; r <= r1; r++)
                for (int c = 0; c < cols; c++)
                {
                    int i = r * cols + c; if (i >= games.Count) break;
                    var g = games[i]; bool sel = i == Game;
                    var box = S(ax + c * (tw + gapX), gTop + (r - gridScroll) * pitch, tw, th);
                    double rc = Ds.RCard * U;
                    dc.DrawRectangle(Br(Color.FromArgb(80, 0, 0, 0)), null, box.Translate(new Vector(0, 8 * U)).Inflate(2 * U), rc, rc);
                    if ((g.Cover ?? g.Shot) is { } cv) Picture(dc, cv, box, fill: true, corner: rc, at: tw * U, placeholder: A(Th.Text, 0.07));
                    else { dc.DrawRectangle(Br(A(Th.Text, 0.07)), null, box, rc, rc); Text(dc, T(Named(g), Ds.Button * UT, Th.Text, box.Width * 0.85, 4, Medium, TextAlignment.Center), box, 1, true); }
                    if (sel) Ring(dc, box, rc);
                    if (g.Favorite) Star(dc, new Point(Rtl ? box.X + 22 * U : box.Right - 22 * U, box.Bottom - 22 * U), 13 * U);
                    var nm = T(Named(g), Ds.Button * UT, sel ? Th.Selected : Th.Text, box.Width, 1, Bold);
                    Text(dc, nm, new Rect(box.X, box.Bottom + 10 * U, box.Width, nm.Height));
                    var sub = (Badged(s) && (g.Group ?? g.From) is { } dev ? dev.FullName : g.Year);
                    if (sub != "") Text(dc, T(sub, Ds.Caption * UT, Th.Text2, box.Width, 1, Medium), new Rect(box.X, box.Bottom + 10 * U + nm.Height + 2 * U, box.Width, 20 * U));
                    Hit(box, HitKind.Game, i);
                }
        }
        FocusRing(dc);
    }

    // ================= shelves: the systems as big glass tiles in rows
    void SystemsShelves(DrawingContext dc)
    {
        var cur = Cur!; int n = Systems.Count; double cw = W / U, ch = H / U;
        Backdrop(dc, SysBackground, Math.Max(Th.SystemsDim, 0.45));
        TopBar(dc);
        double m = Math.Max(Ds.Margin, 60), top = Ds.TopBarH + 50, bottom = ch - Ds.HintBarH - 30, gap = 26;
        int cols = Math.Clamp((int)((cw - 2 * m + gap) / (300 + gap)), 2, 8); ShelfCols = cols;
        double tw = (cw - 2 * m - (cols - 1) * gap) / cols, th = Math.Min(330, tw * 1.02), pitch = th + gap;
        int rows = (n + cols - 1) / cols; double fit = (bottom - top) / pitch;
        // (all of them in the middle when they fit; else the chosen one's row kept in sight)
        double y0 = rows <= fit ? top + (bottom - top - rows * pitch + gap) / 2 * 0.4 : top;
        shelfScroll = rows <= fit ? 0 : Math.Clamp(SysPos / cols - (fit - 1) / 2, 0, rows - fit + 0.1);
        using (dc.PushClip(new Rect(0, (top - 20) * U, W, (bottom - top + 20) * U)))
            for (int i = 0; i < n; i++)
            {
                int r = i / cols, c = i % cols; double yy = y0 + (r - shelfScroll) * pitch;
                if (yy + th < top - 40 || yy > bottom + 10) continue;
                bool sel = i == Sys; var s = Systems[i];
                var box = S(m + c * (tw + gap), yy, tw, th); double rc = 24 * U;
                if (sel) box = box.Inflate(new Thickness(tw * 0.02 * U, th * 0.02 * U));
                dc.DrawRectangle(Br(Day ? A(Colors.White, sel ? 0.75 : 0.5) : A(Colors.White, sel ? 0.09 : 0.04)), sel ? null : new Pen(Br(A(Th.Text, Day ? 0.10 : 0.07)), Math.Max(1, U)), box, rc, rc);
                if (sel) Ring(dc, box, rc);
                var lb = new Rect(box.X + box.Width * 0.17, box.Y + box.Height * 0.2, box.Width * 0.66, box.Height * 0.42);
                if (SysGlyph(s) is { } glyph && Th.Picture("logos/" + s.Name + ".png") == null) ListTile(dc, s, glyph, box, sel);
                else SysLogo(dc, s, lb, 9000, sel);
                var sub = LibData.Real(s) ? Join("  ·  ", s.Year, LibData.Count(s.Games.Count)) : s.Tile ? "" : LibData.Count(s.Games.Count);
                if (LibData.Real(s) && Th.Picture("logos/" + s.Name + ".png") == null) sub = LibData.Count(s.Games.Count);
                var st = T(sub, Ds.Small * UT, sel ? Th.Text : Th.Text2, box.Width - 30 * U, 1, Medium);
                dc.DrawText(st, new Point(box.Center.X - st.Width / 2, box.Y + box.Height * 0.72));
                Hit(box, HitKind.System, i);
            }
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
        var sand = Th.Selected;
        var rg = new RadialGradientBrush();
        rg.GradientStops.Add(new GradientStop(A(sand, Day ? (sel ? 0.26 : 0.18) : (sel ? 0.24 : 0.15)), 0));
        rg.GradientStops.Add(new GradientStop(A(sand, Day ? (sel ? 0.16 : 0.10) : (sel ? 0.12 : 0.07)), 1));
        dc.DrawEllipse(rg, new Pen(Br(A(sand, sel ? 0.55 : 0.32)), Math.Max(1, 1.5 * U)), c, d / 2, d / 2);
        IconAt(dc, glyph, d * 0.46 / 1.2, sel ? sand : A(sand, 0.9), c);
        dc.DrawText(name, new Point(box.Center.X - name.Width / 2, cy0 + d + gap));
    }

    // ================= wheel: the systems' logos down the start side, the chosen one big; its story at the end side
    void SystemsWheel(DrawingContext dc)
    {
        var cur = Cur!; int n = Systems.Count; double cw = W / U, ch = H / U;
        Backdrop(dc, SysBackground, Math.Max(Th.SystemsDim, 0.4));
        Shade(dc, (0, Day ? 0.55 : 0.75), (0.45, Day ? 0.3 : 0.45), (1, Day ? 0.6 : 0.85));
        TopBar(dc);
        double top = Ds.TopBarH + 20, bottom = ch - Ds.HintBarH - 10, cy = (top + bottom) / 2;
        double listW = Math.Min(520, cw * 0.3), lx = Math.Max(Ds.Margin, 100), small = 70, big = 150, gap = 22, pitch = small + gap;
        using (dc.PushClip(new Rect(0, top * U, W, (bottom - top) * U)))
            for (int i = 0; i < n; i++)
            {
                // round and round, as a wheel: the last ones above the first (the list ran only downwards from "All")
                double d = i - SysPos; if (n > 7) d -= n * Math.Round(d / n);
                double ad = Math.Abs(d); if (ad > 5.5) continue;
                double grow = Math.Max(0, 1 - ad), h = small + (big - small) * grow;
                double yc = cy + d * pitch + Math.Sign(d) * Math.Min(ad, 1) * (big - small) / 2;
                var box = S(lx, yc - h / 2, listW, h); bool sel = i == Sys;
                double op = ad < 1 ? 1 - ad * 0.25 : Math.Max(0.15, 0.75 - ad * 0.16);
                using (dc.PushOpacity(op))
                {
                    if (grow > 0.02) dc.DrawRectangle(Br(A(Colors.White, (Day ? 0.6 : 0.08) * grow)), null, box, 28 * U, 28 * U);
                    if (sel && ad < 0.3) Ring(dc, box, 28 * U);
                    var lb = box.Deflate(new Thickness(listW * 0.15 * U, h * 0.18 * U));
                    SysLogo(dc, Systems[i], lb, 2600 + 4000 * grow, sel, 1 + 0.9 * grow);
                }
                Hit(box, HitKind.System, i);
            }

        // the chosen one: its name, year · maker · kind, the story, how many games (the sand gradient, as every main button)
        double iw = Math.Min(820, cw - lx - listW - 2 * Ds.Margin - 60);
        var col = E(Math.Max(Ds.Margin, 120), 0, iw, 0);
        var name = cur.Name == "multiplayer" ? Lang.Tr("ألعاب جماعية", "Multiplayer games") : cur.FullName;
        var meta = LibData.Real(cur) ? Join("  ·  ", cur.Year, cur.Maker, cur.Kind)
            : cur.Tile && cur.Name == "all" ? Lang.Tr($"ألعابك كلها في {Lang.Systems(Systems.Count(x => LibData.Real(x)))}", $"All your games, on {Lang.Systems(Systems.Count(x => LibData.Real(x)))}") : "";
        var story = cur.Desc;
        var nt = T(name, Ds.Hero * 1.2 * UT, Th.Text, col.Width, 1, Bold);
        double storyH = story != "" ? T(story, Ds.Body * UT, Th.Text, col.Width, 6, Regular, Rtl ? TextAlignment.Right : TextAlignment.Left, Ds.Body * UT * 1.75).Height : 0;
        double total = nt.Height + (meta != "" ? 40 * U : 0) + storyH + Ds.S6 * U + Ds.PillH * U + Ds.S5 * U;
        double y = cy * U - total / 2;
        Text(dc, nt, new Rect(col.X, y, col.Width, nt.Height)); y += nt.Height + 4 * U;
        if (meta != "") { Line(dc, meta, Ds.Tab * UT, Th.Text2, new Rect(col.X, y, col.Width, 34 * U)); y += 40 * U; }
        y += Ds.S4 * U;
        if (story != "") y += Para(dc, story, Ds.Body * UT, A(Th.Text, 0.82), new Rect(col.X, y, col.Width, 0), 6, Regular, Ds.Body * UT * 1.75) + Ds.S6 * U;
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
        v.Look = k; v.Area = LibraryView.Zone.Row; v.MenuOpen = false; v.LookAt = DateTime.Now;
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

    /// a button on the shelves or the wheel (the stage: SystemsPress in Systems.cs)
    bool ShelvesPress(int b, Func<int, int> side, Func<int, int> across)
    {
        if (v.Look is not ("shelves" or "wheel")) return false;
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
