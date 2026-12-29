// The covers of games that have none, looked for by themselves. Before, only the setup and Settings' «دوّر وحمّل» did it: a game put in its
// folder later stayed without a cover until the player went there (the owner, 0.33.1: an arcade game and an Atari 2600 one). Behind the
// games (Library/LibraryJobs.cs), Windows and Linux the same: after the start's jobs, after a system is added, after «دوّر على ألعاب جديدة».
//   - only what is missing is put in; a picture that is there is never touched (CoverFix.Missing)
//   - a cover the player (or the check of the covers) took away is in Backup/replaced-pictures: that game keeps its name instead
//   - looked for and not found: not again for a month (Tools/covers-asked.json), or until the looking itself got better (Way). No internet: again next time
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace OasisPlay.Setup;

public static class NewCovers
{
    static string AskedFile => Path.Combine(Paths.Root, "Tools", "covers-asked.json");
    static string EsData => Path.Combine(Paths.Root, "ES-DE", "ES-DE");
    static readonly object gate = new();
    const int Again = 30;   // days
    const string Way = " 2";   // after the day: how it was looked for. Better name rules or lists: one more, and every game is looked for again once (2: 0.34.0)

    static Dictionary<string, string> Asked() { try { return JsonNode.Parse(File.ReadAllText(AskedFile))!.AsObject().ToDictionary(p => p.Key, p => (string?)p.Value ?? ""); } catch { return new(); } }
    static bool Recent(string? day) => DateTime.TryParseExact(day, "yyyy-MM-dd'" + Way + "'", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d) && Math.Abs((DateTime.Now - d).TotalDays) < Again;

    /// "system|sub/name" of every cover that was taken away
    static HashSet<string> TakenAway()
    {
        var l = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var top = Path.Combine(Paths.Root, "Backup", "replaced-pictures");
        try
        {
            if (Directory.Exists(top)) foreach (var when in Directory.GetDirectories(top)) foreach (var sys in Directory.GetDirectories(when))
            {
                var c = Path.Combine(sys, "covers"); if (!Directory.Exists(c)) continue;
                foreach (var f in Directory.EnumerateFiles(c, "*", SearchOption.AllDirectories)) l.Add(Path.GetFileName(sys) + "|" + Bare(Path.GetRelativePath(c, f)));
            }
        }
        catch (Exception e) { Ui.Log("new covers: " + e.Message); }
        return l;
    }
    static string Bare(string rel) => Path.ChangeExtension(rel, null)!.Replace('\\', '/');

    /// the games shown in the lists that have no cover and were not looked for lately: (system, file in its folder)
    public static List<(string sys, string rel)> Missing()
    {
        var l = new List<(string, string)>(); var asked = Asked(); HashSet<string>? away = null;
        foreach (var sys in Media.Systems().Select(s => s.name).Where(s => Media.HasLibrary(s) || GameList.Platforms.ContainsKey(s)).ToList())
        {
            var gl = Path.Combine(EsData, "gamelists", sys, "gamelist.xml"); if (!File.Exists(gl)) continue;
            try
            {
                foreach (var e in XDocument.Load(gl).Root!.Elements("game").Where(e => (string?)e.Element("hidden") != "true"))
                {
                    var rel = (string?)e.Element("path") ?? ""; if (rel.StartsWith("./")) rel = rel[2..]; if (rel == "") continue;
                    if (CoverFix.Has(sys, rel, "covers") || Recent(asked.GetValueOrDefault($"{sys}|{rel}"))) continue;
                    if ((away ??= TakenAway()).Contains($"{sys}|{Bare(rel)}")) continue;
                    l.Add((sys, rel));
                }
            }
            catch (Exception x) { Ui.Log($"new covers: {sys}: {x.Message}"); }
        }
        return l;
    }

    /// the pictures' server answers (whatever it says). Asked once first: a download that gets no answer tries for minutes
    static bool Online()
    {
        try { Net.GetString("https://raw.githubusercontent.com/libretro-thumbnails/libretro-thumbnails/master/README.md"); return true; }
        catch (System.Net.Http.HttpRequestException e) { return e.StatusCode != null; }
        catch { return false; }
    }

    /// looks for them; wait: called before each game (it returns when no game is being played, false: stop now); came: one is in. Returns
    /// how many came
    public static int Run(Action<string> log, Func<bool>? wait = null, Action? came = null)
    {
        lock (gate)
        {
            var todo = Missing(); if (todo.Count == 0) return 0;
            var clock = System.Diagnostics.Stopwatch.StartNew(); int got = 0, none = 0, fails = 0; string skip = "";
            log($"new covers: {todo.Count} games without one: {string.Join(", ", todo.GroupBy(t => t.sys).Select(g => $"{g.Key} {g.Count()}"))}");
            if (!Online()) { log("new covers: no internet, next time"); return 0; }
            try
            {
                foreach (var (sys, rel) in todo)
                {
                    if (sys == skip) continue;
                    if (wait?.Invoke() == false) break;
                    if (CoverFix.Has(sys, rel, "covers")) continue;   // (the player picked one meanwhile)
                    CoverFix.Result r;
                    try { r = CoverFix.Missing(sys, rel); } catch (Exception x) { log($"new covers: {sys}/{rel}: {x.Message}"); r = new(new(), "", true, null); }
                    if (r.got.Contains("covers")) { got++; fails = 0; came?.Invoke(); continue; }
                    if (r.failed) { skip = sys; if (++fails >= 2) { log("new covers: no answer from the internet, the rest next time"); break; } continue; }
                    none++; fails = 0;
                    var asked = Asked(); foreach (var old in asked.Where(a => !Recent(a.Value)).Select(a => a.Key).ToList()) asked.Remove(old);
                    asked[$"{sys}|{rel}"] = DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + Way;
                    SaveJob.Write(AskedFile, new JsonObject(asked.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a => KeyValuePair.Create(a.Key, (JsonNode?)a.Value))).ToJsonString());
                }
            }
            finally { LbIndex.Drop(); }
            log($"new covers: {got} came, {none} not found, {clock.Elapsed.TotalSeconds:0} s"); return got;
        }
    }
}
