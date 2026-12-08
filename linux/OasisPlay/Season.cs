// The season's look, like Windows (Tools/GameLauncher/season.ps1): in Ramadan (the Umm al-Qura calendar's ninth month) the games screen
// gets a crescent, lanterns and lights over the oasis (made in Gemini, dev/ramadan-art.py makes the files), and the start screen two lanterns and
// "رمضان كريم". It comes and goes by itself; Settings can switch it off (Tools/season.json: { "ramadan": false }).
// OASIS_SEASON=ramadan / none: try it on any day.
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace OasisPlay;

public static class Season
{
    public static string File => Path.Combine(Paths.Root, "Tools", "season.json");
    public static bool RamadanOn() { try { return (bool?)JsonNode.Parse(System.IO.File.ReadAllText(File))?["ramadan"] ?? true; } catch { return true; } }
    public static void SetRamadanOn(bool on) { Directory.CreateDirectory(Path.GetDirectoryName(File)!); System.IO.File.WriteAllText(File, new JsonObject { ["ramadan"] = on }.ToJsonString()); }
    public static bool Ramadan()
    {
        var env = Environment.GetEnvironmentVariable("OASIS_SEASON"); if (!string.IsNullOrEmpty(env)) return env == "ramadan";
        return RamadanOn() && RamadanMonth();
    }
    /// the month of Ramadan now (OASIS_SEASON=ramadan / none: try it on any day): the look, and the Settings box that switches it off
    /// (shown only then: the owner's wish, a surprise and not a setting seen all year)
    public static bool RamadanMonth()
    {
        var env = Environment.GetEnvironmentVariable("OASIS_SEASON"); if (!string.IsNullOrEmpty(env)) return env == "ramadan";
        try { return new UmAlQuraCalendar().GetMonth(DateTime.Now) == 9; } catch { return false; }
    }
    /// the theme's season.jpg: the Ramadan oasis, or the usual one (copied only when it differs; ES-DE is closed now)
    public static void SetDecor()
    {
        try
        {
            var img = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "themes", "linear-plus-es-de", "assets", "images");
            var src = Path.Combine(img, Ramadan() ? "ramadan.jpg" : "oasis-bg.jpg"); var dst = Path.Combine(img, "season.jpg");
            if (!System.IO.File.Exists(src)) return;
            if (System.IO.File.Exists(dst) && new FileInfo(dst).Length == new FileInfo(src).Length && MD5.HashData(System.IO.File.ReadAllBytes(dst)).SequenceEqual(MD5.HashData(System.IO.File.ReadAllBytes(src)))) return;
            System.IO.File.Copy(src, dst, true);
        }
        catch (Exception x) { Ui.Log("season: " + x.Message); }
    }
}
