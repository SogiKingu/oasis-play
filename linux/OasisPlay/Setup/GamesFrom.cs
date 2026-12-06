// The games of a program used before (EmuDeck, RetroDECK, ES-DE: Existing.cs), as the person chose in the setup:
//   keep   read where they are (the games folder is theirs; a link per system, GameFolders)
//   copy   copied into the new games folder, a folder per system with our names; theirs stays as it was
//   move   moved there (same drive: renamed in place, fast; another drive: copied, then the original deleted)
// What was done is kept in <root>/Tools/games-from.json { kind, source, name, when, items: [{ from, to }] }, so Settings can go back:
//   revert-copy  the games are read from their folder again, and the copies go to the trash
//   revert-move  every game goes back where it was, then the same as "keep"
// Windows: installer/GamesFrom.ps1, the same rules and the same file.
using System.Text.Json.Nodes;

namespace OasisPlay.Setup;

public static class GamesFrom
{
    public record Item(string From, string To);
    public record Record(string Kind, string Source, string Name, List<Item> Items);
    static string FileOf(string root) => Path.Combine(root, "Tools", "games-from.json");
    // notes EmuDeck and ES-DE keep in every system folder: not games, left where they are
    static readonly HashSet<string> Notes = new(StringComparer.OrdinalIgnoreCase) { "systeminfo.txt", "metadata.txt", "systems.txt", "readme.txt", "roms.txt", "pfx.txt" };

    public static Record? Read(string root)
    {
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(FileOf(root)))!;
            var items = j["items"]?.AsArray().Select(x => new Item((string)x!["from"]!, (string)x["to"]!)).ToList() ?? new();
            return new Record((string?)j["kind"] ?? "", (string?)j["source"] ?? "", (string?)j["name"] ?? "", items);
        }
        catch { return null; }
    }
    public static void Write(string root, Record r)
    {
        var o = new JsonObject { ["kind"] = r.Kind, ["source"] = r.Source, ["name"] = r.Name, ["when"] = DateTime.Now.ToString("s"), ["items"] = new JsonArray(r.Items.Select(i => (JsonNode)new JsonObject { ["from"] = i.From, ["to"] = i.To }).ToArray()) };
        Directory.CreateDirectory(Path.GetDirectoryName(FileOf(root))!); File.WriteAllText(FileOf(root), o.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }
    static Dictionary<string, string> Folders(JsonArray catalog) => catalog.SelectMany(e => e!["systems"]!.AsArray()).GroupBy(s => (string)s!["id"]!).ToDictionary(g => g.Key, g => (string)g.First()!["folder"]!);

    /// their folder for each of our system folders (read where they are: "keep", and after going back)
    public static Dictionary<string, string> MapFor(string source, JsonArray catalog)
    {
        var names = Folders(catalog); var map = new Dictionary<string, string>();
        // (EmuDeck has several folders for one system, most of them empty: snes and sfc, nes and famicom; the one with the most games wins)
        foreach (var f in GameDetect.Scan(source).Folders.Where(f => f.System != null && f.How is not ("skip" or "empty") && f.Games > 0).OrderByDescending(f => f.Games))
            if (names.TryGetValue(f.System!, out var n) && !map.ContainsKey(n)) map[n] = f.Path;
        return map;
    }

    /// copy or move every system folder's games into games/<our folder name>; returns how many games and the record
    public static int Bring(string kind, string source, string name, string games, string root, JsonArray catalog, Action<string> log)
    {
        var names = Folders(catalog); int n = 0, skipped = 0;
        // a copy or a move done before from the same folder: its games stay in the record (the way back takes all of them)
        var items = Read(root) is { } old && old.Kind == kind && old.Source == source ? new List<Item>(old.Items) : new List<Item>();
        var scan = GameDetect.Scan(source);
        foreach (var f in scan.Folders.Where(f => f.System != null && f.How is not ("skip" or "empty") && f.Games > 0))
        {
            if (!names.TryGetValue(f.System!, out var ours)) continue;
            var dest = Path.Combine(games, ours); Directory.CreateDirectory(dest); int here = 0;
            foreach (var e in Directory.EnumerateFileSystemEntries(f.Path).ToList())
            {
                var nm = Path.GetFileName(e); if (Notes.Contains(nm)) continue;
                var to = Path.Combine(dest, nm);
                if (File.Exists(to) || Directory.Exists(to)) { skipped++; continue; }   // (already there: never overwritten)
                try { if (kind == "move") MoveAny(e, to); else CopyAny(e, to); items.Add(new Item(e, to)); here++; }
                catch (Exception x) { log($"   {nm}: {x.Message}"); }
            }
            n += here; log($"   {(kind == "move" ? "moved" : "copied")} {f.Name} -> {ours}: {here}");
        }
        if (scan.Loose.Count > 0) log($"   {scan.Loose.Count} games outside the system folders: left where they are");
        if (skipped > 0) log($"   {skipped} already in the games folder: left as they are");
        Write(root, new Record(kind, source, name, items));
        return n;
    }

    /// back to how it was before the copy or the move; the games are then read from their own folder again
    public static void Revert(string root, Action<string> log)
    {
        var r = Read(root); if (r == null) return;
        int n = 0;
        foreach (var i in Enumerable.Reverse(r.Items))
        {
            try
            {
                if (r.Kind == "move") { if ((File.Exists(i.To) || Directory.Exists(i.To)) && !File.Exists(i.From) && !Directory.Exists(i.From)) { Directory.CreateDirectory(Path.GetDirectoryName(i.From)!); MoveAny(i.To, i.From); n++; } }
                else if (r.Kind == "copy" && (File.Exists(i.To) || Directory.Exists(i.To)) && (File.Exists(i.From) || Directory.Exists(i.From))) { GameFilesWindow.Trash(i.To); n++; }   // (only when the original is still there)
            }
            catch (Exception x) { log($"   {Path.GetFileName(i.To)}: {x.Message}"); }
        }
        log(r.Kind == "move" ? $"   {n} games moved back to {r.Source}" : $"   {n} copies to the trash; the games are read from {r.Source} again");
        Write(root, new Record("keep", r.Source, r.Name, new()));
    }

    // the same file system (its device number): a rename is enough; another drive: copy, then delete
    static bool SameDrive(string a, string b) { var x = Stat(a); return x != "" && x == Stat(Path.GetDirectoryName(b)!); }
    static string Stat(string p) { try { var psi = new System.Diagnostics.ProcessStartInfo("stat", $"-c %d \"{p}\"") { RedirectStandardOutput = true, UseShellExecute = false }; using var pr = System.Diagnostics.Process.Start(psi)!; var o = pr.StandardOutput.ReadToEnd().Trim(); pr.WaitForExit(); return o; } catch { return ""; } }
    static void MoveAny(string from, string to)
    {
        if (SameDrive(from, to)) { if (Directory.Exists(from)) Directory.Move(from, to); else File.Move(from, to); return; }
        CopyAny(from, to); if (Directory.Exists(from)) Directory.Delete(from, true); else File.Delete(from);
    }
    static void CopyAny(string from, string to)
    {
        if (File.Exists(from)) { File.Copy(from, to); File.SetLastWriteTimeUtc(to, File.GetLastWriteTimeUtc(from)); return; }
        Directory.CreateDirectory(to);
        foreach (var e in Directory.EnumerateFileSystemEntries(from)) CopyAny(e, Path.Combine(to, Path.GetFileName(e)));
    }
}
