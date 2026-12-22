// One entry per game across regions, like Windows (Tools/GameLauncher/regions.ps1): "Game (USA)", "Game (Europe)" and "Game (Japan)"
// are one game in the game lists. The copy of the preferred region is shown, the others hidden, and the launcher's "Which version?" offers them.
//   Settings > Where things go writes Tools/regions.json: { "one": true, "prefer": "USA" }   (no file: one entry, USA first)
//   A copy counts only when its name has a region tag in brackets (No-Intro / Redump names); other tags stay part of the game:
//   "(Disc 1)" and "(Disc 2)" are two entries. Language "(En,Fr)" and revision "(Rev 1)" / "(v1.1)" tags are not part of the game.
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class Regions
{
    static readonly HashSet<string> Names = new(StringComparer.Ordinal) { "USA", "Europe", "Japan", "World", "Korea", "Asia", "Australia", "Brazil", "Canada", "China", "France", "Germany", "Hong Kong", "Italy", "Netherlands", "Spain", "Sweden", "Taiwan", "UK", "United Kingdom", "Russia", "Scandinavia", "Latin America", "Mexico", "Portugal", "Denmark", "Norway", "Finland", "Poland", "Greece", "India", "New Zealand", "Unknown" };
    static readonly Dictionary<string, string> Ar = new() { ["USA"] = "الأمريكية", ["Europe"] = "الأوروبية", ["Japan"] = "اليابانية", ["World"] = "العالمية", ["Korea"] = "الكورية", ["Asia"] = "الآسيوية", ["Australia"] = "الأسترالية", ["Brazil"] = "البرازيلية", ["China"] = "الصينية", ["France"] = "الفرنسية", ["Germany"] = "الألمانية", ["Italy"] = "الإيطالية", ["Spain"] = "الإسبانية", ["UK"] = "البريطانية", ["Taiwan"] = "التايوانية", ["Canada"] = "الكندية", ["Russia"] = "الروسية" };
    static readonly Regex Tag = new(@"\s*\(([^)]*)\)"), Lang = new(@"^[A-Z][a-z](-[A-Z][a-z]+)?(\s*,\s*[A-Z][a-z](-[A-Z][a-z]+)?)*$"), Rev = new(@"^(Rev [\w.]+|v\d[\w.]*)$"), Copy = new(@" - (AR|Mod)$");

    public static string File => Path.Combine(Paths.Root, "Tools", "regions.json");
    public static (bool one, string prefer) Settings()
    {
        try { var j = JsonNode.Parse(System.IO.File.ReadAllText(File)); return ((bool?)j?["one"] ?? true, (string?)j?["prefer"] is { Length: > 0 } p ? p : "USA"); }
        catch { return (true, "USA"); }
    }
    public static void Save(bool one, string prefer) { Directory.CreateDirectory(Path.GetDirectoryName(File)!); System.IO.File.WriteAllText(File, new JsonObject { ["one"] = one, ["prefer"] = prefer }.ToJsonString()); }

    public record Info(string Key, string Region, string Rev);
    /// a file name's game and region (null: no region tag, or a translated / modded copy)
    public static Info? Of(string baseName)
    {
        if (Copy.IsMatch(baseName)) return null;
        string? region = null; var rev = ""; var key = baseName;
        foreach (Match m in Tag.Matches(baseName))
        {
            var t = m.Groups[1].Value; bool drop = true;
            if (region == null && t.Split(',').All(x => Names.Contains(x.Trim()))) region = t;
            else if (Lang.IsMatch(t)) { }
            else if (Rev.IsMatch(t)) rev = t;
            else drop = false;
            if (drop) key = key.Replace(m.Value, "");
        }
        return region == null ? null : new Info(Regex.Replace(key, @"\s+", " ").Trim().ToLowerInvariant(), region, rev);
    }
    /// lower = shown first: the preferred region, then World, USA, Europe, Australia, UK, Japan, the rest
    static int Rank(string region, string prefer)
    {
        var order = new[] { prefer, "World", "USA", "Europe", "Australia", "UK", "Japan" };
        return region.Split(',').Select(x => Array.IndexOf(order, x.Trim())).Where(i => i >= 0).DefaultIfEmpty(99).Min();
    }
    static int ExtRank(string f) => Path.GetExtension(f).ToLowerInvariant() switch { ".m3u" => 0, ".cue" => 1, ".chd" => 2, ".rvz" => 3, ".iso" => 4, _ => 9 };
    static IEnumerable<(string f, Info i)> Order(IEnumerable<(string f, Info i)> g, string prefer) =>
        g.OrderBy(x => Rank(x.i.Region, prefer)).ThenByDescending(x => x.i.Rev, StringComparer.Ordinal).ThenBy(x => ExtRank(x.f)).ThenBy(x => Path.GetFileName(x.f).Length);

    /// GameList.Build: the full paths (lower case) to hide, of the files given (the ones not hidden already for another reason)
    public static HashSet<string> Hidden(IEnumerable<string> files)
    {
        var hide = new HashSet<string>(); var (one, prefer) = Settings(); if (!one) return hide;
        var groups = files.Select(f => (f, i: Of(Path.GetFileNameWithoutExtension(f)))).Where(x => x.i != null).Select(x => (x.f, i: x.i!))
            .GroupBy(x => (Path.GetDirectoryName(x.f)!.ToLowerInvariant(), x.i.Key));
        foreach (var g in groups.Where(g => g.Count() > 1))
        {
            var keep = Order(g, prefer).First().f;
            foreach (var x in g) if (x.f != keep) hide.Add(x.f.ToLowerInvariant());
        }
        return hide;
    }

    /// the launcher: the game's other regions next to it (file, English, Arabic), the game itself first; empty when none or "one entry" is off
    public static List<(string file, string en, string ar)> Copies(string rom, IEnumerable<string> exts)
    {
        if (!Directory.Exists(Path.GetDirectoryName(rom))) return new();   // (its folder is gone: the drive taken out. The emulator says it could not open it, and the games window tells)
        var rows = new List<(string, string, string)>(); var (one, prefer) = Settings(); if (!one) return rows;
        var me = Of(Path.GetFileNameWithoutExtension(rom)); if (me == null) return rows;
        var dir = Path.GetDirectoryName(rom)!; var ex = exts.Select(e => e.ToLowerInvariant()).ToHashSet();
        // (discs inside an .m3u are not games of their own)
        var inM3u = new HashSet<string>();
        try { foreach (var m in Directory.GetFiles(dir, "*.m3u")) foreach (var l in System.IO.File.ReadAllLines(m).Select(l => l.Trim()).Where(l => l != "")) inM3u.Add(Path.GetFullPath(Path.Combine(dir, l.Replace('\\', '/'))).ToLowerInvariant()); } catch { }
        var mine = Directory.GetFiles(dir).Where(f => ex.Contains(Path.GetExtension(f).ToLowerInvariant()) && !inM3u.Contains(f.ToLowerInvariant()))
            .Select(f => (f, i: Of(Path.GetFileNameWithoutExtension(f)))).Where(x => x.i?.Key == me.Key).Select(x => (x.f, i: x.i!)).ToList();
        if (mine.Count < 2) return rows;
        var seen = new HashSet<string>();
        foreach (var (f, i) in Order(mine, prefer).OrderBy(x => x.f == rom ? 0 : 1))
        {
            if (!seen.Add(i.Region + "|" + i.Rev)) continue;
            var parts = i.Region.Split(',').Select(x => x.Trim()).ToList();
            var ar = parts.All(Ar.ContainsKey) ? "النسخة " + string.Join(" و", parts.Select(p => Ar[p])) : "نسخة " + i.Region;
            var en = i.Region + " version";
            if (i.Rev != "") { en += $" ({i.Rev})"; ar += $" ({i.Rev})"; }
            rows.Add((f, en, ar));
        }
        return rows.Count < 2 ? new() : rows;
    }

    /// the file types ES-DE lists for the system whose games folder holds this file
    public static string[] Exts(string rom)
    {
        try
        {
            var f = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "custom_systems", "es_systems.xml");
            var d = Path.GetDirectoryName(rom)!.TrimEnd('/') + "/";
            foreach (var s in System.Xml.Linq.XDocument.Load(f).Root!.Elements("system"))
            {
                var p = ((string?)s.Element("path") ?? "").Replace("%ROMPATH%", Paths.Games).Replace('\\', '/').TrimEnd('/') + "/";
                if (d.StartsWith(p, StringComparison.Ordinal)) return ((string?)s.Element("extension") ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
            }
        }
        catch { }
        return new[] { Path.GetExtension(rom).ToLowerInvariant() };
    }
}
