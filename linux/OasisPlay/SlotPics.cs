// The save slots' pictures and times in the in-game menu (the redesign's "saved places"), as on Windows (MenuLooks.cs SlotPics):
// the time is the emulator's own state file of this game and slot; the picture the emulator's own (RetroArch's .state.png, the
// Screenshot.png inside PCSX2's state). DuckStation (zstd) and Dolphin keep none we can read: the time only.
// Menu slot n is the emulator's first slot + n - 1 (RetroArch .state, .state1...; DuckStation _1; PCSX2 .01; Dolphin .s01).
using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia.Media.Imaging;
using OasisPlay.Setup;

namespace OasisPlay;

static class SlotPics
{
    static string idsFor = ""; static (string id, string crc) ids = ("", "");
    static (string id, string crc) Ids(string game, string emu)
    {
        if (idsFor == game + "|" + emu) return ids; idsFor = game + "|" + emu; ids = ("", "");
        try
        {
            string name = Path.GetFileName(game);
            if (File.Exists(GameScan.PlayedFile))
                foreach (var p in JsonNode.Parse(File.ReadAllText(GameScan.PlayedFile))!.AsObject())
                    if (string.Equals(Path.GetFileName(p.Key.Replace('\\', '/')), name, StringComparison.OrdinalIgnoreCase))
                    { ids = ((string?)p.Value!["id"] ?? "", (string?)p.Value["crc"] ?? ""); break; }
            if (ids.id == "" && emu is "duckstation" or "pcsx2")
            {
                var cache = emu == "pcsx2" ? Path.Combine(EmuDirs.Ps2, "cache/gamelist.cache") : Path.Combine(EmuDirs.Ds, "cache/gamelist.cache");
                if (GameScan.GameListCache(cache, emu == "pcsx2").TryGetValue(name.ToLowerInvariant(), out var e)) ids = (e.serial, e.crc ?? "");
            }
            if (emu == "pcsx2" && ids.id != "" && Directory.Exists(Path.Combine(EmuDirs.Ps2, "sstates")))   // the CRC PCSX2 itself used
                foreach (var f in Directory.EnumerateFiles(Path.Combine(EmuDirs.Ps2, "sstates"), ids.id + " (*"))
                { var m = Regex.Match(Path.GetFileName(f), @"\(([0-9A-F]{8})\)"); if (m.Success) { ids.crc = m.Groups[1].Value; break; } }
        }
        catch (Exception x) { Ui.Log("slot ids: " + x.Message); }
        return ids;
    }
    /// the emulator's state file of menu slot n (1..4), or null
    static string? State(string game, string emu, string core, int n)
    {
        try
        {
            var stem = Path.GetFileNameWithoutExtension(game); var (id, crc) = Ids(game, emu);
            switch (emu)
            {
                case "retroarch":
                {
                    var st = Path.Combine(EmuDirs.Ra, "states"); if (!Directory.Exists(st)) return null;
                    var name = stem + ".state" + (n > 1 ? (n - 1).ToString() : "");
                    if (GameScan.RaCoreDir.TryGetValue(core, out var c) && File.Exists(Path.Combine(st, c, name))) return Path.Combine(st, c, name);
                    if (File.Exists(Path.Combine(st, name))) return Path.Combine(st, name);
                    foreach (var d in Directory.EnumerateDirectories(st)) if (File.Exists(Path.Combine(d, name))) return Path.Combine(d, name);
                    return null;
                }
                case "duckstation":
                    if (id == "") return null; var pd = Path.Combine(EmuDirs.Ds, "savestates", $"{id}_{n}.sav"); return File.Exists(pd) ? pd : null;
                case "pcsx2":
                    if (crc == "") return null; var p2 = Path.Combine(EmuDirs.Ps2, "sstates", $"{(id != "" ? id : crc.ToLowerInvariant())} ({crc.ToUpperInvariant()}).{n:00}.p2s"); return File.Exists(p2) ? p2 : null;
                case "dolphin":
                    if (id == "") return null; var pg = Path.Combine(EmuDirs.DolData, "StateSaves", $"{id}.s{n:00}"); return File.Exists(pg) ? pg : null;
            }
        }
        catch { }
        return null;
    }
    /// the emulators whose state files we read: the others' slots show no "Empty" (we cannot tell)
    public static bool Knows(string emu) => emu is "retroarch" or "duckstation" or "pcsx2" or "dolphin";
    /// when slot n was saved, or null (empty)
    public static DateTime? When(string game, string emu, string core, int n) => State(game, emu, core, n) is { } s ? File.GetLastWriteTime(s) : null;
    static readonly Dictionary<string, Bitmap?> cache = new();
    /// slot n's picture, or null
    public static Bitmap? Picture(string game, string emu, string core, int n)
    {
        var s = State(game, emu, core, n); if (s == null) return null;
        var key = s + "|" + File.GetLastWriteTimeUtc(s).Ticks; if (cache.TryGetValue(key, out var b)) return b;
        b = null;
        try
        {
            if (emu == "retroarch" && File.Exists(s + ".png")) b = new Bitmap(s + ".png");
            else if (emu == "pcsx2")
                using (var z = ZipFile.OpenRead(s)) if (z.GetEntry("Screenshot.png") is { } e) using (var es = e.Open()) using (var ms = new MemoryStream()) { es.CopyTo(ms); ms.Position = 0; b = new Bitmap(ms); }
        }
        catch (Exception x) { Ui.Log("slot picture: " + x.Message); }
        cache[key] = b; return b;
    }
    /// how long ago, in plain words ("قبل 5 دقايق", "أمس")
    public static string Ago(DateTime t, bool ar)
    {
        var now = DateTime.Now; double mins = (now - t).TotalMinutes;
        if (mins < 1) return ar ? "الحين" : "Just now";
        if (mins < 60) { int n = (int)mins; return ar ? (n == 1 ? "قبل دقيقة" : n == 2 ? "قبل دقيقتين" : n <= 10 ? $"قبل {n} دقايق" : $"قبل {n} دقيقة") : $"{n} min ago"; }
        if (t.Date == now.Date) { int h = (int)(mins / 60); return ar ? (h == 1 ? "قبل ساعة" : h == 2 ? "قبل ساعتين" : h <= 10 ? $"قبل {h} ساعات" : $"قبل {h} ساعة") : (h == 1 ? "An hour ago" : $"{h} hours ago"); }
        int d = (int)(now.Date - t.Date).TotalDays;
        if (d == 1) return ar ? "أمس" : "Yesterday";
        if (d < 30) return ar ? (d == 2 ? "قبل يومين" : d <= 10 ? $"قبل {d} أيام" : $"قبل {d} يوم") : $"{d} days ago";
        return t.ToString("d/M/yyyy");
    }
}
