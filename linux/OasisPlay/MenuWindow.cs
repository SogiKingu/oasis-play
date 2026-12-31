// The in-game menu (same look as the Windows one: English on the left, Arabic on the right, shortcuts at the side).
// On Linux it is a full-screen window: the game pauses behind it (Game Mode on SteamOS / Bazzite shows only the window in front).
// Pages: the menu, and Game Settings (picture settings for this game only, same as the Windows launcher's).
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace OasisPlay;

public class MenuRow
{
    public string Id = "", En = "", Ar = "", Hint = "", ValEn = "", ValAr = "";   // Hint: "English|Arabic"; Val: the current choice of a setting
    public bool On = true;
}

/// one setting of this game: option 0 = "Setup" (the setup's choice for every game), then its own values
public class GameSetting
{
    public string Id = "", En = "", Ar = "";
    public string[] Values = Array.Empty<string>(), OptEn = Array.Empty<string>(), OptAr = Array.Empty<string>();   // Opt*: names, with "Setup" first
    public int Value;
    public string Saved => Value == 0 ? "" : Values[Value - 1];

    static readonly string[] ResV = { "handheld", "desktop", "high" }, ResN = { "1080p", "1440p", "4K" };
    public static GameSetting Make(string id, string en, string ar, string[] values, string[] namesEn, string[] namesAr) =>
        new() { Id = id, En = en, Ar = ar, Values = values, OptEn = namesEn.Prepend("Default").ToArray(), OptAr = namesAr.Prepend("مثل الإعدادات").ToArray() };

    /// the settings an emulator has (same list as Launch.ps1 on Windows)
    /// game: its key or its whole path (a Wii game has a row of its own)
    public static List<GameSetting> For(string emu, string core = "", string game = "")
    {
        var l = new List<GameSetting>();
        var res = Make("res", "Resolution", "الدقة", ResV, ResN, ResN);
        var wide = Make("wide", "Widescreen 16:9", "شاشة عريضة 16:9", new[] { "on", "off" }, new[] { "On", "Off" }, new[] { "تشغيل", "إطفاء" });
        if (emu is "duckstation" or "pcsx2" or "dolphin") { l.Add(res); l.Add(wide); }
        if (emu == "gopher64") l.Add(Make("res", "Resolution", "الدقة", new[] { "2x", "4x", "8x" }, new[] { "2x", "4x", "8x" }, new[] { "2x", "4x", "8x" }));   // (Nintendo 64 with a friend: the choice made for RetroArch's)
        if (emu == "flynet") { l.Add(res); l.Add(wide); }   // (Dreamcast with a friend, the same)
        // the old TV look (PS1: DuckStation's CRT shader; PS2: PCSX2's TV shaders), like the RetroArch systems below (as on Windows)
        if (emu == "duckstation") l.Add(Make("shader", "Screen look", "شكل الشاشة", new[] { "off", "crt" }, new[] { "Off", "CRT" }, new[] { "بدون", "شاشة CRT" }));
        if (emu == "pcsx2") l.Add(Make("shader", "Screen look", "شكل الشاشة", new[] { "off", "scanlines", "crt" }, new[] { "Off", "Scanlines", "CRT" }, new[] { "بدون", "سكان لاين", "شاشة CRT" }));
        else if (emu is "ppsspp" or "pspnet" or "rpcs3" or "lichii" or "fritchii" or "xemu" or "xenia" or "vita3k") l.Add(res);
        else if (emu == "retroarch")
        {
            // N64, Dreamcast, 3DS: their core's own options, in a file for this game (RaOpt)
            if (core == "mupen64plus_next") l.Add(Make("res", "Resolution", "الدقة", new[] { "2x", "4x", "8x" }, new[] { "2x", "4x", "8x" }, new[] { "2x", "4x", "8x" }));
            if (core is "flycast" or "azahar") l.Add(res);
            if (core is "mupen64plus_next" or "flycast") l.Add(wide);
            if (Flat.Contains(core)) l.Add(Make("aspect", "Aspect ratio", "نسبة العرض", new[] { "4:3", "pixel", "16:9" }, new[] { "4:3", "Square pixel", "16:9" }, new[] { "4:3", "بكسل مربع", "16:9" }));
            if (Flat.Contains(core) || core is "mupen64plus_next" or "mednafen_saturn" or "flycast" or "fbneo")
                l.Add(Make("shader", "Screen look", "شكل الشاشة", new[] { "off", "scanlines", "crt" }, new[] { "Off", "Scanlines", "CRT" }, new[] { "بدون", "سكان لاين", "شاشة CRT" }));
            if (core == "mgba") l.Add(Make("shader", "Screen look", "شكل الشاشة", new[] { "off", "lcd" }, new[] { "Off", "LCD screen" }, new[] { "بدون", "شاشة LCD" }));
            // DS, 3DS: how the two screens sit on the TV, and which one is the main (big / first) one (RaOpt)
            if (core is "melondsds" or "azahar")
            {
                l.Add(Make("screens", "Two screens", "شكل الشاشتين", TwoScreens.Layouts, TwoScreens.LayoutsEn, TwoScreens.LayoutsAr));
                l.Add(Make("mainscreen", "Main screen", "الشاشة الرئيسية", new[] { "top", "bottom" }, TwoScreens.MainEn, TwoScreens.MainAr));
                // DS: a second layout, R3 goes between the two while playing (Azahar has no such list: L3 swaps the main screen)
                if (core == "melondsds")
                {
                    l.Add(Make("screens2", "Second layout (R3)", "الشكل الثاني (R3)", TwoScreens.Layouts, TwoScreens.LayoutsEn, TwoScreens.LayoutsAr));
                    l.Add(Make("mainscreen2", "Its main screen", "الرئيسية في الشكل الثاني", new[] { "top", "bottom" }, TwoScreens.MainEn, TwoScreens.MainAr));
                }
            }
        }
        // a Wii game: what the player's controller is in it (by itself: what the game takes, WiiPads.cs)
        if (emu == "dolphin" && WiiPads.IsWii(game))
        {
            var w = Make("wiipad", "Wii controller", "يد Wii", WiiPads.Kinds, new[] { "GameCube controller", "Classic Controller", "Remote + Nunchuk", "Remote, sideways", "Remote" }, new[] { "يد GameCube", "يد Classic", "ريموت مع Nunchuk", "ريموت بالعرض", "ريموت" });
            w.OptEn[0] = "Automatic"; w.OptAr[0] = "تلقائي"; l.Add(w);
        }
        // while you play (Settings > Playing has them for every game; here one game goes its own way)
        bool win = OperatingSystem.IsWindows();
        if (emu is "retroarch" or "duckstation" or "pcsx2") l.Add(OnOff("resume", "Continue where you left off", "تكمّل من وين وقفت"));
        if (emu == "retroarch" && Light.Contains(core)) { l.Add(OnOff("rewind", "Rewind", "الترجيع")); l.Add(OnOff("runahead", "Less input delay", "تقليل تأخير الأزرار")); }
        if (emu == "retroarch" && (Flat.Contains(core) || core is "mgba" or "fbneo")) l.Add(OnOff("integer", "Sharp pixels", "صورة حادة بالبكسل"));
        if (emu is "retroarch" or "duckstation" or "pcsx2" or "dolphin" && RaSignedIn()) l.Add(OnOff("hardcore", "Hardcore mode", "وضع التحدي (Hardcore)"));
        // the frame counter: ours (any emulator); an old Linux has the emulators' own
        if (win || FpsCounter.Ready || emu is "retroarch" or "duckstation" or "pcsx2" or "dolphin") l.Add(OnOff("fps", "Frame counter", "عدّاد الفريمات"));
        if (TouchSelHas(emu, core)) l.Add(OnOff("touchsel", "Select on the touchpad", "Select على التاتش باد"));
        // the way the menu opens in this game alone, when the one picked in Settings is a press the game needs (Pads.GameMenu)
        l.Add(Make("menubtn", "Menu button", "زر القائمة", MenuWays, new[] { "Home button only", "Both sticks only", "Select + Start only" }, new[] { "زر الهوم بس", "العصاتين بس", "Select وStart بس" }));
        return l;
    }
    // ---- «Select على التاتش باد» (a PlayStation pad's touchpad): the game's Select / "−" on the big touchpad, and Oasis Play's menu on a
    // quick press of the small Select (Create / Share) instead. The emulators that can take the touchpad as a button: Lichii, Cemu,
    // DuckStation, PCSX2, and RetroArch's systems with a Select on Windows (its Linux driver does not see the touchpad's click).
    // RPCS3 has no touchpad button to bind; GameCube, N64 and the Sega systems have no Select.
    static readonly string[] TouchSelCores = { "mesen", "snes9x", "mgba", "azahar", "melondsds" };
    public static bool TouchSelHas(string emu, string core) => emu is "lichii" or "fritchii" or "cemu" or "duckstation" or "pcsx2" || emu == "retroarch" && OperatingSystem.IsWindows() && TouchSelCores.Contains(core);
    /// on by itself (Setup): games whose PlayStation button mods show the touchpad for "−" (TOTK, Super Mario Odyssey) or whose map is
    /// "−" (Breath of the Wild on Wii U)
    public static bool TouchSelDefault(string emu, string rom) =>
        emu is "lichii" or "fritchii" && System.Text.RegularExpressions.Regex.IsMatch(rom, "Tears of the Kingdom|Super Mario Odyssey", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
        || emu == "cemu" && System.Text.RegularExpressions.Regex.IsMatch(rom, "Breath of the Wild|U-King", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    /// this game's choice (its own "on" / "off", else the default)
    public static bool TouchSel(string emu, string core, string rom, string? own) => TouchSelHas(emu, core) && (own is "on" ? true : own is "off" ? false : TouchSelDefault(emu, rom));
    /// «زر القائمة» of one game: home (falls back to L3+R3 on a pad without one), sticks (L3+R3 held), startselect (Select+Start)
    public static readonly string[] MenuWays = { "home", "sticks", "startselect" };
    static GameSetting OnOff(string id, string en, string ar) => Make(id, en, ar, new[] { "on", "off" }, new[] { "On", "Off" }, new[] { "تشغيل", "إطفاء" });
    /// RetroArch's 2D systems (aspect ratio, sharp pixels) and the light ones (rewind and less input delay are cheap there)
    public static readonly string[] Flat = { "mesen", "snes9x", "genesis_plus_gx", "picodrive", "bluemsx", "gearsystem", "stella", "prosystem", "mednafen_pce_fast" }, Light = { "mesen", "snes9x", "genesis_plus_gx", "picodrive", "bluemsx", "mgba", "gearsystem", "stella", "prosystem", "mednafen_pce_fast" };
    /// signed in to RetroAchievements in Settings (hardcore means nothing without it)
    public static bool RaSignedIn()
    {
        try { var j = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(Paths.Root, "Tools", "retroachievements.json"))); return !string.IsNullOrEmpty((string?)j?["user"]) && !string.IsNullOrEmpty((string?)j?["token"]); }
        catch { return false; }
    }

    // ---- RetroArch: this game's own files in config/<core>/ (Windows and Linux), ours start with RaMark
    public const string RaMark = "# Oasis Play: this game's own settings (Game settings)";
    /// config/<core>/<game>.cfg: the settings RetroArch takes for this game over everything else
    public static string RaCfg(Dictionary<string, string> v, bool linux, string nl)
    {
        static string B(string x) => x == "on" ? "true" : "false";
        var l = new List<string>(); string? x;
        if (v.TryGetValue("aspect", out x)) { l.Add($"aspect_ratio_index = \"{x switch { "pixel" => "21", "16:9" => "1", _ => "0" }}\""); l.Add("video_aspect_ratio_auto = \"false\""); }
        if (v.TryGetValue("rewind", out x)) l.Add($"rewind_enable = \"{B(x)}\"");
        if (v.TryGetValue("runahead", out x)) { l.Add($"run_ahead_enabled = \"{B(x)}\""); if (x == "on") { l.Add("run_ahead_frames = \"1\""); l.Add("run_ahead_secondary_instance = \"true\""); } }
        if (v.TryGetValue("integer", out x)) { l.Add($"video_scale_integer = \"{B(x)}\""); l.Add("video_scale_integer_axis = \"1\""); }
        if (v.TryGetValue("hardcore", out x)) l.Add($"cheevos_hardcore_mode_enable = \"{B(x)}\"");
        if (linux && !FpsCounter.Ready && v.TryGetValue("fps", out x)) l.Add($"fps_show = \"{B(x)}\"");   // (else our counter)
        return l.Count == 0 ? "" : RaMark + nl + string.Join(nl, l) + nl;
    }
    /// ours: with our mark, or the aspect ratio alone as it was written until 0.27
    public static bool RaOurs(string text) => text.StartsWith("# Oasis Play:") || System.Text.RegularExpressions.Regex.IsMatch(text, "^aspect_ratio_index = \"\\d+\"\\r?\\nvideo_aspect_ratio_auto = \"false\"\\r?\\n$");
    /// the shader file for this game's screen look
    public static string RaShader(string look) => look switch { "scanlines" => "scanlines/scanline.slangp", "crt" => "crt/crt-lottes-fast.slangp", "lcd" => "handheld/lcd-grid-v2.slangp", _ => "stock.slangp" };
    /// the core's own options this game changes (N64, Dreamcast, 3DS)
    public static Dictionary<string, string> RaOpt(string core, Dictionary<string, string> v, string? root = null)
    {
        var o = new Dictionary<string, string>(); v.TryGetValue("res", out var res); v.TryGetValue("wide", out var wide);
        bool noTex = v.TryGetValue(TexPacks.Key, out var tex) && tex == "off";   // (this game's texture packs off: TexPacks.cs)
        v.TryGetValue("screens", out var sc); v.TryGetValue("mainscreen", out var ms);   // (DS, 3DS; "Setup" = big + small, the top one)
        switch (core)
        {
            case "melondsds":
                if (TwoScreens.Keys.Any(v.ContainsKey))
                {
                    // the core's Next Layout button (R3) goes between the two
                    var n = TwoScreens.Now(core, k => v.GetValueOrDefault(k), TwoScreens.ForAll(root));
                    o["melonds_screen_layout1"] = TwoScreens.Melon(n.l1, n.b1); o["melonds_screen_layout2"] = TwoScreens.Melon(n.l2, n.b2); o["melonds_number_of_screen_layouts"] = "2";
                }
                break;
            case "mupen64plus_next":
                if (res != null) o["mupen64plus-parallel-rdp-upscaling"] = res;
                if (wide != null) o["mupen64plus-aspect"] = wide == "on" ? "16:9 adjusted" : "4:3";
                break;
            case "flycast":
                if (res != null) o["reicast_internal_resolution"] = res switch { "handheld" => "1440x1080", "desktop" => "1920x1440", _ => "2880x2160" };
                if (wide != null) o["reicast_widescreen_hack"] = wide == "on" ? "enabled" : "disabled";
                break;
            case "ppsspp":
                if (noTex) o["ppsspp_texture_replacement"] = "disabled";
                break;
            case "azahar":
                if (noTex) o["citra_custom_textures"] = "disabled";
                if (res != null) o["citra_resolution_factor"] = res switch { "handheld" => "4", "desktop" => "6", _ => "9" };
                if (sc != null) o["citra_layout_option"] = TwoScreens.Azahar(sc);
                if (ms != null) o["citra_swap_screen"] = ms == "bottom" ? "Bottom" : "Top";   // ("Prominent 3DS Screen")
                break;
        }
        return o;
    }
    /// config/<core>/<game>.opt: RetroArch reads it instead of the core's own <core>.opt, so it is that file with this game's changes
    public static void WriteRaOpt(string coreDir, string game, Dictionary<string, string> keys, string nl)
    {
        var f = Path.Combine(coreDir, game + ".opt");
        if (keys.Count == 0) { if (File.Exists(f) && File.ReadAllText(f).StartsWith("# Oasis Play:")) File.Delete(f); return; }
        var core = Path.Combine(coreDir, Path.GetFileName(coreDir) + ".opt"); var t = File.Exists(core) ? File.ReadAllText(core) : "";
        foreach (var (k, val) in keys)
        {
            var line = $"{k} = \"{val}\""; var rx = $"(?m)^{System.Text.RegularExpressions.Regex.Escape(k)} = \"[^\"\\r\\n]*\"";
            t = System.Text.RegularExpressions.Regex.IsMatch(t, rx) ? System.Text.RegularExpressions.Regex.Replace(t, rx, line.Replace("$", "$$")) : t.TrimEnd() + nl + line + nl;
        }
        Directory.CreateDirectory(coreDir); File.WriteAllText(f, RaMark + nl + t.TrimStart());
    }

    // ~/.config/oasis-play/game-settings.json: { "<game>": { "res": "high", "wide": "on" } }; on Windows Tools\game-settings.json
    // (the game browser runs there too, and Launch.ps1 reads the same file)
    static string FilePath => TestStore is { } t ? Path.Combine(t, "game-settings.json") : OperatingSystem.IsWindows() ? Path.Combine(Paths.Root, "Tools", "game-settings.json") : Path.Combine(Paths.Config, "game-settings.json");
    /// a test (OASIS_TEST_STORE=<folder>): a game's settings and cheats changed on its page are kept in that folder, never in the games' drive
    public static string? TestStore => Environment.GetEnvironmentVariable("OASIS_TEST_STORE") is { Length: > 0 } d ? d : null;
    /// two ways to write one game's path are the same game: files from before 0.23 have "ES-DE\..\Games\PS2\x.chd" for "Games\PS2\x.chd"
    /// (and "ES-DE\..\..\Games\x.chd" for a game outside Oasis Play's folder, now its whole path)
    static string Norm(string key)
    {
        bool win = OperatingSystem.IsWindows();
        try { key = Path.GetFullPath(Path.Combine(win ? Paths.Root : Paths.Home, key)); } catch { }   // (a name no path can have: as it is)
        return win ? key.ToLowerInvariant() : key;
    }
    static Dictionary<string, Dictionary<string, string>> ReadAll()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception e) { Ui.Log("game settings: " + e.Message); }
        return new();
    }
    public static void Load(string game, List<GameSetting> list)
    {
        var all = ReadAll(); var key = Norm(game);
        if (!all.TryGetValue(game, out var mine)) mine = all.FirstOrDefault(e => Norm(e.Key) == key).Value;
        if (mine == null) return;
        foreach (var s in list) if (mine.TryGetValue(s.Id, out var v)) s.Value = Math.Max(0, Array.IndexOf(s.Values, v) + 1);
    }
    /// until 0.24 a game's translated or modded version had settings of its own: they become the game's, if it has none
    public static void Adopt(string game, Func<string, bool> version)
    {
        try
        {
            var all = ReadAll(); var old = all.Keys.Where(k => k != game && version(k)).ToList(); if (old.Count == 0) return;
            var key = Norm(game); if (!all.Keys.Any(k => Norm(k) == key)) all[game] = all[old[0]];
            foreach (var k in old) all.Remove(k);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true })); Ui.Log($"game settings: {string.Join(", ", old)} -> {game}");
        }
        catch (Exception e) { Ui.Log("game settings: " + e.Message); }
    }
    /// is this saved name the translated or modded version of that game?
    public static bool IsVersion(string saved, string game)
    {
        static string Bare(string p) { p = Norm(p); return p[..^Path.GetExtension(p).Length]; }
        var s = Bare(saved); var g = Bare(game); return s.Equals(g + " - AR", StringComparison.OrdinalIgnoreCase) || s.Equals(g + " - Mod", StringComparison.OrdinalIgnoreCase);
    }
    /// one setting of this game by its file ("" the player did not pick), the key as the launchers write it
    public static string Own(string rom, string id)
    {
        var key = Path.GetRelativePath(OperatingSystem.IsWindows() ? Paths.Root : Paths.Home, rom); if (OperatingSystem.IsWindows() && (key == ".." || key.StartsWith("..\\"))) key = rom;
        var all = ReadAll(); var k = Norm(key); if (!all.TryGetValue(key, out var mine)) mine = all.FirstOrDefault(e => Norm(e.Key) == k).Value;
        return mine != null && mine.TryGetValue(id, out var v) ? v : "";
    }
    /// the game's texture packs switched off on its page («المودات», TexPacks.cs): kept beside its settings, not one of their rows
    public static bool TexturesOff(string game)
    {
        var all = ReadAll(); var key = Norm(game); if (!all.TryGetValue(game, out var mine)) mine = all.FirstOrDefault(e => Norm(e.Key) == key).Value;
        return mine != null && mine.TryGetValue(TexPacks.Key, out var v) && v == "off";
    }
    public static void SetTextures(string game, bool on)
    {
        var all = ReadAll(); var key = Norm(game); var k = all.Keys.FirstOrDefault(x => Norm(x) == key) ?? game;
        if (!all.TryGetValue(k, out var mine)) all[k] = mine = new();
        if (on) mine.Remove(TexPacks.Key); else mine[TexPacks.Key] = "off";
        if (mine.Count == 0) all.Remove(k);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!); File.WriteAllText(FilePath, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true }));
        Ui.Log($"game settings: texture packs of {game}: {(on ? "on" : "off")}");
    }
    public static void Save(string game, List<GameSetting> list)
    {
        bool noTex = TexturesOff(game);
        var all = ReadAll(); var mine = list.Where(s => s.Value > 0).ToDictionary(s => s.Id, s => s.Saved); if (noTex) mine[TexPacks.Key] = "off";
        var key = Norm(game); foreach (var k in all.Keys.Where(k => Norm(k) == key).ToList()) all.Remove(k);   // (an old way to write the same path goes too)
        if (mine.Count > 0) all[game] = mine;   // all on "Setup" = nothing of its own
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true }));
        Ui.Log($"game settings saved for {game}: " + string.Join(", ", mine.Select(k => k.Key + "=" + k.Value)));
    }
}

public partial class MenuWindow : Window
{
    readonly List<MenuRow> menuRows; List<MenuRow> rows; int sel, menuSel;
    readonly StackPanel list = new(); readonly Border hintBox = new(); readonly ContentControl hintEn = new(), hintAr = new();
    readonly ContentControl titleHost = new(), footHost = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    public string? Chosen;   // the row picked with ✕ (null = closed with ○); "Settings:apply" = the game restarts with its new settings

    // Game Settings: this game's settings, what they were when the page opened, and the extra rows' actions
    public string Game = "", Emu = "", Core = ""; public bool HasStates = true;
    List<GameSetting> settings = new(); int[] old = Array.Empty<int>(); readonly List<string> acts = new();
    bool onSettings, onCheats, onClose; string status = "";
    // Cheats: this game's list (Setup/Cheats.cs), each item's option now, what they were when the page opened; Changed = to be written
    public Setup.CheatList? CheatList; public int[] CheatVals = Array.Empty<int>(); int[] cheatOld = Array.Empty<int>();
    public bool CheatsChanged; public HashSet<int> RaFlips = new();

    static readonly IBrush Bg = Ui.B("#10121A"), Side = Ui.B("#1A1D26"), SelOn = Ui.B("#0070CC"), SelOff = Ui.B("#464A56"), HintBg = Ui.B("#282C38"), Key = Ui.B("#00528F"), Val = Ui.B("#9FD3FF");

    public static MenuWindow Demo()
    {
        var err = Pads.Init();
        var w = new MenuWindow(GameRows(1, true, ""))
        { Game = "ROMs/psx/Test Game.chd", Emu = "duckstation" };   // for now: a PlayStation game, to try the pages
        var game = App.Args.SkipWhile(a => a != "--game").Skip(1).FirstOrDefault(); if (game != null) w.Game = game; var emu = App.Args.SkipWhile(a => a != "--emu").Skip(1).FirstOrDefault(); if (emu != null) w.Emu = emu; var core = App.Args.SkipWhile(a => a != "--core").Skip(1).FirstOrDefault(); if (core != null) w.Core = core; var root = App.Args.SkipWhile(a => a != "--root").Skip(1).FirstOrDefault(); if (root != null) Paths.RootOverride = root;   // e.g. --root ~/test --game ps2/God of War II.chd: a game with pictures, for the looks
        if (err != null) w.Title += " (SDL: " + err + ")";
        Ui.Log("SDL: " + (err ?? "ok") + ", pads: " + string.Join(", ", Pads.List.Select(p => $"{p.Name} {p.Vendor:X4}:{p.Product:X4}")));
        w.EndsForAll = App.Args.Contains("--room");   // (as in a game with friends that ends for everybody)
        if (App.Args.Contains("--settings")) w.Opened += (_, _) => w.OpenSettings();   // straight to Game Settings (for checking the look)
        var press = App.Args.SkipWhile(a => a != "--press").Skip(1).FirstOrDefault();   // e.g. --press down,south,right: test without a controller
        if (press != null) w.Opened += (_, _) => w.Script(press.Split(','));
        return w;
    }

    // same rows, names and hints as the Windows menu (GameLauncher\src\Menu.cs Show)
    static List<MenuRow> GameRows(int slot, bool settingsOn, string settingsHint) => new() {
        new() { Id = "Resume", En = "Resume", Ar = "كمّل اللعب" },
        new() { Id = "Save", En = "Save your spot", Ar = "احفظ مكانك", Hint = $"Saves right where you are (slot {slot})|يحفظ مكانك بالضبط (الخانة {slot})" },
        new() { Id = "Load", En = "Load a saved spot", Ar = "رجّع مكان محفوظ", Hint = "Goes back to the last spot you saved|يرجعك لآخر مكان حفظته" },
        new() { Id = "Slot", En = $"Save Slot: {slot}", Ar = $"خانة الحفظ: {slot}", Hint = "4 separate saves: pick one before Save / Load|4 حفظات منفصلة: اختر الخانة قبل الحفظ أو التحميل" },
        new() { Id = "Rewind", En = "Rewind: hold ✕", Ar = "ترجيع: اضغط مطوّل ✕", Hint = "Hold ✕ to go back in time, let go to play|اضغط ✕ مطوّل ترجع اللعبة لورا، وفكّه تكمل" },
        new() { Id = "Fast", En = "Frame Unlock on/off", Ar = "فك الفريمات", Hint = "Speeds the game up; choose again to stop|يسرّع اللعبة، واختاره مرة ثانية يوقف" },
        new() { Id = "Shot", En = "Screenshot", Ar = "صورة الشاشة" },
        new() { Id = "Cheats", En = "Cheats (0)", Ar = "أكواد الغش (0)", On = false, Hint = NotHere },
        new() { Id = "Settings", En = "Game Settings", Ar = "إعدادات اللعبة", On = settingsOn, Hint = settingsOn ? "Settings for this game only (picture, rewind, frame counter...)|إعدادات لهاللعبة بس (الصورة، الترجيع، عدّاد الفريمات...)" : settingsHint != "" ? settingsHint : NotHere },
        new() { Id = "Fps", En = "Frame counter on/off", Ar = "عدّاد الفريمات" },
        new() { Id = "Mute", En = "Mute on/off", Ar = "كتم الصوت" },
        new() { Id = "Restart", En = "Restart Game", Ar = "إعادة اللعبة", Hint = "Starts the game from the beginning (unsaved progress is lost)|يبدأ اللعبة من أولها (اللي ما حفظته يروح)" },
        new() { Id = "Close", En = "Close Game", Ar = "إغلاق اللعبة", Hint = "Back to the game list|ترجع لقائمة الألعاب" } };
    const string NotHere = "Not available in this emulator|غير متوفر في هالمحاكي";

    /// the menu over a running game; act: things done while it stays open (Save, Slot)
    public static MenuWindow ForGame(string emu, string core, string game, int slot, Action<string> act, Func<string, string?> notHere, Setup.CheatList? cheats = null, int[]? cheatVals = null, string cheatHint = "", bool switchPlayer = false, DateTime? deadline = null, string manual = "")
    {
        bool has = GameSetting.For(emu, core, game).Count > 0;
        var rows = GameRows(slot, has, "No picture settings for this system|ما فيه إعدادات صورة لهالجهاز");
        // accounts (Settings > Players): "Switch Player" before "Close Game", and a child's time left on "Resume" (like Windows)
        if (switchPlayer) rows.Insert(rows.Count - 1, new() { Id = "Player", En = "Switch Player", Ar = "غيّر اللاعب", Hint = "Closes the game and asks who plays|يقفل اللعبة ويسألك مين يلعب" });
        if (deadline != null) { int m = (int)Math.Max(0, Math.Ceiling((deadline.Value - DateTime.Now).TotalMinutes)); rows[0].Hint = $"{Players.Minutes(m, true)} of play time left|باقي لك {Players.Minutes(m, false)} من وقت اللعب"; }
        // the game's manual (Manual.cs): "Game Manual" after Game Settings, only when there is one (like Windows)
        if (manual != "") rows.Insert(rows.FindIndex(r => r.Id == "Settings") + 1, new() { Id = "Manual", En = "Game Manual", Ar = "دليل اللعبة", Hint = "The game's booklet, page by page|كتيّب اللعبة، صفحة صفحة" });
        // a game of several discs (as Watch.ps1 / Launch.ps1 tell them)
        // RetroArch only has a next disc in a .m3u playlist: one disc's own file would make the row do nothing
        if (System.Text.RegularExpressions.Regex.IsMatch(game, emu == "retroarch" ? @"\.m3u$" : @"\.m3u$|\(Disc \d", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            rows.Insert(rows.FindIndex(r => r.Id == "Fast") + 1, new() { Id = "Disc", En = "Swap Disc", Ar = "تبديل القرص", Hint = emu switch
            {
                "duckstation" => "The emulator's menu opens: pick Change Disc, then the next disc|تطلع لك قائمة المحاكي: اختر Change Disc ثم القرص الثاني",
                "pcsx2" => "The emulator's menu opens: pick Emulation, Change Disc, then the next disc|تطلع لك قائمة المحاكي: اختر Emulation ثم Change Disc ثم القرص الثاني",
                _ => "Goes to the next disc: use it when the game asks for it|ينقلك للقرص اللي بعده: استخدمه لما اللعبة تطلبه",
            } });
        var cr = rows.First(r => r.Id == "Cheats");
        if (cheats != null && cheats.items.Count > 0)
        {
            cr.On = true; cr.En = $"Cheats ({cheats.items.Count})"; cr.Ar = $"أكواد الغش ({cheats.items.Count})";
            cr.Hint = cheats.mode == "live" ? "Turn cheats on/off, works straight away|شغّل وطفّ أكواد الغش، تشتغل على طول"
                    : cheats.mode == "state" ? "Choose cheats, the game reloads at the same spot|اختر أكواد الغش، واللعبة تعيد التحميل من نفس مكانك"
                    : "Choose cheats, they work after the game restarts|اختر أكواد الغش، تشتغل بعد ما تعيد تشغيل اللعبة";
        }
        else if (cheatHint != "") cr.Hint = cheatHint;
        foreach (var r in rows) { var why = notHere(r.Id); if (why != null) { r.On = false; r.Hint = why; } }   // greyed out, the hint says why (like Windows)
        return new MenuWindow(rows) { Wireless = emu is "lichii" or "retroarch" or "azahar" or "xemu" or "vita3k" && !StepRoom.Is(core) && core is not (Ps2Room.CoreFile or "gpsp") && notHere("Settings") != null, Game = game, Emu = emu, Core = core, Act = act, slot = slot, CheatList = cheats, CheatVals = cheatVals ?? Array.Empty<int>(), ManualDir = manual, HasStates = notHere("Save") == null };
    }
    public Action<string>? Act; int slot = 1;

    /// a Switch game with a friend (SwitchPlay.cs): it goes on under the menu, and the players find each other inside the game
    /// played with friends in step: closing it here stops it for all of them
    public bool EndsForAll;
    public bool Wireless;
    public MenuWindow(List<MenuRow> rows)
    {
        this.rows = menuRows = rows; Displays.Aim(this);   // (more than one screen: over the game)
        Title = "Oasis Play"; Background = Bg; FontFamily = Ui.Font; SystemDecorations = SystemDecorations.None;
        WindowState = WindowState.FullScreen; Topmost = true; CanResize = false;
        var pad = Pads.LeaderPad(); Prompts.Set = Pads.PromptSet(pad);

        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("0.42*,*") };
        root.Children.Add(Shortcuts(pad));
        var main = new DockPanel { Margin = new Thickness(40, 30, 40, 30) }; Grid.SetColumn(main, 1); root.Children.Add(main);

        DockPanel.SetDock(titleHost, Dock.Top); main.Children.Add(titleHost);
        var line = new Border { Height = 2, Background = Ui.B("#46FFFFFF"), Margin = new Thickness(0, 8, 0, 14) }; DockPanel.SetDock(line, Dock.Top); main.Children.Add(line);
        footHost.Margin = new Thickness(0, 14, 0, 0); DockPanel.SetDock(footHost, Dock.Bottom); main.Children.Add(footHost);
        hintBox.Background = HintBg; hintBox.CornerRadius = new CornerRadius(14); hintBox.Padding = new Thickness(16, 10); hintBox.Margin = new Thickness(0, 10, 0, 0);
        var hs = new StackPanel(); hintAr.HorizontalAlignment = HorizontalAlignment.Right;
        hs.Children.Add(hintEn); hs.Children.Add(hintAr); hintBox.Child = hs; DockPanel.SetDock(hintBox, Dock.Bottom); main.Children.Add(hintBox);
        // small screens: the rows scroll (the selected one stays in view) instead of running under the bottom line
        main.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden });
        Content = root; InitLook(root);   // the look the person picked (MenuLooks.cs)
        Header("Menu", "القائمة", "✕ Select      ○ Back", "✕ اختيار      ○ رجوع");
        Draw();

        // a player with no controller (Ctrl+Shift+M, MenuKeyboard.cs): the menu must have the keyboard, not the paused game behind it;
        // asked once more a moment after it shows (a desktop may keep the focus on the game's window at first)
        Ds.KeysFollow(this);
        timer.Tick += (_, _) => Tick(); Opened += (_, _) => { Pads.Poll(); timer.Start(); ComeIn(); Shot.After(this); Activate(); Focus(); DispatcherTimer.RunOnce(() => { if (IsVisible && !IsActive) { Ui.Log("menu: not in front yet, asked again"); Activate(); Focus(); } }, TimeSpan.FromMilliseconds(300)); };
        Closed += (_, _) => { timer.Stop(); Ui.Log("closed, chosen=" + (Chosen ?? "none")); };
        // the keys on the way in (Tunnel): a part of the menu (its rows' scroller) never takes the arrows, Enter or Esc first
        AddHandler(KeyDownEvent, (object? _, Avalonia.Input.KeyEventArgs e) =>
        {
            var k = e.Key;
            if (k is Avalonia.Input.Key.Up or Avalonia.Input.Key.Down or Avalonia.Input.Key.Left or Avalonia.Input.Key.Right or Avalonia.Input.Key.Enter or Avalonia.Input.Key.Escape) e.Handled = true;
            if (LookOn && k is Avalonia.Input.Key.Up or Avalonia.Input.Key.Down or Avalonia.Input.Key.Left or Avalonia.Input.Key.Right && LookPad(k switch { Avalonia.Input.Key.Up => Pads.Up, Avalonia.Input.Key.Down => Pads.Down, Avalonia.Input.Key.Left => Pads.Left, _ => Pads.Right })) return;
            if (manualView != null) { ManualPress(k switch { Avalonia.Input.Key.Escape => Pads.East, Avalonia.Input.Key.Left => Pads.Left, Avalonia.Input.Key.Right => Pads.Right, Avalonia.Input.Key.Up => Pads.Up, Avalonia.Input.Key.Down => Pads.Down, Avalonia.Input.Key.Enter => Pads.South, _ => -1 }); return; }
            if (k is Avalonia.Input.Key.Q or Avalonia.Input.Key.E && LookOn && Idx("Slot") >= 0) { e.Handled = true; LookPad(k == Avalonia.Input.Key.E ? Pads.R1 : Pads.L1); return; }   // (the keys the bar names for L1 / R1)
            if (k == Avalonia.Input.Key.Escape) Back(); else if (k == Avalonia.Input.Key.Down) Move(1); else if (k == Avalonia.Input.Key.Up) Move(-1);
            else if (k == Avalonia.Input.Key.Left) Press(Pads.Left); else if (k == Avalonia.Input.Key.Right) Press(Pads.Right); else if (k == Avalonia.Input.Key.Enter) Press(Pads.South);
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        // the wheel: up and down as the arrows do, the manual's pages too (a page made bigger scrolls by itself)
        AddHandler(PointerWheelChangedEvent, (object? _, Avalonia.Input.PointerWheelEventArgs e) =>
        {
            if (manualView != null && zoomed) return;
            e.Handled = true; wheel -= e.Delta.Y; while (Math.Abs(wheel) >= 1) { int by = Math.Sign(wheel); wheel -= by; if (manualView == null && (by > 0 ? LookOn ? nav.Count > 0 && nav[^1].Contains(sel) : sel == rows.Count - 1 : sel == 0)) continue;   /* (it stops at the ends, it does not go round) */ MouseMoved.SendKey(this, by > 0 ? Avalonia.Input.Key.Down : Avalonia.Input.Key.Up); }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Shot.Away(this); // (offscreen hook)
    }

    double wheel;   // (a touchpad's small steps, added up)
    /// the menu comes in as the games screen's own cards do (LibraryMotion.cs): from a little smaller, fading in over Ds.MsUi. Presses count
    /// meanwhile, and a press draws the menu anew: whatever is in the window now is what moves
    void ComeIn()
    {
        if (!Library.LibraryView.Motion || App.Args.Contains("--shot")) return;
        var start = TimeSpan.MinValue;
        void Set(double k)
        {
            if (Content is not Control c) return;
            c.Opacity = k; c.RenderTransformOrigin = RelativePoint.Center; c.RenderTransform = k >= 1 ? null : new ScaleTransform(0.96 + 0.04 * k, 0.96 + 0.04 * k);
        }
        void Frame(TimeSpan t)
        {
            if (!IsVisible) return;
            if (start == TimeSpan.MinValue) start = t;
            double k = (t - start).TotalMilliseconds / Ds.MsUi; Set(Ds.Ease(k)); if (k < 1) RequestAnimationFrame(Frame);
        }
        Set(0); RequestAnimationFrame(Frame);
    }

    void Header(string en, string ar, string footEn, string footAr)
    {
        const double BH = 52; var badges = BattBadge.Row(BH); int nb = badges.Children.Count; var fit = new Viewbox { StretchDirection = StretchDirection.DownOnly, Stretch = Stretch.Uniform, Child = badges, Margin = new Thickness(130, 0) };   // (clear of the words at both sides)
        var title = Bi(en, ar, 34, true); title.VerticalAlignment = VerticalAlignment.Center;   // with batteries the title band is taller: the badges big, clear of the line under them (as on Windows)
        titleHost.Content = new Grid { MinHeight = nb > 0 ? BH * BattBadge.Ring + 26 : 0, Children = { title, fit } };
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        foot.Children.Add(Prompts.Bar(footEn, 20, Ui.B("#C8FFFFFF"), false));
        if (!Lang.En) { var fa = Prompts.Bar(footAr, 20, Ui.B("#C8FFFFFF"), true); fa.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(fa, 1); foot.Children.Add(fa); }   // English: the English half only
        footHost.Content = foot;
    }

    void Tick()
    {
        int b = Pads.Poll(); LookStick(); if (b < 0) return; Ds.SetKeyMode(false); int btn = b % 100; Ui.Log($"pad {b / 100} button {btn}");
        if (manualView != null) { ManualPress(btn); return; }
        if (LookOn && LookPad(btn)) return;
        if (btn == Pads.Up) Move(-1); else if (btn == Pads.Down) Move(1);
        else if (btn is Pads.East or Pads.Touchpad or Pads.Back or Pads.Misc1 or Pads.Guide) Back();
        else Press(btn);
    }
    public void Script(string[] steps)
    {
        var names = new Dictionary<string, int> { ["up"] = Pads.Up, ["down"] = Pads.Down, ["left"] = Pads.Left, ["right"] = Pads.Right, ["south"] = Pads.South, ["east"] = Pads.East, ["l1"] = Pads.L1, ["r1"] = Pads.R1, ["start"] = Pads.Start };
        int i = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        t.Tick += (_, _) =>
        {
            if (i >= steps.Length || !IsVisible) { t.Stop(); return; }
            var s = steps[i++]; Ui.Log($"press {s}");
            if (s.StartsWith("shot:")) { Shot.Save(this, s[5..]); return; }
            int b = names[s]; if (manualView != null) ManualPress(b); else if (LookOn && LookPad(b)) { } else if (b == Pads.Up) Move(-1); else if (b == Pads.Down) Move(1); else if (b == Pads.East) Back(); else Press(b);
            Ui.Log($"  page={(manualView != null ? $"manual {pageAt + 1}/{pages.Count}{(zoomed ? " zoomed" : "")}" : onSettings ? "settings" : onClose ? "close" : "menu")} row={rows[sel].En} {rows[sel].ValEn} status={status}");
        };
        t.Start();
    }
    void Move(int d) { sel = (sel + rows.Count + d) % rows.Count; status = ""; Draw(); }
    void Back()
    {
        if (onSettings) { Undo(); ShowMenu(); }
        else if (onCheats)
        {
            if (CheatList!.mode == "live") { CommitLive(); if (CheatsChanged) { Chosen = "Cheats:live"; Close(); return; } }
            else Array.Copy(cheatOld, CheatVals, CheatVals.Length);
            ShowMenu();
        }
        else if (onClose) ShowMenu();
        else Close();
    }

    // ✕ (South), or ◀ ▶ on a setting
    void Press(int btn)
    {
        bool left = btn == Pads.Left, right = btn == Pads.Right;
        if (onCheats) { CheatPress(btn); return; }
        if (onClose) { if (btn == Pads.South) { Chosen = rows[sel].Id; Close(); } return; }
        if (!onSettings)
        {
            if (btn != Pads.South || !rows[sel].On) return;
            if (rows[sel].Id == "Settings") { OpenSettings(); return; }
            if (rows[sel].Id == "Cheats") { OpenCheats(); return; }
            if (rows[sel].Id == "Manual") { OpenManual(); return; }
            if (rows[sel].Id == "Slot")   // cycle 1..4, the menu stays
            {
                Act?.Invoke("Slot"); slot = slot % 4 + 1;
                rows[sel].En = $"Save Slot: {slot}"; rows[sel].Ar = $"خانة الحفظ: {slot}";
                rows[1].Hint = $"Saves right where you are (slot {slot})|يحفظ مكانك بالضبط (الخانة {slot})"; Draw(); return;
            }
            if (rows[sel].Id == "Save")   // saved, the message for a moment, then back to the game
            {
                Act?.Invoke("Save"); status = $"Saved to slot {slot}|انحفظت في الخانة {slot}"; Draw();
                Chosen = "Save"; DispatcherTimer.RunOnce(Close, TimeSpan.FromMilliseconds(700)); return;
            }
            if (rows[sel].Id is "Close" or "Player" && (EndsForAll || !KeepsSpot()) || rows[sel].Id == "Restart") { OpenClose(rows[sel].Id); return; }   // (Restart: from the beginning, so it always asks)
            Chosen = rows[sel].Id; Close(); return;
        }
        if (btn != Pads.South && !left && !right) return;
        int first = settings.Count;
        if (sel < first)
        {
            var s = settings[sel]; int n = s.OptEn.Length;
            s.Value = left ? (s.Value + n - 1) % n : (s.Value + 1) % n;
            status = ""; Vals(); Draw(); return;
        }
        if (left || right) return;
        switch (acts[sel - first])
        {
            case "back": Undo(); ShowMenu(); return;
            case "setup": foreach (var s in settings) s.Value = 0; Vals(); status = "Now choose Save to keep it|الحين اختر احفظ عشان يثبت"; Draw(); return;
        }
        if (!Changed()) { status = "Nothing changed|ما غيّرت شي"; Draw(); return; }
        GameSetting.Save(Game, settings);
        if (acts[sel - first] == "later") { status = "Saved: works next time you start the game|انحفظت: تشتغل المرة الجاية"; old = settings.Select(s => s.Value).ToArray(); Draw(); DispatcherTimer.RunOnce(ShowMenu, TimeSpan.FromMilliseconds(1200)); return; }
        Chosen = "Settings:" + acts[sel - first]; Close();   // apply / restart: the launcher restarts the game with them
    }

    // ---------- "Close the game?" ----------
    /// the next start goes on from here by itself: RetroArch only (not with "Continue where you left off" off, or hardcore). DuckStation's
    /// spot is not taken up again on Linux; the others keep none
    bool KeepsSpot()
    {
        if (Emu is not ("retroarch" or "duckstation" or "pcsx2") || !HasStates) return false;   // (the same three as Windows; not a game with a friend or joined consoles: no spot is kept there)
        var l = GameSetting.For(Emu, Core); GameSetting.Load(Game, l);
        bool On(string id, bool def) => l.FirstOrDefault(s => s.Id == id)?.Saved is { Length: > 0 } v ? v == "on" : Paths.Play(id, def);
        return On("resume", true) && !On("hardcore", false);
    }
    /// closing (or another player) where the spot is not kept: asked first, "Keep playing" chosen (same rows and words as the Windows menu's)
    void OpenClose(string id)
    {
        menuSel = sel; onClose = true; status = ""; bool states = menuRows.Any(r => r.Id == "Save" && r.On);
        var why = states ? "What you haven't saved is lost. ○ goes back to the menu to save first|اللي ما حفظته يروح. ارجع بزر ○ للقائمة واحفظ أول"
                         : "What you haven't saved is lost. Save inside the game first|اللي ما حفظته يروح. احفظ من داخل اللعبة أول";
        if (EndsForAll) why = "The game stops for everyone playing with you. Save inside the game first|توقف اللعبة عند كل اللي يلعبون معك. احفظ من داخل اللعبة أول";
        rows = new() { new() { Id = "Resume", En = "Keep playing", Ar = "كمّل اللعب", Hint = why },
                       id == "Restart" ? new() { Id = id, En = "Restart the game", Ar = "ابدأ اللعبة من جديد", Hint = why } : id == "Player" ? new() { Id = id, En = "Switch player", Ar = "بدّل اللاعب", Hint = why } : new() { Id = id, En = "Close the game", Ar = "اقفل اللعبة", Hint = why } };
        sel = 0; Header(CloseEn, CloseAr, "✕ Select      ○ Back", "✕ اختيار      ○ رجوع"); Draw();
    }
    const string CloseEn = "Did you save?", CloseAr = "حفظت لعبتك؟";

    // ---------- Game Settings page ----------
    public void OpenSettings()
    {
        settings = GameSetting.For(Emu, Core, Game); GameSetting.Load(Game, settings); old = settings.Select(s => s.Value).ToArray();
        if (settings.Count == 0) { status = "No picture settings for this system|ما فيه إعدادات صورة لهالجهاز"; Draw(); return; }
        menuSel = Math.Max(0, menuRows.FindIndex(r => r.Id == "Settings")); onSettings = true;   // back from it = the "Game Settings" row, like Windows
        acts.Clear();
        var r = settings.Select(s => new MenuRow { Id = s.Id, En = s.En, Ar = s.Ar, Hint = "✕ changes it: " + string.Join(" / ", s.OptEn) + "|✕ يغيّره: " + string.Join(" / ", s.OptAr) }).ToList();
        r.Add(new MenuRow { En = "All to default", Ar = "رجّعها مثل الإعدادات", Hint = "Everything back to what you picked in Settings|كل شي يرجع لاختيارك في الإعدادات" }); acts.Add("setup");
        if (HasStates) { r.Add(new MenuRow { En = "Save for this game & apply", Ar = "احفظ لهاللعبة وطبّق", Hint = "The game restarts with them and puts you back at the same spot|اللعبة تعيد التشغيل فيها وترجعك لنفس مكانك" }); acts.Add("apply"); }
        else
        {
            r.Add(new MenuRow { En = "Save & restart now", Ar = "احفظ وأعد التشغيل الحين", Hint = "Save inside the game first! Unsaved progress is lost|احفظ من داخل اللعبة أول! اللي ما حفظته يروح" }); acts.Add("restart");
            r.Add(new MenuRow { En = "Save for next time", Ar = "احفظ للمرة الجاية", Hint = "Keeps playing now; they work next time you start the game|تكمل لعبك الحين، وتشتغل المرة الجاية" }); acts.Add("later");
        }
        r.Add(new MenuRow { En = "Back (no changes)", Ar = "رجوع (بدون تغيير)" }); acts.Add("back");
        rows = r; sel = 0; status = ""; Vals();
        Header("Game Settings", "إعدادات اللعبة", "✕ Change      ○ Back", "✕ تغيير      ○ رجوع");
        Draw();
    }
    void Vals() { for (int i = 0; i < settings.Count; i++) { rows[i].ValEn = settings[i].OptEn[settings[i].Value]; rows[i].ValAr = settings[i].OptAr[settings[i].Value]; } }
    bool Changed() => settings.Where((s, i) => s.Value != old[i]).Any();
    void Undo() { for (int i = 0; i < settings.Count; i++) settings[i].Value = old[i]; }
    // ---------- Cheats page (same rows and words as the Windows menu's) ----------
    public void OpenCheats()
    {
        if (CheatList == null) return;
        menuSel = Math.Max(0, menuRows.FindIndex(r => r.Id == "Cheats")); onCheats = true; acts.Clear(); cheatOld = (int[])CheatVals.Clone();
        var r = CheatList.items.Select(c => new MenuRow { En = c.en, Ar = c.ar }).ToList();
        switch (CheatList.mode)
        {
            case "live": r.Add(new MenuRow { En = "Done", Ar = "تم", Hint = "Back to the game with these cheats|رجوع للعبة بأكواد الغش هذي" }); acts.Add("done"); break;
            case "state": r.Add(new MenuRow { En = "Apply (keeps your spot)", Ar = "طبّق (يرجعك لنفس مكانك)", Hint = "Saves your spot, restarts the game with the cheats, and puts you back|يحفظ مكانك، يعيد تشغيل اللعبة بأكواد الغش، ويرجعك لنفس المكان" }); acts.Add("apply"); break;
            default:
                r.Add(new MenuRow { En = "Apply & restart now", Ar = "طبّق وأعد التشغيل الحين", Hint = "Save inside the game first! Unsaved progress is lost|احفظ من داخل اللعبة أول! اللي ما حفظته يروح" }); acts.Add("restart");
                r.Add(new MenuRow { En = "Apply next time I play", Ar = "طبّق المرة الجاية", Hint = "Keeps playing now; the cheats work next time you start the game|تكمل لعبك الحين، وأكواد الغش تشتغل المرة الجاية" }); acts.Add("later"); break;
        }
        r.Add(new MenuRow { En = "Back (no changes)", Ar = "رجوع (بدون تغيير)" }); acts.Add("back");
        rows = r; sel = 0; status = ""; CheatRowVals();
        Header("Cheats", "أكواد الغش", "✕ Change      ○ Back", "✕ تغيير      ○ رجوع");
        Draw();
    }
    void CheatRowVals()
    {
        for (int i = 0; i < CheatList!.items.Count; i++)
        {
            var c = CheatList.items[i]; rows[i].ValEn = c.opts[CheatVals[i]].en; rows[i].ValAr = c.opts[CheatVals[i]].ar;
            rows[i].Hint = c.opts.Count > 2 ? "✕ changes the level: " + string.Join(" / ", c.opts.Select(o => o.en)) + "|✕ يغيّر المستوى: " + string.Join(" / ", c.opts.Select(o => o.ar)) : "";
        }
    }
    bool CheatChanged() => CheatVals.Where((v, i) => v != cheatOld[i]).Any();
    /// RetroArch: which cheats to flip while the game runs (its cheat numbers)
    void CommitLive()
    {
        for (int i = 0; i < CheatVals.Length; i++)
        {
            if (cheatOld[i] == CheatVals[i]) continue;
            foreach (var s in CheatList!.items[i].opts[cheatOld[i]].codes.Concat(CheatList.items[i].opts[CheatVals[i]].codes)) if (int.TryParse(s, out var k) && !RaFlips.Remove(k)) RaFlips.Add(k);
            CheatsChanged = true;
        }
        cheatOld = (int[])CheatVals.Clone();
    }
    void CheatPress(int btn)
    {
        bool left = btn == Pads.Left, right = btn == Pads.Right; if (btn != Pads.South && !left && !right) return;
        int first = CheatList!.items.Count;
        if (sel < first) { int n = CheatList.items[sel].opts.Count; CheatVals[sel] = left ? (CheatVals[sel] + n - 1) % n : (CheatVals[sel] + 1) % n; status = ""; CheatRowVals(); Draw(); return; }
        if (left || right) return;
        var a = acts[sel - first];
        if (a == "back") { Array.Copy(cheatOld, CheatVals, CheatVals.Length); ShowMenu(); return; }
        if (CheatList.mode == "live") { CommitLive(); if (CheatsChanged) { Chosen = "Cheats:live"; Close(); } else ShowMenu(); return; }
        if (!CheatChanged()) { status = "Nothing changed|ما غيّرت شي"; Draw(); return; }
        CheatsChanged = true;
        if (a == "later") { status = "Saved: works next time you start the game|انحفظت: تشتغل المرة الجاية"; cheatOld = (int[])CheatVals.Clone(); Draw(); DispatcherTimer.RunOnce(ShowMenu, TimeSpan.FromMilliseconds(1200)); return; }
        Chosen = "Cheats:" + a; Close();   // apply / restart: the launcher writes them and starts the game again
    }

    // ---------- the game's manual: its pages over the whole screen (like Windows Menu.cs ManualPage) ----------
    public string ManualDir = "";
    Grid? manualView; object? menuContent; Image? page; ScrollViewer? pageScroll; Panel? manualFoot; TextBlock? pageNum;
    List<string> pages = new(); int pageAt; bool zoomed; Bitmap? pageBmp;
    void OpenManual()
    {
        var why = Manual.Why(ManualDir); if (why != "") { status = why; Draw(); return; }
        pages = Manual.List(ManualDir); pageAt = 0; zoomed = false; Ui.Log($"menu: manual ({pages.Count} pages)");
        page = new Image { Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
        pageScroll = new ScrollViewer { Content = page, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        manualFoot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), Background = Ui.B("#121216"), Height = 60 };
        pageNum = new TextBlock { FontSize = 26, Foreground = Ui.B("#DCFFFFFF"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; Grid.SetColumn(pageNum, 1);
        manualView = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Background = Ui.B("#121216") };
        manualView.Children.Add(pageScroll); Grid.SetRow(manualFoot, 1); manualView.Children.Add(manualFoot);
        page.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand); page.PointerPressed += (_, e) => { if (!e.GetCurrentPoint(page).Properties.IsLeftButtonPressed) return; e.Handled = true; ManualPress(Pads.South); };   // (a click: bigger, or whole again)
        menuContent = Content; Content = manualView; ShowPage();
    }
    void ShowPage()
    {
        if (manualView == null || page == null || pageScroll == null || manualFoot == null || pageNum == null) return;
        try { var old = pageBmp; pageBmp = new Bitmap(pages[pageAt]); page.Source = pageBmp; old?.Dispose(); } catch { }
        double vw = Bounds.Width > 0 ? Bounds.Width : 1920, vh = (Bounds.Height > 0 ? Bounds.Height : 1080) - 60;
        if (zoomed) { page.Width = vw * 0.96; page.Height = double.NaN; } else { page.Width = double.NaN; page.Height = vh; }
        pageScroll.Offset = new Vector(0, 0);
        pageNum.Text = $"{pageAt + 1} / {pages.Count}";
        manualFoot.Children.Clear(); manualFoot.Children.Add(pageNum);
        var f = Prompts.Bar(Lang.En ? "◀ ▶ Page     ✕ " + (zoomed ? "Whole page" : "Zoom in") + "     ○ Back" : "◀ ▶ صفحة     ✕ " + (zoomed ? "الصفحة كاملة" : "تكبير") + "     ○ رجوع", 24, Ui.B("#DCFFFFFF"), !Lang.En);
        f.Margin = new Thickness(30, 0); if (!Lang.En) { Grid.SetColumn(f, 2); f.HorizontalAlignment = HorizontalAlignment.Right; }
        manualFoot.Children.Add(f);
    }
    void ManualPress(int btn)
    {
        if (btn is Pads.East or Pads.Back or Pads.Touchpad or Pads.Misc1 or Pads.Guide) { Content = menuContent; manualView = null; page = null; pageBmp?.Dispose(); pageBmp = null; Draw(); return; }
        if (btn is Pads.Left or Pads.L1) { if (pageAt > 0) { pageAt--; ShowPage(); } }
        else if (btn is Pads.Right or Pads.R1)
        {
            if (pageAt >= pages.Count - 1) { var more = Manual.List(ManualDir); if (more.Count > pages.Count) pages = more; }   // (still being made when it opened)
            if (pageAt < pages.Count - 1) { pageAt++; ShowPage(); }
        }
        else if (btn == Pads.South) { zoomed = !zoomed; ShowPage(); }
        else if (btn is Pads.Up or Pads.Down && pageScroll != null)
        {
            if (!zoomed) { ManualPress(btn == Pads.Up ? Pads.Left : Pads.Right); return; }
            double step = pageScroll.Viewport.Height * 0.3, max = Math.Max(0, pageScroll.Extent.Height - pageScroll.Viewport.Height);
            pageScroll.Offset = new Vector(0, Math.Clamp(pageScroll.Offset.Y + (btn == Pads.Up ? -step : step), 0, max));
        }
    }

    void ShowMenu()
    {
        onSettings = false; onCheats = false; onClose = false; rows = menuRows; sel = menuSel; status = "";
        Header("Menu", "القائمة", "✕ Select      ○ Back", "✕ اختيار      ○ رجوع");
        Draw();
    }

    void Draw()
    {
        if (LookOn) { DrawLook(); return; }
        if (look != "list" && manualView == null) { DrawPage(); return; }   // Cheats, Game Settings, the wheel's whole list: in the look's style
        if (classicRoot != null && manualView == null && Content != classicRoot) Content = classicRoot;   // back from a look to Game Settings / Cheats
        list.Children.Clear();
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; var fg = r.On ? Brushes.White : Ui.B("#6EFFFFFF");
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
            var en = Half(r.En, r.ValEn, fg, false); g.Children.Add(en);
            if (Lang.En) Grid.SetColumnSpan(en, 2);   // English only: the whole row
            else { var ar = Half(r.Ar, r.ValAr, fg, true); Grid.SetColumn(ar, 1); g.Children.Add(ar); }
            list.Children.Add(new Border { Child = g, Padding = new Thickness(18, 8), Margin = new Thickness(0, 2), CornerRadius = new CornerRadius(14), Background = i == sel ? (r.On ? SelOn : SelOff) : Brushes.Transparent });
        }
        var cur = list.Children[sel]; Dispatcher.UIThread.Post(() => cur.BringIntoView());
        var text = status != "" ? status : rows[sel].Hint;
        var h = text.Split('|'); hintBox.IsVisible = text != "";
        hintEn.Content = Prompts.Rich(h[0], 19, Brushes.LightSkyBlue, false); hintAr.Content = Prompts.Rich(h.Length > 1 && !Lang.En ? h[1] : "", 19, Brushes.LightSkyBlue, true);   // ✕ ○ as button pictures here too
    }
    // one language's half of a row: the name, and a setting's choice as ◀ value ▶ at the inner side
    static Control Half(string label, string val, IBrush fg, bool rtl)
    {
        var d = new DockPanel { FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Margin = rtl ? new Thickness(12, 0, 0, 0) : new Thickness(0, 0, 12, 0) };
        if (val != "")
        {
            var v = new TextBlock { Text = "◀ " + val + " ▶", FontSize = 22, Foreground = Val, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };   // ◀ ▶ = the pad's left / right, on both sides
            DockPanel.SetDock(v, Dock.Right); d.Children.Add(v);
        }
        d.Children.Add(Prompts.Rich(label, 26, fg, rtl));
        return d;
    }

    static Grid Bi(string en, string ar, double size, bool bold)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        g.Children.Add(new TextBlock { Text = en, FontSize = size, FontWeight = bold ? FontWeight.Medium : FontWeight.Normal, Foreground = Brushes.White });
        if (Lang.En) return g;   // English only
        var a = new TextBlock { Text = ar, FontSize = size, FontWeight = bold ? FontWeight.Medium : FontWeight.Normal, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right, FlowDirection = FlowDirection.RightToLeft };
        Grid.SetColumn(a, 1); g.Children.Add(a); return g;
    }

    // the controller shortcuts for player 1's pad: how it opens this menu, then Select combos
    public static bool SelectMenu;   // this game has Select on the touchpad: a quick press of Select is the menu (Launcher)
    static List<(string icons, string en, string ar)> ShortcutList(Pad? pad)
    {
        string mode = Pads.MenuMode(pad); if (mode == "touch" && SelectMenu && pad is { HasTouchpad: true }) mode = "select";
        return new List<(string icons, string en, string ar)> {
            mode == "home" ? ("home", "Menu", "القائمة") : mode == "startselect" ? ("select+options", "Menu", "القائمة") : mode == "share" ? ("share", "Menu", "القائمة") : mode == "sticks" ? ("l3+r3", "Menu", "القائمة") : mode == "select" ? ("select", "Menu (quick press)", "القائمة (ضغطة سريعة)") : ("touchpad", "Menu", "القائمة"),
            ("select+r1", "Save", "احفظ مكانك"), ("select+l1", "Load", "رجّع مكان محفوظ"), ("select+r2", "Unlock (hold)", "فك الفريمات") }
            .Concat(Pads.CloseCombo ? new[] { ("select+options", "Close (hold)", "اقفل اللعبة (اضغط مطوّل)") } : Array.Empty<(string, string, string)>()).ToList();
    }
    /// only the ones that do something in this game (as on Windows): not those whose row is greyed out
    List<(string icons, string en, string ar)> Working(Pad? pad) => ShortcutList(pad).Where(s => s.icons switch { "select+r1" => "Save", "select+l1" => "Load", "select+r2" => "Fast", _ => "" } is var id && (id == "" || rows.Find(r => r.Id == id)?.On != false)).ToList();
    Control Shortcuts(Pad? pad)
    {
        var items = Working(pad);
        var sp = new StackPanel { Margin = new Thickness(22, 30, 22, 30) };
        sp.Children.Add(Bi("Shortcuts", "الاختصارات", 24, true));
        sp.Children.Add(new Border { Height = 2, Background = Ui.B("#46FFFFFF"), Margin = new Thickness(0, 8, 0, 16) });
        foreach (var it in items)
        {
            var icons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            int k = 0;
            foreach (var n in it.icons.Split('+'))
            {
                if (k++ > 0) icons.Children.Add(new TextBlock { Text = "+", Foreground = Brushes.White, FontSize = 20, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0) });
                icons.Children.Add(new Image { Source = Prompts.Get(n), Width = 38, Height = 38 });
            }
            sp.Children.Add(new Border { Background = Key, CornerRadius = new CornerRadius(12), Padding = new Thickness(6, 4), Child = icons });
            var under = Bi(it.en, it.ar, 17, false); under.Margin = new Thickness(0, 4, 0, 18); sp.Children.Add(under);
        }
        return new Border { Background = Side, Child = sp };
    }
}

/// Button pictures (Kenney Input Prompts, CC0) in sets: ps5 / ps4 / xbox, and text with ✕ ○ □ △ drawn as pictures
public static class Prompts
{
    public static string Set = "ps5";
    static readonly Dictionary<string, Bitmap?> cache = new();
    static readonly Dictionary<char, string> Map = new() { ['✕'] = "cross", ['○'] = "circle", ['□'] = "square", ['△'] = "triangle", ['▣'] = "select", ['☰'] = "options", ['⊡'] = "touchpad", ['⎙'] = "share", ['◐'] = "l3", ['◑'] = "r3", ['⌂'] = "home", ['◀'] = "left", ['▶'] = "right", ['Ⓛ'] = "l1", ['Ⓡ'] = "r1", ['⓵'] = "l2", ['⓶'] = "r2", ['⇧'] = "up", ['⇩'] = "down" };   // Ⓛ Ⓡ ⇧: L1, R1 and up (the menu's looks, MenuLooks.cs)   // ▣ ☰: Select and Options/Start pictures; ⊡ ⎙ the touchpad and Share (the first-game hint)
    /// the picture's name of a button mark (✕ ○ □ △ ◀ ▶ ⇧ ⇩ Ⓛ Ⓡ ☰ ▣ ...), else null
    public static string? NameOf(char c) => Map.TryGetValue(c, out var n) ? n : null;
    public static Bitmap? Get(string name)
    {
        string key = Set + "/" + name;
        if (cache.TryGetValue(key, out var b)) return b;
        var u = new Uri($"avares://oasis-play/Assets/prompts/{Set}/{name}.png");
        b = Avalonia.Platform.AssetLoader.Exists(u) ? new Bitmap(Avalonia.Platform.AssetLoader.Open(u)) : null; cache[key] = b; return b;
    }
    /// a line of marks for a bar: the keys instead, each a button, once the mouse is used (Ds.Keys)
    public static StackPanel Bar(string text, double size, IBrush fg, bool rtl) { text = System.Text.RegularExpressions.Regex.Replace(text, @"\s{3,}", "      "); return Ds.Keys(text, fg, fg, rtl, size / Ds.Hint, Ds.KeysOf(text).Replace("Ⓛ", "[Q]").Replace("Ⓡ", "[E]")); }
    /// (the buttons 1.8 times the words, as Windows' Rich in Menu.cs: 1.2 of the font's line, which is 1.5 of its size)
    public static StackPanel Rich(string text, double size, IBrush fg, bool rtl)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
        int st = 0;
        void Txt(string s) { if (s.Length > 0) sp.Children.Add(new TextBlock { Text = s, FontSize = size, Foreground = fg, VerticalAlignment = VerticalAlignment.Center }); }
        for (int i = 0; i < text.Length; i++)
        {
            if (!Map.TryGetValue(text[i], out var n)) continue;
            Txt(text.Substring(st, i - st)); st = i + 1;
            var img = Get(n); if (img != null) sp.Children.Add(new Image { Source = Ds.Tint(img, Ds.ColorOf(fg)) ?? img, Width = size * 1.8, Height = size * 1.8, Margin = new Thickness(size * 0.18, 0) }); else Txt(text[i].ToString());
        }
        Txt(text.Substring(st));
        return sp;
    }
}
