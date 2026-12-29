// What the game's page (□) can do with a game besides starting it: its picture settings, its cheats and its manual.
// The emulator and core come from the system's start command in es_systems.xml, or from the game's own choice (Tools/game-emulators.json),
// exactly like the launcher picks them (Launch.ps1 on Windows, Launcher.cs on Linux), so the page shows what the game will really start with.
// Everything is read from, and saved to, the same files the in-game menu uses: what is set here is there too, and the other way round.
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay.Library;

public sealed class GameInfo
{
    public string Emu = "", Core = "", Rom = "", Key = "";   // Rom: the game's real file; Key: its name in game-settings.json
    public List<GameSetting> Settings = new();
    public string[] Basic = Array.Empty<string>();   // what "Setup" means now for each setting (one of its Values), "" = not known
    public Setup.CheatList? Cheats; public int[] CheatVals = Array.Empty<int>();
    public string? Manual;   // the PDF
    /// a Switch game in Lichii: its title ID (from the file's name or the NSP itself; "" = none known, no mod store) and the store's
    /// mods for it (null until the «المودات» tab asks the catalog: ModStore.cs), ModsWhy: why the list is empty ("" = still coming)
    public string TitleId = ""; public List<StoreMod>? Mods; public string ModsWhy = ""; public string ModBusy = ""; public bool ModsAsked, ModsComing;   // (ModsComing: his own mods are in the list, the store has not answered yet)

    static string Opt(string cmd, string name) => Regex.Match(cmd, @"(?i)(?:^|\s)--?" + name + @"\s+(?:""([^""]*)""|(\S+))") is { Success: true } m ? m.Groups[1].Value + m.Groups[2].Value : "";

    /// the quick part: emulator, file and picture settings. null: not a game (a title row of the multiplayer list, the speed test's made-up ones)
    static string KeyOf(string rom) { bool win = OperatingSystem.IsWindows(); var k = Path.GetRelativePath(win ? Paths.Root : Paths.Home, rom); return win && (k == ".." || k.StartsWith("..\\")) ? rom : k; }
    /// the game was packed smaller under another name (Setup/Shrink.cs)
    public void Renamed(string now) { Rom = now; Key = KeyOf(now); }
    public static GameInfo? For(LibSystem s, LibGame g)
    {
        try
        {
            s = g.From ?? s;
            var i = new GameInfo { Emu = Opt(s.Command, "Emu").ToLowerInvariant(), Core = Opt(s.Command, "Core").ToLowerInvariant(), Rom = g.File };
            if (i.Emu == "mp")   // the multiplayer list: a small file with the game's emulator, core and file
            {
                var m = Regex.Match(File.ReadAllText(g.File).Trim(), @"^([^|]+)\|([^|]*)\|(.+)$"); if (!m.Success) return null;
                i.Emu = m.Groups[1].Value.ToLowerInvariant(); i.Core = m.Groups[2].Value.ToLowerInvariant(); i.Rom = m.Groups[3].Value;
            }
            if (i.Emu == "") return null;
            bool win = OperatingSystem.IsWindows();
            string Full(string p) => Path.GetFullPath(Path.IsPathRooted(p) ? p : Path.Combine(Paths.Root, win ? p : p.Replace('\\', '/')));
            i.Rom = Full(i.Rom);
            i.OwnEmulator();
            // a .game file points at the real game (a PS3 or Wii U game that is a folder): Windows knows the game by that one, Linux by the .game file
            if (win && i.Rom.EndsWith(".game", StringComparison.OrdinalIgnoreCase) && File.Exists(i.Rom)) i.Rom = Full((File.ReadLines(i.Rom).FirstOrDefault() ?? "").Trim());
            // as Launch.ps1 writes it ($gsKey): the part after Oasis Play's folder, a game outside of it by its whole path. Linux: Launcher.cs GameKey
            i.Key = KeyOf(i.Rom);
            if (i.Emu == "lichii") i.TitleId = Regex.Match(Path.GetFileName(i.Rom), @"\[([0-9A-Fa-f]{16})\]") is { Success: true } tm ? tm.Groups[1].Value.ToUpperInvariant()
                : i.Rom.EndsWith(".nsp", StringComparison.OrdinalIgnoreCase) || i.Rom.EndsWith(".nsz", StringComparison.OrdinalIgnoreCase) ? Setup.GameScan.NspTitleId(i.Rom) ?? "" : "";
            if (i.Emu == "cemu")   // (a Wii U game in its folder: meta/meta.xml beside code/, as GameScan reads it; its graphic packs are its mods)
                try { var gf = Emulator.GameFile(i.Rom); var meta = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(gf)!)!, "meta", "meta.xml"); if ((gf.EndsWith(".wua", StringComparison.OrdinalIgnoreCase) ? Setup.ZArchive.Reader.WiiUMeta(gf) : File.Exists(meta) ? File.ReadAllText(meta) : null) is { } mt && Regex.Match(mt, "<title_id[^>]*>([0-9A-Fa-f]{16})<") is { Success: true } mm) i.TitleId = mm.Groups[1].Value.ToUpperInvariant(); } catch { }
            if (i.Emu == "rpcs3") i.TitleId = Setup.GameScan.Ps3Of(i.Rom).id ?? "";   // (a PS3 game: its RPCS3 patches are its mods)
            i.Settings = GameSetting.For(i.Emu, i.Core, i.Rom); GameSetting.Adopt(i.Key, k => GameSetting.IsVersion(k, i.Key)); GameSetting.Load(i.Key, i.Settings); i.Basics();
            return i;
        }
        catch (Exception e) { Ui.Log($"library: page of {g.Name}: {e.Message}"); return null; }
    }

    /// only the emulator and core it starts with (a game picked: which saves and which emulator update it waits for, LibraryJobs.cs);
    /// ("", "") when not known
    public static (string emu, string core) EmuOf(LibSystem s, LibGame g)
    {
        try
        {
            s = g.From ?? s;
            var i = new GameInfo { Emu = Opt(s.Command, "Emu").ToLowerInvariant(), Core = Opt(s.Command, "Core").ToLowerInvariant(), Rom = g.File };
            if (i.Emu == "mp")
            {
                var m = Regex.Match(File.ReadAllText(g.File).Trim(), @"^([^|]+)\|([^|]*)\|(.+)$"); if (!m.Success) return ("", "");
                i.Emu = m.Groups[1].Value.ToLowerInvariant(); i.Core = m.Groups[2].Value.ToLowerInvariant(); i.Rom = m.Groups[3].Value;
            }
            if (i.Emu == "") return ("", "");
            i.Rom = Path.GetFullPath(Path.IsPathRooted(i.Rom) ? i.Rom : Path.Combine(Paths.Root, OperatingSystem.IsWindows() ? i.Rom : i.Rom.Replace('\\', '/')));
            i.OwnEmulator();
            return (i.Emu, i.Core);
        }
        catch (Exception e) { Ui.Log($"library: emulator of {g.Name}: {e.Message}"); return ("", ""); }
    }

    /// the slower part (off the screen's thread): the game's cheats and its manual
    public void More()
    {
        // the page may be drawing the cheats while this runs: the values go in first, the list after, so the page never sees a list longer than its values
        try { var list = Setup.Cheats.For(Emu, Rom); if (list is { items.Count: > 0 }) { CheatVals = Setup.Cheats.Values(list); Cheats = list; } else Cheats = null; }
        catch (Exception e) { Cheats = null; Ui.Log("library: cheats: " + e.Message); }
        // (a Switch game whose file does not say its title ID: the one the cheats know it by)
        if (Emu == "lichii" && TitleId == "" && Cheats?.target.GetValueOrDefault("titleId") is { Length: > 0 } dec && ulong.TryParse(dec, out var tv)) TitleId = tv.ToString("X16");
        // PS1, PS2, GameCube, Wii, 3DS, PSP: the texture packs the player put in are his mods (TexPacks.cs)
        try { if (TexPacks.List(Emu, Core, Rom, Key) is { Count: > 0 } tex) Mods = tex; } catch (Exception e) { Ui.Log("library: texture packs: " + e.Message); }
        try { Manual = OasisPlay.Manual.Find(Rom); } catch (Exception e) { Ui.Log("library: manual: " + e.Message); }
    }

    /// another emulator picked for this game in Game files, when it is installed
    void OwnEmulator()
    {
        var f = Path.Combine(Paths.Root, "Tools", "game-emulators.json"); if (!File.Exists(f)) return;
        var alt = (string?)JsonNode.Parse(File.ReadAllText(f))?[Path.GetRelativePath(Paths.Root, Rom)]; if (alt == null || alt == Emu) return;
        bool there;
        if (OperatingSystem.IsWindows())
        {
            var exe = alt switch { "fritchii" => @"Fritchii\fritchii.exe", "ppsspp" => @"PPSSPP\PPSSPPWindows64.exe", "melonds" => @"melonDS\melonDS.exe", "flycast" => @"Flycast\flycast.exe", _ => null };
            there = exe != null && File.Exists(Path.Combine(Paths.Root, "Emulators", exe));
        }
        else
        {
            var app = alt switch { "fritchii" => "Fritchii.AppImage", "ppsspp" => "PPSSPP.AppImage", "melonds" => "melonDS.AppImage", "flycast" => "Flycast.AppImage", _ => null };
            there = app != null && File.Exists(Paths.Emu(app)) && (alt != "fritchii" || Setup.EmuDirs.FritchiiRuns);
        }
        if (there) { Emu = alt; Core = ""; }
    }

    /// what the setup's choice ("Setup") is for each setting: Tools/emu-settings.json, and this PC's level when it says "auto"
    /// (Tools/choices-applied.txt: the level the settings guard used last)
    void Basics()
    {
        Basic = Settings.Select(_ => "").ToArray(); if (Settings.Count == 0) return;
        JsonNode? es = null; try { es = JsonNode.Parse(File.ReadAllText(Path.Combine(Paths.Root, "Tools", "emu-settings.json"))); } catch { }
        string level = ""; try { level = File.ReadAllText(Path.Combine(Paths.Root, "Tools", "choices-applied.txt")).Split('|')[0].Trim(); } catch { }
        var id = Emu switch { "duckstation" => "DuckStation", "pcsx2" => "PCSX2", "dolphin" => "Dolphin", "ppsspp" => "PPSSPP", "rpcs3" => "RPCS3", "lichii" or "fritchii" => "Lichii", "xemu" => "xemu", "xenia" => "Xenia", "vita3k" => "Vita3K", _ => Core switch { "flycast" => "RA-Sega", "azahar" => "RA-Nintendo", _ => "" } };
        var mine = id != "" ? es?[id] : null; var look = es?["_look"]; bool flat = GameSetting.Flat.Contains(Core) || Core == "fbneo";
        // Settings > Playing (the same defaults as there); the frame counter: Windows' choice, always on on Linux
        string Play(string k, bool def) => (es?["_play"]?[k] is JsonValue pv && pv.TryGetValue<bool>(out var b) ? b : def) ? "on" : "off";
        for (int k = 0; k < Settings.Count; k++)
        {
            string v = "";
            switch (Settings[k].Id)
            {
                case "res":
                    v = (string?)mine?["quality"] ?? "auto";
                    if (v is not ("handheld" or "desktop" or "high")) v = level == "" || id == "" ? "" : Setup.Hardware.Resolve(level, id); if (v == "small") v = "handheld";
                    if (Core == "mupen64plus_next") v = "2x";   // (N64: the same for every PC)
                    break;
                case "wide": v = es == null ? "" : Emu == "retroarch" ? ((bool?)look?["wide3d"] == true ? "on" : "off") : mine?["widescreen"] is JsonValue w && w.TryGetValue<bool>(out var on) && on ? "on" : "off"; break;
                case "shader": v = Emu != "retroarch" ? "off" : es == null ? "" : (string?)look?[flat ? "shader2d" : "shader3d"] ?? "off"; break;
                case "aspect": v = es == null ? "" : (string?)look?["aspect2d"] ?? "4:3"; break;
                case "resume": v = Play("resume", true); break;
                case "rewind": v = Play("rewind", true); break;
                case "runahead": v = Play("runahead", false); break;
                case "integer": v = Play("integer", false); break;
                case "hardcore": v = Play("hardcore", false); break;
                case "touchsel": v = GameSetting.TouchSelDefault(Emu, Rom) ? "on" : "off"; break;
                case "fps": v = Paths.FpsOn ? "on" : "off"; break;
                case "wiipad": v = WiiPads.For(Rom); break;
            }
            Basic[k] = Settings[k].Values.Contains(v) ? v : "";
        }
        forAll = TwoScreens.Has(Core) && Emu == "retroarch" ? TwoScreens.ForAll() : null; ScreensBasic();
    }
    Dictionary<string, string>? forAll;
    string Own(string id) => Settings.FirstOrDefault(s => s.Id == id)?.Saved ?? "";
    /// DS, 3DS: what "Setup" is for the two-screen rows (Settings' choice for every game). The second layout's follows the first one, so it is
    /// asked for again after every change
    public void ScreensBasic()
    {
        if (forAll == null) return;
        foreach (var id in TwoScreens.Keys)
        {
            int k = Settings.FindIndex(s => s.Id == id); if (k < 0) continue; var n = TwoScreens.Now(Core, o => o == id ? "" : Own(o), forAll);
            Basic[k] = id switch { "screens" => n.l1, "screens2" => n.l2, "mainscreen" => n.b1 ? "bottom" : "top", _ => n.b2 ? "bottom" : "top" };
        }
    }
    /// the two layouts the game has now
    public (string l1, bool b1, string l2, bool b2) Screens => TwoScreens.Now(Core, Own, forAll ?? new());
    /// the value a setting has in the game now: its own, or the setup's
    public string Now(string id) { int k = Settings.FindIndex(s => s.Id == id); return k < 0 ? "" : Settings[k].Value > 0 ? Settings[k].Saved : Basic[k]; }
}
