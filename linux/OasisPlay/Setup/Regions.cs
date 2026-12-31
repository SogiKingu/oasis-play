// One entry per game across regions, like Windows (Tools/GameLauncher/regions.ps1): "Game (USA)", "Game (Europe)" and "Game (Japan)"
// are one game in the game lists. The copy of the preferred region is shown, the others hidden, and the launcher's "Which version?" offers them.
//   Settings > Where things go writes Tools/regions.json: { "one": true, "prefer": "USA" }   (no file: one entry, USA first)
//   A copy counts only when its name has a region tag in brackets (No-Intro / Redump names); other tags stay part of the game:
//   "(Disc 1)" and "(Disc 2)" are two entries. Language "(En,Fr)" and revision "(Rev 1)" / "(v1.1)" tags are not part of the game.
//   A translated copy says so in its name, as the sites that keep them write it: "Game (Japan) (T-En by ...)", "Game (J) [T+Eng1.0]",
//   "Game (Japan) (English Patched)", "[tr ar]". It is the same game as "Game (Japan)": one entry, the copy one can read shown first.
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class Regions
{
    static readonly HashSet<string> Names = new(StringComparer.Ordinal) { "USA", "Europe", "Japan", "World", "Korea", "Asia", "Australia", "Brazil", "Canada", "China", "France", "Germany", "Hong Kong", "Italy", "Netherlands", "Spain", "Sweden", "Taiwan", "UK", "United Kingdom", "Russia", "Scandinavia", "Latin America", "Mexico", "Portugal", "Denmark", "Norway", "Finland", "Poland", "Greece", "India", "New Zealand", "Unknown" };
    static readonly Dictionary<string, string> Ar = new() { ["USA"] = "الأمريكية", ["Europe"] = "الأوروبية", ["Japan"] = "اليابانية", ["World"] = "العالمية", ["Korea"] = "الكورية", ["Asia"] = "الآسيوية", ["Australia"] = "الأسترالية", ["Brazil"] = "البرازيلية", ["China"] = "الصينية", ["France"] = "الفرنسية", ["Germany"] = "الألمانية", ["Italy"] = "الإيطالية", ["Spain"] = "الإسبانية", ["UK"] = "البريطانية", ["Taiwan"] = "التايوانية", ["Canada"] = "الكندية", ["Russia"] = "الروسية" };
    static readonly Regex Tag = new(@"\s*\(([^)]*)\)"), Lang = new(@"^[A-Z][a-z](-[A-Z][a-z]+)?(\s*,\s*[A-Z][a-z](-[A-Z][a-z]+)?)*$"), Rev = new(@"^(Rev [\w.]+|v\d[\w.]*)$"), Copy = new(@" - (AR|Mod)$");
    // the tag of a translation: T-En, T+Eng1.0_x, tr en, English Patched / Translation (its language is in "l"), and the tag of its voices ("En Dub by ...")
    static readonly Regex Trans = new(@"[\(\[]\s*(?:(?:T\s*[-+]\s*|tr\s+)(?<l>en|eng|english|ar|ara|arabic|fr|fre|fra|french|de|ger|deu|german|es|spa|esp|spanish|it|ita|italian|pt|por|bra|portuguese|ru|rus|russian|pl|pol|polish|nl|dut|tr|tur|turkish|zh|chi|chinese|ko|kor|korean)(?![a-z])[^\)\]]*|(?<l>English|Arabic|French|German|Spanish|Italian|Portuguese|Russian|Polish|Turkish|Chinese|Korean)\s+(?:Fan\s+)?(?:Patch(?:ed)?|Translat(?:ed|ion))\b[^\)\]]*|(?:Translated|Patched)\s+(?:to\s+|in\s+|into\s+)?(?<l>English|Arabic|French|German|Spanish|Italian|Portuguese|Russian|Polish|Turkish|Chinese|Korean)\b[^\)\]]*)[\)\]]", RegexOptions.IgnoreCase),
        Disc = new(@"^(disc|disk|cd|side|part)\s*(\d+|[a-d])\b", RegexOptions.IgnoreCase);
    /// the language a copy was translated to ("en", "ar", "fr"...), by its file name; null: not a translated copy
    public static string? Translated(string baseName)
    {
        if (Trans.Match(baseName) is not { Success: true } m) return null; var l = m.Groups["l"].Value.ToLowerInvariant();
        return l switch { "eng" or "english" => "en", "ara" or "arabic" => "ar", "fre" or "fra" or "french" => "fr", "ger" or "deu" or "german" => "de", "spa" or "esp" or "spanish" => "es", "ita" or "italian" => "it", "por" or "bra" or "portuguese" => "pt", "rus" or "russian" => "ru", "pol" or "polish" => "pl", "dut" => "nl", "tur" or "turkish" => "tr", "chi" or "chinese" => "zh", "kor" or "korean" => "ko", _ => l.Length > 2 ? l[..2] : l };
    }
    static readonly Dictionary<string, (string en, string ar)> Langs = new() { ["en"] = ("English", "للإنجليزي"), ["ar"] = ("Arabic", "للعربي"), ["fr"] = ("French", "للفرنسي"), ["de"] = ("German", "للألماني"), ["es"] = ("Spanish", "للإسباني"), ["it"] = ("Italian", "للإيطالي"), ["pt"] = ("Portuguese", "للبرتغالي"), ["ru"] = ("Russian", "للروسي"), ["pl"] = ("Polish", "للبولندي"), ["nl"] = ("Dutch", "للهولندي"), ["tr"] = ("Turkish", "للتركي"), ["zh"] = ("Chinese", "للصيني"), ["ko"] = ("Korean", "للكوري") };
    static string TransEn(string l) => Langs.TryGetValue(l, out var n) ? $"translated to {n.en}" : "translated";
    static string TransAr(string l) => Langs.TryGetValue(l, out var n) ? $"مترجمة {n.ar}" : "مترجمة";
    /// the language alone, on a cover: "Arabic", «عربي» ("": one we have no name for), and the phrase: "Translated to Arabic", «مترجمة للعربي»
    public static string LangName(string l) => !Langs.TryGetValue(l, out var n) ? "" : OasisPlay.Lang.Tr(n.ar[2..], n.en);
    public static string Phrase(string l) { var en = TransEn(l); return OasisPlay.Lang.Tr(TransAr(l), char.ToUpperInvariant(en[0]) + en[1..]); }
    /// beside the console's name on a game's page and card: "translated to English"; "" when it is not a translated copy (one drawn many times: kept)
    public static string Short(string file) => shorts.GetOrAdd(file + (OasisPlay.Lang.En ? "|en" : ""), _ =>
    {
        var b = Path.GetFileNameWithoutExtension(file); var l = Translated(b) ?? (b.EndsWith(" - AR", StringComparison.Ordinal) ? "ar" : null); if (l == null) return "";
        var en = TransEn(l); return OasisPlay.Lang.Tr(TransAr(l), char.ToUpperInvariant(en[0]) + en[1..]);
    });
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> shorts = new();
    /// the line of a translated copy, at the top of its description (Windows: Get-TranslatedLine); null: not one
    public static string? Line(string baseName)
    {
        if (Translated(baseName) is not { } l) return null;
        bool jp = Of(baseName)?.Region.Contains("Japan") ?? Regex.IsMatch(baseName, @"\((J|JP|JPN)\)");
        return jp ? OasisPlay.Lang.Tr($"لعبة يابانية {TransAr(l)}.", $"A Japanese game, {TransEn(l)}.") : OasisPlay.Lang.Tr($"نسخة {TransAr(l)}.", $"A copy {TransEn(l)}.");
    }

    public static string File => Path.Combine(Paths.Root, "Tools", "regions.json");
    public static (bool one, string prefer) Settings()
    {
        try { var j = JsonNode.Parse(System.IO.File.ReadAllText(File)); return ((bool?)j?["one"] ?? true, (string?)j?["prefer"] is { Length: > 0 } p ? p : "USA"); }
        catch { return (true, "USA"); }
    }
    public static void Save(bool one, string prefer) { Directory.CreateDirectory(Path.GetDirectoryName(File)!); System.IO.File.WriteAllText(File, new JsonObject { ["one"] = one, ["prefer"] = prefer }.ToJsonString()); }

    public record Info(string Key, string Region, string Rev, string? Trans = null, string By = "");
    /// a file name's game and region (null: no region tag, or a translated / modded copy)
    public static Info? Of(string baseName)
    {
        if (Copy.IsMatch(baseName)) return null;
        string? region = null; var rev = ""; var key = baseName; var trans = Translated(baseName); var by = new List<string>();   // (by: whose translation, for two of the same game)
        if (trans != null) key = Regex.Replace(key, @"\s*\[([^\]]*)\]", m => { if (Disc.IsMatch(m.Groups[1].Value)) return m.Value; by.Add(m.Groups[1].Value.Trim()); return ""; });
        foreach (Match m in Tag.Matches(baseName))
        {
            var t = m.Groups[1].Value; bool drop = true;
            if (region == null && t.Split(',').All(x => Names.Contains(x.Trim()))) region = t;
            else if (Lang.IsMatch(t)) { }
            else if (Rev.IsMatch(t)) rev = t;
            else { drop = trans != null && !Disc.IsMatch(t); if (drop) by.Add(t.Trim()); }   // (a translated copy: its other tags are the translators' own)
            if (drop) key = key.Replace(m.Value, "");
        }
        return region == null ? null : new Info(Regex.Replace(key, @"\s+", " ").Trim().ToLowerInvariant(), region, rev, trans, string.Join(", ", by));
    }
    /// lower = shown first: the preferred region, then World, USA, Europe, Australia, UK, Japan, the rest
    /// (a translated copy: an Arabic one first on an Arabic PC, an English one before the Japanese original, another language last)
    static int Rank(Info i, string prefer)
    {
        if (i.Trans != null) return i.Trans == "ar" && !OasisPlay.Lang.En ? -1 : i.Trans == "en" ? 11 : 201;
        var region = i.Region;
        var order = new[] { prefer, "World", "USA", "Europe", "Australia", "UK", "Japan" };
        return region.Split(',').Select(x => Array.IndexOf(order, x.Trim())).Where(n => n >= 0).DefaultIfEmpty(99).Min() * 2;
    }
    static int ExtRank(string f) => Path.GetExtension(f).ToLowerInvariant() switch { ".m3u" => 0, ".cue" => 1, ".chd" => 2, ".rvz" => 3, ".iso" => 4, _ => 9 };
    static IEnumerable<(string f, Info i)> Order(IEnumerable<(string f, Info i)> g, string prefer) =>
        g.OrderBy(x => Rank(x.i, prefer)).ThenByDescending(x => x.i.Rev, StringComparer.Ordinal).ThenBy(x => ExtRank(x.f)).ThenBy(x => Path.GetFileName(x.f).Length);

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
            if (!seen.Add(i.Region + "|" + i.Rev + "|" + i.Trans + "|" + i.By)) continue;
            var parts = i.Region.Split(',').Select(x => x.Trim()).ToList();
            var ar = parts.All(Ar.ContainsKey) ? "النسخة " + string.Join(" و", parts.Select(p => Ar[p])) : "نسخة " + i.Region;
            var en = i.Region + " version";
            if (i.Trans != null) { en += ", " + TransEn(i.Trans); ar += "، " + TransAr(i.Trans); if (i.By != "" && mine.Any(x => x.i.Trans == i.Trans && x.i.By != i.By)) { en += $" ({i.By})"; ar += $" \u2066({i.By})\u2069"; } }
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
