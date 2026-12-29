// Moving saves between players (Settings > Players > Move saves), on Windows and Linux (Windows' save-transfer.ps1 keeps only Get-SaveAreas):
// a player's saves and save states, game by game, copied (both keep them) or moved to another player. The games come from Tools/game-files.json.
// Where each player's saves are (Players.Apply points every emulator there): "main" = the emulators' own folders, every other player =
// <root>/Players/<id>/..., and on Switch / Wii U / PS3 a user of their own inside the emulator. (Dolphin's saves are shared on Linux.)
// Anything the other player already has for that game is copied to <root>/Backups/Saves/moved-<time>/ first; a moved game's old files go
// to the trash.
using System.Diagnostics;
using System.Text.Json.Nodes;

namespace OasisPlay.Setup;

public static class SaveTransfer
{
    public record Part(string area, string rel, string kind);
    public class Item { public string key = "", name = "", system = "", sys = ""; public List<Part> parts = new(); public int saves, states; public bool theirs; }
    internal class Areas { public Dictionary<string, string?> dirs = new(); public string? cemu; }
    static readonly Dictionary<string, string> RaCoreDir = new() { ["mgba"] = "mGBA", ["gearsystem"] = "Gearsystem", ["stella"] = "Stella", ["prosystem"] = "ProSystem", ["mednafen_pce_fast"] = "Beetle PCE Fast", ["fbneo"] = "FinalBurn Neo", ["mesen"] = "Mesen", ["snes9x"] = "Snes9x", ["genesis_plus_gx"] = "Genesis Plus GX", ["picodrive"] = "PicoDrive", ["bluemsx"] = "blueMSX", ["mupen64plus_next"] = "Mupen64Plus-Next", ["mednafen_saturn"] = "Beetle Saturn", ["flycast"] = "Flycast", ["mednafen_psx_hw"] = "Beetle PSX HW", ["pcsx2"] = "LRPS2", ["ppsspp"] = "PPSSPP", ["melondsds"] = "melonDS DS" };

    internal static string YuzuFile => Path.Combine(EmuDirs.LiData, "nand/system/save/8000000000000010/su/avators/profiles.dat");
    internal static List<string> YuzuUuids()
    {
        var l = new List<string>(); if (!File.Exists(YuzuFile)) return l; var b = File.ReadAllBytes(YuzuFile);
        for (int i = 0; i < 8; i++) { int o = 0x10 + i * 0xC8; if (o + 0xC8 <= b.Length && b.Skip(o).Take(16).Any(x => x != 0)) l.Add(Convert.ToHexString(b, o, 16).ToLowerInvariant()); }
        return l;
    }
    // Lichii's save folder for a user: the uuid as two little-endian numbers, the second first
    internal static string SaveDir(string uuid) { var b = Convert.FromHexString(uuid); return BitConverter.ToUInt64(b, 8).ToString("X16") + BitConverter.ToUInt64(b, 0).ToString("X16"); }
    static string? Tagged(string dir, string tag) =>
        Directory.Exists(dir) ? Directory.GetDirectories(dir).FirstOrDefault(d => File.Exists(Path.Combine(d, "oasis.txt")) && File.ReadAllText(Path.Combine(d, "oasis.txt")).Trim() == tag) is string s ? Path.GetFileName(s) : null : null;

    // the folder of each kind of save for a player (null: none there yet); make: their emulator users are made when missing
    internal static Areas Get(Player p, bool make, HashSet<string>? need = null)   // (make: only the users in need, all when null)
    {
        var b = Players.Base(p); string Pick(string own, string main) => b != null ? Path.Combine(b, own) : main;
        var a = new Areas();
        a.dirs["ra-saves"] = Pick("RetroArch/saves", Path.Combine(EmuDirs.Ra, "saves")); a.dirs["ra-states"] = Pick("RetroArch/states", Path.Combine(EmuDirs.Ra, "states"));
        a.dirs["duck-mc"] = Pick("DuckStation/memcards", Path.Combine(EmuDirs.Ds, "memcards")); a.dirs["duck-ss"] = Pick("DuckStation/savestates", Path.Combine(EmuDirs.Ds, "savestates"));
        a.dirs["ps2-mc"] = Pick("PCSX2/memcards", Path.Combine(EmuDirs.Ps2, "memcards")); a.dirs["ps2-ss"] = Pick("PCSX2/sstates", Path.Combine(EmuDirs.Ps2, "sstates"));
        var uuids = YuzuUuids(); string? uu;
        if (p.id == "main") uu = uuids.FirstOrDefault();
        else
        {
            var (o, c, l) = Players.Load(); var me = l.First(x => x.id == p.id);
            if (make && (need?.Contains("switch") ?? true) && File.Exists(YuzuFile) && (me.yuzu == null || !uuids.Contains(me.yuzu))) { Players.YuzuUser(me); Players.Save(o, c, l); uuids = YuzuUuids(); }
            uu = me.yuzu != null && uuids.Contains(me.yuzu) ? me.yuzu : null;
        }
        a.dirs["switch"] = uu == null ? null : Path.Combine(EmuDirs.LiData, "nand/user/save/0000000000000000", SaveDir(uu));
        var act = Path.Combine(EmuDirs.Mlc, "usr/save/system/act");
        a.dirs["cemu"] = Path.Combine(EmuDirs.Mlc, "usr/save/00050000");
        a.cemu = p.id == "main" ? "80000001" : Tagged(act, "oasis:" + p.id)?.ToLowerInvariant() ?? (make && (need?.Contains("cemu") ?? true) && Directory.Exists(act) ? Players.CemuUser(p).ToString("x8") : null);
        var home = Path.Combine(EmuDirs.Rp, "dev_hdd0/home");
        var uid = p.id == "main" ? "00000001" : Tagged(home, "oasis:" + p.id) ?? (make && (need?.Contains("rpcs3") ?? true) && Directory.Exists(home) ? Players.Rpcs3User(p) : null);
        a.dirs["rpcs3"] = uid == null ? null : Path.Combine(home, uid, "savedata");
        return a;
    }

    static IEnumerable<string> Entries(string? dir, string filter) => dir != null && Directory.Exists(dir) ? Directory.EnumerateFileSystemEntries(dir, filter) : Enumerable.Empty<string>();
    // a game's saves and states as parts (rel: under the area's folder; {U} = the player's Wii U user)
    static List<Part> Parts(JsonNode g, Areas a)
    {
        var parts = new List<Part>(); var D = a.dirs;
        string emu = (string?)g["emu"] ?? "", core = (string?)g["core"] ?? "", id = (string?)g["id"] ?? "", file = (string?)g["file"] ?? "";
        var bs = Path.GetFileNameWithoutExtension(file.Replace('\\', '/'));
        switch (emu)
        {
            case "retroarch":
                if (!RaCoreDir.TryGetValue(core, out var c)) break;
                if (core == "ppsspp" && System.Text.RegularExpressions.Regex.IsMatch(id, @"^[A-Z]{4}-?\d{5}$"))
                {
                    var sid = id.Replace("-", "");
                    foreach (var f in Entries(D["ra-saves"] is string s1 ? Path.Combine(s1, "PPSSPP/PSP/SAVEDATA") : null, sid + "*")) parts.Add(new("ra-saves", "PPSSPP/PSP/SAVEDATA/" + Path.GetFileName(f), "save"));
                    foreach (var f in Entries(D["ra-saves"] is string s2 ? Path.Combine(s2, "PPSSPP/PSP/PPSSPP_STATE") : null, sid + "*")) parts.Add(new("ra-saves", "PPSSPP/PSP/PPSSPP_STATE/" + Path.GetFileName(f), "state"));
                }
                else foreach (var f in Entries(D["ra-saves"] is string s3 ? Path.Combine(s3, c) : null, bs + ".*")) parts.Add(new("ra-saves", c + "/" + Path.GetFileName(f), "save"));
                foreach (var f in Entries(D["ra-states"] is string s4 ? Path.Combine(s4, c) : null, bs + ".state*")) parts.Add(new("ra-states", c + "/" + Path.GetFileName(f), "state"));
                break;
            case "duckstation":
                foreach (var f in Entries(D["duck-mc"], "*")) { var n = Path.GetFileNameWithoutExtension(f); if (n.StartsWith(bs + "_") || (id != "" && n.StartsWith(id))) parts.Add(new("duck-mc", Path.GetFileName(f), "save")); }
                if (id != "") foreach (var f in Entries(D["duck-ss"], id + "_*")) parts.Add(new("duck-ss", Path.GetFileName(f), "state"));
                break;
            case "pcsx2": if (id != "") foreach (var f in Entries(D["ps2-ss"], id + " *")) parts.Add(new("ps2-ss", Path.GetFileName(f), "state")); break;   // (the card: one item for every PS2 game)
            case "lichii": if (id != "" && D["switch"] != null && Directory.Exists(Path.Combine(D["switch"]!, id))) parts.Add(new("switch", id, "save")); break;
            case "cemu": if (id.Length == 16 && a.cemu != null) { var low = id[8..].ToLowerInvariant(); if (Directory.Exists(Path.Combine(D["cemu"]!, low, "user", a.cemu))) parts.Add(new("cemu", low + "/user/{U}", "save")); } break;
            case "rpcs3": if (id != "") foreach (var f in Entries(D["rpcs3"], id + "*")) parts.Add(new("rpcs3", Path.GetFileName(f), "save")); break;
        }
        return parts;
    }
    static string? Resolve(Part p, Areas a)
    {
        var d = a.dirs.GetValueOrDefault(p.area); if (d == null) return null;
        if (p.rel.Contains("{U}") && a.cemu == null) return null;   // (no Wii U user yet: nothing there)
        return Path.Combine(d, p.rel.Replace("{U}", a.cemu ?? ""));
    }
    static bool Exists(string? p) => p != null && (File.Exists(p) || Directory.Exists(p));

    /// the games fromId has saves or states for, and whether toId has some of them already
    public static List<Item> Items(string fromId, string toId)
    {
        var (_, _, l) = Players.Load(); var from = l.First(x => x.id == fromId); var to = l.First(x => x.id == toId);
        if (!File.Exists(GameScan.OutFile)) GameScan.Scan();
        var games = JsonNode.Parse(File.ReadAllText(GameScan.OutFile))?["games"]?.AsArray() ?? new JsonArray();
        var aA = Get(from, false); var aB = Get(to, false);
        var items = new List<Item>(); var seen = new HashSet<string>();
        foreach (var g in games)
        {
            if (g == null) continue; var parts = Parts(g, aA); if (parts.Count == 0) continue;
            var key = string.Join(";", parts.Select(p => p.area + "|" + p.rel)); if (!seen.Add(key)) continue;   // (discs of one game share their saves)
            items.Add(new Item { key = key, name = (string?)g["name"] ?? "", system = (string?)g["systemName"] ?? "", sys = (string?)g["system"] ?? "", parts = parts,
                saves = parts.Count(p => p.kind == "save"), states = parts.Count(p => p.kind == "state"), theirs = parts.Any(p => Exists(Resolve(p, aB))) });
        }
        // PS2: one memory card for every game
        var cp = Entries(aA.dirs["ps2-mc"], "Mcd00*").Where(f => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f), "^Mcd00[12]")).Select(f => new Part("ps2-mc", Path.GetFileName(f), "save")).ToList();
        if (cp.Count > 0) items.Add(new Item { key = "ps2-card", name = Lang.En ? "The whole PS2 memory card" : "بطاقة ذاكرة PS2 كاملة", system = "Sony PlayStation 2", sys = "ps2-card", parts = cp, saves = cp.Count, theirs = cp.Any(p => Exists(Resolve(p, aB))) });
        return items.OrderBy(i => i.system).ThenBy(i => i.name).ToList();
    }

    /// a game running? (its saves are open)
    public static bool EmulatorRunning()
    {
        var emus = Path.Combine(Paths.Root, "Emulators");
        foreach (var d in Directory.GetDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(d), out _)) continue;
            try { var cmd = File.ReadAllText(Path.Combine(d, "cmdline")).Replace('\0', ' '); if (cmd.Contains(emus) || cmd.Contains("org.libretro.RetroArch") || cmd.Contains("org.DolphinEmu")) return true; } catch { }
        }
        return false;
    }

    static void Copy(string src, string dst)
    {
        if (Directory.Exists(src)) { Directory.CreateDirectory(dst); foreach (var f in Directory.GetFileSystemEntries(src)) Copy(f, Path.Combine(dst, Path.GetFileName(f))); }
        else { Directory.CreateDirectory(Path.GetDirectoryName(dst)!); File.Copy(src, dst, true); }
    }
    static void Remove(string p) { if (Directory.Exists(p)) Directory.Delete(p, true); else if (File.Exists(p)) File.Delete(p); }
    static void Trash(string p)
    {
        if (OperatingSystem.IsWindows())   // (Windows: the Recycle Bin)
            try
            {
                var r = Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin; var ui = Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs;
                if (Directory.Exists(p)) Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(p, ui, r); else if (File.Exists(p)) Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(p, ui, r);
                if (!Exists(p)) return;
            }
            catch { }
        try { using var g = Process.Start(new ProcessStartInfo("gio", $"trash \"{p}\"") { UseShellExecute = false, RedirectStandardError = true })!; g.WaitForExit(15000); if (g.ExitCode == 0 && !Exists(p)) return; } catch { }
        Remove(p);   // (no trash on this system)
    }

    public static (int done, string? backup) Run(string fromId, string toId, List<Item> items, bool move, bool saves, bool states)
    {
        var (_, _, l) = Players.Load(); var from = l.First(x => x.id == fromId); var to = l.First(x => x.id == toId);
        var aA = Get(from, false); var aB = Get(to, true, items.SelectMany(i => i.parts).Select(p => p.area).ToHashSet());   // (an emulator user is made only for what is copied)
        var bk = Path.Combine(Paths.Root, "Backups/Saves", "moved-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        int done = 0, backed = 0;
        foreach (var it in items)
        {
            bool any = false;
            foreach (var p in it.parts)
            {
                if ((p.kind == "save" && !saves) || (p.kind == "state" && !states)) continue;
                var src = Resolve(p, aA); var dst = Resolve(p, aB); if (src == null || dst == null || !Exists(src)) continue;
                if (Exists(dst)) { Copy(dst, Path.Combine(bk, to.id, p.area, p.rel.Replace("{U}", "user"))); Remove(dst); backed++; }   // theirs first goes to the backup
                Copy(src, dst);
                if (move) Trash(src);
                any = true;
            }
            if (any) done++;
        }
        Ui.Log($"saves: {done} from {from.id} to {to.id}{(move ? " (moved)" : "")}");
        return (done, backed > 0 ? bk : null);
    }
}
