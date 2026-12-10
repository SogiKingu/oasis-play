// The game's manual in the in-game menu ("Game Manual"), like Windows (Tools/GameLauncher/manual.ps1): a PDF next to the game or ES-DE's own.
//   Looked for: <game folder>/<file name>.pdf, <game folder>/<name without tags>.pdf, <game folder>/Manuals/..., ES-DE's downloaded_media/<system>/manuals/...
//   Its pages are made into pictures once, in the background while the game starts, with pdftoppm (poppler-utils: on most desktops;
//   without it the menu says so): <config>/manuals/<id>/p-01.jpg ..., "pages.txt" once all are done. The 20 opened last are kept.
//   (Windows uses Windows' own PDF reader; a reader of our own for Linux devices without pdftoppm (SteamOS) is not done yet.)
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace OasisPlay;

public static class Manual
{
    public static string? Find(string rom)
    {
        var dir = Path.GetDirectoryName(rom)!; var b = Regex.Replace(Path.GetFileNameWithoutExtension(rom), " - (AR|Mod)$", "");
        var clean = Regex.Replace(Regex.Replace(b, @"\s*\[[^\]]*\]", ""), @"\s*\([^)]*\)", "").Trim();
        var names = clean != "" && clean != b ? new[] { b, clean } : new[] { b };
        var places = new List<string> { dir, Path.Combine(dir, "Manuals") };
        try
        {
            bool win = OperatingSystem.IsWindows();   // (the game browser there: its folders with backslashes, and their letters' case does not matter)
            var d = dir.Replace('\\', '/').TrimEnd('/') + "/";
            foreach (var s in XDocument.Load(Path.Combine(Paths.Root, "ES-DE", "ES-DE", "custom_systems", "es_systems.xml")).Root!.Elements("system"))
            {
                var p = ((string?)s.Element("path") ?? "").Replace("%ROMPATH%", Paths.Games).Replace('\\', '/').TrimEnd('/') + "/";
                if (d.StartsWith(p, win ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) { places.Add(Path.Combine(Paths.Root, "ES-DE", "ES-DE", "downloaded_media", (string)s.Element("name")!, "manuals")); break; }
            }
        }
        catch { }
        foreach (var pl in places) foreach (var n in names) { var f = Path.Combine(pl, n + ".pdf"); if (File.Exists(f)) return f; }
        return null;
    }

    /// the folder of the PDF's pages; they are made in the background if not there yet
    public static string Pages(string pdf)
    {
        var fi = new FileInfo(pdf);
        if (OperatingSystem.IsWindows()) return WindowsPages(fi);
        var id = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes($"{fi.FullName}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}")))[..16].ToLowerInvariant();
        var cache = Path.Combine(Paths.Config, "manuals"); var dir = Path.Combine(cache, id);
        if (File.Exists(Path.Combine(dir, "pages.txt"))) { Directory.SetLastWriteTime(dir, DateTime.Now); return dir; }
        Directory.CreateDirectory(dir);
        Task.Run(() =>
        {
            try
            {
                // as tall as a 4K screen; pdftoppm names them p-1.jpg or p-01.jpg ... (the same width within one manual)
                var si = new ProcessStartInfo("pdftoppm") { UseShellExecute = false, RedirectStandardError = true };
                foreach (var a in new[] { "-jpeg", "-scale-to-y", "2160", "-scale-to-x", "-1", pdf, Path.Combine(dir, "p") }) si.ArgumentList.Add(a);
                using var p = Process.Start(si)!; var err = p.StandardError.ReadToEnd(); p.WaitForExit();
                if (p.ExitCode == 0) File.WriteAllText(Path.Combine(dir, "pages.txt"), Directory.GetFiles(dir, "*.jpg").Length.ToString());
                else File.WriteAllText(Path.Combine(dir, "error.txt"), err);
            }
            catch (System.ComponentModel.Win32Exception) { File.WriteAllText(Path.Combine(dir, "error.txt"), "no-pdftoppm"); }
            catch (Exception x) { try { File.WriteAllText(Path.Combine(dir, "error.txt"), x.Message); } catch { } }
        });
        // (our own cache: the manuals not opened lately go; they are made again when needed)
        try { foreach (var old in new DirectoryInfo(cache).GetDirectories().OrderByDescending(d => d.LastWriteTime).Skip(20)) old.Delete(true); } catch { }
        return dir;
    }

    /// Windows (the game browser): manual.ps1 makes them with Windows' own PDF reader, in the same folder the in-game menu uses
    static string WindowsPages(FileInfo fi)
    {
        var gl = Path.Combine(Paths.Root, "Tools", "GameLauncher");
        var id = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes($"{fi.FullName.ToLower()}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}")))[..16].ToLowerInvariant();
        var dir = Path.Combine(gl, "runtime", "manuals", id);
        if (File.Exists(Path.Combine(dir, "pages.txt"))) { try { Directory.SetLastWriteTime(dir, DateTime.Now); } catch { } return dir; }
        Directory.CreateDirectory(dir); try { File.Delete(Path.Combine(dir, "error.txt")); } catch { }
        var si = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", Path.Combine(gl, "manual.ps1"), "-Pdf", fi.FullName, "-Out", dir }) si.ArgumentList.Add(a);
        Process.Start(si)?.Dispose(); return dir;
    }
    /// all its pages are made (or never will be: an error)
    public static bool Done(string dir) => File.Exists(Path.Combine(dir, "pages.txt")) || File.Exists(Path.Combine(dir, "error.txt"));

    /// the pages made so far, in order
    public static List<string> List(string dir) { try { var l = Directory.GetFiles(dir, "*.jpg").ToList(); l.Sort(StringComparer.Ordinal); return l; } catch { return new(); } }
    /// why there is nothing to show yet ("" = pages are there)
    public static string Why(string dir)
    {
        if (List(dir).Count > 0) return "";
        var e = Path.Combine(dir, "error.txt");
        if (File.Exists(e)) return File.ReadAllText(e).Trim() == "no-pdftoppm" ? "Showing manuals needs the pdftoppm program (poppler-utils)|عرض الدليل يحتاج برنامج pdftoppm (poppler-utils)" : "This manual could not be opened|ما قدرت أفتح هالدليل";
        return "The manual is being prepared, try again in a moment|الدليل يتجهز، جرّب بعد شوي";
    }
}
