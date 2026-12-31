// The Desert look (the 2026 redesign): the games in a row of covers, each at its own shape, all standing on one line; the chosen one
// in the middle of the screen, bigger, in a sand ring with a soft glow and its name over it, the others on both sides of it (his ask,
// 0.32.0: it was first from the start side). A list long enough to fill the screen goes round: the last ones stand before the first. Under the row: Play and the game's buttons,
// every one with its word under it (a controller or a child cannot point at a button to read its tip), then the facts and the story.
// In a list of every device (favourites, multiplayer) each cover carries its device's logo on a white badge on its bottom edge.
// Behind everything: soft round glints that drift and twinkle (Glitter), drawn from the time alone, so every frame is the same few numbers.
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    /// the row's cover height (1080 units): the chosen one is grown by up to 65
    const double RowH = 390, RowGrow = 65, RowGap = 30;
    /// over the covers: the chosen one's name (its pill and the gap); under them: Play and the round buttons, their words, the facts and
    /// two lines of the story (from the covers' bottom line)
    const double RowOver = 64, RowUnder = 272, RowStory = 21;
    /// the row goes round (the last game stands before the first, a thin line between them): only when its covers fill the screen, so no
    /// game is ever in sight twice
    public bool RowRound { get; private set; }
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, double> shapes = new();   // a cover's width / height, once its picture was read

    double Shape(LibGame g)
    {
        var f = g.Cover ?? g.Shot; if (f == null) return 0.75;
        if (shapes.TryGetValue(f, out var k)) return k;
        var bmp = Images.Get(f, (int)(260 * U * Px)); if (bmp == null) return 0.75;   // (read as it comes: 3:4 until then)
        return shapes[f] = Math.Clamp(bmp.Size.Width / bmp.Size.Height, 0.55, 1.6);
    }

    void GamesRow(DrawingContext dc)
    {
        var s = Cur!; var games = List; var game = CurGame!; DrewSettled = Settled;
        Backdrop(dc, Th.GamesBackground, Th.GamesDim);
        ShadeUp(dc, 0.75, 0.42);
        // the top: the bar and the systems as chips (LibraryTop.cs), then where we are in this list
        TopBar(dc); Chips(dc);

        // the height: the name over the chosen cover, the covers, Play and its buttons, the facts and the story are one stack, in the
        // middle of the room between the chips and the bottom bar; the covers grow or shrink with the room (a tall 4K window at 150 %
        // left a big empty band under the chips before: the row stayed at the bottom). The chosen cover: about 42 % of the screen's height
        // (more when the player made everything bigger: the words grew and the covers did not).
        double top = ChipsY + Ds.TopPillH + 30, bottom = Unit - Ds.HintBarH - 20, room = bottom - top;
        // (little room, the player's own bigger size: the story goes first, then the facts, before the covers get small)
        double full = 0.78 * (RowH + RowGrow) + RowOver; bool story = room >= full + RowUnder, factsOn = story || room >= full + 196; double under = story ? RowUnder : factsOn ? 196 : 156;
        double k = Math.Clamp(Math.Min((room - under - RowOver) / (RowH + RowGrow), Unit * (0.42 + 0.1 * Math.Clamp(Ds.Scale - 1, 0, 1)) / (RowH + RowGrow)), 0.45, 1.6), rh = RowH * k, rg = RowGrow * k, rgap = RowGap * k;
        double baseY = top + Math.Max(0, (room - under - RowOver - (rh + rg)) / 2) + RowOver + rh + rg;   // (the covers' bottom line)

        // the covers: the chosen one in the middle, the others to both edges of the screen
        int baseI = (int)Math.Floor(GamePos); double frac = GamePos - baseI;
        double Grow(int i) => Math.Max(0, 1 - Math.Abs(i - GamePos));
        // (a place past the list's end: after a game the view goes to the game's own, shorter list while GamePos still glides from the
        // old place; games[i] there closed Oasis Play at the return from every game played as the last ones of "All")
        // (on the way from one to the next the middle of the screen is that much of the way from the one's middle to the other's)
        int n = games.Count; double wide = 0, most = 0; for (int i = 0; i < n && wide < W / U + most; i++) { double w = (rh + rg) * Shape(games[i]); most = Math.Max(most, w); wide += rh * Shape(games[i]) + rgap; }
        RowRound = n > 2 && wide >= W / U + most; int At(int i) => RowRound ? (i % n + n) % n : i;
        double Wr(int i) => (rh + rg * Grow(i)) * (At(i) is >= 0 and var m && m < n ? Shape(games[m]) : 0.75);
        double x = W / U / 2 - Wr(baseI) / 2 - frac * ((Wr(baseI) + Wr(baseI + 1)) / 2 + rgap);
        int first = baseI;
        while ((RowRound || first > 0) && x > 0) { first--; x -= Wr(first) + rgap; }
        Rect chosen = default;
        for (int at = RowRound ? first : Math.Max(0, first); RowRound || at < n; at++)
        {
            int i = At(at); double grow = Grow(at), h = rh + rg * grow, w = h * Shape(games[i]);
            if (x * U > W) break;
            var box = S(x, baseY - h, w, h); var g = games[i]; bool sel = i == Game; Hit(box, HitKind.Game, i);
            // a divided list: a thin line before a device's first cover; a row that goes round: before its first game
            if (Starts(games, i, s) || RowRound && i == 0) dc.DrawRectangle(Br(A(Th.Text2, 0.4)), null, S(x - rgap / 2 - 1, baseY - rh * 0.8, 2, rh * 0.8));
            if (sel) chosen = box;
            var bmp = Images.Get(g.Cover ?? g.Shot, (int)((RowH + RowGrow) * U * Px));
            double r = Th.Corner * U;
            using (dc.PushOpacity(sel ? 1 : 0.62 + 0.38 * grow))
            {
                if (bmp != null) using (dc.PushClip(new RoundedRect(box, r))) dc.DrawImage(bmp, new Rect(bmp.Size), box);
                else
                {
                    dc.DrawRectangle(Br(Th.Panel), null, box, r, r);
                    Text(dc, T(Named(g), Ds.Label * UT, Th.Text, box.Width * 0.85, 4, Medium, TextAlignment.Center), box, 1, true);
                }
                bool dated = sel && g.LastPlayed != ""; Mark(dc, g, box, r, Badged(s) ? 24 * U : dated && CoverMarks.Style == "fade" ? 40 * U : 0, g.Favorite ? 52 * U : 0);
                Soft(dc, box, r, HitKind.Game, i); if (sel) Ring(dc, box, r, RingOn);   // (the one focus ring: Systems.cs Ring)
                if (g.Favorite) Star(dc, new Point(Rtl ? box.X + 30 * U : box.Right - 30 * U, box.Bottom - 30 * U), 17 * U);
                if (Badged(s) && (g.Group ?? g.From) is { } dev) Badge(dc, dev, box, sel);
                if (dated) PlayedTag(dc, g, box);
                if (Below(g)) MarkBelow(dc, g, box.Center.X, box.Bottom + (Badged(s) ? 24 : 10) * U, box.Width, Ds.Small * UT);
            }
            x += w + rgap;
        }

        // the chosen one's name over it
        if (chosen.Width > 0)
        {
            var nt = T(Named(game), Ds.Tab * UT, Th.Text, 700 * U, 1, Bold);
            double pw = nt.Width + 36 * U, ph = 46 * U, px = chosen.Center.X - pw / 2;
            var pill = new Rect(px, chosen.Y - ph - 18 * U, pw, ph);
            dc.DrawRectangle(Br(A(Th.Background, 0.86)), Ds.Pen(Br(A(Th.Text, 0.12)), 1), pill, 12 * U, 12 * U);
            dc.DrawText(nt, new Point(pill.X + (pw - nt.Width) / 2, pill.Y + (ph - nt.Height) / 2));
        }

        // Play and the game's round buttons (only what this game has), centred under the row; the mouse over one: its name over it
        var info = RowInfo(s, game);
        var buttons = new List<(string glyph, string word, int code)>();
        if (info?.Settings.Count > 0) buttons.Add(("\uf1de", Lang.Tr("إعدادات اللعبة", "Game settings"), RowSettings));
        buttons.Add(("\uf005", game.Favorite ? Lang.Tr("شيلها", "Unfavourite") : Lang.Tr("مفضّلة", "Favourite"), Pads.North));
        if (info?.Cheats != null) buttons.Add(("\ue2ca", Lang.Tr("الغش", "Cheats"), RowCheats));
        if (info?.Manual != null) buttons.Add(("\uf02d", Lang.Tr("الدليل", "Manual"), RowManual));
        buttons.Add(("\uf129", Lang.Tr("صفحة اللعبة", "Game page"), Pads.West));
        double bs = Ds.ActionH * U, gap = 30 * U, cy = (baseY + 82) * U;
        // (the words under them never touch: the space grows with the longest pair, English words are wide)
        var wide2 = buttons.Select(b => T(b.word, Ds.Body * UT, Th.Text, 0, 1, Bold).Width).ToList();
        for (int i = 1; i < wide2.Count; i++) gap = Math.Max(gap, (wide2[i - 1] + wide2[i]) / 2 + 18 * UT - bs);
        var playT = T(Lang.Tr("العب", "Play"), Ds.PlayText * UT, Ds.AccInkColor, 0, 1, Bold);
        double playW = Math.Max(190 * U, playT.Width + 110 * U), total = playW + buttons.Count * (bs + gap);
        double cx = (W - total) / 2;
        // in Arabic Play is on the right (read first), the round buttons to its left
        var play = new Rect(Rtl ? cx + total - playW : cx, cy - Ds.PlayH / 2 * U, playW, Ds.PlayH * U);
        dc.DrawRectangle(Br(A(Ds.AccFrom, 0.25)), null, play.Inflate(5 * U), play.Height / 2 + 5 * U, play.Height / 2 + 5 * U);
        dc.DrawRectangle(Ds.AccGrad, null, play, play.Height / 2, play.Height / 2);   // (the one sand gradient of every main button: Design.cs)
        var pi = Icon("\uf04b", Ds.IconM * U, Ds.AccInkColor); double pw2 = playT.Width + 14 * U + pi.Width, px0 = play.Center.X - pw2 / 2;
        dc.DrawText(playT, new Point(Rtl ? px0 + pi.Width + 14 * U : px0, play.Y + (play.Height - playT.Height) / 2));
        Mark(dc, "\uf04b", pi, Ds.IconM * U, Ds.AccInkColor, new Point(Rtl ? px0 : px0 + playT.Width + 14 * U, play.Center.Y - pi.Height / 2));
        Hit(play, HitKind.Button, Pads.South); Spot(play, Zone.Buttons, Pads.South, play.Height / 2);
        double bx = Rtl ? play.X - gap - bs : play.Right + gap;
        foreach (var (glyph, word, code) in buttons)
        {
            var c = new Rect(bx, cy - bs / 2, bs, bs);
            bool hov = Hover == code || (Area == Zone.Buttons && AreaCode == code);   // (the arrows on it: as the mouse over it)
            dc.DrawEllipse(Br(A(Th.Text, hov ? 0.14 : 0.07)), Ds.Pen(Br(A(Th.Text, 0.16)), 1), c.Center, bs / 2, bs / 2);
            if (Hover == code && !(Area == Zone.Buttons && AreaCode == code)) Ring(dc, c, bs / 2, Ds.RingHover);   // (the mouse: the ring, lighter; the arrows: FocusRing)
            IconAt(dc, glyph, Ds.IconL * U, code == Pads.North && game.Favorite ? Color.Parse("#FFD166") : Th.Text, c.Center, code == Pads.North && game.Favorite);
            var wt = T(word, Ds.Body * UT, hov ? Th.Text : Th.Text2, 0, 1, hov ? Bold : Medium); dc.DrawText(wt, new Point(c.Center.X - wt.Width / 2, c.Bottom + 10 * U));   // (18: 16 was hard to read from the sofa)
            Hit(new Rect(c.X - 8 * U, c.Y, c.Width + 16 * U, c.Height + 40 * U), HitKind.Button, code); Spot(c, Zone.Buttons, code, bs / 2);
            bx += (Rtl ? -1 : 1) * (bs + gap);
        }

        // the facts and the story, centred
        var facts = T(GameFacts(game), Ds.Hint * UT, Th.Text2, W * 0.7, 1);
        if (factsOn) dc.DrawText(facts, new Point((W - facts.Width) / 2, (baseY + 162) * U));
        if (story && game.Desc != "")
        {
            double dw = Math.Min(W * 0.66, 1240 * U);
            var d = T(Fit(game.Desc, RowStory * UT, dw, 2, RowStory * UT * 1.5), RowStory * UT, A(Th.Text, 0.8), dw, 0, Regular, TextAlignment.Center, RowStory * UT * 1.5);   // (Fit: the text's own cut mixed up an Arabic story's words, and a short first paragraph was all there was)
            dc.DrawText(d, new Point((W - dw) / 2, (baseY + 198) * U));
        }
        FocusRing(dc);
    }

    /// the chosen game's ring: faint while the arrows are on the chips, the top bar or the buttons (their own ring shows where)
    double RingOn => Area == Zone.Row ? 1 : 0.35;

    public const int RowSettings = 2001, RowCheats = 2002, RowManual = 2003;
    readonly Dictionary<LibGame, GameInfo?> rowInfo = new();
    /// a game was packed smaller under another name: the same game, in every list it is in
    public void Renamed(string was, string now)
    {
        bool Same(string f) { try { return f != "" && Path.GetFullPath(f).Equals(was, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal); } catch { return false; } }
        was = Path.GetFullPath(was); var cur = CurGame;
        foreach (var g in Systems.Append(Found).SelectMany(s => s?.Games ?? new()).Where(g => Same(g.File)).Distinct().ToList())
        {
            if (g == cur) Info?.Renamed(now);
            g.File = g.File[..^Path.GetExtension(was).Length] + Path.GetExtension(now); g.Rel = g.Rel[..^Path.GetExtension(was).Length] + Path.GetExtension(now); rowInfo.Remove(g);
        }
    }
    /// what the game has (settings, cheats, a manual): read once a game is chosen and the row stands still
    GameInfo? RowInfo(LibSystem s, LibGame g)
    {
        if (rowInfo.TryGetValue(g, out var i)) return i;
        if (!Settled || s.Name == "bench") return null;
        return rowInfo[g] = GameInfo.For(s, g);
    }
    /// "played yesterday" on the chosen cover's bottom corner
    void PlayedTag(DrawingContext dc, LibGame g, Rect cover)
    {
        var t = T(Lang.Tr("لعبتها ", "Played ") + LastPlayed(g.LastPlayed), Ds.Caption * UT, Colors.White, 0, 1, Medium);
        double pw = t.Width + 22 * U, ph = 32 * U; var r = new Rect(Rtl ? cover.X + 10 * U : cover.Right - 10 * U - pw, cover.Bottom - 10 * U - ph, pw, ph);
        dc.DrawRectangle(Br(Color.FromArgb(200, 12, 10, 8)), null, r, 9 * U, 9 * U);
        dc.DrawText(t, new Point(r.X + 11 * U, r.Center.Y - t.Height / 2));
    }

    /// a device's logo on a white badge, centred on the cover's bottom edge: every logo the same area, so wide ones are not tiny
    void Badge(DrawingContext dc, LibSystem dev, Rect cover, bool sel)
    {
        var file = Th.Badge(dev.Name);
        double ph = 40 * U;
        if (file != null && Images.Get(file, (int)(60 * U * Px)) is { } logo)
        {
            double k = logo.Size.Width / logo.Size.Height, lh = Math.Clamp(Math.Sqrt(2600 / k), 14, 26) * U, lw = Math.Min(lh * k, 165 * U); lh = lw / k;
            double pw = lw + 34 * U; var pill = new Rect(cover.Center.X - pw / 2, cover.Bottom - ph / 2, pw, ph);
            dc.DrawRectangle(Br(Colors.White), sel ? Ds.Pen(Br(Th.Selected), 2.5 * U) : null, pill, ph / 2, ph / 2);
            dc.DrawImage(logo, new Rect(logo.Size), new Rect(pill.Center.X - lw / 2, pill.Center.Y - lh / 2, lw, lh));
        }
        else
        {
            var t = T(dev.FullName, Ds.Caption * UT, Color.Parse("#111318"), 200 * U, 1, Bold); double pw = t.Width + 30 * U;
            var pill = new Rect(cover.Center.X - pw / 2, cover.Bottom - ph / 2, pw, ph);
            dc.DrawRectangle(Br(Colors.White), sel ? Ds.Pen(Br(Th.Selected), 2.5 * U) : null, pill, ph / 2, ph / 2);
            dc.DrawText(t, new Point(pill.Center.X - t.Width / 2, pill.Center.Y - t.Height / 2));
        }
    }

    void Star(DrawingContext dc, Point c, double r)
    {
        dc.DrawEllipse(Br(Color.FromArgb(180, 0, 0, 0)), null, c, r, r);
        var t = T("★", r * 1.1, Color.Parse("#FFD166"), 0, 1, Bold); dc.DrawText(t, new Point(c.X - t.Width / 2, c.Y - t.Height / 2));
    }

    // ================= the glittering lights: three depths, each light drifts on its own slow circle and breathes
    // (a light is only its seed: where, how big and how fast all come from it, so nothing is kept from frame to frame)
    static readonly DateTime glitterStart = DateTime.Now;
    /// the lights move (the window draws about 30 times a second while they do): off when the player turned motion off
    public static bool Motion = !File.Exists(Path.Combine(Paths.Root, "Tools", "motion-off.txt"));
    readonly Dictionary<int, IBrush> glows = new();
    IBrush GlowBrush(int key, Color c)
    {
        if (glows.TryGetValue(key, out var b)) return b;
        var rg = new RadialGradientBrush();
        rg.GradientStops.Add(new GradientStop(c, 0)); rg.GradientStops.Add(new GradientStop(A(c, 0.35), 0.35)); rg.GradientStops.Add(new GradientStop(A(c, 0), 1));
        return glows[key] = rg;
    }
    Color[] glints = Array.Empty<Color>(); int glintsOf = -1;
    void Glitter(DrawingContext dc)
    {
        // soft glints only (as agreed): a few small round lights that drift up slowly and twinkle gently, each a soft glow with a small
        // bright middle. No stars, no "+" crosses, no other shapes (the crosses read as a pattern of plus signs over the sky). Motion off:
        // they stand still, half lit.
        if (glintsOf != Skin.Version) { glintsOf = Skin.Version; glows.Clear(); glints = new[] { Skin.Parse("#FFF4DE"), Skin.Parse("#FFD6A0"), Skin.Parse("#FFBE78"), Skin.On ? Skin.Parse("#FFF4DE") : Color.Parse("#A0ECE2") }; }   // (in the theme's colour)
        double t = Motion ? (DateTime.Now - glitterStart).TotalSeconds : 4.2;
        for (int seed = 0; seed < 56; seed++)
        {
            double Rnd(int k) { uint h = (uint)(seed * 73856093 ^ k * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xFFFFFF) / (double)0xFFFFFF; }
            double rise = 3 + Rnd(3) * 6, ph = Rnd(4) * Math.PI * 2;   // (units a second upward, and where in its twinkle)
            double px = Rnd(1) * W + Math.Sin(t * 0.12 + ph) * 10 * U;
            double py = ((Rnd(2) * 1.1 * H - t * rise * U) % (1.1 * H) + 1.1 * H) % (1.1 * H) - 0.05 * H;
            // the twinkle: a slow, soft rise and fall (no sharp flash)
            double tw = 0.5 + 0.5 * Math.Sin(t * (0.35 + Rnd(5) * 0.6) + ph * 5);
            double a = 0.18 + 0.6 * tw * tw, r = (1.1 + Rnd(6) * 1.1) * U;
            var col = glints[(int)(Rnd(7) * (glints.Length - 0.001))];
            var p = new Point(px, py);
            using (dc.PushOpacity(a * 0.55)) dc.DrawEllipse(GlowBrush(seed % 64 * 4 + Array.IndexOf(glints, col), col), null, p, r * 5, r * 5);
            using (dc.PushOpacity(a * 0.9)) dc.DrawEllipse(Br(col), null, p, r * 0.8, r * 0.8);
        }
    }
}
