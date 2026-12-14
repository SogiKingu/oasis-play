// The game browser's picture, drawn by hand in one control (only what is on the screen, every frame from the same few numbers),
// so 5,000 games scroll as fast as 5. Places are parts of the screen (0..1) like an ES-DE theme, and in Arabic the screen is
// mirrored (the list on the right, the info on the left). Layouts:
//   systems: "carousel" (today's look: a row of systems, the chosen one big in the middle, over the oasis), "grid" (tiles),
//            "hero" (small ones in a row on top, the chosen one big with its story) or "wheel" (names down a curve, the picture beside)
//   games:   "list" (today's look: names, the picture, the description and the info boxes), "grid" (covers in rows),
//            "hero" (the game's picture over the whole screen, covers in a row under it) or "wheel" (names down a curve, photos beside)
// Over them: a game's page (□, GamePage.cs) and the menu (☰).
// Sizes come from the screen's height (a 4K TV and a 1080p one show the same picture, sharper), pictures are decoded at the size drawn.
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OasisPlay.Library;

public sealed partial class LibraryView : Control
{
    // pictures drawn smaller or bigger than they were decoded stay smooth (covers in rows, backgrounds on a 4K TV)
    public LibraryView() => RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);
    public Theme Th = new();
    public List<LibSystem> Systems = new();
    public bool InGames;
    public int Sys;                       // the chosen system
    public double SysPos;                 // where the row is drawn (follows Sys smoothly)
    public readonly Dictionary<string, int> GameAt = new();   // the chosen game of each system
    public double GamePos;                // the first row / grid row drawn (follows the choice smoothly)
    public DateTime GameSince = DateTime.Now;   // when this game was chosen (the description starts scrolling 4.5 s later)
    public string? Busy;                  // "starting the game..." over everything
    public int Missing;                   // (the speed test: pictures that should be on the screen and were not read yet)
    public int Frames; public double RenderMsMax, LastRenderMs;   // (the speed test, and the moves' log)
    public bool Settled => (DateTime.Now - GameSince).TotalMilliseconds > 110;   // the chosen game has stayed chosen a moment: its big picture is loaded
    public bool DrewSettled, Scrolling;   // Scrolling: the description moves (the window draws it often enough to look smooth)

    bool Rtl => !Lang.En;
    LibSystem? Cur => Systems.Count == 0 ? null : Systems[Math.Clamp(Sys, 0, Systems.Count - 1)];
    public int Game { get => Cur != null && GameAt.TryGetValue(Cur.Name, out var g) ? g : 0; set { if (Cur != null) GameAt[Cur.Name] = value; } }
    public LibGame? CurGame => List is { Count: > 0 } l ? l[Math.Clamp(Game, 0, l.Count - 1)] : null;
    public LibSystem? CurSystem => Cur;

    // ---------------- the games shown: all, the favourites only, the ones for two or more only; by name, year, rating or last played (the menu sets these)
    public bool FavOnly, MultiOnly; public int SortBy;
    public static readonly string[] SortNames = { "الاسم|Name", "السنة|Year", "التقييم|Rating", "آخر لعب|Last played" };
    List<LibGame>? listCache; LibSystem? listOf; int listKey = -1;
    public void ListChanged() => listCache = null;
    public List<LibGame> List => ListOf(Cur);
    public List<LibGame> ListOf(LibSystem? s)
    {
        if (s == null) return new();
        int key = (FavOnly ? 10 : 0) + (MultiOnly ? 20 : 0) + SortBy;
        if (listCache != null && listOf == s && listKey == key) return listCache;
        IEnumerable<LibGame> q = FavOnly ? s.Games.Where(g => g.Favorite) : s.Games;
        if (MultiOnly && s.Name != "multiplayer") q = q.Where(LibData.Multi);   // (the multiplayer list is all of them already)
        q = SortBy switch
        {
            1 => q.OrderBy(g => g.Year == "" ? "9999" : g.Year, StringComparer.Ordinal).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase),
            2 => q.OrderByDescending(g => g.Rating).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase),
            3 => q.OrderByDescending(g => g.LastPlayed, StringComparer.Ordinal).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase),
            _ => q,   // (already by name, like ES-DE; the favourites and multiplayer lists already by device too)
        };
        // the favourites and multiplayer lists stay divided by device in every order but "Last played" (that one: what was played last, first)
        if (Mixed(s) && SortBy is 1 or 2) { var at = new Dictionary<LibSystem, int>(); for (int i = 0; i < Systems.Count; i++) at[Systems[i]] = i; q = q.OrderBy(g => g.Group != null && at.TryGetValue(g.Group, out var i) ? i : int.MaxValue); }
        listCache = q.ToList(); listOf = s; listKey = key; return listCache;
    }
    /// a list with every device's games (favourites, multiplayer), shown divided by device
    public bool Mixed(LibSystem? s) => s != null && s.Name is LibData.Fav or "multiplayer" && SortBy != 3;
    /// the list's name, and in a divided list the chosen game's device with it ("ألعاب جماعية  ·  Sony PlayStation")
    string Place(LibSystem s) => Mixed(s) && CurGame?.Group is { } d ? s.FullName + "  ·  " + d.FullName : s.FullName;
    /// in a divided list: the i-th game is the first of its device (a line before it, its device's name over it)
    bool Starts(List<LibGame> games, int i, LibSystem s) => Mixed(s) && i > 0 && i < games.Count && games[i].Group != games[i - 1].Group;

    // ---------------- the menu (the window moves the choice in it); the game's page: GamePage.cs
    public bool MenuOpen; public int MenuSel; public List<string> Menu = new();

    // ---------------- the mouse: what is where, as drawn last (the window looks a click up here; the last one drawn is on top)
    public enum HitKind { System, Game, Menu, MenuPanel, PageButton, Option, Button }
    public readonly List<(Rect box, HitKind kind, int i)> Hits = new();
    void Hit(Rect box, HitKind kind, int i) { if (box.Width > 0 && box.Height > 0) Hits.Add((box, kind, i)); }
    public (HitKind kind, int i)? HitAt(Point p) { for (int j = Hits.Count - 1; j >= 0; j--) if (Hits[j].box.Contains(p)) return (Hits[j].kind, Hits[j].i); return null; }
    /// the keyboard or the mouse was used last (not a controller): the bar shows the keys, and an Exit button
    public bool KeyMode;

    // ---------------- layout numbers the window needs to move around
    public int ListRows => Math.Max(3, (int)(0.735 / (0.035 * Th.TextScale * 1.5)));
    public int Cols => Th.GridColumns;
    public int GridRows => 2;   // rows of covers that fit (the grid's area is 0.17..0.80 of the height)

    /// the value GamePos should go to for the chosen game (list: keeps it in the middle once past half; grid: its row in view)
    public double GameTarget()
    {
        var s = Cur; if (s == null) return 0;
        if (Th.GamesLayout is "hero" or "wheel" or "row") return Game;   // (these draw around the chosen one: it moves, the screen follows)
        if (Th.GamesLayout == "grid")
        {
            // whole rows: the view moves only when the choice leaves it (by one row, or to it after a jump)
            int row = RowOf(Game), rows = RowStarts.Count;
            gridFirst = Window(gridFirst, row, GridRows, rows); return gridFirst;
        }
        int n = ListRows; return Math.Clamp(Game - (n - 1) / 2, 0, Math.Max(0, List.Count - n));
    }

    int gridFirst, sysFirst;
    // ---------------- the grid's rows: the first game of each. A list divided by device (favourites, multiplayer) starts every device
    // on a row of its own, a shelf each (before, a row could end with one device and go on with the next)
    List<int>? rowStarts; List<LibGame>? rowsOf; int rowsCols;
    public List<int> RowStarts
    {
        get
        {
            var l = List; if (rowStarts != null && rowsOf == l && rowsCols == Cols) return rowStarts;
            var r = new List<int>(); var s = Cur;
            for (int i = 0, c = 0; i < l.Count; i++, c++) { if (c == Cols || (c > 0 && s != null && Starts(l, i, s))) c = 0; if (c == 0) r.Add(i); }
            rowStarts = r; rowsOf = l; rowsCols = Cols; return r;
        }
    }
    public int RowOf(int i) { var r = RowStarts; if (r.Count == 0) return 0; int k = r.BinarySearch(i); return k >= 0 ? k : ~k - 1; }
    /// the game in that row nearest to that column (null: no such row)
    public int? InRow(int row, int col) { var r = RowStarts; if (row < 0 || row >= r.Count) return null; int end = row + 1 < r.Count ? r[row + 1] : List.Count; return Math.Min(r[row] + col, end - 1); }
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
        // a paragraph: by its own letters, on both languages' screens. One line of English on an Arabic screen: left to right as a whole
        // ("007 - Tomorrow Never Dies": its number went to the end) and cut at its end; a favourite's star stays at the start of the Arabic line
        bool one = Rtl && lines == 1 && English(s) && s.Any(char.IsAsciiLetter) && !s.Contains(" · ") && !s.Contains(" / "), rtl = lines != 1 ? !English(s) : Rtl && !one;
        int nameEnd = -1;   // where the name ends and what stays after a cut begins
        if (one) { bool star = s.StartsWith("★ "); s = s[(star ? 2 : 0)..].Trim('\u2068', '\u2069'); nameEnd = s.Length; if (star) s += " ★"; } else nameEnd = s.LastIndexOf('\u2069');   // (no isolate marks: next to one the star had no glyph on Linux; the whole line is left to right already)
        FormattedText Make() => new(s, CultureInfo.CurrentUICulture, rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, face ?? Regular, size, Br(c));
        // one line: its own width (placed by Text()), cut with "..." only when it is longer than the room; a paragraph: wraps in maxW
        ft = Make();
        if (lines == 1 && maxW > 0 && ft.Width > maxW && nameEnd > 0)
        {
            // an English name on an Arabic screen: cut at its own end ("Blood Omen 2 The Leg..."); the text's own cutting took its beginning away
            string head = s[..nameEnd], tail = s[nameEnd..]; int lo = s.IndexOf('\u2068') + 1, hi = nameEnd;
            while (lo < hi) { int mid = (lo + hi + 1) / 2; s = head[..mid].TrimEnd() + "…" + tail; if (Make().Width <= maxW) lo = mid; else hi = mid - 1; }
            s = head[..lo].TrimEnd() + "…" + tail; ft = Make();
        }
        else if (lines == 1) { if (maxW > 0 && ft.Width > maxW) { ft = Make(); ft.MaxTextWidth = maxW; ft.Trimming = TextTrimming.CharacterEllipsis; ft.MaxLineCount = 1; } }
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
        // (a centred paragraph is already in the middle of its own room, so the room is what is centred)
        double w = ft.TextAlignment == TextAlignment.Center && double.IsFinite(ft.MaxTextWidth) && ft.MaxTextWidth > 0 ? ft.MaxTextWidth : ft.Width;
        double x = side == 1 ? box.X + (box.Width - w) / 2 : (side == 0) == !Rtl ? box.X : box.Right - ft.Width;
        double y = middle ? box.Y + (box.Height - ft.Height) / 2 : box.Y;
        dc.DrawText(ft, new Point(x, y));
    }
    void Picture(DrawingContext dc, string? file, Rect box, bool fill = false, double opacity = 1, Color? placeholder = null, bool peek = false, double corner = 0, double at = 0)
    {
        if (corner > 0) { using (dc.PushClip(new RoundedRect(box, corner))) Picture(dc, file, box, fill, opacity, placeholder, peek, at: at); return; }
        var bmp = Images.Get(file, PxW(box, at), peek);   // (at: the width to have it in, for one that changes its size as it moves)
        if (bmp == null && file != null && !peek) Missing++;
        if (bmp == null) { if (placeholder is { } ph) dc.DrawRectangle(Br(ph), null, box, Th.Corner, Th.Corner); return; }
        var sz = bmp.Size; double k = fill ? Math.Max(box.Width / sz.Width, box.Height / sz.Height) : Math.Min(box.Width / sz.Width, box.Height / sz.Height);
        double w = sz.Width * k, h = sz.Height * k; var dst = new Rect(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
        using (fill ? dc.PushClip(box) : default(DrawingContext.PushedState?))
        using (opacity < 1 ? dc.PushOpacity(opacity) : default(DrawingContext.PushedState?))
            dc.DrawImage(bmp, new Rect(sz), dst);
    }

    int PxW(Rect box, double at = 0) => (int)((at > 0 ? at : Math.Max(box.Width, box.Height * 0.75)) * Px);

    // ---------------- the chosen one's picture: the one before stays until the new one is read, then one fades into the other
    // (before, the picture went away at every step and jumped back in a moment later: the screen blinked as you moved)
    sealed class Fade { public string? Cur, Prev; public DateTime At; }
    readonly Dictionary<string, Fade> fades = new();
    public bool FadeOn;   // one is fading now: the window keeps drawing
    const double FadeMs = 170;
    /// which pictures to draw in this place now, and how strong. slow: not read while the choice still moves fast
    List<(string file, double strength)> Shown(string place, string? want, int px, bool slow)
    {
        if (!fades.TryGetValue(place, out var f)) fades[place] = f = new();
        bool settled = !slow || Settled;
        if (f.Cur != want && (want == null ? settled : Images.Get(want, px, peek: !settled) != null && (settled || (DateTime.Now - GameSince).TotalMilliseconds > 60))) { f.Prev = f.Cur; f.Cur = want; f.At = DateTime.Now; }
        double t = Math.Clamp((DateTime.Now - f.At).TotalMilliseconds / FadeMs, 0, 1); var l = new List<(string, double)>(2);
        if (t < 1) { FadeOn = true; if (f.Prev != null) l.Add((f.Prev, 1 - t * t)); }
        if (f.Cur != null) l.Add((f.Cur, t));
        return l;
    }
    /// a picture that fades from the one before it; returns false when there is nothing to show
    bool Faded(DrawingContext dc, string place, string? want, Rect box, bool fill = false, bool slow = true)
    {
        var l = Shown(place, want, PxW(box), slow); foreach (var (file, strength) in l) Picture(dc, file, box, fill, strength);
        return l.Count > 0;
    }
    /// the pictures of the ones beside the chosen one, read before they are asked for (only once the chosen one is there)
    void Ready(Rect box, params string?[] files) { if (FadeOn || !Settled) return; foreach (var f in files) if (f != null) Images.Get(f, PxW(box)); }
    LibGame? Beside(int by) { var l = List; int i = Game + by; return i >= 0 && i < l.Count ? l[i] : null; }
    /// the season, looked at now and then (it reads a file)
    bool Ramadan { get { if ((DateTime.Now - ramadanAt).TotalSeconds > 30) { ramadan = Season.Ramadan(); ramadanAt = DateTime.Now; } return ramadan; } }
    bool ramadan; DateTime ramadanAt;

    public override void Render(DrawingContext dc)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        FadeOn = false; Scrolling = false; Hits.Clear();
        W = Bounds.Width; H = Bounds.Height; Px = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        dc.DrawRectangle(Br(Th.Background), null, new Rect(0, 0, W, H));
        if (Systems.Count == 0) { Text(dc, T(Lang.Tr("ما فيه ألعاب للحين", "No games yet"), H * 0.04 * Th.TextScale, Th.Text), new Rect(0, 0, W, H * 0.94), 1, true); return; }
        if (!InGames) { switch (Th.SystemsLayout) { case "grid": SystemsGrid(dc); break; case "hero": SystemsHero(dc); break; case "wheel": SystemsWheel(dc); break; default: Carousel(dc); break; } }
        else if (List.Count == 0)
        {
            Backdrop(dc, Th.GamesBackground, Th.GamesDim);
            Text(dc, T(FavOnly ? Lang.Tr("ما عندك مفضلة في هذا الجهاز. اضغط △ على أي لعبة", "No favourites here yet. Press △ on a game")
                : MultiOnly ? Lang.Tr("ما فيه ألعاب جماعية في هذا الجهاز", "No multiplayer games here") : LibData.Count(0), H * 0.035 * Th.TextScale, Th.Text), new Rect(0, 0, W, H * 0.94), 1, true);
        }
        else if (InPage) Page(dc);
        else switch (Th.GamesLayout) { case "grid": GamesGrid(dc); break; case "hero": GamesHero(dc); break; case "row": GamesRow(dc); break; case "wheel": GamesWheel(dc); break; default: GamesList(dc); break; }
        if (MenuOpen) MenuPanel(dc);
        HelpBar(dc);
        if (Busy != null)
        {
            dc.DrawRectangle(Br(A(Th.HelpBar, 0.85)), null, new Rect(0, 0, W, H));
            // low on the screen, not in the middle: a question before the game (a card in the middle, over a picture of this) does not cover it
            Text(dc, T(Busy, H * 0.045 * OasisPlay.Library.Theme.DeviceScale, Th.Text, face: Medium), new Rect(0, H * 0.8, W, H * 0.09), 1, true);
        }
        Frames++; LastRenderMs = sw.Elapsed.TotalMilliseconds; RenderMsMax = Math.Max(RenderMsMax, LastRenderMs);
    }

    // ================= the bar at the bottom: the controller's buttons (this pad's pictures) and what they do
    public List<(string button, string what)> Help = new();
    static readonly Dictionary<string, string> PromptFile = new() { ["✕"] = "cross", ["○"] = "circle", ["□"] = "square", ["△"] = "triangle", ["☰"] = "options", ["▣"] = "select", ["◀"] = "left", ["▶"] = "right" };
    void HelpBar(DrawingContext dc)
    {
        double fs = H * 0.03 * OasisPlay.Library.Theme.DeviceScale, bh = Math.Max(H * 0.06, fs * 2), icon = fs * 1.25, gap = W * 0.022;
        var bar = new Rect(0, H - bh, W, bh); dc.DrawRectangle(Br(Th.HelpBar), null, bar);
        double cy = bar.Y + bh / 2, x = Rtl ? W - W * 0.02 : W * 0.02;
        // an item from x on (towards the end side); returns where the next one starts. draw false: only how wide it is
        double Item(string button, string what, double x, bool draw)
        {
            double from = x;
            // a part: the controller's picture, a key ("[Enter]": its name in a key's outline) or a word
            var parts = new List<(Bitmap? bmp, FormattedText? txt, bool key)>();
            foreach (var b in button.Split(' '))
            {
                if (b.Length > 2 && b[0] == '[' && b[^1] == ']') { parts.Add((null, T(b[1..^1], fs * 0.78, Th.Text, face: Medium), true)); continue; }
                var bmp = PromptFile.TryGetValue(b, out var n) && n != "" ? Prompts.Get(n) : null;
                parts.Add(bmp != null ? (bmp, null, false) : (null, T(b, fs, Th.Text, face: Medium), false));
            }
            parts.Add((null, T(what, fs, Th.Text), false));
            for (int i = 0; i < parts.Count; i++)
            {
                var (bmpI, txt, key) = parts[i];
                double w = bmpI != null ? icon : key ? Math.Max(icon, txt!.Width + fs * 0.7) : txt!.Width; double sp = i == parts.Count - 2 ? fs * 0.35 : fs * 0.15;
                double left = Rtl ? x - w : x;
                if (!draw) { }
                else if (bmpI is { } bm) dc.DrawImage(bm, new Rect(bm.Size), new Rect(left, cy - icon / 2, icon, icon));
                else if (key)
                {
                    var cap = new Rect(left, cy - icon / 2, w, icon);
                    dc.DrawRectangle(Br(A(Th.Text, 0.12)), new Pen(Br(A(Th.Text, 0.75)), Math.Max(1, H * 0.0012)), cap, icon * 0.22, icon * 0.22);
                    dc.DrawText(txt!, new Point(cap.X + (w - txt!.Width) / 2, cy - txt.Height / 2));
                }
                else dc.DrawText(txt!, new Point(left, cy - txt!.Height / 2));
                x += (Rtl ? -1 : 1) * (i == parts.Count - 1 ? w : w + sp);
            }
            // the whole item is a button for the mouse
            if (draw && ButtonCode(button) is int code) Hit(new Rect(Math.Min(from, x) - gap / 2, bar.Y, Math.Abs(x - from) + gap, bh), HitKind.Button, code);
            return x + (Rtl ? -1 : 1) * gap;
        }
        foreach (var (button, what) in Help) if (ButtonCode(button) != ExitCode) x = Item(button, what, x, true);
        // Exit: alone at the far end, where it is easy to find
        foreach (var (button, what) in Help) if (ButtonCode(button) == ExitCode)
        {
            double w = Math.Abs(Item(button, what, 0, false)) - gap;
            Item(button, what, Rtl ? W * 0.02 + w : W - W * 0.02 - w, true);
        }
    }
    /// what an item of the bar does when it is clicked: the controller's button it stands for (Exit: closes)
    public const int ExitCode = 1000;
    static int? ButtonCode(string button) => button.Split(' ')[0] switch
    {
        "✕" or "[Enter]" => Pads.South, "○" or "[Esc]" => Pads.East, "□" or "[Tab]" or "[Space]" => Pads.West, "△" or "[F]" => Pads.North,
        "☰" or "[M]" => Pads.Start, "[Alt+F4]" => ExitCode, _ => null,
    };

    // ================= systems: the row (today's look)
    void Carousel(DrawingContext dc)
    {
        var bg = Th.Picture(SysBackground);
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
            if (n < reach * 2 + 1 && (k < -(n - 1) / 2 || k > n / 2)) continue;   // (few systems: each one once, not again on the other side)
            int idx = (((int)baseI + k) % n + n) % n;
            double ad = Math.Abs(d), off = ad <= 1 ? ad * (spacing + margin) : ad * spacing + margin;
            double cx = W / 2 + (Rtl ? -1 : 1) * Math.Sign(d) * off;   // Arabic: the next system is on the left
            double side = ad < 1 ? big + (item - big) * ad : item;
            if (cx + side / 2 < 0 || cx - side / 2 > W) continue;
            var box = new Rect(cx - side / 2, H * 0.5 - side / 2, side, side);
            var s = Systems[idx]; var art = Th.SystemArt(s.Theme); Hit(box, HitKind.System, idx);
            // two sizes of it, whatever its place: small in the row, big for the chosen one and the ones beside it (read before they are chosen)
            if (art != null) { Picture(dc, art, box, at: ad < 1 ? big : item); if (ad is >= 1 and < 3) Images.Get(art, PxW(box, big)); }
            else Text(dc, T(s.FullName, H * 0.03 * Th.TextScale * (side / item) * 0.6, Th.Text, side, 2, Medium, TextAlignment.Center), box, 1, true);
        }
        var cur = Cur!;
        if (!cur.Tile) Text(dc, T(cur.Name == "multiplayer" ? Lang.Tr("العب مع أصحابك", "Play with friends") : LibData.Count(cur.Games.Count), H * 0.032 * Th.TextScale, Th.Text), R(0.02, 0.32, 0.96, 0.04), 2);
    }

    // ================= systems: tiles in rows
    void SystemsGrid(DrawingContext dc)
    {
        Backdrop(dc, SysBackground, Th.SystemsDim);
        const int cols = SysCols; double cw = 0.9 / cols, ch = 0.4, x0 = 0.05, y0 = 0.115;
        using var clip = dc.PushClip(new Rect(0, H * (y0 - 0.01), W, H * (ch * 2 + 0.02)));
        for (int i = 0; i < Systems.Count; i++)
        {
            int r = i / cols, c = i % cols; double y = y0 + (r - SysRow) * ch;
            if (y < y0 - ch || y > y0 + ch * 2) continue;
            var cell = R(x0 + c * cw, y, cw, ch); bool sel = i == Sys;
            var tile = new Rect(cell.X + cell.Width * 0.05, cell.Y + cell.Height * 0.05, cell.Width * 0.9, cell.Height * 0.9);
            Hit(tile.Intersect(new Rect(0, H * (y0 - 0.01), W, H * (ch * 2 + 0.02))), HitKind.System, i);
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
        // the name and maker / year / kind: already large, they keep their size with a handheld's big text (bigger, they ran into each other
        // above the line); the theme's own text size still counts
        double k = 1 / OasisPlay.Library.Theme.DeviceScale;
        Text(dc, T(s.FullName, H * 0.05 * Th.TextScale * k, Th.Text, W * 0.7), R(0.03, 0.04, 0.7, 0.07));
        var label = Mixed(s) && CurGame?.Group is { } d ? d.FullName : Join("  /  ", s.Maker, s.Year, s.Kind);   // (a divided list: the chosen game's device)
        if (label != "") Text(dc, T(label, H * 0.035 * Th.TextScale * k, Th.Text2, W * 0.6), R(0.03, 0.10, 0.6, 0.05));
        var lg = new LinearGradientBrush { StartPoint = new RelativePoint(Rtl ? 1 : 0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(Rtl ? 0 : 1, 0, RelativeUnit.Relative) };
        lg.GradientStops.Add(new GradientStop(Th.Line, 0)); lg.GradientStops.Add(new GradientStop(Th.Line, 0.75)); lg.GradientStops.Add(new GradientStop(A(Th.Line, 0), 1));
        dc.DrawRectangle(lg, null, R(0.03, 0.155, lineW, Math.Max(1.5, H * 0.002) / H));
        int favs = s.Games.Count(g => g.Favorite);
        Text(dc, T(LibData.Count(s.Games.Count) + (favs > 0 ? "   ★ " + favs : ""), H * 0.03 * Th.TextScale * k, Th.Text), R(0.6, 0.105, 0.36, 0.04), 2);
    }
    void GamesList(DrawingContext dc)
    {
        Backdrop(dc, Th.GamesBackground, Th.GamesDim);
        var s = Cur!; Header(dc, 0.36);
        // the names
        double fs = H * 0.035 * Th.TextScale, rowH = fs * 1.5, y0 = H * 0.174; int rows = ListRows;
        var list = R(0.02, 0.174, 0.37, rows * rowH / H);
        using (dc.PushClip(new Rect(list.X, list.Y, list.Width, rows * rowH)))
        {
            int first = (int)Math.Floor(GamePos); double frac = GamePos - first;
            var games = List;
            for (int i = first; i <= first + rows && i < games.Count; i++)
            {
                if (i < 0) continue;
                var g = games[i]; bool sel = i == Game; double y = y0 + (i - GamePos) * rowH;
                if (Starts(games, i, s)) dc.DrawRectangle(Br(A(Th.Text2, 0.45)), null, new Rect(list.X + W * 0.01, y - 1, list.Width - W * 0.02, Math.Max(1.5, H * 0.0015)));   // (a divided list: the next device starts here)
                Hit(new Rect(list.X, y, list.Width, rowH).Intersect(new Rect(list.X, list.Y, list.Width, rows * rowH)), HitKind.Game, i);
                if (sel) dc.DrawRectangle(Br(Th.Selected), null, new Rect(Rtl ? list.Right - W * 0.003 : list.X, y + rowH * 0.12, W * 0.003, rowH * 0.76));
                var name = (g.Favorite ? "★ " : "") + Named(g);
                Text(dc, T(name, fs, sel ? Th.Selected : Th.ListText, list.Width - W * 0.02, 1, Medium), new Rect(list.X + W * 0.01, y + (rowH - fs * 1.32) / 2, list.Width - W * 0.02, rowH));
            }
        }
        var game = CurGame; if (game == null) return;
        // the big picture, and the cover beside the description
        string? GamePic(LibGame? g) => g == null ? null : Th.GameImage switch { "covers" => g.Cover, "titlescreens" => g.Title ?? g.Shot, _ => g.Shot ?? g.Title } ?? g.Cover;
        var pic = GamePic(game);
        // (while the choice moves fast, only pictures already loaded: a game passed by costs nothing)
        bool settled = Settled; DrewSettled = settled;
        var pb = R(0.592 - 0.377 / 2, 0.417 - 0.485 / 2, 0.377, 0.485); Faded(dc, "list " + s.Name, pic, pb); Hit(pb, HitKind.Game, Game);
        var cb = R(0.405, 0.674, 0.1, 0.2);
        foreach (var (file, strength) in Shown("list cover " + s.Name, pic != game.Cover ? game.Cover : null, (int)(cb.Width * Px), true))
        {
            if (Images.Get(file, (int)(cb.Width * Px)) is { } bmp) using (dc.PushOpacity(strength))
            {
                double k = Math.Min(cb.Width / bmp.Size.Width, cb.Height / bmp.Size.Height), w = bmp.Size.Width * k, h = bmp.Size.Height * k;
                dc.DrawImage(bmp, new Rect(bmp.Size), new Rect(Rtl ? cb.Right - w : cb.X, cb.Y, w, h));   // (top corner, next to the description)
            }
        }
        Ready(pb, GamePic(Beside(1)), GamePic(Beside(-1))); Ready(cb.WithHeight(1), Beside(1)?.Cover, Beside(-1)?.Cover);
        // the description: scrolls up slowly when it is longer than its box (4.5 s after the game is chosen, back to the top 7 s after the end)
        if (game.Desc != "")
        {
            var box = R(0.515, 0.674, 0.264, 0.235); double dfs = H * 0.032 * Th.TextScale;
            var ft = T(game.Desc, dfs, Th.Text, box.Width, 0, Regular, !English(game.Desc) ? TextAlignment.Right : TextAlignment.Left, dfs * 1.45);
            box = new Rect(box.X, box.Y, box.Width, Math.Max(dfs * 1.45, Math.Floor(box.Height / (dfs * 1.45)) * dfs * 1.45));   // (no half line at the bottom)
            double over = ft.Height - box.Height, offY = 0;
            if (over > 0)
            {
                double t = (DateTime.Now - GameSince).TotalSeconds - 4.5, speed = dfs * 0.6;
                if (t > 0) { Scrolling = t * speed < over; offY = Math.Min(t * speed, over); if (t * speed > over + speed * 7) GameSince = DateTime.Now; }
            }
            using (dc.PushClip(box))
            {
                // more below: the last line fades out, so it shows it goes on; scrolled: the first line fades in (no letters cut flat)
                bool below = ft.Height - offY > box.Height + 1, above = offY > 0.5;
                if (below || above)
                {
                    var fade = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative) };
                    double f = Math.Min(0.5, dfs * 1.45 / box.Height); var faint = Color.FromArgb(40, 0, 0, 0);
                    fade.GradientStops.Add(new GradientStop(above ? faint : Colors.Black, 0)); fade.GradientStops.Add(new GradientStop(Colors.Black, above ? f : 0));
                    fade.GradientStops.Add(new GradientStop(Colors.Black, below ? 1 - f : 1)); fade.GradientStops.Add(new GradientStop(below ? faint : Colors.Black, 1));
                    using (dc.PushOpacityMask(fade, box)) dc.DrawText(ft, new Point(box.X, box.Y - offY));
                }
                else dc.DrawText(ft, new Point(box.X, box.Y - offY));
            }
        }
        // the info boxes
        double fy = 0.174; var items = new List<(string label, string value, double stars)>
        {
            (Lang.Tr("التقييم", "Rating"), "", game.Rating),
            (Lang.Tr("سنة الإصدار", "Released"), game.Year, -1),
            (Lang.Tr("اللاعبين", "Players"), PlayersText(game.Players), -1),
            (Lang.Tr("النوع", "Genre"), game.Genre, -1),
            (Lang.Tr("المطوّر", "Developer"), game.Developer, -1),
            (Lang.Tr("الناشر", "Publisher"), game.Publisher, -1),
            (Lang.Tr("آخر مرة لعبتها", "Last played"), LastPlayed(game.LastPlayed), -1),
        };
        double mfs = H * 0.03 * Th.TextScale;
        var lineR = R(0.88 - 0.085, 0.155, 0.17, Math.Max(1.5, H * 0.002) / H); dc.DrawRectangle(Br(Th.Line), null, lineR);
        double d = OasisPlay.Library.Theme.DeviceScale;   // (a handheld's big text: the boxes taller with it)
        foreach (var (label, value, stars) in items)
        {
            var p = R(0.88 - 0.085, fy, 0.17, 0.08 * d); dc.DrawRectangle(Br(Th.Panel), null, p, Th.Corner, Th.Corner);
            Text(dc, T(label, mfs, Th.Label, p.Width * 0.96, 1, Regular, TextAlignment.Center), new Rect(p.X, p.Y + H * 0.004 * d, p.Width, H * 0.035 * d), 1);
            var vb = new Rect(p.X, p.Y + H * 0.038 * d, p.Width, H * 0.035 * d);
            if (stars >= 0) Stars(dc, new Point(p.Center.X, vb.Y + vb.Height / 2), H * 0.014, stars);
            else Text(dc, T(value == "" ? "-" : value, mfs, Th.Text, p.Width * 0.96, 1, Regular, TextAlignment.Center), vb, 1);
            fy += 0.0828 * d;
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
        if (v.Length < 8 || !DateTime.TryParseExact(v[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return Lang.Tr("ولا مرة", "Never");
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
        Backdrop(dc, Th.GamesBackground, Th.GamesDim);
        var s = Cur!; Header(dc, 0.94); var games = List;
        double ax = 0.03, aw = 0.94, ay = 0.18, ah = 0.62, cw = aw / Cols, rh = ah / GridRows;
        var area = R(ax, ay, aw, ah);
        using (dc.PushClip(new Rect(0, area.Y - H * 0.008, W, area.Height + H * 0.016)))
        {
            int firstRow = (int)Math.Floor(GamePos); var starts = RowStarts;
            for (int r = firstRow; r <= firstRow + GridRows; r++)
            {
                if (r < 0 || r >= starts.Count) continue;
                int end = r + 1 < starts.Count ? starts[r + 1] : games.Count;
                if (Starts(games, starts[r], s)) dc.DrawRectangle(Br(A(Th.Text2, 0.45)), null, new Rect(area.X, area.Y + (r - GamePos) * area.Height / GridRows - Math.Max(1, H * 0.001), area.Width, Math.Max(1.5, H * 0.0015)));   // (the next device's shelf)
                for (int c = 0; c < end - starts[r]; c++)
                {
                    int i = starts[r] + c;
                    var g = games[i]; bool sel = i == Game;
                    var cell = R(ax + c * cw, ay + (r - GamePos) * rh, cw, rh);
                    double pad = sel ? 0.02 : 0.07;
                    var box = new Rect(cell.X + cell.Width * pad, cell.Y + cell.Height * pad, cell.Width * (1 - 2 * pad), cell.Height * (1 - 2 * pad));
                    Hit(cell.Intersect(area), HitKind.Game, i);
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
                        Text(dc, T(Named(g), H * 0.022 * Th.TextScale, Th.Text, box.Width * 0.9, 3, Medium, TextAlignment.Center), box, 1, true);
                    }
                }
            }
        }
        var game = CurGame; if (game == null) return;
        // the chosen game's name, a line of facts and its description under the covers
        Text(dc, T((game.Favorite ? "★ " : "") + Named(game), H * 0.04 * Th.TextScale, Th.Selected, W * 0.9, 1, Medium), R(0.03, 0.81, 0.94, 0.06));
        var facts = Join("  ·  ", game.Year, game.Genre, PlayersText(game.Players), game.Developer);
        Text(dc, T(facts, H * 0.026 * Th.TextScale, Th.Text2, W * 0.94), R(0.03, 0.865, 0.94, 0.035));
    }

    // ================= shared pieces of the new layouts (places in 1920 x 1080 units, scaled to the screen's height)
    double U => H / 1080;
    /// the unit for text: larger on a handheld's own small screen with "big text" chosen (OasisPlay.Library.Theme.DeviceScale)
    double UT => U * OasisPlay.Library.Theme.DeviceScale;
    /// a box x units from the start side (the right in Arabic)
    Rect S(double x, double y, double w, double h) => Rtl ? new Rect(W - (x + w) * U, y * U, w * U, h * U) : new Rect(x * U, y * U, w * U, h * U);
    /// a box x units from the end side (the left in Arabic)
    Rect E(double x, double y, double w, double h) => Rtl ? new Rect(x * U, y * U, w * U, h * U) : new Rect(W - (x + w) * U, y * U, w * U, h * U);
    string? SysBackground => Ramadan ? Th.RamadanBackground ?? Th.SystemsBackground : Th.SystemsBackground;
    /// the theme's picture over the whole screen, darker by dim (the theme's background colour over it)
    void Backdrop(DrawingContext dc, string? file, double dim)
    {
        if (Th.Picture(file) is { } bg) Picture(dc, bg, new Rect(0, 0, W, H), fill: true);
        if (dim > 0) dc.DrawRectangle(Br(A(Th.Background, dim)), null, new Rect(0, 0, W, H));
        if (Th.Glitter) Glitter(dc);
    }
    /// darker towards one side: stops (where across 0..1 from the start side, how dark)
    void Shade(DrawingContext dc, params (double at, double dark)[] stops)
    {
        var lg = new LinearGradientBrush { StartPoint = new RelativePoint(Rtl ? 1 : 0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(Rtl ? 0 : 1, 0, RelativeUnit.Relative) };
        foreach (var (at, dark) in stops) lg.GradientStops.Add(new GradientStop(A(Th.Background, dark), at));
        dc.DrawRectangle(lg, null, new Rect(0, 0, W, H));
    }
    void ShadeUp(DrawingContext dc, double dark, double upTo)
    {
        var lg = new LinearGradientBrush { StartPoint = new RelativePoint(0, 1, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 0, RelativeUnit.Relative) };
        lg.GradientStops.Add(new GradientStop(A(Th.Background, dark), 0)); lg.GradientStops.Add(new GradientStop(A(Th.Background, 0), upTo));
        dc.DrawRectangle(lg, null, new Rect(0, 0, W, H));
    }
    /// a soft light of the system's own colour behind its picture
    void Glow(DrawingContext dc, string hex, Rect around, double strength)
    {
        if (!Color.TryParse("#" + hex, out var col)) return;
        var rg = new RadialGradientBrush(); rg.GradientStops.Add(new GradientStop(A(col, strength), 0)); rg.GradientStops.Add(new GradientStop(A(col, 0), 1));
        dc.DrawEllipse(rg, null, around.Center, around.Width / 2, around.Height / 2);
    }
    /// a paragraph from the start side of the box; returns its height
    double Para(DrawingContext dc, string s, double size, Color c, Rect box, int lines, Typeface? face = null, double lineH = 0)
    {
        if (s == "") return 0;
        if (Rtl && s.Length <= 90 && English(s) && s.Any(char.IsAsciiLetter))
        {
            // a game's English name at the right edge: its lines broken here (the text's own break leaves the space in, and the line off the edge),
            // a favourite's star at the start of the Arabic line
            bool star = s.StartsWith("★ "); var rows = new List<string> { "" };
            foreach (var word in s[(star ? 2 : 0)..].Trim('\u2068', '\u2069').Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string more = rows[^1] == "" ? word : rows[^1] + " " + word;
                if (rows[^1] == "" || rows.Count == lines || T(more + (star && rows.Count == 1 ? " ★" : ""), size, c, 0, 1, face).Width <= box.Width) rows[^1] = more; else rows.Add(word);
            }
            if (star) rows[0] += " ★";
            s = string.Join('\n', rows);
        }
        var ft = T(s, size, c, box.Width, lines, face ?? Regular, (s.Length > 90 ? !English(s) : Rtl) ? TextAlignment.Right : TextAlignment.Left, lineH);
        dc.DrawText(ft, new Point(box.X, box.Y)); return ft.Height;
    }
    /// a text with no Arabic in it (a story still only in English): on an Arabic screen it keeps its own direction, so it is cut at its end and not over the cover
    static bool English(string s) => !s.Any(c => c is >= '؀' and <= 'ۿ');
    /// one line from the start side; returns its height
    double Line(DrawingContext dc, string s, double size, Color c, Rect box, Typeface? face = null)
    {
        if (s == "") return 0;
        var ft = T(s, size, c, box.Width, 1, face ?? Regular); Text(dc, ft, box); return ft.Height;
    }
    /// five stars from the start side
    void StarsFrom(DrawingContext dc, Rect line, double r, double rating)
    {
        if (rating < 0) return;
        double first = Rtl ? line.Right - r - r * 2.3 * 4 : line.X + r;   // (the row's left star; filled from the left like a bar)
        Stars(dc, new Point(first + r * 2.3 * 2, line.Y + r), r, rating);
    }
    static string PlayersText(string p)
    {
        if (p == "") return "";
        var n = p.Contains('-') ? p[(p.IndexOf('-') + 1)..] : p;
        if (Lang.En) return n == "1" ? "1 player" : $"{p} players";
        return n switch { "1" => "لاعب واحد", "2" => "لاعب أو اثنين", _ => $"حتى {n} لاعبين" };
    }
    /// a game's name in its own direction (in Arabic "007 - Tomorrow Never Dies" would read "Tomorrow Never Dies - 007")
    string Named(LibGame g) => Rtl ? "\u2068" + g.Name + "\u2069" : g.Name;
    string GameFacts(LibGame g) => Join("  ·  ", g.Developer, g.Year, g.Genre, PlayersText(g.Players));
    /// a picture inside a photo's white border, turned a little (deg: to the end side in Arabic, mirrored in English)
    void Photo(DrawingContext dc, string? file, Rect box, double deg, double border, bool fill = true, bool frame = true)
    {
        var c = box.Center; double a = (Rtl ? deg : -deg) * Math.PI / 180;
        using (dc.PushTransform(Matrix.CreateTranslation(-c.X, -c.Y) * Matrix.CreateRotation(a) * Matrix.CreateTranslation(c.X, c.Y)))
        {
            dc.DrawRectangle(Br(Color.FromArgb(90, 0, 0, 0)), null, box.Translate(new Vector(0, border * 1.6)).Inflate(border * 0.6), border, border);   // (its shadow)
            if (frame) { dc.DrawRectangle(Br(Th.Text), null, box); Faded(dc, "photo " + Cur!.Name, file, box.Deflate(border), fill); }
            else Faded(dc, "small photo " + Cur!.Name, file, box, fill);
        }
    }
    /// items down a curve on the start side (the chosen one in the middle, the others smaller and fainter towards the ends)
    void Wheel(DrawingContext dc, int count, double pos, double cx, double cy, double step, double rad, double bw, double bh, bool wrap, Action<int, bool, Rect, double> draw)
    {
        int baseI = (int)Math.Round(pos);
        foreach (var k in Enumerable.Range(-5, 11).OrderByDescending(Math.Abs))
        {
            int i = baseI + k; double d = i - pos, ad = Math.Abs(d);
            if (!wrap && (i < 0 || i >= count)) continue;
            if (wrap && count < 11 && Math.Abs(k) > count / 2) continue;
            int idx = ((i % count) + count) % count;
            double a = d * step / rad, y = cy + rad * Math.Sin(a), x = cx + rad * (1 - Math.Cos(a)) + ad * 22;
            double sc = ad <= 1 ? 1 - 0.22 * ad : Math.Max(0.55, 0.85 - 0.07 * ad), op = ad <= 1 ? 1 - 0.39 * ad : Math.Max(0.2, 0.75 - 0.14 * ad);
            var box = S(x - bw / 2, y - bh * sc / 2, bw, bh * sc);   // (every name starts on the curve, the far ones smaller)
            if (box.Bottom < 0 || box.Y > H * 0.94) continue;
            using (dc.PushOpacity(op)) draw(idx, ad < 0.5, box, sc);
        }
    }
    void WheelMark(DrawingContext dc, Rect box)
    {
        dc.DrawRectangle(Br(A(Th.Selected, 0.16)), null, box, 8 * U, 8 * U);
        dc.DrawRectangle(Br(Th.Selected), null, new Rect(Rtl ? box.Right - 6 * U : box.X, box.Y, 6 * U, box.Height));
    }

    // ================= systems: "hero" (a row of small ones on top, the chosen one big with its story)
    void SystemsHero(DrawingContext dc)
    {
        var cur = Cur!; int n = Systems.Count;
        Backdrop(dc, SysBackground, Th.SystemsDim);
        Glow(dc, cur.Color, E(-40, 180, 1100, 900), 0.35);
        Shade(dc, (0, 0.85), (0.7, 0.2), (1, 0.1));
        // the row: the chosen one fourth from the start, a little bigger, with a white edge
        int baseI = (int)Math.Floor(SysPos);
        for (int k = -4; k <= 12; k++)
        {
            int i = baseI + k; double d = i - SysPos, ad = Math.Abs(d); if (d + 3 < -1.2) continue;
            double size = 116 + 24 * Math.Max(0, 1 - ad), x = 90 + (d + 3) * 150 - (size - 116) / 2, y = 54 - (size - 116) / 2;
            if ((x + size) * U > W) break;
            int idx = ((i % n) + n) % n; var box = S(x, y, size, size); bool sel = ad < 0.5; Hit(box, HitKind.System, idx);
            using (dc.PushOpacity(sel ? 1 : 0.72))
            {
                dc.DrawRectangle(Br(Color.FromArgb((byte)(sel ? 46 : 18), 255, 255, 255)), sel ? new Pen(Br(Th.Selected), 4 * U) : null, box, 22 * U, 22 * U);
                // (a theme with white logos of its own, Desert: the logo on the glass tile, as wide as the tile allows)
                if (Th.Picture("logos/" + Systems[idx].Name + ".png") is { } lg) Picture(dc, lg, box.Deflate(size * 0.2 * U), at: 112 * U);
                else if (Th.SystemArt(Systems[idx].Theme) is { } art) Picture(dc, art, box.Deflate(size * 0.1 * U), at: 112 * U);
                else Text(dc, T(Systems[idx].FullName, 18 * UT, Th.Text, box.Width * 0.9, 3, Medium, TextAlignment.Center), box, 1, true);
            }
        }
        Text(dc, T(cur.FullName, 22 * UT, Th.Text, 190 * U, 1, Medium), S(90 + 3 * 150 - 37, 210, 190, 30), 1);
        // the chosen one: its picture big at the end side, its story at the start side
        SystemBig(dc, E(70, 250, 900, 700)); Hit(E(70, 250, 900, 700), HitKind.System, Sys);
        double y0 = 330 * U; var col = S(110, 0, 760, 0);
        y0 += Line(dc, cur.FullName, 64 * UT, Th.Text, new Rect(col.X, y0, col.Width, 90 * U), Bold) + 8 * U;
        y0 += Line(dc, Join("  ·  ", cur.Kind, cur.Maker, cur.Year), 28 * UT, Th.Text2, new Rect(col.X, y0, col.Width, 40 * U)) + 18 * U;
        y0 += Para(dc, cur.Desc, 24 * U, Th.Text, new Rect(col.X, y0, col.Width, 0), 5, Regular, 24 * U * 1.7) + 34 * U;
        // the count (or what the tile does) as a pill
        var what = cur.Tile ? (KeyMode ? Lang.Tr("افتح", "Open") : Lang.Tr("✕ افتح", "✕ Open")) : cur.Name == "multiplayer" ? Lang.Tr("العب مع أصحابك", "Play with friends") : LibData.Count(cur.Games.Count);
        var ft = T(what, 27 * UT, Th.SelectedText, 0, 1, Bold); double pw = ft.Width + 80 * U, ph = 70 * U;
        var pill = new Rect(Rtl ? col.Right - pw : col.X, Math.Max(y0, 700 * U), pw, ph);
        dc.DrawRectangle(Br(Th.Selected), null, pill, ph / 2, ph / 2); Text(dc, ft, pill, 1, true); Hit(pill, HitKind.System, Sys);
    }

    /// the chosen system's picture, fading from the one before; the ones beside it are read already
    void SystemBig(DrawingContext dc, Rect box)
    {
        int n = Systems.Count; Faded(dc, "system", Th.SystemArt(Cur!.Theme), box, slow: false);
        foreach (var k in new[] { 1, -1, 2, -2 }) if (Th.SystemArt(Systems[((Sys + k) % n + n) % n].Theme) is { } art) Images.Get(art, PxW(box));
    }

    // ================= systems: "wheel" (names down a curve, the chosen one's picture big beside it)
    void SystemsWheel(DrawingContext dc)
    {
        var cur = Cur!;
        Backdrop(dc, SysBackground, Th.SystemsDim);
        Shade(dc, (0, 0.95), (0.4, 0.6), (0.7, 0.2), (1, 0.15));
        Glow(dc, cur.Color, E(60, 100, 920, 700), 0.4);
        SystemBig(dc, E(110, 120, 820, 600)); Hit(E(110, 120, 820, 600), HitKind.System, Sys);
        var info = E(110, 730, 900, 0); double y0 = info.Y;
        y0 += Line(dc, Join("  ·  ", cur.Maker, cur.Year, cur.Tile ? "" : LibData.Count(cur.Games.Count)), 30 * UT, Th.Text2, new Rect(info.X, y0, info.Width, 44 * U), Bold) + 12 * U;
        Para(dc, cur.Desc, 23 * U, Th.ListText, new Rect(info.X, y0, info.Width, 0), 4, Regular, 23 * U * 1.7);
        Wheel(dc, Systems.Count, SysPos, 380, 500, 112, 1500, 520, 110, true, (i, sel, box, sc) =>
        {
            if (sel) WheelMark(dc, box); Hit(box, HitKind.System, i);
            Text(dc, T(Systems[i].FullName, (sel ? 46 : 40) * sc * UT, sel ? Th.Text : Th.ListText, box.Width - 50 * U, 1, sel ? Bold : Medium), new Rect(box.X + 28 * U, box.Y, box.Width - 56 * U, box.Height), 0, true);
        });
    }

    // ================= games: "hero" (the game's picture over the whole screen, covers in a row under it)
    void GamesHero(DrawingContext dc)
    {
        var s = Cur!; var games = List; var game = CurGame!; bool settled = Settled; DrewSettled = settled;
        var pic = game.Shot ?? game.Title;
        dc.DrawRectangle(Br(Th.Background), null, new Rect(0, 0, W, H));
        if (pic == null && Settled) Backdrop(dc, Th.GamesBackground, Th.GamesDim);
        Faded(dc, "hero " + s.Name, pic, new Rect(0, 0, W, H), fill: true); Ready(new Rect(0, 0, W, H), Beside(1)?.Shot ?? Beside(1)?.Title, Beside(-1)?.Shot ?? Beside(-1)?.Title);
        Shade(dc, (0, 0.92), (0.45, 0.55), (0.75, 0), (1, 0));
        ShadeUp(dc, 0.95, 0.5);
        Line(dc, Place(s), 26 * UT, Th.Text2, S(90, 52, 900, 40));
        Text(dc, T(Lang.Tr($"{Game + 1} من {games.Count}", $"{Game + 1} of {games.Count}"), 24 * UT, Th.Text2), E(90, 56, 400, 36), 2);
        var col = S(90, 0, 840, 0); double y0 = 130 * U;
        y0 += Para(dc, (game.Favorite ? "★ " : "") + Named(game), 76 * U, Th.Text, new Rect(col.X, y0, col.Width, 0), 2, Bold, 76 * U * 1.12) + 10 * U;
        y0 += Line(dc, GameFacts(game), 26 * UT, Th.Text2, new Rect(col.X, y0, col.Width, 40 * U)) + 14 * U;
        if (game.Rating >= 0) { StarsFrom(dc, new Rect(col.X, y0, col.Width, 30 * U), 14 * U, game.Rating); y0 += 42 * U; }
        Para(dc, game.Desc, 25 * U, Th.Text, new Rect(col.X, y0, col.Width, 0), Math.Max(2, (int)((640 * U - y0) / (25 * U * 1.7))), Regular, 25 * U * 1.7);
        // the covers: the chosen one second from the start, bigger, with a white edge
        int baseI = (int)Math.Floor(GamePos);
        for (int k = -2; k <= 12; k++)
        {
            int i = baseI + k; if (i < 0 || i >= games.Count) continue;
            double d = i - GamePos, ad = Math.Abs(d), w = 170 + 40 * Math.Max(0, 1 - ad), h = w * 4 / 3, x = 90 + (d + 1) * 194 + 40 * Math.Clamp(d, 0, 1);
            if (x < -w) continue; if (x * U > W) break;
            var box = S(x, 984 - h, w, h); bool sel = ad < 0.5; var g = games[i]; Hit(box, HitKind.Game, i);
            // a divided list (favourites, multiplayer): a line before a device's first game, the device's name over it
            if (Mixed(s) && g.Group is { } dev && (i == 0 || Starts(games, i, s)))
            {
                if (i > 0) { double pd = d - 1, px = 90 + (pd + 1) * 194 + 40 * Math.Clamp(pd, 0, 1), pw = 170 + 40 * Math.Max(0, 1 - Math.Abs(pd)); dc.DrawRectangle(Br(A(Th.Text2, 0.55)), null, S((px + pw + x) / 2 - 1.5, 984 - 250, 3, 250)); }
                // (as wide as the device's covers: a device with one game had its long name over the next device's;
                // three lines at most, grown upwards: over one cover "Nintendo Entertainment System" needs three, two cut it)
                int n = 1; while (i + n < games.Count && games[i + n].Group == dev) n++;
                var lb = S(x, 0, Math.Max(170, n * 194 - 34), 984 - h - 8); var ft = T(dev.FullName, 19 * UT, Th.Text2, lb.Width, 3, Medium);
                Text(dc, ft, new Rect(lb.X, lb.Bottom - ft.Height, lb.Width, ft.Height));
            }
            var bmp = Images.Get(g.Cover ?? g.Shot, (int)(210 * U * Px));   // (one size, as the chosen one is; a row of twelve: read as they come)
            using (dc.PushOpacity(sel ? 1 : 0.78))
            {
                if (bmp != null)
                {
                    double kk = Math.Min(box.Width / bmp.Size.Width, box.Height / bmp.Size.Height), bw = bmp.Size.Width * kk, bh = bmp.Size.Height * kk;
                    var dst = new Rect(box.Center.X - bw / 2, box.Bottom - bh, bw, bh);
                    using (dc.PushClip(new RoundedRect(dst, Th.Corner * U))) dc.DrawImage(bmp, new Rect(bmp.Size), dst);
                    if (sel) dc.DrawRectangle(null, new Pen(Br(Th.Selected), 4 * U), dst.Inflate(3 * U), Th.Corner * U, Th.Corner * U);
                }
                else
                {
                    dc.DrawRectangle(Br(Th.Panel), sel ? new Pen(Br(Th.Selected), 4 * U) : null, box, Th.Corner * U, Th.Corner * U);
                    Text(dc, T(Named(g), 20 * UT, Th.Text, box.Width * 0.85, 4, Medium, TextAlignment.Center), box, 1, true);
                }
            }
        }
    }

    // ================= games: "wheel" (names down a curve, the game's photos beside it)
    void GamesWheel(DrawingContext dc)
    {
        var s = Cur!; var games = List; var game = CurGame!; bool settled = Settled; DrewSettled = settled;
        Backdrop(dc, Th.GamesBackground, Th.GamesDim);
        Shade(dc, (0, 0.85), (0.5, 0.55), (1, 0.2));
        Line(dc, Place(s), 28 * UT, Th.Text2, S(90, 36, 700, 44), Medium);
        Wheel(dc, games.Count, GamePos, 440, 500, 96, 1600, 640, 86, false, (i, sel, box, sc) =>
        {
            if (sel) WheelMark(dc, box); Hit(box, HitKind.Game, i);
            var g = games[i];
            if (Starts(games, i, s)) dc.DrawRectangle(Br(A(Th.Text2, 0.4 * sc)), null, new Rect(box.X + 30 * U, box.Y - Math.Max(1, H * 0.001), box.Width - 60 * U, Math.Max(1.5, H * 0.0015)));   // (a divided list: the next device)
            Text(dc, T((g.Favorite ? "★ " : "") + Named(g), (sel ? 42 : 38) * sc * UT, sel ? Th.Text : Th.ListText, box.Width - 60 * U, 1, sel ? Bold : Medium), new Rect(box.X + 30 * U, box.Y, box.Width - 60 * U, box.Height), 0, true);
        });
        var pic = game.Shot ?? game.Title ?? game.Cover;
        Photo(dc, pic, E(150, 100, 760, 570), -2, 10 * U); Hit(E(150, 100, 760, 570), HitKind.Game, Game);
        if (game.Cover != null && pic != game.Cover) Photo(dc, game.Cover, E(70, 470, 240, 320), 4, 0, fill: false, frame: false);
        Ready(E(150, 100, 760, 570), Beside(1)?.Shot ?? Beside(1)?.Title, Beside(-1)?.Shot ?? Beside(-1)?.Title);
        var info = E(360, 715, 640, 0); double y0 = info.Y;
        y0 += Line(dc, GameFacts(game), 26 * UT, Th.Text2, new Rect(info.X, y0, info.Width, 40 * U), Medium) + 8 * U;
        if (game.Rating >= 0) { StarsFrom(dc, new Rect(info.X, y0, info.Width, 30 * U), 13 * U, game.Rating); y0 += 38 * U; }
        Para(dc, game.Desc, 22 * U, Th.ListText, new Rect(info.X, y0, info.Width, 0), 4, Regular, 22 * U * 1.65);
    }

    // ================= the menu (☰): at the start side (Arabic: the right) over a darker screen
    void MenuPanel(DrawingContext dc)
    {
        dc.DrawRectangle(Br(Color.FromArgb(140, 0, 0, 0)), null, new Rect(0, 0, W, H));
        var panel = S(0, 0, 600, H / U); dc.DrawRectangle(Br(Th.Background), null, panel); dc.DrawRectangle(Br(Th.Panel), null, panel); Hit(panel, HitKind.MenuPanel, 0);
        Line(dc, Lang.Tr("القائمة", "Menu"), 42 * UT, Th.Text, S(54, 64, 492, 60 * OasisPlay.Library.Theme.DeviceScale), Bold);
        for (int i = 0; i < Menu.Count; i++)
        {
            double k = OasisPlay.Library.Theme.DeviceScale; bool sel = i == MenuSel; var row = S(30, 160 * k + i * 92 * k, 540, 80 * k);
            if (sel) dc.DrawRectangle(Br(Th.Selected), null, row, 14 * U, 14 * U); Hit(row, HitKind.Menu, i);
            Text(dc, T(Menu[i], 29 * UT, sel ? Th.SelectedText : Th.ListText, row.Width - 60 * U, 1, sel ? Bold : Medium), new Rect(row.X + 30 * U, row.Y, row.Width - 60 * U, row.Height), 0, true);
        }
    }
}
