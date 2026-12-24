// What the person used before Oasis Play, found by its own settings file (the setup's "Where" page fills its boxes from it):
//   EmuDeck    ~/.config/EmuDeck/settings.sh (older: ~/emudeck/settings.sh): emulationPath, romsPath, biosPath, savesPath, storagePath
//              (its folders can be on an SD card); RPCS3's hard drive and the Switch emulators' nand are in <storage>, Cemu's mlc01 in <roms>/wiiu
//   RetroDECK  ~/.var/app/net.retrodeck.retrodeck/config/retrodeck/retrodeck.json ("paths"; before that retrodeck.cfg with rdhome=)
//   ES-DE      on its own: ~/ES-DE/settings/es_settings.xml ROMDirectory (empty = ~/ROMs)
// Their games stay where they are (Oasis Play reads that folder), the BIOS folder is looked through like one picked by hand,
// and their saves are offered on the Saves page (ImportSaves.Scan adds the places below).
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace OasisPlay.Setup;

public record Found(string Kind, string Name, string Home, string Roms, string Bios, List<(string emu, string dir)> Saves, List<string> SaveRoots);

public static class Existing
{
    static string H => Paths.Home;
    static string Expand(string v)
    {
        v = v.Trim().Trim('"', '\'').Trim();
        if (v == "~" || v.StartsWith("~/")) v = H + v[1..];
        return v.Replace("${HOME}", H).Replace("$HOME", H).TrimEnd('/');
    }
    static Dictionary<string, string> ShellVars(string file)
    {
        var d = new Dictionary<string, string>();
        foreach (var line in File.ReadLines(file))
        {
            var m = Regex.Match(line, @"^\s*(?:export\s+)?([A-Za-z_][A-Za-z0-9_]*)=(.*)$"); if (!m.Success) continue;
            d[m.Groups[1].Value] = ShellWord(m.Groups[2].Value, d);
        }
        return d;
    }
    /// one value as the shell reads it: quotes are taken away wherever they are (EmuDeck writes emulationPath="/run/media/sd"/Emulation
    /// when its folder is on another drive), values made of other values ("$emulationPath/roms") filled in, and " #..." is a comment.
    /// A name not known yet ($HOME) is left as it is, for Expand.
    static string ShellWord(string v, IReadOnlyDictionary<string, string> vars)
    {
        var o = new System.Text.StringBuilder(); char q = '\0';
        for (int i = 0; i < v.Length; i++)
        {
            var ch = v[i];
            if (q == '\'') { if (ch == '\'') q = '\0'; else o.Append(ch); continue; }
            if (ch == '\\' && i + 1 < v.Length && (q == '\0' || v[i + 1] is '"' or '\\' or '$' or '`')) { o.Append(v[++i]); continue; }
            if (ch == '"') { q = q == '"' ? '\0' : '"'; continue; }
            if (q == '\0' && ch == '\'') { q = '\''; continue; }
            if (q == '\0' && char.IsWhiteSpace(ch)) break;   // the end of the value (a comment or another command after it)
            if (ch == '$')
            {
                var m = Regex.Match(v[(i + 1)..], @"^(?:\{([A-Za-z_][A-Za-z0-9_]*)\}|([A-Za-z_][A-Za-z0-9_]*))");
                if (m.Success)
                {
                    var name = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                    o.Append(name != "HOME" && vars.TryGetValue(name, out var val) ? val : "$" + m.Value);
                    i += m.Length; continue;
                }
            }
            o.Append(ch);
        }
        return o.ToString();
    }
    static bool Dir(string p) => p != "" && Directory.Exists(p);
    // EmuDeck's empty system folders hold only its own notes (systeminfo.txt, metadata.txt, readme.txt, and empty folders under them):
    // a system folder with any other file in it (3 levels down) has games (.md is a Mega Drive game, not a note)
    public static int SystemsWithGames(string roms)
    {
        if (!Dir(roms)) return 0;
        var o = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true };
        try
        {
            return Directory.EnumerateDirectories(roms).Count(d =>
            {
                try { return Directory.EnumerateFiles(d, "*", o).Any(f => !Path.GetExtension(f).Equals(".txt", StringComparison.OrdinalIgnoreCase)); } catch { return false; }
            });
        }
        catch { return 0; }
    }
    static bool Ours(string p) { try { var r = Paths.Real(Paths.Root).TrimEnd('/') + "/"; return File.Exists(Path.Combine(Paths.Root, "Tools", "oasis-version.txt")) && (Paths.Real(p).TrimEnd('/') + "/").StartsWith(r); } catch { return false; } }

    /// folders the person picked by hand in the setup (FromFolder): found like the others (the Saves page too)
    public static readonly List<Found> Picked = new();

    public static List<Found> Find()
    {
        var list = new List<Found>(Picked);
        void Add(Found? f) { if (f != null && !list.Any(o => Paths.Real(o.Roms) == Paths.Real(f.Roms))) list.Add(f); }
        try { Add(OperatingSystem.IsWindows() ? EmuDeckWin() : EmuDeck()); } catch (Exception x) { Ui.Log("found before, EmuDeck: " + x.Message); }
        if (OperatingSystem.IsWindows()) try { foreach (var f in WinOthers()) Add(f); } catch (Exception x) { Ui.Log("found before, RetroBat/LaunchBox: " + x.Message); }
        try { Add(RetroDeck()); } catch (Exception x) { Ui.Log("found before, RetroDECK: " + x.Message); }
        try { Add(EsDe()); } catch (Exception x) { Ui.Log("found before, ES-DE: " + x.Message); }
        list.RemoveAll(f => Ours(f.Roms));
        foreach (var f in list) Ui.Log($"found before: {f.Name} at {f.Home} (games {f.Roms}, BIOS {f.Bios})");
        return list;
    }

    static Found? EmuDeck()
    {
        var file = new[] { Path.Combine(H, ".config/EmuDeck/settings.sh"), Path.Combine(H, "emudeck/settings.sh") }.FirstOrDefault(File.Exists);
        string home, roms, bios, storage, savesDir;
        if (file != null)
        {
            var v = ShellVars(file);
            home = Expand(v.GetValueOrDefault("emulationPath") ?? Path.Combine(H, "Emulation"));
            roms = Expand(v.GetValueOrDefault("romsPath") ?? Path.Combine(home, "roms"));
            bios = Expand(v.GetValueOrDefault("biosPath") ?? Path.Combine(home, "bios"));
            storage = Expand(v.GetValueOrDefault("storagePath") ?? Path.Combine(home, "storage"));
            savesDir = Expand(v.GetValueOrDefault("savesPath") ?? Path.Combine(home, "saves"));
        }
        else
        {
            // no settings file (copied from another device): its folders as EmuDeck makes them
            home = Path.Combine(H, "Emulation"); roms = Path.Combine(home, "roms"); bios = Path.Combine(home, "bios"); storage = Path.Combine(home, "storage"); savesDir = Path.Combine(home, "saves");
            if (!File.Exists(Path.Combine(roms, "psx", "systeminfo.txt")) && !File.Exists(Path.Combine(roms, "snes", "systeminfo.txt"))) return null;
        }
        if (!Dir(roms)) return null;
        var saves = new List<(string, string)> { ("rpcs3", Path.Combine(storage, "rpcs3")), ("cemu", Path.Combine(roms, "wiiu")) };
        foreach (var s in new[] { "eden", "yuzu", "citron", "suyu", "sudachi", "torzu" }) saves.Add(("switch", Path.Combine(storage, s)));
        // its saves folder (<saves>/<emulator>/saves and /states): looked through like a folder picked by hand (FromFolder), so the saves
        // are found even when the emulator's own settings no longer point there
        return new Found("emudeck", "EmuDeck", home, roms, Dir(bios) ? bios : "", saves.Where(s => Dir(s.Item2)).ToList(), Dir(savesDir) ? new() { savesDir } : new());
    }

    // ---------- Windows (the rules the PowerShell setup had in installer/GamesFrom.ps1 Find-Existing, removed in 0.27.3: this is the only copy)
    internal static IEnumerable<string> WinDrives() => DriveInfo.GetDrives().Where(d => { try { return d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable; } catch { return false; } }).Select(d => d.RootDirectory.FullName);
    /// EmuDeck on Windows: %APPDATA%\EmuDeck\settings.ps1 (older: %USERPROFILE%\EmuDeck\settings.ps1), PowerShell lines like
    /// $romsPath="D:\Emulation\roms"; no file (copied from another PC): an Emulation folder on any drive as EmuDeck makes it
    static Found? EmuDeckWin()
    {
        var app = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var file = new[] { Path.Combine(app, "EmuDeck", "settings.ps1"), Path.Combine(H, "EmuDeck", "settings.ps1") }.FirstOrDefault(File.Exists);
        var v = new Dictionary<string, string>();
        if (file != null)
            foreach (var line in File.ReadLines(file))
            {
                var m = Regex.Match(line, @"^\s*\$(emulationPath|romsPath|biosPath|savesPath|storagePath)\s*=\s*[""']?([^""']+)[""']?");
                if (m.Success) v[m.Groups[1].Value] = m.Groups[2].Value.Trim().TrimEnd('\\');
            }
        else if (WinDrives().Select(d => Path.Combine(d, "Emulation")).FirstOrDefault(e => File.Exists(Path.Combine(e, "roms", "psx", "systeminfo.txt"))) is { } e0) v["emulationPath"] = e0;
        if (!v.ContainsKey("emulationPath") && !v.ContainsKey("romsPath")) return null;
        string home = v.GetValueOrDefault("emulationPath") ?? Path.GetDirectoryName(v["romsPath"])!;
        string roms = v.GetValueOrDefault("romsPath") ?? Path.Combine(home, "roms"), bios = v.GetValueOrDefault("biosPath") ?? Path.Combine(home, "bios");
        string storage = v.GetValueOrDefault("storagePath") ?? Path.Combine(home, "storage"), savesDir = v.GetValueOrDefault("savesPath") ?? Path.Combine(home, "saves");
        if (!Dir(roms)) return null;
        var saves = new List<(string, string)> { ("rpcs3", Path.Combine(storage, "rpcs3")), ("cemu", Path.Combine(roms, "wiiu")) };
        foreach (var s in new[] { "eden", "yuzu", "citron", "suyu", "sudachi", "torzu" }) saves.Add(("switch", Path.Combine(storage, s)));
        return new Found("emudeck", "EmuDeck", home, roms, Dir(bios) ? bios : "", saves.Where(s => Dir(s.Item2)).ToList(), Dir(savesDir) ? new() { savesDir } : new());
    }
    /// RetroBat (<drive>\RetroBat: roms and bios in it, its own ES-DE) and LaunchBox (its Games folder, a folder per platform name),
    /// on any drive or in the person's folder
    static IEnumerable<Found> WinOthers()
    {
        foreach (var tp in WinDrives().Append(H))
        {
            var rb = Path.Combine(tp, "RetroBat");
            if (Dir(Path.Combine(rb, "roms")) && (File.Exists(Path.Combine(rb, "retrobat.exe")) || Dir(Path.Combine(rb, "emulationstation"))))
                yield return new Found("retrobat", "RetroBat", rb, Path.Combine(rb, "roms"), Dir(Path.Combine(rb, "bios")) ? Path.Combine(rb, "bios") : "", new(), Dir(Path.Combine(rb, "saves")) ? new() { Path.Combine(rb, "saves") } : new());
            var lb = Path.Combine(tp, "LaunchBox");
            if (File.Exists(Path.Combine(lb, "LaunchBox.exe")) && SystemsWithGames(Path.Combine(lb, "Games")) > 0)
                yield return new Found("launchbox", "LaunchBox", lb, Path.Combine(lb, "Games"), "", new(), new());
        }
    }

    static Found? RetroDeck()
    {
        var cfgDir = Path.Combine(H, ".var/app/net.retrodeck.retrodeck/config/retrodeck");
        string home = Path.Combine(H, "retrodeck"), roms = "", bios = "", saves = "", states = "", storage = "";
        var json = Path.Combine(cfgDir, "retrodeck.json"); var cfg = Path.Combine(cfgDir, "retrodeck.cfg");
        if (File.Exists(json))
        {
            var p = JsonNode.Parse(File.ReadAllText(json))?["paths"];
            string P(string k) => p?[k] is { } n ? Expand((string?)n ?? "") : "";
            home = P("rd_home_path") is { Length: > 0 } h ? h : home;
            roms = P("roms_path"); bios = P("bios_path"); saves = P("saves_path"); states = P("states_path"); storage = P("storage_path");
        }
        else if (File.Exists(cfg))
        {
            foreach (var line in File.ReadLines(cfg)) { var m = Regex.Match(line, @"^\s*(rdhome|roms_folder|bios_folder|saves_folder|states_folder)\s*=\s*(.+)$"); if (!m.Success) continue;
                var v = Expand(m.Groups[2].Value); switch (m.Groups[1].Value) { case "rdhome": home = v; break; case "roms_folder": roms = v; break; case "bios_folder": bios = v; break; case "saves_folder": saves = v; break; case "states_folder": states = v; break; } }
        }
        else if (!Dir(Path.Combine(home, "roms")) || !Dir(Path.Combine(home, "bios"))) return null;
        if (roms == "") roms = Path.Combine(home, "roms"); if (bios == "") bios = Path.Combine(home, "bios");
        if (saves == "") saves = Path.Combine(home, "saves"); if (states == "") states = Path.Combine(home, "states"); if (storage == "") storage = Path.Combine(home, "storage");
        if (!Dir(roms)) return null;
        // RetroArch keeps its saves in <saves>/<system> and states in <states>/<system> (ImportSaves "ra-folders": the states folder next to it)
        var list = new List<(string, string)>(); if (Dir(saves)) list.Add(("ra-folders", saves));
        return new Found("retrodeck", "RetroDECK", home, roms, Dir(bios) ? bios : "", list, new[] { saves, storage }.Where(Dir).ToList());
    }

    static Found? EsDe()
    {
        var s = Path.Combine(H, "ES-DE/settings/es_settings.xml"); if (!File.Exists(s)) return null;
        string roms = "";
        try
        {
            // ES-DE's settings file has no single root element: read its lines
            foreach (var line in File.ReadLines(s)) { var m = Regex.Match(line, "name=\"ROMDirectory\"\\s+value=\"([^\"]*)\""); if (m.Success) { roms = System.Net.WebUtility.HtmlDecode(m.Groups[1].Value); break; } }
        }
        catch { }
        roms = roms.Trim() == "" ? Path.Combine(H, "ROMs") : Expand(roms.Replace("%HOME%", H).Replace("%ESPATH%", Path.Combine(H, "ES-DE")));
        if (!Dir(roms) || SystemsWithGames(roms) == 0) return null;
        return new Found("esde", "ES-DE", Path.Combine(H, "ES-DE"), roms, "", new(), new());
    }

    /// a folder the person picked (EmuDeck's Emulation folder on another drive, RetroDECK's folder, an ES-DE ROMs folder): what it is, from what is inside
    public static Found? FromFolder(string dir)
    {
        dir = dir.TrimEnd('/', '\\'); if (!Dir(dir)) return null;
        string P(string n) => Path.Combine(dir, n.Replace('/', Path.DirectorySeparatorChar));
        if (Dir(P("roms")) && (Dir(P("storage")) || Dir(P("tools")) || File.Exists(Path.Combine(dir, "roms", "psx", "systeminfo.txt"))))
        {
            var saves = new List<(string, string)> { ("rpcs3", P("storage/rpcs3")), ("cemu", P("roms/wiiu")) };
            foreach (var s in new[] { "eden", "yuzu", "citron", "suyu", "sudachi", "torzu" }) saves.Add(("switch", P("storage/" + s)));
            return new Found("emudeck", "EmuDeck", dir, P("roms"), Dir(P("bios")) ? P("bios") : "", saves.Where(s => Dir(s.Item2)).ToList(), Dir(P("saves")) ? new() { P("saves") } : new());
        }
        if (OperatingSystem.IsWindows() && Dir(P("roms")) && (File.Exists(P("retrobat.exe")) || Dir(P("emulationstation"))))
            return new Found("retrobat", "RetroBat", dir, P("roms"), Dir(P("bios")) ? P("bios") : "", new(), Dir(P("saves")) ? new() { P("saves") } : new());
        if (OperatingSystem.IsWindows() && File.Exists(P("LaunchBox.exe")) && Dir(P("Games"))) return new Found("launchbox", "LaunchBox", dir, P("Games"), "", new(), new());
        if (Dir(P("roms")) && Dir(P("states")))
            return new Found("retrodeck", "RetroDECK", dir, P("roms"), Dir(P("bios")) ? P("bios") : "", Dir(P("saves")) ? new() { ("ra-folders", P("saves")) } : new(), new[] { P("saves"), P("storage") }.Where(Dir).ToList());
        if (Dir(P("roms"))) return new Found("folder", Path.GetFileName(dir), dir, P("roms"), Dir(P("bios")) ? P("bios") : "", new(), new() { dir });
        return SystemsWithGames(dir) > 0 ? new Found("esde", "ES-DE", dir, dir, "", new(), new()) : null;
    }

    // ---------- RPCS3's hard drive somewhere else (EmuDeck puts it in <storage>/rpcs3/dev_hdd0 and says so in vfs.yml):
    // Oasis Play reads ~/.config/rpcs3/dev_hdd0 (saves, players, installed games and updates), so that name points to it
    public static void LinkRpcs3Hdd(Action<string>? log = null)
    {
        try
        {
            var rp = EmuDirs.Rp; var vfs = Path.Combine(rp, "vfs.yml"); var here = Path.Combine(rp, "dev_hdd0");
            if (!File.Exists(vfs)) return;
            var m = File.ReadLines(vfs).Select(l => Regex.Match(l, @"^/dev_hdd0/:\s*(.+?)\s*$")).FirstOrDefault(x => x.Success); if (m == null) return;
            var to = Expand(m.Groups[1].Value.Trim('"'));
            if (to == "" || to.Contains("$(EmulatorDir)") || !Directory.Exists(to) || Paths.Real(to).TrimEnd('/') == Paths.Real(here).TrimEnd('/')) return;
            if (new FileInfo(here).LinkTarget != null) return;
            // a folder made with nothing in it (only empty folders): the link takes its place; one with files stays (nothing is lost)
            if (Directory.Exists(here))
            {
                if (Directory.EnumerateFiles(here, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Any()) { log?.Invoke($"   RPCS3: its hard drive is {to}, and {here} has files too: left as it is"); return; }
                Directory.Delete(here, true);
            }
            Directory.CreateSymbolicLink(here, to); log?.Invoke($"   RPCS3: its hard drive is {to}: linked from {here}");
        }
        catch (Exception x) { log?.Invoke("   RPCS3 hard drive: " + x.Message); }
    }
}
