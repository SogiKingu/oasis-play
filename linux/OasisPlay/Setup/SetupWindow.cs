// The Oasis Play setup on Linux: the same window as Windows (installer/Install.ps1), page by page, same words, colors and pictures.
//   welcome, controller, where, your PC, systems, [picture], a page per emulator, saves, extras, install
// The choices go to Installer (Setup/Installer.cs), which does the Linux work and reports its steps back here.
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public partial class SetupWindow : Window
{
    // the Oasis colors (same as the Windows setup and the ES-DE "oasis" scheme): navy night, teal for what is chosen or pressed,
    // orange only for a warning
    public static readonly IBrush White = Ui.B("#F3F7F7"), Gray = Ui.B("#A9C0D8"), Green = Ui.B("#6FE0B0"), Amber = Ui.B("#FFB062"), Sand = Ui.B("#5FE0D2"),
        Accent = Ui.B("#5FE0D2"),
        Box = Ui.B("#0C1830"), Dim = Ui.B("#2A4470"), BtnBg = Ui.B("#1C3256"), BtnLine = Ui.B("#34507E"), Dark = Ui.B(Ui.Day ? "#1F2D3D" : "#081022"), TileOn = Ui.B("#1C3256");
    const string L = "‎", R = "‏";
    static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    readonly JsonArray catalog;
    readonly List<Control> pagesAll = new(); List<Control> pages = new(); int at;
    readonly Dictionary<Control, string> titles = new();
    readonly TextBlock stepText; readonly UniformGrid steps; readonly ScrollViewer sv; readonly Button next, back, quit;
    bool running, finished;

    // choices
    TextBox rootBox = null!, gamesBox = null!, saveBox = null!, raUser = null!, raPass = null!;
    TextBlock spaceText = null!;
    RadioButton modeRec = null!, modeCus = null!;
    readonly Dictionary<string, RadioButton> profRadios = new(), saveRadios = new();
    Action ShowSaveChecks = () => { }; List<SaveBackup.Check> saveChecks = new(); bool saveChecksRunning;   // the saves page: its checks, shown again on each change
    readonly List<(CheckBox box, ImportSaves.Source src)> importChecks = new();   // the saves page: saves from the emulators of before, ticked
    // the "Ready to install" page's saves lines (the same as Windows' Get-SaveSummary)
    string SaveSummary()
    {
        var k = saveRadios.FirstOrDefault(x => x.Value.IsChecked == true).Key ?? "None";
        string where = k switch { "OneDrive" => "OneDrive", "GoogleDrive" => "Google Drive", "Dropbox" => "Dropbox", "Folder" => Tr("سيرفر أو مجلد شبكة: ", "A server or network folder: ") + L + (saveBox.Text?.Trim() ?? "") + L, _ => Tr("على هالجهاز بس", "On this PC only") };
        var s = Tr("\nملفات الحفظ: ", "\nSaves: ") + where;
        var imp = importChecks.Where(c => c.box.IsChecked == true).Select(c => c.src.name).ToList();
        if (!settings && imp.Count > 0) s += Tr("\nملفات حفظ من قبل تنتسخ: " + string.Join("، ", imp), "\nSaves from before, copied in: " + string.Join(", ", imp));
        return s;
    }

    // ----- the Saves page's "Saves from emulators you had before" (ImportSaves.cs; Windows: installer/ImportSaves.ps1): found when the
    // page is made, one tick per emulator folder. The setup copies the ticked ones at the end of the install; Settings copies them right away.
    void BuildImport(StackPanel page)
    {
        var sp = new StackPanel(); page.Children.Add(new Border { Background = Box, CornerRadius = new CornerRadius(8), Padding = T("14,10,14,12"), Margin = T("0,18,0,0"), Child = sp });
        Text(sp, Tr("ملفات حفظ من محاكيات كانت عندك قبل", "Saves from emulators you had before"), 16, White, true, "0,0,0,4");
        var msg = Text(sp, Tr("نشوف إذا فيه ملفات حفظ من محاكيات ثانية في جهازك …", "Looking for saves from other emulators on this PC …"), 14, Gray, false, "0,0,0,6");
        var list = new StackPanel(); sp.Children.Add(list);
        var note = Text(sp, Tr("تنتسخ وما تنحذف: المحاكي القديم يبقى زي ما هو. ولو اللعبة لها ملف حفظ في Oasis Play، يبقى الأحدث، والثاني ينحفظ في مجلد Backups.", "They are copied, not moved: the old emulator keeps them. If Oasis Play has a save for the same game, the newer one stays and the other is kept in the Backups folder."), 13, Gray, false, "0,6,0,0"); note.IsVisible = false;
        var row = new WrapPanel { Margin = T("0,8,0,0") }; sp.Children.Add(row);
        var more = Btn(Tr("دوّر في مجلد ثاني", "Look in another folder"), pad: "12,4,12,4"); row.Children.Add(more);
        ComboBox? who = null; Button? go = null;
        if (settings)
        {
            var (own, _, pl) = Players.Load(); var here = pl.Where(p => p.where != "online").ToList();
            if (own && here.Count > 1)
            {
                row.Children.Add(new TextBlock { Text = Tr("لـ:", "For:"), Foreground = Gray, VerticalAlignment = VerticalAlignment.Center, Margin = T("14,0,6,0") });
                who = new ComboBox { MinWidth = 140, ItemsSource = here.Select(p => p.name).ToList(), SelectedIndex = 0, Tag = here }; row.Children.Add(who);
            }
            go = Btn(Tr("انسخها الحين", "Copy them now"), pad: "12,4,12,4"); go.Margin = T("10,0,0,0"); go.IsVisible = false; row.Children.Add(go);
        }
        string Date(string s) => DateTime.TryParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d) ? d.ToString("d/M/yyyy", System.Globalization.CultureInfo.InvariantCulture) : s;
        void Show(List<ImportSaves.Source> found)
        {
            list.Children.Clear(); importChecks.Clear();
            if (found.Count == 0)
            {
                // copied in before (a folder shows again only with a newer save): said so, the folders themselves not listed again
                if (ImportSaves.CopiedBefore) { msg.Text = Tr("نسخنا ملفات حفظك من محاكياتك القديمة قبل، وما فيها شي جديد بعدها. لو عندك محاكي في مجلد ثاني، اضغط «دوّر في مجلد ثاني».", "Your saves from your old emulators were copied in before, and nothing new is in them since. If you have an emulator in another folder, press \"Look in another folder\"."); msg.Foreground = Green; }
                else { msg.Text = Tr("ما لقينا ملفات حفظ من محاكيات ثانية في جهازك. لو محاكيك القديم في مجلد ثاني، اضغط «دوّر في مجلد ثاني» واختاره.", "No saves from other emulators found on this PC. If your old emulator is in another folder, press \"Look in another folder\" and choose it."); msg.Foreground = Gray; }
                note.IsVisible = false; if (go != null) go.IsVisible = false; return;
            }
            msg.Text = settings ? Tr("لقينا ملفات حفظ في جهازك من محاكيات ثانية. اختار اللي تبي تنسخه لـ Oasis Play:", "We found saves from other emulators on this PC. Choose what to copy into Oasis Play:")
                                : Tr("لقينا ملفات حفظ في جهازك من محاكيات ثانية. اللي تختاره ينتسخ لـ Oasis Play في آخر التثبيت:", "We found saves from other emulators on this PC. What you choose is copied into Oasis Play at the end of the install:");
            msg.Text += L;   // (a right-to-left mark: the colon after "Oasis Play" stays at the end)
            msg.Foreground = White;
            foreach (var s in found)
            {
                // three lines: the name, what it has (Arabic words only: an English name and numbers in one Arabic line came out of order), its folder
                var what = new List<string>();
                if (s.saves > 0) what.Add(Tr(s.saves == 1 ? "ملف حفظ واحد" : s.saves == 2 ? "ملفين حفظ" : s.saves <= 10 ? $"{s.saves} ملفات حفظ" : $"{s.saves} ملف حفظ", $"{s.saves} {(s.saves == 1 ? "save" : "saves")}"));
                if (s.states > 0) what.Add(Tr(s.states == 1 ? "حفظ حالة واحد" : $"{s.states} حفظ حالة", $"{s.states} save {(s.states == 1 ? "state" : "states")}"));
                var cs = new StackPanel();
                cs.Children.Add(new TextBlock { Text = s.name, FontWeight = FontWeight.Bold, FontSize = 15, Foreground = White });
                cs.Children.Add(new TextBlock { Text = string.Join(Tr(" و", " and "), what) + (s.newest != "" ? Tr("، آخرها " + Date(s.newest), ", newest " + Date(s.newest)) : "") + L, FontSize = 14, Foreground = White });
                cs.Children.Add(new TextBlock { Text = s.path, FontSize = 12, Foreground = Gray, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });
                // (the saves of the program used before: ticked unless its tick on the "Where" page was taken off)
                bool fromIt = fromCur != null && (s.name.EndsWith($"({fromCur.Name})") || Inside(Paths.Real(s.path), Paths.Real(fromCur.Home)));
                var c = new CheckBox { IsChecked = !(fromIt && !fromSaves), Content = cs, Margin = T("0,6,0,2"), VerticalContentAlignment = VerticalAlignment.Top };
                list.Children.Add(c); importChecks.Add((c, s));
            }
            note.IsVisible = true; if (go != null) { go.IsVisible = true; go.IsEnabled = true; }
        }
        string? extra = null;
        async void Scan()
        {
            more.IsEnabled = false; msg.Text = Tr("نشوف إذا فيه ملفات حفظ من محاكيات ثانية في جهازك …", "Looking for saves from other emulators on this PC …"); msg.Foreground = Gray;
            var found = await Task.Run(() => { try { return ImportSaves.Scan(extra); } catch (Exception x) { Ui.Log("import saves: " + x.Message); return new List<ImportSaves.Source>(); } });
            Show(found); more.IsEnabled = true;
        }
        more.Click += async (_, _) => { var d = await PickFolder(); if (d != null) { extra = d; Scan(); } };
        if (go != null) go.Click += async (_, _) =>
        {
            var chosen = importChecks.Where(c => c.box.IsChecked == true).Select(c => c.src).ToList(); if (chosen.Count == 0) return;
            var p = who?.Tag is List<Player> pl2 && who.SelectedIndex >= 0 ? pl2[who.SelectedIndex] : null;
            go.IsEnabled = false; more.IsEnabled = false; msg.Text = Tr("جاري النسخ …", "Copying …"); msg.Foreground = White;
            try
            {
                var (done, kept, _, bk) = await Task.Run(() => ImportSaves.Import(chosen, p));
                msg.Text = (done == 0 && kept == 0 ? Tr("✓ كلها موجودة في Oasis Play من قبل.", "✓ They are all in Oasis Play already.") : Tr($"✓ انتسخت ملفات الحفظ، وعددها {done}.‏",$"✓ The saves are copied into Oasis Play ({done})."))
                    + (kept > 0 ? Tr($" و{kept} كانت في Oasis Play أحدث منها، فبقت، والقديمة انحفظت في:\n{bk}", $" {kept} were newer in Oasis Play, so they stayed; the old ones are kept in:\n{bk}") : "");
                msg.Foreground = Green;
            }
            catch (Exception x) { Ui.Log("import saves: " + x.Message); msg.Text = Tr("النسخ ما كمل. جرّب مرة ثانية.", "The copy didn't finish. Try again."); msg.Foreground = Amber; go.IsEnabled = true; }
            more.IsEnabled = true;
        };
        Scan();
    }
    readonly Dictionary<string, bool> sysOn = new(); readonly Dictionary<string, Border> sysTiles = new();
    readonly Dictionary<string, string> look = new() { ["aspect2d"] = "4:3", ["shader2d"] = "off", ["shader3d"] = "off" }; bool wide3d;
    readonly Dictionary<string, List<string>> found = new();                       // file item id -> the files found
    Dictionary<string, List<string>>? have;                                         // Settings: the files already in place (BIOS, firmware, keys) count as there
    Dictionary<string, List<string>> Have()
    {
        if (have != null) return have; have = new();
        // the Switch system the person had in Ryujinx: the install puts it in Lichii (Migrate.cs), not missing
        if (Migrate.RyuFirmware() is { Count: > 0 } rf) have["swfw"] = new() { Tr($"من Ryujinx ({rf.Count} ملف)", $"from Ryujinx ({rf.Count} files)") };
        if (!settings) return have;
        foreach (var it in catalog.SelectMany(e => e!["files"]!.AsArray()).Select(x => x!))
            foreach (var d in it["dest"]!.AsArray().Select(d => Path.Combine(Paths.Root, ((string)d!).Replace('\\', '/'))))
                if (Directory.Exists(d) && FindFiles(it, d) is { Count: > 0 } h) { have[(string)it["id"]!] = h.Select(x => Path.GetFileName(x)!).ToList(); break; }
        return have;
    }
    readonly Dictionary<string, (string quality, bool? wide)> emuSet = new();       // emulator id -> picture choice
    readonly Dictionary<string, string> contentFrom = new();                        // ps3 / wiiu / switch -> folder with updates, DLC, packages
    bool rpcnOn, nxOn, nxPicked; string raToken = "";
    // Settings ("Oasis Play - Settings" on an installed PC): the same window with this PC's choices; Save changes only what changed
    readonly bool settings = App.Args.FirstOrDefault() == "settings";
    /// opened from the games screen's "Settings" tile (Players.SettingsFromGames): full screen, "Save and back to games"
    public static bool FromGames => App.Args.FirstOrDefault() == "settings" && App.Args.Contains("--from-games");
    HashSet<string>? curSystems; string curProfile = "", curRaUser = ""; bool curCustom, curFps = true, curVsync = true;
    CheckBox fpsBox = null!, vsyncBox = null!, mediaBox = null!, raOn = null!, steamBox = null!; bool steamHere;
    ComboBox? menuLook;   // the in-game menu's look (the controller page)
    /// the chosen look into <config>/menu-look.txt (Settings: "Save the changes"; the first install: when it starts)
    void SaveMenuLook() { if (menuLook != null && menuLook.SelectedIndex >= 0) MenuWindow.LookSaved = MenuWindow.Looks[menuLook.SelectedIndex]; }
    RadioButton? menuSticks;   // the menu button (the controller page): L3+R3 picked, else Home
    static string MenuButtonFile => Path.Combine(Paths.Root, "Tools", "menu-button.json");
    static string MenuButtonSaved() { try { var b = (string?)JsonNode.Parse(File.ReadAllText(MenuButtonFile))?["button"]; return b is "sticks" or "startselect" ? b : "home"; } catch { return "home"; } }
    /// a button picked in the controller check that has no card here (Select+Start): its name, else null
    RadioButton? menuHome, menuSS;
    void SaveMenuButton()
    {
        if (menuSticks == null || Pads.SteamGameMode) return;   // (Game Mode shows L3+R3 without asking: what the person picked for the desktop stays)
        if (menuSticks.IsChecked != true && menuHome?.IsChecked != true && menuSS?.IsChecked != true) return;   // (neither card: the controller check's pick stays)
        Directory.CreateDirectory(Path.GetDirectoryName(MenuButtonFile)!);
        File.WriteAllText(MenuButtonFile, $"{{ \"button\": \"{(menuSticks.IsChecked == true ? "sticks" : menuSS?.IsChecked == true ? "startselect" : "home")}\" }}\n");
    }
    /// one choice of the menu button: a card with a round choice, its pictures, its name and a line; a teal frame on the one picked
    RadioButton MenuCard(Panel host, Control icons, string title, string desc, bool on, bool enabled)
    {
        var sp = new StackPanel { Margin = T("4,0,0,0") };
        icons.HorizontalAlignment = HorizontalAlignment.Center; icons.Margin = T("0,4,0,6"); sp.Children.Add(icons);
        Text(sp, title, 17, White, true, "0,2,0,2").TextAlignment = TextAlignment.Center;
        Text(sp, desc, 13, Gray, false, "0").TextAlignment = TextAlignment.Center;
        var r = new RadioButton { GroupName = "menubtn", Content = sp, IsChecked = on, IsEnabled = enabled, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Top };
        var card = Card(r, "12,14,12,14", "5,0,5,0", 12); card.BorderThickness = new Thickness(2);
        void Paint() => card.BorderBrush = r.IsChecked == true ? Accent : Dim;
        r.IsCheckedChanged += (_, _) => Paint(); Paint();
        if (!enabled) card.Opacity = 0.45;
        host.Children.Add(card); return r;
    }
    Control pWelcome = null!, pPad = null!, pWhere = null!, pPc = null!, pSys = null!, pLook = null!, pSaves = null!, pExtras = null!, pEnd = null!;
    StackPanel sec2d = null!, sec3d = null!, profPanel = null!, emuEnd = null!;
    Border addGames = null!; Button agOpen = null!; TextBlock agText = null!;
    TextBlock endTitle = null!, summary = null!, status = null!; TextBox logBox = null!;
    DockPanel barRow = null!; TextBlock barPct = null!; ProgressBar instBar = null!;   // the install's progress bar
    void SetBar(double v) { instBar.Value = Math.Min(100, Math.Max(instBar.Value, v)); barPct.Text = $"{(int)instBar.Value}%"; }

    static readonly string[] LookIds = { "nes", "snes", "mastersystem", "genesis", "sega32x", "segacd", "msx" }, Look3dIds = { "n64", "saturn", "dreamcast" };

    public SetupWindow()
    {
        Title = settings ? "Oasis Play - Settings" : "Oasis Play - Setup"; Width = 860; Height = 820; MinWidth = 760; MinHeight = 640; WindowStartupLocation = WindowStartupLocation.CenterScreen;

        FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft; FontFamily = Ui.Font; FontSize = 16;
        try { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://oasis-play/Setup/oasis-play.png"))); } catch { }
        catalog = (JsonArray)JsonNode.Parse(Asset("catalog.json"))!["emulators"]!;
        if (Lang.En) UseEnglish(catalog);   // each "<field>_en" of the catalog takes the place of its Arabic "<field>"
        Hardware.Scan();
        if (settings) LoadCurrent();
        OasisTheme(this);

        // the night oasis behind every page (the day one: the desert in the sun), and a layer over it so the text reads well
        Background = new LinearGradientBrush { StartPoint = Rel(0, 0), EndPoint = Rel(0, 1), GradientStops = { new GradientStop(Color.Parse(Ui.C("#0B1428")), 0), new GradientStop(Color.Parse(Ui.C("#081022")), 1) } };
        try { Background = new ImageBrush(Pic(Ui.Day ? "background-day.jpg" : "background-desert.jpg")) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Bottom }; } catch { }
        var dock = new DockPanel { Background = new LinearGradientBrush { StartPoint = Rel(0, 0), EndPoint = Rel(0, 1), GradientStops = { new GradientStop(Color.Parse(Ui.C("#99081022")), 0), new GradientStop(Color.Parse(Ui.C("#B3081022")), 0.55), new GradientStop(Color.Parse(Ui.C("#E60C1830")), 1) } } };
        // top: "step 2 of 7 · <title>" and a line of segments, one per step
        var head = new StackPanel { Margin = new Thickness(28, 18, 28, 4) }; DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
        stepText = Text(head, "", 14, Sand, true, "0,0,0,6");
        steps = new UniformGrid { Rows = 1, Height = 6 }; head.Children.Add(steps);
        var bar = new DockPanel { Margin = new Thickness(28, 10, 28, 18) }; DockPanel.SetDock(bar, Dock.Bottom); dock.Children.Add(bar);
        next = Btn(Tr("التالي", "Next"), main: true); next.Width = 170; next.FontSize = 18; DockPanel.SetDock(next, Lang.En ? Dock.Right : Dock.Left); bar.Children.Add(next);
        back = Btn(Tr("رجوع", "Back")); back.Width = 120; back.HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right; bar.Children.Add(back);
        PadNav.Back = back;   // (○ / B on a controller presses it)
        // from the games screen: "Close" next to "Back to games" closes Settings and the games stay closed (Players.SettingsFromGames reads the mark)
        quit = Btn(Tr("اقفل", "Close")); quit.Width = 140; quit.IsVisible = false;
        if (FromGames)
        {
            DockPanel.SetDock(back, Lang.En ? Dock.Left : Dock.Right); quit.HorizontalAlignment = back.HorizontalAlignment; quit.Margin = Lang.En ? new Thickness(12, 0, 0, 0) : new Thickness(0, 0, 12, 0); quit.IsVisible = true; bar.Children.Add(quit);
            quit.Click += (_, _) => { try { File.WriteAllText(Players.StayClosedFile, ""); } catch { } Close(); };
        }
        // Arabic reads from right to left: "Next" / "Save the changes" on the left, "Back" / "Close" on the right, as set above
        // (the window's right-to-left flow had mirrored them back); English: the other way round. As on Windows
        if (!Lang.En) bar.FlowDirection = FlowDirection.LeftToRight;
        var line = new Border { Height = 1, Background = Dim, Margin = new Thickness(28, 0) }; DockPanel.SetDock(line, Dock.Bottom); dock.Children.Add(line);
        sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 10, 0) }; dock.Children.Add(sv);
        Content = dock;

        BuildFirstPages();
        if (!settings) BuildHandheld();   // the first install on a handheld or a laptop: its own step after "Your PC" (SettingsHub.cs)
        // the first install: 5 steps (welcome, where, systems, saves, install); the controller page stays in Settings, and "Your PC",
        // the handheld page and the extras come only with "I want to choose myself" on the systems page (BuildPages)
        pages = settings ? new() { pWelcome, pPad, pWhere, pPc, pSys, pSaves, pExtras, pEnd } : new() { pWelcome, pWhere, pSys, pSaves, pEnd };
        back.Click += (_, _) => { if (hub) { Guard(HubBack); return; } if (at > 0) { at--; ShowPage(); } };   // Settings: back to the list or the home page (SettingsHub.cs)
        next.Click += async (_, _) => { if (hub) { await GuardAsync(SaveFromHub); return; } await Next(); };   // Settings: "Save the changes" from any section
        if (settings) BuildHub();   // Settings: a home page with 8 sections; the first install stays step by step
        if (hub) ShowHome(); else ShowPage();
        TestHooks();
    }

    // ================= look: buttons, boxes and choices in the Oasis colors (the Fluent theme underneath)
    public static void OasisTheme(Window w)
    {
        var acc = Color.Parse(Ui.C("#5FE0D2"));
        foreach (var k in new[] { "SystemAccentColor", "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3", "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3" }) w.Resources[k] = acc;
        foreach (var k in new[] { "CheckBoxCheckGlyphForegroundChecked", "CheckBoxCheckGlyphForegroundCheckedPointerOver", "CheckBoxCheckGlyphForegroundCheckedPressed" }) w.Resources[k] = Dark;
        // the round choices and the ticks in teal too (the Fluent theme draws them with its own blue otherwise)
        foreach (var st in new[] { "", "PointerOver", "Pressed" })
        {
            w.Resources["RadioButtonOuterEllipseCheckedStroke" + st] = Accent; w.Resources["RadioButtonOuterEllipseCheckedFill" + st] = Accent; w.Resources["RadioButtonCheckGlyphFill" + st] = Dark;
            w.Resources["CheckBoxCheckBackgroundFillChecked" + st] = Accent; w.Resources["CheckBoxCheckBackgroundStrokeChecked" + st] = Accent;
        }
        foreach (var s in new[] { "", "PointerOver", "Focused" }) { w.Resources["TextControlBackground" + s] = Box; w.Resources["TextControlForeground" + s] = White; w.Resources["TextControlBorderBrush" + s] = s == "Focused" ? Accent : BtnLine; }
        w.Resources["TextControlBackgroundDisabled"] = Box; w.Resources["TextControlForegroundDisabled"] = Gray;
        w.Resources["ToolTipBackground"] = Box; w.Resources["ToolTipForeground"] = White;
        foreach (var state in new[] { "", ":pointerover", ":pressed", ":disabled" })
            foreach (var main in new[] { false, true })
            {
                var st = new Style(x => { var b = x.OfType<Button>(); b = main ? b.Class("main") : b.Not(y => y.Class("main")).Not(y => y.Class("link")); if (state != "") b = b.Class(state); return b.Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"); });
                st.Setters.Add(new Setter(ContentPresenter.BackgroundProperty, main ? Accent : BtnBg));
                st.Setters.Add(new Setter(ContentPresenter.BorderBrushProperty, main ? Ui.B("#8AEBE0") : BtnLine));
                st.Setters.Add(new Setter(ContentPresenter.ForegroundProperty, main ? Dark : White));
                w.Styles.Add(st);
            }
        // a "link" button: underlined words with no box, still reached with Tab, the arrows and the controller (a frame when it has the focus)
        foreach (var state in new[] { "", ":pointerover", ":pressed", ":focus-visible" })
        {
            var st = new Style(x => { var b = x.OfType<Button>().Class("link"); if (state != "") b = b.Class(state); return b.Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"); });
            st.Setters.Add(new Setter(ContentPresenter.BackgroundProperty, Brushes.Transparent));
            st.Setters.Add(new Setter(ContentPresenter.BorderBrushProperty, state == ":focus-visible" ? White : Brushes.Transparent));
            w.Styles.Add(st);
        }
        w.Styles.Add(new Style(x => x.OfType<Button>().Class(":pointerover")) { Setters = { new Setter(OpacityProperty, 0.85) } });
        w.Styles.Add(new Style(x => x.OfType<Button>().Class(":disabled")) { Setters = { new Setter(OpacityProperty, 0.35) } });
        w.Styles.Add(new Style(x => x.OfType<RadioButton>()) { Setters = { new Setter(MarginProperty, new Thickness(0, 4)), new Setter(VerticalContentAlignmentProperty, VerticalAlignment.Center), new Setter(ForegroundProperty, White) } });
        w.Styles.Add(new Style(x => x.OfType<CheckBox>()) { Setters = { new Setter(VerticalContentAlignmentProperty, VerticalAlignment.Center), new Setter(ForegroundProperty, White) } });
    }

    internal static void UseEnglish(JsonNode? n)
    {
        if (n is JsonArray a) foreach (var x in a) UseEnglish(x);
        else if (n is JsonObject o) foreach (var (k, v) in o.ToList()) { if (k.EndsWith("_en")) o[k[..^3]] = v?.DeepClone(); else UseEnglish(v); }
    }
    // the language: عربي / English. The window opens again in the one picked; Settings keeps it for this PC right away (<root>/Tools/language.txt)
    Control LangRow()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = T("0,14,0,0"), Spacing = 8 };
        row.Children.Add(new TextBlock { Text = "اللغة · Language", Foreground = Gray, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, Margin = T("0,0,4,0") });
        foreach (var (code, name) in new[] { ("ar", "عربي"), ("en", "English") })
        {
            var b = Btn(name, main: code == Lang.Code); b.Width = 110; row.Children.Add(b);
            if (code != Lang.Code) b.Click += (_, _) =>
            {
                if (settings) { Lang.Save(Paths.Root, code); KeepUnlocked(); }   // the same person: no code again, the window where this one was
                var psi = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
                var a = App.Args.ToList(); int i = a.IndexOf("--lang"); if (i >= 0) a.RemoveRange(i, Math.Min(2, a.Count - i));
                a.Remove("--lang-switch");
                foreach (var x in a.Concat(new[] { "--lang", code })) psi.ArgumentList.Add(x);
                try { System.Diagnostics.Process.Start(psi); Close(); } catch (Exception e) { Ui.Log("language: " + e.Message); }
            };
        }
        if (!settings)
        {
            var two = new StackPanel(); two.Children.Add(row); two.Children.Add(LookRow());
            // (the light look: a joke, his own words; never soften it)
            if (Ui.Day) Text(two, Tr("😄 عزيزي مستخدم Oasis Play، إن استخدامك للوضع الفاتح دليل على إنك شخص معتوه ونظرك مفقّعك. ننصحك باستخدام الوضع الداكن.", "😄 Dear Oasis Play user: using the light mode is proof that you are a lunatic whose eyes are fried. We recommend the dark mode."), 14, Amber, false, "0,10,0,0");
            return two;
        }
        // Ramadan's look (Season.cs): on by itself in the month of Ramadan; this switches it off (Tools/season.json). The box shows only in that month (a surprise)
        if (!Season.RamadanMonth()) return row;
        var both = new StackPanel(); both.Children.Add(row);
        var ram = new CheckBox { Foreground = White, Margin = T("0,14,0,0"), IsChecked = Season.RamadanOn(), Content = Tr("زينة رمضان في شهر رمضان (هلال وفوانيس على شاشة الألعاب)", "Ramadan decorations in the month of Ramadan (a crescent and lanterns on the games screen)") };
        ram.IsCheckedChanged += (_, _) => { try { Season.SetRamadanOn(ram.IsChecked == true); } catch (Exception x) { Ui.Log("season: " + x.Message); } };
        both.Children.Add(ram);
        return both;
    }

    // the setup's look: night or day (☀/🌙). The window opens again in the one picked, on the same page, and it is kept for next time
    Control LookRow()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = T("0,10,0,0"), Spacing = 8 };
        row.Children.Add(new TextBlock { Text = Tr("الشكل", "Look"), Foreground = Gray, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, Margin = T("0,0,4,0"), MinWidth = 104 });
        foreach (var (look, icon, name) in new[] { ("night", 0xf186, Tr("داكن", "Dark")), ("day", 0xf185, Tr("فاتح", "Light")) })
        {
            bool on = (look == "day") == Ui.Day;
            var b = Btn("", main: on); b.MinWidth = 110;
            var c = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
            c.Children.Add(FaIcon(icon, 14, on ? Dark : White)); c.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center });
            if (look == "night") c.Children.Add(new TextBlock { Text = Tr("موصى به", "Recommended"), FontSize = 12, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center });
            b.Content = c; row.Children.Add(b);
            if (!on) b.Click += (_, _) =>
            {
                try { Directory.CreateDirectory(Path.GetDirectoryName(Ui.LookFile)!); File.WriteAllText(Ui.LookFile, look); } catch { }
                var psi = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
                var a = App.Args.ToList(); int i = a.IndexOf("--look"); if (i >= 0) a.RemoveRange(i, Math.Min(2, a.Count - i));
                if (!a.Contains("--lang")) a.AddRange(new[] { "--lang", Lang.Code });
                foreach (var x in a.Concat(new[] { "--look", look })) psi.ArgumentList.Add(x);
                try { System.Diagnostics.Process.Start(psi); Close(); } catch (Exception e) { Ui.Log("look: " + e.Message); }
            };
        }
        return row;
    }

    // ================= small builders (the same ones as Install.ps1)
    static RelativePoint Rel(double x, double y) => new(x, y, RelativeUnit.Relative);
    static Thickness T(string s) { var p = s.Split(',').Select(double.Parse).ToArray(); return p.Length == 1 ? new Thickness(p[0]) : p.Length == 2 ? new Thickness(p[0], p[1]) : new Thickness(p[0], p[1], p[2], p[3]); }
    public static Bitmap Pic(string name) => new(AssetLoader.Open(new Uri($"avares://oasis-play/Setup/pics/{name}")));
    public static bool HasPic(string name) => AssetLoader.Exists(new Uri($"avares://oasis-play/Setup/pics/{name}"));
    static string Asset(string name) { using var r = new StreamReader(AssetLoader.Open(new Uri($"avares://oasis-play/Setup/{name}"))); return r.ReadToEnd(); }
    static StackPanel Page() => new() { Margin = new Thickness(28, 20, 28, 20) };
    /// Settings > Where things go > "The same game from more than one region" (like Windows RegionBox.ps1): one entry, the preferred region first,
    /// or every copy on its own; written at once to Tools/regions.json, the lists made again now (ES-DE closed) or at the next start
    void RegionBox(Panel pw)
    {
        var sp = new StackPanel(); pw.Children.Add(new Border { Background = Box, CornerRadius = new CornerRadius(10), Padding = T("16,12,16,12"), Margin = T("0,12,0,0"), Child = sp });
        Text(sp, Tr("نفس اللعبة من أكثر من منطقة", "The same game from more than one region"), 17, null, true, "0,0,0,4");
        Text(sp, Tr("مثل \"(USA)\" و \"(Europe)\" و \"(Japan)\" في اسم الملف. تطلع لعبة وحدة في القائمة، ولما تشغّلها يسألك أي نسخة.", "Like \"(USA)\", \"(Europe)\" and \"(Japan)\" in the file name. One game shows in the list, and when you play it you are asked which copy."), 13, Gray, false, "0,0,0,4");
        var keys = new[] { "USA", "Europe", "Japan", "all" };
        var names = new[] { Tr("لعبة وحدة، والنسخة الأمريكية أول", "One game, the American copy first"), Tr("لعبة وحدة، والنسخة الأوروبية أول", "One game, the European copy first"), Tr("لعبة وحدة، والنسخة اليابانية أول", "One game, the Japanese copy first"), Tr("كل نسخة تطلع لحالها في القائمة", "Every copy on its own in the list") };
        var (one, prefer) = Regions.Settings();
        var cb = new ComboBox { Width = 380, HorizontalAlignment = HorizontalAlignment.Left, Margin = T("0,6,0,2"), ItemsSource = names, SelectedIndex = Math.Max(0, Array.IndexOf(keys, one ? prefer : "all")) };
        sp.Children.Add(cb);
        var note = Text(sp, "", 13, Gray, false, "0,4,0,0");
        cb.SelectionChanged += (_, _) =>
        {
            var k = keys[Math.Max(0, cb.SelectedIndex)];
            try { if (k == "all") Regions.Save(false, prefer); else { prefer = k; Regions.Save(true, k); } } catch (Exception x) { Ui.Log("regions: " + x.Message); }
            if (Start.EsDeOpen()) { note.Text = Tr("تتغير القائمة أول ما تفتح الألعاب المرة الجاية.", "The list changes the next time the games open."); return; }
            note.Text = Tr("انحفظ. القائمة تتجهز خلال ثواني.", "Saved. The list is ready in a few seconds.");
            Task.Run(() => { try { GameList.Build(Ui.Log); } catch (Exception x) { Ui.Log("regions: " + x.Message); } });
        };
    }
    public static TextBlock Text(Panel? panel, string s, double size = 16, IBrush? brush = null, bool bold = false, string margin = "0,0,0,8")
    {
        var t = new TextBlock { Text = s + L, FontSize = size, Foreground = brush ?? White, TextWrapping = TextWrapping.Wrap, Margin = T(margin), FontWeight = bold ? FontWeight.Bold : FontWeight.Normal };
        panel?.Children.Add(t); return t;
    }
    public static Button Btn(string text, bool main = false, string pad = "14,6")
    {
        var b = new Button { Content = text, Padding = T(pad), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Cursor = new Cursor(StandardCursorType.Hand), HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
        if (main) { b.Classes.Add("main"); b.FontWeight = FontWeight.Bold; }
        return b;
    }
    static Border Card(Control child, string pad = "16,10,16,10", string margin = "0", double radius = 10) => new() { Background = Box, CornerRadius = new CornerRadius(radius), Padding = T(pad), Margin = T(margin), Child = child };
    RadioButton Radio(Panel panel, string group, string text, bool on)
    {
        var r = new RadioButton { GroupName = group, Content = new TextBlock { Text = text + L, TextWrapping = TextWrapping.Wrap }, IsChecked = on, Margin = T("0,2,0,2") };
        panel.Children.Add(r); return r;
    }
    static void OnCheck(ToggleButton t, Action<bool> a) => t.IsCheckedChanged += (_, _) => a(t.IsChecked == true);
    TextBox PathRow(Panel panel, string value)
    {
        var g = new DockPanel { Margin = T("0,0,0,6") };
        var b = Btn(Tr("اختيار…", "Browse…")); b.Width = 110; b.Margin = T("8,0,0,0"); DockPanel.SetDock(b, Dock.Left);
        var tb = new TextBox { Text = value, FlowDirection = FlowDirection.LeftToRight, Padding = T("6,4,6,4") };
        g.Children.Add(b); g.Children.Add(tb); panel.Children.Add(g);
        b.Click += async (_, _) => { var d = await PickFolder(tb.Text); if (d != null) tb.Text = d; };
        return tb;
    }
    async Task<string?> PickFolder(string? start = null)
    {
        IStorageFolder? from = null;
        try { if (!string.IsNullOrEmpty(start) && Directory.Exists(start)) from = await StorageProvider.TryGetFolderFromPathAsync(start); } catch { }
        if (Walking) return null;   // (the settings test: a picker is "cancelled")
        if (await PadNav.NoPicker(this)) return null;
        var r = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false, SuggestedStartLocation = from });
        return r.Count > 0 ? r[0].TryGetLocalPath() : null;
    }
    // a choice group with a preview picture beside it (installer/pics, made by make-pics.ps1): the picture follows the choice
    (StackPanel opts, Image img) PicRow(Panel panel)
    {
        var row = new DockPanel { Margin = T("0,0,0,4") }; panel.Children.Add(row);
        var img = new Image { Width = 288, Height = 162, Margin = T("16,2,0,0"), FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Top };
        DockPanel.SetDock(img, Dock.Right); row.Children.Add(img);
        var opts = new StackPanel(); row.Children.Add(opts); return (opts, img);
    }
    static void SetPic(Image img, string name) { if (HasPic(name + ".png")) img.Source = Pic(name + ".png"); }
    public static Image PadPic(string name, double size) { var i = new Image { Width = size, Height = size, Margin = T("3,0,3,0"), VerticalAlignment = VerticalAlignment.Center }; try { i.Source = Pic($"pads/{name}.png"); } catch { } return i; }
    // buttons as pictures, joined by "+", left to right like on the pad
    public static StackPanel Buttons(string set, string[] names, double size)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center };
        for (int k = 0; k < names.Length; k++)
        {
            if (k > 0) row.Children.Add(new TextBlock { Text = "+", Foreground = Gray, FontSize = 18, VerticalAlignment = VerticalAlignment.Center, Margin = T("2,0,2,0") });
            row.Children.Add(PadPic($"{set}/{names[k]}", size));
        }
        return row;
    }
    /// the same look in another window (its buttons, boxes and colors)
    public static void Look(Window from, Window to) => OasisTheme(to);
    public async Task<bool> Msg(string text, string title = "Setup", bool yesNo = false)
    {
        var d = new Window { Title = title, Width = 480, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, FontSize = 16, Background = Ui.B("#0E1A30") };
        var sp = new StackPanel { Margin = T("22,18,22,18") }; d.Content = sp;
        Text(sp, text, 16, White, false, "0,0,0,14");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; sp.Children.Add(row);
        bool ok = false;
        var yes = Btn(yesNo ? Tr("نعم", "Yes") : Tr("تمام", "OK"), main: true); yes.Width = 110; yes.Click += (_, _) => { ok = true; d.Close(); }; row.Children.Add(yes);
        if (yesNo) { var no = Btn(Tr("لا", "No")); no.Width = 110; no.Click += (_, _) => d.Close(); row.Children.Add(no); }
        OasisTheme(d);
        await d.ShowDialog(this); return ok;
    }
    static void OpenUrl(string u) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("xdg-open", u) { UseShellExecute = false }); } catch { } }

    // ================= the pages before the systems: welcome, controller, where, your PC, saves, extras
    StackPanel Step(string title, string? sub)
    {
        var p = Page(); titles[p] = title; Text(p, title, 26, White, true, "0,0,0,4"); if (sub != null) Text(p, sub, 15, Gray, false, "0,0,0,14"); return p;
    }

    void BuildFirstPages()
    {
        // ----- welcome
        var p1 = Page(); titles[p1] = Tr("أهلاً", "Welcome"); pWelcome = p1;
        // (at most about a quarter of the window: on a scaled screen it had taken the whole page)
        try { var banner = new Image { Source = Pic(Ui.Day ? "header.jpg" : "header-night.jpg"), Stretch = Stretch.Uniform, FlowDirection = FlowDirection.LeftToRight, Margin = T("0,0,0,14") }; p1.Children.Add(banner); SizeChanged += (_, e) => banner.MaxHeight = Math.Max(80, e.NewSize.Height * 0.26); } catch { }
        Text(p1, settings ? Tr("إعدادات Oasis Play", "Oasis Play Settings") : Tr("أهلاً بك", "Welcome"), 28, White, true, "0,0,0,4");
        Text(p1, settings ? Tr("غيّر اللي تبيه واضغط \"حفظ\" في الصفحة الأخيرة. الأجهزة الجديدة تنزل محاكياتها، والباقي يبقى زي ما هو.", "Change what you like and press \"Save\" on the last page. New systems get their emulators; everything else stays as it is.") : Tr("نثبّت لك واجهة الألعاب، والمحاكيات من مصادرها الرسمية، وإعداداتنا، والقائمة داخل اللعبة. ملفات النظام (BIOS) والألعاب منك.", "We install the games screen, the emulators from their official sources, our settings and the in-game menu. The BIOS files and the games are yours."), 15, Gray);
        if (settings)
        {
            // (the button "Open ES-DE with full control" is gone: ES-DE is not used since 0.23, the game browser opens the games)
            // "Remove Oasis Play": at the bottom of the home page (Setup/Uninstall.cs asks first: the program only, or everything); only a PC installed from a release
            if (Uninstall.Offered)
            {
                var un = Btn("", pad: "10,4,10,4"); un.Content = new TextBlock { Text = Tr("احذف Oasis Play من الجهاز", "Remove Oasis Play from this PC"), Foreground = Ui.B("#F87171") }; un.Margin = T("0,6,0,0");   // (red text: the theme sets a button's own Foreground)
                p1.Children.Add(un); unBtn = un;
                un.Click += (_, _) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "uninstall" } }); } catch (Exception x) { Ui.Log("uninstall: " + x.Message); } Close(); };
            }
        }
        else Text(p1, Tr("أربع خطوات قصيرة: وين تثبّت وين ألعابك، والأجهزة اللي عندك ألعابها، ومكان ملفات حفظك، وبعدها التثبيت. كل شي مضبوط لجهازك من البداية، وتقدر ترجع لأي خطوة. تاخذ تقريباً 5 دقايق.", "Four short steps: where to install and where your games are, the systems you have games for, where your saves are kept, then the install. Everything is set for your PC from the start, and you can go back to any step. It takes about 5 minutes."), 15, White, false, "0,10,0,0");
        langRowCtl = LangRow(); p1.Children.Add(langRowCtl);

        // ----- controller: how each one opens our menu, and the shortcuts (pictures: Kenney Input Prompts, CC0)
        var pp = Step(Tr("يد التحكم", "Controller"), Tr("كل الأيادي تشتغل، والأزرار في قوائمنا تطلع بشكل يد التحكم اللي عندك.", "Every controller works, and the buttons in our menus look like yours.")); pPad = pp;
        // the button that opens our menu in a game (<root>/Tools/menu-button.json, the same file as on Windows): Home (recommended) or L3+R3 held.
        // The touchpad and Share open it too, and a pad with no Home uses L3+R3. In Steam's Game Mode the Home (Steam) button is Steam's own.
        Text(pp, Tr("زر القائمة داخل اللعبة", "The in-game menu button"), 18, White, true, "0,8,0,2");
        Text(pp, Tr("وش الزر اللي يفتح القائمة داخل اللعبة؟ فيها حفظ الحالة، وأكواد الغش، وإعدادات اللعبة، وإغلاق اللعبة.", "Which button opens the menu in a game? It has save state, cheats, game settings and close the game."), 14, Gray, false, "0,0,0,8");
        string savedMb = MenuButtonSaved();
        bool steamMode = Pads.SteamGameMode, sticksNow = savedMb == "sticks" || (steamMode && savedMb != "startselect"), homeNow = savedMb == "home" && !steamMode;
        var mb = new UniformGrid { Columns = 3 }; pp.Children.Add(mb);
        var homeIcons = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center };
        homeIcons.Children.Add(PadPic("ps5/home", 56)); homeIcons.Children.Add(new TextBlock { Text = "/", Foreground = Gray, FontSize = 22, VerticalAlignment = VerticalAlignment.Center, Margin = T("6,0,6,0") }); homeIcons.Children.Add(PadPic("xbox/home", 56));
        var homeCard = menuHome = MenuCard(mb, homeIcons, Tr("زر الهوم", "The Home button"),
            steamMode ? Tr("في وضع الألعاب حق Steam، هالزر لـ Steam نفسه.", "In Steam's Game Mode this button is Steam's own.")
                      : Tr("الزر اللي في نص اليد (PS أو Xbox). ولا لعبة تستخدمه، بس Steam يفتح معه إذا كان مفتوح، إلا لو خلّيته لـ Oasis Play بس في «اضبط اليد والاختصارات».", "The button in the middle of the controller (PS or Xbox). No game uses it, but Steam opens with it while it runs, unless you keep it for Oasis Play in \"Set up the controller\"."),
            homeNow, !steamMode);
        menuSticks = MenuCard(mb, Buttons("ps5", new[] { "l3", "r3" }, 56), "L3 + R3",
            Tr("اضغط العصاتين لتحت مع بعض، وثبّتهم شوي. ضغطة سريعة تبقى للعبة.", "Press both sticks in together and hold them a moment. A quick press stays the game's."), sticksNow, true);
        menuSS = MenuCard(mb, Buttons("ps5", new[] { "select", "options" }, 56), "Select + Start", Tr("اضغطهم مع بعض ضغطة سريعة. تثبيتهم ثانية يقفل اللعبة. بعض الألعاب القديمة تستخدمهم.", "Press them together quickly. Holding them a second closes the game. Some old games use them."), savedMb == "startselect", true);
        Text(pp, steamMode ? Tr("وضع الألعاب حق Steam: القائمة تنفتح بـ L3 + R3، والتاتش باد في بلايستيشن يفتحها بعد.", "Steam's Game Mode: L3 + R3 opens the menu, and so does the touchpad on PlayStation.")
                           : Tr("التاتش باد في بلايستيشن وزر Share في Xbox Series يفتحون القائمة بعد. واليد اللي ما فيها زر هوم تفتحها بـ L3 + R3، ومثلها الأجهزة المحمولة زي ROG Ally. ونشيل الزر اللي تختاره من إعدادات المحاكيات عشان ما يسوي شي ثاني داخل اللعبة. ما تدري وش تختار؟ «اضبط اليد والاختصارات» يحط «موصى به» على الأنسب ليدك.",
                                "The touchpad on PlayStation and Share on Xbox Series open it too, and a controller with no Home button uses L3 + R3, like handhelds such as the ROG Ally. The button you pick is taken out of the emulators' settings so it does nothing else in a game. Not sure? \"Set up the controller\" marks the best one for your controller as recommended."), 13, Gray, false, "5,8,5,0");
        var tryBtn = Btn(Tr("جرّب يد التحكم", "Try your controller")); tryBtn.Width = 170; tryBtn.Margin = T("5,14,5,0"); tryBtn.HorizontalAlignment = HorizontalAlignment.Right; tryBtn.FontSize = 16; pp.Children.Add(tryBtn);
        tryBtn.Click += async (_, _) => await new PadTest(this).ShowDialog(this);
        // "Set up the controller": the controller check (PadCheck.cs, the same page as at the first start) in its own program: the menu
        // button picked and every shortcut tried; then the cards above show what was picked
        var padCheckBtn = Btn(Tr("اضبط اليد والاختصارات", "Set up the controller")); padCheckBtn.Width = 230; padCheckBtn.Margin = T("5,8,5,0"); padCheckBtn.HorizontalAlignment = HorizontalAlignment.Right; padCheckBtn.FontSize = 16; pp.Children.Add(padCheckBtn);
        padCheckBtn.Click += async (_, _) =>
        {
            PadNav.Hold = true;   // (the check reads the controllers itself)
            try { await Task.Run(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "padcheck" } })?.WaitForExit()); }
            catch (Exception x) { Ui.Log("pad check: " + x.Message); }
            PadNav.Hold = false;
            if (menuSticks != null && !Pads.SteamGameMode) { var now = MenuButtonSaved(); menuSticks.IsChecked = now == "sticks"; homeCard.IsChecked = now == "home"; menuSS!.IsChecked = now == "startselect"; }
        };
        // "The controller and Steam" (SteamHelp.cs): what Steam does to the controller, with pictures; only where Steam is on this PC
        if (SteamHelp.SteamHere)
        {
            var steamHelpBtn = Btn(Tr("يد التحكم وSteam", "The controller and Steam")); steamHelpBtn.Width = 230; steamHelpBtn.Margin = T("5,8,5,0"); steamHelpBtn.HorizontalAlignment = HorizontalAlignment.Right; steamHelpBtn.FontSize = 16; pp.Children.Add(steamHelpBtn);
            steamHelpBtn.Click += async (_, _) => await new SteamHelp(false).ShowDialog(this);
        }
        Text(pp, Tr("الاختصارات", "Shortcuts"), 18, White, true, "0,22,0,2");
        Text(pp, Tr("بيد اللاعب الأول بس، وتشتغل في كل الأيادي: الأزرار الأولى لبلايستيشن، والثانية لـ Xbox وباقي الأيادي.", "Player 1's controller only, and they work on every controller: the first buttons are PlayStation, the second Xbox and the rest."), 14, Gray, false, "0,0,0,8");
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*") }; pp.Children.Add(Card(grid, "16,10,16,10", "0", 12));
        var sc = new (string[] b, string what)[] { (new[] { "select", "r1" }, Tr("حفظ الحالة", "Save state")), (new[] { "select", "l1" }, Tr("تحميل الحالة", "Load state")), (new[] { "select", "r2" }, Tr("تسريع اللعبة (طول ما أنت ضاغط)", "Fast forward (while held)")), (new[] { "select", "options" }, Tr("قفل اللعبة (ثبّتهم ثانية)", "Close the game (hold them a second)")) };
        for (int i = 0; i < sc.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var w = Text(null, sc[i].what, 15, White, false, "0,6,24,6"); w.VerticalAlignment = VerticalAlignment.Center; Grid.SetRow(w, i); grid.Children.Add(w);
            var bp = Buttons("ps5", sc[i].b, 32); bp.Margin = T("0,4,18,4"); Grid.SetRow(bp, i); Grid.SetColumn(bp, 1); grid.Children.Add(bp);
            var bx = Buttons("xbox", sc[i].b, 32); bx.Margin = T("0,4,0,4"); bx.HorizontalAlignment = HorizontalAlignment.Left; Grid.SetRow(bx, i); Grid.SetColumn(bx, 2); grid.Children.Add(bx);
        }
        // the in-game menu's look (MenuLooks.cs): the person picks the one they like; kept in <config>/menu-look.txt when the changes are saved
        Text(pp, Tr("شكل القائمة وأنت تلعب", "The in-game menu's look"), 18, White, true, "0,22,0,2");
        Text(pp, Tr("نفس الخيارات في كل الأشكال، بس ترتيبها يختلف. اختار اللي يعجبك، وتقدر تغيّره بأي وقت.", "The same choices in every look, laid out differently. Pick the one you like; you can change it any time."), 14, Gray, false, "0,0,0,6");
        menuLook = new ComboBox { Width = 380, HorizontalAlignment = HorizontalAlignment.Left,   // (the page flows right to left in Arabic: "Left" is the start side)
            ItemsSource = MenuWindow.LookNames.Select(n => Tr(n.ar, n.en)).ToList(), SelectedIndex = Math.Max(0, Array.IndexOf(MenuWindow.Looks, MenuWindow.LookSaved)) };
        pp.Children.Add(menuLook);

        // ----- where
        var pw = settings ? Step(Tr("المجلدات", "Folders"), Tr("مكان البرنامج، ومجلد ألعابك، ومجلد ملفات النظام (BIOS).", "Where the program is, your games folder and your BIOS folder.")) : Step(Tr("وين تثبّت؟", "Where to install?"), Tr("مكان البرنامج ومحاكياته، ومكان ألعابك.", "Where the program and its emulators go, and where your games are.")); pWhere = pw;
        var defRoot = settings ? Paths.Root : Path.Combine(Home, "Emulation");
        // the first install: three numbered parts, the way the user picked them (2026-12-07): 1 the program, 2 your games (what was used
        // before, EmuDeck / RetroDECK / ES-DE, is read here: kept where it is, copied or moved, GamesFrom.cs), 3 BIOS and saves
        Text(pw, settings ? Tr("مكان التثبيت", "Install location") : Tr("١. البرنامج والمحاكيات", "1. The program and emulators"), 18, White, true, "0,6,0,4");
        rootBox = PathRow(pw, defRoot); if (settings) ((Control)rootBox.Parent!).IsEnabled = false;   // an installed PC stays where it is
        if (settings) Text(pw, Tr("يحتاج حسب الأجهزة اللي تختارها: من 1 إلى 15 جيجا تقريباً (بدون الألعاب).", "Needs about 1 to 15 GB depending on the systems you choose (games not included)."), 14, Gray);
        spaceText = Text(pw, "", 14, Green);
        ShowSpace(); rootBox.TextChanged += (_, _) => ShowSpace();
        Text(pw, settings ? Tr("مجلد الألعاب", "Games folder") : Tr("٢. ألعابك", "2. Your games"), 18, White, true, "0,16,0,4");
        foundPanel = new StackPanel(); foundCard = Card(foundPanel, "14,10,14,12", "0,2,0,8"); foundCard.IsVisible = false; pw.Children.Add(foundCard);
        fromOpts = new StackPanel { IsVisible = false }; pw.Children.Add(fromOpts);
        destLabel = Text(pw, Tr("وين المجلد الجديد؟", "Where should the new folder be?"), 15, White, true, "0,8,0,4"); destLabel.IsVisible = false;
        var gamesNow = settings && File.Exists(Path.Combine(defRoot, "Tools", "games-folder.txt")) ? File.ReadAllText(Path.Combine(defRoot, "Tools", "games-folder.txt")).Trim()   // a link per system (the person's own folders)
            : settings && new FileInfo(Path.Combine(defRoot, "Games")).LinkTarget is { } lt ? lt : Path.Combine(defRoot, "Games");
        gamesBox = PathRow(pw, gamesNow);
        // the program on this drive, the games on another one: a second drive with more free space (an SD card, another disk) takes
        // the games from the start; one button puts them back with the program (and the other way round)
        if (!settings)
        {
            var other = new DockPanel { Margin = T("0,4,0,4"), IsVisible = false }; pw.Children.Add(other); otherRow = other;
            var swap = Btn("", pad: "12,4,12,4"); DockPanel.SetDock(swap, Lang.En ? Dock.Right : Dock.Left); other.Children.Add(swap);
            var otherText = new TextBlock { FontSize = 14, Foreground = Green, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = T("0,0,10,0") }; other.Children.Add(otherText);
            string? swapTo = null;
            void ShowOther()
            {
                var r = rootBox.Text?.Trim().TrimEnd('/') ?? ""; var g = gamesBox.Text?.Trim().TrimEnd('/') ?? ""; var d = OtherDrive(r);
                var withProgram = Path.Combine(r, "Games"); var onOther = d != null ? Path.Combine(d.Value.path, "Games") : null;
                other.IsVisible = d != null && (g == withProgram || g == onOther) && !(fromCur != null && fromKind == "keep"); if (!other.IsVisible) return;   // (a folder of their own: nothing to say)
                if (g == onOther) { otherText.Text = Tr($"الألعاب على قرص ثاني فيه مساحة أكثر ({d!.Value.freeGb} جيجا فاضية)، والبرنامج على هالقرص.", $"The games go on another drive with more room ({d!.Value.freeGb} GB free), and the program on this one.") + L; swap.Content = Tr("خل الألعاب مع البرنامج", "Keep the games with the program"); swapTo = withProgram; }
                else { otherText.Text = Tr($"فيه قرص ثاني فيه مساحة أكثر ({d!.Value.freeGb} جيجا فاضية). الأحسن تحط الألعاب فيه.", $"Another drive has more room ({d!.Value.freeGb} GB free). Games are better there.") + L; swap.Content = Tr("حط الألعاب هناك", "Put the games there"); swapTo = onOther; }
            }
            swap.Click += (_, _) => { if (swapTo != null) gamesBox.Text = swapTo; };
            if (OtherDrive(defRoot) is { } od && gamesBox.Text?.TrimEnd('/') == Path.Combine(defRoot, "Games")) gamesBox.Text = Path.Combine(od.path, "Games");
            rootBox.TextChanged += (_, _) => ShowOther(); gamesBox.TextChanged += (_, _) => ShowOther(); ShowOther();
        }
        // the games folder follows the install folder while it is still the one suggested (<install>/Games): the install moved to an
        // SD card that already had the games in <install>/Games while the games folder stayed at the old place
        var lastRoot = rootBox.Text?.Trim() ?? "";
        rootBox.TextChanged += (_, _) => { var nr = rootBox.Text?.Trim() ?? "";
            if (!settings && nr != "" && lastRoot != "" && (gamesBox.Text?.Trim().TrimEnd('/') ?? "") == Path.Combine(lastRoot, "Games").TrimEnd('/')) gamesBox.Text = Path.Combine(nr, "Games");
            if (nr != "") lastRoot = nr; };   // (an emptied box while typing a new one: keeps following)
        gamesNote = Text(pw, Tr("داخله مجلد لكل جهاز (برنامج التثبيت يسوي الناقص، وأسماءها في الصفحة الجاية).", "It holds a folder for each system (the setup makes the missing ones; their names are on the next page)."), 14, Gray);
        // Settings: the games of a program used before (GamesFrom.cs): where they come from, and the way back after a copy or a move
        if (settings && GamesFrom.Read(Paths.Root) is { } gf && gf.Source != "")
        {
            var gp = new StackPanel(); pw.Children.Add(Card(gp, "14,10,14,12", "0,6,0,8"));
            Text(gp, Tr($"ألعابك من {gf.Name}", $"Your games from {gf.Name}") + L, 16, White, true, "0,0,0,2");
            Text(gp, gf.Kind switch
            {
                "copy" => Tr($"انتسخت من مجلد {gf.Name}{L} لمجلد الألعاب ({gf.Items.Count}). الأصل باقي عنده.", $"Copied from {gf.Name}'s folder into the games folder ({gf.Items.Count}). The originals are still there."),
                "move" => Tr($"انتقلت من مجلد {gf.Name}{L} لمجلد الألعاب ({gf.Items.Count}). {gf.Name}{L} ما يلقاها هناك.", $"Moved from {gf.Name}'s folder into the games folder ({gf.Items.Count}). {gf.Name} doesn't find them there."),
                _ => Tr($"تنقرا من مجلد {gf.Name}{L} بدون نسخ.", $"Read from {gf.Name}'s folder, nothing copied."),
            } + L, 14, Gray, false, "0,0,0,2");
            gp.Children.Add(new TextBlock { Text = gf.Source, FontSize = 12, Foreground = Gray, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });
            if (gf.Kind is "copy" or "move")
            {
                var back = Btn(gf.Kind == "move" ? Tr($"رجّع الألعاب لمجلد {gf.Name}", $"Put the games back in {gf.Name}'s folder") : Tr($"ارجع لمجلد {gf.Name}", $"Go back to {gf.Name}'s folder"), pad: "12,4,12,4");
                back.Margin = T("0,8,0,0"); back.HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right; gp.Children.Add(back);
                back.Click += async (_, _) =>
                {
                    var q = gf.Kind == "move"
                        ? Tr($"كل لعبة ترجع لمكانها في مجلد {gf.Name}{L}، والألعاب تنقرا من هناك مثل قبل.\n\nتكمّل؟", $"Every game goes back to its place in {gf.Name}'s folder, and the games are read from there as before.\n\nGo on?")
                        : Tr($"الألعاب ترجع تنقرا من مجلد {gf.Name}{L}، والنسخ اللي في مجلد الألعاب تروح لسلة المحذوفات (الأصل باقي).\n\nتكمّل؟", $"The games are read from {gf.Name}'s folder again, and the copies in the games folder go to the trash (the originals stay).\n\nGo on?");
                    if (!await Msg(q, Tr("الرجوع", "Going back"), yesNo: true)) return;
                    fromKind = "revert-" + gf.Kind; fromPath = gf.Source; fromName = gf.Name; gamesBox.Text = gf.Source;
                    await GuardAsync(SaveFromHub);   // (the same save as "Save the changes": the games folder is linked again)
                };
            }
        }
        if (settings) Text(pw, Tr("ملاحظة: لو جنب اللعبة نسخة اسمها \"<اسم اللعبة> - AR\" تنحسب نسخة مترجمة، و \"<اسم اللعبة> - Mod\" نسخة معدّلة. ما تطلع لعبة ثانية في القائمة: الغلاف يكتب عليه \"مترجمة\" أو \"معدّلة\"، ولما تشغّلها يسألك أي نسخة.", "Note: a copy next to a game named \"<game name> - AR\" counts as a translated copy, and \"<game name> - Mod\" as a modded copy. It does not show up as another game in the list: the cover says \"Translated\" or \"Modded\", and when you play it you are asked which version."), 14, Gray);
        if (settings) RegionBox(pw);   // the same game from more than one region: one entry, which region first (Regions.cs)
        if (settings) Text(pw, Tr("دليل اللعبة: حط ملف PDF جنب اللعبة وبنفس اسمها، ويطلع \"دليل اللعبة\" في قائمة اللعبة وأنت تلعب.", "Game manual: put a PDF next to the game with the same name (like \"Super Mario World (USA).pdf\"), and \"Game Manual\" shows in the in-game menu."), 14, Gray, false, "0,12,0,8");   // (Manual.cs)
        // the games folder as the person keeps it (GameDetect): each folder with its system (a list to correct it), the loose games (a button sorts them),
        // and the systems page ticks what was found; their folders stay as they are (Installer: a link per system)
        gameScanPanel = new StackPanel(); gameScanBox = new Border { Background = Box, CornerRadius = new CornerRadius(8), Padding = T("14,10,14,10"), Margin = T("0,6,0,4"), Child = gameScanPanel, IsVisible = false }; pw.Children.Add(gameScanBox);
        var gameTimer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };   // (typed paths: read once the typing stops)
        gameTimer.Tick += (_, _) => { gameTimer.Stop(); ShowGameScan(); };
        gamesBox.TextChanged += (_, _) => { gameTimer.Stop(); gameTimer.Start(); };
        fromLinks = new WrapPanel { Margin = T("0,4,0,0") }; if (!settings) pw.Children.Add(fromLinks);
        biosTitle = Text(pw, settings ? Tr("مجلد ملفات النظام (BIOS) ونظام الجهاز والمفاتيح (اختياري)", "BIOS, firmware and keys folder (optional)") : Tr("٣. ملفات النظام (BIOS) (اختياري)", "3. BIOS (optional)"), 18, White, true, "0,16,0,4");
        fromChecks = new StackPanel { IsVisible = false, Margin = T("0,0,0,4") }; pw.Children.Add(fromChecks);
        biosBox = PathRow(pw, "");
        biosHelp = Text(pw, Tr("اختار المجلد اللي فيه ملفاتك، ويدوّر فيه كله (حتى المجلدات اللي داخله) على اللي تحتاجه المحاكيات. تقدر تخليه فاضي وتحط الملفات بعدين من الإعدادات.", "Choose the folder with your files, and it looks through all of it (folders inside too) for what the emulators need. You can leave it empty and add the files later in Settings."), 14, Gray);
        biosText = Text(pw, "", 14, Green);
        fromNote = Text(pw, Tr("تقدر ترجع عن هذا الاختيار بعدين من الإعدادات، قسم المجلدات.", "You can undo this choice later in Settings, Folders."), 13, Gray, false, "0,12,0,0"); fromNote.IsVisible = false;
        biosTimer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };   // (typed paths: looked at once the typing stops)
        biosTimer.Tick += (_, _) => { biosTimer.Stop(); ScanBios(); };
        biosBox.TextChanged += (_, _) => { biosTimer.Stop(); biosTimer.Start(); };
        if (!settings) FindBefore();

        // ----- your PC
        var pc = Step(Tr("جهازك", "Your PC"), Tr("الإعدادات تتضبط حسب جهازك. تقدر تخليها علينا أو تختار بنفسك.", "The settings are set for your PC. Leave it to us or choose yourself.")); pPc = pc;
        Text(pc, Tr("اللي لقيته في جهازك", "What I found in your PC"), 18, White, true, "0,6,0,4");
        var auto = Hardware.Auto;
        var hw = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = T("0,2,0,8") };
        var res = new Dictionary<string, string> { ["high"] = Tr("4K تقريباً", "About 4K"), ["desktop"] = "1440p", ["mid"] = Tr("1440p، والأجهزة الثقيلة على 1080p", "1440p, heavy systems at 1080p"), ["handheld"] = Hardware.Handheld ? Tr("1080p (جهاز محمول)", "1080p (handheld)") : "1080p", ["small"] = Tr("720p إلى 900p (على قد شاشة الجهاز)", "720p to 900p (to fit the screen)") };
        var hwRows = new[] { (Tr("المعالج", "Processor"), Hardware.Cpu), (Tr("كرت الشاشة", "Graphics card"), Hardware.Gpu == "" ? Tr("ما عرفته", "Not known") : Hardware.Gpu), (Tr("الرام", "Memory"), Tr($"{Hardware.RamGb} جيجا", $"{Hardware.RamGb} GB")) }.ToList();
        if (Hardware.Handheld) hwRows.Add((Tr("الشاشة", "Screen"), $"{Hardware.ScreenW}{L}×{L}{Hardware.ScreenH}" + (Hardware.HandheldName != "" ? " · " + Hardware.HandheldName : "")));   // a handheld: the screen the resolution is chosen for
        hwRows.Add((Tr("الدقة المقترحة", "Suggested resolution"), res[auto]));
        for (int i = 0; i < hwRows.Count; i++)
        {
            hw.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int c = 0; c < 2; c++) { var t = new TextBlock { Text = (c == 0 ? hwRows[i].Item1 : hwRows[i].Item2) + L, FontSize = 15, Margin = T("0,1,16,1"), Foreground = c == 0 ? Gray : White, TextWrapping = TextWrapping.Wrap }; Grid.SetRow(t, i); Grid.SetColumn(t, c); hw.Children.Add(t); }
        }
        pc.Children.Add(Card(hw, "16,10,16,10", "0,4,0,14"));
        modeRec = Radio(pc, "mode", Tr("موصى به: أفضل إعدادات لجهازك تلقائياً، بدون أسئلة", "Recommended: the best settings for your PC, automatically, no questions"), !curCustom);
        modeCus = Radio(pc, "mode", Tr("مخصص: تختار بنفسك الدقة وشكل الصورة (16:9، سكان لاين، نسبة العرض)", "Custom: choose the resolution and the picture yourself (16:9, scanlines, aspect ratio)"), curCustom);
        profPanel = new StackPanel { Margin = T("26,4,0,0"), IsVisible = curCustom }; pc.Children.Add(profPanel);
        Text(profPanel, Tr("مستوى الإعدادات:", "Settings level:"), 14, Gray);
        foreach (var (k, l1, l2) in new[] {
            ("high", Tr("قوي جداً: 4K تقريباً في كل الأجهزة", "Very strong: about 4K on every system"), "RTX 4070 Ti · RTX 5070 · RTX 4080 · RTX 5080 · RX 7900 · RX 9070"),
            ("desktop", Tr("قوي: 1440p في كل الأجهزة", "Strong: 1440p on every system"), "RTX 3060 Ti · RTX 3070 · RTX 3080 · RTX 4060 Ti · RTX 4070 · RX 6700 XT · RX 7800 XT"),
            ("mid", Tr("متوسط: 1440p، والأجهزة الثقيلة على 1080p", "Medium: 1440p, heavy systems at 1080p"), "GTX 1660 · RTX 2060 · RTX 3050 · RTX 3060 · RTX 4060 · RX 6600 · Arc A750"),
            ("handheld", Tr("خفيف أو محمول: 1080p، والأداء أولاً", "Light or handheld: 1080p, performance first"), Tr("كروت قديمة، كرت المعالج، ROG Ally وأمثاله", "Older cards, built-in graphics, ROG Ally and the like")),
            ("small", Tr("محمول بشاشة صغيرة: 720p إلى 900p، والأداء أولاً", "Small-screen handheld: 720p to 900p, performance first"), Tr("Steam Deck وROG Xbox Ally وLegion Go S وأمثالهم", "Steam Deck, ROG Xbox Ally, Legion Go S and the like")) })
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = l1 + (k == auto ? Tr("   ← المناسب لجهازك", "   ← right for your PC") : "") + R, Foreground = k == auto ? Sand : White });
            var t2 = new TextBlock { Text = l2, FontSize = 12, Foreground = Gray, TextWrapping = TextWrapping.Wrap };
            if (k is not ("handheld" or "small") && !Lang.En) { t2.FlowDirection = FlowDirection.LeftToRight; t2.HorizontalAlignment = HorizontalAlignment.Right; }
            sp.Children.Add(t2);
            var r = new RadioButton { GroupName = "profile", Content = sp, IsChecked = k == (curProfile != "" ? curProfile : auto), Margin = T("0,4,0,6"), VerticalContentAlignment = VerticalAlignment.Top };
            profPanel.Children.Add(r); profRadios[k] = r;
        }
        OnCheck(modeCus, on => profPanel.IsVisible = on);
        // V-Sync in every emulator (emu-settings.json "_vsync", the guard): on unless turned off here
        vsyncBox = new CheckBox { Content = Tr("منع تقطيع الصورة (V-Sync)", "No torn picture (V-Sync)"), IsChecked = curVsync, FontSize = 16, Margin = T("0,16,0,2") }; pc.Children.Add(vsyncBox);
        Text(pc, Tr("يمنع الخط اللي يقطع الصورة وسط اللعبة. وفك الفريمات (التسريع) يظل يسرّع اللعبة وهو شغّال. لو جهازك ضعيف وحسّيت اللعبة ثقيلة، جرّب تطفيه.", "Stops a line cutting across the picture mid-game. Frame Unlock (fast forward) still speeds the game up with it on. If your PC is weak and a game feels slow, try turning it off."), 14, Gray, false, "28,0,0,6");
        // a screen above 120 Hz that is not a whole multiple of 60 (144, 165...) without VRR on: 60 fps games stutter a little with V-Sync
        var hzNote = Text(pc, "", 14, Amber, false, "28,0,0,6"); hzNote.IsVisible = false;
        Task.Run(Handheld.MainScreen).ContinueWith(t => Dispatcher.UIThread.Post(() =>
        {
            var (hz, vrr) = t.Result; int m = hz % 60;
            if (hz <= 121 || m <= 1 || m >= 59 || vrr is "automatic" or "always") return;
            hzNote.Text = (vrr == "incapable"
                ? Tr($"ملاحظة: شاشتك {hz} هرتز وما فيها خاصية Adaptive Sync. ممكن تحس بتقطّع خفيف في حركة الألعاب، وأكثر شي في RetroArch. الحل: خلّ الشاشة على 120 هرتز من إعدادات النظام › الشاشة.",
                     $"Note: your screen runs at {hz} Hz without VRR (Adaptive Sync). Games can stutter a little, RetroArch the most. To fix it, set the screen to 120 Hz in System Settings › Display.")
                : vrr == "never"
                ? Tr($"ملاحظة: شاشتك {hz} هرتز وخاصية Adaptive Sync فيها مطفية. ممكن تحس بتقطّع خفيف في حركة الألعاب، وأكثر شي في RetroArch. الحل: شغّل Adaptive Sync من إعدادات النظام › الشاشة، أو خلّ الشاشة على 120 هرتز من نفس المكان.",
                     $"Note: your screen runs at {hz} Hz and VRR (Adaptive Sync) is off. Games can stutter a little, RetroArch the most. To fix it, turn Adaptive Sync on in System Settings › Display, or set the screen to 120 Hz there.")
                : Tr($"ملاحظة: شاشتك {hz} هرتز. إذا خاصية Adaptive Sync مطفية، ممكن تحس بتقطّع خفيف في حركة الألعاب، وأكثر شي في RetroArch. الحل: شغّلها من إعدادات النظام › الشاشة، أو خلّ الشاشة على 120 هرتز من نفس المكان.",
                     $"Note: your screen runs at {hz} Hz. Without VRR (Adaptive Sync) on, games can stutter a little, RetroArch the most. To fix it, turn it on in System Settings › Display, or set the screen to 120 Hz there.")) + L;
            hzNote.IsVisible = true;
        }));

        // ----- systems
        BuildSystems();
        BuildLook();

        // ----- saves (Linux: on this PC, or a copy to a server / network folder; OneDrive and Google Drive have no Linux app of their own)
        var ps = Step(Tr("ملفات الحفظ", "Saves"), settings ? Tr("حالة ملفات حفظك، ووين تنحفظ، واسترجاع ملف حفظ قديم.", "How your saves are, where they are kept, and bringing an old one back.") : Tr("اختار مكان ملفات حفظك. وتحت: ملفات الحفظ اللي عندك من محاكيات قبل.", "Choose where your saves are kept. Below: the saves you have from emulators before.")); pSaves = ps;
        var (curSaves, curSaveFolder) = settings ? SaveBackup.Config() : ("None", "");
        if (curSaves is not ("Folder" or "None" or "OneDrive" or "GoogleDrive" or "Dropbox")) curSaves = "None";
        // the state box (Settings: at the top, under the title; the setup: under the choice): a headline that says it all, the steps under it
        var checkPanel = new StackPanel();
        var checkCard = new Border { Background = Box, CornerRadius = new CornerRadius(10), Padding = T("16,12,16,12"), Margin = T("0,12,0,0"), BorderThickness = new Thickness(1), BorderBrush = Ui.B("#2A4470"), Child = checkPanel };
        if (settings) { ps.Children.Add(checkCard); Text(ps, Tr("مكان ملفات حفظك", "Where your saves are kept"), 18, White, true, "0,20,0,6"); }
        // (each Arabic choice starts with Arabic words: a line that started with "OneDrive" read in a muddled order)
        foreach (var (k, t) in new[] { ("None", Tr("على هالجهاز بس", "On this PC only")), ("OneDrive", Tr("حسابك في OneDrive: نفس ملفات الحفظ في كل أجهزتك، ترتفع بعد كل لعبة وتنزل لما تفتح البرنامج", "Your OneDrive: the same saves on all your PCs, uploaded after each game and downloaded when you open Oasis Play")), ("GoogleDrive", Tr("حسابك في Google Drive: نفس الفكرة", "Your Google Drive: the same idea")), ("Dropbox", Tr("حسابك في Dropbox: نفس الفكرة", "Your Dropbox: the same idea")), ("Folder", Tr("سيرفر أو مجلد في الشبكة، مثل Unraid: نسخة احتياطية بعد كل لعبة، وملفات الحفظ تبقى على الجهاز", "A server or network folder (like Unraid): a backup after each game, and the saves stay on the PC")) })
        { var r = Radio(ps, "saves", t, k == curSaves); saveRadios[k] = r; }
        // the choice as clicked: when a radio turns on, the one before is still on for a moment (it turns off after)
        var saveKind = curSaves;
        saveBox = PathRow(ps, curSaveFolder != "" ? curSaveFolder : "/mnt/backup"); ((Control)saveBox.Parent!).IsVisible = curSaves == "Folder";
        OnCheck(saveRadios["Folder"], on => ((Control)saveBox.Parent!).IsVisible = on);
        // the checks: does the saves' place really work, step by step, each failing step with a button that fixes it; each step shows as it
        // is done (a cloud takes half a minute or more), and Settings opens on the last result (Tools/save-check-last.json) while it checks
        // again. Next waits while one fails or they are still running (the setup)
        if (!settings) ps.Children.Add(checkCard);
        var checkBtn = Btn(Tr("افحص الحين", "Check now"), pad: "12,5,12,5"); checkBtn.Margin = T("0,10,0,0"); checkBtn.HorizontalAlignment = HorizontalAlignment.Left;
        int round = 0;
        string lastFile = System.IO.Path.Combine(Paths.Root, "Tools", "save-check-last.json");
        void Draw(List<SaveBackup.Check> steps, string? doing, bool running, string kind, DateTime? cachedAt)
        {
            checkPanel.Children.Clear();
            var name = kind switch { "OneDrive" => "OneDrive", "GoogleDrive" => "Google Drive", "Dropbox" => "Dropbox", _ => Tr("السيرفر", "the server") };
            bool bad = steps.Any(c => c.Ok == false), notes = steps.Any(c => c.Ok == null), busy = running && cachedAt == null;
            // the headline: what the person wants to know, in one line (icon: done / needs you / working / a note)
            (int icon, IBrush fg, string head) h = busy && !bad ? (0xf254, White, Tr("جاري فحص ملفات حفظك…", "Checking your saves…"))
                : bad ? (0xf071, Amber, Tr("ملفات حفظك تحتاج منك شي", "Your saves need something from you"))
                : kind == "None" ? (0xf05a, Gray, Tr("ملفات حفظك على هالجهاز بس", "Your saves are on this PC only"))
                : notes ? (0xf05a, White, Tr("باقي خطوة: اضغط «احفظ التغييرات» تحت", "One step left: press \"Save the changes\" below"))
                : settings ? (0xf00c, Green, Tr($"ملفات حفظك في أمان على {name}", $"Your saves are safe on {name}"))
                : (0xf00c, Green, Tr($"جاهز: ملفات حفظك بتكون على {name}", $"Ready: your saves will be kept on {name}"));
            var hr = new DockPanel { Margin = T("0,0,0,6") }; var hi = FaIcon(h.icon, 20, h.fg); hi.Margin = T("0,3,10,0"); hi.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(hi, Dock.Left); hr.Children.Add(hi);
            hr.Children.Add(new TextBlock { Text = h.head + L, FontSize = 19, FontWeight = FontWeight.Bold, Foreground = h.fg, TextWrapping = TextWrapping.Wrap }); checkPanel.Children.Add(hr);
            if (running && cachedAt is { } at)   // the last result shown while the new one comes
            {
                int ago = (int)(DateTime.Now - at).TotalMinutes;
                var when = ago < 1 ? Tr("قبل شوي", "just now") : ago < 60 ? Tr($"قبل {ago} دقيقة", $"{ago} min ago") : at.ToString("d/M h:mm", System.Globalization.CultureInfo.InvariantCulture);
                Text(checkPanel, Tr($"هذي نتيجة آخر فحص ({when})، وأفحص من جديد الحين…", $"This is the last check ({when}); checking again now…"), 13, Gray, false, "0,0,0,6");
            }
            var rows = steps.Select(c => (c, isDoing: false)).ToList();
            if (doing != null && cachedAt == null) rows.Add((new SaveBackup.Check(null, doing), true));   // the step being done now
            foreach (var (c, isDoing) in rows)
            {
                var row = new DockPanel { Margin = T("0,2,0,2") }; checkPanel.Children.Add(row);
                if (c.Fix != null && !running)
                {
                    var fb = Btn(c.FixLabel ?? Tr("صلّحه", "Fix it"), pad: "10,3,10,3"); fb.Margin = T("10,0,0,0"); fb.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(fb, Dock.Right); row.Children.Add(fb);
                    var fix = c.Fix; fb.Click += async (_, _) => { fb.IsEnabled = false; fb.Content = "…"; try { await fix(); } catch (Exception x) { Ui.Log("saves fix: " + x.Message); } ShowSaveChecks(); };
                }
                var ic = FaIcon(isDoing ? 0xf254 : c.Ok == true ? 0xf00c : c.Ok == false ? 0xf071 : 0xf05a, 13, isDoing ? White : c.Ok == true ? Green : c.Ok == false ? Amber : Gray);
                ic.Margin = T("0,3,8,0"); ic.VerticalAlignment = VerticalAlignment.Top; ic.Width = 18; DockPanel.SetDock(ic, Dock.Left); row.Children.Add(ic);
                row.Children.Add(new TextBlock { Text = c.Text + (isDoing ? "…" : "") + L, FontSize = 14, Foreground = isDoing ? White : c.Ok == false ? Amber : Gray, TextWrapping = TextWrapping.Wrap });
                if (c.Path != null) { var pt = Text(checkPanel, c.Path, 13, Gray, false, "26,0,0,2"); pt.FlowDirection = FlowDirection.LeftToRight; pt.HorizontalAlignment = HorizontalAlignment.Left; }   // a path on its own line, left to right
            }
            if (checkBtn.Parent is Panel old) old.Children.Remove(checkBtn); checkPanel.Children.Add(checkBtn);   // "Check now" in the box, under the steps
        }
        ShowSaveChecks = async () =>
        {
            var kind = saveKind; var folder = saveBox.Text?.Trim() ?? ""; int me = ++round;
            Cloud.Base = rootBox.Text?.Trim() is { Length: > 0 } rb ? rb : null;   // the setup: the sign-in goes into the chosen install folder
            // Settings: the last result for this same choice, at once
            List<SaveBackup.Check>? cached = null; DateTime? cachedAt = null;
            if (settings) try
                {
                    var o = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(lastFile))!;
                    if ((string?)o["kind"] == kind && (kind != "Folder" || (string?)o["folder"] == folder))
                    { cached = o["steps"]!.AsArray().Select(s => new SaveBackup.Check((bool?)s!["ok"], (string?)s["text"] ?? "", (string?)s["path"])).ToList(); cachedAt = DateTime.Parse((string)o["time"]!, System.Globalization.CultureInfo.InvariantCulture); }
                }
                catch { }
            saveChecksRunning = true; checkBtn.IsEnabled = false;
            if (cached != null) Draw(cached, null, true, kind, cachedAt); else Draw(new(), Tr("جاري الفحص", "Checking"), true, kind, null);
            // each step as it is done (when no last result is shown instead)
            void Progress(List<SaveBackup.Check> sofar, string? doing) => Dispatcher.UIThread.Post(() => { if (me == round && saveChecksRunning && cached == null) Draw(sofar, doing, true, kind, null); });
            var list = await Task.Run(() => SaveBackup.Checks(kind, folder, settings, Progress));
            if (me != round) return;   // another choice was made meanwhile
            saveChecks = list; saveChecksRunning = false; checkBtn.IsEnabled = true;
            Draw(list, null, false, kind, null);
            if (settings) try
                {
                    var steps = new System.Text.Json.Nodes.JsonArray(); foreach (var c in list) steps.Add(new System.Text.Json.Nodes.JsonObject { ["ok"] = c.Ok, ["text"] = c.Text, ["path"] = c.Path });
                    File.WriteAllText(lastFile, new System.Text.Json.Nodes.JsonObject { ["kind"] = kind, ["folder"] = folder, ["time"] = DateTime.Now.ToString("o"), ["steps"] = steps }.ToJsonString());
                }
                catch { }
        };
        checkBtn.Click += (_, _) => ShowSaveChecks();
        foreach (var (k, r) in saveRadios) OnCheck(r, on => { if (on) { saveKind = k; ShowSaveChecks(); } });
        saveBox.LostFocus += (_, _) => ShowSaveChecks();
        ShowSaveChecks();
        BuildImport(ps);
        if (settings)   // restore an older save: the dated copies made after each game (<root>/Backups/Saves)
        {
            // (a box like the others on the page: its title, one line, its button)
            var rsPanel = new StackPanel(); ps.Children.Add(new Border { Background = Box, CornerRadius = new CornerRadius(10), Padding = T("16,12,16,12"), Margin = T("0,18,0,0"), BorderThickness = new Thickness(1), BorderBrush = Ui.B("#2A4470"), Child = rsPanel });
            Text(rsPanel, Tr("استرجاع ملف حفظ قديم", "Restore an old save"), 16, White, true, "0,0,0,4");
            Text(rsPanel, Tr("بعد كل لعبة تنحفظ نسخة من ملفات حفظها بالتاريخ، آخر 10 نسخ لكل لعبة. لو ملف حفظ خرب أو انمسح، ترجّعه من هنا.", "After each game a dated copy of its saves is kept, the last 10 per game. If a save breaks or gets deleted, bring it back from here."), 14, Gray);
            var rs = Btn(Tr("استرجاع ملف حفظ", "Restore a save"), pad: "12,5,12,5"); rs.HorizontalAlignment = HorizontalAlignment.Left; rs.Margin = T("0,10,0,0"); rsPanel.Children.Add(rs);
            rs.Click += async (_, _) => await SaveBackup.ShowRestore(this);
        }

        // ----- extras
        var pe = Step(Tr("إضافات", "Extras"), settings ? Tr("كلها اختيارية.", "All optional.") : Tr("كلها اختيارية، وتقدر تغيّرها بعدين من أيقونة Oasis Play - Settings", "All optional, and you can change them later from the Oasis Play - Settings icon")); pExtras = pe;
        fpsBox = new CheckBox { Content = Tr("عداد الفريمات فوق اللعبة (تقدر تطفيه وتشغّله من القائمة داخل اللعبة)", "Frame counter over the game (you can turn it off and on from the in-game menu)"), IsChecked = curFps, Margin = T("0,0,0,6") }; pe.Children.Add(fpsBox);
        mediaBox = new CheckBox { Content = Tr("تنزيل الأغلفة والصور ومعلومات الألعاب من الإنترنت (موصى به)", "Download covers, pictures and game info from the internet (recommended)"), IsChecked = !settings }; pe.Children.Add(mediaBox);
        Text(pe, Tr("الإنجازات: RetroAchievements", "Achievements: RetroAchievements"), 18, White, true, "0,18,0,4");
        var (raBox, raImg) = PicRow(pe); SetPic(raImg, "ra");
        Text(raBox, Tr("إنجازات مثل تروفيز البلايستيشن، بس للألعاب القديمة: تطلع لك وأنت تلعب. تحتاج حساب مجاني من RetroAchievements (اختياري).", "Achievements like PlayStation trophies, but for the old games: they pop up while you play. Needs a free RetroAchievements account (optional)."), 14, Gray);
        var link = new TextBlock { Text = Tr("ما عندك حساب؟ سجّل مجاناً من هنا", "No account? Sign up for free here") + R, Foreground = Accent, TextDecorations = TextDecorations.Underline, Cursor = new Cursor(StandardCursorType.Hand), Margin = T("0,0,0,8") };
        link.PointerPressed += (_, _) => OpenUrl("https://retroachievements.org/createaccount.php"); raBox.Children.Add(link);
        // a first install: the sign-in the person had in RetroArch before (EmuDeck's, RetroDECK's: Migrate.RaLogin) is kept, not asked again
        // (Linux shares RetroArch's settings with EmuDeck: an empty box would sign it out there too)
        string raFrom = "";
        if (!settings && curRaUser == "" && Migrate.RaLogin() is { } rl) { curRaUser = rl.user; raToken = rl.token; raFrom = rl.from; }
        raOn = new CheckBox { Content = Tr("شغّل الإنجازات", "Turn on achievements"), IsChecked = curRaUser != "" }; raBox.Children.Add(raOn);
        var raPanel = new StackPanel { Margin = T("0,8,0,0"), IsVisible = curRaUser != "" }; raBox.Children.Add(raPanel);
        if (raFrom != "") Text(raPanel, Tr($"لقينا حسابك في {raFrom}، ويبقى مسجّل هنا بعد. ما تحتاج كلمة المرور.", $"We found your account in {raFrom}: it stays signed in here too. No password needed.") + R, 14, Accent, false, "0,0,0,8");
        Text(raPanel, Tr("اسم المستخدم", "Username"), 14, Gray, false, "0,0,0,2");
        raUser = new TextBox { FlowDirection = FlowDirection.LeftToRight, Width = 260, HorizontalAlignment = HorizontalAlignment.Left, Text = curRaUser }; raPanel.Children.Add(raUser);
        Text(raPanel, curRaUser != "" ? Tr("كلمة المرور (اتركها فاضية لو ما تبي تغيّر الحساب)", "Password (leave it empty if you don't want to change the account)") : Tr("كلمة المرور", "Password"), 14, Gray, false, "0,6,0,2");
        raPass = new TextBox { FlowDirection = FlowDirection.LeftToRight, Width = 260, HorizontalAlignment = HorizontalAlignment.Left, PasswordChar = '•' }; raPanel.Children.Add(raPass);
        OnCheck(raOn, on => raPanel.IsVisible = on);
        // Steam: add "Oasis Play" to the library with its pictures (only when Steam is here)
        steamHere = new[] { ".steam/steam", ".local/share/Steam", ".var/app/com.valvesoftware.Steam/.local/share/Steam" }.Any(d => Directory.Exists(Path.Combine(Home, d)));
        steamBox = new CheckBox { Content = new TextBlock { Text = Tr("أضف Oasis Play لمكتبة Steam بصوره، عشان تشغّله من Steam أو Big Picture أو وضع اللعب (Game Mode). وقت الإضافة يتقفل Steam ويرجع يفتح لحاله، وينطفي Steam Input لـ Oasis Play بس عشان يدك تشتغل مثل ما هي (ما عدا الأجهزة المحمولة).", "Add Oasis Play to the Steam library with its pictures, to start it from Steam, Big Picture or Game Mode. Steam closes and opens again by itself while it is added, and Steam Input is turned off for Oasis Play only, so your controller works as it is (not on handhelds).") + L, TextWrapping = TextWrapping.Wrap }, Margin = T("0,14,0,0") };
        if (steamHere) pe.Children.Add(steamBox);

        // ----- install
        var pz = Page(); titles[pz] = settings ? Tr("الحفظ", "Save") : Tr("التثبيت", "Install"); pEnd = pz;
        endTitle = Text(pz, settings ? Tr("جاهز للحفظ", "Ready to save") : Tr("جاهز للتثبيت", "Ready to install"), 26, White, true, "0,0,0,6");
        var sumPanel = new StackPanel(); pz.Children.Add(Card(sumPanel, "18,12,18,12", "0,8,0,0"));
        summary = Text(sumPanel, "", 15, White, false, "0"); summary.LineHeight = 26;
        biosPicks.Add(BiosPick(sumPanel));
        // (the controller page is not a step of the first install any more: the one thing to know, here)
        if (!settings) Text(pz, Tr("يد التحكم: أول ما تفتح Oasis Play تجرّب يدك وتختار الزر اللي يفتح قائمة اللعب (حفظ، أكواد غش، إعدادات اللعبة، قفل). تقدر تغيّره بعدين من الإعدادات، قسم اللعب." + R, "Your controller: the first time you open Oasis Play you try your controller and pick the button that opens the game menu (save, cheats, game settings, close). Change it later in Settings, Playing.") + L, 14, Gray, false, "0,12,0,0");
        status = Text(pz, "", 18, White, true, "0,14,0,4");
        // how far the install is: each of the steps fills its part; inside a long step (downloads) the bar keeps creeping on, never past the step's end
        barRow = new DockPanel { Margin = T("0,2,0,10"), IsVisible = false }; pz.Children.Add(barRow);
        barPct = new TextBlock { Foreground = White, FontSize = 15, FontWeight = FontWeight.Bold, Width = 52, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(barPct, Dock.Right); barRow.Children.Add(barPct);
        instBar = new ProgressBar { Height = 14, MinHeight = 14, Minimum = 0, Maximum = 100, Foreground = Accent, Background = Box, VerticalAlignment = VerticalAlignment.Center }; barRow.Children.Add(instBar);
        logBox = new TextBox { Height = 220, IsReadOnly = true, FlowDirection = FlowDirection.LeftToRight, FontSize = 12, Foreground = Gray, IsVisible = false, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap }; pz.Children.Add(logBox);
        emuEnd = new StackPanel { Margin = T("0,12,0,0"), IsVisible = false }; pz.Children.Add(emuEnd);
        // after the first install: the one next thing, adding games, and where
        var agDock = new DockPanel(); addGames = Card(agDock, "16,12,16,12", "0,14,0,0"); addGames.IsVisible = false; pz.Children.Add(addGames);
        agOpen = Btn(Tr("افتح المجلد", "Open the folder"), main: true, pad: "16,6,16,6"); agOpen.Margin = T("12,0,0,0"); agOpen.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(agOpen, Dock.Right); agDock.Children.Add(agOpen);
        agText = new TextBlock { FontSize = 15, Foreground = White, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }; agDock.Children.Add(agText);
        agOpen.Click += (_, _) => { var g = gamesBox.Text?.Trim() ?? ""; if (g == "") return; try { Directory.CreateDirectory(g); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("xdg-open") { UseShellExecute = false, ArgumentList = { g } }); } catch (Exception x) { Ui.Log("open games: " + x.Message); } };
    }

    // another drive for the games: a mounted disk or card (/run/media, /media, /mnt) with more free space than the install folder's,
    // at least 32 GB free (a second folder on the same disk has the same free space: not offered)
    static (string path, long freeGb)? OtherDrive(string root)
    {
        try
        {
            string p = root; while (p != "" && !Directory.Exists(p)) p = Path.GetDirectoryName(p) ?? "";
            if (p == "") return null; p = Paths.Real(p).TrimEnd('/') + "/";
            bool Ok(DriveInfo d) { try { return d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable && d.TotalSize > 32L << 30; } catch { return false; } }
            var all = DriveInfo.GetDrives().Where(Ok).ToList();
            var mine = all.Where(d => d.RootDirectory.FullName == "/" || p.StartsWith(d.RootDirectory.FullName.TrimEnd('/') + "/")).OrderByDescending(d => d.RootDirectory.FullName.Length).FirstOrDefault();
            var cand = all.Where(d => d != mine && System.Text.RegularExpressions.Regex.IsMatch(d.RootDirectory.FullName, "^/(run/media|media|mnt|var/run/media)/")).OrderByDescending(d => d.AvailableFreeSpace).FirstOrDefault();
            if (cand == null || cand.AvailableFreeSpace < 32L << 30 || (mine != null && cand.AvailableFreeSpace <= mine.AvailableFreeSpace)) return null;
            return (cand.RootDirectory.FullName.TrimEnd('/'), cand.AvailableFreeSpace >> 30);
        }
        catch { return null; }
    }

    void ShowSpace()
    {
        try
        {
            var q = rootBox.Text?.Trim() ?? ""; if (!q.StartsWith('/')) { spaceText.Text = Tr("المساحة: اختار مجلد في جهازك", "Space: choose a folder in your PC"); spaceText.Foreground = Amber; return; }
            var d = Paths.Disk(q);   // (the folder may not be made yet: the one above it)
            if (d == null) { spaceText.Text = ""; return; }
            spaceText.Text = Tr($"المساحة الفاضية: {Math.Round(d.AvailableFreeSpace / 1e9 / 1.073741824)} جيجا من أصل {Math.Round(d.TotalSize / 1e9 / 1.073741824)}", $"Free space: {Math.Round(d.AvailableFreeSpace / 1e9 / 1.073741824)} GB of {Math.Round(d.TotalSize / 1e9 / 1.073741824)}") + (settings ? "" : Tr(" · يحتاج من 1 إلى 15 جيجا", " · needs 1 to 15 GB")) + R;
            spaceText.Foreground = d.AvailableFreeSpace < 20L * 1024 * 1024 * 1024 ? Amber : Green;
        }
        catch { spaceText.Text = ""; }
    }

    // ================= systems: one tile per system, grouped by maker; a chosen tile is lit
    IEnumerable<JsonNode> AllSystems => catalog.SelectMany(e => e!["systems"]!.AsArray()).Select(s => s!);
    List<string> Chosen() => AllSystems.Select(s => (string)s["id"]!).Where(id => sysOn.GetValueOrDefault(id)).ToList();
    void BuildSystems()
    {
        var p = Page(); titles[p] = Tr("الأجهزة", "Systems"); pSys = p;
        Text(p, Tr("أجهزتك", "Your systems"), 26, White, true, "0,0,0,4");
        Text(p, settings ? Tr("اضغط على جهاز تضيفه أو تشيله. محاكي الجهاز الجديد ينزل لما تحفظ.", "Press a system to add or remove it. A new system's emulator is downloaded when you save.") : Tr("اختار الأجهزة اللي عندك ألعابها، واللي في مجلد ألعابك مختارة من نفسها. محاكي الجهاز ينزل بس لو اخترته.", "Choose the systems you have games for; the ones in your games folder are chosen already. A system's emulator is only downloaded if you choose it."), 14, Gray, false, "0,0,0,6");
        biosMissText = Text(p, "", 14, Amber, false, "0,0,0,6");   // what is missing for the systems ticked (ShowBiosMissing)
        biosPicks.Add(BiosPick(p));
        var makers = new List<(string, string[])> { (Tr("بلايستيشن", "PlayStation"), new[] { "psx", "ps2", "ps3", "psp" }), (Tr("نينتندو", "Nintendo"), new[] { "nes", "snes", "n64", "gc", "wii", "wiiu", "switch", "switch2", "gb", "gbc", "gba", "nds", "n3ds" }), (Tr("سيجا", "Sega"), new[] { "mastersystem", "gamegear", "genesis", "sega32x", "segacd", "saturn", "dreamcast" }) };
        var known = makers.SelectMany(m => m.Item2).ToHashSet();
        makers.Add((Tr("أجهزة ثانية", "Other systems"), AllSystems.Select(s => (string)s["id"]!).Where(id => !known.Contains(id)).ToArray()));
        foreach (var (mk, ids0) in makers)
        {
            var ids = ids0.Where(id => AllSystems.Any(s => (string)s["id"]! == id)).ToArray(); if (ids.Length == 0) continue;
            Text(p, mk, 17, Sand, true, "0,10,0,6");
            var wrap = new WrapPanel(); p.Children.Add(wrap);
            foreach (var id in ids)
            {
                var s = AllSystems.First(x => (string)x["id"]! == id);
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = (string)s["name"]! + L, FontSize = 15, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = White });
                sp.Children.Add(new TextBlock { Text = "Games/" + (string)s["folder"]!, FontSize = 12, Foreground = Gray, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right });
                // PS3 and Switch lean on the processor: a warning on their tiles when this PC's is weak
                if (Hardware.CpuWeak && id is "ps3" or "switch" or "switch2")
                {
                    sp.Children.Add(new TextBlock { Text = Tr("⚠ يحتاج معالج أقوى", "⚠ Needs a stronger processor"), FontSize = 11, Foreground = Amber, TextTrimming = TextTrimming.CharacterEllipsis });
                    ToolTip.SetTip(sp, Tr($"{s["name"]}: يعتمد على المعالج أكثر من كرت الشاشة، ومعالجك ({Hardware.Cpu}) ممكن ما يلحق. الألعاب الخفيفة تمشي، والثقيلة ممكن تتقطع.", $"{s["name"]}: leans on the processor more than the graphics card, and your processor ({Hardware.Cpu}) may not keep up. Light games run; heavy ones may stutter."));
                }
                var tile = new Border { Width = 176, MinHeight = 62, Margin = T("0,0,10,10"), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2), Padding = T("12,6"), Child = sp, Cursor = new Cursor(StandardCursorType.Hand) };
                sysTiles[id] = tile; SetTile(id, curSystems?.Contains(id) ?? true);
                tile.PointerPressed += (_, _) => SetTile(id, !sysOn[id]); tile.Tag = (Action)(() => SetTile(id, !sysOn[id]));   // (Tag: ✕ / A on a controller, PadNav)
                tile.PointerEntered += (_, _) => tile.Opacity = 0.85; tile.PointerExited += (_, _) => tile.Opacity = 1;
                wrap.Children.Add(tile);
            }
        }
        var allRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = T("0,16,0,0") }; p.Children.Add(allRow);
        if (!settings) { var dc = new StackPanel(); p.Children.Add(Card(dc, "14,10,14,10", "0,14,0,0")); dlText = new TextBlock { FontSize = 14, Foreground = Gray, TextWrapping = TextWrapping.Wrap }; dc.Children.Add(dlText); ShowDownload(); }
        foreach (var (t, v) in new[] { (Tr("اختيار الكل", "Select all"), true), (Tr("إلغاء الكل", "Select none"), false) }) { var b = Btn(t, pad: "10,4,10,4"); b.Margin = T("0,0,10,0"); b.Click += (_, _) => { foreach (var id in sysTiles.Keys.ToList()) SetTile(id, v); }; allRow.Children.Add(b); }
        // the first install: the picture and speed are set for this PC by themselves, said in one line; whoever wants to choose
        // ticks one box and gets the pages for it after this one (the level, the picture, every emulator, the handheld device, the extras)
        if (!settings)
        {
            var cs = new StackPanel(); p.Children.Add(Card(cs, "16,12,16,12", "0,22,0,0"));
            Text(cs, Tr("الصورة والأداء", "Picture and speed"), 17, White, true, "0,0,0,2");
            var res = new Dictionary<string, string> { ["high"] = "4K", ["desktop"] = "1440p", ["mid"] = "1440p", ["handheld"] = "1080p", ["small"] = "720p - 900p" };
            var who = Hardware.Gpu != "" ? Hardware.Gpu : Hardware.Cpu;
            Text(cs, Tr($"تنضبط لحالها على جهازك ({who}{L})، بدقة {res.GetValueOrDefault(Hardware.Auto, "1080p")} تقريباً. أغلب الناس ما يحتاجون يغيّرون شي.", $"Set by themselves for your PC ({who}), at about {res.GetValueOrDefault(Hardware.Auto, "1080p")}. Most people don't need to change anything.") + L, 14, Gray, false, "0,0,0,4");
            var adv = new CheckBox { Content = Tr("أبي أختار بنفسي (للمتقدمين): الدقة وشكل الصورة وكل محاكي والإضافات", "I want to choose myself (advanced): resolution, picture, each emulator and the extras"), IsChecked = modeCus.IsChecked == true, Margin = T("0,4,0,0") };
            cs.Children.Add(adv);
            adv.IsCheckedChanged += (_, _) => { if (adv.IsChecked == true) modeCus.IsChecked = true; else modeRec.IsChecked = true; };
            OnCheck(modeCus, on => { if (adv.IsChecked != on) adv.IsChecked = on; });
        }
    }
    void SetTile(string id, bool on) { sysOn[id] = on; var t = sysTiles[id]; t.Background = on ? TileOn : Box; t.BorderBrush = on ? Accent : Dim; ShowBiosMissing(); ShowDownload(); }
    // how much the emulators of the ticked systems download, and about how long (on about 8 MB a second; RetroArch once for all its systems)
    TextBlock? dlText;
    static readonly Dictionary<string, int> DlMb = new() { ["DuckStation"] = 40, ["PCSX2"] = 50, ["RPCS3"] = 160, ["PPSSPP"] = 60, ["Lichii"] = 90, ["Cemu"] = 50, ["Dolphin"] = 50, ["RA-Nintendo"] = 30, ["RA-Sega"] = 20, ["RA-MSX"] = 5 };
    void ShowDownload()
    {
        if (dlText == null) return;
        var ids = sysOn.Where(k => k.Value).Select(k => k.Key).ToHashSet(); int n = ids.Count;
        if (n == 0) { dlText.Text = Tr("ما اخترت ولا جهاز: ما بننزّل شي.", "No system chosen: nothing is downloaded."); return; }
        var emus = catalog.Where(e => e!["systems"]!.AsArray().Any(s => ids.Contains((string)s!["id"]!))).Select(e => (string)e!["id"]!).ToList();
        int mb = emus.Sum(e => DlMb.TryGetValue(e, out var v) ? v : 60) + (emus.Any(e => e.StartsWith("RA-")) ? 200 : 0);
        string size = mb < 1000 ? Tr($"{mb} ميجا", $"{mb} MB") : Tr($"{Math.Round(mb / 1024.0, 1)} جيجا", $"{Math.Round(mb / 1024.0, 1)} GB");
        int min = Math.Max(1, (int)Math.Ceiling(mb / 8.0 / 60));
        string nA = n switch { 1 => "جهاز واحد", 2 => "جهازين", <= 10 => $"{n} أجهزة", _ => $"{n} جهاز" };
        string mA = min switch { 1 => "دقيقة", 2 => "دقيقتين", <= 10 => $"{min} دقايق", _ => $"{min} دقيقة" };
        dlText.Text = Tr($"⬇ بننزّل محاكيات {nA}: تقريباً {size}، وتاخذ قرابة {mA}. يتغيّر لما تشيل جهاز أو تضيفه.", $"⬇ We will download the emulators for {n} system{(n == 1 ? "" : "s")}: about {size}, around {min} minute{(min == 1 ? "" : "s")}. It changes as you add or remove a system.") + L;
    }

    // ---- the games folder as the person keeps it
    StackPanel gameScanPanel = null!; Border gameScanBox = null!; GameDetect.Result? gameScan; readonly Dictionary<string, string> gameSys = new(); int gameRound;
    // ---- what the person used before (Existing.cs): found by its own settings; one found is used right away (part 2 of the page shows
    // its three choices: keep / copy / move, GamesFrom.cs), several: a button on each; a folder can be picked by hand (another drive)
    async void FindBefore()
    {
        var list = await Task.Run(() => { try { return Existing.Find(); } catch (Exception x) { Ui.Log("found before: " + x.Message); return new List<Found>(); } });
        before0 ??= (rootBox.Text ?? "", gamesBox.Text ?? "", biosBox.Text ?? "");
        // every program found, the one with the most games first and chosen (the list shows them all, to pick another or none)
        foundList = list.OrderByDescending(x => Existing.SystemsWithGames(x.Roms)).ToList(); if (foundList.Count > 0) UseFound(foundList[0]); else ShowFromPage();
        if (App.Args.SkipWhile(a => a != "--from-kind").Skip(1).FirstOrDefault() is { } tk && fromCur != null) SetFromKind(tk);   // test: setup --page 2 --from-kind copy|move
        foundDone = true;
    }
    bool foundDone;   // (the test install, --go, waits for it: a program found moves our folder away from its own)
    (string root, string games, string bios)? before0;   // the boxes as they were before anything was used ("don't use it")
    string fromKind = "", fromPath = "", fromName = "";   // the games of the program used before: keep / copy / move (GamesFrom.cs); Settings: revert-copy / revert-move
    Found? fromCur; List<Found> foundList = new(); bool fromSaves = true; string fromSize = ""; bool fromMovedRoot;
    Border foundCard = null!; StackPanel foundPanel = null!, fromOpts = null!, fromChecks = null!; WrapPanel fromLinks = null!; Control? otherRow;
    TextBlock destLabel = null!, gamesNote = null!, biosTitle = null!, biosHelp = null!, fromNote = null!;
    static bool Inside(string a, string b) { a = a.TrimEnd('/'); b = b.TrimEnd('/'); return a != "" && b != "" && (a == b || a.StartsWith(b + "/")); }

    void UseFound(Found f)
    {
        var r = rootBox.Text?.Trim() ?? "";
        fromMovedRoot = Inside(r, f.Home) || Inside(f.Home, r) || Inside(f.Roms, r);
        if (fromMovedRoot) rootBox.Text = Path.Combine(Home, "OasisPlay");   // our folder apart from theirs (their games and settings stay theirs)
        fromCur = f; fromPath = f.Roms; fromName = f.Name; fromSaves = true; fromSize = "";
        biosBox.Text = f.Bios; SetFromKind("keep");
        Ui.Log($"found before: using {f.Name} ({f.Roms})");
        _ = Task.Run(() => { try { return new DirectoryInfo(f.Roms).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Sum(x => x.Length) / (1L << 30); } catch { return 0L; } })
            .ContinueWith(t => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (fromCur == f && t.Result > 0) { fromSize = Tr($" تحتاج {t.Result} جيجا زيادة.", $" Needs {t.Result} GB more."); ShowFromPage(); } }));
    }
    void SetFromKind(string k)
    {
        if (fromCur == null) return; fromKind = k;
        var r = rootBox.Text?.Trim().TrimEnd('/') ?? "";
        gamesBox.Text = k == "keep" ? fromCur.Roms : Path.Combine(OtherDrive(r)?.path ?? r, "Games");   // (copy / move: on another drive with more room when there is one)
        ShowFromPage(); ShowGameScan();
    }
    void DontUse()
    {
        fromCur = null; fromKind = ""; fromPath = ""; fromName = "";
        if (before0 is { } o) { rootBox.Text = o.root; gamesBox.Text = o.games; biosBox.Text = o.bios; }
        ShowFromPage(); Ui.Log("found before: not used");
    }
    // the page as it is now: part 2 with the program found and its three choices (the games folder only for a copy or a move),
    // part 3 with two ticks (its BIOS, its saves) instead of the BIOS folder box; nothing found: the boxes as before, and one line
    void ShowFromPage()
    {
        var f = fromCur; bool used = f != null, newFolder = used && fromKind is "copy" or "move";
        foundPanel.Children.Clear(); fromOpts.Children.Clear(); fromChecks.Children.Clear(); fromLinks.Children.Clear();
        // part 2: what the search found, every program in a line (the first one chosen; EmuDeck and another one can both be there), and
        // "don't use any" as the last line; the chosen line is lit
        foundCard.IsVisible = foundList.Count > 0;
        if (foundList.Count > 0)
        {
            Text(foundPanel, (foundList.Count == 1 ? Tr("دوّرنا في جهازك ولقينا برنامج ألعاب:", "We searched your PC and found a games program:") : Tr($"دوّرنا في جهازك ولقينا {foundList.Count} برامج ألعاب. اختار اللي تبي ألعابه:", $"We searched your PC and found {foundList.Count} games programs. Pick the one whose games you want:")) + L, 16, White, true, "0,0,0,6");
            string Sys(int n) => n == 1 ? "لجهاز واحد" : n == 2 ? "لجهازين" : n <= 10 ? $"لـ {n} أجهزة" : $"لـ {n} جهاز";
            void Line(Found? x)
            {
                bool on = x == null ? fromCur == null : fromCur != null && fromCur.Roms == x.Roms;
                var body = new StackPanel();
                if (x != null)
                {
                    int n = Existing.SystemsWithGames(x.Roms);
                    body.Children.Add(new TextBlock { Text = x.Name, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = White });
                    body.Children.Add(new TextBlock { Text = (n > 0 ? Tr($"ألعاب {Sys(n)} · ", $"Games for {n} {(n == 1 ? "system" : "systems")} · ") : Tr("ما فيه ألعاب للحين · ", "No games yet · ")) + "‎" + x.Roms + "‎", FontSize = 13, Foreground = Gray, TextWrapping = TextWrapping.Wrap });
                }
                else body.Children.Add(new TextBlock { Text = Tr("لا تستخدم شي منها، ابدأ بمجلد ألعاب جديد", "Don't use any of them, start with a new games folder") + L, FontSize = 14, Foreground = Gray });
                var rb = new RadioButton { GroupName = "fromwhich", IsChecked = on, Content = body, VerticalContentAlignment = VerticalAlignment.Top };
                var card = new Border { CornerRadius = new CornerRadius(8), Padding = T("10,6,10,6"), Margin = T("0,0,0,4"), Background = on ? TileOn : Brushes.Transparent, BorderBrush = on ? Accent : Dim, BorderThickness = new Thickness(on ? 2 : 1), Child = rb, Cursor = new Cursor(StandardCursorType.Hand) };
                void Pick() { if (x == null) { if (fromCur != null) DontUse(); } else if (fromCur == null || fromCur.Roms != x.Roms) UseFound(x); }
                rb.IsCheckedChanged += (_, _) => { if (rb.IsChecked == true) Pick(); };
                card.PointerPressed += (_, _) => Pick();
                foundPanel.Children.Add(card);
            }
            foreach (var x in foundList) Line(x);
            Line(null);
        }
        // what to do with its games: three cards, the chosen one lit
        fromOpts.IsVisible = used;
        if (used)
        {
            Text(fromOpts, Tr("وش نسوي في ألعابه وملفاته؟", "What should we do with its games and files?"), 15, White, true, "0,4,0,4");
            // (the same choice for the games and what goes with them: Wii U updates and DLC, Switch mods; Migrate.cs)
            foreach (var (k, head, sub) in new[] {
                ("keep", Tr("خلها في مكانها", "Keep them where they are"), Tr($"نستخدمها من مجلدات {f!.Name}{L} نفسها: الألعاب وتحديثاتها وإضافاتها والمودات. ما تاخذ مساحة زيادة، و{f.Name}{L} يبقى يلقاها.", $"We use them from {f.Name}'s own folders: the games, their updates, DLC and mods. No extra space, and {f.Name} still finds them.")),
                ("copy", Tr("انسخها لمجلداتنا", "Copy them to our folders"), Tr($"ننسخها لمجلدات Oasis Play بترتيبنا، مجلد لكل جهاز.{fromSize} والأصل يبقى عند {f.Name}{L}.", $"We copy them to Oasis Play's folders, a folder per system.{fromSize} The originals stay with {f.Name}.")),
                ("move", Tr("انقلها لمجلداتنا (قص)", "Move them to our folders (cut)"), Tr($"ننقلها لمجلدات Oasis Play بترتيبنا، بدون مساحة زيادة لو نفس القرص. {f.Name}{L} ما يلقاها بعدها.", $"We move them to Oasis Play's folders, no extra space on the same drive. {f.Name} won't find them after that.")) })
            {
                var on = fromKind == k;
                var head2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                head2.Children.Add(new TextBlock { Text = head + L, FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = White, VerticalAlignment = VerticalAlignment.Center });
                if (k == "keep") head2.Children.Add(new Border { Background = TileOn, CornerRadius = new CornerRadius(6), Padding = T("8,1,8,1"), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = Tr("المستحسن", "Recommended"), FontSize = 12, Foreground = Sand } });
                var body = new StackPanel(); body.Children.Add(head2); body.Children.Add(new TextBlock { Text = sub + L, FontSize = 13, Foreground = Gray, TextWrapping = TextWrapping.Wrap, Margin = T("0,2,0,0") });
                var rb = new RadioButton { GroupName = "fromkind", IsChecked = on, Content = body, VerticalContentAlignment = VerticalAlignment.Top };
                var card = new Border { CornerRadius = new CornerRadius(10), Padding = T("12,8,12,8"), Margin = T("0,0,0,6"), Background = Box, BorderBrush = on ? Accent : Dim, BorderThickness = new Thickness(on ? 2 : 1), Child = rb, Cursor = new Cursor(StandardCursorType.Hand) };
                var kk = k; rb.IsCheckedChanged += (_, _) => { if (rb.IsChecked == true && fromKind != kk) SetFromKind(kk); };
                card.PointerPressed += (_, _) => { if (fromKind != kk) SetFromKind(kk); };
                fromOpts.Children.Add(card);
            }
            // what else comes over, and what does not (and why)
            var what = new StackPanel();
            Text(what, Tr($"ينتقل من {f.Name}{L} بعد:", $"Also coming over from {f.Name}:"), 14, White, true, "0,0,0,2");
            foreach (var w in new[] {
                Tr($"✓ ملفات الحفظ: ننسخها، وتبقى عند {f.Name}{L} بعد (تشوفها في صفحة الحفظ)", $"✓ Saves: copied, and {f.Name} keeps them too (see the Saves page)"),
                Tr("✓ ملفات النظام (BIOS): ننسخها لمجلدنا", "✓ System files (BIOS): copied to our folder"),
                Tr("✓ المفضلة وعدد مرات اللعب", "✓ Favorites and play counts"),
                Tr("✓ حساب الإنجازات لو كان مسجّل فيه", "✓ Your achievements account, if you were signed in"),
                Tr("✓ تحديثات وإضافات Wii U والسويتش، ومودات السويتش: مثل اختيارك فوق", "✓ Wii U and Switch updates and DLC, Switch mods: as you chose above"),
                Tr("✗ الصور والفيديو: ننزّلها من مكتبتنا، بأسماء ووصف بالعربي", "✗ Pictures and videos: we download ours, with Arabic names and descriptions"),
                Tr("✗ إعدادات المحاكيات: نحط إعداداتنا الجاهزة", "✗ Emulator settings: ours are set up for you") })
                Text(what, w + L, 13, Gray, false, "0,1,0,0").TextWrapping = TextWrapping.Wrap;
            // the games it put in Steam one by one start it, not Oasis Play: said, not changed
            var inSteam = f.Kind is "emudeck" or "retrodeck" ? Migrate.SteamGames(f.Home, f.Name) : 0;
            if (inSteam > 0) Text(what, Tr($"✗ الألعاب اللي حطها {f.Name}{L} في Steam ({inSteam}): ما راح تشتغل مع Oasis Play. شغّل ألعابك من Oasis Play نفسه.", $"✗ The games {f.Name} put in Steam ({inSteam}): they won't work with Oasis Play. Start your games from Oasis Play itself.") + L, 13, Gray, false, "0,1,0,0").TextWrapping = TextWrapping.Wrap;
            // Linux: EmuDeck's emulators are the same programs (Flathub and their usual folders): their settings become ours for it too
            if (f.Kind == "emudeck") Text(what, Tr($"تنبيه: نستخدم نفس المحاكيات اللي يستخدمها {f.Name}{L}، فإعداداتها بتتغيّر عنده بعد.", $"Note: we use the same emulators {f.Name} uses, so their settings change there too.") + L, 13, Sand, false, "0,6,0,0").TextWrapping = TextWrapping.Wrap;
            fromOpts.Children.Add(new Border { CornerRadius = new CornerRadius(10), Padding = T("12,8,12,8"), Margin = T("0,2,0,6"), Background = Box, BorderBrush = Dim, BorderThickness = new Thickness(1), Child = what });
        }
        // the games folder: as before when nothing is used; for a copy or a move "where should the new folder be?"; for "keep" not shown
        destLabel.IsVisible = newFolder;
        foreach (var c in new Control?[] { (Control?)gamesBox.Parent, gamesNote }) if (c != null) c.IsVisible = !used || newFolder;
        if (otherRow != null && used && !newFolder) otherRow.IsVisible = false;
        if (used) gameScanBox.IsVisible = false;   // (still read: the systems page ticks what is there)
        // the links under part 2
        // ("don't use any" is the last line of the list above; here only a program the search can't see: another drive, a memory card)
        fromLinks.Children.Add(new TextBlock { Text = (foundList.Count == 0 ? Tr("عندك ألعاب في EmuDeck أو RetroDECK أو ES-DE على قرص ثاني أو بطاقة ذاكرة؟", "Have games in EmuDeck, RetroDECK or ES-DE on another drive or a memory card?") : Tr("فيه برنامج ثاني على قرص ثاني أو بطاقة ذاكرة؟", "Another one on another drive or a memory card?")) + L, FontSize = 14, Foreground = Gray, VerticalAlignment = VerticalAlignment.Center, Margin = T("0,0,10,0") });
        var pick = Btn(Tr("اختار مجلده", "Choose its folder"), pad: "12,4,12,4");
        pick.Click += async (_, _) =>
        {
            var d = await PickFolder(); if (d == null) return;
            var x = Existing.FromFolder(d);
            if (x == null) { await Msg(Tr("ما لقيت ألعاب في هالمجلد. اختار المجلد اللي داخله مجلد roms، أو مجلد الألعاب نفسه.", "No games found in that folder. Choose the folder that has the roms folder in it, or the games folder itself.")); return; }
            Existing.Picked.RemoveAll(q => q.Roms == x.Roms); Existing.Picked.Insert(0, x);
            foundList = foundList.Where(q => q.Roms != x.Roms).Prepend(x).ToList(); UseFound(x);
        };
        fromLinks.Children.Add(pick);
        // part 3: its BIOS and its saves, two ticks; nothing used: the BIOS folder box
        biosTitle.Text = used ? Tr("٣. ملفات النظام (BIOS) وملفات الحفظ", "3. BIOS and saves") : Tr("٣. ملفات النظام (BIOS) (اختياري)", "3. BIOS (optional)");
        fromChecks.IsVisible = used;
        bool biosFromIt = used && f!.Bios != "" && biosBox.Text?.Trim() == f.Bios;
        if (used)
        {
            if (f!.Bios != "")
            {
                var cb = new CheckBox { IsChecked = biosFromIt, Content = Tr($"ملفات النظام (BIOS) من مجلد {f.Name}", $"The BIOS files from {f.Name}'s folder") + L, Margin = T("0,2,0,2") };
                cb.IsCheckedChanged += (_, _) => { biosBox.Text = cb.IsChecked == true ? f.Bios : ""; ShowFromPage(); };
                fromChecks.Children.Add(cb);
            }
            var sv = new CheckBox { IsChecked = fromSaves, Content = Tr($"ملفات حفظ {f.Name} تنتسخ لنا آخر التثبيت", $"{f.Name}'s saves are copied in at the end of the install") + L, Margin = T("0,2,0,2") };
            sv.IsCheckedChanged += (_, _) => fromSaves = sv.IsChecked == true;
            fromChecks.Children.Add(sv);
        }
        foreach (var c in new Control?[] { (Control?)biosBox.Parent, biosHelp }) if (c != null) c.IsVisible = !biosFromIt;
        fromNote.IsVisible = newFolder;
        if (used && fromMovedRoot) fromNote.Text = Tr($"برنامجنا ينثبت في مجلد ثاني ‏(‎{rootBox.Text}‎)‏ عشان ما يتداخل مع مجلد {f!.Name}{L}.", $"Our program goes in another folder ({rootBox.Text}) so it doesn't mix with {f!.Name}'s folder.") + (newFolder ? Tr("\nوتقدر ترجع عن هذا الاختيار بعدين من الإعدادات، قسم المجلدات.", "\nYou can undo this choice later in Settings, Folders.") : "");
        else fromNote.Text = Tr("تقدر ترجع عن هذا الاختيار بعدين من الإعدادات، قسم المجلدات.", "You can undo this choice later in Settings, Folders.");
        if (used && fromMovedRoot) fromNote.IsVisible = true;
    }

    async void ShowGameScan()
    {
        // (copy / move from a program used before: its folder is the one read; the games folder is still empty)
        var dir = (fromKind is "copy" or "move" ? fromPath : gamesBox.Text)?.Trim().TrimEnd('/') ?? ""; int me = ++gameRound; gameScan = null; gameSys.Clear(); gameScanPanel.Children.Clear();
        if (settings || dir == "" || !Directory.Exists(dir) || dir == Paths.Home.TrimEnd('/')) { gameScanBox.IsVisible = false; return; }
        gameScanBox.IsVisible = true; Text(gameScanPanel, Tr("جاري قراءة مجلد ألعابك…", "Reading your games folder…"), 14, Gray);
        var r = await Task.Run(() => GameDetect.Scan(dir)); if (me != gameRound) return;
        gameScan = r; gameScanPanel.Children.Clear();
        // (folders with no game in them are left out: EmuDeck makes one for every system it knows, nearly all of them empty)
        var sysList = AllSystems.ToList(); var found = r.Folders.Where(f => f.How is not ("skip" or "empty") && f.Games > 0).ToList();
        if (found.Count == 0 && r.Loose.Count == 0) { Text(gameScanPanel, Tr("المجلد فاضي: برنامج التثبيت يسوي فيه مجلد لكل جهاز تختاره.", "The folder is empty: the setup makes a folder in it for each system you choose."), 14, Gray); return; }
        Text(gameScanPanel, Tr("لقيت في مجلد ألعابك (لو جهاز غلط، غيّره من القائمة):", "In your games folder (if a system is wrong, change it in the list):"), 15, White, true, "0,0,0,6");
        foreach (var f in found)
        {
            gameSys[f.Path] = f.System ?? "";
            var row = new DockPanel { Margin = T("0,2,0,2") }; gameScanPanel.Children.Add(row);
            var items = new List<string> { Tr("— مو ألعاب، تجاهله", "— not games, skip it") }; items.AddRange(sysList.Select(s => (string)s["name"]!));
            var cb = new ComboBox { Width = 210, Margin = T("0,0,10,0"), ItemsSource = items, SelectedIndex = f.System == null ? 0 : 1 + sysList.FindIndex(s => (string)s["id"]! == f.System) };
            DockPanel.SetDock(cb, Dock.Left); row.Children.Add(cb);
            var fp = f.Path; cb.SelectionChanged += (_, _) => { gameSys[fp] = cb.SelectedIndex > 0 ? (string)sysList[cb.SelectedIndex - 1]["id"]! : ""; SetFoundSystems(); };
            var how = f.How switch { "files" => Tr(" · من نوع الملفات", " · from its files"), "mixed" => Tr(" · فيه أكثر من جهاز: ألعابه تحت", " · several systems: its games are below"), _ => "" };
            row.Children.Add(new TextBlock { Text = $"{f.Name}‎  ({f.Games} {Tr("لعبة", "games")}){how}" + L, Foreground = f.System != null ? White : Amber, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        }
        if (r.Loose.Count > 0)
        {
            var known = r.Loose.Where(l => l.System != null && !l.System.Contains('/')).ToList(); var unk = r.Loose.Except(known).ToList();
            var by = known.GroupBy(l => l.System!).OrderByDescending(g => g.Count()).Select(g => $"{sysList.First(s => (string)s["id"]! == g.Key)["name"]} ({g.Count()})").ToList();
            Text(gameScanPanel, Tr($"فيه {r.Loose.Count} لعبة برا مجلدات الأجهزة", $"{r.Loose.Count} games are outside the system folders") + (by.Count > 0 ? ": " + string.Join(Tr("، ", ", "), by) : "") + "." + L, 14, Amber, false, "0,10,0,2");
            if (unk.Count > 0) Text(gameScanPanel, Tr($"ما عرفت جهاز {unk.Count} منها: ", $"Could not tell the system of {unk.Count}: ") + string.Join(Tr("، ", ", "), unk.Take(5).Select(u => u.Name)) + (unk.Count > 5 ? "…" : "") + L, 13, Gray);
            if (known.Count > 0)
            {
                var sb = Btn(Tr($"رتّب الـ {known.Count} لعبة في مجلد لكل جهاز", $"Sort the {known.Count} games into a folder per system"), pad: "12,5,12,5"); sb.Margin = T("0,6,0,0"); sb.HorizontalAlignment = HorizontalAlignment.Left; gameScanPanel.Children.Add(sb);
                sb.Click += async (_, _) =>
                {
                    if (!await Msg(Tr($"تنتقل الألعاب اللي برا المجلدات لمجلد لكل جهاز داخل نفس مجلد ألعابك ({dir}). ما ينمسح شي، وكل نقل ينكتب في ملف oasis-sorted داخل المجلد عشان تعرف وين راحت.\n\nتكمّل؟", $"The loose games move into a folder per system inside your games folder ({dir}). Nothing is deleted, and every move is written to an oasis-sorted file in the folder so you know where each went.\n\nGo on?"), Tr("ترتيب الألعاب", "Sorting the games"), yesNo: true)) return;
                    var into = sysList.ToDictionary(s => (string)s["id"]!, s => Path.Combine(dir, (string)s["folder"]!));
                    foreach (var (p, sid) in gameSys) if (sid != "") into[sid] = p;   // a folder they already have for it
                    var (moved, log) = await Task.Run(() => GameDetect.Sort(dir, r.Loose, into));
                    await Msg(Tr($"انتقلت {moved} لعبة. الملف اللي فيه كل نقل:\n{log}", $"{moved} games moved. The file with every move:\n{log}"), Tr("ترتيب الألعاب", "Sorting the games"));
                    ShowGameScan();
                };
            }
        }
        SetFoundSystems();
        if (fromCur != null) gameScanBox.IsVisible = false;   // (part 2 says what was found; the systems page is ticked all the same)
    }
    // the systems page: what the games folder has is ticked (a new setup only; the person can still change it)
    void SetFoundSystems()
    {
        if (settings || gameScan == null || sysTiles.Count == 0) return;
        var ids = gameSys.Values.Where(v => v != "").Concat(gameScan.Loose.Where(l => l.System != null && !l.System.Contains('/')).Select(l => l.System!)).ToHashSet();
        if (ids.Count == 0) return;
        foreach (var id in sysTiles.Keys.ToList()) SetTile(id, ids.Contains(id));
    }
    // what goes to the install: our folder name -> their folder, for those not already named like ours
    Dictionary<string, string> GameFolders(List<string> ids)
    {
        var map = new Dictionary<string, string>(); var root = gamesBox.Text?.Trim().TrimEnd('/') ?? "";
        if (settings || gameScan == null || fromKind is "copy" or "move") return map;   // (copied / moved: our folder names in the new games folder)
        // (several folders for one system, like EmuDeck's snes and sfc: the one with the most games)
        foreach (var (p, sid) in gameSys.OrderByDescending(kv => gameScan.Folders.FirstOrDefault(f => f.Path == kv.Key)?.Games ?? 0))
        {
            var sy = AllSystems.FirstOrDefault(s => (string)s["id"]! == sid); if (sy == null || !ids.Contains(sid)) continue;
            var folder = (string)sy["folder"]!; if (!map.ContainsKey(folder) && p.TrimEnd('/') != Path.Combine(root, folder)) map[folder] = p;
        }
        return map;
    }

    // the BIOS folder on the first step: looked through once (with every folder inside it), each file the emulators need matched by name and size;
    // what it finds goes on the emulator pages like a folder picked there (a folder picked on a page later wins for that item)
    // a BIOS folder given a moment ago (a program found, or typed) is looked through before the install starts, not missed (Install waits)
    Avalonia.Threading.DispatcherTimer biosTimer = null!; bool biosBusy;
    TextBox biosBox = null!; TextBlock biosText = null!, biosMissText = null!; readonly HashSet<string> biosAuto = new(); int biosRound;
    async void ScanBios()
    {
        var dir = biosBox.Text?.Trim() ?? ""; int me = ++biosRound;
        foreach (var k in biosAuto) found.Remove(k); biosAuto.Clear();
        if (dir == "") { biosText.Text = ""; ShowBiosMissing(); return; }
        if (!Directory.Exists(dir) || dir.TrimEnd('/') == "" || dir.TrimEnd('/') == Paths.Home.TrimEnd('/')) { biosText.Text = Tr("اختار مجلد موجود (مو القرص كامل ولا مجلدك الرئيسي).", "Choose a folder that exists (not a whole drive or your home folder).") + L; biosText.Foreground = Amber; ShowBiosMissing(); return; }
        biosText.Text = Tr("جاري البحث في المجلد…", "Looking through the folder…") + L; biosText.Foreground = Gray; biosBusy = true;
        var items = catalog.SelectMany(e => e!["files"]!.AsArray()).Select(x => x!).ToList();
        var (count, hits) = await Task.Run(() =>
        {
            // every file once (at most 100,000 or 20 seconds: a folder that big is not a BIOS folder)
            var files = new List<FileInfo>(); var sw = System.Diagnostics.Stopwatch.StartNew();
            try { foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })) { files.Add(f); if (files.Count >= 100000 || sw.Elapsed.TotalSeconds > 20) break; } } catch { }
            var res = new Dictionary<string, List<string>>();
            foreach (var it in items)
            {
                long? min = (long?)it["minKB"] * 1024, max = (long?)it["maxKB"] * 1024;
                var pats = it["match"]!.AsArray().Select(x => new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape((string)x!).Replace("\\*", ".*").Replace("\\?", ".") + "$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToList();
                var h = files.Where(f => pats.Any(r => r.IsMatch(f.Name)) && (min == null || f.Length >= min) && (max == null || f.Length <= max)).Select(f => f.FullName).Distinct().OrderBy(x => x).Take(200).ToList();
                if (h.Count > 0) res[(string)it["id"]!] = h;
            }
            return (files.Count, res);
        });
        if (me != biosRound) return;   // another folder was given meanwhile
        biosBusy = false;
        int n = 0;
        foreach (var it in items)
        {
            var iid = (string)it["id"]!;
            if (found.TryGetValue(iid, out var f) && f.Count > 0) { n++; continue; }   // picked on its page: stays
            if (hits.TryGetValue(iid, out var h)) { found[iid] = h; biosAuto.Add(iid); n++; }
        }
        biosText.Text = Tr($"✓ دوّرت في {count} ملف، ولقيت {n} من {items.Count} نوع ملف تحتاجه المحاكيات. الناقص حسب الأجهزة اللي تختارها يطلع في صفحة الأجهزة.", $"✓ Looked through {count} files and found {n} of the {items.Count} kinds of files the emulators need. What is missing for the systems you pick shows on the systems page.") + L; biosText.Foreground = Green;
        ShowBiosMissing();
    }
    // "Choose their folder" where the missing BIOS files are named (the systems page, the summary): the same as the BIOS folder box
    // of the folders page, looked through at once; shown while something is missing
    readonly List<Button> biosPicks = new();
    Button BiosPick(Panel p)
    {
        var b = Btn(Tr("عندك ملفات النظام (BIOS)؟ اختار مجلدها…", "Have the BIOS files? Choose their folder…"), pad: "12,4,12,4");
        b.Margin = T("0,4,0,8"); b.HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right; b.IsVisible = false; p.Children.Add(b);
        b.Click += async (_, _) =>
        {
            var d = await PickFolder(biosBox.Text); if (d == null) return;
            if ((biosBox.Text?.Trim() ?? "") == d) ScanBios(); else biosBox.Text = d;
            biosMissText.Text = Tr("جاري البحث في المجلد…", "Looking through the folder…") + L; biosMissText.Foreground = Gray;
            if (pages[at] == pEnd) summary.Text += Tr("\n\nجاري البحث في المجلد…", "\n\nLooking through the folder…");
        };
        return b;
    }

    // the systems page: for the systems ticked, the required files not found yet (the emulator pages and the summary say the same)
    void ShowBiosMissing()
    {
        if (biosMissText == null) return;
        if (pages.Count > at && pages[at] == pEnd && !running) ShowPage();   // (the summary names them too: a folder picked there)
        var ids = sysOn.Where(k => k.Value).Select(k => k.Key).ToList();
        var miss = catalog.Where(e => e!["systems"]!.AsArray().Any(s => ids.Contains((string)s!["id"]!))).SelectMany(e => e!["files"]!.AsArray()).Select(f => f!)
            .Where(f => (bool?)f["required"] == true && (f["system"] == null || ids.Contains((string)f["system"]!)) && !Have().ContainsKey((string)f["id"]!) && !(found.TryGetValue((string)f["id"]!, out var h) && h.Count > 0))
            .Select(f => (string)f["label"]!).Distinct().ToList();
        foreach (var b in biosPicks) b.IsVisible = ids.Count > 0 && miss.Count > 0;
        if (ids.Count == 0) biosMissText.Text = "";
        else if (miss.Count > 0) { biosMissText.Text = Tr("ناقص للأجهزة اللي اخترتها (تقدر تكمّل وتحطه بعدين في مجلد BIOS): ", "Missing for the systems you picked (you can go on and put it in the BIOS folder later): ") + string.Join(Tr("، ", ", "), miss) + L; biosMissText.Foreground = Amber; }
        else { biosMissText.Text = Tr("✓ كل ملفات النظام (BIOS) ونظام الجهاز المطلوبة للأجهزة اللي اخترتها موجودة.", "✓ All the BIOS and firmware files the systems you picked need are here.") + L; biosMissText.Foreground = Green; }
    }

    // ================= custom mode: the look of the old systems (only where it makes sense)
    void BuildLook()
    {
        var p = Page(); titles[p] = Tr("شكل الصورة", "Picture"); pLook = p;
        Text(p, Tr("شكل الصورة", "Picture"), 26, White, true, "0,0,0,4");
        Text(p, Tr("للأجهزة القديمة اللي كانت على شاشات التلفزيون القديمة. الأجهزة الحديثة مثل بلايستيشن 3 وسويتش مصممة للشاشات العريضة، فما تحتاج هالخيارات.", "For the old systems that were made for old TVs. Newer systems like PlayStation 3 and Switch are made for wide screens, so they do not need these choices."), 14, Gray);
        sec2d = new StackPanel(); p.Children.Add(sec2d);
        Text(sec2d, Tr("الأجهزة الكلاسيكية 2D: NES و SNES و Master System و Mega Drive و 32X و Mega CD و MSX", "2D classics: NES, SNES, Master System, Mega Drive, 32X, Mega CD and MSX"), 18, White, true, "0,14,0,6");
        Text(sec2d, Tr("نسبة العرض", "Aspect ratio"), 16, Gray, true, "0,4,0,2");
        var aPic = new Dictionary<string, string> { ["4:3"] = "aspect-43", ["pixel"] = "aspect-pixel", ["16:9"] = "aspect-169" };
        var (box, img) = PicRow(sec2d); SetPic(img, aPic[look["aspect2d"]]);
        foreach (var (k, t) in new[] { ("4:3", Tr("4:3: زي شاشة التلفزيون القديم (موصى به)", "4:3: like an old TV (recommended)")), ("pixel", Tr("بكسل مربع: الصورة بنسبتها الأصلية (مثل 8:7 في SNES)، أحدّ شوي", "Square pixels: the picture in its own ratio (like 8:7 on SNES), a little sharper")), ("16:9", Tr("16:9: تعبّي الشاشة كلها، بس الصورة تنمط", "16:9: fills the whole screen, but the picture is stretched")) })
        { var rb = Radio(box, "aspect2d", t, look["aspect2d"] == k); OnCheck(rb, on => { if (on) { look["aspect2d"] = k; SetPic(img, aPic[k]); } }); }
        var sOpts = new[] { ("off", Tr("بدون: صورة نظيفة وحادّة (موصى به)", "None: a clean, sharp picture (recommended)")), ("scanlines", Tr("سكان لاين: خطوط خفيفة بين السطور زي التلفزيون القديم", "Scanlines: thin lines between the rows, like an old TV")), ("crt", Tr("شاشة CRT: سكان لاين مع شكل شاشة التلفزيون القديم وألوانها", "CRT screen: scanlines with the shape and colors of an old TV")) };
        Text(sec2d, Tr("سكان لاين", "Scanlines"), 16, Gray, true, "0,10,0,2");
        var (box2, img2) = PicRow(sec2d); SetPic(img2, "shader-" + look["shader2d"]);
        foreach (var (k, t) in sOpts) { var rb = Radio(box2, "shader2d", t, look["shader2d"] == k); OnCheck(rb, on => { if (on) { look["shader2d"] = k; SetPic(img2, "shader-" + k); } }); }
        sec3d = new StackPanel(); p.Children.Add(sec3d);
        Text(sec3d, Tr("الأجهزة الكلاسيكية 3D: نينتندو 64 و Saturn و Dreamcast", "3D classics: Nintendo 64, Saturn and Dreamcast"), 18, White, true, "0,18,0,6");
        var (box3, wimg) = PicRow(sec3d); SetPic(wimg, wide3d ? "wide3d-on" : "wide3d-off");
        var w3 = new CheckBox { Content = Tr("إجبار 16:9 لألعاب نينتندو 64 و Dreamcast", "Force 16:9 in Nintendo 64 and Dreamcast games") + L, Margin = T("0,4,0,0"), IsChecked = wide3d }; box3.Children.Add(w3);
        OnCheck(w3, on => { wide3d = on; SetPic(wimg, on ? "wide3d-on" : "wide3d-off"); });
        Text(box3, Tr("ألعاب Dreamcast اللي لها باتش عريضة دايماً. الإجبار يرسم كل الألعاب أعرض وتشوف أكثر على الجنبين، بس بعضها يطلع فيه خلل على الأطراف.", "Dreamcast games with a widescreen patch always get it. Forcing draws every game wider so you see more on the sides, but some show glitches at the edges."), 13, Gray, false, "0,4,0,0");
        Text(sec3d, Tr("سكان لاين", "Scanlines"), 16, Gray, true, "0,10,0,2");
        var (box4, img3) = PicRow(sec3d); SetPic(img3, "shader3d-" + look["shader3d"]);
        foreach (var (k, t) in sOpts) { var rb = Radio(box4, "shader3d", t, look["shader3d"] == k); OnCheck(rb, on => { if (on) { look["shader3d"] = k; SetPic(img3, "shader3d-" + k); } }); }
        Text(p, Tr("تقدر تغيّرها بعدين من أيقونة Oasis Play - Settings", "You can change them later from the Oasis Play - Settings icon"), 13, Gray, false, "0,16,0,0");
    }

    // ================= a page per chosen emulator: its files (BIOS / firmware / keys), RPCN, updates and DLC, and (custom) its picture
    static readonly Dictionary<string, Dictionary<string, string>> ResInfo = new()
    {
        ["DuckStation"] = new() { ["handheld"] = Tr("4 أضعاف الأصلية (960p تقريباً)", "4x native (about 960p)"), ["desktop"] = Tr("8 أضعاف (1920p تقريباً)", "8x (about 1920p)"), ["high"] = Tr("9 أضعاف (2160p، يعني 4K)", "9x (2160p, that is 4K)") },
        ["PCSX2"] = new() { ["handheld"] = Tr("ضعفين الأصلية (900p تقريباً)", "2x native (about 900p)"), ["desktop"] = Tr("5 أضعاف (2240p تقريباً)", "5x (about 2240p)"), ["high"] = Tr("6 أضعاف (2690p تقريباً)", "6x (about 2690p)") },
        ["Dolphin"] = new() { ["handheld"] = Tr("ضعفين الأصلية (1056p تقريباً)", "2x native (about 1056p)"), ["desktop"] = Tr("4 أضعاف (2112p تقريباً)", "4x (about 2112p)"), ["high"] = Tr("6 أضعاف (3168p تقريباً)", "6x (about 3168p)") },
        ["PPSSPP"] = new() { ["handheld"] = Tr("3 أضعاف (1440×816)", "3x (1440×816)"), ["desktop"] = Tr("6 أضعاف (2880×1632)", "6x (2880×1632)"), ["high"] = Tr("8 أضعاف (3840×2176)", "8x (3840×2176)") },
        ["RPCS3"] = new() { ["handheld"] = Tr("الأصلية (720p)", "Native (720p)"), ["desktop"] = Tr("ضعفين (1440p)", "2x (1440p)"), ["high"] = Tr("3 أضعاف (2160p، يعني 4K)", "3x (2160p, that is 4K)") },
        ["Lichii"] = new() { ["handheld"] = Tr("الأصلية (1080p)", "Native (1080p)"), ["desktop"] = Tr("مرة ونص (1620p)", "1.5x (1620p)"), ["high"] = Tr("ضعفين (2160p، يعني 4K)", "2x (2160p, that is 4K)") },
        ["Cemu"] = new() { ["handheld"] = "1080p", ["desktop"] = Tr("4K (في ألعاب Zelda)", "4K (in the Zelda games)"), ["high"] = Tr("4K (في ألعاب Zelda)", "4K (in the Zelda games)") },
        ["RA-Nintendo"] = new() { ["handheld"] = Tr("3DS: ضعفين الأصلية", "3DS: 2x native"), ["desktop"] = Tr("3DS: 4 أضعاف", "3DS: 4x"), ["high"] = Tr("3DS: 4 أضعاف", "3DS: 4x") },
        ["RA-Sega"] = new() { ["handheld"] = "Dreamcast: 960p", ["desktop"] = "Dreamcast: 1440p", ["high"] = "Dreamcast: 1440p" },
    };
    static readonly Dictionary<string, (int sharp, int load)> Levels = new() { ["small"] = (1, 1), ["handheld"] = (2, 1), ["desktop"] = (4, 3), ["high"] = (5, 5) };
    static Control Meter(string label, int n)
    {
        var row = new DockPanel { Margin = T("0,3,0,3") };
        var t = new TextBlock { Text = label, Width = 120, FontSize = 13, Foreground = Gray }; DockPanel.SetDock(t, Dock.Right); row.Children.Add(t);
        var bars = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; row.Children.Add(bars);
        for (int i = 1; i <= 5; i++) bars.Children.Add(new Border { Width = 26, Height = 9, CornerRadius = new CornerRadius(4), Margin = T("0,0,4,0"), Background = i <= n ? Accent : Dim });
        return row;
    }
    static void ShowRes(StackPanel card, string id, string q)
    {
        if (q == "auto") q = Hardware.Resolve(Hardware.Auto, id);
        card.Children.Clear(); var lv = Levels[q];
        card.Children.Add(Meter(Tr("الوضوح", "Sharpness"), lv.sharp)); card.Children.Add(Meter(Tr("الحمل على الكرت", "Graphics card load"), lv.load));
        // small (a handheld with a small screen or a weak chip): the 1080p level, lower for PS1, Switch and Wii U (the settings guard writes the same)
        string Info(Dictionary<string, string> i) => q != "small" ? i[q] : id switch { "DuckStation" => Tr("3 أضعاف الأصلية (720p)", "3x native (720p)"), "Lichii" => Tr("الأصلية، وضع المحمول (720p)", "Native, handheld mode (720p)"), "Cemu" => Tr("الأصلية (720p)", "Native (720p)"), _ => i["handheld"] };
        if (ResInfo.TryGetValue(id, out var info)) card.Children.Add(new TextBlock { Text = Tr($"الدقة داخل اللعبة: {Info(info)}", $"Resolution in the game: {Info(info)}") + R, FontSize = 13, Foreground = White, TextWrapping = TextWrapping.Wrap, Margin = T("0,8,0,0") });
        card.Children.Add(new TextBlock { Text = Tr("كل ما زادت: حواف أنعم بدون تسنين، وتفاصيل أوضح في الأشياء البعيدة. الألوان والإضاءة ما تتغير.", "The higher it is: smoother edges with no jaggies, and clearer detail far away. Colors and lighting stay the same."), FontSize = 12, Foreground = Gray, TextWrapping = TextWrapping.Wrap, Margin = T("0,6,0,0") });
    }
    internal static List<string> FindFiles(JsonNode item, string folder)
    {
        var hits = new List<string>(); var opt = new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive, IgnoreInaccessible = true };
        long? min = (long?)item["minKB"] * 1024, max = (long?)item["maxKB"] * 1024;
        foreach (var pat in item["match"]!.AsArray())
            try { foreach (var f in Directory.EnumerateFiles(folder, (string)pat!, opt)) { var n = new FileInfo(f).Length; if ((min == null || n >= min) && (max == null || n <= max)) hits.Add(f); } } catch { }
        return hits.Distinct().OrderBy(x => x).Take(200).ToList();
    }

    Control EmuPage(JsonNode e, List<JsonNode> items)
    {
        string id = (string)e["id"]!, name = (string)e["name"]!;
        var p = Page(); titles[p] = name;
        // the emulator's own icon next to its name (RetroArch pages share its icon)
        var hd = new DockPanel { Margin = T("0,0,0,8") }; p.Children.Add(hd);
        var ico = $"emus/{(id.StartsWith("RA-") ? "RetroArch" : id)}.png";
        if (HasPic(ico)) { var ic = new Image { Width = 64, Height = 64, Margin = T("0,0,14,0"), VerticalAlignment = VerticalAlignment.Center, Source = Pic(ico) }; DockPanel.SetDock(ic, Dock.Left); hd.Children.Add(ic); }
        var hs = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; hd.Children.Add(hs);
        Text(hs, name, 26, White, true, "0");
        Text(hs, Tr("للأجهزة: ", "For: ") + string.Join(Tr("، ", ", "), e["systems"]!.AsArray().Where(s => sysOn.GetValueOrDefault((string)s!["id"]!)).Select(s => (string)s!["name"]!)), 14, Gray, false, "0");
        if (settings && OwnSettings(id) is { } open)
        {
            var ob = Btn(Tr("افتح إعدادات ", "Open settings: ") + (id.StartsWith("RA-") || id == "PPSSPP" ? "RetroArch" : name), pad: "12,5,12,5"); ob.HorizontalAlignment = HorizontalAlignment.Left; ob.Margin = T("0,4,0,2");
            ob.Click += (_, _) => { try { System.Diagnostics.Process.Start(open); } catch (Exception x) { Ui.Log("open settings: " + x.Message); } };
            p.Children.Add(ob);
            // the emulator to its newest version now (EmuUpdate.UpdateNow), with what happened beside the button
            var un = (string?)e["updater"]?.AsArray().FirstOrDefault(); var uname = un == "RetroArch" ? "RetroArch" : name;
            if (un != null)
            {
                var urow = new StackPanel { Orientation = Orientation.Horizontal, Margin = T("0,4,0,2") }; p.Children.Add(urow);
                var ub = Btn(Tr($"حدّث {uname} لآخر نسخة", $"Update {uname} to the newest version"), pad: "12,5,12,5"); urow.Children.Add(ub);
                var ut = new TextBlock { FontSize = 13, Margin = T("10,0,0,0"), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Foreground = Gray }; urow.Children.Add(ut);
                ub.Click += async (_, _) =>
                {
                    ub.IsEnabled = false; ut.Foreground = Gray; ut.Text = Tr("جاري البحث عن نسخة جديدة وتنزيلها…", "Looking for a new version and downloading it…");
                    var (ok, msg) = await Task.Run(() => EmuUpdate.UpdateNow(un, uname));
                    ub.IsEnabled = true; ut.Text = (ok ? "✓ " : "✗ ") + msg; ut.Foreground = ok ? Green : Amber;
                };
            }
            // this emulator's games and their files: saves, save states, texture packs, cheats, patches, mods (Setup/GameFilesWindow.cs)
            var gsys = e["systems"]!.AsArray().Select(s => (string)s!["id"]!).ToArray();
            var gb = Btn(Tr($"ألعاب {name} وملفاتها: ملفات الحفظ، حفظ الحالة، حزم الصور، أكواد الغش، الباتشات", $"{name} games and their files: saves, save states, texture packs, cheats, patches"), pad: "12,5,12,5"); gb.HorizontalAlignment = HorizontalAlignment.Left; gb.Margin = T("0,4,0,2"); gb.Content = new TextBlock { Text = gb.Content as string, TextWrapping = TextWrapping.Wrap };   // (it wraps: with a long emulator name the words ran past the window in English)
            gb.Click += async (_, _) => await new GameFilesWindow(gsys, name).ShowDialog(this);
            p.Children.Add(gb);
            Text(p, Tr("اللي تغيّره داخل المحاكي يبقى، مثل حزم الرسوميات والدقة. بس أزرار القائمة وملء الشاشة ترجع لإعداداتنا كل مرة، عشان القائمة تشتغل.", "What you change inside the emulator stays, like graphic packs and resolution. Only the menu buttons and full screen go back to our settings each time, so the menu works."), 13, Gray, false, "0,0,0,6");
        }
        foreach (var it in items)
        {
            string iid = (string)it["id"]!; bool req = (bool?)it["required"] == true;
            Text(p, (string)it["label"]! + (req ? Tr("  (مطلوب)", "  (required)") : Tr("  (اختياري)", "  (optional)")), 18, White, true, "0,14,0,4");
            if (it["note"] != null) Text(p, (string)it["note"]!, 14, Gray);
            Text(p, Tr("شكل الملفات (مثال):", "What the files look like (example):"), 14, Gray, false, "0,4,0,2");
            p.Children.Add(new TextBox { Text = ((string)it["example"]!).Replace("\\n", "\n"), IsReadOnly = true, FlowDirection = FlowDirection.LeftToRight, FontFamily = new FontFamily("monospace"), Padding = T("8,6,8,6"), BorderThickness = new Thickness(0), AcceptsReturn = true });
            var row = new DockPanel { Margin = T("0,8,0,0") }; p.Children.Add(row);
            var b = Btn(Tr("وين ملفاتك؟ اختار المجلد…", "Where are your files? Choose the folder…"), pad: "10,4,10,4"); DockPanel.SetDock(b, Dock.Left); row.Children.Add(b);
            var st = new TextBlock { Margin = T("12,4,0,0"), TextWrapping = TextWrapping.Wrap }; row.Children.Add(st);
            void Show()
            {
                if (found.TryGetValue(iid, out var f) && f.Count > 0) { st.Text = Tr("✓ لقيت: ", "✓ Found: ") + string.Join(Tr("، ", ", "), f.Take(6).Select(Path.GetFileName)) + (f.Count > 6 ? Tr($" … ({f.Count} ملف)", $" … ({f.Count} files)") : ""); st.Foreground = Green; }
                else if (Have().TryGetValue(iid, out var hv)) { st.Text = Tr("✓ موجودة عندك: ", "✓ Already here: ") + string.Join(Tr("، ", ", "), hv.Take(6)) + (hv.Count > 6 ? Tr($" … ({hv.Count} ملف)", $" … ({hv.Count} files)") : ""); st.Foreground = Green; }
                else { st.Text = req ? Tr("✗ لسا ما حددتها. تقدر تكمّل وتحطها بعدين في مجلد BIOS.", "✗ Not chosen yet. You can go on and put them in the BIOS folder later.") : Tr("ما حددتها (اختياري).", "Not chosen (optional)."); st.Foreground = Amber; }
            }
            Show();
            b.Click += async (_, _) => { var d = await PickFolder(); if (d != null) { found[iid] = FindFiles(it, d); Show(); } };
        }
        if (!emuSet.ContainsKey(id)) emuSet[id] = ("auto", (bool?)e["widescreen"]);
        // RPCS3: online through RPCN (the account is made inside RPCS3 after the install)
        if (id == "RPCS3")
        {
            Text(p, Tr("اللعب أونلاين: RPCN", "Online play: RPCN"), 18, White, true, "0,18,0,4");
            Text(p, Tr("RPCN شبكة RPCS3 المجانية للعب أونلاين في ألعاب PS3 (بدل شبكة بلايستيشن). تحتاج حساب RPCN مجاني.", "RPCN is RPCS3's free network for online play in PS3 games (instead of the PlayStation Network). Needs a free RPCN account."), 14, Gray);
            var on = new CheckBox { Content = Tr("شغّل اللعب أونلاين (RPCN)", "Turn on online play (RPCN)"), Margin = T("0,6,0,4"), IsChecked = rpcnOn }; p.Children.Add(on); OnCheck(on, v => rpcnOn = v);
            var rpEx = Paths.Emu("RPCS3.AppImage");
            if (settings && File.Exists(rpEx))
            {
                // the account: made or signed in inside RPCS3 (Manage > Network Services > RPCN); its name is in rpcn.yml
                string npid = ""; try { npid = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(EmuDirs.Rp, "rpcn.yml")), @"(?m)^NPID:\s*(\S+)").Groups[1].Value; } catch { }
                Text(p, npid != "" ? Tr("حسابك: ", "Your account: ") + L + npid : Tr("ما فيه حساب RPCN على هالجهاز للحين.", "No RPCN account on this PC yet."), 14, White);
                var rb = Btn(npid != "" ? Tr("افتح حساب RPCN (تعديل أو حساب ثاني)", "Open the RPCN account (edit it or use another)") : Tr("سوّ حساب RPCN أو سجّل دخولك", "Make an RPCN account or sign in"), pad: "12,5,12,5"); rb.HorizontalAlignment = HorizontalAlignment.Left; rb.Margin = T("0,4,0,2"); p.Children.Add(rb);
                rb.Click += async (_, _) =>
                {
                    try { Players.Load(); Players.UseRpcs3Online("main"); } catch { }   // the first player's sign-in (a player's own: Settings > Players > Online accounts)
                    try { var psi = new System.Diagnostics.ProcessStartInfo(rpEx) { UseShellExecute = false }; Paths.AppImageEnv(psi); System.Diagnostics.Process.Start(psi); } catch (Exception x) { Ui.Log("rpcs3: " + x.Message); }
                    await Msg(Tr("انفتح RPCS3. من القائمة فوق اختار Manage، بعدها Network Services، بعدها RPCN. هناك تسوي حساب مجاني أو تسجّل دخولك.", "RPCS3 opened. From the menu at the top choose Manage, then Network Services, then RPCN. There you make a free account or sign in."), "RPCN");
                };
            }
            else Text(p, Tr("الحساب تسويه بعد التثبيت: من صفحة RPCS3 في برنامج الإعدادات (Oasis Play - Settings).", "You make the account after the install: from the RPCS3 page in the Settings program (Oasis Play - Settings)."), 13, Gray);
        }
        // Lichii: online through Nextendo Network (a free community service in place of Nintendo's); the account is signed in inside Lichii
        // (Settings > Multiplayer > Sign in to Nextendo, in the browser) and kept in ~/.config/lichii/nextendo/<profile>.json
        if (id == "Lichii")
        {
            string NxUser() { try { var f = new DirectoryInfo(Path.Combine(EmuDirs.LiCfg, "nextendo")).GetFiles("*.json").OrderByDescending(x => x.LastWriteTime).FirstOrDefault(); if (f == null) return ""; var u = (string?)JsonNode.Parse(File.ReadAllText(f.FullName))?["username"]; return string.IsNullOrEmpty(u) ? "?" : u; } catch { return ""; } }
            var nxu = NxUser(); if (settings && !nxPicked) nxOn = nxu != "";   // never picked: on if this PC is already signed in
            Text(p, Tr("اللعب أونلاين: Nextendo", "Online play: Nextendo"), 18, White, true, "0,18,0,4");
            Text(p, Tr("Nextendo شبكة مجانية للعب أونلاين في ألعاب سويتش (بدل شبكة نينتندو)، مثل ماريو كارت 8 وسبلاتون وسماش. تحتاج حساب Nextendo مجاني مربوط بـ Discord، واللعبة لازم تكون على آخر تحديث.", "Nextendo is a free network for online play in Switch games (instead of Nintendo's), like Mario Kart 8, Splatoon and Smash. Needs a free Nextendo account linked to Discord, and the game needs its newest update."), 14, Gray);
            var on = new CheckBox { Content = Tr("شغّل اللعب أونلاين (Nextendo)", "Turn on online play (Nextendo)"), Margin = T("0,6,0,4"), IsChecked = nxOn }; p.Children.Add(on); OnCheck(on, v => nxOn = v);
            var liEx = Paths.Emu("Lichii.AppImage");
            if (settings && File.Exists(liEx))
            {
                Text(p, nxu != "" ? Tr("حسابك: ", "Your account: ") + L + nxu : Tr("ما فيه حساب Nextendo على هالجهاز للحين.", "No Nextendo account on this PC yet."), 14, White);
                var nb = Btn(nxu != "" ? Tr("افتح حساب Nextendo (تسجيل خروج أو حساب ثاني)", "Open the Nextendo account (sign out or use another)") : Tr("سجّل دخولك في Nextendo أو سوّ حساب", "Sign in to Nextendo or make an account"), pad: "12,5,12,5"); nb.HorizontalAlignment = HorizontalAlignment.Left; nb.Margin = T("0,4,0,2"); p.Children.Add(nb);
                nb.Click += async (_, _) =>
                {
                    try { Players.SetLichiiCurrentUser(0); } catch { }   // Lichii signs in its current Switch user: the first player's here
                    try { var psi = new System.Diagnostics.ProcessStartInfo(liEx) { UseShellExecute = false }; Paths.AppImageEnv(psi); psi.Environment["QT_QPA_PLATFORM"] = "xcb"; System.Diagnostics.Process.Start(psi); } catch (Exception x) { Ui.Log("lichii: " + x.Message); }
                    await Msg(Tr("انفتح Lichii. اضغط زر الترس (Settings) فوق، بعدها Multiplayer، وشغّل Play online through Nextendo، وبعدها اضغط Sign in to Nextendo. ينفتح المتصفح على موقع Nextendo: سوّ حساب مجاني (أكّد إيميلك واربط Discord) أو سجّل دخولك ووافق. لما يكتب Lichii اسمك بدل Not signed in، اقفله.", "Lichii opened. Press the gear button (Settings) at the top, then Multiplayer, turn on Play online through Nextendo, then press Sign in to Nextendo. The browser opens on the Nextendo site: make a free account (confirm your email and link Discord) or sign in and allow it. When Lichii shows your name instead of Not signed in, close it."), "Nextendo");
                };
            }
            else Text(p, Tr("تسجيل الدخول بعد التثبيت: من صفحة Lichii في برنامج الإعدادات (Oasis Play - Settings).", "You sign in after the install: from the Lichii page in the Settings program (Oasis Play - Settings)."), 13, Gray);
        }
        // updates, DLC and PSN games: a folder picked here is installed after the emulators
        var uc = id switch
        {
            "RPCS3" => ("ps3", "PS3 Updates & DLC", Tr("ملفات PKG (ألعاب PSN، تحديثات، إضافات) وملفات الرخص RAP", "PKG files (PSN games, updates, add-ons) and RAP license files"), true),
            "Cemu" => ("wiiu", "Wii U Updates & DLC", Tr("مجلدات التحديثات والإضافات (اللي فيها meta و code و content)", "Update and add-on folders (the ones with meta, code and content inside)"), true),
            "Lichii" => ("switch", "Switch Updates & DLC", Tr("ملفات التحديثات والإضافات (NSP)", "Update and add-on files (NSP)"), false),
            _ => ((string, string, string, bool)?)null
        };
        if (uc is { } u)
        {
            Text(p, Tr("التحديثات والإضافات", "Updates and add-ons"), 18, White, true, "0,18,0,4");
            if (settings)
            {
                // installed PC: the folder, and a button that installs what is new in it (Lichii reads its own from the folder)
                var ucDir = Path.Combine(Paths.Games, u.Item2);
                Text(p, Tr($"حط {u.Item3} في هالمجلد، ", $"Put {u.Item3} in this folder. ") + u.Item1 switch { "ps3" => Tr("تنثبت عن طريق RPCS3 نفسه: ينفتح وينقفل لحاله لكل ملف.", "They are installed by RPCS3 itself: it opens and closes by itself for each file."), "wiiu" => Tr("تنحط في مكانها في Cemu.", "They go into their place in Cemu."), _ => Tr("Lichii يقراها من المجلد بدون تثبيت.", "Lichii reads them from the folder, no install needed.") }, 14, Gray);
                var dirText = Text(p, ucDir, 13, Gray); dirText.FlowDirection = FlowDirection.LeftToRight; dirText.TextAlignment = TextAlignment.Right;   // a path reads left to right
                var row2 = new WrapPanel { Margin = T("0,6,0,0") }; p.Children.Add(row2);
                var ob2 = Btn(Tr("افتح المجلد", "Open the folder"), pad: "12,5,12,5"); ob2.Margin = T("0,0,8,4"); row2.Children.Add(ob2);
                ob2.Click += (_, _) => { try { Directory.CreateDirectory(ucDir); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("xdg-open") { ArgumentList = { ucDir }, UseShellExecute = false }); } catch (Exception x) { Ui.Log("open folder: " + x.Message); } };
                if (u.Item1 != "switch")
                {
                    var ib = Btn(Tr("ثبّت الجديد", "Install the new ones"), pad: "12,5,12,5"); ib.Margin = T("0,0,8,4"); row2.Children.Add(ib);
                    var ist = Text(p, "", 13, Gray); var kind = u.Item1;
                    ib.Click += async (_, _) =>
                    {
                        ib.IsEnabled = false; ist.Text = Tr("أدوّر على الجديد…", "Looking for new ones…");
                        var f = await Task.Run(() => OasisPlay.Setup.Content.List(new[] { kind }));
                        if (f.Count == 0) { ist.Text = Tr("ما فيه شي جديد يتثبّت.", "Nothing new to install."); ib.IsEnabled = true; return; }
                        ist.Text = Tr($"جاري التثبيت ({f.Count})…", $"Installing ({f.Count})…");
                        await Task.Run(() => OasisPlay.Setup.Content.Install(f, (en, ar) => Dispatcher.UIThread.Post(() => ist.Text = Tr(ar, en) + L)));
                        ib.IsEnabled = true;
                    };
                }
            }
            else
            {
            Text(p, Tr($"اختياري: اختار مجلد فيه {u.Item3}، وبرنامج التثبيت {(u.Item4 ? "يثبّتها" : "ينسخها لمجلد التحديثات")} بعد ما يثبّت المحاكي. بعدين تحط الجديد في <مكان التثبيت>/Games/{u.Item2} وتثبّته من برنامج الإعدادات.", $"Optional: choose a folder with {u.Item3}, and the setup {(u.Item4 ? "installs them" : "copies them to the updates folder")} after it installs the emulator. Later, put new ones in <install location>/Games/{u.Item2} and install them from the Settings program."), 14, Gray);
            var ucRow = new WrapPanel { Margin = T("0,6,0,0") }; p.Children.Add(ucRow);
            var pb = Btn(Tr("وين ملفاتها؟ اختار المجلد…", "Where are they? Choose the folder…"), pad: "10,4,10,4"); pb.Margin = T("0,0,8,4"); ucRow.Children.Add(pb);
            var pst = new TextBlock { Margin = T("4,4,0,0"), TextWrapping = TextWrapping.Wrap, Foreground = Gray, Text = contentFrom.TryGetValue(u.Item1, out var cf) ? "✓ " + cf : Tr("ما حددت مجلد (اختياري).", "No folder chosen (optional).") }; ucRow.Children.Add(pst);
            pb.Click += async (_, _) => { var d = await PickFolder(); if (d != null) { contentFrom[u.Item1] = d; pst.Text = "✓ " + d; pst.Foreground = Green; } };
            }
        }
        if (modeCus.IsChecked == true)
        {
            Text(p, Tr("الصورة", "Picture"), 18, White, true, "0,18,0,4");
            var qn = new Dictionary<string, string> { ["high"] = "4K", ["desktop"] = "1440p", ["handheld"] = "1080p", ["small"] = id is "DuckStation" or "Lichii" or "Cemu" ? "720p" : "1080p" }[Hardware.Resolve(Hardware.Auto, id)];
            var row = new DockPanel { Margin = T("0,0,0,4") }; p.Children.Add(row);
            var cardP = new StackPanel(); var card = new Border { Width = 300, Margin = T("16,2,0,0"), Padding = T("14,10,14,10"), CornerRadius = new CornerRadius(10), Background = Box, VerticalAlignment = VerticalAlignment.Top, Child = cardP };
            DockPanel.SetDock(card, Dock.Right); row.Children.Add(card);
            var opts = new StackPanel(); row.Children.Add(opts);
            foreach (var (k, t) in new[] { ("auto", Tr($"حسب جهازك: {qn}", $"By your PC: {qn}")), ("handheld", Tr("دقة 1080p (أخف، أداء أعلى)", "1080p (lighter, faster)")), ("desktop", Tr("دقة 1440p", "1440p")), ("high", Tr("دقة 4K (أوضح، يحتاج كرت قوي)", "4K (sharpest, needs a strong card)")) })
            { var rb = Radio(opts, "q-" + id, t, emuSet[id].quality == k); OnCheck(rb, on => { if (on) { emuSet[id] = (k, emuSet[id].wide); ShowRes(cardP, id, k); } }); }
            ShowRes(cardP, id, emuSet[id].quality);
            if (e["widescreen"] != null)
            {
                var wp = HasPic($"wide-{id}-on.png") ? $"wide-{id}" : "wide";
                var (wbox, wimg) = PicRow(p); ((Control)wbox.Parent!).Margin = T("0,10,0,4"); SetPic(wimg, emuSet[id].wide == true ? wp + "-on" : wp + "-off");
                var ws = new CheckBox { Content = ((string?)e["wideLabel"] ?? Tr("شاشة عريضة 16:9", "Widescreen 16:9")) + L, Margin = T("0,8,0,0"), IsChecked = emuSet[id].wide == true }; wbox.Children.Add(ws);
                OnCheck(ws, on => { emuSet[id] = (emuSet[id].quality, on); SetPic(wimg, on ? wp + "-on" : wp + "-off"); });
                if (e["wideNote"] != null) Text(wbox, (string)e["wideNote"]!, 13, Gray, false, "0,4,0,0");
            }
            if (items.Count > 0)
                Text(p, Tr("لو ما عندك الملفات الحين: كمّل، وبعدين حطها في: ", "If you don't have the files now: go on, and later put them in: ") + string.Join(Tr("، ", ", "), items.Select(i => (string)i["dest"]![0]!).Distinct().Select(d => Tr("<مكان التثبيت>/", "<install location>/") + d.Replace('\\', '/'))), 13, Gray, false, "0,16,0,0");
        }
        return p;
    }

    // ================= pages and moving between them
    void BuildPages()
    {
        var ids = Chosen(); bool custom = modeCus.IsChecked == true; emuPages.Clear();
        var list = settings ? new List<Control> { pWelcome, pPad, pWhere, pPc, pSys } : new List<Control> { pWelcome, pWhere, pSys };
        if (!settings && custom) { list.Add(pPc); if (pHandheld != null) list.Add(pHandheld); }   // "I want to choose myself": the level, then the handheld page
        bool has2d = ids.Any(LookIds.Contains), has3d = ids.Any(Look3dIds.Contains);
        sec2d.IsVisible = has2d; sec3d.IsVisible = has3d;
        if (custom && (has2d || has3d)) list.Add(pLook);
        foreach (var e in catalog.Select(x => x!))
        {
            if (!e["systems"]!.AsArray().Any(s => ids.Contains((string)s!["id"]!))) continue;
            var items = e["files"]!.AsArray().Select(x => x!).Where(f => f["system"] == null || ids.Contains((string)f["system"]!)).ToList();
            // custom and Settings: every chosen emulator's page; the first install on "recommended": none (the BIOS folder on "Where" fills
            // their files, and what is still missing is listed on the systems page and the last page, to add later in Settings)
            if (custom || settings) { var ep = EmuPage(e, items); list.Add(ep); emuPages.Add((e, ep)); }
        }
        // Settings: who plays on this PC and the people to play with online (PlayersPage.cs), after the saves
        if (settings) { pPlayers ??= PlayersPage.Build(this, titles); pRepair ??= Repair.Page(titles, catalog); pStorage ??= Storage.Page(titles, catalog); pBackup ??= Backup.Page(this, titles); pages = list.Concat(new[] { pSaves, pPlayers, pRepair, pBackup, pExtras, pEnd }).ToList(); return; }   // (pRepair: Check and fix, Repair.cs)
        pages = list.Concat(custom ? new[] { pSaves, pExtras, pEnd } : new[] { pSaves, pEnd }).ToList();   // (the extras' defaults are kept when the page is not shown)
    }
    Control? pPlayers, pRepair, pBackup, pStorage;   // (pStorage: Systems and emulators > Storage, Storage.cs)

    void ShowPage()
    {
        if (hub && pages[at] != pEnd) { OpenFor(pages[at]); return; }   // Settings: a page opens in its section
        sv.Content = pages[at]; sv.Offset = default; back.IsEnabled = at > 0 && !running;
        int n = pages.Count; stepText.Text = Tr($"الخطوة {at + 1} من {n} · {titles[pages[at]]}", $"Step {at + 1} of {n} · {titles[pages[at]]}") + L;
        steps.Children.Clear(); for (int k = 0; k < n; k++) steps.Children.Add(new Border { CornerRadius = new CornerRadius(3), Margin = T("2,0,2,0"), Background = k <= at ? Accent : Dim });
        if (pages[at] == pEnd && !running)
        {
            next.Content = settings ? Tr("حفظ", "Save") : Tr("ثبّت", "Install");
            var ids = Chosen(); var names = AllSystems.Where(s => ids.Contains((string)s["id"]!)).Select(s => (string)s["name"]!).ToList();
            var missing = catalog.Select(x => x!).Where(e => e["systems"]!.AsArray().Any(s => ids.Contains((string)s!["id"]!))).SelectMany(e => e["files"]!.AsArray().Select(f => f!))
                .Where(f => (bool?)f["required"] == true && (f["system"] == null || ids.Contains((string)f["system"]!)) && !Have().ContainsKey((string)f["id"]!) && !(found.TryGetValue((string)f["id"]!, out var h) && h.Count > 0)).Select(f => (string)f["label"]!).ToList();
            foreach (var b in biosPicks) b.IsVisible = missing.Count > 0;
            summary.Text = Tr($"المكان: {L}{rootBox.Text}{L}\nالألعاب: {L}{gamesBox.Text}{L}\nالإعدادات: {(modeCus.IsChecked == true ? "مخصص" : "موصى به")}\nالأجهزة ({names.Count}): {string.Join("، ", names)}", $"Location: {L}{rootBox.Text}{L}\nGames: {L}{gamesBox.Text}{L}\nSettings: {(modeCus.IsChecked == true ? "Custom" : "Recommended")}\nSystems ({names.Count}): {string.Join(", ", names)}")
                + SaveSummary()   // where the saves go, and (the setup) the saves from before that will be copied in
                + (missing.Count > 0 ? Tr($"\n\nناقص، وتقدر تحطه بعدين من الإعدادات، قسم الأجهزة والمحاكيات: {string.Join("، ", missing)}", $"\n\nMissing; you can add it later in Settings, Systems and emulators: {string.Join(", ", missing)}") : Tr("\n\nكل الملفات المطلوبة محددة.", "\n\nAll the required files are chosen."));
        }
        else if (!running) next.Content = Tr("التالي", "Next");
    }

    async Task Next()
    {
        if (finished) { Close(); return; }
        var pg = pages[at];
        if (!await PageOk(pg)) return;
        if (pg != pEnd) { at++; ShowPage(); return; }
        await Install();
    }
    // a page's choices are fine to go on (or to save, in Settings); if not it says why and gives false
    async Task<bool> PageOk(Control pg)
    {
        if (pg == pWhere && !(rootBox.Text ?? "").Trim().StartsWith('/')) { await Msg(Tr("اختار مكان التثبيت", "Choose the install location")); return false; }
        // (Settings: the saves place as it was saved before is not checked again, so another setting is saved at once: 0.24.1 waited for a check)
        var (svNow, svFolderNow) = settings ? SaveBackup.Config() : ("", "");
        var svPicked = saveRadios.FirstOrDefault(x => x.Value.IsChecked == true).Key ?? "None";
        bool savesSame = settings && svPicked == svNow && (svPicked != "Folder" || (saveBox.Text ?? "").Trim() == svFolderNow);
        if (pg == pSaves && !savesSame)   // the checks again: a failed one (folder not reachable, no write) waits here
        {
            if (saveChecksRunning) { await Msg(Tr("لسا نفحص مكان ملفات الحفظ. انتظر لين يخلص الفحص، وبعدها اضغط \"التالي\".", "Still checking where the saves go. Wait until the check finishes, then press \"Next\".")); return false; }
            var bad = saveChecks.FirstOrDefault(c => c.Ok == false);
            if (bad != null) { await Msg(Tr($"مكان ملفات الحفظ للحين ما يشتغل:\n\n{bad.Text}{(bad.Path != null ? "\n" + bad.Path : "")}\n\nاضغط الزر اللي جنبه عشان تصلّحه، أو اختار \"على هالجهاز بس\".", $"Where the saves go doesn't work yet:\n\n{bad.Text}{(bad.Path != null ? "\n" + bad.Path : "")}\n\nPress the button next to it to fix it, or choose \"On this PC only\".")); return false; }
        }
        if (pg == pExtras && raOn.IsChecked == true && !await RaLogin()) return false;
        if (pg == pSys) { if (Chosen().Count == 0) { await Msg(Tr("اختار جهاز واحد على الأقل", "Choose at least one system")); return false; } BuildPages(); }
        if (pg == pPc && !settings) { BuildPages(); if (!pages.Contains(pPc)) at = pages.IndexOf(pSys); }   // (back on "Recommended" there: the pages of "choose myself" go away; "Next" goes on after the systems)
        return true;
    }

    // RetroAchievements: the password only goes to retroachievements.org, for a sign-in token
    async Task<bool> RaLogin()
    {
        var u = raUser.Text?.Trim() ?? "";
        if (u == "") { await Msg(Tr("اكتب اسم المستخدم حق RetroAchievements، أو طفّ الإنجازات", "Type your RetroAchievements username, or turn achievements off")); return false; }
        if (raToken != "" && string.IsNullOrEmpty(raPass.Text)) return true;
        if (string.IsNullOrEmpty(raPass.Text)) { await Msg(Tr("اكتب كلمة المرور حق RetroAchievements", "Type your RetroAchievements password")); return false; }
        try
        {
            var pass = raPass.Text!;
            var j = JsonNode.Parse(await Task.Run(() => Net.PostForm("https://retroachievements.org/dorequest.php", new Dictionary<string, string> { ["r"] = "login2", ["u"] = u, ["p"] = pass })));
            if (j?["Success"]?.GetValue<bool>() != true || j["Token"] == null) { await Msg(Tr("ما قدرت أسجّل دخول: اسم المستخدم أو كلمة المرور غلط.", "Couldn't sign in: the username or password is wrong.")); return false; }
            raToken = (string)j["Token"]!; raUser.Text = (string?)j["User"] ?? u; raPass.Text = ""; return true;
        }
        catch { await Msg(Tr("ما قدرت أوصل لـ RetroAchievements. تأكد من الإنترنت، أو طفّ الإنجازات وكمّل.", "Couldn't reach RetroAchievements. Check the internet, or turn achievements off and go on.")); return false; }
    }

    // ================= install: the choices to Installer, its steps shown here
    async Task Install()
    {
        if (biosTimer.IsEnabled) { biosTimer.Stop(); ScanBios(); }
        for (int i = 0; i < 1200 && biosBusy; i++) await Task.Delay(100);
        try { SaveMenuLook(); } catch { }
        var ids = Chosen(); bool custom = modeCus.IsChecked == true;
        var emus = catalog.Select(x => x!).Where(e => e["systems"]!.AsArray().Any(s => ids.Contains((string)s!["id"]!))).ToList();
        var set = new JsonObject();
        foreach (var e in emus)
        {
            string id = (string)e["id"]!; var (q, w) = custom && emuSet.TryGetValue(id, out var v) ? v : ("auto", (bool?)e["widescreen"]);
            var o = new JsonObject { ["quality"] = q, ["widescreen"] = w }; if (id == "RPCS3") o["online"] = rpcnOn; if (id == "Lichii") o["online"] = nxOn; set[id] = o;
        }
        set["_vsync"] = new JsonObject { ["on"] = vsyncBox.IsChecked == true };   // (both modes)
        set["_look"] = custom ? new JsonObject { ["mode"] = "custom", ["aspect2d"] = look["aspect2d"], ["shader2d"] = look["shader2d"], ["wide3d"] = wide3d, ["shader3d"] = look["shader3d"] }
                              : new JsonObject { ["mode"] = "recommended", ["aspect2d"] = "4:3", ["shader2d"] = "off", ["wide3d"] = false, ["shader3d"] = "off" };
        var prof = profRadios.FirstOrDefault(k => k.Value.IsChecked == true).Key;
        var sel = new Selection
        {
            Root = rootBox.Text!.Trim().TrimEnd('/'), Games = gamesBox.Text?.Trim().TrimEnd('/') ?? "", GameFolders = GameFolders(ids), Systems = ids,
            FromKind = fromPath != "" ? fromKind : "", FromPath = fromPath, FromName = fromName,
            Emulators = emus.SelectMany(e => e["updater"]!.AsArray().Select(x => (string)x!)).Distinct().ToList(),
            Cores = emus.SelectMany(e => e["cores"]!.AsArray().Select(x => (string)x!)).Concat(emus.SelectMany(e => e["systems"]!.AsArray()).Where(s => ids.Contains((string)s!["id"]!) && s!["core"] != null).Select(s => (string)s!["core"]!)).Distinct().ToList(),
            Assets = emus.SelectMany(e => e["assets"]?.AsArray().Select(x => (string)x!) ?? Enumerable.Empty<string>()).Distinct().ToList(),
            Files = emus.SelectMany(e => e["files"]!.AsArray().Select(f => f!)).Where(f => found.TryGetValue((string)f["id"]!, out var h) && h.Count > 0)
                .Select(f => new PickedFiles((string)f["id"]!, found[(string)f["id"]!], f["dest"]!.AsArray().Select(d => ((string)d!).Replace('\\', '/')).ToList(), (string?)f["post"], (bool?)f["setsPcsx2Bios"] == true)).ToList(),
            Settings = set, Profile = custom && prof != null && prof != Hardware.Auto ? prof : "", Saves = saveRadios.First(k => k.Value.IsChecked == true).Key, SaveFolder = saveBox.Text?.Trim() ?? "",
            Media = mediaBox.IsChecked == true, ShowFps = fpsBox.IsChecked == true, Steam = steamHere && steamBox.IsChecked == true,
            RaUser = raOn.IsChecked == true && raToken != "" ? raUser.Text!.Trim() : "", RaToken = raOn.IsChecked == true ? raToken : "", Content = new(contentFrom), Modify = settings,
            Import = settings ? new() : importChecks.Where(c => c.box.IsChecked == true).Select(c => c.src).ToList()   // (Settings copies them right away)
        };
        running = true; next.IsEnabled = false; back.IsEnabled = false; quit.IsEnabled = false; next.Content = "…"; logBox.IsVisible = true; endTitle.Text = (settings ? Tr("جاري الحفظ", "Saving") : Tr("جاري التثبيت", "Installing")) + L;
        var inst = new Installer(sel);
        barRow.IsVisible = true; instBar.Value = 0; instBar.Foreground = Accent; SetBar(0);
        int barStep = 0; var barT0 = DateTime.Now;
        string stepText = ""; var textT0 = DateTime.Now;
        inst.Step += (n, ar) => Dispatcher.UIThread.Post(() => { stepText = Tr($"الخطوة {n} من {Installer.Steps}: {ar}", $"Step {n} of {Installer.Steps}: {ar}"); textT0 = DateTime.Now; status.Text = stepText + L; if (n != barStep) { barStep = n; barT0 = DateTime.Now; SetBar((n - 1) * 100.0 / Installer.Steps); } });
        var barTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };   // the steps before it full, this one creeping towards 90% of its part
        barTimer.Tick += (_, _) =>
        {
            if (barStep > 0) SetBar(((barStep - 1) + 0.9 * (1 - Math.Exp(-(DateTime.Now - barT0).TotalSeconds / 60))) / Installer.Steps * 100);
            // a long part (the saves from the cloud, the PS3 system) shows its time going up, so it does not look stuck
            var sec = (int)(DateTime.Now - textT0).TotalSeconds;
            if (stepText != "" && sec >= 15) status.Text = stepText + "\n" + Tr($"⏳ شغّال، صار له {sec / 60}:{sec % 60:00}", $"⏳ Still working: {sec / 60}:{sec % 60:00}") + L;
        };
        barTimer.Start();
        inst.Line += s => Dispatcher.UIThread.Post(() => { logBox.Text = string.Join("\n", ((logBox.Text ?? "") + "\n" + s).Split('\n').TakeLast(14)).Trim('\n'); logBox.CaretIndex = logBox.Text.Length; });
        string? err = await Task.Run(inst.Run);
        if (err == null && !settings && pHandheld != null) try { Handheld.Save(HandheldChoices(), rootBox.Text!.Trim()); } catch (Exception x) { Ui.Log("handheld: " + x.Message); }   // the handheld step's choices (Settings writes its own)
        barTimer.Stop(); if (err == null) { SetBar(100); instBar.Foreground = Green; }
        finished = true; next.IsEnabled = true; next.Content = Tr("إغلاق", "Close");
        // from the games screen: back to the games by itself (Players.SettingsFromGames opens them when this window closes)
        if (FromGames && err == null) { next.Content = Tr("ارجع للعب", "Back to games"); DispatcherTimer.RunOnce(Close, TimeSpan.FromSeconds(1.5)); }
        if (err == null && !settings && (gamesBox.Text?.Trim() ?? "") is { Length: > 0 } ag) { agText.Text = Tr($"تبي تضيف ألعاب؟ حطها في {ag} في مجلد جهازها، وتطلع لك لحالها أول ما تفتح البرنامج.", $"Want to add games? Put them in {ag}, in their system's folder, and they show up by themselves when you open the program.") + L; addGames.IsVisible = true; }
        if (err == null) { endTitle.Text = (settings ? Tr("انحفظت الإعدادات", "Settings saved") : Tr("خلص التثبيت", "Install finished")) + L; status.Text = Tr("افتح \"Oasis Play\" من قائمة البرامج أو سطح المكتب للعب، و \"Oasis Play - Settings\" للإعدادات. الملفات الناقصة حطها في مجلد BIOS (كل مجلد فيه ملف يشرح).", "Open \"Oasis Play\" from the apps menu or the desktop to play, and \"Oasis Play - Settings\" for settings. Put missing files in the BIOS folder (each folder has a file that explains).") + L; }
        else status.Text = (settings ? Tr("صار خطأ: ", "Something went wrong: ") + err + Tr("\nجرّب مرة ثانية. لو تكرر، اقفل الإعدادات وافتحها من جديد، أو اكتب لنا في صفحة المشاكل في GitHub مع هالرسالة.", "\nTry again. If it happens again, close Settings and open them again, or tell us on the GitHub Issues page with this message.") : Tr("التثبيت ما كمل: ", "The install didn't finish: ") + err + Tr("\nشغّل برنامج التثبيت مرة ثانية بنفس الاختيارات، وما يضيع شي من اللي انثبت. لو تكرر، اكتب لنا في صفحة المشاكل في GitHub مع هالرسالة.", "\nRun the setup again with the same choices; nothing already installed is lost. If it happens again, tell us on the GitHub Issues page with this message.")) + L;
        if (FromGames && err == null) status.Text = Tr("جاري الرجوع للعب…", "Going back to the games…") + L;
        else if (inst.Notes.Count > 0) status.Text += "\n\n" + string.Join("\n", inst.Notes) + L;   // what is still needed on this system (e.g. Flatpak)
    }

    // ================= Settings: this PC's choices (Tools/installed.json, emu-settings.json, retroachievements.json; ~/.config/oasis-play)
    void LoadCurrent()
    {
        var tools = Path.Combine(Paths.Root, "Tools");
        try { curSystems = JsonNode.Parse(File.ReadAllText(Path.Combine(tools, "installed.json")))!["systems"]!.AsArray().Select(x => (string)x!).ToHashSet(); } catch { }
        try
        {
            var es = JsonNode.Parse(File.ReadAllText(Path.Combine(tools, "emu-settings.json")))!.AsObject();
            foreach (var (k, v) in es)
            {
                if (k == "_vsync") { curVsync = (bool?)v!?["on"] != false; continue; }
                if (k == "_look") { curCustom = (string?)v!["mode"] == "custom"; foreach (var lk in new[] { "aspect2d", "shader2d", "shader3d" }) if (v[lk] != null) look[lk] = (string)v[lk]!; wide3d = (bool?)v["wide3d"] == true; continue; }
                emuSet[k] = ((string?)v!["quality"] ?? "auto", (bool?)v["widescreen"]);
                if (k == "RPCS3") rpcnOn = (bool?)v["online"] == true;
                if (k == "Lichii" && v["online"] != null) { nxOn = (bool?)v["online"] == true; nxPicked = true; }
            }
        }
        catch { }
        try { curProfile = File.ReadAllText(Path.Combine(Paths.Config, "profile.txt")).Trim(); } catch { }
        curFps = !File.Exists(Path.Combine(Paths.Config, "fps-off.txt"));
        try { var ra = JsonNode.Parse(File.ReadAllText(Path.Combine(tools, "retroachievements.json")))!; curRaUser = (string?)ra["user"] ?? ""; raToken = (string?)ra["token"] ?? ""; } catch { }
    }
    /// an emulator's own window, for what Oasis Play does not set (graphic packs, extra options...)
    static System.Diagnostics.ProcessStartInfo? OwnSettings(string id)
    {
        if (id.StartsWith("RA-") || id == "PPSSPP") return Paths.HasFlatpak ? new("flatpak", "run org.libretro.RetroArch") : null;
        if (id == "Dolphin") return Paths.HasFlatpak ? new("flatpak", "run org.DolphinEmu.dolphin-emu") : null;
        var exe = Paths.Emu(id + ".AppImage"); if (!File.Exists(exe)) return null;
        var psi = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false }; Paths.AppImageEnv(psi);
        if (id == "Lichii") psi.Environment["QT_QPA_PLATFORM"] = "xcb";
        return psi;
    }

    // ================= checking the look without clicking: setup --custom --page N --shot file.png (and --all for every system)
    // --shot-page: the whole page (all of it, also what is below the window's edge) on the window's background
    void ShotPage(string f)
    {
        if (sv.Content is not Control pg) return;
        using var rtb = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize((int)pg.Bounds.Width, (int)pg.Bounds.Height), new Vector(96, 96));
        rtb.Render(pg); rtb.Save(f);
    }
    void TestHooks()
    {
        var a = App.Args;
        if (a.Contains("--custom")) modeCus.IsChecked = true;
        if (a.Contains("--none")) foreach (var id in sysTiles.Keys.ToList()) SetTile(id, false);
        if (a.Contains("--all")) foreach (var id in sysTiles.Keys.ToList()) SetTile(id, true);   // every system ticked (Settings: also the ones not picked before)
        var pg = a.SkipWhile(x => x != "--page").Skip(1).FirstOrDefault();
        if (pg != null && int.TryParse(pg, out var n))
        {
            if (n > 5) BuildPages();
            at = Math.Clamp(n - 1, 0, pages.Count - 1); ShowPage();
        }
        // --page saves [--saves None|Folder] [--savefolder <path>]: the saves page with a choice and its checks
        var sf = a.SkipWhile(x => x != "--savefolder").Skip(1).FirstOrDefault(); if (sf != null) saveBox.Text = sf;
        var sv = a.SkipWhile(x => x != "--saves").Skip(1).FirstOrDefault(); if (sv != null && saveRadios.TryGetValue(sv, out var svr)) svr.IsChecked = true;
        if (pg is "saves" or "saves:end") { BuildPages(); at = pages.IndexOf(pSaves); ShowPage(); ShowSaveChecks(); if (pg == "saves:end") Opened += (_, _) => DispatcherTimer.RunOnce(() => this.sv.Offset = new Vector(0, this.sv.Extent.Height), TimeSpan.FromSeconds(3)); }   // saves:end: its bottom (the saves from before; with --shot-wait 4000)
        if (pg is "pad" or "pad:end" && settings) { OpenFor(pPad); if (pg == "pad:end") Opened += (_, _) => DispatcherTimer.RunOnce(() => this.sv.Offset = new Avalonia.Vector(0, 100000), TimeSpan.FromMilliseconds(300)); }   // settings --page pad[:end]: the controller page (the menu look at the end)
        if (pg == "players" && settings) { BuildPages(); at = pages.IndexOf(pPlayers!); ShowPage(); }   // settings --page players: the Players page
        if (pg == "backup" && settings) { BuildPages(); at = pages.IndexOf(pBackup!); ShowPage(); }   // settings --page backup: the Backup page
        if (pg == "emus" && settings) ShowEmus();
        if (pg == "folders" && settings) { ShowEmus(); OpenFolders(); }   // settings --page folders: Systems and emulators > Folders
        if (pg == "storage" && settings) { ShowEmus(); OpenStorage(); }   // settings --page storage: Systems and emulators > Storage   // settings --page emus: "Systems and emulators" (SettingsHub.cs)
        if (pg is "handheld" or "handheld:end" && settings && pHandheld != null) { OpenFor(pHandheld); if (pg == "handheld:end") Opened += (_, _) => DispatcherTimer.RunOnce(() => this.sv.Offset = new Avalonia.Vector(0, 100000), TimeSpan.FromMilliseconds(300)); }   // settings --page handheld[:end] (OASIS_FAKE_HANDHELD=device on a PC without a battery)
        if (pg == "repair" && settings) { BuildPages(); at = pages.IndexOf(pRepair!); ShowPage(); if (a.Contains("--fix")) Opened += (_, _) => DispatcherTimer.RunOnce(() => Repair.TestFix?.Invoke(), TimeSpan.FromSeconds(2)); }   // settings --page repair [--fix]: Check and fix (--fix: presses "Fix")
        var tpl = a.SkipWhile(x => x != "--player").Skip(1).FirstOrDefault();   // settings --page players --player <id | new> / --playstats: that window opens (to check the look)
        if (pg == "players" && settings && (tpl != null || a.Contains("--playstats"))) Opened += (_, _) => DispatcherTimer.RunOnce(() => PlayersPage.Test(tpl), TimeSpan.FromMilliseconds(800));
        if (pg?.StartsWith("emu:") == true) { BuildPages(); var ep = pages.FirstOrDefault(x => titles.TryGetValue(x, out var tn) && tn == pg[4..]); if (ep != null) { at = pages.IndexOf(ep); ShowPage(); if (a.Contains("--down")) Opened += (_, _) => DispatcherTimer.RunOnce(() => this.sv.Offset = new Vector(0, this.sv.Extent.Height), TimeSpan.FromMilliseconds(700)); } }   // --page emu:Lichii [--down]: an emulator's page by its name (--down: scrolled to its end)
        var root = a.SkipWhile(x => x != "--root").Skip(1).FirstOrDefault();
        if (root != null) { rootBox.Text = root; gamesBox.Text = Path.Combine(root, "Games"); }
        var bios = a.SkipWhile(x => x != "--bios").Skip(1).FirstOrDefault(); if (bios != null) biosBox.Text = bios;
        var gfo = a.SkipWhile(x => x != "--games").Skip(1).FirstOrDefault(); if (gfo != null) gamesBox.Text = gfo;   // the games folder of the first step (read as if typed)   // the BIOS folder of the first step (looked through as if typed)
        var from = a.SkipWhile(x => x != "--files").Skip(1).FirstOrDefault();   // as if "where are your files?" was answered with this folder on every page
        if (from != null) foreach (var it in catalog.SelectMany(e => e!["files"]!.AsArray()).Select(x => x!)) { var hits = FindFiles(it, from); if (hits.Count > 0) found[(string)it["id"]!] = hits; }
        if (a.Contains("--go")) Opened += async (_, _) => { for (int i = 0; i < 300 && ((gfo != null && gameScan == null) || (!settings && !foundDone)); i++) await Task.Delay(200); BuildPages(); at = pages.Count - 1; ShowPage(); await Install(); Ui.Log("setup test: " + status.Text); Close(); };   // install with the defaults, then close
        var gf = a.SkipWhile(x => x != "--gamefiles").Skip(1).FirstOrDefault();   // --gamefiles <emulator> [--select N]: its Game files window (with --shot: a picture of it)
        if (gf != null)
        {
            Opened += (_, _) =>
            {
                var e = catalog.First(x => (string)x!["id"]! == gf)!;
                var w = new GameFilesWindow(e["systems"]!.AsArray().Select(s => (string)s!["id"]!).ToArray(), (string)e["name"]!);
                if (int.TryParse(a.SkipWhile(x => x != "--select").Skip(1).FirstOrDefault(), out var n)) w.Opened += (_, _) => DispatcherTimer.RunOnce(() => w.Select(n), TimeSpan.FromMilliseconds(800));
                if (a.Contains("--cover-info"))   // --cover-info [name]: the selected game's "Cover and info", looked for by itself (with that name), then pictures and close
                {
                    GameFilesWindow.AutoCover = true; var cn = a.SkipWhile(x => x != "--cover-info").Skip(1).FirstOrDefault(); if (cn != null && !cn.StartsWith("--")) GameFilesWindow.AutoCoverName = cn;
                    w.Opened += async (_, _) =>
                    {
                        await Task.Delay(2000); w.CoverInfoSelected();
                        for (int i = 0; i < 600 && !w.EmuDone; i++) await Task.Delay(1000);
                        await Task.Delay(800); if (Shot.File is { } f4) Shot.Save(w, f4); w.Close(); Close();
                    };
                }
                else if (a.Contains("--pick-emu"))   // --pick-emu: the selected game to its other emulator (download, settings, messages answered by themselves), then a picture and close
                {
                    GameFilesWindow.AutoAnswer = true;
                    w.Opened += async (_, _) =>
                    {
                        await Task.Delay(2000); w.PickOtherEmu();
                        for (int i = 0; i < 600 && !w.EmuDone; i++) await Task.Delay(1000);
                        await Task.Delay(800); if (Shot.File is { } f3) Shot.Save(w, f3); w.Close(); Close();
                    };
                }
                else if (Shot.File is { } f2) w.Opened += (_, _) => DispatcherTimer.RunOnce(() => { Shot.Save(w, f2); w.Close(); Close(); }, TimeSpan.FromMilliseconds(3000));
                w.ShowDialog(this);
            };
            return;
        }
        // settings --lang-switch: the other language's button pressed after 2 seconds, as a person does (the window opening again: no code, same place)
        if (a.Contains("--lang-switch") && langRowCtl != null) Opened += (_, _) => DispatcherTimer.RunOnce(() => langRowCtl.GetLogicalDescendants().OfType<Button>().First(x => !x.Classes.Contains("main")).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)), TimeSpan.FromSeconds(2));
        var walk = a.SkipWhile(x => x != "--walk").Skip(1).FirstOrDefault();   // settings --walk <log> [--walk-save]: every option of every section pressed and put back (SettingsHub.cs)
        if (walk != null && settings) { Opened += async (_, _) => await Walk(walk, a.Contains("--walk-save")); return; }
        var wiz = a.SkipWhile(x => x != "--wizwalk").Skip(1).FirstOrDefault();   // setup --wizwalk <log>: the steps up to "Ready to install" (SettingsHub.cs)
        if (wiz != null && !settings) { Opened += async (_, _) => await WizWalk(wiz); return; }
        // setup --padtest [--shot f --wait s]: "Try your controller" opens by itself (a picture of it after s seconds, then both close)
        if (a.Contains("--padtest")) { Opened += async (_, _) => { var t = new PadTest(this); if (Shot.File is { } pf) t.Opened += (_, _) => DispatcherTimer.RunOnce(() => { Shot.Save(t, pf); t.Close(); Close(); }, TimeSpan.FromSeconds(double.TryParse(a.SkipWhile(x => x != "--wait").Skip(1).FirstOrDefault(), out var pw) ? pw : 2)); await t.ShowDialog(this); }; return; }
        if (Shot.File is { } f) Opened += (_, _) => DispatcherTimer.RunOnce(() => { if (a.Contains("--shot-page")) ShotPage(f); else Shot.Save(this, f); Close(); }, TimeSpan.FromSeconds(double.TryParse(a.SkipWhile(x => x != "--wait").Skip(1).FirstOrDefault(), out var ws) ? ws : 1.5));   // --wait <seconds>: checks that take a while (the saves page)
    }
}
