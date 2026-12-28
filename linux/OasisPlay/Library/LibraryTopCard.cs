// The two cards that drop from the top bar (LibraryTop.cs), one at a time, drawn in the screens' own hand:
//   the logo's: Oasis Play itself. The updates (their own card: LibraryUpdates.cs), what is new, dark / light, the language, a problem
//     reported (by email or on GitHub: a second page), exit, and the version at its foot. In Games and in Settings
//   the view's: a small drawing of each view, and in the grid the covers' size under them
// The mouse, the keyboard (arrows, Enter, Esc) and the controller (arrows, ✕, ○) all work on them. The controller's right stick (R3, V on
// the keyboard) still goes to the next view at once: the view's card shows for a moment then, so the eye sees where it is, and it goes
// away by itself; nothing waits for it (TopCardGlance).
// Tests: --topcard brand | report | view opens one at the start (a picture).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Rendering;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    /// the card that is down ("brand", "report", "view"; null: none), the row or the view the arrows are on, and whether it is only shown
    /// for a moment after R3 (it takes no buttons then)
    public string? TopCard; public int CardSel; public bool CardGlance;
    public bool CardOver;   // the pointer is on one of the card's buttons
    bool CardOn(int n) => n == CardSel && (!MouseMode || CardOver);
    /// where the two buttons are (as drawn last): their cards drop under them
    public Rect BrandBox, ViewBox;
    /// what a click finds on the card: a row or a view (its number), CardLess / CardMore: the covers' - and +
    public readonly List<(Rect box, int code)> CardHits = new(); public Rect CardBox;
    public const int CardLess = 100, CardMore = 101;
    bool? hasNews;
    /// this version's place in the changes' file (-1: not in it), and every version there
    public static (int i, List<string> all) NewsOf() { var all = Setup.SelfUpdate.Versions(); return (Setup.SelfUpdate.IsRelease ? all.IndexOf(Setup.SelfUpdate.Version) : all.Count > 0 ? 0 : -1, all); }
    /// the logo's rows, top to bottom ("-": a line between two groups)
    public List<(string id, string glyph, string words, string value)> CardRows()
    {
        var l = new List<(string, string, string, string)>();
        if (TopCard == "report")
        {
            l.Add(("email", "\uf0e0", Lang.Tr("بالإيميل", "By email"), "")); l.Add(("github", "\uf0c1", Lang.Tr("على GitHub", "On GitHub"), "")); l.Add(("-", "", "", ""));
            l.Add(("back", "\uf2ea", Lang.Tr("رجوع", "Back"), "")); return l;
        }
        l.Add(("updates", "\uf2f1", Lang.Tr("التحديثات", "Updates"), NewVersion is { } nv ? Lang.Tr($"نسخة {nv} جاهزة", $"{nv} is ready") : UpdateDot ? Lang.Tr("فيه شي جديد", "Something new") : Lang.Tr("عندك آخر نسخة", "Up to date")));
        if (hasNews ??= NewsOf().i >= 0) l.Add(("news", "\uf0a1", Lang.Tr("وش الجديد", "What's new"), "")); l.Add(("-", "", "", ""));   // (no notes for this version: no row that does nothing)
        l.Add(("look", Day ? "\uf186" : "\uf185", Day ? Lang.Tr("الوضع الداكن", "Dark look") : Lang.Tr("الوضع الفاتح", "Light look"), KeyMode ? "Ctrl+T" : "")); l.Add(("language", "\uf0ac", Lang.Tr("اللغة", "Language"), "")); l.Add(("-", "", "", ""));
        l.Add(("report", "\uf188", Lang.Tr("بلّغ عن مشكلة", "Report a problem"), "")); l.Add(("exit", "\uf011", Lang.Tr("الخروج", "Exit"), "")); return l;
    }

    /// the view's button: the view now as a small drawing, its name where there is room, a small arrow
    void ViewButton(DrawingContext dc, Rect b, bool word)
    {
        ViewBox = b; bool on = TopOn(TopView) || TopCard == "view" && !CardGlance; double r = b.Height / 2;
        dc.DrawRectangle(Br(A(Th.Text, on ? 0.12 : 0.06)), Ds.Pen(Br(on ? Th.Selected : A(Th.Text, 0.12)), Math.Max(1, on ? 1.5 * U : 1)), b, r, r);
        double mw = 36 * U, mh = mw * 54 / 84; var m = new Rect(Rtl ? b.Right - 16 * U - mw : b.X + 16 * U, b.Center.Y - mh / 2, mw, mh); ViewDrawing(dc, Look, m, A(Th.Text, 0.45), Ds.AccTo);
        if (word) { var t = T(LookName(Look), Ds.TopText * UT, Th.Text, 0, 1, Medium); dc.DrawText(t, new Point(Rtl ? m.X - 10 * U - t.Width : m.Right + 10 * U, b.Center.Y - t.Height / 2)); }
        Chevron(dc, new Point(Rtl ? b.X + 18 * U : b.Right - 18 * U, b.Center.Y));
        Hit(b, HitKind.Top, TopView); Spot(b, Zone.Top, TopView, r);
        if (TopOn(TopView) && TopCard == null) Tip(dc, Lang.Tr("شكل العرض", "View") + " · " + (KeyMode ? "V" : PadWord("R3")), b, false);
    }

    /// a view in a few boxes, in this place (84 x 54 in shape): main, what is chosen in it
    void ViewDrawing(DrawingContext dc, string look, Rect r, Color ink, Color main)
    {
        double s = r.Width / 84;
        void B(double x, double y, double w, double h, Color c, double corner = 3) => dc.DrawRectangle(Br(c), null, new Rect(Rtl ? r.Right - (x + w) * s : r.X + x * s, r.Y + y * s, w * s, h * s), corner * s, corner * s);
        Color faint = A(ink, 0.6);
        switch (look)
        {
            case "grid":
                for (int j = 0; j < 2; j++) for (int i = 0; i < 3; i++) B(2 + i * 18, 4 + j * 24, 15, 21, i + j == 0 ? main : ink);
                B(58, 4, 24, 45, faint); break;
            case "stage":
                B(2, 3, 80, 27, faint); B(7, 9, 22, 4, main, 2); B(7, 17, 32, 3, ink, 1.5);
                for (int i = 0; i < 5; i++) B(2 + i * 16.5, 34, 13.5, 17, i == 0 ? main : ink); break;
            case "shelves":
                for (int j = 0; j < 2; j++) for (int i = 0; i < 3; i++)
                {
                    bool on = i == 1 && j == 0; B(2 + i * 27.5, 4 + j * 24, 25, 21, on ? main : faint);
                    for (int q = 0; q < 3; q++) B(6 + i * 27.5 + q * 6, 15 + j * 24, 5, 10, on ? A(Day ? Colors.White : Th.Background, 0.85) : ink, 1);
                }
                break;
            case "wheel":
                foreach (var (y, k) in new[] { (3.0, 0.5), (11, 1), (36, 1), (45, 0.5) }) B(8, y, 16, 4.5, A(ink, k), 2);
                B(2, 20, 28, 13, main); B(38, 5, 44, 28, faint); B(38, 36, 21, 13, ink); B(61, 36, 21, 13, ink); break;
            default:   // (the row)
                B(29, 3, 26, 34, main, 4); B(12, 9, 14, 24, ink); B(58, 9, 14, 24, ink); B(2, 9, 7, 24, faint); B(75, 9, 7, 24, faint);
                B(27, 42, 30, 3, ink, 1.5); B(33, 48, 18, 3, faint, 1.5); break;
        }
    }

    /// the covers' size has its line in the view's card: only where it changes something
    public bool CardCovers => Look == "grid" && InGames && !InPage;

    /// the card that is down, over everything (TopCardLayer draws it)
    public void DrawTopCard(DrawingContext dc)
    {
        CardHits.Clear(); if (TopCard == null || U <= 0) return;
        if (TopCard == "view") DrawViewCard(dc); else DrawBrandCard(dc);
    }
    void CardBack(DrawingContext dc, Rect card)
    {
        CardBox = card; var o = Th.HelpBar;
        dc.DrawRectangle(Br(Color.FromRgb(o.R, o.G, o.B)), Ds.Pen(Br(A(Th.Text, 0.12)), 1), new RoundedRect(card, 20 * U), BoxShadows.Parse(FormattableString.Invariant($"0 {12 * U:0.#} {36 * U:0.#} 0 #66000000")));
    }
    void DrawBrandCard(DrawingContext dc)
    {
        if (BrandBox.Width <= 0) return;
        var rows = CardRows(); bool report = TopCard == "report";
        double w = 380, rh = 52, head = report ? 58 : 0, foot = report ? 0 : 34, h = rows.Sum(r => r.id == "-" ? 13 : rh) + 20 + head + foot;
        var card = S(24, Ds.TopBarH + 10, w, h); CardBack(dc, card); double y = card.Y + (10 + head) * U; int n = 0;
        if (report) { var ht = T(Lang.Tr("بلّغ عن مشكلة", "Report a problem"), Ds.BoxTitle * UT, Th.Text, card.Width - 48 * U, 1, Bold); dc.DrawText(ht, new Point(Rtl ? card.Right - 24 * U - ht.Width : card.X + 24 * U, card.Y + 38 * U - ht.Height / 2)); }
        foreach (var (id, glyph, words, value) in rows)
        {
            if (id == "-") { dc.DrawRectangle(Br(A(Th.Text, 0.1)), null, new Rect(card.X + 20 * U, y + 6 * U, card.Width - 40 * U, Math.Max(1, U))); y += 13 * U; continue; }
            var r = new Rect(card.X + 10 * U, y, card.Width - 20 * U, rh * U); y += rh * U; bool on = CardOn(n); CardHits.Add((r, n)); n++;
            if (on) dc.DrawRectangle(Br(A(Th.Text, 0.07)), Ds.Pen(Br(Th.Selected), Math.Max(1, 2 * U)), r.Deflate(new Thickness(0, 1 * U)), 14 * U, 14 * U);
            IconAt(dc, glyph, Ds.IconM * U, on ? Th.Text : Th.Text2, new Point(Rtl ? r.Right - 28 * U : r.X + 28 * U, r.Center.Y));
            var t = T(words, Ds.TopText * 1.05 * UT, Th.Text, 0, 1, Medium); dc.DrawText(t, new Point(Rtl ? r.Right - 54 * U - t.Width : r.X + 54 * U, r.Center.Y - t.Height / 2));
            // at the end: a word (a new version is ready: with the dot), or the two languages, the one in use lit
            if (id == "language")
            {
                var a = T("العربية", Ds.Small * UT, Lang.En ? Th.Text2 : Ds.AccInkColor, 0, 1, Lang.En ? Medium : Bold); var e = T("English", Ds.Small * UT, Lang.En ? Ds.AccInkColor : Th.Text2, 0, 1, Lang.En ? Bold : Medium);
                double aw = a.Width + 24 * U, ew = e.Width + 24 * U, ph = 34 * U; var pill = new Rect(Rtl ? r.X + 12 * U : r.Right - 12 * U - aw - ew - 6 * U, r.Center.Y - ph / 2, aw + ew + 6 * U, ph);
                var ab = new Rect(Rtl ? pill.Right - 3 * U - aw : pill.X + 3 * U, pill.Y + 3 * U, aw, ph - 6 * U); var eb = new Rect(Rtl ? pill.X + 3 * U : pill.Right - 3 * U - ew, ab.Y, ew, ab.Height);
                dc.DrawRectangle(Br(A(Th.Text, 0.06)), Ds.Pen(Br(A(Th.Text, 0.1)), 1), pill, ph / 2, ph / 2); dc.DrawRectangle(Ds.AccGrad, null, Lang.En ? eb : ab, ab.Height / 2, ab.Height / 2);
                dc.DrawText(a, new Point(ab.Center.X - a.Width / 2, ab.Center.Y - a.Height / 2)); dc.DrawText(e, new Point(eb.Center.X - e.Width / 2, eb.Center.Y - e.Height / 2));
            }
            else if (value != "")
            {
                bool dot = id == "updates" && UpdateDot; var vt = T(value, Ds.Small * UT, dot ? AccText : Th.Text2, 0, 1, Medium); double vx = Rtl ? r.X + 16 * U : r.Right - 16 * U - vt.Width;
                dc.DrawText(vt, new Point(vx, r.Center.Y - vt.Height / 2)); if (dot) dc.DrawEllipse(Br(Color.Parse("#E5484D")), null, new Point(Rtl ? vx + vt.Width + 12 * U : vx - 12 * U, r.Center.Y), 4.5 * U, 4.5 * U);
            }
        }
        if (foot > 0) { var ft = T("Oasis Play " + Version + "  ·  " + (OperatingSystem.IsWindows() ? Lang.Tr("ويندوز", "Windows") : Lang.Tr("لينكس", "Linux")), Ds.Caption * UT, Th.Text2, 0, 1, Medium); dc.DrawText(ft, new Point(card.Center.X - ft.Width / 2, card.Bottom - 32 * U)); }
    }
    void DrawViewCard(DrawingContext dc)
    {
        if (ViewBox.Width <= 0) return;
        bool cov = CardCovers; double tw = 112, w = tw * Looks.Length + 28, h = 14 + 116 + 14 + (cov ? 62 : 0);
        var card = new Rect(Math.Clamp(ViewBox.Center.X - w / 2 * U, 16 * U, Math.Max(16 * U, W - (w + 16) * U)), (Ds.TopBarH + 10) * U, w * U, h * U); CardBack(dc, card);
        for (int i = 0; i < Looks.Length; i++)
        {
            var c = new Rect(Rtl ? card.Right - (14 + (i + 1) * tw) * U : card.X + (14 + i * tw) * U, card.Y + 14 * U, tw * U, 116 * U).Deflate(4 * U); bool now = Looks[i] == Look, on = CardOn(i) && !CardGlance;
            // (the view in use: its drawing and name in sand; the ring: where the arrows or the mouse are)
            if (now || on) dc.DrawRectangle(Br(A(Th.Text, 0.07)), on || CardGlance ? Ds.Pen(Br(Th.Selected), Math.Max(1, 2 * U)) : null, c, 14 * U, 14 * U);
            ViewDrawing(dc, Looks[i], new Rect(c.Center.X - 42 * U, c.Y + 13 * U, 84 * U, 54 * U), A(Th.Text, 0.3), now ? Ds.AccTo : A(Th.Text, 0.6));
            var t = T(LookName(Looks[i]), Ds.TopText * UT, now ? AccText : on ? Th.Text : Th.Text2, 0, 1, now ? Bold : Medium); dc.DrawText(t, new Point(c.Center.X - t.Width / 2, c.Bottom - 20 * U - t.Height / 2));
            CardHits.Add((c, i));
        }
        if (!cov) return;
        double ly = card.Y + 137 * U, cy = ly + 34 * U, pw = 176; bool sel = CardOn(Looks.Length) && !CardGlance;
        dc.DrawRectangle(Br(A(Th.Text, 0.1)), null, new Rect(card.X + 24 * U, ly, card.Width - 48 * U, Math.Max(1, U)));
        var ct = T(Lang.Tr("حجم الأغلفة", "Cover size"), Ds.TopText * UT, Th.Text, 0, 1, Medium); dc.DrawText(ct, new Point(Rtl ? card.Right - 28 * U - ct.Width : card.X + 28 * U, cy - ct.Height / 2));
        // (- on the left and + on the right in both languages, as L2 / R2 on the controller; the end one dim at the smallest / the biggest)
        var p = new Rect(Rtl ? card.X + 24 * U : card.Right - (24 + pw) * U, cy - 20 * U, pw * U, 40 * U);
        dc.DrawRectangle(Br(A(Th.Text, sel ? 0.1 : 0.06)), Ds.Pen(Br(sel ? Th.Selected : A(Th.Text, 0.12)), sel ? Math.Max(1, 2 * U) : 1), p, 20 * U, 20 * U);
        IconAt(dc, "\uf068", Ds.IconS * U, A(Th.Text, CoverSize > 0 ? 0.9 : 0.28), new Point(p.X + 24 * U, cy)); IconAt(dc, "\u002b", Ds.IconS * U, A(Th.Text, CoverSize < CoverWidths.Length - 1 ? 0.9 : 0.28), new Point(p.Right - 24 * U, cy));
        var n = T(CoverName(CoverSize), Ds.Small * UT, Th.Text2, 0, 1, Medium); dc.DrawText(n, new Point(p.Center.X - n.Width / 2, cy - n.Height / 2));
        CardHits.Add((new Rect(p.X, p.Y, 50 * U, p.Height), CardLess)); CardHits.Add((new Rect(p.Right - 50 * U, p.Y, 50 * U, p.Height), CardMore));
    }
}

/// the layer the card is drawn on: over the games and over Settings; while a card is down every click comes here (beside it: it goes away)
public sealed class TopCardLayer : Control, ICustomHitTest
{
    readonly LibraryView v; public TopCardLayer(LibraryView view) { v = view; IsVisible = false; }
    public override void Render(DrawingContext dc) => v.DrawTopCard(dc);
    public bool HitTest(Point p) => !v.CardGlance;   // (shown for a moment only: the mouse goes through it)
}

public sealed partial class LibraryWindow
{
    TopCardLayer topCard = null!; DispatcherTimer? glance; bool cardFromSettings;
    /// a card that is down and takes the buttons and the keys (not one shown for a moment)
    bool TopCardOpen => v.TopCard != null && !v.CardGlance;

    void TopCardInit()
    {
        topCard = new TopCardLayer(v); layers.Children.Add(topCard);
        v.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty && v.TopCard != null) CardAgain(); };
        topCard.PointerMoved += (_, e) =>
        {
            var p = e.GetPosition(topCard); KeysUsed(true); int at = CardAt(p); topCard.Cursor = at >= 0 ? Hand : Arrow;
            if (at >= LibraryView.CardLess) at = LibraryView.Looks.Length; bool over = at >= 0; if (over != v.CardOver || over && at != v.CardSel) { v.CardOver = over; if (over) v.CardSel = at; topCard.InvalidateVisual(); }
        };
        topCard.PointerExited += (_, _) => { if (v.CardOver) { v.CardOver = false; topCard.InvalidateVisual(); } };
        topCard.PointerPressed += (_, e) =>
        {
            e.Handled = true; KeysUsed(true); var p = e.GetPosition(topCard); var kind = e.GetCurrentPoint(topCard).Properties.PointerUpdateKind;
            if (kind == PointerUpdateKind.LeftButtonPressed && CardAt(p) is >= 0 and var at)
            {
                if (at == LibraryView.CardLess || at == LibraryView.CardMore) { CoverStep(at == LibraryView.CardMore ? 1 : -1); CardAgain(); }
                else { v.CardSel = at; TopCardDo(); }
                return;
            }
            if (kind == PointerUpdateKind.LeftButtonPressed && v.CardBox.Contains(p)) return;
            // beside the card: it goes away; on another button of the bar, that button does its work too
            var hit = v.HitAt(p); int own = v.TopCard == "view" ? LibraryView.TopView : LibraryView.TopBrand; HideTopCard();
            if (kind == PointerUpdateKind.LeftButtonPressed && p.Y < v.SettingsBarPx && hit is { kind: LibraryView.HitKind.Top } h && h.i != own) Click(p, false);
        };
        if (Arg("--topcard") is { Length: > 0 } t) Opened += (_, _) => DispatcherTimer.RunOnce(() => ShowTopCard(t), TimeSpan.FromMilliseconds(600));
    }
    int CardAt(Point p) { foreach (var (box, code) in v.CardHits) if (box.Contains(p)) return code; return -1; }
    /// drawn again, also once the bar under it has been (its button may have moved: another language, another size)
    void CardAgain() { topCard.InvalidateVisual(); Dispatcher.UIThread.Post(topCard.InvalidateVisual, DispatcherPriority.Background); }

    void ShowTopCard(string which)
    {
        glance?.Stop(); if (updCard.IsVisible) HideUpdates();
        if (which == "view" && (settingsShown || v.ViewBox.Width <= 0)) return;
        bool first = !TopCardOpen; v.CardGlance = v.CardOver = false; v.TopCard = which; v.CardSel = which == "view" ? Math.Max(0, Array.IndexOf(LibraryView.Looks, v.Look)) : 0;
        // (from Settings with the mouse: the buttons come to the card, and go back to Settings with it)
        if (first) { cardFromSettings = settingsShown && !settingsTop; if (cardFromSettings && SettingsTopIn()) v.AreaCode = LibraryView.TopBrand; }
        topCard.IsVisible = true; if (first) Drop(topCard); SetHelp(); CardAgain(); v.InvalidateVisual();
        Ui.Log("library: top card " + which);
    }
    void HideTopCard()
    {
        if (v.TopCard == null) return; glance?.Stop();
        v.TipQuiet = v.CardGlance ? -1 : v.TopCard == "view" ? LibraryView.TopView : LibraryView.TopBrand;   // (its button's label not at once under the mouse)
        v.TopCard = null; v.CardGlance = false; topCard.IsVisible = false;
        if (cardFromSettings) { cardFromSettings = false; if (settingsShown && settingsTop) SettingsTopOut(); }
        SetHelp(); if (!settingsShown) v.Focus(); v.InvalidateVisual();
    }
    /// the next view was picked with R3 / V: the card shows where it is for a moment
    void TopCardGlance()
    {
        if (TopCardOpen) { v.CardSel = Math.Max(0, Array.IndexOf(LibraryView.Looks, v.Look)); CardAgain(); return; }
        bool first = v.TopCard == null; v.TopCard = "view"; v.CardGlance = true; topCard.IsVisible = true; if (first) Drop(topCard); CardAgain();
        glance ??= new DispatcherTimer(TimeSpan.FromMilliseconds(1600), DispatcherPriority.Normal, (_, _) => { glance!.Stop(); if (v.CardGlance) HideTopCard(); });
        glance.Stop(); glance.Start();
    }

    /// a button while a card is down: the arrows go along it, ✕ does it, ○ / ☰ puts it away (from the report's page: back to the first)
    bool TopCardPress(int b)
    {
        if (v.TopCard == null) return false;
        if (Starting || card.Asking) { HideTopCard(); return false; }   // (a question or a game's start came up meanwhile: the buttons are theirs)
        if (v.CardGlance) { if (b != Pads.R3) HideTopCard(); return false; }
        if (b == Pads.East && v.TopCard == "report") { CardPage("brand", "report"); return true; }
        if (b is Pads.East or Pads.Start) { HideTopCard(); return true; }
        if (v.TopCard == "view")
        {
            int n = LibraryView.Looks.Length, side = b == Pads.Right ? 1 : b == Pads.Left ? -1 : 0;
            if (b == Pads.R3) { NextLook(); TopCardGlance(); }
            else if (b is PadL2 or PadR2) { if (v.CardCovers) CoverStep(b == PadR2 ? 1 : -1); }
            else if (v.CardSel == n) { if (side != 0) CoverStep(side); else if (b == Pads.Up) v.CardSel = Math.Max(0, Array.IndexOf(LibraryView.Looks, v.Look)); else if (b == Pads.South) { HideTopCard(); return true; } }
            else if (side != 0) v.CardSel = Math.Clamp(v.CardSel + (Lang.En ? side : -side), 0, n - 1);   // (as seen: in Arabic the next one is on the left)
            else if (b == Pads.Down && v.CardCovers) v.CardSel = n;
            else if (b == Pads.South) { TopCardDo(); return true; }
        }
        else
        {
            int n = v.CardRows().Count(r => r.id != "-");
            if (b is Pads.Down or Pads.Up) v.CardSel = (v.CardSel + (b == Pads.Down ? 1 : n - 1)) % n;
            else if (b == Pads.South) { TopCardDo(); return true; }
        }
        CardAgain(); return true;
    }
    void CardPage(string page, string? on = null)
    {
        v.TopCard = page; v.CardSel = on == null ? 0 : Math.Max(0, v.CardRows().Where(r => r.id != "-").ToList().FindIndex(r => r.id == on)); CardAgain();
    }
    /// the row or the view the arrows (or the click) are on
    void TopCardDo()
    {
        if (v.TopCard == "view") { if (v.CardSel < LibraryView.Looks.Length) { var k = LibraryView.Looks[v.CardSel]; HideTopCard(); if (k != v.Look) SetLook(k); else RowAgain(); } return; }
        var rows = v.CardRows().Where(r => r.id != "-").ToList(); if (v.CardSel >= rows.Count) return;
        switch (rows[v.CardSel].id)
        {
            case "updates": HideTopCard(); if (settingsShown) sView?.GoTo("updates"); else ShowUpdates(); break;
            case "news": HideTopCard(); ShowNews(); break;
            // (in Settings the page is made again, and may ask about what is not saved: the card goes first)
            case "look": if (settingsShown) HideTopCard(); SwitchLook(); CardAgain(); break;
            case "language": if (settingsShown) HideTopCard(); SwitchLanguage(); CardAgain(); break;
            case "report": CardPage("report"); break;
            case "back": CardPage("brand", "report"); break;
            case "email": HideTopCard(); Setup.BugReport.ByEmail(Lang.Tr("مشكلة في Oasis Play", "Oasis Play problem"), Setup.BugReport.Summary("Games: report a problem"), null); break;
            case "github": HideTopCard(); Setup.BugReport.OnGitHub(Lang.Tr("مشكلة في Oasis Play", "Oasis Play problem"), Setup.BugReport.Summary("Games: report a problem"), null); break;
            case "exit": HideTopCard(); AfterSettings(Close); break;
        }
    }
    /// «وش الجديد»: this version's changes, in the window an update shows (as Settings > Updates does)
    void ShowNews()
    {
        var (i, all) = LibraryView.NewsOf(); if (i < 0) return;
        if (Offscreen) { Ui.Log("library: what's new (test: not opened)"); return; }
        var args = new List<string> { "whatsnew", "--from", i + 1 < all.Count ? all[i + 1] : "0.0", "--to", all[i], v.Windowed ? "--window" : "--full", "--root", Paths.Root };
        if (!settingsShown) { Run(Lang.Tr("يفتح وش الجديد …", "Opening what's new …"), (Environment.ProcessPath!, args)); return; }
        try { var psi = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false }; foreach (var a in args) psi.ArgumentList.Add(a); System.Diagnostics.Process.Start(psi); } catch (Exception e) { Ui.Log("library: what's new: " + e.Message); }
    }
}
