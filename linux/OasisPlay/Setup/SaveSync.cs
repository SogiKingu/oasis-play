// The newest saves without holding the games (Windows, the desktop icon's start: LibraryJobs.cs). Before, setup-save-sync.ps1 brought
// every save folder down when Oasis Play opened (up to a minute) and a game waited for all of it. Now:
//   Full:    the same sync on a thread of its own behind the games (C#, the Linux one: Cloud.BringIn, then what changed here goes up;
//            a server folder: SaveBackup's copies). A folder a game is playing on is left alone (it goes up after the game, comes down
//            next time), so is one just brought in for a game.
//   ForGame: a game picked: only its emulator's save folders (the same cloud folder names as save-folders.ps1 / SaveBackup.Map, the part
//            of one that is that emulator's: RetroArch's states of that core, the player's own folder...) come first, in seconds
//            (Cloud.BringInFor, a short time limit). Offline or too slow: the game starts with what this PC has (the card says so).
//            A folder the full sync already did is not asked again.
//   The game's folders are "in use" from its start to its end (GameStarts / GameEnded). Its saves go up after it as before:
//   Launch.ps1 runs save-backup.ps1 -Since (cloud-sync.ps1 Upload; the same state file, SaveConflicts.Key).
// Kept in PowerShell (hidden, on this thread, never the screen's): the old linked folders (before 0.10) and an install that never
// chose (no save-sync.json): setup-save-sync.ps1 -Quiet as before. Then, and on the first sync of this PC with its cloud (the cloud's
// saves win: Cloud.FirstSync), a game waits for the whole sync.
// Linux: the same (since 0.30); no old way there: no save-sync.json is nothing to sync, and a linked folder is the games' drive (SaveDrive.cs).
using System.Collections.Concurrent;

namespace OasisPlay.Setup;

public static class SaveSync
{
    static readonly object gate = new();
    static readonly HashSet<string> fullBusy = new(), fresh = new(), claimed = new();
    static readonly ConcurrentDictionary<string, int> inUse = new();
    static readonly ManualResetEventSlim fullEnded = new(true);
    /// a game fetches its own saves first (set by the start's jobs on Windows)
    public static bool On { get; private set; }
    /// a game waits for the whole sync (the first sync with this cloud, the old linked folders)
    public static volatile bool WaitAll;
    static string provider = "None", folder = "";

    /// the start: what kind of sync this is (fast: before the games' first job). fake: the test's (no sync, OASIS_START_FAKE)
    public static void Begin(bool fake)
    {
        if (fake) { On = false; return; }
        (provider, folder) = SaveBackup.Config();
        bool win = OperatingSystem.IsWindows(), links = win && SaveBackup.Map().Any(m => IsLink(m.dir)), legacy = links || !File.Exists(SaveBackup.ConfigFile);
        bool oldOneDrive = win && !File.Exists(SaveBackup.ConfigFile) && Environment.GetEnvironmentVariable("OneDrive") is { Length: > 0 } od && Directory.Exists(Path.Combine(od, "EmuSaves"));   // (setup-save-sync.ps1 takes that as OneDrive)
        bool cloud = Cloud.IsCloud(provider) && Cloud.SignedIn(provider) && File.Exists(Cloud.Exe);
        On = !legacy && (cloud || (provider == "Folder" && folder != ""));
        WaitAll = links || oldOneDrive || (!legacy && cloud && !Cloud.FirstSyncDone(provider));
        if (On || WaitAll) fullEnded.Reset();
        Ui.Log($"saves: {provider}{(On ? ", a game's own first" : "")}{(WaitAll ? ", a game waits for the whole sync" : "")}{(legacy ? ", the old way (setup-save-sync.ps1)" : "")}");
    }
    static bool IsLink(string dir) { try { return Directory.Exists(dir) && new DirectoryInfo(dir).Attributes.HasFlag(FileAttributes.ReparsePoint); } catch { return false; } }

    /// the whole sync, behind the games (its own thread)
    public static void Full(bool fake)
    {
        try
        {
            if (fake) { Thread.Sleep(7000); return; }   // (the test: the time it took on the real PC)
            if (int.TryParse(Environment.GetEnvironmentVariable("OASIS_SAVES_FULL_DELAY"), out var delay)) Thread.Sleep(delay);   // (a test: a slow cloud, a game picked before the whole sync gets there)
            if (!OperatingSystem.IsWindows() && !File.Exists(SaveBackup.ConfigFile)) return;
            bool legacy = OperatingSystem.IsWindows() && (!File.Exists(SaveBackup.ConfigFile) || SaveBackup.Map().Any(m => IsLink(m.dir)));
            if (legacy)
            {
                var tools = Path.Combine(Paths.Root, "Tools");
                WinJobs.PsWait(Path.Combine(tools, "setup-save-sync.ps1"), 60000, "-Quiet");
                WinJobs.Ps(Path.Combine(tools, "save-backup.ps1"));
                return;
            }
            if (Cloud.IsCloud(provider))
            {
                if (!Cloud.SignedIn(provider) || !File.Exists(Cloud.Exe)) { Ui.Log($"saves: {provider} is not signed in on this PC: skipped"); return; }
                var n = Cloud.BringIn(provider, Claim, Done);
                Ui.Log($"saves: the whole sync brought {n} newer files");
                WaitAll = false; fullEnded.Set();   // (what goes up does not hold a game)
                Cloud.Upload(provider, null, name => inUse.ContainsKey(name));
            }
            else if (provider == "Folder")
            {
                var src = Path.Combine(folder, "EmuSaves");
                if (!Reachable(folder, 10000) || !Directory.Exists(src)) { Ui.Log("saves: the backup folder is not reachable: " + folder); return; }
                int n = 0;
                foreach (var (dir, name) in SaveBackup.MapWith(Directory.GetDirectories(src).Select(d => Path.GetFileName(d)!)))
                {
                    if (Claim(name)) continue;
                    try { n += SaveConflicts.CopyNewer(dir, Path.Combine(src, name), name, true); } finally { Done(name); }
                }
                Ui.Log($"saves: {n} files brought in from {src}");
                WaitAll = false; fullEnded.Set();
                SaveBackup.Backup(null, name => inUse.ContainsKey(name));
            }
        }
        catch (Exception e) { Ui.Log("saves: " + e.Message); }
        finally { WaitAll = false; fullEnded.Set(); }
    }
    /// a network folder that is not there can hang for half a minute: asked on a thread of its own
    static bool Reachable(string dir, int ms) { var t = Task.Run(() => Directory.Exists(dir)); return t.Wait(ms) && t.Result; }

    /// the full sync asks before a folder comes down: true = leave it (a game plays on it, or a game's own fetch has it)
    static bool Claim(string name) { lock (gate) { if (inUse.ContainsKey(name) || claimed.Contains(name) || fresh.Contains(name)) return true; fullBusy.Add(name); return false; } }
    static void Done(string name) { lock (gate) { fullBusy.Remove(name); fresh.Add(name); } }

    // ---------------- one game
    public sealed class Fetch
    {
        public Task<int> Job = Task.FromResult(0);   // the files that came down; -1: not reached (offline, too slow) or stopped
        public readonly CancellationTokenSource Stop = new();
        public volatile bool WaitsForAll;
        public List<string> Names = new();
    }
    /// how long a game waits for its own saves at most
    public static int GameTimeoutMs = 15000;

    /// a game's saves first; null: nothing to fetch (off, or they are fresh already)
    public static Fetch? ForGame(string emu, string core)
    {
        if (!On && !WaitAll) return null;
        var specs = Specs(emu, core); var names = specs.Select(s => s.name).Distinct().ToList();
        lock (gate) if (!WaitAll && names.All(fresh.Contains)) return null;
        var f = new Fetch { Names = names }; var stop = f.Stop;
        f.Job = Task.Run(() =>
            {
                var t0 = DateTime.Now;
                try
                {
                    if (WaitAll) { f.WaitsForAll = true; while (!fullEnded.Wait(200)) if (stop.IsCancellationRequested) return -1; f.WaitsForAll = false; }
                    if (!On) return 0;
                    // a folder the full sync is bringing down now: wait for it (then it is fresh); the rest is this game's to fetch
                    List<string> mine;
                    while (true)
                    {
                        lock (gate)
                            if (!names.Any(fullBusy.Contains)) { mine = names.Where(n => !fresh.Contains(n) && !claimed.Contains(n)).ToList(); foreach (var n in mine) claimed.Add(n); break; }
                        if (stop.Token.WaitHandle.WaitOne(150)) return -1;
                    }
                    if (mine.Count == 0) return 0;
                    int got = -1;
                    try
                    {
                        var left = Math.Max(3000, GameTimeoutMs - (int)(DateTime.Now - t0).TotalMilliseconds);
                        var mySpecs = specs.Where(s => mine.Contains(s.name)).ToList();
                        if (Cloud.IsCloud(provider)) got = Cloud.BringInFor(provider, mySpecs, left, stop.Token);
                        else
                        {
                            var src = Path.Combine(folder, "EmuSaves");
                            if (Reachable(folder, Math.Min(left, 8000)) && Directory.Exists(src)) { got = 0; foreach (var s in mySpecs) got += SaveConflicts.CopyNewer(s.dir, Path.Combine(src, s.name), s.name, true); }
                        }
                        return got;
                    }
                    finally { lock (gate) { foreach (var n in mine) { claimed.Remove(n); if (got >= 0) fresh.Add(n); } } }
                }
                catch (Exception e) { Ui.Log("saves: a game's own: " + e.Message); return -1; }
                finally { Ui.Log($"saves: a game's own ({emu}{(core != "" ? "/" + core : "")}): {(DateTime.Now - t0).TotalMilliseconds:0} ms"); }
            });
        return f;
    }

    /// the cloud folders a game's emulator keeps its saves in, with the part of one that is that emulator's (sub, "" = all of it)
    public static List<(string dir, string name, string sub)> Specs(string emu, string core)
    {
        var want = new List<(string name, string sub)>();
        void Add(string name, string sub = "") => want.Add((name, sub));
        var all = SaveBackup.Map();
        switch (emu)
        {
            case "retroarch":
                var lib = RaLib(core);
                if (lib == null) { foreach (var n in all.Select(m => m.name).Where(n => n.StartsWith("RetroArch-")).Distinct()) Add(n); break; }   // (a core not known here: every RetroArch folder)
                Add("RetroArch-states", lib);
                if (core == "dolphin") { Add("RetroArch-saves-dolphin-GC"); Add("RetroArch-saves-dolphin-Wii"); Add("RetroArch-saves-dolphin-StateSaves"); }
                else if (core == "ppsspp") { Add("RetroArch-saves-PPSSPP-SAVEDATA"); Add("RetroArch-saves-PPSSPP-STATE"); }
                else Add("RetroArch-saves-" + lib);
                if (core == "flycast") Add("RetroArch-Dreamcast-VMU");
                if (core is "mgba" or "gearsystem") Add("RetroArch-saves-Link cable");   // (the other players' with the cable: LinkPlay.cs)
                break;
            case "duckstation": Add("DuckStation-memcards"); Add("DuckStation-savestates"); break;
            case "pcsx2": Add("PCSX2-memcards"); Add("PCSX2-sstates"); break;
            case "dolphin": Add("RetroArch-saves-dolphin-GC"); Add("RetroArch-saves-dolphin-Wii"); Add("RetroArch-saves-dolphin-StateSaves"); break;
            case "lichii" or "fritchii": Add("Lichii-save"); break;
            case "cemu": Add("Cemu-save"); break;
            case "xenia": foreach (var n in all.Select(m => m.name).Where(n => n.StartsWith("Xenia-content-")).Append("Xenia-content-" + NewConsoles.Xuid(Players.Base(Players.Current()) != null ? Players.Current()!.id : "main")).Distinct()) Add(n); break;   // (the player's own, also when this PC does not have it yet)
            case "vita3k": Add("Vita3K-user"); break;
            case "xemu": break;   // (one big hard disk with every game on it: only in a full backup)
            case "rpcs3": foreach (var n in all.Select(m => m.name).Where(n => n.StartsWith("RPCS3-savedata")).Distinct()) Add(n); break;
            case "ppsspp": Add("RetroArch-saves-PPSSPP-SAVEDATA"); Add("RetroArch-saves-PPSSPP-STATE"); break;
            case "melonds": Add("RetroArch-saves-melonDS DS"); break;
            case "flycast": Add("RetroArch-Dreamcast-VMU"); break;
            default: foreach (var n in all.Select(m => m.name).Distinct()) Add(n); break;   // (an emulator not known here: every folder)
        }
        // the player's own saves (Settings > Players, "every player has their own saves"): that emulator's part of their folder
        try
        {
            if (Players.Base(Players.Current()) is { } pb)
                Add("Players-" + Path.GetFileName(pb), emu switch { "retroarch" => "RetroArch", "duckstation" => "DuckStation", "pcsx2" => "PCSX2", "dolphin" => "Dolphin", _ => "" });
        }
        catch { }
        // (MapWith: a RetroArch core's folder the cloud has and this PC does not have yet)
        var map = SaveBackup.MapWith(want.Select(w => w.name));
        return want.SelectMany(w => map.Where(m => m.name == w.name).Select(m => (m.dir, m.name, w.sub))).Distinct().ToList();
    }
    /// a RetroArch core's own folder name (its library name: saves\<name>, states\<name>)
    static string? RaLib(string core) => core switch
    {
        "mesen" => "Mesen", "snes9x" => "Snes9x", "genesis_plus_gx" => "Genesis Plus GX", "picodrive" => "PicoDrive", "mupen64plus_next" => "Mupen64Plus-Next",
        "bluemsx" => "blueMSX", "mgba" => "mGBA", "gearsystem" => "Gearsystem", "stella" => "Stella", "prosystem" => "ProSystem", "mednafen_pce_fast" => "Beetle PCE Fast", "fbneo" => "FinalBurn Neo", "mednafen_saturn" => "Beetle Saturn", "mednafen_psx_hw" => "Beetle PSX HW",
        "pcsx2" => "ParaLLEl PS2", "ppsspp" => "PPSSPP", "melondsds" => "melonDS DS", "flycast" => "Flycast", "dolphin" => "dolphin-emu", "azahar" => "Azahar",
        _ => null
    };

    /// a game starts on these folders / has ended: the full sync leaves them meanwhile
    public static void GameStarts(IEnumerable<string> names) { foreach (var n in names) inUse.AddOrUpdate(n, 1, (_, c) => c + 1); }
    public static void GameEnded(IEnumerable<string> names) { foreach (var n in names) if (inUse.AddOrUpdate(n, 0, (_, c) => c - 1) <= 0) inUse.TryRemove(n, out _); }
}
