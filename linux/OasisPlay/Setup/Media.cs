// ES-DE's game list on Linux, the same as Windows does it:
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
    static IEnumerable<(string name, string dir, string[] ext)> Systems()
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
    };
    static readonly (string from, string to)[] Types = { ("Named_Boxarts", "covers"), ("Named_Snaps", "screenshots"), ("Named_Titles", "titlescreens") };
    static string Norm(string s)
    {
        s = Regex.Replace(Regex.Replace(s, @"\[[^\]]*\]", ""), @"\([^)]*\)", "").ToLowerInvariant();
        s = Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(s, @"&|\band\b|_", " "), @"\bthe\b", ""), @"\bii\b", "2"), @"\biii\b", "3"), @"\biv\b", "4");
        return Regex.Replace(s, "[^a-z0-9]", "");
    }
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
    static bool GetPicture(string url, string dest)
    {
        var tmp = dest + ".part";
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
        catch { }
        try { File.Delete(tmp); } catch { }
        return false;
    }

    /// every game's pictures (the ones missing or broken); one game: only (system), file (its file in the system folder), name (to look for), force (replace its pictures).
    /// Returns the kinds it got ("covers", "screenshots", "titlescreens").
    public static List<string> Covers(Action<string>? log = null, string? only = null, string? file = null, string? lookFor = null, bool force = false)
    {
        var media = Path.Combine(EsData, "downloaded_media"); var gotKinds = new System.Collections.Concurrent.ConcurrentBag<string>(); var own = OwnNames();
        foreach (var (name, dir, ext) in Systems())
        {
            if (only != null && name != only) continue;
            if (!Repos.TryGetValue(name, out var repos)) continue;
            var games = file != null ? new List<FileInfo> { new(Path.Combine(dir, file)) }   // (only its name is used: a game that is a folder works too)
                : Games(dir, ext).Where(f => !Copy.IsMatch(Path.GetFileNameWithoutExtension(f.Name))).ToList();
            if (games.Count == 0) continue;
            // the pictures this system has (the Named_Boxarts list only: quicker, and complete in the big libraries)
            var index = new Dictionary<string, List<(string repo, string name)>>();
            foreach (var repo in repos)
                try
                {
                    var top = JsonNode.Parse(Net.GetString($"https://api.github.com/repos/libretro-thumbnails/{repo}/git/trees/master"))!;
                    var sha = (string?)top["tree"]!.AsArray().FirstOrDefault(e => (string?)e!["path"] == "Named_Boxarts")?["sha"]; if (sha == null) continue;
                    var tree = JsonNode.Parse(Net.GetString($"https://api.github.com/repos/libretro-thumbnails/{repo}/git/trees/{sha}"))!;
                    foreach (var e in tree["tree"]!.AsArray())
                    {
                        var p = (string)e!["path"]!; if (!p.EndsWith(".png")) continue;
                        var nm = Path.GetFileNameWithoutExtension(p); var k = Norm(nm);
                        if (!index.TryGetValue(k, out var l)) index[k] = l = new(); l.Add((repo, nm));
                    }
                }
                catch (Exception x) { log?.Invoke($"covers {name}: {x.Message}"); }
            int matched = 0, got = 0; var jobs = new List<(string url, string dest, string kind)>();
            foreach (var g in games)
            {
                var b = Path.GetFileNameWithoutExtension(g.Name);
                var mine = lookFor ?? own.GetValueOrDefault($"{name}|{g.Name}");   // the name the person wrote first
                var keys = new[] { mine == null ? "" : Norm(mine), Norm(b) }.Where(x => x != "").Distinct().ToList();
                List<(string repo, string name)>? cands = keys.Select(k => index.GetValueOrDefault(k)).FirstOrDefault(x => x != null);
                foreach (var k in keys.Where(k => k.Length >= 6))   // close enough: a name that starts the same ("Maze of Galious - Knightmare II")
                {
                    if (cands != null) break;
                    var hit = index.Keys.Where(x => x.StartsWith(k) || (k.StartsWith(x) && x.Length >= 8)).OrderBy(x => x.Length).FirstOrDefault();
                    if (hit != null) cands = index[hit];
                }
                if (cands == null) continue;
                var best = cands.OrderByDescending(x => Score(x.name)).First(); matched++;
                foreach (var (from, to) in Types)
                {
                    var dest = Path.Combine(media, name, to, b + ".png"); if (!force && File.Exists(dest) && IsPictureFile(dest)) continue;   // (a broken one comes again)
                    var pic = Regex.Replace(best.name, @"[&*/:`<>?\\|""]", "_") + ".png";
                    jobs.Add(($"https://raw.githubusercontent.com/libretro-thumbnails/{best.repo}/master/{from}/{Uri.EscapeDataString(pic)}", dest, to));
                }
            }
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 8 }, j =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(j.dest)!);
                if (GetPicture(j.url, j.dest)) { Interlocked.Increment(ref got); gotKinds.Add(j.kind); }   // (not in the library: nothing)
            });
            log?.Invoke($"{name}: {games.Count} games, {matched} matched, {got} pictures");
        }
        return gotKinds.Distinct().ToList();
    }
}
