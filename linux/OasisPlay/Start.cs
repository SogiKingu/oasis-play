// "Oasis Play" (oasis-play play): a downloaded update goes in, then the games at once (oasis-play library --start, in its own process: it
// draws with the graphics card, Program.Main; ES-DE is no longer opened). What the start does behind them: Library/StartSteps.cs, as on
// Windows. Until 0.29 the games came up blurred on Linux and waited for all of it (up to a minute with a slow cloud).
using System.Diagnostics;
using System.Runtime.InteropServices;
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
    /// the program starts again as its new version: that one takes the lock
    public static void DropLock() { held?.Dispose(); held = null; }
    /// only one start at a time: false when another one is still getting ready (a double-click twice)
    /// (.NET locks the file for the other processes while it is open; it goes when this program ends, also after a crash)
    public static bool TakeLock()
    {
        try { Directory.CreateDirectory(Paths.Config); held = new FileStream(Path.Combine(Paths.Config, "starting.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); return true; }
        catch (IOException) { return false; }
        catch { return true; }   // (no lock possible: start anyway)
    }

    /// a downloaded Oasis Play goes in: one at a time, here (Main "play") or after the games closed (ApplyAfter). An opening waits for the other one
    public static bool PutIn(bool open)
    {
        FileStream? l = null;
        for (var t = Stopwatch.StartNew(); l == null; Thread.Sleep(100))
            try { Directory.CreateDirectory(Paths.Config); l = new FileStream(Path.Combine(Paths.Config, "updating.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) { if (!open || t.Elapsed.TotalSeconds > 60) return false; }
            catch { break; }
        using (l) return Setup.SelfUpdate.Staged() != null && (open || !BrowserOpen()) && Setup.SelfUpdate.Install();
    }
    /// oasis-play apply --wait <pid> (Library's ApplyOnClose, as StartGames.exe apply on Windows): the games closed, a downloaded version goes
    /// in behind them and they stay closed. What of this program is still at work (the cheat lists, the saves on their way) ends first: it
    /// reads its own file while it runs. Not done in two minutes, or the games opened again: the next opening puts it in
    public static void ApplyAfter(int pid)
    {
        for (var t = Stopwatch.StartNew(); t.Elapsed.TotalSeconds < 120; Thread.Sleep(300))
        {
            if (Setup.SelfUpdate.Staged() == null) return;
            if (Directory.Exists("/proc/" + pid) || Others()) continue;
            Ui.Log("update: the games are closed: " + (PutIn(false) ? "in" : "not in")); return;
        }
        Ui.Log("update: Oasis Play is still in use: it goes in the next time it opens");
    }
    static bool Others()
    {
        var me = Environment.ProcessId.ToString(); var app = Paths.Real(Path.Combine(Paths.Root, "Tools", "oasis-play"));   // (/home is a link on Bazzite)
        return Directory.GetDirectories("/proc").Any(d => { try { return char.IsDigit(Path.GetFileName(d)[0]) && Path.GetFileName(d) != me && File.ResolveLinkTarget(Path.Combine(d, "exe"), false)?.FullName is { } x && (x == app || x == app + " (deleted)"); } catch { return false; } });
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
    /// the icon again while the games are open: they come to the front, as on Windows (LibraryJobs.cs StartOnce)
    public static void Front()
    {
        bool ok = false; try { ok = XFront.Raise("oasis-play", "Oasis Play"); } catch (Exception e) { Ui.Log("play: to the front: " + e.Message); }
        Ui.Log("play: open already" + (ok ? ": brought to the front" : ""));
    }

    /// "your saves are on a drive that isn't connected" on the card over the games (LibraryStarting.cs DriveCard): it waits for the player, or
    /// for the drive itself
    public static void AskDrive(Action<string> say, Action<int> ask, Func<string?> answer)
    {
        Setup.SaveDrive.Run(Ui.Log);
        if (!Setup.SaveConflicts.TakeAway() || !Setup.SaveDrive.StillAway()) return;
        Ui.Log("saves drive: not connected, asked");
        for (int n = 1; ; n++)
        {
            ask(n); string? a = null;
            while (a == null && Setup.SaveDrive.StillAway()) { Thread.Sleep(300); a = answer(); }
            bool still = Setup.SaveDrive.StillAway(); Ui.Log($"saves drive: {a ?? "connected by itself"}, {(still ? "not there" : "there")}");
            if (still && a == "retry") continue;
            ask(0); say(still ? Tr("جاري التجهيز …", "Getting ready …") : Tr("جاري إرجاع ملفات الحفظ …", "Bringing your saves back …"));
            if (!still) Setup.SaveDrive.Run(Ui.Log);
            break;
        }
    }
    /// ES-DE's look (0.23.1): its theme folder is not used any more, the game browser has its pictures in Tools/esde-theme. Ours
    /// (linear-plus-es-de) is removed, a theme the person added goes to Backup/ES-DE themes; the rest of ES-DE/ES-DE stays.
    /// Only once the browser's own pictures are there (SelfUpdate.Theme just above).
    public static void RemoveEsdeThemes()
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
    /// the games, in their own process (it draws with the graphics card), sharp and playable at once, as on Windows: this one ends. What it did
    /// before the games opened runs behind them now (Steps); more: where to open them (after an update: the same system and game)
    public static void Browser(string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "library", "--start" } };
            foreach (var n in new[] { "--at", "--game-file" }) if (args.SkipWhile(a => a != n).Skip(1).FirstOrDefault() is { Length: > 0 } x) { psi.ArgumentList.Add(n); psi.ArgumentList.Add(x); }
            Process.Start(psi);
        }
        catch (Exception e) { Ui.Log("browser: " + e.Message); }
    }
}

/// another program's window to the front, asked of the window manager the way a taskbar asks (X11, which our windows use on Wayland too):
/// a program that asks for itself may be refused, or only blinks
static class XFront
{
    const string X = "libX11.so.6";
    [DllImport(X)] static extern nint XOpenDisplay(nint name);
    [DllImport(X)] static extern int XCloseDisplay(nint d);
    [DllImport(X)] static extern nint XDefaultRootWindow(nint d);
    [DllImport(X)] static extern nint XInternAtom(nint d, string name, bool only);
    [DllImport(X)] static extern int XGetWindowProperty(nint d, nint w, nint prop, nint off, nint len, bool del, nint type, out nint aType, out int format, out nint n, out nint after, out nint data);
    [DllImport(X)] static extern int XFree(nint p);
    [DllImport(X)] static extern int XSendEvent(nint d, nint w, bool prop, nint mask, nint[] ev);
    [DllImport(X)] static extern int XSync(nint d, bool discard);
    [DllImport(X)] static extern nint XSetErrorHandler(Handler h);
    delegate int Handler(nint d, nint e);
    static readonly Handler quiet = (_, _) => 0;   // (a window that closes while it is looked at would end this program)

    static T? Prop<T>(nint d, nint w, string name, Func<nint, int, T> read) where T : class
    {
        if (XGetWindowProperty(d, w, XInternAtom(d, name, false), 0, 4096, false, 0, out _, out _, out var n, out _, out var p) != 0 || p == 0) return null;
        try { return n > 0 ? read(p, (int)n) : null; } finally { XFree(p); }
    }
    static nint[]? Longs(nint d, nint w, string name) => Prop(d, w, name, (p, n) => { var a = new nint[n]; Marshal.Copy(p, a, 0, n); return a; });
    public static bool Raise(string program, string title)
    {
        var d = XOpenDisplay(0); if (d == 0) return false;
        try
        {
            XSetErrorHandler(quiet); var root = XDefaultRootWindow(d);
            foreach (var w in Longs(d, root, "_NET_CLIENT_LIST") ?? Array.Empty<nint>())
            {
                if (Prop(d, w, "_NET_WM_NAME", Marshal.PtrToStringUTF8) != title || Prop(d, w, "WM_CLASS", Marshal.PtrToStringUTF8)?.Split('\0')[0] != program) continue;   // (Avalonia gives its windows no process number)
                // XClientMessageEvent (33): window, _NET_ACTIVE_WINDOW, 32 bits; 2: asked by a taskbar
                var ev = new nint[24]; ev[0] = 33; ev[2] = 1; ev[3] = d; ev[4] = w; ev[5] = XInternAtom(d, "_NET_ACTIVE_WINDOW", false); ev[6] = 32; ev[7] = 2;
                XSendEvent(d, root, false, (1 << 20) | (1 << 19), ev); XSync(d, false); return true;
            }
            return false;
        }
        finally { XCloseDisplay(d); }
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
        Background = new SolidColorBrush(Skin.Parse(Ui.Day ? "#F4F1EC" : "#0D0F13"));
        static Bitmap? Pic(string n) { try { return new Bitmap(AssetLoader.Open(new Uri($"avares://oasis-play/Setup/{n}"))); } catch { return null; } }
        var grid = new Grid();
        if (Skin.Art(Ui.Day) is { } bg) grid.Children.Add(new Image { Source = bg, Stretch = Stretch.UniformToFill });
        bool day = Ui.Day;
        grid.Children.Add(new Border { Background = new SolidColorBrush(day ? Color.FromArgb(120, 250, 247, 242) : Color.FromArgb(150, 13, 15, 19)) });   // (by day a light veil: the dark one made the picture a muddy grey)
        var sp = new StackPanel { Width = 900, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        // the redesign's n4 picture: the icon, the name as drawn (brand-night.webp), the Arabic name in teal, a bar that runs and the step under it
        if (Skin.Brand(day) is { } logo) sp.Children.Add(new Border { Width = 220, Height = 220, CornerRadius = new CornerRadius(48), ClipToBounds = true, Margin = new Thickness(0, 0, 0, 34), HorizontalAlignment = HorizontalAlignment.Center, Child = new Image { Source = logo, Stretch = Stretch.UniformToFill } });
        if (Skin.Wordmark(day) is { } brand) sp.Children.Add(new Image { Source = brand, Height = 88, HorizontalAlignment = HorizontalAlignment.Center });
        else sp.Children.Add(new TextBlock { Text = "Oasis Play", FontSize = 76, FontWeight = FontWeight.SemiBold, Foreground = day ? new SolidColorBrush(Skin.Parse("#1A1D25")) : Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
        sp.Children.Add(new TextBlock { Text = "واحة الألعاب", FontSize = 40, FontWeight = FontWeight.Medium, Foreground = new SolidColorBrush(Skin.Parse(Ui.Day ? "#B85A0C" : "#FFB062")), HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.RightToLeft, Margin = new Thickness(0, 14, 0, 0) });
        run = new Border { Width = 260, Height = 10, CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Left,
            Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative), GradientStops = { new GradientStop(Skin.Parse("#FFC98C"), 0), new GradientStop(Skin.Parse("#F09A4A"), 1) } } };
        sp.Children.Add(new Border { Width = 420, Height = 10, CornerRadius = new CornerRadius(5), ClipToBounds = true, Background = new SolidColorBrush(Color.Parse(day ? "#26000000" : "#26FFFFFF")), Margin = new Thickness(0, 64, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, Child = run });
        status = new TextBlock { FontSize = 24, Foreground = new SolidColorBrush(day ? Skin.Parse("#565C6A") : Color.Parse("#A3ACC0")), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0), FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft };
        sp.Children.Add(status);
        // Ramadan (Season.cs): "رمضان كريم" under the names, and two lanterns hanging at the top corners (added below)
        bool ramadan = Season.Ramadan();
        if (ramadan) sp.Children.Insert(2, new TextBlock { Text = Tr("رمضان كريم", "Ramadan Kareem"), FontSize = 34, FontWeight = FontWeight.Medium, Foreground = Ui.B(day ? "#8A5A00" : "#FFD678"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0), FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft });
        // the same look on a 1080p or a 4K screen, and on a handheld's small one
        if (ramadan && Pic("ramadan-lantern.webp") is { } lan)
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
