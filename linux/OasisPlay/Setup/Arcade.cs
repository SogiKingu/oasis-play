// Arcade games (FBNeo). A game's file has a short name that must stay as it is ("tekken3.zip"): its real name, the game it is a version of and
// the system file it needs come from FBNeo's own list (arcade.txt, made by data/tools/fbneo-games.py; arcade.ps1 reads the same one).
//   Name      the name to show and to look for pictures and information by
//   IsSystem  a system file (neogeo.zip): not a game, never in the lists
//   Double    another version of a game that is there too, by the same name
//   Lack      before a game starts: a game the emulator does not know, or a file that is missing beside it
using System.IO.Compression;
using System.Reflection;
using System.Text.Json.Nodes;

namespace OasisPlay.Setup;

public static class Arcade
{
    public const string System = "arcade";
    record Row(string Title, string Parent, string ParentCrc, string Bios, string BiosCrc);
    static readonly Lazy<Dictionary<string, Row?>> rows = new(Read);   // (null: a system file)
    static Dictionary<string, Row?> Read()
    {
        var d = new Dictionary<string, Row?>(StringComparer.OrdinalIgnoreCase);
        try
        {
            // (Linux: in this program; Windows: beside it and its scripts, in the setup's package too)
            var f = new[] { AppContext.BaseDirectory, Path.Combine(Paths.Root, "Tools", "GameLauncher") }.Select(d => Path.Combine(d, "arcade.txt")).FirstOrDefault(File.Exists);
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("arcade.txt") ?? (f != null ? File.OpenRead(f) : null);
            if (s == null) { Ui.Log("arcade: no list of the games"); return d; }
            using var r = new StreamReader(s);
            while (r.ReadLine() is { } l) { var p = l.Split('|'); string At(int i) => p.Length > i ? p[i] : ""; if (p.Length > 1) d[p[0]] = p[1] == "*" ? null : new(p[1], At(2), At(3), At(4), At(5)); }
        }
        catch (Exception e) { Ui.Log("arcade: the list: " + e.Message); }
        return d;
    }
    static bool Packed(string file) => Path.GetExtension(file).ToLowerInvariant() is ".zip" or ".7z";
    static Row? Of(string file) => Packed(file) && rows.Value.TryGetValue(Path.GetFileNameWithoutExtension(file), out var r) ? r : null;
    public static bool IsSystem(string file) => Packed(file) && rows.Value.TryGetValue(Path.GetFileNameWithoutExtension(file), out var r) && r == null;
    /// as the list has it ("Tekken 3 (World, TET2/VER.E1)"), to look for its pictures by; null: not an arcade game, or not known
    public static string? Full(string file) => Of(file)?.Title;
    /// the name shown ("Tekken 3")
    public static string? Name(string file) => Of(file) is { } r ? GameList.Clean(r.Title.Split(" / ")[0]) : null;
    /// a version of a game whose own file is there too, by the same name ("tekken3a" beside "tekken3"): the game is listed once
    public static bool Double(string file, ICollection<string> bases) => Of(file) is { Parent: not "" } r && bases.Contains(r.Parent) && Name(file) == Name(r.Parent + ".zip");
    /// is this file an arcade game by what is in it? (the names are short and common: "1942.zip" can be an NES game)
    public static bool Is(string file)
    {
        if (Of(file) == null) return false; if (Path.GetExtension(file).ToLowerInvariant() != ".zip") return true;
        try { using var z = ZipFile.OpenRead(file); return !z.Entries.Any(e => e.Name != "" && GameDetect.OneSystem(Path.GetExtension(e.Name))); } catch { return false; }
    }

    // ---------------- before a game starts
    static string Dir => Path.Combine(Paths.Root, "BIOS", "RetroArch", "fbneo");
    static bool Beside(string rom, string name) => new[] { Path.GetDirectoryName(rom)!, Dir }.Any(d => File.Exists(Path.Combine(d, name + ".zip")) || File.Exists(Path.Combine(d, name + ".7z")));
    static bool Has(string rom, string crc)
    {
        if (crc == "" || Path.GetExtension(rom).ToLowerInvariant() != ".zip") return true;   // (a .7z is not read: the emulator says)
        try { uint c = Convert.ToUInt32(crc, 16); using var z = ZipFile.OpenRead(rom); return z.Entries.Any(e => e.Crc32 == c); } catch { return true; }
    }
    static string Here(string rom) => Path.GetRelativePath(Paths.Root, Path.GetDirectoryName(rom)!).Replace('/', '\\');
    /// what is missing, as an item of the catalog ("unknown": the emulator does not have this game), or null
    public static JsonNode? Lack(string rom)
    {
        if (!Packed(rom) || rows.Value.Count == 0) return null; var name = Path.GetFileNameWithoutExtension(rom);
        if (!rows.Value.TryGetValue(name, out var r)) return new JsonObject { ["id"] = "unknown", ["label"] = "محاكي الأركيد ما يعرف هذا الملف", ["label_en"] = "The arcade emulator does not know this file", ["example"] = Path.GetFileName(rom), ["dest"] = Here(rom) };
        if (r == null) return null;
        foreach (var (need, crc) in new[] { (r.Bios, r.BiosCrc), (r.Parent, r.ParentCrc) })
            if (need != "" && !Beside(rom, need) && !Has(rom, crc))
                return new JsonObject { ["id"] = "arcade", ["label"] = $"ملف {need}.zip", ["label_en"] = $"file {need}.zip", ["example"] = need + ".zip", ["dest"] = Here(rom) };
        return null;
    }
    /// the window's words for it (title and text, English and Arabic): these are not files of a console
    public static (string, string, string, string)? Words(JsonNode miss, string folder)
    {
        var file = (string?)miss["example"] ?? ""; string where = $"\u2066\u200E{folder}\u2069", f = $"\u2066{file}\u2069";
        return (string?)miss["id"] switch
        {
            "arcade" => ($"This game needs another file: {file}", $"اللعبة تحتاج ملف ثاني: {f}", $"Some arcade games share their files, and this one is not whole without it. Put it beside the game as it is, still zipped.\nWhere: {folder}",
                $"بعض ألعاب الأركيد تتشارك ملفاتها، وهذي ما تكمل بدونه. حطه جنب اللعبة مثل ما هو، بدون ما تفك ضغطه.\nمكانه: {where}"),
            "unknown" => ("The arcade emulator does not know this game", "محاكي الأركيد ما يعرف هذي اللعبة", $"It knows a game by its file's short name, like tekken3.zip. If you renamed {file}, give it its first name back. If not, this game is not one the emulator plays.",
                $"يعرف اللعبة من اسم ملفها القصير، مثل \u2066tekken3.zip\u2069. لو غيّرت اسم {f} رجّع له اسمه الأول. ولو ما غيّرته، فهذي اللعبة مو من ألعاب المحاكي."),
            _ => null,
        };
    }
}
