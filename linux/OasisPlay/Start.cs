// "Oasis Play" (oasis-play play): the start screen right away, the steps before the games behind it, then Oasis Play's own game
// browser (oasis-play library, in its own process: it draws with the graphics card, Program.Main; ES-DE is no longer opened)
// (the same as Windows' Start-Games.ps1). Before it, nothing was on the screen while the saves came from the cloud and the
// game lists were made (up to a minute): a second click looked needed and started everything twice.
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace OasisPlay;

public static class Start
{
    static FileStream? held;
    /// only one start at a time: false when another one is still getting ready (a double-click twice)
    /// (.NET locks the file for the other processes while it is open; it goes when this program ends, also after a crash)
    public static bool TakeLock()
    {
        try { Directory.CreateDirectory(Paths.Config); held = new FileStream(Path.Combine(Paths.Config, "starting.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); return true; }
        catch (IOException) { return false; }
        catch { return true; }   // (no lock possible: start anyway)
    }

    /// the games already open (the game browser, or ES-DE of an older Oasis Play): nothing to start
    public static bool EsDeOpen()
    {
        var me = Environment.ProcessId.ToString();
        try
        {
            foreach (var d in Directory.GetDirectories("/proc"))
            {
                var id = Path.GetFileName(d); if (!char.IsDigit(id[0]) || id == me) continue;
                string cmd; try { cmd = File.ReadAllText(Path.Combine(d, "cmdline")).Replace('\0', ' '); } catch { continue; }
                if (cmd.Contains(Paths.EsDe) || (cmd.Contains("--home " + Path.Combine(Paths.Root, "ES-DE")) && !cmd.Contains("oasis-play"))) return true;
            }
        }
        catch { }
        return BrowserOpen();
    }
    /// the game browser open (oasis-play library)
    public static bool BrowserOpen()
    {
        var me = Environment.ProcessId.ToString();
        try
        {
            foreach (var d in Directory.GetDirectories("/proc"))
            {
                var id = Path.GetFileName(d); if (!char.IsDigit(id[0]) || id == me) continue;
                try { var a = File.ReadAllText(Path.Combine(d, "cmdline")).Split('\0', StringSplitOptions.RemoveEmptyEntries); if (a.Length > 1 && a[0].EndsWith("oasis-play") && a[1] == "library") return true; } catch { }
            }
        }
        catch { }
        return false;
    }

    /// everything before the games (say: the line under the logo; show(false): the screen steps aside for "What's new" and "Who are you?")
    public static void Steps(string[] args, Action<string> say, Action<bool> show)
    {
        try { Setup.EmuUpdate.Install(); } catch (Exception e) { Ui.Log("emulators: " + e.Message); }   // new emulator versions downloaded last time
        // the games screen's look of this version (after an update: pictures of new tiles, sharper pictures), once, at most two minutes
        Setup.AppIcons.Refresh(Paths.Root);   // (an update with new icons)
        if (Setup.SelfUpdate.ThemeOld()) { say(Tr("جاري تحديث شكل شاشة الألعاب …", "Updating the look of the games screen …")); try { Task.Run(Setup.SelfUpdate.Theme).Wait(TimeSpan.FromSeconds(120)); } catch (Exception e) { Ui.Log("theme: " + e.Message); } }
        else Setup.SelfUpdate.DropStagedTheme();   // the theme an update brought, not needed (the same look as before)
        RemoveEsdeThemes();
        // the newer saves from the backup folder or the cloud (another PC played), before the games open (at most a minute: no internet, it goes on)
        PlayMode.Exit();   // left on by a launcher stopped halfway: back now, no game runs yet
        Desktop.StopScreen();   // (and its "the game on Oasis Play's screen" in KWin)
        say(Tr("جاري جلب أحدث ملفات الحفظ …", "Getting the newest saves …"));
        try { Task.Run(Setup.SaveBackup.Start).Wait(TimeSpan.FromSeconds(60)); } catch (Exception e) { Ui.Log("saves: " + e.Message); }
        // the drive the saves are on is not connected: asked, before the settings guard and the games make new saves
        try { AskDrive(say); } catch (Exception e) { Ui.Log("saves drive: " + e.Message); }
        // a save changed here and on another device before they synced (Setup/SaveConflicts.cs): said once, for 7 seconds
        if (Setup.SaveConflicts.TakeNotice() is { } cn) { say(cn); Thread.Sleep(7000); }
        // after an update: what is new, once (any button closes it)
        if (File.Exists(Setup.SelfUpdate.FlagFile)) { show(false); try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "whatsnew" } })!.WaitForExit(); } catch (Exception e) { Ui.Log("what's new: " + e.Message); } show(true); }
        say(Tr("جاري تجهيز الإعدادات …", "Checking the settings …"));
        Guard.Run();
        try { Ui.Log(Setup.SteamShortcut.GuideOff()); } catch (Exception e) { Ui.Log("steam guide: " + e.Message); }   // the PlayStation / Xbox button no longer opens Steam over a game
        say(Tr("جاري تجهيز قائمة الألعاب …", "Getting the game list ready …"));
        try { Setup.GameList.Build(Ui.Log); } catch (Exception e) { Ui.Log("game lists: " + e.Message); }   // new games: in the list with clean names
        try { Setup.Media.Copies(); } catch (Exception e) { Ui.Log("copies: " + e.Message); }   // new translated / modded copies: hidden (the launcher asks which version)
        try { Setup.GameList.Labels(Ui.Log); } catch (Exception e) { Ui.Log("labels: " + e.Message); }   // and the game's cover says "مترجمة" / "معدّلة"
        try { Setup.GameList.EsLanguage(); } catch (Exception e) { Ui.Log("language: " + e.Message); }   // ES-DE in this PC's language (changed in Settings)
        // cheats: a new game gets its cheat list, and once a week the newest lists from each emulator's source (in the background, like Windows)
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "cheats", "--auto" } }); } catch (Exception e) { Ui.Log("cheats: " + e.Message); }
        // who plays (Settings > Players, "every player has their own saves" on): their saves in every game until Oasis Play opens again
        Players.SyncTile();   // and the "Switch player" tile in ES-DE while accounts are on
        if (Players.AccountsOn()) { show(false); try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "who" } })!.WaitForExit(); } catch (Exception e) { Ui.Log("who: " + e.Message); } show(true); }
        try { Players.SwapLists(Players.ListsWanted()); } catch (Exception e) { Ui.Log("lists: " + e.Message); }   // their own favorites and last played in ES-DE
        // (the season's look, Ramadan's oasis: the game browser shows it itself, Library/LibraryView.cs)
        // the first start: the controller tried and the menu button picked (once; no controller connected: next time; Setup/PadCheck.cs)
        if (!File.Exists(Setup.PadCheck.DoneFile)) { show(false); try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "padcheck" } })!.WaitForExit(); } catch (Exception e) { Ui.Log("pad check: " + e.Message); } show(true); }
        say(Tr("جاري فتح الألعاب …", "Opening the games …"));
        Browser();
    }
    /// "your saves are on a drive that isn't connected" on the starting card (LibraryStarting.cs DriveChoose): it waits for the player, or for
    /// the drive itself. The card is told by "@drive" + a number (over 1: looked for it, still not there) and answers in a file
    public static string DriveFile => Path.Combine(Paths.Config, "drive-answer.txt");
    static Process? card;
    static void AskDrive(Action<string> say)
    {
        Setup.SaveDrive.Run(Ui.Log);
        if (!Setup.SaveConflicts.TakeAway() || !Setup.SaveDrive.StillAway()) return;
        Ui.Log("saves drive: not connected, asked");
        for (int n = 1; ; n++)
        {
            File.Delete(DriveFile); say("@drive" + n); string a = "";
            while (a == "" && Setup.SaveDrive.StillAway())
            {
                if (card is not { HasExited: false }) return;   // (no card to answer on)
                Thread.Sleep(300); try { if (File.Exists(DriveFile)) a = File.ReadAllText(DriveFile).Trim(); } catch { }
            }
            bool still = Setup.SaveDrive.StillAway(); Ui.Log($"saves drive: {(a == "" ? "connected by itself" : a)}, {(still ? "not there" : "there")}");
            if (still && a == "retry") continue;
            say(still ? Tr("جاري التجهيز …", "Getting ready …") : Tr("جاري إرجاع ملفات الحفظ …", "Bringing your saves back …"));
            if (!still) Setup.SaveDrive.Run(Ui.Log);
            break;
        }
        File.Delete(DriveFile);
    }
    /// ES-DE's look (0.23.1): its theme folder is not used any more, the game browser has its pictures in Tools/esde-theme. Ours
    /// (linear-plus-es-de) is removed, a theme the person added goes to Backup/ES-DE themes; the rest of ES-DE/ES-DE stays.
    /// Only once the browser's own pictures are there (SelfUpdate.Theme just above).
    static void RemoveEsdeThemes()
    {
        // a themes folder next to ES-DE's program (ES-DE/themes, if a player put one there): to Backup as it is
        var prog = Path.Combine(Paths.Root, "ES-DE", "themes");
        if (Directory.Exists(prog) && !File.Exists(Paths.EsDe))
            try
            {
                var bk = Path.Combine(Paths.Root, "Backup", "ES-DE themes"); Directory.CreateDirectory(bk);
                var to = Path.Combine(bk, "from the ES-DE program folder"); if (Directory.Exists(to)) to += " " + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                Directory.Move(prog, to); Ui.Log("ES-DE/themes moved to " + to);
            }
            catch (Exception e) { Ui.Log("ES-DE/themes: " + e.Message); }
        var dir = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "themes");
        if (!Directory.Exists(dir) || !Directory.Exists(Path.Combine(Setup.SelfUpdate.ThemeDir, "system", "metadata"))) return;
        var moved = new List<string>();
        foreach (var t in Directory.EnumerateFileSystemEntries(dir).ToList())
            try
            {
                var name = Path.GetFileName(t);
                if (name == "linear-plus-es-de" || !Directory.Exists(t)) { if (Directory.Exists(t)) Directory.Delete(t, true); else File.Delete(t); }
                else { var bk = Path.Combine(Paths.Root, "Backup", "ES-DE themes"); Directory.CreateDirectory(bk); Directory.Move(t, Path.Combine(bk, name)); moved.Add(name); }
            }
            catch (Exception e) { Ui.Log("ES-DE themes: " + e.Message); }
        try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch { }
        Ui.Log("ES-DE's theme folder removed" + (moved.Count > 0 ? " (to Backup/ES-DE themes: " + string.Join(", ", moved) + ")" : ""));
    }
    /// the game browser, in its own process (this one ends after the start screen)
    static bool libOpen;
    public static void Browser()
    {
        if (libOpen) return;   // (open already, blurred while the steps ran: Run below)
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "library" } }); }
        catch (Exception e) { Ui.Log("browser: " + e.Message); }
    }

    /// the games at once, blurred, with what is being done on their card (Library/LibraryStarting.cs; no start screen of its own any more):
    /// first "A new Oasis Play" on that card, then the steps on their own thread; the program ends once they are done ("@done")
    public static void Run(IClassicDesktopStyleApplicationLifetime d, string[] args)
    {
        d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        if (Shot.File != null) { var sw = new StartWindow(); sw.Show(); sw.Closed += (_, _) => d.Shutdown(); return; }   // (oasis-play play --shot <png>: the old look)
        string status = Path.Combine(Paths.Config, "starting.txt"), ask = Path.Combine(Paths.Config, "update-answer.txt");
        try { Directory.CreateDirectory(Paths.Config); File.WriteAllText(status, ""); File.Delete(ask); } catch { }
        Process? lib = null;
        try
        {
            var si = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "library", "--starting", status, "--worker", Environment.ProcessId.ToString() } };
            if (!args.Contains("--update")) { si.ArgumentList.Add("--ask-update"); si.ArgumentList.Add(ask); }
            card = lib = Process.Start(si); libOpen = lib != null;
        }
        catch (Exception e) { Ui.Log("browser: " + e.Message); }
        void Say(string s) { try { File.WriteAllText(status, s); } catch { } }
        Task.Run(() =>
        {
            try
            {
                // the update question's answer first (now: the games closed themselves; it goes in and Oasis Play starts again)
                string ans = ""; var t0 = DateTime.Now;
                while (libOpen && ans == "" && lib is { HasExited: false } && DateTime.Now - t0 < TimeSpan.FromMinutes(40)) { Thread.Sleep(150); try { if (File.Exists(ask)) ans = File.ReadAllText(ask).Trim(); } catch { } }
                try { File.Delete(ask); } catch { }
                if (ans == "now")
                {
                    try { lib?.WaitForExit(15000); } catch { }
                    if (Setup.SelfUpdate.Install())
                    {
                        var again = new ProcessStartInfo(Path.Combine(Paths.Root, "Tools", "oasis-play")) { UseShellExecute = false };
                        foreach (var a in args) again.ArgumentList.Add(a);
                        Process.Start(again);
                    }
                    else Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "play" } });
                }
                else if (!libOpen || lib is { HasExited: false }) Steps(args, Say, _ => { });
            }
            catch (Exception e) { Ui.Log("start: " + e); }
            Say("@done");
            Dispatcher.UIThread.Post(() => d.Shutdown());
        });
    }
}

/// the start screen: the night desert (no lake or palm in it: the icon has them), the program's icon, its names and what is being done (the same as Windows)
public class StartWindow : Window
{
    readonly TextBlock status; readonly Border run;   // run: the sand piece that goes along the bar while it works
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    int tick;
    public StartWindow()
    {
        Title = "Oasis Play"; SystemDecorations = SystemDecorations.None; FontFamily = Ui.Font; Displays.Aim(this);
        if (App.FromSteam) { WindowState = WindowState.FullScreen; Topmost = true; }   // from Steam: the whole screen; from the desktop: a window in the middle
        else { Width = 1100; Height = 720; WindowStartupLocation = WindowStartupLocation.CenterScreen; }
        if (App.FromSteam) Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.None);   // (no mouse pointer on the TV; on the desktop it stays)
        Background = new SolidColorBrush(Color.Parse("#0D0F13"));
        static Bitmap? Pic(string n) { try { return new Bitmap(AssetLoader.Open(new Uri($"avares://oasis-play/Setup/{n}"))); } catch { return null; } }
        var grid = new Grid();
        if (Pic(Ui.Day ? "pics/background-day.jpg" : "pics/background-desert.jpg") is { } bg) grid.Children.Add(new Image { Source = bg, Stretch = Stretch.UniformToFill });
        grid.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(150, 13, 15, 19)) });
        var sp = new StackPanel { Width = 900, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        // the redesign's n4 picture: the icon, the name as drawn (brand-night.png), the Arabic name in teal, a bar that runs and the step under it
        if ((Pic("brand-night.png") ?? Pic("oasis-play.png")) is { } logo) sp.Children.Add(new Border { Width = 220, Height = 220, CornerRadius = new CornerRadius(48), ClipToBounds = true, Margin = new Thickness(0, 0, 0, 34), HorizontalAlignment = HorizontalAlignment.Center, Child = new Image { Source = logo, Stretch = Stretch.UniformToFill } });
        if (Pic("pics/wordmark-en.png") is { } brand) sp.Children.Add(new Image { Source = brand, Height = 88, HorizontalAlignment = HorizontalAlignment.Center });
        else sp.Children.Add(new TextBlock { Text = "Oasis Play", FontSize = 76, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
        sp.Children.Add(new TextBlock { Text = "واحة الألعاب", FontSize = 40, FontWeight = FontWeight.Medium, Foreground = new SolidColorBrush(Color.Parse(Ui.Day ? "#B85A0C" : "#FFB062")), HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.RightToLeft, Margin = new Thickness(0, 14, 0, 0) });
        run = new Border { Width = 260, Height = 10, CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Left,
            Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#FFC98C"), 0), new GradientStop(Color.Parse("#F09A4A"), 1) } } };
        sp.Children.Add(new Border { Width = 420, Height = 10, CornerRadius = new CornerRadius(5), ClipToBounds = true, Background = new SolidColorBrush(Color.Parse("#26FFFFFF")), Margin = new Thickness(0, 64, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, Child = run });
        status = new TextBlock { FontSize = 24, Foreground = new SolidColorBrush(Color.Parse("#A3ACC0")), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0), FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft };
        sp.Children.Add(status);
        // Ramadan (Season.cs): "رمضان كريم" under the names, and two lanterns hanging at the top corners (added below)
        bool ramadan = Season.Ramadan();
        if (ramadan) sp.Children.Insert(2, new TextBlock { Text = Tr("رمضان كريم", "Ramadan Kareem"), FontSize = 34, FontWeight = FontWeight.Medium, Foreground = Ui.B("#FFD678"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0), FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft });
        // the same look on a 1080p or a 4K screen, and on a handheld's small one
        if (ramadan && Pic("ramadan-lantern.png") is { } lan)
            foreach (var side in new[] { HorizontalAlignment.Left, HorizontalAlignment.Right })
                grid.Children.Add(new Image { Source = lan, Height = 520, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = side, Margin = side == HorizontalAlignment.Left ? new Thickness(120, 0, 0, 0) : new Thickness(0, 0, 120, 0) });
        grid.Children.Add(new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, MaxHeight = 640, Margin = new Thickness(60), Child = sp });
        Content = grid;
        timer.Interval = TimeSpan.FromMilliseconds(30);
        timer.Tick += (_, _) => { tick++; var x = (tick * 6) % 680 - 260; run.Margin = new Thickness(x, 0, 0, 0); };   // (from out of the bar on one side to out on the other)
        Opened += (_, _) => { timer.Start(); Shot.After(this); };
        Closed += (_, _) => timer.Stop();
        Shot.Away(this); // (offscreen hook)
    }
    public void Say(string s) => status.Text = s;
}
