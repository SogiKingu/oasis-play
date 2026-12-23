// Cheats and patches (Update-Cheats.ps1 on Windows):
//   online (or Auto once a week): the newest lists from each emulator's own source: RetroArch's cheat database, Dolphin's Gecko codes for the
//   games here (codes.rc24.xyz, what Dolphin's "Download Codes" uses), RPCS3's patch list, Cemu's community graphic packs,
//   the PS2 community collection, the Switch community 60 FPS / resolution cheats (as add-ons, off until turned on)
//   then: the games scanned again (GameScan) and the cheat lists made (Cheats.Build)
// Auto (when Oasis Play opens): nothing unless the games changed or a week passed since the last download.
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class CheatUpdate
{
    static string R => Paths.Root;
    static string TL => Path.Combine(R, "Tools");
    public static string StatusFile => Path.Combine(TL, "cheats-update-status.txt");

    /// a quick fingerprint of what is on disk: every system folder's entries, and the files that bring new game numbers
    static string GamesNow()
    {
        var sb = new StringBuilder();
        if (Directory.Exists(Paths.Games))
            foreach (var d in Directory.GetDirectories(Paths.Games).OrderBy(x => x))
                foreach (var x in Directory.EnumerateFileSystemEntries(d).OrderBy(x => x)) sb.Append(x).Append('|').Append(File.Exists(x) ? new FileInfo(x).Length : 0).Append(';');
        foreach (var f in new[] { Path.Combine(EmuDirs.Ps2, "cache/gamelist.cache"), Path.Combine(EmuDirs.Ds, "cache/gamelist.cache"), GameScan.PlayedFile })
            if (File.Exists(f)) sb.Append(f).Append(File.GetLastWriteTimeUtc(f).Ticks).Append(';');
        ulong h = 14695981039346656037; foreach (var c in sb.ToString()) { h ^= c; h *= 1099511628211; } return h.ToString("x16");
    }

    public static void Run(bool online, bool auto, Action<string, string>? say = null)
    {
        void Say(string en, string ar) { try { File.WriteAllText(StatusFile, en + "|" + ar); } catch { } say?.Invoke(en, ar); Ui.Log("cheats: " + en); }
        Directory.CreateDirectory(TL);
        var onlineStamp = Path.Combine(TL, "cheats-online.txt"); var gamesStamp = Path.Combine(TL, "cheats-games.txt");
        var now = GamesNow(); bool put = ReadyCodes.Put();   // (Linux: the cheat files Windows has in its package; new ones: the lists again)
        if (auto)
        {
            var last = DateTime.TryParse(File.Exists(onlineStamp) ? File.ReadAllText(onlineStamp).Trim() : "", out var t) ? t : DateTime.MinValue;
            online = (DateTime.Now - last).TotalDays >= 7;
            var before = File.Exists(gamesStamp) ? File.ReadAllText(gamesStamp).Trim() : "";
            if (!online && now == before && !put) return;
        }
        var lockFile = Path.Combine(TL, "cheats-update.lock");
        FileStream lk; try { lk = new FileStream(lockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); } catch { Ui.Log("cheats: already running"); return; }
        using (lk)
        {
            var scan = GameScan.Load();
            if (online)
            {
                if (scan.Count == 0) scan = GameScan.Scan();
                bool any = false;
                try { RetroArchList(Say); any = true; } catch (Exception x) { Ui.Log("cheats: RetroArch " + x.Message); }
                try { DolphinCodes(scan, Say); } catch (Exception x) { Ui.Log("cheats: Dolphin " + x.Message); }
                try { Rpcs3Patches(Say); any = true; } catch (Exception x) { Ui.Log("cheats: RPCS3 " + x.Message); }
                try { CemuPacks(Say); } catch (Exception x) { Ui.Log("cheats: Cemu " + x.Message); }
                try { Ps2Collection(Say); } catch (Exception x) { Ui.Log("cheats: PS2 " + x.Message); }
                try { SwitchCommunity(scan, Say); } catch (Exception x) { Ui.Log("cheats: Switch " + x.Message); }
                if (any) File.WriteAllText(onlineStamp, DateTime.Now.ToString("o"));
            }
            Say("Reading the games", "قراءة الألعاب");
            scan = GameScan.Scan();
            Say("Building the cheat lists", "تجهيز قوائم أكواد الغش");
            Cheats.Build(scan, m => Ui.Log("cheats: " + m));
            File.WriteAllText(gamesStamp, GamesNow());
            Say("Done", "خلص");
        }
        try { File.Delete(lockFile); } catch { }
    }

    static string Tmp(string name) => Path.Combine(Path.GetTempPath(), "oasis-" + Guid.NewGuid().ToString("N") + "-" + name);

    // RetroArch: libretro's cheat database (folders named after the systems)
    static void RetroArchList(Action<string, string> say)
    {
        if (!Directory.Exists(EmuDirs.Ra)) return;
        say("Downloading the RetroArch cheat list", "تنزيل أكواد غش RetroArch");
        var z = Tmp("ra-cheats.zip");
        try
        {
            Net.Download("https://buildbot.libretro.com/assets/frontend/cheats.zip", z);
            var ch = Path.Combine(EmuDirs.Ra, "cheats"); Directory.CreateDirectory(ch);
            using var za = System.IO.Compression.ZipFile.OpenRead(z);
            foreach (var en in za.Entries.Where(e => e.Name != ""))
            {
                var to = Path.GetFullPath(Path.Combine(ch, en.FullName)); if (!to.StartsWith(ch)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(to)!); System.IO.Compression.ZipFileExtensions.ExtractToFile(en, to, true);
            }
        }
        finally { File.Delete(z); }
    }

    // Dolphin: Gecko codes for each GameCube / Wii game here
    static void DolphinCodes(List<GameInfo> scan, Action<string, string> say)
    {
        if (!Directory.Exists(EmuDirs.DolData)) return;
        var gs = Path.Combine(EmuDirs.DolData, "GameSettings"); Directory.CreateDirectory(gs);
        foreach (var id in scan.Where(x => x.system is "gc" or "wii" && x.id != null && Regex.IsMatch(x.id, "^[A-Z0-9]{6}$")).Select(x => x.id!).Distinct())
        {
            say($"Dolphin codes: {id}", $"أكواد Dolphin: {id}");
            string txt; try { txt = Net.GetString($"https://codes.rc24.xyz/txt.php?txt={id}"); } catch (Exception x) { Ui.Log($"cheats: {id} {x.Message}"); continue; }
            var lines = txt.Split('\n').Select(l => l.TrimEnd('\r')).ToList(); if (lines.Count < 3 || lines[0].Trim() != id) continue;
            var codes = new List<(string head, List<string> codes, List<string> notes)>(); (string head, List<string> codes, List<string> notes)? cur = null;
            foreach (var raw in lines.Skip(2).Append(""))
            {
                var l = raw.TrimEnd();
                if (l == "") { if (cur is { } c && c.codes.Count > 0) codes.Add(c); cur = null; continue; }
                if (cur == null) { cur = (l, new(), new()); continue; }
                if (Regex.IsMatch(l, "^[0-9A-Fa-f]{8} [0-9A-Fa-f]{8}$")) cur.Value.codes.Add(l.ToUpperInvariant()); else cur.Value.notes.Add(l);
            }
            if (codes.Count == 0) continue;
            var ini = Path.Combine(gs, id + ".ini"); var x2 = File.Exists(ini) ? File.ReadAllText(ini) : "";
            var old = Cheats.Section(x2, "Gecko"); var have = new HashSet<string>();
            foreach (var l in old) { var m = Regex.Match(l, @"^\$(.*?)\s*(\[.*)?$"); if (m.Success) have.Add(m.Groups[1].Value.Trim()); }
            var add = new List<string>(); int n = 0;
            foreach (var c in codes) { var name = c.head.Split('[', 2)[0].Trim(); if (name == "" || !have.Add(name)) continue; add.Add("$" + c.head); add.AddRange(c.codes); add.AddRange(c.notes.Select(x => "*" + x)); n++; }
            if (n > 0) { File.WriteAllText(ini, Cheats.SetSection(x2, "Gecko", old.Concat(add))); Ui.Log($"cheats: Dolphin {id} {n} new codes"); }
        }
    }

    // RPCS3: the patch list (the same as its Patch Manager's "Download latest patches"); no SHA-256 here (Arch's OpenSSL 4), the size is checked
    static void Rpcs3Patches(Action<string, string> say)
    {
        if (!Directory.Exists(EmuDirs.Rp)) return;
        say("Downloading the RPCS3 patches", "تنزيل باتشات RPCS3");
        var resp = JsonNode.Parse(Net.GetString("https://rpcs3.net/compatibility?patch&api=v1&v=1.2"))!;
        if ((int?)resp["return_code"] != 0 || resp["patch"] == null) return;
        var bytes = new UTF8Encoding(false).GetBytes((string)resp["patch"]!); if (bytes.Length < 10000) return;
        var pd = Path.Combine(EmuDirs.Rp, "patches"); Directory.CreateDirectory(pd); File.WriteAllBytes(Path.Combine(pd, "patch.yml"), bytes);
        Ui.Log($"cheats: RPCS3 patch.yml {bytes.Length / 1024} KB");
    }

    // Cemu: the community graphic packs
    static void CemuPacks(Action<string, string> say)
    {
        if (!File.Exists(Paths.Emu("Cemu.AppImage"))) return;
        var rel = JsonNode.Parse(Net.GetString("https://api.github.com/repos/cemu-project/cemu_graphic_packs/releases/latest"))!;
        var dg = Path.Combine(EmuDirs.CemuData, "graphicPacks/downloadedGraphicPacks"); var vf = Path.Combine(dg, "version.txt");
        int.TryParse(File.Exists(vf) ? Regex.Match(File.ReadAllText(vf), @"\d+").Value : "0", out var have);
        int.TryParse(Regex.Match((string?)rel["tag_name"] ?? "", @"\d+").Value, out var newest);
        var asset = rel["assets"]!.AsArray().FirstOrDefault(a => ((string)a!["name"]!).EndsWith(".zip"));
        if (asset == null || newest <= have) return;
        say("Downloading the Cemu graphic packs", "تنزيل حزم جرافيك Cemu");
        var z = Tmp("cemu-packs.zip"); var tmp = dg + ".new";   // next to it: a move from /tmp (another drive) would fail
        try
        {
            Net.Download((string)asset["browser_download_url"]!, z); System.IO.Compression.ZipFile.ExtractToDirectory(z, tmp, true);
            if (!Directory.EnumerateFiles(tmp, "rules.txt", SearchOption.AllDirectories).Any()) return;
            if (Directory.Exists(dg)) Directory.Delete(dg, true); Directory.CreateDirectory(Path.GetDirectoryName(dg)!);
            Directory.Move(tmp, dg); File.WriteAllText(vf, $"Cemu Graphic Packs: v{newest}"); Ui.Log($"cheats: Cemu graphic packs v{newest}");
        }
        finally { File.Delete(z); if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
    }

    // PS2: the community collection (<CRC>.pnach) into PCSX2/cheats-db (PCSX2 does not read it; the cheat lists make tidied files from it)
    static void Ps2Collection(Action<string, string> say)
    {
        if (!File.Exists(Paths.Emu("PCSX2.AppImage"))) return;
        say("Downloading the PS2 cheats", "تنزيل أكواد غش PS2");
        var z = Tmp("ps2-cheats.zip");
        try
        {
            Net.Download("https://codeload.github.com/xs1l3n7x/pcsx2_cheats_collection/zip/refs/heads/main", z);
            var cd = Path.Combine(EmuDirs.Ps2, "cheats-db"); Directory.CreateDirectory(cd); int n = 0;
            using var za = System.IO.Compression.ZipFile.OpenRead(z);
            foreach (var en in za.Entries) { var m = Regex.Match(en.FullName, @"/cheats/(?:[A-Z]{4}-\d{5}_)?([0-9A-Fa-f]{8})\.pnach$"); if (m.Success) { System.IO.Compression.ZipFileExtensions.ExtractToFile(en, Path.Combine(cd, m.Groups[1].Value.ToUpperInvariant() + ".pnach"), true); n++; } }
            Ui.Log($"cheats: PS2 {n} cheat files");
        }
        finally { File.Delete(z); }
    }

    // Switch: the community's 60 FPS / resolution / graphics cheats, each its own add-on "[Community] <name>", off until turned on
    static void SwitchCommunity(List<GameInfo> scan, Action<string, string> say)
    {
        var cfg = Path.Combine(EmuDirs.LiCfg, "qt-config.ini"); if (!File.Exists(cfg)) return;
        var tids = scan.Where(x => x.system is "switch" or "switch2" && x.id != null && Regex.IsMatch(x.id, "^[0-9A-Fa-f]{16}$")).Select(x => x.id!.ToUpperInvariant()).Distinct().ToList();
        if (tids.Count == 0) return;
        const string repo = "ChanseyIsTheBest/NX-60FPS-RES-GFX-Cheats";
        var inRepo = JsonNode.Parse(Net.GetString($"https://api.github.com/repos/{repo}/contents/titles"))!.AsArray().Select(x => ((string)x!["name"]!).ToUpperInvariant()).ToHashSet();
        foreach (var tid in tids.Where(inRepo.Contains))
        {
            say($"Switch cheats: {tid}", $"أكواد غش السويتش: {tid}");
            var made = new List<string>();
            foreach (var f in JsonNode.Parse(Net.GetString($"https://api.github.com/repos/{repo}/contents/titles/{tid}/cheats"))!.AsArray().Where(f => Regex.IsMatch((string)f!["name"]!, "^[0-9A-Fa-f]{16}\\.txt$")))
            {
                var txt = Net.GetString((string)f!["download_url"]!);
                var master = new StringBuilder(); var parts = new Dictionary<string, StringBuilder>(); string? cur = null; bool inMaster = false;
                foreach (var l in txt.Split('\n').Select(l => l.TrimEnd('\r')))
                {
                    if (Regex.IsMatch(l, @"^\s*\{.*\}\s*$")) { inMaster = true; cur = null; master.Append(l).Append('\n'); continue; }
                    var m = Regex.Match(l, @"^\s*\[(.+)\]\s*$"); if (m.Success) { inMaster = false; cur = m.Groups[1].Value.Trim(); if (!parts.ContainsKey(cur)) parts[cur] = new StringBuilder(l + "\n"); continue; }
                    if (inMaster) master.Append(l).Append('\n'); else if (cur != null) parts[cur].Append(l).Append('\n');
                }
                foreach (var (n, body) in parts)
                {
                    if (!Regex.IsMatch(body.ToString(), @"(?m)^[0-9A-Fa-f]{8}\b")) continue;   // a heading or a note, no codes
                    var dn = ("[Community] " + Regex.Replace(Regex.Replace(n, @"[\\/:*?""<>|]", "-"), @"\s+", " ")).Trim(); if (dn.Length > 80) dn = dn[..80].Trim();
                    var mod = Path.Combine(EmuDirs.LiData, "load", tid, dn); if (!Directory.Exists(mod)) made.Add(dn);
                    Directory.CreateDirectory(Path.Combine(mod, "cheats"));
                    File.WriteAllText(Path.Combine(mod, "cheats", ((string)f["name"]!)[..16].ToUpperInvariant() + ".txt"), master.ToString() + body);
                }
            }
            if (made.Count > 0) { var dec = Convert.ToUInt64(tid, 16).ToString(); Cheats.SetLichiiDisabled(cfg, dec, Cheats.LichiiDisabled(cfg, dec).Concat(made).Distinct().ToList()); Ui.Log($"cheats: Switch {tid} {made.Count} new (off)"); }
        }
    }
}
