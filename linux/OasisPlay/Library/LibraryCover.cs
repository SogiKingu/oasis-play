// «الغلاف غلط؟» on a game's page (GamePage.cs, over Favourite): a card over the dimmed page, the look of «مين يلعب؟» (WhoLook). It says
// what happens (its pictures looked for again, only on its own system; the ones now kept in Backup; none found: the game's name instead
// of a wrong cover; seconds, the first time a few minutes), then looks (Setup/CoverFix.cs, in the background: the card says each step and
// may be put away, a notice says when it is done) and shows what came: the new cover, or that none was found. Still wrong: «شيل الغلاف»
// takes the cover away (kept in Backup too), and «اكتب اسمها» finds it by a name the person writes, and «كل الأغلفة» shows every cover the game has, to pick one by eye (LibraryCoverFind.cs). ✕ chooses, ○ back, the arrows between the buttons; the keyboard (arrows, Enter, Esc) and
// the mouse (a click, outside the card: away) the same. Tests: --press on the page (X opens it, U U to the pill, A).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    readonly Grid coverLayer = new() { IsVisible = false };
    readonly List<(Border b, Action act)> coverPills = new();
    int coverSel; bool coverBusy; string coverStep = "";
    (LibSystem list, LibGame game, string sys, string rel)? coverFor;
    Setup.CoverFix.Result? coverDone; bool coverGone;
    bool CoverOpen => coverLayer.IsVisible;

    void CoverInit() => layers.Children.Add(coverLayer);

    /// the card for the game whose page is open
    void ShowCoverFix()
    {
        if (v.CurSystem is not { } s || v.CurGame is not { } g || g.Name.StartsWith("━━")) return;
        var list = g.From ?? s;
        if (Setup.CoverFix.Own(list.Name, g.Rel) is not { } own) { Notify(Lang.Tr("ما قدرت ألقى هاللعبة في قائمة جهازها.", "Couldn't find this game in its system's list."), warn: true); return; }
        if (coverBusy && coverFor?.game == g) { coverLayer.IsVisible = true; BuildCover(); return; }   // (still looking: the card again)
        if (coverBusy) { Notify(Lang.Tr("لحظة، نخلص اللعبة اللي قبلها أول.", "A moment: the game before is still being done."), ms: 3500); return; }
        coverFor = (list, g, own.sys, own.rel); coverDone = null; coverGone = false; coverSel = 0;
        BuildCover(); coverLayer.IsVisible = true; v.InvalidateVisual();
        if (coverLayer.Children.Count > 1) Drop(coverLayer.Children[1] as Control ?? coverLayer);
        Ui.Log($"library: wrong cover? {own.sys}/{own.rel}");
    }
    void HideCover() { FindGone(); if (videoCard) VideoGone(); coverLayer.IsVisible = false; v.InvalidateVisual(); if (!settingsShown) v.Focus(); }

    void BuildCover()
    {
        if (coverFor is not { } cf) return;
        var L = WhoLookNow(); coverPills.Clear(); coverRows.Clear();
        var sp = new StackPanel { Spacing = Ds.S3 };
        string sysName = v.Systems.FirstOrDefault(x => x.Name == cf.sys)?.FullName is { Length: > 0 } fn ? fn : cf.sys;
        Border Pill(string w, bool main, Action act) { var b = L.Pill(w, main, act); MouseMoved.Over(b, () => { coverSel = coverPills.FindIndex(x => x.b == b); PaintCover(); }, PaintCover); coverPills.Add((b, act)); return b; }
        Control? Pic(string? file)
        {
            if (file == null) return null;
            try { using var st = File.OpenRead(file); return new Border { CornerRadius = new CornerRadius(Ds.RCard), ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, Ds.S2), Child = new Image { Source = Bitmap.DecodeToWidth(st, 320), Height = 190, Stretch = Stretch.Uniform } }; }
            catch { return null; }
        }
        string keys;
        if (coverBusy)
        {
            L.Head(sp, Lang.Tr("جاري البحث …", "Looking …"), cf.game.Name);
            sp.Children.Add(L.Tx(coverStep == "" ? Lang.Tr("ثواني، وأول مرة ممكن كم دقيقة.", "Seconds; the first time maybe a few minutes.") : coverStep + " …", Ds.Label, L.Text, Ds.Medium, true));
            sp.Children.Add(L.Tx(Lang.Tr("تقدر تقفل هالبطاقة، ويكمل لحاله ويقولك لما يخلص.", "You can close this card: it goes on and tells you when it is done."), Ds.Small, L.Text2, default, true));
            sp.Children.Add(L.Pills(Pill(Lang.Tr("اقفل", "Close"), false, HideCover)));
            keys = Lang.Tr("○ اقفل", "○ Close");
        }
        else if (findText != null) keys = BuildFind(L, sp, Pill);
        else if (coverGone)
        {
            L.Head(sp, Lang.Tr("✓ انشال الغلاف", "✓ The cover is gone"), cf.game.Name);
            sp.Children.Add(L.Tx(Lang.Tr("يطلع اسم اللعبة بدل الغلاف. الغلاف محفوظ في مجلد Backup لو احتجته.", "The game's name shows instead. The cover is kept in the Backup folder if you need it."), Ds.Label, L.Text2, default, true));
            sp.Children.Add(L.Pills(Pill(Lang.Tr("تمام", "OK"), true, HideCover)));
            keys = Lang.Tr("✕ تمام      ○ رجوع", "✕ OK      ○ Back");
        }
        else if (coverDone is { } r)
        {
            if (r.failed)
            {
                L.Head(sp, Lang.Tr("ما قدرت أكمّل", "Couldn't finish"), Lang.Tr("تأكد إن الإنترنت شغّال وجرّب مرة ثانية. ما تغيّر شي.", "Check that the internet works and try again. Nothing changed."), true);
                sp.Children.Add(L.Pills(Pill(Lang.Tr("جرّب مرة ثانية", "Try again"), true, CoverGo), Pill(Lang.Tr("اقفل", "Close"), false, HideCover)));
                keys = Lang.Tr("✕ اختر      ○ اقفل", "✕ Choose      ○ Close");
            }
            else if (r.got.Contains("covers"))
            {
                L.Head(sp, Lang.Tr("✓ نزل غلاف جديد", "✓ A new cover is in"), r.found != "" ? Lang.Tr($"لقيناها باسم: {r.found}‏", $"Found as: {r.found}") : cf.game.Name);
                if (Pic(cf.game.Cover) is { } pc) sp.Children.Add(pc);
                sp.Children.Add(L.Tx(Lang.Tr("لسا غلط؟ اختر من كل أغلفتها، أو اكتب اسمها، أو شيل الغلاف ويطلع اسمها بداله.", "Still wrong? Choose from all its covers, write its name, or remove the cover: the game's name shows instead."), Ds.Small, L.Text2, default, true));
                sp.Children.Add(L.Pills(Pill(Lang.Tr("تمام", "OK"), true, HideCover), Pill(Lang.Tr("كل الأغلفة", "All covers"), false, AllOpen), Pill(Lang.Tr("اكتب اسمها", "Write its name"), false, FindOpen), Pill(Lang.Tr("شيل الغلاف", "Remove the cover"), false, CoverRemove)));
                keys = Lang.Tr("✕ اختر      ○ رجوع", "✕ Choose      ○ Back");
            }
            else
            {
                L.Head(sp, Lang.Tr("ما لقينا غلافها", "No cover found"), cf.game.Name);
                sp.Children.Add(L.Tx(Lang.Tr($"ما فيه غلاف صحيح لها في {sysName}، فشلنا الغلط ويطلع اسم اللعبة بداله.", $"There is no right cover for it on {sysName}, so the wrong one is gone and the game's name shows instead.")
                    + (r.got.Count > 0 ? Lang.Tr(" ونزلت صور من اللعبة.", " Pictures from the game came in.") : "") + Lang.Tr(" ممكن اسمها هناك مختلف: اكتبه واختر غلافها بنفسك.", " It may go by another name there: write it and choose its cover yourself."), Ds.Label, L.Text2, default, true));
                sp.Children.Add(L.Pills(Pill(Lang.Tr("اكتب اسمها", "Write its name"), true, FindOpen), Pill(Lang.Tr("تمام", "OK"), false, HideCover)));
                keys = Lang.Tr("✕ اختر      ○ رجوع", "✕ Choose      ○ Back");
            }
        }
        else
        {
            L.Head(sp, Lang.Tr("الغلاف غلط؟", "Wrong cover?"), cf.game.Name);
            if (Pic(cf.game.Cover) is { } pc) sp.Children.Add(pc);
            sp.Children.Add(L.Tx(Lang.Tr($"ندوّر على غلافها وصورها من جديد في {sysName} بس. الصور الحالية تنحفظ في مجلد Backup، ولو ما لقينا الصحيح يطلع اسم اللعبة بدل الغلاف.",
                $"We look for its cover and pictures again, only on {sysName}. The pictures it has now are kept in the Backup folder; if the right one is not found, the game's name shows instead of the cover."), Ds.Label, L.Text, default, true));
            sp.Children.Add(L.Tx(Lang.Tr("ياخذ ثواني، وأول مرة ممكن كم دقيقة. يحتاج الإنترنت.", "It takes seconds; the first time maybe a few minutes. It needs the internet."), Ds.Small, L.Text2, default, true));
            sp.Children.Add(L.Pills(Pill(Lang.Tr("دوّر من جديد", "Look again"), true, CoverGo), Pill(Lang.Tr("كل الأغلفة", "All covers"), false, AllOpen), Pill(Lang.Tr("اكتب اسمها", "Write its name"), false, FindOpen), Pill(Lang.Tr("رجوع", "Back"), false, HideCover)));
            keys = Lang.Tr("✕ اختر      ○ رجوع", "✕ Choose      ○ Back");
        }
        if (keys != "") sp.Children.Add(L.Keys(keys));
        WhoPut(coverLayer, L.Card(sp, findText != null && !coverBusy ? 860 : 680), L, HideCover);
        if (findText != null && ScreenKeys.On != null && coverLayer.Children[^1] is Control up) { up.VerticalAlignment = VerticalAlignment.Top; up.Margin = new Thickness(0, 24, 0, 0); }   // (over the keyboard on the screen)
        coverSel = Math.Clamp(coverSel, 0, Math.Max(0, coverPills.Count - 1)); PaintCover();
    }
    void PaintCover()
    {
        var L = WhoLookNow();
        for (int i = 0; i < coverPills.Count; i++)
        {
            var b = coverPills[i].b; bool on = MouseMoved.Lit(b, i == coverSel) || i == coverSel && b.Tag is "box";   // (a box to write in stays lit)
            if (b.Tag is not ("cover" or "box")) { L.PaintPill(b, on); continue; }
            b.BorderBrush = on ? L.Sand : b.Tag is "box" ? L.Line : Brushes.Transparent; b.BorderThickness = new Thickness(on || b.Tag is "cover" ? 2 : 1); b.Background = on || b.Tag is "box" ? L.Glass : Brushes.Transparent;
        }
    }

    /// look again in the background; the card follows (or a notice when it was put away)
    void CoverGo()
    {
        if (coverBusy || coverFor is not { } cf) return;
        coverBusy = true; coverStep = ""; coverDone = null; coverSel = 0; BuildCover();
        Task.Run(() =>
        {
            Setup.CoverFix.Result r;
            try { r = Setup.CoverFix.Again(cf.sys, cf.rel, (en, ar) => Dispatcher.UIThread.Post(() => { coverStep = Lang.Tr(ar, en); if (CoverOpen && coverBusy) BuildCover(); })); }
            catch (Exception e) { Ui.Log("library: wrong cover: " + e.Message); r = new(new(), "", true, null); }
            Dispatcher.UIThread.Post(() =>
            {
                coverBusy = false; coverDone = r; coverSel = 0;
                Pictures(cf);
                if (CoverOpen) BuildCover();
                else Notify(r.failed ? Lang.Tr($"{cf.game.Name}: ما قدرت أكمّل، تأكد من الإنترنت.", $"{cf.game.Name}: couldn't finish, check the internet.")
                    : r.got.Contains("covers") ? Lang.Tr($"{cf.game.Name}: نزل غلاف جديد.", $"{cf.game.Name}: a new cover is in.") : Lang.Tr($"{cf.game.Name}: ما لقينا غلافها، يطلع اسمها بداله.", $"{cf.game.Name}: no cover found, its name shows instead."), warn: r.failed, ms: 5000);
            });
        });
    }
    /// still wrong: the cover away (kept in Backup)
    void CoverRemove()
    {
        if (coverBusy || coverFor is not { } cf) return;
        try { Setup.CoverFix.NoCover(cf.sys, cf.rel); coverGone = true; } catch (Exception e) { Ui.Log("library: remove the cover: " + e.Message); Notify(Lang.Tr("ما قدرت أشيله.", "Couldn't remove it."), warn: true); return; }
        Pictures(cf); coverSel = 0; BuildCover();
    }
    /// the game's pictures read again here (the old ones out of memory), and every list again once the page closes
    void Pictures((LibSystem list, LibGame game, string sys, string rel) cf)
    {
        foreach (var f in new[] { cf.game.Cover, cf.game.Shot, cf.game.Title }) Images.Forget(f);
        LibData.Repic(cf.list, cf.game);
        foreach (var f in new[] { cf.game.Cover, cf.game.Shot, cf.game.Title }) Images.Forget(f);
        reloadWanted = true; v.InvalidateVisual();
    }

    /// a button while the card is open: the arrows between the buttons (as seen), ✕ the chosen one, ○ back
    bool CoverPress(int b)
    {
        if (!CoverOpen) return false;
        int side = b == Pads.Right ? (Lang.En ? 1 : -1) : b == Pads.Left ? (Lang.En ? -1 : 1) : 0;
        if (b == Pads.East && findText != null && !coverBusy) FindBack();
        else if (b is Pads.East or Pads.Start) HideCover();
        else if (b == Pads.South) { if (coverSel < coverPills.Count) coverPills[coverSel].act(); }
        else if (findText != null && b is Pads.Up or Pads.Down) CoverRow(b == Pads.Down ? 1 : -1);
        else if (findText != null && side != 0 && coverRows.Count == coverPills.Count) { int to = coverSel + side; if (to >= 0 && to < coverRows.Count && coverRows[to] == coverRows[coverSel]) { coverSel = to; PaintCover(); } }
        else if (side != 0 && coverPills.Count > 0) { coverSel = Math.Clamp(coverSel + side, 0, coverPills.Count - 1); PaintCover(); }
        SetHelp(); return true;
    }
    /// the keyboard while it is open: the arrows and Tab, Enter / Space, Esc / Backspace
    bool CoverKey(KeyEventArgs e)
    {
        if (!CoverOpen) return false;
        KeysUsed(true); if (FindKey(e)) return true;
        e.Handled = true;
        int b = e.Key switch { Key.Left => Pads.Left, Key.Right => Pads.Right, Key.Up => Pads.Up, Key.Down => Pads.Down, Key.Enter or Key.Space => Pads.South, Key.Escape or Key.Back => Pads.East, _ => -1 };
        if (e.Key == Key.Tab && coverPills.Count > 0) { coverSel = (coverSel + 1) % coverPills.Count; PaintCover(); return true; }
        if (b >= 0) CoverPress(b);
        return true;
    }
}
