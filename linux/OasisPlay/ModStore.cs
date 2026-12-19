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
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

public sealed class StoreMod
{
    public string Id = "", Name = "", Summary = "", Author = "", Type = "", Source = "";
    public string Pack = "";   // a Wii U graphic pack: its rules.txt as Cemu's settings.xml names it ("graphicPacks/downloadedGraphicPacks/.../rules.txt")
    public bool Installed;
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
    /// the game's graphic packs (skip: the cheats' own packs, already switched in «أكواد الغش»)
    public static List<StoreMod> CemuList(string tid, bool skipCheats)
    {
        var top = Path.Combine(Setup.EmuDirs.CemuData, "graphicPacks", "downloadedGraphicPacks"); var l = new List<StoreMod>(); if (!Directory.Exists(top)) return l;
        var xml = CemuText(); bool vulkan = !Regex.IsMatch(xml, "<api>0</api>");
        foreach (var f in Directory.EnumerateFiles(top, "rules.txt", SearchOption.AllDirectories))
        {
            string x; try { if (new FileInfo(f).Length > 512 * 1024) continue; x = File.ReadAllText(f); } catch { continue; }
            var def = Regex.Match(x, @"(?s)\[Definition\](.*?)(?=^\s*\[|\z)", RegexOptions.Multiline).Groups[1].Value;
            string Key(string k) => Regex.Match(def, @"(?im)^\s*" + k + @"\s*=\s*""?(.*?)""?\s*$").Groups[1].Value.Trim();
            if (!Key("titleIds").Split(',').Any(t => t.Trim().Equals(tid, StringComparison.OrdinalIgnoreCase))) continue;
            var rf = Key("rendererFilter").ToLowerInvariant(); if (rf != "" && rf != (vulkan ? "vulkan" : "opengl")) continue;
            var path = Key("path"); var seg = path.Split('/'); var cat = seg.Length > 2 ? seg[1] : "";
            if (cat is "Workarounds" or "!Override" || skipCheats && cat == "Cheats") continue;
            var pack = "graphicPacks/downloadedGraphicPacks/" + Path.GetRelativePath(top, f).Replace('\\', '/');
            string type = cat == "Cheats" ? "cheats" : Regex.IsMatch(path, @"(?i)fps|frame ?rate") ? "fps" : cat is "Mods" ? "gameplay" : "graphics";
            var on = Regex.Match(xml, EntryRx(pack)); var name = Key("name"); if (name == "") name = seg[^1];
            l.Add(new StoreMod { Id = pack, Pack = pack, Name = Clean(name), Summary = Clean(Key("description").Replace("|", "\n")), Author = "", Type = type, Source = "cemu", Installed = on.Success && !on.Groups[1].Value.Contains("disabled=\"true\"") });
        }
        int Rank(string t) => t switch { "fps" => 0, "graphics" => 1, "gameplay" => 2, "cheats" => 4, _ => 5 };
        return l.OrderBy(m => Rank(m.Type)).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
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
                l.Add(new StoreMod { Id = (string?)m["id"] ?? "", Name = Clean((string?)m["name"]), Summary = Clean((string?)m["summary"]), Author = Clean((string?)m["author"]), Type = (string?)m["type"] ?? "", Source = (string?)m["source"] ?? "" });
            }
            off = (int?)j["next_offset"];
        }
        l.RemoveAll(m => !Regex.IsMatch(m.Id, "^[a-z0-9][a-z0-9._-]{0,62}$"));
        foreach (var m in l) m.Installed = Owned(Path.Combine(LoadDir(tid), m.Id), tid) != null;
        // the frame-rate mods first (what most people come for), then the picture, the game itself, translations, cheats
        int Rank(string t) => t switch { "fps" => 0, "graphics" => 1, "gameplay" => 2, "translation" => 3, "cheats" => 4, _ => 5 };
        return l.OrderBy(m => Rank(m.Type)).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }
    static string Clean(string? s) => Regex.Replace(s ?? "", @"[\p{Cc}\p{Cf}]+", " ").Trim();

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
    /// skip: folders the game's cheat list already switches («أكواد الغش»: its "[Cheat] …" and "[Mod] …" add-ons)
    public static List<StoreMod> Own(string tid, bool skipCheats)
    {
        var dir = LoadDir(tid); if (!Directory.Exists(dir)) return new();
        var off = Setup.Cheats.LichiiDisabled(LiQt, Dec(tid));
        return Directory.GetDirectories(dir).Select(d => Path.GetFileName(d)!).Where(n => !n.StartsWith('.') && Owned(Path.Combine(dir, n), tid) == null && !(skipCheats && (n.StartsWith("[Cheat]") || n.StartsWith("[Mod]"))))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Select(n => new StoreMod { Id = n, Name = n, Type = "own", Source = "own", Installed = !off.Contains(n) }).ToList();
    }
    public static void OwnSet(string tid, StoreMod m, bool on)
    {
        var off = Setup.Cheats.LichiiDisabled(LiQt, Dec(tid)); off.Remove(m.Id); if (!on) off.Add(m.Id);
        Setup.Cheats.SetLichiiDisabled(LiQt, Dec(tid), off); m.Installed = on; Ui.Log($"mods: own mod {(on ? "on" : "off")}: {tid}/{m.Id}");
    }
    /// a mod from a file on the PC (.zip / .rar / .7z): every folder in it with exefs / romfs / cheats becomes one of the game's mods,
    /// named as in the file (the file's name when the mod is at its top). Returns the names added
    public static List<string> AddOwn(string tid, string file, Action<string> say)
    {
        var load = LoadDir(tid); Directory.CreateDirectory(load); var tmp = Path.Combine(load, ".oasis-add-" + Guid.NewGuid().ToString("N")[..8]); var added = new List<string>();
        try
        {
            say(Lang.Tr("يفك الملف…", "Unpacking…")); Unpack(file, tmp);
            var roots = Roots(tmp); if (roots.Count == 0) throw new Exception(Lang.Tr("الملف ما فيه مود للسويتش (مجلد exefs أو romfs)", "The file holds no Switch mod (an exefs or romfs folder)"));
            foreach (var r in roots)
            {
                var name = Regex.Replace(r == tmp ? Path.GetFileNameWithoutExtension(file) : Path.GetFileName(r), @"[<>:""/\\|?*\p{Cc}]", "").Trim().TrimStart('.'); if (name == "") name = "Mod";
                var to = Path.Combine(load, name); for (int k = 2; Directory.Exists(to); k++) to = Path.Combine(load, $"{name} ({k})");
                if (r == tmp) { Directory.CreateDirectory(to); foreach (var s in Directory.GetDirectories(r)) Directory.Move(s, Path.Combine(to, Path.GetFileName(s))); foreach (var s in Directory.GetFiles(r)) File.Move(s, Path.Combine(to, Path.GetFileName(s))); }
                else Directory.Move(r, to);
                added.Add(Path.GetFileName(to));
            }
            Ui.Log($"mods: added from {file}: {string.Join(", ", added)}"); return added;
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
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
    public static void Install(string tid, StoreMod m, Action<string> say)
    {
        var load = LoadDir(tid); Directory.CreateDirectory(load);
        var dest = Path.Combine(load, m.Id);
        if (Directory.Exists(dest) && Owned(dest, tid) == null) throw new Exception(Lang.Tr("فيه مجلد بنفس الاسم ما ثبّته المتجر", "A folder of that name is there and the store did not put it there"));
        var d = JsonNode.Parse(GetText($"{Api}/api/v1/mods/{m.Id}?installable=1"))!;
        var stage = Path.Combine(load, ".lichii-mod-store-oasis-" + Guid.NewGuid().ToString("N")[..8]); var tmp = stage + ".download";
        Directory.CreateDirectory(Path.Combine(stage, "new"));
        string version = "", sha = "";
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
                if (roots.Count > 1) throw new Exception(Lang.Tr("الملف فيه أكثر من مود، ثبّته من متجر Lichii نفسه عشان تختار", "The file holds more than one mod: install it from Lichii's own store to pick one"));
                foreach (var sub in Directory.GetDirectories(roots[0]))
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
