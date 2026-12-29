// LaunchBox's game database (GameList.LaunchBoxXml: one file of half a gigabyte, read whole for every question) as small lists, one a system's
// platform, made once for each download of it: every game's names (its other names too) and its pictures with their check sums. What asks it:
// the check of the covers (CoverCheck.cs), the search by a written name («الغلاف غلط؟»), and whose video a video is (VideoImport.cs).
//   ~/.cache/oasis-play/launchbox/index/<platform>.tsv   G id name|other name|...   P kind rank region (as written there) check-sum file (of the G before it)
//   ~/.cache/oasis-play/launchbox/index/made-from.txt    the database they were made from (its size and date) and this form's number
using System.Globalization;

namespace OasisPlay.Setup;

public static class LbIndex
{
    public readonly record struct Pic(string Kind, int Rank, string Where, uint Crc, string File)
    {
        public string Url => "https://images.launchbox-app.com/" + File;
        /// none written before America's and the world's, those before the others
        public int Region => Where == "" ? 3 : Where.Contains("North America") || Where.Contains("United States") || Where.Contains("World") ? 2 : 1;
    }
    public sealed class Game
    {
        public string Id = "", Name = "", Platform = ""; public List<string> Names = new(); public List<Pic> Pics = new();
        /// its pictures of a kind, the best first (the box's front before a fan's, America's and the world's before the others)
        public IEnumerable<Pic> Of(string kind) => Pics.Where(p => p.Kind == kind).OrderBy(p => p.Rank).ThenByDescending(p => p.Region);
    }
    const string Form = "2";
    static string Dir => Path.Combine(Paths.Cache, "launchbox", "index");
    static readonly object gate = new(); static readonly Dictionary<string, List<Game>> held = new(); static string heldStamp = "";
    static string FileOf(string platform) => Path.Combine(Dir, string.Concat(platform.Select(c => char.IsLetterOrDigit(c) ? c : '_')) + ".tsv");
    static readonly Dictionary<string, (string kind, int rank)> Types = new()
    {
        ["Box - Front"] = ("covers", 0), ["Box - Front - Reconstructed"] = ("covers", 1), ["Fanart - Box - Front"] = ("covers", 2),
        ["Screenshot - Gameplay"] = ("screenshots", 0), ["Screenshot"] = ("screenshots", 1), ["Screenshot - Game Title"] = ("titlescreens", 0), ["Screenshot - Game Select"] = ("titlescreens", 1),
    };
    static string Stamp(string xml) { var i = new FileInfo(xml); return $"{Form} {i.Length} {i.LastWriteTimeUtc.Ticks}"; }
    static string Made { get { try { return File.ReadAllText(Path.Combine(Dir, "made-from.txt")).Trim(); } catch { return ""; } } }
    /// the lists are there (perhaps from last month): asked without any download
    public static bool Ready => Made.StartsWith(Form + " ");

    /// a list for every platform there is now: a new version with new systems finds them made without theirs (0.34.0: Xbox 360 games had no cover)
    static bool Whole => GameList.Platforms.Values.SelectMany(x => x).Distinct().All(p => File.Exists(FileOf(p)));

    /// the lists made (the database is downloaded first when it is a week old); say(en, ar): what it is doing. Throws without internet when there is nothing at all
    /// days: lists made not longer ago than this are good enough (the covers looked for by themselves: no big download for one new game)
    public static void Make(Action<string, string>? say = null, int days = 7)
    {
        lock (gate)
        {
            if (days > 7 && Ready && Whole && (DateTime.Now - File.GetLastWriteTime(Path.Combine(Dir, "made-from.txt"))).TotalDays < days) return;
            string xml;
            try { xml = GameList.LaunchBoxXml(_ => say?.Invoke("Downloading the game database (once a week, a few minutes)", "جاري تنزيل قاعدة معلومات الألعاب (مرة في الأسبوع، كم دقيقة)"), days); }
            catch (Exception x) when (Ready) { Ui.Log("game database: " + x.Message + "; the lists from before are used"); return; }
            var stamp = Stamp(xml); if (Made == stamp && Whole) return;
            say?.Invoke("Preparing the game database", "جاري تجهيز قاعدة معلومات الألعاب");
            var clock = System.Diagnostics.Stopwatch.StartNew(); var by = GameList.Platforms.Values.SelectMany(x => x).Distinct().ToDictionary(p => p, _ => new List<Game>()); var ids = new Dictionary<string, Game>();
            foreach (var (kind, f) in GameList.Records(xml, k => k is "Game" or "GameAlternateName" or "GameImage"))
            {
                if (!f.TryGetValue("DatabaseID", out var id)) continue;
                if (kind == "Game")
                {
                    if (f.GetValueOrDefault("Platform") is not { } pl || !by.TryGetValue(pl, out var l) || f.GetValueOrDefault("Name") is not { Length: > 0 } n) continue;
                    var g = new Game { Id = id, Name = n, Platform = pl }; g.Names.Add(n); l.Add(g); ids[id] = g;
                }
                else if (!ids.TryGetValue(id, out var g)) { }
                else if (kind == "GameAlternateName") { if (f.GetValueOrDefault("AlternateName") is { Length: > 0 } a && !g.Names.Contains(a)) g.Names.Add(a); }
                else if (Types.TryGetValue(f.GetValueOrDefault("Type") ?? "", out var t) && f.GetValueOrDefault("FileName") is { Length: > 0 } file)
                {
                    var r = f.GetValueOrDefault("Region") ?? ""; uint.TryParse(f.GetValueOrDefault("CRC32"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var crc);
                    g.Pics.Add(new(t.kind, t.rank, r, crc, file));
                }
            }
            Directory.CreateDirectory(Dir); try { File.Delete(Path.Combine(Dir, "made-from.txt")); } catch { }
            static string One(string s) => s.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ').Replace('|', '/');
            foreach (var (pl, l) in by)
            {
                using var w = new StreamWriter(FileOf(pl) + ".part");
                foreach (var g in l)
                {
                    w.Write($"G\t{g.Id}\t{string.Join('|', g.Names.Select(One))}\n");
                    foreach (var p in g.Pics) w.Write($"P\t{p.Kind}\t{p.Rank}\t{One(p.Where)}\t{p.Crc}\t{One(p.File)}\n");
                }
                w.Close(); File.Move(FileOf(pl) + ".part", FileOf(pl), true);
            }
            File.WriteAllText(Path.Combine(Dir, "made-from.txt"), stamp); held.Clear();
            Ui.Log($"game database: {ids.Count} games in {by.Count} lists, {clock.Elapsed.TotalSeconds:0} s");
        }
    }
    /// the games of this system in it (its own platforms only, the first one's first); Make before
    public static List<Game> Of(string sys)
    {
        lock (gate)
        {
            var made = Made; if (made != heldStamp) { held.Clear(); heldStamp = made; }
            if (held.TryGetValue(sys, out var have)) return have;
            var l = new List<Game>();
            foreach (var pl in GameList.Platforms.GetValueOrDefault(sys) ?? Array.Empty<string>())
            {
                if (!File.Exists(FileOf(pl))) continue; Game? g = null;
                foreach (var line in File.ReadLines(FileOf(pl)))
                {
                    var a = line.Split('\t');
                    if (a[0] == "G" && a.Length == 3) { g = new Game { Id = a[1], Platform = pl, Names = a[2].Split('|').ToList() }; g.Name = g.Names[0]; l.Add(g); }
                    else if (a[0] == "P" && a.Length == 6 && g != null) g.Pics.Add(new(a[1], int.Parse(a[2]), a[3], uint.Parse(a[4]), a[5]));
                }
            }
            return held[sys] = l;
        }
    }
    /// out of memory again (the check is over)
    public static void Drop() { lock (gate) held.Clear(); }

    /// a system's games by name: the very name (or another name of it) first; close: one that is written a little differently (Media.Close, Media.Tail)
    public sealed class Names
    {
        readonly Dictionary<string, Game> by = new(); readonly List<(string name, string key)> all = new();
        public Names(string sys)
        {
            foreach (var g in Of(sys)) foreach (var n in g.Names) if (GameList.Norm(n) is { Length: > 0 } k) { by.TryAdd(k, g); all.Add((n, k)); }
        }
        public Game? Exact(IEnumerable<string?> names) => names.Select(n => by.GetValueOrDefault(GameList.Norm(n))).FirstOrDefault(g => g != null);
        /// the same name written another way (Media.Also)
        public Game? Also(IEnumerable<string?> names) => names.Select(n => Media.Also(GameList.Norm(n))).Where(a => a != null).Select(a => by.GetValueOrDefault(a!)).FirstOrDefault(g => g != null);
        public Game? Find(IEnumerable<string?> names)
        {
            if (Exact(names) is { } g) return g;
            var keys = names.Select(GameList.Norm).Where(k => k != "").Distinct().ToList();
            return (Media.Close(keys, by.Keys) ?? Media.Tail(keys, all, GameList.Norm)) is { } c ? by[c] : null;
        }
    }
}
