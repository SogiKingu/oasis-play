// Oasis Play's own game browser (phase 0: next to ES-DE, to try it; ES-DE stays what the "Oasis Play" icon opens).
//   oasis-play library [--theme <id>] [--root <dir>] [--lang ar|en] [--size 1920x1080]
//     [--at <system>] [--open] [--game <n>]      start on a system (and its games), on a game
//     [--shot <png>] [--shot-wait <ms>]           a picture of the screen, then close
//     [--bench <n>] [--bench-out <json>]          speed test: a made-up system with n games and covers, scrolled by itself, numbers in a file
// A controller (every pad, SDL) or the keyboard: arrows move, ✕ / Enter opens and starts, ○ / Esc goes back, □ / Tab changes the theme.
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

public sealed class LibraryWindow : Window
{
    readonly LibraryView v = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    List<Theme> themes = new();
    long loadMs;
    Process? running;
    DateTime last = DateTime.Now;
    // a held direction repeats (after 0.35 s, faster after 1.5 s); the stick counts as the arrows
    int heldBtn = -1; DateTime heldSince, heldLast;
    static string Arg(string n) => App.Args.SkipWhile(a => a != n).Skip(1).FirstOrDefault() ?? "";

    public static void Start(IClassicDesktopStyleApplicationLifetime d)
    {
        if (Arg("--root") is { Length: > 0 } r) Paths.RootOverride = r;
        var err = Pads.Init(); Ui.Log("library: SDL " + (err ?? "ok"));
        Prompts.Set = Pads.PromptSet(Pads.LeaderPad());
        var w = new LibraryWindow(); d.MainWindow = w; w.Show();
        w.Closed += (_, _) => Pads.Shutdown();
    }

    LibraryWindow()
    {
        Title = "Oasis Play"; FontFamily = Ui.Font; Background = Brushes.Black;
        SystemDecorations = SystemDecorations.None; CanResize = false;
        var size = System.Text.RegularExpressions.Regex.Match(Arg("--size"), @"^(\d+)x(\d+)$");
        if (size.Success) { Width = int.Parse(size.Groups[1].Value); Height = int.Parse(size.Groups[2].Value); WindowStartupLocation = WindowStartupLocation.CenterScreen; }
        else WindowState = WindowState.FullScreen;
        Content = v; FlowDirection = FlowDirection.LeftToRight;   // (the view mirrors itself in Arabic)

        themes = Library.Theme.All();
        var want = Arg("--theme"); v.Th = Library.Theme.Load(want != "" ? want : Library.Theme.Chosen());
        var (list, ms) = LibData.Load(); loadMs = ms; v.Systems = list;
        if (int.TryParse(Arg("--bench"), out var n) && n > 0)
        {
            v.Systems.Insert(0, LibData.Bench(n, Ui.Log)); v.Sys = 0; v.InGames = true;
        }
        Ui.Log($"library: {v.Systems.Count} systems, {v.Systems.Sum(s => s.Games.Count)} games in {ms} ms, theme {v.Th.Id}");
        if (Arg("--at") is { Length: > 0 } at) { int i = v.Systems.FindIndex(s => s.Name == at); if (i >= 0) v.Sys = i; }
        if (App.Args.Contains("--open") && v.Systems.Count > 0 && !v.Systems[v.Sys].Tile) v.InGames = true;
        if (int.TryParse(Arg("--game"), out var g)) v.Game = g;
        v.SysPos = v.Sys; v.SysRow = v.SysRowTarget(); v.GamePos = v.GameTarget();
        SetHelp();

        Images.Ready = () => v.InvalidateVisual();
        timer.Tick += (_, _) => Tick();
        Opened += (_, _) =>
        {
            Pads.Poll(); timer.Start(); Activate(); v.Focus();
            if (Arg("--bench") != "") Bench.Run(this, v, loadMs); else Shot.After(this);
        };
        Closed += (_, _) => { timer.Stop(); Images.Ready = null; };
        v.Focusable = true;   // (the keys come to the browser's picture, the only thing in the window)
        Activated += (_, _) => Ui.Log("library: window active"); Deactivated += (_, _) => Ui.Log("library: window not active");
        AddHandler(KeyDownEvent, (object? _, KeyEventArgs e) =>
        {
            int b = e.Key switch
            {
                Key.Left => Pads.Left, Key.Right => Pads.Right, Key.Up => Pads.Up, Key.Down => Pads.Down,
                Key.Enter or Key.Space => Pads.South, Key.Escape or Key.Back => Pads.East, Key.Tab => Pads.West,
                Key.PageUp => Pads.L1, Key.PageDown => Pads.R1, Key.F1 => Pads.Start, _ => -1
            };
            if (b >= 0) { Press(b); e.Handled = true; }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    // ---------------- every 16 ms: the controller, and the moves drawn smoothly
    void Tick()
    {
        var now = DateTime.Now; double gap = (now - last).TotalMilliseconds; TickGapMax = Math.Max(TickGapMax, gap); double dt = Math.Min(0.1, gap / 1000); last = now;
        var tsw = Stopwatch.StartNew();
        if (running == null && v.Busy == null && !NoPads)
        {
            int b = Pads.Poll();   // (reads the controllers once; the checks below use what it read)
            if (b >= 0) { Press(b % 100); if (b % 100 is >= Pads.Up and <= Pads.Right or Pads.L1 or Pads.R1) { heldBtn = b % 100; heldSince = heldLast = now; } }
            // the left stick as the arrows (pushed past half)
            int Ax(int a, bool min) { int r = 0; foreach (var p in Pads.List) { int x = Pads.Axis(p, a); if (min ? x < r : x > r) r = x; } return r; }
            bool Held(int btn) { foreach (var p in Pads.List) if (Pads.Held(p, btn)) return true; return false; }
            int stick = Ax(0, true) < -16000 ? Pads.Left : Ax(0, false) > 16000 ? Pads.Right : Ax(1, true) < -16000 ? Pads.Up : Ax(1, false) > 16000 ? Pads.Down : -1;
            if (stick >= 0 && heldBtn != stick && !Held(stick)) { Press(stick); heldBtn = stick; heldSince = heldLast = now; }
            if (heldBtn >= 0)
            {
                bool still = Held(heldBtn) || stick == heldBtn;
                if (!still) heldBtn = -1;
                else
                {
                    double held = (now - heldSince).TotalSeconds, every = held > 1.5 ? 0.035 : 0.08;
                    if (held > 0.35 && (now - heldLast).TotalSeconds >= every) { Press(heldBtn); heldLast = now; }
                }
            }
        }
        double padMs = tsw.Elapsed.TotalMilliseconds; PadMsMax = Math.Max(PadMsMax, padMs); PadMsSum += padMs; Ticks++;
        // follow the choice (a little each frame: quick, never a jump)
        bool moving = false;
        double k = Math.Min(1, dt * 16);
        if (v.Systems.Count > 0)
        {
            double d = v.Sys - v.SysPos;
            if (v.Th.SystemsLayout == "carousel") { int n = v.Systems.Count; d = ((d % n) + n * 1.5) % n - n / 2.0; }   // (round the shortest way)
            if (Math.Abs(d) > 0.001) { v.SysPos += Math.Abs(d) < 0.01 ? d : d * k; moving = true; } else v.SysPos = v.Sys;
            double st = v.SysRowTarget(), sd = st - v.SysRow;
            if (Math.Abs(sd) > 0.001) { v.SysRow += Math.Abs(sd) < 0.01 ? sd : sd * k; moving = true; } else v.SysRow = st;
            double gt = v.GameTarget(), gd = gt - v.GamePos;
            if (Math.Abs(gd) > 0.001) { v.GamePos += Math.Abs(gd) < 0.01 ? gd : gd * k; moving = true; } else v.GamePos = gt;
        }
        // the description scrolls: a frame now and then is enough (4 a second)
        bool desc = v.InGames && v.Th.GamesLayout == "list" && (now - v.GameSince).TotalSeconds > 4.5 && now.Millisecond / 250 != lastQuarter;
        lastQuarter = now.Millisecond / 250;
        if (moving || desc || Bench.On || (v.InGames && v.Settled && !v.DrewSettled)) v.InvalidateVisual();
    }
    int lastQuarter;
    static double PadMsMax, PadMsSum, TickGapMax; static int Ticks;   // (the speed test: how long reading the controllers takes)
    static readonly bool NoPads = Environment.GetEnvironmentVariable("OASIS_LIB_NOPADS") == "1";

    // ---------------- a button
    public void Press(int b)
    {
        if (v.Systems.Count == 0) { if (b == Pads.East) Close(); return; }
        bool rtl = !Lang.En;
        // left / right as seen on the screen: in Arabic the next one is on the left
        int Side(int btn) => btn == Pads.Right ? (rtl ? -1 : 1) : btn == Pads.Left ? (rtl ? 1 : -1) : 0;
        var s = v.Systems[v.Sys];
        if (!v.InGames)
        {
            int n = v.Systems.Count;
            if (v.Th.SystemsLayout == "grid")
            {
                const int cols = LibraryView.SysCols;
                int to = v.Sys + Side(b) + (b == Pads.Down ? cols : b == Pads.Up ? -cols : 0);
                if (to != v.Sys && to >= 0 && to < n) v.Sys = to;
            }
            else if (Side(b) != 0 || b is Pads.L1 or Pads.R1) v.Sys = ((v.Sys + (Side(b) != 0 ? Side(b) : b == Pads.R1 ? 1 : -1)) % n + n) % n;
            if (b == Pads.South) Open(s);
            else if (b == Pads.East) { /* the first screen: Back does nothing (Exit is a tile, like ES-DE) */ }
        }
        else
        {
            int count = s.Games.Count, g = v.Game, to = g;
            if (v.Th.GamesLayout == "grid")
            {
                int c = v.Cols;
                to = g + Side(b) + (b == Pads.Down ? c : b == Pads.Up ? -c : 0) + (b == Pads.R1 ? c * v.GridRows : b == Pads.L1 ? -c * v.GridRows : 0);
                to = Math.Clamp(to, 0, count - 1);
            }
            else
            {
                int page = v.ListRows;
                if (b == Pads.Down) to = g + 1 >= count ? 0 : g + 1;          // (round from the end to the start, like ES-DE)
                else if (b == Pads.Up) to = g - 1 < 0 ? count - 1 : g - 1;
                else if (b is Pads.R1 || Side(b) == 1) to = Math.Min(count - 1, g + page);
                else if (b is Pads.L1 || Side(b) == -1) to = Math.Max(0, g - page);
            }
            if (to != g) { v.Game = to; v.GameSince = DateTime.Now; }
            if (b == Pads.South && v.CurGame is { } game) Play(s, game);
            else if (b == Pads.East) { v.InGames = false; SetHelp(); }
        }
        if (b == Pads.West) NextTheme();
        v.InvalidateVisual();
    }

    void Open(LibSystem s)
    {
        if (s.Name == "exit") { Close(); return; }
        if (s.Name == "settings") { Run(Lang.Tr("يفتح الإعدادات...", "Opening Settings..."), SettingsCommand()); return; }
        if (s.Name == "players") { Run(Lang.Tr("يفتح اختيار اللاعب...", "Opening players..."), PlayersCommand()); return; }
        v.InGames = true; v.GameSince = DateTime.Now; v.GamePos = v.GameTarget(); SetHelp();
    }
    static (string, List<string>)? SettingsCommand()
    {
        if (OperatingSystem.IsWindows()) return ("powershell.exe", new() { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", Path.Combine(Paths.Root, "Tools", "Setup", "Install.ps1"), "-Settings" });
        return (Environment.ProcessPath!, new() { "settings" });
    }
    static (string, List<string>)? PlayersCommand() => OperatingSystem.IsWindows() ? null : (Environment.ProcessPath!, new() { "who" });

    /// a game: its system's command from es_systems.xml, %ROM% and the other names filled in
    void Play(LibSystem s, LibGame g)
    {
        if (s.Name == "bench") return;
        var cmd = s.Command.Replace("%ESPATH%", Path.Combine(Paths.Root, "ES-DE")).Replace("%ROMPATH%", Paths.Games);
        var parts = Split(cmd); if (parts.Count == 0) { Ui.Log($"library: {s.Name} has no command"); return; }
        var args = parts.Skip(1).Select(a => a.Replace("%ROM%", g.File).Replace("%ROMRAW%", g.File).Replace("%BASENAME%", Path.GetFileNameWithoutExtension(g.File))).ToList();
        Run(Lang.Tr($"يشغّل {g.Name}...", $"Starting {g.Name}..."), (parts[0], args));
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
    /// starts it, says so over the screen, waits for it to close, then back to the browser (the controller is ignored meanwhile)
    void Run(string say, (string file, List<string> args)? what)
    {
        if (what is not { } w) { v.Busy = Lang.Tr("هذا يجي في المرحلة الجاية", "This comes in the next phase"); v.InvalidateVisual(); DispatcherTimer.RunOnce(() => { v.Busy = null; v.InvalidateVisual(); }, TimeSpan.FromSeconds(2)); return; }
        try
        {
            var psi = new ProcessStartInfo(w.file) { UseShellExecute = false }; foreach (var a in w.args) psi.ArgumentList.Add(a);
            Ui.Log($"library: start {w.file} {string.Join(' ', w.args)}");
            running = Process.Start(psi); v.Busy = say; v.InvalidateVisual();
            var p = running;
            _ = Task.Run(() => { try { p?.WaitForExit(); } catch { } Dispatcher.UIThread.Post(() => { running = null; v.Busy = null; Pads.Poll(); Activate(); v.Focus(); v.InvalidateVisual(); }); });
            DispatcherTimer.RunOnce(() => { if (running != null) { v.Busy = null; v.InvalidateVisual(); } }, TimeSpan.FromSeconds(6));   // (the game is up by then: no words over the browser behind it)
        }
        catch (Exception e) { Ui.Log("library: start failed: " + e.Message); running = null; v.Busy = null; }
    }

    void NextTheme()
    {
        if (themes.Count < 2) return;
        int i = themes.FindIndex(t => t.Id == v.Th.Id); v.Th = themes[(i + 1) % themes.Count];
        try { File.WriteAllText(Path.Combine(Paths.Root, "Tools", "library-theme.txt"), v.Th.Id); } catch { }
        v.SysPos = v.Sys; v.GamePos = v.GameTarget(); SetHelp();
    }

    void SetHelp()
    {
        v.Help = v.InGames
            ? new() { ("✕", Lang.Tr("العب", "Play")), ("○", Lang.Tr("رجوع", "Back")), ("L1/R1", Lang.Tr("صفحة", "Page")), ("□", Lang.Tr("الثيم: ", "Theme: ") + v.Th.Name) }
            : new() { ("✕", Lang.Tr("افتح", "Open")), ("□", Lang.Tr("الثيم: ", "Theme: ") + v.Th.Name) };
    }

    // ================= the speed test (library --bench N): numbers for the report
    static class Bench
    {
        public static bool On;
        public static void Run(LibraryWindow w, LibraryView v, long loadMs)
        {
            On = true; var orig = v.Th.GamesLayout;   // (the picture at the end: in the theme's own layout)
            var start = Process.GetCurrentProcess().StartTime; double firstMs = (DateTime.Now - start).TotalMilliseconds;
            var res = new JsonObject { ["games"] = v.Systems[0].Games.Count, ["systems"] = v.Systems.Count - 1, ["loadMs"] = loadMs, ["openMs"] = Math.Round(firstMs), ["os"] = Environment.OSVersion.ToString(), ["cpus"] = Environment.ProcessorCount };
            var steps = new List<(string name, string layout, int btn, int times, int everyMs)>
            {
                ("list-scroll", "list", Pads.Down, 400, 16),      // held down, as fast as a frame
                ("list-pages", "list", Pads.R1, 60, 60),
                ("grid-scroll", "grid", Pads.Down, 200, 16),
                ("grid-next", "grid", Lang.En ? Pads.Right : Pads.Left, 300, 16),   // (the next cover: on the left in Arabic)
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
                        ["maxMs"] = f.Count > 0 ? Math.Round(f[^1], 1) : 0, ["over33ms"] = f.Count(x => x > 33.4), ["renderMaxMs"] = Math.Round(v.RenderMsMax, 1),
                        ["padMsMax"] = Math.Round(PadMsMax, 1), ["padMsAvg"] = Ticks > 0 ? Math.Round(PadMsSum / Ticks, 2) : 0, ["ticks"] = Ticks, ["tickGapMaxMs"] = Math.Round(TickGapMax, 1),
                    };
                }
                stepI++; frames.Clear(); v.RenderMsMax = 0; done = 0; PadMsMax = PadMsSum = 0; Ticks = 0; TickGapMax = 0;
                if (stepI >= steps.Count) { Finish(); return; }
                v.Th.GamesLayout = steps[stepI].layout; v.Game = 0; v.GamePos = 0; v.InvalidateVisual();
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
                if (Shot.File is { } f) { v.Th.GamesLayout = orig; v.Game = 37; v.GamePos = v.GameTarget(); v.InvalidateVisual(); DispatcherTimer.RunOnce(() => { Shot.Save(w, f); w.Close(); }, TimeSpan.FromSeconds(2)); }
                else w.Close();
            }
            DispatcherTimer.RunOnce(NextStep, TimeSpan.FromSeconds(1.5));
        }
    }
}
