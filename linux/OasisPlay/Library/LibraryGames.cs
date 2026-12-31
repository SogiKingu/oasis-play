// The games inside a system in the stage, the shelves and the wheel: each view keeps its own look there too (they all fell to the row before).
//   stage    the chosen game's picture or video fills most of the screen from the end side, melting into the background; its name, facts,
//            story and buttons at the start side, and the covers in a strip along the bottom
//   shelves  real shelves, one over the other: what was played last, the favourites, then by kind; the chosen one's shelf is the tall one and
//            the cover opens a panel beside it with the game's picture, words and Play. Every shelf remembers its place
//   wheel    the covers turn on an arc at the start side, a bigger one in the middle; the picture or video and the words beside it
// ○ goes back to that view's systems. The search's results stay in the row. Sizes: units of Design.cs; left is left in both languages.
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    /// the games are drawn by the view's own screen (not while searching: the row)
    public bool OwnGames => SystemsLook && Query == null;

    /// a cover with everything on it (its mark, the star, the console's badge, the ring)
    void CoverAt(DrawingContext dc, LibSystem s, LibGame g, Rect box, bool sel, double strength = 1, bool over = false)
    {
        double r = Th.Corner * U * Math.Clamp(box.Height / (300 * U), 0.55, 1);
        using var op = strength < 1 ? dc.PushOpacity(strength) : default(DrawingContext.PushedState?);
        dc.DrawRectangle(Br(Color.FromArgb(90, 0, 0, 0)), null, box.Translate(new Vector(0, 5 * U)).Inflate(1.5 * U), r, r);
        if (Images.Get(g.Cover ?? g.Shot, (int)(330 * U * Px)) is { } bmp) using (dc.PushClip(new RoundedRect(box, r))) dc.DrawImage(bmp, new Rect(bmp.Size), box);
        else
        {
            dc.DrawRectangle(Br(Th.Panel), null, box, r, r);
            Text(dc, T(Named(g), Math.Min(Ds.Label, box.Height / U * 0.09) * UT, Th.Text, box.Width * 0.85, 4, Medium, TextAlignment.Center), box, 1, true);
        }
        Mark(dc, g, box, r, Badged(s) ? 24 * U : 0);
        if (over) Soft(dc, box, r); if (sel) Ring(dc, box, r, RingOn);
        double st = Math.Clamp(box.Height / U * 0.045, 9, 16) * U; if (g.Favorite) Star(dc, new Point(Rtl ? box.X + st * 1.7 : box.Right - st * 1.7, box.Y + st * 1.7), st);
        if (sel && Badged(s) && (g.Group ?? g.From) is { } dev) Badge(dc, dev, box, true);
    }

    /// Play and the game's round buttons from the start side of a line (y: its middle); words: each one's word under it. Returns how wide it is
    double GameButtons(DrawingContext dc, LibSystem s, LibGame game, double x, double y, bool words, double big = 1)
    {
        var info = RowInfo(s, game); double from = x;
        var l = new List<(string glyph, string word, int code)>();
        l.Add(("\uf1de", Lang.Tr("إعدادات اللعبة", "Game settings"), info?.Settings.Count > 0 ? RowSettings : Pads.West));
        l.Add(("\uf005", game.Favorite ? Lang.Tr("شيلها", "Unfavourite") : Lang.Tr("مفضّلة", "Favourite"), Pads.North));
        if (info?.Cheats != null) l.Add(("\ue2ca", Lang.Tr("الغش", "Cheats"), RowCheats));
        if (info?.Manual != null) l.Add(("\uf02d", Lang.Tr("الدليل", "Manual"), RowManual));
        double ph = Ds.PlayH * big, bs = Ds.ActionH * big, gap = words ? 26 : 14, pw = 190 * big; var play = S(x, y - ph / 2, pw, ph);
        dc.DrawRectangle(Br(A(Ds.AccFrom, 0.25)), null, play.Inflate(5 * U), play.Height / 2 + 5 * U, play.Height / 2 + 5 * U);
        PillButton(dc, play, "\uf04b", Lang.Tr("العب", "Play"), true, false); Hit(play, HitKind.Button, Pads.South); Spot(play, Zone.Buttons, Pads.South, play.Height / 2); x += pw + gap;
        foreach (var (glyph, word, code) in l)
        {
            var c = S(x, y - bs / 2, bs, bs); bool keys = Area == Zone.Buttons && AreaCode == code, hov = Hover == code || keys;
            dc.DrawEllipse(Br(A(Th.Text, hov ? 0.16 : 0.09)), Ds.Pen(Br(A(Th.Text, 0.18)), 1), c.Center, bs / 2 * U, bs / 2 * U);
            if (Hover == code && !keys) Ring(dc, c, bs / 2 * U, Ds.RingHover);
            bool star = code == Pads.North && game.Favorite; IconAt(dc, glyph, Ds.IconL * big * U, star ? Color.Parse("#FFD166") : Th.Text, c.Center, star);
            if (words) { var wt = T(word, Ds.Small * UT, hov ? Th.Text : Th.Text2, 0, 1, hov ? Bold : Medium); dc.DrawText(wt, new Point(c.Center.X - wt.Width / 2, c.Bottom + 8 * U)); }
            Hit(c.Inflate(4 * U), HitKind.Button, code); Spot(c, Zone.Buttons, code, bs / 2 * U); x += bs + gap;
        }
        return x - gap - from;
    }

    /// a game's picture (or video) over most of the screen from the end side, fading out towards the words and what stands under it (picTop:
    /// its top, over: where the covers start, to: the room's end)
    void MeltedPicture(DrawingContext dc, string place, LibGame game, double picTop, double over, double to)
    {
        double picW = W / U * 0.70, picH = picW * 9 / 16, room = to - picTop; if (picH < room * 0.8) { picH = room * 0.8; picW = picH * 16 / 9; }
        var pic = E(0, picTop + Math.Min(0, (over + 60 - picTop - picH) * 0.35), picW, picH);
        LinearGradientBrush Fade(bool across, params (double at, double a)[] st)
        {
            var b = across ? new LinearGradientBrush { StartPoint = new RelativePoint(Rtl ? 1 : 0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(Rtl ? 0 : 1, 0, RelativeUnit.Relative) }
                : new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative) };
            foreach (var (at, a) in st) b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * a), 0, 0, 0), at)); return b;
        }
        double low = Math.Clamp((over - 20 - pic.Y / U) / picH, 0.4, 0.95), from = Math.Max(0, picTop - pic.Y / U) / picH;   // (from: where it comes out from under the bar, never a hard edge there)
        using (dc.PushClip(new Rect(0, picTop * U, W, H)))
        using (dc.PushOpacityMask(Fade(true, (0, 0), (0.12, 0.10), (0.42, 0.85), (0.6, 1), (1, 1)), pic))
        using (dc.PushOpacityMask(Fade(false, (from, 0.0), (from + 0.10, 0.9), (from + 0.18, 1), (Math.Max(from + 0.19, low * 0.7), 1), (low, 0.35), (Math.Min(1, low + 0.12), 0)), pic))
        {
            if ((game.Shot ?? game.Title) is { } shot) Faded(dc, place, shot, pic, fill: true);
            else if (game.Cover is { } cv) using (dc.PushOpacity(0.55)) Faded(dc, place, cv, pic, fill: true);
            GameVideo(dc, game, pic);
        }
    }

    // ================= stage
    void GamesStage(DrawingContext dc)
    {
        var s = Cur!; var games = List; var game = CurGame!; DrewSettled = Settled; double cw = W / U, side = Ds.Margin + 30;
        Backdrop(dc, Th.GamesBackground, Math.Max(Th.GamesDim, 0.35));
        double top = ChipsY + Ds.TopPillH + 14, bottom = Unit - Ds.HintBarH, stripH = Math.Clamp((bottom - top) * 0.21, 120, 200), grow = stripH * 0.25, stripBase = bottom - 30, stripTop = stripBase - stripH - grow;

        // ---- the picture: from the end side, fading out towards the words and the covers
        MeltedPicture(dc, "stage games", game, top - 6, stripTop, bottom);
        TopBar(dc); Chips(dc);

        // ---- the words at the start side, in the middle of the room over the covers
        double infoW = Math.Min(760, cw * 0.38) * U, bandTop = top + 20, bandH = stripTop - 24 - bandTop; var col = new Rect(Rtl ? W - side * U - infoW : side * U, 0, infoW, 0);
        var over = T(WithWords((game.Group ?? game.From ?? s).FullName, game, Lang.Tr($"{Game + 1} من {games.Count}", $"{Game + 1} of {games.Count}")), Ds.Label * UT, AccText, infoW, 1, Bold);
        var nt = T(Named(game), Ds.Hero * 1.15 * UT, Th.Text, infoW, 1, Bold); double nameH = nt.Height; bool two = false;
        double lineH = Ds.Body * UT * 1.7, btnH = Ds.PlayH + 36, wide = T(Named(game), Ds.Hero * 1.15 * UT, Th.Text, 0, 1, Bold).Width;
        if (wide > infoW)
        {
            // (a long name: two lines when they fit, else smaller letters; it was cut at the big sizes)
            if (bandH > 330 || over.Height + nameH * 2 + (54 + Ds.S5 + btnH) * U <= bandH * U) { two = true; nameH *= 2; } else { nt = T(Named(game), Ds.Hero * 1.15 * UT * Math.Max(0.6, infoW / wide * 0.99), Th.Text, infoW, 1, Bold); nameH = nt.Height; }
        }
        double fixedH = over.Height + nameH + 14 * U + 34 * U + Ds.S5 * U + btnH * U;
        int lines = game.Desc == "" ? 0 : Math.Clamp((int)((bandH * U - fixedH - 12 * U) / lineH), 0, 5);
        var story = lines > 0 ? Fit(game.Desc, Ds.Body * UT, infoW, lines, lineH) : ""; double storyH = story == "" ? 0 : (story.Count(c => c == '\n') + 1) * lineH + 12 * U;
        double y = bandTop * U + Math.Max(0, bandH * U - fixedH - storyH) * 0.55;
        Text(dc, over, col.WithY(y)); y += over.Height + 6 * U;
        if (two) Para(dc, Named(game), Ds.Hero * 1.15 * UT, Th.Text, col.WithY(y), 2, Bold); else Text(dc, nt, col.WithY(y)); y += nameH + 8 * U;
        Line(dc, GameFacts(game), Ds.Tab * UT, Th.Text2, col.WithY(y), Medium); y += 34 * U;
        if (story != "") { y += 12 * U; Para(dc, story, Ds.Body * UT, A(Th.Text, 0.84), col.WithY(y), 0, Regular, lineH); y += storyH - 12 * U; }
        y += Ds.S5 * U; GameButtons(dc, s, game, side, y / U + Ds.PlayH / 2, true);

        // ---- the covers: the first ones from the start side, then the chosen one stays third and they pass under it
        double Grow(int i) => Math.Max(0, 1 - Math.Abs(i - GamePos)); double gap = 18;
        double Wd(int i) => (stripH + grow * Grow(i)) * (i >= 0 && i < games.Count ? Shape(games[i]) : 0.75);
        double hold = Math.Min(GamePos, 2), x = side; for (int i = 0; i < 2; i++) x += (Wd(i) + gap) * Math.Clamp(hold - i, 0, 1);
        int first = (int)Math.Floor(GamePos); x -= (GamePos - first) * (Wd(first) + gap);
        while (first > 0 && x > 0) { first--; x -= Wd(first) + gap; }
        for (int i = Math.Max(0, first); i < games.Count && x < cw; i++)
        {
            double h = stripH + grow * Grow(i), w = h * Shape(games[i]); var b = S(x, stripBase - h, w, h); Hit(b, HitKind.Game, i);
            CoverAt(dc, s, games[i], b, i == Game, 0.72 + 0.28 * Grow(i), Over(b, HitKind.Game, i)); if (i != Game && Below(games[i])) MarkBelow(dc, games[i], b.Center.X, b.Bottom + 5 * U, b.Width, Ds.Caption * UT); x += w + gap;   // (the chosen one's words are with its name)
        }
        FocusRing(dc);
    }

    // ================= shelves
    public sealed record Shelf(string Name, List<int> Games);   // (Games: their places in List)
    List<Shelf> shelves = new(); List<LibGame>? shelvesOf; public int ShelfNow; readonly Dictionary<string, int> shelfPlace = new(); readonly Dictionary<string, double> shelfX = new(); DateTime shelfDrawn;
    public readonly List<(Rect box, int shelf, int at)> ShelfHits = new();
    public List<Shelf> Shelves()
    {
        var l = List; if (ReferenceEquals(l, shelvesOf)) return shelves; shelvesOf = l; var s = Cur!; var r = new List<Shelf>(); var all = Enumerable.Range(0, l.Count).ToList();
        var played = all.Where(i => l[i].LastPlayed != "").OrderByDescending(i => l[i].LastPlayed, StringComparer.Ordinal).Take(14).ToList(); var fav = all.Where(i => l[i].Favorite).ToList();
        if (l.Count > 8 && SortBy != 3 && s.Name != LibData.Recent)
        {
            if (played.Count > 0) r.Add(new(Lang.Tr("آخر ما لعبت", "Played last"), played));
            if (fav.Count > 0 && !FavOnly && s.Name != LibData.Fav) r.Add(new(Lang.Tr("المفضلة", "Favourites"), fav));
            // (a list of every console: a shelf for each; one console: by the first kind of each game, the full shelves first)
            string Key(int i) => Mixed(s) ? l[i].Group?.FullName ?? "" : GenreText(System.Text.RegularExpressions.Regex.Split(l[i].Genre, @"\s*[/,;]\s*|\s+-\s+")[0].Trim());
            var by = all.GroupBy(Key).ToList(); var full = by.Where(g => g.Key != "" && (Mixed(s) || g.Count() >= 3)).ToList(); if (!Mixed(s)) full = full.OrderByDescending(g => g.Count()).ToList();
            foreach (var g in full) r.Add(new(g.Key, g.ToList()));
            var rest = by.Except(full).SelectMany(g => g).OrderBy(i => i).ToList(); if (rest.Count > 0) r.Add(new(full.Count > 0 ? Lang.Tr("ألعاب ثانية", "Other games") : Lang.Tr("كل الألعاب", "All games"), rest));
        }
        else r.Add(new(s.Name == LibData.Recent || SortBy == 3 ? Lang.Tr("آخر ما لعبت", "Played last") : Lang.Tr("كل الألعاب", "All games"), all));
        shelves = r; shelfPlace.Clear(); shelfX.Clear(); ShelfNow = 0; ShelfFollow(); return r;
    }
    public int PlaceIn(int shelf) => shelfPlace.TryGetValue(Cur?.Name + "|" + shelf, out var p) ? Math.Clamp(p, 0, Math.Max(0, shelves[shelf].Games.Count - 1)) : 0;
    /// the choice to a shelf's place: the list's chosen game goes with it
    public void ShelfTo(int shelf, int at) { ShelfNow = shelf; shelfPlace[Cur?.Name + "|" + shelf] = Math.Clamp(at, 0, shelves[shelf].Games.Count - 1); Game = shelves[shelf].Games[PlaceIn(shelf)]; }
    /// the game was chosen elsewhere (a search, «اختر لي لعبة», back from a game): its shelf, the first one that has it
    void ShelfFollow()
    {
        int g = Math.Clamp(Game, 0, Math.Max(0, List.Count - 1)); if (ShelfNow < shelves.Count && shelves[ShelfNow].Games[PlaceIn(ShelfNow)] == g) return;
        foreach (int i in new[] { ShelfNow }.Concat(Enumerable.Range(0, shelves.Count))) if (i < shelves.Count && shelves[i].Games.IndexOf(g) is >= 0 and var at) { ShelfTo(i, at); return; }
    }

    void GamesShelves(DrawingContext dc)
    {
        var s = Cur!; var games = List; DrewSettled = Settled; var sh = Shelves(); ShelfFollow(); var game = CurGame!; ShelfHits.Clear();
        Backdrop(dc, Th.GamesBackground, Math.Max(Th.GamesDim, 0.4));
        double cw = W / U, top = ChipsY + Ds.TopPillH + 22, bottom = Unit - Ds.HintBarH, m = Ds.Margin + 20, room = bottom - top;
        double lowH = Math.Clamp(room * 0.205, 110, 220), bigH = sh.Count == 1 ? Math.Clamp(room * 0.52, 210, 520) : Math.Clamp(room * 0.40, 210, 430), head = 40, foot = 58, more = 10;   // (more: over the chosen shelf, whose name is bigger and its cover has the ring)
        double dt = Math.Clamp((DateTime.Now - shelfDrawn).TotalSeconds, 0, 0.1); shelfDrawn = DateTime.Now; bool move = Ds.MotionNow;
        double Tall(int i) => lowH + (bigH - lowH) * Math.Max(0, 1 - Math.Abs(i - GamePos)); double Up(int i) => head + more * (Tall(i) - lowH) / (bigH - lowH); double Block(int i) => Up(i) + Tall(i) + foot;
        // the shelf before the chosen one whole over it (never a slice of one), no empty band under the last one
        double all = 0, before = 0; for (int i = 0; i < sh.Count; i++) { double b = Block(i); all += b; before += b * Math.Clamp(GamePos - i, 0, 1); }
        double y = top - Math.Clamp(before - Math.Min(1, GamePos) * (head + lowH + foot), 0, Math.Max(0, all - room + 10)) + Math.Max(0, room - all) * 0.4;   // (few shelves: near the middle)
        using (dc.PushClip(new Rect(0, (top - 10) * U, W, (room + 10) * U)))
            for (int i = 0; i < sh.Count; i++)
            {
                double h = Tall(i), f = (h - lowH) / (bigH - lowH), y0 = y; y += Block(i); if (y0 > bottom || y < top - 20) continue;
                bool on = i == ShelfNow; int at = PlaceIn(i); var l = sh[i].Games; double plank = y0 + Up(i) + h, gap = 16 + 6 * f;
                // the name and how many; the chosen shelf: which one of them
                var nt = T(sh[i].Name, (Ds.Tab + (Ds.BoxTitle - Ds.Tab) * f) * UT, on ? Th.Text : Th.Text2, 0, 1, on ? Bold : Medium); var hr = S(m, y0, cw - 2 * m, head - 8);
                var ct = T(on ? Lang.Tr($"{at + 1} من {l.Count}", $"{at + 1} of {l.Count}") : l.Count.ToString(), Ds.Small * UT, Th.Text2, 0, 1, Medium);
                Text(dc, nt, hr, 0, true); dc.DrawText(ct, new Point(Rtl ? hr.Right - nt.Width - 14 * U - ct.Width : hr.X + nt.Width + 14 * U, hr.Center.Y - ct.Height / 2 + 2 * U));
                // the glass the covers stand on
                var gl = S(m - 24, plank + 3, cw - 2 * m + 48, 7); dc.DrawRectangle(Br(A(Day ? Colors.White : Th.Text, Day ? 0.75 : 0.10 + 0.08 * f)), Ds.Pen(Br(A(Th.Text, 0.10)), Math.Max(1, U)), gl, 3 * U, 3 * U);
                if (on) dc.DrawRectangle(Br(A(Th.Selected, 0.5 * f)), null, S(m - 24, plank + 3, cw - 2 * m + 48, 1.5));
                // where it stands: the place glides to the chosen one
                string key = s.Name + "|" + i; double pos = shelfX.TryGetValue(key, out var p) ? p : at; pos = !move || Math.Abs(pos - at) < 0.003 || Math.Abs(pos - at) > 12 ? at : at + (pos - at) * Math.Exp(-14 * dt); shelfX[key] = pos; if (pos != at) MoreFrames = true;
                double panW = on ? Math.Min(cw * 0.56, h * 16 / 9 + 470) * f : 0; double Wd(int k) => k >= 0 && k < l.Count ? h * Shape(games[l[k]]) : h * 0.75;
                int k0 = (int)Math.Floor(pos); double fr = pos - k0, x = m + (pos > 0 ? Math.Min(1, pos) * Wd(0) * 0.45 : 0) - fr * (Wd(k0) + gap); while (k0 > 0 && x > 0) { k0--; x -= Wd(k0) + gap; }
                for (int k = Math.Max(0, k0); k < l.Count && x < cw; k++)
                {
                    double w = Wd(k); var b = S(x, plank - h, w, h); bool sel = on && k == at; Hit(b, HitKind.Game, l[k]); if (sel) coverNow = b; ShelfHits.Add((b, i, k));
                    double dark = sel ? 1 : on ? 0.9 : 0.8; if (x < m - 2) dark *= 0.55; CoverAt(dc, s, games[l[k]], b, sel, dark, Over(b, HitKind.Game, l[k]));
                    // (its name under the glass; the chosen one's is in its panel)
                    if (!sel && x >= m - 2) { var cn = T(Named(games[l[k]]), Ds.Caption * UT, on ? A(Th.Text, 0.86) : Th.Text2, w * U, 1, Medium); dc.DrawText(cn, new Point(b.Center.X - cn.Width / 2, (plank + 15) * U)); if (Below(games[l[k]])) MarkBelow(dc, games[l[k]], b.Center.X, (plank + 15) * U + cn.Height, w * U, Ds.Caption * UT); }
                    x += w + gap;
                    if (sel && panW > 40) { ShelfPanel(dc, s, game, x + 6, plank - h, panW, h, f); x += panW + gap + 6; }
                }
            }
        TopBar(dc); Chips(dc); FocusRing(dc);
    }
    /// the panel the chosen cover opens beside it: the picture or video, the words, the buttons
    void ShelfPanel(DrawingContext dc, LibSystem s, LibGame g, double x, double y, double w, double h, double f)
    {
        var box = S(x, y, w, h); double r = Ds.RBox * U; using var op = f < 1 ? dc.PushOpacity(f * f) : default(DrawingContext.PushedState?);
        dc.DrawRectangle(Br(A(Th.Background, Day ? 0.78 : 0.7)), Ds.Pen(Br(A(Th.Text, 0.14)), Math.Max(1, U)), box, r, r);
        double picW = Math.Min(h * 16 / 9, w * 0.62); var pr = S(x + w - picW, y, picW, h);
        using (dc.PushClip(box)) using (dc.PushClip(new RoundedRect(box, r)))
        { dc.DrawRectangle(Br(Day ? Skin.Parse("#E9E2D6") : Skin.Parse("#12151C")), null, pr); if ((g.Shot ?? g.Title) is { } shot) Faded(dc, "shelf game", shot, pr, fill: true); else if (g.Cover is { } cv) Faded(dc, "shelf game", cv, pr.Deflate(14 * U)); GameVideo(dc, g, pr); }
        if (f < 0.9) return;
        double pad = 24, tw = (w - picW - 2 * pad) * U; if (tw < 120 * U) return; var col = new Rect(Rtl ? box.Right - pad * U - tw : box.X + pad * U, 0, tw, 0); double ty = (y + pad - 4) * U, end = (y + h - pad) * U;
        double size = Ds.BoxTitle * 1.1 * UT; bool two = T(Named(g), size, Th.Text, 0, 1, Bold).Width > tw; ty += Para(dc, Named(g), size, Th.Text, col.WithY(ty), two ? 2 : 1, Bold, size * 1.25) + 6 * U;
        foreach (var fact in new[] { Join("  ·  ", CoverMarks.Lines(g)), Join("  ·  ", g.Year, GenreText(g.Genre)), PlayersText(g.Players), g.LastPlayed != "" ? Lang.Tr("لعبتها ", "Played ") + LastPlayed(g.LastPlayed) : "" })
            if (fact != "" && ty + 26 * U < end - Ds.PlayH * U) ty += Line(dc, fact, Ds.Small * UT, Th.Text2, col.WithY(ty), Medium) + 4 * U;
        double lineH = Ds.Small * UT * 1.65, by = end - Ds.PlayH * 0.86 * U; int lines = (int)((by - 14 * U - ty - 8 * U) / lineH);
        if (g.Desc != "" && lines > 0) Para(dc, Fit(g.Desc, Ds.Small * UT, tw, Math.Min(lines, 7), lineH), Ds.Small * UT, A(Th.Text, 0.8), col.WithY(ty + 8 * U), 0, Regular, lineH);
        GameButtons(dc, s, g, x + pad, y + h - pad - Ds.PlayH * 0.43, false, 0.86);
    }

    // ================= wheel
    void GamesWheel(DrawingContext dc)
    {
        var s = Cur!; var games = List; var game = CurGame!; DrewSettled = Settled; double cw = W / U, top = ChipsY + Ds.TopPillH + 16, bottom = Unit - Ds.HintBarH, cy = (top + bottom) / 2, room = bottom - top;
        Backdrop(dc, Th.GamesBackground, Math.Max(Th.GamesDim, 0.4)); Shade(dc, (0, Day ? 0.5 : 0.7), (0.4, 0.2), (1, Day ? 0.4 : 0.55));
        // ---- the covers on the arc: each one leans a little with the turn, the middle one straight and big
        double big = Math.Clamp(room * 0.37, 210, 400), gap = 10, small = Math.Clamp((room - big) / 4 - 1.5 * gap, big * 0.36, big * 0.56),   // (two whole ones over it and two under it)
            cx = Ds.Margin + 60 + big * 0.42;
        using (dc.PushClip(new Rect(0, (top - 6) * U, W, (room + 6) * U)))
            foreach (int i in Enumerable.Range((int)Math.Floor(GamePos) - 5, 12).Where(i => i >= 0 && i < games.Count).OrderByDescending(i => Math.Abs(i - GamePos)))
            {
                double d = i - GamePos, ad = Math.Abs(d), grow = Math.Max(0, 1 - ad), h = small + (big - small) * Ds.Ease(grow), w = h * Shape(games[i]), mw = big * 1.05; if (w > mw) { h *= mw / w; w = mw; }
                double yc = cy + d * (small + gap) + Math.Sign(d) * Math.Min(ad, 1) * (big - small) / 2, xc = cx + big * 0.10 - Math.Pow(ad, 1.6) * 17; if (yc - h / 2 > bottom || yc + h / 2 < top) continue;
                var b = S(xc - w / 2, yc - h / 2, w, h); double lean = d * 5.5 * (Rtl ? 1 : -1) * Math.PI / 180; Hit(b, HitKind.Game, i);
                using (dc.PushTransform(Matrix.CreateTranslation(-b.Center.X, -b.Center.Y) * Matrix.CreateRotation(lean) * Matrix.CreateTranslation(b.Center.X, b.Center.Y))) CoverAt(dc, s, games[i], b, i == Game, ad < 1 ? 1 - ad * 0.1 : Math.Max(0.55, 0.98 - ad * 0.1), Over(HitKind.Game, i));
            }
        // ---- beside it: the picture or the video, then the words under it
        double x0 = cx + big * 0.62 + 70, avail = cw - x0 - Ds.Margin - 30, under = 300, picH = Math.Min(room - under - 40, avail * 9 / 16), picW = picH * 16 / 9;
        if (picH < 170) { under = 220; picH = Math.Clamp(room - under - 30, 120, avail * 9 / 16); picW = picH * 16 / 9; }
        double colW = Math.Max(picW, Math.Min(avail, 620)), x = x0 + (avail - colW) / 2; double lineH = Ds.Body * UT * 1.65;
        var story = game.Desc == "" ? "" : Fit(game.Desc, Ds.Body * UT, colW * U, under >= 300 ? 2 : 1, lineH); double storyH = story == "" ? 0 : (story.Count(c => c == '\n') + 1) * lineH + 10 * U;
        double total = picH * U + 20 * U + Ds.Hero * UT * 1.35 + 34 * U + storyH + 20 * U + (Ds.PlayH + 34) * U, y = cy * U - total / 2;
        ArtCard(dc, "wheel game", game, S(x, y / U, picW, picH), Ds.RBox * U, false, video: true); y += picH * U + 20 * U; var col = S(x, 0, colW, 0);
        var ct = T(Lang.Tr($"{Game + 1} من {games.Count}", $"{Game + 1} of {games.Count}"), Ds.Small * UT, Th.Text2, 0, 1, Medium); dc.DrawText(ct, new Point(Rtl ? col.X : col.Right - ct.Width, y + 14 * U));
        double nameW = col.Width - ct.Width - 20 * U, nk = Math.Clamp(nameW / Math.Max(1, T(Named(game), Ds.Hero * UT, Th.Text, 0, 1, Bold).Width) * 0.99, 0.55, 1);   // (a long name: smaller letters, not cut)
        Line(dc, Named(game), Ds.Hero * nk * UT, Th.Text, new Rect(Rtl ? col.X + ct.Width + 20 * U : col.X, y + Ds.Hero * UT * (1 - nk) * 0.7, nameW, 0), Bold); y += Ds.Hero * UT * 1.35;
        Line(dc, WithWords(Mixed(s) || Badged(s) ? (game.Group ?? game.From)?.FullName ?? "" : "", game, GameFacts(game)), Ds.Tab * UT, Th.Text2, col.WithY(y), Medium); y += 34 * U;
        if (story != "") { Para(dc, story, Ds.Body * UT, A(Th.Text, 0.82), col.WithY(y + 10 * U), 0, Regular, lineH); y += storyH; }
        y += 20 * U; GameButtons(dc, s, game, x, y / U + Ds.PlayH / 2, true);
        TopBar(dc); Chips(dc); FocusRing(dc);
    }
}

public sealed partial class LibraryWindow
{
    /// a button on the games of the stage, the shelves or the wheel; false: as on the row (✕ □ △ ○, the shoulders, the chips and the top bar)
    bool OwnPress(int b, Func<int, int> side)
    {
        if (!v.OwnGames || b is not (Pads.Up or Pads.Down or Pads.Left or Pads.Right or Pads.East)) return false;
        var row = LibraryView.Zone.Row; var btn = LibraryView.Zone.Buttons; int n = v.List.Count; if (n == 0) return false;
        bool stage = v.Look == "stage", shelves = v.Look == "shelves";
        void Go(int to) { if (to != v.Game) { v.Game = to; v.GameSince = DateTime.Now; SetHelp(); } }
        if (v.Area == LibraryView.Zone.Chips && stage && b == Pads.Down) { To(btn, Pads.South); return true; }   // (the stage: the buttons are over the covers)
        if (v.Area == btn)
        {
            if (b == Pads.East || b == Pads.Down && stage) To(row, 0);
            else if (b == Pads.Up) To(LibraryView.Zone.Chips, v.Sys);
            else if (b != Pads.Down)
            {
                // (the wheel: past Play, back to the covers beside it)
                var l = Along(btn); int at = l.IndexOf(v.AreaCode), to = at + (b == Pads.Right ? 1 : -1); if (!stage && side(b) < 0 && (to < 0 || to >= l.Count)) To(row, 0); else Step(btn, b == Pads.Right ? 1 : -1, Pads.South);
            }
            return true;
        }
        if (v.Area != row || b == Pads.East) return false;
        if (stage)
        {
            if (side(b) != 0) Go(Math.Clamp(v.Game + side(b), 0, n - 1)); else if (b == Pads.Up) To(btn, Pads.South);
            return true;
        }
        if (shelves)
        {
            var sh = v.Shelves(); int at = v.ShelfNow; if (b == Pads.Up && at == 0) return false;
            if (side(b) != 0) { int was = v.PlaceIn(at); v.ShelfTo(at, was + side(b)); if (v.PlaceIn(at) == was) return true; }
            else { int to = Math.Clamp(at + (b == Pads.Down ? 1 : -1), 0, sh.Count - 1); if (to == at) return true; v.ShelfTo(to, v.PlaceIn(to)); }
            v.GameSince = DateTime.Now; SetHelp(); return true;
        }
        if (b == Pads.Up && v.Game == 0) return false;   // (the wheel's first one: the chips)
        if (side(b) == 0) Go(Math.Clamp(v.Game + (b == Pads.Down ? 1 : -1), 0, n - 1)); else if (side(b) > 0) To(btn, Pads.South);
        return true;
    }
}
