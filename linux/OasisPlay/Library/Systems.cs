// The systems screen of the "stage" view: the top bar, a strip of glass tiles with each system's white logo (the chosen one bigger,
// in the sand ring), then the words about the game chosen (its console, name, facts and story) at the start side with its
// big picture at the end side, and its games in a row of covers along the bottom (last played first, "All games" after them).
// Left / right (and L1 / R1) move along the strip as seen on the screen; Down goes into its games, Up or ○ back to the strip; ✕ opens
// the system, or the system at the game chosen in the box (one press from playing). Every size is on the one scale (Design.cs).
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    /// the systems screen: 0 the strip has the arrows, 1 the games box (SysPick: a game in it, its last one "All games")
    public int SysZone, SysPick;
    /// the games the box shows for a system: last played first, else the first of the list
    public static List<LibGame> BoxGames(LibSystem s, int max)
    {
        var played = s.Games.Where(g => g.LastPlayed != "").OrderByDescending(g => g.LastPlayed, StringComparer.Ordinal).Take(max).ToList();
        foreach (var g in s.Games) { if (played.Count >= max) break; if (!played.Contains(g) && !g.Name.StartsWith("━━")) played.Add(g); }
        return played;
    }
    /// how many covers the box has room for now (as drawn last)
    public int BoxCount;

    static string? SysGlyph(LibSystem s) => s.Name switch
    {
        LibData.All => "", LibData.Fav => "", LibData.Recent => "", "multiplayer" => "",
        "settings" => "", "players" => "", _ => null,
    };
    bool Day => Th.Id.EndsWith("-light");
    /// words and small signs in the accent: in the light look a deep burnt orange (the theme's own orange on sand was about 1.4 to 1)
    Color AccText => Day ? Ds.AccTextDay : Th.Selected;
    /// a panel over the background (the game's page): by day white, its words are dark ink (it had been dark grey under dark words)
    IBrush PanelFill => Day ? Br(A(Colors.White, 0.72)) : Br(A(Th.Text, 0.04));

    /// THE focus ring (Design.cs: Ds.RingW, RingGap, RingColor): a sand line a little outside a box with a soft glow; every chosen thing
    /// of the games window has it (a cover, a tile, a row, a chip, a button). strength under 1: lighter (the mouse over it, or the
    /// chosen cover while the arrows are elsewhere)
    void Ring(DrawingContext dc, Rect box, double r, double strength = 1)
    {
        if (MouseMode) { if (strength == Ds.RingHover) Soft(dc, box, r); return; }   // (the mouse used last: no ring, a light mark on what is under it)
        var c = Ds.RingColor(Day); double gap = Ds.RingGap * U;
        var ring = box.Inflate(gap); double rr = r + gap;
        for (int k = 3; k >= 1; k--) dc.DrawRectangle(null, Ds.Pen(Br(A(c, 0.07 * k * strength)), 6 * U * k), ring, rr, rr);
        dc.DrawRectangle(null, Ds.Pen(Br(A(c, strength)), Math.Max(1, Ds.RingW * U * (strength < 1 ? 0.7 : 1))), ring, rr, rr);
    }

    /// a system's logo (the theme's white one, in the text colour) inside a box, every logo about the same area; no logo: its icon and name
    /// big: the tiles without a logo (All, Favourites, Recent, Multiplayer) drawn bigger (the wheel's chosen one: as big as a logo)
    void SysLogo(DrawingContext dc, LibSystem s, Rect box, double area, bool strong, double big = 1)
    {
        var ink = strong ? Th.Text : A(Th.Text, 0.82);
        if (Th.Picture("logos/" + s.Name + ".png") is { } lg && Images.Get(lg, (int)(box.Width * Px)) is { } lb)
        {
            double k = lb.Size.Width / lb.Size.Height, lh = Math.Min(box.Height, Math.Sqrt(area / k) * U), lw = Math.Min(box.Width, lh * k); lh = lw / k;
            var r = new Rect(box.Center.X - lw / 2, box.Center.Y - lh / 2, lw, lh);
            var tb = Tinted(lg, lb, Th.Text) ?? lb;
            using (strong ? default(DrawingContext.PushedState?) : dc.PushOpacity(0.82)) dc.DrawImage(tb, new Rect(tb.Size), r);
            return;
        }
        var name = T(s.Name == "multiplayer" ? Lang.Tr("جماعية", "Multiplayer") : s.FullName, Ds.Button * big * UT, ink, box.Width, 1, strong ? Bold : Medium);
        if (SysGlyph(s) is { } g)
        {
            double isz = Ds.IconL * big * U, gap = Ds.S2 * big * U, hh = isz + gap + name.Height, y0 = box.Center.Y - hh / 2;
            IconAt(dc, g, isz / 1.2, strong ? AccText : A(AccText, 0.85), new Point(box.Center.X, y0 + isz / 2));
            dc.DrawText(name, new Point(box.Center.X - name.Width / 2, y0 + isz + gap));
        }
        else dc.DrawText(name, new Point(box.Center.X - name.Width / 2, box.Center.Y - name.Height / 2));
    }

    void SystemsStage(DrawingContext dc)
    {
        var cur = Cur!; int n = Systems.Count; double cw = W / U, ch = H / U;
        Backdrop(dc, SysBackground, Th.SystemsDim);
        Glow(dc, cur.Color, S(-60, 260, 1000, 800), Day ? 0.12 : 0.22);

        // ---- the strip: 170 x 84 tiles 14 apart, the chosen one 200 x 104; kept in sight, in the middle when they all fit
        const double tw = 170, th = 84, tg = 14, grow = 30, ty = Ds.TopBarH + 34;
        double nameY = ty + th + 20;
        // ---- under the strip, the whole room used (it was a box of three small covers beside the words, the lower half of the screen
        // empty): the chosen one's words at the start side and a game's big picture at the end side, then its games in a row of covers
        // along the bottom, last played first, "All games" after them. Down goes into the row; the big picture follows the cover chosen
        double top = nameY + 36, bottom = ch - Ds.HintBarH - 26, side = Ds.Margin + 20, gapX = 20;
        var games = cur.Tile ? new List<LibGame>() : BoxGames(cur, 14);
        double rowH = games.Count == 0 ? 0 : Math.Clamp((bottom - top) * 0.34, 150, 300), nameH = CoverMarks.UnderName ? 54 : 36, headH = 50, rowTop = bottom - nameH - rowH;
        double bandBottom = games.Count == 0 ? bottom : rowTop - headH - 22, bandH = bandBottom - top;
        // how many covers the row has room for (each at its own shape), with "All games" after them
        double moreW = Math.Max(130, rowH * 0.62), room2 = cw - 2 * side - moreW; int fit = 0;
        for (double x = 0; fit < games.Count; fit++) { x += rowH * Shape(games[fit]) + gapX; if (x > room2) break; }
        if (games.Count > 0) fit = Math.Max(1, fit);
        BoxCount = fit;
        var shown = SysZone == 1 && SysPick < fit ? games[SysPick] : fit > 0 ? games[0] : null;
        // the picture (or video) of the chosen cover's game, or the first one's while the arrows are on the strip: over most of the room from the end
        // side, melting into the background (a card at the end side left the middle of the screen empty)
        if (shown != null) MeltedPicture(dc, "stage systems", shown, nameY + 6, rowTop - headH, bottom);
        TopBar(dc);

        double Wd(int i) { double d = Math.Abs(i - SysPos); return tw + grow * Math.Max(0, 1 - d); }
        double total = 0; for (int i = 0; i < n; i++) total += Wd(i) + (i > 0 ? tg : 0);
        double room = cw - 2 * Ds.Margin, x0;
        if (total <= room) x0 = (cw - total) / 2;
        else
        {
            // the chosen one a little before the middle, never past either end
            double at = 0; for (int i = 0; i < n && i < SysPos; i++) at += Wd(i) + tg;
            x0 = Ds.Margin - Math.Clamp(at + (tw + grow) / 2 - room * 0.42, 0, total - room);
        }
        using (dc.PushClip(new Rect(0, (ty - 16) * U, W, (th + grow + 40) * U)))
        {
            double x = x0;
            for (int i = 0; i < n; i++)
            {
                double w = Wd(i), h = th + (w - tw) / grow * 20, f = (w - tw) / grow; var box = S(x, ty + (th + 20 - h) / 2, w, h); x += w + tg;
                if (box.Right < -10 || box.X > W + 10) continue;
                bool sel = i == Sys; double r = 18 * U;
                // a tile going out past the screen's edge fades away (no tile cut by the edge at full strength)
                double edge = Math.Min(box.X, W - box.Right) / (Ds.Margin * U); using var fade = edge < 1 ? dc.PushOpacity(Math.Clamp(edge * 0.8 + 0.2, 0.05, 1)) : default(DrawingContext.PushedState?);
                var fill = Day ? A(Colors.White, 0.5 + 0.25 * f) : A(Colors.White, 0.05 + 0.05 * f);
                dc.DrawRectangle(Br(fill), sel && SysZone == 0 && !MouseMode ? null : Ds.Pen(Br(A(Th.Text, Day ? 0.10 : 0.08)), Math.Max(1, U)), box, r, r);
                if (sel && SysZone == 0) Ring(dc, box, r);
                else if (sel) dc.DrawRectangle(null, Ds.Pen(Br(A(Th.Selected, 0.6)), 2 * U), box, r, r);
                SysLogo(dc, Systems[i], box.Deflate(new Thickness(w * 0.13 * U, h * 0.19 * U)), 2600 + 1400 * f, sel);
                Hit(box, HitKind.System, i); Soft(dc, box, r, HitKind.System, i);
            }
        }
        // (no name under the strip any more: the chosen one's name is the big title under it, and «الكل» alone in the middle of the
        // screen under its tile looked like a stray word)

        // the words, about the game chosen under them (his ask, 0.32.0: they were about the console): the console and how many games as a
        // small line, the game's name, its facts and its story (as many lines as the room has). No games: the tile's own words
        double infoW = shown == null ? Math.Min(860, cw - 2 * side) : Math.Min(760, cw * 0.40);
        var over = shown != null ? T(Join("  ·  ", cur.FullName, LibData.Count(cur.Games.Count), shown.LastPlayed != "" ? Lang.Tr("لعبتها ", "Played ") + LastPlayed(shown.LastPlayed) : ""), Ds.Label * UT, AccText, infoW * U, 1, Bold) : null;
        var meta = shown != null ? WithWords("", shown, GameFacts(shown)) : LibData.Real(cur) ? Join("  ·  ", cur.Year, cur.Maker, cur.Kind) : "";
        var story = shown != null ? shown.Desc : cur.Desc != "" ? cur.Desc : cur.Name switch
        {
            LibData.All => Lang.Tr("كل ألعابك من كل الأجهزة في قائمة وحدة، مرتبة بالاسم.", "All your games from every system in one list, by name."),
            LibData.Recent => Lang.Tr("الألعاب اللي لعبتها مؤخرًا، آخرها أول.", "The games you played lately, the last one first."),
            LibData.Fav => Lang.Tr("الألعاب اللي حطيتها في المفضلة. اضغط △ على أي لعبة عشان تضيفها.", "The games you marked as favourites. Press △ on a game to add it."),
            "multiplayer" => Lang.Tr("ألعاب تقدر تلعبها مع أصحابك على نفس الشاشة.", "Games you can play with friends on the same screen."),
            _ => "",
        };
        var nt = shown != null ? T(Named(shown), Ds.Hero * UT, Th.Text, infoW * U, 2, Bold) : T(cur.Name == "multiplayer" ? Lang.Tr("ألعاب جماعية", "Multiplayer games") : cur.FullName, Ds.Hero * UT, Th.Text, infoW * U, 1, Bold);
        double lineH = Ds.Body * UT * 1.75, ph = Ds.PillH * U; bool pillOn = true;
        double Fixed() => (over != null ? over.Height + 8 * U : 0) + nt.Height + 6 * U + (meta != "" ? 36 * U + Ds.S4 * U : Ds.S3 * U) + (pillOn ? Ds.S5 * U + ph : 0);
        // little room (the player's own bigger size, a low window): the name on one line, then no «All games» pill (it is also the row's last box)
        if (shown != null && Fixed() > bandH * U) nt = T(Named(shown), Ds.Hero * UT, Th.Text, infoW * U, 1, Bold);
        if (shown != null && Fixed() > bandH * U) pillOn = false;
        double fixedH = Fixed();
        int lines = story == "" ? 0 : Math.Clamp((int)((bandH * U - fixedH) / lineH), 0, 5);
        var fitted = lines > 0 ? Fit(story, Ds.Body * UT, infoW * U, lines, lineH) : "";
        double storyH = fitted == "" ? 0 : (fitted.Count(c => c == '\n') + 1) * lineH;
        var col = S(side + 20, 0, infoW, 0); double y = top * U + Math.Max(0, (bandH * U - fixedH - storyH) / 2);
        if (over != null) { Text(dc, over, new Rect(col.X, y, col.Width, over.Height)); y += over.Height + 8 * U; }
        Text(dc, nt, new Rect(col.X, y, col.Width, nt.Height)); y += nt.Height + 6 * U;
        if (meta != "") y += Line(dc, meta, Ds.Tab * UT, Th.Text2, new Rect(col.X, y, col.Width, 36 * U)) + Ds.S4 * U; else y += Ds.S3 * U;
        if (fitted != "") { Para(dc, fitted, Ds.Body * UT, A(Th.Text, 0.82), new Rect(col.X, y, col.Width, 0), 0, Regular, lineH); y += storyH; }
        if (pillOn)
        {
        y += Ds.S5 * U;
        var what = cur.Tile ? Lang.Tr("افتح", "Open") : Lang.Tr("كل الألعاب", "All games");
        var ft = T(what, Ds.Tab * UT, Ds.AccInkColor, 0, 1, Bold); double pw = ft.Width + 52 * U;
        var pill = new Rect(Rtl ? col.Right - pw : col.X, y, pw, ph);
        dc.DrawRectangle(Ds.AccGrad, null, pill, ph / 2, ph / 2); Text(dc, ft, pill, 1, true); Hit(pill, HitKind.System, Sys);
        }

        if (fit == 0) return;
        // ---- its games: the head, then the covers standing on one line
        var h1 = T(Lang.Tr("ألعابه", "Its games"), Ds.BoxTitle * UT, Th.Text, 0, 1, Bold);
        bool anyPlayed = games.Take(fit).Any(g => g.LastPlayed != "");
        var h2 = T(anyPlayed ? Lang.Tr("آخر ما لعبت أول", "Last played first") : Lang.Tr("من أول القائمة", "From the top of the list"), Ds.Small * UT, Th.Text2, 0, 1, Medium);
        double hx = Rtl ? W - (side + 20) * U : (side + 20) * U, hy = (rowTop - headH) * U;
        dc.DrawText(h1, new Point(Rtl ? hx - h1.Width : hx, hy));
        dc.DrawText(h2, new Point(Rtl ? hx - h1.Width - Ds.S4 * U - h2.Width : hx + h1.Width + Ds.S4 * U, hy + (h1.Height - h2.Height) * 0.7));
        double cx = side + 20;
        for (int i = 0; i <= fit; i++)
        {
            bool more = i == fit; double w = more ? moreW : rowH * Shape(games[i]); var b = S(cx, rowTop, w, rowH); cx += w + gapX;
            bool on = SysZone == 1 && SysPick == i; double r = Ds.RCard * U;
            Hit(b, HitKind.SysGame, i);
            if (more)
            {
                dc.DrawRectangle(Br(A(Th.Text, on ? 0.08 : 0.03)), Ds.Pen(Br(A(Th.Text, 0.3)), 1.5 * U, new DashStyle(new double[] { 4, 3 }, 0)), b, r, r);
                double isz = Ds.IconL * U; var l1 = T(Lang.Tr("كل الألعاب", "All games"), Ds.Label * UT, Th.Text, b.Width - 12 * U, 1, Medium); var l2 = T(LibData.Count(cur.Games.Count), Ds.Caption * UT, Th.Text2, b.Width - 12 * U, 1, Medium);
                double hh = isz + Ds.S3 * U + l1.Height + l2.Height, yy = b.Center.Y - hh / 2;
                IconAt(dc, "\uf5fd", isz / 1.2, AccText, new Point(b.Center.X, yy + isz / 2)); yy += isz + Ds.S3 * U;
                dc.DrawText(l1, new Point(b.Center.X - l1.Width / 2, yy)); dc.DrawText(l2, new Point(b.Center.X - l2.Width / 2, yy + l1.Height));
            }
            else
            {
                var g = games[i];
                dc.DrawRectangle(Br(Color.FromArgb(80, 0, 0, 0)), null, b.Translate(new Vector(0, 8 * U)).Inflate(2 * U), r, r);
                if ((g.Cover ?? g.Shot ?? g.Title) is { } pic) Picture(dc, pic, b, fill: true, corner: r, at: 260 * U, placeholder: A(Th.Text, 0.07));
                else { dc.DrawRectangle(Br(A(Th.Text, 0.08)), null, b, r, r); Text(dc, T(Named(g), Ds.Small * UT, Th.Text, b.Width - 20 * U, 3, Medium, TextAlignment.Center), b, 1, true); }
                Mark(dc, g, b, r, 0, g.Favorite ? 40 * U : 0);
                if (g.Favorite) Star(dc, new Point(Rtl ? b.X + 22 * U : b.Right - 22 * U, b.Bottom - 22 * U), 12 * U);
                var nm = T(Named(g), Ds.Small * UT, on ? AccText : Th.Text2, b.Width, 1, on ? Bold : Medium);
                Text(dc, nm, new Rect(b.X, b.Bottom + 10 * U, b.Width, 26 * U)); if (Below(g)) MarkBelow(dc, g, b.Center.X, b.Bottom + 35 * U, b.Width, Ds.Caption * UT);
            }
            if (on) Ring(dc, b, r); Soft(dc, b, r, HitKind.SysGame, i);
        }
    }

    /// a game's picture in a rounded card (its screenshot, else its title screen; only a cover: whole, in the middle), fading from the
    /// one before in the same place; caption: its name on a dark strip at the bottom, and when it was played last
    void ArtCard(DrawingContext dc, string place, LibGame g, Rect box, double r, bool caption, bool video = false)
    {
        dc.DrawRectangle(Br(Color.FromArgb(70, 0, 0, 0)), null, box.Translate(new Vector(0, 5 * U)), r, r);
        using (dc.PushClip(new RoundedRect(box, r)))
        {
            dc.DrawRectangle(Br(Day ? Skin.Parse("#E9E2D6") : Skin.Parse("#12151C")), null, box);
            if ((g.Shot ?? g.Title) is { } wide) Faded(dc, place, wide, box, fill: true, slow: false);
            else if (g.Cover is { } cv) Faded(dc, place, cv, box.Deflate(12 * U), fill: false, slow: false);
            else if ((g.From ?? g.Group) is { } own)   // (no picture of the game at all: its system's logo, faint, so the card is not an empty box)
                using (dc.PushOpacity(0.35)) SysLogo(dc, own, box.Deflate(new Thickness(box.Width * 0.22, box.Height * 0.22)), 30000, false);
            if (video) GameVideo(dc, g, box);   // (LibraryVideo.cs)
            if (caption)
            {
                var lg = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative) };
                lg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0)); lg.GradientStops.Add(new GradientStop(Color.FromArgb(215, 8, 8, 10), 1));
                var strip = new Rect(box.X, box.Bottom - box.Height * 0.38, box.Width, box.Height * 0.38); dc.DrawRectangle(lg, null, strip);
                double pad = Math.Min(24 * U, box.Width * 0.05);
                var sub = g.LastPlayed != "" ? T(Lang.Tr("لعبتها ", "Played ") + LastPlayed(g.LastPlayed), Ds.Caption * UT, Color.FromArgb(215, 255, 255, 255), box.Width - 2 * pad, 1, Medium) : null;
                var nm = T(Named(g), (box.Width > 420 * U ? Ds.BoxTitle : Ds.Label) * UT, Colors.White, box.Width - 2 * pad, 1, Bold);
                double ty2 = box.Bottom - pad - nm.Height - (sub != null ? sub.Height + 2 * U : 0), room = box.Width - 2 * pad;
                Text(dc, nm, new Rect(box.X + pad, ty2, room, nm.Height));
                if (sub != null) Text(dc, sub, new Rect(box.X + pad, ty2 + nm.Height + 2 * U, room, sub.Height));
            }
        }
        dc.DrawRectangle(null, Ds.Pen(Br(A(Th.Text, Day ? 0.14 : 0.12)), Math.Max(1, U)), box, r, r);
    }
}

public sealed partial class LibraryWindow
{
    /// a button on the systems screen: along the strip, into its games and back (LibraryView.SystemsStage)
    void SystemsPress(int b, Func<int, int> side, Func<int, int> across)
    {
        int n = v.Systems.Count; var s = v.Systems[v.Sys];
        if (v.SysZone == 1)
        {
            int count = v.BoxCount + 1;   // (the covers, then "All games")
            if (side(b) != 0 || across(b) != 0) v.SysPick = Math.Clamp(v.SysPick + (side(b) != 0 ? side(b) : across(b)), 0, count - 1);
            else if (b is Pads.Up or Pads.East) v.SysZone = 0;
            else if (b == Pads.South)
            {
                var games = LibraryView.BoxGames(s, v.BoxCount); var pick = v.SysPick < games.Count ? games[v.SysPick] : null;
                v.SysZone = 0; Open(s);
                if (pick != null && v.List.IndexOf(pick) is >= 0 and var gi) { v.Game = gi; v.GamePos = v.GameTarget(); }
            }
            SetHelp(); return;
        }
        int step = side(b); if (step == 0) step = across(b);   // (the strip: left and right as seen, the shoulders too; it has two ends)
        if (step != 0) { int to = Math.Clamp(v.Sys + step, 0, n - 1); if (to != v.Sys) { v.Sys = to; v.SysPick = 0; } }
        else if (b == Pads.Down && !s.Tile && s.Games.Count > 0 && v.BoxCount > 0) { v.SysZone = 1; v.SysPick = 0; }
        else if (b == Pads.South) Open(s);
        SetHelp();
    }
}
