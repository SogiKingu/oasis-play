// Linux: the saves on the drive the games are on (the owner's choice, 2026-12-22: a Steam Deck with Oasis Play and its games on the
// SD card, whose internal drive is reset; the saves went with it). The emulators keep their saves in the home folder (~/.config/PCSX2,
// ~/.local/share/duckstation, the flatpaks' ~/.var/app...), so when the games are on another drive than the home folder, each save
// folder of SaveBackup.Map() becomes a link to <root>/Saves/<name> (the same names as the backups and the server folder), or, when
// Oasis Play itself is not on the games' drive, to "<the games folder's parent>/Oasis Play Saves/<name>".
//   What a folder had is moved there first; a file there already (the same save from before a reset) stays when it is newer, and the
//   other one goes to <root>/Backups/Saves/<time>-moved: nothing is deleted. On a reset system the links come back the next time the
//   settings guard runs (each start of Oasis Play, and "Check and fix"), before an emulator makes a new empty folder.
//   Every file is copied under another name, written out to the drive, and only then gets its own name: a move that stops halfway (power,
//   a card pulled out, a full drive) leaves the home folder whole and goes on the next time.
//   The games moved back to the home folder's drive: the saves come back there and the links go. A link whose drive is not connected:
//   a plain folder again (else no emulator could save), noted in Tools/saves-away.txt; the saves there come in when the drive is back.
//   Games on the home folder's drive: nothing changes. Windows: the emulators are in Oasis Play's folder already, their saves too.
//   Dolphin's flatpak sees the other drives read-only: it is given that one saves folder (flatpak override --filesystem).
namespace OasisPlay.Setup;

public static class SaveDrive
{
    /// the drive a path is on (/proc/self/mountinfo: the device of the longest mount point it is under), "" when unknown
    public static string Dev(string path)
    {
        try
        {
            var p = path; while (!Directory.Exists(p) && !File.Exists(p)) { var up = Path.GetDirectoryName(p); if (string.IsNullOrEmpty(up)) return ""; p = up; }
            p = Paths.Real(p).TrimEnd('/') + "/";
            string best = "", dev = "";
            foreach (var l in File.ReadLines("/proc/self/mountinfo"))
            {
                var f = l.Split(' '); if (f.Length < 5) continue;
                var mp = f[4].Replace("\\040", " ").TrimEnd('/') + "/";
                if (p.StartsWith(mp, StringComparison.Ordinal) && mp.Length > best.Length) { best = mp; dev = f[2]; }
            }
            return dev;
        }
        catch { return ""; }
    }
    /// where the saves go: null when they stay in the home folder (the games on its drive, or no games folder)
    public static string? Base()
    {
        if (!OperatingSystem.IsLinux()) return null;
        var root = Paths.Root; var games = Paths.Games;
        if (!File.Exists(Path.Combine(root, "Tools", "installed.json")) || !Directory.Exists(games)) return null;
        var g = Dev(games); if (g == "" || g == Dev(Paths.Home)) return null;
        if (Dev(root) == g) return Path.Combine(root, "Saves");
        var gp = Path.GetDirectoryName(Paths.Real(games).TrimEnd('/')); return gp == null ? null : Path.Combine(gp, "Oasis Play Saves");
    }

    public static void Run(Action<string> log)
    {
        if (!OperatingSystem.IsLinux() || !File.Exists(Path.Combine(Paths.Root, "Tools", "installed.json"))) return;
        // one at a time: the settings guard and the end of a game can both come here
        FileStream? gate = null; var until = DateTime.Now.AddMinutes(2);
        while (gate == null)
            try { gate = new FileStream(Path.Combine(Paths.Root, "Tools", "save-drive.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) { if (DateTime.Now > until) { log("saves: still being moved by another start: left to it"); return; } Thread.Sleep(300); }
        using (gate)
        {
            var b = Base();
            if (b != null) ToDrive(b, log); else BackHome(log);
            BackFromAway(log);
        }
    }

    /// a running game's emulator has its saves open: its folder is not moved now, the next start does it
    static void NotWhilePlaying(string dir) { if (Files(dir).Any() && SaveTransfer.EmulatorRunning()) throw new IOException("a game is running: moved the next time"); }
    static IEnumerable<string> Files(string dir) => Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 });

    static void ToDrive(string b, Action<string> log)
    {
        var root = Paths.Root; var gDev = Dev(b); bool dolphin = false; int linked = 0;
        var stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        // the emulators this PC has (installed.json): their folders are linked also before they exist (a reset system: before the guard or
        // the emulator makes a new empty memory card there)
        var emus = new List<string>(); try { emus = (System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(root, "Tools", "installed.json")))?["emulators"] as System.Text.Json.Nodes.JsonArray)?.Select(x => (string)x!).ToList() ?? new(); } catch { }
        var bases = new (string dir, string emu)[] { (EmuDirs.Ds, "DuckStation"), (EmuDirs.Ps2, "PCSX2"), (EmuDirs.DolData, "Dolphin"), (EmuDirs.Rp, "RPCS3"), (EmuDirs.LiData, "Lichii"), (EmuDirs.Ra, "RetroArch") };
        bool Installed(string dir) => bases.Any(x => dir.StartsWith(x.dir.TrimEnd('/') + "/", StringComparison.Ordinal) && emus.Contains(x.emu));
        // (MapWith: RetroArch's core folders that are on the drive already, also when the home folder has none yet: a reset system)
        var onDrive = Directory.Exists(b) ? Directory.GetDirectories(b).Select(Path.GetFileName).Select(n => n!) : Array.Empty<string>();
        foreach (var (dir, name) in SaveBackup.MapWith(onDrive).GroupBy(m => m.dir.TrimEnd('/')).Select(g => g.First()))
            try
            {
                var target = Path.Combine(b, name);
                var di = new DirectoryInfo(dir);
                if (di.LinkTarget is { } lt)
                {
                    if (lt.TrimEnd('/') == target) continue;
                    // a link somewhere else (RPCS3's hard drive in EmuDeck's storage, a card mounted at another path): left alone when
                    // it is on the games' drive already; else what it points to comes along
                    var real = Paths.Real(dir); if (Directory.Exists(real) && Dev(real) == gDev) continue;
                    bool had = Directory.Exists(target) && Files(target).Any();
                    Directory.CreateDirectory(target);
                    if (!Directory.Exists(real) && !had && Ours(lt, name)) Away(dir, lt, log);   // (the drive the saves were on is not connected)
                    if (Directory.Exists(real)) Merge(real, target, Path.Combine(root, "Backups", "Saves", stamp + "-moved", name));
                    File.Delete(dir);   // (the link; DirectoryInfo.Delete does not take one whose drive is gone)
                }
                else if (Directory.Exists(dir))
                {
                    if (Dev(dir) == gDev) continue;   // (on the games' drive already: Oasis Play's own folders, a linked parent)
                    NotWhilePlaying(dir);
                    Directory.CreateDirectory(target);
                    Merge(dir, target, Path.Combine(root, "Backups", "Saves", stamp + "-moved", name));
                    Directory.Delete(dir, true);
                }
                else
                {
                    var parent = Path.GetDirectoryName(dir)!;
                    if (!Installed(dir) || (Directory.Exists(parent) && Dev(parent) == gDev)) continue;
                    Directory.CreateDirectory(target);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(dir)!);
                Directory.CreateSymbolicLink(dir, target); linked++;
                if (dir.Contains("org.DolphinEmu.dolphin-emu")) dolphin = true;
                log($"saves: {dir.Replace(Paths.Home, "~")} -> {target}");
            }
            catch (Exception e) { log($"saves: {name}: {e.Message}"); }
        if (dolphin || emus.Contains("Dolphin")) DolphinAccess(b, log);
        if (linked > 0) log($"saves: {linked} folder(s) on the games' drive ({b})");
    }

    static bool Ours(string link, string name) => link.TrimEnd('/').EndsWith("/Saves/" + name, StringComparison.Ordinal) || link.TrimEnd('/').EndsWith("/Oasis Play Saves/" + name, StringComparison.Ordinal);

    /// the games are on the home folder's drive (again): our links to another drive go, and the saves come back to the home folder
    /// (what is on the other drive stays there too). Only when the games folder really has files: a drive's empty mount folder is no games folder
    static void BackHome(Action<string> log)
    {
        var games = Paths.Games; var home = Dev(Paths.Home);
        try { if (home == "" || !Directory.Exists(games) || Dev(games) != home || !Files(games).Any()) return; } catch { return; }
        var map = SaveBackup.Map(); var rs = Path.Combine(EmuDirs.Ra, "saves");
        // (a RetroArch core folder's link to a drive that is not there is not listed as a folder)
        if (Directory.Exists(rs)) foreach (var f in Directory.GetFiles(rs).Where(f => new FileInfo(f).LinkTarget != null && !map.Any(m => m.dir == f))) map.Add((f, "RetroArch-saves-" + Path.GetFileName(f)));
        int n = 0; var stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        foreach (var (dir, name) in map.GroupBy(m => m.dir.TrimEnd('/')).Select(g => (g.Key, g.First().name)))
            try
            {
                var tmp = dir + ".oasis-back"; var di = new DirectoryInfo(dir);
                if (di.LinkTarget is not { } lt) { if (!Directory.Exists(dir) && Directory.Exists(tmp)) Directory.Move(tmp, dir); continue; }   // (stopped between the two last steps)
                if (!Ours(lt, name)) continue;
                if (!Directory.Exists(lt)) { Away(dir, lt, log); File.Delete(dir); Directory.CreateDirectory(dir); continue; }
                if (Dev(lt) == home) continue;
                NotWhilePlaying(lt);
                Directory.CreateDirectory(tmp); Merge(lt, tmp, Path.Combine(Paths.Root, "Backups", "Saves", stamp + "-moved", name));
                File.Delete(dir); Directory.Move(tmp, dir); n++;
            }
            catch (Exception e) { log($"saves: {name}: {e.Message}"); }
        if (n > 0) log($"saves: {n} folder(s) back in the home folder (the games are on its drive)");
    }

    static string AwayFile => Path.Combine(Paths.Root, "Tools", "saves-away.txt");
    /// saves still on a drive that is not connected
    public static bool StillAway() { try { return File.Exists(AwayFile) && File.ReadAllLines(AwayFile).Any(l => l.Split('\t') is { Length: 2 } p && !Directory.Exists(p[1])); } catch { return false; } }
    /// a save folder whose drive is not connected: noted (its place here, tab, its place there), and the player is told once
    static void Away(string dir, string there, Action<string> log)
    {
        var line = dir + "\t" + there; var l = File.Exists(AwayFile) ? File.ReadAllLines(AwayFile).ToList() : new();
        if (l.Contains(line)) return;
        l.Add(line); File.WriteAllLines(AwayFile, l); log($"saves: {there} is not connected: its saves come back when it is");
        SaveConflicts.Tell("", "away");
    }
    /// the drive is back: its saves come in (the same name in both: the newer is used, the other is in "Restore a save")
    static void BackFromAway(Action<string> log)
    {
        if (!File.Exists(AwayFile)) return;
        var left = new List<string>(); var stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"); var names = SaveBackup.Map();
        foreach (var line in File.ReadAllLines(AwayFile))
        {
            var p = line.Split('\t'); if (p.Length != 2) continue;
            try
            {
                if (!Directory.Exists(p[1])) { left.Add(line); continue; }
                Directory.CreateDirectory(p[0]); if (Paths.Real(p[0]).TrimEnd('/') == Paths.Real(p[1]).TrimEnd('/')) continue;
                NotWhilePlaying(p[1]);
                Merge(p[1], p[0], Path.Combine(Paths.Root, "Backups", "Saves", stamp + "-moved", Path.GetFileName(p[1].TrimEnd('/'))));
                log($"saves: {p[1]} is connected again: its saves are in");
            }
            catch (Exception e) { left.Add(line); log($"saves: {p[1]}: {e.Message}"); }
        }
        if (left.Count > 0) File.WriteAllLines(AwayFile, left); else File.Delete(AwayFile);
    }

    /// every file of from into to: a file only there is moved; the same name in both: the newer stays, the other goes to aside
    /// (aside: <root>/Backups/Saves/<time>-moved/<name>, listed in Settings > Saves > "Restore a save")
    static void Merge(string from, string to, string aside)
    {
        var all = Files(from).Where(f => !f.EndsWith(Part)).ToList(); var kept = new List<string>();
        long need = all.Where(f => !File.Exists(Path.Combine(to, Path.GetRelativePath(from, f)))).Sum(f => new FileInfo(f).Length), free = new DriveInfo(to).AvailableFreeSpace;
        if (all.Count > 0 && need + (50L << 20) > free) throw new IOException($"not enough space in {to} ({need >> 20} MB needed, {free >> 20} MB free): the saves stay where they are");
        try { MergeFiles(from, to, aside, all, kept); }
        finally { if (kept.Count > 0) SaveConflicts.Kept(Path.GetDirectoryName(aside)!, Path.GetFileName(aside), kept); }
    }
    static void MergeFiles(string from, string to, string aside, List<string> all, List<string> kept)
    {
        foreach (var f in all)
        {
            var rel = Path.GetRelativePath(from, f); var dst = Path.Combine(to, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            if (!File.Exists(dst)) { Copy(f, dst); continue; }
            var a = new FileInfo(f); var c = new FileInfo(dst);
            if (a.Length == c.Length && Math.Abs((a.LastWriteTimeUtc - c.LastWriteTimeUtc).TotalSeconds) <= 2) continue;   // (a card's file system keeps times less exactly)
            var keep = Path.Combine(aside, rel); Directory.CreateDirectory(Path.GetDirectoryName(keep)!);
            if (a.LastWriteTimeUtc > c.LastWriteTimeUtc) { Copy(dst, keep); Copy(f, dst); } else Copy(f, keep);
            kept.Add(Path.GetFileName(aside) + "/" + rel);
        }
        foreach (var d in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, d)));
    }
    const string Part = ".oasis-part";
    /// b is the old file or the whole new one, never half of it: written beside it, out to the drive, then renamed
    static void Copy(string a, string b)
    {
        var part = b + Part;
        using (var i = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var o = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None)) { i.CopyTo(o); o.Flush(true); }
        if (new FileInfo(a).Length != new FileInfo(part).Length) throw new IOException("copy of " + a + " is not whole");
        File.SetLastWriteTimeUtc(part, File.GetLastWriteTimeUtc(a)); File.Move(part, b, true);
    }
    /// a file or folder to another place, also on another drive (a save folder can be a link to the games' drive, Backups is on Oasis
    /// Play's: Directory.Move does not go from one drive to another)
    public static void Move(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        if (!Directory.Exists(from)) { File.Move(from, to, true); return; }
        try { Directory.Move(from, to); return; } catch (IOException) when (!Directory.Exists(to)) { }
        foreach (var f in Files(from)) { var t = Path.Combine(to, Path.GetRelativePath(from, f)); Directory.CreateDirectory(Path.GetDirectoryName(t)!); Copy(f, t); }
        Directory.Delete(from, true);
    }

    /// Dolphin's flatpak may write in the saves folder (it sees other drives read-only); once, kept by flatpak in ~/.local/share/flatpak/overrides
    static void DolphinAccess(string b, Action<string> log)
    {
        const string id = "org.DolphinEmu.dolphin-emu";
        try
        {
            var ov = Path.Combine(Paths.DataHome, "flatpak", "overrides", id);
            if (File.Exists(ov) && File.ReadAllText(ov).Contains(b)) return;
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("flatpak") { UseShellExecute = false, RedirectStandardError = true, ArgumentList = { "override", "--user", "--filesystem=" + b, id } });
            p?.WaitForExit(20000);
            log($"saves: Dolphin may write in {b}");
        }
        catch (Exception e) { log("saves: Dolphin: " + e.Message); }
    }
}
