// Players (Settings > Players), the same as Windows (Tools/GameLauncher/players.ps1): Tools/players.json, the same file and code on both systems.
//   "main" plays on the saves as they always were; every other player's saves are in <root>/Players/<id>/ (RetroArch, DuckStation, PCSX2),
//   or they are a user of their own in Lichii / Fritchii, Cemu and RPCS3 (the Switch shows their name).
//   The code: 4 controller presses (cross circle square triangle up down left right), kept as SHA-256 of "oasis-player|<id>|<presses joined by ,>".
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace OasisPlay;

public class Player { public string id = "", name = "", color = "#378ADD", code = "", where = "here", host = ""; public string? yuzu; }

public static class Players
{
    static string FileName => Path.Combine(Paths.Root, "Tools", "players.json");
    public static (bool own, string current, List<Player> list) Load()
    {
        bool own = false; string cur = "main"; var list = new List<Player>();
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(FileName))!;
            own = (bool?)j["own"] ?? false; cur = (string?)j["current"] ?? "main";
            foreach (var p in j["players"]?.AsArray() ?? new JsonArray())
                if ((string?)p?["id"] is { Length: > 0 } id)
                    list.Add(new Player { id = id, name = (string?)p!["name"] ?? "", color = (string?)p["color"] ?? "#378ADD", code = (string?)p["code"] ?? "", where = (string?)p["where"] ?? "here", host = (string?)p["host"] ?? "", yuzu = (string?)p["yuzu"] });
        }
        catch { }
        if (!list.Any(p => p.id == "main")) list.Insert(0, new Player { id = "main", name = Environment.UserName });
        if (!list.Any(p => p.id == cur && p.where != "online")) cur = "main";
        return (own, cur, list);
    }
    public static void Save(bool own, string current, List<Player> list)
    {
        var a = new JsonArray();
        foreach (var p in list)
        {
            var o = new JsonObject { ["id"] = p.id, ["name"] = p.name, ["color"] = p.color, ["code"] = p.code, ["where"] = p.where, ["host"] = p.host };
            if (p.yuzu != null) o["yuzu"] = p.yuzu;
            a.Add(o);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
        File.WriteAllText(FileName, new JsonObject { ["own"] = own, ["current"] = current, ["players"] = a }.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }
    /// the player whose saves this game uses ("main" when "own saves" is off)
    public static Player Current() { var (own, cur, list) = Load(); var id = own ? cur : "main"; return list.First(p => p.id == id); }
    public static string? Base(Player? p) => p == null || p.id == "main" ? null : Path.Combine(Paths.Root, "Players", p.id);
    public static string CodeHash(string id, IEnumerable<string> presses) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"oasis-player|{id}|{string.Join(",", presses)}"))).ToLowerInvariant();
    public static string NewId(List<Player> list) { int n = 2; while (list.Any(p => p.id == "p" + n)) n++; return "p" + n; }

    // ---------- Lichii / Fritchii: profiles.dat = 0x10 header + 8 users of 0xC8 (uuid 16, uuid2 16, timestamp 8, name 32 UTF-8, extra 0x80)
    static string YuzuFile => Path.Combine(Setup.EmuDirs.LiData, "nand/system/save/8000000000000010/su/avators/profiles.dat");
    static List<int> YuzuSlots(byte[] b) { var l = new List<int>(); for (int i = 0; i < 8; i++) { int o = 0x10 + i * 0xC8; if (o + 0xC8 <= b.Length && b.Skip(o).Take(16).Any(x => x != 0)) l.Add(i); } return l; }
    /// this player's Switch user (made the first time, with their name): its place among the users (Lichii's current_user); p.yuzu keeps its uuid
    public static int YuzuUser(Player p)
    {
        if (p.id == "main" || !File.Exists(YuzuFile)) return 0;
        var b = File.ReadAllBytes(YuzuFile); int slot = -1;
        void Name(int o) { var nb = new byte[32]; var nm = Encoding.UTF8.GetBytes(p.name); Array.Copy(nm, nb, Math.Min(31, nm.Length)); Array.Copy(nb, 0, b, o + 40, 32); }
        for (int i = 0; i < 8 && p.yuzu != null; i++) { int o = 0x10 + i * 0xC8; if (o + 0xC8 <= b.Length && Convert.ToHexString(b, o, 16).ToLowerInvariant() == p.yuzu) { slot = i; Name(o); break; } }
        if (slot < 0)
            for (int i = 0; i < 8; i++)
            {
                int o = 0x10 + i * 0xC8; if (o + 0xC8 > b.Length || b.Skip(o).Take(16).Any(x => x != 0)) continue;
                var g = Guid.NewGuid().ToByteArray(); Array.Copy(g, 0, b, o, 16); Array.Copy(g, 0, b, o + 16, 16);
                Array.Copy(BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds()), 0, b, o + 32, 8); Name(o);
                slot = i; p.yuzu = Convert.ToHexString(g).ToLowerInvariant(); break;
            }
        if (slot < 0) return 0;   // all 8 taken: the first user
        File.WriteAllBytes(YuzuFile, b);
        return YuzuSlots(b).IndexOf(slot);
    }
    // ---------- RPCS3: dev_hdd0/home/<8 digits> with "localusername"; main = 00000001
    public static string Rpcs3User(Player p)
    {
        if (p.id == "main") return "00000001";
        var home = Path.Combine(Setup.EmuDirs.Rp, "dev_hdd0/home"); var tag = "oasis:" + p.id;
        foreach (var d in Directory.Exists(home) ? Directory.GetDirectories(home) : Array.Empty<string>())
            if (File.Exists(Path.Combine(d, "oasis.txt")) && File.ReadAllText(Path.Combine(d, "oasis.txt")).Trim() == tag) { File.WriteAllText(Path.Combine(d, "localusername"), p.name); return Path.GetFileName(d); }
        int n = 2; while (Directory.Exists(Path.Combine(home, n.ToString("D8")))) n++; var id = n.ToString("D8"); var dir = Path.Combine(home, id);
        Directory.CreateDirectory(Path.Combine(dir, "savedata")); Directory.CreateDirectory(Path.Combine(dir, "trophy"));
        File.WriteAllText(Path.Combine(dir, "localusername"), p.name); File.WriteAllText(Path.Combine(dir, "oasis.txt"), tag);
        return id;
    }
    // ---------- Cemu: mlc01/usr/save/system/act/8000000N/account.dat (a copy of the first, its id, name and uuid changed)
    public static uint CemuUser(Player p)
    {
        if (p.id == "main") return 0x80000001;
        var act = Path.Combine(Setup.EmuDirs.Mlc, "usr/save/system/act"); var tag = "oasis:" + p.id;
        foreach (var d in Directory.Exists(act) ? Directory.GetDirectories(act) : Array.Empty<string>())
            if (File.Exists(Path.Combine(d, "oasis.txt")) && File.ReadAllText(Path.Combine(d, "oasis.txt")).Trim() == tag) return Convert.ToUInt32(Path.GetFileName(d), 16);
        var src = Path.Combine(act, "80000001/account.dat"); if (!File.Exists(src)) return 0x80000001;
        int n = 2; while (Directory.Exists(Path.Combine(act, "8" + n.ToString("X7")))) n++; var hex = "8" + n.ToString("X7");
        var mii = Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(p.name[..Math.Min(10, p.name.Length)])).ToLowerInvariant();
        var lines = File.ReadAllLines(src).Select(l => l.StartsWith("PersistentId=") ? "PersistentId=" + hex.ToLowerInvariant() : l.StartsWith("Uuid=") ? "Uuid=" + Convert.ToHexString(Guid.NewGuid().ToByteArray()).ToLowerInvariant()
            : l.StartsWith("AccountId=") ? "AccountId=oasis" + p.id : l.StartsWith("MiiName=") ? "MiiName=" + mii : l);
        var dir = Path.Combine(act, hex); Directory.CreateDirectory(dir); File.WriteAllLines(Path.Combine(dir, "account.dat"), lines); File.WriteAllText(Path.Combine(dir, "oasis.txt"), tag);
        return Convert.ToUInt32(hex, 16);
    }

    /// before a game: each emulator keeps this player's saves apart (main: back to the emulator's own places). RetroArch gets lines for its settings,
    /// RPCS3 its user, through the two outputs.
    public static void Apply(string emu, out List<string> raLines, out string? rpcs3User)
    {
        raLines = new(); rpcs3User = null;
        var p = Current(); var b = Base(p);
        string Dir(string rel) { var d = Path.Combine(b!, rel); Directory.CreateDirectory(d); return d; }
        static string SetKey(string t, string sec, string key, string val)
        {
            var m = System.Text.RegularExpressions.Regex.Match(t, $@"(?ms)^\[{System.Text.RegularExpressions.Regex.Escape(sec)}\]\r?\n(.*?)(?=^\[|\z)");
            if (!m.Success) return t.TrimEnd() + $"\n\n[{sec}]\n{key} = {val}\n";
            var body = m.Groups[1].Value; var rx = $@"(?m)^{System.Text.RegularExpressions.Regex.Escape(key)}\s*=.*$";
            body = System.Text.RegularExpressions.Regex.IsMatch(body, rx) ? System.Text.RegularExpressions.Regex.Replace(body, rx, $"{key} = {val}") : $"{key} = {val}\n" + body;
            return t[..m.Groups[1].Index] + body + t[(m.Groups[1].Index + m.Groups[1].Length)..];
        }
        void EditIni(string f, Func<string, string> fn) { if (!File.Exists(f)) return; var t = File.ReadAllText(f); var t2 = fn(t); if (t2 != t) File.WriteAllText(f, t2); }
        try
        {
            if (b != null) Ui.Log($"player: {p.name} ({p.id}), saves in {b}");
            switch (emu)
            {
                case "retroarch":
                    if (b != null) { raLines.Add($"savefile_directory = \"{Dir("RetroArch/saves")}\""); raLines.Add($"savestate_directory = \"{Dir("RetroArch/states")}\""); }
                    break;
                case "duckstation":
                    EditIni(Path.Combine(Setup.EmuDirs.Ds, "settings.ini"), t => SetKey(SetKey(t, "Folders", "MemoryCards", b != null ? Dir("DuckStation/memcards") : "memcards"), "Folders", "SaveStates", b != null ? Dir("DuckStation/savestates") : "savestates"));
                    break;
                case "pcsx2":
                    EditIni(Path.Combine(Setup.EmuDirs.Ps2, "inis/PCSX2.ini"), t => SetKey(SetKey(t, "Folders", "MemoryCards", b != null ? Dir("PCSX2/memcards") : "memcards"), "Folders", "Savestates", b != null ? Dir("PCSX2/sstates") : "sstates"));
                    break;
                case "lichii" or "fritchii":
                {
                    int ix = 0;
                    if (b != null) { var (own, cur, list) = Load(); var me = list.First(x => x.id == p.id); ix = YuzuUser(me); Save(own, cur, list); }
                    EditIni(Path.Combine(Setup.EmuDirs.LiCfg, "qt-config.ini"), t => System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(t, @"(?m)^current_user\\default=.*$", @"current_user\default=false"), @"(?m)^current_user=.*$", "current_user=" + ix));
                    break;
                }
                case "cemu":
                {
                    var id = b != null ? CemuUser(p) : 0x80000001;
                    EditIni(Path.Combine(Setup.EmuDirs.CemuCfg, "settings.xml"), t => System.Text.RegularExpressions.Regex.Replace(t, @"(?s)(<Account>\s*<PersistentId>)\d+(</PersistentId>)", "${1}" + id + "${2}"));
                    break;
                }
                case "rpcs3": rpcs3User = Rpcs3User(b != null ? p : new Player { id = "main" }); break;
            }
        }
        catch (Exception x) { Ui.Log("player saves: " + x.Message); }
    }
}
