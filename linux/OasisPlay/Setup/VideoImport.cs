// The videos the player already had in EmuDeck, RetroDECK, ES-DE, RetroBat or LaunchBox: brought in once, for the games that are in our lists. Windows and Linux the same. Nothing is downloaded, and theirs stay where they are.
//   where    the MediaDirectory in their es_settings.xml, and the usual places (<ES-DE>/downloaded_media, EmuDeck's tools/downloaded_media and
//            storage/downloaded_media): <system>/videos/<sub folder>/<game's file name>.mp4
//            RetroBat (and lists beside the games): the <video> in each system's gamelist.xml, and roms/<system>/videos/<game>-video.mp4
//            LaunchBox: Videos/<platform>/<title>-01.mp4, the game's file by its title in Data/Platforms/<platform>.xml
//   which    a game's of the same system (Bios-like folder names: GameDetect.ByName) with the same file name; then the same name in another
//            sub folder; then the same letters and numbers (a disc's number left out); then the name without its (USA) and [v1.1]; last, the
//            game's name in the list, or the one the person wrote (Media.OwnNames), against theirs and by LaunchBox's other names of a game
//   never    one that their own list names as another game: the program before had it wrong (Other). One of those that came in earlier is
//            put right by «دوّر وحمّل» (Check), and a game's own is looked for again when the person says what it is called (Again)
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
    /// the folders ES-DE keeps its settings and lists in, for this games folder
    static List<string> EsDirs(string roms, bool own)
    {
        var home = HomeOf(roms); var es = new List<string> { Path.Combine(home, "ES-DE"), Path.Combine(home, "storage", "es-de") };
        if (Win) es.Add(Path.Combine(home, "tools", "EmulationStation-DE", "ES-DE"));
        if (!own)
        {
            es.Insert(0, Path.Combine(H, ".emulationstation")); es.Insert(0, Path.Combine(H, "ES-DE"));
            if (Win) es.Insert(0, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EmuDeck", "EmulationStation-DE", "ES-DE"));
            else es.Add(Path.Combine(H, ".var/app/net.retrodeck.retrodeck/config/ES-DE"));
        }
        return es;
    }
    static IEnumerable<string> MediaDirs(string roms, bool own)
    {
        var home = HomeOf(roms); return Media(EsDirs(roms, own)).Concat(new[] { "tools", "storage", "" }.SelectMany(d => new[] { Path.Combine(home, d, "downloaded_media"), Path.Combine(home, d, "download_media") }));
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
    /// (title: what their list calls that game, "" not known)
    record Shelf(string System, List<(string key, string file, string title)> Videos);
    static IEnumerable<XElement> List(string gl)
    {
        // (some of these files have no single root element)
        try { if (File.Exists(gl)) return XDocument.Parse("<all>" + Regex.Replace(File.ReadAllText(gl), @"^\s*<\?xml[^>]*\?>", "") + "</all>").Descendants("game").ToList(); }
        catch (Exception x) { Ui.Log($"videos from before, {gl}: {x.Message}"); }
        return Array.Empty<XElement>();
    }
    static string Key(XElement g) { var p = ((string?)g.Element("path") ?? "").Replace('\\', '/'); return p == "" ? "" : Path.ChangeExtension(p.StartsWith("./") ? p[2..] : Path.IsPathRooted(p) ? Path.GetFileName(p) : p, null)!; }
    static Dictionary<string, string> Titles(IEnumerable<string> lists)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var gl in lists) foreach (var g in List(gl)) if (Key(g) is { Length: > 0 } k && (string?)g.Element("name") is { Length: > 0 } n) d.TryAdd(k, n);
        return d;
    }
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
        var es = p.Roms.SelectMany(r => EsDirs(r, p.Own)).Concat(p.Dirs).Concat(media.Select(m => Path.GetDirectoryName(m) ?? m)).Where(Directory.Exists).DistinctBy(Paths.Real).ToList(); var our = Paths.Real(Path.Combine(Paths.Root, "ES-DE", "ES-DE")); es.RemoveAll(e => Paths.Real(e) == our);
        foreach (var sd in media.SelectMany(Folders))
        {
            var vd = Path.Combine(sd, "videos"); var sys = Path.GetFileName(sd); var clips = Clips(vd, true); if (clips.Count == 0) continue;
            var names = Titles(es.Select(e => Path.Combine(e, "gamelists", sys, "gamelist.xml"))); yield return new(sys, clips.Select(f => (Rel(vd, f), f, names.GetValueOrDefault(Rel(vd, f), ""))).ToList());
        }
        // lists and videos beside the games (RetroBat)
        foreach (var roms in p.Roms)
            foreach (var sd in Folders(roms))
            {
                var sys = Path.GetFileName(sd); var l = new List<(string, string, string)>(); var lists = new[] { Path.Combine(sd, "gamelist.xml"), Path.Combine(HomeOf(roms), "emulationstation", ".emulationstation", "gamelists", sys, "gamelist.xml") };
                foreach (var g in lists.SelectMany(List))
                    try
                    {
                        var v = ((string?)g.Element("video") ?? "").Replace('\\', '/'); if (Key(g) is not { Length: > 0 } k || v == "") continue;
                        v = v.StartsWith("~/") ? Path.Combine(H, v[2..]) : Path.IsPathRooted(v) ? v : Path.Combine(sd, v.StartsWith("./") ? v[2..] : v);
                        if (Videos.IsVideo(v) && File.Exists(v)) l.Add((k, v, (string?)g.Element("name") ?? ""));
                    }
                    catch (Exception x) { Ui.Log($"videos from before, {sys}: {x.Message}"); }
                var clips = new[] { Path.Combine(sd, "videos"), Path.Combine(sd, "media", "videos") }.SelectMany(vd => Clips(vd, true).Select(f => (key: Bare(Rel(vd, f)), f))).ToList();
                if (clips.Count > 0) { var names = Titles(lists); l.AddRange(clips.Select(c => (c.key, c.f, names.GetValueOrDefault(c.key, "")))); }
                if (l.Count > 0) yield return new(sys, l);
            }
        foreach (var home in p.Roms.Select(HomeOf).Where(LaunchBox).DistinctBy(Paths.Real))
            foreach (var vd in Folders(Path.Combine(home, "Videos")))
            {
                // (the videos at the top of the platform's folder first; its trailers and the like for a game with no other)
                var sys = Path.GetFileName(vd); var files = Clips(vd, false).Concat(Folders(vd).Where(d => !Path.GetFileName(d).Contains("Marquee", StringComparison.OrdinalIgnoreCase)).SelectMany(d => Clips(d, true))).Select(f => (key: Bare(Path.GetFileNameWithoutExtension(f)), f)).ToList();
                if (files.Count == 0) continue;
                var byTitle = new Dictionary<string, string>(); foreach (var (k, f) in files) if (Plain(k) is { Length: > 0 } t) byTitle.TryAdd(t, f);
                var l = new List<(string, string, string)>(); var xml = Path.Combine(home, "Data", "Platforms", sys + ".xml");
                try
                {
                    if (File.Exists(xml)) foreach (var g in XDocument.Load(xml).Root!.Elements("Game"))
                    {
                        var app = ((string?)g.Element("ApplicationPath") ?? "").Replace('\\', '/'); if (app == "") continue;
                        var own = ((string?)g.Element("VideoPath") ?? "").Replace('\\', '/'); if (own != "" && !Path.IsPathRooted(own)) own = Path.Combine(home, own);
                        var title = (string?)g.Element("Title") ?? "";
                        if (own != "" && Videos.IsVideo(own) && File.Exists(own) || byTitle.TryGetValue(Plain(title), out own)) l.Add((Path.GetFileNameWithoutExtension(app), own!, title));
                    }
                }
                catch (Exception x) { Ui.Log($"videos from before, {xml}: {x.Message}"); }
                l.AddRange(files.Select(f => (f.key, f.f, f.key))); yield return new(sys, l);
            }
        // picked by hand: <system>/<game>.mp4, or that one system's folder
        foreach (var d in p.Dirs.SelectMany(d => Folders(d).Append(d))) if (GameDetect.ByName(Path.GetFileName(d)) != null) yield return new(Path.GetFileName(d), Clips(d, false).Select(f => (Bare(Path.GetFileNameWithoutExtension(f)), f, "")).ToList());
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
    /// a game of the lists here: its file's name with its sub folder without its type, its names (the one the person wrote stands for all the
    /// others), and the video it has (null: none)
    sealed record Game(string Key, List<string> Names, string? Has);
    static Dictionary<string, List<Game>> Games()
    {
        var r = new Dictionary<string, List<Game>>(); var lists = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "gamelists"); if (!Directory.Exists(lists)) return r; var own = Setup.Media.OwnNames();
        foreach (var d in Directory.EnumerateDirectories(lists))
        {
            var sys = Path.GetFileName(d); var gl = Path.Combine(d, "gamelist.xml"); if (sys is "multiplayer" or "settings" or "exit" or "players" || !File.Exists(gl)) continue;
            try
            {
                var have = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var vd = Videos.Dir(sys);
                foreach (var f in Clips(vd, true)) have.TryAdd(Rel(vd, f), f);
                var l = new List<Game>();
                foreach (var e in XDocument.Load(gl).Root!.Elements("game"))
                {
                    var p = ((string?)e.Element("path") ?? "").Replace('\\', '/'); if (p.StartsWith("./")) p = p[2..]; if (p == "" || Path.IsPathRooted(p)) continue;
                    var n = (string?)e.Element("name") ?? ""; if (n.IndexOf(" · ", StringComparison.Ordinal) is > 0 and var dot) n = n[..dot];
                    var k = Path.ChangeExtension(p, null)!; var file = Path.GetFileName(p);
                    l.Add(new(k, own.GetValueOrDefault($"{sys}|{file}") is { Length: > 0 } o ? new() { o } : new[] { n, Setup.Media.Base(file) }.Where(x => x != "").Distinct().ToList(), have.GetValueOrDefault(k)));
                }
                l = l.DistinctBy(g => g.Key).ToList(); if (l.Count > 0) r[sys] = l;
            }
            catch (Exception x) { Ui.Log($"videos from before, {sys}: {x.Message}"); }
        }
        return r;
    }
    /// whose name a name is, in LaunchBox's lists (when they are there; nothing is downloaded for it)
    sealed class Who
    {
        readonly string sys; LbIndex.Names? names; bool read; public Who(string s) => sys = s;
        public LbIndex.Game? Of(IEnumerable<string> n) { if (!read) { read = true; if (LbIndex.Ready) names = new(sys); } return names?.Exact(n) ?? names?.Also(n); }
        /// their list calls it another game: both names known, as two games; or another number of the series. In doubt: no
        public bool Other(string title, List<string> mine)
        {
            var t = GameList.Norm(title); if (t == "" || mine.Any(m => GameList.Norm(m) == t)) return false;
            if (Of(new[] { title }) is { } a && Of(mine) is { } b) return a.Id != b.Id && !a.Names.Any(x => b.Names.Any(y => GameList.Norm(x) == GameList.Norm(y)));
            return mine.Select(GameList.Norm).Where(m => m != "").All(m => OldCovers.OtherNumber(m, t) || OldCovers.OtherNumber(t, m));
        }
    }
    /// a system's videos on one shelf, to be asked for a game's
    sealed class Finder
    {
        readonly Dictionary<string, (string f, string title)> same = new(StringComparer.OrdinalIgnoreCase), stem = new(StringComparer.OrdinalIgnoreCase), plain = new(), loose = new(), name = new(), id = new(); readonly Who who; bool ids; readonly Shelf sh;
        public Finder(Shelf s, Who w)
        {
            sh = s; who = w;
            foreach (var (k, f, t) in s.Videos)
            {
                var b = Path.GetFileName(k); var v = (f, t); same.TryAdd(k, v); stem.TryAdd(b, v); if (Plain(b) is { Length: > 0 } p) plain.TryAdd(p, v); if (NoTags(b) is { Length: > 0 } q) loose.TryAdd(q, v);
                if (GameList.Norm(t) is { Length: > 0 } n) name.TryAdd(n, v);
            }
            foreach (var (k, f, t) in s.Videos) if (t == "" && GameList.Norm(Setup.Media.Base(Path.GetFileName(k) + ".x")) is { Length: > 0 } n) name.TryAdd(n, (f, t));
        }
        /// the game's video; named: only by what the game is called (not by its file's name)
        public string? Of(Game g, bool named = false)
        {
            var b = Path.GetFileName(g.Key);
            if (!named) foreach (var (d, k) in new[] { (same, g.Key), (stem, b), (plain, Plain(b)), (loose, NoTags(b)) }) if (k != "" && d.TryGetValue(k, out var v) && !who.Other(v.title, g.Names)) return v.f;
            foreach (var n in g.Names.Select(GameList.Norm)) if (n != "" && name.TryGetValue(n, out var v) && !who.Other(v.title, g.Names)) return v.f;
            if (who.Of(g.Names) is not { } me) return null;
            if (!ids) { ids = true; foreach (var (k, f, t) in sh.Videos) if (who.Of(new[] { t != "" ? t : Setup.Media.Base(Path.GetFileName(k) + ".x") }) is { } it) id.TryAdd(it.Id, (f, t)); }
            return id.TryGetValue(me.Id, out var w) ? w.f : null;
        }
        /// the video it has is this one of theirs, which their list calls another game
        public bool Wrong(Game g, long size) => sh.Videos.Any(v => v.title != "" && who.Other(v.title, g.Names) && Size(v.file) == size) && !sh.Videos.Any(v => Size(v.file) == size && !who.Other(v.title, g.Names));
        public bool Has(long size) => sh.Videos.Any(v => Size(v.file) == size);
        readonly Dictionary<string, long> sizes = new(); long Size(string f) { if (sizes.TryGetValue(f, out var s)) return s; try { s = new FileInfo(Paths.Real(f)).Length; } catch { s = -1; } return sizes[f] = s; }
    }
    static string? SysOf(string shelf, Dictionary<string, List<Game>> games) { var n = shelf.ToLowerInvariant(); var s = games.ContainsKey(n) ? n : GameDetect.ByName(n); return s != null && games.ContainsKey(s) ? s : null; }
    static string To(string sys, string key, string from) => Path.Combine(Videos.Dir(sys), key.Replace('/', Path.DirectorySeparatorChar)) + Path.GetExtension(from).ToLowerInvariant();

    /// what would come in for the games that have no video
    public static List<(FileInfo from, string to, string prog)> Look(IEnumerable<Place> places)
    {
        var plan = new List<(FileInfo, string, string)>(); var games = Games(); foreach (var l in games.Values) l.RemoveAll(g => g.Has != null); if (games.Values.All(l => l.Count == 0)) return plan; var who = new Dictionary<string, Who>();
        foreach (var place in places)
            foreach (var sh in Shelves(place))
            {
                if (sh.Videos.Count == 0 || SysOf(sh.System, games) is not { } sys || games[sys] is not { Count: > 0 } want) continue;
                if (!who.TryGetValue(sys, out var w)) who[sys] = w = new(sys); var find = new Finder(sh, w);
                foreach (var g in want.ToList())
                {
                    if (find.Of(g) is not { } f) continue;
                    var fi = new FileInfo(Paths.Real(f)); if (!fi.Exists || fi.Length == 0) continue;
                    plan.Add((fi, To(sys, g.Key, f), place.Name)); want.Remove(g);
                }
            }
        if (who.Count > 0) LbIndex.Drop();
        return plan;
    }

    // ---------------- a video that is another game's
    static readonly object gate = new();
    /// the one it has away (Backup/replaced-videos), and the right one in when there is one. gives whether anything changed
    static bool Swap(string sys, Game g, string? from, Action<string> log)
    {
        string? tmp = null; string to = "";
        if (from != null)
        {
            var fi = new FileInfo(Paths.Real(from)); if (!fi.Exists || fi.Length == 0) return false; to = To(sys, g.Key, from); Directory.CreateDirectory(Path.GetDirectoryName(to)!); tmp = to + ".new"; File.Delete(tmp);
            if (!Link(fi.FullName, tmp)) { if (Paths.Disk(Paths.Root) is { } d && d.AvailableFreeSpace - fi.Length < Spare) { log($"videos: {sys}/{g.Key}: no room"); return false; } File.Copy(fi.FullName, tmp, true); }
        }
        if (g.Has != null)
        {
            var bk = Path.Combine(Paths.Root, "Backup", "replaced-videos", DateTime.Now.ToString("yyyyMMdd-HHmmss"), sys, Path.GetFileName(g.Has)); Directory.CreateDirectory(Path.GetDirectoryName(bk)!);
            if (File.Exists(bk)) bk += "." + Guid.NewGuid().ToString("N")[..4];
            for (int i = 0; ; i++) try { File.Move(g.Has, bk); break; } catch (IOException) when (i < 15) { Thread.Sleep(150); }   // (a player letting go of it)
        }
        if (tmp != null) File.Move(tmp, to, true);
        log($"videos: {sys}/{g.Key}: {(g.Has != null ? "had another game's; " : "")}{(from != null ? "now " + from : "none in its place")}"); return true;
    }
    /// the videos that came from the programs before and belong to another game by their own lists: the right one instead, or none
    public static int Check(IEnumerable<Place> places, Action<string> log, bool dry = false)
    {
        lock (gate)
        {
            int n = 0; var games = Games(); foreach (var l in games.Values) l.RemoveAll(g => g.Has == null); var wrong = new Dictionary<(string sys, string key), (Game g, string? to)>(); if (games.Values.All(l => l.Count == 0)) return 0;
            var who = new Dictionary<string, Who>(); var finds = places.SelectMany(Shelves).Where(s => s.Videos.Count > 0).Select(s => (sys: SysOf(s.System, games), s)).Where(x => x.sys != null)
                .Select(x => { if (!who.TryGetValue(x.sys!, out var w)) who[x.sys!] = w = new(x.sys!); return (sys: x.sys!, find: new Finder(x.s, w)); }).ToList();
            foreach (var bySys in finds.GroupBy(x => x.sys))
                foreach (var g in games[bySys.Key])
                {
                    long size; try { size = new FileInfo(Paths.Real(g.Has!)).Length; } catch { continue; }
                    if (!bySys.Any(x => x.find.Wrong(g, size))) continue;
                    var right = bySys.Select(x => x.find.Of(g)).FirstOrDefault(f => f != null);
                    if (dry) { log($"wrong video: {bySys.Key}/{g.Key} -> {right ?? "none"}"); n++; continue; }
                    try { if (Swap(bySys.Key, g, right, log)) n++; } catch (Exception x) { log($"videos: {bySys.Key}/{g.Key}: {x.Message}"); }
                }
            LbIndex.Drop(); return n;
        }
    }
    /// this game goes by another name now («الغلاف غلط؟»): its video by that name, when the one it has came from the programs before (one the
    /// person put there stays) or it has none. gives whether anything changed
    public static bool Again(string sys, string rel, Action<string> log)
    {
        try
        {
            lock (gate)
            {
                var games = Games(); var key = Path.ChangeExtension(rel.StartsWith("./") ? rel[2..] : rel, null)!.Replace('\\', '/'); if (!games.TryGetValue(sys, out var l) || l.FirstOrDefault(x => x.Key == key) is not { } g) return false;
                var who = new Who(sys); var finds = Here().SelectMany(Shelves).Where(s => s.Videos.Count > 0 && SysOf(s.System, games) == sys).Select(s => new Finder(s, who)).ToList(); if (finds.Count == 0) return false;
                long size = -1; if (g.Has != null) size = new FileInfo(Paths.Real(g.Has)).Length;
                if (g.Has != null && !finds.Any(f => f.Has(size))) return false;
                var to = finds.Select(f => f.Of(g, named: true)).FirstOrDefault(f => f != null);
                if (to == null) return g.Has != null ? finds.Any(f => f.Wrong(g, size)) && Swap(sys, g, null, log) : finds.Select(f => f.Of(g)).FirstOrDefault(f => f != null) is { } any && Swap(sys, g, any, log);
                return new FileInfo(Paths.Real(to)).Length != size && Swap(sys, g, to, log);
            }
        }
        catch (Exception x) { log($"videos: {sys}/{rel}: {x.Message}"); return false; }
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
    /// oasis-play video-import --root <root> [--from <their games folder>]... [--pick <folder>] [--here] [--dry] [--check] [--again <system>/<file>] (tests; without any: as behind the games)
    public static int Cli(string[] args)
    {
        string A(string k) => args.SkipWhile(a => a != k).Skip(1).FirstOrDefault() ?? "";
        if (A("--root") != "") Paths.RootOverride = A("--root");
        var from = args.Select((a, i) => (a, i)).Where(x => x.a == "--from" && x.i + 1 < args.Length).Select(x => args[x.i + 1]).ToList();
        var places = A("--pick") != "" ? Picked(A("--pick")) : args.Contains("--here") ? Here() : from.Select(r => Of(r)).ToList();
        if (A("--again") is { Length: > 0 } ag) { Console.WriteLine(Again(ag.Split('/')[0], ag[(ag.IndexOf('/') + 1)..], Console.WriteLine)); return 0; }
        if (args.Contains("--check")) { Console.WriteLine($"wrong: {Check(places, Console.WriteLine, args.Contains("--dry"))}"); return 0; }
        if (args.Contains("--dry")) { var plan = Look(places); foreach (var (f, to, pr) in plan) Console.WriteLine($"[{pr}] {f.FullName} -> {to}"); Console.WriteLine($"{Sum(plan)} {Count()}"); return 0; }
        Console.WriteLine(places.Count > 0 ? Run(places, Console.WriteLine).ToString() : $"added {Once(Console.WriteLine)}"); return 0;
    }
}
