// One game's wrong pictures (the game's page: «الغلاف غلط؟», Library/LibraryCover.cs): its cover, screenshot and title screen looked for
// again, only on its own system (libretro-thumbnails, then LaunchBox for what that has not), with the matching that never drops a
// subtitle (Media.Close). The new ones are fetched first into a folder of their own: no internet, nothing changes. Then the game's old
// pictures are moved (never deleted) to Backup/replaced-pictures/<when>/<system>/..., and the new ones go in their place; none found: the
// game shows its name instead of a wrong cover. The multiplayer list's copy and the clean original a translated copy's label is made from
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
    public static Result Again(string sys, string rel, Action<string, string>? say = null)
    {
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
            var (got, found, failed) = Media.OneGame(sys, names, tmp);
            var need = Kinds.Where(k => !got.Contains(k)).ToList();
            if (need.Count > 0)
            {
                var (more, lbFound, lbFailed) = GameList.OneGamePictures(sys, names, need, tmp, say);
                got.AddRange(more); if (found == "" && lbFound != "") found = lbFound; failed |= lbFailed;
            }
            Ui.Log($"cover fix: {sys}/{rel}: looked for {string.Join(" / ", names)}: {(found == "" ? "nothing" : found)} ({string.Join(",", got)}){(failed ? ", a list could not be read" : "")}");
            if (got.Count == 0 && failed) return new(got, found, true, null);   // (no internet: the old pictures stay as they are)
            say?.Invoke("Putting the pictures in", "جاري تركيب الصور");
            var moved = Swap(sys, rel, Kinds, tmp);
            return new(got, found, false, moved);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
    }

    /// only the cover away (still wrong after looking again): the game shows its name instead
    public static string? NoCover(string sys, string rel) => Swap(sys, rel, new[] { "covers" }, null);

    /// these kinds of the game's pictures moved to the backup, and the new ones (from: <kind>.<type>) put in; the folder they went to
    static string? Swap(string sys, string rel, IEnumerable<string> kinds, string? from)
    {
        var sub = Path.GetDirectoryName(rel) ?? ""; var b = Path.GetFileNameWithoutExtension(rel); var noExt = Path.ChangeExtension(rel, null)!;
        var bk = Path.Combine(Paths.Root, "Backup", "replaced-pictures", DateTime.Now.ToString("yyyyMMdd-HHmmss")); bool any = false;
        var arabic = Path.Combine(Paths.Root, "Backup", "arabic-covers", sys);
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
            if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, b + ".*").Where(f => Path.GetFileNameWithoutExtension(f) == b)) Keep(f, Path.Combine(sys, k, sub));
            var mm = Path.Combine(MediaDir, "multiplayer", k);
            if (Directory.Exists(mm)) foreach (var f in Directory.GetFiles(mm, mp + ".*").Where(f => Path.GetFileNameWithoutExtension(f) == mp)) { try { File.Delete(f); } catch { } }   // (a link to the system's: made again below)
            var orig = Path.Combine(arabic, k, b + ".png"); bool labelled = sub == "" && File.Exists(orig);
            if (labelled) Keep(orig, Path.Combine("arabic-covers", sys, k));
            var nw = from == null ? null : Directory.GetFiles(from, k + ".*").FirstOrDefault(f => !f.EndsWith(".part") && Media.IsPictureFile(f));
            if (nw == null) continue;
            Directory.CreateDirectory(dir); var dest = Path.Combine(dir, b + Path.GetExtension(nw)); File.Move(nw, dest, true);
            if (inMp) { Directory.CreateDirectory(mm); try { File.Copy(dest, Path.Combine(mm, mp + Path.GetExtension(dest)), true); } catch { } }
            if (labelled) { Directory.CreateDirectory(Path.GetDirectoryName(orig)!); File.Copy(dest, orig, true); }   // (the label goes on the new one: below)
        }
        // a translated / modded copy's label is made again on the new cover (now on Linux; Windows at the next start, arabic-copies.ps1)
        if (sub == "") try { var st = Path.Combine(arabic, "state", b + ".txt"); if (File.Exists(st)) { File.Delete(st); if (!OperatingSystem.IsWindows()) GameList.Labels(Ui.Log); } } catch (Exception x) { Ui.Log("cover fix: label: " + x.Message); }
        Ui.Log($"cover fix: {sys}/{rel}: {(any ? "the old pictures are in " + bk : "no old pictures")}");
        return any ? bk : null;
    }
}
