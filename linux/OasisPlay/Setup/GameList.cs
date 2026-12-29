// The game lists on Linux (ES-DE's file format, in <root>/ES-DE/ES-DE: what the game browser reads), the same as Windows makes them:
//   Build():       build-esde.ps1: PS3 / Wii U game folders as .game files, every game's clean name (names.ps1), the extra discs and
//                  translated / modded copies hidden, the game info (metadata-auto.json), couch players, the "ألعاب جماعية" list (MultiplayerList),
//                  in Arabic our own game descriptions (data/descriptions)
//   Info():        get-metadata.ps1 + get-screenshots.ps1: LaunchBox's free game database (description, date, genre, players...) and
//                  the screenshots / title screens libretro-thumbnails did not have
//   Labels():      arabic-copies.ps1: the visible game's cover says "مترجمة" / "معدّلة" (and the Arabic cover when the copy has its own)
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace OasisPlay.Setup;

public static class GameList
{
    static string EsData => Path.Combine(Paths.Root, "ES-DE", "ES-DE");
    static string Tools => Path.Combine(Paths.Root, "Tools");
    static string MetaFile => Path.Combine(Tools, "metadata-auto.json");
    const RegexOptions I = RegexOptions.IgnoreCase;   // PowerShell's -replace and -match ignore case: the same here

    static Stream Res(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
    static string ResText(string name) { using var r = new StreamReader(Res(name)); return r.ReadToEnd(); }

    /// each system: its ES-DE name, its folder under Games, its games folder, its file types
    internal record Sys(string Name, string Folder, string Dir, string[] Ext, string FullName = "", string Theme = "", string Emu = "", string Core = "");
    internal static List<Sys> Systems()
    {
        var f = Path.Combine(EsData, "custom_systems", "es_systems.xml"); var l = new List<Sys>(); if (!File.Exists(f)) return l;
        foreach (var s in XDocument.Load(f).Root!.Elements("system").Where(s => (string?)s.Element("name") is not ("players" or "multiplayer" or "settings" or "exit")))   // (the "Switch player" tile and the multiplayer list, not games)
        {
            var folder =((string?)s.Element("path") ?? "").Replace("%ROMPATH%", "").Trim('/', '\\').Replace('\\', '/');
            var cmd = Regex.Match((string?)s.Elements("command").FirstOrDefault() ?? "", @"--emu (\S+)(?: --core (\S+))?");   // its main emulator (the multiplayer list starts its games with it)
            l.Add(new((string)s.Element("name")!, folder, Path.Combine(Paths.Games, folder), ((string?)s.Element("extension") ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray(),
                (string?)s.Element("fullname") ?? "", (string?)s.Element("theme") ?? "", cmd.Groups[1].Value, cmd.Groups[2].Value));
        }
        return l;
    }

    // ================= clean names (the lists in names.ps1, shared with Windows)
    static Dictionary<string, string>? names, post;
    static void LoadNames()
    {
        if (names != null) return;
        names = new(StringComparer.OrdinalIgnoreCase); post = new(StringComparer.OrdinalIgnoreCase);   // PowerShell's tables ignore case
        var text = ResText("names.ps1");
        foreach (var (var, into) in new[] { ("names", names), ("post", post) })
        {
            var m = Regex.Match(text, @"\$" + var + @" = @\{(.*?)\n\}", RegexOptions.Singleline); if (!m.Success) continue;
            foreach (Match p in Regex.Matches(m.Groups[1].Value, @"(?:'((?:[^']|'')*)'|""([^""]*)"")\s*=\s*(?:'((?:[^']|'')*)'|""([^""]*)"")"))
                into[(p.Groups[1].Success ? p.Groups[1].Value.Replace("''", "'") : p.Groups[2].Value)] = p.Groups[3].Success ? p.Groups[3].Value.Replace("''", "'") : p.Groups[4].Value;
        }
    }
    public static string Clean(string b)
    {
        LoadNames();
        if (names!.TryGetValue(b, out var v)) return v;
        var n = Regex.Replace(b.Replace('_', ' '), @"\.nkit", "", I);
        if (n.Contains(" ~ ")) n = n.Split(" ~ ")[^1];
        n = Regex.Replace(n, @"[\s\-_]*\(?\b(disc|disk|cd)\s*\d+\)?", "", I);
        n = Regex.Replace(Regex.Replace(n, @"\[[^\]]*\]", ""), @"\([^)]*\)", "");
        n = Regex.Replace(Regex.Replace(n, @"\b[A-Z]{4}-?\d{5}\b", "", I), @"\bPSN\b", "", I);
        n = Regex.Replace(n, @"\s+", " ").Trim(' ', '-', '.');
        var a = Regex.Match(n, @"^(.*), (The|A|An)$", I); var c = Regex.Match(n, @"^(.*), (The|A|An)( - .*)$", I);
        if (a.Success) n = $"{a.Groups[2].Value} {a.Groups[1].Value}";
        else if (c.Success) n = $"{c.Groups[2].Value} {c.Groups[1].Value}{c.Groups[3].Value}";
        return post!.TryGetValue(n, out var q) ? q : n;
    }

    // ================= PS3 and Wii U games that are folders: a small .game file per game points at it (the launcher opens what it points at)
    /// a file inside a folder, whatever the case of its letters ("PS3_GAME/USRDIR/EBOOT.BIN" may be "ps3_game/usrdir/eboot.bin" on a copied disc)
    static string? Find(string dir, params string[] parts)
    {
        var cur = dir;
        foreach (var p in parts)
        {
            if (!Directory.Exists(cur)) return null;
            var hit = Directory.EnumerateFileSystemEntries(cur).FirstOrDefault(e => string.Equals(Path.GetFileName(e), p, StringComparison.OrdinalIgnoreCase));
            if (hit == null) return null; cur = hit;
        }
        return cur;
    }
    /// PARAM.SFO: the game's name, number and kind (HG = a PSN game, GD = an update of a disc game, DG = a disc game)
    static Dictionary<string, string> Sfo(string? p)
    {
        var o = new Dictionary<string, string>();
        try
        {
            var b = File.ReadAllBytes(p!); int k = BitConverter.ToInt32(b, 8), d = BitConverter.ToInt32(b, 12), n = BitConverter.ToInt32(b, 16);
            for (int i = 0; i < n; i++)
            {
                int e = 20 + 16 * i, ko = BitConverter.ToUInt16(b, e), len = BitConverter.ToInt32(b, e + 4), off = BitConverter.ToInt32(b, e + 12), z = Array.IndexOf(b, (byte)0, k + ko);
                var key = System.Text.Encoding.ASCII.GetString(b, k + ko, z - k - ko);
                if (key is "TITLE_ID" or "TITLE" or "CATEGORY") o[key] = System.Text.Encoding.UTF8.GetString(b, d + off, len).TrimEnd('\0');
            }
        }
        catch { }
        return o;
    }
    /// what a .game file says: the path from the install folder, written the Windows way (the same file works on both)
    static string Rel(string full)
    {
        string? Under(string top, string pre) { var r = Path.GetRelativePath(top, full); return r.StartsWith("..") || Path.IsPathRooted(r) ? null : pre + r; }
        var rel = Under(Paths.Games, "Games/") ?? Under(Path.Combine(Paths.Home, ".config/rpcs3"), "Emulators/RPCS3/") ?? Under(Paths.Root, "") ?? full;
        return rel.Replace('/', '\\');
    }
    static void Pointer(string dir, string name, string target) =>
        File.WriteAllText(Path.Combine(dir, Regex.Replace(name, @"[\\/:*?""<>|]", "") + ".game"), Rel(target));

    static void Pointers(Action<string>? log)
    {
        var ps3 = Path.Combine(Paths.Games, "PS3");
        if (Directory.Exists(ps3))
        {
            // a game keeps the name it had (ES-DE keeps favorites and play counts by file name)
            var old = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var o in Directory.GetFiles(ps3, "*.game")) { try { old[File.ReadAllText(o).Trim()] = Path.GetFileNameWithoutExtension(o); } catch { } File.Delete(o); }
            void Ps3(string eb, string fallback)
            {
                var rel = Rel(eb);
                if (!old.TryGetValue(rel, out var name))
                {
                    var t = Sfo(Find(Path.GetDirectoryName(Path.GetDirectoryName(eb)!)!, "PARAM.SFO")).GetValueOrDefault("TITLE", "");
                    t = Regex.Replace(Regex.Replace(Regex.Replace(t, @"[\r\n]+", " "), @":\s*", " - "), @"\s{2,}", " ").Trim();
                    name = Pics.NameOfCover(Path.Combine(EsData, "downloaded_media", "ps3", "covers"), Regex.Replace(t != "" ? t : fallback, @"[\\/:*?""<>|]", ""));   // (a game that was away and came back: the name its pictures have)
                }
                Pointer(ps3, name, eb);
            }
            // game folders: a disc (<folder>/PS3_GAME/USRDIR/EBOOT.BIN) or a PSN game copied as a folder (<folder>/USRDIR/EBOOT.BIN), also one folder deeper
            foreach (var d in Directory.GetDirectories(ps3))
                foreach (var c in new[] { d }.Concat(Directory.GetDirectories(d)))
                {
                    var eb = Find(c, "PS3_GAME", "USRDIR", "EBOOT.BIN") ?? Find(c, "USRDIR", "EBOOT.BIN");
                    if (eb != null) { Ps3(eb, Clean(Path.GetFileName(c))); if (c == d) break; }
                }
            // PSN games installed in RPCS3 (from .pkg files); updates of disc games (GD) and tools are not games
            var hdd = Path.Combine(Paths.Home, ".config/rpcs3/dev_hdd0/game");
            if (Directory.Exists(hdd))
                foreach (var g in Directory.GetDirectories(hdd).Where(g => Regex.IsMatch(Path.GetFileName(g), @"^[A-Z]{4}\d{5}$")))
                    if (Find(g, "USRDIR", "EBOOT.BIN") is { } eb && Sfo(Find(g, "PARAM.SFO")).GetValueOrDefault("CATEGORY") == "HG") Ps3(eb, Path.GetFileName(g));
        }
        var wiiu = Path.Combine(Paths.Games, "Wii U");
        if (Directory.Exists(wiiu))
        {
            foreach (var o in Directory.GetFiles(wiiu, "*.game")) File.Delete(o);
            foreach (var d in Directory.GetDirectories(wiiu))
                if (Find(d, "code") is { } code && Directory.Exists(code) && Directory.EnumerateFiles(code).FirstOrDefault(f => f.EndsWith(".rpx", StringComparison.OrdinalIgnoreCase)) is { } rpx)
                    Pointer(wiiu, Clean(Path.GetFileName(d)), rpx);
        }
    }

    // ================= the game lists
    static readonly Dictionary<string, int> CouchMax = new() { ["psp"] = 0, ["nds"] = 0, ["n3ds"] = 0, ["gb"] = 0, ["gbc"] = 0, ["gba"] = 0, ["gamegear"] = 0, ["mastersystem"] = 2, ["msx"] = 2, ["atari2600"] = 2, ["atari7800"] = 2, ["pcenginecd"] = 2, ["xbox"] = 4, ["xbox360"] = 4, ["psvita"] = 0, ["arcade"] = 4, ["segacd"] = 2, ["sega32x"] = 2, ["saturn"] = 2, ["snes"] = 2, ["nes"] = 2, ["genesis"] = 4, ["psx"] = 4, ["ps2"] = 4, ["ps3"] = 4, ["n64"] = 4, ["gc"] = 4, ["wii"] = 4, ["dreamcast"] = 4, ["wiiu"] = 5, ["switch"] = 8, ["switch2"] = 8 };
    static string Group => Tr("ألعاب جماعية", "Local Multiplayer");   // the multiplayer list's name, in this PC's language (English: on one screen, not online; the theme has a picture for each name)
    static readonly string[] Groups = { "ألعاب جماعية", "Local Multiplayer" };
    /// ES-DE in this PC's language (Tools/language.txt): its menus and the theme's system names (en_US / ar_SA), and the multiplayer list's name; ES-DE closed
    public static void EsLanguage()
    {
        var es = Path.Combine(EsData, "settings", "es_settings.xml"); if (!File.Exists(es)) return;
        var t = File.ReadAllText(es); var n = t; var code = Tr("ar_SA", "en_US");
        foreach (var k in new[] { "ApplicationLanguage", "ThemeLanguage" })
            n = Regex.IsMatch(n, $@"<string name=""{k}"" value=""[^""]*"" />") ? Regex.Replace(n, $@"<string name=""{k}"" value=""[^""]*"" />", $"<string name=\"{k}\" value=\"{code}\" />") : n.Replace("</config>", $"<string name=\"{k}\" value=\"{code}\" />\n</config>");
        if (n != t) File.WriteAllText(es, n);
        // the multiplayer list (ES-DE system "multiplayer", MultiplayerList): its name and picture follow the language
        var sysFile = Path.Combine(EsData, "custom_systems", "es_systems.xml");
        if (File.Exists(sysFile))
        {
            var x = File.ReadAllText(sysFile);
            var y = Regex.Replace(x, @"(<name>multiplayer</name>\s*<fullname>)[^<]*(</fullname>)", m => m.Groups[1].Value + Group + m.Groups[2].Value);
            y = Regex.Replace(y, @"<theme>multiplayer(-en)?</theme>", $"<theme>{(Lang.En ? "multiplayer-en" : "multiplayer")}</theme>");
            if (y != x) File.WriteAllText(sysFile, y);
        }
        // the list's lines (each system's number of games) in the other language: the lists are made again at the next Build
        var mpl = Path.Combine(EsData, "gamelists", "multiplayer", "gamelist.xml");
        try { if (File.Exists(mpl) && Regex.IsMatch(File.ReadAllText(mpl), Lang.En ? @"<desc>[^<]{0,24}جماعي[^<]{0,6}</desc>" : @"<desc>\d+ local multiplayer game")) File.Delete(Path.Combine(Tools, "gamelist-state.txt")); } catch { }
    }
    static readonly Regex CopyRx = new(@" - (AR|Mod)$");

    internal static List<string> Files(Sys s) =>
        !Directory.Exists(s.Dir) ? new() : Directory.EnumerateFiles(s.Dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
            .Where(f => s.Ext.Contains(Path.GetExtension(f).ToLowerInvariant())).Where(f => s.Name != Arcade.System || !Arcade.IsSystem(f)).OrderBy(f => f, StringComparer.Ordinal).ToList();   // (neogeo.zip: a system file, not a game)

    /// a disc's own files among a folder's: a .cue names its .bin, a .ccd / .mds has its image beside it by the same name: part of that game,
    /// not games (the same in build-esde.ps1)
    public static HashSet<string> DiscParts(IEnumerable<string> files)
    {
        var parts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in files.Where(f => Path.GetExtension(f).ToLowerInvariant() is ".cue" or ".ccd" or ".mds"))
        {
            var dir = c[..Math.Max(0, c.LastIndexOfAny(new[] { '/', Path.DirectorySeparatorChar }))]; var b = Path.Combine(dir, Path.GetFileNameWithoutExtension(c)); bool cue = c.EndsWith(".cue", StringComparison.OrdinalIgnoreCase);
            if (cue) try { foreach (Match m in Regex.Matches(File.ReadAllText(c), @"^\s*FILE\s+""([^""]+)""", RegexOptions.Multiline | I)) parts.Add(Path.Combine(dir, m.Groups[1].Value.Split('\\', '/')[^1])); } catch (Exception e) { Ui.Log("disc: " + e.Message); }
            foreach (var x in new[] { ".bin", ".img", ".iso" }.Concat(cue ? new[] { ".ccd", ".mds" } : Array.Empty<string>())) parts.Add(b + x);
        }
        foreach (var f in files) if (Path.GetExtension(f).ToLowerInvariant() is ".bin" or ".img" or ".iso" && Regex.IsMatch(Path.GetFileNameWithoutExtension(f), @"\(Track 0*(?!1\))\d+\)$", I)) parts.Add(f);   // (a disc's later tracks, without their .cue)
        return parts;
    }

    /// the lists again when the games changed (force: always, like the setup does); ES-DE must be closed
    /// the lists' files, one writer at a time: the start's jobs make them again while the games are open (a favourite marked meanwhile)
    public static readonly object Gate = new();
    static string StateFile => Path.Combine(Paths.Root, "Tools", "gamelist-state.txt");
    /// Windows: build-esde.ps1 makes the lists, and only when the games in the folders are not the ones of last time (the same quick check as
    /// Build's below; before, no start made them, and a new game waited for "Look for new games"). True: they were made
    public static bool WinBuild(bool force = false)
    {
        lock (Gate)
        {
            var now = NewSystems.Files(); string was = ""; try { was = File.ReadAllText(StateFile).Trim(); } catch { }
            var state = Fnv(now); if (!force && was == state) return false;
            var (code, _) = WinJobs.PsWait(Path.Combine(Paths.Root, "Tools", "GameLauncher", "build-esde.ps1"), 5 * 60000);
            if (code != 0) { Ui.Log($"game lists: build-esde.ps1 ended with {code}: again at the next start"); return false; }
            try { File.WriteAllText(StateFile, state); } catch (Exception e) { Ui.Log("game lists: " + e.Message); }
            return true;
        }
    }
    public static void Build(Action<string>? log = null, bool force = false)
    {
        var systems = Systems(); if (systems.Count == 0) return;
        // quick check first: the same games and the same game info as last time = nothing to do
        var sig = new System.Text.StringBuilder("multiplayer-list\n");   // (0.15: the multiplayer collection became a list, made once on the first start)
        foreach (var s in systems) foreach (var f in Files(s)) sig.Append(s.Name).Append('|').Append(f).Append('\n');
        foreach (var d in new[] { Path.Combine(Paths.Games, "PS3"), Path.Combine(Paths.Games, "Wii U"), Path.Combine(Paths.Home, ".config/rpcs3/dev_hdd0/game") })
            if (Directory.Exists(d)) foreach (var x in Directory.GetDirectories(d)) sig.Append(x).Append('\n');
        if (File.Exists(MetaFile)) sig.Append(File.GetLastWriteTimeUtc(MetaFile).Ticks);
        sig.Append('\n').Append(Lang.Code); if (!Lang.En) sig.Append(ArDesc().stamp).Append(ArNames().stamp);   // a language change or new game descriptions or Arabic names (an update): the lists again
        var stateFile = Path.Combine(Tools, "gamelist-state.txt"); var state = Fnv(sig.ToString());
        if (!force && File.Exists(stateFile) && File.ReadAllText(stateFile).Trim() == state) return;

        try { Pointers(log); } catch (Exception x) { log?.Invoke("game folders: " + x.Message); }
        // game info: LaunchBox's (Info) and a hand-written one (metadata.json) that wins
        var meta = new Dictionary<string, Dictionary<string, string>>();
        foreach (var mf in new[] { MetaFile, Path.Combine(Tools, "metadata.json") })
            try
            {
                if (!File.Exists(mf)) continue;
                foreach (var m in JsonNode.Parse(File.ReadAllText(mf))!.AsArray())
                {
                    var k = $"{m!["system"]}|{m["file"]}"; if (!meta.TryGetValue(k, out var v)) meta[k] = v = new();
                    foreach (var p in m.AsObject()) if (p.Key is not ("system" or "file" or "source") && p.Value != null && p.Value.ToString() != "") v[p.Key] = p.Value.ToString();
                }
            }
            catch (Exception x) { log?.Invoke($"{Path.GetFileName(mf)}: {x.Message}"); }
        var local = new Dictionary<string, int>();
        foreach (var p in JsonNode.Parse(ResText("local-players.json"))!.AsObject()) if (p.Key != "_about") local[p.Key] = (int)p.Value!;
        string? Couch(string sys, string name, string? info)
        {
            int n;
            if (local.TryGetValue($"{sys}|{name}", out var known)) n = known;
            else { n = Regex.Matches(info ?? "", @"\d+").Select(m => int.Parse(m.Value)).DefaultIfEmpty(0).Max(); if (n == 0) return null; n = Math.Min(n, CouchMax.GetValueOrDefault(sys, 4)); }
            return n >= 2 ? $"1-{n}" : "1";
        }

        int total = 0, hiddenCount = 0; var group = new List<(Sys s, List<XElement> games)>();
        var before = Migrate.LoadMarks(); int marked = 0;   // favorites / play counts from the program used before (Migrate.cs): once, by file name
        foreach (var s in systems)
        {
            if (!Directory.Exists(s.Dir)) continue;
            var files = Files(s);
            var inM3u = new HashSet<string>();
            foreach (var m in files.Where(f => f.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase)))
                foreach (var line in File.ReadAllLines(m).Select(l => l.Trim()).Where(l => l != "")) inM3u.Add(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(m)!, line.Replace('\\', '/'))).ToLowerInvariant());
            foreach (var p in DiscParts(files)) inM3u.Add(p.ToLowerInvariant());
            var cueDirs = s.Name == "segacd" ? files.Where(f => f.EndsWith(".cue", StringComparison.OrdinalIgnoreCase)).Select(Path.GetDirectoryName).ToHashSet() : new HashSet<string?>();
            var bases = files.Select(f => Path.GetFileNameWithoutExtension(f)).ToHashSet();
            // one entry per game across regions (Regions.cs): the copy of the preferred region shown, the others hidden (the launcher asks which)
            var regionHide = Regions.Hidden(files.Where(f => !inM3u.Contains(f.ToLowerInvariant()) && !(cueDirs.Contains(Path.GetDirectoryName(f)) && Path.GetExtension(f).ToLowerInvariant() is not (".cue" or ".m3u"))));
            // what the player did in ES-DE stays: favorites, play count, last played, completed (the list is made from the files every time)
            var gl = Path.Combine(EsData, "gamelists", s.Name, "gamelist.xml");
            var keep = new Dictionary<string, List<XElement>>();
            try { if (File.Exists(gl)) foreach (var og in XDocument.Load(gl).Root!.Elements("game")) { var v = og.Elements().Where(e => e.Name.LocalName is "favorite" or "completed" or "broken" or "playcount" or "lastplayed" && e.Value != "").ToList(); if (v.Count > 0) keep[(string?)og.Element("path") ?? ""] = v; } } catch { }
            var list = new XElement("gameList"); var together = new List<XElement>(); group.Add((s, together));
            foreach (var f in files)
            {
                var rel = "./" + Path.GetRelativePath(s.Dir, f).Replace('\\', '/'); var b = Path.GetFileNameWithoutExtension(f); var ext = Path.GetExtension(f).ToLowerInvariant(); var dir = Path.GetDirectoryName(f)!;
                bool hidden = inM3u.Contains(f.ToLowerInvariant())
                    || (cueDirs.Contains(dir) && ext is not (".cue" or ".m3u"))
                    || (s.Name is "ps2" or "dreamcast" && Regex.IsMatch(b, @"\(disc\s*[2-9]\)|disc\s*[2-9]\b", I))
                    || (CopyRx.IsMatch(b) && bases.Contains(CopyRx.Replace(b, "")))   // translated / modded copy: the launcher asks which version when the game is started (a copy with no game stays a game)
                    || regionHide.Contains(f.ToLowerInvariant())   // another region of a game shown once (Regions.cs)
                    || (s.Name == "ps3" && ext == ".iso" && Directory.Exists(Path.Combine(dir, b)));   // a PS3 ISO beside the same game as a folder: the folder is listed
                if (s.Name == Arcade.System && Arcade.Double(f, bases)) hidden = true;   // another version of a game that is there too
                var nm = ext == ".game" ? b : s.Name == "segacd" && dir != s.Dir ? Clean(Path.GetFileName(dir)) : Clean(b);
                if (s.Name == Arcade.System) nm = Arcade.Name(f) ?? nm;   // ("tekken3.zip" is Tekken 3)
                meta.TryGetValue($"{s.Name}|{Path.GetFileName(f)}", out var extra);
                if (extra != null && extra.TryGetValue("name", out var mn)) nm = mn;
                var an = Lang.En || Regex.IsMatch(nm, @"[؀-ۿ]") ? null : ArName(nm, b);   // the Arabic name people know it by (like Windows build-esde.ps1)
                var g = new XElement("game", new XElement("path", rel), new XElement("name", an != null ? $"{nm} · {an}" : nm));
                var pl = Couch(s.Name, nm, extra?.GetValueOrDefault("players"));
                // a game played together on one screen: a line at the top of its description, together (co-op) or against each other (like Windows build-esde.ps1)
                var desc = extra?.GetValueOrDefault("desc") ?? "";
                // Arabic: our own description (one already in Arabic, written by hand in metadata.json, stays); the multiplayer line stays first
                if (!Lang.En && !Regex.IsMatch(desc, @"[؀-ۿ]") && (ArDesc().map.GetValueOrDefault($"{s.Name}|{Norm(nm)}") ?? ArDesc().map.GetValueOrDefault($"{s.Name}|{Norm(b)}")) is { } ad) desc = ad;
                var mp = MpLine(pl, extra?.GetValueOrDefault("coop")); if (mp != null) desc = desc != "" ? mp + "\n\n" + desc : mp;
                if (Regions.Line(b) is { } tl) desc = desc != "" ? tl + "\n\n" + desc : tl;   // ("a Japanese game, translated to English")
                if (Buttons(s.Name) is { } bl) desc = desc != "" ? bl + "\n\n" + desc : bl;
                if (desc != "") g.Add(new XElement("desc", desc));
                if (extra != null) foreach (var k in new[] { "rating", "releasedate", "developer", "publisher", "genre" }) if (extra.TryGetValue(k, out var val)) g.Add(new XElement(k, val));
                if (pl != null) g.Add(new XElement("players", pl));
                g.Add(new XElement("kidgame", "true"));   // Just Play uses ES-DE kid mode, which lists only kid games
                if (keep.TryGetValue(rel, out var kv)) foreach (var e in kv) g.Add(new XElement(e));
                else if (before != null && before.TryGetValue(Path.GetFileName(f), out var bm)) { foreach (var (k, v) in bm) g.Add(new XElement(k, v)); marked++; }
                if (hidden) { g.Add(new XElement("hidden", "true")); hiddenCount++; }
                else { total++; if (pl != null && pl != "1") together.Add(g); }
                list.Add(g);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(gl)!); File.WriteAllText(gl, "<?xml version=\"1.0\"?>\n" + list + "\n");   // like Windows: no BOM
        }
        var mpCount = 0; try { mpCount = MultiplayerList(group); } catch (Exception x) { log?.Invoke("multiplayer list: " + x.Message); }
        Directory.CreateDirectory(Tools); File.WriteAllText(stateFile, state);
        log?.Invoke($"game lists: {total} games, {hiddenCount} hidden, {mpCount} for 2 players or more");
        if (before != null) { log?.Invoke($"game lists: {marked} games marked as they were in the program used before"); Migrate.MarksDone(); }
    }

    /// "ألعاب جماعية" (like Windows build-esde.ps1): ES-DE's system "multiplayer", one list of every game for 2 players or more: a title row
    /// with each system's name and picture, then that system's games, system by system. One .mp file per row in Tools/multiplayer-list: a game's
    /// says "<emulator>|<core>|<the game>" ("oasis-play launch --emu mp" starts it as its own system would), a title row's says "title" (nothing
    /// starts). The game info is the system list's; the pictures are links to the system's. Favorites, play count and last played here stay.
    static int MultiplayerList(List<(Sys s, List<XElement> games)> systems)
    {
        var dir = Path.Combine(Tools, "multiplayer-list"); var gl = Path.Combine(EsData, "gamelists", "multiplayer", "gamelist.xml");
        var media = Path.Combine(EsData, "downloaded_media"); var mm = Path.Combine(media, "multiplayer");
        var keep = new Dictionary<string, List<XElement>>();
        try { if (File.Exists(gl)) foreach (var og in XDocument.Load(gl).Root!.Elements("game")) { var v = og.Elements().Where(e => e.Name.LocalName is "favorite" or "completed" or "playcount" or "lastplayed" && e.Value != "").ToList(); if (v.Count > 0) keep[(string?)og.Element("path") ?? ""] = v; } } catch { }
        foreach (var d in new[] { dir, mm }) if (Directory.Exists(d)) Directory.Delete(d, true);   // (made from the lists every time; the pictures are only links)
        Directory.CreateDirectory(dir);
        static void Link(string src, string dst)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            try { File.CreateSymbolicLink(dst, src); } catch { File.Copy(src, dst, true); }
        }
        var list = new XElement("gameList"); int order = 10, count = 0;
        foreach (var (s, games) in systems)
        {
            if (games.Count == 0) continue;
            // this system's pictures by file (covers/<sub folder>/<game>.png ...)
            var pics = new Dictionary<string, List<(string type, string file)>>();
            var sm = Path.Combine(media, s.Name);
            if (Directory.Exists(sm))
                foreach (var t in Directory.GetDirectories(sm))
                    foreach (var f in Directory.EnumerateFiles(t, "*", SearchOption.AllDirectories))
                    {
                        var k = Regex.Replace(Path.GetRelativePath(t, f), @"\.[^./]+$", "").ToLowerInvariant();
                        if (!pics.TryGetValue(k, out var pl)) pics[k] = pl = new(); pl.Add((Path.GetFileName(t), f));
                    }
            // the title row: the system's name
            File.WriteAllText(Path.Combine(dir, s.Name + ".mp"), "title");
            // under its picture: how many games (all Arabic with the number first: an English word or a colon in the line comes out jumbled in ES-DE)
            int n = games.Count;
            var cnt = Tr(n == 1 ? "لعبة جماعية وحدة" : n == 2 ? "لعبتين جماعيتين" : n <= 10 ? $"{n} ألعاب جماعية" : $"{n} لعبة جماعية", n == 1 ? "1 local multiplayer game" : $"{n} local multiplayer games");
            list.Add(new XElement("game", new XElement("path", $"./{s.Name}.mp"), new XElement("name", $"━━  {s.FullName}  ━━"), new XElement("sortname", order.ToString()), new XElement("desc", cnt), new XElement("kidgame", "true")));
            foreach (var g in games)
            {
                var rel = ((string?)g.Element("path") ?? "./")[2..]; var b = Regex.Replace(rel, @"\.[^./]+$", "");
                var pf = $"{s.Name} - {b.Replace("/", " ~ ")}"; var pp = $"./{pf}.mp"; var name = (string?)g.Element("name") ?? b;
                File.WriteAllText(Path.Combine(dir, pf + ".mp"), $"{s.Emu}|{s.Core}|{Path.Combine(s.Dir, rel)}");
                if (pics.TryGetValue(b.ToLowerInvariant(), out var mine)) foreach (var (t, f) in mine) Link(f, Path.Combine(mm, t, pf + Path.GetExtension(f)));
                var e = new XElement("game", new XElement("path", pp), new XElement("name", name), new XElement("sortname", $"{order} {name}"));
                foreach (var k in new[] { "desc", "rating", "releasedate", "developer", "publisher", "genre", "players" }) if (g.Element(k) is { } v && v.Value != "") e.Add(new XElement(v));
                e.Add(new XElement("kidgame", "true"));
                if (keep.TryGetValue(pp, out var kv)) foreach (var x in kv) e.Add(new XElement(x));
                list.Add(e); count++;
            }
            order++;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(gl)!); File.WriteAllText(gl, "<?xml version=\"1.0\"?>\n" + list + "\n");
        // its system in ES-DE (its picture has its name on it)
        var sysFile = Path.Combine(EsData, "custom_systems", "es_systems.xml");
        if (File.Exists(sysFile))
        {
            var app = Path.Combine(Paths.Root, "Tools", "oasis-play");
            var sys = new XElement("system", new XElement("name", "multiplayer"), new XElement("fullname", Group), new XElement("path", dir), new XElement("extension", ".mp"),
                new XElement("command", new XAttribute("label", "Default"), $"\"{app}\" launch --emu mp --rom %ROM%"),
                new XElement("platform", "ignore"), new XElement("theme", Lang.En ? "multiplayer-en" : "multiplayer"));
            var x = XDocument.Load(sysFile); var old = x.Root!.Elements("system").FirstOrDefault(s => (string?)s.Element("name") == "multiplayer");
            if (old == null || old.ToString() != sys.ToString()) { old?.Remove(); x.Root.Add(sys); x.Save(sysFile); }
        }
        // the collection of 0.14 and before (custom-ألعاب جماعية.cfg / custom-Local Multiplayer.cfg) goes: this list is it now
        var col = Path.Combine(EsData, "collections");
        foreach (var o in Groups) try { File.Delete(Path.Combine(col, $"custom-{o}.cfg")); } catch { }
        var es = Path.Combine(EsData, "settings", "es_settings.xml");
        if (File.Exists(es))
        {
            var t = File.ReadAllText(es);
            var n = Regex.Replace(t, @"<string name=""CollectionSystemsCustom"" value=""([^""]*)"" />", m => $"<string name=\"CollectionSystemsCustom\" value=\"{string.Join(",", m.Groups[1].Value.Split(',').Where(v => v != "" && !Groups.Contains(v)))}\" />");
            if (n != t) File.WriteAllText(es, n);
        }
        return count;
    }
    static string Fnv(string s) { ulong h = 14695981039346656037; foreach (var c in s) { h ^= c; h *= 1099511628211; } return h.ToString("x16"); }

    /// the game descriptions in Arabic: Oasis Play's own texts (data/descriptions/&lt;system&gt;.json in the repo, built in), else LaunchBox's translated (data/descriptions/launchbox), "system|name" -> text, the names
    /// compared like LaunchBox's (Norm); stamp: what they are, so new ones make the lists again (the same files and the same rule as Windows build-esde.ps1)
    static (Dictionary<string, string> map, string stamp)? arDesc;
    internal static (Dictionary<string, string> map, string stamp) ArDesc()
    {
        if (arDesc != null) return arDesc.Value;
        var map = new Dictionary<string, string>(); var all = new System.Text.StringBuilder();
        // ours first (descriptions/), then LaunchBox's translated to Arabic (descriptions-lb/, data/descriptions/launchbox): the first text for a name wins
        foreach (var text in DescTexts())
            try
            {
                all.Append(text); var d = JsonNode.Parse(text)!; var sys = (string?)d["system"];
                foreach (var g in d["games"]!.AsArray())
                {
                    var ar = (string?)g?["ar"]; if (string.IsNullOrEmpty(ar)) continue;
                    foreach (var n in new[] { (string?)g!["title"] }.Concat(g["also"]?.AsArray().Select(a => (string?)a) ?? Enumerable.Empty<string?>()))
                        if (!string.IsNullOrEmpty(n)) map.TryAdd($"{sys}|{Norm(n)}", ar);
                }
            }
            catch { }
        arDesc = (map, Fnv(all.ToString()));
        return arDesc.Value;
    }

    /// the description files' texts, ours first, then LaunchBox's: from the folder beside the Windows scripts (Tools\GameLauncher\descriptions, the copy
    /// build-esde.ps1 reads; the Windows program does not carry its own) when it is there, else the ones built in (Linux), in the same order either way
    internal static IEnumerable<string> DescTexts()
    {
        var dir = Path.Combine(Tools, "GameLauncher", "descriptions");
        if (Directory.Exists(dir))
        {
            foreach (var sub in new[] { dir, Path.Combine(dir, "launchbox") })
                if (Directory.Exists(sub))
                    foreach (var f in Directory.GetFiles(sub, "*.json").OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal))
                    {
                        string? text = null; try { text = File.ReadAllText(f); } catch { }
                        if (text != null) yield return text;
                    }
            yield break;
        }
        var names = Assembly.GetExecutingAssembly().GetManifestResourceNames();
        foreach (var r in new[] { "descriptions/", "descriptions-lb/" }.SelectMany(p => names.Where(n => n.StartsWith(p)).OrderBy(n => n, StringComparer.Ordinal)))
        {
            string? text = null; try { text = ResText(r); } catch { }
            if (text != null) yield return text;
        }
    }

    /// the Arabic names people know games by (data/names/ar.json, built in): "Captain Tsubasa" -> "الكابتن ماجد", found by the start of the game's name (Norm),
    /// shown after the name in Arabic so ES-DE's text filter finds the game by either name (the same file and rule as Windows build-esde.ps1)
    static (List<(string start, string ar)> list, string stamp)? arNames;
    static (List<(string start, string ar)> list, string stamp) ArNames()
    {
        if (arNames != null) return arNames.Value;
        var list = new List<(string, string)>(); var text = "";
        try
        {
            text = ResText("names/ar.json");
            foreach (var n in JsonNode.Parse(text)!["names"]!.AsArray())
                foreach (var st in n!["starts"]!.AsArray()) { var k = Norm((string?)st); var ar = (string?)n["ar"]; if (k != "" && !string.IsNullOrEmpty(ar)) list.Add((k, ar)); }
        }
        catch { }
        arNames = (list, Fnv(text));
        return arNames.Value;
    }
    static string? ArName(string name, string file)
    {
        foreach (var k in new[] { Norm(name), Norm(file) }.Where(k => k != ""))
            foreach (var (start, ar) in ArNames().list) if (k.StartsWith(start, StringComparison.Ordinal)) return ar;
        return null;
    }

    /// the buttons a game cannot be started without knowing, at the top of its description (like Windows build-esde.ps1)
    static string? Buttons(string sys) => sys switch
    {
        "arcade" => Tr("زر Select يدخل عملة، وبعده Start يبدأ اللعب.", "Select puts in a coin, then Start begins the game."),
        "atari2600" => Tr("زر Start يبدأ اللعبة، وSelect يغيّر نوع اللعب.", "Start begins the game, Select changes the kind of game."),
        "pcenginecd" => Tr("زر Run يبدأ اللعبة ويوقفها، وهو Start في يدك.", "Run begins and pauses the game: Start on your controller."),
        "atari7800" => Tr("زر الإطلاق يبدأ اللعبة، وStart يوقفها مؤقتاً.", "The fire button begins the game, Start pauses it."),
        _ => null,
    };
    static string? MpLine(string? pl, string? coop)
    {
        if (pl == null || pl == "1" || coop is not ("true" or "false")) return null;
        var n = pl.Split('-').Last();
        if (Lang.En) return coop == "true" ? $"Multiplayer: together (co-op), up to {n} players" : $"Multiplayer: against each other, up to {n} players";
        var who = n == "2" ? "لشخصين" : $"لين {n} لاعبين";
        return coop == "true" ? $"لعب جماعي: مع بعض (تعاون)، {who}" : $"لعب جماعي: ضد بعض، {who}";
    }

    // ================= game info and the missing pictures from LaunchBox (free, no account)
    internal static readonly Dictionary<string, string[]> Platforms = new()
    {
        ["psx"] = new[] { "Sony Playstation" }, ["ps2"] = new[] { "Sony Playstation 2" }, ["ps3"] = new[] { "Sony Playstation 3" }, ["psp"] = new[] { "Sony PSP" },
        ["switch"] = new[] { "Nintendo Switch" }, ["switch2"] = new[] { "Nintendo Switch 2", "Nintendo Switch" }, ["wiiu"] = new[] { "Nintendo Wii U" }, ["wii"] = new[] { "Nintendo Wii" },
        ["gc"] = new[] { "Nintendo GameCube" }, ["n64"] = new[] { "Nintendo 64" }, ["n3ds"] = new[] { "Nintendo 3DS" }, ["nds"] = new[] { "Nintendo DS" },
        ["snes"] = new[] { "Super Nintendo Entertainment System" }, ["nes"] = new[] { "Nintendo Entertainment System" }, ["dreamcast"] = new[] { "Sega Dreamcast" },
        ["saturn"] = new[] { "Sega Saturn" }, ["genesis"] = new[] { "Sega Genesis" }, ["segacd"] = new[] { "Sega CD" }, ["sega32x"] = new[] { "Sega 32X" },
        ["msx"] = new[] { "Microsoft MSX", "Microsoft MSX2", "Microsoft MSX2+" },
        ["gb"] = new[] { "Nintendo Game Boy" }, ["gbc"] = new[] { "Nintendo Game Boy Color" }, ["gba"] = new[] { "Nintendo Game Boy Advance" },
        ["mastersystem"] = new[] { "Sega Master System" }, ["gamegear"] = new[] { "Sega Game Gear" },
        ["atari2600"] = new[] { "Atari 2600" }, ["atari7800"] = new[] { "Atari 7800" }, ["pcenginecd"] = new[] { "NEC TurboGrafx-CD" }, ["xbox"] = new[] { "Microsoft Xbox" }, ["xbox360"] = new[] { "Microsoft Xbox 360" }, ["psvita"] = new[] { "Sony Playstation Vita" }, ["arcade"] = new[] { "Arcade" },
    };
    /// a LaunchBox platform that is this system's own (its pictures may be this system's games')
    static bool OwnPlatform(string sys, string platform) => Platforms.TryGetValue(sys, out var p) && p.Contains(platform);
    // game names written differently in LaunchBox (the same list as get-metadata.ps1)
    static readonly Dictionary<string, string> Aliases = new()
    {
        ["Sonic Spinball"] = "Sonic the Hedgehog Spinball", ["Pele!"] = "Pelé!", ["FIFA 98 - Road to World Cup"] = "FIFA: Road to World Cup 98",
        ["Resident Evil 5 Gold Edition"] = "Resident Evil 5", ["Biohazard - Outbreak - File 2"] = "Resident Evil Outbreak File #2",
        ["Biohazard - Outbreak Patched"] = "Resident Evil Outbreak", ["Blood Omen 2 The Legacy of Kain Series"] = "Blood Omen 2",
        ["Legacy of Kain Soul Reaver 2"] = "Soul Reaver 2", ["Ys The Ark of Napishtim"] = "Ys: The Ark of Napishtim", ["Ys VI: The Ark of Napishtim"] = "Ys: The Ark of Napishtim",
        ["Project Zero Maiden Of Black Water"] = "Fatal Frame: Maiden of Black Water", ["Kagero - Deception II"] = "Kagero: Deception II",
        ["Ian Livingstone's Deathtrap Dungeon"] = "Deathtrap Dungeon", ["Men in Black - The Series - Crashdown"] = "Men in Black: Crashdown",
        ["Crazy Frog Arcade Racer"] = "Crazy Frog Racer", ["Android Assault"] = "Android Assault: The Revenge of Bari-Arm",
        ["Captain Tsubasa Vol. II: Super Striker"] = "Captain Tsubasa II: Super Striker", ["Captain Tsubasa Vol. II (Arabic)"] = "Captain Tsubasa II: Super Striker",
        ["Nemesis 2"] = "Gradius 2", ["Konami's Boxing"] = "Konami Boxing", ["Konami's Billiards"] = "Konami Billiards", ["Golvellius"] = "Golvellius: Valley of Doom", ["T.R.A.G. - Mission of Mercy"] = "T.R.A.G.: Tactical Rescue Assault Group",
    };
    internal static string Norm(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = Regex.Replace(Regex.Replace(s, @"\[[^\]]*\]", ""), @"\([^)]*\)", "").ToLowerInvariant();
        foreach (var (a, b) in new[] { (@"&|\band\b|_", " "), (@"\bthe\b", ""), (@"\bii\b", "2"), (@"\biii\b", "3"), (@"\biv\b", "4"), (@"\bv\b", "5") }) s = Regex.Replace(s, a, b);
        return Regex.Replace(s, "[^a-z0-9]", "");
    }
    class LbGame { public string? Id, Name, Platform, Overview, ReleaseDate, ReleaseYear, Developer, Publisher, Genres, MaxPlayers, Rating, Coop; public List<string> Alt = new(); }   // Coop: "true" together, "false" against each other

    /// LaunchBox's database (a big file, kept a week in ~/.cache)
    static readonly object xmlLock = new();   // (two at once: the check of the old covers and «الغلاف غلط؟»)
    /// days: the copy here is good enough when it is not older than this
    internal static string LaunchBoxXml(Action<string>? log, int days = 7) { lock (xmlLock) return LaunchBoxXmlNow(log, days); }
    static string LaunchBoxXmlNow(Action<string>? log, int days)
    {
        var dir = Path.Combine(Paths.Cache, "launchbox"); Directory.CreateDirectory(dir);
        var xml = Path.Combine(dir, "Metadata.xml");
        if (File.Exists(xml) && File.GetLastWriteTime(xml) > DateTime.Now.AddDays(-days)) return xml;
        // Windows: get-metadata.ps1's copy when it is new enough (the same file, not downloaded twice)
        var win = Path.Combine(Path.GetTempPath(), "launchbox-meta", "Metadata.xml");
        if (OperatingSystem.IsWindows() && File.Exists(win) && File.GetLastWriteTime(win) > DateTime.Now.AddDays(-days)) return win;
        var zip = Path.Combine(dir, "Metadata.zip");
        log?.Invoke("game info: downloading LaunchBox's game database");
        Net.Download("https://gamesdb.launchbox-app.com/Metadata.zip", zip);
        using (var z = System.IO.Compression.ZipFile.OpenRead(zip)) System.IO.Compression.ZipFileExtensions.ExtractToFile(z.GetEntry("Metadata.xml") ?? throw new Exception("no Metadata.xml"), xml + ".part", true);
        File.Move(xml + ".part", xml, true); File.Delete(zip);
        return xml;
    }
    /// streams the file: each record (Game, GameAlternateName, GameImage) as its fields
    internal static IEnumerable<(string kind, Dictionary<string, string> f)> Records(string xml, Func<string, bool> want)
    {
        using var r = XmlReader.Create(xml, new XmlReaderSettings { IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Ignore });
        r.MoveToContent(); r.Read();
        while (!r.EOF)
        {
            if (r.NodeType != XmlNodeType.Element || r.Depth != 1) { r.Read(); continue; }
            var kind = r.Name;
            if (!want(kind)) { r.Skip(); continue; }
            var f = new Dictionary<string, string>();
            using (var sub = r.ReadSubtree())
            {
                sub.Read(); sub.Read();
                while (!sub.EOF) { if (sub.NodeType != XmlNodeType.Element || sub.Depth != 1) { sub.Read(); continue; } var n = sub.Name; f[n] = sub.ReadElementContentAsString(); }
            }
            r.Read();
            yield return (kind, f);
        }
    }

    /// game info into metadata-auto.json (Build puts it in the lists), then the screenshots and title screens still missing
    public static void Info(Action<string>? log = null)
    {
        var xml = LaunchBoxXml(log);
        var all = new List<LbGame>(); var byId = new Dictionary<string, LbGame>();
        foreach (var (kind, f) in Records(xml, k => k is "Game" or "GameAlternateName"))
        {
            if (kind == "Game")
            {
                var g = new LbGame { Id = f.GetValueOrDefault("DatabaseID"), Name = f.GetValueOrDefault("Name"), Platform = f.GetValueOrDefault("Platform"), Overview = f.GetValueOrDefault("Overview"), ReleaseDate = f.GetValueOrDefault("ReleaseDate"), ReleaseYear = f.GetValueOrDefault("ReleaseYear"), Developer = f.GetValueOrDefault("Developer"), Publisher = f.GetValueOrDefault("Publisher"), Genres = f.GetValueOrDefault("Genres"), MaxPlayers = f.GetValueOrDefault("MaxPlayers"), Rating = f.GetValueOrDefault("CommunityRating"), Coop = f.GetValueOrDefault("Cooperative") };
                if (g.Platform == null) continue; all.Add(g); if (g.Id != null) byId[g.Id] = g;
            }
            else if (f.TryGetValue("DatabaseID", out var id) && f.TryGetValue("AlternateName", out var an) && byId.TryGetValue(id, out var g)) g.Alt.Add(an);
        }
        log?.Invoke($"game info: {all.Count} games in LaunchBox");
        // a spare index: the same name on any other system (an MSX game that is also on NES, say)
        var global = new Dictionary<string, LbGame>();
        foreach (var g in all.Where(g => !string.IsNullOrEmpty(g.Overview))) foreach (var n in g.Alt.Prepend(g.Name)) { var k = Norm(n); if (k != "") global.TryAdd(k, g); }
        var byPlatform = all.GroupBy(g => g.Platform!).ToDictionary(x => x.Key, x => x.ToList());

        var outArr = new JsonArray(); int missing = 0; var own = Media.OwnNames();
        foreach (var (sys, pls) in Platforms)
        {
            var gl = Path.Combine(EsData, "gamelists", sys, "gamelist.xml"); if (!File.Exists(gl)) continue;
            var index = new Dictionary<string, LbGame>(); var written = new List<(string name, string key)>();
            foreach (var pl in pls) foreach (var g in byPlatform.GetValueOrDefault(pl) ?? new()) foreach (var n in g.Alt.Prepend(g.Name)) { var k = Norm(n); if (k != "") { index.TryAdd(k, g); written.Add((n!, k)); } }
            foreach (var e in XDocument.Load(gl).Root!.Elements("game").Where(e => (string?)e.Element("hidden") != "true"))
            {
                var name = (string?)e.Element("name") ?? ""; var file = Path.GetFileName(((string?)e.Element("path") ?? "").Replace("./", ""));
                var keys = new[] { Norm(name), Norm(Media.Base(file)) }.Where(k => k != "").Distinct().ToList();
                if (Aliases.TryGetValue(name, out var al)) keys.Insert(0, Norm(al));
                if (own.TryGetValue($"{sys}|{file}", out var on) && Norm(on) != "") keys.Insert(0, Norm(on));   // the name the person wrote (Game files: "Cover and info")
                LbGame? hit = keys.Select(k => index.GetValueOrDefault(k)).FirstOrDefault(g => g != null);
                // close enough: a name that starts the same ("Metal Gear Solid 4" and "Metal Gear Solid 4: Guns of the Patriots"; never a subtitle dropped: Media.Close)
                if (hit == null && (Media.Close(keys, index.Keys) ?? Media.Tail(keys, written, Norm)) is { } c) hit = index[c];
                hit ??= keys.Select(k => global.GetValueOrDefault(k)).FirstOrDefault(g => g != null);   // (the info only: its pictures are another system's, Screenshots leaves them)
                if (hit == null) { missing++; continue; }
                string? date = hit.ReleaseDate is { Length: >= 10 } rd && Regex.IsMatch(rd, @"^\d{4}-\d{2}-\d{2}") ? rd[..10].Replace("-", "") + "T000000" : !string.IsNullOrEmpty(hit.ReleaseYear) ? hit.ReleaseYear + "0101T000000" : null;
                string? rating = double.TryParse(hit.Rating, NumberStyles.Float, CultureInfo.InvariantCulture, out var rv) ? Math.Round(rv / 5, 2).ToString(CultureInfo.InvariantCulture) : null;
                outArr.Add(new JsonObject
                {
                    ["system"] = sys, ["file"] = file, ["desc"] = hit.Overview, ["releasedate"] = date, ["developer"] = hit.Developer, ["publisher"] = hit.Publisher,
                    ["genre"] = hit.Genres?.Split(';')[0].Trim(), ["players"] = hit.MaxPlayers, ["coop"] = hit.Coop, ["rating"] = rating, ["source"] = $"{hit.Name} [{hit.Platform}]",
                });
            }
        }
        Directory.CreateDirectory(Tools);
        File.WriteAllText(MetaFile, outArr.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        log?.Invoke($"game info: {outArr.Count} found, {missing} not found");
        try { Screenshots(xml, outArr, log); } catch (Exception x) { log?.Invoke("screenshots: " + x.Message); }
    }

    /// the screenshots and title screens libretro-thumbnails did not have, from LaunchBox's pictures (a picture that is there is not touched)
    static void Screenshots(string xml, JsonArray meta, Action<string>? log)
    {
        var media = Path.Combine(EsData, "downloaded_media");
        static bool Has(string dir, string b) => Media.HasPicture(dir, b);   // a real picture (not a failed download)
        var todo = new List<(string sys, string sub, string b, string key, List<string> need)>();
        // (a game whose info came from the same name on another system: no pictures from there, a Dreamcast cover on a GameCube game)
        var bySys = meta.GroupBy(m => (string)m!["system"]!).ToDictionary(g => g.Key, g => g.GroupBy(m => (string)m!["file"]!).ToDictionary(x => x.Key, x => Regex.Replace((string)x.First()!["source"]!, @"^(.*) \[([^\]]+)\]$", "$1|$2"))
            .Where(x => OwnPlatform(g.Key, x.Value.Split('|').Last())).ToDictionary(x => x.Key, x => x.Value));
        foreach (var (sys, files) in bySys)
        {
            var gl = Path.Combine(EsData, "gamelists", sys, "gamelist.xml"); if (!File.Exists(gl)) continue;
            foreach (var e in XDocument.Load(gl).Root!.Elements("game").Where(e => (string?)e.Element("hidden") != "true"))
            {
                var rel = ((string?)e.Element("path") ?? "")[2..]; var sub = Path.GetDirectoryName(rel) ?? ""; var b = Path.GetFileNameWithoutExtension(rel);
                var need = new[] { "covers", "screenshots", "titlescreens" }.Where(t => !Has(Path.Combine(media, sys, t, sub), b)).ToList();
                if (need.Count > 0 && files.TryGetValue(Path.GetFileName(rel), out var key)) todo.Add((sys, sub, b, key, need));
            }
        }
        if (todo.Count == 0) return;
        var want = todo.Select(t => t.key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var idToKey = new Dictionary<string, string>(); var imgs = new Dictionary<string, List<(string file, string type, string region)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (kind, f) in Records(xml, k => k is "Game" or "GameImage"))
        {
            if (!f.TryGetValue("DatabaseID", out var id)) continue;
            if (kind == "Game") { var k = f.GetValueOrDefault("Name") + "|" + f.GetValueOrDefault("Platform"); if (want.Contains(k) && !idToKey.ContainsKey(id)) { idToKey[id] = k; imgs[k] = new(); } }
            else if (idToKey.TryGetValue(id, out var k)) imgs[k].Add((f.GetValueOrDefault("FileName") ?? "", f.GetValueOrDefault("Type") ?? "", f.GetValueOrDefault("Region") ?? ""));
        }
        var pref = new Dictionary<string, string[]> { ["covers"] = new[] { "Box - Front", "Box - Front - Reconstructed", "Fanart - Box - Front" }, ["screenshots"] =new[] { "Screenshot - Gameplay", "Screenshot" }, ["titlescreens"] = new[] { "Screenshot - Game Title", "Screenshot - Game Select" } };
        static int Region(string r) => r == "" ? 3 : Regex.IsMatch(r, "North America|United States|World") ? 2 : 1;
        var jobs = new List<(string url, string dest)>();
        foreach (var t in todo)
        {
            if (!imgs.TryGetValue(t.key, out var list)) continue;
            foreach (var need in t.need)
            {
                var pick = pref[need].Select(ty => list.Where(i => i.type == ty).OrderByDescending(i => Region(i.region)).FirstOrDefault()).FirstOrDefault(i => i.file != null && i.file != "");
                if (pick.file == null) continue;
                jobs.Add(($"https://images.launchbox-app.com/{pick.file}", Path.Combine(media, t.sys, need, t.sub, t.b + Path.GetExtension(pick.file))));
            }
        }
        int ok = 0;
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 8 }, j =>
        {
            try
            {
                var d = Path.GetDirectoryName(j.dest)!; Directory.CreateDirectory(d); Net.Download(j.url, j.dest + ".part");
                if (!Media.IsPictureFile(j.dest + ".part")) throw new Exception("not a picture");
                foreach (var old in Directory.EnumerateFiles(d, Path.GetFileNameWithoutExtension(j.dest) + ".*").Where(f => !f.EndsWith(".part") && !Media.IsPictureFile(f)).ToList()) File.Delete(old);   // a failed download under another type (ES-DE would show it)
                File.Move(j.dest + ".part", j.dest, true); Interlocked.Increment(ref ok);
            }
            catch { try { File.Delete(j.dest + ".part"); } catch { } }
        });
        log?.Invoke($"pictures from LaunchBox: {ok} of {jobs.Count}");
    }

    /// one game's cover, pictures and info again (Game files: "Cover and info"): libretro-thumbnails (Media.Covers), the pictures it does not have from LaunchBox,
    /// the info from LaunchBox into metadata-auto.json; then the lists. lookFor: the name the person wrote (kept for the next runs; "" forgets it, null leaves it).
    /// say: what it is doing (English, Arabic). Returns the kinds it got ("covers", "screenshots", "titlescreens", "info") and the LaunchBox game it found.
    public static (List<string> got, string? found) GameInfo(string sys, string file, string? lookFor, Action<string, string>? say = null)
    {
        if (lookFor != null) Media.SetOwnName(sys, file, lookFor);
        var own = Media.OwnNames().GetValueOrDefault($"{sys}|{Path.GetFileName(file)}");
        var leaf = Path.GetFileName(file); var sub = Path.GetDirectoryName(file) ?? ""; var b = Path.GetFileNameWithoutExtension(file);
        var gl = Path.Combine(EsData, "gamelists", sys, "gamelist.xml");
        var esName = File.Exists(gl) ? (string?)XDocument.Load(gl).Root!.Elements("game").FirstOrDefault(e => ((string?)e.Element("path") ?? "").TrimStart('.', '/') == file)?.Element("name") : null;
        // 1. libretro-thumbnails (its pictures replace the ones there: the person asked for this game again)
        say?.Invoke("Looking for the cover", "جاري البحث عن الغلاف");
        var got = new List<string>(); try { got = Media.Covers(null, sys, file, own, true); } catch { }
        // 2. LaunchBox: the info, and the pictures libretro did not have
        say?.Invoke("Looking for the game info", "جاري البحث عن معلومات اللعبة");
        var xml = LaunchBoxXml((m) => say?.Invoke("Downloading the game database (once a week)", "جاري تنزيل قاعدة معلومات الألعاب (مرة في الأسبوع)"));
        var all = new List<LbGame>(); var byId = new Dictionary<string, LbGame>();
        foreach (var (kind, f) in Records(xml, k => k is "Game" or "GameAlternateName"))
        {
            if (kind == "Game") { var g = new LbGame { Id = f.GetValueOrDefault("DatabaseID"), Name = f.GetValueOrDefault("Name"), Platform = f.GetValueOrDefault("Platform"), Overview = f.GetValueOrDefault("Overview"), ReleaseDate = f.GetValueOrDefault("ReleaseDate"), ReleaseYear = f.GetValueOrDefault("ReleaseYear"), Developer = f.GetValueOrDefault("Developer"), Publisher = f.GetValueOrDefault("Publisher"), Genres = f.GetValueOrDefault("Genres"), MaxPlayers = f.GetValueOrDefault("MaxPlayers"), Rating = f.GetValueOrDefault("CommunityRating"), Coop = f.GetValueOrDefault("Cooperative") }; if (g.Platform == null) continue; all.Add(g); if (g.Id != null) byId[g.Id] = g; }
            else if (f.TryGetValue("DatabaseID", out var id) && f.TryGetValue("AlternateName", out var an) && byId.TryGetValue(id, out var g)) g.Alt.Add(an);
        }
        var keys = new[] { Norm(own), Norm(esName), Norm(Media.Base(leaf)) }.Where(k => k != "").Distinct().ToList();
        var pls = Platforms.GetValueOrDefault(sys) ?? Array.Empty<string>();
        var mine = all.Where(g => pls.Contains(g.Platform)).OrderBy(g => Array.IndexOf(pls, g.Platform)).ToList();
        LbGame? hit = keys.Select(k => mine.FirstOrDefault(g => g.Alt.Prepend(g.Name).Any(n => Norm(n) == k))).FirstOrDefault(g => g != null);
        if (hit == null) { var byName = new Dictionary<string, LbGame>(); foreach (var g in mine) byName.TryAdd(Norm(g.Name), g); if (Media.Close(keys, byName.Keys) is { } c) hit = byName[c]; }   // (never a subtitle dropped)
        hit ??= keys.Select(k => all.FirstOrDefault(g => !string.IsNullOrEmpty(g.Overview) && Norm(g.Name) == k)).FirstOrDefault(g => g != null);   // the same game on another system
        if (hit != null)
        {
            bool ownPics = pls.Contains(hit.Platform);   // (info from the same name on another system: not its pictures)
            var meta = new JsonArray(); try { meta = JsonNode.Parse(File.ReadAllText(MetaFile))!.AsArray(); } catch { }
            foreach (var old in meta.Where(m => (string?)m?["system"] == sys && (string?)m?["file"] == leaf).ToList()) meta.Remove(old);
            string? date = hit.ReleaseDate is { Length: >= 10 } rd && Regex.IsMatch(rd, @"^\d{4}-\d{2}-\d{2}") ? rd[..10].Replace("-", "") + "T000000" : !string.IsNullOrEmpty(hit.ReleaseYear) ? hit.ReleaseYear + "0101T000000" : null;
            string? rating = double.TryParse(hit.Rating, NumberStyles.Float, CultureInfo.InvariantCulture, out var rv) ? Math.Round(rv / 5, 2).ToString(CultureInfo.InvariantCulture) : null;
            meta.Add(new JsonObject { ["system"] = sys, ["file"] = leaf, ["desc"] = hit.Overview, ["releasedate"] = date, ["developer"] = hit.Developer, ["publisher"] = hit.Publisher, ["genre"] = hit.Genres?.Split(';')[0].Trim(), ["players"] = hit.MaxPlayers, ["coop"] = hit.Coop, ["rating"] = rating, ["source"] = $"{hit.Name} [{hit.Platform}]" });
            Directory.CreateDirectory(Tools); File.WriteAllText(MetaFile, meta.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            if (!string.IsNullOrEmpty(hit.Overview)) got.Add("info");
            say?.Invoke("Downloading the pictures", "جاري تنزيل الصور");
            var imgs = new List<(string file, string type, string region)>();
            if (ownPics) foreach (var (kind, f) in Records(xml, k => k == "GameImage")) if (f.GetValueOrDefault("DatabaseID") == hit.Id) imgs.Add((f.GetValueOrDefault("FileName") ?? "", f.GetValueOrDefault("Type") ?? "", f.GetValueOrDefault("Region") ?? ""));
            var pref = new Dictionary<string, string[]> { ["covers"] = new[] { "Box - Front", "Box - Front - Reconstructed", "Fanart - Box - Front" }, ["screenshots"] = new[] { "Screenshot - Gameplay", "Screenshot" }, ["titlescreens"] = new[] { "Screenshot - Game Title", "Screenshot - Game Select" } };
            static int Region(string r) => r == "" ? 3 : Regex.IsMatch(r, "North America|United States|World") ? 2 : 1;
            foreach (var (t, types) in pref)
            {
                if (got.Contains(t)) continue;   // libretro's is there
                var dir = Path.Combine(EsData, "downloaded_media", sys, t, sub);
                if (own == null && Directory.Exists(dir) && Media.HasPicture(dir, b)) continue;   // (a name the person wrote: theirs is replaced)
                var pick = types.Select(ty => imgs.Where(i => i.type == ty && i.file != "").OrderByDescending(i => Region(i.region)).FirstOrDefault()).FirstOrDefault(i => i.file != null);
                if (pick.file == null) continue;
                try
                {
                    Directory.CreateDirectory(dir); var tmp = Path.Combine(dir, b + ".part"); Net.Download($"https://images.launchbox-app.com/{pick.file}", tmp);
                    if (!Media.IsPictureFile(tmp)) { File.Delete(tmp); continue; }
                    foreach (var old in Pics.Files(dir, b).Where(x => !x.EndsWith(".part"))) File.Delete(old);   // the old one (another type, or a failed download)
                    File.Move(tmp, Path.Combine(dir, b + Path.GetExtension(pick.file)), true); got.Add(t);
                }
                catch { }
            }
        }
        // 3. the lists: ES-DE's now (with ES-DE open it is made at the next start: the info's file changed) and Game files'
        say?.Invoke("Updating the game lists", "جاري تحديث قوائم الألعاب");
        try { if (!EsDeOpen()) Build(null, true); } catch { }
        try { GameScan.Scan(); } catch { }
        return (got, hit == null ? null : $"{hit.Name} [{hit.Platform}]");
    }
    /// one game's pictures from LaunchBox, only from its own system (the kinds in need), into a folder of their own (<dir>/<kind><type>),
    /// looked for by these names. say(en, ar): what it is doing. Returns the kinds it got, what it was found as ("" none), and whether
    /// the database could not be had (no internet). exact: only the same name, not one that starts the same (OldCovers)
    public static (List<string> got, string found, bool failed) OneGamePictures(string sys, IEnumerable<string> names, IEnumerable<string> need, string dir, Action<string, string>? say = null, bool exact = false, int days = 7)
    {
        var got = new List<string>(); var pls = Platforms.GetValueOrDefault(sys); if (pls == null) return (got, "", false);
        try { LbIndex.Make(say, days); } catch (Exception x) { Ui.Log("pictures: LaunchBox: " + x.Message); return (got, "", true); }
        say?.Invoke("Looking for the game in the database", "جاري البحث عن اللعبة في قاعدة المعلومات");
        var index = new LbIndex.Names(sys); if ((exact ? index.Exact(names) ?? index.Also(names) : index.Find(names)) is not { } hit) return (got, "", false);
        Directory.CreateDirectory(dir); bool failed = false;
        foreach (var t in need)
        {
            var pick = (file: hit.Of(t).FirstOrDefault().File, 0);
            if (pick.file == null) continue;
            var tmp = Path.Combine(dir, t + ".part");
            try
            {
                Net.Download($"https://images.launchbox-app.com/{pick.file}", tmp);
                if (Media.IsPictureFile(tmp)) { File.Move(tmp, Path.Combine(dir, t + Path.GetExtension(pick.file).ToLowerInvariant()), true); got.Add(t); } else File.Delete(tmp);
            }
            catch (Exception x) { failed |= x is not System.Net.Http.HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Forbidden }; Ui.Log($"pictures: {pick.file}: {x.Message}"); try { File.Delete(tmp); } catch { } }
        }
        return (got, $"{hit.Name} [{hit.Platform}]", failed && got.Count == 0);
    }
    public static bool EsDeOpen() => OperatingSystem.IsWindows() ? System.Diagnostics.Process.GetProcessesByName("ES-DE").Length > 0 : Directory.GetDirectories("/proc").Any(d => { try { return File.ReadAllText(Path.Combine(d, "comm")).Trim().ToLowerInvariant().StartsWith("es-de"); } catch { return false; } });

    // ================= "مترجمة" / "معدّلة" on the cover of a game with a translated / modded copy (the originals kept in Backup/arabic-covers)
    /// Windows and Linux (the setup on Windows: arabic-copies.ps1, the same pictures and notes); the covers it made. one: only this
    /// system's game of this name (a cover that just came in: CoverFix.Swap)
    public static List<string> Labels(Action<string>? log = null, (string sys, string b)? one = null)
    {
        var made = new List<string>(); lock (CoverFix.Gate) LabelsNow(log, made, one); return made;   // (one at a time changes a game's pictures)
    }
    static void LabelsNow(Action<string>? log, List<string> made, (string sys, string b)? one)
    {
        var bkRoot = Path.Combine(Paths.Root, "Backup", "arabic-covers");
        foreach (var s in Systems())
        {
            if (one is { } o1 && o1.sys != s.Name || !Directory.Exists(s.Dir)) continue;
            var all = Directory.EnumerateFiles(s.Dir, one is { } o2 ? o2.b + "*" : "*").Where(f => s.Ext.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(f => Path.GetFileNameWithoutExtension(f)).ToHashSet();
            var copies = all.Where(b => CopyRx.IsMatch(b) && all.Contains(CopyRx.Replace(b, ""))).ToList();
            // (and a game that is a translated copy by its own name, "Game (Japan) (T-En by ...)": Regions.cs)
            foreach (var grp in copies.Concat(all.Where(b => !CopyRx.IsMatch(b) && Regions.Translated(b) != null)).GroupBy(b => CopyRx.Replace(b, "")))
            {
                var b = grp.Key; if (one is { } o3 && o3.b != b) continue;
                bool hasAR = grp.Any(x => x.EndsWith(" - AR")) || Regions.Translated(b) != null, hasMod = grp.Any(x => x.EndsWith(" - Mod"));
                var media = Path.Combine(EsData, "downloaded_media", s.Name); var cover = Path.Combine(media, "covers", b + ".png");
                var bk = Path.Combine(bkRoot, s.Name); var orig = Path.Combine(bk, "covers", b + ".png");
                if (!File.Exists(orig))   // first time: keep the original pictures
                {
                    // (the cover may be a .jpg: kept as it is under the one name all look for, .png; every reader goes by what is in the file)
                    if (Pics.Find(Path.Combine(media, "covers"), b) is not { } first) continue;
                    foreach (var k in new[] { "covers", "screenshots", "titlescreens" }) { var f = k == "covers" ? first : Path.Combine(media, k, b + ".png"); if (File.Exists(f)) { Directory.CreateDirectory(Path.Combine(bk, k)); File.Copy(f, Path.Combine(bk, k, b + ".png"), true); } }
                }
                var arCover = Pics.Find(Path.Combine(media, "covers"), b + " - AR");
                bool own = hasAR && arCover != null && !Same(arCover, orig);
                // one word, never both: "- AR" -> "مترجمة", "- Mod" -> "معدّلة" (AR first when a game has both)
                var label = hasAR ? Tr("مترجمة", "Translated") : hasMod ? Tr("معدّلة", "Modded") : "";   // (a new language makes the covers again: the label is in the stamp)
                var stamp = $"v2|{(own ? "True" : "False")}|{label}"; var stampFile = Path.Combine(bk, "state", b + ".txt");
                if (File.Exists(stampFile) && File.ReadAllText(stampFile) == stamp) continue;   // made already
                foreach (var k in new[] { "covers", "screenshots", "titlescreens" })
                {
                    var f = Path.Combine(media, k, b + ".png"); var o = Path.Combine(bk, k, b + ".png"); if (!File.Exists(o)) continue;
                    var a = k == "covers" && arCover != null ? arCover : Path.Combine(media, k, b + " - AR.png");
                    Again(() => File.Copy(own && File.Exists(a) ? a : o, f, true));
                }
                if (label != "") try { AddLabel(cover, label); } catch (Exception x) { log?.Invoke($"label {b}: {x.Message}"); continue; }   // (not noted as made: again next time)
                // the same cover beside it as another type: it is the clean original now, and the one with the word is the .png
                foreach (var f in Pics.Files(Path.Combine(media, "covers"), b).Where(f => !Path.GetExtension(f).Equals(".png", StringComparison.OrdinalIgnoreCase) && Same(f, orig))) try { File.Delete(f); } catch { }
                Directory.CreateDirectory(Path.Combine(bk, "state")); File.WriteAllText(stampFile, stamp); made.Add(cover);
                log?.Invoke($"cover: {b} ({(own ? "own Arabic cover" : "original")} + label)");
            }
        }
    }
    /// a picture written while the games window may be reading it just then (Windows refuses that): tried again for 3 seconds
    static void Again(Action write) { for (int i = 0; ; i++) try { write(); return; } catch (IOException) when (i < 30) { Thread.Sleep(100); } }
    static bool Same(string a, string b) { try { var x = new FileInfo(a); var y = new FileInfo(b); return x.Length == y.Length && File.ReadAllBytes(a).AsSpan().SequenceEqual(File.ReadAllBytes(b)); } catch { return false; } }

    static byte[]? fontBytes;
    /// a green band at the bottom of the picture with the word in our font (Arabic letters joined by HarfBuzz, like Avalonia draws them)
    static void AddLabel(string file, string text)
    {
        if (fontBytes == null) { using var ms = new MemoryStream(); Res("IBMPlexSansArabic-SemiBold.ttf").CopyTo(ms); fontBytes = ms.ToArray(); }
        using var bmp = SkiaSharp.SKBitmap.Decode(file) ?? throw new Exception("not a picture");
        using var canvas = new SkiaSharp.SKCanvas(bmp);
        int h = (int)(bmp.Height * 0.10);
        var box = new SkiaSharp.SKRect(0, bmp.Height - h, bmp.Width, bmp.Height);
        using (var fill = new SkiaSharp.SKPaint { Color = new SkiaSharp.SKColor(0, 98, 60, 235) }) canvas.DrawRect(box, fill);
        // the word's letters in order, joined (right to left)
        var pin = System.Runtime.InteropServices.GCHandle.Alloc(fontBytes, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            using var hbBlob = new HarfBuzzSharp.Blob(pin.AddrOfPinnedObject(), fontBytes.Length, HarfBuzzSharp.MemoryMode.ReadOnly);
            using var face = new HarfBuzzSharp.Face(hbBlob, 0); using var hb = new HarfBuzzSharp.Font(face);
            using var buf = new HarfBuzzSharp.Buffer(); buf.AddUtf16(text); buf.GuessSegmentProperties(); hb.Shape(buf);
            var infos = buf.GlyphInfos; var pos = buf.GlyphPositions;
            using var tf = SkiaSharp.SKTypeface.FromData(SkiaSharp.SKData.CreateCopy(fontBytes));
            float size = h * 0.55f, k = size / face.UnitsPerEm;
            using var font = new SkiaSharp.SKFont(tf, size) { Subpixel = true, Edging = SkiaSharp.SKFontEdging.Antialias };
            using var tb = new SkiaSharp.SKTextBlobBuilder();
            var run = tb.AllocatePositionedRun(font, infos.Length); var glyphs = run.GetGlyphSpan(); var points = run.GetPositionSpan();
            float x = 0;
            for (int i = 0; i < infos.Length; i++) { glyphs[i] = (ushort)infos[i].Codepoint; points[i] = new SkiaSharp.SKPoint(x + pos[i].XOffset * k, -pos[i].YOffset * k); x += pos[i].XAdvance * k; }
            using var blobText = tb.Build();
            var m = font.Metrics; float baseY = box.MidY - (m.Ascent + m.Descent) / 2;
            using var white = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.White, IsAntialias = true };
            canvas.DrawText(blobText, (bmp.Width - x) / 2, baseY, white);
        }
        finally { pin.Free(); }
        canvas.Flush();
        using var img = SkiaSharp.SKImage.FromBitmap(bmp); using var data = img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        Again(() => { using var fs = File.Create(file); data.SaveTo(fs); });
    }
}
