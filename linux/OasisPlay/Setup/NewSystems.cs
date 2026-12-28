// Games of a system that was not chosen (Tools/installed.json): the lists are made only for the chosen ones, so a game put in the folder of
// another system Oasis Play supports was not shown and nothing said why (the owner, 0.33.0: an Atari 2600 and an arcade game). Found here,
// said once in a notice of the games screen (LibraryJobs.cs), and Settings > Systems opens with them picked: Save adds them.
using System.Text.Json.Nodes;

namespace OasisPlay.Setup;

public static class NewSystems
{
    public sealed record Found(string Id, string Name, int Games);
    static readonly HashSet<string> NotGames = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".html", ".url", ".ini", ".db", ".xml", ".json", ".jpg", ".png", ".webp", ".sav", ".srm", ".state", ".cfg", ".log", ".ps1", ".sh", ".bat", ".lnk", ".part", ".crdownload" };

    /// how many games a system's folder has (a game's own folder is one), 0 when there is none
    static int Count(string id, string dir)
    {
        try
        {
            return !Directory.Exists(dir) ? 0 : new DirectoryInfo(dir).EnumerateFileSystemInfos().Count(x => !x.Name.StartsWith('.') && !x.Attributes.HasFlag(FileAttributes.Hidden)
                && (x is DirectoryInfo d ? d.EnumerateFiles("*", SearchOption.AllDirectories).Any(f => Game(id, f.FullName)) : Game(id, x.FullName)));
        }
        catch (Exception e) { Ui.Log($"new systems: {id}: {e.Message}"); return 0; }
    }
    static bool Game(string id, string f) => Path.GetExtension(f) is { Length: > 1 } x && !NotGames.Contains(x) && !(id == Arcade.System && (Arcade.IsSystem(f) || x.ToLowerInvariant() is not (".zip" or ".7z")));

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
