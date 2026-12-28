// «الغلاف غلط؟», the search by a written name (LibraryCover.cs has the card it is on): a game whose file or name is not the one its cover is
// kept under ("Deception II" is "Kagero - Deception II") is never found by itself. The name is written, the covers that fit it show while it
// is (its own system's only: libretro's list at once, then LaunchBox's database: Setup/CoverFind.cs), and the one chosen goes in with that
// game's other pictures; the old ones to Backup. The name is remembered (Media.SetOwnName): the info and the next checks go by it.
// «كل الأغلفة» is the same card without the writing: every cover of this very game, from both libraries, bigger, each with its part of the world
// and its size; the one chosen goes in alone, the game's other pictures stay.
// Writing: the keyboard of the computer goes straight in; with a controller, a finger or on a TV the keyboard on the screen opens by itself
// (ScreenKeys), the card up over it with the covers in sight. Then the arrows: the box, the covers, the button.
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
    const int FindMax = 10, AllMax = 40; int FindRow => findAll ? 4 : 5;
    bool findAll; string? findNow; ScrollViewer? findScroll;   // every cover of the game: on the card; the id of the picture it has; the rows
    readonly Dictionary<string, (string size, string id)> findInfo = new();
    string? findText;                                        // null: the search is not on the card
    List<Setup.CoverFind.Choice> findList = new(); bool findBusy, findMore, findFailed, findPutFailed; int findTurn; bool findFirst;
    readonly Dictionary<string, Bitmap?> findPics = new();   // the covers' pictures read so far (null: it could not be had)
    readonly List<int> coverRows = new();                    // each button's row (coverPills): one row on the other cards

    void FindOpen()
    {
        if (coverBusy || coverFor is not { } cf) return;
        findText = Setup.Media.OwnNames().GetValueOrDefault($"{cf.sys}|{Path.GetFileName(cf.rel)}") ?? cf.game.Name; if (findText.IndexOf(" · ", StringComparison.Ordinal) is > 0 and var dot) findText = findText[..dot];
        findText = System.Text.RegularExpressions.Regex.Replace(findText, @"\s*[\(\[][^\)\]]*[\)\]]", "").Trim();
        findList = new(); findFailed = findPutFailed = false; coverSel = 0; FindGo(); BuildCover(); FindKeys();
    }
    void AllOpen()
    {
        if (coverBusy || coverFor is not { } cf) return;
        findAll = true; findText = ""; findList = new(); findFailed = findPutFailed = false; findFirst = true; coverSel = 0;
        try { findNow = cf.game.Cover is { } now ? Setup.Media.PictureId(File.ReadAllBytes(now)) : null; } catch { findNow = null; }
        FindGo(); BuildCover();
    }
    /// the names the game goes by: the one written for it first, the list's, the file's
    static List<string> NamesOf(string sys, string rel, string name)
    {
        if (name.IndexOf(" · ", StringComparison.Ordinal) is > 0 and var dot) name = name[..dot];
        return new[] { Setup.Media.OwnNames().GetValueOrDefault($"{sys}|{Path.GetFileName(rel)}"), name, Setup.Media.Base(Path.GetFileName(rel)) }.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!).Distinct().ToList();
    }
    /// off the card again (its pictures out of memory)
    void FindGone() { if (findText == null) return; findText = null; findAll = false; findNow = null; findScroll = null; findInfo.Clear(); findTurn++; findList = new(); foreach (var b in findPics.Values) b?.Dispose(); findPics.Clear(); }
    /// the keyboard on the screen, unless the computer's own is in use
    void FindKeys()
    {
        if (findText == null || findAll || v.KeyMode && !Ds.TenFoot) return;
        findFirst = false;
        ScreenKeys.For(this, findText, Lang.Tr("اكتب اسم اللعبة بالإنجليزي", "Type the game's name"), v.Th.Id.EndsWith("-light"), FindSet, () =>
        {
            if (findText == null || !CoverOpen) return;
            findFirst = true; if (coverSel == 0 && findList.Count > 0) coverSel = 1;   // (done writing: on the first cover, now or when it comes)
            BuildCover();
        });
        BuildCover();
    }
    void FindSet(string s) { if (findText == null || s == findText) return; findText = s; coverSel = 0; findPutFailed = false; FindGo(); BuildCover(); }

    /// what is written, looked for: a moment after the last letter; libretro's list first, the database's after it
    void FindGo()
    {
        int turn = ++findTurn; if (coverFor is not { } cf || findText is not { } text) return;
        bool every = findAll; findBusy = every || text.Trim() != ""; findMore = false; if (!findBusy) { findList = new(); return; }
        void Show(List<Setup.CoverFind.Choice> l, bool failed, bool more) => Dispatcher.UIThread.Post(() =>
        {
            if (turn != findTurn || findText == null) return;
            findList = l; findFailed = failed; findMore = more; findBusy = false; coverSel = findFirst && coverSel == 0 && l.Count > 0 && ScreenKeys.On == null ? 1 : Math.Min(coverSel, l.Count + 1); if (CoverOpen) BuildCover();
        });
        (List<Setup.CoverFind.Choice> list, bool failed) Look(bool database) => every ? Setup.CoverFind.All(cf.sys, NamesOf(cf.sys, cf.rel, cf.game.Name), AllMax, database) : Setup.CoverFind.Search(cf.sys, text, FindMax, database);
        Task.Run(async () =>
        {
            try
            {
                if (!every) await Task.Delay(250); if (turn != findTurn) return;
                bool ready = Setup.LbIndex.Ready; var (l, no) = Look(ready); if (turn != findTurn) return;
                Show(l, no && l.Count == 0, !ready); if (ready) return;
                try { Setup.LbIndex.Make(); } catch (Exception e) { Ui.Log("cover search: " + e.Message); Show(l, no && l.Count == 0, false); return; }
                if (turn != findTurn) return; (l, no) = Look(true); Show(l, no && l.Count == 0, false);
            }
            catch (Exception e) { Ui.Log("cover search: " + e.Message); Show(new(), true, false); }
        });
    }

    /// the search on the card: the box, the covers (five in a row), the way back
    string BuildFind(WhoLook L, StackPanel sp, Func<string, bool, Action, Border> pill)
    {
        bool keys = ScreenKeys.On != null;
        if (findAll) L.Head(sp, Lang.Tr("كل أغلفة اللعبة", "All its covers"), (coverFor?.game.Name ?? "") + (findList.Count > 0 ? (Lang.En ? "" : "\u200F") + "  ·  " + Lang.Tr(findList.Count == 1 ? "غلاف واحد" : findList.Count == 2 ? "غلافين" : findList.Count <= 10 ? $"{findList.Count} أغلفة" : $"{findList.Count} غلاف", findList.Count == 1 ? "1 cover" : $"{findList.Count} covers") : ""));
        else if (!keys) L.Head(sp, Lang.Tr("وش اسم اللعبة؟", "What is the game called?"), Lang.Tr("اكتب اسمها مثل ما هو على العلبة، واختر غلافها. الغلاف القديم ينحفظ في مجلد Backup.\u200F", "Write its name as it is on the box, then choose its cover. The old one is kept in the Backup folder."));
        void Add(Border b, Action act, int row)
        {
            b.Cursor = new Cursor(StandardCursorType.Hand); b.PointerPressed += (_, e) => { e.Handled = true; act(); };
            MouseMoved.Over(b, () => { coverSel = coverPills.FindIndex(x => x.b == b); PaintCover(); }, PaintCover); coverPills.Add((b, act)); coverRows.Add(row);
        }
        // what is written, as in the games' search
        var box = new Border { Height = 52, CornerRadius = new CornerRadius(26), Background = L.Glass, BorderBrush = L.Line, BorderThickness = new Thickness(1), Padding = new Thickness(24, 0), FlowDirection = FlowDirection.LeftToRight, Tag = "box",
            Child = new TextBlock { Text = findText + "▏", FontSize = Ds.Tab, Foreground = L.Text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis } };
        if (!findAll) { Add(box, FindKeys, 0); sp.Children.Add(box); } box.IsVisible = !keys;   // (the keyboard on the screen has its own line)
        string? word = findBusy && findList.Count == 0 ? Lang.Tr("جاري البحث …", "Looking …")
            : findPutFailed ? Lang.Tr("ما نزل هالغلاف. تأكد إن الإنترنت شغّال وجرّب مرة ثانية، أو اختر غيره.", "That cover did not come. Check that the internet works and try again, or choose another.")
            : findList.Count > 0 ? null
            : findAll ? findMore ? null : findFailed ? Lang.Tr("ما قدرنا نوصل لقائمة الأغلفة. تأكد إن الإنترنت شغّال وجرّب مرة ثانية.", "The list of covers could not be reached. Check that the internet works and try again.")
                : Lang.Tr("ما لقينا أغلفة باسمها هذا. ارجع واختر «اكتب اسمها»، ممكن اسمها هناك مختلف.", "No covers under this name. Go back and choose \u201CWrite its name\u201D: it may go by another there.")
            : findText!.Trim() == "" ? Lang.Tr("اكتب ولو كلمة من اسمها.", "Write at least a word of its name.")
            : findText!.Any(c => c is >= '\u0600' and <= '\u06FF') ? Lang.Tr("الأسماء بالإنجليزي، اكتبها بحروف إنجليزية.", "The names are in English: write it in English letters.")
            : findFailed ? Lang.Tr("ما قدرنا نوصل لقائمة الأغلفة. تأكد إن الإنترنت شغّال وجرّب مرة ثانية.", "The list of covers could not be reached. Check that the internet works and try again.")
            : findMore ? null : Lang.Tr("ما لقينا غلاف بهالاسم على جهازها. جرّب كلمة وحدة من الاسم.", "No cover by that name on its system. Try one word of the name.");
        if (word != null) sp.Children.Add(L.Tx(word, Ds.Label, findFailed || findPutFailed ? L.Warn : L.Text2, Ds.Medium, true));
        var rows = new StackPanel { Spacing = 10 };
        for (int i = 0; i < findList.Count; i += FindRow)
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center }; rows.Children.Add(r);
            foreach (var c in findList.Skip(i).Take(FindRow))
            {
                var im = new Image { Stretch = Stretch.Uniform, Height = findAll ? 190 : 132, Width = findAll ? 162 : 132 }; var under = findAll ? L.Tx("", Ds.Caption, L.Text2, default, true) : null; FindPic(c.Cover, im, under);
                var name = new TextBlock { Text = c.Name, FontSize = Ds.Caption, FontWeight = Ds.Medium, Foreground = L.Text, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.Wrap, MaxLines = 2, FlowDirection = FlowDirection.LeftToRight };
                var cell = new StackPanel { Spacing = 4, Width = findAll ? 166 : 140, Children = { im } };
                if (under == null) { cell.Children.Add(name); if (c.Note != "") cell.Children.Add(L.Tx(c.Note, Ds.Caption, L.Text2, default, true)); }
                else { cell.Children.Add(L.Tx(c.Note == "" ? c.Name : c.Note, Ds.Caption, L.Text, Ds.Medium, true)); cell.Children.Add(under); }
                var b = new Border { Padding = new Thickness(6, 8), CornerRadius = new CornerRadius(Ds.RCard), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent, Child = cell, Tag = "cover" };
                Add(b, () => FindTake(c), 1 + i / FindRow); r.Children.Add(b);
            }
        }
        if (findList.Count > 0 && findAll)
        {
            // (as many rows as the window has room for, the rest scrolled to)
            double room = Math.Max(250, Bounds.Height / (v.SettingsBarPx / Ds.TopBarH) - 360), at = findScroll?.Offset.Y ?? 0;
            findScroll = new ScrollViewer { Content = rows, MaxHeight = room, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto }; sp.Children.Add(findScroll);
            var now = findScroll; Dispatcher.UIThread.Post(() => { now.Offset = new Vector(0, at); FindSee(); }, DispatcherPriority.Loaded);
        }
        else if (findList.Count > 0) sp.Children.Add(rows);
        if (findMore) sp.Children.Add(L.Tx(Lang.Tr("نجهّز قاعدة ثانية فيها أغلفة أكثر، وتطلع هنا لحالها. أول مرة كم دقيقة.", "Getting a second database with more covers: they show here by themselves. The first time it takes a few minutes."), Ds.Small, L.Text2, default, true));
        if (keys) return "";
        sp.Children.Add(L.Pills(pill(Lang.Tr("رجوع", "Back"), false, FindBack))); while (coverRows.Count < coverPills.Count) coverRows.Add(99);
        if (findAll) return Lang.Tr("✕ حط هالغلاف      ○ رجوع", "✕ Use this cover      ○ Back");
        return v.KeyMode && !Ds.TenFoot ? Lang.Tr("اكتب الاسم، والأسهم تختار الغلاف      ✕ اختر      ○ رجوع", "Write the name; the arrows choose the cover      ✕ Choose      ○ Back") : Lang.Tr("✕ اختر      ○ رجوع", "✕ Choose      ○ Back");
    }
    void FindBack() { FindGone(); coverSel = 0; BuildCover(); }

    /// the chosen cover's row in sight
    void FindSee() { if (findAll && findScroll != null && coverSel < coverPills.Count && coverPills[coverSel].b is { Tag: "cover" } b) b.BringIntoView(); }

    /// a cover's picture into its place: the one read before, or fetched behind the card (under: its size, and whether the game has it now)
    void FindPic(string url, Image im, TextBlock? under = null)
    {
        void Under() { if (under != null && findInfo.TryGetValue(url, out var i)) under.Text = (i.id == findNow ? Lang.Tr("الحالي · ", "In use · ") : "") + (Lang.En ? i.size : "\u200E" + i.size + "\u200F"); }
        if (findPics.TryGetValue(url, out var have)) { im.Source = have; Under(); return; }
        int turn = findTurn;
        Task.Run(() =>
        {
            Bitmap? b = null;
            string size = "", id = "";
            try
            {
                if (Setup.CoverFind.Look(url) is { } f)
                {
                    using (var st = File.OpenRead(f)) b = Bitmap.DecodeToHeight(st, under != null ? 420 : 300);
                    if (under != null) { using var co = SkiaSharp.SKCodec.Create(f); if (co != null) size = $"{co.Info.Width} × {co.Info.Height}"; id = Setup.Media.PictureId(File.ReadAllBytes(f)); }
                }
            }
            catch { }
            Dispatcher.UIThread.Post(() =>
            {
                if (findText == null) { b?.Dispose(); return; }
                if (size != "") findInfo[url] = (size, id);
                if (findPics.TryGetValue(url, out var other)) { if (other != null || b == null) { b?.Dispose(); im.Source = other; Under(); return; } }   // (two asked for it)
                if (b != null) findPics[url] = b; im.Source = b; Under(); if (b == null) im.Opacity = 0.3;
            });
        });
    }
    /// the cover the person chose: in, with that game's other pictures
    void FindTake(Setup.CoverFind.Choice c)
    {
        if (coverBusy || coverFor is not { } cf || findText is not { } text) return;
        bool alone = findAll;   // (the same game: only its cover)
        coverBusy = true; coverStep = alone ? Lang.Tr("جاري تنزيل الغلاف", "Downloading the cover") : Lang.Tr("جاري تنزيل الغلاف وصور اللعبة", "Downloading the cover and the game's pictures"); findTurn++; BuildCover();
        Task.Run(() =>
        {
            bool ok = false;
            try { ok = Setup.CoverFind.Put(cf.sys, cf.rel, alone ? new() { Name = c.Name, Note = c.Note, Cover = c.Cover } : c, keepOthers: alone); if (ok && !alone) Setup.Media.SetOwnName(cf.sys, cf.rel, c.Name); } catch (Exception e) { Ui.Log("cover search: " + e.Message); }
            Dispatcher.UIThread.Post(() =>
            {
                coverBusy = false; coverSel = 0;
                if (ok) { coverDone = new(new() { "covers" }, c.Name, false, null); FindGone(); Pictures(cf); if (!alone) FindVideo(cf.sys, cf.rel); } else findPutFailed = true;
                if (CoverOpen) BuildCover();
                else { if (!ok) FindGone(); Notify(ok ? Lang.Tr($"{cf.game.Name}: نزل غلاف جديد.", $"{cf.game.Name}: a new cover is in.") : Lang.Tr($"{cf.game.Name}: ما قدرت أكمّل، تأكد من الإنترنت.", $"{cf.game.Name}: couldn't finish, check the internet."), warn: !ok); }
            });
        });
    }

    /// and its video by that name, when the program used before has it (Setup/VideoImport.cs); behind the games
    void FindVideo(string sys, string rel) => Task.Run(() =>
    {
        if (!Setup.VideoImport.Again(sys, rel, Ui.Log)) return;
        Videos.Forget(); Dispatcher.UIThread.Post(() => v.InvalidateVisual());
    });

    /// up and down between the rows: to the button over or under it, by where it stands in its row
    void CoverRow(int by)
    {
        if (coverRows.Count != coverPills.Count || coverPills.Count == 0) return;
        int row = coverRows[coverSel]; var next = coverRows.Where(r => by > 0 ? r > row : r < row).ToList(); if (next.Count == 0) return;
        int to = by > 0 ? next.Min() : next.Max(); int first = coverRows.IndexOf(row), n = coverRows.Count(r => r == row), m = coverRows.Count(r => r == to);
        double at = coverSel - first - (n - 1) / 2.0; coverSel = coverRows.IndexOf(to) + (int)Math.Clamp(Math.Round(at + (m - 1) / 2.0), 0, m - 1); PaintCover(); FindSee();
    }
    /// a real keyboard while the search is on the card: letters go in, Backspace takes one off
    bool FindKey(KeyEventArgs e)
    {
        if (findText == null || findAll || coverBusy) return false;
        if (e.Key == Key.Back) { e.Handled = true; if (findText.Length > 0) FindSet(findText[..^1]); return true; }
        return e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter or Key.Escape or Key.Tab);   // (the rest comes as text: LibraryWindow's TextInput)
    }
    bool FindType(string? s)
    {
        if (findText == null || findAll || !CoverOpen || coverBusy) return false;
        if (!string.IsNullOrEmpty(s) && !char.IsControl(s[0])) { KeysUsed(true); FindSet(findText + s); }
        return true;
    }
}
