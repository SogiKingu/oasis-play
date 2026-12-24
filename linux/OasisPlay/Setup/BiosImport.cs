// All of the BIOS files of the program used before (EmuDeck, RetroDECK, RetroBat), Windows and Linux the same. The setup runs it on each
// one ticked (Installer.cs; Windows: Install-Steps.ps1 runs "oasis-play bios-import"), and a PC that has Oasis Play already gets it once
// after the update, behind the games (Library/LibraryJobs.cs):
//   known   what the catalog's emulators need, for every system (chosen or not): where it goes today, under the name the emulator opens,
//           found by name or by what is in it (Bios.cs)
//   later   the rest of their BIOS files, for systems Oasis Play does not have yet: BIOS/Other/<the same folders>. No emulator reads that
//           folder. When a new version knows a new system, what it needs is taken from there by itself (Once)
// Copied, never moved. A file that is here already (the same content, under any name) is left out, and a different one of the same name
// stays: theirs is kept beside it as "name (2)". Not taken: what is no BIOS (Skip): saves, memory cards, caches, textures, pictures,
// games, and the free system files libretro has for its cores (Dolphin's Sys, PPSSPP, ScummVM, blueMSX: the setup downloads its own).
// Links are followed for the known files only (EmuDeck links the Switch emulators' keys and firmware into its folder), and for the two
// places where the files themselves are behind a link: shadPS4's sys_modules and Azahar's keys.
// Tools/bios-import.json: done, with the catalog's items it was done for. No BIOS file is ever downloaded or sent anywhere.
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class BiosImport
{
    static string BiosDir => Path.Combine(Paths.Root, "BIOS");
    public static string Other => Path.Combine(BiosDir, "Other");
    static string DoneFile => Path.Combine(Paths.Root, "Tools", "bios-import.json");
    static readonly StringComparison Any = StringComparison.OrdinalIgnoreCase;
    const long Spare = 1L << 30;   // left free on the disk for the rest

    // ---------------- what is no BIOS
    static readonly HashSet<string> SkipDirs = new(StringComparer.OrdinalIgnoreCase)
    {
        "saves", "save", "savefiles", "states", "savestates", "savestate", "sstates", "memcards", "memcard", "memorycards", "gamesaves", "nvram", "cfg", "config", "configs",
        "cache", "caches", "shaders", "shader_cache", "shadercache", "shader", "textures", "texture", "hires_texture", "texture_dump", "hdpacks", "replacements",
        "screenshots", "snapshots", "snap", "snaps", "images", "artwork", "videos", "media", "downloaded_media", "cheats", "patches", "logs", "log", "samples", "roms", "games",
        "dolphin-emu", "ppsspp", "scummvm", "machines", "databases", "resources", "rtp", "themes", "lang", "docs", "backup", "backups"
    };
    static readonly HashSet<string> SkipExt = new(StringComparer.OrdinalIgnoreCase)
    {
        ".srm", ".sav", ".state", ".ps2", ".mcr", ".mcd", ".mc", ".gme", ".vmu", ".vms", ".eep", ".sra", ".fla", ".mpk", ".nv", ".bkr", ".brm", ".smpc", ".bcr", ".rtc",
        ".png", ".jpg", ".jpeg", ".webp", ".bmp", ".gif", ".svg", ".ico", ".dds", ".tga", ".hts", ".htc", ".mp4", ".mkv", ".avi", ".webm", ".mp3", ".ogg", ".wav", ".flac",
        ".md", ".pdf", ".html", ".htm", ".log", ".cache", ".glsl", ".glslp", ".slang", ".slangp", ".cg", ".cgp", ".ini", ".cfg", ".json", ".xml", ".yml", ".yaml", ".lua", ".py", ".sh", ".bat", ".ps1", ".url", ".lnk",
        ".ttf", ".otf", ".exe", ".dll", ".so", ".tmp", ".part", ".bak", ".old", ".db", ".qcow2", ".iso", ".chd", ".cue", ".rvz", ".wbfs", ".nsp", ".nsz", ".xci", ".xcz", ".wua", ".wud", ".wux", ".cso", ".gcm", ".gdi", ".cdi", ".m3u"
    };
    static bool Skip(string rel, FileInfo f)
    {
        var dirs = rel.Split('/', '\\'); if (dirs.SkipLast(1).Any(d => SkipDirs.Contains(d) || d.StartsWith('.'))) return true;
        if (SkipExt.Contains(f.Extension) || f.Name.StartsWith('.') || Regex.IsMatch(f.Name, @"^vmu_save|nvmem|\.state\d*(\.auto)?$|^(readme|systeminfo|metadata)\b", RegexOptions.IgnoreCase)) return true;
        if (f.Extension.Equals(".txt", Any) && !Regex.IsMatch(f.Name, "key|seed", RegexOptions.IgnoreCase)) return true;   // (aes_keys.txt, keys.txt; the rest are notes)
        return f.Length == 0 || f.Length > Spare;
    }

    // ---------------- what would be copied
    public sealed class Plan
    {
        public List<(FileInfo from, string to)> Known = new(), Later = new();
        public long KnownBytes => Known.Sum(x => x.from.Length); public long LaterBytes => Later.Sum(x => x.from.Length);
    }
    static readonly EnumerationOptions Deep = new() { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 8 };
    static List<FileInfo> Files(string dir)
    {
        var l = new List<FileInfo>(); var sw = System.Diagnostics.Stopwatch.StartNew();
        try { foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", Deep)) { l.Add(f); if (l.Count >= 100000 || sw.Elapsed.TotalSeconds > 60) break; } } catch (Exception x) { Ui.Log("BIOS import: " + x.Message); }
        return l;
    }
    /// their own files, no folder behind a link (but the two named above)
    static IEnumerable<FileInfo> Own(DirectoryInfo d, int depth = 0)
    {
        if (depth > 8) yield break; List<FileSystemInfo> l; try { l = d.EnumerateFileSystemInfos().ToList(); } catch { yield break; }
        foreach (var e in l)
        {
            bool link; try { link = e.LinkTarget != null; } catch { continue; }
            if (e is DirectoryInfo s) { if (!link || s.Name is "sys_modules" || (s.Name == "keys" && d.Name.Equals("azahar", Any))) foreach (var f in Own(s, depth + 1)) yield return f; }
            else if (e is FileInfo f && !link) yield return f;
        }
    }
    static string? Here(string dir, string name) { try { return Directory.Exists(dir) ? Directory.EnumerateFiles(dir).FirstOrDefault(f => Path.GetFileName(f).Equals(name, Any)) : null; } catch { return null; } }

    /// folders: the programs' BIOS folders; later: the files no system here uses too
    public static Plan Look(IEnumerable<string> folders, bool later = true)
    {
        var p = new Plan(); var to = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var ours = Paths.Real(BiosDir).TrimEnd('/', '\\');
        // what is here, by size: read only when a file of theirs has the same size
        var bySize = new Dictionary<long, List<FileInfo>>(); void Has(FileInfo f) { if (!bySize.TryGetValue(f.Length, out var l)) bySize[f.Length] = l = new(); l.Add(f); }
        if (later && Directory.Exists(BiosDir)) foreach (var f in Files(BiosDir)) Has(f);
        bool Same(FileInfo f) => bySize.TryGetValue(f.Length, out var l) && Bios.Sum(f) is { Length: > 0 } m && l.Any(o => Bios.Sum(o) == m);
        bool Put(FileInfo f, string dest) { if (File.Exists(dest) || Here(Path.GetDirectoryName(dest)!, Path.GetFileName(dest)) != null || !to.Add(dest)) return false; p.Known.Add((f, dest)); return true; }
        foreach (var dir in folders.Where(d => d != "" && Directory.Exists(d)).Distinct())
        {
            var real = Paths.Real(dir).TrimEnd('/', '\\'); bool own = real.Equals(Paths.Real(Other).TrimEnd('/', '\\'), Any);
            if (!own && (real.Equals(ours, Any) || real.StartsWith(ours + Path.DirectorySeparatorChar, Any))) continue;
            var all = Files(dir); var used = new HashSet<string>(); if (!own) foreach (var f in all) if (Skip(Path.GetRelativePath(dir, f.FullName), f)) used.Add(f.FullName);
            var good = all.Where(f => !used.Contains(f.FullName)).ToList();
            foreach (var it in Bios.Items())
            {
                string id = (string)it["id"]!;
                // (Emulators/<name>: only an emulator that is here; the setup puts its own there after this)
                var dests = Bios.Folders(it).Where(d => !d.rel.StartsWith("Emulators/", Any) || Directory.Exists(Path.Combine(Paths.Root, string.Join('/', d.rel.Split('/').Take(2))))).Select(d => d.path).ToList();
                var hits = good.Where(f => Bios.Match(it, f)).ToList(); if (hits.Count == 0) continue;
                if (id is "swfw" or "prodkeys") foreach (var f in hits) used.Add(f.FullName);   // (another version of the firmware or the keys is of no use later)
                if (dests.Count == 0) continue;
                if (id == "swfw") { if (dests.Any(d => Directory.Exists(d) && Directory.EnumerateFiles(d).Any(f => Path.GetExtension(f).ToLowerInvariant() is ".nca" or ".zip"))) continue; }
                if (id == "prodkeys") dests = dests.Where(d => Here(d, "prod.keys") == null).ToList();   // (ours stay as they are: never one of each)
                foreach (var (src, name) in Bios.Choose(it, hits))
                    foreach (var d in dests) if (Put(src, Path.Combine(d, name))) used.Add(src.FullName);
            }
            if (!later || own) continue;
            foreach (var (f, dest) in p.Known) Has(f);
            foreach (var f in Own(new DirectoryInfo(dir)))
            {
                try
                {
                    var rel = Path.GetRelativePath(dir, f.FullName); if (used.Contains(f.FullName) || Skip(rel, f) || Same(f)) continue;
                    var at = Path.Combine(Other, rel); var stem = Path.Combine(Path.GetDirectoryName(at)!, Path.GetFileNameWithoutExtension(at));
                    for (int n = 2; File.Exists(at) || to.Contains(at); n++) at = $"{stem} ({n}){f.Extension}";
                    to.Add(at); p.Later.Add((f, at)); Has(f);
                }
                catch (Exception x) { Ui.Log($"BIOS import: {f.Name}: {x.Message}"); }
            }
        }
        return p;
    }

    // ---------------- the copy
    /// wait: called before each file (it returns when no game is being played, false: stop now). added: files for the systems here,
    /// kept: for later; full: not all of it had room; stopped: not to its end
    public static (int added, int kept, bool full, bool stopped) Run(IEnumerable<string> folders, Action<string> log, Func<bool>? wait = null, bool later = true)
    {
        var l = folders.ToList(); var p = Look(l, later); int added = 0, kept = 0; bool full = false; var names = new HashSet<string>();
        if (p.Known.Count + p.Later.Count == 0) { log($"BIOS files: nothing new in {string.Join(", ", l)}"); return (0, 0, false, false); }
        log($"BIOS files from {string.Join(", ", l)}: {p.Known.Count} for the systems here ({Mb(p.KnownBytes)} MB), {p.Later.Count} more kept for later ({Mb(p.LaterBytes)} MB)");
        bool Room(long n) { var d = Paths.Disk(Paths.Root); try { return d == null || d.AvailableFreeSpace - n > Spare; } catch { return true; } }
        foreach (var (f, to) in p.Known)
        {
            if (wait?.Invoke() == false) return (added, kept, full, true);
            if (!Room(f.Length)) { full = true; log($"   no room for {f.Name}"); continue; }
            if (Bios.Copy(f.FullName, to) && names.Add(f.FullName)) added++;
        }
        if (p.Later.Count > 0 && !Room(p.LaterBytes)) { full = true; log($"   no room for the {p.Later.Count} files for later: left out"); }
        else foreach (var (f, to) in p.Later) { if (wait?.Invoke() == false) return (added, kept, full, true); if (Bios.Copy(f.FullName, to)) kept++; }
        if (kept > 0) Note();
        log($"BIOS files: {added} put in place, {kept} kept for later in BIOS/Other"); return (added, kept, full, false);
    }
    public static string Mb(long n) => n == 0 ? "0" : n < 1 << 20 ? "1" : $"{n / (1 << 20)}";
    static void Note()
    {
        try
        {
            File.WriteAllText(Path.Combine(Other, "README.txt"), "System files from the program you used before, for systems Oasis Play does not have yet. No emulator reads this folder.\nWhen a new version adds one of these systems, it takes what it needs from here.\n\n" +
                "ملفات نظام من البرنامج اللي كنت تستخدمه، لأجهزة ما هي موجودة في Oasis Play للحين. ما يقرأ هالمجلد أي محاكي.\nإذا انضاف جهاز منها في نسخة جديدة، ياخذ اللي يحتاجه من هنا لحاله.\n", new System.Text.UTF8Encoding(OperatingSystem.IsWindows()));
        }
        catch { }
    }

    // ---------------- done once
    static JsonNode? Done() { try { return JsonNode.Parse(File.ReadAllText(DoneFile)); } catch { return null; } }
    static void Mark(bool full)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(DoneFile)!); File.WriteAllText(DoneFile, new JsonObject { ["items"] = new JsonArray(Bios.Items().Select(i => (JsonNode)(string)i["id"]!).ToArray()), ["full"] = full }.ToJsonString()); }
        catch (Exception x) { Ui.Log("BIOS import: " + x.Message); }
    }
    /// the setup's: the ticked programs' folders (none: only noted, so the look after an update does not take what was not wanted)
    public static void Setup(IEnumerable<string> folders, Action<string> log)
    {
        var l = folders.Where(Directory.Exists).ToList(); bool full = false; VideoImport.Fresh();
        try { if (l.Count > 0) full = Run(l, log).full; } catch (Exception x) { log("BIOS files: " + x.Message); }
        Mark(full);
    }
    /// behind the games: once after the update, what the programs found on this PC have and is not here; later, only when this version
    /// knows a file the last one did not, what is in BIOS/Other for it
    public static (int added, int kept) Once(Action<string> log, Func<bool>? wait = null)
    {
        var d = Done(); List<string> from; bool later = true;
        if (d == null || (bool?)d["full"] == true) from = Existing.Find().Select(f => f.Bios).Where(b => b != "").Distinct().ToList();
        else
        {
            var had = d["items"]?.AsArray().Select(x => (string)x!).ToHashSet() ?? new();
            if (Bios.Items().All(i => had.Contains((string)i["id"]!))) return (0, 0);
            from = new() { Other }; later = false;
        }
        if (from.Count == 0) { Mark(false); return (0, 0); }
        var r = Run(from, log, wait, later); if (!r.stopped) Mark(r.full);
        return (r.added, r.kept);
    }

    /// oasis-play bios-import --root <root> [--from <BIOS folder>]... [--once] [--dry] (Windows: Install-Steps.ps1; no console: Tools/migrate-log.txt)
    public static int Cli(string[] args)
    {
        string A(string k) => args.SkipWhile(a => a != k).Skip(1).FirstOrDefault() ?? "";
        if (A("--root") != "") Paths.RootOverride = A("--root");
        var logFile = Path.Combine(Paths.Root, "Tools", "migrate-log.txt");
        void Log(string m) { Console.WriteLine(m); try { File.AppendAllText(logFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss  ") + m + Environment.NewLine); } catch { } }
        var from = args.Select((a, i) => (a, i)).Where(x => x.a == "--from" && x.i + 1 < args.Length).Select(x => args[x.i + 1]).ToList();
        if (args.Contains("--dry")) { var p = Look(from); foreach (var (f, to) in p.Known) Console.WriteLine($"known  {f.FullName} -> {to}"); foreach (var (f, to) in p.Later) Console.WriteLine($"later  {f.FullName} -> {to}"); return 0; }
        if (args.Contains("--once")) { var r = Once(Log); Console.WriteLine($"added {r.added}, kept {r.kept}"); return 0; }
        Setup(from, Log); return 0;
    }
}
