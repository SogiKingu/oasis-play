// The mod store of a Switch game's page («المودات»): Lichii's own public catalog (tools/modstore-server/API.md in zortos293/Lichii),
// the same mods Lichii's Mod Store offers, installed the way it installs them, so Lichii sees them as its own:
//   load/<title id>/<mod id>/ with exefs / romfs / cheats inside and .lichii-mod-store.json (schema 1) beside them.
// Three sources: GitHub patches (pchtxt / ips / one cheat section, raw from the pinned commit, length and SHA-256 checked), GameBanana
// archives (.zip / .rar / .7z, up to 2 GiB: the one folder with exefs / romfs / cheats in it) and the catalog's own ZIPs.
// Lichii checks the game's build when it installs; we cannot read the build without the game's keys, so a GitHub mod brings its file
// for every build it has: Lichii applies only the one named for (or written for) the game's build, the others are never read.
// Everything is staged in a folder beside the mod and moved in at the end; a folder of the same name that the store did not put
// there is never touched. Windows and Linux alike (RAR and 7z: SharpCompress).
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

public sealed class StoreMod
{
    public string Id = "", Name = "", Summary = "", Author = "", Type = "", Source = "";
    public string Pic = "";    // a store mod's picture on the internet ("" = it has none)
    public string Pack = "";   // a Wii U graphic pack: its rules.txt as Cemu's settings.xml names it ("graphicPacks/downloadedGraphicPacks/.../rules.txt")
    public bool Installed;
    /// a choice inside a Wii U pack (one category of its presets, "" for a pack with no categories): Parent the pack, Choices its presets
    /// that can be picked now (their conditions hold, as in Cemu), Pick the one in use
    public StoreMod? Parent; public string Cat = "", CatAr = ""; public List<string> Choices = new(); public int Pick;
    /// a mod's choices (shown in the box beside the list, not in it)
    public List<StoreMod> Opts = new();
    public object? Tag;   // a PS3 patch: its Setup.Toggle; a group of them (the same patch at other sizes): their List<Setup.Toggle>; the «60 إطار» card: the store mod it installs
    /// a Switch store mod against the game's build as Lichii last loaded it (ModStore.Fps60): 2 written for it, 1 cannot be told, 0 written
    /// for other builds, -1 not looked at. Known: the game's build is known; Ver: the game's version then ("4.0.1")
    public int Fit = -1; public bool Known; public string Ver = "";
}

public static class ModStore
{
    const string Origin = "https://lichii-api.zortos.me", Manifest = ".lichii-mod-store.json";
    static readonly Lazy<HttpClient?> http = new(() =>
    {
        if (!Net.HasOpenSsl3) return null;
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("OasisPlay/" + Setup.SelfUpdate.Version);
        c.DefaultRequestHeaders.Add("X-Lichii-Catalog-Features", "github-v1");
        return c;
    });

    /// the catalog's address: Lichii's own setting (mod_store_api_url) when it has one, else its default
    static string Api
    {
        get
        {
            try
            {
                var cfg = Path.Combine(Setup.EmuDirs.LiCfg, "qt-config.ini");
                if (File.Exists(cfg) && Regex.Match(File.ReadAllText(cfg), @"(?m)^mod_store_api_url=(https://[^\s]+)\s*$") is { Success: true } m) return m.Groups[1].Value.TrimEnd('/');
            }
            catch { }
            return Origin;
        }
    }
    /// where Lichii looks for this game's mods (a test: under OASIS_TEST_STORE, nothing of the real one changes)
    public static string LoadDir(string tid) => GameSetting.TestStore is { } t ? Path.Combine(t, "load", tid) : Path.Combine(Setup.EmuDirs.LiData, "load", tid);

    static string GetText(string url)
    {
        if (Net.Offline) throw new Exception("offline (test)");
        if (http.Value is { } c)
        {
            using var t = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            using var r = c.GetAsync(url, t.Token).GetAwaiter().GetResult();
            if (!r.IsSuccessStatusCode) throw new HttpRequestException($"{(int)r.StatusCode} {url}");
            return r.Content.ReadAsStringAsync(t.Token).GetAwaiter().GetResult();
        }
        // (Linux without OpenSSL 3: the system's curl, as Net.cs does)
        var p = Process.Start(new ProcessStartInfo("curl", new[] { "-sSfL", "--max-time", "45", "-A", "OasisPlay/" + Setup.SelfUpdate.Version, "-H", "X-Lichii-Catalog-Features: github-v1", url }) { RedirectStandardOutput = true, RedirectStandardError = true })!;
        var o = p.StandardOutput.ReadToEnd(); p.WaitForExit(); if (p.ExitCode != 0) throw new Exception("curl " + p.ExitCode + " " + url); return o;
    }

    // ================= Wii U: Cemu's graphic packs (cemu-project/cemu_graphic_packs, already on the PC: Cemu and our updater fetch
    // them) as the same switches. A pack is on when settings.xml has its <Entry> without disabled="true"; on with its default preset,
    // as Cemu's own Graphic packs window does. The workarounds (only "if you have issues") and the ones for the other renderer are left out.
    static string CemuSettings => GameSetting.TestStore is { } t ? Path.Combine(t, "cemu-settings.xml") : Path.Combine(Setup.EmuDirs.CemuCfg, "settings.xml");
    static string CemuText() { var f = CemuSettings; if (!File.Exists(f) && GameSetting.TestStore != null) { var real = Path.Combine(Setup.EmuDirs.CemuCfg, "settings.xml"); if (File.Exists(real)) File.Copy(real, f); } return File.Exists(f) ? File.ReadAllText(f) : ""; }
    static string EntryRx(string pack) => "(?s)<Entry filename=\"" + Regex.Escape(pack) + "\"([^>]*?)(/>|>.*?</Entry>)";
    /// the game's graphic packs (inCheats: the packs «أكواد الغش» already has a switch for; a cheat pack not in that list is shown here,
    /// so no pack of the game is in neither tab)
    public static List<StoreMod> CemuList(string tid, ICollection<string> inCheats)
    {
        // (Cemu's community packs are in downloadedGraphicPacks; any other folder in graphicPacks is one the player put there: «موداتك»)
        var gp = Path.Combine(Setup.EmuDirs.CemuData, "graphicPacks"); var top = Path.Combine(gp, "downloadedGraphicPacks"); var l = new List<StoreMod>(); if (!Directory.Exists(gp)) return l;
        if (!ulong.TryParse(tid, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var want)) return l;
        var xml = CemuText(); bool vulkan = !Regex.IsMatch(xml, "<api>0</api>");
        foreach (var f in Directory.EnumerateFiles(gp, "rules.txt", SearchOption.AllDirectories))
        {
            bool own = !Path.GetFullPath(f).StartsWith(Path.GetFullPath(top) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            string x; try { if (new FileInfo(f).Length > 512 * 1024) continue; x = File.ReadAllText(f); } catch { continue; }
            var def = Regex.Match(x, @"(?s)\[Definition\](.*?)(?=^\s*\[|\z)", RegexOptions.Multiline).Groups[1].Value;
            string Key(string k) => Regex.Match(def, @"(?im)^\s*" + k + @"\s*=\s*""?(.*?)""?\s*$").Groups[1].Value.Trim();
            // (compared as numbers, as Cemu does: some packs write "5000010143500" for 0005000010143500)
            if (!Key("titleIds").Split(',').Any(t => ulong.TryParse(t.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var tn) && tn == want)) continue;
            var rf = Key("rendererFilter").ToLowerInvariant(); if (rf != "" && rf != (vulkan ? "vulkan" : "opengl")) continue;
            if (int.TryParse(Key("version"), out var ver) && ver < 3) continue;   // (Cemu itself skips these: "Outdated graphic pack")
            var path = Key("path"); var seg = path.Split('/'); var cat = seg.Length > 2 ? seg[1] : "";
            var pack = "graphicPacks/" + Path.GetRelativePath(gp, f).Replace('\\', '/');
            if (!own && (cat is "Workarounds" or "!Override" || inCheats.Contains(pack))) continue;   // (the player's own packs: every one)
            string type = own ? "own" : cat == "Cheats" ? "cheats" : Regex.IsMatch(path, @"(?i)fps|frame ?rate") ? "fps" : cat is "Mods" ? "gameplay" : "graphics";
            var on = Regex.Match(xml, EntryRx(pack)); var name = Key("name"); if (name == "") name = seg[^1];
            l.Add(new StoreMod { Id = pack, Pack = pack, Name = Clean(name), Summary = Clean(Key("description").Replace("|", "\n")), Author = "", Type = type, Source = "cemu", Installed = on.Success && !on.Groups[1].Value.Contains("disabled=\"true\"") });
        }
        int Rank(string t) => t switch { "own" => -1, "fps" => 0, "graphics" => 1, "gameplay" => 2, "cheats" => 4, _ => 5 };
        return CemuRows(l.OrderBy(m => Rank(m.Type)).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase));
    }
    /// the packs, each with its choices (shown beside the list)
    public static List<StoreMod> CemuRows(IEnumerable<StoreMod> packs)
    {
        var xml = CemuText(); var l = packs.ToList();
        foreach (var p in l) try { p.Opts = Choices(p, xml); } catch (Exception e) { p.Opts = new(); Ui.Log($"mods: {p.Pack} choices: {e.Message}"); }
        return l;
    }
    /// a pack's choices worked out again (one of them changed: it can bring or hide others)
    public static void CemuOpts(StoreMod p) { try { p.Opts = Choices(p, CemuText()); } catch (Exception e) { Ui.Log($"mods: {p.Pack} choices: {e.Message}"); } }
    // ---- a Wii U pack's choices: its [Preset]s by category, each shown only while its condition holds (they follow the other choices,
    // as Cemu shows them: FPS++ "Advanced Settings" brings more). What is picked stays in settings.xml (<Preset><category/><preset/>)
    sealed record Preset(string Name, string Cat, string Cond, bool Default, List<(string var, string val)> Vars);
    static (List<(string var, string val)> defs, List<Preset> presets) Presets(string file)
    {
        var defs = new List<(string, string)>(); var l = new List<Preset>(); string sec = "", name = "", cat = "", cond = ""; bool def = false; var vars = new List<(string, string)>();
        void Flush() { if (sec == "preset" && name != "") l.Add(new Preset(name, cat, cond, def, vars)); }
        foreach (var raw in File.ReadLines(file))
        {
            var s = raw.Trim(); if (s == "" || s.StartsWith('#')) continue;
            if (s.StartsWith('[')) { Flush(); sec = s.StartsWith("[Preset]", StringComparison.OrdinalIgnoreCase) ? "preset" : s.StartsWith("[Default]", StringComparison.OrdinalIgnoreCase) ? "default" : "other"; name = cat = cond = ""; def = false; vars = new(); continue; }
            var m = Regex.Match(s, @"^\$(\w+)(?::\w+)?\s*=\s*(.*?)\s*(#.*)?$");
            if (m.Success) { if (sec == "default") defs.Add((m.Groups[1].Value, m.Groups[2].Value)); else if (sec == "preset") vars.Add((m.Groups[1].Value, m.Groups[2].Value)); continue; }
            if (sec != "preset" || Regex.Match(s, @"^(\w+)\s*=\s*(.*)$") is not { Success: true } kv) continue;
            var v = kv.Groups[2].Value.Trim().Trim('"');
            switch (kv.Groups[1].Value.ToLowerInvariant()) { case "name": name = v; break; case "category": cat = v; break; case "condition": cond = v; break; case "default": def = v is "1" or "true"; break; }
        }
        Flush(); return (defs, l);
    }
    /// Cemu's conditions: numbers, $names, + - * / %, ( ), == != < > <= >=, && || !
    static double Eval(string e, Func<string, double> var)
    {
        int p = 0;
        void Sp() { while (p < e.Length && char.IsWhiteSpace(e[p])) p++; }
        bool Eat(string t) { Sp(); if (p + t.Length <= e.Length && string.CompareOrdinal(e, p, t, 0, t.Length) == 0) { p += t.Length; return true; } return false; }
        double B(bool b) => b ? 1 : 0;
        double Or() { var a = And(); while (Eat("||")) { var b = And(); a = B(a != 0 || b != 0); } return a; }
        double And() { var a = Cmp(); while (Eat("&&")) { var b = Cmp(); a = B(a != 0 && b != 0); } return a; }
        double Cmp()
        {
            var a = Add();
            while (true)
                if (Eat("==")) a = B(a == Add()); else if (Eat("!=")) a = B(a != Add()); else if (Eat("<=")) a = B(a <= Add()); else if (Eat(">=")) a = B(a >= Add());
                else if (Eat("<")) a = B(a < Add()); else if (Eat(">")) a = B(a > Add()); else return a;
        }
        double Add() { var a = Mul(); while (true) if (Eat("+")) a += Mul(); else if (Eat("-")) a -= Mul(); else return a; }
        double Mul() { var a = Un(); while (true) if (Eat("*")) a *= Un(); else if (Eat("/")) { var b = Un(); a = b == 0 ? 0 : a / b; } else if (Eat("%")) { var b = Un(); a = b == 0 ? 0 : a % b; } else return a; }
        double Un()
        {
            if (Eat("-")) return -Un(); if (Eat("!")) return B(Un() == 0); if (Eat("(")) { var a = Or(); if (!Eat(")")) throw new FormatException(e); return a; }
            Sp(); int s = p;
            if (p < e.Length && e[p] == '$') { p++; s = p; while (p < e.Length && (char.IsLetterOrDigit(e[p]) || e[p] == '_')) p++; return var(e[s..p]); }
            if (p + 1 < e.Length && e[p] == '0' && (e[p + 1] | 32) == 'x') { p += 2; s = p; while (p < e.Length && Uri.IsHexDigit(e[p])) p++; return Convert.ToInt64(e[s..p], 16); }
            while (p < e.Length && (char.IsDigit(e[p]) || e[p] == '.')) p++;
            if (s == p) throw new FormatException(e); return double.Parse(e[s..p], CultureInfo.InvariantCulture);
        }
        var r = Or(); Sp(); if (p != e.Length) throw new FormatException(e); return r;
    }
    static Dictionary<string, string> Saved(string xml, string pack)
    {
        var d = new Dictionary<string, string>(); var e = Regex.Match(xml, EntryRx(pack)); if (!e.Success) return d;
        foreach (Match p in Regex.Matches(e.Groups[2].Value, @"(?s)<Preset>\s*(?:<category>(.*?)</category>\s*)?<preset>(.*?)</preset>\s*</Preset>"))
            d[WebUtility.HtmlDecode(p.Groups[1].Value)] = WebUtility.HtmlDecode(p.Groups[2].Value);
        return d;
    }
    static List<StoreMod> Choices(StoreMod pack, string xml)
    {
        var file = Path.Combine(Setup.EmuDirs.CemuData, pack.Pack); var rows = new List<StoreMod>(); if (!File.Exists(file)) return rows;
        var (defs, ps) = Presets(file); if (ps.Count < 2) return rows;
        var saved = Saved(xml, pack.Pack); var cats = ps.Select(x => x.Cat).Distinct().ToList(); var pick = new Dictionary<string, Preset?>();
        var vars = new Dictionary<string, double>();
        double V(string n) => vars.TryGetValue(n, out var d) ? d : 0;
        double Num(string s) { if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d; try { return Eval(s, V); } catch { return 0; } }
        bool Shown(Preset x) { if (x.Cond == "") return true; try { return Eval(x.Cond, V) != 0; } catch { return true; } }
        for (int pass = 0; pass < 3; pass++)   // (a choice can show or hide another's presets: worked out again until it settles)
        {
            vars.Clear(); foreach (var (k, s) in defs) vars[k] = Num(s);
            foreach (var q in pick.Values) if (q != null) foreach (var (k, s) in q.Vars) vars[k] = Num(s);
            foreach (var c in cats)
            {
                var vis = ps.Where(x => x.Cat == c && Shown(x)).ToList();
                var q = vis.FirstOrDefault(x => saved.TryGetValue(c, out var sn) && x.Name == sn) ?? vis.FirstOrDefault(x => x.Default) ?? vis.FirstOrDefault();
                pick[c] = q; if (q != null) foreach (var (k, s) in q.Vars) vars[k] = Num(s);
            }
        }
        foreach (var c in cats)
        {
            var vis = ps.Where(x => x.Cat == c && Shown(x)).Select(x => x.Name).Distinct().ToList();
            if (vis.Count < 2 || pick.GetValueOrDefault(c) is not { } q) continue;
            rows.Add(new StoreMod { Id = pack.Pack + "|" + c, Name = c, Summary = pack.Summary, Type = pack.Type, Source = "choice", Parent = pack, Cat = c, Choices = vis, Pick = Math.Max(0, vis.IndexOf(q.Name)) });
        }
        return rows;
    }
    /// a pack's choice kept in Cemu's settings.xml (its other choices as they were)
    public static void CemuPick(StoreMod c, int to)
    {
        var x = CemuText(); var pack = c.Parent!; var e = Regex.Match(x, EntryRx(pack.Pack)); if (!e.Success) throw new Exception("the pack is not in Cemu's settings");
        var saved = Saved(x, pack.Pack); saved[c.Cat] = c.Choices[to];
        var sb = new StringBuilder(">\n");
        foreach (var (cat, pr) in saved)
        {
            sb.Append("            <Preset>\n"); if (cat != "") sb.Append($"                <category>{System.Security.SecurityElement.Escape(cat)}</category>\n");
            sb.Append($"                <preset>{System.Security.SecurityElement.Escape(pr)}</preset>\n            </Preset>\n");
        }
        sb.Append("        </Entry>");
        x = x[..e.Index] + $"<Entry filename=\"{pack.Pack}\"{e.Groups[1].Value.TrimEnd()}" + sb + x[(e.Index + e.Length)..];
        File.WriteAllText(CemuSettings, x); c.Pick = to; Ui.Log($"mods: Cemu pack {pack.Pack}: {(c.Cat == "" ? "" : c.Cat + " = ")}{c.Choices[to]}");
    }

    // ================= a PS3 game's RPCS3 patches (the same list as Game files): on / off in RPCS3's patch_config.yml
    public static List<StoreMod> Ps3List(string rom)
    {
        var (id, ver) = Setup.GameScan.Ps3Of(rom); if (id == null) return new();
        string Kind(string n) => Regex.IsMatch(n, @"(?i)fps|frame ?rate|vsync") ? "fps" : Regex.IsMatch(n, @"(?i)resolution|blur|bloom|depth of field|\bdof\b|\baa\b|anti-?alias|shadow|fog|filter|aspect|widescreen|ultrawide|16:9|21:9|\bhud\b|letterbox|black bars|sharpen") ? "graphics" : "patch";
        int Rank(string t) => t switch { "fps" => 0, "graphics" => 1, _ => 2 };
        // the same patch at other sizes ("… 21:9 (2560x1080)", "(3440x1440)"; "1080p", "4K"): one row, its size a choice beside the list
        static (string head, string size) Split(string n) => Regex.Match(n, @"^(.*?\S)\s*\(?\s*(\d{3,4}\s*[x×]\s*\d{3,4}|\d{3,4}p|[2458]K)\s*\)?$", RegexOptions.IgnoreCase) is { Success: true } m ? (m.Groups[1].Value.TrimEnd(' ', '-', ':'), m.Groups[2].Value) : (n, "");
        var all = Setup.GameScan.Ps3Patches(id, ver); var l = new List<StoreMod>();
        foreach (var g in all.GroupBy(t => Split(t.name) is { size.Length: > 0 } s ? s.head : "\0" + t.name))
        {
            var ts = g.ToList(); var first = ts[0]; var (au, no) = Setup.GameScan.PatchAbout.GetValueOrDefault(first.name);
            if (ts.Count == 1) { l.Add(new StoreMod { Id = first.name, Name = first.name, Author = au ?? "", Summary = no ?? "", Type = Kind(first.name), Source = "rpcs3", Installed = first.on, Tag = first }); continue; }
            var grp = new StoreMod { Id = g.Key, Name = g.Key, Author = au ?? "", Summary = no ?? "", Type = Kind(g.Key + " resolution"), Source = "rpcs3", Installed = ts.Any(t => t.on), Tag = ts };
            grp.Opts.Add(new StoreMod { Id = g.Key + "|size", Source = "choice", Parent = grp, Cat = "Size", CatAr = "المقاس", Choices = ts.Select(t => Split(t.name).size).ToList(), Pick = Math.Max(0, ts.FindIndex(t => t.on)) });
            l.Add(grp);
        }
        return l.OrderBy(m => Rank(m.Type)).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
    /// a patch on / off; a group: the size picked on, the others off
    public static void Ps3Set(StoreMod m, bool on)
    {
        if (m.Tag is List<Setup.Toggle> ts)
        {
            int k = m.Opts.Count > 0 ? m.Opts[0].Pick : 0;
            for (int i = 0; i < ts.Count; i++) { bool want = on && i == k; if (ts[i].on != want) { Setup.GameFilesWindow.Rpcs3Patch(ts[i], want); ts[i].on = want; } }
        }
        else { var t = (Setup.Toggle)m.Tag!; Setup.GameFilesWindow.Rpcs3Patch(t, on); t.on = on; }
        m.Installed = on; Ui.Log($"mods: RPCS3 patch {(on ? "on" : "off")}: {m.Name}");
    }
    /// a group's size: kept, and when the group is on the patch of that size is the one on
    public static void Ps3Pick(StoreMod c, int to) { c.Pick = to; if (c.Parent is { Installed: true } g) Ps3Set(g, true); Ui.Log($"mods: RPCS3 {c.Parent?.Name}: {c.Choices[to]}"); }
    /// a mod's choice changed (Cemu's settings or RPCS3's patches)
    public static void Pick(StoreMod c, int to)
    {
        if (c.Parent?.Source == "rpcs3") Ps3Pick(c, to);
        else { CemuPick(c, to); CemuOpts(c.Parent!); }
    }
    /// a graphic pack on or off in Cemu's settings.xml (its chosen presets kept)
    public static void CemuSet(StoreMod m, bool on)
    {
        var x = CemuText(); if (x == "") throw new Exception(Lang.Tr("إعدادات Cemu مو موجودة، شغّل أي لعبة وي يو مرة", "Cemu's settings are not there: start any Wii U game once"));
        var rx = EntryRx(m.Pack); var e = Regex.Match(x, rx);
        if (e.Success)
        {
            var attrs = Regex.Replace(e.Groups[1].Value, @"\s*disabled=""true""", "") + (on ? "" : " disabled=\"true\"");
            x = x[..e.Index] + $"<Entry filename=\"{m.Pack}\"{attrs}{e.Groups[2].Value}" + x[(e.Index + e.Length)..];
        }
        else if (on)
        {
            var n = $"<Entry filename=\"{m.Pack}\"/>";
            x = x.Contains("<GraphicPack/>") ? x.Replace("<GraphicPack/>", $"<GraphicPack>\n        {n}\n    </GraphicPack>") : x.Contains("</GraphicPack>") ? x.Replace("</GraphicPack>", $"    {n}\n    </GraphicPack>") : throw new Exception("no <GraphicPack> in Cemu's settings");
        }
        File.WriteAllText(CemuSettings, x); m.Installed = on; Ui.Log($"mods: Cemu pack {(on ? "on" : "off")}: {m.Pack}");
    }

    /// the mods the catalog has for this game (only the ones that can be installed from here), the ones already in Lichii marked
    public static List<StoreMod> List(string tid)
    {
        var l = new List<StoreMod>(); int? off = 0;
        for (int page = 0; off != null && page < 6; page++)
        {
            var j = JsonNode.Parse(GetText($"{Api}/api/v1/mods?title_id={tid}&installable=1&limit=100&offset={off}"))!;
            foreach (var m in j["mods"]!.AsArray())
            {
                if ((bool?)m!["demo"] == true) continue;
                l.Add(new StoreMod { Id = (string?)m["id"] ?? "", Name = Clean((string?)m["name"]), Summary = Clean((string?)m["summary"]), Author = Clean((string?)m["author"]), Type = (string?)m["type"] ?? "", Source = (string?)m["source"] ?? "",
                    Pic = (string?)m["preview_url"] is { } pu && Uri.TryCreate(pu, UriKind.Absolute, out var pui) && pui.Scheme == "https" ? pu : "" });
            }
            off = (int?)j["next_offset"];
        }
        l.RemoveAll(m => !Regex.IsMatch(m.Id, "^[a-z0-9][a-z0-9._-]{0,62}$"));
        foreach (var m in l) m.Installed = Owned(Path.Combine(LoadDir(tid), m.Id), tid) != null;
        // the frame-rate mods first (what most people come for), then the picture, the game itself, translations, cheats;
        // on an Arabic screen the Arabic translations before them all
        return l.OrderBy(m => KindRank(Kind(m))).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
    /// a translation into Arabic (the catalog has one type for every language: told by the mod's own words)
    public static bool Arabic(StoreMod m) => m.Type == "translation" && Regex.IsMatch(m.Name + " " + m.Summary, @"(?i)arab|[\u0600-\u06FF]");
    /// a store mod's kind as the list and its filter show it: the catalog's own types (fps, graphics, gameplay, translation, cheats; any
    /// other: "other"), and on an Arabic screen "arabic" for a translation into Arabic
    public static string Kind(StoreMod m) => !Lang.En && Arabic(m) ? "arabic" : m.Type is "fps" or "graphics" or "gameplay" or "translation" or "cheats" ? m.Type : "other";
    public static int KindRank(string k) => k switch { "arabic" => -1, "fps" => 0, "graphics" => 1, "gameplay" => 2, "translation" => 3, "cheats" => 4, _ => 5 };

    // ================= the game's build. Lichii's log says it each time the game starts ("Patching ExeFS for title_id=…", the main
    // module's "build_id=…, name=main", then "Booting game: <id> | <name> | <version>"); kept in Tools/cache/mods/builds.json, so it is
    // known once the game ran. Never read out of the game's file (that needs its keys). It is the last start's: an update put in since
    // then is not seen until the game starts again, so the page says "as it last started".
    public static (string build, string ver) GameBuild(string tid)
    {
        tid = tid.ToUpperInvariant(); var test = GameSetting.TestStore;
        var file = test != null ? Path.Combine(test, "builds.json") : Path.Combine(Paths.Root, "Tools", "cache", "mods", "builds.json");
        Dictionary<string, string[]> all = new(); bool changed = false;
        try { if (File.Exists(file)) all = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(file)) ?? new(); } catch { }
        try
        {
            var dir = test != null ? Path.Combine(test, "log") : Path.Combine(Setup.EmuDirs.LiData, "log");
            if (Directory.Exists(dir))
                foreach (var f in Directory.GetFiles(dir, "*_log.txt*").OrderBy(File.GetLastWriteTimeUtc))   // (the older one first: the newest start wins)
                {
                    if (new FileInfo(f).Length > 64L << 20) continue;
                    string cur = "", main = "";
                    void Keep(string id, string build, string? ver)
                    {
                        all.TryGetValue(id, out var was); var now = new[] { build, ver ?? (was is { Length: > 1 } && was[0] == build ? was[1] : "") };
                        if (was == null || was.Length < 2 || was[0] != now[0] || was[1] != now[1]) { all[id] = now; changed = true; }
                    }
                    using var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var r = new StreamReader(fs);
                    while (r.ReadLine() is { } l)
                    {
                        if (l.Contains("Patching ExeFS for title_id=") && Regex.Match(l, "title_id=([0-9A-Fa-f]{16})") is { Success: true } a) { cur = a.Groups[1].Value.ToUpperInvariant(); main = ""; }
                        else if (l.Contains("name=main") && Regex.Match(l, @"build_id=([0-9A-Fa-f]{8,64}), name=main\s*$") is { Success: true } b) { main = b.Groups[1].Value.ToUpperInvariant(); if (cur != "") Keep(cur, main, null); }
                        else if (l.Contains("Booting game: ") && Regex.Match(l, @"Booting game: ([0-9A-Fa-f]{16}) \| .* \| ([^|]*)$") is { Success: true } c && main != "")
                        {
                            var id = c.Groups[1].Value.ToUpperInvariant(); if (cur == "" || cur == id) Keep(id, main, c.Groups[2].Value.Trim());
                        }
                    }
                }
        }
        catch (Exception e) { Ui.Log("mods: Lichii's log: " + e.Message); }
        if (changed) try { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(all)); } catch { }
        return all.TryGetValue(tid, out var hit) && hit.Length >= 2 && hit[0] != "" ? (hit[0], hit[1]) : ("", "");
    }
    /// a GitHub mod's files against the game's main build: 2 one of them is for it; 0 every file names a build of the main module and none
    /// is this one; 1 cannot be told (a file that does not say which module it is for may still be right: the catalog's own rule)
    static int Fits(JsonNode detail, string build)
    {
        if (build == "" || detail["github"]?["builds"] is not JsonArray bs) return 1;
        static string Z(string id) => id.ToUpperInvariant().TrimEnd('0');
        var g = build.ToUpperInvariant(); int n = 0; bool allMain = true;
        foreach (var b in bs)
        {
            if (b?["download"] == null) continue; var id = ((string?)b["id"] ?? "").ToUpperInvariant(); if (id.Length < 16) continue;
            n++; if (id.Length == 16 ? g.PadRight(16, '0').StartsWith(id, StringComparison.Ordinal) : Z(id) == Z(g)) return 2;
            if ((string?)b["target"] != "main") allMain = false;
        }
        return n > 0 && allMain ? 0 : 1;
    }
    /// a frame-rate mod or cheat by its name ("60 FPS", "60fps Stable", "Stabilize FPS"); not a picture mod that names a rate
    public static bool FpsName(string n) => Regex.IsMatch(n, @"(?i)(\b|\d)fps\b") && !Regex.IsMatch(n, "(?i)resolution");
    /// the store's 60 FPS mod for the «60 إطار» card: of the game's frame-rate mods named for 60, the one written for the game's build when
    /// there is one, else the plainest; its Fit says which, and nothing is claimed that the files do not say. null: the store has none
    public static StoreMod? Fps60(string tid, List<StoreMod> store)
    {
        static bool Starts(string n) => Regex.IsMatch(n, @"(?i)^\W*(\d+\.\s*)?((new|static|dynamic|stable|real|true|force)\s+)*60\s*-?\s*fps");
        var c = store.Where(m => m.Type == "fps" && Regex.IsMatch(m.Name, @"(?i)(?<!\d)60\s*-?\s*fps") && !Regex.IsMatch(m.Name, @"(?i)fix for|^\W*cutscene"))
            .OrderBy(m => Starts(m.Name) ? 0 : 1).ThenBy(m => m.Name.Length).ThenBy(m => m.Id, StringComparer.Ordinal).Take(4).ToList();
        if (c.Count == 0) return null;
        var (build, ver) = GameBuild(tid); var kind = new Dictionary<StoreMod, int>();
        foreach (var m in c)
        {
            m.Known = build != ""; m.Ver = ver; m.Fit = 1; kind[m] = m.Source == "github" ? 1 : 2;
            if (m.Source != "github") continue;   // (a GameBanana file does not say its build: never more than "cannot be told")
            try
            {
                var d = JsonNode.Parse(GetText($"{Api}/api/v1/mods/{m.Id}?installable=1"))!; m.Fit = Fits(d, build);
                if (d["github"]?["builds"] is JsonArray bs && bs.Any(b => (string?)b?["download"]?["kind"] is "pchtxt" or "ips")) kind[m] = 0;   // (a patch of the game's own code before a cheat)
            }
            catch (Exception e) { Ui.Log($"mods: {m.Id} builds: {e.Message}"); }
        }
        var best = c.OrderByDescending(m => m.Fit).ThenBy(m => kind[m]).First();
        Ui.Log($"mods: 60 FPS for {tid}: {best.Id} fit {best.Fit} (game build {(build == "" ? "not known" : build + " " + ver)}; {c.Count} looked at)");
        return best;
    }
    /// a store frame-rate mod and a community frame-rate cheat ("[Community] 60 FPS", Setup/CheatUpdate.cs) are never on together for one
    /// game: with a store one installed, the community ones that are on are switched off in Lichii (their files stay). Returns those names
    public static List<string> FpsOne(string tid)
    {
        var (store, comm) = FpsBoth(tid); if (!store || comm.Count == 0 || !File.Exists(LiQt)) return new();
        var off = Setup.Cheats.LichiiDisabled(LiQt, Dec(tid)); var now = comm.Where(c => !off.Contains(c)).ToList(); if (now.Count == 0) return now;
        Setup.Cheats.SetLichiiDisabled(LiQt, Dec(tid), off.Concat(now).Distinct().ToList()); Ui.Log($"mods: {tid}: a store frame-rate mod is in, switched off: {string.Join(", ", now)}");
        return now;
    }
    /// at a Switch game's start: the same rule for every game that has mods, so a community frame-rate cheat switched on in Game files or in
    /// Lichii itself never runs with a store frame-rate mod (the game's page was not opened). Local files only, never fails the start
    public static void FpsAtStart()
    {
        try
        {
            var all = Path.GetDirectoryName(LoadDir("0100000000000000")); if (all == null || !Directory.Exists(all)) return;
            foreach (var d in Directory.GetDirectories(all)) if (Regex.IsMatch(Path.GetFileName(d), "^[0-9A-Fa-f]{16}$")) FpsOne(Path.GetFileName(d).ToUpperInvariant());
        }
        catch (Exception e) { Ui.Log("mods: frame-rate check at start: " + e.Message); }
    }
    /// the store has a frame-rate mod installed for this game
    public static bool HasStoreFps(string tid) => FpsBoth(tid).store;
    public static bool CommunityFps(string folder) => folder.StartsWith("[Community]", StringComparison.OrdinalIgnoreCase) && FpsName(folder[11..]);
    static (bool store, List<string> comm) FpsBoth(string tid)
    {
        var dir = LoadDir(tid); bool store = false; var comm = new List<string>(); if (!Directory.Exists(dir)) return (false, comm);
        var offNow = new List<string>(); try { if (File.Exists(LiQt)) offNow = Setup.Cheats.LichiiDisabled(LiQt, Dec(tid)).ToList(); } catch { }
        foreach (var d in Directory.GetDirectories(dir))
        {
            var n = Path.GetFileName(d); if (n.StartsWith('.')) continue;
            if (Owned(d, tid) is { } j) store |= !offNow.Contains(n) && FpsName((string?)j["name"] ?? "");   // (a store mod switched off by hand in Game files or Lichii is not "in")
            else if (CommunityFps(n)) comm.Add(n);
        }
        return (store, comm);
    }
    /// a Switch game's title ID by its name, for a file that does not say it (an .nsp without a ticket): the store's own list of games, kept in
    /// Tools/cache/mods for a month. Only the very same name counts; a name with several (regions): the one the player has mods for, else none
    public static string? IdByName(string rom)
    {
        static string N(string s) => Regex.Replace(Regex.Replace(Regex.Replace(s.ToLowerInvariant().Replace("&", "and"), @"[\(\[].*?[\)\]]", ""), "[^a-z0-9]", ""), "^the", "");
        var file = Path.Combine(Paths.Root, "Tools", "cache", "mods", "games.json"); Dictionary<string, List<string>>? all = null;
        try { if (File.Exists(file)) all = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(file)); } catch { }
        if (all == null || DateTime.UtcNow - File.GetLastWriteTimeUtc(file) > TimeSpan.FromDays(30))
            try
            {
                var fresh = new Dictionary<string, List<string>>(); int? off = 0;
                for (int page = 0; off != null && page < 40; page++)
                {
                    var j = JsonNode.Parse(GetText($"{Api}/api/v1/games?limit=100&offset={off}"))!;
                    foreach (var g in j["games"]!.AsArray())
                        if (((string?)g!["title_id"] ?? "").ToUpperInvariant() is var t && Regex.IsMatch(t, "^[0-9A-F]{16}$") && N((string?)g["name"] ?? "") is { Length: > 0 } n)
                        { if (!fresh.TryGetValue(n, out var ids)) fresh[n] = ids = new(); if (!ids.Contains(t)) ids.Add(t); }
                    off = (int?)j["next_offset"];
                }
                all = fresh; Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(all));
            }
            catch (Exception e) { Ui.Log("mods: the store's games: " + e.Message); }
        if (all == null || !all.TryGetValue(N(Path.GetFileNameWithoutExtension(rom)), out var hit)) return null;
        return hit.Count == 1 ? hit[0] : hit.Where(t => Directory.Exists(LoadDir(t))).ToList() is { Count: 1 } one ? one[0] : null;
    }
    // ---- a store mod's picture (preview_url: GameBanana's mods have one, the GitHub patches do not): fetched when the mod is first shown, then
    // kept in Tools/cache/mods. Not an image, too large or no internet: the mod is shown without it.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> pics = new();   // (the address -> its file; "" = on its way, "-" = none)
    /// the picture's file when it is here; else null, and ready is called once it came
    public static string? Picture(StoreMod m, Action ready)
    {
        if (m.Pic == "") return null;
        if (pics.TryGetValue(m.Pic, out var f)) return f is "" or "-" ? null : f;
        var dir = Path.Combine(Paths.Root, "Tools", "cache", "mods"); var file = Path.Combine(dir, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(m.Pic)))[..24].ToLowerInvariant() + ".img");
        if (File.Exists(file)) { pics[m.Pic] = file; return file; }
        if (!pics.TryAdd(m.Pic, "")) return null;
        _ = Task.Run(() =>
        {
            try
            {
                Directory.CreateDirectory(dir); var tmp = file + ".tmp"; File.WriteAllBytes(tmp, PicBytes(m.Pic));
                using (var c = SkiaSharp.SKCodec.Create(tmp)) if (c == null || c.Info.Width is < 8 or > 8192 || c.Info.Height is < 8 or > 8192) throw new Exception("not a picture");
                File.Move(tmp, file, true); pics[m.Pic] = file;
            }
            catch (Exception e) { pics[m.Pic] = "-"; Ui.Log($"mods: picture of {m.Id}: {e.Message}"); try { File.Delete(file + ".tmp"); } catch { } }
            ready();
        });
        return null;
    }
    /// its picture is still coming (its place is kept free)
    public static bool PictureComing(StoreMod m) => m.Pic != "" && pics.TryGetValue(m.Pic, out var f) && f == "";
    static byte[] PicBytes(string url)
    {
        const int Max = 8 << 20; if (Net.Offline) throw new Exception("offline (test)");
        if (http.Value is not { } c) { var tmp = Path.GetTempFileName(); try { Net.Download(url, tmp); if (new FileInfo(tmp).Length > Max) throw new Exception("too large"); return File.ReadAllBytes(tmp); } finally { File.Delete(tmp); } }
        using var t = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var r = c.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, t.Token).GetAwaiter().GetResult();
        if (!r.IsSuccessStatusCode) throw new HttpRequestException($"{(int)r.StatusCode} {url}");
        using var s = r.Content.ReadAsStream(t.Token); using var ms = new MemoryStream(); var buf = new byte[81920]; int k;
        while ((k = s.Read(buf)) > 0) { ms.Write(buf, 0, k); if (ms.Length > Max) throw new Exception("too large"); }
        return ms.ToArray();
    }
    static string Clean(string? s) => Regex.Replace(s ?? "", @"[\p{Cc}\p{Cf}]+", " ").Trim();

    /// a download or unpack cut off (the app closed half-way) leaves its work folder in the game's load folder: taken away on the next
    /// look, never while one runs here. A store mod set aside for its new version goes back in when the new one never got there.
    static int working;
    static void Tidy(string load, string tid)
    {
        if (Volatile.Read(ref working) > 0 || !Directory.Exists(load)) return;
        foreach (var d in Directory.GetDirectories(load))
        {
            var n = Path.GetFileName(d);
            if (!n.StartsWith(".lichii-mod-store-oasis-") && !n.StartsWith(".oasis-add-")) continue;
            try
            {
                var prev = Path.Combine(d, "previous");
                if (Directory.Exists(prev) && Owned(prev, tid) is { } j && (string?)j["id"] is { Length: > 0 } id && Regex.IsMatch(id, @"^[A-Za-z0-9_.-]+$") && !id.StartsWith('.') && !Directory.Exists(Path.Combine(load, id)))
                    Directory.Move(prev, Path.Combine(load, id));
                Directory.Delete(d, true); Ui.Log($"mods: left from a cut-off install, taken away: {n}");
            }
            catch (Exception e) { Ui.Log($"mods: {n} left as it is: {e.Message}"); }
        }
    }

    /// the mod's store file in its folder (null: not the store's: never replaced or deleted from here)
    static JsonNode? Owned(string dir, string tid)
    {
        try
        {
            var f = Path.Combine(dir, Manifest); if (!File.Exists(f) || new FileInfo(f).Length > 64 * 1024) return null;
            var j = JsonNode.Parse(File.ReadAllText(f)); return (int?)j?["schema"] == 1 && string.Equals((string?)j?["title_id"], tid, StringComparison.OrdinalIgnoreCase) ? j : null;
        }
        catch { return null; }
    }

    // ================= the player's own Switch mods: any folder in the game's load folder the store did not put there (copied by hand,
    // from another program, or added from a file here). Never deleted from here: their switch is Lichii's own on / off ([DisabledAddOns]).
    static string LiQt => GameSetting.TestStore is { } t ? Path.Combine(t, "qt-config.ini") : Path.Combine(Setup.EmuDirs.LiCfg, "qt-config.ini");
    static string Dec(string tid) => Convert.ToUInt64(tid, 16).ToString();
    /// every folder of the game's mods folder, by its own name, so the list and the folder always match (only the store's are in the other
    /// tab): the mods first, then the cheats. «أكواد الغش» shows many of the cheats under simple names, several folders in one switch;
    /// inCheats says which (folder -> that name), and both tabs switch the same thing in Lichii
    public static List<StoreMod> Own(string tid, IReadOnlyDictionary<string, (string ar, string en)> inCheats)
    {
        var dir = LoadDir(tid); if (!Directory.Exists(dir)) return new();
        Tidy(dir, tid);
        var off = Setup.Cheats.LichiiDisabled(LiQt, Dec(tid));
        return Directory.GetDirectories(dir).Select(d => Path.GetFileName(d)!).Where(n => !n.StartsWith('.') && Owned(Path.Combine(dir, n), tid) == null)
            .Select(n =>
            {
                var has = Parts(Path.Combine(dir, n)); var c = inCheats.TryGetValue(n, out var at) ? at : ("", "");
                bool cheat = c.Item1 != "" || n.StartsWith("[Cheat]", StringComparison.OrdinalIgnoreCase) || has.Count == 1 && has.Contains("cheats");
                return new StoreMod { Id = n, Name = n.Replace('_', ' ').Trim(), Type = cheat ? "cheats" : "own", Source = "own", Installed = !off.Contains(n), CatAr = c.Item1, Cat = c.Item2, Choices = has };
            })
            .OrderBy(m => m.Type == "cheats").ThenBy(m => m.Id, StringComparer.OrdinalIgnoreCase).ToList();
    }
    /// what a mod's folder holds that Lichii reads (none: the mod does nothing, most often one folder too deep)
    static List<string> Parts(string dir)
    {
        try { return Directory.GetDirectories(dir).Select(d => Path.GetFileName(d).ToLowerInvariant()).Where(n => n is "exefs" or "romfs" or "cheats" or "romfs_ext" or "romfslite").OrderBy(n => n, StringComparer.Ordinal).ToList(); }
        catch { return new(); }
    }
    /// the tab opened again: the switches as Lichii has them now (one of its folders may have been switched in «أكواد الغش»)
    public static void OwnAgain(string tid, List<StoreMod> l)
    {
        if (!l.Any(m => m.Source == "own")) return;
        var off = Setup.Cheats.LichiiDisabled(LiQt, Dec(tid)); foreach (var m in l) if (m.Source == "own") m.Installed = !off.Contains(m.Id);
    }
    public static void OwnSet(string tid, StoreMod m, bool on)
    {
        var off = Setup.Cheats.LichiiDisabled(LiQt, Dec(tid)); off.Remove(m.Id); if (!on) off.Add(m.Id);
        Setup.Cheats.SetLichiiDisabled(LiQt, Dec(tid), off); m.Installed = on; Ui.Log($"mods: own mod {(on ? "on" : "off")}: {tid}/{m.Id}");
    }
    /// a mod from a file on the PC (.zip / .rar / .7z): every folder in it with exefs / romfs / cheats becomes one of the game's mods,
    /// named as in the file (the file's name when the mod is at its top). Returns the names added
    public static List<string> AddOwn(string tid, string file, Action<string> say, Func<List<string>, int>? pick = null)
    {
        var load = LoadDir(tid); Directory.CreateDirectory(load); Tidy(load, tid); var tmp = Path.Combine(load, ".oasis-add-" + Guid.NewGuid().ToString("N")[..8]); var added = new List<string>();
        Interlocked.Increment(ref working);
        try
        {
            say(Lang.Tr("يفك الملف…", "Unpacking…")); Unpack(file, tmp);
            var roots = Roots(tmp); if (roots.Count == 0) throw new Exception(Lang.Tr("الملف ما فيه مود للسويتش (مجلد exefs أو romfs)", "The file holds no Switch mod (an exefs or romfs folder)"));
            if (roots.Count > 1 && pick != null)   // (several in one file: all of them, each its own switch, or the one picked)
            {
                var k = pick(new List<string> { Lang.Tr("كلها، كل واحد بزر", "All of them, each with its own switch") }.Concat(roots.Select(r => Path.GetRelativePath(tmp, r).Replace('\\', '/'))).ToList());
                if (k < 0 || k > roots.Count) throw new Exception(Lang.Tr("ما اخترت شي", "Nothing picked")); if (k > 0) roots = new() { roots[k - 1] };
            }
            foreach (var r in roots)
            {
                var name = Regex.Replace(r == tmp ? Path.GetFileNameWithoutExtension(file) : Path.GetFileName(r), @"[<>:""/\\|?*\p{Cc}]", "").Trim().TrimStart('.'); if (name == "") name = "Mod";
                var to = Path.Combine(load, name); for (int k = 2; Directory.Exists(to); k++) to = Path.Combine(load, $"{name} ({k})");
                if (r == tmp) { Directory.CreateDirectory(to); foreach (var s in Directory.GetDirectories(r)) Directory.Move(s, Path.Combine(to, Path.GetFileName(s))); foreach (var s in Directory.GetFiles(r)) File.Move(s, Path.Combine(to, Path.GetFileName(s))); }
                else Directory.Move(r, to);
                added.Add(Path.GetFileName(to));
            }
            // (on at once: a name left switched off in Lichii by an older mod of the same name is taken off its list)
            var off = Setup.Cheats.LichiiDisabled(LiQt, Dec(tid)); if (off.RemoveAll(added.Contains) > 0) Setup.Cheats.SetLichiiDisabled(LiQt, Dec(tid), off);
            Ui.Log($"mods: added from {file}: {string.Join(", ", added)}"); return added;
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } Interlocked.Decrement(ref working); }
    }

    /// takes the mod out of Lichii (only one the store put there)
    public static void Remove(string tid, StoreMod m)
    {
        var dir = Path.Combine(LoadDir(tid), m.Id);
        if (Directory.Exists(dir) && Owned(dir, tid) == null) throw new Exception("not the store's folder: " + dir);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        m.Installed = false; Ui.Log($"mods: {m.Id} removed from {tid}");
    }

    /// downloads the mod and puts it in Lichii. say: what is happening, for the page ("45%")
    public static void Install(string tid, StoreMod m, Action<string> say, Func<List<string>, int>? pick = null)
    {
        var load = LoadDir(tid); Directory.CreateDirectory(load); Tidy(load, tid);
        var dest = Path.Combine(load, m.Id);
        if (Directory.Exists(dest) && Owned(dest, tid) == null) throw new Exception(Lang.Tr("فيه مجلد بنفس الاسم ما ثبّته المتجر", "A folder of that name is there and the store did not put it there"));
        var d = JsonNode.Parse(GetText($"{Api}/api/v1/mods/{m.Id}?installable=1"))!;
        var stage = Path.Combine(load, ".lichii-mod-store-oasis-" + Guid.NewGuid().ToString("N")[..8]); var tmp = stage + ".download";
        Directory.CreateDirectory(Path.Combine(stage, "new"));
        string version = "", sha = "";
        Interlocked.Increment(ref working);
        try
        {
            var into = Path.Combine(stage, "new");
            if (m.Source == "github" && d["github"] is { } gh)
            {
                string repo = (string?)gh["repository"] ?? "", commit = (string?)gh["commit"] ?? ""; version = commit.Length >= 12 ? commit[..12] : commit;
                if (!Regex.IsMatch(repo, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$") || !Regex.IsMatch(commit, "^[0-9a-f]{40}$")) throw new Exception("bad GitHub listing");
                var all = new List<byte>(); int n = 0, done = 0; var builds = gh["builds"]!.AsArray().Where(b => b?["download"] != null).ToList();
                foreach (var b in builds)
                {
                    var dl = b!["download"]!; string id = ((string?)b["id"] ?? "").ToUpperInvariant(), kind = (string?)dl["kind"] ?? "", path = (string?)dl["path"] ?? "";
                    if (!Regex.IsMatch(id, "^[0-9A-F]{16,64}$") || path.Contains("..")) continue;
                    say($"{++done * 100 / Math.Max(1, builds.Count)}%");
                    var url = $"https://raw.githubusercontent.com/{repo}/{commit}/{string.Join('/', path.Split('/').Select(Uri.EscapeDataString))}";
                    var bytes = Fetch(url, (long?)dl["size_bytes"] ?? 0, (string?)dl["sha256"], dl["member"] != null ? 64L << 20 : 2L << 20);
                    if ((string?)dl["member"] is { Length: > 0 } member) bytes = Member(bytes, member);
                    all.AddRange(bytes);
                    string folder = kind == "cheat" ? "cheats" : "exefs", file;
                    switch (kind)
                    {
                        case "cheat": bytes = Section(bytes, (string?)dl["tag"]); file = id[..16] + ".txt"; break;
                        case "pchtxt": file = id + ".pchtxt"; break;
                        case "ips": file = id + ".ips"; break;
                        default: continue;
                    }
                    if (bytes.Length == 0) continue;
                    Directory.CreateDirectory(Path.Combine(into, folder)); File.WriteAllBytes(Path.Combine(into, folder, file), bytes); n++;
                }
                if (n == 0) throw new Exception(Lang.Tr("ما فيه ملف ينفع لهاللعبة في هالمود", "This mod has no file for this game"));
                sha = Convert.ToHexString(SHA256.HashData(all.ToArray())).ToLowerInvariant();
            }
            else if (m.Source == "gamebanana" && d["external"]?["files"] is JsonArray files)
            {
                // the archive to take: the newest one meant for an emulator when the mod has one, else the newest
                var ok = files.Where(f => Regex.IsMatch((string?)f!["name"] ?? "", @"(?i)\.(zip|rar|7z)$") && ((long?)f!["size_bytes"] ?? 0) is > 0 and <= 2L << 30).ToList();
                if (ok.Count == 0) throw new Exception(Lang.Tr("ما فيه ملف ينفع ينزل", "No file that can be downloaded"));
                var f = ok.OrderByDescending(x => Regex.IsMatch((string?)x!["name"] ?? "", @"(?i)emu|yuzu|ryujinx|eden|suyu|citron|sudachi|lichii|pc")).ThenByDescending(x => (string?)x!["uploaded_at"]).First()!;
                long size = (long?)f["size_bytes"] ?? 0; var name = (string?)f["name"] ?? "mod.zip"; version = ((long?)f["id"] ?? 0).ToString();
                Directory.CreateDirectory(tmp); var arc = Path.Combine(tmp, "file" + Path.GetExtension(name).ToLowerInvariant());
                Net.Download($"https://gamebanana.com/dl/{(long?)f["id"]}", arc, (got, total, _) => say(total > 0 ? $"{got * 100 / total}%" : Net.Size(got, !Lang.En)), size);
                if (new FileInfo(arc).Length != size) throw new Exception(Lang.Tr("الملف ما نزل كامل", "The file did not come down whole"));
                sha = Hash(arc);
                if ((string?)f["sha256"] is { Length: 64 } want && !want.Equals(sha, StringComparison.OrdinalIgnoreCase)) throw new Exception(Lang.Tr("الملف اللي نزل مو نفس اللي في المتجر", "The file that came down is not the store's one"));
                say(Lang.Tr("يفك الملف…", "Unpacking…"));
                var x = Path.Combine(tmp, "x"); Unpack(arc, x);
                var roots = Roots(x);
                if (roots.Count == 0) throw new Exception(Lang.Tr("الملف ما فيه مود للسويتش (exefs أو romfs)", "The file holds no Switch mod (exefs or romfs)"));
                int k = 0;
                if (roots.Count > 1)   // (versions of the mod side by side, 30 / 60 FPS and the like: the player picks one, as in Lichii's own store)
                {
                    k = pick?.Invoke(roots.Select(r => Path.GetRelativePath(x, r).Replace('\\', '/')).ToList()) ?? -1;
                    if (k < 0 || k >= roots.Count) throw new Exception(Lang.Tr("ما اخترت نسخة", "No version picked"));
                }
                foreach (var sub in Directory.GetDirectories(roots[k]))
                    if (Regex.IsMatch(Path.GetFileName(sub), "^(?i)(exefs|romfs|cheats|romfs_ext|romfslite)$")) Directory.Move(sub, Path.Combine(into, Path.GetFileName(sub).ToLowerInvariant()));
            }
            else if (d["versions"] is JsonArray vs && vs.FirstOrDefault(v => string.Equals((string?)v?["title_id"], tid, StringComparison.OrdinalIgnoreCase)) is { } v)
            {
                version = (string?)v["id"] ?? ""; var url = (string?)v["download_url"] ?? "";
                if (!url.StartsWith("/api/v1/")) throw new Exception("bad catalog address");
                Directory.CreateDirectory(tmp); var arc = Path.Combine(tmp, "file.zip");
                Net.Download(Api + url, arc, (got, total, _) => say(total > 0 ? $"{got * 100 / total}%" : Net.Size(got, !Lang.En)), (long?)v["size_bytes"] ?? 0);
                sha = Hash(arc); if (!string.Equals(sha, (string?)v["sha256"], StringComparison.OrdinalIgnoreCase)) throw new Exception(Lang.Tr("الملف اللي نزل مو نفس اللي في المتجر", "The file that came down is not the store's one"));
                Unpack(arc, into);
            }
            else throw new Exception(Lang.Tr("هالمود ما ينفع ينزل من هنا", "This mod cannot be installed from here"));

            var man = new JsonObject
            {
                ["schema"] = 1, ["title_id"] = tid, ["id"] = m.Id, ["name"] = m.Name.Length > 0 ? m.Name : m.Id, ["version"] = version == "" ? "1" : version, ["sha256"] = sha,
                ["author"] = m.Author.Length > 256 ? m.Author[..256] : m.Author, ["source"] = m.Source switch { "github" => "github", "gamebanana" => "gamebanana", _ => "catalog" },
                ["verified"] = false, ["file_date"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            };
            File.WriteAllText(Path.Combine(into, Manifest), man.ToJsonString());
            // in: the old one aside, the new one in, the old one gone (back if the move fails)
            var old = Path.Combine(stage, "previous");
            if (Directory.Exists(dest)) Directory.Move(dest, old);
            try { Directory.Move(into, dest); } catch { if (Directory.Exists(old) && !Directory.Exists(dest)) Directory.Move(old, dest); throw; }
            m.Installed = true; Ui.Log($"mods: {m.Id} ({m.Source}) installed in {dest}");
        }
        finally
        {
            try { if (Directory.Exists(stage)) Directory.Delete(stage, true); } catch { }
            try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }
            Interlocked.Decrement(ref working);
            try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }
        }
    }

    /// a small file from GitHub (no redirects), its length and SHA-256 checked
    static byte[] Fetch(string url, long size, string? sha, long limit)
    {
        if (size <= 0 || size > limit) throw new Exception("bad size " + url);
        byte[] b;
        if (http.Value is { } c)
        {
            using var t = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            using var r = c.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, t.Token).GetAwaiter().GetResult();
            if (!r.IsSuccessStatusCode) throw new HttpRequestException($"{(int)r.StatusCode} {url}");
            using var s = r.Content.ReadAsStream(t.Token); using var ms = new MemoryStream(); var buf = new byte[81920]; int k;
            while ((k = s.Read(buf)) > 0) { ms.Write(buf, 0, k); if (ms.Length > size) throw new Exception("too long " + url); }
            b = ms.ToArray();
        }
        else { var tmp = Path.GetTempFileName(); try { Net.Download(url, tmp, null, size); b = File.ReadAllBytes(tmp); } finally { File.Delete(tmp); } }
        if (b.Length != size) throw new Exception("wrong length " + url);
        if (sha is { Length: 64 } && !Convert.ToHexString(SHA256.HashData(b)).Equals(sha, StringComparison.OrdinalIgnoreCase)) throw new Exception("wrong SHA-256 " + url);
        return b;
    }
    static byte[] Member(byte[] zip, string member)
    {
        using var z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        var e = z.GetEntry(member) ?? throw new Exception("no " + member + " in the ZIP");
        if (e.Length > 2L << 20) throw new Exception("too big: " + member);
        using var s = e.Open(); using var ms = new MemoryStream(); s.CopyTo(ms); return ms.ToArray();
    }
    /// one cheat's own section ([name] and its codes) out of a cheat file, as Lichii takes it; no tag: the file has one section
    static byte[] Section(byte[] file, string? tag)
    {
        var lines = Encoding.UTF8.GetString(file).Replace("\r\n", "\n").Split('\n'); var o = new StringBuilder(); bool on = false; int sections = 0;
        foreach (var raw in lines)
        {
            var l = raw.Trim(); if (l == "") continue;
            if (l.StartsWith('[') && l.EndsWith(']')) { sections++; on = tag == null || l[1..^1] == tag; if (on) o.Append(l).Append('\n'); continue; }
            if (l.StartsWith('{')) { on = false; continue; }   // (a master code of the whole file: Lichii leaves those out too)
            if (on && Regex.IsMatch(l, @"^[0-9A-Fa-f]{8}(\s+[0-9A-Fa-f]{8})*$")) o.Append(l).Append('\n');
        }
        if (tag == null && sections != 1) return Array.Empty<byte>();
        return o.Length == 0 || o.ToString().Count(ch => ch == '\n') < 2 ? Array.Empty<byte>() : Encoding.UTF8.GetBytes(o.ToString());
    }
    static string Hash(string f) { using var s = File.OpenRead(f); return Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant(); }

    /// unpacks a .zip / .rar / .7z into a new folder: every name checked to stay inside it, no links, 4 GiB unpacked at most
    static void Unpack(string arc, string to)
    {
        Directory.CreateDirectory(to); var top = Path.GetFullPath(to) + Path.DirectorySeparatorChar; long total = 0; int count = 0;
        using var a = SharpCompress.Archives.ArchiveFactory.Open(arc);
        foreach (var e in a.Entries)
        {
            if (++count > 20000) throw new Exception("too many files");
            if (e.IsDirectory || e.Key == null) continue;
            var key = e.Key.Replace('\\', '/').TrimStart('/');
            var dst = Path.GetFullPath(Path.Combine(to, key.Replace('/', Path.DirectorySeparatorChar)));
            if (!dst.StartsWith(top, StringComparison.Ordinal) || key.Split('/').Any(p => p is ".." or "")) throw new Exception("a bad name in the archive: " + key);
            total += e.Size; if (total > 4L << 30) throw new Exception("too big unpacked");
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            using var s = e.OpenEntryStream(); using var f = File.Create(dst); s.CopyTo(f);
        }
    }
    /// the folders of an unpacked archive that hold a Switch mod (exefs / romfs / cheats ... inside), the deepest first-level ones only
    static List<string> Roots(string dir)
    {
        bool IsMod(string d) => Directory.GetDirectories(d).Any(s => Regex.IsMatch(Path.GetFileName(s), "^(?i)(exefs|romfs|cheats|romfs_ext|romfslite)$"));
        var l = new List<string>(); var q = new Queue<(string d, int depth)>(); q.Enqueue((dir, 0));
        while (q.Count > 0)
        {
            var (d, depth) = q.Dequeue();
            if (IsMod(d)) { l.Add(d); continue; }
            // (a title-ID folder or "atmosphere/contents/<id>" around the mod: gone through, never a mod of its own)
            if (depth < 6) foreach (var s in Directory.GetDirectories(d)) q.Enqueue((s, depth + 1));
        }
        return l;
    }
}
