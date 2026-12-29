// Oasis Play opens at once: oasis-play library --start (the desktop icon through StartGames.exe on Windows). The games are sharp and
// playable from the first frame, with no card over them. What Start-Games.ps1 did before the games could be played now runs here,
// after that frame, on threads of their own (the screen's thread never waits for them):
//   the language, a play mode left on, the Arabic copies (one hidden PowerShell); a handheld's picture to the big screen; the
//   emulators' settings guard (Update-Emulators.ps1 -GuardOnly); "Who are you?" (Settings > Players, accounts on); Steam's guide button
//   (steam-guide.ps1); ES-DE's leftovers (C#); a new Oasis Play downloaded, checked and unpacked for next time (Setup/SelfUpdate.cs, C#).
//   The PowerShell ones run hidden (Setup/WinJobs.cs). Beside them: the newest saves (Setup/SaveSync.cs) and the emulators' new versions
//   (Setup/EmuStage.cs).
// What they have to say comes as a small notice over the games (Notify): saves changed on two devices, Smart App Control,
// the first start's controller check, emulator updates downloading ("What's new" after an update opens by itself: NewsNotice). A new Oasis Play is one line in the top bar ("Update ready"), which
// opens the question (the card, LibraryStarting.cs): "Update now" closes the games, puts it in (StartGames.exe apply, seconds) and opens
// them again where they were (UpdateNow); "Later": Windows puts it in by itself when the games close (ApplyOnClose) or before they open
// next (StartGames.exe), in seconds, no setup pages. Linux: at its next start (App.cs "play").
// A game picked waits only for what it needs (WaitToPlay: the words over the games say what for, then it starts by itself, ○ lets it
// go): "Who are you?" and the settings guard (every game); its own emulator while a new version of it goes in (the other systems play);
// its own saves, fetched first (seconds; offline it starts with this PC's and the card says so).
// The game lists read again when a job changed them (a new language, the Arabic copies, another player's favourites), once nothing
// is open over the games.
// Linux: the same since 0.30 (LinuxJobsRun: Start.cs Steps, all C#; until then the games came up blurred and waited for them).
// Tests: OASIS_START_FAKE=1 runs no script, each job waits as long as it took on the real PC instead (or only the jobs listed:
// OASIS_START_FAKE=saves,who,steam,emulators,update); OASIS_TIMING=1 writes the marks (Timing.cs: "game: picked" .. "game: launcher
// started" is the time from a pick to the game); OASIS_FAKE_SAC=on, OASIS_FAKE_UPDATE=<version> show their notice and line;
// OASIS_RCLONE_CONF (Cloud.cs), OASIS_EMU_FAKE (EmuStage.cs), OASIS_PLAY_FAKE=<seconds> (a hidden wait instead of the game, LibraryWindow.Play);
// OASIS_UPDATE_SOURCE=<folder> (a release without GitHub, SelfUpdate.cs), OASIS_UPDATE_TEST=now|close (Update now / close once it is ready).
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
    Action? noteAct; DateTime noteUntil, noteShown;
    public void Notify(string text, bool warn = false, Action? act = null, int ms = 0) =>
        Dispatcher.UIThread.Post(() =>
        {
            // (the same words already on screen or waiting: not queued again. A wheel turned ten notches at the covers' biggest size
            // queued the notice ten times, and it came back every 2.5 s as if it never left)
            if (v.StartNote == text || notes.Any(q => q.text == text)) return;
            notes.Enqueue((text, warn, act, ms)); if (v.StartNote == null) NextNote();
        });
    void NextNote()
    {
        v.StartNote = null; noteAct = null;
        if (notes.TryDequeue(out var n))
        {
            v.StartNote = n.text; v.StartNoteWarn = n.warn; v.StartNoteAction = n.act != null; noteAct = n.act; noteShown = DateTime.Now;
            noteUntil = DateTime.Now.AddMilliseconds(n.ms > 0 ? n.ms : n.act != null ? 25000 : 12000);
            Ui.Log("library: notice: " + n.text);
        }
        v.InvalidateVisual();
    }
    /// a click (or ✕) on the notice; the first second after a notice came is not taken: it was meant for the one before it
    void NoteClick()
    {
        if ((DateTime.Now - noteShown).TotalMilliseconds < 1000) { Ui.Log("library: notice: a click as it changed, not taken"); return; }
        var a = noteAct; NextNote(); try { a?.Invoke(); } catch (Exception e) { Ui.Log("library: notice: " + e.Message); }
    }

    // ---------------- what a game waits for (set from the jobs' thread): job -> the words shown while it waits.
    // Every game: "who" (Who are you?) and "emu" (the settings guard, it rewrites every emulator's settings). Only that game: its emulator
    // while a new version goes in (Setup/EmuStage.cs), its own saves coming first (Setup/SaveSync.cs).
    static readonly ConcurrentDictionary<string, string> blocking = new();
    /// a game picked and what it needs: the emulator and core it starts with, its saves' fetch
    public sealed class GameRun
    {
        public string Emu = "", Core = "", Upd = "";
        public Setup.SaveSync.Fetch? Saves; public List<string> Folders = new();
        public bool SavesAsked, Offline; public DateTime OfflineUntil;
        public readonly DateTime Picked = DateTime.Now;
    }
    DispatcherTimer? waitTimer; GameRun? held;
    /// a game held: the card over the games (LibraryStarting.cs) says what for, ○ / Esc lets it go
    bool GameHeld => waitTimer != null;
    /// the game starts now (go) or once nothing holds it, with the card saying what for (○ lets it go). The card is shown only here and in
    /// the starter's way (--starting): when something really has to finish first.
    void WaitToPlay(LibSystem s, LibGame g, Action<GameRun> go)
    {
        if (waitTimer != null) return;
        var (emu, core) = GameInfo.EmuOf(s, g);
        var r = new GameRun { Emu = emu, Core = core, Upd = OperatingSystem.IsWindows() ? Setup.EmuStage.NameOf(emu) : "" };
        Timing.Mark($"game: picked ({g.Name}, {emu}{(core != "" ? "/" + core : "")})");
        if (Holds(r) is not { } why) { go(r); return; }
        static string Say(string w, bool tail) => tail ? w.TrimEnd(' ', '…', '.') + " …\n" + Lang.Tr("اللعبة تشتغل أول ما يخلص، و ○ يرجّعك للألعاب", "The game starts as soon as it is done; ○ takes you back to the games") : w;
        card.Light = v.Th.Id.EndsWith("-light"); Snap(); card.Say(Say(why, !r.Offline)); card.IsVisible = true;
        card.Clicked = () => { if (GameHeld) HoldPress(Pads.East); };   // (the mouse lets it go too: it had only ○ and Esc)
        Ui.Log("library: the game waits for: " + why); Timing.Mark("game: waits for: " + why.Replace('\n', ' '));
        held = r; string lastWhy = why;
        waitTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        waitTimer.Tick += (_, _) =>
        {
            card.InvalidateVisual();   // (the running bar)
            if (Holds(r) is { } w) { card.Say(Say(w, !r.Offline)); if (w != lastWhy) { lastWhy = w; Timing.Mark("game: waits for: " + w.Replace('\n', ' ')); } return; }
            held = null; EndHold(); Ui.Log("library: nothing to wait for now: the game starts"); go(r);
        };
        waitTimer.Start();
    }
    /// what holds this game now (null: it starts, and from now its emulator and save folders are its own until it ends)
    string? Holds(GameRun r)
    {
        if (blocking.TryGetValue("drive", out var drive)) return drive;   // (Linux: the saves' folders are being put on their drive, or it is asked about: nothing comes into them yet)
        if (blocking.TryGetValue("who", out var who)) return who;
        // its saves first (Windows' start: the rest of them come behind the games), asked at once: they come while the rest is waited for
        // (after "Who are you?": the player's own folder is one of them)
        if (r.Emu != "" && !r.SavesAsked) { r.SavesAsked = true; r.Saves = Setup.SaveSync.ForGame(r.Emu, r.Core); r.Folders = r.Saves?.Names ?? Setup.SaveSync.Specs(r.Emu, r.Core).Select(x => x.name).Distinct().ToList(); }
        if (blocking.TryGetValue("emu", out var guard)) return guard;
        if (Setup.SaveJob.Holds is { } sv) return sv;   // (Settings just saved: its choices are going into the emulators)
        if (r.Upd != "" && Setup.EmuStage.Busy(r.Upd) is { } u) return u;
        if (r.Saves is { } f)
        {
            if (!f.Job.IsCompleted) return f.WaitsForAll ? Lang.Tr("جاري جلب أحدث ملفات الحفظ …", "Getting the newest saves …") : Lang.Tr("أجيب ملفات الحفظ حق هاللعبة …", "Getting this game's saves …");
            if (f.Job.Result < 0 && !r.Offline && !f.Stop.IsCancellationRequested)
            {
                r.Offline = true; r.OfflineUntil = DateTime.Now.AddSeconds(2.5);
                Ui.Log("library: the game's saves could not be fetched: it starts with this PC's"); Timing.Mark("game: saves not reached");
            }
            if (r.Offline && DateTime.Now < r.OfflineUntil)
                return Lang.Tr("ما قدرت أوصل لملفات الحفظ في السحابة (الإنترنت؟)\nاللعبة تبدأ بملفات الحفظ اللي على هالجهاز", "Couldn't reach the saves in the cloud (the internet?)\nThe game starts with the saves on this PC");
        }
        // nothing holds it: its emulator is its own now (no new version goes in while it plays), and so are its save folders
        if (!Setup.EmuStage.TryStartGame(r.Upd)) return Setup.EmuStage.Busy(r.Upd) ?? Lang.Tr("جاري تحديث المحاكي …", "Updating the emulator …");
        Setup.SaveSync.GameStarts(r.Folders);
        return null;
    }
    /// the game has ended (or did not start): its emulator and save folders are free for the background jobs again
    static void GameDone(GameRun r) { Setup.EmuStage.GameEnded(r.Upd); Setup.SaveSync.GameEnded(r.Folders); }
    void EndHold() { waitTimer?.Stop(); waitTimer = null; card.IsVisible = false; card.SetSnap(null); v.Focus(); v.InvalidateVisual(); }
    /// a button while a game is held: ○ / B lets it go (the games again, nothing starts; its saves' fetch stops)
    void HoldPress(int b)
    {
        if (b != Pads.East) return;
        held?.Saves?.Stop.Cancel(); held = null; EndHold(); Ui.Log("library: the held game let go"); Timing.Mark("game: let go");
    }

    // ---------------- the start's jobs, once the first frame is on the screen
    void StartJobs()
    {
        if (jobsStarted) return; VideoTipSoon();   // (VideoTip.cs)
        if (!StartMode) return;
        jobsStarted = true; Timing.Mark("jobs: start");
        // (a game started at once waits for "Who are you?": known now, before its turn comes; the settings guard while it runs; its own
        // saves and its emulator's update are per game, WaitToPlay)
        bool who = false; try { who = Players.AccountsOn(); } catch { }
        if (who) blocking["who"] = Lang.Tr("اختار مين يلعب …", "Pick who is playing …");
        SacNotice(); NewsNotice(); PadCheckNotice(); NewSystemsNotice(); FindUpdate(); Players.RpcnMove();   // (before the saves go up)
        if (OperatingSystem.IsWindows())
        {
            // the saves: the whole sync on a thread of its own (a game fetches its own first meanwhile: Setup/SaveSync.cs)
            try { Setup.SaveSync.Begin(FakeJob("saves")); } catch (Exception e) { Ui.Log("saves: " + e.Message); }
            WholeSync();
            new Thread(() => { try { WinJobsRun(who); } catch (Exception e) { Ui.Log("start jobs: " + e); } finally { blocking.Clear(); } }) { IsBackground = true, Name = "start jobs" }.Start();
        }
        else
        {
            blocking["drive"] = blocking["emu"] = Lang.Tr("جاري التجهيز …", "Getting ready …");
            try { Setup.SaveSync.Begin(FakeJob("saves")); } catch (Exception e) { Ui.Log("saves: " + e.Message); }
            // (not cut in the middle when the window goes: it writes the emulators' settings; a second or two)
            new Thread(() => { try { LinuxJobsRun(who); } catch (Exception e) { Ui.Log("start jobs: " + e); } finally { blocking.Clear(); } }) { IsBackground = false, Name = "start jobs" }.Start();
        }
    }
    void WholeSync() => new Thread(() =>
    {
        Timing.Mark("job: saves (whole sync, behind the games)"); var sw = Stopwatch.StartNew();
        Setup.SaveSync.Full(FakeJob("saves"));
        Ui.Log($"start: saves {sw.ElapsedMilliseconds} ms"); Timing.Mark($"job: saves done ({sw.ElapsedMilliseconds} ms)");
        if (Setup.SaveConflicts.TakeNotice() is { } cn) Notify(cn, ms: 15000);
        if (ListsStamp() != listsAtStart) Dispatcher.UIThread.Post(() => { reloadWanted = true; TryReload(); });   // (another player's lists came down)
    }) { IsBackground = true, Name = "saves" }.Start();
    /// Linux: what Start.cs did before the games opened, in the order it had, but the saves beside it as on Windows
    void LinuxJobsRun(bool who)
    {
        var sw = Stopwatch.StartNew(); var lists = ListsStamp(); bool synced = false; bool closed = false;
        Dispatcher.UIThread.Post(() => Closed += (_, _) => closed = true);
        void Read() { if (ListsStamp() == lists) return; lists = ListsStamp(); Dispatcher.UIThread.Post(() => { reloadWanted = true; TryReload(); }); }
        try
        {
            OasisPlay.Start.Steps(s => { if (blocking.ContainsKey("drive")) blocking["drive"] = s; blocking["emu"] = s; }, DriveAsk,
                () => closed ? "without" : driveAnswer, () => { synced = true; blocking.TryRemove("drive", out _); WholeSync(); }, () => blocking.TryRemove("emu", out _));
        }
        finally { blocking.TryRemove("drive", out _); blocking.TryRemove("emu", out _); if (!synced) WholeSync(); Thread.CurrentThread.IsBackground = true; }
        Ui.Log($"start: settings and lists {sw.ElapsedMilliseconds} ms"); Read();
        // who plays (accounts on): "Who are you?" in its own window over the games (after "What's new"), their favourites and last played after it
        if (who)
        {
            try { newsShown?.WaitForExit(30 * 60000); } catch { }
            while (running != null && !closed) Thread.Sleep(200);   // (the controller check from its notice: one window at a time)
            var done = new ManualResetEventSlim();
            Dispatcher.UIThread.Post(() => { Run(Lang.Tr("اختار مين يلعب …", "Pick who is playing …"), (Environment.ProcessPath!, new List<string> { "who" }), done.Set); if (running == null) done.Set(); });
            done.Wait();
        }
        try { lock (Setup.GameList.Gate) Players.SwapLists(Players.ListsWanted()); } catch (Exception e) { Ui.Log("lists: " + e.Message); }   // their own favorites and last played
        blocking.TryRemove("who", out _); Read();
        OasisPlay.Start.After(); Timing.Mark("jobs: all done"); if (!FakeJob("bios")) MoreBios(); if (!FakeJob("videos")) OldVideos(); if (!FakeJob("covers")) OldCovers(); NewCovers(6);
    }
    /// once: the wrong covers left from before 0.27.3 put right behind the games (Setup/OldCovers.cs); it waits while a game is played
    void OldCovers() => new Thread(() =>
    {
        bool closed = false; Dispatcher.UIThread.Post(() => Closed += (_, _) => closed = true);
        bool Wait() { while (!closed && (running != null || Starting)) Thread.Sleep(2000); return !closed; }
        try
        {
            for (int i = 0; i < 20 && !closed; i++) Thread.Sleep(1000);   // (the start's own work first)
            int n = Setup.OldCovers.Run(Ui.Log, Wait); if (n == 0 || closed) return;
            Dispatcher.UIThread.Post(() =>
            {
                foreach (var l in v.Systems) foreach (var g in l.Games) foreach (var f in new[] { g.Cover, g.Shot, g.Title }) Images.Forget(f);
                reloadWanted = true; TryReload();
            });
        }
        catch (Exception e) { Ui.Log("old covers: " + e.Message); }
    }) { IsBackground = true, Name = "old covers", Priority = ThreadPriority.BelowNormal }.Start();
    int coversAsked;   // (0: not looking, 1: looking, 2: asked again meanwhile: once more after it)
    /// the covers of games that have none (Setup/NewCovers.cs): after the start's jobs, a save that added a system, and «دوّر على ألعاب
    /// جديدة». It waits while a game is played or the install steps run; what came shows by itself, and a notice says how many
    void NewCovers(int after)
    {
        if (FakeJob("covers") || Interlocked.Exchange(ref coversAsked, 2) != 0) return;
        new Thread(() =>
        {
            bool closed = false; Dispatcher.UIThread.Post(() => Closed += (_, _) => closed = true);
            bool Wait() { while (!closed && (running != null || Starting || Setup.SaveJob.FullRunning)) Thread.Sleep(1000); return !closed; }
            var shown = DateTime.Now; void Show() { shown = DateTime.Now; Dispatcher.UIThread.Post(() => { reloadWanted = true; TryReload(); }); }
            try
            {
                for (int i = 0; i < after && !closed; i++) Thread.Sleep(1000);
                try { if (NewConsoles.HasXemu) NewConsoles.GetDisk(Ui.Log); } catch (Exception e) { Ui.Log("Xbox hard disk: " + e.Message); }   // (so the first Xbox game starts with no internet too)
                int n = 0;
                do { Interlocked.Exchange(ref coversAsked, 1); if (!Wait()) return; n += Setup.NewCovers.Run(Ui.Log, Wait, () => { if ((DateTime.Now - shown).TotalSeconds > 6) Show(); }); }
                while (Interlocked.CompareExchange(ref coversAsked, 0, 1) != 1);
                if (n == 0 || closed) return;
                Show(); var c = Lang.Num(n, "غلاف واحد", "غلافين", "أغلفة", "غلاف", "cover", "covers");
                Notify(Lang.Tr($"نزّلنا {c} لألعاب ما كان لها غلاف", $"Downloaded {c} for games that had none"), ms: 6000);
            }
            catch (Exception e) { Interlocked.Exchange(ref coversAsked, 0); Ui.Log("new covers: " + e.Message); }
        }) { IsBackground = true, Name = "new covers", Priority = ThreadPriority.BelowNormal }.Start();
    }
    /// once after the update: the BIOS files the program used before has and are not here (Setup/BiosImport.cs), and later what a new
    /// version's new system needs out of BIOS/Other; it waits while a game is played, and says what came
    void MoreBios() => new Thread(() =>
    {
        bool closed = false; Dispatcher.UIThread.Post(() => Closed += (_, _) => closed = true);
        bool Wait() { while (!closed && (running != null || Starting)) Thread.Sleep(2000); return !closed; }
        try
        {
            for (int i = 0; i < 8 && !closed; i++) Thread.Sleep(1000); if (!Wait()) return;
            var (n, kept) = Setup.BiosImport.Once(Ui.Log, Wait); if (n + kept == 0 || closed) return;
            string Files(int c) => Lang.Num(c, "ملف واحد", "ملفين", "ملفات", "ملف", "system file", "system files");
            Notify(n == 0 ? Lang.Tr($"نسخنا {Files(kept)} من ملفات النظام (BIOS) في برنامجك القديم، وتبقى جاهزة لأجهزة ممكن ندعمها بعدين", $"Copied {Files(kept)} from the program you used before, kept ready for systems we may add later")
                : Lang.Tr($"أضفنا {Files(n)} من ملفات النظام (BIOS) الناقصة، جبناها من برنامجك القديم", $"Added {Lang.Num(n, "", "", "", "", "BIOS file", "BIOS files")} you were missing, from the program you used before") + (kept > 0 ? Lang.Tr($"، و {kept} غيرها تبقى جاهزة لأجهزة ممكن ندعمها بعدين", $", and {kept} more are kept ready for systems we may add later") : ""), ms: 15000);
        }
        catch (Exception e) { Ui.Log("BIOS import: " + e.Message); }
    }) { IsBackground = true, Name = "more BIOS", Priority = ThreadPriority.BelowNormal }.Start();
    /// once: the videos the player had in EmuDeck, RetroDECK or ES-DE (Setup/VideoImport.cs); it waits while a game is played
    void OldVideos() => new Thread(() =>
    {
        bool closed = false; Dispatcher.UIThread.Post(() => Closed += (_, _) => closed = true);
        bool Wait() { while (!closed && (running != null || Starting)) Thread.Sleep(2000); return !closed; }
        try
        {
            for (int i = 0; i < 12 && !closed; i++) Thread.Sleep(1000); if (!Wait()) return;
            string Count(int c) => Lang.Num(c, "فيديو واحد", "فيديوهين", "فيديوهات", "فيديو", "video", "videos");
            int n = Setup.VideoImport.Once(Ui.Log, Wait, (c, size) => Notify(Lang.Tr($"ننسخ {Count(c)} لألعابك من برنامجك القديم، {Setup.BiosImport.Mb(size)} ميجا. كمّل لعبك عادي", $"Copying {Count(c)} for your games from the program you used before, {Setup.BiosImport.Mb(size)} MB. Play on as usual")));
            int left = Setup.VideoImport.Left; if (n == 0 && left == 0 || closed) return;
            string rest = left == 0 ? "" : Lang.Tr($"عندك {Count(left)} لألعابك في برنامجك القديم. تجيبها من الإعدادات، «الألعاب والمكتبة»", $"The program you used before has {Count(left)} for your games. Bring them in Settings, \"Games and library\"");
            if (n == 0) { Notify(rest); return; }
            Videos.Forget(); Dispatcher.UIThread.Post(() => v.InvalidateVisual());
            if (rest != "") { Notify(Lang.Tr($"أضفنا {Count(n)} لألعابك من برنامجك القديم. باقي {Count(left)} تاخذ مساحة، تجيبها من الإعدادات، «الألعاب والمكتبة»", $"Added {Count(n)} for your games from the program you used before. {Count(left)} more need space: bring them in Settings, \"Games and library\"")); return; }
            Notify(Lang.Tr($"أضفنا {Count(n)} لألعابك من برنامجك القديم. ", $"Added {Count(n)} for your games from the program you used before. ")
                + (Videos.On ? Lang.Tr("وقف على اللعبة ثانية ويشتغل الفيديو", "Stay on a game for a second and it plays") : Lang.Tr("تشغّلها من الإعدادات، «الألعاب والمكتبة»", "Settings, Games and library turns them on")));
        }
        catch (Exception e) { Ui.Log("videos from before: " + e.Message); }
    }) { IsBackground = true, Name = "old videos", Priority = ThreadPriority.BelowNormal }.Start();
    static bool FakeJob(string job) { var f = Environment.GetEnvironmentVariable("OASIS_START_FAKE") ?? ""; return f == "1" || f.Split(',').Contains(job); }
    static readonly long listsAtStart = ListsStamp();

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
    /// after an update: what is new, in front by itself (Windows: Show-WhatsNew.ps1 over the whole screen, as the updater showed it before the
    /// games opened at once; Linux: oasis-play whatsnew, the same way). The games wait under it: the controller is ignored meanwhile
    /// (Run), "Who are you?" comes after it (the "who" step waits for newsShown). It clears the mark itself. Not started (an offscreen test, no
    /// script): the notice, as before (Show-WhatsNew.ps1 -Window / whatsnew --window from a click).
    Process? newsShown;
    void NewsNotice()
    {
        var flag = Setup.SelfUpdate.FlagFile; if (!File.Exists(flag)) return;
        string to = ""; try { var p = File.ReadAllText(flag).Trim().Split('|'); to = p.Length > 1 ? p[1] : ""; } catch { }
        if (OperatingSystem.IsWindows() && !Offscreen)   // (an offscreen test: nothing over the screen)
        {
            var script = Path.Combine(Paths.Root, "Tools", "GameLauncher", "updater", "Show-WhatsNew.ps1");
            Topmost = false; AllowSetForegroundWindow(-1);   // (it takes the front itself: Show-WhatsNew.ps1's Take)
            if (WinJobs.Ps(script) is { } p)
            {
                newsShown = running = p; v.Busy = Lang.Tr("يفتح وش الجديد …", "Opening what's new …"); v.InvalidateVisual();
                Watch(p, null); DispatcherTimer.RunOnce(() => { if (running == p) { v.Busy = null; v.InvalidateVisual(); } }, TimeSpan.FromSeconds(4));
                return;
            }
        }
        if (OperatingSystem.IsLinux() && !Offscreen)
        {
            Run(Lang.Tr("يفتح وش الجديد …", "Opening what's new …"), (Environment.ProcessPath!, new List<string> { "whatsnew" })); newsShown = running;
            if (newsShown != null) return;
        }
        Notify(Lang.Tr($"تحدّث Oasis Play{(to != "" ? " إلى " + to : "")}: اضغط هنا وشوف الجديد", $"Oasis Play is updated{(to != "" ? " to " + to : "")}: click here to see what's new"), act: () =>
        {
            if (OperatingSystem.IsWindows()) { AllowSetForegroundWindow(-1); WinJobs.Ps(Path.Combine(Paths.Root, "Tools", "GameLauncher", "updater", "Show-WhatsNew.ps1"), "-Window"); }
            else try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "whatsnew", "--window" } }); } catch (Exception e) { Ui.Log("library: what's new: " + e.Message); }
        });
    }
    /// games in the folder of a system that was not chosen (Setup/NewSystems.cs): they are not in the lists, so it is said here; pressed:
    /// Settings with that system picked, and Save adds it
    List<Setup.NewSystems.Found>? foundSystems;
    void NewSystemsNotice() => Task.Run(async () =>
    {
        await Task.Delay(FakeJob("systems") ? 200 : 4000); if (LibData.KidsOnly) return;   // (the start's own work first)
        var l = Setup.NewSystems.ToTell(Setup.NewSystems.Find()); if (l.Count > 0) SayNewSystems(l);
    });
    void SayNewSystems(List<Setup.NewSystems.Found> l)
    {
        Ui.Log("library: games of systems that are not chosen: " + string.Join(", ", l.Select(x => $"{x.Id} {x.Games}")));
        Notify(Lang.Tr($"لقينا ألعاب {Setup.NewSystems.Names(l)}. اضغط هنا تضيفها", $"Found games for {Setup.NewSystems.Names(l)}. Click here to add them"), act: () => { foundSystems = l; ShowSettings("systems"); }, ms: 40000);
    }
    /// the first start: the controller tried and the menu button picked (Setup/PadCheck.cs), offered here instead of before the games
    void PadCheckNotice()
    {
        if (File.Exists(Setup.PadCheck.DoneFile)) return;
        Notify(Lang.Tr("أول مرة؟ اضغط هنا وجرّب يد التحكم واختار زر القائمة", "First time? Click here to try your controller and pick the menu button"), act: () =>
            Run(Lang.Tr("يفتح تجربة يد التحكم …", "Opening the controller check …"), (Environment.ProcessPath!, new List<string> { "padcheck", "--root", Paths.Root }), Pads.RereadMenu));
    }

    // ---------------- a new Oasis Play: one line in the top bar; it opens the question (the card)
    (string ver, bool ready, List<string> notes)? updateFound;
    void FindUpdate() => Task.Run(() =>
    {
        (string ver, bool ready, List<string> notes)? up = null;
        try { up = Setup.UpdateAsk.Find(); } catch (Exception e) { Ui.Log("library: update: " + e.Message); }
        if (up == null) return;
        Dispatcher.UIThread.Post(() => { updateFound = up; v.NewVersion = up.Value.ver;   /* (the update button's dot and its card: LibraryUpdates.cs) */ v.InvalidateVisual(); Ui.Log($"library: update line: {up.Value.ver} ({(up.Value.ready ? "downloaded" : "on GitHub")})"); Timing.Mark("library: update line shown"); });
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
        reloadWanted = false; Videos.Forget(); Reload();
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
        bool Fake(string job) => FakeJob(job);   // (tests: every job, or these: saves,who,chores,steam,emulators,lists,update,covers,bios)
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
        Step("dropped files", () => DroppedFiles(root, gl));
        // (the newest saves: their own thread, StartJobs)
        // the emulators' settings guard (Update-Emulators.ps1 -GuardOnly: a game waits for it, it rewrites their settings; a few seconds,
        // before "Who are you?"); then their new versions on a thread of their own: checked and downloaded behind the games, each put in
        // while it is closed (Setup/EmuStage.cs)
        Step("emulators' settings", () => EmuGuard(upd, Fake("emulators")));
        // new games in the folders: in the lists (Linux: Start.cs Steps). A quick look at the files; the lists are made only when they changed
        if (!Fake("lists")) Step("game lists", () => { if (Setup.GameList.WinBuild()) Ui.Log("start: the games changed: the lists made again"); });
        if (!Fake("emulators") || Environment.GetEnvironmentVariable("OASIS_EMU_FAKE") is { Length: > 0 })
            new Thread(() => { Timing.Mark("job: emulator updates (behind the games)"); var sw = Stopwatch.StartNew(); Setup.EmuStage.Run(s => Notify(s, ms: 10000)); Timing.Mark($"job: emulator updates done ({sw.ElapsedMilliseconds} ms)"); }) { IsBackground = true, Name = "emulator updates" }.Start();
        if (ListsStamp() != lists) { lists = ListsStamp(); Dispatcher.UIThread.Post(() => { reloadWanted = true; TryReload(); }); }
        // who plays (accounts on): "Who are you?" in its own window over the games, their favourites and last played after it
        Step("who", () =>
        {
            if (who) Dispatcher.UIThread.Post(() => { v.Busy = blocking.TryGetValue("who", out var s) ? s : null; v.InvalidateVisual(); });
            try
            {
                if (who) { try { newsShown?.WaitForExit(30 * 60000); } catch { } AllowSetForegroundWindow(-1); }   // (after "What's new": not two windows over the games at once)
                Cmd("who", $"$root = {Q(root)}; $gl = {Q(gl)}\n" + @"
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
        // a new Oasis Play: downloaded, checked and unpacked behind the games (once a day, SelfUpdate.Check, on a low-priority thread of its
        // own); once it is ready, the top bar's line. It goes in when the games close or open next, or now from the line's card
        if (!Fake("update") || Environment.GetEnvironmentVariable("OASIS_UPDATE_SOURCE") is { Length: > 0 })
            new Thread(() =>
            {
                Timing.Mark("job: Oasis Play update (behind the games)"); var sw = Stopwatch.StartNew();
                var (st, ver) = ("failed", "");
                try { (st, ver) = Setup.SelfUpdate.Check(); } catch (Exception e) { Ui.Log("start: Oasis Play update: " + e.Message); }
                Ui.Log($"start: Oasis Play update: {st} {ver} ({sw.ElapsedMilliseconds} ms)"); Timing.Mark($"job: Oasis Play update {st} {ver} ({sw.ElapsedMilliseconds} ms)");
                if (st == "ready" && updateFound?.ready != true) FindUpdate();
                // (a test: OASIS_UPDATE_TEST=now presses "Update now" once it is ready, =close closes the games: it goes in on the close)
                if (st == "ready" && Environment.GetEnvironmentVariable("OASIS_UPDATE_TEST") is "now" or "close")
                    Dispatcher.UIThread.Post(() => { if (Environment.GetEnvironmentVariable("OASIS_UPDATE_TEST") == "now") UpdateNow(); else Close(); });
            }) { IsBackground = true, Name = "Oasis Play update", Priority = ThreadPriority.BelowNormal }.Start();
        Timing.Mark("jobs: all done"); if (!Fake("bios")) MoreBios(); if (!Fake("videos")) OldVideos(); if (!Fake("covers")) OldCovers(); NewCovers(6);
    }

    /// Update-Emulators.ps1 -GuardOnly, hidden: every game waits while it rewrites the emulators' settings (its status line says what)
    void EmuGuard(string upd, bool fake)
    {
        string Guard = Lang.Tr("جاري تجهيز الإعدادات …", "Checking the settings …");
        if (fake) { blocking["emu"] = Guard; Thread.Sleep(1000); blocking.TryRemove("emu", out _); return; }
        var status = Path.Combine(upd, "status.txt");
        try { File.WriteAllText(status, ""); } catch { }
        blocking["emu"] = Guard;   // (its first step, before the script has written a word)
        lock (Setup.SaveJob.Gate)   // (one at a time with a save from Settings)
        try
        {
            var p = WinJobs.Ps(Path.Combine(upd, "Update-Emulators.ps1"), "-GuardOnly"); if (p == null) return;
            var sw = Stopwatch.StartNew(); string last = "";
            while (!p.WaitForExit(300))
            {
                if (sw.Elapsed > TimeSpan.FromMinutes(5)) { WinJobs.Stop(p); Ui.Log("start: the emulators' settings took over 5 minutes: stopped"); break; }
                var s = WinJobs.Read(status).Trim(); if (s == last || s == "") continue; last = s;
                if (s is "جاهز" or "Ready") blocking.TryRemove("emu", out _); else blocking["emu"] = s;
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

    /// Program files older versions had and this one does not (Tools\...; a name ending in \ is a folder): an update only adds and replaces
    /// files, so these go here, at each start, only what is still there. 0.27: the PowerShell setup and Settings (Tools\Setup: its own
    /// pictures too, inside oasis-play.exe now), ES-DE's last scripts and patches, the PowerShell start screen's helpers, unused icons.
    /// Only on a PC installed from a release (Tools\oasis-version.txt): never the PC Oasis Play is made on.
    static readonly string[] Dropped =
    {
        @"Setup\Install.ps1", @"Setup\SetupShell.ps1", @"Setup\Kit.ps1", @"Setup\SettingsShell.ps1", @"Setup\FoundPage.ps1", @"Setup\ArabicPatch.ps1",
        @"Setup\Backup.ps1", @"Setup\BugReport.ps1", @"Setup\CodePad.ps1", @"Setup\GameFiles.ps1", @"Setup\ImportSaves.ps1", @"Setup\PadNav.ps1",
        @"Setup\PlayMode.ps1", @"Setup\Players.ps1", @"Setup\RegionBox.ps1", @"Setup\Repair.ps1", @"Setup\Storage.ps1", @"Setup\make-pics.ps1",
        @"Setup\make-ra-pic.ps1", @"Setup\pics\", @"Setup\Open-Nextendo.ps1",
        @"GameLauncher\updater\Update-ESDE.ps1", @"GameLauncher\apply-font.ps1", @"GameLauncher\esde\", @"GameLauncher\season.ps1",
        @"GameLauncher\smart-app-control.ps1", @"GameLauncher\fit-screen.ps1", @"GameLauncher\get-game-info.ps1",
        @"GameLauncher\icons\oasis-play-admin.ico", @"GameLauncher\icons\oasis-play-day.png", @"GameLauncher\icons\oasis-play-setup.png",
        // 0.27.3: the Arabic fan translations' list (built into oasis-play.exe, Setup/ArabicPatch.cs; nothing read this copy)
        @"GameLauncher\patches\ar.json",
        // 0.27.3: ES-DE's "Switch player" / "Settings" / "Exit" tiles' helpers (ES-DE itself is gone since 0.23)
        @"GameLauncher\esde-restart.ps1", @"GameLauncher\settings-from-games.ps1", @"GameLauncher\players-tile\", @"GameLauncher\settings-tile\",
        @"GameLauncher\exit-tile\",
        // 0.27.3: "Check the game copy" in PowerShell (Setup/GameCheck.cs does it on both systems)
        @"GameLauncher\check-game.ps1",
        // 0.27.3: the Arabic translations' patching code (inside oasis-play.exe since 0.27, Setup/RomPatch.cs; nothing read this copy)
        @"GameLauncher\rom-patch.cs",
        // 0.30: pictures only oasis-play.exe uses (inside it now), fonts no screen asks for, the sources of the programs that come ready,
        // Steam's pictures as png (jpg now), the badges (the same pictures as the light look's logos: Theme.Badge)
        @"GameLauncher\icons\brand-day.png", @"GameLauncher\icons\brand-night.png", @"GameLauncher\icons\wordmark-en.png", @"GameLauncher\icons\wordmark-en-ink.png",
        @"GameLauncher\icons\ramadan-lantern.png", @"GameLauncher\icons\splash-bg.jpg", @"GameLauncher\icons\oasis-play-admin.png", @"GameLauncher\icons\oasis-play-setup.ico",
        @"GameLauncher\icons\pads\device.svg", @"GameLauncher\fonts\IBMPlexSansArabic-Bold.ttf", @"GameLauncher\fonts\IBMPlexSansArabic-Light.ttf",
        @"GameLauncher\icons\steam\capsule.png", @"GameLauncher\icons\steam\wide.png", @"GameLauncher\icons\steam\hero.png",
        @"GameLauncher\icons\steam\day\capsule.png", @"GameLauncher\icons\steam\day\wide.png", @"GameLauncher\icons\steam\day\hero.png",
        @"GameLauncher\src\StartGames.cs", @"GameLauncher\src\GameLauncher.cs", @"Setup\src\", @"Themes\desert\badges\", @"Themes\desert-light\badges\",
    };
    static void DroppedFiles(string root, string gl)
    {
        var tools = Path.Combine(root, "Tools"); if (!File.Exists(Path.Combine(tools, "oasis-version.txt"))) return;
        var gone = new List<string>();
        foreach (var rel in Dropped)
            try
            {
                var p = Path.Combine(tools, rel.TrimEnd('\\'));
                if (rel.EndsWith('\\')) { if (Directory.Exists(p)) { Directory.Delete(p, true); gone.Add(rel); } }
                else if (File.Exists(p)) { File.Delete(p); gone.Add(rel); }
            }
            catch { }
        if (gone.Count > 0)
            try { File.AppendAllText(Path.Combine(gl, "updater", "oasis-update.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  files this version no longer has, removed: {string.Join(", ", gone)}\r\n"); } catch { }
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