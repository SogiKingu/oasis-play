// Games of a system that was not chosen (Tools/installed.json): the lists are made only for the chosen ones, so a game put in the folder of
// another system Oasis Play supports was not shown and nothing said why (the owner, 0.33.0: an Atari 2600 and an arcade game). Found here,
// said once in a notice of the games screen (LibraryJobs.cs), and Settings > Systems opens with them picked: Save adds them.
using System.Text.Json.Nodes;

namespace OasisPlay.Setup;

public static class NewSystems
{
    public sealed record Found(string Id, string Name, int Games);
    /// the files each system's list takes: the same as build-esde.ps1 (Windows) and es_systems.xml (Linux); .game is made by the lists themselves
    static readonly Dictionary<string, string> Ext = new()
    {
        ["psx"] = ".m3u .chd .cue .pbp .ccd .mds .ecm .bin .img .iso", ["ps2"] = ".iso .chd .cso .zso .gz .m3u .bin .img .mdf", ["ps3"] = ".game .iso", ["psp"] = ".iso .cso .chd .pbp", ["switch"] = ".nsp .xci .nsz",
        ["switch2"] = ".nup .nx .nsp .xci", ["wiiu"] = ".game .wua .wud .wux", ["wii"] = ".iso .rvz .wbfs .ciso .gcz .wia .wad", ["gc"] = ".m3u .iso .rvz .gcm .ciso .gcz .wia .tgc",
        ["n64"] = ".z64 .n64 .v64", ["n3ds"] = ".3ds .cci .cxi .3dsx .zcci .zcxi .z3dsx", ["nds"] = ".nds", ["snes"] = ".smc .sfc .fig .swc", ["nes"] = ".nes .fds .unf .unif",
        ["dreamcast"] = ".m3u .cdi .gdi .chd .cue", ["saturn"] = ".m3u .chd .cue .ccd", ["genesis"] = ".md .gen .smd .bin", ["segacd"] = ".m3u .cue .chd .iso", ["sega32x"] = ".32x .bin",
        ["msx"] = ".rom .dsk .cas .mx1 .mx2", ["gb"] = ".gb .gbc", ["gbc"] = ".gbc .gb", ["gba"] = ".gba", ["mastersystem"] = ".sms", ["gamegear"] = ".gg",
        ["atari2600"] = ".a26 .bin", ["atari7800"] = ".a78 .bin", ["pcenginecd"] = ".m3u .chd .cue .ccd", ["xbox"] = ".iso", ["xbox360"] = ".iso .xex .zar", ["psvita"] = ".vpk .zip .7z .pkg .psvita", ["arcade"] = ".zip .7z",
    };
    static readonly EnumerationOptions Deep = new() { RecurseSubdirectories = true, IgnoreInaccessible = true }, Here = new() { IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive };

    /// how many games of a system's folder its list would show, 0 when there is none
    static int Count(string id, string dir)
    {
        try
        {
            if (!Directory.Exists(dir) || !Ext.TryGetValue(id, out var takes)) return 0;
            var ext = takes.Split(' ').Where(x => x != ".game").ToHashSet();
            var files = Directory.EnumerateFiles(dir, "*", Deep).Where(f => ext.Contains(Path.GetExtension(f).ToLowerInvariant()) && !(id == Arcade.System && Arcade.IsSystem(f))).ToList();
            // (a game's discs in an .m3u, and a Sega CD's files beside its .cue: one game)
            var parts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in files.Where(f => Is(f, ".m3u"))) foreach (var l in File.ReadAllLines(m).Select(l => l.Trim()).Where(l => l != "")) parts.Add(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(m)!, l.Replace('\\', '/'))));
            foreach (var p in GameList.DiscParts(files)) parts.Add(Path.GetFullPath(p));
            var cues = id == "segacd" ? files.Where(f => Is(f, ".cue")).Select(Path.GetDirectoryName).ToHashSet() : new();
            int n = files.Count(f => !parts.Contains(Path.GetFullPath(f)) && (Is(f, ".cue") || Is(f, ".m3u") || !cues.Contains(Path.GetDirectoryName(f))));
            // (PS3 and Wii U games that are folders, as the lists find them)
            if (id == "ps3") n += Dirs(dir).Sum(d => Ps3(d) ? 1 : Dirs(d).Count(Ps3));
            if (id == "wiiu") n += Dirs(dir).Count(d => Sub(d, "code") is { } c && Directory.EnumerateFiles(c, "*.rpx", Here).Any());
            return n;
        }
        catch (Exception e) { Ui.Log($"new systems: {id}: {e.Message}"); return 0; }
    }
    static bool Is(string f, string ext) => f.EndsWith(ext, StringComparison.OrdinalIgnoreCase);
    static IEnumerable<string> Dirs(string d) => Directory.EnumerateDirectories(d, "*", Here);
    static string? Sub(string? d, string name) => d == null ? null : Directory.EnumerateDirectories(d, name, Here).FirstOrDefault();
    static bool Ps3(string d) => (Sub(Sub(d, "PS3_GAME"), "USRDIR") ?? Sub(d, "USRDIR")) is { } u && Directory.EnumerateFiles(u, "EBOOT.BIN", Here).Any();

    /// Windows: every game file of the chosen systems, and the game folders of PS3 (RPCS3's installed ones too) and Wii U, in one text: what the
    /// lists were made from (GameList.WinBuild). The .game files are the lists' own
    internal static string Files()
    {
        var b = new System.Text.StringBuilder("1\n"); HashSet<string>? on = null; var seen = new HashSet<string>();
        try { on = (JsonNode.Parse(File.ReadAllText(Path.Combine(Paths.Root, "Tools", "installed.json")))?["systems"] as JsonArray)?.Select(x => (string)x!).ToHashSet(); } catch { }   // (no file: every system)
        foreach (var s in JsonNode.Parse(Installer.AssetText("catalog.json"))!["emulators"]!.AsArray().SelectMany(e => e!["systems"]!.AsArray()))
        {
            string id = (string)s!["id"]!, dir = Path.Combine(Paths.Games, (string)s["folder"]!); if (on is { Count: > 0 } && !on.Contains(id) || !seen.Add(id) || !Ext.TryGetValue(id, out var takes) || !Directory.Exists(dir)) continue;
            var ext = takes.Split(' ').Where(x => x != ".game").ToHashSet(); b.Append(id).Append('\n');
            foreach (var f in Directory.EnumerateFiles(dir, "*", Deep).Where(f => ext.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f, StringComparer.Ordinal)) b.Append(Path.GetRelativePath(dir, f)).Append('\n');
            var tops = id switch { "ps3" => Dirs(dir).SelectMany(d => Dirs(d).Prepend(d)).Concat(Directory.Exists(Hdd) ? Dirs(Hdd) : Array.Empty<string>()), "wiiu" => Dirs(dir), _ => Array.Empty<string>() };
            foreach (var d in tops.OrderBy(d => d, StringComparer.Ordinal)) b.Append(d).Append('\n');
        }
        return b.ToString();
    }
    static string Hdd => Path.Combine(Paths.Root, "Emulators", "RPCS3", "dev_hdd0", "game");

    /// the systems with games in their folder that were not chosen; none when no choice was ever kept (then every system is shown)
    public static List<Found> Find()
    {
        var r = new List<Found>();
        try
        {
            var f = Path.Combine(Paths.Root, "Tools", "installed.json"); if (!File.Exists(f)) return r;
            var on = (JsonNode.Parse(File.ReadAllText(f))?["systems"] as JsonArray)?.Select(x => (string)x!).ToHashSet(); if (on == null || on.Count == 0) return r;
            foreach (var s in JsonNode.Parse(Installer.AssetText("catalog.json"))!["emulators"]!.AsArray().SelectMany(e => e!["systems"]!.AsArray()))
            {
                string id = (string)s!["id"]!; if (on.Contains(id) || r.Any(x => x.Id == id)) continue;
                if (Count(id, Path.Combine(Paths.Games, (string)s["folder"]!)) is > 0 and var n) r.Add(new(id, (string)s["name"]!, n));
            }
        }
        catch (Exception e) { Ui.Log("new systems: " + e.Message); }
        return r;
    }

    // ---------------- said at most three times on its own for the same games (more games in the folder: again); «دوّر على ألعاب جديدة» always says it
    static string ToldFile => Path.Combine(GameSetting.TestStore ?? Paths.UserState, "new-systems.txt");
    /// the ones to say now, counted as said
    public static List<Found> ToTell(List<Found> all)
    {
        var told = new Dictionary<string, (int games, int times)>();
        try { foreach (var l in File.ReadAllLines(ToldFile)) if (l.Split('|') is [var id, var g, var t] && int.TryParse(g, out var gn) && int.TryParse(t, out var tn)) told[id] = (gn, tn); } catch { }
        var say = all.Where(x => !told.TryGetValue(x.Id, out var t) || x.Games > t.games || t.times < 3).ToList(); if (say.Count == 0) return say;
        foreach (var x in say) told[x.Id] = (x.Games, told.TryGetValue(x.Id, out var t) && x.Games <= t.games ? t.times + 1 : 1);
        try { Directory.CreateDirectory(Path.GetDirectoryName(ToldFile)!); File.WriteAllLines(ToldFile, told.Select(k => $"{k.Key}|{k.Value.games}|{k.Value.times}")); } catch (Exception e) { Ui.Log("new systems: " + e.Message); }
        return say;
    }
    /// "Atari 2600 و Arcade" / "Atari 2600 and Arcade" (more than three: the first two and how many more)
    public static string Names(List<Found> l) => l.Count > 3 ? Lang.Tr($"{l[0].Name} و {l[1].Name} و {l.Count - 2} غيرها", $"{l[0].Name}, {l[1].Name} and {l.Count - 2} more")
        : string.Join(Lang.Tr(" و ", l.Count == 3 ? ", " : " and "), l.Select(x => x.Name));
}
