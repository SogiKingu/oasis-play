using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Themes.Fluent;

namespace OasisPlay;

public class App : Application
{
    public static string[] Args = Array.Empty<string>();
    /// started from Steam (its library, Big Picture, Game Mode): Steam sets SteamGameId / SteamAppId for every shortcut it starts,
    /// and the programs we start get them too. Then the start screen and the games open full screen; from the desktop icon, a window.
    /// (--fullscreen: the same by hand, for a test)
    public static bool FromSteam => Args.Contains("--fullscreen") || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SteamGameId")) || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SteamAppId"));
    public override void Initialize()
    {
        MouseMoved.Watch();   // (the mouse or the keys used last: no focus ring with the mouse, MouseMoved.cs)
        ScreenKeys.Everywhere();   // (the keyboard on the screen, for every box to write in)
        Styles.Add(new FluentTheme()); RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        // one focus ring everywhere (Design.cs Ds.RingBorder): the theme's own black-and-white focus line is off; the keyboard's Tab gets the
        // same sand ring as the controller's highlight (PadNav)
        Styles.Add(new Avalonia.Styling.Style(x => Avalonia.Styling.Selectors.Is<Control>(x)) { Setters = { new Avalonia.Styling.Setter(Control.FocusAdornerProperty, null) } });
        InputElement.GotFocusEvent.AddClassHandler<Control>((c, e) => { if (e.NavigationMethod == NavigationMethod.Tab && c is not Window) Setup.PadNav.ShowFor(c); });
    }
    // every window fits the screen when it opens (Ui.FitScreen): the setup, Settings and every dialog of theirs
    // (this event comes before the window has its size (it was 0 x 0 and its height was never fitted): the fit waits for the window's own Opened)
    static App() { Window.WindowOpenedEvent.AddClassHandler(typeof(Window), (sender, _) => { if (sender is Window w) w.Opened += (_, _) => Ui.FitScreen(w); }); }

    public override void OnFrameworkInitializationCompleted()
    {
        // Steam's desktop layout (Steam open, Oasis Play opened outside it) also sends a controller press as a key (A = Enter, B = Escape,
        // the D-pad = arrows) or a trigger as a mouse click: we read the controller ourselves, so that copy is dropped in every window of ours
        // (one press, one step; B is not taken as Escape, which would close "Try your controller"). Pads.Busy. Steam Deck: its pad is
        // Steam's own, the mouse clicks there are the player's (the trackpad), so only keys are dropped there.
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>((_, e) =>
        {
            if (e.Key is Key.Enter or Key.Space or Key.Escape or Key.Back or Key.Tab or Key.Up or Key.Down or Key.Left or Key.Right or Key.PageUp or Key.PageDown
                && e.KeyModifiers == KeyModifiers.None && Pads.Busy()) { e.Handled = true; Ui.Log($"key {e.Key} dropped: it came with a controller press (Steam's desktop layout)"); }
        }, RoutingStrategies.Tunnel);
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>((_, e) =>
        {
            if (e.Pointer.Type == PointerType.Mouse && !Pads.SteamDeck && Pads.Busy(triggersOnly: true)) { e.Handled = true; Ui.Log("mouse click dropped: it came with a trigger held (Steam's desktop layout)"); }
        }, RoutingStrategies.Tunnel);
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
        {
            var mode = Args.FirstOrDefault() ?? "menu-demo";
            bool tile = mode == "launch" && Args.SkipWhile(a => a != "--emu").Skip(1).FirstOrDefault() == "players";
            if (tile) mode = "who";   // the "Switch player" tile in ES-DE (Players.SyncTile)
            if (mode is "setup" or "settings") Ui.PickLook(Args, fileOnly: true);   // (no choice yet: dark, the one marked «موصى به», never the desktop's light mode)
            // the small windows on their own (who, the controller check, Steam's guide, what's new, the update question): the look picked in
            // the setup or Settings (the file; --look for pictures), else dark, as the games window (never the desktop's own mode here)
            else if (mode is not ("launch" or "library" or "play" or "menu-demo")) Ui.PickLook(Args, fileOnly: true);   // (Settings too: the redesign's light look is for every window)   // (before any colour of the setup is made)
            if (mode is "setup" or "settings" or "uninstall" && !Args.Contains("--walk")) Setup.PadNav.Start();   // the setup and Settings with a controller too (the admin's code included)
            if (mode == "launch" && OperatingSystem.IsWindows() && (WinGame.DryRun || Environment.GetEnvironmentVariable("OASIS_LAUNCH_WIN") == "1"))   // (OASIS_LAUNCH_WIN=1: the real start from a command, for a test with no games window)
            {
                // a test of WinLaunch.cs without the games window (systems it does not list here): oasis-play launch --emu --core --rom
                string Arg(string n) => Args.SkipWhile(a => a != n).Skip(1).FirstOrDefault() ?? "";
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var wg = WinGame.For("GameLauncher.exe", new() { "-Emu", Arg("--emu"), "-Core", Arg("--core"), "-Rom", Arg("--rom") });
                if (wg == null) Avalonia.Threading.Dispatcher.UIThread.Post(() => d.Shutdown());
                else { wg.FromStart = Environment.GetEnvironmentVariable("OASIS_FROM_START") == "1"; wg.Ended = () => Avalonia.Threading.Dispatcher.UIThread.Post(() => d.Shutdown()); Avalonia.Threading.Dispatcher.UIThread.Post(wg.Start); }
            }
            else if (mode == "launch")
            {
                // a game: no window of our own until the menu opens; ends when the game closes
                string Arg(string n) => Args.SkipWhile(a => a != n).Skip(1).FirstOrDefault() ?? "";
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                string emu = Arg("--emu"), core = Arg("--core"), rom = Arg("--rom");
                // a row of ES-DE's "ألعاب جماعية" list (GameList.MultiplayerList): a game's .mp file says its emulator, core and file; a title row starts nothing
                bool title = false;
                if (emu == "mp")
                {
                    var row = ""; try { row = File.ReadAllText(rom).Trim(); } catch { }
                    var m = System.Text.RegularExpressions.Regex.Match(row, @"^([^|]+)\|([^|]*)\|(.+)$");
                    if (!m.Success) { title = true; Ui.Log("multiplayer list: title row " + Path.GetFileName(rom)); }
                    else { emu = m.Groups[1].Value; core = m.Groups[2].Value; rom = m.Groups[3].Value; Ui.Log("multiplayer list: " + rom); }
                }
                if (title) Avalonia.Threading.Dispatcher.UIThread.Post(() => d.Shutdown());   // (once the app runs: a shutdown before that throws)
                else new GameSession(d, emu, core, rom).Start();
            }
            else if (mode == "picker-demo")   // oasis-play picker-demo version|ask|players|connectpad|code|battery (with OASIS_PICKER_SHOT=<file>: a picture of it): to check the look
            {
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown; Pads.Init();
                void End(object? _) { Pads.Shutdown(); d.Shutdown(); }
                switch (Args.Skip(1).FirstOrDefault())
                {
                    case "ask": Pickers.Ask("Online", "أونلاين", "Play with friends over the internet", "العب مع أصحابك عبر الإنترنت", new[] { ("Host a game", "افتح لعبة", "Your friends join you", "أصحابك يدخلون عندك"), ("Join a friend", "ادخل عند صاحبك", "Type the code your friend sends", "اكتب الرمز اللي يرسله صاحبك"), ("Back", "رجوع", "", "") }, i => End(i)); break;
                    case "resume": Pickers.PickVersion(new() { ("", "Continue", "كمّل من وين وقفت"), ("", "Start over", "ابدأ من جديد") }, i => End(i), "Continue where you left off?", "تكمّل من وين وقفت؟", Ps2Spot.Note()); break;
                    case "players": Pickers.PickPlayers(4, l => End(l), 3); break;
                    case "connectpad": Pickers.WaitForPad(r => End(r)); break;   // (a handheld on a TV with only its own buttons)
                    case "who": Pickers.Who(new List<Pickers.WhoTile> { new() { Name = Lang.Tr("فيصل", "Faisal"), Ar = "مسؤول", En = "Admin", Color = "#FFB062", Locked = true }, new() { Name = Lang.Tr("سارة", "Sara"), Ar = "باقي ساعة و10 دقائق", En = "1 hour 10 min left", Color = "#FF6B93" },
                        new() { Name = Lang.Tr("عمر", "Omar"), Ar = "خلص وقته", En = "No time left today", Color = "#2F7A6E", Faded = true }, new() { Name = Lang.Tr("ضيف", "Guest"), Ar = "ملفات حفظه لحاله", En = "Own saves", Color = "#8A93AA" } }.Concat(Enumerable.Range(5, Args.Contains("many") ? 5 : 0).Select(k => new Pickers.WhoTile { Name = Lang.Tr("لاعب ", "Player ") + k, Ar = "ملفات حفظه لحاله", En = "Own saves" })).ToList(), 1, !Args.Contains("must"), i => End(i)); break;
                    case "friendcode": Pickers.FriendCodeShow(FriendCode.Make(1, Enumerable.Range(1, 12).Select(i => (byte)(i * 53)).ToArray()), _ => End(null)); break;
                    case "friendenter": Pickers.FriendCodeEnter(Args.Contains("wrong") ? "nogame" : null, _ => End(null)); break;
                    case "code": Pickers.EnterCode("Sogi's code", "رمز Sogi", _ => false, ok => End(ok)); break;
                    case "battery": foreach (var b in BattBadge.All().Take(1)) Pickers.Notice($"Battery {b.Pct}%: save your game and plug in the charger", $"البطارية {b.Pct}٪: احفظ لعبتك واشبك الشاحن", 6000, b); Avalonia.Threading.DispatcherTimer.RunOnce(() => End(null), TimeSpan.FromSeconds(7)); break;
                    default: Pickers.PickVersion(new() { ("", "Original", "الأصلية"), ("", "Translated", "مترجمة"), ("", "Modded", "معدّلة") }, i => End(i)); break;
                }
            }
            else if (mode == "updateask")   // a new Oasis Play, asked as it opens (Setup/UpdateAsk.cs): exit 10 = put it in now
            {
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var up = Setup.UpdateAsk.Find();
                if (up == null) Avalonia.Threading.Dispatcher.UIThread.Post(() => d.Shutdown(0));
                else
                {
                    var err = Pads.Init(); Ui.Log($"update ask: {up.Value.ver} (downloaded: {up.Value.ready}), SDL {err ?? "ok"}"); Prompts.Set = Pads.PromptSet(Pads.LeaderPad());
                    var w = new Setup.UpdateAsk(up.Value); w.Closed += (_, _) => { Pads.Shutdown(); d.Shutdown(w.Result); }; w.Show();
                }
            }
            else if (mode == "padcheck")   // the first start: the controller tried and the menu button picked, before the game browser (Setup/PadCheck.cs)
            {
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var w = Setup.PadCheck.Make();
                if (w == null) Avalonia.Threading.Dispatcher.UIThread.Post(() => d.Shutdown());
                else { w.Closed += (_, _) => d.Shutdown(); w.Show(); }
            }
            else if (mode == "start-demo")   // a picture of the start screen (Start.cs) on its own, a step said under the bar
            {
                var sw = new StartWindow(); sw.Say(Tr("جاري تجهيز قائمة الألعاب…", "Getting the game list ready…")); d.MainWindow = sw;
            }
            else if (mode == "arabic-demo")   // a picture of "Arabic translation" (Setup/ArabicPatch.cs) without a game: the first one in the list
            {
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var host = new Window { Width = 1, Height = 1, ShowInTaskbar = false, SystemDecorations = SystemDecorations.None, Opacity = 0 };
                host.Opened += async (_, _) => { var hits = Setup.ArabicPatch.Demo(); await Setup.ArabicPatch.Show(host, new Setup.GameInfo { name = hits.Count > 0 ? hits[0].E.Names.FirstOrDefault() ?? hits[0].E.Title : "Game", cover = Args.SkipWhile(a => a != "--cover").Skip(1).FirstOrDefault() }, hits); d.Shutdown(); };
                host.Show();
            }
            else if (mode == "steamhelp")   // "The controller and Steam" on its own (Windows Settings, Install.ps1; Setup/SteamHelp.cs)
            {
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                if (Pads.Init() is string err) Ui.Log("steam help: " + err);
                var w = new Setup.SteamHelp(true); w.Closed += (_, _) => { Pads.Shutdown(); d.Shutdown(); }; w.Show();
            }
            else if (mode == "who")   // "Who are you?" (Settings > Players, every player with their own saves): before ES-DE opens
            {
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var err = Pads.Init(); Ui.Log("who: SDL " + (err ?? "ok")); Prompts.Set = Pads.PromptSet(Pads.List.FirstOrDefault());
                Pickers.PickWho(_ => { Pads.Shutdown(); if (tile) Players.RestartEsDeLater(); d.Shutdown(); });   // (the tile: ES-DE again with the new player's lists)
            }
            else if (mode == "settings" && !Args.Contains("--shot") && !Args.Contains("--walk") && !Setup.SettingsView.TakeUnlock() && Players.Load().list.Where(p => p.where != "online" && Players.Kind(p) == "admin" && p.code != "").ToList() is { Count: > 0 } admins)
            {
                // Settings open with an admin's code (Settings > Players; with a child's account every grown-up has one): asked first; Cancel closes
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var pw = Setup.PlayersPage.AskCode(admins, () => { var sw = new Setup.SetupHostWindow(); d.MainWindow = sw; d.ShutdownMode = ShutdownMode.OnMainWindowClose; sw.Show(); }, () => d.Shutdown());
                pw.Show();
            }
            else if (mode == "library") Library.LibraryWindow.Start(d);   // Oasis Play's own game browser (phase 0, to try it beside ES-DE: Library/LibraryWindow.cs)
            else if (mode == "play") d.MainWindow = new StartWindow();   // (oasis-play play --shot <png>: the old start screen's look; else the games opened already, Main)
            // (a PC that already has Oasis Play: the setup's first page is "Update and repair", Setup/SetupFound.cs; FoundWindow is no longer opened)
            else if (mode is "setup" or "settings") d.MainWindow = new Setup.SetupHostWindow();   // the setup window (same pages as Windows)
            else if (mode == "uninstall") d.MainWindow = Setup.Uninstall.Window();   // Settings' "Remove Oasis Play": the program only, or everything
            else if (mode == "whatsnew")   // after an update (whatsnew --from 0.8 --to 0.9: to check the look)
            {
                string Arg(string n) => Args.SkipWhile(a => a != n).Skip(1).FirstOrDefault() ?? "";
                string from = Arg("--from"), to = Arg("--to");
                if (from == "") { try { var f = File.ReadAllText(Setup.SelfUpdate.FlagFile).Trim().Split('|'); from = f[0]; to = f.Length > 1 ? f[1] : ""; File.Delete(Setup.SelfUpdate.FlagFile); } catch { } }
                var news = Setup.SelfUpdate.News(from, to);
                if (news.Count > 0) d.MainWindow = new Setup.WhatsNewWindow(news, Args.Contains("--window")); else   // (--window: from Settings on the desktop) d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                if (news.Count == 0) Avalonia.Threading.Dispatcher.UIThread.Post(() => d.Shutdown());
            }
            else d.MainWindow = MenuWindow.Demo();   // the in-game menu with this PC's controllers, to try it
        }
        base.OnFrameworkInitializationCompleted();
    }
}

public static class Ui
{
    // Oasis Play's fonts, as Mango: English (Latin letters, numbers) in Segoe UI Variable (Windows 11's own), Arabic in Oasis
    // Sans inside the program: Vazirmatn's Arabic (2026-12-30, IBM Plex Sans Arabic before) with Plex's Latin letters (dev/make-font.py).
    // Segoe UI Variable has no Arabic letters: they come from Oasis Sans (the fallback set in Program.Main), so an Arabic line is Vazirmatn
    // and its English words Segoe. Without Segoe UI Variable (Windows 10, Linux) everything is Oasis Sans: the same Arabic, Plex's English.
    public const string FontName = "Oasis Sans", OwnFont = "fonts:oasis#" + FontName;
    public static readonly bool Segoe = OperatingSystem.IsWindows() && HasSegoeVariable();
    public static readonly FontFamily Font = Segoe ? new("Segoe UI Variable Display") : new(OwnFont);
    static bool HasSegoeVariable()
    {
        try { return File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "SegUIVar.ttf")); } catch { return false; }
    }
    /// Oasis Sans inside the program, never thicker than Medium: Mango's English is 600 / 700, which its Arabic matches at 500 (SemiBold
    /// reads too heavy beside Segoe); a SemiBold or Bold line is Segoe Semibold / Bold in English and Medium in Arabic
    public sealed class OwnFonts : Avalonia.Media.Fonts.EmbeddedFontCollection
    {
        public OwnFonts() : base(new Uri("fonts:oasis", UriKind.Absolute), new Uri("avares://oasis-play/Assets/fonts", UriKind.Absolute)) { }
        public override bool TryGetGlyphTypeface(string familyName, FontStyle style, FontWeight weight, FontStretch stretch, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out IGlyphTypeface? glyphTypeface)
            => base.TryGetGlyphTypeface(familyName, style, weight > FontWeight.Medium ? FontWeight.Medium : weight, stretch, out glyphTypeface);
    }
    public static IBrush B(string hex) => new SolidColorBrush(Skin.Parse(C(hex)));
    // ---------------- the setup's day look (the first install only: Settings stay night): the desert in the sun, sand and warm colours
    // in place of the night's navy and teal. Every colour of the night look has its day one here, so the pages need no change.
    public static bool Day;
    static readonly Dictionary<string, string> DayMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // (the redesign's light mockups: warm paper, white cards, grey-brown lines, ink text, a deeper orange)
        ["0B1428"] = "F4F1EC", ["081022"] = "F4F1EC", ["0C1830"] = "FFFFFF", ["12203A"] = "F7F4EF", ["16284A"] = "ECE8E1",
        ["2A4470"] = "E2DDD4", ["1C3256"] = "ECE8E1", ["34507E"] = "D6D0C5",
        ["F3F7F7"] = "1A1D25", ["A9C0D8"] = "565C6A",
        ["5FE0D2"] = "D2711A", ["8AEBE0"] = "F0A055", ["3FC7B8"] = "D9761F", ["062024"] = "1B1208",
        ["6FE0B0"] = "2F855A", ["FFB062"] = "C2410C", ["F87171"] = "B91C1C",
    };
    // the dark look (the 2026 redesign, "Desert"): the games screen's colours, a sand-black night with glass boxes and the sand accent
    // (the windows are written in the old navy and teal colours: every one has its Desert one here, as the day look has its own)
    static readonly Dictionary<string, string> NightMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // (the redesign's dark mockups: #111318 behind, #1A1D25 cards, #232733 inside them, #2C303A lines)
        ["0B1428"] = "15171C", ["081022"] = "111318", ["0C1830"] = "1A1D25", ["12203A"] = "1E2129", ["16284A"] = "232733",
        ["2A4470"] = "2C303A", ["1C3256"] = "232733", ["34507E"] = "3A3F4B",
        ["F3F7F7"] = "F5F7FB", ["A9C0D8"] = "98A2B8",
        ["5FE0D2"] = "FFB062", ["8AEBE0"] = "FFC98C", ["3FC7B8"] = "F09A4A", ["062024"] = "1B1208", ["FFB062"] = "FF8A5C",
    };
    /// a colour written in the old colours ("#RRGGBB" or "#AARRGGBB"): the one of the look in use (Desert, or the day look)
    public static string C(string hex)
    {
        if (hex.Length < 7 || hex[0] != '#') return hex;
        var rgb = hex[^6..]; return (Day ? DayMap : NightMap).TryGetValue(rgb, out var d) ? hex[..^6] + d : hex;
    }
    /// day or night for the setup: --look day|night (the ☀/🌙 switch opens the window again with it), else the last choice
    /// (~/.config/oasis-play/setup-look.txt; Windows: %LOCALAPPDATA%\EmuLauncher\setup-look.txt, the one Install.ps1 and make-shortcuts.ps1 read),
    /// else the desktop's own light or dark mode
    public static string LookFile => GameSetting.TestStore is { } ts ? Path.Combine(ts, "setup-look.txt") : OperatingSystem.IsWindows() ? Path.Combine(Paths.UserState, "setup-look.txt") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "oasis-play", "setup-look.txt");
    public static void PickLook(string[] args, bool fileOnly = false)
    {
        var look = args.SkipWhile(a => a != "--look").Skip(1).FirstOrDefault();
        if (look is not ("day" or "night")) { try { look = File.ReadAllText(LookFile).Trim(); } catch { } }
        if (fileOnly && look is not ("day" or "night")) look = "night";
        if (look is not ("day" or "night"))
            try { look = Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant == Avalonia.Platform.PlatformThemeVariant.Light ? "day" : "night"; } catch { look = "night"; }
        Day = look == "day"; Log("setup look: " + look);
    }
    public static string AssetDir => Path.Combine(AppContext.BaseDirectory, "Assets");
    // oasis-log.txt next to the program: what happened (buttons, keys, why a window closed, errors)
    public static void Log(string s) { try { File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "oasis-log.txt"), $"{DateTime.Now:HH:mm:ss.fff}  {s}\n"); } catch { } }
    /// every window inside the screen's free area, whatever the scaling (the same as Windows' fit-screen.ps1): the setup (860 x 820) went
    /// past the bottom at 150% / 200%, with its "Next" button. Taller than the area: as tall as it (the setup's pages scroll; a dialog that
    /// grows with its content gets a scroll bar). Its least width, or the width it was made for, more than the area: the content drawn a
    /// little smaller, so nothing is cut at the side. Put back inside the area when partly outside.
    /// Full-screen windows and the ones without a frame (the start screen, the in-game menu, the pickers) place themselves: left alone.
    /// Test: OASIS_FAKE_WORKAREA=960x540 (the free area in points); OASIS_LAYOUT_AUDIT=1 writes each window's result to oasis-log.txt.
    public static void FitScreen(Window w)
    {
        try
        {
            if (w.WindowState != WindowState.Normal || w.SystemDecorations == SystemDecorations.None) return;
            var scr = w.Screens.ScreenFromWindow(w) ?? w.Screens.Primary; if (scr == null) return;
            double s = scr.Scaling > 0 ? scr.Scaling : 1; var wa = scr.WorkingArea;
            double mw = wa.Width / s - 8, mh = wa.Height / s - 8;
            var fake = System.Text.RegularExpressions.Regex.Match(Environment.GetEnvironmentVariable("OASIS_FAKE_WORKAREA") ?? "", @"^(\d+)x(\d+)$");
            if (fake.Success) { mw = double.Parse(fake.Groups[1].Value); mh = double.Parse(fake.Groups[2].Value); }
            mh -= Math.Max(0, (w.FrameSize?.Height ?? w.ClientSize.Height + 36) - w.ClientSize.Height);   // the title bar is not in the window's own height
            double need = w.MinWidth > 0 ? w.MinWidth : w.SizeToContent is SizeToContent.Width or SizeToContent.WidthAndHeight ? w.Bounds.Width : double.IsNaN(w.Width) ? 0 : w.Width, f = 1;
            if (need > mw && w.Content is Control c0 && c0 is not LayoutTransformControl)
            {
                f = Math.Max(0.6, mw / need); w.Content = null;
                w.Content = new LayoutTransformControl { LayoutTransform = new Avalonia.Media.ScaleTransform(f, f), Child = c0 };
            }
            if (w.MinWidth > mw) w.MinWidth = mw; if (w.MinHeight > mh) w.MinHeight = mh;
            if (w.Bounds.Width > mw) { if (w.SizeToContent == SizeToContent.WidthAndHeight) w.SizeToContent = SizeToContent.Height; else if (w.SizeToContent == SizeToContent.Width) w.SizeToContent = SizeToContent.Manual; w.Width = mw; }
            if (w.Bounds.Height > mh)
            {
                bool grew = w.SizeToContent is SizeToContent.Height or SizeToContent.WidthAndHeight;
                if (grew) w.SizeToContent = SizeToContent.Manual;
                w.Height = mh;
                if (grew && w.Content is Control c && c is not ScrollViewer) { w.Content = null; w.Content = new ScrollViewer { Content = c, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto }; }
            }
            double ww = Math.Min(w.Bounds.Width, mw) * s, wh = Math.Min(w.Bounds.Height, mh) * s;
            if (w.Position.X < wa.X || w.Position.Y < wa.Y || w.Position.X + ww > wa.Right || w.Position.Y + wh > wa.Bottom)
                w.Position = new PixelPoint(wa.X + (int)Math.Max(0, (wa.Width - ww) / 2), wa.Y + (int)Math.Max(0, (wa.Height - wh) / 2));
            if (Environment.GetEnvironmentVariable("OASIS_LAYOUT_AUDIT") != null)
                Log($"fit: '{w.Title}' {Math.Min(w.Bounds.Width, mw):0}x{Math.Min(w.Bounds.Height, mh):0} in {mw:0}x{mh:0}, drawn at {f:0.00}{(w.Content is ScrollViewer ? ", with a scroll bar" : "")}");
        }
        catch (Exception e) { Log("fit screen: " + e.Message); }
    }
}
public static class Program
{
    /// how many pictures the graphics card keeps. Avalonia's own limit is 28 MB and one 4K background is 33: with it the game browser
    /// sent its pictures to the card again on every frame, and every move stuttered on a 4K screen (until 0.23.2). Only a limit, but it
    /// fills up with what was seen before: half of it on a PC with 16 GB or under, where the card's memory is often the PC's own. OASIS_GPU_MB: another limit, for the speed test
    static SkiaOptions Graphics(string[] args)
    {
        if (int.TryParse(Environment.GetEnvironmentVariable("OASIS_GPU_MB"), out var mb)) return new SkiaOptions { MaxGpuResourceSizeBytes = mb * 1048576L };
        return args.FirstOrDefault() == "library" ? new SkiaOptions { MaxGpuResourceSizeBytes = (Mem.Small ? 160L : 256L) << 20 } : new SkiaOptions();
    }
    [STAThread]
    public static int Main(string[] args)
    {
        // oasis-play sdl2-probe <file> (Windows, hidden, from WinLaunch.cs): SDL2's controller order for RetroArch, Flycast, melonDS and Cemu
        if (args.FirstOrDefault() == "sdl2-probe") return WinPad.Probe(args.Skip(1).FirstOrDefault());
        // oasis-play friend-test [differ]: a game with a friend over the real relay, both sides made up in this program (Online.cs)
        if (args.FirstOrDefault() == "friend-test") return FriendTest.Run(args);
        if (args.FirstOrDefault() == "friends-test") return Friends.Test(args);   // (the friends list's QR code and key: Friends.cs)
        // Linux: the program opened in its own folder with nothing after it (<root>/Tools/oasis-play, double-clicked on the SD card or drive):
        // the games; on a reset or new system that does not know this copy (no root.txt for it), the setup's "Oasis Play is already here",
        // whose "Check and fix" puts back what was in the home folder (FoundWindow.Work). Before, it opened a test window (menu-demo)
        if (args.Length == 0 && Paths.Own is { } own)
        {
            string known = ""; try { known = File.ReadAllText(Path.Combine(Paths.Config, "root.txt")).Trim().TrimEnd('/'); } catch { }
            args = new[] { known == own.TrimEnd('/') ? "play" : "setup" };
        }
        App.Args = args;
        Timing.Mark("main: " + string.Join(' ', args.Take(1))); Mem.Watch();
        // the Oasis Play folder given (Windows: Start-Games passes --root to the browser, the controller check, the update question; a
        // drive's top folder may come as E:" when its last \ swallowed the closing quote). Before, only the browser read it, and on
        // Windows the controller check kept its "done" mark in the user's own folder.
        if (args.SkipWhile(a => a != "--root").Skip(1).FirstOrDefault() is { Length: > 0 } ra) { ra = ra.Trim().Trim('"').Trim(); if (ra.Length == 2 && ra[1] == ':') ra += "\\"; Paths.RootOverride = ra; }
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Ui.Log("CRASH " + e.ExceptionObject);
        Ui.Log("start " + string.Join(' ', args));
        Scale.Pick();   // a 4K TV in Steam's Game Mode: drawn as large as on a 1080p screen (Scale.cs)
        // one games window at a time (LibraryJobs.cs StartOnce), a second start brings the open one to the front. Every games window holds
        // the lock, not only the desktop icon's (library --start): the one an older starter opens after an update (0.26's Start-Games.ps1
        // starts "library" without --start) held none, so the icon (StartGames.exe), or the update's own start of the games, opened a
        // second one beside it. Pictures and tests (--offscreen, --shot, --walk) stay out of it: they run beside the real games
        if (OperatingSystem.IsWindows() && args.FirstOrDefault() == "library" && !args.Contains("--offscreen") && !args.Contains("--shot") && !args.Contains("--walk") && !Library.StartOnce.Take()) { Ui.Log("library: open already: brought to the front"); return 0; }
        // a downloaded Oasis Play goes in once the games have closed (Linux; LibraryWindow.ApplyOnClose)
        if (args.FirstOrDefault() == "apply") { if (!OperatingSystem.IsWindows() && int.TryParse(args.SkipWhile(a => a != "--wait").Skip(1).FirstOrDefault(), out var gp)) Start.ApplyAfter(gp); return 0; }
        if (args.FirstOrDefault() == "play")
        {
            // the "Oasis Play" icon: our settings back in every emulator, then the game browser (it reads the game lists in <root>/ES-DE/ES-DE, like Windows)
            // already open, or a second click while the first one is still getting ready: only one goes on (Start.cs)
            if (!args.Contains("--shot") && Start.BrowserOpen()) { Start.Front(); return 0; }   // (as on Windows)
            if (!args.Contains("--shot") && (Start.EsDeOpen() || !Start.TakeLock())) { Ui.Log("play: already starting or open"); return 0; }
            // a new Oasis Play downloaded behind the games: it goes in now, in seconds, and starts as itself ("What's new" over the games).
            // --update: "Update now" in the games (LibraryWindow.UpdateNow), the same way
            if (!args.Contains("--shot") && Start.PutIn(true))
            {
                Start.DropLock();
                var again = new System.Diagnostics.ProcessStartInfo(Path.Combine(Paths.Root, "Tools", "oasis-play")) { UseShellExecute = false };
                foreach (var a in args) if (a != "--update") again.ArgumentList.Add(a);
                System.Diagnostics.Process.Start(again); return 0;
            }
            // ES-DE's program, from before Oasis Play had its own game browser (0.23): removed (it is closed now). Its data stays in
            // ES-DE/ES-DE: game lists, favourites, last played, settings, downloaded_media (the browser reads them)
            try { if (File.Exists(Paths.EsDe)) { File.Delete(Paths.EsDe); Ui.Log("play: ES-DE's program removed (its data stays)"); } } catch (Exception e) { Ui.Log("play: ES-DE: " + e.Message); }
            Handheld.BeforeGames();   // a handheld with a screen or TV plugged in: the picture there (before the start screen, "Who are you?" and the games); the games' text larger on the device's own screen (Settings > Playing)
            // the games screen's look of this version, when the update's package had it (pictures of new tiles): a copy, before the games read it
            if (Setup.SelfUpdate.ThemeHere) try { Setup.SelfUpdate.Theme(); } catch (Exception e) { Ui.Log("theme: " + e.Message); }
            // the rest behind the games (Library/StartSteps.cs): the saves, the settings guard, the game lists, "Who are you?"
            if (!args.Contains("--shot")) { Start.Browser(args); return 0; }
        }
        // the "Settings" tile in ES-DE (Players.SyncSettingsTile): the helper on its own (ES-DE closes, Settings, then the games again), this ends now
        // the "Exit" tile: the same helper, which only closes ES-DE (like its Quit)
        if (args.FirstOrDefault() == "launch" && args.SkipWhile(a => a != "--emu").Skip(1).FirstOrDefault() is "settings" or "exit")
        {
            bool exit = args.SkipWhile(a => a != "--emu").Skip(1).FirstOrDefault() == "exit";
            try { var si = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "settings-from-games", "--wait", Environment.ProcessId.ToString() } }; if (exit) si.ArgumentList.Add("--exit"); System.Diagnostics.Process.Start(si); } catch (Exception e) { Ui.Log((exit ? "exit" : "settings") + " tile: " + e.Message); }
            return 0;
        }
        if (args.FirstOrDefault() == "settings-from-games") { int.TryParse(args.SkipWhile(a => a != "--wait").Skip(1).FirstOrDefault(), out var sw); Players.SettingsFromGames(sw, args.Contains("--exit")); return 0; }
        if (args.FirstOrDefault() == "esde-restart")   // oasis-play esde-restart --wait <pid>: after "Switch player", ES-DE again with the new player's lists (Players.RestartEsDe)
        {
            int.TryParse(args.SkipWhile(a => a != "--wait").Skip(1).FirstOrDefault(), out var wp); Players.RestartEsDe(wp); return 0;
        }
        if (args.FirstOrDefault() == "check-copy" && args.Length >= 3)   // test: oasis-play check-copy <system> <file>: the game copy against the official lists (Setup/GameCheck.cs)
        {
            var r = Setup.GameCheck.Check(args[1], Path.GetFullPath(args[2]), (en, ar) => Console.WriteLine(en)); Console.WriteLine($"result:{r.kind}|{r.detail}"); return 0;
        }
        if (args.FirstOrDefault() == "saves")   // oasis-play saves --upload [since] | --start: the saves to / from the backup folder or the cloud
        {
            if (args.Contains("--start")) Setup.SaveBackup.Start();
            else { DateTime? since = args.Length > 2 && DateTime.TryParse(args[2], null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t : null; Setup.SaveBackup.Backup(since); }
            return 0;
        }
        if (args.FirstOrDefault() == "steam-guide")   // oasis-play steam-guide [<a copy of a Steam folder> <done file>]: the PlayStation / Xbox button no longer opens Steam (Start does it by itself)
        { Console.WriteLine(Setup.SteamShortcut.GuideOff(args.Length > 1 ? args[1] : null, args.Length > 2 ? args[2] : null)); return 0; }
        if (args.FirstOrDefault() == "cheats")   // oasis-play cheats [--online]: the games scanned and their cheat lists made (--online: the newest lists first)
        {
            if (args.Contains("--auto"))   // when Oasis Play opens, in the background: cheat lists for new games (weekly: newest lists), saves to the backup folder
            {
                try { Setup.CheatUpdate.Run(false, true); } catch (Exception e) { Ui.Log("cheats: " + e.Message); }
                if (!args.Contains("--no-saves")) try { Setup.SaveBackup.Backup(); } catch (Exception e) { Ui.Log("saves: " + e.Message); }
                return 0;
            }
            Setup.CheatUpdate.Run(args.Contains("--online"), false, (en, ar) => Console.WriteLine(en));
            foreach (var e in new[] { "pcsx2", "duckstation", "retroarch", "dolphin", "cemu", "lichii" }) { var f = Path.Combine(Setup.Cheats.MenuDir, e + ".json"); if (File.Exists(f)) Console.WriteLine($"{e}: {System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(f))!.AsObject().Count} games"); }
            return 0;
        }
        if (args.FirstOrDefault() == "content")   // oasis-play content [ps3] [wiiu] [--list]: PS3 packages and Wii U updates / DLC from the Games folders
        {
            var only = args.Skip(1).Where(a => a is "ps3" or "wiiu").DefaultIfEmpty("ps3").ToArray(); if (only.Length == 1 && args.Length == 1) only = new[] { "ps3", "wiiu" };
            var f = Setup.Content.List(only);
            Console.WriteLine($"ps3: {f.Pkgs.Count} packages, {f.Licenses.Count} licenses; wiiu: {f.WiiU.Count}");
            if (!args.Contains("--list")) Setup.Content.Install(f, (en, ar) => { Console.WriteLine(en); Ui.Log("content: " + en); });
            return 0;
        }
        if (args.FirstOrDefault() == "found")   // oasis-play found [--folder <dir>] [--link-rpcs3]: what was used before Oasis Play (EmuDeck, RetroDECK, ES-DE; Setup/Existing.cs)
        {
            var fo = args.SkipWhile(a => a != "--folder").Skip(1).FirstOrDefault();
            var list = fo != null ? new[] { Setup.Existing.FromFolder(fo) }.Where(f => f != null).Select(f => f!).ToList() : Setup.Existing.Find();
            foreach (var f in list) Console.WriteLine($"{f.Name} ({f.Kind}) at {f.Home}: games {f.Roms} ({Setup.Existing.SystemsWithGames(f.Roms)} systems), BIOS {f.Bios}, saves {string.Join("; ", f.Saves.Select(s => s.emu + "=" + s.dir))}, save folders {string.Join("; ", f.SaveRoots)}");
            if (list.Count == 0) Console.WriteLine("nothing found");
            if (args.Contains("--link-rpcs3")) Setup.Existing.LinkRpcs3Hdd(Console.WriteLine);
            return 0;
        }
        if (args.FirstOrDefault() == "games-from")   // test: oasis-play games-from --root <root> (--bring copy|move --from <dir> --to <games> | --revert | --map <dir>)
        {
            string A(string k) => args.SkipWhile(a => a != k).Skip(1).FirstOrDefault() ?? "";
            var root = A("--root"); var cat = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(A("--catalog")))!["emulators"]!.AsArray();   // (--catalog <installer/catalog.json>: no window, no packed files)
            if (A("--bring") != "") Console.WriteLine($"games: {Setup.GamesFrom.Bring(A("--bring"), A("--from"), "EmuDeck", A("--to"), root, cat, Console.WriteLine)}");
            if (args.Contains("--revert")) Setup.GamesFrom.Revert(root, Console.WriteLine);
            if (A("--map") != "") foreach (var (k, v) in Setup.GamesFrom.MapFor(A("--map"), cat)) Console.WriteLine($"{k} -> {v}");
            var r = Setup.GamesFrom.Read(root); Console.WriteLine(r == null ? "no record" : $"record: {r.Kind}, {r.Items.Count} items, from {r.Source}");
            return 0;
        }
        if (args.FirstOrDefault() == "bios-import") { AppBuilder.Configure<App>().UsePlatformDetect().SetupWithoutStarting(); return Setup.BiosImport.Cli(args); }   // oasis-play bios-import --root <root> [--from <BIOS folder>]... (the packed catalog)
        if (args.FirstOrDefault() == "video-import") return Setup.VideoImport.Cli(args);   // the videos of the program used before (VideoImport.cs; tests)
        if (args.FirstOrDefault() == "migrate") return Setup.Migrate.Cli(args);   // oasis-play migrate --root <root> --from <their games folder> --how keep|copy|move (Windows Install-Steps.ps1), or --ra
        if (args.FirstOrDefault() == "import-saves")   // oasis-play import-saves [--extra <folder>] [--go]: the saves from emulators of before (the Saves page), --go copies them in
        {
            var ex = args.SkipWhile(a => a != "--extra").Skip(1).FirstOrDefault();
            var found = Setup.ImportSaves.Scan(ex);
            foreach (var s in found) Console.WriteLine($"{s.name}: {s.saves} saves, {s.states} states, newest {s.newest} @ {s.path}");
            if (args.Contains("--go")) { var (done, kept, same, bk) = Setup.ImportSaves.Import(found); Console.WriteLine($"copied {done}, kept aside {kept}, there already {same}{(bk != null ? ", backup " + bk : "")}"); }
            return 0;
        }
        if (args.FirstOrDefault() == "guard") return Guard.Run(Console.WriteLine) ? 0 : 1;   // (after a save in Settings: SaveJob.cs)
        // oasis-play steamhome [off]: does Steam's Home button open Steam here; "off": give it to Oasis Play alone (help for a friend)
        if (args.FirstOrDefault() == "steamhome") { Console.WriteLine($"Steam: {Setup.SteamHome.Dir() ?? "not found"}, Home opens Steam: {Setup.SteamHome.TakesHome()}"); if (args.ElementAtOrDefault(1) == "off") Console.WriteLine(Setup.SteamHome.Release(Console.WriteLine) ?? "done"); return 0; }   // oasis-play guard: Oasis Play's settings in every emulator again, what it did printed (help for a friend)
        if (args.FirstOrDefault() == "backup") return Setup.Backup.Cli(args);   // oasis-play backup --make <zip> | --read <zip> | --restore <zip> (Settings > Backup; ES-DE closed to restore)
        if (args.FirstOrDefault() == "oldcovers") { Console.WriteLine("put right: " + Setup.OldCovers.Run(m => { Console.WriteLine(m); Ui.Log(m); }, dry: args.Contains("--dry"))); return 0; }   // oasis-play oldcovers [--dry]: the check of the covers from before 0.27.3 (OldCovers.cs)
        if (args.FirstOrDefault() == "newcovers") { void Say(string m) { Console.WriteLine(m); Ui.Log(m); } Console.WriteLine("came: " + Setup.NewCovers.Run(Say)); return 0; }   // oasis-play newcovers: the covers of games that have none (NewCovers.cs)
        if (args.FirstOrDefault() == "covercheck")   // oasis-play covercheck [--dry]: whose picture each cover is (CoverCheck.cs), the unsure ones listed
        {
            void Say(string m) { Console.WriteLine(m); Ui.Log(m); }
            Setup.LbIndex.Make((en, _) => Say(en)); var r = Setup.CoverCheck.Run(Say, dry: args.Contains("--dry"));
            if (!args.Contains("--dry")) Console.WriteLine("screenshots: " + Setup.CoverCheck.Shots(Say));
            foreach (var d in Setup.CoverCheck.Doubts) Console.WriteLine($"doubt: {d.Sys}/{d.Rel} -> {d.New.Name} ({d.New.Note}) {d.New.Cover}");
            return r.Failed ? 1 : 0;
        }
        if (args.FirstOrDefault() == "coversearch" && args.Length > 2)   // oasis-play coversearch <system> <words>: the covers a written name finds (CoverFind.cs)
        {
            Setup.LbIndex.Make((en, _) => Console.WriteLine(en)); var t = System.Diagnostics.Stopwatch.StartNew(); var (l, no) = Setup.CoverFind.Search(args[1], args[2], 12, true);
            foreach (var c in l) Console.WriteLine($"{c.Name} | {c.Note} | {c.Cover}"); Console.WriteLine($"{l.Count} covers, {t.ElapsedMilliseconds} ms{(no ? ", a list could not be read" : "")}"); return 0;
        }
        if (args.FirstOrDefault() == "covername") { var all = File.ReadAllLines(args[1]); foreach (var n in args.Skip(2)) Console.WriteLine($"{n} -> {Setup.Media.MatchName(n, all) ?? "-"} (before 0.27.3: {string.Join(" / ", Setup.Media.OldName(n, all).Select(o => o + (Setup.OldCovers.OtherNumber(Setup.Media.Norm(n), o) ? " = another number" : "")))})"); return 0; }   // tests: names against a library's list
        if (args.FirstOrDefault() == "lists")   // oasis-play lists [--info]: the game lists again (new games), --info also the game info and pictures (ES-DE closed)
        {
            void Say(string m) { Console.WriteLine(m); Ui.Log(m); }
            Setup.GameList.Build(Say, force: true);
            if (args.Contains("--info")) { Setup.Media.Covers(Say); Setup.GameList.Info(Say); Setup.GameList.Build(Say, force: true); }
            Setup.Media.Copies(Say); Setup.GameList.Labels(Say); return 0;
        }
        if (args.FirstOrDefault() == "update-emu" && args.Length > 1)   // oasis-play update-emu <DuckStation|PCSX2|RPCS3|Cemu|Lichii|Dolphin|RetroArch>: the Settings "update" button
        {
            var (ok, msg) = Setup.EmuUpdate.UpdateNow(args[1], args[1]); Console.WriteLine((ok ? "ok: " : "failed: ") + msg); return ok ? 0 : 1;
        }
        if (args.FirstOrDefault() == "gamescan" && args.Length > 1)   // oasis-play gamescan <folder>: what the setup reads in a games folder (Setup/GameDetect.cs)
        {
            var r = Setup.GameDetect.Scan(args[1]);
            foreach (var f in r.Folders) Console.WriteLine($"{f.Name,-40} {f.System ?? "",-10} {f.How,-6} {f.Games}");
            foreach (var l in r.Loose) Console.WriteLine($"  loose: {l.Name,-36} {l.System ?? "?",-14} ({l.Paths.Count}) from {Path.GetFileName(l.From)}");
            return 0;
        }
        if (args.FirstOrDefault() == "uninstall" && args.Contains("--yes")) return Setup.Uninstall.Cli(args);   // oasis-play uninstall --choice keep|all --yes [--log <file>]: no window (tests)
        if (args.FirstOrDefault() == "n64-test") return N64Save.Test();   // test: a Nintendo 64 save there and back, and the meeting point
        if (args.FirstOrDefault() == "shrink") return Setup.Shrink.Cli(args);   // oasis-play shrink --root <folder> list|get|go [name]: "Make games smaller" without its page (tests)
        if (args.FirstOrDefault() == "skin-check") return Skin.Check(args);   // test: the words read in every theme and colour
        if (args.FirstOrDefault() == "psx-test") return PsxTest.Run(args);   // test: a PlayStation memory card there and back, a disc's number, and the two sides over a real tunnel
        if (args.FirstOrDefault() == "dreamcast-test") return DreamcastTest.Run(args);   // test: the memory cards there and back, and one side of a real game over a real tunnel
        if (args.FirstOrDefault() == "ps2-test") return Ps2Test.Run(args);   // test: a PlayStation 2 game with a friend, the same, and PS Vita's parts
        if (args.FirstOrDefault() == "psx-speed-run" && args.Length > 2) return PsxSpeed.Child(args);   // (PsxPlay.cs: can this PC play it in step)
        if (args.FirstOrDefault() is "switchroom-test" or "3dsroom-test")   // test: switchroom-test <port> [seconds]: the room alone, for two emulators started by hand (password: oasis)
        {
            using IWirelessRoom room = args[0] == "3dsroom-test" ? new ThreeDsRoom(int.Parse(args[1]), "oasis") : new SwitchRoom(int.Parse(args[1]), "oasis"); var end = DateTime.UtcNow.AddSeconds(args.Length > 2 ? int.Parse(args[2]) : 600); string was = "";
            while (DateTime.UtcNow < end) { Thread.Sleep(1000); var now = $"in {room.Count}, games [{string.Join(", ", room.Games)}]"; if (now != was) Console.WriteLine(was = now); }
            return 0;
        }
        if (args.FirstOrDefault() == "wiipads-test") return WiiPads.Test(args);   // test: which controller each Wii game gets, and reading a disc's number out of each kind of file
        if (args.FirstOrDefault() == "psp-room-test") return PspRoom.Test();   // test: two made-up PSPs in the room, one of them through the tunnel
        if (args.FirstOrDefault() == "xbox-line-test") return XboxPlay.Test(args);   // test: four made-up Xbox consoles on the line, and what discs and an eeprom.bin say
        if (args.FirstOrDefault() == "friends-way-test") return FriendWay.Test();   // test: a game with three friends at once, all in this program (FriendWay.cs)
        if (args.FirstOrDefault() == "genesis-pads-run" && args.Length > 3) return GenesisPads.Child(args);   // (GenesisPads.cs: a game asked which controllers it hears)
        if (args.FirstOrDefault() == "genesis-pads") { Paths.RootOverride = args[1]; foreach (var r in args.Skip(2)) Console.WriteLine($"{GenesisPads.Of(r).Result,-5} {Path.GetFileName(r)}"); return 0; }   // test: genesis-pads <root> <games...>
        if (args.FirstOrDefault() == "tunnel-test") return FriendTunnel.Test(args);   // test: the way between two friends' PCs, both ends here
        if (args.FirstOrDefault() == "vpad") return VPad.Run(args);   // test: a virtual pad
        if (args.FirstOrDefault() == "steam")   // oasis-play steam [--remove] [--test <steam folder>]: Oasis Play in (or out of) the Steam library
        {
            var me = Environment.ProcessPath!; var ic = Path.Combine(Path.GetDirectoryName(me)!, "icons");
            Console.WriteLine(Setup.SteamShortcut.Add(me, Path.Combine(ic, "oasis-play.png"), Path.Combine(ic, "steam"), args.Contains("--remove"), args.SkipWhile(a => a != "--test").Skip(1).FirstOrDefault()));
            return 0;
        }
        if (args.FirstOrDefault() == "bios")   // test: oasis-play bios <game>: what a game's system is missing (Bios.cs), as before it starts
        {
            AppBuilder.Configure<App>().UsePlatformDetect().SetupWithoutStarting();   // (the packed catalog)
            foreach (var g in args.Skip(1).TakeWhile(a => !a.StartsWith("--")))
                Console.WriteLine($"{Path.GetFileName(g)}: region {Setup.Bios.Region(Path.GetFileName(Path.GetDirectoryName(g)) is "Sega CD" or "segacd" ? "segacd" : "saturn", g)}; missing: {string.Join(", ", (OperatingSystem.IsWindows() ? WinGame.MissingFiles(g, Paths.Root) : GameSession.MissingFiles(g)).Select(m => $"{m["label_en"]} | {m["label"]} | {m["example"]}"))}");
            return 0;
        }
        if (args.FirstOrDefault() == "pads")
        {
            // text check of the controllers (works without a screen)
            var err = Pads.Init(); if (err != null) { Console.WriteLine("SDL: " + err); return 1; }
            foreach (var p in Pads.List) Console.WriteLine($"{p.Name}  {p.Vendor:X4}:{p.Product:X4}  kind={Pads.Kind(p)} menu={Pads.MenuMode(p)} buttons={Pads.PromptSet(p)} slot=SDL-{p.SdlSlot} guid={p.Guid}");
            if (Pads.List.Count == 0) Console.WriteLine("no controllers");
            if (Pads.List.Count == 0 && Pads.LeaderPad() is { } mp) Console.WriteLine($"made-up {mp.Name}: picked={Pads.MenuButton} menu={Pads.MenuMode(mp)} also={Pads.AlsoMode(mp)}");
            foreach (var p in Pads.List.Where(p => p.Handle == IntPtr.Zero)) Console.WriteLine($"NOT OPENED: {p.Name}: {p.OpenError}");
            if (Pads.Compat) Console.WriteLine("compatibility: on (SDL HIDAPI off)");
            if (args.Contains("--report")) Console.WriteLine("report: " + Setup.PadReport.Write());   // oasis-play pads --report: the same file as "Save a controller report"
            Pads.Shutdown(); return 0;
        }
        // (test: OASIS_RENDER=glx|egl|vulkan|software picks how Linux draws the screen; the game browser's speed test measures each)
        var rm = Environment.GetEnvironmentVariable("OASIS_RENDER");
        var x11 = rm switch { "glx" => new[] { X11RenderingMode.Glx }, "egl" => new[] { X11RenderingMode.Egl }, "vulkan" => new[] { X11RenderingMode.Vulkan, X11RenderingMode.Glx }, "software" => new[] { X11RenderingMode.Software }, _ => null };
        // the game browser: EGL (the graphics card) first, the processor only when there is none. Avalonia's own choice on Linux is GLX,
        // which crashed or fell back to the processor on the test PC: 176 ms a frame at 1080p there, 18.5 ms with EGL (2026-12-08)
        if (x11 == null && args.FirstOrDefault() == "library") x11 = new[] { X11RenderingMode.Egl, X11RenderingMode.Software };
        var code = AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace()
            .With(Graphics(args))
            .With(x11 != null ? new X11PlatformOptions { RenderingMode = x11 } : new X11PlatformOptions())
            // our own font, also on a system with no fonts of its own; Arabic letters always from it (Ui.Font: English in Segoe UI Variable)
            .With(new FontManagerOptions { DefaultFamilyName = Ui.OwnFont, FontFallbacks = new[] { new FontFallback { FontFamily = new FontFamily(Ui.OwnFont) } } })
            .ConfigureFonts(fm => fm.AddFontCollection(new Ui.OwnFonts()))
            .StartWithClassicDesktopLifetime(args);
        return args.FirstOrDefault() == "updateask" ? code : 0;   // (the update question's answer: 10 = put it in now; the rest end with 0 as before)
    }
}
