using Avalonia.LogicalTree;
// Settings in the redesign's big window (the "Desert" mockups, 3-settings / L-n1-*): a bar on top (Oasis Play and its version, Games |
// Settings, the player, the update button, the clock), the sections down the start side (Arabic: the right), and the section's page
// beside them: where you are, its title and what it holds, its parts as tabs, and its boxes as cards. The pages themselves are the ones
// SettingsView / SettingsHub build; this file only lays them out. Dark or light: the look picked in the setup (setup-look.txt).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public partial class SettingsView
{
    // the games screen's colours (the Desert theme, payload/Tools/Themes/desert*/theme.json): the night (sand-black, glass, the sand
    // accent) and the day (warm paper, white cards, the theme's orange with white on it), so Settings and the games are one program
    internal static IBrush P(string night, string day) => new SolidColorBrush(Skin.Parse(Ui.Day ? day : night));
    internal static IBrush ShBg => P("#111318", "#F4F1EC");
    internal static IBrush ShPanel => P("#1A1D25", "#FFFFFF");
    internal static IBrush ShGlass => P("#0DFFFFFF", "#0F000000");
    internal static IBrush ShLine => P("#1AFFFFFF", "#1A000000");
    internal static IBrush ShText => P("#F4F1EC", "#1A1D25");
    internal static IBrush ShText2 => P("#B9B2A8", "#4A443D");
    internal static IBrush ShAcc => P("#FFB062", "#E8892F");
    /// the accent for words (by day a deep burnt orange: the fill's orange was faint on sand and white)
    internal static IBrush ShAccW => P("#FFB062", "#8A4207");
    internal static IBrush ShAccT => P("#1B1208", "#FFFFFF");
    internal static IBrush ShAccSoft => P("#1FFFB062", "#1FE8892F");
    // the bars over the games' desert: see-through, as the games' own (the side as Settings had it in PowerShell, the bottom as the
    // games' bar: the theme's helpBar)
    internal static IBrush ShSide => P("#B315171C", "#CCEFEBE4");
    internal static IBrush ShBottom => P("#C80B0D12", "#E6FBF8F3");
    /// the games window's unit (its height / 1160, or / 1080 on a small screen and a handheld): Settings drawn at the games' own size
    public static Func<double>? GamesUnit;
    /// «دوّر على ألعاب جديدة» in Settings > Systems and emulators (the games window: LibraryWindow.Rescan)
    public static Action? RescanGames;
    /// the friends card over the games (Settings > Online; the games window: LibrarySettings.cs). null: Settings in a window of their own
    public static Action? OpenFriends;
    /// the view or the screen size changed in Settings > Look: the games window follows at once
    public static Action? LookChanged;

    Grid? shell; StackPanel sideList = null!; TextBlock crumb = null!, bigTitle = null!, bigSub = null!, clock = null!;
    WrapPanel tabRow = null!; string curKey = ""; readonly Dictionary<string, Border> sideItems = new();
    StackPanel pLookSec = null!, pLookView = null!, pLookSize = null!, pUpdates = null!; Control pMedia = null!;
    Control[]? tabPages; int tabAt;

    /// the hub's window becomes the big one (called once the hub's pages are built)
    void BuildShell(DockPanel oldDock)
    {
        host.Size(1560, 960, 1180, 720);   // (a window of its own; in the games window it fills the place under the games' top bar)
        Background = ShBg;
        // the same desert as the setup behind every page, dimmer (the dunes only show at the edges: the pages are read here)
        if (!InGames) Background = Skin.Art(Ui.Day) is { } art ? new ImageBrush(art) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Bottom } : ShBg;

        // the two sections the old home page held at its bottom: the look (dark / light, the language) and Oasis Play itself (updates)
        pLookSec = LookSection();
        pUpdates = KitPage(); titles[pUpdates] = Tr("التحديثات", "Updates");
        foreach (var c in pHome.Children.ToList())
        {
            if (c is UniformGrid || pHome.Children.IndexOf(c) < 2) continue;
            Detach(c); if (c != langRowCtl) pUpdates.Children.Add(c);   // (the old language row: the Look section has its own)
        }
        // 2026-12-19, the sections put in order (the owner's review): what is on the PC (systems, then the games and their pictures), how
        // they play, how Oasis Play looks, the saves, the players, the extras, then the program itself (check and fix, updates, about)
        pLibrary = LibraryPage(); pMedia = MediaPage(); pShrink = ShrinkPage(); pAbout = AboutPage(); EmusUpdateBox();
        if (pPlayers is Panel ppl) KBox(ppl, Tr("ألعاب مخفية عن الأطفال", "Games hidden from children"), Tr("حساب الطفل يشوف ألعاب الأطفال بس. تبي تخفي لعبة عنه؟ وأنت على اللعبة في قائمة الألعاب، اضغط Start واختر «اخفها عن الأطفال». ونفس المكان يرجّعها.",
            "A child's account sees the children's games only. To hide one more: on the game in the games list, press Start and pick \"Hide it from children\". The same place brings it back."));
        if (fpsHold.Children.Count > 0 && (pPlay ?? pPc) is Panel pcp) { var fb = fpsHold.Children[0]; fpsHold.Children.Clear(); pcp.Children.Insert(Math.Min(1, pcp.Children.Count), fb); }   // (the frame counter: in Playing > While you play)
        if (pBackup != null) titles[pBackup] = Tr("نسخ واستيراد", "Backup and import");
        titles[pRepair!] = Tr("افحص وصلّح", "Check and fix");
        sections.RemoveAll(s => s.Key == "repair");
        sections.Insert(1, new("games", 0xf03a, Tr("الألعاب والمكتبة", "Games and library"), Tr("مكان الألعاب وترتيبها، والأغلفة والفيديوهات، وتصغير حجمها", "Where games are, covers and videos, and making games smaller"), () => new Control[] { pLibrary, pMedia, pShrink }));
        sections.Insert(3, new("look", 0xf53f, Tr("الشكل والواجهة", "Look and layout"), Tr("الثيم والألوان، واللغة، وعرض الألعاب، والشاشة والحجم", "Theme and colours, language, views and size"), () => new Control[] { pLookSec, pLookView, pLookSize }));
        titles[pExtras] = Tr("الإنجازات", "Achievements");   // (a tab of Playing; the old Extras section's Steam box is in Look, its covers in Games and library)
        sections.Add(new("repair", 0xf7d9, Tr("التحديثات والإصلاح", "Updates and repair"), Tr($"افحص وصلّح، التحديثات، وعن البرنامج · نسختك {Ver()}", $"Check and fix, updates, about · your version {Ver()}"), () => new Control[] { pRepair!, pUpdates, pAbout }));

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), ClipToBounds = true };
        if (InGames)
        {
            // the games window: nothing behind the pages of Settings' own. The games' desert and its glitter show through (LibraryView
            // draws them under this layer), so going from Games to Settings and back leaves the background exactly as it is
            Background = null; root.Background = Brushes.Transparent;   // (still Settings' own under the mouse)
        }
        else
        {
            // a window of its own: the desert slightly blurred (9, as agreed for Settings), a little past the window so the soft edge never shows
            var pic = new Border { Background = Background, Margin = new Thickness(-30), Effect = new BlurEffect { Radius = 9 } }; Grid.SetRowSpan(pic, 3); root.Children.Add(pic);
            var shade = new Border { Background = P("#A6111318", "#CCF4F1EC") }; Grid.SetRowSpan(shade, 3); root.Children.Add(shade);
        }
        if (!InGames) root.Children.Add(TopBar());   // (in the games window the games' own top bar stays over it: Games | Settings in the same place)
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("380,*") }; Grid.SetRow(body, 1); root.Children.Add(body);
        body.Children.Add(padSide = Sidebar());
        var main = MainArea(oldDock); Grid.SetColumn(main, 1); body.Children.Add(main); padMain = main;
        var bottom = BottomBar(); Grid.SetRow(bottom, 2); root.Children.Add(bottom);
        shell = root;
        // the mockups' canvas: every part is drawn for a 1920x1080 window (1600x900 on a handheld's small one, as the games screen), and the
        // whole window is that canvas made smaller or bigger to fit, so a page looks as its mockup at any window size and nothing grows past it
        var zoom = new Viewbox { Stretch = Stretch.Uniform, Child = root }; Content = zoom;
        void Fit()
        {
            double w = Bounds.Width, h = Bounds.Height; if (w < 10 || h < 10) return;
            // the one unit of every screen (Design.cs): the games window's, also in a window of its own, so a word, a button or a bar is the
            // same size in Settings, on the games and on a game's page ("medium leaning small")
            double s = InGames && GamesUnit?.Invoke() is > 0.05 and var gu ? gu : Ds.Unit(w, h);
            root.Width = w / s; root.Height = h / s;   // (the Viewbox makes it s times its size: the same shape as the window)
        }
        Fit(); PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Fit(); }; Fitted = () => Dispatcher.UIThread.Post(Fit);
        AddHandler(KeyDownEvent, (_, e) => { if (!e.Handled) SearchKey(e); }, Avalonia.Interactivity.RoutingStrategies.Tunnel);   // (Ctrl+F or /: the search box)
        if (App.Args.SkipWhile(x => x != "--settings-search").Skip(1).FirstOrDefault() is { } sq) DispatcherTimer.RunOnce(() => { if (searchBox != null) searchBox.Text = sq; }, TimeSpan.FromMilliseconds(400));   // (a test: a picture of a search)
        if (InGames) return;   // (the test hooks below read the program's own arguments: not the games window's)
        var sk = App.Args.SkipWhile(x => x != "--section").Skip(1).FirstOrDefault(); var tk = App.Args.SkipWhile(x => x != "--tab").Skip(1).FirstOrDefault();
        if (int.TryParse(App.Args.SkipWhile(x => x != "--scroll").Skip(1).FirstOrDefault(), out var sy)) Opened += (_, _) => Avalonia.Threading.DispatcherTimer.RunOnce(() => sv.Offset = new Vector(0, sy), TimeSpan.FromMilliseconds(1500));   // (a test: a picture further down)
        if (sk != null) Opened += (_, _) => { GoSection(sk); if (int.TryParse(tk, out var tn) && tabPages != null && tn < tabPages.Length) { tabAt = tn; ShowTab(); }
            var ek = App.Args.SkipWhile(x => x != "--emu").Skip(1).FirstOrDefault(); if (ek != null && emuPages.FirstOrDefault(x => (string)x.Item1["id"]! == ek) is { Item2: { } ep }) OpenSection(titles[ep], new[] { ep }, pEmus); };   // (a test: --section emus --emu RPCS3)   // (a test: settings --section play --tab 1)
    }

    // ---------------- the bar on top
    Control TopBar()
    {
        var bar = new Border { Height = Ds.TopBarH, Background = P("#99111318", "#E6F4F1EC"), BorderBrush = ShLine, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(32, 0) };
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto") }; bar.Child = g;
        // Oasis Play, its version and the system
        // our wordmark with the palm beside the app's icon, the version under it (Design.cs: the same brand on every top bar)
        var brand = Ds.Brand(Ui.Day, Ver() + "  ·  " + (OperatingSystem.IsWindows() ? Tr("ويندوز", "Windows") : Tr("لينكس", "Linux")) + L, ShText2, 52, 24);
        g.Children.Add(brand);
        // Games | Settings
        var tabs = new Border { CornerRadius = new CornerRadius(999), Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(4), Margin = new Thickness(26, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var tp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 }; tabs.Child = tp;
        tp.Children.Add(TopTab(0xf11b, Tr("الألعاب", "Games"), false, ToGames));
        tp.Children.Add(TopTab(0xf013, Tr("الإعدادات", "Settings"), true, null));
        Grid.SetColumn(tabs, 1); g.Children.Add(tabs);
        // the end side: the player, the update, the clock
        var end = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(end, 3); g.Children.Add(end);
        if (PlayersOn() is { } who)
        {
            var pill = Pill(); var pc = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; pill.Child = pc;
            pc.Children.Add(new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = new LinearGradientBrush { StartPoint = Rel(0, 0), EndPoint = Rel(1, 1), GradientStops = { new GradientStop(Color.Parse("#F5B971"), 0), new GradientStop(Color.Parse("#E0705A"), 1) } }, Child = FaIcon(0xf007, 13, P("#1B1208", "#1B1208")) });
            pc.Children.Add(new TextBlock { Text = who + L, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center });
            ClickTo(pill, () => GoSection("players")); end.Children.Add(pill);
        }
        var upd = new Border { Width = Ds.RoundH, Height = Ds.RoundH, CornerRadius = new CornerRadius(Ds.RoundH / 2), Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1) };
        var ug = new Grid(); upd.Child = ug; ug.Children.Add(Ico(0xf2f1, Ds.IconM, ShText));
        ToolTip.SetTip(upd, Tr("التحديثات", "Updates")); ClickTo(upd, () => GoSection("updates")); end.Children.Add(upd);
        clock = new TextBlock { FontSize = Ds.Tab, FontWeight = Ds.Strong, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        end.Children.Add(new Border { Width = 1, Height = 30, Background = ShLine, Margin = new Thickness(6, 0) }); end.Children.Add(clock);
        void Tick() => clock.Text = DateTime.Now.ToString(Lang.En ? "h:mm tt" : "h:mm") + (Lang.En ? "" : (DateTime.Now.Hour < 12 ? " ص" : " م"));
        Tick(); DispatcherTimer.Run(() => { Tick(); return !dropped; }, TimeSpan.FromSeconds(15));
        return bar;
    }
    static string Ver() => SelfUpdate.Have != "" ? SelfUpdate.Have : SelfUpdate.IsRelease ? SelfUpdate.Version : SelfUpdate.Versions().FirstOrDefault() ?? "";
    Border Pill() => new() { Height = Ds.TopPillH, CornerRadius = new CornerRadius(Ds.TopPillH / 2), Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(16, 0), VerticalAlignment = VerticalAlignment.Center };
    Border TopTab(int icon, string text, bool on, Action? click)
    {
        var b = new Border { CornerRadius = new CornerRadius(999), Padding = new Thickness(22, 8), Background = on ? Ds.AccGrad : Brushes.Transparent };
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 }; b.Child = sp;
        sp.Children.Add(Ico(icon, Ds.IconM, on ? Ds.AccInk : ShText2));
        sp.Children.Add(new TextBlock { Text = text, FontSize = Ds.Tab, FontWeight = on ? Ds.Strong : Ds.Medium, Foreground = on ? Ds.AccInk : ShText2, VerticalAlignment = VerticalAlignment.Center });
        if (click != null) ClickTo(b, click);
        return b;
    }
    // (Tag: the same action for the controller's ✕ / A and Enter, PadNav: the sections, a section's tabs and the top bar's pills were
    // only clickable before, so the controller could not reach them)
    void ClickTo(Border b, Action a) { b.Tag ??= (Action)(() => Guard(a)); b.Cursor = new Cursor(StandardCursorType.Hand); b.PointerPressed += (_, e) => { if (e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) Guard(a); }; }
    /// "Games": back to the games (from the games screen: Settings close and the games come back; from the desktop: the games screen opens)
    void ToGames()
    {
        if (InGames) { Leave(Close); return; }   // (the games window: the games come back, from any page)
        if (FromGames) { HubBack(); return; }
        try { var psi = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false }; psi.ArgumentList.Add("play"); System.Diagnostics.Process.Start(psi); } catch (Exception e) { Ui.Log("games: " + e.Message); }
    }
    static string? PlayersOn() { try { return Players.AccountsOn() ? Players.Active().name : null; } catch { return null; } }

    // ---------------- the sections down the start side
    Control Sidebar()
    {
        // (see-through over the games' desert, as the games' own bars; as Settings had it in PowerShell: SettingsShell.ps1)
        var side = new Border { Background = InGames ? ShSide : null, BorderBrush = ShLine, BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(14, 22) };
        sideList = new StackPanel { Spacing = 6 };
        side.Child = new ScrollViewer { Content = sideList, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        sideList.Children.Add(SearchField());   // (search inside Settings: SettingsSearch.cs)
        foreach (var s in sections)
        {
            var b = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 12) };
            var dp = new DockPanel(); b.Child = dp;
            var ic = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(ic, Dock.Left); dp.Children.Add(ic);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
            tx.Children.Add(new TextBlock { Text = s.Name + L, FontSize = Ds.Label, FontWeight = Ds.Medium, TextTrimming = TextTrimming.CharacterEllipsis });
            bool off = Limited && s.Key is "saves" or "players" or "online" or "look";
            tx.Children.Add(new TextBlock { Text = (off ? DesktopOnly : s.Sub) + L, FontSize = Ds.Caption, Foreground = ShText3, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 0) });
            var sec = s; ClickTo(b, () => OpenHub(sec));
            if (off) Lock(b);
            sideItems[s.Key] = b; sideList.Children.Add(b);
        }
        PaintSide();
        return side;
    }
    void PaintSide()
    {
        foreach (var s in sections)
        {
            if (!sideItems.TryGetValue(s.Key, out var b)) continue;
            bool on = s.Key == curKey;
            b.Background = on ? ShAccSoft : Brushes.Transparent;
            var dp = (DockPanel)b.Child!; var ic = (Border)dp.Children[0]; var tx = (StackPanel)dp.Children[1];
            ic.Background = on ? Ds.AccGrad : ShGlass; ic.Child = Ico(s.Icon, Ds.IconL, on ? Ds.AccInk : ShText2);
            ((TextBlock)tx.Children[0]).Foreground = on ? ShAccW : ShText;
        }
    }
    // ---------------- the controller's parts of the big window (PadNav): the sections' list, the page area (its title's buttons, its tabs,
    // its cards), the page itself, the open section in the list, and whether the page is one under a section (an emulator's: ○ goes to its list)
    Control? padSide, padMain;
    public Control? PadSide => shell == null ? null : padSide;
    public Control? PadMain => shell == null ? null : padMain;
    public Control? PadPage => shell == null ? null : sv;
    /// the open tab's own button (a page with nothing to press yet: the highlight stays on it)
    public Control? PadTab => shell != null && tabPages != null && tabRow.IsVisible && tabAt < tabRow.Children.Count ? tabRow.Children[tabAt] as Control : null;
    public Control? PadSideSel => shell != null && sideItems.TryGetValue(curKey, out var b) && b.IsEffectivelyEnabled ? b : null;
    public bool PadDeeper => shell != null && inSection && (secUp == pEmus || (curKey == "emus" && secTitle != titles.GetValueOrDefault(pEmus, secTitle)));
    public bool IsSection(Control c) => sideItems.ContainsValue(c as Border ?? new Border());
    /// L1 / R1 on a controller: the section above / below (the ones greyed out from the games screen are passed); false: not the big window
    public bool ShellStep(int by)
    {
        if (shell == null) return false;
        int i = sections.FindIndex(s => s.Key == curKey);
        for (int n = 0; n < sections.Count; n++)
        {
            i = ((i + by) % sections.Count + sections.Count) % sections.Count;
            if (sideItems.TryGetValue(sections[i].Key, out var b) && b.IsEnabled) { Guard(() => OpenHub(sections[i])); return true; }
        }
        return true;
    }
    void GoSection(string key)
    {
        // (Updates: a tab of "Updates and repair" now; the games' update card and the bar's button still ask for "updates")
        if (key == "updates" && sections.FirstOrDefault(s => s.Key == "repair") is { } r) { OpenHub(r); if (tabPages != null && Array.IndexOf(tabPages, pUpdates) is var ti and > 0) { tabAt = ti; ShowTab(); } return; }
        if (key == "extras") { OpenFor(pExtras); return; }   // (the section it was: a tab of Playing now)
        if (key == "media") { OpenFor(pMedia); return; }
        if (key == "systems") { OpenSys(); return; }   // (a notice of the games: a system with games that was not chosen)
        // ("look#1": a section and its tab, for Settings made again in place)
        int tab = 0; if (key.IndexOf('#') is > 0 and var cut) { int.TryParse(key[(cut + 1)..], out tab); key = key[..cut]; }
        if (sections.FirstOrDefault(s => s.Key == key) is { } s) { OpenHub(s); if (tab > 0 && tabPages != null && tab < tabPages.Length) { tabAt = tab; ShowTab(); } }
    }
    Control pLibrary = null!, pShrink = null!, pAbout = null!;
    /// "Games and library": where the games are, the storage, new games looked for, and the covers and game info (moved here from Systems
    /// and from Extras)
    Control LibraryPage()
    {
        var p = KitPage(); titles[p] = Tr("المكتبة", "Library");
        var bx = KBox(p, Tr("ألعابك", "Your games"), Tr("وين ملفات الألعاب، وكم تاخذ من القرص.", "Where the games' files are, and how much of the disk they take."));
        var top = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; bx.Children.Add(top);
        void Chip(int icon, string text, Action a, bool lockIt) { var c = KChip(icon, text, a); c.Margin = new Thickness(0, 0, 10, 10); if (lockIt) Lock(c); top.Children.Add(c); }
        Chip(0xf07c, Tr("المجلدات", "Folders"), OpenFoldersFrom, Limited);
        if (pStorage != null) Chip(0xf0a0, Tr("المساحة", "Storage"), OpenStorageFrom, false);
        if (InGames) Chip(0xf002, Tr("دوّر على ألعاب جديدة", "Look for new games"), () => RescanGames?.Invoke(), false);
        var obx = KBox(p, Tr("ترتيب الألعاب", "Games order"), Tr("الترتيب اللي تفتح فيه القائمة. «الترتيب» فوق يغيّره لين تقفل البرنامج.", "The order the list opens in. \"Order\" at the top changes it until you close Oasis Play."));
        KPills(obx, Tr("رتّب حسب", "Sort by"), Library.LibraryView.SortNames.Select((n, i) => (i.ToString(), Lang.En ? n.Split('|')[1] : n.Split('|')[0])).ToArray(),
            Library.LibraryWindow.SavedSort().ToString(), k => { Library.LibraryWindow.SaveSort(int.Parse(k)); LookChanged?.Invoke(); });
        // the same game from more than one region, and the game manuals (made with Folders, SetupWindow.cs)
        if (libHold.Parent is Panel lp) lp.Children.Remove(libHold);
        var lb = KBox(p, null, null); lb.Children.Add(libHold);
        return p;
    }
    /// Games and library > covers and videos: what looks for them and brings them (Repair.cs), then the videos' two switches. In one place
    /// (2026-12-25: they were in Extras, in Look and in Check and fix, which links here now)
    Control MediaPage()
    {
        var p = Repair.Page(titles, catalog, true); titles[p] = Tr("الأغلفة والفيديوهات", "Covers and videos");
        // the games' own videos (Library/LibraryVideo.cs): on by default, off on a handheld
        var vo = new CheckBox { IsChecked = Library.Videos.On };
        KSwitchBox(p, Tr("شغّل فيديوهات الألعاب", "Play the games' videos"), Tr("إذا وقفت على لعبة لها فيديو، يشتغل مكان صورتها في «شبكة» و«منصة» و«عجلة». تضيف فيديو للعبة وحدة من صفحتها. على جهاز محمول ياخذ من البطارية.",
            "When you stay on a game that has a video, it plays in place of its picture in Grid, Stage and Wheel. Add one to a single game from its page. On a handheld it uses some battery."), vo);
        var vs = new CheckBox { IsChecked = Library.Videos.Sound };
        var vsx = KSwitchBox(p, Tr("صوت الفيديوهات", "Videos' sound"), Tr("تسمع فيديو اللعبة وهو يشتغل. تكتمه بعد من زر السماعة فوق، أو من الاختصار Select + □ في يد التحكم و Ctrl+M في الكيبورد.", "You hear a game's video while it plays. The speaker button on top turns it off and on too, and so do Select + □ on the controller and Ctrl+M on the keyboard."), vs);
        void Heard() { vs.IsEnabled = vo.IsChecked == true; vsx.Opacity = vs.IsEnabled ? 1 : 0.5; } Heard();
        vs.IsCheckedChanged += (_, _) => { if (vs.IsChecked != Library.Videos.Sound) Library.Videos.SaveSound(vs.IsChecked == true); };
        Library.Videos.Heard = () => vs.IsChecked = Library.Videos.Sound;   // (Ctrl+M, or Select + □, while this page is there)
        vo.IsCheckedChanged += (_, _) => { Library.Videos.Save(vo.IsChecked == true); Heard(); };
        Repair.ToMedia = () => Guard(() => OpenFor(pMedia));
        return p;
    }
    /// Updates > the emulators: every one this PC has, updated together (EmuUpdate.UpdateNow, one after another), what happened beside each
    void EmusUpdateBox()
    {
        if (pUpdates is not Panel up) return;
        var ids = Chosen();
        var names = catalog.Select(x => x!).Where(e => e["systems"]!.AsArray().Any(s => ids.Contains((string)s!["id"]!)))
            .Select(e => ((string?)e["updater"]?.AsArray().FirstOrDefault(), e["updater"]?.AsArray().FirstOrDefault() is { } u && (string)u! == "RetroArch" ? "RetroArch" : (string)e["name"]!))
            .Where(x => x.Item1 != null).DistinctBy(x => x.Item1).ToList();
        if (names.Count == 0) return;
        var bx = KBox(up, Tr("المحاكيات", "Emulators"), Tr("كل محاكي يتحدّث لحاله من صفحته، أو حدّثها كلها مرة وحدة من هنا. اقفل الألعاب قبل.", "Each emulator updates from its own page, or update them all at once here. Close the games first."));
        var list = new StackPanel { Margin = new Thickness(0, 8, 0, 0) }; bx.Children.Add(list);
        var lines = new Dictionary<string, TextBlock>();
        foreach (var (u, shown) in names)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 4) }; list.Children.Add(dp);
            var st = new TextBlock { FontSize = Ds.Small, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center, Text = "" }; DockPanel.SetDock(st, Dock.Right); dp.Children.Add(st);
            dp.Children.Add(new TextBlock { Text = shown, FontSize = Ds.Label, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center });
            lines[u!] = st;
        }
        var row = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; bx.Children.Add(row);
        bool busy = false;
        var chip = KChip(0xf019, Tr("حدّث الكل", "Update them all"), async () =>
        {
            if (busy) return; busy = true;
            foreach (var (u, shown) in names)
            {
                var st = lines[u!]; st.Foreground = ShText2; st.Text = Tr("جاري…", "Working…");
                var (ok, msg) = await Task.Run(() => EmuUpdate.UpdateNow(u!, shown));
                st.Text = (ok ? "✓ " : "✗ ") + msg; st.Foreground = ok ? Green : Amber;
            }
            busy = false;
        });
        row.Children.Add(chip);
    }
    /// a switch row inside a box: its words, and the switch at the end
    void SwRow(Panel box, string title, string? sub, CheckBox cb, Control? pic = null)
    {
        if (box.Children.Count > 0) box.Children.Add(new Border { Height = 1, Background = ShLine, Margin = new Thickness(0, 4) });
        var dp = new DockPanel { Margin = new Thickness(0, 10) }; box.Children.Add(dp);
        var sw = KSwitch(cb); sw.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(sw, Dock.Right); dp.Children.Add(sw);
        if (pic != null) { pic.Margin = new Thickness(0, 0, 16, 0); DockPanel.SetDock(pic, Dock.Left); dp.Children.Add(pic); }
        var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
        tx.Children.Add(new TextBlock { Text = title, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText, TextWrapping = TextWrapping.Wrap });
        if (sub != null) tx.Children.Add(KSmall(sub));
    }
    /// Playing > While you play: back to the spot, rewind, less lag (emu-settings.json "_play")
    void PlayKit(Panel page)
    {
        var bx = KBox(page, Tr("وأنت تلعب", "While you play"), null);
        var rows = new StackPanel { Margin = new Thickness(0, 6, 0, 0) }; bx.Children.Add(rows);
        void One(string key, string t, string s) { var cb = new CheckBox { IsChecked = play[key] }; cb.IsCheckedChanged += (_, _) => play[key] = cb.IsChecked == true; SwRow(rows, t, s, cb); }
        One("resume", Tr("كمّل من حيث وقفت", "Continue where you left off"), Tr("لما تفتح لعبة لعبتها قبل، يسألك تكمّل من نفس المكان أو تبدأ من جديد. لو تطفيه، تبدأ اللعبة من أولها دايم.", "When you open a game you played before, it asks whether to continue from the same spot or start over. Off: the game always starts from the beginning."));
        One("rewind", Tr("الترجيع", "Rewind"), Tr("ترجع ثواني لورا من قائمة اللعب. في الأجهزة الخفيفة بس (NES وسوبر نينتندو وسيجا وجيم بوي وMSX وAtari).", "Go back a few seconds from the in-game menu. On the light systems only (NES, SNES, Sega, Game Boy, MSX, Atari)."));
        One("runahead", Tr("تقليل التأخير (Run-Ahead)", "Less input lag (Run-Ahead)"), Tr("ضغطة الزر تبان أسرع في الألعاب القديمة نفسها. ياخذ من قوة الجهاز أكثر، فاطفه لو حسّيت اللعبة ثقيلة.", "A press shows sooner in the same old games. It uses more of the PC, so turn it off if a game feels heavy."));
    }
    /// Picture > two-screen games (DS, 3DS): the first layout for every game, the second one R3 goes to on DS, and both drawn as they will look
    void ScreensBox(Panel page)
    {
        var ids = Chosen(); bool ds = ids.Contains("nds"), tds = ids.Contains("n3ds"); if (!ds && !tds) return;
        string only = ds && tds ? Tr("DS و3DS", "DS and 3DS") : ds ? "DS" : "3DS";
        var bx = KBox(page, Tr($"ألعاب الشاشتين ({only})", $"Two-screen games ({only})"), Tr("لكل الألعاب، وتقدر تغيّره للعبة وحدة من إعداداتها.", "For every game; one game can go its own way in its settings.")
            + (ds ? Tr(" في DS، ضغطة العصا اليمين (R3) وأنت تلعب تنتقل بين الشكلين.", " On DS, pressing the right stick (R3) while you play goes between the two.") : "")
            + (tds ? Tr(" في 3DS ما فيه شكل ثاني، بس ضغطة العصا اليسار (L3) تبدّل الشاشة الرئيسية.", " 3DS has no second layout, but pressing the left stick (L3) swaps the main screen.") : ""));
        (string l1, bool b1, string l2, bool b2) Now(string core = "melondsds") => TwoScreens.Now(core, _ => "", screens);
        var show = new Dictionary<string, Action<string>>(); var pics = new WrapPanel(); var views = new List<ScreensView>();
        void Paint() { foreach (var v in views) { v.Now = Now(v.Core); v.InvalidateVisual(); } }
        void Set(string key, string val)
        {
            // (the first pick writes all four down, as they show here)
            if (screens.Count < 4) { var n = Now(); foreach (var (k, x) in new[] { ("screens", n.l1), ("mainscreen", n.b1 ? "bottom" : "top"), ("screens2", n.l2), ("mainscreen2", n.b2 ? "bottom" : "top") }) screens[k] = x; }
            var was = new Dictionary<string, string>(screens); screens[key] = val;
            // both layouts the same (the button would do nothing): the other one takes what this one was
            if (ds && screens["screens"] == screens["screens2"] && screens["mainscreen"] == screens["mainscreen2"]) { var o = key.EndsWith('2') ? key[..^1] : key + "2"; screens[o] = was[key]; show[o](was[key]); }
            Paint();
        }
        var lay = TwoScreens.Layouts.Select((k, i) => (k, Tr(TwoScreens.LayoutsAr[i], TwoScreens.LayoutsEn[i]))).ToArray();
        var mains = new[] { ("top", Tr(TwoScreens.MainAr[0], TwoScreens.MainEn[0])), ("bottom", Tr(TwoScreens.MainAr[1], TwoScreens.MainEn[1])) };
        var now = Now();
        // a layout and its main screen on one line (when they fit): the pictures stay in sight while they are picked
        Panel Line() { var w = new WrapPanel(); bx.Children.Add(w); return w; }
        void Pick(Panel w, string label, (string, string)[] items, string on, string key) { var sp = new StackPanel { Margin = new Thickness(0, 0, 36, 0) }; w.Children.Add(sp); show[key] = KPills(sp, label, items, on, k => Set(key, k)); }
        var r1 = Line();
        Pick(r1, ds ? Tr("الشكل الأول", "First layout") : Tr("شكل الشاشتين", "Two screens"), lay, now.l1, "screens");
        Pick(r1, Tr("الشاشة الرئيسية", "Main screen"), mains, now.b1 ? "bottom" : "top", "mainscreen");
        if (ds)
        {
            var r2 = Line();
            Pick(r2, Tr("الشكل الثاني (R3)", "Second layout (R3)"), lay, now.l2, "screens2");
            Pick(r2, Tr("الشاشة الرئيسية", "Main screen"), mains, now.b2 ? "bottom" : "top", "mainscreen2");
        }
        foreach (var (core, name) in new[] { ("melondsds", "DS"), ("azahar", "3DS") })
        {
            if (!(core == "azahar" ? tds : ds)) continue;
            var col = new StackPanel { Margin = new Thickness(0, 18, 28, 0) }; if (ds && tds) col.Children.Add(new TextBlock { Text = name, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText, Margin = new Thickness(0, 0, 0, 8) });
            var v = new ScreensView { Core = core, Width = 640, Height = 206, TextPx = 15, Words = ShText2, Clean = true, Shot = GameShots.Two(core) is { } two ? GameShots.Whole(two) : null };   // (two of the player's own games on them)
            views.Add(v); col.Children.Add(v); pics.Children.Add(col);
        }
        bx.Children.Add(pics); Paint();
    }
    /// Picture > Widescreen: every widescreen switch together (it was on PS1's, PS2's and Dolphin's pages, and N64/Dreamcast here)
    void WideBox(Panel page, CheckBox n64dc, Action custom)
    {
        var bx = KBox(page, Tr("الشاشة العريضة 16:9", "Widescreen 16:9"), Tr("الصورة تعبّي الشاشة بدون ما تنمط. بعض الألعاب يطلع فيها شي غريب على الأطراف، فتقدر تطفيه لجهاز لحاله.", "The picture fills the screen without stretching. Some games show something odd at the edges, so you can turn it off for one system."));
        var rows = new StackPanel { Margin = new Thickness(0, 6, 0, 0) }; bx.Children.Add(rows);
        var ids = Chosen();
        foreach (var e in catalog.Select(x => x!).Where(e => e["widescreen"] != null && e["systems"]!.AsArray().Any(s => ids.Contains((string)s!["id"]!))))
        {
            string id = (string)e["id"]!;
            if (!emuSet.ContainsKey(id)) emuSet[id] = ("auto", (bool?)e["widescreen"]);
            var cb = new CheckBox { IsChecked = emuSet[id].wide == true };
            cb.IsCheckedChanged += (_, _) => { emuSet[id] = (emuSet[id].quality, cb.IsChecked == true); custom(); };
            var names = string.Join(Tr(" و", " and "), e["systems"]!.AsArray().Where(s => ids.Contains((string)s!["id"]!)).Select(s => (string)s!["name"]!));
            SwRow(rows, names, (string?)e["wideNote"] ?? (string?)e["wideLabel"], cb);
        }
        SwRow(rows, Tr("نينتندو 64 ودريم كاست", "Nintendo 64 and Dreamcast"), null, n64dc);
    }
    void OpenFoldersFrom() => OpenSection(Tr("المجلدات", "Folders"), new[] { pWhere }, pLibrary);
    void OpenStorageFrom() { if (pStorage != null) OpenSection(Tr("المساحة", "Storage"), new[] { pStorage }, pLibrary); }
    /// "About": the version, the licence and the source, a problem reported, and Oasis Play removed (moved here from Updates, at the end)
    Control AboutPage()
    {
        var p = KitPage(); titles[p] = Tr("عن البرنامج", "About");
        var bx = KBox(p, "Oasis Play", Tr($"نسختك {Ver()}. برنامج مجاني مفتوح المصدر (GPL-3.0).", $"Your version {Ver()}. Free and open source (GPL-3.0)."));
        var row = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; bx.Children.Add(row);
        var src = KChip(0xf0c1, Tr("صفحته على GitHub", "Its page on GitHub"), () => OpenUrl("https://github.com/SogiKingu/oasis-play")); src.Margin = new Thickness(0, 0, 10, 10); row.Children.Add(src);
        var rb = KBox(p, Tr("بلّغ عن مشكلة", "Report a problem"), Tr("يجهّز تقرير فيه نسختك وجهازك (بدون ملفاتك)، وترسله بالإيميل أو على GitHub.", "Makes a report with your version and your PC (none of your files), to send by email or on GitHub."));
        var rr = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; rb.Children.Add(rr);
        string sum() => BugReport.Summary("Settings: report a problem");
        var em = KChip(0xf1d8, Tr("بالإيميل", "By email"), () => BugReport.ByEmail(Tr("مشكلة في Oasis Play", "Oasis Play problem"), sum(), null)); em.Margin = new Thickness(0, 0, 10, 10); rr.Children.Add(em);
        var gh = KChip(0xf0c1, Tr("على GitHub", "On GitHub"), () => BugReport.OnGitHub(Tr("مشكلة في Oasis Play", "Oasis Play problem"), sum(), null)); gh.Margin = new Thickness(0, 0, 10, 10); rr.Children.Add(gh);
        // "Remove Oasis Play" last, by itself (it was in Updates, under "What's new")
        if (unBtn?.Parent is Control ub && ub.FindLogicalAncestorOfType<Border>() is { } outer && outer.Parent is Panel up) { up.Children.Remove(outer); ((Panel)p).Children.Add(outer); }
        return p;
    }

    // ---------------- the page: where you are, the title, its tabs, the page in cards
    Control MainArea(DockPanel oldDock)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*"), Margin = new Thickness(40, 26, 26, 0) };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 14, 0) }; g.Children.Add(head);
        var tx = new StackPanel(); head.Children.Add(tx);
        crumb = new TextBlock { FontSize = Ds.Small, Foreground = ShText3 }; tx.Children.Add(crumb);
        bigTitle = new TextBlock { FontSize = Ds.PageTitle, FontWeight = Ds.Strong, Foreground = ShText, Margin = new Thickness(0, 4, 0, 4) }; tx.Children.Add(bigTitle);
        bigSub = new TextBlock { FontSize = Ds.Small, Foreground = ShText2, TextWrapping = TextWrapping.Wrap }; tx.Children.Add(bigSub);
        // Close, Back and "Save" as the PowerShell Settings had them: pills at the end side of the title (the left in Arabic), "Save" at the
        // far end in the accent, each with the controller's own button in it once the controller is known (PadKeys). "Save" stays a button:
        // saving writes the emulators' settings and can take a moment
        foreach (var c in new Control[] { next, back, quit }) Detach(c);
        var acts = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(24, 30, 0, 0) }; Grid.SetColumn(acts, 1); head.Children.Add(acts);
        foreach (var b in new[] { quit, back, next })
        {
            b.Width = double.NaN; b.MinWidth = 120; b.Height = Ds.PillH; b.Padding = new Thickness(24, 0); b.FontSize = Ds.Button; b.HorizontalAlignment = HorizontalAlignment.Stretch; b.Margin = new Thickness(0);
            Pill(b, b == next); if (b != quit || FromGames) acts.Children.Add(b);
        }
        tabRow = new WrapPanel { Margin = new Thickness(0, 16, 0, 6) }; Grid.SetRow(tabRow, 1); g.Children.Add(tabRow);
        Detach(sv); sv.Margin = new Thickness(0, 0, -20, 0); sv.Padding = new Thickness(0, 0, 34, 24); Grid.SetRow(sv, 2); g.Children.Add(sv);
        if (!fitted) { fitted = true; sv.SizeChanged += (_, _) => Fit(sv.Content); sv.PropertyChanged += (_, e) => { if (e.Property == ContentControl.ContentProperty) { if (e.OldValue is Control was) was.ClearValue(MaxWidthProperty); Fit(e.NewValue); } }; }
        return g;
    }
    // (the scroll area measures a page as if its side padding were not there: a row of pills that wraps then made the whole page up to 34 wider than the title and its buttons)
    bool fitted;
    void Fit(object? page) { if (page is Control c && sv.Bounds.Width > sv.Padding.Left + sv.Padding.Right) c.MaxWidth = sv.Bounds.Width - sv.Padding.Left - sv.Padding.Right; }
    // the bar at the bottom, as the games' own (its height, its see-through colour, its words): the version at the start side, and at the
    // end side only L1 / R1 for the sections, in the controller's own pictures once it is known, else the keyboard's Q / E (✕ / ○ are in
    // the buttons themselves, as in the PowerShell Settings). L1 on the left and R1 on the right, as on the controller, in both languages
    StackPanel hintKeys = null!; string padShown = "-";
    Control BottomBar()
    {
        var b = new Border { Height = Ds.HintBarH, BorderBrush = ShLine, BorderThickness = new Thickness(0, 1, 0, 0), Background = ShBottom, Padding = new Thickness(40, 0) };
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }; b.Child = g;
        g.Children.Add(new TextBlock { Text = "Oasis Play " + Ver() + L, FontSize = Ds.Hint, FontWeight = Ds.Medium, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center });
        hintKeys = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(hintKeys, 1); g.Children.Add(hintKeys);
        PadKeys(); DispatcherTimer.Run(() => { if (!dropped) PadKeys(); return !dropped; }, TimeSpan.FromSeconds(1));
        return b;
    }
    /// the controller plugged in (or the keyboard) shown again in the bar and the buttons, when it changed
    void PadKeys()
    {
        var set = PadSetNow(); var now = set ?? "keys"; if (now == padShown) return; padShown = now;
        SetPillPad(next, set, "cross"); SetPillPad(back, set, "circle"); SetPillPad(quit, set, "circle");
        hintKeys.Children.Clear();
        var two = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
        if (set != null) { two.Children.Add(KKey(set, "l1", Ds.KeyCap)); two.Children.Add(KKey(set, "r1", Ds.KeyCap)); }
        else { two.Children.Add(KeyCap("Q", Ds.KeyCap)); two.Children.Add(KeyCap("E", Ds.KeyCap)); }
        var press = new Border { Background = Brushes.Transparent, Child = two, Cursor = new Cursor(StandardCursorType.Hand) };   // (a click: the next section, as R1)
        press.PointerPressed += (_, e) => { if (e.GetCurrentPoint(press).Properties.IsLeftButtonPressed) ShellStep(1); };
        hintKeys.Children.Add(press);
        hintKeys.Children.Add(new TextBlock { Text = Tr("الأقسام", "Sections"), FontSize = Ds.Hint, FontWeight = Ds.Medium, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center });
    }

    /// the page area after the hub opened something (OpenSection / ShowEmus call UpdateHubBar): the side, the title, the tabs, the cards
    void ShellShow()
    {
        if (shell == null) return;
        var sec = sections.FirstOrDefault(s => s.Key == curKey);
        string secName = sec?.Name ?? secTitle;
        bool deeper = secUp == pEmus || (curKey == "emus" && secTitle != titles[pEmus]);
        crumb.Text = Tr("الإعدادات", "Settings") + "  ›  " + secName + (deeper ? "  ›  " + secTitle : "") + L;
        bigTitle.Text = (deeper ? secTitle : secName) + L;
        bigSub.Text = (deeper ? "" : sec?.Sub ?? "") + L; bigSub.IsVisible = bigSub.Text.Trim('‎') != "";
        PaintSide();
        // a section of several pages: one at a time, as tabs
        tabRow.Children.Clear(); tabRow.IsVisible = tabPages is { Length: > 1 };
        if (tabPages is { Length: > 1 } tp)
            for (int i = 0; i < tp.Length; i++)
            {
                int k = i; bool on = i == tabAt;
                var t = new Border { CornerRadius = new CornerRadius(Ds.PillH / 2), Height = Ds.PillH, Padding = new Thickness(22, 0), Margin = new Thickness(0, 0, 8, 8), Background = on ? Ds.AccGrad : ShGlassPill, BorderBrush = on ? Brushes.Transparent : ShLine, BorderThickness = new Thickness(1) };
                t.Child = new TextBlock { Text = titles.GetValueOrDefault(tp[i], "") + L, FontSize = Ds.Button, FontWeight = on ? Ds.Strong : Ds.Medium, VerticalAlignment = VerticalAlignment.Center, Foreground = on ? Ds.AccInk : ShText2 };
                if (!on) AddShine(t);
                ClickTo(t, () => { tabAt = k; ShowTab(); }); tabRow.Children.Add(t);
            }
    }
    void ShowTab()
    {
        if (tabPages == null) return;
        var box = new StackPanel(); var pg = tabPages[Math.Clamp(tabAt, 0, tabPages.Length - 1)];
        Detach(pg); var shown = CardOf(pg); box.Children.Add(shown); sv.Content = box; sv.Offset = default; ShellShow();
        PageIn(shown);   // (it comes in, as the PowerShell Settings' pages: KitMotion.cs)
    }
    /// a page in a card of the new look (its own title line is the window's title now: hidden while it is in the shell)
    Control CardOf(Control pg)
    {
        if (pg is StackPanel rp && (!pg.Classes.Contains("kit") || pg.Classes.Contains("kitr"))) { KitRegroup(rp); KitSizes(pg); return pg; }   // (a page built the old way: put in the new look)
        if (pg.Classes.Contains("kit")) { KitSizes(pg); return pg; }   // (a page of the new look: its boxes are the cards, Kit.cs)
        return new Border { Background = ShPanel, CornerRadius = new CornerRadius(20), BorderBrush = ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(26, 20), Margin = new Thickness(0, 0, 0, 14), Child = pg };
    }

    // ---- the Look section, as the mockup light-2-look draws it: light or dark as two pictures to pick, the language as pills
    //   (each opens the window again in the one picked, on this section; from the games screen they stay greyed, like before)
    StackPanel LookSection()
    {
        var p = KitPage(); titles[p] = Tr("الشكل واللغة", "Look and language");
        SkinBoxes(p);   // (the theme, its colour and background: SkinPage.cs)
        var b = KBox(p, Tr("فاتح أو داكن", "Light or dark"));
        var g = new UniformGrid { Columns = 2, Margin = new Thickness(-6, 12, -6, 0) }; b.Children.Add(g);
        var rn = new RadioButton { IsChecked = !Ui.Day }; var rd = new RadioButton { IsChecked = Ui.Day };
        SkinSpot(KPicChoice(g, null, Tr("داكن", "Dark"), Tr("مريح للعين في الليل (موصى به)", "Easy on the eyes at night (recommended)"), rn, LookArt(false)), "look:night");
        SkinSpot(KPicChoice(g, null, Tr("فاتح", "Light"), Tr("واضح في الغرفة المنوّرة", "Clear in a bright room"), rd, LookArt(true)), "look:day");
        KGroup(rn, rd);
        rn.IsCheckedChanged += (_, _) => { if (rn.IsChecked == true && Ui.Day) _ = Relook("night"); };
        rd.IsCheckedChanged += (_, _) => { if (rd.IsChecked == true && !Ui.Day) _ = Relook("day"); };
        async Task Relook(string look) { skinAt = "look:" + look; skinByMouse = MouseMoved.Mouse; if (!await ReLook(look)) { rn.IsChecked = !Ui.Day; rd.IsChecked = Ui.Day; } }   // (stays: the picture of the look it has)
        // (the light look: a joke, his own words; never soften it)
        if (Ui.Day) { var j = KSmall(Tr("😄 عزيزي مستخدم Oasis Play، إن استخدامك للوضع الفاتح دليل على إنك شخص معتوه ونظرك مفقّعك. ننصحك باستخدام الوضع الداكن.", "😄 Dear Oasis Play user: using the light mode is proof that you are a lunatic whose eyes are fried. We recommend the dark mode.")); j.Margin = new Thickness(0, 14, 0, 0); b.Children.Add(j); }
        var lb = KBox(p, Tr("اللغة", "Language"), Tr("البرنامج كله يتغيّر للغة اللي تختارها.", "The whole program changes to the language you pick."));
        Action<string>? lp = null; lp = KPills(lb, Tr("اللغة", "Language"), new[] { ("ar", "عربي"), ("en", "English") }, Lang.Code, async k => { if (k != Lang.Code && !await ReLang(k)) lp?.Invoke(Lang.Code); });
        // the light moving in the background (the mockup ten-look's switch): Tools/motion-off.txt, which the games and Settings already
        // follow (LibraryView.Motion), at once
        var mo = new CheckBox { IsChecked = Library.LibraryView.Motion };
        KSwitchBox(p, Tr("حركة خفيفة في الخلفية", "Light motion in the background"), Tr("نقاط ضوء خفيفة تلمع في الخلفية، وحركة الأزرار والصفحات.", "Soft points of light in the background, and the buttons' and pages' motion."), mo);
        mo.IsCheckedChanged += (_, _) =>
        {
            var f = Path.Combine(Paths.Root, "Tools", "motion-off.txt"); Library.LibraryView.Motion = mo.IsChecked == true;
            try { if (mo.IsChecked == true) File.Delete(f); else { Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, "off"); } }
            catch (Exception e) { Ui.Log("settings: motion: " + e.Message); }
        };
        IconLookBox(p);   // (Windows: the desktop's icon, night or day; WinExtras.cs)
        // Oasis Play in Steam: its box is made with the achievements (SetupWindow.ExtrasKit), only when Steam is here
        if (steamHold.Children.Count > 0) { var st = steamHold.Children[0]; steamHold.Children.Clear(); p.Children.Add(st); }
        // the two other tabs of this section
        pLookView = LookViewPage(); pLookSize = LookSizePage();
        if (Limited) foreach (var pg in new[] { p, pLookView, pLookSize }) foreach (var c in pg.Children.OfType<Control>()) Lock(c);
        return p;
    }
    /// Look > how the games show
    StackPanel LookViewPage()
    {
        var p = KitPage(); titles[p] = Tr("عرض الألعاب", "How games show");
        // the games' view (R3 / V switch it any time, LibraryViews.cs)
        var vbx = KBox(p, Tr("طريقة العرض", "View"), Tr("كيف تنعرض ألعابك. R3 في يد التحكم أو V في الكيبورد يبدّل بينها في أي وقت.", "How your games are shown. R3 on the controller or V on the keyboard switches any time."));
        KPills(vbx, Tr("طريقة العرض", "View"), Library.LibraryView.Looks.Select(k => (k, Library.LibraryView.LookName(k))).ToArray(), Library.LibraryWindow.SavedLook(), k => { Library.LibraryWindow.SaveLook(k); LookChanged?.Invoke(); });
        // the grid's covers' size (LibraryViews.cs): five steps, the middle one as before; kept in the user's state folder (cover-size.txt)
        var cbx = KBox(p, Tr("حجم الأغلفة", "Cover size"), Tr("حجم صور الألعاب في عرض الشبكة. يتغيّر في أي وقت: Ctrl مع عجلة الماوس، أو Ctrl و + / − في الكيبورد، أو L2 و R2 في يد التحكم.",
            "How big the games' covers are in the grid view. Change it any time: Ctrl with the mouse wheel, Ctrl and + / − on the keyboard, or L2 and R2 on the controller."));
        KPills(cbx, Tr("حجم الأغلفة", "Cover size"), Enumerable.Range(0, Library.LibraryView.CoverWidths.Length).Select(i => (i.ToString(), Library.LibraryView.CoverName(i))).ToArray(),
            Library.LibraryWindow.SavedCoverSize().ToString(), k => { Library.LibraryWindow.SaveCoverSize(int.Parse(k)); LookChanged?.Invoke(); });
        CoverWordsBox(p);   // (the words on the covers: CoverWordsPage.cs)
        return p;
    }
    /// Look > the screen and the size: everything bigger or smaller and the kind of screen in one box, which screen, full screen or a window
    StackPanel LookSizePage()
    {
        var p = KitPage(); titles[p] = Tr("الشاشة والحجم", "Screen and size");
        SizeSlider(p);
        ScreenBox(p);   // (more than one screen: which one; ScreenBox.cs)
        // full screen or a window when Oasis Play opens from the desktop (the games' top-bar button, F11 and the menu change it too and
        // it is kept: LibraryWindow.SaveFull); from Steam it is always the whole screen
        var wbx = KBox(p, Tr("الشاشة الكاملة أو نافذة", "Full screen or a window"), Tr("كيف يفتح Oasis Play من سطح المكتب. زر الشاشة الكاملة فوق أو F11 يبدّل بينهم في أي وقت.", "How Oasis Play opens from the desktop. The full screen button on top or F11 switches any time."));
        KPills(wbx, Tr("يفتح البرنامج", "Opens"), new[] { ("full", Tr("الشاشة الكاملة", "Full screen")), ("window", Tr("نافذة", "Window")) },
            Library.LibraryWindow.WantFull() == true ? "full" : "window", k => Library.LibraryWindow.SaveFull(k == "full"));
        return p;
    }
    /// everything bigger or smaller (Ds.Scale), on a TV across the room or a small screen: a slider, a step each way, and back to 100%.
    /// Shown once the hand stops (Settings itself changes its size with it: the knob must not run away from the mouse)
    void SizeSlider(Panel p)
    {
        var bx = KBox(p, Tr("حجم الواجهة", "Size"), Tr("يكبّر أو يصغّر كل شي في البرنامج: الألعاب والكلام والأزرار والإعدادات. مناسب للتلفزيون البعيد.", "Makes everything in the program bigger or smaller: the games, the words, the buttons and Settings. Good for a TV across the room."));
        // (as far as this window has room for; asked again when it opens or changes its size)
        int Top() => Ds.TopPercent(Win.ClientSize.Width, Win.ClientSize.Height, MenuWindow.SmallScreen());
        int top = Top();
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Margin = new Thickness(0, 16, 0, 0) }; row.ColumnDefinitions[0].MaxWidth = 860; bx.Children.Add(row);
        var bar = new ScaleBar(1, Ui.Day) { Minimum = (int)Math.Round(Ds.ScaleMin * 100), Maximum = top, Value = Ds.NowPercent(top) }; row.Children.Add(bar);
        var val = new TextBlock { FontSize = Ds.Tab * 1.3, FontWeight = FontWeight.Bold, Foreground = ShAccW, MinWidth = 104, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 6, 10, 0) }; Grid.SetColumn(val, 1); row.Children.Add(val);
        var back = KChip(0xf2ea, Tr("الحجم الأصلي", "Original size"), () => bar.Value = 100); back.VerticalAlignment = VerticalAlignment.Top; back.Margin = new Thickness(0, 6, 0, 0); Grid.SetColumn(back, 2); row.Children.Add(back);
        // (the shortcut that works everywhere: the panel over the games, a game's page and Settings, SizePanel.cs)
        var hint = Ds.Keys(Tr("▣ يفتحه على أي شاشة وتشوف الحجم وأنت تغيّره", "▣ opens it on any screen, to see the size as you change it"), ShText, ShText2, !Lang.En, 0.9, Tr("[F3] يفتحه على أي شاشة وتشوف الحجم وأنت تغيّره", "[F3] opens it on any screen, to see the size as you change it"));
        hint.HorizontalAlignment = HorizontalAlignment.Left; hint.Margin = new Thickness(0, 10, 0, 0); if (InGames) bx.Children.Add(hint);
        // the kind of screen, the size it starts from (Design.cs): a computer screen at fixed sizes, a TV growing with the screen; auto: a TV
        // only from Steam's Big Picture / Game Mode or on a handheld
        bx.Children.Add(new Border { Height = 1, Background = ShLine, Margin = new Thickness(0, 18, 0, 4) });
        KPills(bx, Tr("نوع الشاشة", "Kind of screen"), new[] { ("auto", Tr("تلقائي", "Auto")), ("desk", Tr("شاشة كمبيوتر", "Computer screen")), ("tv", Tr("تلفزيون", "TV")) }, Ds.SizeChoice, k => { Ds.SaveSize(k); LookChanged?.Invoke(); });
        var zs = KSmall(Tr("على الكمبيوتر الأحجام ثابتة والنافذة الأكبر تعرض أكثر، وعلى التلفزيون كل شي يكبر مع الشاشة. «تلقائي» يختار تلفزيون لما تفتحه من Steam (Big Picture) أو على جهاز محمول.",
            "On a computer screen the sizes are fixed and a bigger window shows more; on a TV everything grows with the screen. Auto picks TV when it opens from Steam (Big Picture) or on a handheld.")); zs.Margin = new Thickness(0, 8, 0, 0); bx.Children.Add(zs);
        var later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        void Say() { val.Text = SizePanel.Percent((int)bar.Value); back.Opacity = (int)bar.Value == 100 ? 0.45 : 1; }
        void Room() { int m = Top(); if (m != (int)bar.Maximum) bar.Maximum = m; }
        PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Room(); }; AttachedToVisualTree += (_, _) => Room();
        later.Tick += (_, _) =>
        {
            if (bar.Held) return;   // (still in the hand)
            later.Stop(); int v = (int)Math.Round(bar.Value); if (v == Ds.NowPercent((int)bar.Maximum)) return;
            Ds.SaveScale(v); Ui.Log($"ui scale: {v}%"); Fitted?.Invoke(); LookChanged?.Invoke();
            DispatcherTimer.RunOnce(() => bx.BringIntoView(), TimeSpan.FromMilliseconds(80));   // (the page is longer or shorter now: the bar stays in view)
        };
        bar.PropertyChanged += (_, e) => { if (e.Property != Avalonia.Controls.Primitives.RangeBase.ValueProperty) return; Say(); if (following) return; later.Stop(); later.Start(); };
        SizeFollow = () => { following = true; Room(); bar.Value = Ds.NowPercent((int)bar.Maximum); following = false; Say(); }; Say();
    }
    bool following; Action? SizeFollow;
    /// the size was changed outside this page (the panel, SizePanel.cs): Settings at that size, its bar on it
    public void Resized() { Fitted?.Invoke(); SizeFollow?.Invoke(); }
    /// Settings at the size picked just now (the window's own Fit; inside the games window the games' unit follows LookChanged)
    Action? Fitted;
    // a small drawing of the window in that look: a bar at the top, three tiles under it
    static Control LookArt(bool day)
    {
        IBrush B(string c) => new SolidColorBrush(Skin.Parse(c));
        var g = new Grid { Background = B(day ? "#F4F1EC" : "#111318") };
        g.Children.Add(new Border { Width = 120, Height = 9, CornerRadius = new CornerRadius(5), Background = B(day ? "#3A3F4B" : "#C9CED8"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(18, 20, 0, 0) });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18, 0, 0, 20) };
        for (int i = 0; i < 3; i++) row.Children.Add(new Border { Width = 64, Height = 64, CornerRadius = new CornerRadius(12), Background = B(day ? "#FFFFFF" : "#252A35") });
        g.Children.Add(row);
        return g;
    }

    // ---- "Systems and emulators" in the big window, as the mockup s-0-systems draws it: the systems picked, each in a line with its logo,
    //   its emulator and how many games it has, ready or what is missing, and a button to its emulator's page; the systems, the folders
    //   and the storage as buttons on top
    void KitEmus()
    {
        var p = pEmus; p.Margin = new Thickness(0, 4, 0, 0);
        var ids = Chosen();
        var top = new WrapPanel(); p.Children.Add(top);
        void Chip(int icon, string text, Action a, bool lockIt) { var c = KChip(icon, text, a); c.Margin = new Thickness(0, 0, 10, 14); if (lockIt) Lock(c); top.Children.Add(c); }
        Chip(0xf067, Tr($"أضف أو شيل أجهزة ({ids.Count})", $"Add or remove systems ({ids.Count})"), OpenSys, Limited);
        // (the folders, the storage and "look for new games": in Games and library now)
        var box = KBox(p, null, null, new Thickness(20, 8));
        bool first = true;
        // by maker (Sony, Nintendo, Sega, the others), a small title over each; the catalog's order inside
        var all = emuPages.SelectMany(ep => ep.e["systems"]!.AsArray().Where(s => ids.Contains((string)s!["id"]!)).Select(s => (ep.e, pg: ep.page, s: s!))).ToList();
        string lastMaker = "";
        foreach (var (e, pg, s) in all.OrderBy(x => Maker((string)x.s["id"]!).order))
        {
            {
                string id = (string)e["id"]!; var page = pg;
                var files = e["files"]!.AsArray().Select(f => f!).ToList();
                var mk = Maker((string)s["id"]!);
                if (mk.name != lastMaker)
                {
                    lastMaker = mk.name;
                    var h = new TextBlock { Text = mk.name, FontSize = Ds.Small, FontWeight = FontWeight.Bold, Foreground = ShAccW, Margin = new Thickness(0, first ? 6 : 18, 0, 2) };
                    if (!first) box.Children.Add(new Border { Height = 1, Background = ShLine }); box.Children.Add(h); first = true;
                }
                string sid = (string)s!["id"]!;
                var miss = files.Where(f => (bool?)f["required"] == true && (f["system"] == null || (string)f["system"]! == sid)).SelectMany(FileLack).ToList();
                var row = new DockPanel { Margin = new Thickness(0, 12) };
                var lg = new Border { Width = 150, Height = 48, Margin = new Thickness(0, 0, 22, 0), VerticalAlignment = VerticalAlignment.Center };
                try { if (SuLogo(sid) is { } lb) lg.Child = new Image { Source = lb, Stretch = Stretch.Uniform }; } catch { }
                if (lg.Child == null) { var ep = $"emus/{(id.StartsWith("RA-") ? "RetroArch" : id)}.webp"; if (HasPic(ep)) lg.Child = new Image { Source = Pic(ep), Stretch = Stretch.Uniform, Width = 44, Height = 44 }; }
                DockPanel.SetDock(lg, Dock.Left); row.Children.Add(lg);
                // the emulator's own icon beside the system's logo: taken from the program installed on this PC (EmuIcons.cs), a plain mark when there is none
                var eb = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(Ds.RSmall), Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center, ClipToBounds = true };
                // (what runs the system: RetroArch's icon for a system played through its core, PSP included: EmuIcons.Runner)
                if (EmuIcons.For(e) is { } ei) { var im = new Image { Source = ei, Stretch = Stretch.Uniform, Width = 40, Height = 40 }; RenderOptions.SetBitmapInterpolationMode(im, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality); eb.Child = im; }
                // (Linux: an AppImage's own picture is inside it, which is never opened for it: the one the emulator's own page shows)
                else if (HasPic($"emus/{EmuIcons.Runner(e)}.webp")) eb.Child = new Image { Source = Pic($"emus/{EmuIcons.Runner(e)}.webp"), Stretch = Stretch.Uniform, Width = 40, Height = 40 };
                else { eb.Background = ShGlass; eb.BorderBrush = ShLine; eb.BorderThickness = new Thickness(1); eb.Child = Ico(0xf11b, Ds.IconM, ShText2); }
                ToolTip.SetTip(eb, EmuIcons.Runner(e)); DockPanel.SetDock(eb, Dock.Left); row.Children.Add(eb);
                var chip = KChip(0xf1de, Tr("إعداداته", "Settings"), () => OpenSection(titles[page], new[] { page }, pEmus)); DockPanel.SetDock(chip, Dock.Right); row.Children.Add(chip);
                var pill = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 6), Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center,
                    Background = miss.Count > 0 ? new SolidColorBrush(Color.Parse(Ui.Day ? "#1FD2711A" : "#26FFB062")) : P("#262CC4B3", "#1C11998A"),
                    Child = new TextBlock { Text = miss.Count > 0 ? Tr("ناقص: ", "Missing: ") + string.Join(Tr("، ", ", "), miss) + L : Tr("جاهز", "Ready"), FontSize = 15, FontWeight = FontWeight.Medium, Foreground = miss.Count > 0 ? new SolidColorBrush(Color.Parse(Ui.Day ? "#8A4207" : "#FFB062")) : ShTeal, MaxWidth = 380, TextTrimming = TextTrimming.CharacterEllipsis } };
                DockPanel.SetDock(pill, Dock.Right); row.Children.Add(pill);
                var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; row.Children.Add(tx);
                tx.Children.Add(new TextBlock { Text = (string)s["name"]!, FontSize = 20, FontWeight = FontWeight.Medium, Foreground = ShText });
                int n = GamesIn(sid, (string?)s["folder"]);
                tx.Children.Add(KSmall(EmuIcons.RunnerName(e, (string)e["name"]!) + (n > 0 ? " · " + Lang.Games(n) : ""), 15));
                if (!first) box.Children.Add(new Border { Height = 1, Background = ShLine });
                box.Children.Add(row); first = false;
            }
        }
        if (first) box.Children.Add(KSmall(Tr("ما اخترت أي جهاز. اضغط \"أضف أو شيل أجهزة\" فوق.", "No system is chosen. Press \"Add or remove systems\" above.")));
    }
    // how many games a system has in its folder (files and game folders, not the notes)
    static (int order, string name) Maker(string sid) => sid switch
    {
        "psx" or "ps2" or "ps3" or "psp" or "psvita" => (0, Tr("سوني", "Sony")),
        "switch" or "switch2" or "wiiu" or "gc" or "wii" or "nes" or "snes" or "n64" or "nds" or "n3ds" or "gb" or "gbc" or "gba" => (1, Tr("نينتندو", "Nintendo")),
        "genesis" or "sega32x" or "segacd" or "saturn" or "dreamcast" or "mastersystem" or "gamegear" => (2, Tr("سيجا", "Sega")),
        "xbox" or "xbox360" => (3, Tr("مايكروسوفت", "Microsoft")),
        _ => (4, Tr("أجهزة ثانية", "Others")),
    };
    /// how many games a system has, as the games' own list counts them (its files on the disk were counted here: every disc of a game and
    /// every file beside it, so PS3 said 21 with 7 games). The games window gives its list; Settings by itself reads it once
    public static Func<List<Library.LibSystem>>? GamesList;
    List<Library.LibSystem>? readList;
    int GamesIn(string sid, string? folder = null)
    {
        try
        {
            var l = InGames && GamesList != null ? GamesList() : readList ??= Library.LibData.Load().list;
            var real = l.Where(Library.LibData.Real).ToList();
            string Of(Library.LibSystem s) => Path.GetFileName(s.Dir.TrimEnd('/', '\\'));
            return (real.FirstOrDefault(s => Of(s).Equals(folder ?? sid, StringComparison.OrdinalIgnoreCase)) ?? real.FirstOrDefault(s => s.Name == sid || Of(s).Equals(sid, StringComparison.OrdinalIgnoreCase)))?.Games.Count ?? 0;
        }
        catch (Exception e) { Ui.Log("settings: how many games: " + e.Message); return 0; }
    }

    // ---- a page still built the old way, in the new look: its parts in boxes (each title starts one), round buttons, switches, and its
    //   choices as cards ("name: what it does" → the name, and the line under it). The boxes made before stay; what a page adds again later
    //   (a page that builds itself again) is put in boxes the next time it shows
    void KitRegroup(StackPanel page)
    {
        page.Margin = new Thickness(0); page.Classes.Add("kit"); page.Classes.Add("kitr");
        var kids = page.Children.ToList(); if (kids.All(c => c.Classes.Contains("kbox") || c is TextBlock { IsVisible: false })) return;
        page.Children.Clear();
        StackPanel? box = null;
        foreach (var c in kids)
        {
            if (c.Classes.Contains("kbox")) { page.Children.Add(c); box = null; continue; }
            if (c is TextBlock t && t.FontSize >= 24) { t.IsVisible = false; page.Children.Add(t); continue; }   // (the page's title: the big window shows its own)
            bool head = c is TextBlock h && h.FontSize >= 18 && h.FontWeight >= FontWeight.Medium;
            if (box == null || head && box.Children.Count > 0) box = KBox(page);
            if (head && c is TextBlock ht) { ht.FontSize = 22; ht.FontWeight = FontWeight.Medium; ht.Foreground = ShText; ht.Margin = new Thickness(0, 0, 0, 6); }
            box.Children.Add(c);
        }
        KitPolish(page);
        // the choices: cards in place of the round marks, each group still one choice
        foreach (var g in page.GetLogicalDescendants().OfType<RadioButton>().Where(r => (r.Content is string || r.Content is TextBlock) && r.Parent is Panel).GroupBy(r => (r.Parent, r.GroupName)).ToList())
        {
            var rs = g.ToArray();
            foreach (var r in rs)
            {
                var host = (Panel)r.Parent!; int i = host.Children.IndexOf(r); var words = (r.Content as string ?? ((TextBlock)r.Content!).Text ?? "").Replace(L, ""); r.Content = null; host.Children.Remove(r);
                int cut = words.IndexOf(": "); if (cut < 0) cut = words.IndexOf("، ");
                var tmp = new StackPanel(); var card = KOption(tmp, cut > 0 ? words[..cut] : words, cut > 0 ? words[(cut + 2)..] : r.Tag as string ?? "", r);
                tmp.Children.Remove(card); card.Margin = new Thickness(0, 4, 0, 4); host.Children.Insert(i, card);
            }
            KGroup(rs);
        }
    }
}
