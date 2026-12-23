// The games screen's desert pictures and the consoles' logos (payload/Tools/Themes) on Linux: built into this program, like the icons
// (AppIcons.cs), and put in <root>/Tools/Themes, where Library/Theme.cs and Settings look for them. Inside the program and not beside it in
// the package: a new install, an update put in by an older version (it takes only the files it knows) and "Update and repair" all bring them.
// Windows has them as files in its own package.
using System.Reflection;
using System.Security.Cryptography;

namespace OasisPlay.Setup;

public static class ThemeFiles
{
    const string Pre = "theme-files/";
    static readonly Assembly Asm = Assembly.GetExecutingAssembly();
    /// "desert/logos/ps2.png" ... ("/" whatever built it: MSBuild writes the folder with the building system's own separator)
    static Dictionary<string, string> Names => names ??= Find();
    static Dictionary<string, string> Find()
    {
        var all = Asm.GetManifestResourceNames(); var d = all.Where(n => n.StartsWith(Pre)).ToDictionary(n => n[Pre.Length..].Replace('\\', '/'), n => n);
        if (d.Count > 0) foreach (var n in all.Where(n => n.StartsWith("themes/"))) d[Path.GetFileNameWithoutExtension(n) + "/theme.json"] = n;   // (Theme.cs reads the same two)
        return d;
    }
    static Dictionary<string, string>? names;
    /// one of them, or null (Windows: always null). The setup draws the logos from here, before anything is installed
    public static Stream? Open(string rel) => Names.TryGetValue(rel, out var n) ? Asm.GetManifestResourceStream(n) : null;

    /// at a start and at the setup's end, quickly: only what is missing or differs is written
    public static void Refresh(string root)
    {
        if (OperatingSystem.IsWindows()) return;
        try
        {
            var dir = Path.Combine(root, "Tools", "Themes"); int put = 0;
            foreach (var rel in Names.Keys)
            {
                using var s = Open(rel)!; var f = new FileInfo(Path.Combine(dir, rel));
                if (f.Exists && f.Length == s.Length)
                {
                    using var have = f.OpenRead();
                    if (MD5.HashData(have).AsSpan().SequenceEqual(MD5.HashData(s))) continue;
                    s.Position = 0;
                }
                Directory.CreateDirectory(f.DirectoryName!); var tmp = f.FullName + ".new";
                using (var o = File.Create(tmp)) s.CopyTo(o);
                File.Move(tmp, f.FullName, true); put++;   // (whole or not at all)
            }
            if (put > 0) Ui.Log($"theme pictures: {put} of {Names.Count} put in place");
        }
        catch (Exception e) { Ui.Log("theme pictures: " + e.Message); }
    }
}
