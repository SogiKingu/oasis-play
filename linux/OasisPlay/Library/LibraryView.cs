// The game browser's picture, drawn by hand in one control (only what is on the screen, every frame from the same few numbers),
// so 5,000 games scroll as fast as 5. Places are parts of the screen (0..1) like an ES-DE theme, and in Arabic the screen is
// mirrored (the list on the right, the info on the left). Layouts:
//   systems: "carousel" (today's look: a row of systems, the chosen one big in the middle, over the oasis) or "grid" (tiles)
//   games:   "list" (today's look: names, the picture, the description and the info boxes) or "grid" (covers in rows)
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OasisPlay.Library;

public sealed class LibraryView : Control
{
    public Theme Th = new();
    public List<LibSystem> Systems = new();
    public bool InGames;
    public int Sys;                       // the chosen system
    public double SysPos;                 // where the row is drawn (follows Sys smoothly)
    public readonly Dictionary<string, int> GameAt = new();   // the chosen game of each system
    public double GamePos;                // the first row / grid row drawn (follows the choice smoothly)
    public DateTime GameSince = DateTime.Now;   // when this game was chosen (the description starts scrolling 4.5 s later)
    public string? Busy;                  // "starting the game..." over everything
    public int Frames; public double RenderMsMax;   // (the speed test)
    public bool Settled => (DateTime.Now - GameSince).TotalMilliseconds > 150;   // the chosen game has stayed chosen a moment: its big picture is loaded
    public bool DrewSettled;

    bool Rtl => !Lang.En;
    LibSystem? Cur => Systems.Count == 0 ? null : Systems[Math.Clamp(Sys, 0, Systems.Count - 1)];
    public int Game { get => Cur != null && GameAt.TryGetValue(Cur.Name, out var g) ? g : 0; set { if (Cur != null) GameAt[Cur.Name] = value; } }
    public LibGame? CurGame => Cur is { } s && s.Games.Count > 0 ? s.Games[Math.Clamp(Game, 0, s.Games.Count - 1)] : null;

    // ---------------- layout numbers the window needs to move around
    public int ListRows => Math.Max(3, (int)(0.735 / (0.035 * Th.TextScale * 1.5)));
    public int Cols => Th.GridColumns;
    public int GridRows => 2;   // rows of covers that fit (the grid's area is 0.17..0.80 of the height)

    /// the value GamePos should go to for the chosen game (list: keeps it in the middle once past half; grid: its row in view)
    public double GameTarget()
    {
        var s = Cur; if (s == null) return 0;
        if (Th.GamesLayout == "grid")
        {
            // whole rows: the view moves only when the choice leaves it (by one row, or to it after a jump)
            int row = Game / Cols, rows = (s.Games.Count + Cols - 1) / Cols;
            gridFirst = Window(gridFirst, row, GridRows, rows); return gridFirst;
        }
        int n = ListRows; return Math.Clamp(Game - (n - 1) / 2, 0, Math.Max(0, s.Games.Count - n));
    }

    int gridFirst, sysFirst;
    static int Window(int first, int row, int fit, int rows) { if (row < first) first = row; if (row > first + fit - 1) first = row - fit + 1; return Math.Clamp(first, 0, Math.Max(0, rows - fit)); }
    // the systems as tiles: 5 in a row, 2 rows in view, scrolled whole rows like the covers
    public const int SysCols = 5; public double SysRow;
    public double SysRowTarget() { sysFirst = Window(sysFirst, Sys / SysCols, 2, (Systems.Count + SysCols - 1) / SysCols); return sysFirst; }

    // ---------------- drawing helpers
    readonly Dictionary<Color, IBrush> brushes = new();
    IBrush Br(Color c) { if (!brushes.TryGetValue(c, out var b)) brushes[c] = b = new SolidColorBrush(c); return b; }
    static Color A(Color c, double a) => Color.FromArgb((byte)(c.A * Math.Clamp(a, 0, 1)), c.R, c.G, c.B);
    readonly Dictionary<string, FormattedText> texts = new();
    static readonly Typeface Regular = new(Ui.Font, FontStyle.Normal, FontWeight.Normal), Medium = new(Ui.Font, FontStyle.Normal, FontWeight.Medium), Bold = new(Ui.Font, FontStyle.Normal, FontWeight.SemiBold);
    /// a text, made once and kept (the same few hundred are drawn every frame)
    FormattedText T(string s, double size, Color c, double maxW = 0, int lines = 1, Typeface? face = null, TextAlignment align = TextAlignment.Left, double lineH = 0)
    {
        var key = $"{s}\u0001{size:0.0}\u0001{c}\u0001{maxW:0}\u0001{lines}\u0001{(face ?? Regular).Weight}\u0001{align}\u0001{lineH:0.0}\u0001{Rtl}";
        if (texts.TryGetValue(key, out var ft)) return ft;
        if (texts.Count > 3000) texts.Clear();
        FormattedText Make() => new(s, CultureInfo.CurrentUICulture, Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, face ?? Regular, size, Br(c));
        // one line: its own width (placed by Text()), cut with "..." only when it is longer than the room; a paragraph: wraps in maxW
        ft = Make();
        if (lines == 1) { if (maxW > 0 && ft.Width > maxW) { ft = Make(); ft.MaxTextWidth = maxW; ft.Trimming = TextTrimming.CharacterEllipsis; ft.MaxLineCount = 1; } }
        else
        {
            ft.TextAlignment = align; if (maxW > 0) { ft.MaxTextWidth = maxW; ft.Trimming = TextTrimming.CharacterEllipsis; }
            if (lines > 0) ft.MaxLineCount = lines;
        }
        if (lineH > 0) ft.LineHeight = lineH;
        texts[key] = ft; return ft;
    }
    /// x of a part of the screen, mirrored in Arabic; rectangles too
    double X(double f, double w = 0) => Rtl ? W * (1 - f - w) : W * f;
    Rect R(double fx, double fy, double fw, double fh) => new(X(fx, fw), H * fy, W * fw, H * fh);
    double W, H, Px = 1;
    /// a text inside a box: start side (right in Arabic), centre or end side
    void Text(DrawingContext dc, FormattedText ft, Rect box, int side = 0, bool middle = false)
    {
        double x = side == 1 ? box.X + (box.Width - ft.Width) / 2 : (side == 0) == !Rtl ? box.X : box.Right - ft.Width;
        double y = middle ? box.Y + (box.Height - ft.Height) / 2 : box.Y;
        dc.DrawText(ft, new Point(x, y));
    }
    void Picture(DrawingContext dc, string? file, Rect box, bool fill = false, double opacity = 1, Color? placeholder = null, bool peek = false)
    {
        var bmp = Images.Get(file, (int)(Math.Max(box.Width, box.Height * 0.75) * Px), peek);
        if (bmp == null) { if (placeholder is { } ph) dc.DrawRectangle(Br(ph), null, box, Th.Corner, Th.Corner); return; }
        var sz = bmp.Size; double k = fill ? Math.Max(box.Width / sz.Width, box.Height / sz.Height) : Math.Min(box.Width / sz.Width, box.Height / sz.Height);
        double w = sz.Width * k, h = sz.Height * k; var dst = new Rect(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
        using (fill ? dc.PushClip(box) : default(DrawingContext.PushedState?))
        using (opacity < 1 ? dc.PushOpacity(opacity) : default(DrawingContext.PushedState?))
            dc.DrawImage(bmp, new Rect(sz), dst);
    }

    public override void Render(DrawingContext dc)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        W = Bounds.Width; H = Bounds.Height; Px = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        dc.DrawRectangle(Br(Th.Background), null, new Rect(0, 0, W, H));
        if (Systems.Count == 0) { Text(dc, T(Lang.Tr("ما فيه ألعاب للحين", "No games yet"), H * 0.04, Th.Text), new Rect(0, 0, W, H * 0.94), 1, true); return; }
        if (!InGames) { if (Th.SystemsLayout == "grid") SystemsGrid(dc); else Carousel(dc); }
        else if (Th.GamesLayout == "grid") GamesGrid(dc); else GamesList(dc);
        HelpBar(dc);
        if (Busy != null)
        {
            dc.DrawRectangle(Br(A(Th.HelpBar, 0.85)), null, new Rect(0, 0, W, H));
            Text(dc, T(Busy, H * 0.045, Th.Text, face: Medium), new Rect(0, 0, W, H), 1, true);
        }
        Frames++; RenderMsMax = Math.Max(RenderMsMax, sw.Elapsed.TotalMilliseconds);
    }

    // ================= the bar at the bottom: the controller's buttons (this pad's pictures) and what they do
    public List<(string button, string what)> Help = new();
    static readonly Dictionary<string, string> PromptFile = new() { ["✕"] = "cross", ["○"] = "circle", ["□"] = "square", ["△"] = "triangle", ["☰"] = "options", ["▣"] = "select", ["L1R1"] = "", ["↕"] = "", ["↔"] = "" };
    void HelpBar(DrawingContext dc)
    {
        double bh = H * 0.06, fs = H * 0.03, icon = fs * 1.25, gap = W * 0.022;
        var bar = new Rect(0, H - bh, W, bh); dc.DrawRectangle(Br(Th.HelpBar), null, bar);
        double x = Rtl ? W - W * 0.02 : W * 0.02, cy = bar.Y + bh / 2;
        foreach (var (button, what) in Help)
        {
            var parts = new List<(Bitmap? bmp, FormattedText? txt)>();
            foreach (var b in button.Split(' '))
            {
                var bmp = PromptFile.TryGetValue(b, out var n) && n != "" ? Prompts.Get(n) : null;
                parts.Add(bmp != null ? (bmp, null) : (null, T(b, fs, Th.Text, face: Medium)));
            }
            parts.Add((null, T(what, fs, Th.Text)));
            for (int i = 0; i < parts.Count; i++)
            {
                double w = parts[i].bmp != null ? icon : parts[i].txt!.Width; double sp = i == parts.Count - 2 ? fs * 0.35 : fs * 0.15;
                double left = Rtl ? x - w : x;
                if (parts[i].bmp is { } bm) dc.DrawImage(bm, new Rect(bm.Size), new Rect(left, cy - icon / 2, icon, icon));
                else dc.DrawText(parts[i].txt!, new Point(left, cy - parts[i].txt!.Height / 2));
                x += (Rtl ? -1 : 1) * (w + sp);
            }
            x += (Rtl ? -1 : 1) * gap;
        }
    }

    // ================= systems: the row (today's look)
    void Carousel(DrawingContext dc)
    {
        var bg = Th.Picture(Season.Ramadan() ? Th.RamadanBackground ?? Th.SystemsBackground : Th.SystemsBackground);
        if (bg != null) Picture(dc, bg, new Rect(0, 0, W, H), fill: true);
        double top = 0.365, bottom = 0.635;
        if (Th.Band)
        {
            foreach (var left in new[] { true, false })
            {
                var band = new Rect(left ? 0 : W * (1 - 0.3245), H * top, W * 0.3245, H * (bottom - top));
                dc.DrawRectangle(Br(A(Th.Background, Th.BandOpacity)), null, band);
                // the lines fade towards the middle
                var lg = new LinearGradientBrush { StartPoint = new RelativePoint(left ? 0 : 1, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(left ? 1 : 0, 0, RelativeUnit.Relative) };
                lg.GradientStops.Add(new GradientStop(Th.Line, 0)); lg.GradientStops.Add(new GradientStop(Th.Line, 0.72)); lg.GradientStops.Add(new GradientStop(A(Th.Line, 0), 1));
                double lw = Math.Max(1.5, H * 0.002);
                dc.DrawRectangle(lg, null, new Rect(band.X, H * top - lw, band.Width, lw));
                dc.DrawRectangle(lg, null, new Rect(band.X, H * bottom, band.Width, lw));
            }
        }
        int n = Systems.Count; double spacing = W / Th.VisibleSystems, margin = W * 0.12 * Th.SelectedScale / 3;
        double item = Math.Min(spacing * 1.06, H * 0.25), big = Math.Min(item * Th.SelectedScale, H * 0.75);
        int reach = (int)Math.Ceiling(Th.VisibleSystems / 2) + 1;
        double baseI = Math.Round(SysPos);
        // the far ones first, the chosen one last (on top)
        var order = Enumerable.Range(-reach, reach * 2 + 1).OrderByDescending(Math.Abs);
        foreach (var k in order)
        {
            double d = baseI + k - SysPos;   // how far from the middle, in items (0 = the chosen one)
            if (n < reach * 2 + 1 && Math.Abs(baseI + k) >= n * 2) continue;
            int idx = (((int)baseI + k) % n + n) % n;
            double ad = Math.Abs(d), off = ad <= 1 ? ad * (spacing + margin) : ad * spacing + margin;
            double cx = W / 2 + (Rtl ? -1 : 1) * Math.Sign(d) * off;   // Arabic: the next system is on the left
            double side = ad < 1 ? big + (item - big) * ad : item;
            if (cx + side / 2 < 0 || cx - side / 2 > W) continue;
            var box = new Rect(cx - side / 2, H * 0.5 - side / 2, side, side);
            var s = Systems[idx]; var art = Th.SystemArt(s.Theme);
            if (art != null) Picture(dc, art, box);
            else Text(dc, T(s.FullName, H * 0.03 * (side / item) * 0.6, Th.Text, side, 2, Medium, TextAlignment.Center), box, 1, true);
        }
        var cur = Cur!;
        if (!cur.Tile) Text(dc, T(cur.Name == "multiplayer" ? Lang.Tr("العب مع أصحابك", "Play with friends") : LibData.Count(cur.Games.Count), H * 0.032 * Th.TextScale, Th.Text), R(0.02, 0.32, 0.96, 0.04), 2);
    }

    // ================= systems: tiles in rows
    void SystemsGrid(DrawingContext dc)
    {
        var bg = Th.Picture(Season.Ramadan() ? Th.RamadanBackground ?? Th.SystemsBackground : Th.SystemsBackground);
        if (bg != null) Picture(dc, bg, new Rect(0, 0, W, H), fill: true);
        const int cols = SysCols; double cw = 0.9 / cols, ch = 0.4, x0 = 0.05, y0 = 0.115;
        using var clip = dc.PushClip(new Rect(0, H * (y0 - 0.01), W, H * (ch * 2 + 0.02)));
        for (int i = 0; i < Systems.Count; i++)
        {
            int r = i / cols, c = i % cols; double y = y0 + (r - SysRow) * ch;
            if (y < y0 - ch || y > y0 + ch * 2) continue;
            var cell = R(x0 + c * cw, y, cw, ch); bool sel = i == Sys;
            var tile = new Rect(cell.X + cell.Width * 0.05, cell.Y + cell.Height * 0.05, cell.Width * 0.9, cell.Height * 0.9);
            dc.DrawRectangle(Br(A(Th.Panel, sel ? 0.95 : 0.7)), sel ? new Pen(Br(Th.Selected), Math.Max(2, H * 0.004)) : null, tile, Th.Corner, Th.Corner);
            // the picture has the system's logo and year: no name under it (a name only when there is no picture)
            var art = Th.SystemArt(Systems[i].Theme);
            if (art != null) Picture(dc, art, tile.Deflate(tile.Height * 0.03));
            else Text(dc, T(Systems[i].FullName, H * 0.03 * Th.TextScale, sel ? Th.Selected : Th.Text, tile.Width * 0.9, 3, Medium, TextAlignment.Center), tile, 1, true);
        }
    }

    // ================= games: today's look (names, picture, description, info boxes)
    void Header(DrawingContext dc, double lineW)
    {
        var s = Cur!;
        Text(dc, T(s.FullName, H * 0.05 * Th.TextScale, Th.Text, W * 0.7), R(0.03, 0.04, 0.7, 0.07));
        var label = Join("  /  ", s.Maker, s.Year, s.Kind);
        if (label != "") Text(dc, T(label, H * 0.035 * Th.TextScale, Th.Text2, W * 0.6), R(0.03, 0.10, 0.6, 0.05));
        var lg = new LinearGradientBrush { StartPoint = new RelativePoint(Rtl ? 1 : 0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(Rtl ? 0 : 1, 0, RelativeUnit.Relative) };
        lg.GradientStops.Add(new GradientStop(Th.Line, 0)); lg.GradientStops.Add(new GradientStop(Th.Line, 0.75)); lg.GradientStops.Add(new GradientStop(A(Th.Line, 0), 1));
        dc.DrawRectangle(lg, null, R(0.03, 0.155, lineW, Math.Max(1.5, H * 0.002) / H));
        int favs = s.Games.Count(g => g.Favorite);
        Text(dc, T(LibData.Count(s.Games.Count) + (favs > 0 ? "   ★ " + favs : ""), H * 0.03 * Th.TextScale, Th.Text), R(0.6, 0.105, 0.36, 0.04), 2);
    }
    void GamesList(DrawingContext dc)
    {
        if (Th.Picture(Th.GamesBackground) is { } gbg) Picture(dc, gbg, new Rect(0, 0, W, H), fill: true);
        var s = Cur!; Header(dc, 0.36);
        // the names
        double fs = H * 0.035 * Th.TextScale, rowH = fs * 1.5, y0 = H * 0.174; int rows = ListRows;
        var list = R(0.02, 0.174, 0.37, rows * rowH / H);
        using (dc.PushClip(new Rect(list.X, list.Y, list.Width, rows * rowH)))
        {
            int first = (int)Math.Floor(GamePos); double frac = GamePos - first;
            for (int i = first; i <= first + rows && i < s.Games.Count; i++)
            {
                if (i < 0) continue;
                var g = s.Games[i]; bool sel = i == Game; double y = y0 + (i - GamePos) * rowH;
                if (sel) dc.DrawRectangle(Br(Th.Selected), null, new Rect(Rtl ? list.Right - W * 0.003 : list.X, y + rowH * 0.12, W * 0.003, rowH * 0.76));
                var name = (g.Favorite ? "★ " : "") + g.Name;
                Text(dc, T(name, fs, sel ? Th.Selected : Th.ListText, list.Width - W * 0.02, 1, Medium), new Rect(list.X + W * 0.01, y + (rowH - fs * 1.32) / 2, list.Width - W * 0.02, rowH));
            }
        }
        var game = CurGame; if (game == null) return;
        // the big picture, and the cover beside the description
        var pic = Th.GameImage switch { "covers" => game.Cover, "titlescreens" => game.Title ?? game.Shot, _ => game.Shot ?? game.Title } ?? game.Cover;
        // (while the choice moves fast, only pictures already loaded: a game passed by costs nothing)
        bool settled = Settled; DrewSettled = settled;
        Picture(dc, pic, R(0.592 - 0.377 / 2, 0.417 - 0.485 / 2, 0.377, 0.485), peek: !settled);
        if (game.Cover != null && pic != game.Cover)
        {
            var cb = R(0.405, 0.674, 0.1, 0.2); var bmp = Images.Get(game.Cover, (int)(cb.Width * Px), !settled);
            if (bmp != null)
            {
                double k = Math.Min(cb.Width / bmp.Size.Width, cb.Height / bmp.Size.Height), w = bmp.Size.Width * k, h = bmp.Size.Height * k;
                dc.DrawImage(bmp, new Rect(bmp.Size), new Rect(Rtl ? cb.Right - w : cb.X, cb.Y, w, h));   // (top corner, next to the description)
            }
        }
        // the description: scrolls up slowly when it is longer than its box (4.5 s after the game is chosen, back to the top 7 s after the end)
        if (game.Desc != "")
        {
            var box = R(0.515, 0.674, 0.264, 0.235); double dfs = H * 0.032 * Th.TextScale;
            var ft = T(game.Desc, dfs, Th.Text, box.Width, 0, Regular, Rtl ? TextAlignment.Right : TextAlignment.Left, dfs * 1.45);
            double over = ft.Height - box.Height, offY = 0;
            if (over > 0)
            {
                double t = (DateTime.Now - GameSince).TotalSeconds - 4.5, speed = dfs * 0.6;
                if (t > 0) { offY = Math.Min(t * speed, over); if (t * speed > over + speed * 7) GameSince = DateTime.Now; }
            }
            using (dc.PushClip(box)) dc.DrawText(ft, new Point(box.X, box.Y - offY));
        }
        // the info boxes
        double fy = 0.174; var items = new List<(string label, string value, double stars)>
        {
            (Lang.Tr("التقييم", "Rating"), "", game.Rating),
            (Lang.Tr("سنة الإصدار", "Released"), game.Year, -1),
            (Lang.Tr("اللاعبين", "Players"), game.Players, -1),
            (Lang.Tr("النوع", "Genre"), game.Genre, -1),
            (Lang.Tr("المطوّر", "Developer"), game.Developer, -1),
            (Lang.Tr("الناشر", "Publisher"), game.Publisher, -1),
            (Lang.Tr("آخر مرة لعبتها", "Last played"), LastPlayed(game.LastPlayed), -1),
        };
        double mfs = H * 0.03 * Th.TextScale;
        var lineR = R(0.88 - 0.085, 0.155, 0.17, Math.Max(1.5, H * 0.002) / H); dc.DrawRectangle(Br(Th.Line), null, lineR);
        foreach (var (label, value, stars) in items)
        {
            var p = R(0.88 - 0.085, fy, 0.17, 0.08); dc.DrawRectangle(Br(Th.Panel), null, p, Th.Corner, Th.Corner);
            Text(dc, T(label, mfs, Th.Label, p.Width * 0.96, 1, Regular, TextAlignment.Center), new Rect(p.X, p.Y + H * 0.004, p.Width, H * 0.035), 1);
            var vb = new Rect(p.X, p.Y + H * 0.038, p.Width, H * 0.035);
            if (stars >= 0) Stars(dc, new Point(p.Center.X, vb.Y + vb.Height / 2), H * 0.014, stars);
            else Text(dc, T(value == "" ? "-" : value, mfs, Th.Text, p.Width * 0.96, 1, Regular, TextAlignment.Center), vb, 1);
            fy += 0.0828;
        }
    }
    /// parts with a mark between them; in Arabic each part kept apart (a right-to-left mark around the mark), so "Nintendo / 2001 / محمول"
    /// reads from the right in that order and not as one English run ("2001 / Nintendo")
    string Join(string sep, params string[] parts)
    {
        var p = parts.Where(x => !string.IsNullOrWhiteSpace(x)); if (!Rtl) return string.Join(sep, p);
        return string.Join("‏" + sep + "‏", p.Select(x => "⁨" + x + "⁩"));   // (each part isolated: its own direction inside)
    }
    static string LastPlayed(string v)
    {
        if (v.Length < 8 || !DateTime.TryParseExact(v[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return Lang.Tr("أبد", "Never");
        var days = (DateTime.Today - d.Date).Days;
        return days switch { 0 => Lang.Tr("اليوم", "Today"), 1 => Lang.Tr("أمس", "Yesterday"), < 30 => Lang.Tr($"قبل {days} يوم", $"{days} days ago"), _ => d.ToString("yyyy-MM-dd") };
    }
    /// five stars, filled as far as the rating goes (0..1)
    void Stars(DrawingContext dc, Point c, double r, double rating)
    {
        if (rating < 0) rating = 0;
        double gap = r * 2.3, x0 = c.X - gap * 2;
        for (int i = 0; i < 5; i++)
        {
            var g = Star(new Point(x0 + i * gap, c.Y), r);
            dc.DrawGeometry(Br(A(Th.Text, 0.25)), null, g);
            double fill = Math.Clamp(rating * 5 - i, 0, 1);
            if (fill > 0) using (dc.PushClip(new Rect(x0 + i * gap - r, c.Y - r, r * 2 * fill, r * 2))) dc.DrawGeometry(Br(Th.Text), null, g);
        }
    }
    readonly Dictionary<(double, double, double), StreamGeometry> stars = new();
    StreamGeometry Star(Point c, double r)
    {
        var key = (Math.Round(c.X, 1), Math.Round(c.Y, 1), Math.Round(r, 2)); if (stars.TryGetValue(key, out var g)) return g;
        g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            for (int i = 0; i < 10; i++)
            {
                double a = -Math.PI / 2 + i * Math.PI / 5, rr = i % 2 == 0 ? r : r * 0.45;
                var p = new Point(c.X + Math.Cos(a) * rr, c.Y + Math.Sin(a) * rr);
                if (i == 0) ctx.BeginFigure(p, true); else ctx.LineTo(p);
            }
            ctx.EndFigure(true);
        }
        if (stars.Count > 500) stars.Clear();
        return stars[key] = g;
    }

    // ================= games: covers in rows
    void GamesGrid(DrawingContext dc)
    {
        if (Th.Picture(Th.GamesBackground) is { } gbg) Picture(dc, gbg, new Rect(0, 0, W, H), fill: true);
        var s = Cur!; Header(dc, 0.94);
        double ax = 0.03, aw = 0.94, ay = 0.18, ah = 0.62, cw = aw / Cols, rh = ah / GridRows;
        var area = R(ax, ay, aw, ah);
        using (dc.PushClip(new Rect(0, area.Y - H * 0.008, W, area.Height + H * 0.016)))
        {
            int firstRow = (int)Math.Floor(GamePos);
            for (int r = firstRow; r <= firstRow + GridRows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    int i = r * Cols + c; if (r < 0 || i >= s.Games.Count) continue;
                    var g = s.Games[i]; bool sel = i == Game;
                    var cell = R(ax + c * cw, ay + (r - GamePos) * rh, cw, rh);
                    double pad = sel ? 0.02 : 0.07;
                    var box = new Rect(cell.X + cell.Width * pad, cell.Y + cell.Height * pad, cell.Width * (1 - 2 * pad), cell.Height * (1 - 2 * pad));
                    var bmp = Images.Get(g.Cover ?? g.Shot, (int)(box.Width * Px));
                    if (bmp != null)
                    {
                        double k = Math.Min(box.Width / bmp.Size.Width, box.Height / bmp.Size.Height), w = bmp.Size.Width * k, h = bmp.Size.Height * k;
                        var dst = new Rect(box.Center.X - w / 2, box.Bottom - h, w, h);
                        dc.DrawImage(bmp, new Rect(bmp.Size), dst);
                        if (sel) dc.DrawRectangle(null, new Pen(Br(Th.Selected), Math.Max(2, H * 0.005)), dst.Inflate(H * 0.004), Th.Corner, Th.Corner);
                    }
                    else
                    {
                        dc.DrawRectangle(Br(Th.Panel), sel ? new Pen(Br(Th.Selected), Math.Max(2, H * 0.005)) : null, box, Th.Corner, Th.Corner);
                        Text(dc, T(g.Name, H * 0.022, Th.Text, box.Width * 0.9, 3, Medium, TextAlignment.Center), box, 1, true);
                    }
                }
        }
        var game = CurGame; if (game == null) return;
        // the chosen game's name, a line of facts and its description under the covers
        Text(dc, T((game.Favorite ? "★ " : "") + game.Name, H * 0.04 * Th.TextScale, Th.Selected, W * 0.9, 1, Medium), R(0.03, 0.81, 0.94, 0.06));
        var facts = Join("  ·  ", game.Year, game.Genre, game.Players == "" ? "" : Lang.Tr("اللاعبين ", "Players: ") + game.Players, game.Developer);
        Text(dc, T(facts, H * 0.026 * Th.TextScale, Th.Text2, W * 0.94), R(0.03, 0.865, 0.94, 0.035));
    }
}
