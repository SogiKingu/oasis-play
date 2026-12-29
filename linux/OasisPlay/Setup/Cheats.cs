// Cheats (CheatLib.ps1 + Build-CheatMenus.ps1 on Windows): one cheat per purpose with English / Arabic names,
// a list per game (Tools/cheats/<emulator>.json, the same format as Windows' cheats\menus), and which ones are on in each emulator's own files.
//   live     RetroArch: turned on / off while the game runs (network commands)
//   state    PCSX2, DuckStation, Dolphin: written, then the game starts again from a save state at the same spot
//   restart  Cemu, Lichii: work after the game starts again
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public class CheatOpt { public string en = "", ar = ""; public List<string> codes = new(); }
public class CheatDef { public string en = "", ar = ""; public List<CheatOpt> opts = new(); }
public class CheatList
{
    public string emu = "", mode = "";
    [JsonConverter(typeof(CheatTarget))] public Dictionary<string, string> target = new();   // inis (";" between), cht, ini, settings, config + titleId + load
    public List<CheatDef> items = new();
}

/// the target's parts as words: Windows' lists (Build-CheatMenus.ps1) have the ini files as an array, ours as one line with ";" between
public sealed class CheatTarget : JsonConverter<Dictionary<string, string>>
{
    public override Dictionary<string, string> Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
    {
        var d = new Dictionary<string, string>();
        if (JsonNode.Parse(ref r) is JsonObject j)
            foreach (var (k, v) in j) d[k] = v switch { null => "", JsonArray a => string.Join(";", a.Where(x => x != null).Select(x => x!.ToString())), _ => v.ToString() };
        return d;
    }
    public override void Write(Utf8JsonWriter w, Dictionary<string, string> d, JsonSerializerOptions o)
    {
        w.WriteStartObject(); foreach (var (k, v) in d) w.WriteString(k, v); w.WriteEndObject();
    }
}

public static class Cheats
{
    static string R => Paths.Root;
    // (Windows: the lists Build-CheatMenus.ps1 makes; the game browser shows and sets them there too)
    public static string MenuDir => OperatingSystem.IsWindows() ? Path.Combine(R, "Tools", "GameLauncher", "cheats", "menus") : Path.Combine(R, "Tools", "cheats");
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // purpose -> English | Arabic; first match (in this order) wins
    static readonly (string rx, string cat)[] Cats =
    {
        ("invinc|god ?mode|no damage|never die|take no damage|invulnerab|immortal|no hit", "Invincible|ما تموت"),
        (@"inf(inite)?\.? ?(health|hp|life|energy|vitality|blood)|max(imum)? (health|hp|life|energy)|health (never|always)|full health|unlimited (health|energy)|infinite hearts", "Infinite Health|صحة لا نهائية"),
        (@"lives|extra men|1-?ups?\b", "Infinite Lives|أرواح لا نهائية"),
        ("continue|credits", "Infinite Continues|محاولات لا نهائية"),
        (@"inf(inite)?\.? ?(time|timer)|time (stop|freeze|never)|timer|clock|stop time|freeze time", "Infinite Time|وقت لا نهائي"),
        (@"grenade|bombs?\b|missiles?|smart bomb|specials?\b", "Infinite Bombs|قنابل لا نهائية"),
        (@"inf(inite)?\.? ?(ammo|bullets|rounds|clip|arrows|shots)|no reload|never reload|ammo|bullets|shells|arrows", "Infinite Ammo|ذخيرة لا نهائية"),
        (@"inf(inite)?\.? ?(magic|mp|mana|devil trigger|dt|mental|chi|ki)|max (magic|mp)", "Infinite Magic|سحر لا نهائي"),
        (@"stamina|endurance|oxygen|air\b", "Infinite Stamina|طاقة لا نهائية"),
        (@"money|cash|gold|gil\b|coins|rupee|gilda|red orbs|souls|rings|zenny|\$", "Max Money|فلوس كثيرة"),
        ("one hit kill|1 hit kill|1-hit|ohk|one-hit|instant kill|kill in one", "One Hit Kill|ضربة وحدة تقتل"),
        ("max(imum)? power|full power|power ?ups?|max weapon|weapon level|super weapon", "Max Power|قوة كاملة"),
        ("all weapons|have all weapons|weapons", "All Weapons|كل الأسلحة"),
        ("nitro|boost|turbo", "Infinite Nitro|نيترو لا نهائي"),
        ("wanted|police|cops", "Never Wanted|بدون مطاردة"),
        (@"exp(erience)?\b|xp\b|level up|max level", "Max Experience|خبرة كاملة"),
        (@"inf(inite)?\.? ?items|item usage|all items|max items|have all items", "Infinite Items|أغراض لا نهائية"),
        ("level select|stage select|round select|start on (level|stage)|debug mode", "Level Select|اختيار المرحلة"),
        ("unlock all|all (levels|stages|cars|characters|missions|costumes|extras|vehicles|tracks)|everything unlocked|have all vehicles|^unlock", "Unlock All|فتح كل شي"),
        ("first[- ]aid|ampoule|med ?kit|healing items|health drinks|herbs?|potions?|rations", "Infinite Healing Items|علاج لا نهائي"),
        ("moon ?jump|jump high|super jump|high jump|mega jump", "Super Jump|نطّة عالية"),
        ("walk through walls|no ?clip", "Walk Through Walls|المشي خلال الجدران"),
    };
    const string Skip = @"enable code|must be on|master code|widescreen|16:9|\bp2\b|player ?2|\b2p\b|p3|p4|player ?[34]|debug menu|crash|test|\(m\)|joker|press|hold|no (lives|health|money|energy)|zero|low |never has|^no |computer|cpu|enemy|enemies|opponent|rival|cheat code|demo";
    public static string? Cat(string name)
    {
        var n = name.ToLowerInvariant(); if (Regex.IsMatch(n, Skip)) return null;
        foreach (var (rx, cat) in Cats) if (Regex.IsMatch(n, rx)) return cat;
        return null;
    }
    public static IEnumerable<string> SortCats(IEnumerable<string> keys) { var order = Cats.Select(c => c.cat).ToList(); return keys.OrderBy(k => order.IndexOf(k)); }

    static string Read(string p) => File.ReadAllText(p, Encoding.UTF8);
    static void Write(string p, string t)
    {
        // (Windows: the file keeps its own line ends, a new one gets Windows')
        if (OperatingSystem.IsWindows() && (!File.Exists(p) || Read(p).Contains("\r\n"))) t = Regex.Replace(t, "\r?\n", "\r\n");
        Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, t, new UTF8Encoding(false));
    }
    public static List<string> Section(string text, string sec)
    {
        var m = Regex.Match(text, $@"(?ms)^\[{Regex.Escape(sec)}\]\r?\n(.*?)(?=^\[|\z)");
        return m.Success ? m.Groups[1].Value.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Trim() != "").ToList() : new();
    }
    public static string SetSection(string text, string sec, IEnumerable<string> lines)
    {
        var l = lines.Where(x => x != "").ToList(); var rx = $@"(?ms)^\[{Regex.Escape(sec)}\]\r?\n.*?(?=^\[|\z)";
        if (l.Count == 0) return Regex.Replace(text, rx, "");
        var block = $"[{sec}]\n{string.Join("\n", l)}\n\n";
        if (Regex.IsMatch(text, rx)) return Regex.Replace(text, rx, _ => block);
        if (text != "" && !text.EndsWith("\n")) text += "\n";
        return text + "\n" + block;
    }

    // ================= which cheats are on
    static HashSet<string> Enabled(CheatList e)
    {
        var set = new HashSet<string>(); var t = e.target;
        switch (e.emu)
        {
            case "pcsx2" or "duckstation":
                var ini = t["inis"].Split(';')[0];
                if (File.Exists(ini)) foreach (var l in Section(Read(ini), "Cheats")) { var m = Regex.Match(l, @"^\s*Enable\s*=\s*(.+?)\s*$"); if (m.Success) set.Add(m.Groups[1].Value); }
                break;
            case "retroarch":
                if (File.Exists(t["cht"])) foreach (Match m in Regex.Matches(Read(t["cht"]), "(?m)^cheat(\\d+)_enable\\s*=\\s*\"?true")) set.Add(m.Groups[1].Value);
                break;
            case "dolphin":
                if (File.Exists(t["ini"])) { var x = Read(t["ini"]); foreach (var l in Section(x, "Gecko_Enabled")) set.Add("G:" + l.Trim()); foreach (var l in Section(x, "ActionReplay_Enabled")) set.Add("A:" + l.Trim()); }
                break;
            case "cemu":
            {
                if (!File.Exists(t["settings"])) break;
                var gp = Regex.Match(Read(t["settings"]), "(?s)<GraphicPack>.*?</GraphicPack>").Value;
                foreach (Match m in Regex.Matches(gp, "(?s)<Entry filename=\"([^\"]+)\"([^>]*?)(/>|>(.*?)</Entry>)"))
                {
                    if (m.Groups[2].Value.Contains("disabled=\"true\"")) continue;
                    set.Add(m.Groups[1].Value);
                    foreach (Match p in Regex.Matches(m.Groups[4].Value, "(?s)<category>(.*?)</category>\\s*<preset>(.*?)</preset>")) set.Add($"{m.Groups[1].Value}|{p.Groups[1].Value}|{p.Groups[2].Value}");
                }
                break;
            }
            case "lichii":
            {
                var dis = LichiiDisabled(t["config"], t["titleId"]);
                if (Directory.Exists(t["load"])) foreach (var d in Directory.GetDirectories(t["load"])) if (!dis.Contains(Path.GetFileName(d))) set.Add(Path.GetFileName(d));
                break;
            }
        }
        return set;
    }
    static HashSet<string> Managed(CheatList e) => e.items.SelectMany(i => i.opts).SelectMany(o => o.codes).Where(c => c != "").ToHashSet();

    /// each item's option now (the highest whose codes are all on; 0 = off)
    public static int[] Values(CheatList e)
    {
        var on = Enabled(e);
        return e.items.Select(it =>
        {
            int v = 0;
            for (int i = 1; i < it.opts.Count; i++)
            {
                var codes = it.opts[i].codes.Where(c => c != "").ToList(); if (codes.Count == 0) continue;
                int hit = codes.Count(on.Contains);
                if (hit == codes.Count || (hit > 0 && !codes.Any(c => c.Contains('|')))) v = i;   // all on; or a bundle without presets with any of them on (turned on by hand)
            }
            return v;
        }).ToArray();
    }

    /// the chosen option of every item into the emulator's own files
    public static void Set(CheatList e, int[] vals)
    {
        var on = Enabled(e); var managed = Managed(e); var want = new HashSet<string>();
        foreach (var c in on) if (!managed.Contains(c) && !(c.Contains('|') && managed.Contains(c.Split('|')[0]))) want.Add(c);   // what the list does not control stays
        for (int i = 0; i < e.items.Count; i++) foreach (var c in e.items[i].opts[vals[i]].codes) if (c != "") want.Add(c);
        var t = e.target;
        switch (e.emu)
        {
            case "pcsx2" or "duckstation":
                foreach (var ini in t["inis"].Split(';'))
                {
                    var x = File.Exists(ini) ? Read(ini) : "";
                    var keep = Section(x, "Cheats").Where(l => !Regex.IsMatch(l, @"^\s*Enable\s*=")).ToList();
                    if (e.emu == "duckstation") { keep = keep.Where(l => !Regex.IsMatch(l, @"^\s*(EnableCheats|LoadCheatsFromDatabase)\s*=")).ToList(); keep.Add("EnableCheats = true"); keep.Add("LoadCheatsFromDatabase = false"); }
                    Write(ini, SetSection(x, "Cheats", keep.Concat(want.OrderBy(w => w, StringComparer.Ordinal).Select(w => "Enable = " + w))));
                }
                break;
            case "retroarch":
                Write(t["cht"], Regex.Replace(Read(t["cht"]), "(?m)^cheat(\\d+)_enable\\s*=.*$", m => $"cheat{m.Groups[1].Value}_enable = \"{(want.Contains(m.Groups[1].Value) ? "true" : "false")}\""));
                break;
            case "dolphin":
            {
                var x = File.Exists(t["ini"]) ? Read(t["ini"]) : "";
                x = SetSection(x, "Gecko_Enabled", want.Where(w => w.StartsWith("G:")).Select(w => w[2..]));
                x = SetSection(x, "ActionReplay_Enabled", want.Where(w => w.StartsWith("A:")).Select(w => w[2..]));
                Write(t["ini"], x); break;
            }
            case "cemu":
            {
                var x = Read(t["settings"]);
                foreach (var c in managed.Where(c => !c.Contains('|')))
                {
                    bool isOn = want.Contains(c);
                    var presets = want.Where(w => w.StartsWith(c + "|")).Select(w => { var p = w.Split('|'); return $"\n            <Preset>\n                <category>{p[1]}</category>\n                <preset>{p[2]}</preset>\n            </Preset>"; }).ToList();
                    var attr = isOn ? "" : " disabled=\"true\"";
                    var n = presets.Count > 0 ? $"<Entry filename=\"{c}\"{attr}>{string.Concat(presets)}\n        </Entry>" : $"<Entry filename=\"{c}\"{attr}/>";
                    var rx = "(?s)<Entry filename=\"" + Regex.Escape(c) + "\"[^>]*?(/>|>.*?</Entry>)";
                    if (Regex.IsMatch(x, rx)) x = Regex.Replace(x, rx, _ => n);
                    else if (isOn) x = x.Contains("<GraphicPack/>") ? x.Replace("<GraphicPack/>", $"<GraphicPack>\n        {n}\n    </GraphicPack>") : x.Replace("</GraphicPack>", $"    {n}\n    </GraphicPack>");
                }
                Write(t["settings"], x); break;
            }
            case "lichii":
                SetLichiiDisabled(t["config"], t["titleId"], Directory.Exists(t["load"]) ? Directory.GetDirectories(t["load"]).Select(Path.GetFileName).Where(n => !want.Contains(n!)).Select(n => n!).ToList() : new());
                break;
        }
    }

    // ---- Lichii qt-config.ini [DisabledAddOns] (title IDs in decimal)
    // (Lichii writes a name with % , ' and such in it between quotes: "[Community] 25-100% DRS"; without taking them off, a mod that is off
    // was shown as on. Written the same way back)
    static string Bare(string n) => n.Length > 1 && n[0] == '"' && n[^1] == '"' ? n[1..^1] : n;
    static string Quoted(string n) => n.IndexOfAny("!#$%^&*|;',<>?`~=".ToCharArray()) >= 0 ? "\"" + n + "\"" : n;
    public static List<string> LichiiDisabled(string cfg, string titleId)
    {
        if (!File.Exists(cfg)) return new();
        var x = Read(cfg); var m = Regex.Match(x, $@"(?m)^(\d+)\\title_id={titleId}\s*$"); if (!m.Success) return new();
        var i = m.Groups[1].Value; int.TryParse(Regex.Match(x, $@"(?m)^{i}\\disabled\\size=(\d+)").Groups[1].Value, out var size);
        return Regex.Matches(x, $@"(?m)^{i}\\disabled\\(\d+)\\d=(.*?)\s*$").Where(d => int.Parse(d.Groups[1].Value) <= size).Select(d => Bare(d.Groups[2].Value)).ToList();
    }
    public static void SetLichiiDisabled(string cfg, string titleId, List<string> names)
    {
        var x = File.Exists(cfg) ? Read(cfg) : "";
        if (!Regex.IsMatch(x, @"(?m)^\[DisabledAddOns\]")) x = x.TrimEnd() + "\n\n[DisabledAddOns]\nsize=0\n";
        var sec = Regex.Match(x, @"(?ms)^\[DisabledAddOns\]\r?\n(.*?)(?=^\[|\z)"); var body = sec.Groups[1].Value;
        var m = Regex.Match(body, $@"(?m)^(\d+)\\title_id={titleId}\s*$"); string i;
        if (m.Success) i = m.Groups[1].Value;
        else
        {
            int.TryParse(Regex.Match(body, @"(?m)^size=(\d+)").Groups[1].Value, out var n); n++; i = n.ToString();
            body = Regex.Replace(body, @"(?m)^size=\d+", "size=" + n);
            body = body.TrimEnd() + $"\n{i}\\title_id\\default=false\n{i}\\title_id={titleId}\n";
        }
        var lines = body.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l != "" && !l.StartsWith(i + "\\disabled\\")).ToList();
        lines.Add($"{i}\\disabled\\size={names.Count}");
        for (int k = 0; k < names.Count; k++) { lines.Add($"{i}\\disabled\\{k + 1}\\d\\default=false"); lines.Add($"{i}\\disabled\\{k + 1}\\d={Quoted(names[k])}"); }
        x = x[..sec.Groups[1].Index] + string.Join("\n", lines) + "\n\n" + x[(sec.Groups[1].Index + sec.Groups[1].Length)..];
        Write(cfg, x);
    }
    /// every game's switched-off add-ons (title ID in hex -> names), for the game files list
    public static Dictionary<string, List<string>> LichiiDisabledAll()
    {
        var o = new Dictionary<string, List<string>>(); var q = Path.Combine(EmuDirs.LiCfg, "qt-config.ini"); if (!File.Exists(q)) return o;
        bool sec = false; var cur = new Dictionary<string, string>(); var sizes = new Dictionary<string, int>(); var got = new List<(string i, int n, string name)>();
        foreach (var l in File.ReadLines(q))
        {
            Match m;
            if ((m = Regex.Match(l, @"^\[(.+)\]")).Success) sec = m.Groups[1].Value == "DisabledAddOns";
            else if (sec && (m = Regex.Match(l, @"^(\d+)\\title_id=(\d+)")).Success) cur[m.Groups[1].Value] = ulong.Parse(m.Groups[2].Value).ToString("X16");
            else if (sec && (m = Regex.Match(l, @"^(\d+)\\disabled\\size=(\d+)")).Success) sizes[m.Groups[1].Value] = int.Parse(m.Groups[2].Value);
            else if (sec && (m = Regex.Match(l, @"^(\d+)\\disabled\\(\d+)\\d=(.+)$")).Success) got.Add((m.Groups[1].Value, int.Parse(m.Groups[2].Value), Bare(m.Groups[3].Value.Trim())));
        }
        // (only up to the list's size: Lichii leaves old names behind it when the list gets shorter)
        foreach (var (i, n, name) in got) if (cur.TryGetValue(i, out var tid) && n <= sizes.GetValueOrDefault(i, int.MaxValue)) { if (!o.TryGetValue(tid, out var l2)) o[tid] = l2 = new(); l2.Add(name); }
        return o;
    }

    // ================= the lists
    public static CheatList? For(string emu, string rom)
    {
        var f = Path.Combine(MenuDir, emu + ".json"); if (!File.Exists(f)) return null;
        try
        {
            var db = JsonSerializer.Deserialize<Dictionary<string, CheatList>>(Read(f), Json); if (db == null) return null;
            var keys = new List<string> { Path.GetFileNameWithoutExtension(rom).ToLowerInvariant(), Path.GetFileName(rom).ToLowerInvariant() };
            if (Regex.Match(rom, @"([^\\/]+)[\\/]code[\\/][^\\/]+$") is { Success: true } wu) keys.Add(wu.Groups[1].Value.ToLowerInvariant());   // (a Wii U game in its folder, <game>\code\U-King.rpx: by the folder's name)
            foreach (var k in keys) if (db.TryGetValue(k, out var e)) return e;
        }
        catch (Exception x) { Ui.Log("cheat list: " + x.Message); }
        return null;
    }
    /// the same cheats in the lists of the game's translated and modded versions (what only they have stays as it is)
    public static void SetVersions(string emu, string rom, CheatList e, int[] vals)
    {
        foreach (var suffix in new[] { " - AR", " - Mod" })
            try
            {
                if (For(emu, Path.GetFileNameWithoutExtension(rom) + suffix + Path.GetExtension(rom)) is not { } other) continue;
                var mine = Values(other); int n = 0;
                for (int i = 0; i < other.items.Count; i++)
                {
                    int j = e.items.FindIndex(x => x.en == other.items[i].en && x.opts.Count == other.items[i].opts.Count);
                    if (j >= 0) { mine[i] = vals[j]; n++; }
                }
                if (n > 0) { Set(other, mine); Ui.Log($"cheats: {n} the same for{suffix}"); }
            }
            catch (Exception x) { Ui.Log("cheats of a version: " + x.Message); }
    }
    static void Save(string emu, Dictionary<string, CheatList> db, Action<string>? log)
    {
        Directory.CreateDirectory(MenuDir);
        if (emu == "dolphin")   // Dolphin keeps a Gecko code on by its name without the author ("$Name [author]" -> "$Name")
            foreach (var o in db.Values.SelectMany(e => e.items).SelectMany(i => i.opts)) o.codes = o.codes.Select(c => c.StartsWith("G:") ? Regex.Replace(c, @"\s*\[[^\]]*\]$", "") : c).ToList();
        File.WriteAllText(Path.Combine(MenuDir, emu + ".json"), JsonSerializer.Serialize(db, Json));
        log?.Invoke($"{emu}: {db.Count} games");
    }
    static CheatDef OnOff(string en, string ar, params string[] codes) => new() { en = en, ar = ar, opts = new() { new() { en = "Off", ar = "إيقاف" }, new() { en = "On", ar = "تشغيل", codes = codes.ToList() } } };
    static CheatDef Multi(string en, string ar, params (string en, string ar, string[] codes)[] opts) => new() { en = en, ar = ar, opts = new[] { new CheatOpt { en = "Off", ar = "إيقاف" } }.Concat(opts.Select(o => new CheatOpt { en = o.en, ar = o.ar, codes = o.codes.ToList() })).ToList() };
    static CheatDef FromCat(string cat, params string[] codes) { var p = cat.Split('|'); return OnOff(p[0], p[1], codes); }
    static string Key(string p) => Path.GetFileNameWithoutExtension(p).ToLowerInvariant();

    /// every emulator's list for the games on disk (after GameScan); only: some emulators
    public static void Build(List<GameInfo> scan, Action<string>? log = null, params string[] only)
    {
        bool Want(string e) => only.Length == 0 || only.Contains(e);
        foreach (var (emu, make) in new (string, Func<List<GameInfo>, Dictionary<string, CheatList>>)[] { ("pcsx2", Ps2), ("duckstation", Ps1), ("retroarch", Ra), ("dolphin", Dolphin), ("cemu", Cemu), ("lichii", Lichii) })
            if (Want(emu)) try { Save(emu, make(scan), log); } catch (Exception x) { log?.Invoke($"{emu}: {x.Message}"); }
    }

    // ---- PS2: the community collection's <CRC>.pnach (in PCSX2/cheats-db, Update-Cheats) tidied into cheats/<SERIAL>_<CRC>.pnach, one per purpose
    const string Ps2Mark = "// tidied from the PS2 cheats collection";
    static Dictionary<string, CheatList> Ps2(List<GameInfo> scan)
    {
        var db = new Dictionary<string, CheatList>(); var d = EmuDirs.Ps2;
        foreach (var x in scan.Where(x => x.system == "ps2" && x.id != null && Regex.IsMatch(x.id, @"^[A-Z]{4}-\d{3,5}$") && x.crc != null && Regex.IsMatch(x.crc, "^[0-9A-Fa-f]{8}$")))
        {
            var crc = x.crc!.ToUpperInvariant(); var id = $"{x.id}_{crc}"; var pn = Path.Combine(d, "cheats", id + ".pnach");
            var fromDb = Path.Combine(d, "cheats-db", crc + ".pnach");
            if (File.Exists(fromDb) && (!File.Exists(pn) || Read(pn).StartsWith(Ps2Mark))) TidyPs2(fromDb, pn, x.Full);
            if (!File.Exists(pn)) continue;
            var order = Cats.Select(c => c.cat).ToList();
            var items = Regex.Matches(Read(pn), @"(?m)^\[(.+?)\]\s*$").Select(m => m.Groups[1].Value).OrderBy(n => order.IndexOf(n.Replace(" / ", "|")))
                .Select(n => { var p = n.Split(" / ", 2); return OnOff(p[0], p[^1], n); }).ToList();
            if (items.Count > 0) db[Key(x.file)] = new() { emu = "pcsx2", mode = "state", target = new() { ["inis"] = Path.Combine(d, "gamesettings", id + ".ini") }, items = items };
        }
        return db;
    }
    static bool TidyPs2(string src, string dst, string game)
    {
        var groups = new Dictionary<string, List<string>>(); string? cur = null; var title = "";
        foreach (var l in Read(src).Split('\n').Select(l => l.TrimEnd('\r')))
        {
            Match m;
            if ((m = Regex.Match(l, "^gametitle=(.*)$")).Success) { title = m.Groups[1].Value.Trim(); continue; }
            if ((m = Regex.Match(l, @"^\[(.+)\]\s*$")).Success) { cur = m.Groups[1].Value.Trim(); continue; }
            if (cur != null && Regex.IsMatch(l, @"^\s*patch\s*=")) { if (!groups.TryGetValue(cur, out var g)) groups[cur] = g = new(); g.Add(l.Trim()); }
        }
        var picked = new Dictionary<string, List<string>>();
        foreach (var (k, v) in groups) { var c = Cat(k.Split('\\')[^1]); if (c != null && !picked.ContainsKey(c)) picked[c] = v; }
        if (picked.Count == 0) return false;
        var sb = new StringBuilder(); sb.AppendLine($"{Ps2Mark} (github.com/xs1l3n7x/pcsx2_cheats_collection): one cheat per purpose");
        sb.AppendLine("gametitle=" + (title != "" ? title : Path.GetFileNameWithoutExtension(game)));
        foreach (var k in SortCats(picked.Keys)) { sb.AppendLine(); sb.AppendLine($"[{k.Replace("|", " / ")}]"); foreach (var l in picked[k]) sb.AppendLine(l); }
        Write(dst, sb.ToString()); return true;
    }
    /// a .pnach downloaded by the person (GameHacking.org...) into the game's cheat file; returns what to tell them
    public static string AddPs2(GameInfo g, string file)
    {
        if (g.id == null || g.crc == null) return Tr("رقم اللعبة مو معروف للحين: شغّلها مرة وحدة عن طريق Oasis Play، وبعدين أضف الملف.", "The game's ID is not known yet: play it once through Oasis Play, then add the file.");
        string txt; try { txt = Read(file); } catch { return Tr("ما قدرت أقرا الملف.", "Couldn't read the file."); }
        var groups = new Dictionary<string, List<string>>(); string? cur = null;
        foreach (var l in txt.Split('\n').Select(l => l.TrimEnd('\r')))
        {
            var m = Regex.Match(l, @"^\[(.+)\]\s*$"); if (m.Success) { cur = m.Groups[1].Value.Trim(); continue; }
            if (cur != null && Regex.IsMatch(l, @"^\s*patch\s*=")) { if (!groups.TryGetValue(cur, out var x)) groups[cur] = x = new(); x.Add(l.Trim()); }
        }
        if (groups.Count == 0) return Tr("الملف ما فيه أكواد PCSX2 (سطور patch=). تأكد إنك اخترت الصيغة PCSX2 (.pnach).", "The file has no PCSX2 codes (patch= lines). Make sure you chose the PCSX2 (.pnach) format.");
        var dst = Path.Combine(EmuDirs.Ps2, "cheats", $"{g.id}_{g.crc}.pnach");
        var have = new Dictionary<string, List<string>>(); var title = $"gametitle={g.name} [{g.id}] [{g.crc}]"; cur = null;
        if (File.Exists(dst)) foreach (var l in Read(dst).Split('\n').Select(l => l.TrimEnd('\r')))
        {
            if (l.StartsWith("gametitle=")) { title = l; continue; }
            var m = Regex.Match(l, @"^\[(.+)\]\s*$"); if (m.Success) { cur = m.Groups[1].Value; have[cur] = new(); continue; }
            if (cur != null && l.Trim() != "" && !l.TrimStart().StartsWith("//")) have[cur].Add(l);
        }
        var cats = have.Keys.Select(k => k.Replace(" / ", "|")).ToList(); var added = new List<string>(); int skipped = 0;
        foreach (var (k, v) in groups) { var c = Cat(k.Split('\\')[^1]); if (c == null) { skipped++; continue; } if (cats.Contains(c)) continue; have[c.Replace("|", " / ")] = v; cats.Add(c); added.Add(c.Split('|')[Lang.En ? 0 : 1]); }
        if (added.Count == 0) return Tr($"ما انضاف شي: الغش اللي في الملف موجود عندك، أو أنواعه ما نعرفها ({skipped} غش).", $"Nothing added: the cheats in the file are already here, or their kind is unknown ({skipped} cheats).");
        var sb = new StringBuilder(); sb.AppendLine("// tidied: one cheat per purpose (codes added from a downloaded file)"); sb.AppendLine(title);
        foreach (var k in SortCats(have.Keys.Select(k => k.Replace(" / ", "|")))) { var n = k.Replace("|", " / "); sb.AppendLine(); sb.AppendLine($"[{n}]"); foreach (var l in have[n]) sb.AppendLine(l); }
        Write(dst, sb.ToString());
        Build(GameScan.Load(), null, "pcsx2");
        return Tr($"انضاف {added.Count} غش: {string.Join("، ", added)}.", $"Added {added.Count} cheats: {string.Join(", ", added)}.") + (skipped > 0 ? Tr($"\n({skipped} غش ما انضاف لأن نوعه ما نعرفه، أو مكرر.)", $"\n({skipped} cheats not added because their kind is unknown, or they are repeated.)") : "");
    }

    // ---- PS1: DuckStation's own list (cheats.zip inside its AppImage) tidied into cheats/<SERIAL>.cht
    static Dictionary<string, CheatList> Ps1(List<GameInfo> scan)
    {
        var db = new Dictionary<string, CheatList>(); var d = EmuDirs.Ds; var bk = Path.Combine(R, "Backup/mods/PS1 cheats (original)");
        var zipPath = EmuDirs.FromAppImage("DuckStation.AppImage", "usr/bin/resources/cheats.zip");
        using var zip = zipPath != null ? System.IO.Compression.ZipFile.OpenRead(zipPath) : null;
        var zipIdx = zip?.Entries.GroupBy(e => Path.GetFileNameWithoutExtension(e.Name).ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First()) ?? new();
        var made = new Dictionary<string, List<string>>();
        List<string> Tidy(string ser)
        {
            if (made.TryGetValue(ser, out var have)) return have;
            var dst = Path.Combine(d, "cheats", ser + ".cht"); string? src = null;
            if (File.Exists(dst) && !Read(dst).StartsWith("// tidied")) { Directory.CreateDirectory(bk); File.Copy(dst, Path.Combine(bk, ser + ".cht"), true); src = Read(dst); }
            else if (File.Exists(Path.Combine(bk, ser + ".cht"))) src = Read(Path.Combine(bk, ser + ".cht"));
            else if (zipIdx.TryGetValue(ser, out var en)) { using var r = new StreamReader(en.Open()); src = r.ReadToEnd(); }
            if (src == null) return made[ser] = new();
            var picked = new Dictionary<string, List<string>>(); string? cur = null; var body = new List<string>();
            void Flush() { if (cur == null) return; var c = Cat(cur); if (c != null && !picked.ContainsKey(c) && body.Any(b => Regex.IsMatch(b, "^[0-9A-Fa-f]{8} [0-9A-Fa-f?]{4}"))) picked[c] = body; }
            foreach (var l in src.Split('\n').Select(l => l.TrimEnd('\r')))
            {
                var m = Regex.Match(l, @"^\[(.+)\]\s*$"); if (m.Success) { Flush(); cur = m.Groups[1].Value; body = new(); continue; }
                if (cur != null && l.Trim() != "" && !l.TrimStart().StartsWith(";")) body.Add(l);
            }
            Flush();
            var sb = new StringBuilder(); sb.AppendLine($"// tidied: one cheat per purpose (original in {bk} or DuckStation's own list)");
            var names = new List<string>();
            foreach (var k in SortCats(picked.Keys)) { var n = k.Replace("|", " / "); names.Add(n); sb.AppendLine(); sb.AppendLine($"[{n}]"); foreach (var l in picked[k]) sb.AppendLine(l); }
            if (names.Count > 0) Write(dst, sb.ToString());
            return made[ser] = names;
        }
        foreach (var x in scan.Where(x => x.system == "psx" && x.id != null && Regex.IsMatch(x.id, @"^[A-Z]{4}-\d{5}$")))
        {
            var sers = new List<string> { x.id! };
            var names = Tidy(sers[0]); if (names.Count == 0) continue;
            var items = names.Select(n => { var p = n.Split(" / ", 2); return OnOff(p[0], p[^1], n); }).ToList();
            db[Key(x.file)] = new() { emu = "duckstation", mode = "state", target = new() { ["inis"] = string.Join(";", sers.Select(s => Path.Combine(d, "gamesettings", s + ".ini"))) }, items = items };
        }
        return db;
    }

    // ---- RetroArch systems: libretro's cheat database (Update-Cheats), one per purpose, into cheats/<core>/<game>.cht (RetroArch loads it with the game)
    static readonly (string folder, string dbs, string core)[] RaSys =
    {
        ("NES", "Nintendo - Nintendo Entertainment System", "Mesen"), ("SNES", "Nintendo - Super Nintendo Entertainment System", "Snes9x"),
        ("Genesis", "Sega - Mega Drive - Genesis", "Genesis Plus GX"), ("Sega CD", "Sega - Mega-CD - Sega CD", "Genesis Plus GX"), ("Sega 32X", "Sega - 32X", "PicoDrive"),
        ("N64", "Nintendo - Nintendo 64", "Mupen64Plus-Next"), ("Saturn", "Sega - Saturn", "Beetle Saturn"), ("Dreamcast", "Sega - Dreamcast", "Flycast"),
        ("DS", "Nintendo - Nintendo DS", "melonDS DS"), ("MSX", "Microsoft - MSX|Microsoft - MSX2", "blueMSX"), ("PSP", "Sony - PlayStation Portable", "PPSSPP"),
        ("Game Boy", "Nintendo - Game Boy", "mGBA"), ("Game Boy Color", "Nintendo - Game Boy Color", "mGBA"), ("GBA", "Nintendo - Game Boy Advance", "mGBA"),
        ("Master System", "Sega - Master System - Mark III", "Genesis Plus GX"), ("Game Gear", "Sega - Game Gear", "Gearsystem"),
        ("Atari 2600", "Atari - 2600", "Stella"), ("Atari 7800", "Atari - 7800", "ProSystem"), ("TurboGrafx-CD", "NEC - PC Engine CD - TurboGrafx-CD", "Beetle PCE Fast"), ("Arcade", "FBNeo - Arcade Games", "FinalBurn Neo"),
    };
    static string RaNorm(string? s) => s == null ? "" : Regex.Replace(Regex.Replace(s, @"\(.*?\)|\[.*?\]", ""), "[^a-zA-Z0-9]", "").ToLowerInvariant();
    static Dictionary<string, CheatList> Ra(List<GameInfo> scan)
    {
        var db = new Dictionary<string, CheatList>(); var ch = Path.Combine(EmuDirs.Ra, "cheats");
        var realName = scan.GroupBy(x => x.Full.ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
        foreach (var (folder, dbs, core) in RaSys)
        {
            var outDir = Path.Combine(ch, core); var gameDir = Path.Combine(Paths.Games, folder);
            var dbDirs = dbs.Split('|').Select(n => Path.Combine(ch, n)).Where(Directory.Exists).ToList();
            if (dbDirs.Count == 0 || !Directory.Exists(gameDir)) continue;
            Directory.CreateDirectory(outDir);
            var idx = new Dictionary<string, string>(); var score = new Dictionary<string, double>(); var bySer = new Dictionary<string, string>();
            foreach (var c in dbDirs.SelectMany(dd => Directory.GetFiles(dd)))
            {
                var bn = Path.GetFileNameWithoutExtension(c); var n = RaNorm(bn);
                double sc = new FileInfo(c).Length + (Regex.IsMatch(bn, @"\((USA|U|USA, Europe|World)\)|\[U\]") ? 1e9 : 0) - (Regex.IsMatch(bn, @"hack|rumble|\(Beta|\(Proto", RegexOptions.IgnoreCase) ? 2e9 : 0);
                if (!idx.ContainsKey(n) || sc > score[n]) { idx[n] = c; score[n] = sc; }
                var sm = Regex.Match(bn, @"\[([A-Z]{4}-\d{5})\]"); if (sm.Success) bySer.TryAdd(sm.Groups[1].Value, c);
            }
            string? Find(string n)
            {
                if (n == "") return null; if (idx.TryGetValue(n, out var h)) return h;
                if (n.Length <= 3) return null;
                var k = idx.Keys.Where(k => k.Length > 3 && (k.StartsWith(n) || n.StartsWith(k)) && Math.Abs(k.Length - n.Length) <= 12).OrderBy(k => Math.Abs(k.Length - n.Length)).FirstOrDefault();
                return k != null ? idx[k] : null;
            }
            foreach (var g in Directory.EnumerateFileSystemEntries(gameDir).Where(p => Directory.Exists(p) || !new[] { ".sav", ".txt", ".xml", ".srm", ".bin", ".cht" }.Contains(Path.GetExtension(p).ToLowerInvariant())))
            {
                realName.TryGetValue(g.ToLowerInvariant(), out var info);
                string? hit = info?.id != null && Regex.IsMatch(info.id, @"^[A-Z]{4}-\d{5}$") ? bySer.GetValueOrDefault(info.id) : null;
                hit ??= Find(RaNorm(Path.GetFileNameWithoutExtension(g))) ?? Find(RaNorm(info?.name));
                if (hit == null) continue;
                var fields = new SortedDictionary<int, Dictionary<string, string>>();
                foreach (Match m in Regex.Matches(Read(hit), "(?m)^cheat(\\d+)_(\\w+)\\s*=\\s*\"?(.*?)\"?\\s*$")) { int i = int.Parse(m.Groups[1].Value); if (!fields.TryGetValue(i, out var f)) fields[i] = f = new(); f[m.Groups[2].Value] = m.Groups[3].Value; }
                var picked = new Dictionary<string, Dictionary<string, string>>();
                foreach (var f in fields.Values)
                {
                    if (!f.TryGetValue("desc", out var desc)) continue;
                    bool usable = f.ContainsKey("code") && f["code"] != "" || (f.GetValueOrDefault("handler") == "1" && f.GetValueOrDefault("address") is { } ad && ad != "" && ad != "0");
                    var c = Cat(desc); if (c != null && usable && !picked.ContainsKey(c)) picked[c] = f;
                }
                if (picked.Count == 0) continue;
                var contents = Directory.Exists(g) ? Directory.EnumerateFiles(g, "*", SearchOption.AllDirectories).Where(f => new[] { ".cue", ".iso", ".chd", ".cdi", ".gdi" }.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList() : new List<string> { g };
                var items = new List<CheatDef>(); var sb = new StringBuilder(); sb.AppendLine($"cheats = {picked.Count}"); int j = 0;
                foreach (var k in SortCats(picked.Keys))
                {
                    var p = k.Split('|'); var f = picked[k]; sb.AppendLine();
                    sb.AppendLine($"cheat{j}_desc = \"{p[0]}\"");
                    foreach (var (fk, fv) in f) if (fk is not ("desc" or "enable")) sb.AppendLine($"cheat{j}_{fk} = \"{fv}\"");
                    sb.AppendLine($"cheat{j}_enable = \"false\"");
                    items.Add(OnOff(p[0], p[1], j.ToString())); j++;
                }
                foreach (var c in contents)
                {
                    var cht = Path.Combine(outDir, Path.GetFileNameWithoutExtension(c) + ".cht"); var old = File.Exists(cht) ? Read(cht) : ""; var nw = sb.ToString();
                    foreach (Match m in Regex.Matches(old, "(?m)^cheat(\\d+)_desc\\s*=\\s*\"(.*)\""))   // keep what was on
                        if (Regex.IsMatch(old, $"(?m)^cheat{m.Groups[1].Value}_enable\\s*=\\s*\"?true"))
                            nw = Regex.Replace(nw, $"(?s)(cheat(\\d+)_desc = \"{Regex.Escape(m.Groups[2].Value)}\".*?cheat\\2_enable = )\"false\"", "$1\"true\"");
                    Write(cht, nw);
                    db[Key(c)] = new() { emu = "retroarch", mode = "live", target = new() { ["cht"] = cht }, items = items };
                }
                if (Directory.Exists(g) && contents.Count > 0) db[Path.GetFileName(g).ToLowerInvariant()] = db[Key(contents[0])];
            }
        }
        return db;
    }

    // ---- GameCube / Wii: hand-picked for some games (by disc ID), the rest from Dolphin's own lists and the downloaded codes, one per purpose
    static Dictionary<string, CheatList> Dolphin(List<GameInfo> scan)
    {
        var db = new Dictionary<string, CheatList>(); var ud = Path.Combine(EmuDirs.DolData, "GameSettings");
        CheatList L(string id, params CheatDef[] items) => new() { emu = "dolphin", mode = "state", target = new() { ["ini"] = Path.Combine(ud, id + ".ini") }, items = items.ToList() };
        var hand = new Dictionary<string, CheatList>
        {
            ["GP5E01"] = L("GP5E01", OnOff("Unlock Everything", "فتح كل شي", "G:$QOL - Unlock Everything", "A:$All Mini-Games Unlocked [Datel]"), OnOff("Infinite Coins (P1)", "فلوس لا نهائية (اللاعب 1)", "A:$P1 Max/ Infinite Coins [Datel]"),
                OnOff("Infinite Stars (P1)", "نجوم لا نهائية (اللاعب 1)", "A:$P1 Max/Infinite Stars [Datel]"), OnOff("Free Stars", "النجوم ببلاش", "G:$Mechanics - Free Stars [gamemasterplc]"),
                OnOff("Double the Turns", "ضعف عدد الأدوار", "G:$Mechanics - Double the Amount of Turns [Airsola]"), OnOff("Faster Board", "تسريع اللوح", "G:$QOL - Increased Board Speed [gamemasterplc]"),
                OnOff("Fast Text", "الكلام يطلع بسرعة", "G:$QOL - Instant Text Display [gamemasterplc]", "G:$QOL - Automatically Advance Text Boxes [gamemasterplc]")),
            ["GP7E01"] = L("GP7E01", OnOff("Unlock Everything", "فتح كل شي", "G:$QOL - Unlock Everything [gamemasterplc]"), OnOff("Infinite Coins (all)", "فلوس لا نهائية (الكل)", "G:$All Players Infinite Coins [Macopride64]"),
                OnOff("Infinite Stars (all)", "نجوم لا نهائية (الكل)", "G:$All Players Infinite Stars [Macopride64]"), OnOff("Free Stars", "النجوم ببلاش", "G:$Mechanics - Free Stars [gamemasterplc]"),
                OnOff("Double the Turns", "ضعف عدد الأدوار", "G:$Mechanics - Double the Amount of Turns [Airsola]"), OnOff("Faster Board", "تسريع اللوح", "G:$QOL - Increased Board Speed [gamemasterplc]"),
                OnOff("Fast Text", "الكلام يطلع بسرعة", "G:$QOL - Instant Text Display [gamemasterplc]", "G:$QOL - Auto Advance Text Boxes [gamemasterplc]")),
            ["GGSEA4"] = L("GGSEA4", OnOff("Infinite Rations", "علاج لا نهائي", "A:$Have Infinite Rations", "A:$Have Infinite Medicine", "A:$Have Infinite Bandages"), OnOff("No Reload", "بدون تعبئة", "A:$No Reload"),
                OnOff("Infinite Oxygen", "أكسجين لا نهائي", "A:$Infinite Oxygen"), OnOff("Infinite Grip", "تمسّك لا نهائي", "A:$Infinite Grip", "A:$Max Grip Level"), OnOff("Stealth Suit", "بدلة التخفي", "A:$Have Stealth Suit"),
                OnOff("Body Armor", "درع", "A:$Have Body Armor"), OnOff("Best End Rank", "أفضل تقييم بالنهاية", "A:$Low Total Game Time", "A:$Saved 0 Times", "A:$Continued 0 Times", "A:$0 Rations Used")),
            ["GALE01"] = L("GALE01", OnOff("Unlock All Characters & Stages", "فتح كل الشخصيات والمراحل", "G:$Unlock All Characters and Stages [Datel]"), OnOff("All Trophies", "كل الجوائز", "G:$Unlock All 293 Trophies [Datel]"),
                OnOff("Invincible (P1)", "ما تموت (اللاعب 1)", "A:$P1 - Invincible"), OnOff("Infinite Shield (P1)", "درع لا نهائي (اللاعب 1)", "A:$P1 - Infinite Shields"), OnOff("One Hit Kill", "ضربة وحدة تقتل", "A:$One Hit Kills"),
                OnOff("Super Jump", "نطّة عالية", "A:$Mega Jumps"), OnOff("Infinite Time", "وقت لا نهائي", "A:$Infinite Time")),
        };
        var sys = EmuDirs.DolSys;
        foreach (var x in scan.Where(x => x.system is "gc" or "wii" && x.id != null && Regex.IsMatch(x.id, "^[A-Z0-9]{6}$")))
        {
            var k = Key(x.file); if (db.ContainsKey(k)) continue;
            // the codes this PC has for the game: Dolphin's own list (Sys) and the downloaded ones (User)
            var found = new Dictionary<string, string>(); var have = new HashSet<string>();
            foreach (var f in new[] { sys != null ? Path.Combine(sys, "GameSettings", x.id + ".ini") : "", sys != null ? Path.Combine(sys, "GameSettings", x.id![..3] + ".ini") : "", Path.Combine(ud, x.id + ".ini") })
            {
                if (f == "" || !File.Exists(f)) continue; var txt = Read(f);
                foreach (var (sec, p) in new[] { ("Gecko", "G"), ("ActionReplay", "A") })
                    foreach (var l in Section(txt, sec))
                    {
                        var m = Regex.Match(l, @"^\$(.+)$"); if (!m.Success) continue;
                        var full = m.Groups[1].Value.Trim(); var name = p == "G" ? full.Split('[', 2)[0].Trim() : full;
                        have.Add($"{p}:${name}"); have.Add($"{p}:${full}");
                        var c = Cat(name); if (c != null && !found.ContainsKey(c)) found[c] = $"{p}:${name}";
                    }
            }
            // hand-picked games: the picks whose codes are here (the downloaded lists differ from PC to PC), then any other purpose found
            var items = new List<CheatDef>();
            if (hand.TryGetValue(x.id!, out var h))
                items.AddRange(h.items.Where(i => i.opts.Skip(1).All(o => o.codes.All(c => have.Contains(c) || have.Contains(Regex.Replace(c, @"\s*\[[^\]]*\]$", ""))))));
            if (items.Count == 0) items.AddRange(SortCats(found.Keys).Select(c => FromCat(c, found[c])));   // not hand-picked (or none of its picks here): one per purpose
            if (items.Count == 0) continue;
            db[k] = new() { emu = "dolphin", mode = "state", target = new() { ["ini"] = Path.Combine(ud, x.id + ".ini") }, items = items };
        }
        return db;
    }

    // ---- Wii U: Breath of the Wild's cheat graphic packs (any region)
    static Dictionary<string, CheatList> Cemu(List<GameInfo> scan)
    {
        const string g = "graphicPacks/downloadedGraphicPacks/BreathOfTheWild/Cheats";
        static string P(string n) => $"{g}/{n}/rules.txt";
        var botw = new CheatList
        {
            emu = "cemu", mode = "restart", target = new() { ["settings"] = Path.Combine(EmuDirs.CemuCfg, "settings.xml") }, items = new()
            {
                OnOff("Infinite Hearts", "قلوب لا نهائية", P("InfiniteHearts")), OnOff("Infinite Stamina", "طاقة لا نهائية", P("InfiniteStamina")), OnOff("Infinite Arrows", "أسهم لا نهائية", P("InfiniteArrows")),
                Multi("Weapon Durability", "قوة الأسلحة", ("x2", "×2", new[] { P("Durability"), $"{P("Durability")}|Durability Modifier|x2" }), ("x5", "×5", new[] { P("Durability"), $"{P("Durability")}|Durability Modifier|x5" }), ("Unbreakable", "ما تنكسر", new[] { P("Durability"), $"{P("Durability")}|Durability Modifier|Unbreakable" })),
                Multi("Bow Draw Speed", "سرعة سحب القوس", ("x2", "×2", new[] { P("ArrowDrawSpeed"), $"{P("ArrowDrawSpeed")}|Draw Speed|2x" }), ("x3", "×3", new[] { P("ArrowDrawSpeed"), $"{P("ArrowDrawSpeed")}|Draw Speed|3x" })),
                OnOff("Champion Powers Never Run Out", "قوى الأبطال ما تخلص", P("InfiniteDaruk"), P("InfiniteMipha"), P("InfiniteRevali"), P("InfiniteUrbosa")),
                OnOff("Infinite Motorcycle Energy", "طاقة الدباب لا نهائية", P("InfiniteMotorcycleEnergy")), OnOff("Motorcycle Everywhere", "الدباب في كل مكان", P("MotorcycleAllRegions")),
                OnOff("Infinite Amiibo", "أميبو بلا حد", P("InfiniteAmiibo")), OnOff("9999 Map Stamps", "9999 علامة بالخريطة", P("9999StampsLimit")),
            }
        };
        var db = new Dictionary<string, CheatList>();
        foreach (var x in scan.Where(x => x.system == "wiiu" && (x.id is "00050000101C9400" or "00050000101C9500" or "00050000101C9300" || x.name.Contains("Breath of the Wild", StringComparison.OrdinalIgnoreCase)))) db[Key(x.file)] = botw;
        return db;
    }

    // ---- Switch: Tears of the Kingdom and Ocarina of Time add-ons by hand, other games their "[Cheat]" / "[Mod]" add-ons one per purpose
    static Dictionary<string, CheatList> Lichii(List<GameInfo> scan)
    {
        var cfg = Path.Combine(EmuDirs.LiCfg, "qt-config.ini"); var load = Path.Combine(EmuDirs.LiData, "load");
        static string C(string n) => "[Cheat] " + n; static string M(string n) => "[Mod] " + n;
        CheatList L(string tid, List<CheatDef> items) => new() { emu = "lichii", mode = "restart", target = new() { ["config"] = cfg, ["titleId"] = Convert.ToUInt64(tid, 16).ToString(), ["load"] = Path.Combine(load, tid) }, items = items };
        var tl = Path.Combine(load, "0100F2C0115B6000");
        var show = Directory.Exists(tl) ? Directory.GetDirectories(tl).Select(Path.GetFileName).Where(n => n!.StartsWith("[Cheat] Show")).Select(n => n!).ToArray() : Array.Empty<string>();
        var hand = new Dictionary<string, CheatList>
        {
            ["0100F2C0115B6000"] = L("0100F2C0115B6000", new()
            {
                OnOff("Infinite Health", "صحة لا نهائية", C("Inf Health")), OnOff("Infinite Stamina", "طاقة لا نهائية", C("Inf Stamina")), OnOff("Unbreakable Weapons", "الأسلحة ما تنكسر", C("Inf Equipment Durability")),
                OnOff("Infinite Arrows", "أسهم لا نهائية", C("Inf Arrow(s)")), OnOff("Infinite Materials & Zonai", "مواد وأجهزة زوناي لا نهائية", C("Inf Materials & Zonai Devices"), C("Inf Zonai Devices")),
                OnOff("Infinite Battery", "بطارية لا نهائية", C("Inf Battery")), OnOff("Zonai Devices Never Expire", "أجهزة زوناي ما تختفي", C("Inf Zonai Device Duration")),
                OnOff("No Zonai Device Limit", "بدون حد لأجهزة زوناي", C("Remove 21 Zonai Device Spawn Limit")), OnOff("Infinite Food", "أكل لا نهائي", C("Inf Food Items")),
                OnOff("Endless Food Effects", "مفعول الأكل ما يخلص", C("Inf Food Buff Timer")), OnOff("Items x999", "الأغراض ×999", C("Items x999")), OnOff("Free Shopping", "الشراء ببلاش", C("Free Shopping")),
                Multi("Damage", "قوة الضرب", ("x2", "×2", new[] { C("Damage Multiplier (2x)") }), ("x4", "×4", new[] { C("Damage Multiplier (4x)") }), ("x10", "×10", new[] { C("Damage Multiplier (10x)") }), ("x30", "×30", new[] { C("Damage Multiplier (30x)") })),
                Multi("Movement Speed", "سرعة الحركة", ("x2", "×2", new[] { C("Movement Speed (2x)") }), ("x3", "×3", new[] { C("Movement Speed (3x)") }), ("x10", "×10", new[] { C("Movement Speed (10x)") })),
                Multi("Glider Speed", "سرعة المظلة", ("x1.5", "×1.5", new[] { C("Glider Speed (1.5x)") }), ("x2", "×2", new[] { C("Glider Speed (2.0x)") }), ("x3", "×3", new[] { C("Glider Speed (3.0x)") }), ("x3.8 (hold A)", "×3.8 (اضغط A)", new[] { C("Glider Speed (3.8x) (Hold A)") })),
                Multi("Jump", "النطّة", ("Higher", "أعلى", new[] { C("Jump Higher") }), ("Moon Jump (hold X)", "طيران (اضغط X)", new[] { C("Moon Jump (Hold X)") })),
                Multi("Bow", "القوس", ("Fast Charge", "شحن سريع", new[] { C("Faster Bow Charge") }), ("Quickfire", "رمي متتالي", new[] { C("Quickfire Bow") })),
                OnOff("Fast Weapon Charge", "شحن السلاح أسرع", C("Faster Weapon Charge")), OnOff("Infinite Horse Stamina", "طاقة الخيل لا نهائية", C("Inf Horse Stamina")),
                OnOff("Stealth Mode", "وضع التخفي", C("Stealth Mode")), OnOff("Ignore Gloom", "الغلوم ما يأثر فيك", C("Ignore Gloom Effects")), OnOff("Perfect Temperature", "الحر والبرد ما يأثرون", C("Perfect Thermometer")),
                OnOff("Always Run", "الجري دايم", C("Default Movement is Running")),
                Multi("Longer Days", "نهار أطول", ("x2", "×2", new[] { C("2x Longer Days") }), ("x3", "×3", new[] { C("3x Longer Days") }), ("x4", "×4", new[] { C("4x Longer Days") })),
                OnOff("Fast Travel Everywhere", "تنقّل سريع لكل الأماكن", C("Fast Travel All Shrines"), C("Fast Travel All Roots")), OnOff("Show Everything on Map", "إظهار كل شي بالخريطة", show),
                OnOff("Instant Companion Skills", "مهارات الرفاق فورية", C("Instant Companion Skills")), OnOff("Dive Boost", "غطس أسرع", C("Dive Boost")),
                OnOff("Walk Through Gates (ZL+A)", "المشي خلال البوابات (ZL+A)", C("walk through gate ZL+A")), OnOff("Infinite Amiibo", "أميبو بلا حد", C("Inf Amiibo Usage")), OnOff("No Fog", "بدون ضباب", C("Disable Fog")),
            }),
            ["0400486024DEC000"] = L("0400486024DEC000", new()
            {
                OnOff("Max Hearts", "قلوب كاملة", M("Max Hearts")), OnOff("Infinite Rupees", "روبيز لا نهائية", M("Infinite Rupees")), OnOff("Infinite Arrows", "أسهم لا نهائية", M("Infinite Arrows")),
                OnOff("Infinite Bombs", "قنابل لا نهائية", M("Infinite Bombs"), M("Infinite Bombchus")), OnOff("Infinite Deku Nuts & Sticks", "مكسرات وعصي ديكو لا نهائية", M("Infinite Deku Nuts"), M("Infinite Deku Sticks")),
                OnOff("Infinite Seeds", "بذور لا نهائية", M("Infinite Seeds")), OnOff("Infinite Magic Beans", "فول سحري لا نهائي", M("Infinite Magic Beans")),
            }),
        };
        var db = new Dictionary<string, CheatList>();
        foreach (var x in scan.Where(x => x.system is "switch" or "switch2" && x.id != null && Regex.IsMatch(x.id, "^[0-9A-Fa-f]{16}$")))
        {
            var k = Key(x.file); var tid = x.id!.ToUpperInvariant();
            var ld = Path.Combine(load, tid); if (!Directory.Exists(ld)) continue;   // no add-on folders on this PC (a new PC): no list
            if (hand.TryGetValue(tid, out var h)) { db[k] = h; continue; }
            var found = new Dictionary<string, string>();
            foreach (var d in Directory.GetDirectories(ld).OrderBy(d => d))
            {
                var n = Path.GetFileName(d);
                if (!Regex.IsMatch(n, @"^\[(Cheat|Mod)\]") && !Directory.Exists(Path.Combine(d, "cheats"))) continue;
                var c = Cat(Regex.Replace(n, @"^\[(Cheat|Mod)\]\s*", "")); if (c != null && !found.ContainsKey(c)) found[c] = n;
            }
            if (found.Count == 0) continue;
            db[k] = L(tid, SortCats(found.Keys).Select(c => FromCat(c, found[c])).ToList());
        }
        return db;
    }
}
