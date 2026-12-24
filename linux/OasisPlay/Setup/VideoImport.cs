// The videos the player already had in EmuDeck, RetroDECK or ES-DE (ES-DE's scraper put them there): brought in once, for the games that are in
// our lists. Windows and Linux the same. Nothing is downloaded, and theirs stay where they are.
//   where    the MediaDirectory in their es_settings.xml, and the usual places (<ES-DE>/downloaded_media, EmuDeck's tools/downloaded_media and
//            storage/downloaded_media): <system>/videos/<sub folder>/<game's file name>.mp4
//   which    a game's of the same system (Bios-like folder names: GameDetect.ByName) with the same file name; then the same name in another
//            sub folder; then the same letters and numbers (a disc's number left out)
//   to       our downloaded_media/<system>/videos under our game's name. On the same disk the same file under a second name (a hard link: no
//            space, no wait, and it stays when the old program is deleted); on another disk, or one that has no links (exFAT), a copy
// When: the setup only notes which programs were ticked (Later, Fresh); the games take them in behind the screen on the first start, when the
// lists are there (LibraryJobs.cs), waiting while a game is played. An install from before gets it once after the update, from what is
// found on this PC. Tools/video-import.json: from (their games folders), done. Not enough room: the rest at another start.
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
    static IEnumerable<string> MediaDirs(string roms)
    {
        var home = Path.GetDirectoryName(roms.TrimEnd('/', '\\')) ?? roms; var es = new List<string> { Path.Combine(H, "ES-DE"), Path.Combine(H, ".emulationstation"), Path.Combine(home, "ES-DE"), Path.Combine(home, "storage", "es-de") };
        if (Win) { es.Insert(0, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EmuDeck", "EmulationStation-DE", "ES-DE")); es.Add(Path.Combine(home, "tools", "EmulationStation-DE", "ES-DE")); }
        else es.Add(Path.Combine(H, ".var/app/net.retrodeck.retrodeck/config/ES-DE"));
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
        l.AddRange(es.Select(e => Path.Combine(e, "downloaded_media")));
        foreach (var d in new[] { "tools", "storage", "" }) { l.Add(Path.Combine(home, d, "downloaded_media")); l.Add(Path.Combine(home, d, "download_media")); }
        var ours = Paths.Real(Path.Combine(Paths.Root, "ES-DE", "ES-DE", "downloaded_media"));
        return l.Where(Directory.Exists).DistinctBy(Paths.Real).Where(d => Paths.Real(d) != ours);
    }

    // ---------------- what goes where
    static string Plain(string s) => new(Regex.Replace(s, @"[\(\[](disc|disk|cd|side)\s*\w+[^\)\]]*[\)\]]", "", RegexOptions.IgnoreCase).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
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
    public static List<(FileInfo from, string to)> Look(IEnumerable<string> roms)
    {
        var plan = new List<(FileInfo, string)>(); var games = Games(); if (games.Count == 0) return plan;
        foreach (var media in roms.SelectMany(MediaDirs).DistinctBy(Paths.Real).ToList())
            foreach (var sd in Directory.EnumerateDirectories(media))
            {
                var vd = Path.Combine(sd, "videos"); if (!Directory.Exists(vd)) continue;
                var name = Path.GetFileName(sd).ToLowerInvariant(); var sys = games.ContainsKey(name) ? name : GameDetect.ByName(name); if (sys == null || !games.TryGetValue(sys, out var want)) continue;
                var same = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var stem = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var plain = new Dictionary<string, string>();
                try
                {
                    foreach (var f in Directory.EnumerateFiles(vd, "*", SearchOption.AllDirectories).Where(Videos.IsVideo).Order(StringComparer.Ordinal))
                    { var k = Path.ChangeExtension(Path.GetRelativePath(vd, f), null)!.Replace('\\', '/'); var b = Path.GetFileName(k); same.TryAdd(k, f); stem.TryAdd(b, f); if (Plain(b) is { Length: > 0 } p) plain.TryAdd(p, f); }
                }
                catch (Exception x) { Ui.Log($"videos from before, {vd}: {x.Message}"); }
                foreach (var k in want.ToList())
                {
                    var b = Path.GetFileName(k);
                    if (!same.TryGetValue(k, out var f) && !stem.TryGetValue(b, out f) && !plain.TryGetValue(Plain(b), out f)) continue;
                    var fi = new FileInfo(Paths.Real(f)); if (!fi.Exists || fi.Length == 0) continue;
                    plan.Add((fi, Path.Combine(Videos.Dir(sys), k.Replace('/', Path.DirectorySeparatorChar)) + Path.GetExtension(f).ToLowerInvariant())); want.Remove(k);
                }
            }
        return plan;
    }

    // ---------------- the same file under a second name, else a copy
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool CreateHardLinkW(string name, string file, nint security);
    [DllImport("libc", EntryPoint = "link")] static extern int link(string file, string name);
    static bool Link(string file, string name) { try { return Win ? CreateHardLinkW(name, file, 0) : link(file, name) == 0; } catch { return false; } }

    /// wait: before each one (it returns when no game is being played, false: stop now). big: called once before copies of more than 300 MB
    /// (how many, their size). Gives how many came in, and whether it is all done (no room, or stopped: another time)
    public static (int added, bool done) Run(List<string> roms, Action<string> log, Func<bool>? wait = null, Action<int, long>? big = null)
    {
        var plan = Look(roms); if (plan.Count == 0) { log("videos from before: none for the games here"); return (0, true); }
        log($"videos from before: {plan.Count} ({plan.Sum(p => p.from.Length) >> 20} MB)"); int n = 0, linked = 0; bool told = false;
        for (int i = 0; i < plan.Count; i++)
        {
            var (f, to) = plan[i]; if (wait?.Invoke() == false) return (n, false);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(to)!); if (File.Exists(to)) continue;
                if (Link(f.FullName, to)) { n++; linked++; continue; }
                if (!told) { told = true; long left = plan.Skip(i).Sum(p => p.from.Length); if (left > 300L << 20) big?.Invoke(plan.Count - i, left); }
                var d = Paths.Disk(Paths.Root); if (d != null && d.AvailableFreeSpace - f.Length < Spare) { log($"   no room for the other {plan.Count - i}: later"); return (n, false); }
                var tmp = to + ".new"; File.Copy(f.FullName, tmp, true); File.Move(tmp, to, true); n++;
            }
            catch (Exception x) { log($"   {f.Name}: {x.Message}"); }
        }
        log($"videos from before: {n} in place ({linked} with no space of their own)"); return (n, true);
    }
    /// behind the games, once
    public static int Once(Action<string> log, Func<bool>? wait = null, Action<int, long>? big = null)
    {
        var note = Note(); if (note is { done: true }) return 0;
        var from = note?.from ?? Existing.Find().Where(f => f.Kind is "emudeck" or "retrodeck" or "esde").Select(f => f.Roms).ToList();
        var (n, done) = from.Count == 0 ? (0, true) : Run(from, log, wait, big);
        Write(from, done); return n;
    }
    /// oasis-play video-import --root <root> [--from <their games folder>]... [--dry] (tests; without --from: as behind the games)
    public static int Cli(string[] args)
    {
        string A(string k) => args.SkipWhile(a => a != k).Skip(1).FirstOrDefault() ?? "";
        if (A("--root") != "") Paths.RootOverride = A("--root");
        var from = args.Select((a, i) => (a, i)).Where(x => x.a == "--from" && x.i + 1 < args.Length).Select(x => args[x.i + 1]).ToList();
        if (args.Contains("--dry")) { foreach (var (f, to) in Look(from)) Console.WriteLine($"{f.FullName} -> {to}"); return 0; }
        Console.WriteLine(from.Count > 0 ? Run(from, Console.WriteLine).ToString() : $"added {Once(Console.WriteLine)}"); return 0;
    }
}
