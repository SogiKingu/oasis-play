// The game lists' extras on Linux, the same as Windows does them:
//   Copies():  "<game> - AR" / "<game> - Mod" next to the game are hidden (the launcher asks which version), like arabic-copies.ps1
//   Covers():  covers, screenshots and title screens from libretro-thumbnails (free, no account), matched by name, like get-covers.ps1
// Both read the games from the folders themselves (ES-DE's systems file: folder + file types).
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace OasisPlay.Setup;

public static class Media
{
    static string EsData => Path.Combine(Paths.Root, "ES-DE", "ES-DE");

    /// each system: its ES-DE name, its games folder, its file types
    internal static IEnumerable<(string name, string dir, string[] ext)> Systems()
    {
        var f = Path.Combine(EsData, "custom_systems", "es_systems.xml"); if (!File.Exists(f)) yield break;
        foreach (var s in XDocument.Load(f).Root!.Elements("system").Where(s => (string?)s.Element("name") is not ("players" or "multiplayer" or "settings" or "exit")))   // (the "Switch player" tile and the multiplayer list, not games)
        {
            var dir =((string?)s.Element("path") ?? "").Replace("%ROMPATH%", Paths.Games).Replace('\\', '/');
            if (Directory.Exists(dir)) yield return ((string)s.Element("name")!, dir, ((string?)s.Element("extension") ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
    }
    static List<FileInfo> Games(string dir, string[] ext) =>
        new DirectoryInfo(dir).GetFiles().Where(f => ext.Contains(f.Extension.ToLowerInvariant())).ToList();
    static readonly Regex Copy = new(@" - (AR|Mod)$");

    // ---------------- the translated / modded copies: hidden in the list (a copy with no original stays a normal game)
    public static void Copies(Action<string>? log = null)
    {
        foreach (var (name, dir, ext) in Systems())
        {
            var files = Games(dir, ext); var bases = files.Select(f => Path.GetFileNameWithoutExtension(f.Name)).ToHashSet();
            var copies = files.Where(f => { var b = Path.GetFileNameWithoutExtension(f.Name); return Copy.IsMatch(b) && bases.Contains(Copy.Replace(b, "")); }).ToList();
            if (copies.Count == 0) continue;
            var gl = Path.Combine(EsData, "gamelists", name, "gamelist.xml");
            var x = File.Exists(gl) ? XDocument.Load(gl) : new XDocument(new XElement("gameList"));
            bool changed = false;
            foreach (var c in copies)
            {
                var rel = "./" + c.Name;
                var g = x.Root!.Elements("game").FirstOrDefault(e => (string?)e.Element("path") == rel);
                if (g == null) { g = new XElement("game", new XElement("path", rel), new XElement("name", Path.GetFileNameWithoutExtension(c.Name))); x.Root.Add(g); }
                if ((string?)g.Element("hidden") != "true") { g.SetElementValue("hidden", "true"); changed = true; log?.Invoke("hidden: " + c.Name); }
            }
            if (changed) { Directory.CreateDirectory(Path.GetDirectoryName(gl)!); x.Save(gl); }
        }
    }

    // ---------------- covers, screenshots, title screens
    static readonly Dictionary<string, string[]> Repos = new()
    {
        ["psx"] = new[] { "Sony_-_PlayStation" }, ["ps2"] = new[] { "Sony_-_PlayStation_2" }, ["ps3"] = new[] { "Sony_-_PlayStation_3" }, ["psp"] = new[] { "Sony_-_PlayStation_Portable" },
        ["wiiu"] = new[] { "Nintendo_-_Wii_U" }, ["wii"] = new[] { "Nintendo_-_Wii" }, ["gc"] = new[] { "Nintendo_-_GameCube" }, ["n64"] = new[] { "Nintendo_-_Nintendo_64" },
        ["n3ds"] = new[] { "Nintendo_-_Nintendo_3DS" }, ["nds"] = new[] { "Nintendo_-_Nintendo_DS" }, ["snes"] = new[] { "Nintendo_-_Super_Nintendo_Entertainment_System" },
        ["nes"] = new[] { "Nintendo_-_Nintendo_Entertainment_System" }, ["dreamcast"] = new[] { "Sega_-_Dreamcast" }, ["saturn"] = new[] { "Sega_-_Saturn" },
        ["genesis"] = new[] { "Sega_-_Mega_Drive_-_Genesis" }, ["segacd"] = new[] { "Sega_-_Mega-CD_-_Sega_CD" }, ["sega32x"] = new[] { "Sega_-_32X" },
        ["msx"] = new[] { "Microsoft_-_MSX", "Microsoft_-_MSX2" },
        ["gb"] = new[] { "Nintendo_-_Game_Boy" }, ["gbc"] = new[] { "Nintendo_-_Game_Boy_Color" }, ["gba"] = new[] { "Nintendo_-_Game_Boy_Advance" },
        ["mastersystem"] = new[] { "Sega_-_Master_System_-_Mark_III" }, ["gamegear"] = new[] { "Sega_-_Game_Gear" },
        ["atari2600"] = new[] { "Atari_-_2600" }, ["atari7800"] = new[] { "Atari_-_7800" }, ["pcenginecd"] = new[] { "NEC_-_PC_Engine_CD_-_TurboGrafx-CD" }, ["xbox"] = new[] { "Microsoft_-_Xbox" }, ["xbox360"] = new[] { "Microsoft_-_Xbox_360" }, ["psvita"] = new[] { "Sony_-_PlayStation_Vita" }, ["arcade"] = new[] { "FBNeo_-_Arcade_Games", "MAME" },
    };
    static readonly (string from, string to)[] Types = { ("Named_Boxarts", "covers"), ("Named_Snaps", "screenshots"), ("Named_Titles", "titlescreens") };
    internal static string Norm(string s)
    {
        s = Regex.Replace(Regex.Replace(s, @"\[[^\]]*\]", ""), @"\([^)]*\)", "").ToLowerInvariant();
        s = Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(s, @"&|\band\b|_", " "), @"\bthe\b", ""), @"\bii\b", "2"), @"\biii\b", "3"), @"\biv\b", "4");
        return Regex.Replace(s, "[^a-z0-9]", "");
    }
    /// a game file's name without its type and the types inside it ("Sonic Adventure 2 - Battle (USA).nkit.iso" -> "Sonic Adventure 2 - Battle (USA)"):
    /// looked for by this (its pictures keep the file's own name, as ES-DE reads them)
    public static string Base(string file)
    {
        if (Arcade.Full(file) is { } full) return full;   // ("tekken3.zip": its real name)
        var b = Path.GetFileNameWithoutExtension(file);
        for (string n; (n = Regex.Replace(b, @"\.(nkit|iso|ciso|wbfs|rvz|gcz|wia)$", "", RegexOptions.IgnoreCase)) != b; ) b = n;
        return b;
    }
    // the words of an edition, after the game's name: the same game ("Resident Evil 5 Gold Edition" is "Resident Evil 5")
    static readonly Regex Edition = new(@"^(gold|platinum|complete|deluxe|special|limited|collectors|definitive|ultimate|anniversary|gameoftheyear|goty|enhanced|standard|premium|greatesthits|playerschoice|essentials|bestof)(edition)?$");
    /// the same game written another way, only when the library has exactly that: "0" and "Zero" at the end ("Resident Evil 0" is "Resident
    /// Evil Zero"), the first of a series with its 1 ("Crash Bandicoot 1"), a disc or "60fps" after the name, a game's own trial ("Network Test Ver."), and the one game whose discs are named by who is played (each a file of its own). No rule for any
    /// other word after the name: "Sonic Adventure 2 - Battle" keeps its number too and is not "Sonic Adventure 2". key: as Norm writes it
    public static string? Also(string key)
    {
        var m = Regex.Match(key, @"^(residentevil2|biohazard2)(leon|claire)(hen)?(dis[ck][12])?$"); if (m.Success) return m.Groups[1].Value;
        m = Regex.Match(key, @"^(.{4,}?)dis[ck][1-9]$"); if (m.Success) return m.Groups[1].Value;
        m = Regex.Match(key, @"^(.{4,}?)(60|120)fps(patch|hack|mod)?$"); if (m.Success) return m.Groups[1].Value;
        m = Regex.Match(key, @"^(.{4,}?)(((closed|open)?(network|beta)test|trial)(ver|version)|(closed|open)?(network|beta)test)$"); if (m.Success) return m.Groups[1].Value;
        m = Regex.Match(key, @"^(.*[a-z])1$"); if (m.Success) return m.Groups[1].Value;
        m = Regex.Match(key, @"^(.*[a-z])0$"); if (m.Success) return m.Groups[1].Value + "zero";
        m = Regex.Match(key, @"^(.*[a-z])zero$"); return m.Success ? m.Groups[1].Value + "0" : null;
    }
    /// close enough (no name the same): a name in the library that starts with ours (ours is its short form: "Metal Gear Solid 4" and
    /// "Metal Gear Solid 4: Guns of the Patriots"), but never a number made longer ("Fifa 9" is not "Fifa 98") nor another
    /// part of the series ("Knightmare" is not "Knightmare III - Shalom"; the first with its 1 is). Ours longer only by an
    /// edition's words: a subtitle is never dropped to fit another game ("Sonic Adventure 2 - Battle" is not "Sonic Adventure 2",
    /// "Fantasy Zone II" is not "Fantasy Zone"). keys and names: as Norm writes them
    public static string? Close(IEnumerable<string> keys, ICollection<string> names)
    {
        foreach (var k in keys) if (Also(k) is { } a && names.Contains(a)) return a;
        foreach (var k in keys.Where(k => k.Length >= 6))
        {
            var c = names.Where(x => x.Length > k.Length && x.StartsWith(k, StringComparison.Ordinal) && !(char.IsDigit(k[^1]) && char.IsDigit(x[k.Length])) && !Part.IsMatch(x[k.Length..])).OrderBy(x => x.Length).FirstOrDefault();
            if (c != null) return c;
            c = names.Where(x => x.Length >= 6 && k.Length > x.Length && k.StartsWith(x, StringComparison.Ordinal) && Edition.IsMatch(k[x.Length..])).OrderByDescending(x => x.Length).FirstOrDefault();
            if (c != null) return c;
        }
        return null;
    }
    static readonly Regex Part = new(@"^([2-9]|1\d)(?!\d)");   // (what comes after the name is the number of another part)
    /// our name is the end of one in the library, after its " - " or ": " ("Deception II" is "Kagero - Deception II"): only when every name that
    /// ends so is that one game. names: as written, and as norm writes them; gives the one's key
    public static string? Tail(IEnumerable<string> keys, IEnumerable<(string name, string key)> names, Func<string, string> norm)
    {
        var want = keys.Where(k => k.Length >= 8).ToHashSet(); if (want.Count == 0) return null;
        var hit = new HashSet<string>();
        foreach (var (name, key) in names)
        {
            if (!want.Any(k => key.Length > k.Length && key.EndsWith(k, StringComparison.Ordinal))) continue;
            var bare = Regex.Replace(name, @"\s*(\([^)]*\)|\[[^\]]*\])", "");
            foreach (Match m in Regex.Matches(bare, @"( - |: |_ )")) if (want.Contains(norm(bare[(m.Index + m.Length)..]))) { hit.Add(key); break; }
        }
        return hit.Count == 1 ? hit.First() : null;
    }
    /// a real picture of this game in this folder (any type: one the person put there as .jpg counts too)
    public static bool HasPicture(string dir, string b) { try { return Pics.Files(dir, b).Any(IsPictureFile); } catch { return false; } }
    static double Score(string n)
    {
        double s = n.Contains("(USA") ? 50 : n.Contains("(World") ? 45 : n.Contains("(Europe") ? 30 : n.Contains("(Japan") ? 10 : 0;
        if (Regex.IsMatch(n, @"\((Beta|Proto|Demo|Sample|Kiosk|Pirate|Unl)", RegexOptions.IgnoreCase)) s -= 100;
        return s - n.Length / 100.0;
    }

    // ---------------- names the person wrote for games not found by their own (Game files: "Cover and info"): Tools/game-names.json, "<system>|<file>": "<name>"
    static string NamesFile => Path.Combine(Paths.Root, "Tools", "game-names.json");
    public static Dictionary<string, string> OwnNames() { try { return JsonNode.Parse(File.ReadAllText(NamesFile))!.AsObject().ToDictionary(p => p.Key, p => (string?)p.Value ?? ""); } catch { return new(); } }
    public static void SetOwnName(string sys, string file, string? name)
    {
        var m = OwnNames(); var k = $"{sys}|{Path.GetFileName(file)}";
        if (string.IsNullOrWhiteSpace(name)) m.Remove(k); else m[k] = name.Trim();
        var o = new JsonObject(); foreach (var (a, b) in m) o[a] = b;
        Directory.CreateDirectory(Path.GetDirectoryName(NamesFile)!); File.WriteAllText(NamesFile, o.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }
    public static bool IsPicture(byte[] h) => h.Length > 8 && ((h[0] == 0x89 && h[1] == 0x50) || (h[0] == 0xFF && h[1] == 0xD8));
    public static bool IsPictureFile(string p) { try { var h = new byte[9]; using (var fs = File.OpenRead(p)) if (fs.Read(h, 0, 9) < 9) return false; return IsPicture(h); } catch { return false; } }
    /// a picture from the library into "dest": some are links to another picture of the same game (git keeps the other name as text), followed here;
    /// nothing is written when it is not a picture
    static bool GetPicture(string url, string dest) => Fetch(url, dest) == true;
    /// true: it is in dest; false: the library does not have it; null: the internet did not answer
    static bool? Fetch(string url, string dest)
    {
        var tmp = dest + ".part"; bool? no = false;
        try
        {
            for (int hop = 0; hop < 3; hop++)
            {
                Net.Download(url, tmp);
                if (IsPictureFile(tmp)) { File.Move(tmp, dest, true); return true; }
                var t = new FileInfo(tmp).Length < 400 ? File.ReadAllText(tmp).Trim() : "";
                if (!t.EndsWith(".png")) break;
                url = url[..(url.LastIndexOf('/') + 1)] + string.Join("/", t.Split('/').Select(Uri.EscapeDataString));
            }
        }
        catch (System.Net.Http.HttpRequestException e) when (e.StatusCode is System.Net.HttpStatusCode.NotFound) { }
        catch { no = null; }
        try { File.Delete(tmp); } catch { }
        return no;
    }

    /// every game's pictures (the ones missing or broken); one game: only (system), file (its file in the system folder), name (to look for), force (replace its pictures).
    /// Returns the kinds it got ("covers", "screenshots", "titlescreens"). step(system, n, of): the system it is on now (Settings > Check and fix shows it)
    public static List<string> Covers(Action<string>? log = null, string? only = null, string? file = null, string? lookFor = null, bool force = false, Action<string, int, int>? step = null)
    {
        var media = Path.Combine(EsData, "downloaded_media"); var gotKinds = new System.Collections.Concurrent.ConcurrentBag<string>(); var own = OwnNames();
        var all = Systems().Where(s => (only == null || s.name == only) && Repos.ContainsKey(s.name)).ToList(); int at = 0;
        foreach (var (name, dir, ext) in all)
        {
            var repos = Repos[name]; step?.Invoke(name, ++at, all.Count);
            var games = file != null ? new List<FileInfo> { new(Path.Combine(dir, file)) }   // (only its name is used: a game that is a folder works too)
                : Games(dir, ext).Where(f => !Copy.IsMatch(Path.GetFileNameWithoutExtension(f.Name))).ToList();
            if (games.Count == 0) continue;
            var (index, noList) = LibretroIndex(repos, m => log?.Invoke($"covers {name}: {m}"));
            int matched = 0, got = 0; var jobs = new List<(List<(string repo, string name)> of, string from, string dest, string kind)>();
            foreach (var g in games)
            {
                var b = Path.GetFileNameWithoutExtension(g.Name);
                var mine = lookFor ?? own.GetValueOrDefault($"{name}|{g.Name}");   // the name the person wrote first
                var keys = new[] { mine == null ? "" : Norm(mine), Norm(Base(g.Name)) }.Where(x => x != "").Distinct().ToList();
                var all4 = PickAll(index, keys);
                if (all4.FirstOrDefault() is not { name: not null } best)
                {
                    // no list: the cover asked for by the game's own name; found, its other pictures by the same name
                    if (!noList || index.Count > 0 || (!force && HasPicture(Path.Combine(media, name, "covers"), b))) continue;
                    var cov = Path.Combine(media, name, "covers", b + ".png"); Directory.CreateDirectory(Path.GetDirectoryName(cov)!);
                    var hit = Guesses(repos, new[] { mine ?? "", Base(g.Name) }).FirstOrDefault(p => GetPicture(LibretroUrl(p, "Named_Boxarts"), cov));
                    if (hit == default) continue;
                    matched++; Interlocked.Increment(ref got); gotKinds.Add("covers"); all4 = new() { hit };
                }
                else matched++;
                foreach (var (from, to) in Types)
                {
                    var dest = Path.Combine(media, name, to, b + ".png");
                    if (!force && HasPicture(Path.GetDirectoryName(dest)!, b)) continue;   // (one there, of any type, stays; a broken one comes again)
                    jobs.Add((all4, from, dest, to));
                }
            }
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 8 }, j =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(j.dest)!);
                if (j.of.Any(p => GetPicture(LibretroUrl(p, j.from), j.dest))) { Interlocked.Increment(ref got); gotKinds.Add(j.kind); }   // (not in the library: nothing)
            });
            log?.Invoke($"{name}: {games.Count} games, {matched} matched, {got} pictures");
        }
        return gotKinds.Distinct().ToList();
    }

    /// the pictures a system has in libretro-thumbnails, by name as Norm writes it (the Named_Boxarts list only: quicker, and complete in
    /// the big libraries); failed: a list could not be read (no internet, or GitHub said no)
    public static (Dictionary<string, List<(string repo, string name)>> index, bool failed) LibretroIndex(string[] repos, Action<string>? log = null)
    {
        var index = new Dictionary<string, List<(string repo, string name)>>(); bool failed = false;
        foreach (var repo in repos)
        {
            var names = RepoNames(repo, log); if (names == null) { failed = true; continue; }
            foreach (var nm in names)
            {
                var k = Norm(nm);
                if (!index.TryGetValue(k, out var l)) index[k] = l = new(); l.Add((repo, nm));
            }
        }
        if (failed) Busy = true;
        return (index, failed);
    }
    /// a list could not be read this run (GitHub's limit for people without an account: 60 asks an hour, two a system; or no internet)
    public static bool Busy;
    /// a library's cover names: kept 14 days in ~/.cache (GitHub answers 60 asks an hour without an account: a second «دوّر وحمّل» in
    /// the same hour got nothing, and said nothing). A list that can't be read now: the one kept, however old; none: null
    static List<string>? RepoNames(string repo, Action<string>? log, bool again = false)
    {
        var dir = Path.Combine(Paths.Cache, "libretro"); var f = Path.Combine(dir, repo + ".txt");
        try { if (!again && File.Exists(f) && (DateTime.Now - File.GetLastWriteTime(f)).TotalDays < 14) return File.ReadAllLines(f).Where(x => x != "").ToList(); } catch { }
        try
        {
            var top = JsonNode.Parse(Net.GetString($"https://api.github.com/repos/libretro-thumbnails/{repo}/git/trees/master"))!;
            var sha = (string?)top["tree"]!.AsArray().FirstOrDefault(e => (string?)e!["path"] == "Named_Boxarts")?["sha"]; if (sha == null) return new();
            var tree = JsonNode.Parse(Net.GetString($"https://api.github.com/repos/libretro-thumbnails/{repo}/git/trees/{sha}"))!;
            var l = tree["tree"]!.AsArray().Select(e => (string)e!["path"]!).Where(p => p.EndsWith(".png")).Select(Path.GetFileNameWithoutExtension).Select(x => x!).ToList();
            try
            {
                Directory.CreateDirectory(dir); File.WriteAllLines(f + ".part", l); File.Move(f + ".part", f, true);
                // (and each picture's id, git's own: which game a picture on this disk is, without downloading any: Ids)
                var ids = Path.ChangeExtension(f, ".ids"); File.WriteAllLines(ids + ".part", tree["tree"]!.AsArray().Where(e => ((string)e!["path"]!).EndsWith(".png")).Select(e => $"{(string)e!["sha"]!}\t{((string)e["path"]!)[..^4]}")); File.Move(ids + ".part", ids, true);
            }
            catch { }
            return l;
        }
        catch (Exception x)
        {
            log?.Invoke(x.Message);
            try { if (File.Exists(f)) { log?.Invoke($"{repo}: the list kept from {File.GetLastWriteTime(f):yyyy-MM-dd}"); return File.ReadAllLines(f).Where(x => x != "").ToList(); } } catch { }
            return null;
        }
    }
    /// a system's covers in the library by their picture's id (PictureId): the names that have it; null: the list could not be had now
    internal static Dictionary<string, List<string>>? Ids(string sys)
    {
        var d = new Dictionary<string, List<string>>();
        foreach (var repo in Repos[sys])
        {
            var f = Path.Combine(Paths.Cache, "libretro", repo + ".ids"); if (!File.Exists(f)) RepoNames(repo, m => Ui.Log($"covers {sys}: {m}"), again: true);
            if (!File.Exists(f)) return null;
            foreach (var line in File.ReadLines(f)) if (line.IndexOf('\t') is > 0 and var t) { if (!d.TryGetValue(line[..t], out var l)) d[line[..t]] = l = new(); l.Add(line[(t + 1)..]); }
        }
        return d;
    }
    /// a file's id as git (and so the library) counts it
    internal static string PictureId(byte[] b)
    {
        using var h = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA1);
        h.AppendData(System.Text.Encoding.ASCII.GetBytes($"blob {b.Length}\0")); h.AppendData(b); return Convert.ToHexString(h.GetHashAndReset()).ToLowerInvariant();
    }
    internal static bool HasLibrary(string sys) => Repos.ContainsKey(sys);
    /// no list (GitHub said no, nothing kept): the picture asked for by the game's own name, as the library writes its names (No-Intro's,
    /// often the file's name; ':' as '_'). Found or not: one ask each, not counted by GitHub
    static IEnumerable<(string repo, string name)> Guesses(string[] repos, IEnumerable<string> names) =>
        names.Where(n => n != "").SelectMany(n => new[] { n, n.Replace(" - ", "_ ") }).Distinct().SelectMany(n => repos.Select(r => (r, n)));
    /// the game's picture in that list: the same name first, else one close enough (Close); of its versions the USA / World one
    internal static (string repo, string name)? Pick(Dictionary<string, List<(string repo, string name)>> index, List<string> keys)
    {
        var l = PickAll(index, keys); return l.Count == 0 ? null : l[0];
    }
    /// its versions, the best first, four at most: a name in the list can be a link to a picture that is not there any more (PlayStation's
    /// "Resident Evil 2 (USA)"), the next one is asked for then
    internal static List<(string repo, string name)> PickAll(Dictionary<string, List<(string repo, string name)>> index, List<string> keys)
    {
        var cands = keys.Select(k => index.GetValueOrDefault(k)).FirstOrDefault(x => x != null);
        if (cands == null && (Close(keys, index.Keys) ?? Tail(keys, index.SelectMany(x => x.Value.Select(v => (v.name, x.Key))), Norm)) is { } c) cands = index[c];
        return cands == null ? new() : Best(cands).Take(4).ToList();
    }
    internal static IEnumerable<(string repo, string name)> Best(List<(string repo, string name)> l) => l.OrderByDescending(x => Score(x.name));
    /// for the check of the old covers (OldCovers): the systems with a library, and their games that have a cover
    internal static IEnumerable<(string sys, List<string> games)> WithCovers()
    {
        foreach (var (name, dir, ext) in Systems().Where(s => Repos.ContainsKey(s.name)))
        {
            var cov = Path.Combine(EsData, "downloaded_media", name, "covers"); if (!Directory.Exists(cov)) continue;
            var have = Directory.EnumerateFiles(cov).Select(f => Path.GetFileNameWithoutExtension(f)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var l = Games(dir, ext).Select(f => f.Name).Where(f => have.Contains(Path.GetFileNameWithoutExtension(f)) && !Copy.IsMatch(Path.GetFileNameWithoutExtension(f))).ToList();
            if (l.Count > 0) yield return (name, l);
        }
    }
    internal static string? MatchName(string n, string[] all) { var ix = all.GroupBy(Norm).ToDictionary(g => g.Key, g => g.Select(x => ("", x)).ToList()); return Pick(ix, new() { Norm(Base(n + ".x")) })?.name; }
    internal static List<string> OldName(string n, string[] all) => OldCovers.Old(Norm(n), all.Select(Norm).ToHashSet());
    internal static (Dictionary<string, List<(string repo, string name)>> index, bool failed) Library(string sys) => LibretroIndex(Repos[sys]);
    /// one picture of the library (kind: covers, screenshots, titlescreens) into this file
    internal static bool? Get((string repo, string name) p, string kind, string dest) => Fetch(LibretroUrl(p, Types.First(t => t.to == kind).from), dest);
    internal static string Url((string repo, string name) p, string kind) => LibretroUrl(p, Types.First(t => t.to == kind).from);
    internal static IEnumerable<string> UrlsOf(string sys, string name, string kind) => Repos.GetValueOrDefault(sys, Array.Empty<string>()).Select(r => Url((r, name), kind));
    internal static bool? FetchUrl(string url, string dest) => Fetch(url, dest);
    static string LibretroUrl((string repo, string name) p, string from) =>
        $"https://raw.githubusercontent.com/libretro-thumbnails/{p.repo}/master/{from}/{Uri.EscapeDataString(Regex.Replace(p.name, @"[&*/:`<>?\\|""]", "_") + ".png")}";

    /// one game's pictures from libretro-thumbnails into a folder of their own (<dir>/<covers|screenshots|titlescreens>.png), looked for
    /// by these names (the first that is found wins). Returns the kinds it got, what it was found as ("" none), and whether the list
    /// could not be read (no internet)
    public static (List<string> got, string found, bool failed) OneGame(string sys, IEnumerable<string> names, string dir)
    {
        if (!Repos.TryGetValue(sys, out var repos)) return (new(), "", false);
        var (index, failed) = LibretroIndex(repos);
        var keys = names.Select(Norm).Where(k => k != "").Distinct().ToList();
        var got = new List<string>(); Directory.CreateDirectory(dir);
        var all4 = PickAll(index, keys);
        if (all4.FirstOrDefault() is not { name: not null } best)
        {
            // no list (GitHub said no): asked for by the game's own names
            if (!failed || index.Count > 0) return (new(), "", failed);
            var hit = Guesses(repos, names).FirstOrDefault(p => GetPicture(LibretroUrl(p, "Named_Boxarts"), Path.Combine(dir, "covers.png")));
            if (hit == default) return (new(), "", failed);
            got.Add("covers"); best = hit;
            foreach (var (from, to) in Types.Where(t => t.Item2 != "covers")) if (GetPicture(LibretroUrl(best, from), Path.Combine(dir, to + ".png"))) got.Add(to);
            return (got, best.name, failed);
        }
        foreach (var (from, to) in Types)
            foreach (var p in all4)
            {
                var r = Fetch(LibretroUrl(p, from), Path.Combine(dir, to + ".png")); if (r == true) { got.Add(to); break; }
                if (r == null) return (got, best.name, true);   // (no answer: not "it has none", and the rest would not come either)
            }
        return (got, best.name, failed);
    }
}
