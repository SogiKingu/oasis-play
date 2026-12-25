// The covers a game can have, by name: libretro-thumbnails' list and LaunchBox's database (LbIndex) of its own system. For the search by a
// written name («الغلاف غلط؟», Library/LibraryCover.cs) and the check of the covers (CoverCheck.cs). Windows and Linux the same.
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class CoverFind
{
    /// one cover of one game: its name as the library writes it, which version ("USA"), where the cover is, and the game's other pictures
    public sealed class Choice
    {
        public string Name = "", Note = "", Cover = ""; public List<string> Shots = new(), Titles = new();
    }

    // ---------------- words
    static string[] Words(string s)
    {
        s = Regex.Replace(Regex.Replace(s, @"\[[^\]]*\]", ""), @"\([^)]*\)", "").ToLowerInvariant().Replace("'", "").Replace("’", "");
        s = new string(s.Normalize(System.Text.NormalizationForm.FormD).Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
        return Regex.Matches(s, "[a-z0-9]+").Select(m => m.Value switch { "ii" => "2", "iii" => "3", "iv" => "4", "vi" => "6", "vii" => "7", "viii" => "8", "ix" => "9", var x => x }).Where(w => w is not ("the" or "and" or "of" or "a")).ToArray();
    }
    /// one letter wrong, missing, too many, or two changed over
    static bool Near(string a, string b)
    {
        if (a.Length < 4 || b.Length < 4 || Math.Abs(a.Length - b.Length) > 1 || a.Any(char.IsDigit)) return false;
        int i = 0; while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
        int j = 0; while (j < a.Length - i && j < b.Length - i && a[^(j + 1)] == b[^(j + 1)]) j++;
        int ra = a.Length - i - j, rb = b.Length - i - j;
        return Math.Max(ra, rb) <= 1 || ra == 2 && rb == 2 && a[i] == b[i + 1] && a[i + 1] == b[i];
    }
    /// how well a name fits what was written: 0 not at all; 50 and more: every word is in it
    static double Fit(string[] q, string qn, string name)
    {
        var n = Words(name); if (n.Length == 0 || q.Length == 0) return 0;
        if (string.Concat(n) == qn) return 100;
        double hit = 0; int miss = 0;
        for (int i = 0; i < q.Length; i++)
        {
            var w = q[i]; bool num = char.IsDigit(w[0]), last = i == q.Length - 1;
            double h = n.Contains(w) ? 1 : num ? 0 : n.Any(x => x.StartsWith(w, StringComparison.Ordinal) && (last || w.Length >= 3)) ? 0.9 : n.Any(x => Near(w, x)) ? 0.7 : 0;
            hit += h; if (h == 0) miss++;
        }
        double part = hit / q.Length;
        if (string.Concat(n).Contains(qn, StringComparison.Ordinal) && qn.Length >= 4) { part = Math.Max(part, 0.95); miss = 0; }   // ("mega man" for "MegaMan")
        if (part < 0.6 || hit < 0.7) return 0;
        double more = Math.Min(12, (n.Length - q.Length) * 1.5) - (n[0] == q[0] ? 4 : 0);   // (nothing more in the name than what was asked first)
        return miss == 0 ? Math.Max(50, part * 80 - more) : Math.Clamp(part * 40 - more, 1, 49);
    }

    // ---------------- the covers of a name
    static string Version(string name) => name.Contains("(USA") ? Lang.Tr("أمريكا", "USA") : name.Contains("(World") ? Lang.Tr("عالمي", "World") : name.Contains("(Europe") ? Lang.Tr("أوروبا", "Europe") : name.Contains("(Japan") ? Lang.Tr("اليابان", "Japan") : "";
    /// the covers that fit what was written, the likest first (one a game first, then their other versions), at most max. Never throws:
    /// failed: libretro's list could not be read. database: LaunchBox's too (LbIndex.Make before)
    public static (List<Choice> list, bool failed) Search(string sys, string text, int max, bool database)
    {
        var q = Words(text); var qn = string.Concat(q); if (q.Length == 0) return (new(), false);
        var games = new Dictionary<string, (double fit, List<Choice> l)>(); bool failed = false;
        void Add(string name, double fit, IEnumerable<Choice> l)
        {
            var k = string.Concat(Words(name)); if (!games.TryGetValue(k, out var g)) g = (fit, new()); g.fit = Math.Max(g.fit, fit);
            foreach (var c in l) if (!g.l.Any(x => x.Cover == c.Cover)) g.l.Add(c);
            games[k] = g;
        }
        if (Media.HasLibrary(sys))
        {
            var (index, no) = Media.Library(sys); failed = no;
            foreach (var l in index.Values) { double f = l.Max(x => Fit(q, qn, x.name)); if (f > 0) Add(l[0].name, f + 5, Libretro(l)); }   // (the real games before LaunchBox's: it has the fans' copies too)
        }
        if (database)
            foreach (var g in LbIndex.Of(sys)) { double f = g.Names.Max(n => Fit(q, qn, n)); if (f > 0) Add(g.Name, f, LaunchBox(g)); }
        bool whole = games.Values.Any(g => g.fit >= 55 || g.fit >= 50 && g.l.Count > 0);   // (one has every word: the half ones are only in the way)
        var found = games.Values.Where(g => g.l.Count > 0 && (!whole || g.fit >= 50)).OrderByDescending(g => g.fit).ThenBy(g => g.l[0].Name.Length).ToList();
        var first = found.Take(max).Select(g => g.l[0]).ToList();
        // few games: their other covers after them (another region's, a fan's), in turn
        for (int i = 1; first.Count < max && found.Any(g => g.l.Count > i); i++) foreach (var g in found.Where(g => g.l.Count > i)) if (first.Count < max) first.Add(g.l[i]);
        return (first, failed);
    }
    static IEnumerable<Choice> Libretro(List<(string repo, string name)> l)
    {
        var best = Media.Best(l).ToList();
        return best.Take(5).Select(p => new Choice { Name = Regex.Replace(p.name, @"\s*\([^)]*\)", "").Trim(), Note = Version(p.name), Cover = Media.Url(p, "covers"), Shots = best.Prepend(p).Distinct().Take(4).Select(x => Media.Url(x, "screenshots")).ToList(), Titles = best.Prepend(p).Distinct().Take(4).Select(x => Media.Url(x, "titlescreens")).ToList() });
    }
    static IEnumerable<Choice> LaunchBox(LbIndex.Game g) => g.Of("covers").Take(5).Select(p => new Choice
    { Name = g.Name, Cover = p.Url, Shots = g.Of("screenshots").Take(2).Select(x => x.Url).ToList(), Titles = g.Of("titlescreens").Take(2).Select(x => x.Url).ToList() });

    /// the right covers of a game by its names, the best first: libretro's, then LaunchBox's; none: neither knows it
    public static List<Choice> Right(IEnumerable<string> names, Dictionary<string, List<(string repo, string name)>>? index, LbIndex.Names? lb)
    {
        var keys = names.Select(Media.Norm).Where(k => k != "").Distinct().ToList(); var l = new List<Choice>();
        if (index != null && Media.PickAll(index, keys) is { Count: > 0 } p) l.AddRange(Libretro(p));
        if (lb?.Find(names) is { } g)
        {
            var more = LaunchBox(g).ToList(); if (more.Count > 0) foreach (var c in l) { c.Shots.AddRange(more[0].Shots); c.Titles.AddRange(more[0].Titles); }
            l.AddRange(more);
        }
        return l;
    }

    /// a cover to look at, kept a while in ~/.cache (null: it could not be had)
    public static string? Look(string url)
    {
        try
        {
            var dir = Path.Combine(Paths.Home, ".cache", "oasis-play", "looks"); Directory.CreateDirectory(dir);
            var f = Path.Combine(dir, Media.PictureId(System.Text.Encoding.UTF8.GetBytes(url)) + ".img");
            if (File.Exists(f)) { try { if (File.GetLastWriteTime(f) < DateTime.Now.AddDays(-1)) File.SetLastWriteTime(f, DateTime.Now); } catch { } return f; }
            var mine = f + "." + Guid.NewGuid().ToString("N")[..6];   // (two asking for the same one at once)
            if (Media.FetchUrl(url, mine) != true) return File.Exists(f) ? f : null;
            try { File.Move(mine, f, false); } catch (IOException) when (File.Exists(f)) { try { File.Delete(mine); } catch { } }   // (the other one was first)
            return f;
        }
        catch { return null; }
    }
    /// those of last week out again
    public static void Tidy()
    {
        try { foreach (var f in Directory.GetFiles(Path.Combine(Paths.Home, ".cache", "oasis-play", "looks"))) if (File.GetLastWriteTime(f) < DateTime.Now.AddDays(-7)) File.Delete(f); } catch { }
    }

    /// this cover for this game: the cover, and that game's own screenshot and title screen, in place of what it has (kept in Backup). false:
    /// no internet, nothing changed. A kind that game has no picture of: what is there stays when keepOthers, else it goes
    public static bool Put(string sys, string rel, Choice c, bool keepOthers = false)
    {
        var tmp = Path.Combine(Path.GetTempPath(), "oasis-pictures-" + Guid.NewGuid().ToString("N")[..8]); Directory.CreateDirectory(tmp);
        try
        {
            if (Look(c.Cover) is not { } pic) return false;
            File.Copy(pic, Path.Combine(tmp, "covers" + Type(pic))); var kinds = new List<string> { "covers" };
            foreach (var (kind, urls) in new[] { ("screenshots", c.Shots), ("titlescreens", c.Titles) })
            {
                bool got = false, failed = false;
                foreach (var u in urls.Take(6)) { var r = Media.FetchUrl(u, Path.Combine(tmp, kind + ".new")); if (r == true) { got = true; break; } failed |= r == null; }
                if (got) { var f = Path.Combine(tmp, kind + ".new"); File.Move(f, Path.Combine(tmp, kind + Type(f))); }
                if (got || !keepOthers && !failed) kinds.Add(kind);
            }
            CoverFix.Swap(sys, rel, kinds, tmp); Ui.Log($"cover: {sys}/{rel}: now \"{c.Name}\" {c.Cover}"); return true;
        }
        finally { try { Directory.Delete(tmp, true); } catch { } }
    }
    static string Type(string f) { using var s = File.OpenRead(f); return s.ReadByte() == 0x89 ? ".png" : ".jpg"; }
}
