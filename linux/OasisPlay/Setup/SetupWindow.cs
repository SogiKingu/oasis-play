// The Oasis Play setup and Settings, Windows and Linux (it replaced the PowerShell setup, installer/Install.ps1, in 0.27: the "as Install.ps1"
// notes below say what was kept the same as it), page by page, same words, colors and pictures.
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

public partial class SettingsView : UserControl
{
    // ---- the host: a window of its own (SetupHostWindow: the first install, "oasis-play settings") or the games window (a layer in it)
    readonly ISettingsHost host;
    /// the window it is in (dialogs' owner, pickers)
    Window Win => host.Window;
    /// Settings inside the games window (LibraryWindow): set before the view is made there
    public static bool InGames;
    /// a new view in place of one whose look changed (SetupHostWindow.Rebuild): the test hooks ran in the first one already
    public static bool Rebuilding;
    /// the setup's page for the view made again (ReLook), -1: none
    static int CarryPage = -1;
    /// SetupHostWindow.Rebuild: the setup's page the old view was on
    public void TakeCarry()
    {
        int p = CarryPage; CarryPage = -1;
        if (p <= 0 || settings || p >= pages.Count) return;
        at = p; ShowPage();
    }
    static readonly Dictionary<Window, SettingsView> live = new();
    /// the Settings shown in this window (a dialog's owner to its Settings), else null
    public static SettingsView? Of(Window? w) => w != null && live.TryGetValue(w, out var v) && v.IsEffectivelyVisible ? v : null;
    /// the host showed it (its window opened, or the games showed it the first time): the test hooks wait for it
    public event EventHandler? Opened;
    bool openedOnce;
    public void RaiseOpened() { if (openedOnce) return; openedOnce = true; Opened?.Invoke(this, EventArgs.Empty); }
    /// Close: the window closes, or the games come back
    void Close() => host.CloseView(false);
    bool dropped;
    /// the host is done with it (a new one takes its place): its error handler and timers stop
    public void Drop() { dropped = true; if (onError != null) Dispatcher.UIThread.UnhandledException -= onError; onError = null; if (live.TryGetValue(Win, out var v) && v == this) live.Remove(Win); }
    /// a saved Settings (its last page shown): the host makes a new one next time
    public bool Finished => finished || thrownAway;
    bool thrownAway;   // ("Don't save" while leaving: the choices go with the view)
    /// the host's way back (○ / B, Esc in the games window): back a page, or to the games
    public void Back() { if (finished && !settings && !FromGames && !instFailed) { Close(); return; } Guard(HubBack); }   // (the setup's end: "Close")
    /// a section by its key (emus, play, saves, players, look, extras, repair, updates)
    public void GoTo(string key) => Guard(() => GoSection(key));
    /// the section shown (its key)
    public string SectionKey => curKey == "" || tabPages == null || tabAt <= 0 ? curKey : curKey + "#" + tabAt;   // ("look#1": and its tab)

    // the colours (the 2026 redesign, Mango's: the games screen's): charcoal night, sand for what is chosen or pressed,
    // a warmer coral only for a warning; teal (Sand, Green) for what worked. (Until 0.27: navy night and teal for chosen; then cool white and blue-grey text, now the games' warm ones.)
    // (not readonly: Recolor makes them again when the look changes inside the games window)
    // (the light look: ink on white cards with warm lines, as the light mockups; these were left dark before: a dark box in the light setup)
    static IBrush NB(string night, string day) => Ui.Day ? new SolidColorBrush(Skin.Parse(day)) : Ui.B(night);
    public static IBrush White = NB("#F4F1EC", "#1A1D25"), Gray = NB("#B9B2A8", "#4A443D"), Green = Ui.B("#6FE0B0"), Amber = Ui.B("#FF9A6B"), Sand = Ui.B("#5FE0D2"),
        Accent = Ui.B("#FFB062"),
        Box = NB("#1A1D25", "#FFFFFF"), Dim = NB("#2E323C", "#D6D0C5"), BtnBg = NB("#262A33", "#F7F4EF"), BtnLine = NB("#3A3F4B", "#D6D0C5"), Dark = Ui.B(Ui.Day ? "#22252D" : "#111318"), TileOn = NB("#262A33", "#FBEBDD");
    /// the colours above again, for the look in Ui.Day now (the games window: dark or light picked after they were first made)
    public static void Recolor()
    {
        White = NB("#F4F1EC", "#1A1D25"); Gray = NB("#B9B2A8", "#4A443D"); Green = Ui.B("#6FE0B0"); Amber = Ui.B("#FF9A6B"); Sand = Ui.B("#5FE0D2"); Accent = Ui.B("#FFB062");
        Box = NB("#1A1D25", "#FFFFFF"); Dim = NB("#2E323C", "#D6D0C5"); BtnBg = NB("#262A33", "#F7F4EF"); BtnLine = NB("#3A3F4B", "#D6D0C5"); Dark = Ui.B(Ui.Day ? "#22252D" : "#111318"); TileOn = NB("#262A33", "#FBEBDD");
    }
    const string L = "‎", R = "‏";
    static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    readonly JsonArray catalog;
    readonly List<Control> pagesAll = new(); List<Control> pages = new(); int at;
    readonly Dictionary<Control, string> titles = new();
    readonly TextBlock stepText; readonly UniformGrid steps; readonly ScrollViewer sv; readonly Button next, back, quit;
    bool running, finished, instFailed; string instNotes = "";

    // choices
    TextBox rootBox = null!, gamesBox = null!, saveBox = null!, raUser = null!, raPass = null!;
    TextBlock spaceText = null!;
    RadioButton modeRec = null!, modeCus = null!; bool profPick;
    readonly Dictionary<string, RadioButton> profRadios = new(), saveRadios = new();
    Action ShowSaveChecks = () => { }; List<SaveBackup.Check> saveChecks = new(); bool saveChecksRunning;   // the saves page: its checks, shown again on each change
    readonly List<(CheckBox box, ImportSaves.Source src)> importChecks = new();   // the saves page: saves from the emulators of before, ticked
    // the "Ready to install" page's saves lines (the same as Windows' Get-SaveSummary)
    string SaveSummary()
    {
        var k = saveRadios.FirstOrDefault(x => x.Value.IsChecked == true).Key ?? "None";
        string where = k switch { "OneDrive" => "OneDrive", "GoogleDrive" => "Google Drive", "Dropbox" => "Dropbox", "Folder" => Tr("سيرفر أو مجلد شبكة: ", "A server or network folder: ") + L + (saveBox.Text?.Trim() ?? "") + L, _ => Tr("على هالجهاز بس", "On this PC only") };
        var s = Tr("\nملفات الحفظ: ", "\nSaves: ") + where;
        var imp = importChecks.Where(c => c.box.IsChecked == true).Select(c => c.src.name).Distinct().ToList();   // (one emulator found in several places: its name once)
        if (!settings && imp.Count > 0) s += Tr("\nملفات حفظ من قبل تنتسخ: " + string.Join("، ", imp), "\nSaves from before, copied in: " + string.Join(", ", imp));
        return s;
    }

    // ----- the Saves page's "Saves from emulators you had before" (ImportSaves.cs; Windows: installer/ImportSaves.ps1): found when the
    // page is made, one tick per emulator folder. The setup copies the ticked ones at the end of the install; Settings copies them right away.
    void BuildImport(StackPanel page)
    {
        // (Settings: a box of the new look, its own box among the page's, at the shared sizes; the setup: its small box as before)
        var sp = new StackPanel();
        var bx = settings ? new Border { Background = ShPanel, BorderBrush = ShLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Ds.RBox), Padding = new Thickness(Ds.BoxPadX, Ds.BoxPadY), Margin = new Thickness(0, 0, 0, Ds.BoxGap), Child = sp }
            : new Border { Background = Box, CornerRadius = new CornerRadius(8), Padding = T("14,10,14,12"), Margin = T("0,18,0,0"), Child = sp };
        if (settings) bx.Classes.Add("kbox");
        page.Children.Add(bx);
        Text(sp, Tr("ملفات حفظ من محاكيات كانت عندك قبل", "Saves from emulators you had before"), settings ? Ds.BoxTitle : 16, ShText, true, "0,0,0,4");
        var msg = Text(sp, Tr("نشوف إذا فيه ملفات حفظ من محاكيات ثانية في جهازك …", "Looking for saves from other emulators on this PC …"), settings ? Ds.Small : 14, ShText2, false, "0,0,0,6");
        var list = new StackPanel(); sp.Children.Add(list);
        var note = Text(sp, Tr("تنتسخ وما تنحذف: المحاكي القديم يبقى زي ما هو. ولو اللعبة لها ملف حفظ في Oasis Play، يبقى الأحدث، والثاني ينحفظ في مجلد Backups.", "They are copied, not moved: the old emulator keeps them. If Oasis Play has a save for the same game, the newer one stays and the other is kept in the Backups folder."), settings ? Ds.Small : 13, ShText2, false, "0,6,0,0"); note.IsVisible = false;
        var row = new WrapPanel { Margin = T("0,8,0,0") }; sp.Children.Add(row);
        // the setup: the list folded, as the mockup su-4-saves draws it ("See them" opens it, and closes it again)
        Button? show = null;
        if (!settings)
        {
            show = Btn(Tr("شوفها", "See them"), pad: "12,4,12,4"); show.Margin = T("0,0,10,0"); show.IsVisible = false; row.Children.Add(show);
            show.Click += (_, _) => { bool open = !list.IsVisible; list.IsVisible = open; note.IsVisible = open; show.Content = open ? Tr("خبّها", "Hide them") : Tr("شوفها", "See them"); };
        }
        var more = Btn(Tr("دوّر في مجلد ثاني", "Look in another folder"), pad: "12,4,12,4"); row.Children.Add(more);
        ComboBox? who = null; Button? go = null;
        if (settings)
        {
            var (own, _, pl) = Players.Load(); var here = pl.Where(p => p.where != "online").ToList();
            if (own && here.Count > 1)
            {
                row.Children.Add(new TextBlock { Text = Tr("لـ:", "For:"), Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center, Margin = T("14,0,6,0") });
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
                else { msg.Text = Tr("ما لقينا ملفات حفظ من محاكيات ثانية في جهازك. لو محاكيك القديم في مجلد ثاني، اضغط «دوّر في مجلد ثاني» واختاره.", "No saves from other emulators found on this PC. If your old emulator is in another folder, press \"Look in another folder\" and choose it."); msg.Foreground = ShText2; }
                note.IsVisible = false; if (go != null) go.IsVisible = false; if (show != null) show.IsVisible = false; return;
            }
            msg.Text = settings ? Tr("لقينا ملفات حفظ في جهازك من محاكيات ثانية. اختر اللي تبي تنسخه لـ Oasis Play:", "We found saves from other emulators on this PC. Choose what to copy into Oasis Play:")
                                : Tr("لقينا ملفات حفظ في جهازك من محاكيات ثانية. اللي تختاره ينتسخ لـ Oasis Play في آخر التثبيت:", "We found saves from other emulators on this PC. What you choose is copied into Oasis Play at the end of the install:");
            msg.Text += L;   // (a right-to-left mark: the colon after "Oasis Play" stays at the end)
            msg.Foreground = ShText;
            foreach (var s in found)
            {
                // three lines: the name, what it has (Arabic words only: an English name and numbers in one Arabic line came out of order), its folder
                var what = new List<string>();
                if (s.saves > 0) what.Add(Tr(s.saves == 1 ? "ملف حفظ واحد" : s.saves == 2 ? "ملفين حفظ" : s.saves <= 10 ? $"{s.saves} ملفات حفظ" : $"{s.saves} ملف حفظ", $"{s.saves} {(s.saves == 1 ? "save" : "saves")}"));
                if (s.states > 0) what.Add(Lang.Num(s.states, "مكان محفوظ", "مكانين محفوظين", "أماكن محفوظة", "مكان محفوظ", "saved spot", "saved spots"));
                var cs = new StackPanel();
                cs.Children.Add(new TextBlock { Text = s.name, FontWeight = settings ? Ds.Medium : FontWeight.SemiBold, FontSize = settings ? Ds.Label : 15, Foreground = ShText });
                cs.Children.Add(new TextBlock { Text = string.Join(Tr(" و", " and "), what) + (s.newest != "" ? Tr("، آخرها " + Date(s.newest), ", newest " + Date(s.newest)) : "") + L, FontSize = settings ? Ds.Small : 14, Foreground = settings ? ShText2 : ShText, TextWrapping = TextWrapping.Wrap });
                cs.Children.Add(new TextBlock { Text = s.path, FontSize = settings ? Ds.Caption : 13, Foreground = settings ? ShText3 : ShText2, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left, TextTrimming = TextTrimming.CharacterEllipsis });
                // (the saves of the program used before: ticked unless its tick on the "Where" page was taken off)
                bool fromIt = fromCur != null && (s.name.EndsWith($"({fromCur.Name})") || Inside(Paths.Real(s.path), Paths.Real(fromCur.Home)));
                var c = new CheckBox { IsChecked = !(fromIt && !fromSaves), Margin = T("0,6,0,2"), VerticalContentAlignment = VerticalAlignment.Top };
                if (settings)
                {
                    // Settings: a line of the new look, its name and what it has beside a switch (the tick stays in the check box, kept off the page)
                    var row = new DockPanel { Margin = new Thickness(0, Ds.S3, 0, Ds.S3) }; var sw = KSwitch(c); sw.Margin = new Thickness(Ds.S5, 0, 0, 0); sw.VerticalAlignment = VerticalAlignment.Center;
                    DockPanel.SetDock(sw, Dock.Right); row.Children.Add(sw); row.Children.Add(cs);
                    if (list.Children.Count > 0) list.Children.Add(new Border { Height = 1, Background = ShLine });
                    list.Children.Add(row);
                }
                else { c.Content = cs; list.Children.Add(c); }
                importChecks.Add((c, s));
            }
            note.IsVisible = true; if (go != null) { go.IsVisible = true; go.IsEnabled = true; }
            if (show != null)
            {
                // the setup: one short line, the list under "See them" (all ticked as before: copied unless one is unticked there)
                int n = found.Count;
                msg.Text = Tr($"لقينا ملفات حفظ من {(n == 1 ? "محاكي واحد" : n == 2 ? "محاكيين" : n <= 10 ? $"{n} محاكيات" : $"{n} محاكي")}. بننسخها لك، والأصلية تبقى مكانها.", $"We found saves from {n} emulator{(n == 1 ? "" : "s")}. They are copied in, and the originals stay where they are.") + L;
                list.IsVisible = false; note.IsVisible = false; show.IsVisible = true; show.Content = Tr("شوفها", "See them");
            }
        }
        string? extra = null;
        async void Scan()
        {
            more.IsEnabled = false; msg.Text = Tr("نشوف إذا فيه ملفات حفظ من محاكيات ثانية في جهازك …", "Looking for saves from other emulators on this PC …"); msg.Foreground = Gray;
            var r0 = settings ? null : rootBox?.Text?.Trim();   // (the first install: the folder picked; read here, the scan runs on its own thread)
            var found = await Task.Run(() => { try { return ImportSaves.Scan(extra, r0); } catch (Exception x) { Ui.Log("import saves: " + x.Message); return new List<ImportSaves.Source>(); } });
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
                if (Directory.Exists(d) && FindFiles(it, d) is { Count: > 0 } h && Bios.Enough(it, h)) { have[(string)it["id"]!] = h.Select(x => Path.GetFileName(x)!).ToList(); break; }
        return have;
    }
    readonly Dictionary<string, (string quality, bool? wide)> emuSet = new();       // emulator id -> picture choice
    readonly Dictionary<string, string> contentFrom = new();                        // ps3 / wiiu / switch -> folder with updates, DLC, packages
    bool rpcnOn; string raToken = "";
    // Settings ("Oasis Play - Settings" on an installed PC): the same window with this PC's choices; Save changes only what changed
    readonly bool settings = App.Args.FirstOrDefault() == "settings" || InGames;
    /// opened from the games screen (inside the games window, or the old "settings --from-games"): full screen, "Save and back to games"
    public static bool FromGames => InGames || App.Args.FirstOrDefault() == "settings" && App.Args.Contains("--from-games");
    /// the old game settings of a separate Settings program opened from the games ("settings --from-games"): the rest greyed out there.
    /// Inside the games window nothing is: every section works from the program itself (an admin's code still guards Settings as a whole)
    public static bool Limited => FromGames && !InGames;
    HashSet<string>? curSystems; string curProfile = "", curRaUser = ""; bool curCustom, curFps = true, curVsync = true;
    CheckBox fpsBox = null!, vsyncBox = null!, mediaBox = null!, raOn = null!, steamBox = null!; bool steamHere;
    /// emu-settings.json "_play" (Settings > Playing > While you play, Picture, Extras): read by the launch (WinLaunch.cs, Launch.ps1, Emulators.cs)
    /// and the guard (Update-Emulators.ps1, Guard.cs). resume: ask "continue where you left off?" / back to the spot; rewind: on the light
    /// systems; runahead: one frame ahead on the light systems; integer: sharp pixels (a whole-number size) on the 2D systems; hardcore: achievements' hardcore
    /// emu-settings.json "_screens" (Settings > Picture > two-screen games): empty until something is picked there, then all four (ScreensPic.cs)
    internal readonly Dictionary<string, string> screens = new();
    internal readonly Dictionary<string, bool> play = new() { ["resume"] = true, ["rewind"] = true, ["runahead"] = false, ["integer"] = false, ["hardcore"] = false };
    /// pieces made on one page and shown on another (Settings: SettingsShell.cs)
    internal readonly StackPanel libHold = new(), importHold = new(), wideHold = new();
    internal Control? pPlay;

    /// the chosen look into <config>/menu-look.txt (Settings: "Save the changes"; the first install: when it starts)
    void SaveMenuLook() { }   // (one look now: nothing to keep)
    RadioButton? menuSticks;   // the menu button (the controller page): L3+R3 picked, else Home
    static string MenuButtonFile => Path.Combine(Paths.Root, "Tools", "menu-button.json");
    static string MenuButtonSaved() { try { var b = (string?)JsonNode.Parse(File.ReadAllText(MenuButtonFile))?["button"]; return b is "sticks" or "startselect" ? b : "home"; } catch { return "home"; } }
    /// a button picked in the controller check that has no card here (Select+Start): its name, else null
    RadioButton? menuHome, menuSS;
    CheckBox? menuExtra;   // the touchpad / Share open the menu too (off: Tools/menu-extra-off.txt, only the button picked above)
    int? padIdle;   // minutes until a Bluetooth controller nobody uses turns off (IdlePads.cs), null: not on this page
    void SaveMenuButton()
    {
        if (padIdle is { } pi && pi != IdlePads.Saved) IdlePads.Save(pi);
        if (menuExtra != null) { Directory.CreateDirectory(Path.GetDirectoryName(Pads.ExtraOffFile)!); if (menuExtra.IsChecked == true) File.Delete(Pads.ExtraOffFile); else File.WriteAllText(Pads.ExtraOffFile, "only the menu button picked in Settings\n"); }
        Pads.RereadMenu();   // (the controller's test and the menu's words in this same program)
        if (menuSticks == null) return;
        string was = MenuButtonSaved(), now = menuSticks.IsChecked == true ? "sticks" : menuSS?.IsChecked == true ? "startselect" : "home";
        if (now == was && File.Exists(MenuButtonFile)) return;   // (the same: the file stays, with the touchpad / Share picked in the controller check)
        if (Pads.SteamGameMode && was == "home" && now == "sticks") return;   // (Game Mode shows L3+R3 in Home's place without asking: Home stays the desktop's)
        if (menuSticks.IsChecked != true && menuHome?.IsChecked != true && menuSS?.IsChecked != true) return;   // (neither card: the controller check's pick stays)
        Directory.CreateDirectory(Path.GetDirectoryName(MenuButtonFile)!);
        File.WriteAllText(MenuButtonFile, $"{{ \"button\": \"{now}\", \"own\": false }}\n"); Pads.RereadMenu();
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
    void SetBar(double v) { instBar.Value = Math.Min(100, Math.Max(instBar.Value, v)); barPct.Text = $"{(int)instBar.Value}%"; if (running && !finished) next.Content = Busy((int)instBar.Value); }
    /// the main button while the install or the save runs: what is happening and how far, never an empty pill (it stays disabled)
    string Busy(int pct) => (settings ? Tr("جاري الحفظ", "Saving") : Tr("جاري التثبيت", "Installing")) + $"… {pct}%";

    static readonly string[] LookIds = { "nes", "snes", "mastersystem", "genesis", "sega32x", "segacd", "msx", "atari2600", "atari7800", "pcenginecd", "arcade" }, Look3dIds = { "n64", "saturn", "dreamcast" };

    public SettingsView(ISettingsHost host)
    {
        this.host = host; live[host.Window] = this;
        host.Size(860, 820, 760, 640);   // (a window of its own: its size; the title and the icon are the host's)

        FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft; FontFamily = Ui.Font; FontSize = 16;
        catalog = (JsonArray)JsonNode.Parse(Asset("catalog.json"))!["emulators"]!;
        if (Lang.En) UseEnglish(catalog);   // each "<field>_en" of the catalog takes the place of its Arabic "<field>"
        Hardware.Scan();
        if (settings) LoadCurrent();
        OasisTheme(this);

        // the night oasis behind every page (the day one: the desert in the sun), and a layer over it so the text reads well
        Background = new LinearGradientBrush { StartPoint = Rel(0, 0), EndPoint = Rel(0, 1), GradientStops = { new GradientStop(Skin.Parse(Ui.C("#0B1428")), 0), new GradientStop(Skin.Parse(Ui.C("#081022")), 1) } };
        if (!settings && Skin.Art(Ui.Day) is { } art) Background = new ImageBrush(art) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Bottom };
        var dock = new DockPanel { Background = new LinearGradientBrush { StartPoint = Rel(0, 0), EndPoint = Rel(0, 1), GradientStops = { new GradientStop(Skin.Parse(Ui.C("#99081022")), 0), new GradientStop(Skin.Parse(Ui.C("#B3081022")), 0.55), new GradientStop(Skin.Parse(Ui.C("#E60C1830")), 1) } } };
        // top: "step 2 of 7 · <title>" and a line of segments, one per step
        var head = new StackPanel { Margin = new Thickness(28, 18, 28, 4) }; DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
        stepText = Text(head, "", 14, Sand, true, "0,0,0,6");
        steps = new UniformGrid { Rows = 1, Height = 6 }; head.Children.Add(steps);
        var bar = new DockPanel { Margin = new Thickness(28, 10, 28, 18) }; DockPanel.SetDock(bar, Dock.Bottom); dock.Children.Add(bar);
        next = Btn(Tr("التالي", "Next"), main: true); next.Width = 170; next.FontSize = 18; DockPanel.SetDock(next, Lang.En ? Dock.Right : Dock.Left); bar.Children.Add(next);
        back = Btn(Tr("رجوع", "Back")); back.Width = 120; back.HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right; bar.Children.Add(back);
        PadNav.Back = back;   // (○ / B on a controller presses it)
        // from the games screen: "Close" next to "Back to games" closes Settings and the games stay closed (Players.SettingsFromGames reads the mark)
        quit = Btn(Tr("اقفل البرنامج", "Close Oasis Play")); quit.Width = 170; quit.IsVisible = false;
        if (FromGames)
        {
            DockPanel.SetDock(back, Lang.En ? Dock.Left : Dock.Right); quit.HorizontalAlignment = back.HorizontalAlignment; quit.Margin = Lang.En ? new Thickness(12, 0, 0, 0) : new Thickness(0, 0, 12, 0); quit.IsVisible = true; bar.Children.Add(quit);
            quit.Click += (_, _) => { Leave(() => { if (InGames) { host.CloseView(true); return; } try { File.WriteAllText(Players.StayClosedFile, ""); } catch { } Close(); }); };   // (in the games window: they close too)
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
        if (!settings) BuildSetupShell(dock, head, line, bar);   // the first install in the redesign's big window (SetupShell.cs)
        if (settings) BuildHub();   // Settings: a home page with 8 sections; the first install stays step by step
        if (hub) BuildShell(dock);   // ... laid out in the redesign's big window: the sections down the side (SettingsShell.cs)
        if (hub) ShowHome(); else ShowPage();
        if (!InGames && !Rebuilding) TestHooks();   // (the games window's own arguments are not Settings' tests)
    }

    /// the scroll bar's look, for the small windows too (What's new, Uninstall: SelfUpdate.cs, Uninstall.cs)
    public static void SoftBar(StyledElement w)
    {
        if (Ui.Day && w is TopLevel tl) tl.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        // the scroll bar: a thin soft thumb, no track and no arrows (the theme's own is a white bar with arrows)
        foreach (var k in new[] { "ScrollBarTrackFill", "ScrollBarTrackFillPointerOver", "ScrollBarTrackStroke", "ScrollBarTrackStrokePointerOver", "ScrollBarBackground", "ScrollBarBackgroundPointerOver", "ScrollBarButtonBackground", "ScrollBarButtonBackgroundPointerOver", "ScrollBarButtonBackgroundPressed",
            "ScrollBarButtonArrowForeground", "ScrollBarButtonArrowForegroundPointerOver", "ScrollBarButtonArrowForegroundPressed", "ScrollBarButtonArrowForegroundDisabled", "ScrollBarButtonBackgroundDisabled", "ScrollViewerScrollBarsSeparatorBackground" }) w.Resources[k] = Brushes.Transparent;
        foreach (var (k, night, day) in new[] { ("ScrollBarPanningThumbBackground", "#55FFFFFF", "#55000000"), ("ScrollBarThumbFillPointerOver", "#80FFFFFF", "#80000000"), ("ScrollBarThumbFillPressed", "#A0FFFFFF", "#A0000000") }) w.Resources[k] = NB(night, day);
        w.Styles.Add(new Style(x => x.OfType<Avalonia.Controls.Primitives.ScrollBar>().Template().OfType<Avalonia.Controls.Primitives.Thumb>()) { Setters = { new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(6)) } });
        w.Styles.Add(new Style(x => x.OfType<Avalonia.Controls.Primitives.ScrollBar>().Template().OfType<RepeatButton>()) { Setters = { new Setter(OpacityProperty, 0.0) } });   // (the arrows at its ends)
    }
    // ================= look: buttons, boxes and choices in the Oasis colors (the Fluent theme underneath)
    public static void OasisTheme(StyledElement w)
    {
        if (Ui.Day && w is TopLevel tl) tl.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;   // (a view: its host puts it in a light ThemeVariantScope)   // (the light look: the boxes' words and the lists in ink, not the dark theme's white)
        var acc = Skin.Parse(Ui.C("#5FE0D2"));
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
        SoftBar(w);
        w.Resources["ToolTipBackground"] = Box; w.Resources["ToolTipForeground"] = White;
        foreach (var state in new[] { "", ":pointerover", ":pressed", ":disabled" })
            foreach (var main in new[] { false, true })
            {
                var st = new Style(x => { var b = x.OfType<Button>(); b = main ? b.Class("main") : b.Not(y => y.Class("main")).Not(y => y.Class("link")); if (state != "") b = b.Class(state); return b.Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"); });
                st.Setters.Add(new Setter(ContentPresenter.BackgroundProperty, main ? Accent : BtnBg));
                st.Setters.Add(new Setter(ContentPresenter.BorderBrushProperty, main ? Brushes.Transparent : BtnLine));
                st.Setters.Add(new Setter(ContentPresenter.ForegroundProperty, main ? Dark : White));
                w.Styles.Add(st);
            }
        // a "link" button: underlined words with no box, still reached with Tab, the arrows and the controller (a frame when it has the focus)
        foreach (var state in new[] { "", ":pointerover", ":pressed", ":focus-visible" })
        {
            var st = new Style(x => { var b = x.OfType<Button>().Class("link"); if (state != "") b = b.Class(state); return b.Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"); });
            st.Setters.Add(new Setter(ContentPresenter.BackgroundProperty, Brushes.Transparent));
            st.Setters.Add(new Setter(ContentPresenter.BorderBrushProperty, Brushes.Transparent));   // (the focus: the one sand ring, PadNav / Ds.RingBorder)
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
            if (code != Lang.Code) b.Click += (_, _) => _ = ReLang(code);
        }
        if (true)   // (Settings too: the redesign's light look is for every window)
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
            if (look == "night") c.Children.Add(new TextBlock { Text = Tr("موصى به", "Recommended"), FontSize = 13, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center });
            b.Content = c; row.Children.Add(b);
            if (!on) b.Click += (_, _) => _ = ReLook(look);
        }
        return row;
    }
    // the window opens again in the language picked (Settings: on the section it was on)
    // (with choices not saved it asks first; false: stays as it is)
    async Task<bool> ReLang(string code)
    {
        if (!await KeepFirst()) return false;
        if (InGames) { Lang.Save(Paths.Root, code); Lang.Reread(); host.Rebuild(SectionKey); return true; }   // (the games window: made again in place, no new program)
        if (settings) { Lang.Save(Paths.Root, code); KeepUnlocked(); }   // the same person: no code again, the window where this one was
        var psi = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
        var a = App.Args.ToList(); int i = a.IndexOf("--lang"); if (i >= 0) a.RemoveRange(i, Math.Min(2, a.Count - i));
        a.Remove("--lang-switch"); Again(a);
        foreach (var x in a.Concat(new[] { "--lang", code })) psi.ArgumentList.Add(x);
        try { System.Diagnostics.Process.Start(psi); Close(); } catch (Exception e) { Ui.Log("language: " + e.Message); }
        return true;
    }
    // the window opens again in the look picked (night or day), and it is kept for next time
    async Task<bool> ReLook(string look)
    {
        if (!await KeepFirst()) return false;
        if (InGames)   // (the games window: the file the games read, then made again in place)
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(Library.Theme.LookFile)!); File.WriteAllText(Library.Theme.LookFile, look); } catch (Exception e) { Ui.Log("look: " + e.Message); }
            if (IconLook() == "auto") IconsAgain();   // (Windows: the desktop's icon follows the look, as Switch-ShLookLive)
            Ui.Day = look == "day"; Recolor(); host.Rebuild(SectionKey); return true;
        }
        // a window of its own (the setup, Settings from the desktop): kept for next time, then the view made again in place at once
        // (it opened again as a new program before: the window was gone for about 3 seconds)
        try { Directory.CreateDirectory(Path.GetDirectoryName(Ui.LookFile)!); File.WriteAllText(Ui.LookFile, look); } catch { }
        // the setup: the new view stays on this page (and past "Already here" when the player chose a new copy)
        if (!settings && pFound == null) CarryPage = at;
        Ui.Day = look == "day"; Recolor(); host.Rebuild(SectionKey); return true;
    }
    // Settings open again on the section they were on (its key), not the first one
    void Again(List<string> a)
    {
        if (shell == null || curKey == "") return;
        int i = a.IndexOf("--section"); if (i >= 0) a.RemoveRange(i, Math.Min(2, a.Count - i));
        i = a.IndexOf("--tab"); if (i >= 0) a.RemoveRange(i, Math.Min(2, a.Count - i));
        i = a.IndexOf("--shot"); if (i >= 0) a.RemoveRange(i, Math.Min(2, a.Count - i));
        a.AddRange(new[] { "--section", curKey });
    }

    // ================= small builders (the same ones as Install.ps1)
    static RelativePoint Rel(double x, double y) => new(x, y, RelativeUnit.Relative);
    static Thickness T(string s) { var p = s.Split(',').Select(double.Parse).ToArray(); return p.Length == 1 ? new Thickness(p[0]) : p.Length == 2 ? new Thickness(p[0], p[1]) : new Thickness(p[0], p[1], p[2], p[3]); }
    public static Bitmap Pic(string name) => new(AssetLoader.Open(new Uri($"avares://oasis-play/Setup/pics/{name}")));
    /// a large one read at the width it is shown (a 3840 wide one is 16 MB)
    static Bitmap Pic(string name, int width) { using var s = AssetLoader.Open(new Uri($"avares://oasis-play/Setup/pics/{name}")); return Bitmap.DecodeToWidth(s, width, BitmapInterpolationMode.HighQuality); }
    public static bool HasPic(string name) => AssetLoader.Exists(new Uri($"avares://oasis-play/Setup/pics/{name}"));
    static string Asset(string name) { using var r = new StreamReader(AssetLoader.Open(new Uri($"avares://oasis-play/Setup/{name}"))); return r.ReadToEnd(); }
    static StackPanel Page() => new() { Margin = new Thickness(28, 20, 28, 20) };
    /// Settings > Where things go > "The same game from more than one region" (like Windows RegionBox.ps1): one entry, the preferred region first,
    /// or every copy on its own; written at once to Tools/regions.json, the lists made again now (ES-DE closed) or at the next start
    void RegionBox(Panel pw)
    {
        var sp = new StackPanel(); pw.Children.Add(sp);
        sp.Children.Add(new TextBlock { Text = Tr("نفس اللعبة من أكثر من منطقة", "The same game from more than one region"), FontSize = Ds.BoxTitle, FontWeight = Ds.Strong, Foreground = ShText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, Ds.S1) });
        sp.Children.Add(KSmall(Tr("مثل \"(USA)\" و \"(Europe)\" و \"(Japan)\" في اسم الملف. تطلع لعبة وحدة في القائمة، ولما تشغّلها يسألك أي نسخة.", "Like \"(USA)\", \"(Europe)\" and \"(Japan)\" in the file name. One game shows in the list, and when you play it you are asked which copy.") + L));
        var keys = new[] { "USA", "Europe", "Japan", "all" };
        var names = new[] { Tr("الأمريكية أول", "American first"), Tr("الأوروبية أول", "European first"), Tr("اليابانية أول", "Japanese first"), Tr("كل نسخة لحالها", "Every copy on its own") };
        var (one, prefer) = Regions.Settings(); TextBlock note = null!;
        KPills(sp, Tr("في القائمة", "In the list"), keys.Select((k, i) => (k, names[i])).ToArray(), one && keys.Contains(prefer) ? prefer : one ? "USA" : "all", k =>
        {
            try { if (k == "all") Regions.Save(false, prefer); else { prefer = k; Regions.Save(true, k); } } catch (Exception x) { Ui.Log("regions: " + x.Message); }
            if (Start.EsDeOpen()) { note.Text = Tr("تتغير القائمة أول ما تفتح الألعاب المرة الجاية.", "The list changes the next time the games open."); return; }
            note.Text = Tr("انحفظ. القائمة تتجهز خلال ثواني.", "Saved. The list is ready in a few seconds.");
            Task.Run(() => { try { GameList.Build(Ui.Log); } catch (Exception x) { Ui.Log("regions: " + x.Message); } });
        });
        note = KSmall(""); note.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(note);
    }
    /// Settings > Games and library > "A translated game": how its file is named so it is known as one (Regions.cs), on any system
    void TranslatedBox(Panel pw)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 26, 0, 0) }; pw.Children.Add(sp);
        sp.Children.Add(new TextBlock { Text = Tr("عندك لعبة مترجمة؟", "Have a translated game?"), FontSize = Ds.BoxTitle, FontWeight = Ds.Strong, Foreground = ShText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, Ds.S1) });
        sp.Children.Add(KSmall(Tr("أضف علامة الترجمة في آخر اسم الملف، وتطلع اللعبة باسمها النظيف ومعها غلاف ومعلومات اللعبة الأصلية، ومكتوب عليها إنها مترجمة. تنفع لكل الأجهزة.", "Add the translation mark at the end of the file's name: the game shows with its clean name, the original's cover and details, and a note that it is translated. It works on every system.") + L));
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(0, 10, 0, 0) }; sp.Children.Add(g);
        void Row(string what, string file)
        {
            int r = g.RowDefinitions.Count; g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var a = KSmall(what); a.Margin = new Thickness(0, 6, 24, 6); a.VerticalAlignment = VerticalAlignment.Center; Grid.SetRow(a, r); g.Children.Add(a);
            var b = new TextBlock { Text = file, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left, FontSize = 16, Foreground = ShText, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 0, 6) }; Grid.SetRow(b, r); Grid.SetColumn(b, 1); g.Children.Add(b);
        }
        Row(Tr("مترجمة للإنجليزي", "Translated to English"), "Game Name (Japan) (T-En).chd");
        Row(Tr("مترجمة للعربي", "Translated to Arabic"), "Game Name (USA) (T-Ar).iso");
        Row(Tr("مترجمة وجنبها الأصلية", "Translated, beside the original"), "Game Name (USA) - AR.iso");
        var n = KSmall(Tr("كلمة Japan أو USA هي منطقة اللعبة الأصلية. وإذا كان اسم الملف فيه العلامة من قبل، زي T-En by، فهو جاهز ولا تغيّر شي.", "Japan or USA is where the original game is from. A file that already has the mark, like T-En by someone, is ready as it is.") + L); n.Margin = new Thickness(0, 8, 0, 0); sp.Children.Add(n);
    }
    public static TextBlock Text(Panel? panel, string s, double size = 16, IBrush? brush = null, bool bold = false, string margin = "0,0,0,8")
    {
        var t = new TextBlock { Text = s + L, FontSize = size, Foreground = brush ?? White, TextWrapping = TextWrapping.Wrap, Margin = T(margin), FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal };
        panel?.Children.Add(t); return t;
    }
    public static Button Btn(string text, bool main = false, string pad = "14,6")
    {
        var b = new Button { Content = text, Padding = T(pad), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Cursor = new Cursor(StandardCursorType.Hand), HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
        if (main) { b.Classes.Add("main"); b.FontWeight = FontWeight.SemiBold; }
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
        if (Walking) return null;   // (the settings test: a picker is "cancelled")
        return await FilePick.Folder(Win, Tr("اختر المجلد", "Choose the folder"), start, PadNav.ByPad());
    }
    // a choice group with a preview picture beside it (Assets/setup-pics, inside the program): the picture follows the choice
    (StackPanel opts, Image img) PicRow(Panel panel)
    {
        var row = new DockPanel { Margin = T("0,0,0,4") }; panel.Children.Add(row);
        var img = new Image { Width = 288, Height = 162, Margin = T("16,2,0,0"), FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Top };
        DockPanel.SetDock(img, Dock.Right); row.Children.Add(img);
        var opts = new StackPanel(); row.Children.Add(opts); return (opts, img);
    }
    static void SetPic(Image img, string name) { if (HasPic(name + ".webp")) img.Source = Pic(name + ".webp"); }
    /// the same look in another window (its buttons, boxes and colors)
    public static void Look(Window from, Window to) => OasisTheme(to);
    public async Task<bool> Msg(string text, string title = "Setup", bool yesNo = false)
    {
        var d = new Window { Title = title, Width = 480, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, FontSize = 16, Background = SettingsView.ShPanel };
        var sp = new StackPanel { Margin = T("22,18,22,18") }; d.Content = sp;
        Text(sp, text, 16, White, false, "0,0,0,14");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; sp.Children.Add(row);
        bool ok = false;
        var yes = Btn(yesNo ? Tr("نعم", "Yes") : Tr("تمام", "OK"), main: true); yes.Width = 110; yes.Click += (_, _) => { ok = true; d.Close(); }; row.Children.Add(yes);
        if (yesNo) { var no = Btn(Tr("لا", "No")); no.Width = 110; no.Click += (_, _) => d.Close(); row.Children.Add(no); }
        OasisTheme(d); InAppDialog.Card(d, title == "Setup" ? null : title);   // (in the games window: a card of it, no title bar)
        await d.ShowDialog(Win); return ok;
    }
    static void OpenUrl(string u) => WinJobs.Open(u);

    // ================= the pages before the systems: welcome, controller, where, your PC, saves, extras
    /// Settings > Extras as the mockup s-5-extras draws it: one box of rows (an icon tile, the name and a line, the switch at the end), the
    /// achievements' sign-in under their row when on; then Steam as a card with Oasis Play's wide picture and an "Add" button (added on Save)
    /// the frame counter's and Steam's boxes: made with the achievements, shown in Playing > While you play and in Look (SettingsShell.cs)
    internal readonly StackPanel fpsHold = new(), steamHold = new();
    void ExtrasKit(StackPanel old, StackPanel raBox, Control raPanel, Control link, string raUserNow)
    {
        var kx = KitPage(); titles[kx] = titles[old]; pExtras = kx;
        old.Children.Clear(); raBox.Children.Clear();
        var bx = KBox(kx, pad: new Thickness(26, 8));
        StackPanel Row(int icon, string title, string sub, CheckBox state, StackPanel? into = null)
        {
            var bx0 = bx; if (into != null) bx = into;
            if (bx.Children.Count > 0) bx.Children.Add(new Border { Height = 1, Background = ShLine, Margin = new Thickness(0, 2) });
            try { return RowIn(icon, title, sub, state); } finally { bx = bx0; }
        }
        StackPanel RowIn(int icon, string title, string sub, CheckBox? state)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 14) }; bx.Children.Add(dp);
            var tile = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(12), Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center, Child = FaIcon(icon, 18, ShText2) };
            ((Control)tile.Child!).HorizontalAlignment = HorizontalAlignment.Center; ((Control)tile.Child).VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(tile, Dock.Left); dp.Children.Add(tile);
            if (state != null) { var sw = KSwitch(state); sw.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(sw, Dock.Right); dp.Children.Add(sw); }
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
            tx.Children.Add(new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeight.Medium, Foreground = ShText, TextWrapping = TextWrapping.Wrap });
            tx.Children.Add(KSmall(sub));
            return tx;
        }
        var raMine = new StackPanel();
        RaKit(RowIn(0xf091, Tr("الإنجازات", "Achievements"), Tr("RetroAchievements: إنجازات للألعاب القديمة تطلع لك وأنت تلعب.", "RetroAchievements: achievements for the old games, as you play.") + R, null), link, raMine);
        {
            var hc = new CheckBox { IsChecked = play["hardcore"] }; hc.IsCheckedChanged += (_, _) => play["hardcore"] = hc.IsChecked == true;
            Row(0xf3ed, Tr("وضع التحدي (Hardcore)", "Hardcore mode"), Tr("الإنجازات تنحسب أعلى، بس ما فيه حفظ مكان ولا ترجيع ولا أكواد غش وأنت تلعب.", "Achievements count for more, but no save states, rewind or cheats while you play."), hc);
        }
        bx.Children.Add(raMine);   // (his achievements, under both: RaSignIn.cs)
        fpsHold.Children.Clear(); steamHold.Children.Clear();
        Row(0xf625, Tr("عدّاد الفريمات", "Frame counter"), OperatingSystem.IsWindows() || FpsCounter.Ready ? Tr("يطلع في زاوية الشاشة وأنت تلعب، وتطفيه من قائمة اللعب.", "Shows in a corner while you play; turn it off from the in-game menu.") : Tr("يطلع في زاوية الشاشة وأنت تلعب، لكل المحاكيات.", "Shows in a corner while you play, in every emulator."), fpsBox, KBox(fpsHold, pad: new Thickness(26, 8)));
        // Steam: only when it is here (OASIS_FAKE_STEAM=1 shows it, for pictures of the page)
        if (!steamHere && Environment.GetEnvironmentVariable("OASIS_FAKE_STEAM") != "1") return;
        var sb = KBox(steamHold, pad: new Thickness(20));
        var dp = new DockPanel(); sb.Children.Add(dp);
        if (SteamShortcut.ArtStream("wide.jpg") != null)
        {
            // the pictures' look in Steam: dark (night) or light (day), the picked one in a sand ring; saved at once (SteamShortcut.DayArt)
            var looks = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 22, 0), FlowDirection = FlowDirection.LeftToRight };
            var tiles = new List<(Border ring, TextBlock word, bool day)>();
            var lks = new[] { ("wide.jpg", false, Tr("غامق", "Dark")), ("day/wide.jpg", true, Tr("فاتح", "Light")) }; if (!Lang.En) Array.Reverse(lks);   // (Arabic: dark first, on the right)
            foreach (var (file, day, word) in lks)
            {
                using var art = SteamShortcut.ArtStream(file); if (art == null) continue;
                var col = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
                var ring = new Border { Width = 176, Height = 82, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(3), Padding = new Thickness(2), Cursor = new Cursor(StandardCursorType.Hand),
                    Child = new Border { CornerRadius = new CornerRadius(9), ClipToBounds = true, Child = new Image { Source = Bitmap.DecodeToWidth(art, 480, BitmapInterpolationMode.HighQuality), Stretch = Stretch.UniformToFill } } };
                var w = new TextBlock { Text = word, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
                col.Children.Add(ring); col.Children.Add(w); looks.Children.Add(col); tiles.Add((ring, w, day));
            }
            void PaintLook() { bool d = SteamShortcut.DayArt(); foreach (var (ring, w, day) in tiles) { bool on = day == d; ring.BorderBrush = on ? ShAcc : Brushes.Transparent; w.Foreground = on ? ShText : ShText2; w.FontWeight = on ? FontWeight.SemiBold : FontWeight.Normal; } }
            foreach (var (ring, _, day) in tiles) KPress(ring, () => { SteamShortcut.SetDayArt(day); PaintLook(); });
            PaintLook(); DockPanel.SetDock(looks, Dock.Left); dp.Children.Add(looks);
        }
        var lbl = new TextBlock { FontSize = 16, FontWeight = FontWeight.Medium, Foreground = Ds.AccInk, VerticalAlignment = VerticalAlignment.Center };
        var add = new Border { Height = 40, CornerRadius = new CornerRadius(20), Background = Ds.AccGrad, Padding = new Thickness(20, 0), Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = lbl };
        void Paint() { bool on = steamBox.IsChecked == true; lbl.Text = on ? Tr("✓  ينضاف لما تحفظ", "✓  Added when you save") : Tr("+  أضف", "+  Add"); add.Background = on ? ShAccSoft : Ds.AccGrad; lbl.Foreground = on ? ShAccW : Ds.AccInk; }
        KPress(add, () => steamBox.IsChecked = steamBox.IsChecked != true); steamBox.IsCheckedChanged += (_, _) => Paint(); Paint();
        DockPanel.SetDock(add, Dock.Right); dp.Children.Add(add);
        var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
        tx.Children.Add(new TextBlock { Text = Tr("أضف Oasis Play إلى Steam", "Add Oasis Play to Steam"), FontSize = 22, FontWeight = FontWeight.Medium, Foreground = ShText, TextWrapping = TextWrapping.Wrap });
        tx.Children.Add(KSmall(OperatingSystem.IsWindows()   // (Windows: no Game Mode; Armoury Crate on the ROG Ally, as Install.ps1 says)
            ? Tr("يطلع في مكتبة Steam بصوره، وتفتحه من Steam أو Big Picture أو Armoury Crate. وقت الإضافة ينقفل Steam ويرجع يفتح لحاله.", "It shows in the Steam library with its pictures, and opens from Steam, Big Picture or Armoury Crate. Steam closes and opens again by itself while it is added.")
            : Tr("يطلع في مكتبة Steam بصوره، وتفتحه من Big Picture أو وضع اللعب على طول. وقت الإضافة ينقفل Steam ويرجع يفتح لحاله.", "It shows in the Steam library with its pictures, and opens from Big Picture or Game Mode. Steam closes and opens again by itself while it is added.")));
    }

    StackPanel Step(string title, string? sub)
    {
        var p = Page(); titles[p] = title; Text(p, title, 26, White, true, "0,0,0,4"); if (sub != null) Text(p, sub, 15, Gray, false, "0,0,0,14"); return p;
    }

    void BuildFirstPages()
    {
        // ----- welcome
        var p1 = Page(); titles[p1] = Tr("أهلاً", "Welcome"); pWelcome = p1;
        // (at most about a quarter of the window: on a scaled screen it had taken the whole page)
        try { var banner = new Image { Source = settings ? Pic(Ui.Day ? "header.jpg" : "header-night.jpg", 640) : Pic(Ui.Day ? "header.jpg" : "header-night.jpg"), Stretch = Stretch.Uniform, FlowDirection = FlowDirection.LeftToRight, Margin = T("0,0,0,14") }; p1.Children.Add(banner); SizeChanged += (_, e) => banner.MaxHeight = Math.Max(80, e.NewSize.Height * 0.26); } catch { }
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
                un.Click += (_, _) =>
                {
                    // Windows: its own remover asks first (Tools\uninstall.ps1, the same as the PowerShell Settings), and the games close so nothing is in use
                    if (OperatingSystem.IsWindows()) { WinJobs.Ps(Path.Combine(Paths.Root, "Tools", "uninstall.ps1"), "-Root", Paths.Root.TrimEnd('\\')); if (InGames) host.CloseView(true); else Close(); return; }
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "uninstall" } }); } catch (Exception x) { Ui.Log("uninstall: " + x.Message); } Close();
                };
            }
        }
        else Text(p1, Tr("خمس خطوات قصيرة، وهذي أولها. بعدها: وين تثبّت ووين ألعابك، والأجهزة اللي عندك ألعابها، ومكان ملفات حفظك، وآخرها التثبيت. كل شي مضبوط لجهازك من البداية، وتقدر ترجع لأي خطوة. تاخذ تقريباً 5 دقايق.", "Five short steps, and this is the first. Then: where to install and where your games are, the systems you have games for, where your saves are kept, and last the install. Everything is set for your PC from the start, and you can go back to any step. It takes about 5 minutes."), 15, White, false, "0,10,0,0");   // (the shell's welcome says it from the real pages: StepsIntro)
        langRowCtl = LangRow(); p1.Children.Add(langRowCtl);

        // ----- controller, as the mockup L-n1-pad draws it: the controller connected with "Try it" and "Set up the buttons", the button
        // that opens our menu in a game as three cards, and the shortcuts (pictures: Kenney Input Prompts, CC0)
        var pp = KitPage(); titles[pp] = Tr("يد التحكم", "Controller"); pPad = pp;
        var lead = Pads.LeaderPad(); string padSet = Pads.PromptSet(lead);
        {
            var hb = KBox(pp, pad: new Thickness(22, 16));
            var hd = new DockPanel(); hb.Children.Add(hd);
            var ic = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(14), Background = ShGlass, Margin = new Thickness(0, 0, 16, 0), Child = FaIcon(0xf11b, 20, lead != null ? ShTeal : ShText2) };
            DockPanel.SetDock(ic, Dock.Left); hd.Children.Add(ic);
            var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(chips, Dock.Right); hd.Children.Add(chips);
            chips.Children.Add(KChip(0xf11b, Tr("جرّبها", "Try it"), () => _ = new PadTest(Win).ShowDialog(Win)));
            // "Set up the buttons": the controller check (PadCheck.cs, the same page as at the first start) in its own program: the menu
            // button picked and every shortcut tried; then the cards below show what was picked
            chips.Children.Add(KChip(0xf1de, Tr("اضبط الأزرار", "Set up the buttons"), async () =>
            {
                PadNav.Hold = true;   // (the check reads the controllers itself)
                // inside the games window: the check is a window of this program over the games, on the controllers already open
                // (no second program); none connected: it says so here
                if (InGames && Pads.Ok)
                {
                    try { if (PadCheck.Make(shared: true) is { } pc) await pc.ShowDialog(Win); else await Msg(Tr("ما فيه يد تحكم متصلة الحين. شبّك يدك وجرّب مرة ثانية.", "No controller is connected right now. Connect yours and try again."), "Oasis Play"); }
                    catch (Exception x) { Ui.Log("pad check: " + x.Message); }
                }
                else try { await Task.Run(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "padcheck", "--root", Paths.Root } })?.WaitForExit()); }   // (--root: Windows finds the install by it)
                catch (Exception x) { Ui.Log("pad check: " + x.Message); }
                PadNav.Hold = false; Pads.RereadMenu();   // (it may have been another program that wrote the pick)
                { var now = MenuButtonSaved(); if (now == "home" && Pads.SteamGameMode) now = "sticks"; menuSticks!.IsChecked = now == "sticks"; menuHome!.IsChecked = now == "home"; menuSS!.IsChecked = now == "startselect"; }
            }));
            // "The controller and Steam" (SteamHelp.cs): what Steam does to the controller, with pictures; only where Steam is on this PC
            if (SteamHelp.SteamHere) chips.Children.Add(KChip(0xf059, Tr("اليد وSteam", "Controller and Steam"), () => _ = new SteamHelp(false).ShowDialog(Win)));
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; hd.Children.Add(tx);
            string padName = lead == null ? "" : Pads.Kind(lead) switch { "ps5" => "DualSense", "ps4" => "DualShock 4", "xboxseries" => "Xbox Series", "xboxone" => "Xbox One", "xbox360" => "Xbox 360", _ => lead.Name };
            tx.Children.Add(new TextBlock { Text = lead != null ? Tr($"{padName} متصلة", $"{padName} connected") + L : Tr("ما فيه يد تحكم متصلة الحين", "No controller connected right now"), FontSize = 21, FontWeight = FontWeight.Medium, Foreground = ShText });
            tx.Children.Add(KSmall(Tr("كل الأيادي تشتغل، والأزرار في قوائمنا تطلع بشكل يدك.", "Every controller works, and the buttons in our menus look like yours.")));
        }
        // the button that opens our menu in a game (<root>/Tools/menu-button.json, the same file as on Windows): Home (recommended), L3+R3 held,
        // or Select+Start. The touchpad and Share open it too, and a pad with no Home uses L3+R3. In Steam's Game Mode the Home (Steam) button is Steam's own.
        string savedMb = MenuButtonSaved();
        bool steamMode = Pads.SteamGameMode;
        menuHome = new RadioButton { IsChecked = savedMb == "home" && !steamMode }; menuSticks = new RadioButton { IsChecked = savedMb == "sticks" || (steamMode && savedMb != "startselect") }; menuSS = new RadioButton { IsChecked = savedMb == "startselect" };
        KGroup(menuHome, menuSticks, menuSS);
        {
            var mbx = KBox(pp, Tr("زر القائمة وأنت تلعب", "The menu button while you play"), steamMode ? Tr("وضع الألعاب حق Steam: زر الهوم لـ Steam نفسه.", "Steam's Game Mode: the Home button is Steam's own.") : null);
            var mg = new UniformGrid { Columns = 3, Margin = new Thickness(-6, 8, -6, 0) }; mbx.Children.Add(mg);
            KChoice(mg, KKeys(padSet, new[] { "home" }, 40), Tr("زر الهوم", "The Home button"),
                Tr("ضغطة وحدة. في وضع الألعاب حق Steam هالزر لـ Steam نفسه.", "One press. In Steam's Game Mode this button is Steam's own."), menuHome, steamMode ? null : Tr("موصى به", "Recommended"), !steamMode).Margin = new Thickness(6, 0);
            KChoice(mg, KKeys(padSet, new[] { "l3", "r3" }, 40), Tr("العصاتين مع بعض", "Both sticks"),
                Tr("اضغطهم لتحت وثبّتهم شوي. الضغطة السريعة تبقى للعبة.", "Press them in and hold a moment. A quick press stays the game's."), menuSticks, steamMode ? Tr("موصى به", "Recommended") : null).Margin = new Thickness(6, 0);
            KChoice(mg, KKeys(padSet, new[] { "select", "options" }, 40), Tr("Select وStart", "Select and Start") + L,
                Tr("ضغطة سريعة مع بعض.", "A quick press together."), menuSS).Margin = new Thickness(6, 0);
            // the touchpad (PlayStation) and Share (Xbox Series) open the menu as well, a second way when Steam or another program takes
            // the Home button; off: only the button picked above (some games use the touchpad). A pad without that button keeps its own way.
            var exBox = new StackPanel { Margin = new Thickness(0, 10, 0, 0) }; mbx.Children.Add(exBox);
            menuExtra = new CheckBox { IsChecked = !File.Exists(Pads.ExtraOffFile) };
            // (a handheld's own controller, ROG Ally and the like: its sticks are that second way when Select and Start are picked)
            bool handheldPad = Pads.LeaderPad() is { BuiltIn: true };
            // (the connected controller's own one by its name and picture: Share on an Xbox Series pad, the touchpad on a PlayStation one)
            string own = Pads.LeaderPad() is { } lp && !handheldPad ? Pads.OwnMode(lp) : "";
            SwRow(exBox, own == "share" ? Tr("زر Share في يد التحكم يفتح القائمة بعد", "Your controller's Share button opens the menu too") : own == "touch" ? Tr("التاتش باد في يد التحكم يفتح القائمة بعد", "Your controller's touchpad opens the menu too") : handheldPad ? Tr("العصاتين يفتحون القائمة بعد", "Both sticks open the menu too") : Tr("التاتش باد وزر Share يفتحون القائمة بعد", "The touchpad and Share open the menu too"),
                handheldPad ? Tr("مع Select وStart لو اخترتهم. اطفيه إذا لعبة تحتاج العصاتين مع بعض، وتظل القائمة على Select وStart بس. ولكل لعبة تقدر تختار زرها من «إعدادات اللعبة».",
                                 "As well as Select and Start when you pick them. Turn it off if a game needs both sticks together: the menu stays on Select and Start only. Each game can have its own in its Game settings.")
                : own == "share" ? Tr("مع الزر اللي اخترته، عشان لو Steam أو برنامج ثاني أخذ زر الهوم يظل عندك طريقة. اطفيه إذا تبي زر Share للعبة بس. ولكل لعبة تقدر تختار زرها من «إعدادات اللعبة».",
                   "As well as the button you picked, so you still have a way if Steam or another program takes the Home button. Turn it off to keep Share for the game. Each game can have its own in its Game settings.")
                : Tr("مع الزر اللي اخترته، عشان لو Steam أو برنامج ثاني أخذ زر الهوم يظل عندك طريقة. اطفيه إذا تبي اللمس للعبة بس. ولكل لعبة تقدر تختار زرها من «إعدادات اللعبة».",
                   "As well as the button you picked, so you still have a way if Steam or another program takes the Home button. Turn it off to keep the touchpad for the game. Each game can have its own in its Game settings."), menuExtra,
                own == "share" ? KKeys("xbox", new[] { "share" }, 36) : own == "touch" ? KKeys(padSet, new[] { "touchpad" }, 36) : null);
            // the keyboard's own shortcut for the same menu (Windows: Pads.cs MenuKey, Linux: Launcher.cs MenuKeyboard): Ctrl + Shift + M
            var kb = new DockPanel { Margin = new Thickness(0, 14, 0, 0) }; mbx.Children.Add(kb);
            var caps = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
            foreach (var (k, i) in new[] { "Ctrl", "Shift", "M" }.Select((k, i) => (k, i)))
            {
                if (i > 0) caps.Children.Add(new TextBlock { Text = "+", FontSize = 15, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center });
                caps.Children.Add(KeyCap(k, 30));
            }
            DockPanel.SetDock(caps, Dock.Right); kb.Children.Add(caps);
            kb.Children.Add(new TextBlock { Text = Tr("من الكيبورد: يفتح القائمة وأنت تلعب، مع أي يد أو بدون يد.", "On the keyboard: opens the menu while you play, with or without a controller."), FontSize = 16, Foreground = ShText, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });
        }
        {
            var sbx = KBox(pp, Tr("الاختصارات", "Shortcuts"), Tr("بيد اللاعب الأول، وتشتغل في كل الأيادي.", "On player 1's controller, on every controller."));
            var sg = new Grid { ColumnDefinitions = new ColumnDefinitions("*,30,*"), Margin = new Thickness(0, 8, 0, 0) }; sbx.Children.Add(sg);
            var sc = new (string[] b, string what)[] { (new[] { "select", "r1" }, Tr("احفظ مكانك", "Save your spot")), (new[] { "select", "l1" }, Tr("رجّع مكان محفوظ", "Load a saved spot")), (new[] { "select", "r2" }, Tr("فك الفريمات (طول ما أنت ضاغط)", "Frame Unlock (while held)")), (new[] { "select", "options" }, Tr("قفل اللعبة (ثبّتهم ثانية)", "Close the game (hold them a second)")) };
            for (int i = 0; i < sc.Length; i++)
            {
                if (i % 2 == 0) sg.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var row = new DockPanel(); var k = KKeys(padSet, sc[i].b, 32); DockPanel.SetDock(k, Dock.Right); row.Children.Add(k);
                row.Children.Add(new TextBlock { Text = sc[i].what, FontSize = 18, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center });
                var cell = new Border { BorderBrush = ShLine, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(4, 11), Child = row };
                Grid.SetRow(cell, i / 2); Grid.SetColumn(cell, i % 2 == 0 ? 0 : 2); sg.Children.Add(cell);
            }
        }
        // a wireless controller nobody uses turns off by itself (IdlePads.cs); in Game Mode and on a Steam Deck Steam does it
        if (settings && !IdlePads.SteamsOwn)
        {
            var ibx = KBox(pp, Tr("إطفاء يد التحكم إذا ما استخدمتها", "Turn off a controller nobody uses"), Tr("يوفّر بطاريتها. يطلع لك تنبيه قبلها بنص دقيقة، وأي زر يخليها شغّالة.", "Saves its battery. A notice comes half a minute before, and any button keeps it on."));
            padIdle = IdlePads.Saved;
            KPills(ibx, Tr("تنطفي بعد", "Turns off after"), IdlePads.Choices.Select(m => (m.ToString(), m == 0 ? Tr("أبداً", "Never") : m == 10 ? Tr("10 دقايق", "10 minutes") : Tr($"{m} دقيقة", $"{m} minutes"))).ToArray(), padIdle.Value.ToString(), k => padIdle = int.Parse(k));
            var small = KSmall(OperatingSystem.IsWindows()
                ? Tr("لليد الموصّلة بالبلوتوث، والبرنامج مفتوح أو وأنت تلعب. اللي على سلك أو قطعة USB تبقى شغّالة، ويد Xbox تنطفي من نفسها.", "For a controller on Bluetooth, while Oasis Play or a game is open. One on a cable or a USB receiver stays on, and an Xbox controller turns off by itself.")
                : Tr("لليد الموصّلة بالبلوتوث، والبرنامج مفتوح أو وأنت تلعب. اللي على سلك أو قطعة USB تبقى شغّالة.", "For a controller on Bluetooth, while Oasis Play or a game is open. One on a cable or a USB receiver stays on."));
            small.Margin = new Thickness(0, 10, 0, 0); ibx.Children.Add(small);
        }
        // (the in-game menu has one look since the 2026 redesign: its picker was dropped)

        // ----- where
        var pw = settings ? Step(Tr("المجلدات", "Folders"), Tr("مكان البرنامج، ومجلد ألعابك، ومجلد ملفات النظام (BIOS).", "Where the program is, your games folder and your BIOS folder.")) : Step(Tr("وين تثبّت؟", "Where to install?"), Tr("مكان البرنامج ومحاكياته، ومكان ألعابك.", "Where the program and its emulators go, and where your games are.")); pWhere = pw;
        var defRoot = settings ? Paths.Root : Path.Combine(WinDrive ?? Home, "Emulation");   // (Windows: C:\Emulation, as Install.ps1)
        // the first install: three numbered parts, the way the user picked them (2026-12-07): 1 the program, 2 your games (what was used
        // before, EmuDeck / RetroDECK / ES-DE, is read here: kept where it is, copied or moved, GamesFrom.cs), 3 BIOS and saves
        Text(pw, settings ? Tr("مكان التثبيت", "Install location") : Tr("١. البرنامج والمحاكيات", "1. The program and emulators"), 18, White, true, "0,6,0,4");
        rootBox = PathRow(pw, defRoot); if (settings) ((Control)rootBox.Parent!).IsEnabled = false;   // an installed PC stays where it is
        if (settings) Text(pw, Tr("يحتاج حسب الأجهزة اللي تختارها: من 1 إلى 15 جيجا تقريباً (بدون الألعاب).", "Needs about 1 to 15 GB depending on the systems you choose (games not included)."), 14, Gray);
        spaceText = Text(pw, "", 14, Green);
        ShowSpace(); rootBox.TextChanged += (_, _) => ShowSpace();
        Text(pw, settings ? Tr("مجلد الألعاب", "Games folder") : Tr("٢. ألعابك", "2. Your games"), 18, White, true, "0,16,0,4");
        foundPanel = new StackPanel(); foundCard = Card(foundPanel, "24,18,24,18", "0,2,0,14", Ds.RBox); foundCard.Background = ShPanel; foundCard.BorderBrush = ShLine; foundCard.BorderThickness = new Thickness(1); foundCard.IsVisible = false; pw.Children.Add(foundCard);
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
        gamesNote = Text(pw, Tr("داخله مجلد لكل جهاز (برنامج التثبيت يسوي الناقص، وأسماءها في صفحة الأجهزة).", "It holds a folder for each system (the setup makes the missing ones; their names are on the systems' page)."), 14, Gray);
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
            gp.Children.Add(new TextBlock { Text = gf.Source, FontSize = 13, Foreground = Gray, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });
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
        if (settings) { RegionBox(libHold); TranslatedBox(libHold); }   // the same game from more than one region: one entry, which region first (Regions.cs); shown in Games and library
        if (settings) Text(libHold, Tr("دليل اللعبة: حط ملف PDF جنب اللعبة وبنفس اسمها، ويطلع \"دليل اللعبة\" في قائمة اللعبة وأنت تلعب.", "Game manual: put a PDF next to the game with the same name (like \"Super Mario World (USA).pdf\"), and \"Game Manual\" shows in the in-game menu."), 14, Gray, false, "0,12,0,8");   // (Manual.cs)
        // the games folder as the person keeps it (GameDetect): each folder with its system (a list to correct it), the loose games (a button sorts them),
        // and the systems page ticks what was found; their folders stay as they are (Installer: a link per system)
        gameScanPanel = new StackPanel(); gameScanBox = new Border { Background = ShPanel, BorderBrush = ShLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Ds.RBox), Padding = T("24,18,24,18"), Margin = T("0,6,0,14"), Child = gameScanPanel, IsVisible = false }; pw.Children.Add(gameScanBox);
        var gameTimer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };   // (typed paths: read once the typing stops)
        gameTimer.Tick += (_, _) => { gameTimer.Stop(); ShowGameScan(); };
        gamesBox.TextChanged += (_, _) => { gameTimer.Stop(); gameTimer.Start(); };
        fromLinks = new WrapPanel { Margin = T("0,4,0,0") }; if (!settings) { fromLinks.Margin = new Thickness(0); pw.Children.Add(NoteCard(fromLinks)); }
        biosTitle = Text(pw, settings ? Tr("مجلد ملفات النظام (BIOS) ونظام الجهاز والمفاتيح (اختياري)", "BIOS, firmware and keys folder (optional)") : Tr("ملفات النظام (BIOS) (اختياري)", "BIOS (optional)"), 18, White, true, "0,16,0,4");
        fromChecks = new StackPanel { IsVisible = false, Margin = T("0,0,0,4") }; pw.Children.Add(fromChecks);
        biosBox = PathRow(pw, "");
        biosHelp = Text(pw, Tr("اختر المجلد اللي فيه ملفاتك، ويدوّر فيه كله (حتى المجلدات اللي داخله) على اللي تحتاجه المحاكيات. تقدر تخليه فاضي وتحط الملفات بعدين من الإعدادات.", "Choose the folder with your files, and it looks through all of it (folders inside too) for what the emulators need. You can leave it empty and add the files later in Settings."), 14, Gray);
        biosText = Text(pw, "", 14, Green);
        fromNote = Text(pw, Tr("تقدر ترجع عن هذا الاختيار بعدين من الإعدادات، قسم المجلدات.", "You can undo this choice later in Settings, Folders."), 13, Gray, false, "0,12,0,0"); fromNote.IsVisible = false;
        if (!settings)
        {
            // (the setup: the BIOS folder and what was found in it on a card of their own, readable over the light picture too; hidden with nothing to say)
            var bs = new StackPanel(); var parts = new[] { (Control)biosBox.Parent!, biosHelp, biosText, fromNote };
            foreach (var c in parts) { pw.Children.Remove(c); bs.Children.Add(c); }
            foreach (var t in new[] { biosHelp, biosText, fromNote }) { t.FontSize = Ds.Small; t.Margin = new Thickness(0, 4, 0, 0); if (t != biosText) t.Foreground = ShText2; }
            var bc = NoteCard(bs); pw.Children.Add(bc);
            void See() => bc.IsVisible = parts.Any(c => c.IsVisible && (c is not TextBlock t || !string.IsNullOrWhiteSpace(t.Text?.Trim('\u200F', '\u200E'))));
            foreach (var c in parts) c.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty || e.Property == TextBlock.TextProperty) See(); };
            See();
        }
        biosTimer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };   // (typed paths: looked at once the typing stops)
        biosTimer.Tick += (_, _) => { biosTimer.Stop(); ScanBios(); };
        biosBox.TextChanged += (_, _) => { biosTimer.Stop(); biosTimer.Start(); };
        if (!settings) { Bios.Dirs = GameDirs; FindBefore(); }

        // ----- your PC: the quality, as the mockup L-n1-quality draws it: what was found in this PC, the quality level as five choices
        // (the one right for this PC marked), and V-Sync as a switch
        var pc = KitPage(); titles[pc] = Tr("الجودة", "Quality"); pPc = pc;
        var auto = Hardware.Auto;
        {
            var hb = KBox(pc, Tr("اللي لقيناه في جهازك", "What we found in your PC"));
            var hw = new UniformGrid { Columns = Hardware.ScreenW > 0 ? 4 : 3, Margin = new Thickness(0, 0, -12, 0) }; hb.Children.Add(hw);
            hw.Children.Add(KTile(0xf2db, Tr("المعالج", "Processor"), Hardware.Cpu == "" ? Tr("ما عرفته", "Not known") : Hardware.Cpu));
            hw.Children.Add(KTile(0xf108, Tr("كرت الشاشة", "Graphics card"), Hardware.Gpu == "" ? Tr("ما عرفته", "Not known") : Hardware.Gpu));
            hw.Children.Add(KTile(0xf538, Tr("الرام", "Memory"), Tr($"{Hardware.RamGb} جيجا", $"{Hardware.RamGb} GB")));
            if (Hardware.ScreenW > 0) hw.Children.Add(KTile(0xf109, Tr("الشاشة", "Screen"), Hardware.HandheldName != "" ? Hardware.HandheldName : $"{Hardware.ScreenW}{L}×{L}{Hardware.ScreenH}"));
        }
        // the level: the recommended mode is the level right for this PC; another level is the custom mode (its picture choices too)
        modeRec = new RadioButton { IsChecked = !curCustom }; modeCus = new RadioButton { IsChecked = curCustom }; KGroup(modeRec, modeCus);
        profPanel = new StackPanel();
        {
            var qb = KBox(pc, Tr("الجودة", "Quality"), Tr("كل الأجهزة تتضبط على هالمستوى.", "Every system is set to this level."));
            var qg = new UniformGrid { Columns = 3, Margin = new Thickness(-0, 4, -14, 0) }; qb.Children.Add(qg);
            foreach (var (k, l1, l2) in new[] {
                ("high", Tr("قوي جداً", "Very strong"), Tr("4K تقريباً في كل الأجهزة", "About 4K on every system")),
                ("desktop", Tr("قوي", "Strong"), Tr("1440p في كل الأجهزة", "1440p on every system")),
                ("mid", Tr("متوسط", "Medium"), Tr("1440p، والأجهزة الثقيلة على 1080p", "1440p, heavy systems at 1080p")),
                ("handheld", Tr("خفيف", "Light"), Tr("1080p، والأداء أولاً. للكروت القديمة وROG Ally", "1080p, performance first. Older cards, ROG Ally")),
                ("small", Tr("محمول بشاشة صغيرة", "Small-screen handheld"), Tr("720p إلى 900p. Steam Deck وأمثاله", "720p to 900p. Steam Deck and the like")) })
            {
                var r = new RadioButton { IsChecked = k == (curProfile != "" ? curProfile : auto) }; profRadios[k] = r;
                KOption(qg, l1, l2 + L, r, k == auto ? Tr("المناسب لجهازك", "Best for you") : null);
                r.IsCheckedChanged += (_, _) => { if (r.IsChecked == true && profPick) modeCus.IsChecked = true; };   // (a level picked: the custom mode, its own level)
            }
            KGroup(profRadios.Values.ToArray());
            profPick = true;
        }
        // V-Sync in every emulator (emu-settings.json "_vsync", the guard): on unless turned off here
        vsyncBox = new CheckBox { IsChecked = curVsync };
        var vsHost = KSwitchBox(pc, Tr("منع تقطيع الصورة (V-Sync)", "No torn picture (V-Sync)"), Tr("الصورة أنعم. اطفه لو جهازك ضعيف وحسّيت اللعبة ثقيلة.", "A smoother picture. Turn it off if your PC is weak and games feel heavy."), vsyncBox);
        // a screen above 120 Hz that is not a whole multiple of 60 (144, 165...) without VRR on: 60 fps games stutter a little with V-Sync
        var hzNote = Text(vsHost, "", 14, Amber, false, "0,6,0,0"); hzNote.IsVisible = false;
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
        if (settings)   // "While you play": back to the spot, rewind, less lag; the notifications, and the apps closed while playing (PlayModeBox.cs)
        {
            var pl = KitPage(); titles[pl] = Tr("وأنت تلعب", "While you play"); pPlay = pl;
            PlayKit(pl); PlayModeKit(pl);
        }

        // ----- systems
        BuildSystems();
        BuildLook();

        // ----- saves (Linux: on this PC, or a copy to a server / network folder; OneDrive and Google Drive have no Linux app of their own)
        var ps = Step(Tr("ملفات الحفظ", "Saves"), settings ? null : Tr("اختر مكان ملفات حفظك. وتحت: ملفات الحفظ اللي عندك من محاكيات قبل.", "Choose where your saves are kept. Below: the saves you have from emulators before.")); pSaves = ps;
        var (curSaves, curSaveFolder) = settings ? SaveBackup.Config() : ("None", "");
        if (curSaves is not ("Folder" or "None" or "OneDrive" or "GoogleDrive" or "Dropbox")) curSaves = "None";
        // the state box (Settings: at the top, under the title; the setup: under the choice): a headline that says it all, the steps under it
        var checkPanel = new StackPanel();
        var checkCard = new Border { Background = Box, CornerRadius = new CornerRadius(10), Padding = T("16,12,16,12"), Margin = T("0,12,0,0"), BorderThickness = new Thickness(1), BorderBrush = Ui.B("#2A4470"), Child = checkPanel };
        // Settings (the mockup s-3-saves): a box with a tile, the headline and one line, "restore an old save" and "check now" at its end;
        // the steps under it only when one needs something; then "where they are kept" as two cards and "in the cloud" as a list
        var stTile = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(14), VerticalAlignment = VerticalAlignment.Center };
        var stHead = new TextBlock { FontSize = 20, FontWeight = FontWeight.Medium, Foreground = ShText, TextWrapping = TextWrapping.Wrap };
        var stSub = KSmall("", 15);
        Border? stCheck = null;
        if (settings)
        {
            var sb = KBox(ps, pad: new Thickness(22, 16));
            var row = new DockPanel(); sb.Children.Add(row);
            var ends = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
            stCheck = KChip(0xf021, Tr("افحص الحين", "Check now"), () => { if (!saveChecksRunning) ShowSaveChecks(); });
            ends.Children.Add(stCheck);
            ends.Children.Add(KChip(0xf1da, Tr("رجّع ملف حفظ قديم", "Restore an old save"), async () => await SaveBackup.ShowRestore(Win)));
            DockPanel.SetDock(ends, Dock.Right); row.Children.Add(ends);
            stTile.Margin = new Thickness(0, 0, 16, 0); DockPanel.SetDock(stTile, Dock.Left); row.Children.Add(stTile);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; tx.Children.Add(stHead); tx.Children.Add(stSub); row.Children.Add(tx);
            checkCard.Child = null; checkPanel.Margin = new Thickness(62, 10, 0, 0); sb.Children.Add(checkPanel);
        }
        var saveChoices = new[] { ("None", Tr("على هالجهاز بس", "On this PC only")), ("OneDrive", Tr("حسابك في OneDrive: نفس ملفات الحفظ في كل أجهزتك، ترتفع بعد كل لعبة وتنزل لما تفتح البرنامج", "Your OneDrive: the same saves on all your PCs, uploaded after each game and downloaded when you open Oasis Play")), ("GoogleDrive", Tr("حسابك في Google Drive: نفس الفكرة", "Your Google Drive: the same idea")), ("Dropbox", Tr("حسابك في Dropbox: نفس الفكرة", "Your Dropbox: the same idea")), ("Folder", Tr("سيرفر أو مجلد في الشبكة، مثل Unraid: نسخة احتياطية بعد كل لعبة، وملفات الحفظ تبقى على الجهاز", "A server or network folder (like Unraid): a backup after each game, and the saves stay on the PC")) };
        // (each Arabic choice starts with Arabic words: a line that started with "OneDrive" read in a muddled order)
        if (!settings) foreach (var (k, t) in saveChoices) { var r = Radio(ps, "saves", t, k == curSaves); saveRadios[k] = r; }
        StackPanel savePlace = ps;
        if (settings)
        {
            foreach (var (k, _) in saveChoices) saveRadios[k] = new RadioButton { IsChecked = k == curSaves };
            KGroup(saveRadios.Values.ToArray());
            // where: two cards side by side
            var wb = KBox(ps, Tr("وين تنحفظ", "Where they are kept")); savePlace = wb;
            var g = new UniformGrid { Columns = 2, Margin = new Thickness(0, 6, -14, 0) }; wb.Children.Add(g);
            KOption(g, Tr("على هالجهاز", "On this PC"), Tr("في مجلد Oasis Play على هالجهاز", "In the Oasis Play folder on this PC"), saveRadios["None"]);
            KOption(g, Tr("سيرفر أو مجلد في الشبكة", "A server or network folder"), Tr("مثل Unraid: نسخة بعد كل لعبة، والملفات تبقى على الجهاز", "Like Unraid: a copy after each game, the saves stay on the PC"), saveRadios["Folder"]);
            // the cloud: one line for each, its button at the end (the one picked: a teal mark)
            var cb = KBox(ps, Tr("في السحابة", "In the cloud"), Tr("نفس ملفات الحفظ في كل أجهزتك: ترتفع بعد كل لعبة، وتنزل لما تفتح البرنامج", "The same saves on all your devices: uploaded after each game, downloaded when you open the program"));
            var clouds = new[] { ("OneDrive", "OneDrive"), ("GoogleDrive", "Google Drive"), ("Dropbox", "Dropbox") };
            for (int i = 0; i < clouds.Length; i++)
            {
                var (k, name) = clouds[i]; var r = saveRadios[k];
                var line = new DockPanel { Margin = new Thickness(0, i == 0 ? 12 : 0, 0, 0) };
                var endBox = new Border { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) }; DockPanel.SetDock(endBox, Dock.Right); line.Children.Add(endBox);
                var ct = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(12), Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 14, 0), Child = FaIcon(0xf0c2, 16, ShText2), VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(ct, Dock.Left); line.Children.Add(ct);
                var cl = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; line.Children.Add(cl);
                cl.Children.Add(new TextBlock { Text = name, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });   // (the start side: mirrored in Arabic)
                var ls = KSmall(""); cl.Children.Add(ls);
                var pick = new Border { Height = Ds.ChipH, MinWidth = 110, CornerRadius = new CornerRadius(Ds.ChipH / 2), Background = Ds.AccGrad, Padding = new Thickness(20, 0), Child = new TextBlock { Text = Tr("اختره", "Use it"), FontSize = Ds.Button, FontWeight = Ds.Medium, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Ds.AccInk, VerticalAlignment = VerticalAlignment.Center } };
                KPress(pick, () => r.IsChecked = true);
                var mark = new Border { Height = Ds.ChipH, MinWidth = 110, CornerRadius = new CornerRadius(Ds.ChipH / 2), Background = P("#262CC4B3", "#1F11998A"), Padding = new Thickness(20, 0), Child = new TextBlock { Text = Tr("مختار", "In use"), FontSize = Ds.Button, FontWeight = Ds.Medium, HorizontalAlignment = HorizontalAlignment.Center, Foreground = ShTeal, VerticalAlignment = VerticalAlignment.Center } };
                void Paint() { bool on = r.IsChecked == true; endBox.Child = on ? mark : pick; ls.Text = on ? Tr("ملفات حفظك هنا", "Your saves are here") : Tr("تدخل بحسابك مرة وحدة بس", "Sign in once only"); }
                r.IsCheckedChanged += (_, _) => Paint(); Paint();
                cb.Children.Add(line);
                if (i < clouds.Length - 1) cb.Children.Add(new Border { Height = 1, Background = ShLine, Margin = new Thickness(56, 12, 0, 12) });
            }
        }
        // the choice as clicked: when a radio turns on, the one before is still on for a moment (it turns off after)
        var saveKind = curSaves;
        saveBox = PathRow(savePlace, curSaveFolder != "" ? curSaveFolder : OperatingSystem.IsWindows() ? @"\\tower\backup" : "/mnt/backup");   // (Windows: a network share, as Install.ps1 shows)
        ((Control)saveBox.Parent!).IsVisible = curSaves == "Folder";   // (only with a network folder picked: it was always shown, under two unpicked choices)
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
            if (settings)
            {
                bool good = h.fg == Green;
                stTile.Background = good ? P("#262CC4B3", "#1F11998A") : bad ? new SolidColorBrush(Color.Parse(Ui.Day ? "#1FD2711A" : "#26FFB062")) : ShGlass;
                stTile.Child = FaIcon(good ? 0xf3ed : h.icon, 19, good ? ShTeal : bad ? new SolidColorBrush(Color.Parse(Ui.Day ? "#B85A0C" : "#FFB062")) : ShText2);
                stHead.Text = h.head + L;
                stSub.Text = running && cachedAt is { } ca ? Tr($"هذي نتيجة آخر فحص ({Ago(ca)})، وأفحص من جديد الحين…", $"This is the last check ({Ago(ca)}); checking again now…")
                    : busy ? Tr("لحظات…", "A moment…") : Tr("آخر فحص: الحين", "Last checked: just now");
                if (stCheck != null) stCheck.Opacity = running ? 0.5 : 1;
                // the steps: only the ones that need something, and the one being done
                foreach (var c in steps.Where(c => c.Ok != true)) StepRow(c, false);
                if (doing != null && cachedAt == null) StepRow(new SaveBackup.Check(null, doing), true);
                checkPanel.IsVisible = checkPanel.Children.Count > 0;
                return;
            }
            var hr = new DockPanel { Margin = T("0,0,0,6") }; var hi = FaIcon(h.icon, 20, h.fg); hi.Margin = T("0,3,10,0"); hi.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(hi, Dock.Left); hr.Children.Add(hi);
            hr.Children.Add(new TextBlock { Text = h.head + L, FontSize = 19, FontWeight = FontWeight.SemiBold, Foreground = h.fg, TextWrapping = TextWrapping.Wrap }); checkPanel.Children.Add(hr);
            if (running && cachedAt is { } at)   // the last result shown while the new one comes
            {
                int ago = (int)(DateTime.Now - at).TotalMinutes;
                var when = ago < 1 ? Tr("قبل شوي", "just now") : ago < 60 ? Tr($"قبل {Lang.Minutes(ago)}", $"{Lang.Minutes(ago)} ago") : at.ToString("d/M h:mm", System.Globalization.CultureInfo.InvariantCulture);
                Text(checkPanel, Tr($"هذي نتيجة آخر فحص ({when})، وأفحص من جديد الحين…", $"This is the last check ({when}); checking again now…"), 13, Gray, false, "0,0,0,6");
            }
            var rows = steps.Select(c => (c, isDoing: false)).ToList();
            if (doing != null && cachedAt == null) rows.Add((new SaveBackup.Check(null, doing), true));   // the step being done now
            foreach (var (c, isDoing) in rows) StepRow(c, isDoing);
            if (checkBtn.Parent is Panel old) old.Children.Remove(checkBtn); checkPanel.Children.Add(checkBtn);   // "Check now" in the box, under the steps
            void StepRow(SaveBackup.Check c, bool isDoing)
            {
                var row = new DockPanel { Margin = T("0,2,0,2") }; checkPanel.Children.Add(row);
                if (c.Fix != null && !running)
                {
                    var fb = Btn(c.FixLabel ?? Tr("صلّحه", "Fix it"), pad: "10,3,10,3"); if (!settings) { fb.Classes.Add("kpill"); fb.CornerRadius = new CornerRadius(22); fb.Padding = T("16,6,16,6"); }   // (the setup: the kit's glass pill, SetupShell.cs SuSaves) fb.Margin = T("10,0,0,0"); fb.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(fb, Dock.Right); row.Children.Add(fb);
                    var fix = c.Fix; fb.Click += async (_, _) => { fb.IsEnabled = false; fb.Content = "…"; try { await fix(); } catch (Exception x) { Ui.Log("saves fix: " + x.Message); } ShowSaveChecks(); };
                }
                var ic = FaIcon(isDoing ? 0xf254 : c.Ok == true ? 0xf00c : c.Ok == false ? 0xf071 : 0xf05a, 13, isDoing ? White : c.Ok == true ? Green : c.Ok == false ? Amber : Gray);
                ic.Margin = T("0,3,8,0"); ic.VerticalAlignment = VerticalAlignment.Top; ic.Width = 18; DockPanel.SetDock(ic, Dock.Left); row.Children.Add(ic);
                row.Children.Add(new TextBlock { Text = c.Text + (isDoing ? "…" : "") + L, FontSize = settings ? 14 : 16, Foreground = isDoing ? (settings ? White : ShText) : c.Ok == false ? Amber : (settings ? Gray : ShText2), TextWrapping = TextWrapping.Wrap });
                if (c.Path != null) { var pt = Text(checkPanel, c.Path, 13, Gray, false, "26,0,0,2"); pt.FlowDirection = FlowDirection.LeftToRight; pt.HorizontalAlignment = HorizontalAlignment.Left; }   // a path on its own line, left to right
            }
        }
        string Ago(DateTime at) { int ago = (int)(DateTime.Now - at).TotalMinutes; return ago < 1 ? Tr("قبل شوي", "just now") : ago < 60 ? Tr($"قبل {Lang.Minutes(ago)}", $"{Lang.Minutes(ago)} ago") : at.ToString("d/M h:mm", System.Globalization.CultureInfo.InvariantCulture); }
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
                    { cached = o["steps"]!.AsArray().Select(s => new SaveBackup.Check((bool?)(s!["ok"] ?? s["Ok"]), (string?)(s["text"] ?? s["Text"]) ?? "", (string?)(s["path"] ?? s["Path"]))).ToList(); cachedAt = DateTime.Parse((string)o["time"]!, System.Globalization.CultureInfo.InvariantCulture); }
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
        BuildImport(settings ? importHold : ps);   // (Settings: on the Backup tab, "Backup and import")
        // (restore an older save, <root>/Backups/Saves: its button is in the status box at the top, s-3-saves)

        // ----- extras
        var pe = Step(Tr("إضافات", "Extras"), settings ? Tr("كلها اختيارية.", "All optional.") : Tr("كلها اختيارية، وتقدر تغيّرها بعدين من الإعدادات داخل Oasis Play", "All optional, and you can change them later from Settings inside Oasis Play")); pExtras = pe;
        fpsBox = new CheckBox { Content = Tr("عدّاد الفريمات فوق اللعبة (تقدر تطفيه وتشغّله من القائمة داخل اللعبة)", "Frame counter over the game (you can turn it off and on from the in-game menu)"), IsChecked = curFps, Margin = T("0,0,0,6") }; pe.Children.Add(fpsBox);
        mediaBox = new CheckBox { Content = Tr("تنزيل الأغلفة والصور ومعلومات الألعاب من الإنترنت (موصى به)", "Download covers, pictures and game info from the internet (recommended)"), IsChecked = !settings }; pe.Children.Add(mediaBox);
        Text(pe, Tr("الإنجازات: RetroAchievements", "Achievements: RetroAchievements"), 18, White, true, "0,18,0,4");
        var (raBox, raImg) = PicRow(pe); SetPic(raImg, "ra");
        Text(raBox, Tr("إنجازات مثل تروفيز البلايستيشن، بس للألعاب القديمة: تطلع لك وأنت تلعب. تحتاج حساب مجاني من RetroAchievements (اختياري).", "Achievements like PlayStation trophies, but for the old games: they pop up while you play. Needs a free RetroAchievements account (optional)."), 14, Gray);
        var link = new TextBlock { Text = Tr("ما عندك حساب؟ سجّل مجاناً من هنا", "No account? Sign up for free here") + R, Foreground = Accent, TextDecorations = TextDecorations.Underline, Cursor = new Cursor(StandardCursorType.Hand), Margin = T("0,0,0,8") };
        link.PointerPressed += (_, _) => OpenUrl("https://retroachievements.org/createaccount.php"); raBox.Children.Add(link);
        link.Focusable = true; link.Tag = (Action)(() => OpenUrl("https://retroachievements.org/createaccount.php"));   // (the controller reaches it too: PadNav presses its Tag)
        link.HorizontalAlignment = HorizontalAlignment.Left;   // (its ring around the words, not the whole line; the start side in both languages)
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
        steamHere = OperatingSystem.IsWindows() ? WinSteamPath() != ""   // (Windows: Steam's own key, as Install.ps1; add-to-steam.ps1 adds it on Save, and Steam closes and opens again)
            : new[] { ".steam/steam", ".local/share/Steam", ".var/app/com.valvesoftware.Steam/.local/share/Steam" }.Any(d => Directory.Exists(Path.Combine(Home, d)));
        steamBox = new CheckBox { Content = new TextBlock { Text = Tr("أضف Oasis Play لمكتبة Steam بصوره، عشان تشغّله من Steam أو Big Picture أو وضع اللعب (Game Mode). وقت الإضافة ينقفل Steam ويرجع يفتح لحاله، وينطفي Steam Input لـ Oasis Play بس عشان يدك تشتغل مثل ما هي (ما عدا الأجهزة المحمولة).", "Add Oasis Play to the Steam library with its pictures, to start it from Steam, Big Picture or Game Mode. Steam closes and opens again by itself while it is added, and Steam Input is turned off for Oasis Play only, so your controller works as it is (not on handhelds).") + L, TextWrapping = TextWrapping.Wrap }, Margin = T("0,14,0,0") };
        if (steamHere) pe.Children.Add(steamBox);
        if (settings) ExtrasKit(pe, raBox, raPanel, link, curRaUser);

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
        barPct = new TextBlock { Foreground = White, FontSize = 15, FontWeight = FontWeight.SemiBold, Width = 52, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(barPct, Dock.Right); barRow.Children.Add(barPct);
        instBar = new ProgressBar { Height = 14, MinHeight = 14, Minimum = 0, Maximum = 100, Foreground = Accent, Background = Box, VerticalAlignment = VerticalAlignment.Center }; barRow.Children.Add(instBar);
        logBox = new TextBox { Height = 220, IsReadOnly = true, FlowDirection = FlowDirection.LeftToRight, FontSize = 13, Foreground = Gray, IsVisible = false, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap }; pz.Children.Add(logBox);
        emuEnd = new StackPanel { Margin = T("0,12,0,0"), IsVisible = false }; pz.Children.Add(emuEnd);
        // after the first install: the one next thing, adding games, and where
        var agDock = new DockPanel(); addGames = Card(agDock, "16,12,16,12", "0,14,0,0"); addGames.IsVisible = false; pz.Children.Add(addGames);
        agOpen = Btn(Tr("افتح المجلد", "Open the folder"), main: true, pad: "16,6,16,6"); agOpen.Margin = T("12,0,0,0"); agOpen.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(agOpen, Dock.Right); agDock.Children.Add(agOpen);
        agText = new TextBlock { FontSize = 15, Foreground = White, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }; agDock.Children.Add(agText);
        agOpen.Click += (_, _) => { var g = gamesBox.Text?.Trim() ?? ""; if (g == "") return; try { Directory.CreateDirectory(g); WinJobs.Open(g); } catch (Exception x) { Ui.Log("open games: " + x.Message); } };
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
            var q = rootBox.Text?.Trim() ?? ""; if (!Path.IsPathRooted(q)) { spaceText.Text = Tr("المساحة: اختر مجلد في جهازك", "Space: choose a folder in your PC"); spaceText.Foreground = Amber; return; }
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
    /// Settings: the systems with games in their folder that were not chosen (NewSystems.cs): said on their tiles
    readonly Dictionary<string, TextBlock> sysHas = new(); TextBlock? sysFoundText;
    async void SayFound()
    {
        try { foreach (var x in await Task.Run(NewSystems.Find)) if (sysHas.TryGetValue(x.Id, out var t)) { t.Text = Tr($"لقينا {Lang.Games(x.Games)}", $"{Lang.Games(x.Games)} found"); t.IsVisible = true; } }
        catch (Exception e) { Ui.Log("new systems: " + e.Message); }
    }
    /// the page shown (null while a save runs): what was looked for in Settings opens the systems' page only when the player is still where they asked
    public object? PageNow => running ? null : sv.Content;
    /// the notice of the games pressed: the systems' page with these picked, one press on Save adds them
    public void AddSystems(List<NewSystems.Found> found) => Guard(() =>
    {
        GoSection("systems"); foreach (var x in found) if (sysTiles.ContainsKey(x.Id)) SetTile(x.Id, true);
        if (sysFoundText is not { } t) return;
        t.Text = Tr($"لقينا ألعاب {NewSystems.Names(found)} في مجلد ألعابك واخترناها لك. اضغط «{next.Content}» وتطلع مع ألعابك.", $"Found games for {NewSystems.Names(found)} in your games folder and picked them for you. Press \"{next.Content}\" and they join your games.");
        t.IsVisible = true;
    });
    void BuildSystems()
    {
        var p = Page(); titles[p] = Tr("الأجهزة", "Systems"); pSys = p;
        Text(p, Tr("أجهزتك", "Your systems"), 26, White, true, "0,0,0,4");
        Text(p, settings ? Tr("اضغط على جهاز تضيفه أو تشيله. محاكي الجهاز الجديد ينزل لما تحفظ.", "Press a system to add or remove it. A new system's emulator is downloaded when you save.") : Tr("اختر الأجهزة اللي عندك ألعابها، واللي في مجلد ألعابك مختارة من نفسها. محاكي الجهاز ينزل بس لو اخترته.", "Choose the systems you have games for; the ones in your games folder are chosen already. A system's emulator is only downloaded if you choose it."), 14, Gray, false, "0,0,0,6");
        if (settings) { sysFoundText = Text(p, "", 16, Green, false, "0,4,0,8"); sysFoundText.IsVisible = false; }
        biosMissText = Text(p, "", 14, Amber, false, "0,0,0,6");   // what is missing for the systems ticked (ShowBiosMissing)
        biosPicks.Add(BiosPick(p));
        var makers = new List<(string, string[])> { (Tr("بلايستيشن", "PlayStation"), new[] { "psx", "ps2", "ps3", "psp", "psvita" }), (Tr("إكس بوكس", "Xbox"), new[] { "xbox", "xbox360" }), (Tr("نينتندو", "Nintendo"), new[] { "nes", "snes", "n64", "gc", "wii", "wiiu", "switch", "switch2", "gb", "gbc", "gba", "nds", "n3ds" }), (Tr("سيجا", "Sega"), new[] { "mastersystem", "gamegear", "genesis", "sega32x", "segacd", "saturn", "dreamcast" }) };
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
                sp.Children.Add(new TextBlock { Text = (string)s["name"]! + L, FontSize = 15, FontWeight = FontWeight.Medium, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = White });
                sp.Children.Add(new TextBlock { Text = "Games/" + (string)s["folder"]!, FontSize = 13, Foreground = Gray, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right });
                if (settings) { var has = new TextBlock { FontSize = 13, Foreground = Green, IsVisible = false }; sysHas[id] = has; sp.Children.Add(has); }
                // PS3 and Switch lean on the processor: a warning on their tiles when this PC's is weak
                if (Hardware.CpuWeak && id is "ps3" or "xbox360" or "switch" or "switch2")
                {
                    sp.Children.Add(new TextBlock { Text = Tr("⚠ يحتاج معالج أقوى", "⚠ Needs a stronger processor"), FontSize = 12, Foreground = Amber, TextTrimming = TextTrimming.CharacterEllipsis });
                    ToolTip.SetTip(sp, Tr($"{s["name"]}: يعتمد على المعالج أكثر من كرت الشاشة، ومعالجك ({Hardware.Cpu}) ممكن ما يلحق. الألعاب الخفيفة تمشي، والثقيلة ممكن تتقطع.", $"{s["name"]}: leans on the processor more than the graphics card, and your processor ({Hardware.Cpu}) may not keep up. Light games run; heavy ones may stutter."));
                }
                var tile = new Border { Width = 206, MinHeight = 62, Margin = T("0,0,10,10"), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2), Padding = T("12,6"), Child = sp, Cursor = new Cursor(StandardCursorType.Hand) };
                sysTiles[id] = tile; SetTile(id, curSystems?.Contains(id) ?? true);
                tile.PointerPressed += (_, _) => SetTile(id, !sysOn[id]); tile.Tag = (Action)(() => SetTile(id, !sysOn[id]));   // (Tag: ✕ / A on a controller, PadNav)
                tile.PointerEntered += (_, _) => tile.Opacity = 0.85; tile.PointerExited += (_, _) => tile.Opacity = 1;
                wrap.Children.Add(tile);
            }
        }
        if (settings) SayFound();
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
    void SetTile(string id, bool on) { sysOn[id] = on; var t = sysTiles[id]; t.Background = on ? TileOn : Box; t.BorderBrush = on ? Accent : Dim; ShowBiosMissing(); ShowDownload(); SuPaintTile(id); }
    // how much the emulators of the ticked systems download, and about how long (on about 8 MB a second; RetroArch once for all its systems)
    TextBlock? dlText;
    static readonly Dictionary<string, int> DlMb = new() { ["DuckStation"] = 40, ["PCSX2"] = 50, ["RPCS3"] = 160, ["PPSSPP"] = 60, ["Lichii"] = 90, ["Cemu"] = 50, ["Dolphin"] = 50, ["RA-Nintendo"] = 30, ["RA-Sega"] = 20, ["RA-MSX"] = 5, ["RA-Atari"] = 3, ["RA-NEC"] = 2, ["xemu"] = 10, ["Xenia"] = 10, ["Vita3K"] = 40, ["RA-Arcade"] = 25 };
    void ShowDownload()
    {
        if (dlText == null) return;
        var ids = sysOn.Where(k => k.Value).Select(k => k.Key).ToHashSet(); int n = ids.Count;
        if (n == 0) { dlText.Text = Tr("ما اخترت ولا جهاز: ما بننزّل شي.", "No system chosen: nothing is downloaded."); return; }
        var emus = catalog.Where(e => e!["systems"]!.AsArray().Any(s => ids.Contains((string)s!["id"]!))).Select(e => (string)e!["id"]!).ToList();
        int mb = emus.Sum(e => DlMb.TryGetValue(e, out var v) ? v : 60) + (emus.Any(e => e.StartsWith("RA-")) ? 200 : 0);
        string size = mb < 1000 ? Tr($"{mb} ميجا", $"{mb} MB") : Tr($"{Math.Round(mb / 1024.0, 1)} جيجا", $"{Math.Round(mb / 1024.0, 1)} GB");
        int min = Math.Max(1, (int)Math.Ceiling(mb / 8.0 / 60));
        string nA = Lang.Systems(n);
        string mA = Lang.Minutes(min);
        dlText.Text = Tr($"⬇ بننزّل محاكيات {nA}: تقريباً {size}، وتاخذ قرابة {mA}. يتغيّر لما تشيل جهاز أو تضيفه.", $"⬇ We will download the emulators for {n} system{(n == 1 ? "" : "s")}: about {size}, around {min} minute{(min == 1 ? "" : "s")}. It changes as you add or remove a system.") + L;
    }

    // ---- the games folder as the person keeps it
    StackPanel gameScanPanel = null!; Border gameScanBox = null!; GameDetect.Result? gameScan; readonly Dictionary<string, string> gameSys = new(); int gameRound;
    // ---- what the person used before (Existing.cs): found by its own settings; one found is used right away (part 2 of the page shows
    // its three choices: keep / copy / move, GamesFrom.cs), several: a button on each; a folder can be picked by hand (another drive)
    async void FindBefore()
    {
        // test: --from-folders "a;b": made-up programs' folders found as if picked by hand (the many-programs choice, nothing real touched)
        if (App.Args.SkipWhile(a => a != "--from-folders").Skip(1).FirstOrDefault() is { } ff)
            foreach (var d in ff.Split(';', StringSplitOptions.RemoveEmptyEntries)) if (Existing.FromFolder(d) is { } fx && !Existing.Picked.Any(q => q.Roms == fx.Roms)) Existing.Picked.Add(fx);
        var list = await Task.Run(() => { try { return Existing.Find(); } catch (Exception x) { Ui.Log("found before: " + x.Message); return new List<Found>(); } });
        before0 ??= (rootBox.Text ?? "", gamesBox.Text ?? "", biosBox.Text ?? "");
        // every program found, the one with the most games first and chosen (the list shows them all, to pick another or none)
        foundList = list.OrderByDescending(x => Existing.SystemsWithGames(x.Roms)).ToList(); if (foundList.Count > 0) UseFound(foundList[0]); else ShowFromPage();
        if (App.Args.Contains("--from-all")) foreach (var x in foundList.Skip(1).ToList()) SwitchFound(x);   // test: every program found ticked (setup --page 2 --from-all)
        if (App.Args.SkipWhile(a => a != "--from-kind").Skip(1).FirstOrDefault() is { } tk && fromCur != null) SetFromKind(tk);   // test: setup --page 2 --from-kind copy|move
        if (App.Args.Contains("--from-none") && fromCur != null) { DontUse(); if (App.Args.SkipWhile(a => a != "--games").Skip(1).FirstOrDefault() is { } tg) gamesBox.Text = tg; }   // test: nothing used, the --games folder kept
        if (double.TryParse(App.Args.SkipWhile(a => a != "--scroll").Skip(1).FirstOrDefault(), out var sy)) Avalonia.Threading.DispatcherTimer.RunOnce(() => sv.Offset = new Vector(0, sy), TimeSpan.FromMilliseconds(1200));   // test: setup --page 2 --scroll 900
        foundDone = true;
    }
    bool foundDone;   // (the test install, --go, waits for it: a program found moves our folder away from its own)
    (string root, string games, string bios)? before0;   // the boxes as they were before anything was used ("don't use it")
    string fromKind = "", fromPath = "", fromName = "";   // the games of the program used before: keep / copy / move (GamesFrom.cs); Settings: revert-copy / revert-move
    Found? fromCur; List<Found> foundList = new(); bool fromSaves = true; string fromSize = ""; bool fromMovedRoot;
    Border foundCard = null!; StackPanel foundPanel = null!, fromOpts = null!, fromChecks = null!; WrapPanel fromLinks = null!; Control? otherRow;
    TextBlock destLabel = null!, gamesNote = null!, biosTitle = null!, biosHelp = null!, fromNote = null!;
    static bool Inside(string a, string b)
    {
        // (Windows: either slash, any case, as Install.ps1's Get-FoundInside)
        if (OperatingSystem.IsWindows()) { a = a.Replace('\\', '/').ToLowerInvariant(); b = b.Replace('\\', '/').ToLowerInvariant(); }
        a = a.TrimEnd('/'); b = b.TrimEnd('/'); return a != "" && b != "" && (a == b || a.StartsWith(b + "/"));
    }
    /// Windows: the system drive's top (C:\), where the setup suggests its folders; null elsewhere
    static string? WinDrive => OperatingSystem.IsWindows() ? (Environment.GetEnvironmentVariable("SystemDrive") ?? "C:") + "\\" : null;

    void UseFound(Found f)
    {
        var r = rootBox.Text?.Trim() ?? "";
        fromMovedRoot = Inside(r, f.Home) || Inside(f.Home, r) || Inside(f.Roms, r);
        if (fromMovedRoot) rootBox.Text = Path.Combine(WinDrive ?? Home, "OasisPlay");   // our folder apart from theirs (their games and settings stay theirs)
        fromCur = f; fromPath = f.Roms; fromName = f.Name; fromSaves = true; fromSize = "";
        biosBox.Text = f.Bios; SetFromKind("keep");
        Ui.Log($"found before: using {f.Name} ({f.Roms})");
        _ = Task.Run(() => { try { return new DirectoryInfo(f.Roms).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Sum(x => x.Length) / (1L << 30); } catch { return 0L; } })
            .ContinueWith(t => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (fromCur == f && t.Result > 0) { fromSize = Tr($" تحتاج {t.Result} جيجا زيادة.", $" Needs {t.Result} GB more."); ShowFromPage(); } }));
    }
    /// more than one program ticked (as Install.ps1's $script:fromMore): the first is the main one (fromCur: its folder, its BIOS), the
    /// others' games come to our folder the same way (copy or move; "keep" is for one program only)
    List<Found> fromMore = new();
    bool FoundOn(Found x) => fromCur?.Roms == x.Roms || fromMore.Any(m => m.Roms == x.Roms);
    /// a program's card pressed: ticked or unticked (Install.ps1 Switch-Found)
    void SwitchFound(Found x)
    {
        if (fromCur != null && fromCur.Roms == x.Roms)
        {
            // the main one unticked: the next ticked one becomes the main one (the same choice), or none is used
            if (fromMore.Count > 0) { var k = fromKind; var n = fromMore[0]; var rest = fromMore.Skip(1).ToList(); UseFound(n); fromMore = rest; if (k != "keep" || rest.Count > 0) SetFromKind(k == "keep" && rest.Count > 0 ? "copy" : k); }
            else DontUse();
        }
        else if (fromMore.Any(m => m.Roms == x.Roms)) { fromMore = fromMore.Where(m => m.Roms != x.Roms).ToList(); ShowFromPage(); if (x.Bios != "") ScanBios(); }
        else if (fromCur == null) UseFound(x);
        else { fromMore.Add(x); if (fromKind == "keep") SetFromKind("copy"); else ShowFromPage(); if (x.Bios != "") ScanBios(); }   // ("keep" is for one program only)
        Ui.Log($"found before: ticked {string.Join(", ", new[] { fromCur }.Concat(fromMore).Where(q => q != null).Select(q => q!.Name))}");
    }
    void SetFromKind(string k)
    {
        if (fromCur == null) return; if (k == "keep" && fromMore.Count > 0) return; fromKind = k;
        var r = rootBox.Text?.Trim().TrimEnd('/') ?? "";
        gamesBox.Text = k == "keep" ? fromCur.Roms : Path.Combine(OtherDrive(r)?.path ?? r, "Games");   // (copy / move: on another drive with more room when there is one)
        ShowFromPage(); ShowGameScan();
    }
    void DontUse()
    {
        fromCur = null; fromKind = ""; fromPath = ""; fromName = ""; fromMore = new();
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
            Text(foundPanel, (foundList.Count == 1 ? Tr("دوّرنا في جهازك ولقينا برنامج ألعاب:", "We searched your PC and found a games program:") : Tr($"دوّرنا في جهازك ولقينا {foundList.Count} برامج ألعاب. اختر اللي تبي ألعابها، واحد أو أكثر:", $"We searched your PC and found {foundList.Count} games programs. Pick the ones whose games you want, one or more:")) + L, Ds.BoxTitle, ShText, false, "0,0,0,10").FontWeight = Ds.Strong;
            string Sys(int n) => n == 1 ? "لجهاز واحد" : n == 2 ? "لجهازين" : n <= 10 ? $"لـ {n} أجهزة" : $"لـ {n} جهاز";
            // every program a card with a tick (as Install.ps1): more than one can be ticked, and the choice under them is for all of them
            void Line(Found? x)
            {
                bool on = x == null ? fromCur == null : FoundOn(x);
                int n = Existing.SystemsWithGames(x!.Roms);
                TickCard(foundPanel, "found:" + x.Roms, x.Name, (n > 0 ? Tr($"ألعاب {Sys(n)} · ", $"Games for {n} {(n == 1 ? "system" : "systems")} · ") : Tr("ما فيه ألعاب للحين · ", "No games yet · ")) + "\u200E" + x.Roms + "\u200E", on, false, () => SwitchFound(x));
            }
            foreach (var x in foundList) Line(x);
            Text(foundPanel, (f != null ? Tr("تقدر تختار أكثر من واحد. ما تبي شي منها؟ شيل العلامة عنها، ونبدأ بمجلد ألعاب جديد.", "You can pick more than one. Want none of them? Untick them and we start with a new games folder.") : Tr("ما اخترت شي منها: نبدأ بمجلد ألعاب جديد. اضغط على برنامج تبي ألعابه.", "None picked: we start with a new games folder. Press a program to use its games.")) + L, Ds.Small, ShText2, false, "0,8,0,0").TextWrapping = TextWrapping.Wrap;
        }
        // what to do with its games: three cards, the chosen one lit
        fromOpts.IsVisible = used;
        if (used)
        {
            Text(fromOpts, fromMore.Count > 0 ? Tr("وش نسوي في ألعابهم وملفاتهم؟", "What should we do with their games and files?") : Tr("وش نسوي في ألعابه وملفاته؟", "What should we do with its games and files?"), 22, ShText, false, "0,10,0,10").FontWeight = FontWeight.Medium;
            var nm = string.Join(Tr("، ", ", "), new[] { f!.Name }.Concat(fromMore.Select(m => m.Name)));   // (all the programs ticked, as Install.ps1)
            // (the same choice for the games and what goes with them: Wii U updates and DLC, Switch mods; Migrate.cs)
            foreach (var (k, head, sub) in new[] {
                ("keep", Tr("خلها في مكانها", "Keep them where they are"), fromMore.Count > 0 ? Tr("لما تختار أكثر من برنامج، ألعابهم تجي لمجلد واحد عندنا: اختر النسخ أو القص.", "With more than one program, their games come to one folder of ours: choose copy or move.") : Tr($"نستخدمها من مجلدات {nm}{L} نفسها: الألعاب وتحديثاتها وإضافاتها والمودات. ما تاخذ مساحة زيادة، و{nm}{L} يبقى يلقاها.", $"We use them from {nm}'s own folders: the games, their updates, DLC and mods. No extra space, and {nm} still finds them.")),
                ("copy", Tr("انسخها لمجلداتنا", "Copy them to our folders"), Tr($"ننسخها لمجلدات Oasis Play بترتيبنا، مجلد لكل جهاز.{fromSize} والأصل يبقى عند {nm}{L}.", $"We copy them to Oasis Play's folders, a folder per system.{fromSize} The originals stay with {nm}.")),
                ("move", Tr("انقلها لمجلداتنا (قص)", "Move them to our folders (cut)"), Tr($"ننقلها لمجلدات Oasis Play بترتيبنا، بدون مساحة زيادة لو نفس القرص. {nm}{L} ما يلقاها بعدها.", $"We move them to Oasis Play's folders, no extra space on the same drive. {nm} won't find them after that.")) })
            {
                var on = fromKind == k; bool offKeep = k == "keep" && fromMore.Count > 0;
                var kk = k; var card = TickCard(fromOpts, "kind:" + k, head, sub, on, true, () => { if (fromKind != kk) SetFromKind(kk); }, k == "keep" ? Tr("المستحسن", "Recommended") : null);
                if (offKeep) { card.Opacity = 0.5; card.IsEnabled = false; }   // ("keep" is for one program only)
            }
            // what else comes over, and what does not (and why)
            var what = new StackPanel();
            Text(what, Tr($"ينتقل من {nm}{L} بعد:", $"Also coming over from {nm}:") + L, Ds.Label, ShText, false, "0,0,0,6").FontWeight = Ds.Medium;
            foreach (var w in new[] {
                Tr($"✓ ملفات الحفظ: ننسخها، وتبقى عند {f.Name}{L} بعد (تشوفها في صفحة الحفظ)", $"✓ Saves: copied, and {f.Name} keeps them too (see the Saves page)"),
                Tr("✓ ملفات النظام (BIOS): ننسخها لمجلدنا", "✓ System files (BIOS): copied to our folder"),
                Tr("✓ المفضلة وعدد مرات اللعب", "✓ Favorites and play counts"),
                Tr("✓ حساب الإنجازات لو كان مسجّل فيه", "✓ Your achievements account, if you were signed in"),
                Tr("✓ تحديثات وإضافات Wii U والسويتش، ومودات السويتش: مثل اختيارك فوق", "✓ Wii U and Switch updates and DLC, Switch mods: as you chose above"),
                f.Kind is "emudeck" or "retrodeck" or "esde" ? Tr("✓ فيديوهات الألعاب: نجيبها أول ما تفتح Oasis Play، والأصل يبقى مكانه", "✓ Games' videos: brought in when you first open Oasis Play, the originals stay") : "",
                Tr("✗ الصور: ننزّلها من مكتبتنا، بأسماء ووصف بالعربي", "✗ Pictures: we download ours, with Arabic names and descriptions"),
                Tr("✗ إعدادات المحاكيات: نحط إعداداتنا الجاهزة", "✗ Emulator settings: ours are set up for you") }.Where(w => w != ""))
                Text(what, w + L, Ds.Small, ShText2, false, "0,3,0,0").TextWrapping = TextWrapping.Wrap;
            // the games it put in Steam one by one start it, not Oasis Play: said, not changed
            var inSteam = f.Kind is "emudeck" or "retrodeck" ? Migrate.SteamGames(f.Home, f.Name) : 0;
            if (inSteam > 0) Text(what, Tr($"✗ الألعاب اللي حطها {f.Name}{L} في Steam ({inSteam}): ما راح تشتغل مع Oasis Play. شغّل ألعابك من Oasis Play نفسه.", $"✗ The games {f.Name} put in Steam ({inSteam}): they won't work with Oasis Play. Start your games from Oasis Play itself.") + L, Ds.Small, ShText2, false, "0,3,0,0").TextWrapping = TextWrapping.Wrap;
            // Linux: EmuDeck's emulators are the same programs (Flathub and their usual folders): their settings become ours for it too
            if (f.Kind == "emudeck") Text(what, Tr($"تنبيه: نستخدم نفس المحاكيات اللي يستخدمها {f.Name}{L}، فإعداداتها بتتغيّر عنده بعد.", $"Note: we use the same emulators {f.Name} uses, so their settings change there too.") + L, Ds.Small, ShAccW, false, "0,8,0,0").TextWrapping = TextWrapping.Wrap;
            fromOpts.Children.Add(new Border { CornerRadius = new CornerRadius(Ds.RBox), Padding = T("24,18,24,18"), Margin = T("0,2,0,14"), Background = ShPanel, BorderBrush = ShLine, BorderThickness = new Thickness(1), Child = what });
        }
        // the games folder: as before when nothing is used; for a copy or a move "where should the new folder be?"; for "keep" not shown
        destLabel.IsVisible = newFolder && suParts.Count == 0;
        foreach (var c in new Control?[] { (Control?)gamesBox.Parent, gamesNote }) if (c != null) c.IsVisible = (!used || newFolder) && suParts.Count == 0;   // (the first install's new look: the cards on top hold the folder)
        if (otherRow != null && used && !newFolder) otherRow.IsVisible = false;
        if (used) gameScanBox.IsVisible = false;   // (still read: the systems page ticks what is there)
        // the links under part 2
        // ("don't use any" is the last line of the list above; here only a program the search can't see: another drive, a memory card)
        fromLinks.Children.Add(new TextBlock { Text = (foundList.Count == 0 ? Tr("عندك ألعاب في EmuDeck أو RetroDECK أو ES-DE على قرص ثاني أو بطاقة ذاكرة؟", "Have games in EmuDeck, RetroDECK or ES-DE on another drive or a memory card?") : Tr("فيه برنامج ثاني على قرص ثاني أو بطاقة ذاكرة؟", "Another one on another drive or a memory card?")) + L, FontSize = Ds.Small, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center, Margin = T("0,0,10,0") });
        var pick = KChip(0xf07c, Tr("اختر مجلده", "Choose its folder"), async () =>
        {
            var d = await PickFolder(); if (d == null) return;
            var x = Existing.FromFolder(d);
            if (x == null) { await Msg(Tr("ما لقيت ألعاب في هالمجلد. اختر المجلد اللي داخله مجلد roms، أو مجلد الألعاب نفسه.", "No games found in that folder. Choose the folder that has the roms folder in it, or the games folder itself.")); return; }
            Existing.Picked.RemoveAll(q => q.Roms == x.Roms); Existing.Picked.Insert(0, x);
            foundList = foundList.Where(q => q.Roms != x.Roms).Prepend(x).ToList(); UseFound(x);
        });
        fromLinks.Children.Add(pick);
        // part 3: its BIOS and its saves, two ticks; nothing used: the BIOS folder box
        biosTitle.Text = used ? Tr("ملفات النظام (BIOS) وملفات الحفظ", "BIOS and saves") : settings ? Tr("مجلد ملفات النظام (BIOS) ونظام الجهاز والمفاتيح (اختياري)", "BIOS, firmware and keys folder (optional)") : Tr("ملفات النظام (BIOS) (اختياري)", "BIOS (optional)");
        fromChecks.IsVisible = used;
        bool biosFromIt = used && f!.Bios != "" && biosBox.Text?.Trim() == f.Bios;
        if (used)
        {
            if (f!.Bios != "")
            {
                TickCard(fromChecks, "bios", Tr($"ملفات النظام (BIOS) من مجلد {f.Name}", $"The BIOS files from {f.Name}'s folder"), null, biosFromIt, false, () => { biosBox.Text = biosFromIt ? "" : f.Bios; ShowFromPage(); });
            }
            TickCard(fromChecks, "saves", Tr($"ملفات حفظ {f.Name} تنتسخ لنا آخر التثبيت", $"{f.Name}'s saves are copied in at the end of the install"), null, fromSaves, false, () => { fromSaves = !fromSaves; ShowFromPage(); });
        }
        foreach (var c in new Control?[] { (Control?)biosBox.Parent, biosHelp }) if (c != null) c.IsVisible = !biosFromIt;
        fromNote.IsVisible = newFolder;
        if (used && fromMovedRoot) fromNote.Text = Tr($"برنامجنا ينثبت في مجلد ثاني ‏(‎{rootBox.Text}‎)‏ عشان ما يتداخل مع مجلد {f!.Name}{L}.", $"Our program goes in another folder ({rootBox.Text}) so it doesn't mix with {f!.Name}'s folder.") + (newFolder ? Tr("\nوتقدر ترجع عن هذا الاختيار بعدين من الإعدادات، قسم المجلدات.", "\nYou can undo this choice later in Settings, Folders.") : "");
        else fromNote.Text = Tr("تقدر ترجع عن هذا الاختيار بعدين من الإعدادات، قسم المجلدات.", "You can undo this choice later in Settings, Folders.");
        if (used && fromMovedRoot) fromNote.IsVisible = true;
        // (the page is drawn again after every press: the controller's ring stays on the card pressed)
        if (tickAt != "" && tickCards.GetValueOrDefault(tickAt) is { } tc) { tickAt = ""; Avalonia.Threading.Dispatcher.UIThread.Post(() => tc.Focus(), Avalonia.Threading.DispatcherPriority.Input); }
    }
    static Border NoteCard(Control inside) => new() { CornerRadius = new CornerRadius(Ds.RBox), Padding = new Thickness(24, 14), Margin = new Thickness(0, 2, 0, 14), Background = ShPanel, BorderBrush = ShLine, BorderThickness = new Thickness(1), Child = inside };
    /// a choice as a card of the setup's new look: a square tick (several can be on) or a round one (one of them), its name, a line under it
    string tickAt = ""; readonly Dictionary<string, Border> tickCards = new();
    Border TickCard(Panel host, string key, string title, string? sub, bool on, bool round, Action press, string? badge = null)
    {
        Control inside = round ? new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = ShAcc } : FaIcon(0xf00c, 13, ShAccT); inside.IsVisible = on; inside.HorizontalAlignment = HorizontalAlignment.Center; inside.VerticalAlignment = VerticalAlignment.Center;
        var mark = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(round ? 14 : 8), BorderThickness = new Thickness(on && !round ? 0 : 3), BorderBrush = on ? ShAcc : ShText3, Background = on && !round ? ShAcc : Brushes.Transparent, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center, Child = inside };
        var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; tx.Children.Add(head);
        head.Children.Add(new TextBlock { Text = title + L, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center });
        if (badge != null) head.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = ShAccSoft, Padding = new Thickness(10, 2, 10, 3), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = badge, FontSize = Ds.Caption, FontWeight = FontWeight.Medium, Foreground = ShAccW } });
        if (sub != null) tx.Children.Add(KSmall(sub + L));
        var dp = new DockPanel(); DockPanel.SetDock(mark, Dock.Left); dp.Children.Add(mark); dp.Children.Add(tx);
        var card = new Border { CornerRadius = new CornerRadius(Ds.RCard), BorderThickness = new Thickness(2), Padding = new Thickness(18, 12), Margin = new Thickness(0, 0, 0, 8), Child = dp, Background = SuCard(on), BorderBrush = on ? ShAcc : ShLine };
        KPress(card, () => { tickAt = key; press(); });
        tickCards[key] = card; host.Children.Add(card); return card;
    }

    async void ShowGameScan()
    {
        // (copy / move from a program used before: its folder is the one read; the games folder is still empty)
        var dir = (fromKind is "copy" or "move" ? fromPath : gamesBox.Text)?.Trim().TrimEnd('/') ?? ""; int me = ++gameRound; gameScan = null; gameSys.Clear(); gameScanPanel.Children.Clear();
        if (settings || dir == "" || !Directory.Exists(dir) || dir == Paths.Home.TrimEnd('/')) { gameScanBox.IsVisible = false; return; }
        gameScanBox.IsVisible = true; Text(gameScanPanel, Tr("جاري قراءة مجلد ألعابك…", "Reading your games folder…"), Ds.Small, ShText2, false, "0");
        var r = await Task.Run(() => GameDetect.Scan(dir)); if (me != gameRound) return;
        gameScan = r; gameScanPanel.Children.Clear();
        // (folders with no game in them are left out: EmuDeck makes one for every system it knows, nearly all of them empty)
        var sysList = AllSystems.ToList(); var found = r.Folders.Where(f => f.How is not ("skip" or "empty") && f.Games > 0).ToList();
        if (found.Count == 0 && r.Loose.Count == 0) { Text(gameScanPanel, Tr("المجلد فاضي: برنامج التثبيت يسوي فيه مجلد لكل جهاز تختاره.", "The folder is empty: the setup makes a folder in it for each system you choose."), Ds.Small, ShText2, false, "0"); return; }
        Text(gameScanPanel, Tr("لقيت في مجلد ألعابك (لو جهاز غلط، غيّره من القائمة):", "In your games folder (if a system is wrong, change it in the list):"), Ds.Label, ShText, false, "0,0,0,8").FontWeight = Ds.Medium;
        foreach (var f in found)
        {
            gameSys[f.Path] = f.System ?? "";
            var row = new DockPanel { Margin = T("0,2,0,2") }; gameScanPanel.Children.Add(row);
            var items = new List<string> { Tr("— مو ألعاب، تجاهله", "— not games, skip it") }; items.AddRange(sysList.Select(s => (string)s["name"]!));
            var cb = new ComboBox { Width = 210, Margin = T("0,0,10,0"), ItemsSource = items, SelectedIndex = f.System == null ? 0 : 1 + sysList.FindIndex(s => (string)s["id"]! == f.System) };
            DockPanel.SetDock(cb, Dock.Left); row.Children.Add(cb);
            var fp = f.Path; cb.SelectionChanged += (_, _) => { gameSys[fp] = cb.SelectedIndex > 0 ? (string)sysList[cb.SelectedIndex - 1]["id"]! : ""; SetFoundSystems(); };
            var how = f.How switch { "files" => Tr(" · من نوع الملفات", " · from its files"), "mixed" => Tr(" · فيه أكثر من جهاز: ألعابه تحت", " · several systems: its games are below"), _ => "" };
            row.Children.Add(new TextBlock { Text = $"{f.Name}‎  ({f.Games} {Tr("لعبة", "games")}){how}" + L, FontSize = Ds.Small, Foreground = f.System != null ? ShText : ShAccW, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        }
        if (r.Loose.Count > 0)
        {
            var known = r.Loose.Where(l => l.System != null && !l.System.Contains('/')).ToList(); var unk = r.Loose.Except(known).ToList();
            var by = known.GroupBy(l => l.System!).OrderByDescending(g => g.Count()).Select(g => $"{sysList.First(s => (string)s["id"]! == g.Key)["name"]} ({g.Count()})").ToList();
            Text(gameScanPanel, Tr($"فيه {Lang.Games(r.Loose.Count)} برا مجلدات الأجهزة", $"{Lang.Games(r.Loose.Count)} outside the system folders") + (by.Count > 0 ? ": " + string.Join(Tr("، ", ", "), by) : "") + "." + L, 14, Amber, false, "0,10,0,2");
            if (unk.Count > 0) Text(gameScanPanel, Tr($"ما عرفت جهاز {unk.Count} منها: ", $"Could not tell the system of {unk.Count}: ") + string.Join(Tr("، ", ", "), unk.Take(5).Select(u => u.Name)) + (unk.Count > 5 ? "…" : "") + L, 13, Gray);
            if (known.Count > 0)
            {
                var sb = Btn(Tr($"رتّب {Lang.Games(known.Count)} في مجلد لكل جهاز", $"Sort {Lang.Games(known.Count)} into a folder per system"), pad: "12,5,12,5"); sb.Margin = T("0,6,0,0"); sb.HorizontalAlignment = HorizontalAlignment.Left; gameScanPanel.Children.Add(sb);
                sb.Click += async (_, _) =>
                {
                    if (!await Msg(Tr($"تنتقل الألعاب اللي برا المجلدات لمجلد لكل جهاز داخل نفس مجلد ألعابك ({dir}). ما ينمسح شي، وكل نقل ينكتب في ملف oasis-sorted داخل المجلد عشان تعرف وين راحت.\n\nتكمّل؟", $"The loose games move into a folder per system inside your games folder ({dir}). Nothing is deleted, and every move is written to an oasis-sorted file in the folder so you know where each went.\n\nGo on?"), Tr("ترتيب الألعاب", "Sorting the games"), yesNo: true)) return;
                    var into = sysList.ToDictionary(s => (string)s["id"]!, s => Path.Combine(dir, (string)s["folder"]!));
                    foreach (var (p, sid) in gameSys) if (sid != "") into[sid] = p;   // a folder they already have for it
                    var (moved, log) = await Task.Run(() => GameDetect.Sort(dir, r.Loose, into));
                    await Msg(Tr($"انتقلت {Lang.Games(moved)}. الملف اللي فيه كل نقل:\n{log}", $"{Lang.Games(moved)} moved. The file with every move:\n{log}"), Tr("ترتيب الألعاب", "Sorting the games"));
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
            var folder = (string)sy["folder"]!; if (!map.ContainsKey(folder) && !string.Equals(p.TrimEnd('/', '\\'), Path.Combine(root, folder).TrimEnd('/', '\\'), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) map[folder] = p;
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
        if (!Directory.Exists(dir) || dir.TrimEnd('/') == "" || dir.TrimEnd('/') == Paths.Home.TrimEnd('/')) { biosText.Text = Tr("اختر مجلد موجود (مو القرص كامل ولا مجلدك الرئيسي).", "Choose a folder that exists (not a whole drive or your home folder).") + L; biosText.Foreground = Amber; ShowBiosMissing(); return; }
        biosText.Text = Tr("جاري البحث في المجلد…", "Looking through the folder…") + L; biosText.Foreground = Gray; biosBusy = true; var root = rootBox.Text?.Trim() ?? "";
        var items = catalog.SelectMany(e => e!["files"]!.AsArray()).Select(x => x!).ToList();
        var from = BiosFrom(); var dirs = new[] { dir }.Concat(from).Distinct().ToList();   // (every program ticked, not only the first)
        var (count, hits, more, moreBytes, room) = await Task.Run(() =>
        {
            // every file once (at most 100,000 or 20 seconds: a folder that big is not a BIOS folder)
            var files = new List<FileInfo>(); var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (var d in dirs) try { foreach (var f in new DirectoryInfo(d).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })) { files.Add(f); if (files.Count >= 100000 || sw.Elapsed.TotalSeconds > 20) break; } } catch { }
            var res = new Dictionary<string, List<string>>();
            foreach (var it in items)
            {
                var h = PickFiles((string)it["id"]!, files.Where(f => Bios.Match(it, f)), OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.CurrentCulture);   // (Windows: the folder's own order, as the PowerShell setup: the first PS2 BIOS is the one PCSX2 is set to)
                if (h.Count > 0) res[(string)it["id"]!] = h;
            }
            // the rest of a program's BIOS files: how many and how big, said before anything is copied (BiosImport.cs)
            var p = from.Count > 0 ? BiosImport.Look(from) : new(); long all = p.KnownBytes + p.LaterBytes; bool fits = true;
            try { if (all > 0 && Paths.Disk(root) is { } dk) fits = dk.AvailableFreeSpace - all > 1L << 30; } catch { }
            return (files.Count, res, p.Later.Count, p.LaterBytes, fits);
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
        if (more > 0) biosText.Text += room
            ? Tr($"\nو {Lang.Num(more, "ملف نظام ثاني", "ملفين نظام ثانية", "ملفات نظام ثانية", "ملف نظام ثاني", "more BIOS file", "more BIOS files")} لأجهزة ما ندعمها للحين ({BiosImport.Mb(moreBytes)} ميجا): ننسخها وتبقى جاهزة لوقتها.", $"\nAnd {Lang.Num(more, "ملف نظام ثاني", "ملفين نظام ثانية", "ملفات نظام ثانية", "ملف نظام ثاني", "more BIOS file", "more BIOS files")}, for systems we don't have yet ({BiosImport.Mb(moreBytes)} MB): copied and kept ready for later.")
            : Tr($"\nالمساحة ما تكفي لـ {Lang.Num(more, "ملف نظام ثاني", "ملفين نظام ثانية", "ملفات نظام ثانية", "ملف نظام ثاني", "more BIOS file", "more BIOS files")} ({BiosImport.Mb(moreBytes)} ميجا) لأجهزة ما ندعمها للحين، فما ننسخها. اللي تحتاجه أجهزتك ينتسخ أول.", $"\nThere is no room for {Lang.Num(more, "ملف نظام ثاني", "ملفين نظام ثانية", "ملفات نظام ثانية", "ملف نظام ثاني", "more BIOS file", "more BIOS files")} ({BiosImport.Mb(moreBytes)} MB) for systems we don't have yet, so they are left out. What your systems need is copied first.");
        ShowBiosMissing();
    }
    // "Choose their folder" where the missing BIOS files are named (the systems page, the summary): the same as the BIOS folder box
    // of the folders page, looked through at once; shown while something is missing
    readonly List<Button> biosPicks = new();
    Button BiosPick(Panel p)
    {
        var b = Btn(Tr("عندك ملفات النظام (BIOS)؟ اختر مجلدها…", "Have the BIOS files? Choose their folder…"), pad: "12,4,12,4");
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

    /// what is still missing of one of the catalog's files, by name (nothing: it is here or picked; Settings: Sega CD's by the regions the
    /// player has games of, Bios.cs)
    IEnumerable<string> FileLack(JsonNode f)
    {
        var id = (string)f["id"]!; if (NewConsoles.Have(id) == true) return Array.Empty<string>(); var p = found.GetValueOrDefault(id); bool ok = Have().ContainsKey(id) || p is { Count: > 0 };
        return Bios.Missing(f, ok, p).Select(Bios.Label);
    }
    /// the BIOS folders of the programs ticked, while "its BIOS" is ticked (the box holds the first one's)
    List<string> BiosFrom()
    {
        var b = biosBox?.Text?.Trim() ?? ""; if (settings || b == "" || !foundList.Any(f => f.Bios == b)) return new();
        return new[] { b }.Concat(fromMore.Select(m => m.Bios)).Where(d => d != "" && Directory.Exists(d)).Distinct().ToList();
    }
    /// the setup: the folders with the player's games of a system as they are now (what the scan of the games folder took for it, and the
    /// programs' own folders: segacd, megacd ...)
    IEnumerable<string> GameDirs(string system)
    {
        var l = gameSys.Where(k => k.Value == system).Select(k => k.Key).ToList();
        foreach (var r in new[] { fromCur }.Concat(fromMore).Where(f => f != null).Select(f => f!.Roms))
            try { l.AddRange(Directory.EnumerateDirectories(r).Where(d => GameDetect.ByName(Path.GetFileName(d)) == system)); } catch { }
        return l.Select(Paths.Real).Distinct().ToList();
    }

    // the systems page: for the systems ticked, the required files not found yet (the emulator pages and the summary say the same)
    void ShowBiosMissing()
    {
        if (biosMissText == null) return;
        if (pages.Count > at && pages[at] == pEnd && !running) ShowPage();   // (the summary names them too: a folder picked there)
        var ids = sysOn.Where(k => k.Value).Select(k => k.Key).ToList();
        var miss = catalog.Where(e => e!["systems"]!.AsArray().Any(s => ids.Contains((string)s!["id"]!))).SelectMany(e => e!["files"]!.AsArray()).Select(f => f!)
            .Where(f => (bool?)f["required"] == true && (f["system"] == null || ids.Contains((string)f["system"]!)))
            .SelectMany(FileLack).Distinct().ToList();
        foreach (var b in biosPicks) b.IsVisible = ids.Count > 0 && miss.Count > 0;
        if (ids.Count == 0) biosMissText.Text = "";
        else if (miss.Count > 0) { biosMissText.Text = Tr("ناقص بعض ملفات النظام (BIOS) للأجهزة اللي اخترتها. تقدر تكمّل وتحطها بعدين في مجلد BIOS.", "Some BIOS files are missing for the systems you picked. You can go on and put them in the BIOS folder later.") + (Lang.En ? "" : R); ToolTip.SetTip(biosMissText, string.Join("\n", miss)); biosMissText.Foreground = Amber; }   // (one line: the list, long, in its tip)
        else { biosMissText.Text = Tr("✓ كل ملفات النظام (BIOS) ونظام الجهاز المطلوبة للأجهزة اللي اخترتها موجودة.", "✓ All the BIOS and firmware files the systems you picked need are here.") + L; biosMissText.Foreground = Green; }
    }

    // ================= the picture of the old systems, as the mockup L-n1-picture draws it: each kind of system with its looks as pictures
    // (clean, scanlines, an old TV), the 2D ones' aspect ratio, and 16:9 for the 3D ones (Settings: a tab of Playing; the setup: custom mode)
    void BuildLook()
    {
        var p = KitPage(); titles[p] = Tr("شكل الصورة", "Picture"); pLook = p;
        void Custom() { if (modeCus != null) modeCus.IsChecked = true; }   // (a picture picked: these choices are kept)
        var sOpts = new[] { ("off", Tr("نظيفة", "Clean"), Tr("صورة حادّة (موصى به)", "A sharp picture (recommended)")), ("scanlines", Tr("سكان لاين", "Scanlines"), Tr("خطوط خفيفة فوق الصورة", "Light lines over the picture")), ("crt", Tr("شاشة CRT", "CRT screen"), Tr("أنعم، بخطوط وحبيبات التلفزيون القديم", "Softer, with an old TV's lines and dots")) };
        void Looks(StackPanel box, string key, string picPrefix)
        {
            var g = new UniformGrid { Columns = 3, Margin = new Thickness(-6, 12, -6, 0) }; box.Children.Add(g);
            var rs = new List<RadioButton>();
            foreach (var (k, t, s) in sOpts)
            {
                var r = new RadioButton { IsChecked = look[key] == k }; rs.Add(r);
                // (Settings: a picture from inside one of the player's own games, as this look draws it; the setup, with no games yet, has its own)
                if (settings) KPicChoice(g, null, t, s, r, (picPrefix == "shader-" ? GameShots.Flat() : GameShots.Poly3D()) is { } gp ? new Image { Source = GameShots.Look(gp, k, picPrefix != "shader-"), Stretch = Stretch.UniformToFill } : null);
                else KPicChoice(g, picPrefix + k, t, s, r);
                r.IsCheckedChanged += (_, _) => { if (r.IsChecked == true && look[key] != k) { look[key] = k; Custom(); } };
            }
            KGroup(rs.ToArray());
        }
        sec2d = new StackPanel(); p.Children.Add(sec2d);
        var b2 = KBox(sec2d, Tr("الأجهزة الكلاسيكية 2D", "2D classics"), Tr("NES وسوبر نينتندو وميجا درايف وماستر سيستم و32X وميجا CD وMSX وAtari، وشكل الشاشة للأركيد", "NES, SNES, Mega Drive, Master System, 32X, Mega CD, MSX and Atari; the screen look for arcade games too"));
        Looks(b2, "shader2d", "shader-");
        KPills(b2, Tr("نسبة العرض", "Aspect ratio"), new[] { ("4:3", Tr("4:3 زي التلفزيون القديم (موصى به)", "4:3 like an old TV (recommended)")), ("pixel", Tr("بكسل مربع", "Square pixels")), ("16:9", Tr("16:9 تعبّي الشاشة", "16:9 fills the screen")) },
            look["aspect2d"], k => { if (look["aspect2d"] != k) { look["aspect2d"] = k; Custom(); } });
        sec3d = new StackPanel(); p.Children.Add(sec3d);
        var b3 = KBox(sec3d, Tr("الأجهزة الكلاسيكية 3D", "3D classics"), Tr("نينتندو 64 وسيجا ساترن ودريم كاست", "Nintendo 64, Saturn and Dreamcast"));
        Looks(b3, "shader3d", "shader3d-");
        var w3 = new CheckBox { IsChecked = wide3d };
        // the 2D systems' picture at a whole-number size (RetroArch video_scale_integer): sharp, the same size every pixel, a border around it
        if (settings)
        {
            // (one name for it everywhere: the game's settings and the in-game menu say «صورة حادة بالبكسل» too; "integer scale" said nothing to a
            // player). Two pictures like the looks above, each the TV as the player sees it: the size is the difference one sees while playing
            // (close-ups of its squares explained nothing: the user, 2026-12-21)
            var bi = KBox(sec2d, Tr("صورة حادة بالبكسل", "Sharp pixels"), Tr("للألعاب القديمة: كل بكسل يطلع بنفس الحجم، فالصورة أنظف وأثبت لما تتحرك اللعبة. المقابل إنها أصغر شوي وحولها إطار أسود.",
                "For the old games: every pixel has the same size, so the picture is cleaner and steadier when the game moves. In return it is a little smaller, with a black border around it."));
            var gi = new UniformGrid { Columns = 3, Margin = new Thickness(-6, 12, -6, 0) }; bi.Children.Add(gi); var shot = GameShots.Flat() is { } gp2 ? GameShots.Whole(gp2) : null;
            RadioButton iOff = new() { IsChecked = !play["integer"] }, iOn = new() { IsChecked = play["integer"] };
            KPicChoice(gi, null, Tr("مطفية", "Off"), Tr("الصورة تعبّي طول الشاشة (موصى به)", "The picture fills the screen's height (recommended)"), iOff, shot == null ? null : GameShots.Tv(shot, 1));
            KPicChoice(gi, null, Tr("شغّالة", "On"), Tr("أصغر شوي وأنظف، وحولها إطار أسود", "A little smaller and cleaner, with a black border"), iOn, shot == null ? null : GameShots.Tv(shot, 896 / 1080.0));
            KGroup(iOff, iOn); iOn.IsCheckedChanged += (_, _) => play["integer"] = iOn.IsChecked == true;
            ScreensBox(p); WideBox(p, w3, Custom);
            OnCheck(w3, on => { wide3d = on; Custom(); });
            return;
        }
        KSwitchBox(sec3d, Tr("16:9 لألعاب نينتندو 64 ودريم كاست", "16:9 in Nintendo 64 and Dreamcast games") + L, Tr("الصورة تعبّي الشاشة بدون ما تنمط. بعض الألعاب يطلع فيها شي غريب على الأطراف.", "The picture fills the screen without stretching. Some games show odd things at the edges."), w3);
        OnCheck(w3, on => { wide3d = on; Custom(); });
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
        ["xemu"] = new() { ["handheld"] = Tr("ضعفين الأصلية (960p)", "2x native (960p)"), ["desktop"] = Tr("3 أضعاف (1440p)", "3x (1440p)"), ["high"] = Tr("4 أضعاف (1920p)", "4x (1920p)") },
        ["Xenia"] = new() { ["handheld"] = Tr("الأصلية (720p)", "Native (720p)"), ["desktop"] = Tr("ضعفين (1440p)", "2x (1440p)"), ["high"] = Tr("3 أضعاف (2160p، يعني 4K)", "3x (2160p, that is 4K)") },
        ["Vita3K"] = new() { ["handheld"] = Tr("ضعفين الأصلية (1088p)", "2x native (1088p)"), ["desktop"] = Tr("3 أضعاف (1632p)", "3x (1632p)"), ["high"] = Tr("4 أضعاف (2176p، يعني 4K)", "4x (2176p, that is 4K)") },
        ["RA-Nintendo"] = new() { ["handheld"] = Tr("3DS: ضعفين الأصلية", "3DS: 2x native"), ["desktop"] = Tr("3DS: 4 أضعاف", "3DS: 4x"), ["high"] = Tr("3DS: 4 أضعاف", "3DS: 4x") },
        ["RA-Sega"] = new() { ["handheld"] = "Dreamcast: 960p", ["desktop"] = "Dreamcast: 1440p", ["high"] = "Dreamcast: 1440p" },
    };
    static readonly Dictionary<string, (int sharp, int load)> Levels = new() { ["small"] = (1, 1), ["handheld"] = (2, 1), ["desktop"] = (4, 3), ["high"] = (5, 5) };
    static Control Meter(string label, int n)
    {
        var row = new DockPanel { Margin = T("0,3,0,3") };
        var t = new TextBlock { Text = label, Width = 120, FontSize = 14, Foreground = Gray }; DockPanel.SetDock(t, Dock.Right); row.Children.Add(t);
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
        if (ResInfo.TryGetValue(id, out var info)) card.Children.Add(new TextBlock { Text = Tr($"الدقة داخل اللعبة: {Info(info)}", $"Resolution in the game: {Info(info)}") + R, FontSize = 14, Foreground = White, TextWrapping = TextWrapping.Wrap, Margin = T("0,8,0,0") });
        card.Children.Add(new TextBlock { Text = Tr("كل ما زادت: حواف أنعم بدون تسنين، وتفاصيل أوضح في الأشياء البعيدة. الألوان والإضاءة ما تتغير.", "The higher it is: smoother edges with no jaggies, and clearer detail far away. Colors and lighting stay the same."), FontSize = 13, Foreground = Gray, TextWrapping = TextWrapping.Wrap, Margin = T("0,6,0,0") });
    }
    internal static List<string> FindFiles(JsonNode item, string folder)
    {
        var hits = new List<string>(); var opt = new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive, IgnoreInaccessible = true };
        long? min = (long?)item["minKB"] * 1024, max = (long?)item["maxKB"] * 1024;
        foreach (var pat in item["match"]!.AsArray())
            try { foreach (var f in Directory.EnumerateFiles(folder, (string)pat!, opt)) { var n = new FileInfo(f).Length; if ((min == null || n >= min) && (max == null || n <= max)) hits.Add(f); } } catch { }
        // (and under any other name, by what is in it: Bios.cs)
        if (item["set"] != null || item["md5"] != null) try { int k = 0; foreach (var f in new DirectoryInfo(folder).EnumerateFiles("*", opt)) { if (++k > 50000) break; if (Bios.Known(item, f)) hits.Add(f.FullName); } } catch { }
        return PickFiles((string)item["id"]!, hits.Select(f => new FileInfo(f)), StringComparer.CurrentCulture);
    }
    /// the files to use of those found: one of each name, the newest (an old prod.keys in another folder is not copied over a new one), in
    /// the order given; the Switch firmware whole and from one place: the newest Firmware .zip, or the folder with the most .nca files
    /// (a firmware is 200 to 300 of them and needs all; two folders are two firmware versions, not one). Before: the first 200 by name, so
    /// EmuDeck's firmware folder (229 .nca) was installed without some, and of several prod.keys the last by name was the one copied.
    internal static List<string> PickFiles(string id, IEnumerable<FileInfo> hits, IComparer<string> order)
    {
        var l = hits.GroupBy(f => f.FullName).Select(g => g.First()).ToList();
        if (id == "swfw")
        {
            var zip = l.Where(f => f.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)).OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
            var dir = l.Where(f => f.Name.EndsWith(".nca", StringComparison.OrdinalIgnoreCase)).GroupBy(f => f.DirectoryName).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Max(f => f.LastWriteTimeUtc)).FirstOrDefault();
            if (dir != null && (zip == null || dir.Max(f => f.LastWriteTimeUtc) > zip.LastWriteTimeUtc)) return dir.Select(f => f.FullName).OrderBy(x => x, order).ToList();
            return zip != null ? new List<string> { zip.FullName } : new List<string>();
        }
        return l.GroupBy(f => f.Name.ToLowerInvariant()).Select(g => g.OrderByDescending(f => f.LastWriteTimeUtc).ThenByDescending(f => f.Length).First().FullName).OrderBy(x => x, order).Take(200).ToList();
    }

    /// a button of the old look shown as the new look's round button (the button stays off the page: its Click still does the work)
    Control AsChip(Button b, int icon, string text)
    {
        var c = KChip(icon, text, () => { if (b.IsEnabled) b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); }); c.Margin = T("0,0,10,8");
        b.PropertyChanged += (_, e) => { if (e.Property == IsEnabledProperty) c.Opacity = b.IsEnabled ? 1 : 0.5; };
        return c;
    }
    /// online play's on / off: a switch with its name in Settings, the check box in the setup
    void OnlineSwitch(Panel p, CheckBox on)
    {
        if (!settings) { p.Children.Add(on); return; }
        var r = new DockPanel { Margin = T("0,12,0,6") }; p.Children.Add(r);
        var sw = KSwitch(on); sw.Margin = T("20,0,0,0"); DockPanel.SetDock(sw, Dock.Right); r.Children.Add(sw);
        r.Children.Add(new TextBlock { Text = on.Content as string, FontSize = 20, FontWeight = FontWeight.Medium, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
    }
    Control EmuPage(JsonNode e, List<JsonNode> items)
    {
        string id = (string)e["id"]!, name = (string)e["name"]!;
        // Settings: the new look (each part in its own box, round buttons, switches); the setup: as it was
        var page = settings ? KitPage() : Page(); titles[page] = name; Panel p = page;
        Panel Sec(string title) { if (!settings) { Text(page, title, 18, White, true, "0,18,0,4"); return page; } return KBox(page, title); }
        if (settings) p = KBox(page);
        // the emulator's own icon next to its name (RetroArch pages share its icon)
        var hd = new DockPanel { Margin = T("0,0,0,8") }; p.Children.Add(hd);
        var ico = $"emus/{(id.StartsWith("RA-") ? "RetroArch" : id)}.webp";
        if (HasPic(ico)) { var ic = new Image { Width = 64, Height = 64, Margin = T("0,0,14,0"), VerticalAlignment = VerticalAlignment.Center, Source = Pic(ico) }; DockPanel.SetDock(ic, Dock.Left); hd.Children.Add(ic); }
        var hs = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; hd.Children.Add(hs);
        Text(hs, id == "PPSSPP" ? "RetroArch (PSP)" : name, 26, White, true, "0");   // (PSP runs in RetroArch's PPSSPP: its buttons open RetroArch)
        Text(hs, Tr("للأجهزة: ", "For: ") + string.Join(Tr("، ", ", "), e["systems"]!.AsArray().Where(s => sysOn.GetValueOrDefault((string)s!["id"]!)).Select(s => (string)s!["name"]!)), 14, Gray, false, "0");
        if (settings && OwnSettings(id) is { } open)
        {
            var ob = Btn(Tr("افتح إعدادات ", "Open settings: ") + (id.StartsWith("RA-") || id == "PPSSPP" ? "RetroArch" : name), pad: "12,5,12,5"); ob.HorizontalAlignment = HorizontalAlignment.Left; ob.Margin = T("0,4,0,2");
            ob.Click += (_, _) => { try { System.Diagnostics.Process.Start(open); } catch (Exception x) { Ui.Log("open settings: " + x.Message); } };
            var chips = new WrapPanel { Margin = T("0,14,0,0") }; p.Children.Add(chips); chips.Children.Add(AsChip(ob, 0xf1de, (string)ob.Content!));
            // the emulator to its newest version now (EmuUpdate.UpdateNow), with what happened beside the button
            var un = (string?)e["updater"]?.AsArray().FirstOrDefault(); var uname = un == "RetroArch" ? "RetroArch" : name;
            if (un != null)
            {
                var urow = chips;
                var ub = Btn(Tr($"حدّث {uname} لآخر نسخة", $"Update {uname} to the newest version"), pad: "12,5,12,5"); urow.Children.Add(AsChip(ub, 0xf019, Tr($"حدّث {uname}", $"Update {uname}")));
                var ut = new TextBlock { FontSize = 14, Margin = T("10,0,0,0"), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Foreground = Gray }; urow.Children.Add(ut);
                ub.Click += async (_, _) =>
                {
                    ub.IsEnabled = false; ut.Foreground = Gray; ut.Text = Tr("جاري البحث عن نسخة جديدة وتنزيلها…", "Looking for a new version and downloading it…");
                    var (ok, msg) = await Task.Run(() => EmuUpdate.UpdateNow(un, uname));
                    ub.IsEnabled = true; ut.Text = (ok ? "✓ " : "✗ ") + msg; ut.Foreground = ok ? Green : Amber;
                };
            }
            // MSX: its files (blueMSX's Machines and Databases) come with Oasis Play, nothing to put in by hand; said here, with what to do if they are gone
            if (id == "RA-MSX")
            {
                bool has = Directory.Exists(Path.Combine(Paths.Root, "BIOS", "RetroArch", "Machines"));
                Text(p, has ? Tr("✓ ملفات MSX موجودة (تجي مع Oasis Play، ما تحتاج تحط شي).", "✓ The MSX files are there (they come with Oasis Play, nothing to put in).")
                            : Tr("ملفات MSX ناقصة. «افحص وصلّح» في «التحديثات والإصلاح» يرجّعها.", "The MSX files are missing. \"Check and fix\" in \"Updates and repair\" brings them back."), 14, has ? Green : Amber, false, "0,10,0,0");
            }
            // this emulator's games and their files: saves, saved spots, texture packs, cheats, patches, mods (Setup/GameFilesWindow.cs)
            var gsys = e["systems"]!.AsArray().Select(s => (string)s!["id"]!).ToArray();
            var gb = Btn(Tr($"ألعاب {name} وملفاتها: ملفات الحفظ، الأماكن المحفوظة، حزم الصور، أكواد الغش، الباتشات", $"{name} games and their files: saves, saved spots, texture packs, cheats, patches"), pad: "12,5,12,5"); gb.HorizontalAlignment = HorizontalAlignment.Left; gb.Margin = T("0,4,0,2"); gb.Content = new TextBlock { Text = gb.Content as string, TextWrapping = TextWrapping.Wrap };   // (it wraps: with a long emulator name the words ran past the window in English)
            gb.Click += async (_, _) => await new GameFilesWindow(gsys, name).ShowDialog(Win);
            chips.Children.Insert(1, AsChip(gb, 0xf07b, Tr("ألعابه وملفاتها", "Its games and their files")));
            Text(p, Tr("اللي تغيّره داخل المحاكي يبقى، مثل حزم الرسوميات والدقة. بس أزرار القائمة وملء الشاشة ترجع لإعداداتنا كل مرة، عشان القائمة تشتغل.", "What you change inside the emulator stays, like graphic packs and resolution. Only the menu buttons and full screen go back to our settings each time, so the menu works."), 13, Gray, false, "0,0,0,6");
        }
        var filesBox = settings && items.Count > 0 ? KBox(page, Tr("ملفاته", "Its files")) : null; bool firstFile = true;
        foreach (var it in items)
        {
            if (filesBox != null) { if (!firstFile) filesBox.Children.Add(new Border { Height = 1, Background = ShLine, Margin = T("0,10,0,0") }); firstFile = false; p = new StackPanel(); filesBox.Children.Add(p); }
            string iid = (string)it["id"]!; bool req = (bool?)it["required"] == true;
            Text(p, (string)it["label"]! + (req ? Tr("  (مطلوب)", "  (required)") : Tr("  (اختياري)", "  (optional)")), 18, White, true, "0,14,0,4");
            if (it["note"] != null) Text(p, (string)it["note"]!, 14, Gray);
            if (!settings) Text(p, Tr("شكل الملفات (مثال):", "What the files look like (example):"), 14, Gray, false, "0,4,0,2");
            if (!settings) p.Children.Add(new TextBox { Text = ((string)it["example"]!).Replace("\\n", "\n"), IsReadOnly = true, FlowDirection = FlowDirection.LeftToRight, Padding = T("8,6,8,6"), BorderThickness = new Thickness(0), AcceptsReturn = true });
            var row = new DockPanel { Margin = T("0,8,0,0") }; p.Children.Add(row);
            var b = Btn(Tr("وين ملفاتك؟ اختر المجلد…", "Where are your files? Choose the folder…"), pad: "10,4,10,4"); DockPanel.SetDock(b, Dock.Left);
            var st = new TextBlock { Margin = T("12,4,0,0"), TextWrapping = TextWrapping.Wrap };
            Border? mk = null; Control? no = null;   // (no: the ✕ before "Not chosen yet", the program's own icon: the letter was tiny on Linux)
            if (settings)
            {
                // Settings, as the mockup n1-emu: a round mark (teal tick: here; amber "!": needed and missing), the name, what was found, the folder button at the end
                var head = p.Children.OfType<TextBlock>().ToList(); p.Children.Clear(); row.Margin = T("0,12,0,12"); p.Children.Add(row);
                mk = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Margin = T("0,0,16,0"), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(mk, Dock.Left); row.Children.Add(mk);
                var ch = AsChip(b, 0xf07b, Tr("اختر المجلد", "Choose the folder")); ch.Margin = T("20,0,0,0"); DockPanel.SetDock(ch, Dock.Right); row.Children.Add(ch);
                var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; row.Children.Add(tx);
                tx.Children.Add(new TextBlock { Text = (string)it["label"]! + (req ? "" : Tr(" (اختياري)", " (optional)")), FontSize = 20, FontWeight = FontWeight.Medium, Foreground = ShText, TextWrapping = TextWrapping.Wrap });
                if (it["note"] != null) tx.Children.Add(KSmall((string)it["note"]!));
                st.Margin = T("0,2,0,0"); st.FontSize = 15; tx.Children.Add(st);
            }
            else { row.Children.Add(b); no = Ico(0xf00d, 18, Amber); no.Margin = T("12,4,0,0"); no.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(no, Dock.Left); row.Children.Add(no); row.Children.Add(st); }
            void Show()
            {
                if (found.TryGetValue(iid, out var f) && f.Count > 0) { st.Text = Tr("✓ لقيت: ", "✓ Found: ") + string.Join(Tr("، ", ", "), f.Take(6).Select(Path.GetFileName)) + (f.Count > 6 ? Tr($" … ({f.Count} ملف)", $" … ({f.Count} files)") : ""); st.Foreground = Green; }
                else if (Have().TryGetValue(iid, out var hv)) { st.Text = Tr("✓ موجودة عندك: ", "✓ Already here: ") + string.Join(Tr("، ", ", "), hv.Take(6)) + (hv.Count > 6 ? Tr($" … ({hv.Count} ملف)", $" … ({hv.Count} files)") : ""); st.Foreground = Green; }
                else { st.Text = req ? Tr("لسا ما حددتها. تقدر تكمّل وتحطها بعدين في مجلد BIOS.", "Not chosen yet. You can go on and put them in the BIOS folder later.") + (Lang.En ? "" : R) : Tr("ما حددتها (اختياري).", "Not chosen (optional)."); st.Foreground = Amber; }
                if (no != null) no.IsVisible = req && !(found.TryGetValue(iid, out var f3) && f3.Count > 0) && !Have().ContainsKey(iid);
            }
            void Mark()
            {
                if (mk == null) return; bool ok = (found.TryGetValue(iid, out var f2) && f2.Count > 0) || Have().ContainsKey(iid);
                st.Foreground = ok ? ShTeal : req ? ShAccW : ShText2; mk.Background = ok ? P("#262CC4B3", "#1F11998A") : req ? ShAccSoft : ShGlass;
                Control ic = ok ? FaIcon(0xf00c, 14, ShTeal) : new TextBlock { Text = req ? "!" : "–", FontSize = 17, FontWeight = FontWeight.SemiBold, Foreground = req ? ShAccW : ShText3 };
                ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center; mk.Child = ic;
            }
            Show(); Mark();
            b.Click += async (_, _) => { var d = await PickFolder(); if (d != null) { found[iid] = FindFiles(it, d); Show(); Mark(); } };
        }
        if (!emuSet.ContainsKey(id)) emuSet[id] = ("auto", (bool?)e["widescreen"]);
        // RPCS3: the games' own online, through RPCN: the account is made and signed in here (Ps3Account.cs), the switch turns it off and on
        if (id == "RPCS3")
        {
            p = Sec(Tr("أونلاين ألعاب PlayStation 3", "Online in PlayStation 3 games"));
            Text(p, Tr("بعض ألعاب PlayStation 3 فيها أونلاين من قائمتها، عن طريق RPCN، شبكة RPCS3 المجانية.", "Some PlayStation 3 games have online in their menu, through RPCN, RPCS3's free network."), 14, Gray);
            if (settings && Ps3Account.Here)
            {
                var on = rpcnBox = new CheckBox { Content = Tr("شغّل الأونلاين", "Turn online on"), Margin = T("0,6,0,4"), IsChecked = rpcnOn }; OnlineSwitch(p, on); OnCheck(on, v => rpcnOn = v);
                var st = Text(p, "", 14, White); var rb = Btn(""); var chip = (Border)AsChip(rb, 0xf007, ""); chip.HorizontalAlignment = HorizontalAlignment.Left; p.Children.Add(chip);
                void Say() { var n = Players.RpcnName("main"); st.Text = n != "" ? Tr("حسابك: ", "Your account: ") + L + n : Tr("ما سجّلت دخولك للحين.", "Not signed in yet."); ChipText(chip).Text = n != "" ? Tr("الحساب", "Account") : Tr("سجّل دخولك", "Sign in"); }
                void Again() => Dispatcher.UIThread.Post(Say); Say(); st.AttachedToVisualTree += (_, _) => { Ps3Account.Changed += Again; Say(); }; st.DetachedFromVisualTree += (_, _) => Ps3Account.Changed -= Again;
                rb.Click += (_, _) => _ = Ps3Account.Open(Win, "main");   // the first player's sign-in (a player's own: Settings > Players > Online accounts)
            }
            else Text(p, Tr("حسابه تسويه بعد التثبيت من الإعدادات، خانة «الأونلاين».", "You make its account after the install, in Settings > Online."), 13, Gray);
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
            p = Sec(Tr("التحديثات والإضافات", "Updates and add-ons"));
            if (settings)
            {
                // installed PC: the folder, and a button that installs what is new in it (Lichii reads its own from the folder)
                var ucDir = Path.Combine(Paths.Games, u.Item2);
                Text(p, Tr($"حط {u.Item3} في هالمجلد، ", $"Put {u.Item3} in this folder. ") + u.Item1 switch { "ps3" => Tr("تنثبت عن طريق RPCS3 نفسه: ينفتح وينقفل لحاله لكل ملف.", "They are installed by RPCS3 itself: it opens and closes by itself for each file."), "wiiu" => Tr("تنحط في مكانها في Cemu.", "They go into their place in Cemu."), _ => Tr("Lichii يقراها من المجلد بدون تثبيت.", "Lichii reads them from the folder, no install needed.") }, 14, Gray);
                var dirText = Text(p, ucDir, 13, Gray); dirText.FlowDirection = FlowDirection.LeftToRight; dirText.TextAlignment = TextAlignment.Right;   // a path reads left to right
                var row2 = new WrapPanel { Margin = T("0,6,0,0") }; p.Children.Add(row2);
                var ob2 = Btn(Tr("افتح المجلد", "Open the folder"), pad: "12,5,12,5"); ob2.Margin = T("0,0,8,4"); row2.Children.Add(AsChip(ob2, 0xf07b, Tr("افتح المجلد", "Open the folder")));
                ob2.Click += (_, _) => { try { Directory.CreateDirectory(ucDir); WinJobs.Open(ucDir); } catch (Exception x) { Ui.Log("open folder: " + x.Message); } };
                if (u.Item1 != "switch")
                {
                    var ib = Btn(Tr("ثبّت الجديد", "Install the new ones"), pad: "12,5,12,5"); ib.Margin = T("0,0,8,4"); row2.Children.Add(AsChip(ib, 0xf2f1, Tr("ثبّت الجديد", "Install the new ones")));
                    var ist = Text(p, "", 13, Gray); var kind = u.Item1;
                    ib.Click += async (_, _) =>
                    {
                        ib.IsEnabled = false; ist.Text = Tr("أدوّر على الجديد…", "Looking for new ones…");
                        if (OperatingSystem.IsWindows()) { await WinContent(kind, ist); ib.IsEnabled = true; return; }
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
            Text(p, Tr($"اختياري: اختر مجلد فيه {u.Item3}، وبرنامج التثبيت {(u.Item4 ? "يثبّتها" : "ينسخها لمجلد التحديثات")} بعد ما يثبّت المحاكي. بعدين تحط الجديد في <مكان التثبيت>/Games/{u.Item2} وتثبّته من برنامج الإعدادات.", $"Optional: choose a folder with {u.Item3}, and the setup {(u.Item4 ? "installs them" : "copies them to the updates folder")} after it installs the emulator. Later, put new ones in <install location>/Games/{u.Item2} and install them from the Settings program."), 14, Gray);
            var ucRow = new WrapPanel { Margin = T("0,6,0,0") }; p.Children.Add(ucRow);
            var pb = Btn(Tr("وين ملفاتها؟ اختر المجلد…", "Where are they? Choose the folder…"), pad: "10,4,10,4"); pb.Margin = T("0,0,8,4"); ucRow.Children.Add(pb);
            var pst = new TextBlock { Margin = T("4,4,0,0"), TextWrapping = TextWrapping.Wrap, Foreground = Gray, Text = contentFrom.TryGetValue(u.Item1, out var cf) ? "✓ " + cf : Tr("ما حددت مجلد (اختياري).", "No folder chosen (optional).") }; ucRow.Children.Add(pst);
            pb.Click += async (_, _) => { var d = await PickFolder(); if (d != null) { contentFrom[u.Item1] = d; pst.Text = "✓ " + d; pst.Foreground = Green; } };
            }
        }
        if (modeCus.IsChecked == true)
        {
            p = Sec(Tr("الصورة", "Picture"));
            var qn = new Dictionary<string, string> { ["high"] = "4K", ["desktop"] = "1440p", ["handheld"] = "1080p", ["small"] = id is "DuckStation" or "Lichii" or "Cemu" ? "720p" : "1080p" }[Hardware.Resolve(Hardware.Auto, id)];
            var row = new DockPanel { Margin = T("0,0,0,4") }; p.Children.Add(row);
            var cardP = new StackPanel(); var card = new Border { Width = 300, Margin = T("16,2,0,0"), Padding = T("14,10,14,10"), CornerRadius = new CornerRadius(10), Background = Box, VerticalAlignment = VerticalAlignment.Top, Child = cardP };
            DockPanel.SetDock(card, Dock.Right); row.Children.Add(card);
            var opts = new StackPanel(); row.Children.Add(opts);
            foreach (var (k, t) in new[] { ("auto", Tr($"حسب جهازك: {qn}", $"By your PC: {qn}")), ("handheld", Tr("دقة 1080p (أخف، أداء أعلى)", "1080p (lighter, faster)")), ("desktop", Tr("دقة 1440p", "1440p")), ("high", Tr("دقة 4K (أوضح، يحتاج كرت قوي)", "4K (sharpest, needs a strong card)")) })
            { var rb = Radio(opts, "q-" + id, t, emuSet[id].quality == k); OnCheck(rb, on => { if (on) { emuSet[id] = (k, emuSet[id].wide); ShowRes(cardP, id, k); } }); }
            ShowRes(cardP, id, emuSet[id].quality);
            if (e["widescreen"] != null && !settings)   // (Settings: every widescreen switch together in Picture, BuildLook)
            {
                var wp = HasPic($"wide-{id}-on.webp") ? $"wide-{id}" : "wide";
                var (wbox, wimg) = PicRow(p); ((Control)wbox.Parent!).Margin = T("0,10,0,4"); SetPic(wimg, emuSet[id].wide == true ? wp + "-on" : wp + "-off");
                var ws = new CheckBox { Content = ((string?)e["wideLabel"] ?? Tr("شاشة عريضة 16:9", "Widescreen 16:9")) + L, Margin = T("0,8,0,0"), IsChecked = emuSet[id].wide == true }; wbox.Children.Add(ws);
                OnCheck(ws, on => { emuSet[id] = (emuSet[id].quality, on); SetPic(wimg, on ? wp + "-on" : wp + "-off"); });
                if (e["wideNote"] != null) Text(wbox, (string)e["wideNote"]!, 13, Gray, false, "0,4,0,0");
            }
            if (items.Count > 0)
                Text(p, Tr("لو ما عندك الملفات الحين: كمّل، وبعدين حطها في: ", "If you don't have the files now: go on, and later put them in: ") + string.Join(Tr("، ", ", "), items.Select(i => (string)i["dest"]![0]!).Distinct().Select(d => Tr("<مكان التثبيت>/", "<install location>/") + d.Replace('\\', '/'))), 13, Gray, false, "0,16,0,0");
        }
        if (settings) KitPolish(page);
        return page;
    }
    // the new look over a page built the old way: round buttons, and every check box a switch with its words beside it
    void KitPolish(Panel page)
    {
        // (the buttons as the redesign's pills, with their shine: KitMotion.cs; a link stays a link)
        foreach (var b in page.GetLogicalDescendants().OfType<Button>().ToList()) { b.CornerRadius = new CornerRadius(20); b.Padding = T("18,8"); b.FontSize = 16; if (!b.Classes.Contains("link") && b is not ToggleButton) Pill(b); }
        foreach (var cb in page.GetLogicalDescendants().OfType<CheckBox>().ToList())
        {
            if (cb.Parent is not Panel host) continue;
            // (its words beside the switch: a plain text, or what it held, moved as it is: a check box with several lines in it, the saves
            // from the emulators of before, became four switches with no words at all)
            int i = host.Children.IndexOf(cb); var content = cb.Content; cb.Content = null; host.Children.Remove(cb);
            var row = new DockPanel { Margin = T("0,10,0,4") }; var sw = KSwitch(cb); sw.Margin = T("20,0,0,0"); DockPanel.SetDock(sw, Dock.Right); row.Children.Add(sw);
            if (content is Control own && content is not TextBlock) { own.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(own); }
            else
            {
                var words = (content as string ?? (content as TextBlock)?.Text ?? "").Replace(L, "");
                if (words == "") Ui.Log("settings: a switch with no words (" + (cb.Name ?? "?") + ")");
                row.Children.Add(new TextBlock { Text = words, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            }
            host.Children.Insert(i, row);
        }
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
        if (settings) { pPlayers ??= PlayersPage.Build(Win, titles); pOnline ??= OnlinePage.Build(Win, titles); pRepair ??= Repair.Page(titles, catalog); pStorage ??= Storage.Page(titles, catalog); pBackup ??= Backup.Page(Win, titles); pages = list.Concat(new[] { pSaves, pPlayers, pOnline, pRepair, pBackup, pExtras, pEnd }).ToList(); return; }   // (pRepair: Check and fix, Repair.cs)
        pages = list.Concat(custom ? new[] { pSaves, pExtras, pEnd } : new[] { pSaves, pEnd }).ToList();   // (the extras' defaults are kept when the page is not shown)
    }
    Control? pPlayers, pOnline, pRepair, pBackup, pStorage;   // (pStorage: Systems and emulators > Storage, Storage.cs)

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
                .Where(f => (bool?)f["required"] == true && (f["system"] == null || ids.Contains((string)f["system"]!))).SelectMany(FileLack).ToList();
            foreach (var b in biosPicks) b.IsVisible = missing.Count > 0;
            summary.Text = Tr($"المكان: {L}{rootBox.Text}{L}\nالألعاب: {L}{gamesBox.Text}{L}\nالإعدادات: {(modeCus.IsChecked == true ? "مخصص" : "موصى به")}\nالأجهزة ({names.Count}): {string.Join("، ", names)}", $"Location: {L}{rootBox.Text}{L}\nGames: {L}{gamesBox.Text}{L}\nSettings: {(modeCus.IsChecked == true ? "Custom" : "Recommended")}\nSystems ({names.Count}): {string.Join(", ", names)}")
                + SaveSummary()   // where the saves go, and (the setup) the saves from before that will be copied in
                + (missing.Count > 0 ? Tr($"\n\nناقص، وتقدر تحطه بعدين من الإعدادات، قسم الأجهزة والمحاكيات: {string.Join("، ", missing)}", $"\n\nMissing; you can add it later in Settings, Systems and emulators: {string.Join(", ", missing)}") : Tr("\n\nكل الملفات المطلوبة محددة.", "\n\nAll the required files are chosen."));
        }
        else if (!running) next.Content = Tr("التالي", "Next");
        if (!settings) SuSide();
    }

    async Task Next()
    {
        if (await SuFNext()) return;   // (the found page: "Update and repair" or a new copy, SetupFound.cs)
        if (finished) { if (!settings && !instFailed && !FromGames) OpenGames(rootBox.Text!.Trim()); Close(); return; }
        var pg = pages[at];
        if (!await PageOk(pg)) return;
        if (pg != pEnd) { at++; ShowPage(); return; }
        await Install();
    }
    // a page's choices are fine to go on (or to save, in Settings); if not it says why and gives false
    async Task<bool> PageOk(Control pg)
    {
        if (pg == pWhere && !Path.IsPathRooted((rootBox.Text ?? "").Trim())) { await Msg(Tr("اختر مكان التثبيت", "Choose the install location")); return false; }
        // (Settings: the saves place as it was saved before is not checked again, so another setting is saved at once: 0.24.1 waited for a check)
        var (svNow, svFolderNow) = settings ? SaveBackup.Config() : ("", "");
        var svPicked = saveRadios.FirstOrDefault(x => x.Value.IsChecked == true).Key ?? "None";
        bool savesSame = settings && svPicked == svNow && (svPicked != "Folder" || (saveBox.Text ?? "").Trim() == svFolderNow);
        if (pg == pSaves && !savesSame)   // the checks again: a failed one (folder not reachable, no write) waits here
        {
            if (saveChecksRunning) { await Msg(Tr("لسا نفحص مكان ملفات الحفظ. انتظر لين يخلص الفحص، وبعدها اضغط \"التالي\".", "Still checking where the saves go. Wait until the check finishes, then press \"Next\".")); return false; }
            var bad = saveChecks.FirstOrDefault(c => c.Ok == false);
            if (bad != null) { await Msg(Tr($"مكان ملفات الحفظ للحين ما يشتغل:\n\n{bad.Text}{(bad.Path != null ? "\n" + bad.Path : "")}\n\nاضغط الزر اللي جنبه عشان تصلّحه، أو اختر \"على هالجهاز بس\".", $"Where the saves go doesn't work yet:\n\n{bad.Text}{(bad.Path != null ? "\n" + bad.Path : "")}\n\nPress the button next to it to fix it, or choose \"On this PC only\".")); return false; }
        }
        if (settings && pg == pExtras && raToken == "" && !string.IsNullOrEmpty(raPass.Text)) raOn.IsChecked = true;   // (both written and «احفظ» pressed instead of «سجّل دخول»: it signs in too)
        if (pg == pExtras && raOn.IsChecked == true && !await RaLogin()) { if (settings && raToken == "") { raOn.IsChecked = false; raPass.Text = ""; } return false; }   // (Settings: said once; the next save goes without the account)
        if (pg == pSys) { if (Chosen().Count == 0) { await Msg(Tr("اختر جهاز واحد على الأقل", "Choose at least one system")); return false; } BuildPages(); }
        if (pg == pPc && !settings) { BuildPages(); if (!pages.Contains(pPc)) at = pages.IndexOf(pSys); }   // (back on "Recommended" there: the pages of "choose myself" go away; "Next" goes on after the systems)
        return true;
    }

    // RetroAchievements: the password only goes to retroachievements.org, for a sign-in token
    async Task<bool> RaLogin()
    {
        var u = raUser.Text?.Trim() ?? "";
        if (u == "") { await Msg(Tr("اكتب اسم المستخدم حق RetroAchievements، أو طفّ الإنجازات", "Type your RetroAchievements username, or turn achievements off")); PadNav.Write(Win, raUser); return false; }
        if (raToken != "" && string.IsNullOrEmpty(raPass.Text)) return true;
        if (string.IsNullOrEmpty(raPass.Text)) { await Msg(Tr("اكتب كلمة المرور حق RetroAchievements", "Type your RetroAchievements password")); PadNav.Write(Win, raPass); return false; }
        if (await RaTry() is { } bad) { await Msg(bad); return false; }
        return true;
    }
    /// the sign-in itself with what is written in the two boxes: null when it is in (the token kept, the password gone from the box), else what went wrong
    async Task<string?> RaTry()
    {
        try
        {
            string u = raUser.Text?.Trim() ?? "", pass = raPass.Text ?? "";
            var txt = await Task.Run(() => RaData.Ask(("r", "login2"), ("u", u), ("p", pass)));
            var j = JsonNode.Parse(txt);
            if ((bool?)j?["Success"] != true || j!["Token"] == null)
            {
                string code = (string?)j?["Code"] ?? "", said = (string?)j?["Error"] ?? ""; Ui.Log("achievements: not signed in: " + (code != "" ? code : said));
                return code is "" or "invalid_credentials" ? Tr("اسم المستخدم أو كلمة المرور غلط.", "The username or password is wrong.") : Tr("الموقع ما قبل الدخول: ", "The site refused the sign-in: ") + "\u2068" + said + "\u2069";
            }
            raToken = (string)j["Token"]!; raUser.Text = (string?)j["User"] ?? u; raPass.Text = ""; Ui.Log("achievements: signed in"); return null;
        }
        catch (Exception x) { Ui.Log("achievements: " + (x.InnerException ?? x).Message); return Tr("ما قدرت أوصل لموقع RetroAchievements. تأكد من الإنترنت وجرّب مرة ثانية.", "Couldn't reach RetroAchievements. Check the internet and try again."); }
    }

    // ================= install: the choices to Installer, its steps shown here
    async Task Install()
    {
        if (biosTimer.IsEnabled) { biosTimer.Stop(); ScanBios(); }
        for (int i = 0; i < 1200 && biosBusy; i++) await Task.Delay(100);
        try { SaveMenuLook(); } catch { }
        var (sel, emus) = BuildSelection();
        // (Windows: the first install runs the setup folder's own installer\Install-Steps.ps1, WinSetup.cs; a build outside a setup folder can't)
        if (OperatingSystem.IsWindows() && !settings && !WinSetup.Active) { status.Text = Tr("ما لقيت ملفات برنامج التثبيت (مجلد installer). شغّل Setup.exe من المجلد اللي فكّيته.", "Couldn't find the setup's files (the installer folder). Run Setup.exe from the folder you extracted.") + L; return; }
        running = true; next.IsEnabled = false; back.IsEnabled = false; quit.IsEnabled = false; next.Content = Busy(0); logBox.IsVisible = true; endTitle.Text = (settings ? Tr("جاري الحفظ", "Saving") : Tr("جاري التثبيت", "Installing")) + L;
        // Windows: the same save as the PowerShell Settings (Install.ps1 Start-Save): its selection file, then Install-Steps.ps1 -Modify,
        // hidden, its status file read into the same bar and lines (WinSave)
        // (the first install: Install.ps1's own Start-Save, its full selection and arguments, the setup folder's Install-Steps.ps1)
        WinSave? win = OperatingSystem.IsWindows() ? new WinSave(WinSelection(sel, emus), WinSaveArgs(sel), settings ? null : Path.Combine(WinSetup.Installer!, "Install-Steps.ps1")) : null;
        if (win != null && sel.Games != "") try { Directory.CreateDirectory(sel.Games); } catch { }   // (Start-Save makes the games folder first too)
        var inst = new Installer(sel);
        barRow.IsVisible = true; instBar.Value = 0; instBar.Foreground = Accent; SetBar(0);
        int barStep = 0; var barT0 = DateTime.Now;
        string stepText = ""; var textT0 = DateTime.Now;
        Action<int, string> onStep = (n, ar) => Dispatcher.UIThread.Post(() => { stepText = Tr($"الخطوة {n} من {Installer.Steps}: {ar}", $"Step {n} of {Installer.Steps}: {ar}"); textT0 = DateTime.Now; status.Text = stepText + L; if (n != barStep) { barStep = n; barT0 = DateTime.Now; SetBar((n - 1) * 100.0 / Installer.Steps); } });
        if (win != null) win.Step += onStep; else inst.Step += onStep;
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
        if (win != null)
        {
            win.Tail += t => Dispatcher.UIThread.Post(() => { logBox.Text = t; logBox.CaretIndex = t.Length; });   // (the log's last 14 lines, as the PowerShell Settings shows)
            win.Detail += d => Dispatcher.UIThread.Post(() => { if (stepText != "") status.Text = stepText + (d != "" ? "\n" + d : "") + L; });   // (how much came down: Install-Steps' Detail)
        }
        string? err = win != null ? await Task.Run(win.Run) : await Task.Run(inst.Run);
        if (err == null && !settings && pHandheld != null && win == null) try { Handheld.Save(HandheldChoices(), rootBox.Text!.Trim()); } catch (Exception x) { Ui.Log("handheld: " + x.Message); }   // the handheld step's choices (Settings writes its own)
        barTimer.Stop(); if (err == null) { SetBar(100); instBar.Foreground = Green; }
        finished = true; instFailed = err != null; next.IsEnabled = true; next.Content = Tr("إغلاق", "Close");
        if (err == null && !settings && !FromGames) next.Content = Tr("افتح Oasis Play", "Open Oasis Play");   // (the games open, then the setup closes)
        // from the games screen: back to the games by itself (Players.SettingsFromGames opens them when this window closes)
        if (FromGames && err == null) { next.Content = Tr("ارجع للعب", "Back to games"); DispatcherTimer.RunOnce(Close, TimeSpan.FromSeconds(1.5)); }
        if (err == null && !settings && (gamesBox.Text?.Trim() ?? "") is { Length: > 0 } ag) { agText.Text = Tr($"تبي تضيف ألعاب؟ حطها في {ag} في مجلد جهازها، وتطلع لك لحالها أول ما تفتح البرنامج.", $"Want to add games? Put them in {ag}, in their system's folder, and they show up by themselves when you open the program.") + L; addGames.IsVisible = true; }
        if (err == null) { endTitle.Text = (settings ? Tr("انحفظت الإعدادات", "Settings saved") : Tr("خلص التثبيت", "Install finished")) + L; status.Text = Tr("افتح \"Oasis Play\" من قائمة البرامج أو سطح المكتب، والإعدادات داخله. الملفات الناقصة حطها في مجلد BIOS (كل مجلد فيه ملف يشرح).", "Open \"Oasis Play\" from the apps menu or the desktop; Settings are inside it. Put missing files in the BIOS folder (each folder has a file that explains).") + L; }
        else status.Text = (settings ? Tr("صار خطأ: ", "Something went wrong: ") + err + Tr("\nجرّب مرة ثانية. لو تكرر، اقفل الإعدادات وافتحها من جديد، أو اكتب لنا في صفحة المشاكل في GitHub مع هالرسالة.", "\nTry again. If it happens again, close Settings and open them again, or tell us on the GitHub Issues page with this message.") : Tr("التثبيت ما كمل: ", "The install didn't finish: ") + err + Tr("\nشغّل برنامج التثبيت مرة ثانية بنفس الاختيارات، وما يضيع شي من اللي انثبت. لو تكرر، اكتب لنا في صفحة المشاكل في GitHub مع هالرسالة.", "\nRun the setup again with the same choices; nothing already installed is lost. If it happens again, tell us on the GitHub Issues page with this message.")) + L;
        if (FromGames && err == null) status.Text = Tr("جاري الرجوع للعب…", "Going back to the games…") + L;
        else if (inst.Notes.Count > 0) { status.Text += "\n\n" + string.Join("\n", inst.Notes) + L; instNotes = string.Join("\n", inst.Notes); }   // what is still needed on this system (e.g. Flatpak)
    }

    /// the choices on the pages, for the save (Installer.cs on Linux, Install-Steps.ps1 on Windows)
    (Selection sel, List<JsonNode> emus) BuildSelection()
    {
        var ids = Chosen(); bool custom = modeCus.IsChecked == true;
        var emus = catalog.Select(x => x!).Where(e => e["systems"]!.AsArray().Any(s => ids.Contains((string)s!["id"]!))).ToList();
        var set = new JsonObject();
        foreach (var e in emus)
        {
            string id = (string)e["id"]!; var (q, w) = custom && emuSet.TryGetValue(id, out var v) ? v : ("auto", (bool?)e["widescreen"]);
            var o = new JsonObject { ["quality"] = q, ["widescreen"] = w }; if (id == "RPCS3") o["online"] = rpcnOn; set[id] = o;
        }
        set["_vsync"] = new JsonObject { ["on"] = vsyncBox.IsChecked == true };   // (both modes)
        var pj = new JsonObject(); foreach (var (pk, pv) in play) pj[pk] = pv; set["_play"] = pj;
        if (screens.Count > 0) { var sj = new JsonObject(); foreach (var (sk, sval) in screens) sj[sk] = sval; set["_screens"] = sj; }   // (never picked: not written, the emulators keep the setup's)
        set["_look"] = custom ? new JsonObject { ["mode"] = "custom", ["aspect2d"] = look["aspect2d"], ["shader2d"] = look["shader2d"], ["wide3d"] = wide3d, ["shader3d"] = look["shader3d"] }
                              : new JsonObject { ["mode"] = "recommended", ["aspect2d"] = "4:3", ["shader2d"] = "off", ["wide3d"] = false, ["shader3d"] = "off" };
        var prof = profRadios.FirstOrDefault(k => k.Value.IsChecked == true).Key;
        var sel = new Selection
        {
            Root = rootBox.Text!.Trim().TrimEnd('/'), Games = gamesBox.Text?.Trim().TrimEnd('/') ?? "", GameFolders = GameFolders(ids), Systems = ids,
            FromKind = fromPath != "" ? fromKind : "", FromPath = fromPath, FromName = fromName,
            FromMore = fromPath != "" && fromKind is "copy" or "move" ? fromMore.Select(m => (m.Roms, m.Name)).ToList() : new(),
            Emulators = emus.SelectMany(e => e["updater"]!.AsArray().Select(x => (string)x!)).Distinct().ToList(),
            Cores = emus.SelectMany(e => e["cores"]!.AsArray().Select(x => (string)x!)).Concat(emus.SelectMany(e => e["systems"]!.AsArray()).Where(s => ids.Contains((string)s!["id"]!) && s!["core"] != null).Select(s => (string)s!["core"]!)).Distinct().ToList(),
            Assets = emus.SelectMany(e => e["assets"]?.AsArray().Select(x => (string)x!) ?? Enumerable.Empty<string>()).Distinct().ToList(),
            Files = emus.SelectMany(e => e["files"]!.AsArray().Select(f => f!)).Where(f => found.TryGetValue((string)f["id"]!, out var h) && h.Count > 0)
                .Select(f => new PickedFiles((string)f["id"]!, found[(string)f["id"]!], f["dest"]!.AsArray().Select(d => ((string)d!).Replace('\\', '/')).ToList(), (string?)f["post"], (bool?)f["setsPcsx2Bios"] == true, found[(string)f["id"]!].Select(x => Bios.NameOf(f, x)).ToList())).ToList(),
            BiosFrom = BiosFrom(),
            Settings = set, Profile = custom && prof != null && prof != Hardware.Auto ? prof : "", Saves = saveRadios.First(k => k.Value.IsChecked == true).Key, SaveFolder = saveBox.Text?.Trim() ?? "",
            Media = mediaBox.IsChecked == true, ShowFps = fpsBox.IsChecked == true, Steam = steamHere && steamBox.IsChecked == true,
            RaUser = raOn.IsChecked == true && raToken != "" ? raUser.Text!.Trim() : "", RaToken = raOn.IsChecked == true ? raToken : "", Content = new(contentFrom), Modify = settings,
            Import = settings ? new() : importChecks.Where(c => c.box.IsChecked == true).Select(c => c.src).ToList()   // (Settings copies them right away)
        };
        return (sel, emus);
    }
    /// test (in the games window, --settings-selection <file>): the selection Save would write on Windows, written to that file and not saved
    public async void DumpSelection(string file, string? bios = null)
    {
        if (bios != null) { biosBox.Text = bios; await Task.Delay(50); }   // (--settings-bios: a BIOS folder looked through, as if typed)
        if (biosTimer.IsEnabled) { biosTimer.Stop(); ScanBios(); }
        for (int i = 0; i < 600 && biosBusy; i++) await Task.Delay(100);   // (the BIOS files found, as Save waits for them)
        try { var (sel, emus) = BuildSelection(); WinSave.Write(WinSelection(sel, emus), file); File.WriteAllText(file + ".args.txt", string.Join("\n", WinSaveArgs(sel))); Ui.Log("settings: selection written to " + file); } catch (Exception e) { Ui.Log("settings: selection: " + e); }
    }
    /// test (in the games window, --settings-page <what>): a page under a section: folders, systems, storage, emu:<id> (an emulator's page)
    public void TestPage(string what) => Guard(() =>
    {
        // (tab:<n>: the section's n-th tab; scroll:<y>: the page that far down, after a moment; several with a + between them)
        if (what.Contains('+')) { foreach (var part in what.Split('+')) TestPage(part); return; }
        if (what.StartsWith("tab:") && int.TryParse(what[4..], out var tn) && tabPages != null && tn < tabPages.Length) { tabAt = tn; ShowTab(); return; }
        if (what.StartsWith("scroll:") && double.TryParse(what[7..], out var sy)) { DispatcherTimer.RunOnce(() => sv.Offset = new Vector(0, sy), TimeSpan.FromMilliseconds(1500)); return; }
        // press:<words>:<n>: the n-th choice (a pill, or a card with its picture) with these words on the page, pressed
        if (what.StartsWith("press:") && what.Split(':') is { Length: 3 } pw && int.TryParse(pw[2], out var pn)) { ((sv.Content as Control)?.GetLogicalDescendants().OfType<Border>().Where(b => b.Tag is Action && (b.Child is TextBlock t ? t.Text == pw[1] : b.Child is Panel c && c.GetLogicalDescendants().OfType<TextBlock>().Any(x => x.Text == pw[1]))).ElementAtOrDefault(pn)?.Tag as Action)?.Invoke(); return; }
        // sys:<id>: that system chosen, as if pressed on the Systems page
        if (what.StartsWith("sys:")) { if (sysTiles.ContainsKey(what[4..])) SetTile(what[4..], true); return; }
        // save: "Save" pressed, 2.5 s later
        if (what == "save") { DispatcherTimer.RunOnce(() => _ = SaveFromHub(), TimeSpan.FromMilliseconds(2500)); return; }
        // fix / fix:media: Check and fix (opened with --settings repair) presses "Fix" / «دوّر وحمّل» once its checks show
        if (what == "fix" || what.StartsWith("fix:")) { DispatcherTimer.RunOnce(() => Repair.TestFix?.Invoke(what == "fix" ? null : what[4..]), TimeSpan.FromSeconds(3)); return; }
        if (what == "folders") OpenFolders(); else if (what == "systems") OpenSys(); else if (what == "storage" && pStorage != null) OpenStorage();
        else if (what.StartsWith("emu:") && emuPages.FirstOrDefault(x => (string)x.e["id"]! == what[4..]) is { page: { } pg } ep) OpenSection(titles[pg], new[] { pg }, pEmus);
        // files:<id>: that emulator's "games and their files" over Settings (with --shot f: a picture of it, f-files.png, after 3 s)
        else if (what.StartsWith("files:") && emuPages.FirstOrDefault(x => (string)x.e["id"]! == what[6..]) is { e: { } fe })
        {
            var w = new GameFilesWindow(fe["systems"]!.AsArray().Select(s => (string)s!["id"]!).ToArray(), (string)fe["name"]!);
            w.Opened += (_, _) => DispatcherTimer.RunOnce(() => { if (Shot.File is { } f) Shot.SaveLater(w, Path.ChangeExtension(f, null) + "-files.png"); }, TimeSpan.FromSeconds(3));
            _ = w.ShowDialog(Win);
        }
    });

    // ================= Windows: Settings' save as the PowerShell Settings does it (installer/Install.ps1 Start-Save)
    static JsonArray Arr(IEnumerable<string> l) => new(l.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
    /// the selection file Install-Steps.ps1 reads, the same keys and values as Start-Save's $sel (Settings: no gameFolders, handheld,
    /// menuLook, menuButton or importSaves; those Settings writes itself)
    JsonObject WinSelection(Selection s, List<JsonNode> emus)
    {
        var files = new JsonArray();
        foreach (var f in emus.SelectMany(e => e["files"]!.AsArray().Select(f => f!)).Where(f => found.TryGetValue((string)f["id"]!, out var h) && h.Count > 0))
            files.Add(new JsonObject { ["id"] = (string)f["id"]!, ["sources"] = Arr(found[(string)f["id"]!]), ["names"] = Arr(found[(string)f["id"]!].Select(x => Bios.NameOf(f, x))), ["dest"] = f["dest"]!.DeepClone(), ["post"] = (string?)f["post"], ["setsPcsx2Bios"] = (bool?)f["setsPcsx2Bios"] == true });   // (dest as the catalog has it: BIOS\PS1)
        var o = new JsonObject
        {
            ["content"] = new JsonObject(s.Content.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)JsonValue.Create(kv.Value)))),
            ["steam"] = s.Steam,
            ["ra"] = raOn.IsChecked == true && raToken != "" ? new JsonObject { ["user"] = raUser.Text!.Trim(), ["token"] = raToken } : new JsonObject { ["off"] = true },
            ["showFps"] = s.ShowFps, ["settings"] = s.Settings.DeepClone(),
            ["systems"] = Arr(s.Systems), ["emulators"] = Arr(s.Emulators), ["cores"] = Arr(s.Cores), ["assets"] = Arr(s.Assets), ["files"] = files,
        };
        if (s.FromPath != "") { o["fromKind"] = s.FromKind; o["fromPath"] = s.FromPath; o["fromName"] = s.FromName; }   // (GamesFrom: Settings' "put the games back")
        // (the other programs ticked, copied or moved the same way: Install.ps1 Start-Save's $sel.fromMore, Install-Steps.ps1 step 3)
        if (s.FromPath != "" && s.FromMore.Count > 0) o["fromMore"] = new JsonArray(s.FromMore.Select(m => (JsonNode?)new JsonObject { ["path"] = m.path, ["name"] = m.name }).ToArray());
        if (settings) return o;
        o["biosFrom"] = Arr(BiosFrom());   // (all of the ticked programs' BIOS files: BiosImport.cs)
        // the first install (Start-Save without -Settings): the person's own folder per system, the handheld step, the in-game menu's look
        // and button, the saves of before (Install-Steps.ps1 writes Tools\handheld.json, menu-look.txt, menu-button.json and copies them)
        if (s.GameFolders.Count > 0) o["gameFolders"] = new JsonObject(s.GameFolders.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)JsonValue.Create(kv.Value))));
        if (pHandheld != null) { var h = HandheldChoices(); o["handheld"] = new JsonObject { ["dock"] = h.Dock, ["dockQuality"] = h.DockQuality, ["bigText"] = h.BigText, ["saveLow"] = h.SaveLow, ["saveSleep"] = h.SaveSleep, ["saver"] = h.Saver }; }
        o["menuLook"] = "desert";
        o["menuButton"] = FirstMenuButton();
        if (s.Import.Count > 0) o["importSaves"] = new JsonArray(s.Import.Select(x => (JsonNode?)new JsonObject { ["emu"] = x.emu, ["name"] = x.name, ["path"] = x.path, ["saves"] = x.saves, ["states"] = x.states, ["newest"] = x.newest }).ToArray());
        return o;
    }
    /// the first install's menu button (Install.ps1 Get-MenuButton: no card there, so the payload's own menu-button.json, else Home)
    static string FirstMenuButton()
    {
        try { if (WinSetup.Payload is { } pl && (string?)JsonNode.Parse(File.ReadAllText(Path.Combine(pl, "Tools", "menu-button.json")))?["button"] is { } b && b is "sticks" or "startselect") return b; } catch { }
        return "home";
    }
    /// Install-Steps.ps1's arguments after -File (Start-Save's: the install folder is the payload too in Settings; the first install: the
    /// folder picked, the setup's payload, no -Modify)
    List<string> WinSaveArgs(Selection s)
    {
        var root = s.Root.TrimEnd('\\'); if (root.Length == 2 && root[1] == ':') root += "\\";
        var a = new List<string> { "-Root", root, "-Payload", settings ? root : WinSetup.Payload ?? root, "-StatusFile", WinSave.StatusFile, "-Selection", WinSave.SelFile, "-Lang", Lang.Code };
        if (settings) a.Add("-Modify");
        if (s.Games != "") { a.Add("-Games"); a.Add(s.Games); }
        if (s.Profile != "") { a.Add("-Profile"); a.Add(s.Profile); }
        a.Add("-Saves"); a.Add(s.Saves); if (s.Saves == "Folder") { a.Add("-SaveFolder"); a.Add(s.SaveFolder); }
        if (s.Media) a.Add("-Media");
        return a;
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
                if (k == "_play") { foreach (var pk in play.Keys.ToList()) if (v?[pk] is JsonNode pv) try { play[pk] = (bool)pv; } catch { } continue; }
                if (k == "_screens") { screens.Clear(); foreach (var (sk, sval) in TwoScreens.Read(v)) screens[sk] = sval; continue; }
                if (k == "_look") { curCustom = (string?)v!["mode"] == "custom"; foreach (var lk in new[] { "aspect2d", "shader2d", "shader3d" }) if (v[lk] != null) look[lk] = (string)v[lk]!; wide3d = (bool?)v["wide3d"] == true; continue; }
                emuSet[k] = ((string?)v!["quality"] ?? "auto", (bool?)v["widescreen"]);
                if (k == "RPCS3") rpcnOn = (bool?)v["online"] == true;
            }
        }
        catch { }
        try { curProfile = File.ReadAllText(Path.Combine(Paths.UserState, "profile.txt")).Trim(); } catch { }   // (Windows: %LOCALAPPDATA%\EmuLauncher, where Install-Steps.ps1 keeps them)
        curFps = !File.Exists(Path.Combine(Paths.UserState, "fps-off.txt"));
        try { var ra = JsonNode.Parse(File.ReadAllText(Path.Combine(tools, "retroachievements.json")))!; curRaUser = (string?)ra["user"] ?? ""; raToken = (string?)ra["token"] ?? ""; } catch { }
    }
    /// Windows: updates, DLC and packages installed by Tools\GameLauncher\install-content.ps1 (RPCS3 presses its own Install for each file),
    /// how many first (-List), then its progress from Tools\content-install-status.txt ("<English>|<Arabic>"), as the PowerShell Settings does
    static async Task WinContent(string kind, TextBlock say)
    {
        var ps = Path.Combine(Paths.Root, "Tools", "GameLauncher", "install-content.ps1"); var stat = Path.Combine(Paths.Root, "Tools", "content-install-status.txt");
        var (_, o) = await Task.Run(() => WinJobs.PsWait(ps, 120000, "-List", "-Only", kind));
        int n = 0; try { n = (int?)JsonNode.Parse(o.Trim())?[kind] ?? 0; } catch { }
        if (n == 0) { say.Text = Tr("ما فيه شي جديد يتثبّت.", "Nothing new to install."); return; }
        try { File.Delete(stat); } catch { }
        var p = WinJobs.Ps(ps, "-Only", kind); if (p == null) { say.Text = Tr("ما قدرت أبدأ التثبيت.", "Couldn't start the install."); return; }
        say.Text = Tr($"جاري التثبيت ({n})…", $"Installing ({n})…");
        while (!p.HasExited) { await Task.Delay(800); var s = WinJobs.Read(stat).Trim().Split('|'); if (s.Length >= 2 && s[0] != "") say.Text = (Lang.En ? s[0] : s[^1]) + L; }
        var last = WinJobs.Read(stat).Trim().Split('|'); if (last.Length >= 2 && last[0] != "") say.Text = (Lang.En ? last[0] : last[^1]) + L;
    }
    /// an emulator's own window, for what Oasis Play does not set (graphic packs, extra options...)
    static System.Diagnostics.ProcessStartInfo? OwnSettings(string id)
    {
        if (OperatingSystem.IsWindows())   // (Windows: its own program in <root>\Emulators, started in its folder: Install.ps1 Open-EmuSettings)
            return Paths.EmuExe(id) is { } we && File.Exists(we) ? new(we) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(we)! } : null;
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
        if (pg == "pad" && settings && a.SkipWhile(x => x != "--menu-save").Skip(1).FirstOrDefault() is { } ms)   // test: --page pad --menu-save sticks|startselect|same: picked and saved as the Save button does
            Opened += (_, _) => DispatcherTimer.RunOnce(() => { if (ms == "sticks") menuSticks!.IsChecked = true; else if (ms == "startselect") menuSS!.IsChecked = true; SaveMenuButton(); }, TimeSpan.FromMilliseconds(500));
        if (pg is "pad" or "pad:end" && settings) { OpenFor(pPad); if (pg == "pad:end") Opened += (_, _) => DispatcherTimer.RunOnce(() => this.sv.Offset = new Avalonia.Vector(0, 100000), TimeSpan.FromMilliseconds(300)); }   // settings --page pad[:end]: the controller page (the menu look at the end)
        if (pg == "players" && settings) { BuildPages(); at = pages.IndexOf(pPlayers!); ShowPage(); }   // settings --page players: the Players page
        if (pg is "online" or "online:end" && settings) { BuildPages(); at = pages.IndexOf(pOnline!); ShowPage(); if (pg == "online:end") Opened += (_, _) => DispatcherTimer.RunOnce(() => this.sv.Offset = new Avalonia.Vector(0, 100000), TimeSpan.FromMilliseconds(500)); }   // settings --page online[:end]
        if (pg == "backup" && settings) { BuildPages(); at = pages.IndexOf(pBackup!); ShowPage(); }   // settings --page backup: the Backup page
        if (pg == "emus" && settings) ShowEmus();
        if (pg == "folders" && settings) { ShowEmus(); OpenFolders(); }   // settings --page folders: Systems and emulators > Folders
        if (pg == "storage" && settings) { ShowEmus(); OpenStorage(); }   // settings --page storage: Systems and emulators > Storage   // settings --page emus: "Systems and emulators" (SettingsHub.cs)
        if (pg is "play" or "play:end" && settings && pPlay != null) { OpenFor(pPlay); if (pg == "play:end") Opened += (_, _) => DispatcherTimer.RunOnce(() => this.sv.Offset = new Avalonia.Vector(0, 100000), TimeSpan.FromMilliseconds(1500)); }   // settings --page play: "While you play"
        if (pg is "handheld" or "handheld:end" && settings && pHandheld != null) { OpenFor(pHandheld); if (pg == "handheld:end") Opened += (_, _) => DispatcherTimer.RunOnce(() => this.sv.Offset = new Avalonia.Vector(0, 100000), TimeSpan.FromMilliseconds(300)); }   // settings --page handheld[:end] (OASIS_FAKE_HANDHELD=device on a PC without a battery)
        if (pg == "repair" && settings) { BuildPages(); at = pages.IndexOf(pRepair!); ShowPage(); if (a.Contains("--fix")) Opened += (_, _) => DispatcherTimer.RunOnce(() => Repair.TestFix?.Invoke(a.SkipWhile(x => x != "--fix").Skip(1).FirstOrDefault()), TimeSpan.FromSeconds(2)); }   // settings --page repair [--fix [media]]: Check and fix (--fix: presses "Fix"; media: «دوّر وحمّل»)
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
                w.ShowDialog(Win);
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
        if (a.Contains("--padtest")) { Opened += async (_, _) => { var t = new PadTest(Win); if (Shot.File is { } pf) t.Opened += (_, _) => DispatcherTimer.RunOnce(() => { Shot.Save(t, pf); t.Close(); Close(); }, TimeSpan.FromSeconds(double.TryParse(a.SkipWhile(x => x != "--wait").Skip(1).FirstOrDefault(), out var pw) ? pw : 2)); await t.ShowDialog(Win); }; return; }
        // setup --press "next,next,down,a,wait 2,next,..." [--shot f]: pressed one by one as a person does (next / back = the buttons,
        // the rest go through PadNav as the controller's), each page's picture as f-<n>.png, the last as f. The window needs no focus
        if (a.SkipWhile(x => x != "--press").Skip(1).FirstOrDefault() is { } presses)
        {
            Opened += async (_, _) =>
            {
                await Task.Delay(2500); int n = 0;
                double sc = double.TryParse(a.SkipWhile(x => x != "--shot-scale").Skip(1).FirstOrDefault(), System.Globalization.CultureInfo.InvariantCulture, out var sk0) ? sk0 : 1;
                for (int i = 0; i < 300 && !settings && !foundDone; i++) await Task.Delay(100);
                foreach (var raw in presses.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    if (raw.StartsWith("wait ")) { await Task.Delay(TimeSpan.FromSeconds(double.Parse(raw[5..], System.Globalization.CultureInfo.InvariantCulture))); continue; }
                    if (raw == "shot") { if (Shot.File is { } sf) await Shot.SnapAsync(Win, Path.ChangeExtension(sf, null) + "-" + (++n) + ".png", sc); continue; }
                    if (raw == "next") await Task.WhenAny(Next(), Task.Delay(1500)); else if (raw == "back") Back(); else PadNav.Feed(Win, raw);
                    Ui.Log($"setup press: {raw} -> page {at} '{(at < pages.Count && titles.TryGetValue(pages[at], out var tt) ? tt : "")}'{(finished ? " (finished)" : "")}");
                    await Task.Delay(700);
                }
                if (Shot.File is { } lf) { await Task.Delay(1500); await Shot.SnapAsync(Win, lf, sc); }
                if (!a.Contains("--stay")) { for (int i = 0; i < 600 && running && !finished; i++) await Task.Delay(500); Close(); }
            };
            return;
        }
        // (the screen's own renderer first, as the games' pictures: the old way dropped words inside the setup's scaled canvas)
        if (Shot.File is { } f) Opened += (_, _) => DispatcherTimer.RunOnce(async () => { if (a.Contains("--shot-page")) ShotPage(f); else if (a.Contains("--shot-rtb") || !await Shot.SnapAsync(Win, f, double.TryParse(a.SkipWhile(x => x != "--shot-scale").Skip(1).FirstOrDefault(), System.Globalization.CultureInfo.InvariantCulture, out var sk) ? sk : 1)) Shot.Save(Win, f); Close(); }, TimeSpan.FromSeconds(double.TryParse(a.SkipWhile(x => x != "--wait").Skip(1).FirstOrDefault(), out var ws) ? ws : 1.5));   // --wait <seconds>: checks that take a while (the saves page)
    }
}
