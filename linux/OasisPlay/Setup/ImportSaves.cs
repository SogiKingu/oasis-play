// Saves from emulators the person had before Oasis Play (the same as Windows: Tools/GameLauncher/import-saves.ps1): found in their usual
// folders and copied into Oasis Play's save folders, for a player. The setup's Saves page and Settings > Saves show what is found.
// Oasis Play on Linux uses most emulators' own folders (DuckStation, PCSX2, RPCS3, Dolphin and RetroArch from Flathub ...), so an emulator
// it shares a folder with needs nothing: what is looked at here is the other copies of them (the Flathub one where Oasis Play uses the
// AppImage, the system's own RetroArch or Dolphin, Cemu's own mlc01, the Switch emulators of the yuzu family).
// Copied, never moved. Where Oasis Play has the same game's save already, the newer stays and the other goes to
// <root>/Backups/Saves/imported-<time>/ first. Ryujinx: its saves are numbered, the game of each is in its list (RyuSaves).
// RetroArch saves not in one of our core folders (EmuDeck keeps them all in one folder, RetroDECK a folder per system): matched to a game
// by its name when copied, and put in that game's core folder (a save with no game of that name stays where it is).
// EmuDeck / RetroDECK / ES-DE (Existing.cs): their own places are looked at too (EmuDeck's saves folder: <saves>/<emulator>/saves, /states).
// DuckStation and PCSX2: the folders their settings name are read too (EmuDeck moves their cards and states into its saves folder), also
// when the emulator's folder is the one Oasis Play uses; a save reached from two places is shown once.
using System.Xml.Linq;

namespace OasisPlay.Setup;

public static class ImportSaves
{
    public class Source { public string emu = "", name = "", path = ""; public int saves, states; public string newest = ""; }
    record Item(string src, int raw, string area, string rel, string kind);   // raw >= 0: a save inside a GameCube .raw card

    static string H => Paths.Home;
    static string Flat(string app, string sub) => Path.Combine(H, ".var/app", app, sub);
    static readonly (string emu, string dir, string name)[] Known =
    {
        ("duckstation", Flat("org.duckstation.DuckStation", "data/duckstation"), "DuckStation"), ("duckstation", Path.Combine(H, ".local/share/duckstation"), "DuckStation"),
        ("pcsx2", Flat("net.pcsx2.PCSX2", "config/PCSX2"), "PCSX2"), ("pcsx2", Path.Combine(H, ".config/PCSX2"), "PCSX2"),
        ("dolphin", Path.Combine(H, ".local/share/dolphin-emu"), "Dolphin"), ("dolphin", Path.Combine(H, ".dolphin-emu"), "Dolphin"), ("dolphin", Flat("org.DolphinEmu.dolphin-emu", "data/dolphin-emu"), "Dolphin"),
        ("ppsspp", Path.Combine(H, ".config/ppsspp"), "PPSSPP"), ("ppsspp", Flat("org.ppsspp.PPSSPP", "config/ppsspp"), "PPSSPP"),
        ("retroarch", Path.Combine(H, ".config/retroarch"), "RetroArch"), ("retroarch", Flat("org.libretro.RetroArch", "config/retroarch"), "RetroArch"), ("retroarch", Path.Combine(H, "snap/retroarch/current/.config/retroarch"), "RetroArch"),
        ("cemu", Path.Combine(H, ".local/share/Cemu"), "Cemu"), ("cemu", Flat("info.cemu.Cemu", "data/Cemu"), "Cemu"),
        ("rpcs3", Path.Combine(H, ".config/rpcs3"), "RPCS3"), ("rpcs3", Flat("net.rpcs3.RPCS3", "config/rpcs3"), "RPCS3"),
        ("switch", Path.Combine(H, ".local/share/yuzu"), "Yuzu"), ("switch", Flat("org.yuzu_emu.yuzu", "data/yuzu"), "Yuzu"), ("switch", Path.Combine(H, ".local/share/suyu"), "Suyu"),
        ("switch", Path.Combine(H, ".local/share/sudachi"), "Sudachi"), ("switch", Path.Combine(H, ".local/share/citron"), "Citron"), ("switch", Path.Combine(H, ".local/share/eden"), "Eden"),
        ("switch", Path.Combine(H, ".local/share/torzu"), "Torzu"), ("switch", Flat("onion.torzu_emu.torzu", "data/torzu"), "Torzu"),
        ("ryujinx", Path.Combine(H, ".config/Ryujinx"), "Ryujinx"), ("ryujinx", Flat("org.ryujinx.Ryujinx", "config/Ryujinx"), "Ryujinx"),
    };
    // Oasis Play's own folder of each emulator (the same folder is not "from before")
    static string? Own(string emu) => emu switch
    {
        "duckstation" => EmuDirs.Ds, "pcsx2" => EmuDirs.Ps2, "dolphin" => EmuDirs.DolData, "retroarch" => EmuDirs.Ra, "rpcs3" => EmuDirs.Rp,
        "switch" => EmuDirs.LiData, "ppsspp" => Path.Combine(EmuDirs.RaSaves, "PPSSPP"), _ => null,
    };
    static readonly HashSet<string> OurCores = GameScan.RaCoreDir.Values.ToHashSet();
    static bool Same(string a, string? b) => b != null && Directory.Exists(b) && Paths.Real(a).TrimEnd('/') == Paths.Real(b).TrimEnd('/');
    static bool InRoot(string p) { var r = Paths.Real(Paths.Root).TrimEnd('/') + "/"; var q = Paths.Real(p).TrimEnd('/') + "/"; return new[] { "Emulators/", "Players/", "Backups/", "Tools/" }.Any(s => q.StartsWith(r + s)); }

    static bool Under(string p, string d) { var r = Paths.Real(d).TrimEnd('/') + "/"; return (Paths.Real(p).TrimEnd('/') + "/").StartsWith(r); }

    /// one key of an emulator's .ini ([section] key = value); null when it is not there
    static string? IniValue(string file, string section, string key)
    {
        if (!File.Exists(file)) return null; string? sec = null;
        foreach (var line in File.ReadLines(file))
        {
            var t = line.Trim(); if (t.StartsWith('[') && t.EndsWith(']')) { sec = t[1..^1]; continue; }
            if (sec != section) continue; var eq = t.IndexOf('='); if (eq > 0 && t[..eq].Trim() == key) return t[(eq + 1)..].Trim();
        }
        return null;
    }
    /// the folders an emulator keeps one kind of save in: the one its settings name (EmuDeck moves them into its own saves folder; a
    /// relative one is inside the data folder), its usual one, and EmuDeck's own <saves>/<emulator>/<sub> when d is that folder
    static IEnumerable<string> SaveDirs(string d, string ini, string section, string key, string usual, string emuDeckName, string emuDeckSub)
    {
        var l = new List<string>();
        var v = IniValue(Path.Combine(d, ini), section, key); if (!string.IsNullOrWhiteSpace(v)) l.Add(Path.IsPathRooted(v) ? v : Path.Combine(d, v));
        l.Add(Path.Combine(d, usual));
        if (string.Equals(N(d.TrimEnd('/')), emuDeckName, StringComparison.OrdinalIgnoreCase)) l.Add(Path.Combine(d, emuDeckSub));
        return l.Where(Directory.Exists).DistinctBy(x => Paths.Real(x));
    }

    static IEnumerable<string> Files(string d, string pat = "*") => Directory.Exists(d) ? Directory.EnumerateFiles(d, pat) : Enumerable.Empty<string>();
    static IEnumerable<string> Dirs(string d) => Directory.Exists(d) ? Directory.EnumerateDirectories(d) : Enumerable.Empty<string>();
    static string N(string p) => Path.GetFileName(p);

    static List<Item> Items(string emu, string d)
    {
        var l = new List<Item>(); void Add(string src, string area, string rel, string kind, int raw = -1) => l.Add(new(src, raw, area, rel, kind));
        // a RetroArch save or state with no core folder: "ra-flat" / "ra-flat-st", its core found by the game's name at the copy (FlatGames)
        void Flat(string f, string kind)
        {
            var n = N(f); var e = Path.GetExtension(n).ToLowerInvariant();
            if (kind == "save" ? e is ".srm" or ".sav" or ".rtc" or ".ldci" : System.Text.RegularExpressions.Regex.IsMatch(n, @"\.state(\d+|\.auto)?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                Add(f, kind == "save" ? "ra-flat" : "ra-flat-st", n, kind);
        }
        switch (emu)
        {
            case "duckstation":
                foreach (var mc in SaveDirs(d, "settings.ini", "MemoryCards", "Directory", "memcards", "duckstation", "saves"))
                    foreach (var f in Files(mc, "*.mcd")) Add(f, "duck-mc", N(f), "save");
                foreach (var ss in SaveDirs(d, "settings.ini", "Folders", "SaveStates", "savestates", "duckstation", "states"))
                    foreach (var f in Files(ss, "*.sav")) Add(f, "duck-ss", N(f), "state");
                break;
            case "pcsx2":
            {
                var slot1 = IniValue(Path.Combine(d, "inis/PCSX2.ini"), "MemoryCards", "Slot1_Filename") is { Length: > 0 } s1 ? s1 : "Mcd001.ps2";
                foreach (var mc in SaveDirs(d, "inis/PCSX2.ini", "Folders", "MemoryCards", "memcards", "pcsx2", "saves"))
                    foreach (var f in Files(mc, "*.ps2").Concat(Dirs(mc).Where(x => x.EndsWith(".ps2")))) Add(f, "ps2-mc", N(f) == slot1 ? "Mcd001.ps2" : N(f), "save");
                foreach (var ss in SaveDirs(d, "inis/PCSX2.ini", "Folders", "Savestates", "sstates", "pcsx2", "states"))
                    foreach (var f in Files(ss, "*.p2s")) Add(f, "ps2-ss", N(f), "state");
                break;
            }
            case "dolphin":
                foreach (var r in new[] { "USA", "EUR", "JAP" })
                {
                    foreach (var f in Files(Path.Combine(d, "GC", r, "Card A"), "*.gci")) Add(f, "dol-gc:" + r, N(f), "save");
                    var raw = Path.Combine(d, "GC", $"MemoryCardA.{r}.raw"); if (File.Exists(raw)) foreach (var (i, name) in GcRawList(raw)) Add(raw, "dol-gc:" + r, name, "save", i);
                }
                foreach (var t in Dirs(Path.Combine(d, "Wii/title/00010000"))) if (Directory.Exists(Path.Combine(t, "data")) && Directory.EnumerateFileSystemEntries(Path.Combine(t, "data")).Any()) Add(t, "dol-wii", N(t), "save");   // (an empty data folder: the game was opened, nothing saved)
                break;
            case "ppsspp":
                foreach (var t in Dirs(Path.Combine(d, "PSP/SAVEDATA"))) Add(t, "ra-saves", "PPSSPP/PSP/SAVEDATA/" + N(t), "save");
                foreach (var f in Files(Path.Combine(d, "PSP/PPSSPP_STATE"))) Add(f, "ra-saves", "PPSSPP/PSP/PPSSPP_STATE/" + N(f), "state");
                break;
            case "retroarch":
            {
                string sv = Path.Combine(d, "saves"), st = Path.Combine(d, "states"); var cfg = Path.Combine(d, "retroarch.cfg");
                if (File.Exists(cfg)) foreach (var line in File.ReadLines(cfg))
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(line, "^\\s*(savefile|savestate)_directory\\s*=\\s*\"(.+)\""); if (!m.Success || m.Groups[2].Value == "default") continue;
                        var v = m.Groups[2].Value.Replace("~", H); if (m.Groups[1].Value == "savefile") sv = v; else st = v;
                    }
                // a folder named like one of our cores: as it is; any other folder and the files loose in it: matched by the game's name
                foreach (var c in Dirs(sv)) { if (N(c) is "dolphin-emu" or "PPSSPP") continue; foreach (var f in Files(c)) if (OurCores.Contains(N(c))) Add(f, "ra-saves", N(c) + "/" + N(f), "save"); else Flat(f, "save"); }
                foreach (var f in Files(sv)) Flat(f, "save");
                foreach (var t in Dirs(Path.Combine(sv, "PPSSPP/PSP/SAVEDATA"))) Add(t, "ra-saves", "PPSSPP/PSP/SAVEDATA/" + N(t), "save");
                foreach (var t in Dirs(Path.Combine(sv, "dolphin-emu/User/Wii/title/00010000"))) Add(t, "dol-wii", N(t), "save");
                foreach (var c in Dirs(st)) foreach (var f in Files(c)) if (OurCores.Contains(N(c))) Add(f, "ra-states", N(c) + "/" + N(f), "state"); else Flat(f, "state");
                foreach (var f in Files(st)) Flat(f, "state");
                break;
            }
            case "ra-folders":   // RetroDECK: <saves>/<system>/<game>.srm, <states>/<system>/<game>.state (states next to saves)
            {
                var st = Path.Combine(Path.GetDirectoryName(d.TrimEnd('/'))!, "states");
                foreach (var c in Dirs(d)) foreach (var f in Files(c)) Flat(f, "save");
                foreach (var c in Dirs(st)) foreach (var f in Files(c)) Flat(f, "state");
                break;
            }
            case "cemu":
            {
                // its mlc01 next to its data, and the one its settings.xml names (Oasis Play's own mlc01 is in <root>/Emulators/Cemu: not that one)
                var mlcs = new List<string> { Path.Combine(d, "mlc01") };
                var sx = d.Contains("/.var/app/") ? Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(d)!)!, "config/Cemu/settings.xml") : Path.Combine(d, "settings.xml");
                try { var p = XDocument.Load(sx).Root?.Element("mlc_path")?.Value; if (!string.IsNullOrEmpty(p)) mlcs.Add(p); } catch { }
                foreach (var mlc in mlcs.Where(m => Directory.Exists(m) && !Same(m, EmuDirs.Mlc) && !InRoot(m)).Distinct())
                foreach (var t in Dirs(Path.Combine(mlc, "usr/save/00050000")))
                {
                    var u = Dirs(Path.Combine(t, "user")).Where(x => System.Text.RegularExpressions.Regex.IsMatch(N(x), "^8000000[0-9a-f]$")).OrderBy(x => x).FirstOrDefault();
                    if (u != null) Add(u, "cemu", N(t) + "/user/{U}", "save");
                    var cm = Path.Combine(t, "user/common"); if (Directory.Exists(cm)) Add(cm, "cemu", N(t) + "/user/common", "save");
                }
                break;
            }
            case "switch":
            {
                var b = Path.Combine(d, "nand/user/save/0000000000000000");
                var u = Dirs(b).Where(x => System.Text.RegularExpressions.Regex.IsMatch(N(x), "^[0-9A-Fa-f]{32}$") && N(x).Trim('0') != "").OrderByDescending(x => Dirs(x).Count()).FirstOrDefault();
                if (u != null) foreach (var t in Dirs(u)) if (System.Text.RegularExpressions.Regex.IsMatch(N(t), "^[0-9A-Fa-f]{16}$")) Add(t, "switch", N(t).ToUpperInvariant(), "save");
                break;
            }
            case "rpcs3":
                foreach (var t in Dirs(Path.Combine(d, "dev_hdd0/home/00000001/savedata"))) Add(t, "rpcs3", N(t), "save");
                break;
            case "ryujinx":
            {
                // its data folder (bis/user/save, bis/system/save), or EmuDeck's links to them (<saves>/ryujinx/saves, system_saves)
                string us = Path.Combine(d, "bis/user/save"), ss = Path.Combine(d, "bis/system/save");
                if (!Directory.Exists(us)) { us = Path.Combine(d, "saves"); ss = Path.Combine(d, "system_saves"); }
                foreach (var (game, dir) in RyuSaves(us, ss)) Add(dir, "switch", game, "save");
                break;
            }
        }
        return l;
    }

    // ---------- Ryujinx: a save per number (<user save>/<number, 16 hex>/0, the last one kept; /1 is the one being written), which game
    // and which user each is in the list of saves (<system save>/8000000000000000/0/imkvdb.arc: "IMKV", then "IMEN" entries of a 64-byte
    // key: game id u64, user id 16 bytes, ..., type u8 at 0x20 (1 = a user's save), rank u8; and a 64-byte value: the save's number u64).
    // The user with the most saves becomes the player's Switch user (like the yuzu family above).
    public static List<(string game, string dir)> RyuSaves(string userSaves, string systemSaves)
    {
        var o = new List<(string, string)>(); if (!Directory.Exists(userSaves)) return o;
        var arc = new[] { "0", "1" }.Select(s => Path.Combine(systemSaves, "8000000000000000", s, "imkvdb.arc")).FirstOrDefault(File.Exists); if (arc == null) return o;
        var b = File.ReadAllBytes(arc); if (b.Length < 12 || System.Text.Encoding.ASCII.GetString(b, 0, 4) != "IMKV") return o;
        int count = BitConverter.ToInt32(b, 8), at = 12; var list = new List<(ulong game, string user, ulong id)>();
        for (int i = 0; i < count && at + 12 <= b.Length; i++)
        {
            if (System.Text.Encoding.ASCII.GetString(b, at, 4) != "IMEN") break;
            int ks = BitConverter.ToInt32(b, at + 4), vs = BitConverter.ToInt32(b, at + 8); int k = at + 12, v = k + ks; at = v + vs;
            if (ks < 0x22 || vs < 8 || at > b.Length) break;
            if (b[k + 0x20] != 1 || b[k + 0x21] != 0) continue;   // a user's save, the main one (not a system, device or cache one, not a backup)
            list.Add((BitConverter.ToUInt64(b, k), Convert.ToHexString(b, k + 8, 16), BitConverter.ToUInt64(b, v)));
        }
        var user = list.GroupBy(x => x.user).OrderByDescending(g => g.Count()).FirstOrDefault(); if (user == null) return o;
        foreach (var (game, _, id) in user)
        {
            var sd = new[] { id.ToString("x16"), id.ToString("X16") }.Select(n => Path.Combine(userSaves, n)).FirstOrDefault(Directory.Exists); if (sd == null) continue;
            var dir = new[] { "0", "1" }.Select(s => Path.Combine(sd, s)).FirstOrDefault(x => Directory.Exists(x) && Directory.EnumerateFileSystemEntries(x).Any());
            if (dir != null) o.Add((game.ToString("X16"), dir));
        }
        return o;
    }

    // ---------- GameCube: one .raw card (Dolphin's old way) -> each save as a .gci (its 64-byte entry, then its blocks in order)
    static List<(int, string)> GcRawList(string file)
    {
        var o = new List<(int, string)>(); byte[] b; try { b = File.ReadAllBytes(file); } catch { return o; }
        if (b.Length < 0xA000) return o; int dir = Dir(b);
        for (int i = 0; i < 127; i++)
        {
            int e = dir + i * 0x40; if (b[e] == 0xFF && b[e + 1] == 0xFF) continue;
            string A(int at, int n) => System.Text.Encoding.ASCII.GetString(b, at, n);
            var fn = System.Text.RegularExpressions.Regex.Replace(A(e + 8, 32).Split('\0')[0], "[\\\\/:*?\"<>|]", "_");
            o.Add((i, $"{A(e + 4, 2)}-{A(e, 4)}-{fn}.gci"));
        }
        return o;
    }
    static int U16(byte[] b, int o) => (b[o] << 8) | b[o + 1];
    static string GciKey(byte[] b) => b.Length < 0x28 ? "" : Convert.ToHexString(b, 0, 6) + Convert.ToHexString(b, 8, 32);   // game, maker and the save's own name
    static int Dir(byte[] b) => U16(b, 0x4000 + 0x1FFA) > U16(b, 0x2000 + 0x1FFA) ? 0x4000 : 0x2000;   // the newer of the two copies
    static byte[] GcRawSave(string file, int index)
    {
        var b = File.ReadAllBytes(file); int dir = Dir(b), bat = U16(b, 0x8004) > U16(b, 0x6004) ? 0x8000 : 0x6000, e = dir + index * 0x40;
        using var ms = new MemoryStream(); ms.Write(b, e, 0x40);
        int blk = U16(b, e + 0x36), cnt = U16(b, e + 0x38);
        for (int k = 0; k < cnt && blk >= 5 && (blk + 1) * 0x2000 <= b.Length; k++) { ms.Write(b, blk * 0x2000, 0x2000); blk = U16(b, bat + 0x0A + (blk - 5) * 2); }
        return ms.ToArray();
    }

    /// what in a source is from before Oasis Play. Its own folder of an emulator (the same one the person used: Linux shares them):
    /// RetroArch's saves outside a core folder (EmuDeck's), and DuckStation's and PCSX2's in a folder their settings moved them to (EmuDeck's
    /// saves folder), as long as it is not one of ours (a player's). Anything else there is Oasis Play's already.
    static List<Item> FromBefore(string emu, string d, List<Item> it)
    {
        if (!Same(d, Own(emu))) return it;
        return emu switch
        {
            "retroarch" => it.Where(x => x.area.StartsWith("ra-flat")).ToList(),
            "duckstation" or "pcsx2" => it.Where(x => !Under(x.src, d) && !InRoot(x.src)).ToList(),
            _ => new(),
        };
    }

    static DateTime Newest(string p)
    {
        if (File.Exists(p)) return File.GetLastWriteTimeUtc(p);
        if (!Directory.Exists(p)) return DateTime.MinValue;
        var t = Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(Directory.GetLastWriteTimeUtc(p)).Max(); return t;
    }

    // the folders copied in before: Tools/imported-saves.json, { "<folder>": "<when, UTC>" } (like Windows import-saves.ps1). A folder found
    // again is shown only when a save in it is newer than that: the same saves, already in Oasis Play, made the person think they had never
    // been copied
    static string DoneFile => Path.Combine(Paths.Root, "Tools", "imported-saves.json");

    // ---- Windows: the emulators' Windows places are known by Tools\GameLauncher\import-saves.ps1 (the setup's Saves page uses it too):
    // run hidden, its list read back into the same Sources, its "work|n|all" / "done|copied|kept|backup|same" status read while it copies
    static string WinScript => Path.Combine(Paths.Root, "Tools", "GameLauncher", "import-saves.ps1");
    static List<Source> ScanWindows(string? extra, string? root = null)
    {
        // (the first install: the setup's payload has the script, the folder picked is the install; Install.ps1's ImportSaves.ps1 does the same)
        var script = root != null && WinSetup.Payload is { } pl ? Path.Combine(pl, "Tools", "GameLauncher", "import-saves.ps1") : WinScript; root ??= Paths.Root;
        var o = Path.Combine(Path.GetTempPath(), $"oasis-import-scan-{Environment.ProcessId}.json"); var l = new List<Source>();
        try
        {
            var a = new List<string> { "-Action", "Scan", "-Root", root.TrimEnd('\\'), "-Out", o }; if (extra != null) { a.Add("-Extra"); a.Add(extra); }
            WinJobs.PsWait(script, 10 * 60000, a.ToArray());
            if (System.Text.Json.Nodes.JsonNode.Parse(WinJobs.Read(o).TrimStart('\uFEFF')) is System.Text.Json.Nodes.JsonArray arr)
                foreach (var x in arr.OfType<System.Text.Json.Nodes.JsonObject>())
                    l.Add(new Source { emu = (string?)x["emu"] ?? "", name = (string?)x["name"] ?? "", path = (string?)x["path"] ?? "", saves = (int?)x["saves"] ?? 0, states = (int?)x["states"] ?? 0, newest = (string?)x["newest"] ?? "" });
        }
        catch (Exception e) { Ui.Log("import saves (Windows): " + e.Message); }
        finally { try { File.Delete(o); } catch { } }
        Ui.Log($"import saves: {l.Count} found (Windows){(extra != null ? " (also " + extra + ")" : "")}");
        return l;
    }
    static (int done, int kept, int same, string? backup) ImportWindows(List<Source> src, Player? p, Action<int, int>? progress)
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"oasis-import-{Environment.ProcessId}"); var sf = tmp + "-sources.json"; var st = tmp + "-status.txt";
        try
        {
            var arr = new System.Text.Json.Nodes.JsonArray(src.Select(s => (System.Text.Json.Nodes.JsonNode)new System.Text.Json.Nodes.JsonObject { ["emu"] = s.emu, ["name"] = s.name, ["path"] = s.path, ["saves"] = s.saves, ["states"] = s.states, ["newest"] = s.newest }).ToArray());
            File.WriteAllText(sf, arr.ToJsonString()); try { File.Delete(st); } catch { }
            var job = WinJobs.Ps(WinScript, "-Action", "Import", "-Root", Paths.Root.TrimEnd('\\'), "-Sources", sf, "-Player", p?.id ?? "main", "-Status", st);
            if (job == null) return (0, 0, 0, null);
            while (!job.WaitForExit(500)) { var w = WinJobs.Read(st).Trim().Split('|'); if (w[0] == "work" && w.Length > 2 && int.TryParse(w[1], out var n) && int.TryParse(w[2], out var all)) progress?.Invoke(n, all); }
            var d = WinJobs.Read(st).Trim().Split('|');
            if (d[0] != "done" || d.Length < 5) return (0, 0, 0, null);
            int.TryParse(d[1], out var done); int.TryParse(d[2], out var kept); int.TryParse(d[4], out var same);
            return (done, kept, same, d[3] == "" ? null : d[3]);
        }
        finally { try { File.Delete(sf); File.Delete(st); } catch { } }
    }
    public static bool CopiedBefore => File.Exists(DoneFile);
    static Dictionary<string, DateTime> Imported()
    {
        var h = new Dictionary<string, DateTime>();
        try { if (System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(DoneFile)) is System.Text.Json.Nodes.JsonObject o) foreach (var (k, v) in o) if (DateTime.TryParse((string?)v, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var t)) h[k] = t.ToUniversalTime(); } catch { }
        return h;
    }

    /// what is on this PC (and in the folder picked by hand, with its folders three levels down)
    /// root: the install folder picked in the first install (Windows: its own copies are not counted; the script is the setup's), else this one
    public static List<Source> Scan(string? extra = null, string? root = null)
    {
        // a test: OASIS_FAKE_IMPORT=<n> finds n made-up emulators (pictures of the Saves page with its list; nothing is read or copied)
        if (int.TryParse(Environment.GetEnvironmentVariable("OASIS_FAKE_IMPORT"), out var fake) && fake > 0)
            return Enumerable.Range(0, fake).Select(i => new Source { emu = "fake", name = new[] { "DuckStation", "PCSX2", "Dolphin", "PPSSPP", "RetroArch" }[i % 5], path = $@"C:\Users\Player\AppData\Roaming\Emulator{i + 1}\saves", saves = 3 + i * 4, states = i, newest = "2026-12-1" + i }).ToList();
        if (OperatingSystem.IsWindows()) return ScanWindows(extra, root);
        var list = new List<Source>(); var seen = new HashSet<string>(); var claimed = new HashSet<string>(); var imported = Imported();
        void Consider(string emu, string d, string name)
        {
            if (emu == "rpcs3" && Same(Path.Combine(d, "dev_hdd0"), Path.Combine(EmuDirs.Rp, "dev_hdd0"))) return;   // EmuDeck's RPCS3 drive, linked as ours (Existing.LinkRpcs3Hdd): the same saves
            if (!Directory.Exists(d) || InRoot(d) || !seen.Add(emu + "|" + Paths.Real(d))) return;
            List<Item> it; try { it = FromBefore(emu, d, Items(emu, d)); } catch { return; }
            // the same save reached from two places (EmuDeck's saves folder, and the emulator whose settings point there): shown once, from
            // the first (EmuDeck's places come first)
            it = it.Where(x => claimed.Add(Paths.Real(x.src) + "#" + x.raw)).ToList();
            if (it.Count == 0) return;
            var newest = it.Select(x => Newest(x.src)).DefaultIfEmpty(DateTime.MinValue).Max();
            // copied in before and nothing newer since: not shown again (a folder picked by hand is always shown)
            bool byHand = extra != null && Paths.Real(d).StartsWith(Paths.Real(extra));
            if (!byHand && imported.TryGetValue(Paths.Real(d), out var done) && newest <= done) return;
            list.Add(new Source { emu = emu, name = name, path = d, saves = it.Count(x => x.kind != "state"), states = it.Count(x => x.kind == "state"), newest = newest > DateTime.MinValue ? newest.ToLocalTime().ToString("yyyy-MM-dd") : "" });
        }
        string KnownName(string emu) => emu == "ra-folders" ? "RetroArch" : Known.First(k => k.emu == emu).name;
        void Deep(string top, string? from = null)
        {
            var dirs = new List<string> { top };
            try { dirs.AddRange(Directory.EnumerateDirectories(top, "*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true })); } catch { }
            foreach (var d in dirs) foreach (var emu in new[] { "duckstation", "pcsx2", "dolphin", "ppsspp", "retroarch", "cemu", "rpcs3", "switch", "ryujinx" })
                    Consider(emu, d, from != null ? $"{KnownName(emu)} ({from})" : KnownName(emu));
        }
        // what EmuDeck / RetroDECK keep in their own places first (named after them)
        foreach (var f in Existing.Find())
        {
            foreach (var (emu, dir) in f.Saves) Consider(emu, dir, $"{KnownName(emu)} ({f.Name})");
            foreach (var top in f.SaveRoots) Deep(top, f.Name);
        }
        foreach (var (emu, dir, name) in Known) Consider(emu, dir, name);
        if (extra != null && Directory.Exists(extra)) Deep(extra);
        Ui.Log($"import saves: {list.Count} found{(extra != null ? " (also " + extra + ")" : "")}");
        return list;
    }

    /// the chosen sources copied in for a player: (copied, kept aside, there already, backup folder or null)
    public static (int done, int kept, int same, string? backup) Import(List<Source> src, Player? p = null, Action<int, int>? progress = null)
    {
        if (OperatingSystem.IsWindows()) return ImportWindows(src, p, progress);
        p ??= Players.Load().list.First(x => x.id == "main");
        var a = SaveTransfer.Get(p, true);
        // the Switch: no user in Oasis Play's emulator yet (not opened yet): the old emulator's users come with the saves
        if (a.dirs["switch"] == null && p.id == "main" && src.FirstOrDefault(s => s.emu == "switch") is { } sw)
        {
            var pf = Path.Combine(sw.path, "nand/system/save/8000000000000010/su/avators/profiles.dat");
            if (File.Exists(pf) && !File.Exists(SaveTransfer.YuzuFile)) { Directory.CreateDirectory(Path.GetDirectoryName(SaveTransfer.YuzuFile)!); File.Copy(pf, SaveTransfer.YuzuFile); Ui.Log("import saves: the Switch users of " + sw.path); a = SaveTransfer.Get(p, true); }
        }
        // Dolphin's saves are shared by every player on Linux
        foreach (var r in new[] { "USA", "EUR", "JAP" }) a.dirs["dol-gc:" + r] = Path.Combine(EmuDirs.DolData, "GC", r, "Card A");
        a.dirs["dol-wii"] = Path.Combine(EmuDirs.DolData, "Wii/title/00010000");
        var bk = Path.Combine(Paths.Root, "Backups/Saves", "imported-" + DateTime.Now.ToString("yyyy-MM-dd-HHmm")); bool usedBk = false;
        var all = src.SelectMany(s => { try { return FromBefore(s.emu, s.path, Items(s.emu, s.path)); } catch { return new List<Item>(); } })
            .DistinctBy(x => Paths.Real(x.src) + "#" + x.raw).ToList();   // (two chosen sources with the same save: copied once)
        // RetroArch saves with no core folder: the game with that name, and its core's folder (no such game: left where it is)
        if (all.Any(x => x.area.StartsWith("ra-flat")))
        {
            var cores = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try { foreach (var g in GameScan.Scan()) if (g.emu == "retroarch" && GameScan.RaCoreDir.TryGetValue(g.core, out var cd)) cores.TryAdd(g.name, cd); } catch (Exception e) { Ui.Log("import saves: the game list: " + e.Message); }
            int none = 0;
            all = all.Select(x =>
            {
                if (!x.area.StartsWith("ra-flat")) return x;
                var game = x.area == "ra-flat" ? Path.GetFileNameWithoutExtension(x.rel) : System.Text.RegularExpressions.Regex.Replace(x.rel, @"\.state(\d+|\.auto)?$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (!cores.TryGetValue(game, out var cd)) { none++; return null; }
                return x with { area = x.area == "ra-flat" ? "ra-saves" : "ra-states", rel = cd + "/" + x.rel };
            }).Where(x => x != null).Select(x => x!).ToList();
            if (none > 0) Ui.Log($"import saves: {none} RetroArch saves / states with no game of that name: left where they are");
        }
        int done = 0, kept = 0, same = 0, n = 0;
        void Put(Item x, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            if (x.raw >= 0) File.WriteAllBytes(to, GcRawSave(x.src, x.raw));
            else if (Directory.Exists(x.src)) CopyDir(x.src, to); else { File.Copy(x.src, to, true); File.SetLastWriteTimeUtc(to, File.GetLastWriteTimeUtc(x.src)); }   // (its time kept: a second copy sees it is the same)
        }
        foreach (var x in all)
        {
            progress?.Invoke(++n, all.Count);
            if (!a.dirs.TryGetValue(x.area, out var dir) || dir == null) { Ui.Log($"import saves: no place for {x.area}: {x.src}"); continue; }
            if (x.rel.Contains("{U}") && a.cemu == null) continue;
            var rel = x.rel.Replace("{U}", a.cemu ?? ""); var dest = Path.Combine(dir, rel);
            // PS2: a new install has a folder card (Guard.cs): still empty (no game folder in it), the person's card takes its place;
            // with saves in it and a card file from before (another kind of card), that one goes in slot 2 (Mcd002.ps2) and both are there
            if (x.area == "ps2-mc" && rel == "Mcd001.ps2" && Directory.Exists(dest))
            {
                if (!Directory.EnumerateDirectories(dest).Any()) Directory.Delete(dest, true);
                else if (!Directory.Exists(x.src)) { rel = "Mcd002.ps2"; dest = Path.Combine(dir, rel); }
            }
            // GameCube: the same save may be there under another file name (Dolphin reads every .gci in the folder: no second copy)
            if (x.area.StartsWith("dol-gc") && !File.Exists(dest) && Directory.Exists(dir))
            {
                var key = GciKey(x.raw >= 0 ? GcRawSave(x.src, x.raw) : File.ReadAllBytes(x.src));
                if (Directory.EnumerateFiles(dir, "*.gci").FirstOrDefault(f => GciKey(File.ReadAllBytes(f)) == key) is { } twin) { dest = twin; rel = Path.GetFileName(twin); }
            }
            try
            {
                if (File.Exists(dest) || Directory.Exists(dest))
                {
                    DateTime tD = Newest(dest), tS = x.raw >= 0 ? File.GetLastWriteTimeUtc(x.src) : Newest(x.src);
                    if (x.raw < 0 ? Math.Abs((tD - tS).TotalSeconds) <= 2 : File.Exists(dest) && File.ReadAllBytes(dest).AsSpan().SequenceEqual(GcRawSave(x.src, x.raw))) { same++; continue; }   // the same save (copied before)
                    if (tD >= tS) { Put(x, Path.Combine(bk, "from-" + x.area.Replace(':', '-'), rel)); usedBk = true; kept++; continue; }   // Oasis Play's is newer: it stays
                    var keep = Path.Combine(bk, "oasis-" + x.area.Replace(':', '-'), rel); Directory.CreateDirectory(Path.GetDirectoryName(keep)!);
                    if (Directory.Exists(dest)) { CopyDir(dest, keep); Directory.Delete(dest, true); } else File.Copy(dest, keep, true);
                    usedBk = true;
                }
                Put(x, dest); done++;
            }
            catch (Exception e) { Ui.Log($"import saves: {x.src}: {e.Message}"); }
        }
        Ui.Log($"import saves for {p.id}: {done} copied, {kept} kept aside, {same} there already, from {string.Join("; ", src.Select(s => s.path))}");
        // these folders are in now: not shown again until one of their saves is newer than this
        try
        {
            var imp = Imported(); foreach (var s in src) imp[Paths.Real(s.path)] = DateTime.UtcNow;
            var o = new System.Text.Json.Nodes.JsonObject(); foreach (var (k, v) in imp) o[k] = v.ToString("o");
            File.WriteAllText(DoneFile, o.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e) { Ui.Log("import saves: the list of copied folders: " + e.Message); }
        return (done, kept, same, usedBk ? bk : null);
    }
    static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories)) { var t = Path.Combine(to, Path.GetRelativePath(from, f)); Directory.CreateDirectory(Path.GetDirectoryName(t)!); File.Copy(f, t, true); File.SetLastWriteTimeUtc(t, File.GetLastWriteTimeUtc(f)); }
    }
}
