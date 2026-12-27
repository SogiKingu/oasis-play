// Each player's buttons in the emulator, before the game starts (same as the Windows launcher, Launch.ps1 "emulator setup"):
// player 1's layout is ours (payload Tools/GameLauncher/templates, inside the program), and every player gets it on their own pad.
//   DuckStation, PCSX2: [Pad1..5] with "SDL-n"; 3 or 4 players: multitap on port 1
//   Dolphin: a GameCube pad per player ("SDL/n/<name>"), Wii Remote off; a Wii game that takes no GameCube pad: a Wii Remote per player (WiiPads.cs)
//   Lichii: [Controls] player_0..7 with the pad's GUID and port
//   Cemu: controllerProfiles/controllerN.xml as a Wii U Pro Controller
//   RPCS3: our input profile on a fresh RPCS3; Sony pads on its DualSense handler, the others on SDL
//   RetroArch: which pad each player is (its config for this run)
using System.Text.RegularExpressions;

namespace OasisPlay;

public static class PadSetup
{
    static string H => Paths.Home;
    static string Tpl(string n) { using var r = new StreamReader(Avalonia.Platform.AssetLoader.Open(new Uri("avares://oasis-play/templates/" + n))); var s = r.ReadToEnd().Replace("\r\n", "\n"); return Pads.MenuButton == "home" ? NoHome(s) : s; }
    // the Home button opens our menu (the player's choice): out of the emulators' buttons, so the game never gets it
    // (PCSX2 / DuckStation analog button: the analog mode turns on by itself; Lichii's Home; RPCS3's PS button)
    static string NoHome(string s) => Regex.Replace(Regex.Replace(Regex.Replace(s, @"(?m)^Analog = SDL-0/Guide\n", ""),
        @"(?m)^(player_0_button_home=).*$", "$1\"engine:keyboard,code:0,toggle:0\""), @"(?m)^(\s*PS Button:\s).*$", "${1}\"\"");
    static string Read(string f) => File.Exists(f) ? File.ReadAllText(f, System.Text.Encoding.Latin1) : "";
    static void Write(string f, string t) { Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, t, System.Text.Encoding.Latin1); }
    static string? Section(string t, string name) { var m = Regex.Match(t, $@"(?ms)^\[{Regex.Escape(name)}\]\r?\n(.*?)(?=^\[|\z)"); return m.Success ? m.Groups[1].Value : null; }
    static string SetSection(string t, string name, string body)
    {
        body = body.TrimEnd() + "\n\n"; var rx = new Regex($@"(?ms)^\[{Regex.Escape(name)}\]\r?\n.*?(?=^\[|\z)");
        return rx.IsMatch(t) ? rx.Replace(t, _ => $"[{name}]\n{body}", 1) : t.TrimEnd() + (t.Trim() == "" ? "" : "\n\n") + $"[{name}]\n{body}";
    }
    static string SetKey(string t, string sec, string key, string val)
    {
        var body = Section(t, sec); if (body == null) return SetSection(t, sec, $"{key} = {val}");
        var rx = new Regex($@"(?m)^{Regex.Escape(key)}\s*=.*$");
        body = rx.IsMatch(body) ? rx.Replace(body, _ => $"{key} = {val}") : $"{key} = {val}\n" + body;
        return SetSection(t, sec, body);
    }

    /// the players' pads in player order (after "who's playing", else as SDL lists them), at most max
    public static List<Pad> Players(int max)
    {
        var all = Pads.List.Where(p => p.Handle != IntPtr.Zero).ToList();
        if (Pads.Order is { Length: > 0 } o) all = o.Select(id => all.FirstOrDefault(p => p.Id == id)).Where(p => p != null).Select(p => p!).ToList();
        return all.Take(max).ToList();
    }

    /// wii: what the players have in a Wii game (WiiPads.Kinds)
    /// touchSel: «Select على لوحة اللمس» for this game (Game settings): the game's Select / "−" on the touchpad of the pads that have one
    public static void Apply(string emu, string core, string rom, bool touchSel = false, string wii = "gc")
    {
        var players = Players(emu == "retroarch" && core is "ppsspp" or "melondsds" or "azahar" ? 1 : 4);
        if (players.Count == 0) { Ui.Log("pads: none, emulator settings left as they are"); return; }
        Ui.Log("pads: " + string.Join(" > ", players.Select(p => $"{p.Name} (SDL-{p.SdlSlot})")));
        try
        {
            switch (emu)
            {
                case "duckstation": SdlSlots(Path.Combine(H, ".local/share/duckstation/settings.ini"), "duckstation-pad.txt", players, "ControllerPorts", "MultitapMode", "Port1Only", "Disabled", touchSel); break;
                case "pcsx2": SdlSlots(Path.Combine(H, ".config/PCSX2/inis/PCSX2.ini"), "pcsx2-pad.txt", players, "Pad", "MultitapPort1", "true", "false", touchSel); break;
                case "dolphin": Dolphin(players, rom, wii); break;
                case "lichii": Lichii(players, touchSel); break;
                case "cemu": Cemu(players, touchSel); break;
                case "rpcs3": Rpcs3(players); break;
            }
        }
        catch (Exception e) { Ui.Log("pads: " + e.Message); }
    }

    // RetroArch: which pad each player is, for this run's config (udev lists the pads in the same order)
    public static IEnumerable<string> RetroArchLines(string core)
    {
        var players = Players(core is "ppsspp" or "melondsds" or "azahar" ? 1 : 4);
        for (int i = 0; i < players.Count; i++) yield return $"input_player{i + 1}_joypad_index = \"{Pads.List.IndexOf(players[i])}\"";
        if (Pads.MenuButton == "home") yield return "input_menu_toggle_btn = \"99\"";   // (Home is our menu: RetroArch's own menu stays on its key only)
        if (Pads.StartSelectOurs) { yield return "input_exit_emulator_btn = \"nul\""; yield return "input_menu_toggle_gamepad_combo = \"0\""; yield return "input_quit_gamepad_combo = \"0\""; }   // (Select+Start: ours)
    }

    // 2 players or fewer: no multitap (player 1 = Pad1, player 2 = Pad2); 3 or 4: multitap on port 1, players on 1A 1B 1C 1D = Pad1 Pad3 Pad4 Pad5
    static void SdlSlots(string ini, string template, List<Pad> players, string mtSec, string mtKey, string on, string off, bool touchSel)
    {
        var t = Read(ini); var tpl = Tpl(template); bool multi = players.Count > 2; var padFor = multi ? new[] { 1, 3, 4, 5 } : new[] { 1, 2 };
        t = SetKey(t, mtSec, mtKey, multi ? on : off);
        for (int pad = 1; pad <= 5; pad++)
        {
            int pi = Array.IndexOf(padFor, pad);
            var body = pi >= 0 && pi < players.Count ? Regex.Replace(tpl, @"SDL-\d+/", $"SDL-{players[pi].SdlSlot}/") : "Type = None";
            if (pi >= 0 && pi < players.Count && touchSel && players[pi].HasTouchpad) body = Regex.Replace(body, @"(?m)^(Select = SDL-\d+/)Back\b", "${1}Touchpad");   // (Select on the touchpad)
            t = SetSection(t, "Pad" + pad, body);
        }
        var hk = Section(t, "Hotkeys"); if (hk != null) t = SetSection(t, "Hotkeys", Regex.Replace(hk, @"SDL-\d+/", $"SDL-{players[0].SdlSlot}/"));
        Write(ini, t);
    }

    // GameCube pads for every player (Mario Kart Wii takes them too), Wii Remotes off so the keyboard does not play; or the other way around
    static void Dolphin(List<Pad> players, string rom, string wii)
    {
        var cfg = Path.Combine(H, ".var/app/org.DolphinEmu.dolphin-emu/config/dolphin-emu");
        var tpl = Tpl("dolphin-gcpad.txt");
        if (rom.Contains("/GameCube/") && Regex.IsMatch(rom, "Wind Waker|Twilight Princess"))   // these turn the camera the other way on the C-stick, with no option in the game
            tpl = tpl.Replace("C-Stick/Left = `Right X-`", "C-Stick/Left = `Right X@`").Replace("C-Stick/Right = `Right X+`", "C-Stick/Right = `Right X-`").Replace("`Right X@`", "`Right X+`");
        string gc = Read(Path.Combine(cfg, "GCPadNew.ini")), core = Read(Path.Combine(cfg, "Dolphin.ini")), wm = Read(Path.Combine(cfg, "WiimoteNew.ini"));
        for (int i = 0; i < 4; i++)
        {
            if (i < players.Count && wii != "gc")
            {
                var p = players[i]; int n = Pads.List.Where(q => q.Name == p.Name).ToList().IndexOf(p);
                wm = SetSection(wm, $"Wiimote{i + 1}", WiiPads.Body(wii, $"SDL/{n}/{p.Name}", Pads.MenuButton != "home")); gc = SetSection(gc, $"GCPad{i + 1}", "Device = "); core = SetKey(core, "Core", $"SIDevice{i}", "0"); continue;
            }
            if (i < players.Count)
            {
                var p = players[i]; int n = Pads.List.Where(q => q.Name == p.Name).ToList().IndexOf(p);
                gc = SetSection(gc, $"GCPad{i + 1}", $"Device = SDL/{n}/{p.Name}\n" + tpl); core = SetKey(core, "Core", $"SIDevice{i}", "6");
            }
            else { gc = SetSection(gc, $"GCPad{i + 1}", "Device = "); core = SetKey(core, "Core", $"SIDevice{i}", "0"); }
            wm = SetKey(wm, $"Wiimote{i + 1}", "Source", "0");
        }
        Write(Path.Combine(cfg, "GCPadNew.ini"), gc); Write(Path.Combine(cfg, "Dolphin.ini"), core); Write(Path.Combine(cfg, "WiimoteNew.ini"), wm);
    }

    // Lichii: our layout for every player, each on their own pad (its full SDL GUID: on Linux Lichii keeps the CRC bytes, unlike Windows; and which of the same pads it is)
    static void Lichii(List<Pad> players, bool touchSel)
    {
        var ini = Path.Combine(H, ".config/lichii/qt-config.ini"); var t = Read(ini);
        // handheld mode (weak PCs, Guard): player 1 is the Switch's own "handheld" controller (type 4, slot 8), or the games ignore it
        bool handheld = Regex.IsMatch(t, @"(?m)^use_docked_mode\\default=false") && Regex.IsMatch(t, @"(?m)^use_docked_mode=0\b");
        var keep = (Section(t, "Controls") ?? "").Split('\n').Where(l => l != "" && !Regex.IsMatch(l, @"^player_[0-8]_")).ToList();
        var tpl = Tpl("lichii-controls.txt").Split('\n').Where(l => l.StartsWith("player_0_")).ToList();
        var o = new List<string>(keep); var p0 = new List<string>();
        for (int i = 0; i < 8; i++)
        {
            o.Add($"player_{i}_type\\default=false"); o.Add($"player_{i}_type={(i == 0 && handheld ? 4 : 0)}");   // (\default=false: else Lichii keeps its own)
            o.Add($"player_{i}_connected\\default=false");
            if (i >= players.Count) { o.Add($"player_{i}_connected=false"); continue; }
            var p = players[i]; int port = Pads.List.Where(q => q.Guid == p.Guid).ToList().IndexOf(p);
            o.Add($"player_{i}_connected=true");
            foreach (var l in tpl)
            {
                var nl = Regex.Replace(l, "^player_0_", $"player_{i}_");
                if (nl.Contains("engine:sdl")) nl = Regex.Replace(Regex.Replace(nl, "guid:[0-9a-f]+", "guid:" + p.Guid), @"port:\d+", "port:" + port);
                // Select on the touchpad (on by itself in TOTK / Super Mario Odyssey: their PlayStation button mods show the touchpad for "−")
                // ("−" in the template is the touchpad of a DualSense: off, it goes on Select / Create)
                if (Regex.IsMatch(nl, @"^player_\d+_button_minus=") && nl.Contains("engine:sdl") && (touchSel ? p.TouchpadButton : p.BackButton) is >= 0 and var mb) nl = Regex.Replace(nl, @"button:\d+", "button:" + mb);
                o.Add(nl); if (i == 0) p0.Add(nl);
            }
        }
        o.Add("player_8_type\\default=false"); o.Add("player_8_type=4"); o.Add("player_8_connected\\default=false"); o.Add($"player_8_connected={(handheld && p0.Count > 0 ? "true" : "false")}");
        if (handheld) o.AddRange(p0.Select(l => Regex.Replace(l, "^player_0_", "player_8_")));
        Write(ini, SetSection(t, "Controls", string.Join("\n", o)));
    }

    // Wii U: a profile per player as a Pro Controller; "−" on the touchpad (Select on the touchpad), else on Select
    static void Cemu(List<Pad> players, bool touchSel)
    {
        var dir = Path.Combine(H, ".config/Cemu/controllerProfiles"); var blk = Tpl("cemu-controller-block.xml"); Directory.CreateDirectory(dir);
        for (int i = 0; i < 8; i++)
        {
            var f = Path.Combine(dir, $"controller{i}.xml");
            if (i >= players.Count) { if (File.Exists(f)) File.Delete(f); continue; }
            var p = players[i]; int k = Pads.List.Where(q => q.Guid == p.Guid).ToList().IndexOf(p);
            var b = blk.Replace("{UUID}", $"{k}_{p.Guid}").Replace("{NAME}", System.Security.SecurityElement.Escape(p.Name));
            if (!p.HasTouchpad || !touchSel) b = Regex.Replace(b, @"(<mapping>10</mapping>\s*<button>)20(</button>)", "${1}4${2}");   // "−" on the touchpad (Select on the touchpad), else on Select
            File.WriteAllText(f, $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<emulated_controller>\n\t<type>Wii U Pro Controller</type>\n{b}\n</emulated_controller>\n");
        }
    }

    // PS3: our profile on a fresh RPCS3; player 1's buttons copied to each player, Sony pads on the DualSense handler, the others on SDL
    static void Rpcs3(List<Pad> players)
    {
        var dir = Path.Combine(H, ".config/rpcs3/input_configs"); var gy = Path.Combine(dir, "global/Default.yml");
        if (!File.Exists(gy)) Write(gy, Tpl("rpcs3-input.yml"));
        int sony = 0; var plan = new List<(string h, string dev)>();
        foreach (var p in players)
            if (p.Vendor == 0x054C) plan.Add(("DualSense", $"DualSense Pad #{++sony}"));
            else plan.Add(("SDL", $"{p.Name} {Pads.List.Where(q => q.Name == p.Name).ToList().IndexOf(p) + 1}"));
        foreach (var yml in Directory.GetFiles(dir, "*.yml", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(Path.GetDirectoryName(yml)) == "input_configs") continue;
            var t = Read(yml); var blocks = Regex.Matches(t, @"(?ms)^Player (\d) Input:\r?\n.*?(?=^\S|\z)"); if (blocks.Count == 0) continue;
            var cfgPart = Regex.Match(blocks[0].Value, @"(?ms)^  Config:\r?\n.*").Value;
            var sb = new System.Text.StringBuilder(); int last = 0;
            foreach (Match b in blocks)
            {
                sb.Append(t, last, b.Index - last); last = b.Index + b.Length; int n = int.Parse(b.Groups[1].Value);
                if (n <= plan.Count)
                {
                    var c = Regex.Replace(cfgPart, @"(?m)^(\s*PS Button:\s).*$", "${1}" + (Pads.MenuButton == "home" ? "\"\"" : "PS Button"));   // (Home: our menu)
                    if (plan[n - 1].h == "SDL")   // the SDL handler names the buttons like an Xbox pad
                        foreach (var (k, v) in new[] { ("Cross", "A"), ("Circle", "B"), ("Square", "X"), ("Triangle", "Y"), ("Options", "Start"), ("Share", "Back"), ("PS Button", "Guide"), ("L1", "LB"), ("R1", "RB"), ("L2", "LT"), ("R2", "RT"), ("L3", "LS"), ("R3", "RS") })
                            c = Regex.Replace(c, $@"(?m)(:\s){Regex.Escape(k)}\s*$", "${1}" + v);
                    sb.Append($"Player {n} Input:\n  Handler: {plan[n - 1].h}\n  Device: \"{plan[n - 1].dev}\"\n" + c);
                }
                else sb.Append(Regex.Replace(b.Value, @"(?m)^(  Handler:).*$", "$1 \"Null\"").Replace("\r", ""));
            }
            sb.Append(t, last, t.Length - last);
            Write(yml, sb.ToString());
        }
    }
}
