// What Oasis Play does as it opens, behind the games: one list of steps for Windows and Linux, in one order (the owner, 2026-12-29: a new
// game showed by itself on Linux only, because each system had a list of its own and one was missing a step). A step says what it does on
// each system, or why there is nothing to do there (Not): one written for one system only does not compile.
//   Settings and lists (SettingsSteps): what a game picked at once waits for, then the game lists. Not cut in the middle on Linux when the
//   window goes. The rest (RestSteps): who plays, updates, pictures.
// A step that stays a PowerShell script on Windows, and why:
//   the settings guard   Update-Emulators.ps1 also puts new versions of the emulators in and is what the setup runs: one place writes them
//   the game lists       build-esde.ps1, the setup's own; GameList.Build writes the same lists for Linux (its paths and commands differ)
//   "Who are you?"       the picker is part of the in-game menu there (players.ps1, Menu.cs)
//   the cheats           Update-Cheats.ps1, the setup's and Settings' own (Linux: CheatUpdate.cs)
//   Steam's button, the big screen, a play mode left on: Windows' own switches (steam-guide.ps1, handheld.ps1, play-mode.ps1)
// Tests: OASIS_START_FAKE (LibraryJobs.cs) skips a step by its Fake name.
using System.Diagnostics;
using Avalonia.Threading;
using WinJobs = OasisPlay.Setup.WinJobs;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    /// a step on one system: its work, or (null) why there is none
    sealed record Work(Action? Do, string Why);
    static Work On(Action a) => new(a, "");
    static Work Not(string why) => new(null, why);
    /// Fake: its name in OASIS_START_FAKE (a test: skipped; saves: SaveSync makes its own test)
    sealed record StartStep(string Name, Work Windows, Work Linux, string Fake = "");
    static StartStep Both(string name, Action a, string fake = "") => new(name, On(a), On(a), fake);

    static string GL => Path.Combine(Paths.Root, "Tools", "GameLauncher");
    static string Checking => Lang.Tr("جاري تجهيز الإعدادات …", "Checking the settings …");
    bool startClosed;   // (the window went while the steps run)
    long listsRead;     // the lists as they were read last
    Process? linuxCheats;

    StartStep[] SettingsSteps() => new StartStep[]
    {
        new("emulators downloaded last time", Not("each one goes in while it is closed, also during play (EmuStage, below)"), On(Setup.EmuUpdate.Install), "emulators"),
        new("icons", Not("inside the program's own file"), On(() => Setup.AppIcons.Refresh(Paths.Root))),
        // left on by a launcher stopped halfway: back now, no game runs yet
        new("play mode left on", On(() =>
        {
            if (File.Exists(Path.Combine(GL, "runtime", "play-mode-state.json")))
                WinJobs.PsCommand($". {WinJobs.Q(Path.Combine(GL, "language.ps1"))}; . {WinJobs.Q(Path.Combine(GL, "play-mode.ps1"))}; Exit-PlayMode", 60000, "play mode");
        }), On(PlayMode.Exit), "chores"),
        new("the game's screen left set", Not("no window rule is left there: the launcher moves the game's window itself"), On(() => Desktop.StopScreen())),
        // the drive the saves are on is not connected: asked, before the saves come, the settings guard and the games make new saves
        new("the saves' drive", Not("the emulators and their saves are in Oasis Play's own folder"), On(() =>
            OasisPlay.Start.AskDrive(s => { if (blocking.ContainsKey("drive")) blocking["drive"] = s; blocking["emu"] = s; }, DriveAsk, () => startClosed ? "without" : driveAnswer))),
        Both("saves (on their own thread)", () => { blocking.TryRemove("drive", out _); WholeSync(); }),
        // a handheld with a TV plugged in and "play on the big screen" (Settings > Playing)
        new("big screen", On(() =>
        {
            if (Handheld.Load().Dock != "screen" || !Handheld.HasBattery()) return;   // (a TV plugged in: handheld.ps1 checks)
            WinJobs.PsCommand($". {WinJobs.Q(Path.Combine(GL, "handheld.ps1"))}; $hh = Get-HandheldState {WinJobs.Q(Paths.Root)}; if ($hh.docked) {{ $r = Switch-ToBigScreen; Add-Content {WinJobs.Q(Path.Combine(GL, "updater", "handheld-log.txt"))} \"$(Get-Date -Format s)  big screen: $r\" }}", 30000, "handheld");
        }), Not("done before the window opens (App.cs play, Handheld.BeforeGames): Linux does not move an open window to the new screen"), "handheld"),
        // the emulators' settings guard: a game waits for it, it rewrites their settings
        new("emulators' settings", On(() => EmuGuard(Path.Combine(GL, "updater"))),
            On(() => { blocking["emu"] = Checking; lock (Setup.SaveJob.Gate) OasisPlay.Guard.Run(); }), "emulators"),   // (one at a time with a save from Settings)
        Both("a game may start", () => blocking.TryRemove("emu", out _)),
        // the game lists: this PC's language, new games (a quick look at the files; made again only when they changed), and «مترجمة» / «معدّلة»
        // on the covers. (The copies themselves: hidden by build-esde.ps1 on Windows as it makes the lists)
        Both("language of the lists", () => { lock (Setup.GameList.Gate) Setup.GameList.EsLanguage(); }, "lists"),
        new("game lists", On(() => { if (Setup.GameList.WinBuild()) Ui.Log("start: the games changed: the lists made again"); }),
            On(() => { lock (Setup.GameList.Gate) { Setup.GameList.Build(Ui.Log); Setup.Media.Copies(); Players.SyncTile(); } }), "lists"),
        Both("words on the covers", () => { lock (Setup.GameList.Gate) CoverWords(); }, "lists"),
        Both("lists read again", ReadLists),
    };

    StartStep[] RestSteps(bool who) => new StartStep[]
    {
        // new versions, behind the games. (Linux: the cheats, Oasis Play and the emulators in one process of its own, which goes on when the
        // games close: App.cs "cheats --auto"; --no-saves: WholeSync takes them up)
        new("cheats", On(() => WinJobs.Ps(Path.Combine(GL, "cheats", "Update-Cheats.ps1"), "-Auto", "-Root", Paths.Root)),
            On(() => linuxCheats = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "cheats", "--auto", "--no-saves" } })), "cheats"),
        new("emulator updates", On(() => Behind("emulator updates", () => Setup.EmuStage.Run(s => Notify(s, ms: 10000)))),
            Not("downloaded by the cheats' process, put in as the first step of the next start"), Environment.GetEnvironmentVariable("OASIS_EMU_FAKE") is { Length: > 0 } ? "" : "emulators"),
        new("Oasis Play update", On(() => Behind("Oasis Play update", OwnUpdate)),
            On(() => { if (linuxCheats is { } p) Behind("Oasis Play update", () => { p.WaitForExit(); if (Setup.SelfUpdate.Staged() != null && updateFound?.ready != true) FindUpdate(); }); }),
            Environment.GetEnvironmentVariable("OASIS_UPDATE_SOURCE") is { Length: > 0 } ? "" : "update"),
        // who plays (accounts on): "Who are you?" in its own window over the games, then their favourites and last played
        new("who", On(() => { if (who) WinWho(); }), On(() => { if (who) LinuxWho(); }), "who"),
        Both("the player's lists", () => { lock (Setup.GameList.Gate) Players.SwapLists(Players.ListsWanted()); }, "who"),
        Both("the player's lists read", () => { blocking.TryRemove("who", out _); ReadLists(); }),
        // the PlayStation / Xbox button no longer opens Steam over a game (once per Steam user)
        new("steam guide", On(() =>
        {
            var sg = Path.Combine(Paths.Root, "Tools", "steam-guide.ps1"); bool steam = false;
            try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"); steam = k?.GetValue("SteamPath") is string sp && sp != ""; } catch { }
            if (steam && File.Exists(sg)) WinJobs.PsWait(sg, 120000);
        }), On(() => Ui.Log(Setup.SteamShortcut.GuideOff())), "steam"),
        new("the games screen's pictures", Not("in the setup's package, with every update"), On(() => { if (Setup.SelfUpdate.ThemeOld()) Setup.SelfUpdate.Theme(); })),
        new("ES-DE leftovers", On(() => EsdeLeftovers(Paths.Root, GL)), On(OasisPlay.Start.RemoveEsdeThemes)),
        new("dropped files", On(() => DroppedFiles(Paths.Root, GL)), Not("the program is one file there: nothing of an older version stays")),
        // (each on a thread of its own, once nothing is played)
        Both("BIOS files from before", MoreBios, "bios"),
        Both("videos from before", OldVideos, "videos"),
        Both("covers from before", OldCovers, "covers"),
        Both("covers of new games", () => NewCovers(6), "covers"),
    };

    void StartRun(bool who)
    {
        Dispatcher.UIThread.Post(() => Closed += (_, _) => startClosed = true);
        listsRead = listsAtStart;
        void Go(StartStep[] steps)
        {
            foreach (var s in steps)
            {
                var w = OperatingSystem.IsWindows() ? s.Windows : s.Linux;
                if (w.Do == null) continue;
                if (s.Fake != "" && FakeJob(s.Fake)) { Ui.Log($"start: {s.Name}: skipped (test: OASIS_START_FAKE)"); continue; }
                Timing.Mark("job: " + s.Name); var sw = Stopwatch.StartNew();
                try { w.Do(); } catch (Exception e) { Ui.Log($"start: {s.Name}: {e.Message}"); }
                Ui.Log($"start: {s.Name} {sw.ElapsedMilliseconds} ms"); Timing.Mark($"job: {s.Name} done ({sw.ElapsedMilliseconds} ms)");
            }
        }
        var all = Stopwatch.StartNew();
        try { Go(SettingsSteps()); } finally { blocking.TryRemove("drive", out _); blocking.TryRemove("emu", out _); Thread.CurrentThread.IsBackground = true; }
        Ui.Log($"start: settings and lists {all.ElapsedMilliseconds} ms");
        Go(RestSteps(who));
        Timing.Mark("jobs: all done");
    }

    void ReadLists()
    {
        var now = ListsStamp(); if (now == listsRead) return; listsRead = now;
        Dispatcher.UIThread.Post(() => { reloadWanted = true; TryReload(); });
    }
    /// «مترجمة» / «معدّلة» on the covers that have none yet, and those covers drawn anew
    static bool CoverWords()
    {
        var made = Setup.GameList.Labels(Ui.Log); if (made.Count == 0) return false;
        Dispatcher.UIThread.Post(() => { foreach (var f in made) Images.Forget(f); });
        return true;
    }
    static void Behind(string name, Action a) => new Thread(() =>
    {
        Timing.Mark($"job: {name} (behind the games)"); var sw = Stopwatch.StartNew();
        try { a(); } catch (Exception e) { Ui.Log($"start: {name}: {e.Message}"); }
        Timing.Mark($"job: {name} done ({sw.ElapsedMilliseconds} ms)");
    }) { IsBackground = true, Name = name, Priority = ThreadPriority.BelowNormal }.Start();

    /// a new Oasis Play: downloaded, checked and unpacked behind the games (once a day); once it is ready, the top bar's line. It goes in when
    /// the games close or open next, or now from the line's card
    void OwnUpdate()
    {
        var sw = Stopwatch.StartNew(); var (st, ver) = Setup.SelfUpdate.Check();
        Ui.Log($"start: Oasis Play update: {st} {ver} ({sw.ElapsedMilliseconds} ms)");
        if (st == "ready" && updateFound?.ready != true) FindUpdate();
        // (a test: OASIS_UPDATE_TEST=now presses "Update now" once it is ready, =close closes the games: it goes in on the close)
        if (st == "ready" && Environment.GetEnvironmentVariable("OASIS_UPDATE_TEST") is "now" or "close")
            Dispatcher.UIThread.Post(() => { if (Environment.GetEnvironmentVariable("OASIS_UPDATE_TEST") == "now") UpdateNow(); else Close(); });
    }

    void WinWho()
    {
        Dispatcher.UIThread.Post(() => { v.Busy = blocking.TryGetValue("who", out var s) ? s : null; v.InvalidateVisual(); });
        try
        {
            try { newsShown?.WaitForExit(30 * 60000); } catch { }   // (after "What's new": not two windows over the games at once)
            AllowSetForegroundWindow(-1);
            WinJobs.PsCommand($"$root = {WinJobs.Q(Paths.Root)}; $gl = {WinJobs.Q(GL)}\n" + @"
try { . (Join-Path $gl 'language.ps1') } catch {}
. (Join-Path $gl 'players.ps1')
$po = Get-Players $root
if (Test-AccountsOn $po) {
  $dll = Join-Path $gl 'bin\GameLauncher.Pads.dll'; $src = Join-Path $gl 'src'
  if (-not (Test-Path $dll) -or ((Get-ChildItem $src -Filter *.cs | Measure-Object LastWriteTime -Maximum).Maximum -gt (Get-Item $dll).LastWriteTime)) {
    New-Item -ItemType Directory -Force (Split-Path $dll) | Out-Null
    Add-Type -Path (Join-Path $src 'Pads.cs'), (Join-Path $src 'Menu.cs'), (Join-Path $src 'MenuLooks.cs'), (Join-Path $src 'Fps.cs') -OutputAssembly $dll -OutputType Library -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml }
  Add-Type -Path $dll
  [GameLauncher.UiLang]::En = ($global:OasisLang -eq 'en')
  [void][GameLauncher.Pads]::Init($gl)
  do { $picked = Show-WhoPicker $root } while (-not $picked -and (Test-HasChild $po))
  [GameLauncher.Pads]::Shutdown()
}", 60 * 60000, "who");
        }
        finally { Dispatcher.UIThread.Post(() => { v.Busy = null; v.InvalidateVisual(); Front(); }); }
    }
    void LinuxWho()
    {
        try { newsShown?.WaitForExit(30 * 60000); } catch { }
        while (running != null && !startClosed) Thread.Sleep(200);   // (the controller check from its notice: one window at a time)
        var done = new ManualResetEventSlim();
        Dispatcher.UIThread.Post(() => { Run(Lang.Tr("اختار مين يلعب …", "Pick who is playing …"), (Environment.ProcessPath!, new List<string> { "who" }), done.Set); if (running == null) done.Set(); });
        done.Wait();
    }
}
