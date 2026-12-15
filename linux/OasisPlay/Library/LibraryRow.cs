// The Desert look (the 2026 redesign): the games in a row of covers, each at its own shape, all standing on one line; the chosen one
// first from the start side, bigger, in a sand ring with a soft glow and its name over it. Under the row: Play and the game's buttons,
// every one with its word under it (a controller or a child cannot point at a button to read its tip), then the facts and the story.
// In a list of every device (favourites, multiplayer) each cover carries its device's logo on a white badge on its bottom edge.
// Behind everything: soft lights that drift and glitter (Glitter), drawn from the time alone, so every frame is the same few numbers.
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    /// the row's cover height (1080 units): the chosen one is grown by up to 65
    const double RowH = 390, RowGrow = 65, RowGap = 30, RowStart = 70, RowBase = 760;
    readonly Dictionary<string, double> shapes = new();   // a cover's width / height, once its picture was read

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

        // the covers: from the one before the chosen one (it slides off the start side) to the end of the screen
        int baseI = (int)Math.Floor(GamePos); double frac = GamePos - baseI;
        double Grow(int i) => Math.Max(0, 1 - Math.Abs(i - GamePos));
        double Wd(int i) => (RowH + RowGrow * Grow(i)) * Shape(games[i]);
        double x = RowStart - frac * ((baseI >= 0 && baseI < games.Count ? Wd(baseI) : RowH * 0.75) + RowGap);
        int first = baseI;
        if (first > 0) { first--; x -= Wd(first) + RowGap; }   // (the one going away, still half seen)
        Rect chosen = default;
        for (int i = Math.Max(0, first); i < games.Count; i++)
        {
            double grow = Grow(i), h = RowH + RowGrow * grow, w = h * Shape(games[i]);
            if (x * U > W) break;
            var box = S(x, RowBase + RowDown - h, w, h); var g = games[i]; bool sel = i == Game; Hit(box, HitKind.Game, i);
            // a divided list: a thin line before a device's first cover
            if (Mixed(s) && Starts(games, i, s)) dc.DrawRectangle(Br(A(Th.Text2, 0.4)), null, S(x - RowGap / 2 - 1, RowBase + RowDown - RowH * 0.8, 2, RowH * 0.8));
            if (sel) chosen = box;
            var bmp = Images.Get(g.Cover ?? g.Shot, (int)((RowH + RowGrow) * U * Px));
            double r = Th.Corner * U;
            using (dc.PushOpacity(sel ? 1 : 0.62 + 0.38 * grow))
            {
                if (sel)
                {
                    // the ring and its glow (sand), a little outside the cover
                    var ring = box.Inflate(6 * U);
                    for (int k = 4; k >= 1; k--) dc.DrawRectangle(null, new Pen(Br(A(Th.Selected, 0.07 * k * RingOn)), 10 * U * k), ring, r + 6 * U, r + 6 * U);
                }
                if (bmp != null) using (dc.PushClip(new RoundedRect(box, r))) dc.DrawImage(bmp, new Rect(bmp.Size), box);
                else
                {
                    dc.DrawRectangle(Br(Th.Panel), null, box, r, r);
                    Text(dc, T(Named(g), Ds.Label * UT, Th.Text, box.Width * 0.85, 4, Medium, TextAlignment.Center), box, 1, true);
                }
                if (sel) dc.DrawRectangle(null, new Pen(Br(A(Th.Selected, RingOn)), 5 * U), box.Inflate(6 * U), r + 6 * U, r + 6 * U);
                if (g.Favorite) Star(dc, new Point(Rtl ? box.X + 30 * U : box.Right - 30 * U, box.Bottom - 30 * U), 17 * U);
                if (Badged(s) && (g.Group ?? g.From) is { } dev) Badge(dc, dev, box, sel);
                if (sel && g.LastPlayed != "") PlayedTag(dc, g, box);
            }
            x += w + RowGap;
        }

        // the chosen one's name over it
        if (chosen.Width > 0)
        {
            var nt = T(Named(game), Ds.Tab * UT, Th.Text, 700 * U, 1, Bold);
            double pw = nt.Width + 36 * U, ph = 46 * U, px = Rtl ? chosen.Right - pw : chosen.X;
            var pill = new Rect(px, chosen.Y - ph - 18 * U, pw, ph);
            dc.DrawRectangle(Br(A(Th.Background, 0.86)), new Pen(Br(A(Th.Text, 0.12)), 1), pill, 12 * U, 12 * U);
            dc.DrawText(nt, new Point(pill.X + (pw - nt.Width) / 2, pill.Y + (ph - nt.Height) / 2));
        }

        // Play and the game's round buttons (only what this game has), centred under the row; the mouse over one: its name over it
        var info = RowInfo(s, game);
        var buttons = new List<(string glyph, string word, int code)>();
        if (info?.Settings.Count > 0) buttons.Add(("\uf1de", Lang.Tr("إعدادات", "Settings"), RowSettings));
        buttons.Add(("\uf005", game.Favorite ? Lang.Tr("شيلها", "Unfavourite") : Lang.Tr("مفضّلة", "Favourite"), Pads.North));
        if (info?.Cheats != null) buttons.Add(("\ue2ca", Lang.Tr("الغش", "Cheats"), RowCheats));
        if (info?.Manual != null) buttons.Add(("\uf02d", Lang.Tr("الكتيّب", "Manual"), RowManual));
        buttons.Add(("\uf129", Lang.Tr("عنها", "About"), Pads.West));
        double bs = Ds.ActionH * U, gap = 30 * U, cy = (842 + RowDown) * U;
        var playT = T(Lang.Tr("العب", "Play"), Ds.PlayText * UT, Th.SelectedText, 0, 1, Bold);
        double playW = Math.Max(190 * U, playT.Width + 110 * U), total = playW + buttons.Count * (bs + gap);
        double cx = (W - total) / 2;
        // in Arabic Play is on the right (read first), the round buttons to its left
        var play = new Rect(Rtl ? cx + total - playW : cx, cy - Ds.PlayH / 2 * U, playW, Ds.PlayH * U);
        var grad = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative) };
        grad.GradientStops.Add(new GradientStop(Color.Parse("#FFC27A"), 0)); grad.GradientStops.Add(new GradientStop(Color.Parse("#F08A3E"), 1));
        dc.DrawRectangle(Br(A(Th.Selected, 0.25)), null, play.Inflate(6 * U), 42 * U, 42 * U);
        dc.DrawRectangle(grad, null, play, 36 * U, 36 * U);
        var pi = Icon("\uf04b", 20 * U, Th.SelectedText); double pw2 = playT.Width + 14 * U + pi.Width, px0 = play.Center.X - pw2 / 2;
        dc.DrawText(playT, new Point(Rtl ? px0 + pi.Width + 14 * U : px0, play.Y + (play.Height - playT.Height) / 2));
        Mark(dc, "\uf04b", pi, 20 * U, Th.SelectedText, new Point(Rtl ? px0 : px0 + playT.Width + 14 * U, play.Center.Y - pi.Height / 2));
        Hit(play, HitKind.Button, Pads.South); Spot(play, Zone.Buttons, Pads.South, 36 * U);
        double bx = Rtl ? play.X - gap - bs : play.Right + gap;
        foreach (var (glyph, word, code) in buttons)
        {
            var c = new Rect(bx, cy - bs / 2, bs, bs);
            bool hov = Hover == code || (Area == Zone.Buttons && AreaCode == code);   // (the arrows on it: as the mouse over it)
            dc.DrawEllipse(Br(A(Th.Text, hov ? 0.14 : 0.07)), new Pen(Br(hov ? Th.Selected : A(Th.Text, 0.16)), hov ? 1.5 * U : 1), c.Center, bs / 2, bs / 2);
            IconAt(dc, glyph, Ds.IconL * U, code == Pads.North && game.Favorite ? Color.Parse("#FFD166") : Th.Text, c.Center, code == Pads.North && game.Favorite);
            var wt = T(word, Ds.Body * UT, hov ? Th.Text : Th.Text2, 0, 1, hov ? Bold : Medium); dc.DrawText(wt, new Point(c.Center.X - wt.Width / 2, c.Bottom + 10 * U));   // (18: 16 was hard to read from the sofa)
            Hit(new Rect(c.X - 8 * U, c.Y, c.Width + 16 * U, c.Height + 40 * U), HitKind.Button, code); Spot(c, Zone.Buttons, code, bs / 2);
            bx += (Rtl ? -1 : 1) * (bs + gap);
        }

        // the facts and the story, centred
        var facts = T(GameFacts(game), Ds.Hint * UT, Th.Text2, W * 0.7, 1);
        dc.DrawText(facts, new Point((W - facts.Width) / 2, (922 + RowDown) * U));
        if (game.Desc != "")
        {
            var d = T(game.Desc, Ds.Body * UT, A(Th.Text, 0.72), W * 0.56, 2, Regular, TextAlignment.Center, Ds.Body * UT * Ds.LineK);
            dc.DrawText(d, new Point((W - W * 0.56) / 2, (958 + RowDown) * U));
        }
        FocusRing(dc);
    }

    /// the chosen game's ring: faint while the arrows are on the chips, the top bar or the buttons (their own ring shows where)
    double RingOn => Area == Zone.Row ? 1 : 0.35;

    public const int RowSettings = 2001, RowCheats = 2002, RowManual = 2003;
    readonly Dictionary<LibGame, GameInfo?> rowInfo = new();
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
        var file = Th.Picture("badges/" + dev.Name + ".png");
        double ph = 40 * U;
        if (file != null && Images.Get(file, (int)(60 * U * Px)) is { } logo)
        {
            double k = logo.Size.Width / logo.Size.Height, lh = Math.Clamp(Math.Sqrt(2600 / k), 14, 26) * U, lw = Math.Min(lh * k, 165 * U); lh = lw / k;
            double pw = lw + 34 * U; var pill = new Rect(cover.Center.X - pw / 2, cover.Bottom - ph / 2, pw, ph);
            dc.DrawRectangle(Br(Colors.White), sel ? new Pen(Br(Th.Selected), 2.5 * U) : null, pill, ph / 2, ph / 2);
            dc.DrawImage(logo, new Rect(logo.Size), new Rect(pill.Center.X - lw / 2, pill.Center.Y - lh / 2, lw, lh));
        }
        else
        {
            var t = T(dev.FullName, Ds.Caption * UT, Color.Parse("#111318"), 200 * U, 1, Bold); double pw = t.Width + 30 * U;
            var pill = new Rect(cover.Center.X - pw / 2, cover.Bottom - ph / 2, pw, ph);
            dc.DrawRectangle(Br(Colors.White), sel ? new Pen(Br(Th.Selected), 2.5 * U) : null, pill, ph / 2, ph / 2);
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
    static readonly Color[] GlitterColours = { Color.Parse("#FFF4DE"), Color.Parse("#FFD6A0"), Color.Parse("#FFBE78"), Color.Parse("#A0ECE2") };
    void Glitter(DrawingContext dc)
    {
        // glitter, like the PS5's home screen: tiny sharp points that drift up slowly and twinkle (bright for a moment, then
        // almost gone); a few of them flash with a small four-pointed star. No blurred blobs.
        double t = Motion ? (DateTime.Now - glitterStart).TotalSeconds : 4.2;
        for (int seed = 0; seed < 150; seed++)
        {
            double Rnd(int k) { uint h = (uint)(seed * 73856093 ^ k * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xFFFFFF) / (double)0xFFFFFF; }
            double rise = 4 + Rnd(3) * 8, ph = Rnd(4) * Math.PI * 2;   // (units a second upward, and where in its twinkle)
            double px = Rnd(1) * W + Math.Sin(t * 0.15 + ph) * 8 * U;
            double py = ((Rnd(2) * 1.1 * H - t * rise * U) % (1.1 * H) + 1.1 * H) % (1.1 * H) - 0.05 * H;
            // the twinkle: a sharp peak now and then (sin to a high power), a faint glow in between
            double tw = Math.Pow(0.5 + 0.5 * Math.Sin(t * (0.5 + Rnd(5) * 1.3) + ph * 5), 3);
            double a = 0.28 + 0.72 * tw, r = (0.9 + Rnd(6) * 1.0) * U;
            var col = GlitterColours[(int)(Rnd(7) * (GlitterColours.Length - 0.001))];
            var p = new Point(px, py);
            using (dc.PushOpacity(a * 0.5)) dc.DrawEllipse(GlowBrush(seed % 64 * 4 + Array.IndexOf(GlitterColours, col), col), null, p, r * 4, r * 4);
            using (dc.PushOpacity(a)) dc.DrawEllipse(Br(col), null, p, r, r);
            // one in six: a little star when it is at its brightest
            if (seed % 5 == 0 && tw > 0.3)
            {
                double len = (5 + Rnd(8) * 6) * U * tw; var pen = new Pen(Br(A(col, 0.85 * tw)), Math.Max(1, 0.8 * U));
                dc.DrawLine(pen, new Point(px - len, py), new Point(px + len, py));
                dc.DrawLine(pen, new Point(px, py - len), new Point(px, py + len));
            }
        }
    }
}
