// One game's wrong pictures (the game's page: «الغلاف غلط؟», Library/LibraryCover.cs): its cover, screenshot and title screen looked for
// again, only on its own system (libretro-thumbnails, then LaunchBox for what that has not), with the matching that never drops a
// subtitle (Media.Close). The new ones are fetched first into a folder of their own: no internet, nothing changes. Then the game's old
// pictures are moved (never deleted) to Backup/replaced-pictures/<when>/<system>/..., and the new ones go in their place; none found: the
// game shows its name instead of a wrong cover. The multiplayer list's copy and the clean original an Arabic copy's cover goes over
// (Backup/arabic-covers, GameList.Labels / arabic-copies.ps1) follow. Windows and Linux the same (no PowerShell).
using System.Xml.Linq;

namespace OasisPlay.Setup;

public static class CoverFix
{
    static string EsData => Path.Combine(Paths.Root, "ES-DE", "ES-DE");
    static string MediaDir => Path.Combine(EsData, "downloaded_media");
    static readonly string[] Kinds = { "covers", "screenshots", "titlescreens" };
    /// got: the kinds that came; found: what it was found as ("" nothing); failed: no internet (nothing changed); moved: the old pictures kept there
    public record Result(List<string> got, string found, bool failed, string? moved);

    /// the game's own system and its path in that system's list ("sub/name.ext"): a game of the multiplayer list is a small file named
    /// "<system> - <its path without its type, / as ' ~ '>.mp" (GameList.MultiplayerList, build-esde.ps1)
    public static (string sys, string rel)? Own(string listName, string rel)
    {
        rel = rel.StartsWith("./") ? rel[2..] : rel;
        if (listName != "multiplayer") return (listName, rel);
        var f = Path.GetFileNameWithoutExtension(rel); int dash = f.IndexOf(" - ", StringComparison.Ordinal); if (dash <= 0) return null;
        var sys = f[..dash]; var noExt = f[(dash + 3)..].Replace(" ~ ", "/");
        var gl = Path.Combine(EsData, "gamelists", sys, "gamelist.xml");
        try
        {
            foreach (var e in XDocument.Load(gl).Root!.Elements("game"))
            {
                var p = ((string?)e.Element("path") ?? "").TrimStart('.', '/');
                if (Path.ChangeExtension(p, null) == noExt) return (sys, p);
            }
        }
        catch { }
        return null;
    }

    /// the pictures looked for again and put in place of the old ones. say(en, ar): what it is doing
    public static Result Again(string sys, string rel, Action<string, string>? say = null) => Look(sys, rel, say, false);
    /// a game with no cover: looked for the same way, and only the kinds it has no picture of are put in (NewCovers.cs). The game database is
    /// not downloaded again for it while the one here is not older than a month and a half
    public static Result Missing(string sys, string rel) => Look(sys, rel, null, true);
    /// is there a picture of this kind for the game (a real one, not a failed download)
    internal static bool Has(string sys, string rel, string kind) => Media.HasPicture(Path.Combine(MediaDir, sys, kind, Path.GetDirectoryName(rel) ?? ""), Path.GetFileNameWithoutExtension(rel));
    static Result Look(string sys, string rel, Action<string, string>? say, bool missing)
    {
        int days = missing ? 45 : 7;
        var leaf = Path.GetFileName(rel);
        string? listName = null;
        try { listName = (string?)XDocument.Load(Path.Combine(EsData, "gamelists", sys, "gamelist.xml")).Root!.Elements("game").FirstOrDefault(e => ((string?)e.Element("path") ?? "").TrimStart('.', '/') == rel)?.Element("name"); } catch { }
        if (listName != null && listName.IndexOf(" · ", StringComparison.Ordinal) is > 0 and var dot) listName = listName[..dot];   // (the Arabic name the Arabic lists add after it)
        // the names to look for: one the person wrote (Game files: "Cover and info"), the list's, the file's
        var names = new[] { Media.OwnNames().GetValueOrDefault($"{sys}|{leaf}"), listName, Media.Base(leaf) }.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!).ToList();
        var tmp = Path.Combine(Path.GetTempPath(), "oasis-pictures-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            say?.Invoke("Looking for its cover on its own system", "جاري البحث عن غلافها في جهازها");
            // libretro has none, or only the plain game's for an edition ("... Gold Edition"): the right one of LaunchBox's (as the check of the covers does)
            try
            {
                Dictionary<string, List<(string repo, string name)>>? index = null; bool no = false; if (Media.HasLibrary(sys)) (index, no) = Media.Library(sys);
                if (!no && GameList.Platforms.ContainsKey(sys) && CoverFind.AskLaunchBox(names, index))
                {
                    LbIndex.Make(say, days); var to = CoverFind.Right(names, index, new LbIndex.Names(sys));
                    if (to.Count > 0 && to[0].Class != "") foreach (var c in CoverFind.Cleanest(to).Take(4)) if (CoverFind.Put(sys, rel, c, missing: missing)) return new(new() { "covers" }, c.Name, false, null);
                }
            }
            catch (Exception x) { Ui.Log($"cover fix: {sys}/{rel}: {x.Message}"); }   // (no internet: said below)
            var (got, found, failed) = Media.OneGame(sys, names, tmp);
            if (missing && failed && got.Count == 0) return new(got, found, true, null);   // (no internet: next time, not after one more long wait)
            var need = Kinds.Where(k => !got.Contains(k)).ToList();
            if (need.Count > 0 && (!missing || need.Contains("covers")))
            {
                var (more, lbFound, lbFailed) = GameList.OneGamePictures(sys, names, need, tmp, say, days: days);
                got.AddRange(more); if (found == "" && lbFound != "") found = lbFound; failed |= lbFailed;
            }
            Ui.Log($"cover fix: {sys}/{rel}: looked for {string.Join(" / ", names)}: {(found == "" ? "nothing" : found)} ({string.Join(",", got)}){(failed ? ", a list could not be read" : "")}");
            if (missing)
            {
                if (got.Count > 0) lock (Gate) Swap(sys, rel, got.Where(k => !Has(sys, rel, k)).ToList(), tmp);
                return new(got, found, failed && !got.Contains("covers"), null);
            }
            if (got.Count == 0 && failed) return new(got, found, true, null);   // (no internet: the old pictures stay as they are)
            say?.Invoke("Putting the pictures in", "جاري تركيب الصور");
            var moved = Swap(sys, rel, Kinds, tmp);
            return new(got, found, false, moved);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
    }

    /// only the cover away (still wrong after looking again): the game shows its name instead
    public static string? NoCover(string sys, string rel) => Swap(sys, rel, new[] { "covers" }, null);

    // ---------------- the check of the old covers (OldCovers.cs)
    static string Arabic(string sys, string kind, string b) => Path.Combine(Paths.Root, "Backup", "arabic-covers", sys, kind, b + ".png");
    /// each file of a system's list and its name there (without the Arabic name added after it)
    internal static Dictionary<string, string> ListNames(string sys)
    {
        var d = new Dictionary<string, string>();
        try
        {
            foreach (var e in XDocument.Load(Path.Combine(EsData, "gamelists", sys, "gamelist.xml")).Root!.Elements("game"))
            {
                var n = (string?)e.Element("name") ?? ""; if (n.IndexOf(" · ", StringComparison.Ordinal) is > 0 and var dot) n = n[..dot];
                d[((string?)e.Element("path") ?? "").Replace("./", "")] = n;
            }
        }
        catch { }
        return d;
    }
    /// the game's pictures of this kind that are this very picture (byte for byte); one with a label drawn on it (a translated copy) is known by its clean original
    internal static List<string> Same(string sys, string kind, string b, string pic)
    {
        var want = File.ReadAllBytes(pic); bool Is(string f) { try { return new FileInfo(f).Length == want.Length && File.ReadAllBytes(f).AsSpan().SequenceEqual(want); } catch { return false; } }
        var files = Pics.Files(Path.Combine(MediaDir, sys, kind), b); var orig = Arabic(sys, kind, b);
        if (File.Exists(orig)) return Is(orig) ? files.Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).ToList() : new();
        return files.Where(Is).ToList();
    }
    /// another real picture of this kind beside those
    internal static bool Other(string sys, string kind, string b, List<string> bad) => Pics.Files(Path.Combine(MediaDir, sys, kind), b).Any(f => !bad.Contains(f) && Media.IsPictureFile(f));
    /// the wrong pictures (by kind) away, the new ones in from (<kind>.<type>) in their place; a kind with a right one beside the wrong one loses only the wrong one
    internal static void Replace(string sys, string file, Dictionary<string, List<string>> bad, string from)
    {
        var b = Path.GetFileNameWithoutExtension(file); var whole = new List<string>(); var beside = new List<(string kind, string file)>();
        foreach (var (kind, files) in bad) if (Other(sys, kind, b, files)) beside.AddRange(files.Select(f => (kind, f))); else whole.Add(kind);
        if (whole.Count > 0) Swap(sys, file, whole, from);
        foreach (var (kind, f) in beside)
        {
            var to = Path.Combine(Paths.Root, "Backup", "replaced-pictures", DateTime.Now.ToString("yyyyMMdd-HHmmss"), sys, kind); Directory.CreateDirectory(to);
            File.Move(f, Path.Combine(to, Path.GetFileName(f)), true); Ui.Log($"cover fix: {sys}/{file}: the wrong one of two is in {to}");
            // the multiplayer list's copy of it
            var mm = Path.Combine(MediaDir, "multiplayer", kind); var mp = $"{sys} - {b}"; var mine = Pics.Find(Path.Combine(MediaDir, sys, kind), b);
            var old = Pics.Files(mm, mp); if (old.Count == 0 || mine == null) continue;
            foreach (var o in old) File.Delete(o);
            File.Copy(mine, Path.Combine(mm, mp + Path.GetExtension(mine)), true);
        }
    }

    /// these kinds of the game's pictures moved to the backup, and the new ones (from: <kind>.<type>) put in; the folder they went to
    internal static readonly object Gate = new();   // one at a time changes a game's pictures
    internal static string? Swap(string sys, string rel, IEnumerable<string> kinds, string? from) { lock (Gate) return SwapNow(sys, rel, kinds, from); }
    static string? SwapNow(string sys, string rel, IEnumerable<string> kinds, string? from)
    {
        var sub = Path.GetDirectoryName(rel) ?? ""; var b = Path.GetFileNameWithoutExtension(rel); var noExt = Path.ChangeExtension(rel, null)!;
        var bk = Path.Combine(Paths.Root, "Backup", "replaced-pictures", DateTime.Now.ToString("yyyyMMdd-HHmmss")); bool any = false;
        var arabic = Path.Combine(Paths.Root, "Backup", "arabic-covers", sys);
        // (an old green band goes out of the picture first, while its note still says it is there)
        if (sub == "" && Path.Combine(arabic, "state", b + ".txt") is var note && File.Exists(note) && !File.ReadAllText(note).StartsWith("v3")) GameList.Labels(Ui.Log, (sys, b));
        // in the multiplayer list too: its pictures are copies of these (links on Windows), made again here
        var mp = $"{sys} - {noExt.Replace("/", " ~ ")}"; bool inMp = false;
        try { var mgl = Path.Combine(EsData, "gamelists", "multiplayer", "gamelist.xml"); inMp = File.Exists(mgl) && XDocument.Load(mgl).Root!.Elements("game").Any(e => (string?)e.Element("path") == $"./{mp}.mp"); } catch { }
        void Keep(string file, string under)
        {
            var to = Path.Combine(bk, under, Path.GetFileName(file)); Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Move(file, File.Exists(to) ? to + "." + Guid.NewGuid().ToString("N")[..4] : to); any = true;
        }
        foreach (var k in kinds)
        {
            var dir = Path.Combine(MediaDir, sys, k, sub);
            foreach (var f in Pics.Files(dir, b)) Keep(f, Path.Combine(sys, k, sub));
            var mm = Path.Combine(MediaDir, "multiplayer", k);
            foreach (var f in Pics.Files(mm, mp)) { try { File.Delete(f); } catch { } }   // (a link to the system's: made again below)
            var orig = Path.Combine(arabic, k, b + ".png"); bool labelled = sub == "" && File.Exists(orig);
            if (labelled) Keep(orig, Path.Combine("arabic-covers", sys, k));
            var nw = !Directory.Exists(from) ? null : Directory.GetFiles(from, k + ".*").FirstOrDefault(f => !f.EndsWith(".part") && Media.IsPictureFile(f));
            if (nw == null) continue;
            Directory.CreateDirectory(dir); var dest = Path.Combine(dir, b + Path.GetExtension(nw)); File.Move(nw, dest, true);
            if (inMp) { Directory.CreateDirectory(mm); try { File.Copy(dest, Path.Combine(mm, mp + Path.GetExtension(dest)), true); } catch { } }
            if (labelled) { Directory.CreateDirectory(Path.GetDirectoryName(orig)!); File.Copy(dest, orig, true); }   // (an Arabic copy's own cover goes over it: below)
        }
        // an Arabic copy's own cover goes over the new one at once (and over its copy in the multiplayer list)
        if (sub == "") try
        {
            var st = Path.Combine(arabic, "state", b + ".txt"); if (File.Exists(st)) File.Delete(st);
            var mm = Path.Combine(MediaDir, "multiplayer", "covers");
            if (GameList.Labels(Ui.Log, (sys, b)).Count > 0 && inMp && Pics.Find(Path.Combine(MediaDir, sys, "covers"), b) is { } now)
            {
                foreach (var f in Pics.Files(mm, mp)) File.Delete(f);
                Directory.CreateDirectory(mm); File.Copy(now, Path.Combine(mm, mp + Path.GetExtension(now)), true);
            }
        }
        catch (Exception x) { Ui.Log("cover fix: label: " + x.Message); }
        Ui.Log($"cover fix: {sys}/{rel}: {(any ? "the old pictures are in " + bk : "no old pictures")}");
        return any ? bk : null;
    }
}
