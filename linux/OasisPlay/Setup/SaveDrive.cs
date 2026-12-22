// Linux: the saves on the drive the games are on (the owner's choice, 2026-12-22: a Steam Deck with Oasis Play and its games on the
// SD card, whose internal drive is reset; the saves went with it). The emulators keep their saves in the home folder (~/.config/PCSX2,
// ~/.local/share/duckstation, the flatpaks' ~/.var/app...), so when the games are on another drive than the home folder, each save
// folder of SaveBackup.Map() becomes a link to <root>/Saves/<name> (the same names as the backups and the server folder), or, when
// Oasis Play itself is not on the games' drive, to "<the games folder's parent>/Oasis Play Saves/<name>".
//   What a folder had is moved there first; a file there already (the same save from before a reset) stays when it is newer, and the
//   other one goes to <root>/Backups/Saves/<time>-moved: nothing is deleted. On a reset system the links come back the next time the
//   settings guard runs (each start of Oasis Play, and "Check and fix"), before an emulator makes a new empty folder.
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
        var b = Base(); if (b == null) return;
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
                    Directory.CreateDirectory(target);
                    if (Directory.Exists(real)) Merge(real, target, Path.Combine(root, "Backups", "Saves", stamp + "-moved", name));
                    di.Delete();
                }
                else if (Directory.Exists(dir))
                {
                    if (Dev(dir) == gDev) continue;   // (on the games' drive already: Oasis Play's own folders, a linked parent)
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

    /// every file of from into to: a file only there is moved; the same name in both: the newer stays, the other goes to aside
    static void Merge(string from, string to, string aside)
    {
        foreach (var f in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(from, f); var dst = Path.Combine(to, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            if (!File.Exists(dst)) { Copy(f, dst); continue; }
            var a = new FileInfo(f); var c = new FileInfo(dst);
            if (a.Length == c.Length && a.LastWriteTimeUtc == c.LastWriteTimeUtc) continue;
            var keep = Path.Combine(aside, rel); Directory.CreateDirectory(Path.GetDirectoryName(keep)!);
            if (a.LastWriteTimeUtc > c.LastWriteTimeUtc) { Copy(dst, keep); Copy(f, dst); } else Copy(f, keep);
        }
        foreach (var d in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, d)));
    }
    static void Copy(string a, string b)
    {
        File.Copy(a, b, true); File.SetLastWriteTimeUtc(b, File.GetLastWriteTimeUtc(a));
        if (new FileInfo(a).Length != new FileInfo(b).Length) throw new IOException("copy of " + a + " is not whole");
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
