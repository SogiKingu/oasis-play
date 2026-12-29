// What is in a person's games folder, however they keep it (the setup's first step; Windows: installer/GameDetect.ps1, the same rules):
//   Scan(folder)  each folder inside -> which system, from
//                   1. its name (ours, ES-DE's, Redump / No-Intro's long names, common short ones; "Nintendo/SNES" containers are looked into)
//                   2. the kinds of game files in it (.sfc = SNES, .gba = GBA, .nsp = Switch...)
//                   3. inside the files that several systems share: an ISO / BIN disc says its console (Sega's discs their name, GameCube / Wii
//                      their magic number, PlayStation discs SYSTEM.CNF: BOOT2 = PS2, BOOT = PS1), a CHD its tracks (MODE2 = PS1, a DVD = PS2, GD-ROM = Dreamcast)
//                 and the games lying loose (in the folder itself, in a folder of mixed systems, or a folder that is one game), each with its system
//   Sort(...)     moves the loose games into a folder per system (inside the same games folder; their own files together: .cue with its .bin...),
//                 every move written in oasis-sorted-<date>.txt in that folder
// Nothing is changed by Scan.
using System.Text;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class GameDetect
{
    public record Folder(string Path, string Name, string? System, string How, int Games);
    public record Loose(string Name, List<string> Paths, string? System, string From);
    public record Result(List<Folder> Folders, List<Loose> Loose);

    static readonly Dictionary<string, string> Alias = new()
    {
        ["psx"] = "ps1 psx playstation playstation1 sonyplaystation psone sonypsx", ["ps2"] = "ps2 playstation2 sonyplaystation2", ["ps3"] = "ps3 playstation3 sonyplaystation3",
        ["psp"] = "psp playstationportable sonyplaystationportable sonypsp", ["switch"] = "switch nintendoswitch nsw", ["switch2"] = "switch2 nintendoswitch2 ns2", ["wiiu"] = "wiiu nintendowiiu",
        ["gc"] = "gc gamecube ngc nintendogamecube gcn", ["wii"] = "wii nintendowii", ["nes"] = "nes famicom nintendoentertainmentsystem fc",
        ["snes"] = "snes superfamicom supernintendo sfc supernintendoentertainmentsystem", ["n64"] = "n64 nintendo64", ["nds"] = "nds ds nintendods", ["n3ds"] = "3ds n3ds nintendo3ds",
        ["gb"] = "gb gameboy nintendogameboy", ["gbc"] = "gbc gameboycolor nintendogameboycolor", ["gba"] = "gba gameboyadvance nintendogameboyadvance",
        ["genesis"] = "genesis megadrive md segagenesis segamegadrive genesismegadrive", ["sega32x"] = "32x sega32x", ["segacd"] = "segacd megacd megacdjp segamegacd",
        ["saturn"] = "saturn saturnjp segasaturn", ["dreamcast"] = "dreamcast dc segadreamcast", ["mastersystem"] = "mastersystem sms segamastersystem markiii",
        ["gamegear"] = "gamegear gg segagamegear", ["msx"] = "msx msx1 msx2 microsoftmsx",
        ["atari2600"] = "atari2600 2600 vcs atarivcs a2600", ["atari7800"] = "atari7800 7800 a7800", ["pcenginecd"] = "pcenginecd tgcd tg16cd turbografxcd turbografx16cd pcecd pcengine turbografx16cdrom necpcenginecd necpcenginecdturbografxcd necturbografxcd",
        ["xbox360"] = "xbox360 x360 microsoftxbox360", ["xbox"] = "xbox microsoftxbox xboxoriginal ogxbox", ["psvita"] = "psvita vita playstationvita sonyplaystationvita sonypsvita", ["arcade"] = "arcade fbneo finalburnneo fba finalburnalpha mame",
    };
    static readonly Dictionary<string, string> ByAlias = Alias.SelectMany(kv => kv.Value.Split(' ').Select(a => (a, kv.Key))).GroupBy(x => x.a).ToDictionary(g => g.Key, g => g.First().Key);
    // extensions that belong to one system only
    static readonly Dictionary<string, string> Ext = new()
    {
        [".nes"] = "nes", [".fds"] = "nes", [".unf"] = "nes", [".unif"] = "nes", [".sfc"] = "snes", [".smc"] = "snes", [".fig"] = "snes", [".swc"] = "snes", [".n64"] = "n64", [".z64"] = "n64", [".v64"] = "n64", [".gb"] = "gb", [".gbc"] = "gbc", [".gba"] = "gba", [".nds"] = "nds",
        [".3ds"] = "n3ds", [".cci"] = "n3ds", [".cia"] = "n3ds", [".md"] = "genesis", [".gen"] = "genesis", [".smd"] = "genesis", [".32x"] = "sega32x", [".sms"] = "mastersystem", [".gg"] = "gamegear",
        [".gdi"] = "dreamcast", [".cdi"] = "dreamcast", [".rvz"] = "gc", [".gcz"] = "gc", [".wia"] = "gc", [".tgc"] = "gc", [".zso"] = "ps2", [".wbfs"] = "wii", [".nsp"] = "switch", [".xci"] = "switch", [".nsz"] = "switch", [".xcz"] = "switch",
        [".wua"] = "wiiu", [".wux"] = "wiiu", [".cso"] = "psp", [".pbp"] = "psx", [".mx1"] = "msx", [".mx2"] = "msx", [".a26"] = "atari2600", [".a78"] = "atari7800", [".xex"] = "xbox360", [".zar"] = "xbox360", [".vpk"] = "psvita", [".psvita"] = "psvita",
    };
    // a game's main file (what counts as one game); .bin counts only without a .cue beside it
    static readonly HashSet<string> Main = Ext.Keys.Concat(new[] { ".iso", ".chd", ".cue", ".m3u", ".bin", ".img", ".mdf", ".ecm", ".zip", ".7z", ".rom", ".dsk", ".cas", ".pkg" }).ToHashSet();
    // folders that are not games (a person's own extras, ours)
    static readonly Regex Skip = new(@"updat|dlc|bios|firmware|^saves?$|states|screenshot|media|images|covers|boxart|manual|video|gamelist|^backups?$|amiibo", RegexOptions.IgnoreCase);
    static readonly Regex RefRx = new(@"(?m)(?:FILE\s+""([^""]+)""|^\s*\d+\s+\d+\s+\d+\s+\d+\s+""?([^""\r\n]+?)""?\s+\d+\s*$|^([^#\r\n][^\r\n]*\.(?:chd|cue|iso|bin|gdi|cdi))\s*$)");

    static byte[]? Read(string path, long off, int len)
    {
        try { using var fs = File.OpenRead(path); if (fs.Length < off + len) return null; fs.Position = off; var b = new byte[len]; fs.ReadExactly(b); return b; } catch { return null; }
    }
    static string A(byte[]? b, int start = 0, int len = -1) => b == null ? "" : Encoding.ASCII.GetString(b, start, len < 0 ? b.Length - start : Math.Min(len, b.Length - start));

    // a disc image (.iso 2048-byte sectors, .bin / .img 2352): its console, "a/b" when it cannot tell between two, or null
    static string? Disc(string path)
    {
        if (NewConsoles.XboxDisc(path) is { } xb) return xb;
        foreach (var o in new[] { 0, 16 }) { var h = A(Read(path, o, 256)); if (h.Contains("SEGA SEGASATURN")) return "saturn"; if (Regex.IsMatch(h, "SEGADISCSYSTEM|SEGA SEGASCD|SEGA MEGA-CD")) return "segacd"; if (h.Contains("SEGA SEGAKATANA")) return "dreamcast"; }
        var m = Read(path, 0x1C, 4); if (m is [0xC2, 0x33, 0x9F, 0x3D]) return "gc";
        m = Read(path, 0x18, 4); if (m is [0x5D, 0x1C, 0x9E, 0xA3]) return "wii";
        // ISO 9660: the volume descriptor at sector 16, its root folder, and SYSTEM.CNF (PlayStation) / PSP_GAME / PS3_GAME in it
        foreach (var sz in new[] { 2048, 2352 })
        {
            int pre = sz == 2352 ? 24 : 0;   // (a raw sector: its data after a 24-byte header, PlayStation's mode 2)
            var pvd = Read(path, 16L * sz + pre, 2048);
            if (A(pvd, 1, 5) != "CD001") { if (sz != 2352) continue; pre = 16; pvd = Read(path, 16L * sz + pre, 2048); if (A(pvd, 1, 5) != "CD001") continue; }
            var sysId = A(pvd, 8, 32).Trim(); uint rootLba = BitConverter.ToUInt32(pvd!, 158), rootLen = BitConverter.ToUInt32(pvd!, 166);
            var names = new Dictionary<string, (uint lba, uint size)>(StringComparer.OrdinalIgnoreCase);
            for (int s = 0; s < Math.Min(4, (int)Math.Ceiling(rootLen / 2048.0)); s++)
            {
                var d = Read(path, ((long)rootLba + s) * sz + pre, 2048); if (d == null) break;
                for (int i = 0; i < 2048 && d[i] > 0; i += d[i]) { int nl = d[i + 32]; if (i + 33 + nl > 2048) break; names[Regex.Replace(A(d, i + 33, nl), ";1$", "")] = (BitConverter.ToUInt32(d, i + 2), BitConverter.ToUInt32(d, i + 10)); }
            }
            if (names.ContainsKey("PSP_GAME") || names.ContainsKey("UMD_DATA.BIN")) return "psp";
            if (names.ContainsKey("PS3_GAME") || names.ContainsKey("PS3_DISC.SFB")) return "ps3";
            if (names.TryGetValue("SYSTEM.CNF", out var cnf)) { var c = A(Read(path, (long)cnf.lba * sz + pre, (int)Math.Min(512, cnf.size))); if (c.Contains("BOOT2")) return "ps2"; if (c.Contains("BOOT")) return "psx"; }
            return sysId.Contains("PLAYSTATION") ? "psx/ps2" : null;
        }
        return null;
    }
    // a CHD: its tracks (in the file's first bytes): one MODE2 data track = PS1, a DVD (or a big MODE1 track) = PS2, GD-ROM = Dreamcast, data + audio = Saturn or Sega CD
    static string? Chd(string path)
    {
        var b = Read(path, 0, 124); if (A(b, 0, 8) != "MComprHD") return null;
        ulong meta = 0; for (int k = 0x30; k < 0x38; k++) meta = (meta << 8) + b![k];
        var tracks = new List<string>(); var tags = new List<string>();
        for (int i = 0; i < 100 && meta > 0; i++)
        {
            var h = Read(path, (long)meta, 16); if (h == null) break;
            tags.Add(A(h, 0, 4)); int len = (h[5] << 16) + (h[6] << 8) + h[7];
            ulong next = 0; for (int k = 8; k < 16; k++) next = (next << 8) + h[k];
            if (Regex.IsMatch(tags[^1], "^CHT|^CHCD|^CHGT")) tracks.Add(A(Read(path, (long)meta + 16, Math.Min(len, 200))));
            meta = next;
        }
        if (tags.Any(t => t.StartsWith("CHGD") || t.StartsWith("CHGT"))) return "dreamcast";
        if (tags.Contains("DVD ")) return "ps2";
        if (tracks.Count == 0) return null;
        if (tracks[0].Contains("TYPE:MODE2")) return "psx";
        var fm = Regex.Match(tracks[0], @"FRAMES:(\d+)");
        if (tracks.Count == 1 && tracks[0].Contains("TYPE:MODE1 ") && fm.Success && long.Parse(fm.Groups[1].Value) > 360000) return "ps2";
        if (tracks[0].Contains("TYPE:AUDIO") && tracks.Any(t => t.Contains("TYPE:MODE1"))) return "pcenginecd";   // (the warning to stop, then the data)
        return tracks.Any(t => t.Contains("TYPE:AUDIO")) ? "saturn/segacd" : null;
    }
    // one game file: its system ("a/b" when two are possible), from its extension, then its inside; the name can settle a/b ("(Saturn)" in it)
    public static string? File1(string f)
    {
        var x = Path.GetExtension(f).ToLowerInvariant();
        Ext.TryGetValue(x, out var s);
        if (s == null)
        {
            if (x == ".chd") s = Chd(f);
            else if (x is ".iso" or ".bin" or ".img" or ".mdf") s = Disc(f);
            else if (x is ".zip" or ".7z") s = Arcade.Is(f) ? "arcade" : NewConsoles.IsVita(f) ? "psvita" : null;
            else if (x == ".pkg") s = NewConsoles.IsVita(f) ? "psvita" : null;   // (a PS3 one is an update or a PSN game: Content.cs)
            else if (x is ".cue" or ".m3u")
            {
                string t = ""; try { t = string.Join("\n", File.ReadLines(f).Take(20)); } catch { }
                var r = x == ".cue" ? Regex.Match(t, @"FILE\s+""([^""]+)""").Groups[1].Value : t.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l != "" && !l.StartsWith("#")) ?? "";
                if (x == ".cue" && Regex.Matches(t, @"TRACK\s+\d+\s+(\S+)") is { Count: > 1 } tk && tk[0].Groups[1].Value == "AUDIO" && tk.Any(k => k.Groups[1].Value.StartsWith("MODE1"))) return "pcenginecd";
                var p = r == "" ? "" : Path.Combine(Path.GetDirectoryName(f)!, r);
                if (p != "" && File.Exists(p)) s = File1(p);
            }
        }
        if (s != null && s.Contains('/')) foreach (var k in s.Split('/')) if (Regex.IsMatch(Path.GetFileName(f), @"\((" + string.Join("|", Alias[k].Split(' ')) + @")\)", RegexOptions.IgnoreCase)) return k;
        return s;
    }
    /// a type of file only one console has (".nes")
    public static bool OneSystem(string ext) => Ext.ContainsKey(ext.ToLowerInvariant());
    static string Key(string name) => Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]", "");
    public static string? ByName(string name)
    {
        var k = Key(name); if (ByAlias.TryGetValue(k, out var s)) return s;
        foreach (var a in ByAlias.Keys.OrderByDescending(a => a.Length)) if (a.Length >= 5 && k.Contains(a)) return ByAlias[a];   // "Sony - PlayStation 2 (Redump)"
        return null;
    }
    static IEnumerable<string> Refs(string f)
    {
        string t = ""; try { t = File.ReadAllText(f); } catch { }
        foreach (Match m in RefRx.Matches(t)) { var n = new[] { m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value }.FirstOrDefault(v => v != ""); if (n != null) yield return Path.Combine(Path.GetDirectoryName(f)!, n.Trim()); }
    }
    // the main files of a folder's games (a .cue's .bin, a .gdi's tracks, a .m3u's discs are part of it, not games of their own)
    static List<string> Games(List<string> files)
    {
        var inside = files.Where(f => Path.GetExtension(f).ToLowerInvariant() is ".cue" or ".gdi" or ".m3u").SelectMany(Refs).Select(p => p.ToLowerInvariant()).ToHashSet();
        return files.Where(f => Main.Contains(Path.GetExtension(f).ToLowerInvariant()) && !inside.Contains(f.ToLowerInvariant())
            && !(Path.GetExtension(f).ToLowerInvariant() == ".bin" && File.Exists(Path.ChangeExtension(f, ".cue")))).ToList();
    }
    // a folder that is one PS3 / Wii U game (PS3_GAME, or code/*.rpx)
    static string? GameDir(string d)
    {
        if (Directory.Exists(Path.Combine(d, "PS3_GAME")) || File.Exists(Path.Combine(d, "USRDIR", "EBOOT.BIN"))) return "ps3";
        try { if (Directory.Exists(Path.Combine(d, "code")) && Directory.EnumerateFiles(Path.Combine(d, "code"), "*.rpx").Any()) return "wiiu"; } catch { }
        return null;
    }
    static List<string> Files(string d, int depth, int max)
    {
        try { return Directory.EnumerateFiles(d, "*", new EnumerationOptions { RecurseSubdirectories = depth > 0, MaxRecursionDepth = depth, IgnoreInaccessible = true }).Take(max).ToList(); } catch { return new(); }
    }
    static List<string> Dirs(string d) { try { return Directory.GetDirectories(d).OrderBy(x => x).ToList(); } catch { return new(); } }
    // a loose game's own files: the main one, what a .cue / .gdi / .m3u names, and files with the same name (.sbi, .sub, .ccd...)
    static List<string> Companions(string g, List<string> all)
    {
        var set = new List<string> { g };
        if (Path.GetExtension(g).ToLowerInvariant() is ".cue" or ".gdi" or ".m3u") set.AddRange(Refs(g).Where(File.Exists));
        var stem = Path.GetFileNameWithoutExtension(g);
        set.AddRange(all.Where(f => Path.GetDirectoryName(f) == Path.GetDirectoryName(g) && Path.GetFileNameWithoutExtension(f) == stem));
        return set.Distinct().ToList();
    }

    public static Result Scan(string dir, int maxFiles = 20000)
    {
        var folders = new List<Folder>(); var loose = new List<Loose>(); int sniffed = 0;
        if (!Directory.Exists(dir)) return new(folders, loose);
        dir = Path.GetFullPath(dir).TrimEnd('/');
        void AddLoose(List<string> paths, string main, string? sys, string from) => loose.Add(new(Path.GetFileNameWithoutExtension(main), paths, sys, from));
        string? Sniff(string g) => sniffed++ < 400 ? File1(g) : Ext.GetValueOrDefault(Path.GetExtension(g).ToLowerInvariant());
        // files directly in the games folder: loose games
        var top = Files(dir, 0, maxFiles);
        foreach (var g in Games(top)) AddLoose(Companions(g, top), g, Sniff(g), dir);
        var queue = new Queue<(string d, int depth)>(Dirs(dir).Select(d => (d, 0)));
        while (queue.Count > 0)
        {
            var (d, depth) = queue.Dequeue(); var rel = d[(dir.Length + 1)..]; var name = Path.GetFileName(d);
            if (Skip.IsMatch(name)) { folders.Add(new(d, rel, null, "skip", 0)); continue; }
            var gd = GameDir(d); if (gd != null) { AddLoose(new() { d }, d, gd, dir); continue; }   // one PS3 / Wii U game lying loose
            var byName = ByName(name);
            // a container ("Nintendo" with SNES, N64... in it): look inside instead
            if (byName == null && depth < 2 && Dirs(d).Any(c => ByName(Path.GetFileName(c)) != null))
            {
                foreach (var c in Dirs(d)) queue.Enqueue((c, depth + 1));
                var direct = Files(d, 0, maxFiles); foreach (var g in Games(direct)) AddLoose(Companions(g, direct), g, Sniff(g), d);
                continue;
            }
            var files = Files(d, 3, maxFiles); var games = Games(files); var subGames = Dirs(d).Where(c => GameDir(c) != null).ToList();
            int count = games.Count + subGames.Count;
            if (byName != null) { folders.Add(new(d, rel, byName, "name", count)); continue; }
            if (count == 0) { folders.Add(new(d, rel, null, "empty", 0)); continue; }
            // one game in a folder of its own (a .cue with its .bin, a .m3u with its discs): a loose game
            if (count == 1 && subGames.Count == 0) { AddLoose(new() { d }, games[0], File1(games[0]), dir); continue; }
            // what its games are: unique extensions first, then the inside of up to 12 discs; a disc that could be one of two counts for both
            var vote = new Dictionary<string, int>(); int n = 0;
            foreach (var g in games) { var s = Ext.GetValueOrDefault(Path.GetExtension(g).ToLowerInvariant()); if (s == null && n < 12 && sniffed < 400) { s = File1(g); n++; sniffed++; } if (s != null) vote[s] = vote.GetValueOrDefault(s) + 1; }
            foreach (var sg in subGames) { var s = GameDir(sg)!; vote[s] = vote.GetValueOrDefault(s) + 1; }
            var score = new Dictionary<string, int>(); foreach (var (k, v) in vote) foreach (var s1 in k.Split('/')) score[s1] = score.GetValueOrDefault(s1) + v;
            int sure = vote.Values.Sum(); var best = score.OrderByDescending(x => x.Value).FirstOrDefault();
            if (best.Key != null && best.Value >= Math.Ceiling(sure * 0.8) && best.Value >= Math.Ceiling(count * 0.6)) { folders.Add(new(d, rel, best.Key, "files", count)); continue; }
            // many systems mixed in one folder: its games are loose (each sorted by itself)
            folders.Add(new(d, rel, null, "mixed", count));
            foreach (var g in games) AddLoose(Companions(g, files), g, File1(g), d);
        }
        return new(folders, loose);
    }

    // the loose games into a folder per system: into = system id -> folder; written to <games folder>/oasis-sorted-<date>.txt ("from" -> "to")
    public static (int moved, string log) Sort(string dir, List<Loose> loose, Dictionary<string, string> into)
    {
        var log = Path.Combine(dir, $"oasis-sorted-{DateTime.Now:yyyyMMdd-HHmmss}.txt"); int moved = 0;
        foreach (var g in loose)
        {
            if (g.System == null || g.System.Contains('/') || !into.TryGetValue(g.System, out var to)) continue;
            Directory.CreateDirectory(to);
            foreach (var p in g.Paths)
            {
                var dst = Path.Combine(to, Path.GetFileName(p.TrimEnd('/'))); if (File.Exists(dst) || Directory.Exists(dst)) continue;
                try { if (Directory.Exists(p)) Directory.Move(p, dst); else File.Move(p, dst); File.AppendAllText(log, $"{p} -> {dst}\n"); } catch { }
            }
            moved++;
        }
        return (moved, log);
    }
}
