using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
namespace OasisPlay.Setup;

/// Oasis Play's icons in the app menu, on the desktop and in Steam, after an update with new pictures. An update replaced the program and the
/// games screen's look only, so the old icons stayed for good; and desktops remember a picture by its file's name, so the copy the icons point
/// to is named after what is in it (icons/shown/oasis-play-1a2b3c4d.png), as on Windows (make-shortcuts.ps1). The pictures are in the program.
public static class AppIcons
{
    static readonly string[] Steam = { "capsule.png", "wide.png", "hero.png", "logo.png" };
    static byte[]? Res(string n) { using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icons/" + n); if (s == null) return null; var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
    static string Hash(byte[] b) => Convert.ToHexString(MD5.HashData(b))[..8].ToLowerInvariant();

    /// at a start, quickly: nothing to do when this program's pictures are in place (icons/shown/stamp.txt)
    public static void Refresh(string root, bool force = false)
    {
        if (OperatingSystem.IsWindows()) return;
        try
        {
            var exe = Path.Combine(root, "Tools", "oasis-play"); var icons = Path.Combine(root, "Tools", "icons"); var shown = Path.Combine(icons, "shown");
            if (!File.Exists(exe) || Res("oasis-play.png") is not { } play || Res("oasis-play-admin.png") is not { } admin) return;
            var art = Steam.Select(n => (n, b: Res(n))).Where(x => x.b != null).ToList();
            var want = string.Join(" ", new[] { play, admin }.Concat(art.Select(a => a.b!)).Select(Hash)); var stamp = Path.Combine(shown, "stamp.txt");
            if (!force && File.Exists(stamp) && File.ReadAllText(stamp) == want) return;
            Directory.CreateDirectory(shown); Directory.CreateDirectory(Path.Combine(icons, "steam"));
            string Put(string name, byte[] b) { File.WriteAllBytes(Path.Combine(icons, name + ".png"), b); var f = Path.Combine(shown, $"{name}-{Hash(b)}.png"); File.WriteAllBytes(f, b); return f; }
            var p = Put("oasis-play", play); var a = Put("oasis-play-admin", admin);
            foreach (var (n, b) in art) File.WriteAllBytes(Path.Combine(icons, "steam", n), b!);
            // the icons that start this folder's program
            var desk = Hardware.Run("xdg-user-dir", "DESKTOP").Trim(); if (desk == "" || desk == Paths.Home) desk = Path.Combine(Paths.Home, "Desktop");
            foreach (var dir in new[] { Path.Combine(Paths.DataHome, "applications"), desk })
                foreach (var (file, icon) in new[] { ("oasis-play.desktop", p), ("oasis-play-settings.desktop", a) })
                {
                    var f = Path.Combine(dir, file); if (!File.Exists(f)) continue; var t = File.ReadAllText(f);
                    if (t.Contains(exe)) File.WriteAllText(f, Regex.Replace(t, @"(?m)^Icon=.*$", _ => "Icon=" + icon));   // (the same file: it stays marked as trusted)
                }
            foreach (var f in Directory.GetFiles(shown, "*.png")) if (f != p && f != a) try { File.Delete(f); } catch { }
            int n2 = SteamShortcut.Pictures(exe, Path.Combine(icons, "steam"));
            File.WriteAllText(stamp, want); Ui.Log($"icons: this version's pictures are in place (Steam: {n2})");
        }
        catch (Exception e) { Ui.Log("icons: " + e.Message); }
    }
}
