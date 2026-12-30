// Oasis Play's own game browser: what the "Oasis Play" icon opens (Start.cs: after the start screen; ES-DE is no longer opened).
//   oasis-play library [--theme desert|desert-light] [--root <dir>] [--lang ar|en] [--size 1920x1080]
//     [--at <system>] [--open] [--game <n>]      start on a system (and its games), on a game
//     [--shot <png>] [--shot-wait <ms>]           a picture of the screen, then close
//     [--offscreen]                               the window outside the screen, never in front (pictures and tests on a PC in use)
//     [--press <keys>]                            presses these buttons by itself (a test: see Presses; [ and ] are L1 and R1)
//     [--click <x:y,...>]                         clicks there by itself, parts of the screen 0..1 (a test: see Clicks)
//     [--bench <n>] [--bench-out <json>]          speed test: a made-up system with n games and covers, scrolled by itself, numbers in a file
//     [--window]                                   a window with its title bar (with --size), as F11 makes it
//     [--search <words>]                          start in the search, with these words (a picture of it)
//     [--page [settings|cheats|manual]] [--menu]    start on the game's page (or what opens from it), or with the menu open (for pictures of them)
//     [--pick]                                    start with «اختر لي لعبة» open (LibraryPick.cs)
//     [--settings [<section>]]                    start with Settings shown (Settings in this window: LibrarySettings.cs), on that section
//     [--settings-page <page>] [--settings-selection <file>]   with --settings: a page under it (folders, systems, storage, emu:<id>); the
//                                                 selection Save would write on Windows, to that file (nothing saved)
//     [--start]                                   opened by the desktop icon (StartGames.exe): sharp and playable at once, the start's
//                                                 work behind the games (LibraryJobs.cs); one such window at a time (Program.Main)
// A controller (every pad, SDL) or the keyboard: arrows move, ✕ / Enter opens and starts, ○ / Esc goes back,
// □ / Tab: the game's page, △ / F: favourite, ☰ / M: the menu
// (favourites only, multiplayer only, the order, switch player, Settings, exit: what ES-DE had as tiles is here).
// The mouse too (LibraryMouse.cs), for a controller that is stuck or not there: a click chooses, a click on the chosen one opens it.
// After a key or a click the bar at the bottom shows the keys, and an Exit button (Alt+F4).
// A game is started with its system's own command from es_systems.xml (the same one ES-DE uses), and the browser waits for it.
using System.Diagnostics;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow : Window
{
    readonly LibraryView v = new();
    readonly Panel layers;   // the games, Settings over them when shown (LibrarySettings.cs), the starting card on top
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    long loadMs;
    Process? running;
    int padsSeen = -1;
    DateTime last = DateTime.Now;
    // a held direction repeats (after 0.45 s, faster after 1.5 s); the stick counts as the arrows
    int heldBtn = -1; DateTime heldSince, heldLast;
    static string Arg(string n) => App.Args.SkipWhile(a => a != n).Skip(1).FirstOrDefault() ?? "";

    public static void Start(IClassicDesktopStyleApplicationLifetime d)
    {
        // (a drive's top folder from an older starter came as E:" : its last \ had swallowed the closing quote, and no games were found)
        if (Arg("--root") is { Length: > 0 } r) { r = r.Trim().Trim('"').Trim(); if (r.Length == 2 && r[1] == ':') r += "\\"; Paths.RootOverride = r; }
        if (!NoPads) { var err = Pads.Init(); Ui.Log("library: SDL " + (err ?? "ok")); Prompts.Set = Pads.PromptSet(Pads.LeaderPad()); }
        Setup.ThemeFiles.Refresh(Paths.Root);   // (Linux: the desert's pictures and the consoles' logos, before the look is read: the first start after an update shows them)
        var w = new LibraryWindow(); Timing.Mark("library: window made"); d.MainWindow = w; w.Show();
        w.Closed += (_, _) => Pads.Shutdown();
    }

    LibraryWindow()
    {
        Title = "Oasis Play"; FontFamily = Ui.Font; Background = Brushes.Black; if (!Offscreen) { Displays.Home(this); Displays.Aim(this); }   // (more than one screen: the main one, or the one picked in Settings)
        SystemDecorations = SystemDecorations.None; CanResize = false;
        var size = System.Text.RegularExpressions.Regex.Match(Arg("--size"), @"^(\d+)x(\d+)$");
        if (size.Success) { Width = int.Parse(size.Groups[1].Value); Height = int.Parse(size.Groups[2].Value); WindowStartupLocation = WindowStartupLocation.CenterScreen; }
        if (App.Args.Contains("--window")) { Framed(); }   // (a window with its title bar, as F11 makes it: pictures)
        else if (!size.Success && (App.FromSteam || WantFull() == true)) WindowState = WindowState.FullScreen;   // (--size: a picture of that size, never the whole screen)
        else if (!size.Success)
        {
            // from the desktop: a normal window, 80% of the screen in its middle (as F11 makes it); full screen from Steam, or when it
            // was chosen last (the top bar's button, F11, the menu, Settings > Look: window.txt)
            Framed(); WindowState = WindowState.Normal; v.Windowed = true; v.Maximized = false;
            if (Displays.Target(this) is { } sc) { Width = sc.Work.Width / sc.Scale * 0.8; Height = sc.Work.Height / sc.Scale * 0.8; }
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        if (Offscreen) { WindowStartupLocation = WindowStartupLocation.Manual; Position = new PixelPoint(-20000, -20000); MaxWidth = MaxHeight = 20000; ShowActivated = false; ShowInTaskbar = false; }
        Content = layers = new Panel { Children = { v, card } }; FlowDirection = FlowDirection.LeftToRight;   // (the view mirrors itself in Arabic)
        UpdatesInit(); TopCardInit(); WhoInit();   // (the update button's card over everything: LibraryUpdates.cs)

        v.Th = Library.Theme.Load(ThemeId()); Ui.Day = v.Th.Id.EndsWith("-light"); if (!TestRun || GameSetting.TestStore != null) Task.Run(Skin.Refresh); StartingInit();   // (one look, dark or light as picked in the setup; --theme: a test. --starting: blurred with what is being done, LibraryStarting.cs; the card over the view takes the mouse meanwhile)
        var (list, ms) = LibData.Load(); loadMs = ms; v.Systems = list;
        if (int.TryParse(Arg("--bench"), out var n) && n > 0)
        {
            v.Systems.Insert(0, LibData.Bench(n, Ui.Log)); v.Sys = 0; v.InGames = true;
        }
        Ui.Log($"library: {v.Systems.Count} systems, {v.Systems.Sum(s => s.Games.Count)} games in {ms} ms, theme {v.Th.Id}");
        if (Arg("--at") is { Length: > 0 } at) { int i = v.Systems.FindIndex(s => s.Name == at); if (i >= 0) v.Sys = i; }
        // the view (LibraryViews.cs): the games at once in the row and the grid, the systems first in the stage, the shelves and the wheel
        // (○ from the games, or --systems for a picture: the systems' own screen)
        v.Look = SavedLook(); v.CoverSize = SavedCoverSize(); v.SortBy = SavedSort();   // (the grid's covers' size, LibraryViews.cs)
        bool gameArgs = Arg("--game") != "" || App.Args.Contains("--page") || Arg("--search") != "" || Arg("--game-file") != "";
        if (!App.Args.Contains("--systems") && v.Systems.Count > 0 && !(v.SystemsLook && !gameArgs))
        {
            if (v.Systems[v.Sys].Tile) { var f = v.Systems.FindIndex(x => !x.Tile && x.Name != "bench"); if (f >= 0) v.Sys = f; }
            if (!v.Systems[v.Sys].Tile) v.InGames = true;
        }
        try { var me = Players.Current(); v.PlayerName = me.name ?? ""; } catch { }
        if (int.TryParse(Arg("--hover"), out var hv)) v.Hover = hv;
        // a handheld's own screen: the compact top bar (--handheld: a picture as it looks there)
        try { v.Handheld = App.Args.Contains("--handheld") || (OasisPlay.Handheld.Find() != null && !OasisPlay.Handheld.ExternalScreen()); } catch { }   // (a picture with the mouse over a button: 10000 + its Top code)
        // the one size rule (Design.cs): a PC's desktop at fixed sizes, a TV / Steam's Big Picture / a handheld from the screen's height
        Ds.TenFoot = Ds.TenFootNow(v.Handheld); Ui.Log("library: " + (Ds.TenFoot ? "ten-foot sizes (TV, Steam's Big Picture or a handheld)" : "desktop sizes"));
        v.UpdateWaiting = StagedVer() != null; v.Windowed = (size.Success || v.Windowed) && !App.Args.Contains("--as-full");   // (--as-full: a picture as the full screen looks)
        if (Arg("--search") is { Length: > 0 } sq) { StartSearch(); SetQuery(sq); }
        if (int.TryParse(Arg("--game"), out var g)) v.Game = Math.Clamp(g, 0, Math.Max(0, v.List.Count - 1));
        // --game-file <file>: the same game again (after an update: SelfUpdate.StartApply opens the games where they were)
        if (Arg("--game-file") is { Length: > 0 } gf && v.InGames && v.List.FindIndex(x => x.File == gf) is >= 0 and var gi) v.Game = gi;
        if (App.Args.Contains("--page") && v.InGames)
        {
            OpenPage(); v.Info?.More();   // --page [settings|cheats|manual] [--opt <row>]
            if (Enum.TryParse<PageView>(Arg("--page"), true, out var pv) && v.Info != null) { if (pv == PageView.Manual) OpenManual(); else if (pv != PageView.Main) OpenOptions(pv); }
            if (int.TryParse(Arg("--opt"), out var opt)) v.OptSel = opt;
        }
        if (App.Args.Contains("--menu")) OpenMenu();
        if (App.Args.Contains("--pick")) PickGame();   // (a picture of «اختر لي لعبة»: LibraryPick.cs)
        v.SysPos = v.Sys; v.GamePos = v.GameTarget();
        SetHelp();

        Images.Ready = () => v.InvalidateVisual();
        timer.Tick += (_, _) => Tick();
        Opened += (_, _) =>
        {
            Pads.Poll(); timer.Start(); Front(); v.Focus();
            System.Threading.Tasks.Task.Run(async () => { await System.Threading.Tasks.Task.Delay(60000); Setup.Backup.AutoIfDue(); });   // (the weekly backup, when it is on)
            Timing.Mark("library: window opened");
            RequestAnimationFrame(_ => { Timing.Once("library: first frame shown"); if (!Starting) Timing.Once("library: playable (first frame)"); Dispatcher.UIThread.Post(StartJobs, DispatcherPriority.Background); });   // (the start's jobs behind the games: LibraryJobs.cs)
            // how it is drawn (the log: a slow screen is often a computer drawing without its graphics card)
            Images.Screen(Bounds.Width * RenderScaling, Bounds.Height * RenderScaling);
            try
            {
                var size = $"{Bounds.Width * RenderScaling:0}x{Bounds.Height * RenderScaling:0} at {RenderScaling:0.##}x";
                if (Avalonia.Rendering.Composition.ElementComposition.GetElementVisual(v)?.Compositor is { } c)
                    _ = c.TryGetCompositionGpuInterop().AsTask().ContinueWith(r => Ui.Log($"library: drawn {(r.Result != null ? "with the graphics card" : "without the graphics card (software)")}, {size}"));
            }
            catch { }
            if (!NoPads && Pads.List.Count == 0) KeysUsed(true);   // (no controller: the keys in the bar from the start)
            else if (Pads.List.Count > 0) v.Cursor = NoPointer;   // (a controller: no pointer in the middle of the screen until the mouse moves)
            if (App.Args.Contains("--settings") && InAppSettings)
            {
                ShowSettings(Arg("--settings") is { Length: > 0 } ss && !ss.StartsWith("--") ? ss : null, TakeUnlock());
                // tests: a page under the section (--settings-page folders | systems | storage | emu:<id>), the selection Save would write (Windows)
                if (Arg("--settings-page") is { Length: > 0 } sp) sView?.TestPage(sp);
                if (Arg("--settings-selection") is { Length: > 0 } sf) sView?.DumpSelection(sf, Arg("--settings-bios") is { Length: > 0 } sb ? sb : null);
            }
            TestState();   // (--state: a made-up state for pictures, LibraryStates.cs)
            Presses(Arg("--press")); Clicks(Arg("--click"));
            if (Arg("--bench") != "") Bench.Run(this, v, loadMs); else Shot.After(this);
            InAppWarm();   // (Settings made ahead behind the games: LibrarySettings.cs)
        };
        Closed += (_, _) => { timer.Stop(); Images.Ready = null; Friends.GuestLeaves(); ApplyOnClose(); };   // (a downloaded update goes in now)
        v.Focusable = true;   // (the keys come to the browser's picture, the only thing in the window)
        // (a picture made outside the screen, on a PC in use: Windows gave such a window the keyboard when another one closed. Never)
        // (turned off as a window for the keyboard and the mouse before it shows, and once more after: it is still drawn)
        void Off() { if (TryGetPlatformHandle()?.Handle is { } h && h != 0) { SetWindowLongPtr(h, -20, GetWindowLongPtr(h, -20) | 0x08000000); EnableWindow(h, false); } }
        if (Offscreen && OperatingSystem.IsWindows()) { Off(); Opened += (_, _) => Off(); }
        Activated += (_, _) => Ui.Log("library: window active"); Deactivated += (_, _) => Ui.Log("library: window not active; " + Mem.Say());
        if (Offscreen) AddHandler(KeyDownEvent, (object? _, KeyEventArgs e) => e.Handled = true, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, (object? _, KeyEventArgs e) =>
        {
            if (e.Key == Key.F4 && e.KeyModifiers.HasFlag(KeyModifiers.Alt)) { e.Handled = true; if (running == null) Close(); return; }   // (no title bar: Alt+F4 closes it here)
            if (ScreenKeys.On is { } sk) { sk.KeyIn(e); return; }   // (the keyboard on the screen: ScreenKeys.cs)
            if (FilePick.On is { } fk) { fk.KeyIn(e); return; }   // (a file chosen: FilePick.cs)
            if (SizePanel.On is { } sz) { sz.KeyIn(e); return; }   // (bigger or smaller: SizePanel.cs)
            if (JoinKey(e)) return;   // («مين يلعب؟» before a game: Esc back to the games, LibraryJoin.cs)
            if (GameHeld) { e.Handled = true; if (e.Key is Key.Escape or Key.Back) HoldPress(Pads.East); return; }   // (a game waiting for the start's jobs: LibraryJobs.cs)
            if (Starting || card.Asking) { e.Handled = true; StartingKey(e.Key); return; }   // (still getting ready, or the update question: LibraryStarting.cs)
            if (FriendsKey(e)) return;   // (the friends' card: its keys, LibraryFriends.cs)
            if (WhoKey(e)) return;   // («مين يلعب؟» open: its keys, LibraryWho.cs)
            if (CoverKey(e)) return;   // («الغلاف غلط؟» open: its keys, LibraryCover.cs)
            if (QuickKey(e)) return;   // (Ctrl+T dark / light, Ctrl+L Arabic / English: here and in Settings, LibraryQuick.cs)
            if (settingsShown && !TopCardOpen) { SettingsKey(e); return; }   // (Settings shown: the keys are theirs, LibrarySettings.cs)
            bool free = running == null && v.Busy == null && !v.MenuOpen && !v.InPage && v.Pick == null && !TopCardOpen;
            // the search: letters come as text (TextInput below), Backspace takes one off, Esc ends it; the arrows and Enter still move and play
            if (v.Query != null && free)
            {
                if (e.Key == Key.Escape) { EndSearch(true); e.Handled = true; return; }
                if (e.Key == Key.Back) { if (v.Query.Length > 0) SetQuery(v.Query[..^1]); e.Handled = true; return; }
                if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter or Key.Tab)) return;
            }
            if (e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Control) && free) { KeysUsed(true); StartSearch(); e.Handled = true; return; }
            if (e.Key == Key.F11 && running == null) { KeysUsed(true); ToggleWindow(); e.Handled = true; return; }
            // Ctrl + / Ctrl - (the number pad's too): the grid's covers bigger / smaller; Ctrl+0 back to the middle size (LibraryViews.cs)
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && free && v.Query == null && e.Key is Key.OemPlus or Key.Add or Key.OemMinus or Key.Subtract or Key.D0 or Key.NumPad0)
            {
                KeysUsed(true); e.Handled = true;
                if (e.Key is Key.D0 or Key.NumPad0) CoverStep(LibraryView.CoverDefault - v.CoverSize); else CoverStep(e.Key is Key.OemPlus or Key.Add ? 1 : -1);
                return;
            }
            int b = e.Key switch
            {
                Key.Left => Pads.Left, Key.Right => Pads.Right, Key.Up => Pads.Up, Key.Down => Pads.Down,
                Key.Enter => Pads.South, Key.Escape or Key.Back => Pads.East, Key.Tab or Key.Space => Pads.West,
                Key.PageUp or Key.Q => Pads.L1, Key.PageDown or Key.E => Pads.R1, Key.F1 or Key.M => Pads.Start, Key.F2 or Key.F => Pads.North, Key.V => Pads.R3, Key.R => Pads.L3, _ => -1
            };
            if (b >= 0) { if (running == null && v.Busy == null) { KeysUsed(true); Press(b); } e.Handled = true; }   // (a game starting or running: its question windows, not the browser behind them)
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, (object? _, TextInputEventArgs e) =>
        {
            if (ScreenKeys.On is { } sk) { sk.TextIn(e); return; }
            if (FilePick.On != null) return;
            if (FindType(e.Text)) { e.Handled = true; return; }   // (a name written in «الغلاف غلط؟»: LibraryCoverFind.cs)
            if (string.IsNullOrEmpty(e.Text) || char.IsControl(e.Text[0]) || running != null || v.Busy != null || v.MenuOpen || v.InPage || settingsShown || v.Pick != null || TopCardOpen) return;
            if (v.Query != null) { SetQuery(v.Query + e.Text); e.Handled = true; }
            else if (e.Text == "/") { KeysUsed(true); StartSearch(); e.Handled = true; }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Mouse();
    }

    // ---------------- the search (the box on top): every game whose name has the words, each with its device's logo
    bool searchFrom;   // (opened from the screen of all the systems: closed, it goes back there; it left the person in a list of games)
    void StartSearch()
    {
        if (v.Systems.Count == 0) return;
        if (v.Query == null) searchFrom = !v.InGames; v.Query ??= ""; v.Area = LibraryView.Zone.Row; v.InGames = true; v.InPage = false; SetQuery(v.Query); SetHelp();
    }
    /// the search with the keyboard on the screen (the controller, a finger, or a TV read from the sofa); what was written stays, its games under it
    void SearchKeys()
    {
        StartSearch(); if (v.Query == null) return;
        ScreenKeys.For(this, v.Query, Lang.Tr("اكتب اسم اللعبة أو الجهاز", "Type a game or a system"), v.Th.Id.EndsWith("-light"), SetQuery, () => { if (v.Query == "") EndSearch(true); else SetHelp(); });
    }
    void SetQuery(string q)
    {
        v.Query = q; v.Found = LibData.Find(v.Systems, q); v.ListChanged();
        v.Game = 0; v.GameSince = DateTime.Now; v.GamePos = v.GameTarget(); v.InvalidateVisual();
    }
    /// back: the search only closed (nothing chosen), so to where it was opened
    void EndSearch(bool back = false)
    {
        v.Query = null; v.Found = null; if (back && searchFrom && v.SystemsLook) v.InGames = false; searchFrom = false; v.ListChanged(); v.GamePos = v.GameTarget(); SetHelp(); v.InvalidateVisual();
    }
    /// a window with no title bar of Windows' or any strip over the top bar: our own buttons there, Windows' resize edges, snap and
    /// round corners kept (Windows: the client area over the whole frame); Linux: the border only, as before
    void Framed()
    {
        CanResize = true;
        if (!OperatingSystem.IsWindows()) { SystemDecorations = SystemDecorations.BorderOnly; return; }
        SystemDecorations = SystemDecorations.Full; ExtendClientAreaToDecorationsHint = true;
        ExtendClientAreaChromeHints = Avalonia.Platform.ExtendClientAreaChromeHints.NoChrome; ExtendClientAreaTitleBarHeightHint = -1;
    }
    /// the window button on top: full screen, or a window with its title bar (a PC's desktop)
    void ToggleWindow()
    {
        if (WindowState == WindowState.FullScreen)
        {
            Framed(); WindowState = WindowState.Normal;   // (its own buttons in the top bar)
            var sc = Screens.ScreenFromWindow(this)?.WorkingArea; double k = RenderScaling;
            if (sc is { } a) { Width = a.Width / k * 0.8; Height = a.Height / k * 0.8; Position = new PixelPoint(a.X + (int)(a.Width * 0.1), a.Y + (int)(a.Height * 0.1)); }
            v.Windowed = true;
        }
        else { SystemDecorations = SystemDecorations.None; CanResize = false; WindowState = WindowState.FullScreen; v.Windowed = false; }
        if (!Offscreen && !App.Args.Contains("--shot") && !App.FromSteam) SaveFull(!v.Windowed);   // (from Steam it is always the whole screen: not a choice to keep)
        SetHelp(); v.InvalidateVisual();
    }
    /// full screen or a window when Oasis Play opens from the desktop: the last choice, in the user's own state folder ("full" or
    /// "window"; no file: a window, as before). Settings > Look writes it too.
    public static string WindowFile => Path.Combine(Paths.UserState, "window.txt");
    public static bool? WantFull() { try { var t = File.ReadAllText(WindowFile).Trim(); return t == "full" ? true : t == "window" ? false : null; } catch { return null; } }
    public static void SaveFull(bool full)
    {
        try { Directory.CreateDirectory(Paths.UserState); File.WriteAllText(WindowFile, full ? "full" : "window"); Ui.Log("library: opens " + (full ? "full screen" : "in a window") + " from now on"); }
        catch (Exception e) { Ui.Log("library: window choice: " + e.Message); }
    }
    void MaxWindow() { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; v.Maximized = WindowState == WindowState.Maximized; v.InvalidateVisual(); }
    /// a round button under the row that is not a controller's button: opens the game's page there
    void RowAction(int code)
    {
        OpenPage(); if (v.Info == null) return;
        if (code == LibraryView.RowSettings && v.Info.Settings.Count > 0) OpenOptions(PageView.Settings);
        else if (code == LibraryView.RowCheats && v.Info.Cheats != null) OpenOptions(PageView.Cheats);
        else if (code == LibraryView.RowManual && v.Info.Manual != null) OpenManual();
    }

    // ---------------- every 16 ms: the controller (the moves: Frame below)
    void Tick()
    {
        var now = DateTime.Now; double gap = (now - last).TotalMilliseconds; TickGapMax = Math.Max(TickGapMax, gap); last = now;
        var tsw = Stopwatch.StartNew(); FriendsTick();   // (the friends: invites, away; LibraryFriends.cs)
        if (Topmost && InFront) { Topmost = false; Ui.Log("library: in front now: not on top any more"); }   // (see Front)
        if (JoinOpen) JoinTick();   // («مين يلعب؟» before a game: the controllers are its own, LibraryJoin.cs)
        else if (running == null && v.Busy == null && !NoPads && !padsToSettings)   // (Settings shown, or its code asked: the controller is theirs, PadNav)
        {
            int b = Pads.Poll();   // (reads the controllers once; the checks below use what it read)
            if (Pads.List.Count != padsSeen) { padsSeen = Pads.List.Count; WinPad.Warm(); }
            WatchState();   // (a controller dropped, no internet: LibraryStates.cs)   // (Windows: SDL2's order for the emulators that use it, asked now and not when a game is picked)
            if (b >= 0) KeysUsed(false);   // (the controller again: its buttons in the bar, the pointer away)
            if (b >= 0) { Press(b % 100); if (b % 100 is >= Pads.Up and <= Pads.Right or Pads.L1 or Pads.R1) { heldBtn = b % 100; heldSince = heldLast = now; } }
            // the left stick as the arrows (pushed past half)
            int Ax(int a, bool min) { int r = 0; foreach (var p in Pads.List) if (!p.Far) { int x = Pads.Axis(p, a); if (min ? x < r : x > r) r = x; } return r; }
            bool Held(int btn) { foreach (var p in Pads.List) if (!p.Far && Pads.Held(p, btn)) return true; return false; }
            // L2 / R2 (the triggers are axes, not buttons): the grid's covers smaller / bigger, a step for each pull (let go under a quarter)
            int l2 = Ax(4, false), r2 = Ax(5, false);
            if (l2 > 20000 && !l2Down) { l2Down = true; KeysUsed(false); Press(PadL2); if (SizePanel.On != null) { heldBtn = PadL2; heldSince = heldLast = now; } } else if (l2 < 8000) l2Down = false;
            if (r2 > 20000 && !r2Down) { r2Down = true; KeysUsed(false); Press(PadR2); if (SizePanel.On != null) { heldBtn = PadR2; heldSince = heldLast = now; } } else if (r2 < 8000) r2Down = false;
            // (the way it is pushed most: a stick pushed down a little to the side read as Left / Right first, and the grid's choice went
            // across the row instead of down it)
            int sx = -Ax(0, true) > Ax(0, false) ? Ax(0, true) : Ax(0, false), sy = -Ax(1, true) > Ax(1, false) ? Ax(1, true) : Ax(1, false);
            int stick = Math.Max(Math.Abs(sx), Math.Abs(sy)) <= 16000 ? -1 : Math.Abs(sx) >= Math.Abs(sy) ? (sx < 0 ? Pads.Left : Pads.Right) : (sy < 0 ? Pads.Up : Pads.Down);
            // (held by the stick: it lets go only under a third of the way, so a stick resting near the half does not press again and again)
            if (stick < 0 && heldBtn >= 0 && (heldBtn == Pads.Left ? Ax(0, true) < -10000 : heldBtn == Pads.Right ? Ax(0, false) > 10000 : heldBtn == Pads.Up ? Ax(1, true) < -10000 : heldBtn == Pads.Down && Ax(1, false) > 10000)) stick = heldBtn;
            if (stick >= 0 && heldBtn != stick && !Held(stick)) { KeysUsed(false); Press(stick); heldBtn = stick; heldSince = heldLast = now; }
            if (heldBtn >= 0)
            {
                bool still = heldBtn is PadL2 or PadR2 ? SizePanel.On != null && (heldBtn == PadL2 ? l2Down : r2Down) : Held(heldBtn) || stick == heldBtn;   // (a trigger goes on only in the panel of sizes)
                if (!still) heldBtn = -1;
                else
                {
                    double held = (now - heldSince).TotalSeconds, every = held > 1.5 ? 0.035 : 0.08;
                    // (from 0.45 s on: at 0.35 a press held a little long on a TV moved two rows / menu lines, as if one was skipped)
                    if (held > 0.45 && (now - heldLast).TotalSeconds >= every) { KeysUsed(false); Press(heldBtn); heldLast = now; }
                }
            }
        }
        if (v.StartNote != null && now >= noteUntil) NextNote();   // (the notices go by themselves: LibraryJobs.cs)
        if (reloadWanted) TryReload();
        double padMs = tsw.Elapsed.TotalMilliseconds; PadMsMax = Math.Max(PadMsMax, padMs); PadMsSum += padMs; Ticks++;
        if (v.InPage && v.View == PageView.Manual) ManualLook();
        if (Away()) Kick();   // (the moves themselves: Frame, on the screen's own frames)
        // the Desert theme's glittering lights: about 30 frames a second while they move (LibraryView.Glitter)
        // (another window in front: they stand still, nothing is drawn again for nobody. It took a tenth of a processor for hours)
        bool glitter = v.Th.Glitter && LibraryView.Motion && running == null && (IsActive || Offscreen || Pads.SteamGameMode) && ++glitterTick % 2 == 0;
        FilmGone(); if (v.VideoTick(VideoMay)) v.InvalidateVisual();   // (a game's video: LibraryVideo.cs)
        if (settingsShown ? glitter : glitter || Bench.On || (v.InGames && v.Settled && !v.DrewSettled)) v.InvalidateVisual();   // (Settings shown: the bar and the desert with its glitter, under Settings' see-through layer)
    }
    int glitterTick;
    bool l2Down, r2Down;
    /// the triggers as presses of their own (SDL reads them as axes: no button number of theirs), only the games screen uses them
    public const int PadL2 = 40, PadR2 = 41;

    // ---------------- the moves, one step on every frame the screen shows (60, 120 Hz ...), by the time since the last one.
    // (Until 0.23.2 they stepped on the 16 ms timer above: Windows runs it every 15.6 or 31 ms, unevenly, so on a 120 Hz screen
    // the rows moved in uneven jumps.)
    bool animating; TimeSpan lastFrame; int motionFrames; double motionMs, motionWorst, motionDrawWorst; int motionSlow, motionLogs;
    /// the shown place is not the chosen one yet
    bool Away()
    {
        if (v.Systems.Count == 0) return false;
        double d = v.Sys - v.SysPos;
        { int n = v.Systems.Count; d = ((d % n) + n * 1.5) % n - n / 2.0; }
        if (v.FadeOn) return true;   // (a picture fading into the next one)
        return Math.Abs(d) > 0.0005 || Math.Abs(GameWay()) > 0.0005;
    }
    /// how far the games still have to glide: in a row that goes round, the shortest way (LibraryRow.cs)
    double GameWay()
    {
        double d = v.GameTarget() - v.GamePos; int n = v.List.Count;
        if (v.InGames && !v.InPage && v.Look == "row" && v.RowRound && n > 1) d -= n * Math.Round(d / n);
        return d;
    }
    void Kick()
    {
        if (animating) return;
        animating = true; lastFrame = TimeSpan.Zero; motionFrames = 0; motionMs = motionWorst = motionDrawWorst = 0; motionSlow = 0;
        RequestAnimationFrame(Frame);
    }
    double sysV, gameV;   // how fast each moves now
    DateTime rowSide;     // the last step along the row
    /// one step towards the target like a soft spring: it starts and stops gently, and presses one after another (a held button) join into
    /// one even move. (Before: a part of the way left on each frame, so every press began with a jerk and a held button moved in bumps.)
    static double Spring(double pos, double target, ref double v, double dt, double speed)
    {
        double x = pos - target, c = v + speed * x, e = Math.Exp(-speed * dt); x = (x + c * dt) * e; v = (v - speed * c * dt) * e;
        if (Math.Abs(x) < 0.002 && Math.Abs(v) < 0.05) { v = 0; return target; }
        return target + x;
    }
    void Frame(TimeSpan t)
    {
        double gapMs = lastFrame == TimeSpan.Zero ? 1000.0 / 60 : (t - lastFrame).TotalMilliseconds; lastFrame = t;
        if (motionFrames > 0) { motionMs += gapMs; motionWorst = Math.Max(motionWorst, gapMs); if (gapMs > 25) motionSlow++; }
        motionFrames++; motionDrawWorst = Math.Max(motionDrawWorst, v.LastRenderMs);
        double dt = Math.Clamp(gapMs, 0, 100) / 1000;
        if (v.Systems.Count > 0)
        {
            double d = v.Sys - v.SysPos;
            { int n = v.Systems.Count; d = ((d % n) + n * 1.5) % n - n / 2.0; }   // (round the shortest way)
            v.SysPos = Spring(v.SysPos, v.SysPos + d, ref sysV, dt, 22); if (sysV == 0) v.SysPos = v.Sys;
            v.GamePos = Spring(v.GamePos, v.GamePos + GameWay(), ref gameV, dt, 26); if (gameV == 0) v.GamePos = v.GameTarget();
        }
        v.InvalidateVisual();
        if (Away()) { RequestAnimationFrame(Frame); return; }
        animating = false;
        // how smooth it was (Oasis Play's log): the frames' spacing, and the longest a frame took to draw
        if (motionFrames >= 3 && motionLogs < 60 && !Bench.On)
        {
            motionLogs++;
            Ui.Log($"library: move {motionFrames} frames in {motionMs:0} ms (every {motionMs / Math.Max(1, motionFrames - 1):0.0} ms, longest {motionWorst:0.0} ms, {motionSlow} over 25 ms), drawing at most {motionDrawWorst:0.0} ms");
        }
    }
    /// a test: these buttons one after another, every 0.25 s (U D L R, A ✕, B ○, X □, Y △, M ☰, P L3, "." waits; K: as from the keyboard,
    /// N: Ctrl+M, J: a game's stand-in, W / V: the mouse wheel down / up, 3: R3, { }: L2 / R2, + -: Ctrl + / Ctrl -, Z z: Ctrl + the wheel up / down)
    void Presses(string keys)
    {
        // (OASIS_PRESS_FILE: more letters, whenever a test writes that file: two PCs driven step by step)
        var more = Environment.GetEnvironmentVariable("OASIS_PRESS_FILE") ?? ""; int i = 0; if (keys == "" && more == "") return;
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        t.Tick += (_, _) =>
        {
            if (i >= keys.Length) { if (more == "") { t.Stop(); return; } try { if (!File.Exists(more)) return; keys = File.ReadAllText(more).Trim(); i = 0; File.Delete(more); } catch { } return; }
            char k = keys[i++]; if (k == 'K') { KeysUsed(true); return; }
            if (k == 'J') { FakeGame(); return; }
            if (k is 'T' or 'G' or 'N') { if (k == 'T') SwitchLook(); else if (k == 'G') SwitchLanguage(); else SwitchSound(); return; }   // (a test: the quick switches, as Ctrl+T / Ctrl+L)
            if (ScreenKeys.On is { } sk) { sk.Press(k switch { 'U' => "up", 'D' => "down", 'L' => "left", 'R' => "right", 'A' => "a", 'B' => "b", 'X' => "x", 'Y' => "y", 'M' => "start", '[' => "l1", ']' => "r1", _ => "" }); return; }
            if (settingsShown && !TopCardOpen) { SettingsTestPress(k); return; }   // (Settings shown: as the controller there, PadNav)
            if (k is 'W' or 'V') { MouseMoved.Mouse = true; if (running == null && v.Busy == null) Wheel(k == 'W' ? 1 : -1); return; }
            if (k is '+' or '-' or 'Z' or 'z') { if (running == null && v.Busy == null) { KeysUsed(true); if (k is 'Z' or 'z') CtrlWheel(k == 'Z' ? 1 : -1); else CoverStep(k == '+' ? 1 : -1); } return; }   // (a test: Ctrl + / -, Ctrl + the wheel up / down)
            MouseMoved.Mouse = false;
            int b = k switch { 'U' => Pads.Up, 'D' => Pads.Down, 'L' => Pads.Left, 'R' => Pads.Right, 'A' => Pads.South, 'B' => Pads.East, 'X' => Pads.West, 'Y' => Pads.North, 'M' => Pads.Start, '[' => Pads.L1, ']' => Pads.R1, '3' => Pads.R3, 'P' => Pads.L3, 'S' => Pads.Back, '{' => PadL2, '}' => PadR2, _ => -1 };
            if (b >= 0 && JoinOpen) JoinPad(0, b);   // (as the first controller: LibraryJoin.cs)
            else if (b >= 0 && running == null && v.Busy == null) Press(b);
        };
        t.Start();
    }
    static string LeftRight => Lang.En ? "◀ ▶" : "▶ ◀";   // (the bar runs from the right in Arabic: left stays left on the screen)
    static bool Offscreen => App.Args.Contains("--offscreen");
    static double PadMsMax, PadMsSum, TickGapMax; static int Ticks;   // (the speed test: how long reading the controllers takes)
    static readonly bool NoPads = Environment.GetEnvironmentVariable("OASIS_LIB_NOPADS") == "1";

    // ---------------- a button
    public void Press(int b)
    {
        if (ScreenKeys.On is { } sk) { sk.Press(b); return; }   // (the keyboard on the screen)
        if (FilePick.On is { } fk) { fk.Press(b); return; }   // (a file or a folder chosen: FilePick.cs)
        if (SizePanel.On is { } sz) { sz.Press(b); return; }   // (bigger or smaller: SizePanel.cs)
        lastPress = DateTime.Now;   // (Settings made ahead only when nothing is pressed: LibrarySettings.cs)
        if (v.TipQuiet >= 0) { v.TipQuiet = -1; v.InvalidateVisual(); }   // (a key: the tips show again)
        if (TopCardPress(b)) return;   // (a card of the top bar is down: LibraryTopCard.cs)
        if (settingsTop && settingsShown) { if (b == Pads.Back) OpenSize(); else SettingsTopPress(b); return; }   // (up from Settings to the window's bar: LibrarySettings.cs)
        if (Environment.TickCount64 - ringAt < 100) { ringAt = -1000; if (b is Pads.Up or Pads.Down or Pads.Left or Pads.Right or Pads.South) { v.InvalidateVisual(); return; } }   // (after the mouse: LibraryMouse.cs MouseOrKeys)
        if (GameHeld) { HoldPress(b); return; }   // (a game waiting for the start's jobs: only ○ to let it go, LibraryJobs.cs)
        if (Starting || card.Asking) { StartingPress(b); return; }   // (still getting ready, or the update question: LibraryStarting.cs)
        if (FriendsPress(b)) return;   // (the friends' card: LibraryFriends.cs)
        if (WhoPress(b)) return;   // («مين يلعب؟» open: its players and buttons, LibraryWho.cs)
        if (CoverPress(b)) return;   // («الغلاف غلط؟» open: its buttons, LibraryCover.cs)
        if (PickPress(b)) { v.InvalidateVisual(); return; }   // («اختر لي لعبة» open: its buttons, LibraryPick.cs)
        if (b == Pads.Back) { OpenSize(); return; }   // (▣: bigger or smaller, on every screen of the games: LibraryQuick.cs)
        Dispatcher.UIThread.Post(() => { if (Away()) Kick(); });   // (the move starts on the next frame, not the next tick)
        if (!v.MenuOpen && StatePress(b)) { v.InvalidateVisual(); return; }   // (a state: its own buttons, LibraryStates.cs)
        if (v.Systems.Count == 0) { if (b == Pads.East) Close(); return; }
        bool rtl = !Lang.En;
        // left / right as seen on the screen: in Arabic the next one is on the left
        int Side(int btn) => btn == Pads.Right ? (rtl ? -1 : 1) : btn == Pads.Left ? (rtl ? 1 : -1) : 0;
        // the shoulders in a row across the screen: R1 goes right as seen, L1 left, like the arrows (in Arabic they went the other way:
        // R1 to the next one, which is on the left)
        int Across(int btn) => btn == Pads.R1 ? (rtl ? -1 : 1) : btn == Pads.L1 ? (rtl ? 1 : -1) : 0;
        var s = v.Systems[v.Sys];
        if (UpdatesPress(b)) return;   // (the updates' card is down: its buttons, LibraryUpdates.cs)
        if (v.MenuOpen) { MenuPress(b); v.InvalidateVisual(); return; }
        if (b == Pads.Start) { OpenMenu(); v.InvalidateVisual(); return; }
        if (b == Pads.L3 && v.Query != null && !v.InPage) { SearchKeys(); return; }   // (the search open: its words again)
        if (b == Pads.L3 && !v.InPage) { PickGame(); return; }   // («اختر لي لعبة»: LibraryPick.cs)
        if (b == Pads.R3 && !v.InPage) { NextLook(); TopCardGlance(); return; }   // (the next view at once, its card for a moment: LibraryViews.cs, LibraryTopCard.cs)
        if (b is PadL2 or PadR2) { if (v.InGames && !v.InPage && v.Query == null) CoverStep(b == PadR2 ? 1 : -1); return; }   // (the grid's covers' size; nothing elsewhere)
        if (!v.InGames) { if (!TopFromSystems(b) && !ShelvesPress(b, Side, Across)) SystemsPress(b, Side, Across); }   // (the strip and its games: Systems.cs; the shelves and the wheel: LibraryViews.cs)
        else if (v.InPage)
        {
            PagePress(b, Side, s);   // (GamePagePress.cs)
        }
        else
        {
            var list = v.List; int count = list.Count, g = v.Game, to = g;
            if (b is Pads.L1 or Pads.R1) { NextSystem(Across(b)); v.InvalidateVisual(); return; }   // (the shoulders: the next system's games, the chips on top)
            if (OwnPress(b, Side)) { v.InvalidateVisual(); return; }   // (the stage, the shelves, the wheel: LibraryGames.cs)
            if (GridPress(b)) { v.InvalidateVisual(); return; }   // (the grid: a row up or down, LibraryViews.cs)
            // Up / Down: to the chips and the top bar, or to the buttons under the row; there the arrows, ✕ and ○ are theirs (LibraryZones.cs)
            if (v.Query == null && (v.Area != LibraryView.Zone.Row ? b is not (Pads.West or Pads.North) : b is Pads.Up or Pads.Down)) { ZonePress(b, Side); v.InvalidateVisual(); return; }
            if (false)
            {
                // a list divided by device (favourites, multiplayer): the shoulders go to the next / the previous device's first game
                int dir = Across(b), i = g;
                if (dir > 0) { while (i < count && list[i].Group == list[g].Group) i++; if (i < count) to = i; }
                else
                {
                    while (i > 0 && list[i - 1].Group == list[g].Group) i--;   // (the start of this device; already there: the one before)
                    if (i == g && i > 0) { i--; while (i > 0 && list[i - 1].Group == list[i].Group) i--; }
                    to = i;
                }
            }
            else if (count > 0)
            {
                // a row: left and right one by one, the shoulders and up / down a screen at a time
                to = Math.Clamp(g + Side(b) + Across(b) * 7 + (b == Pads.Down ? 7 : b == Pads.Up ? -7 : 0), 0, count - 1);
                // past an end of a row that goes round: to its other end, with a press of its own (a held button stops at the end)
                if (Side(b) != 0)
                {
                    if (to == g && v.Look == "row" && v.RowRound && (DateTime.Now - rowSide).TotalSeconds > 0.15) to = (g + Side(b) + count) % count;
                    rowSide = DateTime.Now;
                }
            }
            if (to != g) { v.Game = to; v.GameSince = DateTime.Now; SetHelp(); }
            if (b == Pads.South && v.CurGame is { } game) Play(s, game);
            else if (b == Pads.West && v.CurGame != null) OpenPage();
            else if (b == Pads.North && v.CurGame is { } fg) Favorite(s, fg);
            else if (b == Pads.East)
            {
                if (v.Query != null) EndSearch(true);
                // (favourites / multiplayer only: ○ shows all the games again first, the same game chosen; the next ○ leaves them)
                else if (v.FavOnly || v.MultiOnly) { var keep = v.CurGame; v.FavOnly = v.MultiOnly = false; v.ListChanged(); var l = v.List; v.Game = keep != null && l.IndexOf(keep) is >= 0 and var at ? at : 0; v.GamePos = v.GameTarget(); DropFilterNote(); SetHelp(); }
                else if (v.SystemsLook) { v.InGames = false; SetHelp(); }
                // (the row and the grid have their systems in the strip on top, no screen of their own: ○ there does nothing. It opened the
                // stage's screen, as if the view had been changed)
            }
        }
        v.InvalidateVisual();
    }

    /// the list on screen is gone or empty: to the systems' screen in the views that have one, in the row and the grid the nearest system with games
    void LeaveList()
    {
        v.InPage = false; v.InGames = false; v.ListChanged();
        if (!v.SystemsLook)
        {
            int n = v.Systems.Count, to = -1;
            for (int d = 0; d < n && to < 0; d++) foreach (int i in new[] { v.Sys + d, v.Sys - d }) if (to < 0 && i >= 0 && i < n && !v.Systems[i].Tile && v.Systems[i].Games.Count > 0) to = i;
            if (to >= 0) { v.Sys = to; v.InGames = true; v.ListChanged(); v.GamePos = v.GameTarget(); }
        }
        SetHelp();
    }
    /// △: a favourite or not any more (saved in the system's gamelist.xml, where ES-DE keeps it too)
    void Favorite(LibSystem s, LibGame g)
    {
        var keep = g; LibData.SetFavorite(s, g, !g.Favorite);
        LibData.Favorites(v.Systems); v.ListChanged();   // (the favourites list follows: it may come, change or go)
        if (s == v.Found) { SetHelp(); return; }   // (the search's list stays as it is)
        if (v.Systems.IndexOf(s) is >= 0 and var si) v.Sys = si;
        else { v.Sys = Math.Clamp(v.Sys, 0, Math.Max(0, v.Systems.Count - 1)); LeaveList(); return; }   // (its last one taken off)
        if (v.FavOnly || s.Name == LibData.Fav) { v.ListChanged(); var l = v.List; v.Game = Math.Clamp(l.IndexOf(keep) is >= 0 and var at ? at : v.Game, 0, Math.Max(0, l.Count - 1)); if (l.Count == 0) v.InPage = false; }
        SetHelp();
    }

    // ---------------- the menu (☰): favourites only, multiplayer only, the order, the theme, switch player, Settings, exit
    enum M { Pick, Favs, Multi, Sort, Kid, Player, Settings, Close, UpdateNow, Window, Rescan, Look, Size, Covers, Theme, Language, Sound, Show, Friends }
    readonly List<M> menuItems = new();
    bool menuShow;   // the menu's second page, «الشكل والحجم»: the view, the sizes, the look, the language, the videos' sound
    void OpenMenu() { menuShow = false; v.MenuOpen = true; v.MenuSel = -1; FillMenu(); SetHelp(); }
    void CloseMenu() { v.MenuOpen = false; SetHelp(); }

    // ---------------- a new Oasis Play is asked about when Oasis Play opens (Setup/UpdateAsk.cs). One downloaded while playing, or put off
    // then, is a row at the top of the menu: the games close, it goes in, and they open again ("What's new" first).
    // OASIS_FAKE_UPDATE=<version>: the row without a download (tests; nothing starts)
    static string? StagedVer() { var f = Environment.GetEnvironmentVariable("OASIS_FAKE_UPDATE"); try { return !string.IsNullOrEmpty(f) ? f : Setup.SelfUpdate.Staged(); } catch { return null; } }
    void UpdateNow()
    {
        bool fake = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("OASIS_FAKE_UPDATE"));
        try
        {
            var more = new List<string>();
            if (v.CurSystem is { Tile: false } cs && cs != v.Found) more.AddRange(new[] { "--at", cs.Name });
            if (v.InGames && v.CurGame is { } cg && cg.File != "") more.AddRange(new[] { "--game-file", cg.File });
            if (OperatingSystem.IsWindows())
            {
                // StartGames.exe apply (SelfUpdate.StartApply): waits for this window to close, puts the new files in (seconds), and opens the
                // games again on the same system and game
                Ui.Log($"library: update now: StartGames.exe apply --reopen {string.Join(' ', more)}{(fake ? " (test: not started)" : "")}");
                if (!fake)
                {
                    AllowSetForegroundWindow(-1);   // (the games opened again come to the front)
                    if (!Setup.SelfUpdate.StartApply(true, more.ToArray())) { CloseMenu(); Notify(Lang.Tr("ما قدرت أركّب التحديث الحين. نجرّب الجاية اللي تفتح فيها Oasis Play.", "Couldn't put the update in now. It is tried the next time you open Oasis Play."), warn: true); return; }
                }
            }
            else
            {
                // a small helper waits for the games to close, then starts them again: the new version goes in first
                var psi = new ProcessStartInfo("/bin/sh") { UseShellExecute = false };
                foreach (var a in new[] { "-c", "p=$1; o=$2; shift 2; while kill -0 \"$p\" 2>/dev/null; do sleep 0.2; done; exec \"$o\" play --update \"$@\"", "sh", Environment.ProcessId.ToString(), Path.Combine(Paths.Root, "Tools", "oasis-play") }.Concat(more)) psi.ArgumentList.Add(a);
                Ui.Log($"library: update now: {psi.FileName} {string.Join(' ', psi.ArgumentList)}{(fake ? " (test: not started)" : "")}");
                if (!fake) { Process.Start(psi); Setup.SelfUpdate.ApplyStarted = true; }   // (not on the close too)
            }
        }
        catch (Exception e) { Ui.Log("library: update now: " + e.Message); CloseMenu(); return; }
        CloseMenu(); v.Busy = Lang.Tr("يحدّث Oasis Play …", "Updating Oasis Play …"); v.InvalidateVisual();
        Timing.Mark("update: games close for the apply");
        DispatcherTimer.RunOnce(Close, TimeSpan.FromMilliseconds(OperatingSystem.IsWindows() ? 150 : 700));
    }
    /// a downloaded version goes in by itself when the games close (Windows: StartGames.exe apply; Linux: Start.ApplyAfter; seconds, they stay closed). Only the
    /// desktop icon's games (--start), not a test's picture; nothing while "Update now" already started it
    void ApplyOnClose()
    {
        if (!StartMode || Setup.SelfUpdate.ApplyStarted || Setup.SaveJob.FullRunning || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("OASIS_FAKE_UPDATE"))) return;
        try { if (Setup.SelfUpdate.Staged() is { } nv) { Ui.Log($"library: closing: {nv} goes in now"); Timing.Mark("update: games closed, apply"); Setup.SelfUpdate.StartApply(false); } }
        catch (Exception e) { Ui.Log("library: apply on close: " + e.Message); }
    }
    void FillMenu()
    {
        // the same lines in the same places in every view and list: a line that does nothing here stays, greyed (it changed with the view,
        // and the chosen line moved under the player). The chosen line stays the same item when the menu is filled again
        M? was = v.MenuSel >= 0 && v.MenuSel < menuItems.Count ? menuItems[v.MenuSel] : null;
        menuItems.Clear(); v.Menu.Clear(); v.MenuOff.Clear(); v.MenuPins = 0; v.MenuTitle = menuShow ? Lang.Tr("الشكل والحجم", "Look and size") : "";
        void Add(M m, string text, bool on = true) { menuItems.Add(m); v.Menu.Add(text); v.MenuOff.Add(!on); }
        if (menuShow) { FillShow(Add); Chosen(); return; }
        if (StagedVer() is { } nv) Add(M.UpdateNow, Lang.Tr($"⬆  حدّث Oasis Play إلى {nv}", $"⬆  Update Oasis Play to {nv}"));   // (downloaded while playing, or "Go on without it" when it opened)
        Add(M.Pick, Lang.Tr("اختر لي لعبة", "Pick a game for me"), !v.NoGames);   // (one game from the open list, or from every game: LibraryPick.cs)
        Add(M.Favs, v.FavOnly ? Lang.Tr("★  كل الألعاب", "★  All games") : Lang.Tr("★  المفضلة بس", "★  Favourites only"), v.InGames && v.CurSystem?.Name != LibData.Fav);
        Add(M.Multi, v.MultiOnly ? Lang.Tr("كل الألعاب", "All games") : Lang.Tr("الألعاب الجماعية بس", "Multiplayer games only"), v.InGames && v.CurSystem?.Name != "multiplayer");
        Add(M.Sort, Lang.Tr("رتّب حسب: ", "Sort by: ") + Tr(LibraryView.SortNames[v.SortBy]), v.InGames);
        if (KidsAround()) Add(M.Kid, v.CurGame is { Kid: false } ? Lang.Tr("اسمح فيها للأطفال", "Let children play it") : Lang.Tr("اخفها عن الأطفال", "Hide it from children"), v.InGames && v.CurGame != null);
        if (FriendsMay) Add(M.Friends, v.FriendsDot ? Lang.Tr("الأصدقاء ●", "Friends ●") : Lang.Tr("الأصدقاء", "Friends"));   // (LibraryFriends.cs)
        if (PlayersOn()) Add(M.Player, Lang.Tr("بدّل اللاعب: ", "Switch player: ") + PlayerName());
        Add(M.Show, Lang.Tr("الشكل والحجم…", "Look and size…"));   // (the view, the sizes, the look, the language, the videos' sound: a page of their own; the menu had 14 lines)
        Add(M.Rescan, Lang.Tr("دوّر على ألعاب جديدة", "Look for new games"));   // (the list reads itself again after the start's jobs; this: at once)
        if (!LibData.KidsOnly) Add(M.Settings, Lang.Tr("الإعدادات", "Settings"));   // (a child's account: no Settings, like ES-DE's kid mode before)
        Add(M.Close, Lang.Tr("الخروج", "Exit"));
        v.MenuPins = LibData.KidsOnly ? 1 : 2; Chosen();
        void Chosen()
        {
            int at = was is { } w ? menuItems.IndexOf(w) : -1;
            v.MenuSel = MenuOn(at >= 0 ? at : Math.Clamp(v.MenuSel, 0, v.Menu.Count - 1), 1);
        }
    }
    void FillShow(Action<M, string, bool> add)
    {
        void Add(M m, string text, bool on = true) => add(m, text, on);
        Add(M.Look, Lang.Tr("طريقة العرض: ", "View: ") + LibraryView.LookName(v.Look));
        Add(M.Size, Lang.Tr("تكبير وتصغير: ", "Bigger or smaller: ") + SizePanel.Percent(Ds.NowPercent(Ds.TopPercent(ClientSize.Width, ClientSize.Height, v.Handheld))));   // (▣ / F3: the panel, LibraryQuick.cs)
        Add(M.Covers, Lang.Tr("حجم الأغلفة: ", "Cover size: ") + LibraryView.CoverName(v.CoverSize), v.Look == "grid" && v.InGames);   // (✕: the next size, round; the grid's only)
        if (Videos.Any(v.Systems)) Add(M.Sound, Lang.Tr("صوت الفيديوهات: ", "Videos' sound: ") + (Videos.Sound ? Lang.Tr("شغّال", "on") : Lang.Tr("مطفي", "off")), Videos.On);   // (only for someone who has videos)
        Add(M.Theme, v.Th.Id.EndsWith("-light") ? Lang.Tr("الوضع الداكن", "Dark look") : Lang.Tr("الوضع الفاتح", "Light look"));   // (as the logo's card, Ctrl+T)
        Add(M.Language, Lang.Tr("English", "العربية"));   // (in the other language's own words; Ctrl+L)
        if (!App.FromSteam) Add(M.Window, v.Windowed ? Lang.Tr("الشاشة الكاملة", "Full screen") : Lang.Tr("نافذة", "Window"));   // (the top bar's button with a controller; F11 on the keyboard)
    }
    /// from line i the first one that does something, going by step (round)
    int MenuOn(int i, int step)
    {
        for (int n = 0; n < v.Menu.Count; n++, i = ((i + step) % v.Menu.Count + v.Menu.Count) % v.Menu.Count) if (!v.MenuOff[i]) return i;
        return 0;
    }
    static string Tr(string arEn) { var p = arEn.Split('|'); return Lang.Tr(p[0], p[1]); }
    /// the "favourites only" notice goes as soon as all the games show again (it stayed over the systems' strip after ○ ○)
    string? filterNote;
    void DropFilterNote() { if (filterNote != null && v.StartNote == filterNote) NextNote(); filterNote = null; v.InvalidateVisual(); }
    /// a child's account on this PC, and a grown-up playing now: a game can be hidden from the children (LibData.SetKid)
    static bool KidsAround() { try { return !LibData.KidsOnly && Players.AccountsOn() && Players.HasChild(Players.Load().list); } catch { return false; } }
    static bool PlayersOn() { try { return Players.AccountsOn(); } catch { return false; } }   // (Windows too: the card is in this window now)
    static string PlayerName() { try { return Players.Active().name; } catch { return ""; } }
    void MenuPress(int b)
    {
        if (b == Pads.Down) v.MenuSel = MenuOn((v.MenuSel + 1) % v.Menu.Count, 1);
        else if (b == Pads.Up) v.MenuSel = MenuOn((v.MenuSel - 1 + v.Menu.Count) % v.Menu.Count, -1);
        else if (b == Pads.East && menuShow) { menuShow = false; FillMenu(); v.MenuSel = menuItems.IndexOf(M.Show); }   // (○ on the second page: back to the first)
        else if (b is Pads.East or Pads.Start) CloseMenu();
        else if (b == Pads.South)
        {
            if (v.MenuOff[v.MenuSel]) return;   // (a greyed line: nothing here)
            var keep = v.CurGame; var item = menuItems[v.MenuSel];
            switch (item)
            {
                case M.Pick: CloseMenu(); PickGame(); return;
                case M.Friends: CloseMenu(); ShowFriends(); return;
                case M.Show: menuShow = true; v.MenuSel = -1; FillMenu(); SetHelp(); return;
                case M.Favs: v.FavOnly = !v.FavOnly; break;
                case M.Multi: v.MultiOnly = !v.MultiOnly; break;
                case M.Player: v.MenuOpen = false; SetHelp(); Open(new LibSystem { Name = "players" }); return;
                case M.Sort: v.SortBy = (v.SortBy + 1) % LibraryView.SortNames.Length; break;
                case M.Kid: if (v.CurSystem is { } ks && v.CurGame is { } kg) LibData.SetKid(ks, kg, !kg.Kid); v.MenuOpen = true; FillMenu(); SetHelp(); return;
                case M.Settings: v.MenuOpen = false; SetHelp(); Open(new LibSystem { Name = "settings" }); return;
                case M.Close: Close(); return;
                case M.UpdateNow: UpdateNow(); return;
                case M.Window: CloseMenu(); ToggleWindow(); return;
                case M.Look: NextLook(); v.MenuOpen = true; FillMenu(); SetHelp(); return;
                case M.Covers: CoverStep(v.CoverSize >= LibraryView.CoverWidths.Length - 1 ? -v.CoverSize : 1); v.MenuOpen = true; FillMenu(); SetHelp(); return;
                case M.Size: OpenSize(); return;
                case M.Rescan: CloseMenu(); Rescan(); return;
                case M.Theme: SwitchLook(); FillMenu(); return;
                case M.Sound: SwitchSound(); return;
                case M.Language: SwitchLanguage(); FillMenu(); return;
            }
            // the same game stays chosen when the list changes (or the first one when it is not in it any more)
            v.ListChanged(); var l = v.List; v.Game = keep != null && l.IndexOf(keep) is >= 0 and var at ? at : 0; v.GamePos = v.GameTarget(); v.InPage = false;
            FillMenu();
            // favourites / multiplayer only: the menu closes on the games it leaves, and a notice says what is shown and how back. (It
            // stayed open over the games: ○ to close it and ○ again, or one press read twice, left the games for the systems' screen,
            // «الكل» chosen there: "it took me out of my games")
            if (item is M.Favs or M.Multi)
            {
                CloseMenu(); DropFilterNote();
                if (item == M.Favs ? v.FavOnly : v.MultiOnly)
                {
                    filterNote = item == M.Favs ? Lang.Tr($"المفضلة بس: {LibData.Count(l.Count)}. ○ يرجّعك لكل الألعاب", $"Favourites only: {LibData.Count(l.Count)}. ○ shows all the games again")
                        : Lang.Tr($"الألعاب الجماعية بس: {LibData.Count(l.Count)}. ○ يرجّعك لكل الألعاب", $"Multiplayer only: {LibData.Count(l.Count)}. ○ shows all the games again");
                    Notify(filterNote, ms: 4000);
                }
            }
        }
    }

    /// L1 / R1 on the games: the system before / after (the chips on top), its games at once; the tiles (Settings, exit) are skipped
    void NextSystem(int dir, bool round = true)
    {
        if (dir == 0) return; if (v.Query != null) { EndSearch(); return; }
        int n = v.Systems.Count, i = v.Sys;
        for (int k = 0; k < n; k++) { i += dir; if (!round && (i < 0 || i >= n)) return; i = (i % n + n) % n; if (!v.Systems[i].Tile && v.Systems[i].Name != "bench") break; }
        if (i == v.Sys || v.Systems[i].Tile) return;
        v.Sys = i; v.ListChanged(); v.InGames = true; v.InPage = false; v.GameSince = DateTime.Now; v.GamePos = v.GameTarget(); SetHelp();
    }
    void Open(LibSystem s)
    {
        if (s.Name == "exit") { Close(); return; }
        if (s.Name == "settings") { RowAgain(); OpenSettings(); return; }   // (LibrarySettings.cs)
        if (s.Name == "players") { ShowWho(); return; }   // («مين يلعب؟»: a card in this window, LibraryWho.cs)
        v.Area = LibraryView.Zone.Row; v.InGames = true; v.InPage = false; v.SysZone = 0; v.GameSince = DateTime.Now; v.GamePos = v.GameTarget(); SetHelp();
    }
    /// everything read again after Settings or another player: the systems, the games, the theme, the language; the same system stays chosen
    void Reload()
    {
        var name = v.CurSystem?.Name; var keep = v.CurGame?.Rel;
        Lang.Reread();   // (Settings may have changed it)
        var (list, ms) = LibData.Load(); loadMs = ms; v.Systems = list; v.Th = Library.Theme.Load(ThemeId());
        v.Query = null; v.Found = null; v.UpdateWaiting = StagedVer() != null; v.EmuWaiting = EmuWaiting();
        v.Sys = Math.Max(0, list.FindIndex(x => x.Name == name)); v.ListChanged();
        if (v.InGames) { var l = v.List; v.Game = Math.Max(0, l.FindIndex(g => g.Rel == keep)); if (l.Count == 0) LeaveList(); }
        v.SysPos = v.Sys; v.GamePos = v.GameTarget(); SetHelp();
        Ui.Log($"library: read again, {list.Count} systems in {ms} ms");
    }

    /// a game: its system's command from es_systems.xml, %ROM% and the other names filled in
    /// friend: with a friend outside the home (LibraryFriends.cs)
    void Play(LibSystem s, LibGame g, FriendWant? friend = null)
    {
        if (friend != null && Friends.State == "in") friend.Me = Friends.Name;
        if (s.Name == "bench") return; LibData.Smaller(g);
        // (another game while a friend has not answered yet, the side look: that invite is called off, or theirs would start over this one)
        if (scr is { Started: false } wm) { string wn = wm.Shown; ScreenCancel(); Notify(Lang.Tr($"انلغت دعوتك لـ {wn}، لأنك بدأت لعبة ثانية.", $"Your invite to {wn} is called off, as you started another game."), ms: 6000); }
        WaitToPlay(s, g, r => PlayNow(s, g, r, friend));   // (its own saves first, its emulator while a new version goes in, "Who are you?": LibraryJobs.cs)
    }
    /// the next start goes from the beginning, no question (the card of a spot that did not open: GameFailed)
    bool fromStart;
    void PlayNow(LibSystem s, LibGame g, GameRun r, FriendWant? friend = null)
    {
        bool anew = fromStart; fromStart = false;
        var home = v.Found ?? v.CurSystem;   // (the list the game was started from: the player comes back to it, BackTo)
        s = g.From ?? s;   // (a game of the favourites list starts with its own system)
        var cmd = s.Command.Replace("%ESPATH%", Path.Combine(Paths.Root, "ES-DE")).Replace("%ROMPATH%", Paths.Games);
        var parts = Split(cmd); if (parts.Count == 0) { Ui.Log($"library: {s.Name} has no command"); GameDone(r); return; }
        var args = parts.Skip(1).Select(a => a.Replace("%ROM%", g.File).Replace("%ROMRAW%", g.File).Replace("%BASENAME%", Path.GetFileNameWithoutExtension(g.File))).ToList();
        // (a test: a hidden wait of that many seconds instead of the game, OASIS_PLAY_FAKE)
        if (int.TryParse(Environment.GetEnvironmentVariable("OASIS_PLAY_FAKE"), out var fakeSec)) { parts = new() { "powershell.exe" }; args = new() { "-NoProfile", "-WindowStyle", "Hidden", "-Command", $"Start-Sleep -Seconds {fakeSec}" }; }
        var started = DateTime.Now;
        Action after = () =>
        {
            GameDone(r); Timing.Mark("game: ended"); FriendsBack();
            if (!g.Name.StartsWith("━━") && Ran(started))   // (not a title row of the multiplayer list, nor a game that did not run)
            {
                LibData.Played(s, g, started); LibData.Recents(v.Systems); BackTo(home, g);
            }
            // "Switch player" in the game's menu: then the new player's favourites and last played (accounts on)
            if (Failed(started) is { } em && v.CurSystem is { } fs) GameFailed(g.From ?? fs, g, em.Split('|')[0], em.EndsWith("|spot"));
            try { var to = Players.ListsWanted(); if (Players.ListsOwner() != to) { Players.SwapLists(to); Reload(); } } catch (Exception e) { Ui.Log("library: lists: " + e.Message); }
        };
        // Windows: the game started here, in C# (WinLaunch.cs), not through GameLauncher.exe and Launch.ps1 (OASIS_LAUNCH_PS=1: the old way)
        if (fakeSec == 0 && WinGame.For(parts[0], args) is { } wg) { wg.Friend = friend; wg.FromStart = anew; PlayHere(g, r, wg, after); FriendsPlaying(s, g); return; }
        friendTalk = OperatingSystem.IsWindows() ? null : FriendTalk.Make(friend); talkReady = friend?.Ready;
        Environment.SetEnvironmentVariable("OASIS_FROM_START", anew ? "1" : null);   // (the game's own process reads it: Launcher.Continue)
        Run(Lang.Tr($"جاري تشغيل {g.Name}...", $"Starting {g.Name}..."), (parts[0], args), after);
        Environment.SetEnvironmentVariable("OASIS_FROM_START", null);
        if (running != null) FriendsPlaying(s, g);
        if (running == null) GameDone(r);   // (it did not start)
        else Timing.Mark($"game: launcher started ({(DateTime.Now - r.Picked).TotalMilliseconds:0} ms after the pick)");
    }
    /// after a game: the same list it was started from («الكل», the favourites, a search, its own system...), the ring on the game just
    /// played (its place may have moved: last played first, a new «آخر ما لعبت» chip before it), in every view and on its page
    void BackTo(LibSystem? home, LibGame g)
    {
        if (v.Found == null && home != null)
        {
            int at = v.Systems.IndexOf(home); if (at < 0) at = v.Systems.FindIndex(x => x.Name == home.Name);
            if (at < 0 && g.From != null) at = v.Systems.IndexOf(g.From);
            if (at >= 0 && at != v.Sys) { v.Sys = at; v.SysPos = at; }
        }
        v.ListChanged(); var l = v.List; int gi = l.IndexOf(g);
        if (gi < 0) gi = l.FindIndex(x => x.Rel == g.Rel && x.From == g.From);
        v.Game = gi >= 0 ? gi : Math.Clamp(v.Game, 0, Math.Max(0, l.Count - 1)); v.GamePos = v.GameTarget();
        if (l.Count == 0) v.InPage = false;
        Ui.Log($"library: back from the game in {v.CurSystem?.Name}, game {v.Game} of {l.Count} ({(gi >= 0 ? "the same game" : "not in the list")})");
    }
    /// a game started by WinLaunch.cs: its questions over the browser, then the emulator; the controller is the game's meanwhile
    /// (running = this program until the emulator starts: the browser ignores the controller and keys as while a game runs)
    void PlayHere(LibGame g, GameRun r, WinGame wg, Action after)
    {
        wg.Picked = r.Picked; wg.AskPlayersHere = ShowJoin;   // («مين يلعب؟» in this window: LibraryJoin.cs)
        Topmost = false;   // (the questions and the game must come over the browser)
        if (OperatingSystem.IsWindows()) AllowSetForegroundWindow(-1);
        running = Process.GetCurrentProcess(); v.Busy = Lang.Tr($"جاري تشغيل {g.Name}...", $"Starting {g.Name}..."); v.InvalidateVisual();
        Timing.Mark($"game: launcher started ({(DateTime.Now - r.Picked).TotalMilliseconds:0} ms after the pick, in the games window)");
        wg.Started = p =>
        {
            if (p != null) { running = p; RestSoon(p); }
            DispatcherTimer.RunOnce(() => { if (running != null) { v.Busy = null; v.InvalidateVisual(); } }, TimeSpan.FromSeconds(p != null ? 6 : 0));   // (no words over the game)
        };
        wg.Ended = () => Dispatcher.UIThread.Post(() =>
        {
            running = null; v.Busy = null; InAppWarm();
            try { after(); } catch (Exception e) { Ui.Log("library: after: " + e.Message); }
            if (wg.FailedFast && v.CurSystem is { } cs) GameFailed(g.From ?? cs, g, wg.EmuName, wg.SpotFailed);   // (the emulator stopped with an error at once: say so, LibraryStates.cs)
            Pads.Poll(); Front(); v.Focus(); v.InvalidateVisual();
        });
        wg.Start();
    }
    /// the game really ran: the launcher writes Tools/last-run.txt (how many seconds it was up) when the game closes. Nothing new there
    /// (the version picker closed, a missing BIOS...) or a few seconds (the emulator failed at once): not played
    static bool Ran(DateTime started)
    {
        var f = Path.Combine(Paths.Root, "Tools", "last-run.txt");
        try { return System.IO.File.Exists(f) && System.IO.File.GetLastWriteTime(f) >= started && int.TryParse(System.IO.File.ReadAllText(f).Trim(), out var s) && s >= 10; }
        catch { return false; }
    }
    /// Linux: the emulator that closed by itself as soon as this game started (Launcher.NoteFail), else null. Windows: WinGame.FailedFast
    static string? Failed(DateTime started)
    {
        var f = Path.Combine(Paths.Root, "Tools", "last-fail.txt");
        try { return OperatingSystem.IsLinux() && System.IO.File.Exists(f) && System.IO.File.GetLastWriteTime(f) >= started ? System.IO.File.ReadAllText(f).Trim() : null; } catch { return null; }
    }
    /// a command line into its parts ("quoted parts" kept whole)
    static List<string> Split(string s)
    {
        var l = new List<string>(); var cur = new System.Text.StringBuilder(); bool q = false, any = false;
        foreach (var c in s)
        {
            if (c == '"') { q = !q; any = true; continue; }
            if (char.IsWhiteSpace(c) && !q) { if (any || cur.Length > 0) l.Add(cur.ToString()); cur.Clear(); any = false; continue; }
            cur.Append(c);
        }
        if (any || cur.Length > 0) l.Add(cur.ToString());
        return l;
    }
    /// to the front. Windows lets a program come to the front only if it was started by the one in front (the desktop, Steam...):
    /// otherwise the full-screen browser stays under the taskbar. Then it is kept on top until it is in front (clicked, or the
    /// system lets it), and normal again as soon as it is
    /// (Windows' own front window decides: Avalonia says "active" even when Windows refused)
    void Front()
    {
        if (Offscreen) return;
        Activate();
        if (OperatingSystem.IsWindows())
            DispatcherTimer.RunOnce(() => { if (running == null && !InFront) { Ui.Log("library: not let to the front: on top until it is"); Topmost = true; } }, TimeSpan.FromMilliseconds(400));
    }
    bool InFront => !OperatingSystem.IsWindows() || (TryGetPlatformHandle()?.Handle is { } h && h != 0 && GetForegroundWindow() == h);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnableWindow(nint h, bool on);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint GetWindowLongPtr(nint h, int i);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint SetWindowLongPtr(nint h, int i, nint v);
    /// starts it, says so over the screen, waits for it to close, then back to the browser (the controller is ignored meanwhile)
    void Run(string say, (string file, List<string> args)? what, Action? after = null)
    {
        if (what is not { } w) return;   // (nothing to start: every caller has a command now; the old «coming in the next phase» line is gone)
        try
        {
            var psi = new ProcessStartInfo(w.file) { UseShellExecute = false }; foreach (var a in w.args) psi.ArgumentList.Add(a);
            if (friendTalk != null) psi.Environment[FriendTalk.Env] = friendTalk;
            if (Players.Guest is { } visitor) psi.Environment["OASIS_GUEST"] = visitor; else psi.Environment.Remove("OASIS_GUEST");
            if (Displays.Of(this) is { } dsp) psi.Environment["OASIS_SCREEN"] = dsp.Id;   // (its questions and the game's menu on this screen too)
            Ui.Log($"library: start {w.file} {string.Join(' ', w.args)}");
            Topmost = false;   // (what starts must come over the browser)
            if (OperatingSystem.IsWindows()) AllowSetForegroundWindow(-1);   // (the browser is in front: it lets the launcher's windows, "Which version?" and the game, come to the front and get the keys)
            running = Process.Start(psi); v.Busy = say; v.InvalidateVisual();
            if (running is { } p) { Watch(p, after); RestSoon(p); }
            DispatcherTimer.RunOnce(() => { if (running != null) { v.Busy = null; v.InvalidateVisual(); } }, TimeSpan.FromSeconds(6));   // (the game is up by then: no words over the browser behind it)
        }
        catch (Exception e) { Ui.Log("library: start failed: " + e.Message); running = null; v.Busy = null; }
    }

    /// a game is up over the browser: ten seconds in (its own start is over) the browser gives its memory back, the game may need it.
    /// What its own screen shows stays, so it is there at once when the game closes; Settings are made ahead again then (InAppWarm)
    void RestSoon(Process p) => DispatcherTimer.RunOnce(() =>
    {
        if (running != p || settingsShown) return;
        try { if (p.HasExited) return; } catch { }
        if (!sSeen) DropSettings(); Images.OnlyShown(); v.CardTidy = true; v.InvalidateVisual();
        DispatcherTimer.RunOnce(() => { if (running == p) Mem.Tidy(false); }, TimeSpan.FromSeconds(4));   // (pictures are let go 3 seconds after they go: a frame being drawn may hold one)
    }, TimeSpan.FromSeconds(10));
    /// a test (--press J): something that runs for 25 seconds (OASIS_FAKE_GAME: another count) with no window, in a game's place
    void FakeGame()
    {
        int s = int.TryParse(Environment.GetEnvironmentVariable("OASIS_FAKE_GAME"), out var n) ? n : 25;
        var psi = OperatingSystem.IsWindows() ? new ProcessStartInfo("ping", $"-n {s + 1} 127.0.0.1") : new ProcessStartInfo("sleep", $"{s}"); psi.CreateNoWindow = true; psi.UseShellExecute = false; psi.RedirectStandardOutput = true;
        running = Process.Start(psi)!; Watch(running, null); RestSoon(running);
    }

    /// waits for it to close (the controller is ignored meanwhile), then back to the browser and after
    void Watch(Process p, Action? after)
    {
        _ = Task.Run(() => { try { p.WaitForExit(); } catch { } Dispatcher.UIThread.Post(() => { running = null; v.Busy = null; InAppWarm(); try { after?.Invoke(); } catch (Exception e) { Ui.Log("library: after: " + e.Message); } Pads.Poll(); Front(); v.Focus(); v.InvalidateVisual(); }); });
    }

    void SetHelp()
    {
        // (the buttons' pictures: of the controller in use now, also one that was connected after the start)
        if (Arg("--prompts") is { Length: > 0 } ps) Prompts.Set = ps; else if (!NoPads && Pads.List.Count > 0) Prompts.Set = Pads.PromptSet(Pads.LeaderPad());
        var fav = v.CurGame is { Favorite: true } ? Lang.Tr("شيلها من المفضلة", "Unfavourite") : Lang.Tr("المفضلة", "Favourite");
        v.Help = TopCardOpen ? new() { (v.TopCard == "view" ? LeftRight : "▲ ▼", Lang.Tr("تنقّل", "Move")), ("✕", Lang.Tr("اختر", "Select")), ("○", Lang.Tr("رجوع", "Back")) }
            : !v.MenuOpen && v.StateHelp() is { } sh ? sh   // (a state: only what works now, LibraryStates.cs)
            : v.MenuOpen ? new() { ("✕", Lang.Tr("اختر", "Select")), ("○", Lang.Tr("رجوع", "Back")) }
            : !v.InGames && v.SysZone == 1 ? new() { ("✕", Lang.Tr("افتح", "Open")), ("○", Lang.Tr("رجوع", "Back")) }
            : !v.InGames ? new() { ("✕", Lang.Tr("افتح", "Open")), (Lang.En ? "L1 R1" : "R1 L1", Lang.Tr("الأجهزة", "Systems")), ("R3", Lang.Tr("الشكل", "View")), ("☰", Lang.Tr("القائمة", "Menu")) }
            : v.InPage && v.View != PageView.Manual ? PageHelp(fav)
            : v.InPage && v.View == PageView.Manual ? new() { (LeftRight, Lang.Tr("الصفحة", "Page")), ("✕", v.Zoomed ? Lang.Tr("الصفحة كاملة", "Whole page") : Lang.Tr("تكبير", "Zoom in")), ("○", Lang.Tr("رجوع", "Back")), ("", v.Pages.Count > 0 ? $"\u2066{v.PageNo + 1} / {v.Pages.Count}\u2069" : "") }
            : v.Area != LibraryView.Zone.Row && v.Query == null ? ZoneHelp()
            : v.Query != null && v.List.Count == 0 ? new() { ("L3", Lang.Tr("الكيبورد", "Keyboard")), ("○", Lang.Tr("اقفل البحث", "Close the search")) }   // (nothing found: nothing to play)
            : v.Query != null ? new() { ("✕", Lang.Tr("العب", "Play")), ("□", Lang.Tr("إعدادات اللعبة", "Game settings")), ("△", fav), ("L3", Lang.Tr("الكيبورد", "Keyboard")), ("○", Lang.Tr("اقفل البحث", "Close the search")) }
            // the row, as the mockup: L1 on the left, R1 on the right as on the controller (an Arabic bar is laid from the right: R1 first)
            : v.KeyMode ? new() { ("✕", Lang.Tr("العب", "Play")), ("□", Lang.Tr("إعدادات اللعبة", "Game settings")), (Lang.En ? "L1 R1" : "R1 L1", Lang.Tr("الأجهزة", "Systems")), ("R3", Lang.Tr("الشكل", "View")), ("☰", Lang.Tr("القائمة", "Menu")) }   // (the menu, not F11: the window has its own button on top, and the menu had only the right button)
            : new() { ("✕", Lang.Tr("العب", "Play")), ("□", Lang.Tr("إعدادات اللعبة", "Game settings")), (Lang.En ? "L1 R1" : "R1 L1", Lang.Tr("الأجهزة", "Systems")), ("R3", Lang.Tr("الشكل", "View")), ("☰", Lang.Tr("القائمة", "Menu")) };
        bool rowBar = !TopCardOpen && (v.InGames || v.SysZone == 0) && !v.InPage && !v.MenuOpen && v.Query == null;
        if (LibraryView.MouseMode && !v.InGames && v.Look == "shelves" && !v.MenuOpen && !TopCardOpen) v.Help.RemoveAll(h => h.button == "✕");   // (the mouse: a tile is opened by a click on it, none is the chosen one)
        // a way back in sight: to all the systems (the views that have their screen), or from the favourites / multiplayer only to all the games
        if (rowBar && v.InGames && v.Area == LibraryView.Zone.Row && v.StateHelp() == null && (v.SystemsLook || v.FavOnly || v.MultiOnly) && v.Help.FindIndex(h => h.button == "□") is >= 0 and var sq)
            v.Help.Insert(sq + 1, ("○", v.FavOnly || v.MultiOnly ? Lang.Tr("كل الألعاب", "All games") : Lang.Tr("رجوع", "Back")));
        // the grid: its covers' size after the view (L2 / R2; Ctrl - / + on the keyboard); the bar leaves it out when it has no room for it
        // (LibraryView.HelpBar: measured there. It was never shown under 1400 wide: a TV with the desktop's scale at 150% or more)
        if (rowBar && v.InGames && v.Look == "grid" && v.Area == LibraryView.Zone.Row && v.StateHelp() == null && v.Help.FindIndex(h => h.button == "R3") is >= 0 and var r3)
            v.Help.Insert(r3 + 1, (Lang.En ? "L2 R2" : "R2 L2", Lang.Tr("حجم الأغلفة", "Cover size")));
        // the size of everything, on every bar of the games that has the view (left out too when there is no room)
        if (rowBar && v.StateHelp() == null && v.Help.FindIndex(h => h.button is "R3") is >= 0 and var rs) v.Help.Insert(rs + 1, ("▣", Lang.Tr("تكبير", "Size")));
        if (!v.KeyMode) return;
        // the keyboard or the mouse: the keys instead of the controller's buttons (each one a button for the mouse too), and Exit at the end
        // (two keys read left to right on the screen in both languages: the bar is laid from the right in Arabic)
        string Key(string b) => b switch
        {
            "✕" => "[Enter]", "○" => "[Esc]", "□" => "[Space]", "△" => "[F]", "☰" => "[M]",
            "◀ ▶" or "▶ ◀" => Lang.En ? "[←] [→]" : "[→] [←]", "L1 R1" or "R1 L1" => Lang.En ? "[Q] [E]" : "[E] [Q]", "L2 R2" or "R2 L2" => Lang.En ? "[Ctrl] [−] [+]" : "[+] [−] [Ctrl]", "▲" => "[↑]", "▼" => "[↓]", "▲ ▼" => "[↑] [↓]", "R3" => "[V]", "▣" => "[F3]", _ => b,
        };
        v.Help = v.Help.Where(h => h.button != "L3").Select(h => (Key(h.button), h.what)).ToList();   // (L3: the keyboard on the screen, for the controller)
        if (!v.MenuOpen && !rowBar) v.Help.Add(("[Alt+F4]", Lang.Tr("خروج", "Exit")));
    }

    /// the game's page: what the buttons do where the arrows are now (Play, Favourite, the tabs or the tab's rows: GamePagePress.cs)
    List<(string button, string what)> PageHelp(string fav)
    {
        var tabs = v.Tabs(); var l = new List<(string, string)>(); string shoulders = Lang.En ? "L1 R1" : "R1 L1";
        string tabWord = v.TabNow switch { PageView.Cheats => Lang.Tr("الأكواد", "Cheats"), PageView.Mods => Lang.Tr("المودات", "Mods"), PageView.Manual => Lang.Tr("الدليل", "Manual"), _ => Lang.Tr("إعدادات اللعبة", "Game settings") };
        string shot = v.ShotVideo ? Lang.Tr("كبّر الفيديو", "Bigger video") : Lang.Tr("كبّر الصورة", "Bigger picture");
        if (v.ShotBig)
        {
            l.Add(("✕", v.ShotSel == 1 ? Lang.Tr("غيّر الفيديو", "Change the video") : v.ShotSel == 2 ? Lang.Tr("شيل الفيديو", "Take it away") : Lang.Tr("صغّره", "Make it small")));
            if (v.ShotVideo && v.ShotSel == 0) l.Add(("▼", Lang.Tr("غيّره أو شيله", "Change it or take it away"))); else if (v.ShotSel > 0) l.Add(("▲", Lang.Tr("الفيديو", "The video")));
            l.Add(("○", Lang.Tr("رجوع", "Back"))); return l;
        }
        switch (v.PageFocus)
        {
            case LibraryView.FocusShot:
                l.Add(("✕", shot)); l.Add(("▼", Lang.Tr("العب", "Play"))); if (tabs.Count > 0) l.Add((Lang.En ? "◀" : "▶", tabWord)); break;
            case LibraryView.FocusPlay:
                l.Add(("✕", Lang.Tr("العب", "Play")));
                if (tabs.Count > 0) l.Add(("▼", tabWord));
                if (tabs.Count > 1) l.Add((shoulders, Lang.Tr("الأقسام", "Tabs")));
                l.Add(("△", fav)); break;
            case LibraryView.FocusCover:
                l.Add(("✕", Lang.Tr("دوّر على صورها من جديد", "Look for its pictures again"))); l.Add(("▼", fav)); if (v.FilmOn) l.Add((LeftRight, Lang.Tr("فيديو اللعبة", "The game's video"))); else if (tabs.Count > 0) l.Add((LeftRight, tabWord));
                break;
            case LibraryView.FocusVideo:
                l.Add(("✕", Lang.Tr("فيديو اللعبة", "The game's video"))); l.Add(("▼", fav));
                break;
            case LibraryView.FocusFriend:
                l.Add(("✕", Lang.Tr("العب مع صاحبك", "Play with a friend"))); l.Add((Lang.En ? "▶" : "◀", fav)); l.Add(("▼", Lang.Tr("العب", "Play"))); break;
            case LibraryView.FocusFav:
                l.Add(("✕", fav)); if (v.FriendOn) l.Add((Lang.En ? "◀" : "▶", Lang.Tr("العب مع صاحبك", "Play with a friend"))); l.Add(("▼", Lang.Tr("العب", "Play"))); l.Add(("▲", Lang.Tr("الغلاف غلط؟", "Wrong cover?")));
                if (tabs.Count > 0) l.Add((LeftRight, tabWord));
                break;
            case LibraryView.FocusTabs:
                if (tabs.Count > 1) l.Add((LeftRight, Lang.Tr("الأقسام", "Tabs")));
                l.Add(("▼", tabWord)); if (v.ShotAt != null && tabs.IndexOf(v.TabNow) == tabs.Count - 1) l.Add((Lang.En ? "▶" : "◀", shot)); break;
            default:
                if (v.TabNow == PageView.Manual) l.Add(("✕", Lang.Tr("افتح", "Open")));
                else if (LibraryView.IsMods(v.TabNow))
                {
                    var sm = v.ModList is { } ml && v.OptSel < ml.Count ? ml[v.OptSel] : null; bool pk = sm?.Source is "cemu" or "own" or "rpcs3" or "tex";
                    if (v.ModSide) { l.Add((LeftRight, Lang.Tr("غيّر", "Change"))); l.Add(("✕", Lang.Tr("التالي", "Next"))); }
                    else if (sm?.Source == "add") l.Add(("✕", Lang.Tr("اختر ملف", "Pick a file")));
                    else if (sm?.Source == "filter") l.Add((LeftRight, Lang.Tr("النوع", "Type")));
                    else if (sm != null)
                    {
                        l.Add(("✕", sm.Installed ? (pk ? Lang.Tr("طفّه", "Off") : Lang.Tr("شيله", "Take out")) : (pk ? Lang.Tr("شغّله", "On") : Lang.Tr("ثبّته", "Install"))));
                        if (sm.Opts.Count > 0 && sm.Installed) l.Add((Lang.En ? "▶" : "◀", Lang.Tr("خياراته", "Its choices")));
                    }
                }
                else
                {
                    bool sw = v.TabNow == PageView.Cheats && v.Info?.Cheats is { } cl && v.OptSel < cl.items.Count && cl.items[v.OptSel].opts.Count == 2;
                    l.Add((LeftRight, Lang.Tr("غيّر", "Change"))); l.Add(("✕", sw ? Lang.Tr("شغّله أو طفّه", "On or off") : Lang.Tr("التالي", "Next")));
                }
                l.Add(("▲ ▼", Lang.Tr("تنقّل", "Move")));
                if (tabs.Count > 1) l.Add((shoulders, Lang.Tr("الأقسام", "Tabs")));
                if (v.TabNow == PageView.Settings) l.Add(("□", Lang.Tr("رجّعها مثل الإعدادات", "All to default")));
                else if (v.TabNow == PageView.Cheats) l.Add(("□", Lang.Tr("وقّف الكل", "All off")));
                break;
        }
        l.Add(("○", Lang.Tr("رجوع", "Back")));
        return l;
    }

    // ================= the speed test (library --bench N): numbers for the report
    static class Bench
    {
        public static bool On;
        public static void Run(LibraryWindow w, LibraryView v, long loadMs)
        {
            On = true;
            var start = Process.GetCurrentProcess().StartTime; double firstMs = (DateTime.Now - start).TotalMilliseconds;
            var res = new JsonObject { ["games"] = v.Systems[0].Games.Count, ["systems"] = v.Systems.Count - 1, ["loadMs"] = loadMs, ["openMs"] = Math.Round(firstMs), ["os"] = Environment.OSVersion.ToString(), ["cpus"] = Environment.ProcessorCount };
            var steps = new List<(string name, string layout, int btn, int times, int everyMs)>
            {
                ("systems-first", "systems", Lang.En ? Pads.Right : Pads.Left, 24, 280),   // the row of systems, one at a time, the first time round
                ("systems-again", "systems", Lang.En ? Pads.Right : Pads.Left, 24, 280),
                ("games-next", "games", Lang.En ? Pads.Right : Pads.Left, 20, 450),    // one game at a time: its picture comes each time
                ("games-scroll", "games", Lang.En ? Pads.Right : Pads.Left, 400, 16),  // held, as fast as a frame
                ("games-pages", "games", Pads.R1, 60, 60),
            };
            var frames = new List<double>(); var sw = Stopwatch.StartNew(); double lastFrame = 0;
            int stepI = -1, done = 0; DispatcherTimer? t = null;
            void NextStep()
            {
                if (stepI >= 0)
                {
                    var f = frames.OrderBy(x => x).ToList();
                    res[steps[stepI].name] = new JsonObject
                    {
                        ["frames"] = f.Count, ["avgMs"] = f.Count > 0 ? Math.Round(f.Average(), 1) : 0, ["p95Ms"] = f.Count > 0 ? Math.Round(f[(int)(f.Count * 0.95)], 1) : 0,
                        ["maxMs"] = f.Count > 0 ? Math.Round(f[^1], 1) : 0, ["over12ms"] = f.Count(x => x > 12.5), ["over33ms"] = f.Count(x => x > 33.4), ["picturesMissing"] = v.Missing, ["renderMaxMs"] = Math.Round(v.RenderMsMax, 1),
                        ["padMsMax"] = Math.Round(PadMsMax, 1), ["padMsAvg"] = Ticks > 0 ? Math.Round(PadMsSum / Ticks, 2) : 0, ["ticks"] = Ticks, ["tickGapMaxMs"] = Math.Round(TickGapMax, 1),
                    };
                }
                stepI++; frames.Clear(); v.RenderMsMax = 0; v.Missing = 0; done = 0; PadMsMax = PadMsSum = 0; Ticks = 0; TickGapMax = 0;
                if (stepI >= steps.Count) { Finish(); return; }
                v.InGames = steps[stepI].layout != "systems";
                if (v.InGames) { v.Sys = 0; v.SysPos = 0; v.Game = 0; v.GamePos = 0; }
                v.InvalidateVisual();
                t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(steps[stepI].everyMs) };
                t.Tick += (_, _) => { if (done++ >= steps[stepI].times) { t!.Stop(); DispatcherTimer.RunOnce(NextStep, TimeSpan.FromMilliseconds(800)); return; } w.Press(steps[stepI].btn); };
                t.Start();
            }
            // every frame drawn: the time since the one before
            int seen = 0;
            void Frame(TimeSpan _)
            {
                if (!On) return;
                if (v.Frames != seen) { double now = sw.Elapsed.TotalMilliseconds; if (lastFrame > 0 && stepI >= 0) frames.Add(now - lastFrame); lastFrame = now; seen = v.Frames; }
                w.RequestAnimationFrame(Frame);
            }
            w.RequestAnimationFrame(Frame);
            void Finish()
            {
                On = false; GC.Collect();
                res["memoryMB"] = Math.Round(Process.GetCurrentProcess().WorkingSet64 / 1048576.0); res["managedMB"] = Math.Round(GC.GetTotalMemory(false) / 1048576.0);
                res["picturesDecoded"] = Images.Decoded; res["picturesFromDisk"] = Images.FromDisk; res["picturesFailed"] = Images.Failed; res["picturesInMemory"] = Images.InMemory; res["picturesMB"] = Math.Round(Images.Bytes / 1048576.0); res["picturesSkipped"] = Images.Skipped;
                res["decodeMsAvg"] = Images.Decoded + Images.FromDisk > 0 ? Math.Round((double)Images.DecodeMs / (Images.Decoded + Images.FromDisk), 1) : 0;
                var outF = Arg("--bench-out"); var json = res.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                if (outF != "") File.WriteAllText(outF, json); Console.WriteLine(json); Ui.Log("bench: " + json.Replace("\n", " "));
                if (Shot.File is { } f) { v.Game = 37; v.GamePos = v.GameTarget(); v.InvalidateVisual(); DispatcherTimer.RunOnce(() => { Shot.Save(w, f); w.Close(); }, TimeSpan.FromSeconds(2)); }
                else w.Close();
            }
            DispatcherTimer.RunOnce(NextStep, TimeSpan.FromSeconds(1.5));
        }
    }
}
