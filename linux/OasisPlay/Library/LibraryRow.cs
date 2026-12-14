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
        // the top: where we are, and how many
        Line(dc, Place(s), 26 * UT, Th.Text2, S(RowStart, 52, 900, 40), Medium);
        Text(dc, T(Lang.Tr($"{Game + 1} من {games.Count}", $"{Game + 1} of {games.Count}"), 24 * UT, Th.Text2), E(RowStart, 56, 400, 36), 2);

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
            var box = S(x, RowBase - h, w, h); var g = games[i]; bool sel = i == Game; Hit(box, HitKind.Game, i);
            // a divided list: a thin line before a device's first cover
            if (Mixed(s) && Starts(games, i, s)) dc.DrawRectangle(Br(A(Th.Text2, 0.4)), null, S(x - RowGap / 2 - 1, RowBase - RowH * 0.8, 2, RowH * 0.8));
            if (sel) chosen = box;
            var bmp = Images.Get(g.Cover ?? g.Shot, (int)((RowH + RowGrow) * U * Px));
            double r = Th.Corner * U;
            using (dc.PushOpacity(sel ? 1 : 0.62 + 0.38 * grow))
            {
                if (sel)
                {
                    // the ring and its glow (sand), a little outside the cover
                    var ring = box.Inflate(6 * U);
                    for (int k = 4; k >= 1; k--) dc.DrawRectangle(null, new Pen(Br(A(Th.Selected, 0.07 * k)), 10 * U * k), ring, r + 6 * U, r + 6 * U);
                }
                if (bmp != null) using (dc.PushClip(new RoundedRect(box, r))) dc.DrawImage(bmp, new Rect(bmp.Size), box);
                else
                {
                    dc.DrawRectangle(Br(Th.Panel), null, box, r, r);
                    Text(dc, T(Named(g), 22 * UT, Th.Text, box.Width * 0.85, 4, Medium, TextAlignment.Center), box, 1, true);
                }
                if (sel) dc.DrawRectangle(null, new Pen(Br(Th.Selected), 5 * U), box.Inflate(6 * U), r + 6 * U, r + 6 * U);
                if (g.Favorite) Star(dc, new Point(Rtl ? box.X + 30 * U : box.Right - 30 * U, box.Bottom - 30 * U), 17 * U);
                if (Mixed(s) && (g.Group ?? g.From) is { } dev) Badge(dc, dev, box, sel);
            }
            x += w + RowGap;
        }

        // the chosen one's name over it
        if (chosen.Width > 0)
        {
            var nt = T(Named(game), 24 * UT, Th.Text, 700 * U, 1, Bold);
            double pw = nt.Width + 36 * U, ph = 46 * U, px = Rtl ? chosen.Right - pw : chosen.X;
            var pill = new Rect(px, chosen.Y - ph - 18 * U, pw, ph);
            dc.DrawRectangle(Br(A(Color.Parse("#121418"), 0.82)), new Pen(Br(A(Th.Text, 0.12)), 1), pill, 12 * U, 12 * U);
            dc.DrawText(nt, new Point(pill.X + (pw - nt.Width) / 2, pill.Y + (ph - nt.Height) / 2));
        }

        // Play and the buttons, each with its word: centred under the row
        var buttons = new List<(string glyph, string word, int code)>
        {
            ("☰", Lang.Tr("القائمة", "Menu"), Pads.Start),
            ("★", game.Favorite ? Lang.Tr("شيلها", "Unfavourite") : Lang.Tr("مفضّلة", "Favourite"), Pads.North),
            ("ⓘ", Lang.Tr("تفاصيل", "Details"), Pads.West),
        };
        double bs = 64 * U, gap = 30 * U, cy = 832 * U;
        var playT = T(Lang.Tr("العب  ▶", "▶  Play"), 28 * UT, Th.SelectedText, 0, 1, Bold);
        double playW = playT.Width + 92 * U, total = playW + buttons.Count * (bs + gap);
        double cx = (W - total) / 2;
        // in Arabic Play is on the right (read first), the round buttons to its left
        var play = new Rect(Rtl ? cx + total - playW : cx, cy - 36 * U, playW, 72 * U);
        var grad = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative) };
        grad.GradientStops.Add(new GradientStop(Color.Parse("#FFC27A"), 0)); grad.GradientStops.Add(new GradientStop(Color.Parse("#F08A3E"), 1));
        dc.DrawRectangle(Br(A(Th.Selected, 0.25)), null, play.Inflate(6 * U), 42 * U, 42 * U);
        dc.DrawRectangle(grad, null, play, 36 * U, 36 * U);
        dc.DrawText(playT, new Point(play.X + (play.Width - playT.Width) / 2, play.Y + (play.Height - playT.Height) / 2));
        Hit(play, HitKind.Button, Pads.South);
        double bx = Rtl ? play.X - gap - bs : play.Right + gap;
        foreach (var (glyph, word, code) in buttons)
        {
            var c = new Rect(bx, cy - bs / 2, bs, bs);
            dc.DrawEllipse(Br(A(Th.Text, 0.07)), new Pen(Br(A(Th.Text, 0.16)), 1), c.Center, bs / 2, bs / 2);
            var gt = T(glyph, 26 * U, Th.Text, 0, 1, Medium); dc.DrawText(gt, new Point(c.Center.X - gt.Width / 2, c.Center.Y - gt.Height / 2));
            var wt = T(word, 16 * UT, Th.Text2, 0, 1, Medium); dc.DrawText(wt, new Point(c.Center.X - wt.Width / 2, c.Bottom + 8 * U));
            Hit(new Rect(c.X - 8 * U, c.Y, c.Width + 16 * U, c.Height + 34 * U), HitKind.Button, code);
            bx += (Rtl ? -1 : 1) * (bs + gap);
        }

        // the facts and the story, centred
        var facts = T(GameFacts(game), 21 * UT, Th.Text2, W * 0.7, 1);
        dc.DrawText(facts, new Point((W - facts.Width) / 2, 912 * U));
        if (game.Desc != "")
        {
            var d = T(game.Desc, 19 * UT, A(Th.Text, 0.78), W * 0.56, 2, Regular, TextAlignment.Center, 19 * UT * 1.6);
            dc.DrawText(d, new Point((W - W * 0.56) / 2, 948 * U));
        }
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
            var t = T(dev.FullName, 15 * UT, Color.Parse("#111318"), 200 * U, 1, Bold); double pw = t.Width + 30 * U;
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
        double t = Motion ? (DateTime.Now - glitterStart).TotalSeconds : 4.2;
        // (count, size from..to in 1080 units, how far it drifts, how bright)
        var layers = new (int n, double r0, double r1, double drift, double a0, double a1)[] { (46, 1.6, 2.8, 14, 0.5, 0.95), (40, 3.4, 7, 30, 0.4, 0.85), (14, 18, 52, 60, 0.14, 0.3) };
        int seed = 0;
        foreach (var (n, r0, r1, drift, a0, a1) in layers)
            for (int i = 0; i < n; i++, seed++)
            {
                double Rnd(int k) { uint h = (uint)(seed * 73856093 ^ k * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xFFFFFF) / (double)0xFFFFFF; }
                double px = Rnd(1) * W, py = Rnd(2) * H * 0.92, sp = 0.04 + Rnd(3) * 0.08, ph = Rnd(4) * Math.PI * 2;
                px += Math.Sin(t * sp + ph) * drift * U; py += Math.Cos(t * sp * 0.8 + ph) * drift * 0.6 * U - (t * sp * 6 % (H * 0.1)) * 0;
                double breathe = 0.5 + 0.5 * Math.Sin(t * (0.6 + Rnd(5) * 1.4) + ph * 3);
                double a = a0 + (a1 - a0) * breathe, r = (r0 + (r1 - r0) * Rnd(6)) * U * (n == 14 ? 1 : 1 + 0.25 * breathe);
                var col = GlitterColours[(int)(Rnd(7) * (GlitterColours.Length - 0.001))];
                using (dc.PushOpacity(a)) dc.DrawEllipse(GlowBrush(seed % 64 * 4 + Array.IndexOf(GlitterColours, col), col), null, new Point(px, py), r * 2.2, r * 2.2);
            }
    }
}
