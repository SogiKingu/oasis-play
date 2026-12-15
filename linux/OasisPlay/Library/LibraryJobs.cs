// Oasis Play opens at once: oasis-play library --start (the desktop icon through StartGames.exe on Windows). The games are sharp and
// playable from the first frame, with no card over them. What Start-Games.ps1 did before the games could be played now runs here,
// after that frame, on a thread of its own (the screen's thread never waits for it):
//   the language, a play mode left on, the Arabic copies (one hidden PowerShell); a handheld's picture to the big screen; the newest
//   saves (setup-save-sync.ps1); "Who are you?" (Settings > Players, accounts on); Steam's guide button (steam-guide.ps1); the
//   emulators' settings guard and updates (Update-Emulators.ps1); ES-DE's leftovers (C#); a new Oasis Play downloaded for next time
//   (Update-OasisPlay.ps1). The PowerShell ones run hidden (Setup/WinJobs.cs).
// What they have to say comes as a small notice over the games (Notify): saves changed on two devices, Smart App Control, "What's new",
// the first start's controller check. A new Oasis Play is one line in the top bar ("Update ready"), which opens the same question as
// before (the card, LibraryStarting.cs): "Update now" closes the games, puts it in and opens them again (UpdateNow); nothing is put in
// without it.
// A game started while the saves are still coming down, while "Who are you?" is open, or while the guard or an update changes an
// emulator waits for that first (WaitToPlay: the words over the games say what for, then it starts by itself). This is the hook for
// the next step: only the emulator the game needs, its update downloaded aside and swapped in a moment.
// The game lists read again when a job changed them (a new language, the Arabic copies, another player's favourites), once nothing
// is open over the games.
// Linux: its start (Start.cs, oasis-play play) still opens the games blurred with the card while its steps run (all C#, they make the
// game lists before the games read them); the notices, the update line and the play hook are here for it too.
// Tests: OASIS_START_FAKE=1 runs no script, each job waits as long as it took on the real PC instead (or only the jobs listed:
// OASIS_START_FAKE=saves,who,steam,emulators,update); OASIS_TIMING=1 writes the marks
// (Timing.cs); OASIS_FAKE_SAC=on, OASIS_FAKE_UPDATE=<version> show their notice and line.
using System.Collections.Concurrent;
using System.Diagnostics;
using Avalonia.Threading;
using WinJobs = OasisPlay.Setup.WinJobs;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    /// opened by the desktop icon (StartGames.exe, Start-Games.ps1 for the rest): the start's jobs run behind the games
    static bool StartMode => App.Args.Contains("--start");
    bool jobsStarted;

    // ---------------- the notices: one at a time, under the systems' chips over the games; one with something to do is a button (a click, or the
    // arrows in the top row and ✕), the rest go by themselves
    readonly Queue<(string text, bool warn, Action? act, int ms)> notes = new();
    Action? noteAct; DateTime noteUntil;
    public void Notify(string text, bool warn = false, Action? act = null, int ms = 0) =>
        Dispatcher.UIThread.Post(() => { notes.Enqueue((text, warn, act, ms)); if (v.StartNote == null) NextNote(); });
    void NextNote()
    {
        v.StartNote = null; noteAct = null;
        if (notes.TryDequeue(out var n))
        {
            v.StartNote = n.text; v.StartNoteWarn = n.warn; v.StartNoteAction = n.act != null; noteAct = n.act;
            noteUntil = DateTime.Now.AddMilliseconds(n.ms > 0 ? n.ms : n.act != null ? 25000 : 12000);
            Ui.Log("library: notice: " + n.text);
        }
        v.InvalidateVisual();
    }
    void NoteClick() { var a = noteAct; NextNote(); try { a?.Invoke(); } catch (Exception e) { Ui.Log("library: notice: " + e.Message); } }

    // ---------------- what a game waits for (set from the jobs' thread): job -> the words shown while it waits
    static readonly ConcurrentDictionary<string, string> blocking = new();
    static string? PlayBlocked() { foreach (var k in new[] { "who", "saves", "emu" }) if (blocking.TryGetValue(k, out var s)) return s; return null; }
    DispatcherTimer? waitTimer;
    /// a game held: the card over the games (LibraryStarting.cs) says what for, ○ / Esc lets it go
    bool GameHeld => waitTimer != null;
    /// true: the game waits (it starts by itself once nothing holds it); false: nothing to wait for, start it now.
    /// The card is shown only here and in the starter's way (--starting): when something really has to finish first.
    bool WaitToPlay(Action play)
    {
        if (PlayBlocked() is not { } why) return false;
        if (waitTimer != null) return true;
        static string Say(string w) => w.TrimEnd(' ', '…', '.') + " …\n" + Lang.Tr("اللعبة تشتغل أول ما يخلص", "The game starts as soon as it is done");
        card.Light = v.Th.Id.EndsWith("-light"); Snap(); card.Say(Say(why)); card.IsVisible = true;
        Ui.Log("library: the game waits for: " + why); Timing.Mark("library: a game waits for: " + why);
        waitTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        waitTimer.Tick += (_, _) =>
        {
            card.InvalidateVisual();   // (the running bar)
            if (PlayBlocked() is { } w) { card.Say(Say(w)); return; }
            EndHold(); Ui.Log("library: nothing to wait for now: the game starts"); play();
        };
        waitTimer.Start();
        return true;
    }
    void EndHold() { waitTimer?.Stop(); waitTimer = null; card.IsVisible = false; card.SetSnap(null); v.Focus(); v.InvalidateVisual(); }
    /// a button while a game is held: ○ / B lets it go (the games again, nothing starts)
    void HoldPress(int b) { if (b == Pads.East) { EndHold(); Ui.Log("library: the held game let go"); } }

    // ---------------- the start's jobs, once the first frame is on the screen
    void StartJobs()
    {
        if (!StartMode || jobsStarted) return;
        jobsStarted = true; Timing.Mark("jobs: start");
        // (a game started at once waits for the saves and "Who are you?": both are known now, before their turn comes)
        blocking["saves"] = Lang.Tr("جاري جلب أحدث ملفات الحفظ …", "Getting the newest saves …");
        bool who = false; try { who = Players.AccountsOn(); } catch { }
        if (who) blocking["who"] = Lang.Tr("اختار مين يلعب …", "Pick who is playing …");
        SacNotice(); NewsNotice(); PadCheckNotice(); FindUpdate();
        if (OperatingSystem.IsWindows()) new Thread(() => { try { WinJobsRun(who); } catch (Exception e) { Ui.Log("start jobs: " + e); } finally { blocking.Clear(); } }) { IsBackground = true, Name = "start jobs" }.Start();
        else blocking.Clear();   // (Linux: its steps ran in Start.cs before these games)
    }

    /// Smart App Control on (Windows 11): it blocks the unsigned emulators (smart-app-control.ps1, the setup says it too); its settings from the notice
    void SacNotice()
    {
        var st = Environment.GetEnvironmentVariable("OASIS_FAKE_SAC") is { Length: > 0 } f ? f : "off";
        if (st == "off" && OperatingSystem.IsWindows())
            try { using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CI\Policy"); st = k?.GetValue("VerifiedAndReputablePolicyState") is int i && i == 1 ? "on" : "off"; } catch { }
        if (st != "on") return;
        Notify(Lang.Tr("خاصية Smart App Control شغّالة: ويندوز بيمنع المحاكيات والألعاب ما بتفتح. اضغط هنا وطفّها", "Smart App Control is on: Windows blocks the emulators and the games won't open. Click here to turn it off"),
            warn: true, act: () => { try { Process.Start(new ProcessStartInfo("windowsdefender://smartapp/") { UseShellExecute = true }); } catch { WinJobs.Open("windowsdefender:"); } }, ms: 30000);
    }
    /// after an update: what is new, from the notice (Windows Show-WhatsNew.ps1 -Window, Linux whatsnew --window); it clears the mark itself
    void NewsNotice()
    {
        var flag = Setup.SelfUpdate.FlagFile; if (!File.Exists(flag)) return;
        string to = ""; try { var p = File.ReadAllText(flag).Trim().Split('|'); to = p.Length > 1 ? p[1] : ""; } catch { }
        Notify(Lang.Tr($"تحدّث Oasis Play{(to != "" ? " إلى " + to : "")}: اضغط هنا وشوف الجديد", $"Oasis Play is updated{(to != "" ? " to " + to : "")}: click here to see what's new"), act: () =>
        {
            if (OperatingSystem.IsWindows()) { AllowSetForegroundWindow(-1); WinJobs.Ps(Path.Combine(Paths.Root, "Tools", "GameLauncher", "updater", "Show-WhatsNew.ps1"), "-Window"); }
            else try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "whatsnew", "--window" } }); } catch (Exception e) { Ui.Log("library: what's new: " + e.Message); }
        });
    }
    /// the first start: the controller tried and the menu button picked (Setup/PadCheck.cs), offered here instead of before the games
    void PadCheckNotice()
    {
        if (File.Exists(Setup.PadCheck.DoneFile)) return;
        Notify(Lang.Tr("أول مرة؟ اضغط هنا وجرّب يد التحكم واختار زر القائمة", "First time? Click here to try your controller and pick the menu button"), act: () =>
            Run(Lang.Tr("يفتح تجربة يد التحكم …", "Opening the controller check …"), (Environment.ProcessPath!, new List<string> { "padcheck", "--root", Paths.Root })));
    }

    // ---------------- a new Oasis Play: one line in the top bar; it opens the question (the card)
    (string ver, bool ready, List<string> notes)? updateFound;
    void FindUpdate() => Task.Run(() =>
    {
        (string ver, bool ready, List<string> notes)? up = null;
        try { up = Setup.UpdateAsk.Find(); } catch (Exception e) { Ui.Log("library: update: " + e.Message); }
        if (up == null) return;
        Dispatcher.UIThread.Post(() => { updateFound = up; v.UpdateLine = Lang.Tr("تحديث جاهز", "Update ready"); v.InvalidateVisual(); Ui.Log($"library: update line: {up.Value.ver} ({(up.Value.ready ? "downloaded" : "on GitHub")})"); Timing.Mark("library: update line shown"); });
    });
    void ShowUpdateAsk()
    {
        if (updateFound is not { } up || card.Asking || Starting) return;
        update = up; card.Light = v.Th.Id.EndsWith("-light");
        card.Chose = AskChoose; card.Hovered = i => { card.Sel = i; card.InvalidateVisual(); };
        Snap(); card.IsVisible = true; AskCard(up);
    }
    /// the question put away (the games again, the line stays for later)
    void EndAskLine() { card.EndAsk(); if (!Starting) { card.IsVisible = false; card.SetSnap(null); } v.Focus(); v.InvalidateVisual(); }

    // ---------------- the game lists read again when a job changed them, once nothing is open over the games
    bool reloadWanted;
    void TryReload()
    {
        if (!reloadWanted || running != null || settingsShown || settingsGate || v.MenuOpen || v.InPage || v.Query != null || v.Busy != null || card.Asking || Starting) return;
        reloadWanted = false; Reload();
        try { v.PlayerName = Players.Current().name ?? ""; } catch { }
        Ui.Log("library: read again after the start's jobs");
    }
    /// the game lists' files as they are now (a job that changed one: another number)
    static long ListsStamp()
    {
        long s = 0;
        try
        {
            var es = Path.Combine(Paths.Root, "ES-DE", "ES-DE");
            foreach (var f in Directory.EnumerateFiles(Path.Combine(es, "gamelists"), "gamelist.xml", SearchOption.AllDirectories)) s = unchecked(s * 31 + File.GetLastWriteTimeUtc(f).Ticks);
            var sys = Path.Combine(es, "custom_systems", "es_systems.xml"); if (File.Exists(sys)) s = unchecked(s * 31 + File.GetLastWriteTimeUtc(sys).Ticks);
        }
        catch { }
        return s;
    }

    // ---------------- Windows: what Start-Games.ps1 did, one after another (the order it had)
    void WinJobsRun(bool who)
    {
        string root = Paths.Root, tools = Path.Combine(root, "Tools"), gl = Path.Combine(tools, "GameLauncher"), upd = Path.Combine(gl, "updater");
        var fakeEnv = Environment.GetEnvironmentVariable("OASIS_START_FAKE") ?? "";
        bool Fake(string job) => fakeEnv == "1" || fakeEnv.Split(',').Contains(job);   // (tests: every job, or these: saves,who,chores,steam,emulators,update)
        bool fake = fakeEnv != "";
        void Step(string name, Action a)
        {
            Timing.Mark("job: " + name); var sw = Stopwatch.StartNew();
            try { a(); } catch (Exception e) { Ui.Log($"start: {name}: {e.Message}"); }
            Ui.Log($"start: {name} {sw.ElapsedMilliseconds} ms{(fake ? " (test: OASIS_START_FAKE=" + fakeEnv + ")" : "")}"); Timing.Mark($"job: {name} done ({sw.ElapsedMilliseconds} ms)");
        }
        // a script to its end, hidden; the test: the time it took on the real PC instead (2026-12-15)
        void Ps(string job, string script, int timeoutMs, int fakeMs, params string[] args) { if (Fake(job)) Thread.Sleep(fakeMs); else WinJobs.PsWait(script, timeoutMs, args); }
        void Cmd(string job, string command, int timeoutMs, int fakeMs) { if (Fake(job)) Thread.Sleep(fakeMs); else WinJobs.PsCommand(command, timeoutMs, job); }
        string Q(string s) => WinJobs.Q(s);
        var lists = ListsStamp();

        // a handheld with a TV plugged in and "play on the big screen" (Settings > Playing): the picture there (handheld.ps1). Before, this
        // was done before the games opened; now they move there with it (Windows moves the windows of a screen turned off)
        bool dock = false; try { dock = Handheld.Load().Dock == "screen" && Handheld.HasBattery(); } catch { }   // (a TV plugged in: handheld.ps1 checks)
        if (dock) Step("big screen", () => Cmd("handheld", $". {Q(Path.Combine(gl, "handheld.ps1"))}; $hh = Get-HandheldState {Q(root)}; if ($hh.docked) {{ $r = Switch-ToBigScreen; Add-Content {Q(Path.Combine(upd, "handheld-log.txt"))} \"$(Get-Date -Format s)  big screen: $r\" }}", 30000, 0));
        // the language (ES-DE's lists and the multiplayer list's name follow it), a play mode a launcher left on, the Arabic copies
        bool playMode = File.Exists(Path.Combine(gl, "runtime", "play-mode-state.json"));
        Step("language, play mode, Arabic copies", () => Cmd("chores",
            $"try {{ . {Q(Path.Combine(gl, "language.ps1"))}; Set-EsdeLanguage {Q(root)} }} catch {{}}\n" +
            (playMode ? $"try {{ . {Q(Path.Combine(gl, "play-mode.ps1"))}; Exit-PlayMode }} catch {{}}\n" : "") +
            $"try {{ & {Q(Path.Combine(gl, "arabic-copies.ps1"))} | Out-Null }} catch {{}}", 120000, 1200));
        Step("ES-DE leftovers", () => EsdeLeftovers(root, gl));
        // the newest saves from the cloud or the backup folder (at most a minute: no internet, it goes on); a game waits for them
        Step("saves", () =>
        {
            try { Ps("saves", Path.Combine(tools, "setup-save-sync.ps1"), 60000, 7000, "-Quiet"); } finally { blocking.TryRemove("saves", out _); }
            if (Setup.SaveConflicts.TakeNotice() is { } cn) Notify(cn, ms: 15000);
            if (!Fake("saves")) WinJobs.Ps(Path.Combine(tools, "save-backup.ps1"));
        });
        // who plays (accounts on): "Who are you?" in its own window over the games, their favourites and last played after it
        Step("who", () =>
        {
            if (who) Dispatcher.UIThread.Post(() => { v.Busy = blocking.TryGetValue("who", out var s) ? s : null; v.InvalidateVisual(); });
            try
            {
                if (who) AllowSetForegroundWindow(-1);
                Cmd("who", $"$root = {Q(root)}; $gl = {Q(gl)}\n" + @"
try { . (Join-Path $gl 'language.ps1') } catch {}
. (Join-Path $gl 'players.ps1')
try { Sync-PlayersTile $root } catch {}
$po = Get-Players $root
if (Test-AccountsOn $po) {
  $dll = Join-Path $gl 'bin\GameLauncher.Pads.dll'; $src = Join-Path $gl 'src'
  if (-not (Test-Path $dll) -or ((Get-ChildItem $src -Filter *.cs | Measure-Object LastWriteTime -Maximum).Maximum -gt (Get-Item $dll).LastWriteTime)) {
    Add-Type -Path (Join-Path $src 'Pads.cs'), (Join-Path $src 'Menu.cs'), (Join-Path $src 'MenuLooks.cs'), (Join-Path $src 'Fps.cs') -OutputAssembly $dll -OutputType Library -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml }
  Add-Type -Path $dll
  [GameLauncher.UiLang]::En = ($global:OasisLang -eq 'en')
  [void][GameLauncher.Pads]::Init($gl)
  do { $picked = Show-WhoPicker $root } while (-not $picked -and (Test-HasChild $po))
  [GameLauncher.Pads]::Shutdown()
}
try { $po = Get-Players $root; [void](Switch-EsdeLists $root $(if (Test-AccountsOn $po) { [string]$po.current } else { 'main' })) } catch {}", 60 * 60000, 0);
            }
            finally { blocking.TryRemove("who", out _); if (who) Dispatcher.UIThread.Post(() => { v.Busy = null; v.InvalidateVisual(); Front(); }); }
        });
        if (ListsStamp() != lists) { lists = ListsStamp(); Dispatcher.UIThread.Post(() => { reloadWanted = true; TryReload(); }); }
        // Steam: the PlayStation / Xbox button no longer opens Steam over a game (once per Steam user; a running Steam closes and opens again)
        Step("steam guide", () =>
        {
            var sg = Path.Combine(tools, "steam-guide.ps1"); bool steam = false;
            try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"); steam = k?.GetValue("SteamPath") is string sp && sp != ""; } catch { }
            if (steam && File.Exists(sg)) Ps("steam", sg, 120000, 700);
        });
        // the emulators' settings guard and their updates (Update-Emulators.ps1 writes what it does into updater\status.txt)
        Step("emulators", () => EmuJob(upd, Fake("emulators")));
        if (ListsStamp() != lists) Dispatcher.UIThread.Post(() => { reloadWanted = true; TryReload(); });
        // a new Oasis Play: downloaded in the background for next time (once a day; Update-OasisPlay.ps1 decides)
        if (!Fake("update")) try { var p = WinJobs.Ps(Path.Combine(upd, "Update-OasisPlay.ps1")); if (p != null) p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        Timing.Mark("jobs: all done");
    }

    /// Update-Emulators.ps1, hidden; while it changes an emulator (the guard, an update going in) a game waits (its status line says what)
    void EmuJob(string upd, bool fake)
    {
        string Guard = Lang.Tr("جاري تجهيز الإعدادات …", "Checking the settings …");
        if (fake) { blocking["emu"] = Guard; Thread.Sleep(1000); blocking.TryRemove("emu", out _); Thread.Sleep(5000); return; }
        var status = Path.Combine(upd, "status.txt");
        try { File.WriteAllText(status, ""); } catch { }
        blocking["emu"] = Guard;   // (its first step, before the script has written a word)
        try
        {
            var p = WinJobs.Ps(Path.Combine(upd, "Update-Emulators.ps1")); if (p == null) return;
            var sw = Stopwatch.StartNew(); string last = ""; bool told = false;
            while (!p.WaitForExit(300))
            {
                if (sw.Elapsed > TimeSpan.FromMinutes(20)) { WinJobs.Stop(p); Ui.Log("start: emulators took over 20 minutes: stopped"); break; }
                var s = WinJobs.Read(status).Trim(); if (s == last || s == "") continue; last = s;
                bool free = s is "جاهز" or "Ready" || s.StartsWith("جاري البحث عن تحديثات") || s.StartsWith("Checking for updates");
                if (free) blocking.TryRemove("emu", out _); else blocking["emu"] = s;
                if (!told && (s.StartsWith("جاري تحديث") || s.StartsWith("Updating")))
                { told = true; Notify(Lang.Tr("نحدّث المحاكيات في الخلفية: تقدر تتصفح ألعابك، واللعبة تبدأ أول ما يخلص", "Updating the emulators in the background: browse your games, a game starts once it is done"), ms: 10000); }
            }
        }
        finally { blocking.TryRemove("emu", out _); }
    }

    /// ES-DE's program and look, from before Oasis Play had its own game browser (0.23, 0.23.1): removed once (Start-Games.ps1 did it;
    /// Linux: Start.cs RemoveEsdeThemes). Its data stays in ES-DE\ES-DE: game lists, favourites, last played, settings, pictures.
    static void EsdeLeftovers(string root, string gl)
    {
        if (!File.Exists(Path.Combine(gl, "oasis-play.exe"))) return;   // (an install still on ES-DE: Start-Games.ps1 keeps it)
        string esDir = Path.Combine(root, "ES-DE"), esde = Path.Combine(esDir, "ES-DE.exe");
        void Log(string m) { try { File.AppendAllText(Path.Combine(gl, "updater", "oasis-update.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {m}\r\n"); } catch { } }
        bool Gone(string p) { try { if (Directory.Exists(p)) Directory.Delete(p, true); else if (File.Exists(p)) File.Delete(p); else return false; return true; } catch { return false; } }
        var all = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = true };
        if (File.Exists(esde))
        {
            int gone = 0;
            var names = new List<string> { "ES-DE.exe", "resources", "es-pdf-converter", "licenses", "LICENSE", "portable.txt", "README.txt", "es-de-arabic.txt" };
            try { names.AddRange(Directory.GetFiles(esDir, "*.rel").Concat(Directory.GetFiles(esDir, "*.dll")).Select(f => Path.GetFileName(f))); } catch { }
            foreach (var n in names) if (Gone(Path.Combine(esDir, n))) gone++;
            foreach (var x in new[] { @"Build\esde-staged", @"Build\esde-built.txt", @"Build\esde-asset.txt" }) Gone(Path.Combine(root, x));
            Log($"ES-DE's program removed ({gone} parts; its data in ES-DE\\ES-DE stays)");
        }
        // its theme folder (0.23.1): ours removed, one the person added to Backup\ES-DE themes
        var themes = Path.Combine(esDir, "ES-DE", "themes"); var bk = Path.Combine(root, "Backup", "ES-DE themes");
        if (Directory.Exists(themes) && Directory.Exists(Path.Combine(gl, "esde-theme", "system", "metadata")))
        {
            var moved = new List<string>();
            foreach (var t in Directory.EnumerateFileSystemEntries(themes).ToList())
                try
                {
                    var name = Path.GetFileName(t);
                    if (name == "linear-plus-es-de" || !Directory.Exists(t)) Gone(t);
                    else { Directory.CreateDirectory(bk); var to = Path.Combine(bk, name); if (Directory.Exists(to)) to += " " + DateTime.Now.ToString("yyyyMMdd-HHmmss"); Directory.Move(t, to); moved.Add(name); }
                }
                catch { }
            try { if (!Directory.EnumerateFileSystemEntries(themes).Any()) Directory.Delete(themes); } catch { }
            Log("ES-DE's theme folder removed" + (moved.Count > 0 ? " (to Backup\\ES-DE themes: " + string.Join(", ", moved) + ")" : ""));
        }
        // the themes folder next to ES-DE's program: to Backup as it is
        var prog = Path.Combine(esDir, "themes");
        if (Directory.Exists(prog) && !File.Exists(esde))
            try { Directory.CreateDirectory(bk); var to = Path.Combine(bk, "from the ES-DE program folder"); if (Directory.Exists(to)) to += " " + DateTime.Now.ToString("yyyyMMdd-HHmmss"); Directory.Move(prog, to); Log("ES-DE\\themes moved to " + to); }
            catch (Exception e) { Log("ES-DE\\themes: " + e.Message); }
        // the game browser's pictures: what this version does not list (esde-theme\oasis-files.txt) is removed; a list cut short removes nothing
        var pics = Path.Combine(gl, "esde-theme"); var list = Path.Combine(pics, "oasis-files.txt");
        if (!File.Exists(list)) return;
        try
        {
            var want = new HashSet<string>(File.ReadAllLines(list).Select(l => l.Trim().Replace('/', '\\')).Where(l => l != ""), StringComparer.OrdinalIgnoreCase);
            if (!want.Any(w => w.StartsWith(@"system\metadata\", StringComparison.OrdinalIgnoreCase))) return;
            want.Add("oasis-files.txt"); want.Add("oasis-stamp.txt");
            var full = new DirectoryInfo(pics).FullName.TrimEnd('\\');
            var files = Directory.GetFiles(full, "*", all);
            var extra = files.Where(f => !want.Contains(f[(full.Length + 1)..])).ToList();
            if (extra.Count == 0 || files.Length - extra.Count < want.Count - 2) return;   // (only when every listed file is there: never all of it)
            foreach (var f in extra) try { File.Delete(f); } catch { }
            foreach (var d in Directory.GetDirectories(full, "*", all).OrderByDescending(d => d.Length)) try { if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch { }
            Log($"the game browser's pictures: {extra.Count} files it does not use removed");
        }
        catch { }
    }
}

/// one games window from the desktop icon at a time (Windows; Linux: Start.TakeLock): a second click (or a double-click twice) brings
/// the open one to the front and ends. (Start-Games.ps1 did it with its own lock and a look at the running programs.)
public static class StartOnce
{
    static Mutex? held;
    public static bool Take()
    {
        try { held = new Mutex(true, @"Local\OasisPlay-Games", out bool mine); if (mine) return true; } catch { return true; }
        try
        {
            foreach (var p in Process.GetProcessesByName("oasis-play"))
                using (p)
                    if (p.Id != Environment.ProcessId && p.MainWindowHandle != 0 && p.MainWindowTitle == "Oasis Play")
                    { if (IsIconic(p.MainWindowHandle)) ShowWindow(p.MainWindowHandle, 9); SetForegroundWindow(p.MainWindowHandle); break; }
        }
        catch { }
        return false;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(nint h, int cmd);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(nint h);
}