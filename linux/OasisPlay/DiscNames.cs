// Linux: a disc's file names as its .cue / .gdi / .m3u writes them. Windows does not tell "GAME.BIN" from "game.bin", Linux does: a game
// brought from a Windows PC whose .cue says the name in other letters starts to a black screen (a Sega CD game on the Steam Deck,
// 2026-12-22). The name the file asks for becomes a link to the one that is there; nothing is renamed or written over.
using System.Text.RegularExpressions;

namespace OasisPlay;

public static class DiscNames
{
    public static void Fix(string rom, int depth = 0)
    {
        if (!OperatingSystem.IsLinux() || depth > 2) return;
        try
        {
            var ext = Path.GetExtension(rom).ToLowerInvariant(); if (ext is not (".cue" or ".gdi" or ".m3u") || !File.Exists(rom)) return;
            var dir = Path.GetDirectoryName(rom)!;
            foreach (var l in File.ReadLines(rom).Select(x => x.Trim('\uFEFF', ' ', '\t', '\r')).Where(x => x != ""))
            {
                var name = ext switch
                {
                    ".cue" => Regex.Match(l, @"^FILE\s+(?:""([^""]+)""|(\S+))", RegexOptions.IgnoreCase) is { Success: true } m ? m.Groups[1].Value + m.Groups[2].Value : "",
                    ".gdi" => Regex.Match(l, @"^\d+\s+\d+\s+\d+\s+\d+\s+(?:""([^""]+)""|(\S+))") is { Success: true } g ? g.Groups[1].Value + g.Groups[2].Value : "",
                    _ => l.StartsWith('#') ? "" : l.Replace('\\', '/')
                };
                if (name == "" || Path.IsPathRooted(name)) continue;
                var want = Path.Combine(dir, name);
                if (!File.Exists(want))
                {
                    var d = Path.GetDirectoryName(want)!; if (!Directory.Exists(d)) continue;
                    var have = Directory.EnumerateFiles(d).FirstOrDefault(f => string.Equals(Path.GetFileName(f), Path.GetFileName(want), StringComparison.OrdinalIgnoreCase));
                    if (have == null) { Ui.Log($"disc: {Path.GetFileName(rom)} asks for {name}: not there"); continue; }
                    File.CreateSymbolicLink(want, Path.GetFileName(have)); Ui.Log($"disc: {Path.GetFileName(want)} -> {Path.GetFileName(have)}");
                }
                if (ext == ".m3u") Fix(want, depth + 1);
            }
        }
        catch (Exception e) { Ui.Log("disc: " + e.Message); }
    }
}
