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
    public LibraryView()
    {
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);
        Images.Forgot += f => shapes.TryRemove(f, out _);   // (a new cover under the same name kept the wrong one's shape)
    }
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
    LibSystem? Cur => Found ?? (Systems.Count == 0 ? null : Systems[Math.Clamp(Sys, 0, Systems.Count - 1)]);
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
    public bool Mixed(LibSystem? s) => s != null && s.Name is LibData.Fav or "multiplayer" or LibData.All && SortBy != 3;
    /// a list of every device's games: each cover carries its device's logo
    bool Badged(LibSystem? s) => s != null && s.Name is LibData.Fav or "multiplayer" or LibData.All or LibData.Recent or LibData.Search;
    /// the list's name, and in a divided list the chosen game's device with it ("ألعاب جماعية  ·  Sony PlayStation")
    string Place(LibSystem s) => Mixed(s) && CurGame?.Group is { } d ? s.FullName + "  ·  " + d.FullName : s.FullName;
    /// in a divided list: the i-th game is the first of its device (a line before it, its device's name over it)
    bool Starts(List<LibGame> games, int i, LibSystem s) => Mixed(s) && i > 0 && i < games.Count && games[i].Group != games[i - 1].Group;

    // ---------------- the menu (the window moves the choice in it); the game's page: GamePage.cs
    public bool MenuOpen; public int MenuSel; public List<string> Menu = new(); public List<bool> MenuOff = new(); public string MenuTitle = ""; public int MenuPins;   // (MenuOff: a line that does nothing here, greyed, so the menu keeps its lines in every view)

    // ---------------- the mouse: what is where, as drawn last (the window looks a click up here; the last one drawn is on top)
    public enum HitKind { System, Game, Menu, MenuPanel, PageButton, Option, Button, Chip, Top, SysGame, PageTab, OptArrow, ModOpt, ModOptArrow }
    public readonly List<(Rect box, HitKind kind, int i)> Hits = new();
    void Hit(Rect box, HitKind kind, int i) { if (box.Width > 0 && box.Height > 0) Hits.Add((box, kind, i)); if (kind == HitKind.Game && i == Game && Look != "shelves") coverNow = box; }
    public (HitKind kind, int i)? HitAt(Point p) => HitOn(p) is { } h ? (h.kind, h.i) : null;
    (Rect box, HitKind kind, int i)? HitOn(Point p)
    {
        // (a tile or a cover drawn on under the bar at the top or the bottom is not there for the mouse: an empty place of the bar chose it,
        // and the window could not be moved by the bar)
        bool bar = p.Y < Ds.TopBarH * U || p.Y > H - Ds.HintBarH * U;
        for (int j = Hits.Count - 1; j >= 0; j--) if (Hits[j].box.Contains(p) && !(bar && Hits[j].kind is HitKind.System or HitKind.SysGame or HitKind.Game)
            && (Hits[j].kind != HitKind.Chip || ChipsBox.Contains(p))) return Hits[j];   // (a chip moved out past the end of its strip took the click of the button beside it)
        return null;
    }
    /// the keyboard or the mouse was used last (not a controller): the bar shows the keys, and an Exit button
    public bool KeyMode;
    /// the mouse was used last (MouseMoved.cs): no focus ring and no tile lit as chosen; what is under the pointer gets a light mark (Soft)
    public static bool MouseMode => MouseMoved.Mouse;
    public Point? MouseAt;   // where the pointer is in the view (null: not in it)
    (Rect box, HitKind kind, int i)? under;   // what it is on, by the last picture drawn
    (Rect box, HitKind kind, int i)? UnderNow()
    {
        return MouseMode && MouseAt is { } p && Busy == null ? HitOn(p) : null;
    }
    /// the pointer is on something else than the picture shows
    public bool UnderChanged() => UnderNow() != under;
    bool Over(HitKind kind, int i) => under is { } u && u.kind == kind && u.i == i;
    bool Over(Rect box, HitKind kind, int i) => Over(kind, i) && box.Contains(MouseAt!.Value);   // (the same game can stand in two places)
    /// the light mark under the pointer: a thin quiet line and a breath of light on the thing itself, nothing around it
    void Soft(DrawingContext dc, Rect box, double r) => dc.DrawRectangle(Br(A(Colors.White, Day ? 0.16 : 0.07)), Ds.Pen(Br(A(Th.Text, Day ? 0.45 : 0.55)), Math.Max(1, 1.5 * U)), box, r, r);
    void Soft(DrawingContext dc, Rect box, double r, HitKind kind, int i) { if (Over(box, kind, i)) Soft(dc, box, r); }
    /// the pills, tabs and rows with no look of their own under the pointer (the round buttons, the tiles and the covers draw theirs)
    void SoftHits(DrawingContext dc)
    {
        if (under is not { } u || u.kind is not (HitKind.Chip or HitKind.PageTab or HitKind.Option or HitKind.ModOpt) && !(u.kind == HitKind.PageButton && u.i is 0 or 1 or 2 or 9)) return;
        for (int j = Hits.Count - 1; j >= 0; j--)
            if (Hits[j].kind == u.kind && Hits[j].i == u.i && Hits[j].box.Contains(MouseAt!.Value)) { Soft(dc, Hits[j].box, u.kind is HitKind.Option or HitKind.ModOpt ? Ds.RCard * U : Hits[j].box.Height / 2); return; }
    }
    /// the grid's and the shelves' rows as the wheel left them: they stay there when a cover is clicked (the choice had them slide away
    /// from under the pointer); a key, a controller, another list, size or choice made elsewhere: the chosen one's row again
    (int row, object list, int choice, int cols)? held;
    int? HeldRow(object list, int choice, int cols) => MouseMode && held is { } h && ReferenceEquals(h.list, list) && h.choice == choice && h.cols == cols ? h.row : null;
    int rowAbove, rowsEnd;   // (the rows over the one in sight, and how far they go: GamesGrid, SystemsShelves)
    bool GridOn => InGames && !InPage && Look == "grid" && Query == null;
    bool TilesOn => !InGames && Look == "shelves";
    /// the wheel: a whole row down (1) or up (-1), the choice stays. false: this screen moves its choice instead
    public bool WheelRows(int by)
    {
        if (MenuOpen || !GridOn && !TilesOn) return false;
        double at = GridOn ? GameTarget() : HeldRow(Systems, Sys, ShelfCols) ?? Sys / Math.Max(1, ShelfCols);
        int to = Math.Clamp((int)Math.Clamp(at, rowAbove, rowAbove + rowsEnd) + by, rowAbove, rowAbove + rowsEnd);
        if (GridOn) GamePos = Math.Clamp(GamePos, rowAbove, rowAbove + rowsEnd); else shelfRow = Math.Clamp(shelfRow, rowAbove, rowAbove + rowsEnd);   // (from what is seen, no notch lost at the ends)
        HoldRow(to); return true;
    }
    /// the keys or the controller: the chosen one's row again, also when the mouse is taken up after them
    public void LetGo() => held = null;
    void HoldRow(int row) => held = GridOn ? (row, List, Game, Math.Max(1, GridCols)) : (row, Systems, Sys, Math.Max(1, ShelfCols));
    /// a tile clicked in the shelves: it opens, and the rows are where they were when its games are left again
    public void ChooseTile(int sys) { int row = HeldRow(Systems, Sys, ShelfCols) ?? Sys / Math.Max(1, ShelfCols); Sys = sys; if (MouseMode && TilesOn) HoldRow(row); }
    /// a cover clicked in the grid: it is the chosen one, the rows stay where they are
    public void ChooseHere(int game) { int row = (int)GameTarget(); Game = game; if (MouseMode && GridOn) HoldRow(row); }

    // ---------------- layout numbers the window needs to move around
    /// the value GamePos goes to: the chosen game (the row draws around it: it moves, the screen follows). In the grid: the chosen game's
    /// ROW (GamePos counts rows there): a step to the side in the same row moves nothing. (It was the game, and the grid scrolled by
    /// GamePos / the row's count: every step to the side moved the rows a third of a row with the biggest covers, the view went up and
    /// down as the choice went across the row)
    public double GameTarget() => Cur == null ? 0 : Look == "grid" ? HeldRow(List, Game, Math.Max(1, GridCols)) ?? Game / Math.Max(1, GridCols) : InGames && Look == "shelves" && OwnGames && List.Count > 0 ? (Shelves().Count > 0 ? ShelfNow : 0) : Game;   // (the shelves: the shelf)

    // ---------------- drawing helpers
    readonly Dictionary<Color, IBrush> brushes = new();
    IBrush Br(Color c) { if (!brushes.TryGetValue(c, out var b)) brushes[c] = b = new SolidColorBrush(c).ToImmutable(); return b; }   // (unchangeable: Ds.Pen says why)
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
        // (drawn without the isolate marks: a run that began with one took no Arabic letters from our font behind Segoe UI Variable, only
        // empty boxes; the right-to-left marks between the parts, Join, keep their order)
        FormattedText Make() => new(!Ui.Segoe ? s : s.Replace("⁨", "").Replace("⁩", ""), CultureInfo.CurrentUICulture, rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, face ?? Regular, size, Br(c));
        // one line: its own width (placed by Text()), cut with "..." only when it is longer than the room; a paragraph: wraps in maxW
        ft = Make();
        if (nameEnd <= 0 && rtl) nameEnd = s.Length;   // (an Arabic line of its own: cut the same way; the text's own cutting left only the "…" of a game's story)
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
            ft.TextAlignment = align; if (maxW > 0) { ft.MaxTextWidth = maxW; if (lines > 0) ft.Trimming = TextTrimming.CharacterEllipsis; }   // (lines 0: all of it, never cut: the cut dropped a middle line of an Arabic paragraph)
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
    const double FadeMs = Ds.MsFast;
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

    public bool CardTidy;   // the graphics card gives back what is not on the screen, with the next frame
    public override void Render(DrawingContext dc)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Timing.Once("library: first frame drawn");
        Images.NewFrame(); if (CardTidy) { CardTidy = false; dc.Custom(new Mem.CardTidy()); }   // (a game over the browser: LibraryWindow.Rest)
        under = UnderNow();
        FadeOn = false; Scrolling = false; Hits.Clear(); ChipsBox = ListBox = SideBox = default; Spots.Clear(); MoreFrames = false; vidAsked = false; soundOn = null;
        W = Bounds.Width; H = Bounds.Height; Px = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        Unit = H / Ds.Unit(W, H, Handheld);   // (the one unit of every screen: Design.cs)
        dc.DrawRectangle(Br(Th.Background), null, new Rect(0, 0, W, H));
        // Settings in this window (LibrarySettings.cs): only the top bar shows, Settings' page covers the rest under it
        if (SettingsOn) { Backdrop(dc, Th.GamesBackground, Th.GamesDim); TopBar(dc); FocusRing(dc); Tips(dc); Frames++; LastRenderMs = sw.Elapsed.TotalMilliseconds; return; }
        StateHits.Clear(); OfflineH = Offline ? 40 : 0;
        // no games at all, the first look for them, a list with nothing in it: the state in the middle (LibraryStates.cs)
        if (Empty() is { } state && (NoGames || (InGames && List.Count == 0)))
        { Backdrop(dc, Th.GamesBackground, Th.GamesDim); TopBar(dc); if (!NoGames) Chips(dc); FocusRing(dc); DrawEmpty(dc, state); }
        else if (Systems.Count == 0) { }
        else if (!InGames) Moved(dc, () => Own(dc));
        else if (List.Count == 0)
        {
            Backdrop(dc, Th.GamesBackground, Th.GamesDim); TopBar(dc); Chips(dc); FocusRing(dc);
            Text(dc, T(Found != null ? (Query == "" ? Lang.Tr("اكتب اسم اللعبة أو الجهاز", "Type a game's or a system's name") : Lang.Tr("ما لقيت لعبة بهالاسم. جرّب جزء منه بالإنجليزي", "No game by that name. Try a part of it"))
                : FavOnly ? Lang.Tr("ما عندك مفضلة في هذا الجهاز. اضغط △ على أي لعبة", "No favourites here yet. Press △ on a game")
                : MultiOnly ? Lang.Tr("ما فيه ألعاب جماعية في هذا الجهاز", "No multiplayer games here") : LibData.Count(0), Ds.BoxTitle * UT, Th.Text, face: Medium), new Rect(0, 0, W, H * 0.94), 1, true);
        }
        else Moved(dc, () => Own(dc));   // (in its move when it has just come: LibraryMotion.cs)
        if (Pick == null && Alert == null) SoftHits(dc);
        SoundMark(dc); DrawOffline(dc);   // (the sound's button on the video that plays: LibraryVideo.cs; no internet: a line under the top bar)
        if (Pick == null && Alert == null) Tips(dc); else tips.Clear();   // (the labels of the buttons the mouse or the arrows are on, over the chips)
        Cards(dc); MenuMove(dc);
        HelpBar(dc);
        if (!MenuOpen) NoteBar(dc);   // (a notice from the start's jobs: LibraryTop.cs)
        DrawToast(dc);   // (the controller dropped)
        if (Busy != null)
        {
            dc.DrawRectangle(Br(A(Th.HelpBar, 0.85)), null, new Rect(0, 0, W, H));
            // low on the screen, not in the middle: a question before the game (a card in the middle, over a picture of this) does not cover it
            Text(dc, T(Busy, Ds.PageTitle * UT, Th.Text, face: Medium), new Rect(0, H * 0.8, W, H * 0.09), 1, true);
        }
        Frames++; LastRenderMs = sw.Elapsed.TotalMilliseconds; RenderMsMax = Math.Max(RenderMsMax, LastRenderMs);
        if (UnderChanged()) MoreFrames = true;   // (what is under a still pointer changed: the rows moved)
        if (MoreFrames) TopLevel.GetTopLevel(this)?.RequestAnimationFrame(_ => InvalidateVisual());   // (a ring gliding, a view coming in)
    }
    /// what the screen shows of its own: the devices, their games in the view picked, or a game's page
    void Own(DrawingContext dc)
    {
        if (!InGames) { if (Look == "shelves") SystemsShelves(dc); else if (Look == "wheel") SystemsWheel(dc); else SystemsStage(dc); }   // (the "stage" mockup: Systems.cs; shelves and wheel: LibraryViews.cs)
        else if (InPage) { ShotStart(); Page(dc); ShotOver(dc); }   // (LibraryShot.cs)
        else if (Look == "grid") GamesGrid(dc);   // (the views: LibraryViews.cs)
        else if (OwnGames) { if (Look == "shelves") GamesShelves(dc); else if (Look == "wheel") GamesWheel(dc); else GamesStage(dc); }   // (LibraryGames.cs)
        else GamesRow(dc);
    }

    // ================= the bar at the bottom: the controller's buttons (this pad's pictures) and what they do
    public List<(string button, string what)> Help = new();
    static readonly Dictionary<string, string> PromptFile = new() { ["✕"] = "cross", ["○"] = "circle", ["□"] = "square", ["△"] = "triangle", ["☰"] = "options", ["▣"] = "select", ["◀"] = "left", ["▶"] = "right", ["L1"] = "l1", ["R1"] = "r1", ["L2"] = "l2", ["R2"] = "r2", ["R3"] = "r3", ["L3"] = "l3", ["▲"] = "up", ["▼"] = "down" };
    /// a button's name on the controller in use, for a label in words (L2 on a PlayStation pad, LT on an Xbox one)
    static string PadWord(string b) => Prompts.Set != "xbox" ? b : b switch { "L1" => "LB", "R1" => "RB", "L2" => "LT", "R2" => "RT", "L3" => "LS", "R3" => "RS", "□" => "X", "Select" => "View", _ => b };
    void HelpBar(DrawingContext dc)
    {
        // (one bar for every screen of the games window: the same height, words and button pictures as Settings' bar, Design.cs; the game's
        // page and the menu had their own, from the screen's height: about 40% bigger)
        bool row = !InPage && !MenuOpen && Systems.Count > 0, games = row && InGames;
        double fs = Ds.Hint * UT, bh = Ds.HintBarH * U, icon = Ds.KeyCap * UT, gap = 34 * U;
        var bar = new Rect(0, H - bh, W, bh); dc.DrawRectangle(Br(Th.HelpBar), null, bar);
        dc.DrawRectangle(Br(A(Th.Text, 0.08)), null, new Rect(0, bar.Y, W, Math.Max(1, U)));
        double cy = bar.Y + bh / 2, x = Rtl ? W - 40 * U : 40 * U;
        // the games' row: how many and the order at the start side, the buttons at the end side
        double orderW = 0;
        if (row)
        {
            var real = Systems.Where(LibData.Real).ToList();
            var ct = T(Lang.Tr($"{Lang.Games(real.Sum(s => s.Games.Count))} في {Lang.Systems(real.Count)}", $"{Lang.Games(real.Sum(s => s.Games.Count))} on {Lang.Systems(real.Count)}"), fs, Th.Text2, 0, 1, Medium);
            if (Query != null) ct = T(Query == "" ? Lang.Tr("البحث", "Search") : Lang.Tr("نتايج البحث: ", "Found: ") + LibData.Count(List.Count), fs, Th.Text2, 0, 1, Medium);   // (a search: how many it found)
            dc.DrawText(ct, new Point(Rtl ? x - ct.Width : x, cy - ct.Height / 2)); x += (Rtl ? -1 : 1) * (ct.Width + fs * 0.9);
            if (games) {
            var st = T(Lang.Tr("الترتيب: ", "Order: ") + (Lang.En ? SortNames[SortBy].Split('|')[1] : SortNames[SortBy].Split('|')[0]) + "  ▾", fs * 0.9, Th.Text2, 0, 1, Medium);
            var sp = new Rect(Rtl ? x - st.Width - fs * 1.1 : x, cy - fs * 0.75, st.Width + fs * 1.1, fs * 1.5);
            orderW = sp.Width; dc.DrawRectangle(null, Ds.Pen(Br(A(Th.Text, 0.2)), 1), sp, fs * 0.75, fs * 0.75);
            dc.DrawText(st, new Point(sp.X + fs * 0.55, cy - st.Height / 2)); Hit(sp, HitKind.Top, TopSort); }
        }
        // an item from x on (towards the end side); returns where the next one starts. draw false: only how wide it is
        double Item(string button, string what, double x, bool draw)
        {
            double from = x;
            // a part: the controller's picture, a key ("[Enter]": its name in a key's outline) or a word
            var parts = new List<(Bitmap? bmp, FormattedText? txt, bool key)>();
            foreach (var b in button.Split(' '))
            {
                if (b.Length > 2 && b[0] == '[' && b[^1] == ']') { parts.Add((null, T(b[1..^1], Math.Max(fs * 0.74, Math.Min(12, fs * 0.9)), Th.Text, face: Medium), true)); continue; }   // (the same rule on Windows and Linux: a little under the words, never above them; at least 12 px when the words have room for it)
                // the controller's picture in the text colour (a copy made from its pixels: Ds.Tint), never the bare symbol: ✕ □ ☰ have
                // no letters in Segoe UI Variable or Oasis Sans
                var bmp = PromptFile.TryGetValue(b, out var n) && n != "" && Prompts.Get(n) is { } pb ? Ds.Tint(pb, Th.Text) ?? pb : null;
                parts.Add(bmp != null ? (bmp, null, false) : (null, T(b, fs, Th.Text, face: Medium), b.Length is > 0 and <= 3));   // (no picture: its name in a key's outline)
            }
            parts.Add((null, T(what, fs, Th.Text2, face: Medium), false));
            for (int i = 0; i < parts.Count; i++)
            {
                var (bmpI, txt, key) = parts[i];
                double w = bmpI != null ? icon : key ? Math.Max(icon, txt!.Width + fs * 0.9) : txt!.Width; double sp = i == parts.Count - 2 ? fs * 0.5 : fs * 0.3;
                double left = Rtl ? x - w : x;
                if (!draw) { }
                else if (bmpI is { } bm)
                    dc.DrawImage(bm, new Rect(bm.Size), new Rect(left, cy - icon / 2, icon, icon));   // (already in the text colour)
                else if (key)
                {
                    double capH = Math.Max(icon, txt!.Height + fs * 0.3); var cap = new Rect(left, cy - capH / 2, w, capH);   // (the key's outline around its name, whatever the font's height)
                    dc.DrawRectangle(Br(A(Th.Text, 0.06)), Ds.Pen(Br(A(Th.Text, 0.28)), Math.Max(1, U)), cap, icon * 0.26, icon * 0.26);
                    dc.DrawText(txt!, new Point(cap.X + (w - txt!.Width) / 2, cy - txt.Height / 2));
                }
                else dc.DrawText(txt!, new Point(left, cy - txt!.Height / 2));
                x += (Rtl ? -1 : 1) * (i == parts.Count - 1 ? w : w + sp);
            }
            // the whole item is a button for the mouse
            if (draw && ButtonCode(button) is int code) Hit(new Rect(Math.Min(from, x) - gap / 2, bar.Y, Math.Abs(x - from) + gap, bh), HitKind.Button, code);
            return x + (Rtl ? -1 : 1) * gap;
        }
        if (row)
        {
            // all of them together at the end side, Exit last (no room for all beside the count and the order: without the covers' size)
            double Run(IEnumerable<(string button, string what)> l) { double run = 0; foreach (var (button, what) in l) run = Item(button, what, run, false); return Math.Abs(run) - gap; }
            var help = Help; double room = (Rtl ? x : W - x) - 40 * U - gap - (games ? orderW : 0), total = Run(help);
            if (total > room) { help = help.Where(h => h.button is not ("▣" or "[F3]")).ToList(); total = Run(help); }
            if (total > room) { help = help.Where(h => h.button is not ("L2 R2" or "R2 L2" or "[Ctrl] [−] [+]" or "[+] [−] [Ctrl]")).ToList(); total = Run(help); }
            x = Rtl ? 40 * U + total : W - 40 * U - total;
            foreach (var (button, what) in help) x = Item(button, what, x, true);
            return;
        }
        // the other screens (a game's page, the menu, the systems): the buttons at the end side, as the row and Settings have them, Exit last
        {
            double run = 0; foreach (var (button, what) in Help) run = Item(button, what, run, false);
            double total = Math.Abs(run) - gap; x = Rtl ? 40 * U + total : W - 40 * U - total;
            foreach (var (button, what) in Help) if (ButtonCode(button) != ExitCode) x = Item(button, what, x, true);
            foreach (var (button, what) in Help) if (ButtonCode(button) == ExitCode) x = Item(button, what, x, true);
        }
    }
    /// what an item of the bar does when it is clicked: the controller's button it stands for (Exit: closes)
    public const int ExitCode = 1000, WindowCode = 1001;
    static int? ButtonCode(string button) => button.Split(' ')[0] switch
    {
        "[F11]" => WindowCode, "✕" or "[Enter]" => Pads.South, "○" or "[Esc]" => Pads.East, "□" or "[Tab]" or "[Space]" => Pads.West, "△" or "[F]" => Pads.North,
        "☰" or "[M]" => Pads.Start, "L1" or "R1" or "[Q]" or "[E]" => Pads.R1, "R3" or "[V]" => Pads.R3, "▣" or "[F3]" => Pads.Back, "L3" => Pads.L3, "▲" or "[↑]" => Pads.Up, "[Alt+F4]" => ExitCode, _ => null,
    };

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

    // ================= shared pieces of the new layouts (places in 1920 x 1080 units, scaled to the screen's height)
    double U => H / Unit;
    /// Settings shown under the top bar (the games' own bar, Settings lit in it): the bar's height in pixels, as Render draws it then
    public bool SettingsOn;
    public double SettingsBarPx => Ds.TopBarH * Ds.Unit(Bounds.Width, Bounds.Height, Handheld);
    /// the screen's height in units (Design.cs, the same for every screen): 1160 on a PC or TV screen, 1080 on a small window or a
    /// handheld's own screen. The game's page, the menu, the systems and the bars used 1080 before: 7% bigger than the row and Settings
    double Unit = 1080;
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
        // (one line has its own width, not the box's: at the right edge by hand, or a short Arabic story went to the left)
        dc.DrawText(ft, new Point(lines == 1 && Rtl && !English(s) ? box.Right - ft.Width : box.X, box.Y)); return ft.Height;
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
    string GameFacts(LibGame g) => Join("  ·  ", g.Developer, g.Year, GenreText(g.Genre), PlayersText(g.Players));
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
    // ================= the menu (☰): at the start side (Arabic: the right) over a darker screen
    void MenuPanel(DrawingContext dc, double come)
    {
        dc.DrawRectangle(Br(Color.FromArgb((byte)(140 * come), 0, 0, 0)), null, new Rect(0, 0, W, H));
        using var slide = dc.PushTransform(Matrix.CreateTranslation((Rtl ? 1 : -1) * 500 * U * (1 - come), 0));
        // Settings' side bar: the same see-through panel, a line at its edge, the rows' radius and sizes (medium leaning small)
        var panel = S(0, 0, 500, H / U); dc.DrawRectangle(Br(A(Th.Background, 0.94)), null, panel); Hit(panel, HitKind.MenuPanel, 0);
        dc.DrawRectangle(Br(A(Th.Text, 0.08)), null, S(499, 0, 1, H / U));
        Line(dc, MenuTitle != "" ? MenuTitle : Lang.Tr("القائمة", "Menu"), Ds.PageTitle * UT, Th.Text, S(46, 56, 410, 52 * OasisPlay.Library.Theme.DeviceScale), Bold);
        // (more rows than the screen has room for, the player's own bigger size: the list moves with the chosen one)
        double mk = OasisPlay.Library.Theme.DeviceScale, step = (Ds.RowH + 8) * mk, mTop = 136 * mk, mEnd = H / U - Ds.HintBarH - 16;
        // the last ones (Settings, Exit) stand at the bottom, always seen; the others move above them
        int pins = Math.Min(MenuPins, Menu.Count), moving = Menu.Count - pins; double pinTop = mEnd - pins * step + 8 * mk, mRoom = pinTop - (pins > 0 ? 26 * mk : 0) - mTop, mAll = moving * step;
        double mOff = mAll <= mRoom ? 0 : Math.Clamp((Math.Min(MenuSel, moving - 1) + 0.5) * step - mRoom / 2, 0, mAll - mRoom);
        if (mAll > mRoom)
        {
            // more rows than shown: an arrow where they go on, over the first or under the last (the list just ended there, Exit unseen)
            void MoreSign(double y, bool up) { var pen = Ds.Pen(Br(A(Th.Text, 0.75)), 2.4 * U, lineCap: PenLineCap.Round); double cx = Rtl ? W - 250 * U : 250 * U, h = up ? -4 : 4; var tip = new Point(cx, (y + h) * U); dc.DrawLine(pen, new Point(cx - 11 * U, (y - h) * U), tip); dc.DrawLine(pen, tip, new Point(cx + 11 * U, (y - h) * U)); }
            if (mOff > 1) MoreSign(mTop - 16, true); if (mOff < mAll - mRoom - 1) MoreSign(mTop + mRoom + 8, false);
        }
        if (pins > 0) dc.DrawRectangle(Br(A(Th.Text, 0.10)), null, S(46, pinTop - 13 * mk, 408, 1));
        using (dc.PushClip(mAll <= mRoom ? new Rect(0, 0, W, H) : S(0, mTop - 6, 500, mRoom + 6))) for (int i = 0; i < moving; i++) if (i * step - mOff >= -step && i * step - mOff <= mRoom) MenuRow(i, mTop - mOff + i * step);
        for (int i = moving; i < Menu.Count; i++) MenuRow(i, pinTop + (i - moving) * step);
        void MenuRow(int i, double top)
        {
            double k = mk; bool sel = MouseMode ? Over(HitKind.Menu, i) : i == MenuSel;
            var row = S(24, top, 452, Ds.RowH * k);
            bool off = i < MenuOff.Count && MenuOff[i]; sel &= !off;
            if (sel) dc.DrawRectangle(Ds.AccGrad, null, row, Ds.RCard * U, Ds.RCard * U); Hit(row, HitKind.Menu, i);
            Text(dc, T(Menu[i], Ds.Label * UT, sel ? Ds.AccInkColor : off ? A(Th.Text, 0.32) : Th.Text, row.Width - 52 * U, 1, sel ? Bold : Medium), new Rect(row.X + 26 * U, row.Y, row.Width - 52 * U, row.Height), 0, true);
        }
    }
}
