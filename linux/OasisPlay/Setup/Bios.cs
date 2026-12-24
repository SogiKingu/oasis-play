// The BIOS files a system needs, by what is inside them and by the game's region (catalog.json "set", "md5", "must"), Windows and Linux.
// A name alone was not enough: "sega_101.bin or mpr-17933.bin" counted as there with only one of them, and the Saturn core opens the one
// of the disc's region and stops without a word when it is not that one.
//   anyRegion   Saturn: the core asks for a file by the disc's region, but the console's region is the core's own setting, not the file's:
//               any of them runs every game (tried both ways, into the game). One file there: the other name is made from it
//   by region   Sega CD: the console's own file refuses the other regions' discs, so the one that is missing is asked for by its name
// A file under another name ("Bios Saturn 1.01a (U) [!].bin") is known by its MD5 (libretro's System.dat and the cores' own pages) and
// copied under the name the core opens, never moved, from the BIOS folder or a BIOS folder of EmuDeck, RetroDECK or RetroBat on this PC.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class Bios
{
    static JsonArray? cat;
    static JsonArray Catalog => cat ??= JsonNode.Parse(Installer.AssetText("catalog.json"))!["emulators"]!.AsArray();
    /// the item with this program's own notes: the catalog on the disk (Windows: Tools\Setup) may be of an older version
    static JsonNode Own(JsonNode it) { try { var id = (string?)it["id"]; return Catalog.SelectMany(e => e!["files"]!.AsArray()).FirstOrDefault(f => (string?)f!["id"] == id) ?? it; } catch { return it; } }
    static IEnumerable<string> Strs(JsonNode? n) => n is JsonArray a ? a.Select(x => (string?)x ?? "").Where(x => x != "") : n is null ? Array.Empty<string>() : new[] { (string?)n ?? "" }.Where(x => x != "");
    static string Folder(JsonNode it, int i = 0) => Path.Combine(Paths.Root, (Strs(it["dest"]).ElementAtOrDefault(i) ?? "BIOS").Replace('\\', '/').Replace('/', Path.DirectorySeparatorChar));

    // ---------------- a file's MD5, read once
    static readonly Dictionary<string, string> sums = new();
    internal static string Sum(FileInfo f) => Md5(f);
    static string Md5(FileInfo f)
    {
        var k = $"{f.FullName}|{f.Length}|{f.LastWriteTimeUtc.Ticks}"; lock (sums) if (sums.TryGetValue(k, out var s)) return s;
        string r; try { using var fs = f.OpenRead(); r = Convert.ToHexString(MD5.HashData(fs)).ToLowerInvariant(); } catch { r = ""; }
        lock (sums) return sums[k] = r;
    }
    /// is this one of the item's files, whatever its name? (only files of the right size are read)
    public static bool Known(JsonNode item, FileInfo f)
    {
        var it = Own(item); long n; try { n = f.Length; } catch { return false; }
        if (it["set"] is JsonArray set) return set.Any(v => Is(v!, f)) || Alt(it, f);
        return it["md5"] != null && n == 512 * 1024 && Strs(it["md5"]).Contains(Md5(f));
    }
    static bool Is(JsonNode v, FileInfo f) => f.Exists && f.Length == (long)v["sizeKB"]! * 1024 && (Strs(v["md5"]).Contains(Md5(f)) || (string?)v["boot"] is { } b && Boot(f) == b[0]);
    /// another version of the console's own file, good for any of the item's names (Saturn: V-Saturn, Hi-Saturn and the first Japanese one)
    static bool Alt(JsonNode it, FileInfo f) => it["alt"] is { } a && f.Exists && f.Length == 512 * 1024 && Strs(a).Contains(Md5(f));
    /// a Sega CD's file says itself what it is and its region (there are more versions than anyone's list has): "SEGA-CD BOOT ROM", then U, E or J
    static char? Boot(FileInfo f)
    {
        try
        {
            var b = new byte[0x200]; using var fs = f.OpenRead(); if (fs.ReadAtLeast(b, b.Length, false) < b.Length) return null; var t = Encoding.ASCII.GetString(b);
            return t.Substring(0x100, 0x10).Contains("SEGA") && Regex.IsMatch(t.Substring(0x120, 0x60), "CD.*BOOT ?ROM") && t[0x1F0] is 'U' or 'E' or 'J' && t[0x1F1] == ' ' ? t[0x1F0] : null;
        }
        catch { return null; }
    }
    /// every item of the catalog; where an item goes under the install folder; is this file one of it (by its name and size, or by what is in it)?
    public static IEnumerable<JsonNode> Items() => Catalog.SelectMany(e => e!["files"]!.AsArray()).Select(f => f!);
    public static IEnumerable<(string rel, string path)> Folders(JsonNode it) => Strs(it["dest"]).Select((d, i) => (d.Replace('\\', '/'), Folder(it, i)));
    public static bool Match(JsonNode item, FileInfo f)
    {
        long n; try { n = f.Length; } catch { return false; }
        long? min = (long?)item["minKB"] * 1024, max = (long?)item["maxKB"] * 1024;
        return (min == null || n >= min) && (max == null || n <= max) && Strs(item["match"]).Any(p => Regex.IsMatch(f.Name, "^" + Regex.Escape(p).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) || Known(item, f);
    }
    /// of the files found for an item, those to use, each with the name the emulator opens
    public static List<(FileInfo file, string name)> Choose(JsonNode item, ICollection<FileInfo> hits)
    {
        var it = Own(item); if (it["set"] is not JsonArray set) return SettingsView.PickFiles((string)it["id"]!, hits, StringComparer.Ordinal).Select(f => (new FileInfo(f), Path.GetFileName(f))).ToList();
        var l = new List<(FileInfo, string)>();
        foreach (var v in set.Select(v => v!))
        {
            var n = (string)v["name"]!; var f = hits.FirstOrDefault(f => f.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) ?? hits.FirstOrDefault(f => Is(v, f));
            if (f != null) l.Add((f, n));
        }
        if (l.Count == 0 && hits.FirstOrDefault(f => Alt(it, f)) is { } a) l.Add((a, (string)set[0]!["name"]!));
        return l;
    }
    /// the name a picked file goes in under (its own, but for one known by what is in it)
    public static string NameOf(JsonNode item, string file)
    {
        var own = Path.GetFileName(file); var it = Own(item); if (it["set"] is not JsonArray set) return own;
        var f = new FileInfo(file); if (set.Any(v => own.Equals((string)v!["name"]!, StringComparison.OrdinalIgnoreCase))) return (string)set.First(v => own.Equals((string)v!["name"]!, StringComparison.OrdinalIgnoreCase))!["name"]!;
        return (string?)set.FirstOrDefault(v => Is(v!, f))?["name"] ?? (Alt(it, f) ? (string)set[0]!["name"]! : own);
    }
    /// the item's name in the player's language
    public static string Label(JsonNode f) => (Lang.En ? (string?)f["label_en"] : null) ?? (string?)f["label"] ?? "";
    /// of the files found for an item, the ones it cannot do without are among them (the Switch: prod.keys; title.keys alone is not enough)
    public static bool Enough(JsonNode item, IEnumerable<string> files) => !(Own(item)["must"] is { } m) || Strs(m).All(x => files.Any(f => Path.GetFileName(f).Equals(x, StringComparison.OrdinalIgnoreCase)));

    // ---------------- looking for a file by what is in it
    static readonly EnumerationOptions Deep = new() { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 6 };
    static IEnumerable<string> Places()
    {
        yield return Path.Combine(Paths.Root, "BIOS");
        if (Environment.GetEnvironmentVariable("OASIS_ONLY_OURS") == "1") yield break;   // (a test: not what this PC has besides)
        List<Found> l; try { l = Existing.Find(); } catch { yield break; }
        foreach (var f in l) if (f.Bios != "") yield return f.Bios;
    }
    static string? Search(JsonNode v) => Search((long)v["sizeKB"]! * 1024, f => Is(v, f));
    static string? Search(long size, Func<FileInfo, bool> it)
    {
        foreach (var d in Places().Distinct())
        {
            if (!Directory.Exists(d)) continue; int n = 0; var sw = System.Diagnostics.Stopwatch.StartNew();
            try { foreach (var f in new DirectoryInfo(d).EnumerateFiles("*", Deep)) { if (++n > 50000 || sw.Elapsed.TotalSeconds > 6) break; if (f.Length == size && it(f)) return f.FullName; } } catch (Exception x) { Ui.Log("BIOS search: " + x.Message); }
        }
        return null;
    }
    internal static bool Copy(string from, string to)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(to)!); var t = to + ".part"; File.Copy(from, t, true); File.Move(t, to, false); Ui.Log($"BIOS: {Path.GetFileName(to)} made from {from}"); return true; }
        catch (Exception x) { Ui.Log($"BIOS: {Path.GetFileName(to)}: {x.Message}"); return File.Exists(to); }
    }

    // ---------------- before a game starts
    /// what the game's system needs and is not here: null when it is all there (or was found under another name and copied), else the item,
    /// for Sega CD with the one file of the game's region. "there": the check by name of the place that asks (an emulator's own folders)
    public static JsonNode? Lack(JsonNode item, string rom, Func<bool> there)
    {
        var it = Own(item);
        if (it["set"] is not JsonArray set)
        {
            if (there()) return null;
            if (it["md5"] is { } sum && Search(512 * 1024, x => Strs(sum).Contains(Md5(x))) is { } f && Copy(f, Path.Combine(Folder(it), Path.GetFileName(f)))) return null;
            return item;
        }
        string dir = Folder(it); string At(JsonNode v) => Path.Combine(dir, (string)v["name"]!);
        bool Bring(JsonNode v)
        {
            if (File.Exists(At(v))) return true;
            // (Linux: the core opens the name as written; the same name in other letters is that file)
            if (Directory.Exists(dir) && Directory.EnumerateFiles(dir).FirstOrDefault(f => Path.GetFileName(f).Equals((string)v["name"]!, StringComparison.OrdinalIgnoreCase)) is { } other) return Copy(other, At(v));
            return Search(v) is { } s && Copy(s, At(v));
        }
        var all = set.Select(v => v!).ToList();
        if ((bool?)it["anyRegion"] == true)
        {
            foreach (var v in all) Bring(v);
            if (it["alt"] != null && !all.Any(v => File.Exists(At(v))) && Search(512 * 1024, f => Alt(it, f)) is { } a) Copy(a, At(all[0]));
            var one = all.FirstOrDefault(v => File.Exists(At(v))); if (one == null) return item;
            foreach (var v in all.Where(v => !File.Exists(At(v)))) Copy(At(one), At(v));
            return null;
        }
        var want = Region((string?)it["system"] ?? "", rom) is { } r ? all.FirstOrDefault(v => ((string)v["region"]!).Contains(r)) : null;
        if (want == null) { foreach (var v in all) Bring(v); return all.Any(v => File.Exists(At(v))) ? null : item; }   // (a disc that does not say: the core decides)
        return Bring(want) ? null : One(it, want);
    }
    /// the item as one file: its name, and the games it is for (games: how many the player has of them, 0 not said)
    static JsonNode One(JsonNode it, JsonNode v, int games = 0)
    {
        var o = it.DeepClone(); var n = (string)v["name"]!; o["example"] = n; o["example_en"] = n;
        o["label"] = $"ملف نظام سيجا CD للألعاب {(string)v["of"]!} (BIOS)"; o["label_en"] = $"Sega CD BIOS for {(string)v["of_en"]!} games"; return games > 0 ? For(o, games, n) : o;
    }
    /// "...: bios_CD_J.bin, 3 games need it", in both languages
    static JsonNode For(JsonNode it, int n, string file = "")
    {
        var o = it.DeepClone(); string f = file == "" ? "" : file + "، ", fe = file == "" ? "" : file + ", ";
        o["label"] = $"{(string?)it["label"]}: {f}{(n == 1 ? "تحتاجه لعبة واحدة" : n == 2 ? "تحتاجه لعبتين" : n <= 10 ? $"تحتاجه {n} ألعاب" : $"تحتاجه {n} لعبة")}";
        o["label_en"] = $"{(string?)it["label_en"] ?? (string?)it["label"]}: {fe}{(n == 1 ? "1 game needs it" : $"{n} games need it")}"; return o;
    }

    // ---------------- Settings and "Check and fix": the regions the player has games of
    /// what is missing of an item, for the lists that name it, by the player's own games: for Sega CD each region with games and no file (all
    /// American games: the American file is enough), else the item itself when there is none of it. No games of the system yet: one file is
    /// enough. A game that does not say its region asks for nothing. (picked: the files chosen on the page and not saved yet)
    public static List<JsonNode> Missing(JsonNode item, bool have, IEnumerable<string>? picked = null)
    {
        var it = Own(item); var sys = (string?)it["system"]; int games = 0;
        if (!have && sys != null) games = Games(sys).Values.Sum();
        if (it["set"] is not JsonArray set || (bool?)it["anyRegion"] == true) return have ? new() : new() { games > 0 ? For(item, games) : item };
        var dir = Folder(it); var here = (picked ?? Array.Empty<string>()).Concat(Directory.Exists(dir) ? Directory.EnumerateFiles(dir) : Array.Empty<string>()).Select(f => new FileInfo(f)).ToList();
        var no = set.Select(v => v!).Where(v => !here.Any(f => f.Name.Equals((string)v["name"]!, StringComparison.OrdinalIgnoreCase) || Is(v, f))).ToList(); if (no.Count == 0) return new();
        var mine = Games(sys!); int Of(JsonNode v) => ((string)v["region"]!).Sum(r => mine.GetValueOrDefault(r));
        var miss = no.Where(v => Of(v) > 0).Select(v => One(it, v, Of(v))).ToList();
        return miss.Count > 0 || have ? miss : new() { games > 0 ? For(item, games) : item };
    }
    /// the setup: where the player's games of a system are now (nothing is in our folders yet); null: our own folders
    public static Func<string, IEnumerable<string>>? Dirs;
    static readonly Dictionary<string, (DateTime at, Dictionary<char, int> r)> regions = new();
    /// the player's games of a system by region: U, E, J, and ? when it does not say (a game's discs are one game)
    static Dictionary<char, int> Games(string system)
    {
        var dirs = Dirs?.Invoke(system).Where(Directory.Exists).ToList(); if (dirs != null) return Count(system, string.Join('|', dirs), dirs, new[] { ".chd", ".cue", ".m3u", ".iso" });
        var (_, dir, ext) = Media.Systems().FirstOrDefault(s => s.name == system);
        return dir == null || !Directory.Exists(dir) ? new() : Count(system, dir, new[] { dir }, ext);
    }
    static Dictionary<char, int> Count(string system, string key, IEnumerable<string> dirs, ICollection<string> ext)
    {
        key = system + "|" + key;
        lock (regions) if (regions.TryGetValue(key, out var c) && (DateTime.Now - c.at).TotalSeconds < 60) return c.r;
        var r = new Dictionary<char, int>(); var seen = new HashSet<string>();
        try
        {
            foreach (var f in dirs.SelectMany(d => Directory.EnumerateFiles(d, "*", Deep)).Where(f => ext.Contains(Path.GetExtension(f).ToLowerInvariant())).Take(1000))
            {
                var name = Regex.Replace(Path.GetFileNameWithoutExtension(f), @"\s*[\(\[]?\b(disc|disk|cd)\s*\d+\b[^)\]]*[\)\]]?", "", RegexOptions.IgnoreCase).Trim(); if (!seen.Add(name.ToLowerInvariant())) continue;
                var g = Region(system, f, true) ?? '?'; r[g] = r.GetValueOrDefault(g) + 1;
            }
        }
        catch (Exception x) { Ui.Log("BIOS regions: " + x.Message); }
        lock (regions) regions[key] = (DateTime.Now, r); return r;
    }

    // ---------------- a disc's region: U, E or J, or null when neither the disc nor its name says
    public static char? Region(string system, string rom, bool nameFirst = false)
    {
        char? Name() => Setup.Regions.Of(Path.GetFileNameWithoutExtension(rom))?.Region is not { } t ? null : t.Contains("USA") || t.Contains("World") ? 'U' : t.Contains("Japan") ? 'J' : t.Contains("Europe") ? 'E' : null;
        char? Disc()
        {
            // the Sega CD core's own rule (Genesis Plus GX, loadrom.c): the disc's security code, 0x20B in its first sector
            if (system != "segacd" || Head(rom) is not { } h || !Encoding.ASCII.GetString(h, 0, 16).StartsWith("SEGADISCSYSTEM")) return null;
            return h[0x20B] switch { 0x64 => 'E', 0xA1 => 'J', _ => 'U' };
        }
        return nameFirst ? Name() ?? Disc() : Disc() ?? Name();
    }
    /// the first bytes of a disc's first track, without the sector's own header
    static byte[]? Head(string file, int hop = 0)
    {
        try
        {
            var ext = Path.GetExtension(file).ToLowerInvariant(); byte[] b;
            if (ext is ".m3u" or ".cue")
            {
                if (hop > 2) return null;
                var l = File.ReadLines(file).Select(x => x.Trim()); var n = ext == ".m3u" ? l.FirstOrDefault(x => x != "" && !x.StartsWith('#'))
                    : l.Select(x => Regex.Match(x, "^FILE\\s+(?:\"([^\"]+)\"|(\\S+))", RegexOptions.IgnoreCase)).Where(m => m.Success).Select(m => m.Groups[1].Value + m.Groups[2].Value).FirstOrDefault();
                return n == null ? null : Head(Path.Combine(Path.GetDirectoryName(file)!, n.Replace('\\', Path.DirectorySeparatorChar)), hop + 1);
            }
            if (ext == ".chd") { using var c = new Chd(file); b = c.Hunk(0); }
            else { using var fs = File.OpenRead(file); b = new byte[0x400]; if (fs.ReadAtLeast(b, b.Length, false) < b.Length) return null; }
            int at = b[0] == 0 && b[1] == 0xFF && b[2] == 0xFF ? 16 : 0;   // (a raw sector: its sync, address and mode first)
            return b.Length < at + 0x210 ? null : b[at..(at + 0x210)];
        }
        catch (Exception x) { Ui.Log($"disc region: {Path.GetFileName(file)}: {x.Message}"); return null; }
    }
}
