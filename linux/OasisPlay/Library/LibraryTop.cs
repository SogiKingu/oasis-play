// The top of the games screen, as the redesign's mockup (1-row) draws it: Oasis Play's mark and name, Games / Settings, the player and
// the time on one bar; under it every system as a chip (its white logo and how many games), the one open in sand. L1 / R1 go from one
// system to the next (LibraryWindow), a click on a chip opens it. A child's account has no Settings pill (like the menu).
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    public const int TopSettings = 1, TopPlayers = 2;
    public string PlayerName = "";
    static Bitmap? brand;
    static bool brandTried;

    void TopBar(DrawingContext dc)
    {
        var bar = new Rect(0, 0, W, 100 * U);
        dc.DrawRectangle(Br(A(Th.Background, 0.6)), null, bar);
        dc.DrawRectangle(Br(A(Th.Text, 0.08)), null, new Rect(0, bar.Bottom - Math.Max(1, U), W, Math.Max(1, U)));
        if (!brandTried) { brandTried = true; try { brand = new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://oasis-play/Setup/oasis-play.png"))); } catch { } }
        var ic = S(40, 22, 56, 56);
        if (brand != null) using (dc.PushClip(new RoundedRect(ic, 12 * U))) dc.DrawImage(brand, new Rect(brand.Size), ic);
        Line(dc, "Oasis Play", 30 * UT, Th.Text, S(110, 27, 260, 44), Bold);
        // Games (here) and Settings
        if (!LibData.KidsOnly)
        {
            var grp = S(330, 22, 330, 56);
            dc.DrawRectangle(Br(A(Th.Text, 0.07)), new Pen(Br(A(Th.Text, 0.1)), 1), grp, 28 * U, 28 * U);
            var games = S(334, 26, 160, 48); var sets = S(496, 26, 160, 48);
            dc.DrawRectangle(Br(Th.Selected), null, games, 24 * U, 24 * U);
            Text(dc, T(Lang.Tr("الألعاب", "Games"), 22 * UT, Th.SelectedText, 0, 1, Bold), games, 1, true);
            Text(dc, T(Lang.Tr("الإعدادات", "Settings"), 22 * UT, Th.Text2, 0, 1, Medium), sets, 1, true);
            Hit(sets, HitKind.Top, TopSettings);
        }
        // the player and the time, at the end side
        var clock = T(DateTime.Now.ToString(Lang.En ? "h:mm tt" : "h:mm"), 24 * UT, Th.Text2, 0, 1, Medium);
        var ck = E(40, 30, clock.Width / U + 4, 40); Text(dc, clock, ck, 1, true);
        if (PlayerName != "")
        {
            var nt = T(PlayerName, 21 * UT, Th.Text, 260 * U, 1, Medium); double pw = nt.Width / U + 96;
            var chip = E(40 + clock.Width / U + 30, 24, pw, 52);
            dc.DrawRectangle(Br(A(Th.Text, 0.07)), new Pen(Br(A(Th.Text, 0.1)), 1), chip, 26 * U, 26 * U);
            var av = new Rect(Rtl ? chip.Right - 46 * U : chip.X + 6 * U, chip.Y + 6 * U, 40 * U, 40 * U);
            dc.DrawEllipse(Br(Th.Selected), null, av.Center, 20 * U, 20 * U);
            var ini = T(PlayerName[..1].ToUpperInvariant(), 20 * UT, Th.SelectedText, 0, 1, Bold); dc.DrawText(ini, new Point(av.Center.X - ini.Width / 2, av.Center.Y - ini.Height / 2));
            dc.DrawText(nt, new Point(Rtl ? av.X - 12 * U - nt.Width : av.Right + 12 * U, chip.Center.Y - nt.Height / 2));
            Hit(chip, HitKind.Top, TopPlayers);
        }
    }

    /// the systems as chips under the top bar: logo (or name) and the count; the open one in sand, kept in sight
    void Chips(DrawingContext dc)
    {
        double y = 124, h = 58, gap = 12, pad = 22, logoW = 104, logoH = 26;
        var items = new List<(int i, double w, FormattedText count, FormattedText? name, string? logo)>();
        for (int i = 0; i < Systems.Count; i++)
        {
            var s = Systems[i]; if (s.Tile || s.Name == "bench") continue;
            bool sel = i == Sys;
            var logo = Th.Picture("logos/" + s.Name + ".png");
            var name = logo == null ? T(s.FullName, 20 * UT, sel ? Th.SelectedText : Th.Text, 260 * U, 1, Medium) : null;
            var count = T(s.Games.Count.ToString(), 18 * UT, sel ? A(Th.SelectedText, 0.8) : Th.Text2, 0, 1, Medium);
            double w = pad * 2 + (name != null ? name.Width / U : logoW) + 12 + count.Width / U;
            items.Add((i, w, count, name, logo));
        }
        // all in sight: centred; more than the screen holds: the row moves so the open one has one chip before it
        double room = W / U - 80, total = items.Sum(it => it.w + gap) - gap, selAt = 0, run = 0, before = 0;
        foreach (var it in items) { if (it.i == Sys) { selAt = run; break; } before = it.w + gap; run += it.w + gap; }
        double x = total <= room ? (W / U - total) / 2 : 40 - Math.Clamp(selAt - before - 20, 0, total - room);
        foreach (var (i, w, count, name, logo) in items)
        {
            if (x > W / U) break;
            var box = S(x, y, w, h); bool sel = i == Sys; x += w + gap;
            if (box.Right < 0 || box.X > W) continue;
            if (sel) dc.DrawRectangle(Br(Th.Selected), null, box, h / 2 * U, h / 2 * U);
            else dc.DrawRectangle(Br(A(Th.Text, 0.06)), new Pen(Br(A(Th.Text, 0.12)), 1), box, h / 2 * U, h / 2 * U);
            Hit(box, HitKind.Chip, i);
            double cw = (name != null ? name.Width : logoW * U);
            // in Arabic the logo first from the right, the count after it
            double lx = Rtl ? box.Right - pad * U - cw : box.X + pad * U;
            if (name != null) dc.DrawText(name, new Point(lx, box.Center.Y - name.Height / 2));
            else if (sel && Images.Get(logo, (int)(logoW * U * Px)) is { } lb)
            {
                // on the sand the white logo is drawn in the dark text colour (its shape as a mask)
                double k = lb.Size.Width / lb.Size.Height, lw = Math.Min(cw, logoH * U * k), lh = lw / k; var r = new Rect(lx + (cw - lw) / 2, box.Center.Y - lh / 2, lw, lh);
                using (dc.PushOpacityMask(new ImageBrush(lb) { Stretch = Stretch.Fill }, r)) dc.DrawRectangle(Br(Th.SelectedText), null, r);
            }
            else using (dc.PushOpacity(0.9)) Picture(dc, logo, new Rect(lx, box.Center.Y - logoH / 2 * U, cw, logoH * U));
            double cx = Rtl ? lx - 12 * U - count.Width : lx + cw + 12 * U;
            dc.DrawText(count, new Point(cx, box.Center.Y - count.Height / 2));
        }
    }
}
