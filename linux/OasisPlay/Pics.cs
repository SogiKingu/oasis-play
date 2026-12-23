// A game's pictures by its file's name (ES-DE/ES-DE/downloaded_media/<system>/<kind>/<sub folder>/<game>.png | .jpg | .webp). The very same
// name first, then the same name in other letters: a game's file can change them ("Resident Evil Code" / "RESIDENT EVIL CODE", a .game file
// made again) while its pictures keep the old ones. The same on Windows and Linux, whatever the disk thinks of capitals.
namespace OasisPlay;

public static class Pics
{
    public static readonly string[] Types = { ".png", ".jpg", ".webp" };
    /// every file of this game in this folder, of any type (b: its name without the type)
    public static List<string> Files(string dir, string b)
    {
        if (!Directory.Exists(dir)) return new();
        var l = Directory.EnumerateFiles(dir).Where(f => Path.GetFileNameWithoutExtension(f).Equals(b, StringComparison.OrdinalIgnoreCase)).ToList();
        if (OperatingSystem.IsWindows()) return l;
        var same = l.Where(f => Path.GetFileNameWithoutExtension(f) == b).ToList(); return same.Count > 0 ? same : l;   // (Linux: two files can differ by capitals only)
    }
    /// the game's picture in this folder, null when it has none
    public static string? Find(string dir, string b)
    {
        try
        {
            var l = Files(dir, b); if (l.Count == 0) return null;
            foreach (bool same in new[] { true, false })
                foreach (var e in Types)
                    if (l.FirstOrDefault(f => (!same || Path.GetFileNameWithoutExtension(f) == b) && Path.GetExtension(f).Equals(e, StringComparison.OrdinalIgnoreCase)) is { } p) return p;
        }
        catch { }
        return null;
    }
    /// letters and numbers only, small: the same name written another way
    static string Plain(string s) => new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    /// the name this game's cover already has, when it is the same name written another way; else the name as it is
    public static string NameOfCover(string coversDir, string name)
    {
        try { var k = Plain(name); if (k != "" && Directory.Exists(coversDir) && Directory.EnumerateFiles(coversDir).Where(f => Types.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(f => Path.GetFileNameWithoutExtension(f)).FirstOrDefault(b => Plain(b) == k) is { } b) return b; }
        catch { }
        return name;
    }
}
