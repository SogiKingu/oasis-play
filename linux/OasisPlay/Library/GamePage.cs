// The game's page (□) and what opens from it, drawn over the whole screen:
//   the page       its cover, story, facts and a picture; Play, Game settings, Favourite; under them Cheats (n) and Game manual when it has them
//   Game settings  left / right changes a setting, "everything back to Setup", Save; beside them the game as it will look
//   Cheats         the same rows: every cheat with its levels, all off, Save
//   Game manual    its pages one by one, ✕ zooms in
// What it shows and saves: GameInfo.cs. The buttons pressed in it: GamePagePress.cs.
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public enum PageView { Main, Settings, Cheats, Manual }
public enum PageBtn { Play, Settings, Favorite, Cheats, Manual }

public sealed partial class LibraryView
{
    public bool InPage; public int PageSel;
    public PageView View; public GameInfo? Info;
    public int OptSel;                     // the chosen row: a setting or cheat, then "back to Setup" / "all off", then Save
    public int[] OptOld = Array.Empty<int>();
    public string Said = "";               // "saved", in place of the line under the name
    public List<string> Pages = new(); public int PageNo; public bool Zoomed; public double ZoomY; public string PagesWhy = "";   // the manual
    int optFirst;

    /// the page's buttons, the first row and the second
    public List<PageBtn> Row1() { var l = new List<PageBtn> { PageBtn.Play }; if (Info?.Settings.Count > 0) l.Add(PageBtn.Settings); l.Add(PageBtn.Favorite); return l; }
    public List<PageBtn> Row2() { var l = new List<PageBtn>(); if (Info?.Cheats != null) l.Add(PageBtn.Cheats); if (Info?.Manual != null) l.Add(PageBtn.Manual); return l; }
    public PageBtn PageChosen() { var l = Row1().Concat(Row2()).ToList(); return l[Math.Clamp(PageSel, 0, l.Count - 1)]; }

    static readonly Typeface Icons = new(new FontFamily("avares://oasis-play/Assets/fa#Font Awesome 7 Free"), FontStyle.Normal, FontWeight.Black);
    /// the English beside the Arabic: off since the redesign (one language per screen, as the questions, the menu and Settings)
    static string Beside(string ar, string en) => "";

    void PageBack(DrawingContext dc, LibGame game, double dim)
    {
        dc.DrawRectangle(Br(Th.Background), null, new Rect(0, 0, W, H));
        if ((game.Shot ?? game.Title) is { } bg) { Picture(dc, bg, new Rect(0, 0, W, H), fill: true, peek: !Settled); dc.DrawRectangle(Br(A(Th.Background, dim)), null, new Rect(0, 0, W, H)); }
        else Backdrop(dc, Th.GamesBackground, Math.Max(Th.GamesDim, 0.5));
    }
    double PageCorner => Math.Max(Th.Corner, 12) * U;

    void Page(DrawingContext dc)
    {
        DrewSettled = Settled;
        switch (View) { case PageView.Settings or PageView.Cheats: OptionsPage(dc); return; case PageView.Manual: ManualPage(dc); return; }
        // the mockup n2-gamepage at the shared sizes (Design.cs): the top bar, the cover at the start side with a picture of the game
        // under it, then its device, its name, the facts (a small label over each value), the story and the buttons
        var s = Cur!; var game = CurGame!; PageBack(dc, game, 0.86);
        TopBar(dc);
        double cr = Ds.RCard * U, cw = W / U, ch = H / U, top = Ds.TopBarH + 50, coverW = 360, coverH = 480;
        double bottom = ch - Ds.HintBarH - 36;
        // the cover, at its own shape inside 360 x 480
        var cov = S(Ds.Margin, top, coverW, coverH); double usedH = 0;
        if (game.Cover is { } c && Images.Get(c, (int)(cov.Width * Px), !Settled) is { } bmp)
        {
            double k = Math.Min(cov.Width / bmp.Size.Width, cov.Height / bmp.Size.Height), bw = bmp.Size.Width * k, bh = bmp.Size.Height * k;
            var dst = new Rect(Rtl ? cov.Right - bw : cov.X, cov.Y, bw, bh); usedH = bh / U;
            dc.DrawRectangle(Br(Color.FromArgb(110, 0, 0, 0)), null, dst.Translate(new Vector(0, 12 * U)).Inflate(4 * U), cr, cr);
            using (dc.PushClip(new RoundedRect(dst, cr))) dc.DrawImage(bmp, new Rect(bmp.Size), dst);
        }
        else
        {
            usedH = coverH; dc.DrawRectangle(Br(A(Th.Text, 0.07)), new Pen(Br(A(Th.Text, 0.12)), 1), cov, cr, cr);
            Text(dc, T(Named(game), Ds.Label * UT, Th.Text, cov.Width * 0.85, 4, Medium, TextAlignment.Center), cov, 1, true);
        }
        // a picture of the game under the cover, when there is room
        if ((game.Shot ?? game.Title) is { } pic && game.Cover != null)
        {
            double py = top + usedH + Ds.S5, ph = Math.Min(coverW * 9 / 16, bottom - py);
            if (ph > 120) Picture(dc, pic, S(Ds.Margin, py, coverW, ph), fill: true, peek: !Settled, corner: cr);
        }

        // the start of the words: after the cover; as wide as the screen allows, never past 1100
        double ix = Ds.Margin + coverW + 56, iw = Math.Min(1100, cw - ix - Ds.Margin); var col = S(ix, 0, iw, 0); double y = top * U;
        y += Line(dc, (game.From ?? s).FullName, Ds.Label * UT, Th.Selected, new Rect(col.X, y, col.Width, 32 * U), Medium) + 2 * U;
        y += Para(dc, Named(game), Ds.Hero * UT, Th.Text, new Rect(col.X, y, col.Width, 0), 2, Bold, Ds.Hero * UT * 1.15) + 14 * U;
        if (game.Rating >= 0) { StarsFrom(dc, new Rect(col.X, y, col.Width, 20 * U), 9 * U, game.Rating); y += 34 * U; }
        // the facts: a small label over each value, side by side (the mockup's stats), only the ones the game has
        var facts = new List<(string label, string value)>();
        void Fact(string ar, string en, string v) { if (!string.IsNullOrWhiteSpace(v)) facts.Add((Lang.Tr(ar, en), v)); }
        Fact("المطوّر", "Developer", game.Developer); Fact("السنة", "Year", game.Year); Fact("النوع", "Genre", GenreText(game.Genre));
        Fact("اللاعبين", "Players", PlayersText(game.Players)); if (game.LastPlayed != "") Fact("آخر مرة لعبتها", "Last played", LastPlayed(game.LastPlayed));
        if (facts.Count > 0)
        {
            double fx = 0, rowH = 0;
            foreach (var (label, value) in facts)
            {
                var lt = T(label, Ds.Caption * UT, A(Th.Text, 0.6), 0, 1); var vt = T(value, Ds.Label * UT, Th.Text, 300 * U, 1, Medium);
                double w = Math.Max(lt.Width, vt.Width);
                if (fx > 0 && fx + w > col.Width) { y += rowH + Ds.S4 * U; fx = 0; }
                double at = Rtl ? col.Right - fx : col.X + fx;
                dc.DrawText(lt, new Point(Rtl ? at - lt.Width : at, y)); dc.DrawText(vt, new Point(Rtl ? at - vt.Width : at, y + lt.Height + 2 * U));
                rowH = lt.Height + vt.Height + 2 * U; fx += w + Ds.S7 * U;
            }
            y += rowH + Ds.S5 * U;
        }
        // the story: as many lines as leave room for the buttons
        double buttonsH = (Ds.PlayH + (Row2().Count > 0 ? Ds.S4 + Ds.PillH : 0) + Ds.S6) * U;
        int lines = Math.Clamp((int)((bottom * U - buttonsH - y) / (Ds.Body * UT * 1.6)), 0, 6);
        if (lines > 0 && game.Desc != "") y += Para(dc, game.Desc, Ds.Body * UT, A(Th.Text, 0.82), new Rect(col.X, y, col.Width, 0), lines, Regular, Ds.Body * UT * 1.6) + Ds.S6 * U;
        else y += Ds.S4 * U;

        // the buttons: Play (the row's own, 72 high) then the page's pills; the second row (cheats, manual) under them
        int n = 0;
        void Buttons(List<PageBtn> row, bool first, double h, double size)
        {
            double x = 0, cyRow = y + (first ? Ds.PlayH : h) / 2 * U;   // (every button of a row on one middle line)
            foreach (var btn in row)
            {
                var (icon, ar, en) = btn switch
                {
                    PageBtn.Play => ("\uf04b", "العب", "Play"),
                    PageBtn.Settings => ("\uf1de", "إعدادات اللعبة", "Game settings"),
                    PageBtn.Favorite => game.Favorite ? ("\uf005", "شيلها من المفضلة", "Unfavourite") : ("\uf005", "أضف للمفضلة", "Favourite"),
                    PageBtn.Cheats => ("\ue2ca", $"أكواد الغش ({Info!.Cheats!.items.Count})", $"Cheats ({Info.Cheats.items.Count})"),
                    _ => ("\uf02d", "كتيّب اللعبة", "Game manual"),
                };
                bool play = btn == PageBtn.Play, sel = n++ == PageSel; double bh = play ? Ds.PlayH : h, fs = play ? Ds.PlayText : size;
                var color = play || sel ? Th.SelectedText : Th.Text;
                var ft = T(Lang.Tr(ar, en), fs * UT, color, 0, 1, play || sel ? Bold : Medium);
                double isz = (play ? 20 : Ds.IconM) * U, gap = 12 * U, inner = isz + gap + ft.Width, w = inner / U + (play ? 92 : 48);
                var b0 = S(ix + x, 0, w, bh); var b = new Rect(b0.X, cyRow - bh / 2 * U, b0.Width, b0.Height);
                if (play)
                {
                    var grad = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative) };
                    grad.GradientStops.Add(new GradientStop(Color.Parse("#FFC27A"), 0)); grad.GradientStops.Add(new GradientStop(Color.Parse("#F08A3E"), 1));
                    if (sel) dc.DrawRectangle(Br(A(Th.Selected, 0.25)), null, b.Inflate(6 * U), (bh / 2 + 6) * U, (bh / 2 + 6) * U);
                    dc.DrawRectangle(grad, null, b, bh / 2 * U, bh / 2 * U);
                }
                else dc.DrawRectangle(Br(sel ? Th.Selected : A(Th.Text, 0.07)), sel ? null : new Pen(Br(A(Th.Text, 0.16)), 1), b, bh / 2 * U, bh / 2 * U);
                if (sel && play) dc.DrawRectangle(null, new Pen(Br(Th.Text), 2 * U), b.Inflate(3 * U), (bh / 2 + 3) * U, (bh / 2 + 3) * U);
                Hit(b, HitKind.PageButton, n - 1);
                double at = Rtl ? b.Right - (b.Width - inner) / 2 : b.X + (b.Width - inner) / 2;
                var ic = new Point(Rtl ? at - isz / 2 : at + isz / 2, b.Center.Y);
                IconAt(dc, icon, isz / 1.2, btn == PageBtn.Favorite && game.Favorite && !sel ? Color.Parse("#FFD166") : color, ic, btn == PageBtn.Favorite && game.Favorite);
                at += (Rtl ? -1 : 1) * (isz + gap);
                dc.DrawText(ft, new Point(Rtl ? at - ft.Width : at, b.Center.Y - ft.Height / 2));
                x += w + Ds.S3;
            }
        }
        Buttons(Row1(), true, Ds.PillH, Ds.Button); y += (Ds.PlayH + Ds.S4) * U;
        if (Row2() is { Count: > 0 } r2) Buttons(r2, false, Ds.PillH, Ds.Button);
    }

    /// a game's kind in the screen's language: the common English words of the game lists in Arabic (a word with no Arabic stays)
    static readonly Dictionary<string, string> GenresAr = new(StringComparer.OrdinalIgnoreCase)
    {
        ["action"] = "أكشن", ["adventure"] = "مغامرة", ["platform"] = "منصات", ["platformer"] = "منصات", ["racing"] = "سباق", ["driving"] = "سباق",
        ["sports"] = "رياضة", ["sport"] = "رياضة", ["puzzle"] = "ألغاز", ["fighting"] = "قتال", ["beat'em up"] = "قتال شوارع", ["beat 'em up"] = "قتال شوارع",
        ["shooter"] = "تصويب", ["shoot'em up"] = "تصويب", ["shoot 'em up"] = "تصويب", ["role-playing"] = "تقمّص أدوار", ["role playing"] = "تقمّص أدوار",
        ["rpg"] = "تقمّص أدوار", ["strategy"] = "استراتيجية", ["simulation"] = "محاكاة", ["music"] = "موسيقى", ["rhythm"] = "إيقاع",
        ["party"] = "حفلات", ["board"] = "ألعاب لوحية", ["card"] = "ورق", ["horror"] = "رعب", ["survival"] = "بقاء", ["stealth"] = "تخفّي",
        ["arcade"] = "أركيد", ["pinball"] = "فليبرز", ["educational"] = "تعليمية", ["quiz"] = "أسئلة", ["compilation"] = "مجموعة", ["open world"] = "عالم مفتوح",
        ["sandbox"] = "عالم مفتوح", ["light-gun"] = "مسدس ضوئي", ["lightgun"] = "مسدس ضوئي", ["flight"] = "طيران", ["maze"] = "متاهات", ["breakout"] = "تكسير الطوب",
        ["first-person"] = "منظور أول", ["third-person"] = "منظور ثالث", ["visual novel"] = "رواية مصوّرة", ["metroidvania"] = "مترويدفانيا", ["casual"] = "خفيفة",
    };
    static string GenreText(string g)
    {
        if (Lang.En || g == "" || !English(g)) return g;
        var parts = System.Text.RegularExpressions.Regex.Split(g, @"\s*[/,;]\s*|\s+-\s+").Where(p => p != "").Select(p => GenresAr.TryGetValue(p.Trim(), out var a) ? a : p.Trim()).Distinct().ToList();
        return string.Join("، ", parts);
    }

    // ================= Game settings, and Cheats: rows on the start side, what they do on the end side
    (string ar, string en, string[] optAr, string[] optEn, int value) Row(int i)
    {
        if (View == PageView.Settings) { var s = Info!.Settings[i]; return (s.Ar, s.En, s.OptAr, s.OptEn, s.Value); }
        var c = Info!.Cheats!.items[i]; return (c.ar, c.en, c.opts.Select(o => o.ar).ToArray(), c.opts.Select(o => o.en).ToArray(), Info.CheatVals[i]);
    }
    public int Options => Info == null ? 0 : View == PageView.Settings ? Info.Settings.Count : Info.Cheats?.items.Count ?? 0;
    public int[] OptNow() => View == PageView.Settings ? Info!.Settings.Select(s => s.Value).ToArray() : (int[])Info!.CheatVals.Clone();
    public bool OptChanged => Info != null && View is PageView.Settings or PageView.Cheats && !OptNow().SequenceEqual(OptOld);

    void OptionsPage(DrawingContext dc)
    {
        var s = Cur!; var game = CurGame!; bool set = View == PageView.Settings; PageBack(dc, game, 0.86);
        double cr = PageCorner, d = OasisPlay.Library.Theme.DeviceScale;
        // the game: small cover, name, what this page is
        double tx = 90;
        if (game.Cover is { } c && Images.Get(c, (int)(440 * U * Px)) is { } bmp)   // (the page's own cover picture, there already)
        {
            double h = 130 * U, w = bmp.Size.Width * h / bmp.Size.Height; var b = S(90, 70, w / U, 130);
            using (dc.PushClip(new RoundedRect(b, 8 * U))) dc.DrawImage(bmp, new Rect(bmp.Size), b);
            tx = 90 + w / U + 28;
        }
        var head = S(tx, 0, W / U - tx - 90, 0);
        Line(dc, Join("  ·  ", set ? Lang.Tr("إعدادات اللعبة", "Game settings") : Lang.Tr("أكواد الغش", "Cheats"), Beside("", set ? "Game settings" : "Cheats"), (game.From ?? s).FullName), Ds.Label * U * d, Th.Selected, new Rect(head.X, 64 * U, head.Width, 30 * U), Medium);
        Line(dc, Named(game), Ds.PageTitle * U * d, Th.Text, new Rect(head.X, 96 * U, head.Width, 52 * U), Bold);
        var under = Said != "" ? Said : set ? Lang.Tr("تنحفظ لهاللعبة بس. «الأساسي» يعني اللي اخترته في التثبيت.", "Saved for this game only. “Setup” is what you picked in the setup.")
            : Lang.Tr("تنحفظ لهاللعبة بس، وتشتغل من أول ما تفتحها.", "Saved for this game only; they work when you start it.");
        Line(dc, under, Ds.Small * U * d, Said != "" ? Th.Selected : A(Th.Text, 0.78), new Rect(head.X, 152 * U, head.Width, 30 * U));
        // the rows (a long list of cheats: the ones around the chosen one)
        int n = Options, last = Math.Min(OptSel, n - 1); double rw = 790, rh = Ds.RowH * d, step = rh + 6, y = 230; int fit = Math.Max(2, (int)((H / U - Ds.HintBarH - 30 - y - 2 * step - 36) / step));
        optFirst = n <= fit ? 0 : Math.Clamp(optFirst, Math.Max(0, last - fit + 1), Math.Min(n - fit, last));
        // a word in the row, from the start side on; how much room is left
        double at = 0, room = 0;
        void Put(FormattedText f, double cy) { dc.DrawText(f, new Point(Rtl ? at - f.Width : at, cy - f.Height / 2)); at += (Rtl ? -1 : 1) * (f.Width + 14 * U); room -= f.Width + 14 * U; }
        for (int i = optFirst; i < Math.Min(n, optFirst + fit); i++, y += step)
        {
            var r = Row(i); bool sel = i == OptSel; var b = S(90, y, rw, rh); var color = sel ? Th.SelectedText : Th.Text; Hit(b, HitKind.Option, i);
            if (sel) dc.DrawRectangle(Br(Th.Selected), null, b, cr, cr);
            // the value between two arrows at the end side
            var val = Lang.En ? r.optEn[r.value] : r.optAr[r.value]; string tag = "";
            if (set)
            {
                var st = Info!.Settings[i]; int bk = Array.IndexOf(st.Values, Info.Basic[i]); string basic = bk >= 0 ? (Lang.En ? st.OptEn : st.OptAr)[bk + 1] : "";
                if (st.Value == 0 && basic != "") val += " · " + basic;   // "Setup · 4K": what it is now
                else if (st.Value > 0 && basic != "") tag = Lang.Tr("الأساسي: ", "Setup: ") + basic;
            }
            var vt = T(val, Ds.Label * U * d, color, 330 * U, 1, sel ? Bold : Medium); double pad = 24 * U, aw = 7 * U, gap = 14 * U, cy = b.Center.Y; var arrows = A(color, sel ? 0.75 : 0.5);
            double vx = Rtl ? b.X + pad + aw + gap : b.Right - pad - aw - gap - vt.Width; dc.DrawText(vt, new Point(vx, cy - vt.Height / 2));
            Chevron(dc, vx - gap - aw, cy, aw, true, arrows); Chevron(dc, vx + vt.Width + gap, cy, aw, false, arrows);
            // its name, the English beside it, and the setup's own choice when the game has another
            at = Rtl ? b.Right - pad : b.X + pad; room = b.Width - 2 * pad - vt.Width - 2 * (aw + gap) - 20 * U;
            var tt = tag != "" ? T(tag, Ds.Caption * U * d, sel ? A(color, 0.85) : A(Th.Text, 0.6)) : null; var en = Beside(r.ar, r.en);
            Put(T(Lang.Tr(r.ar, r.en), Ds.Label * U * d, color, room, 1, sel ? Bold : Medium), cy);
            var te = en != "" && room > 60 * U ? T(en, Ds.Caption * U * d, A(color, 0.7), room) : null;
            bool side = tt != null && room >= tt.Width + (te != null ? te.Width + 14 * U : 0);   // (no room for all three on the line: the tag under the name)
            if (te != null) Put(te, cy);
            if (tt != null && side) Put(tt, cy);
            else if (tt != null) { tt = T(tag, Ds.Caption * U * d, sel ? A(color, 0.85) : A(Th.Text, 0.6)); dc.DrawText(tt, new Point(Rtl ? b.Right - pad - tt.Width : b.X + pad, b.Bottom - tt.Height - 2 * U)); }
        }
        if (n > fit) { Line(dc, Lang.Tr($"{last + 1} من {n}", $"{last + 1} of {n}"), Ds.Caption * U, A(Th.Text, 0.6), S(120, y - 2, 300, 26)); y += 22; }
        y += 8; dc.DrawRectangle(Br(A(Th.Text, 0.2)), null, S(90, y, rw, 1.5)); y += 14;
        var acts = new[] { set ? ("رجّع كل شي للأساسي", "Everything back to Setup") : ("وقّف كل الأكواد", "All cheats off"), ("احفظ", "Save") };
        for (int i = 0; i < 2; i++, y += step)
        {
            bool sel = OptSel == n + i; var b = S(90, y, rw, rh); var color = sel ? Th.SelectedText : Th.Text; Hit(b, HitKind.Option, n + i); if (sel) dc.DrawRectangle(Br(Th.Selected), null, b, cr, cr);
            at = Rtl ? b.Right - 30 * U : b.X + 30 * U; Put(T(Lang.Tr(acts[i].Item1, acts[i].Item2), Ds.Label * U * d, color, 0, 1, sel ? Bold : Medium), b.Center.Y);
            if (Beside(acts[i].Item1, acts[i].Item2) is { Length: > 0 } en) Put(T(en, Ds.Caption * U * d, A(color, 0.7)), b.Center.Y);
        }
        // the end side: the game as it will look, and a word about the chosen row
        double pw = Math.Min(820, W / U - 90 * 2 - rw - 40); if (pw < 300) return; var box = E(90, 230, pw, pw * 9 / 16); bool shows = (game.Shot ?? game.Title ?? game.Cover) != null;   // (a game with no picture yet: only the words, not an empty black screen)
        if (shows) Preview(dc, game, box, cr);
        double by = shows ? box.Bottom + 12 * U : box.Y;
        if (!shows) { } else if (set) { Text(dc, T(Lang.Tr("كذا بتطلع اللعبة", "How the game will look"), Ds.Small * U * d, A(Th.Text, 0.75)), new Rect(box.X, by, box.Width, 32 * U), 1); by += 44 * U; } else by += 8 * U;
        var nt = T(Note(), Ds.Body * U * d, Th.Text, box.Width - 44 * U, 4, Regular, Rtl ? TextAlignment.Right : TextAlignment.Left, Ds.Body * U * d * Ds.LineK);
        var nb = new Rect(box.X, by, box.Width, nt.Height + 28 * U); dc.DrawRectangle(Br(A(Th.Text, 0.1)), null, nb, cr, cr); dc.DrawText(nt, new Point(nb.X + 22 * U, nb.Y + 14 * U));
    }
    void Chevron(DrawingContext dc, double x, double cy, double w, bool left, Color c)
    {
        var pen = new Pen(Br(c), 2.5 * U, lineCap: PenLineCap.Round); double h = w * 0.95;
        var tip = new Point(left ? x : x + w, cy); double back = left ? x + w : x;
        dc.DrawLine(pen, new Point(back, cy - h), tip); dc.DrawLine(pen, tip, new Point(back, cy + h));
    }
    string Note()
    {
        int n = Options; bool set = View == PageView.Settings;
        if (OptSel == n) return set ? Lang.Tr("كل إعداد يرجع لاختيارك في التثبيت. ما ينحفظ إلا لما تضغط «احفظ».", "Every setting goes back to what you picked in the setup. Nothing is kept until you press Save.")
            : Lang.Tr("كل الأكواد توقف. ما ينحفظ إلا لما تضغط «احفظ».", "Every cheat goes off. Nothing is kept until you press Save.");
        if (OptSel > n) return Lang.Tr("يحفظها لهاللعبة، وتشتغل من المرة الجاية اللي تفتحها. وتقدر تغيّرها من قائمة اللعبة وأنت تلعب بعد.", "Keeps them for this game, from the next time you start it. You can change them in the in-game menu too.");
        if (!set) return Lang.Tr("الكود يشتغل مع اللعبة من أول ما تفتحها. لو صار شي غريب في اللعبة وقّفه من هنا.", "A cheat works from the moment the game starts. If the game acts strangely, turn it off here.");
        var s = Info!.Settings[OptSel];
        return s.Id switch
        {
            "res" => Lang.Tr("الدقة: كل ما زادت صارت الصورة أوضح وزاد الشغل على الكمبيوتر. لو صارت اللعبة ثقيلة نزّلها درجة.", "Resolution: higher is sharper and more work for the PC. If the game runs slowly, go one step down."),
            "wide" => Lang.Tr("شاشة عريضة: اللعبة تملي الشاشة وتشوف أكثر من الجوانب. لو طلع شي مكانه غلط في اللعبة، اختر «إطفاء».", "Widescreen: the game fills the screen and shows more at the sides. If something looks out of place, choose Off."),
            "aspect" => Lang.Tr("نسبة العرض: 4:3 مثل التلفزيون أيام زمان (موصى به)، «بكسل مربع» أدق شوي، و16:9 تمدّ الصورة على الشاشة كلها.", "Aspect ratio: 4:3 is like the old TVs (recommended), Square pixel is a little sharper, and 16:9 stretches the picture over the whole screen."),
            _ when s.Values.Contains("scanlines") => Lang.Tr("شكل الشاشة: يرسم خطوط وانحناءة التلفزيون القديم. «بدون» يطلع الصورة صافية، و«سكان لاين» خطوط بس.", "Screen look: draws the lines and the curve of an old TV. Off keeps the picture clean, Scanlines is the lines only."),
            _ => Lang.Tr("شكل الشاشة: «شاشة CRT» ترسم خطوط وانحناءة التلفزيون القديم، و«بدون» يطلع الصورة صافية.", "Screen look: CRT draws the lines and the curve of an old TV, Off keeps the picture clean."),
        };
    }
    /// the game's own picture the way the settings show it: wide or 4:3, with the old TV's lines or without
    void Preview(DrawingContext dc, LibGame game, Rect box, double cr)
    {
        dc.DrawRectangle(Br(Color.FromArgb(110, 0, 0, 0)), null, box.Translate(new Vector(0, 10 * U)).Inflate(5 * U), cr, cr);
        using var clip = dc.PushClip(new RoundedRect(box, cr)); dc.DrawRectangle(Brushes.Black, null, box);
        bool old = Info!.Settings.Any(s => s.Id == "aspect"); double ratio = 16 / 9.0;
        if (old) ratio = Info.Now("aspect") switch { "16:9" => 16 / 9.0, "pixel" => Info.Core switch { "genesis_plus_gx" or "picodrive" => 320 / 224.0, "snes9x" => 256 / 224.0, "mesen" => 256 / 240.0, _ => 4 / 3.0 }, _ => 4 / 3.0 };
        else if (Info.Settings.Any(s => s.Id == "wide")) ratio = Info.Now("wide") == "on" ? 16 / 9.0 : 4 / 3.0;
        else if (Info.Emu == "retroarch") ratio = 4 / 3.0;
        double w = Math.Min(box.Width, box.Height * ratio); var pic = new Rect(box.Center.X - w / 2, box.Y, w, box.Height);
        var file = game.Shot ?? game.Title ?? game.Cover;
        // an old game: its whole picture, made as wide as the choice says; the others fill the shape (a wider screen shows more, nothing is stretched)
        if (old && file != null) { if (Images.Get(file, (int)(box.Width * Px)) is { } bmp) dc.DrawImage(bmp, new Rect(bmp.Size), pic); } else Picture(dc, file, pic, fill: true);
        var shader = Info.Now("shader"); if (shader is not ("scanlines" or "crt")) return;
        double line = Math.Max(1, Math.Round(2 * U * Px)) / Px; var dark = Br(Color.FromArgb(shader == "crt" ? (byte)105 : (byte)90, 0, 0, 0));   // (whole pixels: even lines on every screen)
        for (double y = Math.Round(pic.Y * Px) / Px; y < pic.Bottom; y += line * 2) dc.DrawRectangle(dark, null, new Rect(pic.X, y, pic.Width, line));
        if (shader != "crt") return;
        var rg = new RadialGradientBrush { RadiusX = new RelativeScalar(0.75, RelativeUnit.Relative), RadiusY = new RelativeScalar(0.75, RelativeUnit.Relative) };
        rg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.5)); rg.GradientStops.Add(new GradientStop(Color.FromArgb(200, 0, 0, 0), 1));
        dc.DrawRectangle(rg, null, pic);
    }

    // ================= the manual's pages
    void ManualPage(DrawingContext dc)
    {
        dc.DrawRectangle(Br(Color.Parse("#121216")), null, new Rect(0, 0, W, H)); double room = H * 0.94;
        if (Pages.Count == 0) { Text(dc, T(Lang.Pick(PagesWhy), Ds.BoxTitle * UT, Th.Text, face: Medium), new Rect(0, 0, W, room), 1, true); return; }
        int no = Math.Clamp(PageNo, 0, Pages.Count - 1); if (no + 1 < Pages.Count) Images.Get(Pages[no + 1], 3840);   // (the next one ready)
        if (Images.Get(Pages[no], 3840) is not { } bmp) return;   // (as it was made, 2160 lines tall)
        double k = Zoomed ? W * 0.96 / bmp.Size.Width : Math.Min(W * 0.96 / bmp.Size.Width, room / bmp.Size.Height), w = bmp.Size.Width * k, h = bmp.Size.Height * k;
        ZoomY = Math.Clamp(ZoomY, 0, Math.Max(0, h - room) / room);
        using (dc.PushClip(new Rect(0, 0, W, room))) dc.DrawImage(bmp, new Rect(bmp.Size), new Rect((W - w) / 2, h > room ? -ZoomY * room : (room - h) / 2, w, h));
    }
}
