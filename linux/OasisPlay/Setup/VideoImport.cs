// The videos the player already had in EmuDeck, RetroDECK, ES-DE, RetroBat or LaunchBox: brought in once, for the games that are in our lists. Windows and Linux the same. Nothing is downloaded, and theirs stay where they are.
//   where    the MediaDirectory in their es_settings.xml, and the usual places (<ES-DE>/downloaded_media, EmuDeck's tools/downloaded_media and
//            storage/downloaded_media): <system>/videos/<sub folder>/<game's file name>.mp4
//            RetroBat (and lists beside the games): the <video> in each system's gamelist.xml, and roms/<system>/videos/<game>-video.mp4
//            LaunchBox: Videos/<platform>/<title>-01.mp4, the game's file by its title in Data/Platforms/<platform>.xml
//   which    a game's of the same system (Bios-like folder names: GameDetect.ByName) with the same file name; then the same name in another
//            sub folder; then the same letters and numbers (a disc's number left out); last, the name without its (USA) and [v1.1]
//   to       our downloaded_media/<system>/videos under our game's name. On the same disk the same file under a second name (a hard link: no
//            space, no wait, and it stays when the old program is deleted); on another disk, or one that has no links (exFAT), a copy
// When: the setup only notes which programs were ticked (Later, Fresh); the games take them in behind the screen on the first start, when the
// lists are there (LibraryJobs.cs), waiting while a game is played. An install from before gets it once after the update, from what is
// found on this PC. Tools/video-import.json: from (their games folders), done. It copies only while the disk keeps plenty free (Much).
// Any time after: Settings > «افحص وصلّح» > «فيديوهات الألعاب» (Repair.cs), from the programs found (Here) or a folder picked by hand (Picked).
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using OasisPlay.Library;

namespace OasisPlay.Setup;

public static class VideoImport
{
    static bool Win => OperatingSystem.IsWindows();
    static string H => Paths.Home;
    static string DoneFile => Path.Combine(Paths.Root, "Tools", "video-import.json");
    const long Spare = 2L << 30;
    /// what the import behind the games leaves free: it was not asked for, so it never fills a disk
    static long Much(DriveInfo d) => Math.Max(20L << 30, d.TotalSize / 10);
    /// the videos it left on their disk for that (or because videos are off here): "Games' videos" in Check and fix brings them, with their size said first
    public static int Left { get; private set; }

    // ---------------- the setup's note
    static (List<string> from, bool done)? Note()
    {
        try { var j = JsonNode.Parse(File.ReadAllText(DoneFile))!; return (j["from"]!.AsArray().Select(x => (string)x!).ToList(), (bool?)j["done"] == true); } catch { return null; }
    }
    static void Write(List<string> from, bool done)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(DoneFile)!); File.WriteAllText(DoneFile, new JsonObject { ["from"] = new JsonArray(from.Select(f => (JsonNode)f).ToArray()), ["done"] = done }.ToJsonString()); }
        catch (Exception x) { Ui.Log("videos from before: " + x.Message); }
    }
    /// a program ticked in the setup, by its games folder (Migrate.Run)
    public static void Later(string roms) { var n = Note(); Write((n is { done: false } o ? o.from : new()).Append(roms).Distinct().ToList(), false); }
    /// a new install: nothing noted yet = nothing wanted (so the look after an update does not take it later)
    public static void Fresh() { if (Note() == null) Write(new(), true); }

    // ---------------- where theirs are
    /// one program: its games folder, or folders picked by hand (own: only what is inside them, not this PC's ES-DE)
    public record Place(string Name, List<string> Roms, List<string> Dirs, bool Own);
    static bool RetroBat(string home) => File.Exists(Path.Combine(home, "retrobat.exe")) || Directory.Exists(Path.Combine(home, "emulationstation"));
    static bool LaunchBox(string home) => Directory.Exists(Path.Combine(home, "Data", "Platforms"));
    static string HomeOf(string roms) => Path.GetDirectoryName(roms.TrimEnd('/', '\\')) ?? roms;
    static Place Of(string roms, string name = "") => new(name, new() { roms }, new(), RetroBat(HomeOf(roms)) || LaunchBox(HomeOf(roms)));
    /// the programs on this PC, those ticked in the setup, and ES-DE's own folder when its games are gone
    public static List<Place> Here()
    {
        var l = Existing.Find().Select(f => Of(f.Roms, f.Name)).ToList();
        foreach (var r in Note()?.from ?? new()) if (Directory.Exists(r) && !l.Any(p => Paths.Real(p.Roms[0]) == Paths.Real(r))) l.Add(Of(r));
        // (LaunchBox with its games somewhere else: its own Games folder is empty, and Existing.Find does not count it)
        if (Win) foreach (var lb in Existing.WinDrives().Append(H).Select(d => Path.Combine(d, "LaunchBox")).Where(LaunchBox)) if (!l.Any(p => p.Name == "LaunchBox" && Paths.Real(HomeOf(p.Roms[0])) == Paths.Real(lb))) l.Add(Of(Path.Combine(lb, "Games"), "LaunchBox"));
        l.Add(new("ES-DE", new() { Path.Combine(H, "ROMs") }, new(), false)); return l;
    }
    /// a folder picked by hand: the program's folder, a drive it is on, its games folder, or the videos' own folders
    public static List<Place> Picked(string dir)
    {
        var roms = new List<string>(); var dirs = new List<string>(); dir = dir.Length > 3 ? dir.TrimEnd('/', '\\') : dir;
        foreach (var d in new[] { "", "Emulation", "RetroBat", "LaunchBox", "retrodeck", "ES-DE", "Games" }.Select(n => n == "" ? dir : Path.Combine(dir, n)).Where(Directory.Exists))
        {
            roms.Add(Path.Combine(d, "roms"));   // (there or not: the videos' folder is looked for beside it)
            if (LaunchBox(d)) roms.Add(Path.Combine(d, "Games"));
            dirs.Add(d);
        }
        roms.Add(dir); return new() { new(Path.GetFileName(dir) is { Length: > 0 } n1 ? n1 : dir, roms, dirs, true) };
    }
    static IEnumerable<string> MediaDirs(string roms, bool own)
    {
        var home = HomeOf(roms); var es = new List<string> { Path.Combine(home, "ES-DE"), Path.Combine(home, "storage", "es-de") };
        if (Win) es.Add(Path.Combine(home, "tools", "EmulationStation-DE", "ES-DE"));
        if (!own)
        {
            es.Insert(0, Path.Combine(H, ".emulationstation")); es.Insert(0, Path.Combine(H, "ES-DE"));
            if (Win) es.Insert(0, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EmuDeck", "EmulationStation-DE", "ES-DE"));
            else es.Add(Path.Combine(H, ".var/app/net.retrodeck.retrodeck/config/ES-DE"));
        }
        return Media(es).Concat(new[] { "tools", "storage", "" }.SelectMany(d => new[] { Path.Combine(home, d, "downloaded_media"), Path.Combine(home, d, "download_media") }));
    }
    static List<string> Media(IEnumerable<string> es)
    {
        var l = new List<string>();
        foreach (var e in es)
            foreach (var f in new[] { Path.Combine(e, "settings", "es_settings.xml"), Path.Combine(e, "es_settings.xml") })
                try
                {
                    // (its settings file has no single root element: read by its lines)
                    if (File.Exists(f) && Regex.Match(File.ReadAllText(f), "name=\"MediaDirectory\"\\s+value=\"([^\"]+)\"") is { Success: true } m)
                    { var p = System.Net.WebUtility.HtmlDecode(m.Groups[1].Value).Replace("%HOME%", H).Replace("%ESPATH%", Path.GetDirectoryName(e)); l.Add(p.StartsWith("~/") ? H + p[1..] : p); }
                }
                catch { }
        l.AddRange(es.Select(e => Path.Combine(e, "downloaded_media"))); return l;
    }

    // ---------------- their videos, a system at a time: the name of the game's file (or the title), and the video
    record Shelf(string System, List<(string key, string file)> Videos);
    static IEnumerable<string> Folders(string d) { try { return Directory.Exists(d) ? Directory.GetDirectories(d) : Array.Empty<string>(); } catch { return Array.Empty<string>(); } }
    static List<string> Clips(string d, bool deep)
    {
        try { return Directory.Exists(d) ? Directory.EnumerateFiles(d, "*", deep ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).Where(Videos.IsVideo).Order(StringComparer.Ordinal).ToList() : new(); }
        catch (Exception x) { Ui.Log($"videos from before, {d}: {x.Message}"); return new(); }
    }
    static string Rel(string dir, string f) => Path.ChangeExtension(Path.GetRelativePath(dir, f), null)!.Replace('\\', '/');
    /// "Game-video" (RetroBat), "Title-01", "Title.<id>-01" (LaunchBox): the name alone
    static string Bare(string n) => Regex.Replace(n, @"(\.?[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12})?-(\d{1,2}|video)$", "", RegexOptions.IgnoreCase);
    static IEnumerable<Shelf> Shelves(Place p)
    {
        var ours = Paths.Real(Path.Combine(Paths.Root, "ES-DE", "ES-DE", "downloaded_media"));
        var media = p.Roms.SelectMany(r => MediaDirs(r, p.Own)).Concat(p.Dirs).Concat(Media(p.Dirs)).Where(Directory.Exists).DistinctBy(Paths.Real).Where(d => Paths.Real(d) != ours).ToList();
        foreach (var sd in media.SelectMany(Folders)) { var vd = Path.Combine(sd, "videos"); yield return new(Path.GetFileName(sd), Clips(vd, true).Select(f => (Rel(vd, f), f)).ToList()); }
        // lists and videos beside the games (RetroBat)
        foreach (var roms in p.Roms)
            foreach (var sd in Folders(roms))
            {
                var sys = Path.GetFileName(sd); var l = new List<(string, string)>();
                foreach (var gl in new[] { Path.Combine(sd, "gamelist.xml"), Path.Combine(HomeOf(roms), "emulationstation", ".emulationstation", "gamelists", sys, "gamelist.xml") }.Where(File.Exists))
                    try
                    {
                        foreach (var g in XDocument.Parse("<all>" + Regex.Replace(File.ReadAllText(gl), @"^\s*<\?xml[^>]*\?>", "") + "</all>").Descendants("game"))
                        {
                            string path = ((string?)g.Element("path") ?? "").Replace('\\', '/'), v = ((string?)g.Element("video") ?? "").Replace('\\', '/'); if (path == "" || v == "") continue;
                            v = v.StartsWith("~/") ? Path.Combine(H, v[2..]) : Path.IsPathRooted(v) ? v : Path.Combine(sd, v.StartsWith("./") ? v[2..] : v);
                            if (Videos.IsVideo(v) && File.Exists(v)) l.Add((Path.ChangeExtension(path.StartsWith("./") ? path[2..] : Path.GetFileName(path), null)!, v));
                        }
                    }
                    catch (Exception x) { Ui.Log($"videos from before, {gl}: {x.Message}"); }
                foreach (var vd in new[] { Path.Combine(sd, "videos"), Path.Combine(sd, "media", "videos") }) l.AddRange(Clips(vd, true).Select(f => (Bare(Rel(vd, f)), f)));
                if (l.Count > 0) yield return new(sys, l);
            }
        foreach (var home in p.Roms.Select(HomeOf).Where(LaunchBox).DistinctBy(Paths.Real))
            foreach (var vd in Folders(Path.Combine(home, "Videos")))
            {
                // (the videos at the top of the platform's folder first; its trailers and the like for a game with no other)
                var sys = Path.GetFileName(vd); var files = Clips(vd, false).Concat(Folders(vd).Where(d => !Path.GetFileName(d).Contains("Marquee", StringComparison.OrdinalIgnoreCase)).SelectMany(d => Clips(d, true))).Select(f => (key: Bare(Path.GetFileNameWithoutExtension(f)), f)).ToList();
                if (files.Count == 0) continue;
                var byTitle = new Dictionary<string, string>(); foreach (var (k, f) in files) if (Plain(k) is { Length: > 0 } t) byTitle.TryAdd(t, f);
                var l = new List<(string, string)>(); var xml = Path.Combine(home, "Data", "Platforms", sys + ".xml");
                try
                {
                    if (File.Exists(xml)) foreach (var g in XDocument.Load(xml).Root!.Elements("Game"))
                    {
                        var app = ((string?)g.Element("ApplicationPath") ?? "").Replace('\\', '/'); if (app == "") continue;
                        var own = ((string?)g.Element("VideoPath") ?? "").Replace('\\', '/'); if (own != "" && !Path.IsPathRooted(own)) own = Path.Combine(home, own);
                        if (own != "" && Videos.IsVideo(own) && File.Exists(own) || byTitle.TryGetValue(Plain((string?)g.Element("Title") ?? ""), out own)) l.Add((Path.GetFileNameWithoutExtension(app), own!));
                    }
                }
                catch (Exception x) { Ui.Log($"videos from before, {xml}: {x.Message}"); }
                l.AddRange(files); yield return new(sys, l);
            }
        // picked by hand: <system>/<game>.mp4, or that one system's folder
        foreach (var d in p.Dirs.SelectMany(d => Folders(d).Append(d))) if (GameDetect.ByName(Path.GetFileName(d)) != null) yield return new(Path.GetFileName(d), Clips(d, false).Select(f => (Bare(Path.GetFileNameWithoutExtension(f)), f)).ToList());
    }

    // ---------------- what goes where
    static string Plain(string s) => new(Regex.Replace(s, @"[\(\[](disc|disk|cd|side)\s*\w+[^\)\]]*[\)\]]", "", RegexOptions.IgnoreCase).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    static string NoTags(string s) => Plain(Regex.Replace(s, @"\s*(\([^\)]*\)|\[[^\]]*\])", ""));
    /// how many games the lists show, and how many of them have a video
    public static (int games, int with) Count()
    {
        int n = 0, with = 0; var lists = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "gamelists"); if (!Directory.Exists(lists)) return (0, 0);
        foreach (var d in Directory.EnumerateDirectories(lists))
        {
            var sys = Path.GetFileName(d); var gl = Path.Combine(d, "gamelist.xml"); if (sys is "multiplayer" or "settings" or "exit" or "players" || !File.Exists(gl)) continue;
            try
            {
                var vd = Videos.Dir(sys); var have = Clips(vd, true).Select(f => Rel(vd, f)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var g in XDocument.Load(gl).Root!.Elements("game"))
                { var p = ((string?)g.Element("path") ?? "").Replace('\\', '/'); if (p == "" || (string?)g.Element("hidden") == "true") continue; n++; if (have.Contains(Path.ChangeExtension(p.StartsWith("./") ? p[2..] : p, null)!)) with++; }
            }
            catch (Exception x) { Ui.Log($"videos, {sys}: {x.Message}"); }
        }
        return (n, with);
    }
    /// the games of every system here that have no video yet, by their file's name with its sub folder, without its type
    static Dictionary<string, List<string>> Games()
    {
        var r = new Dictionary<string, List<string>>(); var lists = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "gamelists"); if (!Directory.Exists(lists)) return r;
        foreach (var d in Directory.EnumerateDirectories(lists))
        {
            var sys = Path.GetFileName(d); var gl = Path.Combine(d, "gamelist.xml"); if (sys is "multiplayer" or "settings" or "exit" or "players" || !File.Exists(gl)) continue;
            try
            {
                var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var vd = Videos.Dir(sys);
                if (Directory.Exists(vd)) foreach (var f in Directory.EnumerateFiles(vd, "*", SearchOption.AllDirectories)) if (Videos.IsVideo(f)) have.Add(Path.ChangeExtension(Path.GetRelativePath(vd, f), null)!.Replace('\\', '/'));
                var l = XDocument.Load(gl).Root!.Elements("game").Select(e => ((string?)e.Element("path") ?? "").Replace('\\', '/')).Select(p => p.StartsWith("./") ? p[2..] : p)
                    .Where(p => p != "" && !Path.IsPathRooted(p)).Select(p => Path.ChangeExtension(p, null)!).Where(k => !have.Contains(k)).Distinct().ToList();
                if (l.Count > 0) r[sys] = l;
            }
            catch (Exception x) { Ui.Log($"videos from before, {sys}: {x.Message}"); }
        }
        return r;
    }
    public static List<(FileInfo from, string to, string prog)> Look(IEnumerable<Place> places)
    {
        var plan = new List<(FileInfo, string, string)>(); var games = Games(); if (games.Count == 0) return plan;
        foreach (var place in places)
            foreach (var sh in Shelves(place))
            {
                if (sh.Videos.Count == 0) continue;
                var name = sh.System.ToLowerInvariant(); var sys = games.ContainsKey(name) ? name : GameDetect.ByName(name); if (sys == null || !games.TryGetValue(sys, out var want) || want.Count == 0) continue;
                var same = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var stem = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var plain = new Dictionary<string, string>(); var loose = new Dictionary<string, string>();
                foreach (var (k, f) in sh.Videos)
                { var b = Path.GetFileName(k); same.TryAdd(k, f); stem.TryAdd(b, f); if (Plain(b) is { Length: > 0 } p) plain.TryAdd(p, f); if (NoTags(b) is { Length: > 0 } q) loose.TryAdd(q, f); }
                foreach (var k in want.ToList())
                {
                    var b = Path.GetFileName(k);
                    if (!same.TryGetValue(k, out var f) && !stem.TryGetValue(b, out f) && !plain.TryGetValue(Plain(b), out f) && !loose.TryGetValue(NoTags(b), out f)) continue;
                    var fi = new FileInfo(Paths.Real(f)); if (!fi.Exists || fi.Length == 0) continue;
                    plan.Add((fi, Path.Combine(Videos.Dir(sys), k.Replace('/', Path.DirectorySeparatorChar)) + Path.GetExtension(f).ToLowerInvariant(), place.Name)); want.Remove(k);
                }
            }
        return plan;
    }
    /// how many videos those are (one for two discs is one), what has to be copied from another disk, and whose they are
    public static (int videos, long copy, List<string> from) Sum(List<(FileInfo from, string to, string prog)> plan)
    {
        string Disk(string p) => Paths.Disk(p)?.Name ?? ""; var here = Disk(Paths.Root); if (Paths.Disk(Paths.Root)?.DriveFormat.Contains("fat", StringComparison.OrdinalIgnoreCase) == true) here = "-";   // (exFAT has no second names: copies)
        var one = plan.DistinctBy(p => p.from.FullName).ToList();
        return (one.Count, plan.Where(p => Disk(p.from.DirectoryName!) != here).Sum(p => p.from.Length), plan.Select(p => p.prog).Where(n => n != "").Distinct().ToList());
    }

    // ---------------- the same file under a second name, else a copy
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool CreateHardLinkW(string name, string file, nint security);
    [DllImport("libc", EntryPoint = "link")] static extern int link(string file, string name);
    static bool Link(string file, string name) { try { return Win ? CreateHardLinkW(name, file, 0) : link(file, name) == 0; } catch { return false; } }

    /// wait: before each one (it returns when no game is being played, false: stop now). big: called once before copies of more than 300 MB
    /// (how many, their size). alone: behind the games, see Much. step: the one it is on, of how many. Gives how many came in, and whether it is all done (no room, or stopped: another time)
    public static (int added, bool done) Run(IEnumerable<Place> places, Action<string> log, Func<bool>? wait = null, Action<int, long>? big = null, Action<int, int>? step = null, bool alone = false)
    {
        var plan = Look(places); if (plan.Count == 0) { log("videos from before: none for the games here"); return (0, true); }
        log($"videos from before: {plan.Count} ({plan.Sum(p => p.from.Length) >> 20} MB)"); int linked = 0; bool told = false; var came = new HashSet<string>(); var left = new HashSet<string>(); Left = 0;
        for (int i = 0; i < plan.Count; i++)
        {
            var (f, to, _) = plan[i]; if (wait?.Invoke() == false) return (came.Count, false); step?.Invoke(i + 1, plan.Count);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(to)!); if (File.Exists(to)) continue;
                if (Link(f.FullName, to)) { came.Add(f.FullName); linked++; continue; }
                var d = Paths.Disk(Paths.Root);
                if (alone && (!Videos.On || d != null && d.AvailableFreeSpace - f.Length < Much(d))) { left.Add(f.FullName); continue; }
                if (!told)
                {
                    // (only what there is room for)
                    told = true; long room = d == null ? long.MaxValue : d.AvailableFreeSpace - (alone ? Much(d) : Spare), size = 0; int c = 0;
                    foreach (var p in plan.Skip(i)) { if (size + p.from.Length > room) break; size += p.from.Length; c++; }
                    if (size > 300L << 20) big?.Invoke(c, size);
                }
                if (d != null && d.AvailableFreeSpace - f.Length < Spare) { log($"   no room for the other {plan.Count - i}: later"); return (came.Count, false); }
                var tmp = to + ".new"; File.Copy(f.FullName, tmp, true); File.Move(tmp, to, true); came.Add(f.FullName);
            }
            catch (Exception x) { log($"   {f.Name}: {x.Message}"); }
        }
        Left = left.Count; if (Left > 0) log($"videos from before: {Left} left where they are (room, or videos are off)");
        log($"videos from before: {came.Count} in place ({linked} of the games' {plan.Count} with no space of their own)"); return (came.Count, true);
    }
    /// behind the games, once
    public static int Once(Action<string> log, Func<bool>? wait = null, Action<int, long>? big = null)
    {
        var note = Note(); if (note is { done: true }) return 0;
        var places = note is { } o ? o.from.Select(r => Of(r)).ToList() : Here(); var from = places.SelectMany(p => p.Roms).ToList();
        var (n, done) = places.Count == 0 ? (0, true) : Run(places, log, wait, big, alone: true);
        Write(from, done); return n;
    }
    /// oasis-play video-import --root <root> [--from <their games folder>]... [--pick <folder>] [--here] [--dry] (tests; without any: as behind the games)
    public static int Cli(string[] args)
    {
        string A(string k) => args.SkipWhile(a => a != k).Skip(1).FirstOrDefault() ?? "";
        if (A("--root") != "") Paths.RootOverride = A("--root");
        var from = args.Select((a, i) => (a, i)).Where(x => x.a == "--from" && x.i + 1 < args.Length).Select(x => args[x.i + 1]).ToList();
        var places = A("--pick") != "" ? Picked(A("--pick")) : args.Contains("--here") ? Here() : from.Select(r => Of(r)).ToList();
        if (args.Contains("--dry")) { var plan = Look(places); foreach (var (f, to, pr) in plan) Console.WriteLine($"[{pr}] {f.FullName} -> {to}"); Console.WriteLine($"{Sum(plan)} {Count()}"); return 0; }
        Console.WriteLine(places.Count > 0 ? Run(places, Console.WriteLine).ToString() : $"added {Once(Console.WriteLine)}"); return 0;
    }
}
