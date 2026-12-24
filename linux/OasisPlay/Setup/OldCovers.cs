// Once after the update to 0.31.1: the wrong covers left from before 0.27.3. Until then a game not found by its own name took the picture
// of any game whose name its own starts with ("Resident Evil 0" had the cover of "Resident Evil"), and a picture that is there is never
// looked at again. Here, behind the games (Library/LibraryJobs.cs), Windows and Linux the same:
//   1. the old rule and today's are asked for every game with a picture; the same answer: nothing to do
//   2. another answer: the file on the disk must be, byte for byte, the picture the old rule took. Any other picture is the person's (or
//      came another way) and stays. A game whose name the person wrote is not looked at
//   3. the right one is fetched first, then the wrong one goes to Backup/replaced-pictures (CoverFix.Swap). A right one already beside it
//      in another type: only the wrong one goes
//   4. no right one found: the wrong one goes (the game shows its name) only when the numbers say it is another game ("Home Alone" on
//      "Home Alone 2"); else it stays: a subtitle the library does not have may well be the same game
// No internet, or a list that could not be read: that system is looked at again next time. Tools/covers-checked.json: the systems done.
using System.Text.Json.Nodes;

namespace OasisPlay.Setup;

public static class OldCovers
{
    static string DoneFile => Path.Combine(Paths.Root, "Tools", "covers-checked.json");
    static readonly string[] Kinds = { "covers", "screenshots", "titlescreens" };
    const int MaxDatabase = 6;   // games looked for in LaunchBox's database in one start (it is read whole for each)

    static HashSet<string> Done() { try { return JsonNode.Parse(File.ReadAllText(DoneFile))!["systems"]!.AsArray().Select(x => (string)x!).ToHashSet(); } catch { return new(); } }
    static void Save(HashSet<string> done)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DoneFile)!);
        File.WriteAllText(DoneFile, new JsonObject { ["systems"] = new JsonArray(done.OrderBy(x => x).Select(x => (JsonNode)x!).ToArray()) }.ToJsonString());
    }

    /// what the rule before 0.27.3 took for a name that is not in the library: the shortest name that starts with ours, or that ours starts
    /// with (all of that length: which one came first is not known); none when the name itself is there
    public static List<string> Old(string key, ICollection<string> names)
    {
        if (key.Length < 6 || names.Contains(key)) return new();
        var l = names.Where(x => x.StartsWith(key, StringComparison.Ordinal) || (x.Length >= 8 && key.StartsWith(x, StringComparison.Ordinal))).ToList();
        if (l.Count == 0) return l;
        int min = l.Min(x => x.Length); return l.Where(x => x.Length == min).ToList();
    }
    /// ours goes on with a number after the other's name: another game of the series, not the same one with a subtitle
    static bool OtherNumber(string key, string old) =>
        key.Length > old.Length && key.StartsWith(old, StringComparison.Ordinal) ? char.IsDigit(key[old.Length]) || key[old.Length..] == "zero" :
        old.Length > key.Length && char.IsDigit(key[^1]) && char.IsDigit(old[key.Length]);

    /// the check; wait: called before each game (it returns when no game is being played, false: stop now); dry: only says what it would do.
    /// Returns how many covers were put right or taken away
    public static int Run(Action<string> log, Func<bool>? wait = null, bool dry = false)
    {
        var done = dry ? new HashSet<string>() : Done(); int fixedNow = 0, database = 0;
        var tmp = Path.Combine(Path.GetTempPath(), "oasis-oldcovers-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            foreach (var (sys, games) in Media.WithCovers().Where(s => !done.Contains(s.sys)).ToList())
            {
                if (wait?.Invoke() == false) return fixedNow;
                var (index, failed) = Media.Library(sys);
                if (failed) { log($"old covers: {sys}: its list could not be read, again next time"); continue; }
                var own = Media.OwnNames(); var list = CoverFix.ListNames(sys); bool all = true; int looked = 0;
                foreach (var file in games)
                {
                    if (own.ContainsKey($"{sys}|{file}")) continue;   // (the person's own name for it)
                    var b = Path.GetFileNameWithoutExtension(file); var name = list.GetValueOrDefault(file);
                    var keys = new[] { Media.Norm(Media.Base(file)), Media.Norm(name ?? "") }.Where(k => k != "").Distinct().ToList();
                    // the names the old rule looked for: the list's (Windows) and the file's with its inner type (".nkit"); one of them there as it is: right then too
                    var oldKeys = new[] { Media.Norm(name ?? ""), Media.Norm(b) }.Where(k => k != "").Distinct().ToList();
                    if (oldKeys.Any(index.ContainsKey)) continue;
                    var now = Media.PickAll(index, keys);
                    var wrong = oldKeys.SelectMany(k => Old(k, index.Keys).Select(o => (k, o))).Where(x => now.Count == 0 || Media.Norm(now[0].name) != x.o).ToList();
                    if (wrong.Count == 0) continue;
                    if (wait?.Invoke() == false) return fixedNow;
                    looked++;
                    try
                    {
                        var r = One(sys, file, b, name, now, wrong, index, Path.Combine(tmp, Guid.NewGuid().ToString("N")[..8]), ref database, log, dry);
                        if (r == null) all = false; else if (r == true) fixedNow++;
                    }
                    catch (NoAnswer) { log($"old covers: {sys}: the internet did not answer, the rest next time"); return fixedNow; }
                    catch (Exception x) { all = false; log($"old covers: {sys}/{file}: {x.Message}"); }
                }
                log($"old covers: {sys}: {games.Count} games with a cover, {looked} looked at{(all ? "" : ", not all of them could be: again next time")}");
                if (all && !dry) { done.Add(sys); Save(done); }
            }
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        return fixedNow;
    }

    /// no answer from the internet: the whole check stops there (each picture is asked for again and again before that is said)
    class NoAnswer : Exception { }
    static bool Fetch((string repo, string name) p, string kind, string dest) => Media.Get(p, kind, dest) ?? throw new NoAnswer();
    /// one game: true put right (or taken away), false left as it is, null could not be looked at now
    static bool? One(string sys, string file, string b, string? name, List<(string repo, string name)> now, List<(string k, string o)> wrong,
        Dictionary<string, List<(string repo, string name)>> index, string tmp, ref int database, Action<string> log, bool dry)
    {
        Directory.CreateDirectory(tmp);
        // is the picture here the wrong game's? (its versions, the one the old rule took first)
        (string repo, string name)? was = null; string? wasKey = null, game = null; var bad = new Dictionary<string, List<string>>();
        foreach (var (k, o) in wrong)
        {
            foreach (var p in Media.Best(index[o]).Take(4))
            {
                var pic = Path.Combine(tmp, "was.png");
                if (!Fetch(p, "covers", pic)) continue;   // (false: a name with no picture behind it any more)
                var hit = CoverFix.Same(sys, "covers", b, pic); File.Delete(pic);
                if (hit.Count == 0) continue;
                was = p; wasKey = o; game = k; bad["covers"] = hit; break;
            }
            if (was != null) break;
        }
        if (was is not { } w) return false;   // (a picture of its own: the person's, or from elsewhere)
        foreach (var kind in Kinds.Skip(1))
        {
            var pic = Path.Combine(tmp, "was.png"); if (!Fetch(w, kind, pic)) continue;   // (not every game has one)
            var hit = CoverFix.Same(sys, kind, b, pic); File.Delete(pic); if (hit.Count > 0) bad[kind] = hit;
        }
        // the right ones
        var from = Path.Combine(tmp, "new"); Directory.CreateDirectory(from); var got = new List<string>(); string found = "";
        bool beside = CoverFix.Other(sys, "covers", b, bad["covers"]);   // (a right one beside the wrong one, in another type)
        var need = bad.Keys.Where(k => !(k == "covers" && beside)).ToList();
        foreach (var kind in need)
            foreach (var n in now)
            {
                if (!Fetch(n, kind, Path.Combine(from, kind + ".png"))) continue;
                got.Add(kind); if (kind == "covers") found = n.name; break;
            }
        if (need.Contains("covers") && !got.Contains("covers") && need.Contains("covers"))
        {
            if (dry) { log($"old covers: {sys}/{file}: has the cover of \"{w.name}\"; not in libretro's library, LaunchBox would be asked"); return true; }
            if (database++ >= MaxDatabase) return null;
            var names = new[] { name, Media.Base(file) }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!);
            var (g, f, failed) = GameList.OneGamePictures(sys, names, need.Where(k => !got.Contains(k)).ToList(), from); got.AddRange(g); found = f;
            if (!got.Contains("covers"))
            {
                if (failed) throw new NoAnswer();
                if (!OtherNumber(game!, wasKey!)) { log($"old covers: {sys}/{file}: has the cover of \"{w.name}\", no better one found and it may be the same game: left"); return false; }
                got.Clear();
            }
        }
        log($"old covers: {sys}/{file}: had the pictures of \"{w.name}\" ({string.Join(",", bad.Keys)}); now {(beside ? "its own beside it" : got.Contains("covers") ? found : "its name")}");
        if (!dry) CoverFix.Replace(sys, file, bad, from);
        return true;
    }
}
