// A PlayStation 2 game with a friend, each on their own PC (RoomPlay.cs), Windows and Linux the same.
//   PCSX2 has no way to play with others. libretro's core made from it (LRPS2) has, in RetroArch's newest netplay, which runs two PCs in step: no picture
// goes over the line, only the buttons. So such a game opens in that RetroArch and that core on both PCs, one build of each for everybody, fetched once
// (OnlineKit) and used for these games only: a game played alone stays with PCSX2, and the player's own RetroArch is not touched.
//   In step means the same everything: the build, the game (PsxDisc.Print), the system file (Ps2Bios: one both have, of the game's region), the console's own
// settings (Ps2Bios.Nvm), the core's settings, and the host's memory cards, which go to the friend's side first (FriendCards).
//   Found out on two real PCs (2026-12-30, 11 starts of 11 in step, 59-60 frames a second, 40 ms added each way; Windows with Linux too):
//   - the friend comes in while the console's own first picture shows: the core reads the disc's number when the game's program starts, and one who comes
//     later has another, so other settings for that game. So the console starts as a real one does, not straight into the game;
//   - the host then takes its own state back too (Settle): both go on from the same fresh compiled code;
//   - the state goes over whole at the start, three times 46-50 MB. Our tunnel packs that line: 12 MB in all.
//   - RetroArch reads a game's whole file for a number before it joins, and the host does not wait that long. So it gets a small list (.m3u) with the
//     game's place in it; the two games are compared here.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

/// what that RetroArch is started with
public sealed record Ps2Room(bool Host, int Port, int Buffer, string Out) : RaRoom(Host, Port, Buffer, Out)
{
    /// Exe: which of the launcher's emulators it is (RetroArch as all the others, only from another folder)
    public const string Exe = "ps2net", CoreFile = "pcsx2";
    protected override string More => "ps2";
    public override bool Kit => true;
    protected override string Core => "ParaLLEl PS2";
    /// (one who changed the disc would have another one than the friend)
    public const string NoDisc = "Changing the disc is not possible while you play with a friend|ما تقدر تبدّل القرص وأنت تلعب مع صاحبك";
    public override string Dir => Path.Combine(RoomPlay.Folder, "ps2");
    public static bool Takes(string emu) => emu == "pcsx2";
    static string Slash(string p) => p.Replace('\\', '/');
    public string System => Path.Combine(Dir, "system", "pcsx2"); public string Cards => Path.Combine(System, "memcards");
    public string List => Path.Combine(Dir, "game.m3u"); public string State => Path.Combine(Dir, "states", "game.state"); public string Told => Path.Combine(Dir, "retroarch.log");
    public string Config => Path.Combine(Dir, "retroarch.cfg");
    protected override bool Mine => false;
    protected override IEnumerable<string> Saves(string rom) => Array.Empty<string>();
    /// (a test on a PC without a graphics card: "Software", the picture made by the processor; the same on both sides)
    static readonly string? Gs = Environment.GetEnvironmentVariable("OASIS_TEST_GS");
    protected override Dictionary<string, string> Set => new()
    {
        ["pcsx2_renderer"] = Gs ?? "paraLLEl-GS", ["pcsx2_fastboot"] = "disabled", ["pcsx2_mtvu"] = "disabled",
    };
    // (its log is read for one line, "joined as player 2": Ps2Play.Joined)
    public override List<string> Args(string rom, string nick) => (Host ? new List<string> { "-H" } : new() { "-C", $"127.0.0.1|{Port}" }).Concat(new[] { "-v", "--log-file", Told }).ToList();
    /// the start itself, after those: the settings file, the core, more lines (cfg) and the game's list
    public override string[] Start(string cfg) => new[] { "-c", Config, "-L", OnlineKit.Ps2Core, "--appendconfig", cfg, List };
    /// (RetroArch keeps the first of two lines with the same name: each is said once)
    protected override List<string> Own(string rom, string nick)
    {
        foreach (var d in new[] { "states", "saves", "cfg" }) Directory.CreateDirectory(Path.Combine(Dir, d)); File.Delete(Told); File.WriteAllText(Config, Base(), new UTF8Encoding(false));
        File.WriteAllText(List, string.Join("\n", (rom.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase) ? PsxDisc.Discs(rom) : new() { rom }).Select(Path.GetFullPath)) + "\n", new UTF8Encoding(false));
        var l = new List<string>
        {
            FriendPlay.NotPublic[0], "netplay_nat_traversal = \"false\"", "netplay_password = \"\"", "netplay_spectate_password = \"\"", "netplay_start_as_spectator = \"false\"", "netplay_max_connections = \"1\"", "netplay_max_ping = \"0\"",
            "netplay_check_frames = \"600\"", $"netplay_input_latency_frames_min = \"{Buffer}\"", "netplay_input_latency_frames_range = \"0\"", "core_info_savestate_bypass = \"true\"", "run_ahead_enabled = \"false\"", "preemptive_frames_enable = \"false\"",
            $"video_driver = \"{(Gs != null && OperatingSystem.IsWindows() ? "d3d11" : "vulkan")}\"", "log_verbosity = \"true\"", "libretro_log_level = \"1\"", "cheevos_enable = \"false\"", "content_history_size = \"0\"", "content_runtime_log = \"false\"", "discord_allow = \"false\"", "check_firmware_before_loading = \"false\"",
            "network_cmd_enable = \"true\"", "network_cmd_port = \"55355\"", $"video_fullscreen = \"{(Environment.GetEnvironmentVariable("OASIS_TEST_WINDOW") == "1" ? "false" : "true")}\"", "quit_press_twice = \"false\"", "video_shader_enable = \"false\"", "input_overlay_enable = \"false\"", "auto_overrides_enable = \"false\"", "auto_remaps_enable = \"false\"", "auto_shaders_enable = \"false\"",
            $"libretro_info_path = \"{Slash(Path.Combine(OnlineKit.Ps2Dir, "info"))}\"", $"rgui_config_directory = \"{Slash(Path.Combine(Dir, "cfg"))}\"",
            $"system_directory = \"{Slash(Path.Combine(Dir, "system"))}\"", "systemfiles_in_content_dir = \"false\"",
            $"savefile_directory = \"{Slash(Path.Combine(Dir, "saves"))}\"", $"savestate_directory = \"{Slash(Path.Combine(Dir, "states"))}\"", "savefiles_in_content_dir = \"false\"", "savestates_in_content_dir = \"false\"",
            "sort_savefiles_enable = \"false\"", "sort_savefiles_by_content_enable = \"false\"", "sort_savestates_enable = \"false\"", "sort_savestates_by_content_enable = \"false\"",
            "savestate_auto_index = \"false\"", "state_slot = \"0\"", "savestate_thumbnail_enable = \"false\"", "savestate_file_compression = \"false\"", "notification_show_save_state = \"false\"",
        };
        // (the DualShock 2, with its sticks, on both)
        foreach (int p in new[] { 1, 2 }) { l.Add($"input_libretro_device_p{p} = \"1\""); l.Add($"input_player{p}_analog_dpad_mode = \"0\""); }
        if (Host) l.AddRange(new[] { "netplay_use_mitm_server = \"true\"", "netplay_mitm_server = \"custom\"", $"netplay_custom_mitm_server = \"127.0.0.1|{Port}\"" });
        if (Environment.GetEnvironmentVariable("OASIS_TEST_SOUND") == "mute") l.Add("audio_driver = \"null\"");
        return l;
    }
    /// the player's own RetroArch settings (controllers, sound, screen), read from here: a path from its own folder (":\") is said in full, and one inside the flatpak (/app) is left out
    internal static string Base(string? given = null)
    {
        string own = Setup.EmuDirs.Ra, cfg = Path.Combine(own, "retroarch.cfg"), t = given ?? ""; try { if (given == null && File.Exists(cfg)) t = File.ReadAllText(cfg); } catch (Exception e) { Log("RetroArch's settings: " + e.Message); }
        var l = new List<string>(); string pads = "";
        foreach (var x in t.Split('\n').Select(x => x.TrimEnd('\r')))
        {
            var m = Regex.Match(x, @"^(\w+)\s*=\s*""([^""]*)"""); if (!m.Success) continue; string k = m.Groups[1].Value, v = m.Groups[2].Value; if (v.StartsWith(":\\") || v.StartsWith(":/")) v = Path.Combine(own, v[2..]);
            if (v.StartsWith("/app/")) continue; if (k == "joypad_autoconfig_dir") { pads = v; continue; } if (k == "input_joypad_driver" && OperatingSystem.IsWindows()) continue;   // (said below: of two lines RetroArch takes the first)
            l.Add($"{k} = \"{v}\"");
        }
        if (t == "") l.AddRange(OperatingSystem.IsWindows() ? new[] { "input_driver = \"dinput\"", "audio_driver = \"xaudio\"" } : new[] { "input_joypad_driver = \"udev\"" });
        // (Windows: this RetroArch reads the controllers with SDL 3, as this program does, not with SDL 2 as the player's; the buttons' lists for that came with it.
        // Linux: the player's own list, else the one that came with it)
        if (OperatingSystem.IsWindows() || pads == "" || !Directory.Exists(pads) || !Directory.EnumerateFileSystemEntries(pads).Any()) pads = Path.Combine(OnlineKit.Ps2Dir, "autoconfig"); l.Add($"joypad_autoconfig_dir = \"{Slash(pads)}\"");
        if (OperatingSystem.IsWindows()) { l.Add("input_joypad_driver = \"sdl3\""); XboxPads(pads); }
        return string.Join("\n", l) + "\n";
    }
    /// this RetroArch has a list of its own for each way of reading controllers, and picks one by the controller's name alone: an Xbox one is "XInput
    /// Controller" to SDL 3 as well, so it got the list of the other way: no directions at all, and Select, L and R on the wrong buttons. A list in the
    /// folder goes before those in the program: SDL 3's usual buttons, the same for every controller it knows
    internal static void XboxPads(string dir)
    {
        try
        {
            string f = Path.Combine(dir, "sdl3", "XInput Controller.cfg"); var l = new List<string> { "input_driver = \"sdl3\"", "input_device = \"XInput Controller\"", "input_device_display_name = \"Xbox Controller\"" };
            foreach (var (k, n) in new[] { ("b", 0), ("a", 1), ("y", 2), ("x", 3), ("select", 4), ("menu_toggle", 5), ("start", 6), ("l3", 7), ("r3", 8), ("l", 9), ("r", 10), ("up", 11), ("down", 12), ("left", 13), ("right", 14) }) l.Add($"input_{k}_btn = \"{n}\"");
            foreach (var (k, a) in new[] { ("l_x_plus", "+0"), ("l_x_minus", "-0"), ("l_y_plus", "+1"), ("l_y_minus", "-1"), ("r_x_plus", "+2"), ("r_x_minus", "-2"), ("r_y_plus", "+3"), ("r_y_minus", "-3"), ("l2", "+4"), ("r2", "+5") }) l.Add($"input_{k}_axis = \"{a}\"");
            var t = string.Join("\n", l) + "\n"; if (File.Exists(f) && File.ReadAllText(f) == t) return; Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, t, new UTF8Encoding(false));
        }
        catch (Exception e) { Log("Xbox controllers' buttons: " + e.Message); }
    }
    /// the friend's side: until the host's cards are here and the host's console is on
    public override void Wait()
    {
        if (Host) return; var sw = Stopwatch.StartNew(); while (!Stopped && !File.Exists(Out + ".go") && sw.Elapsed.TotalSeconds < 175) Thread.Sleep(100);
        Log($"the host's side {(File.Exists(Out + ".go") ? "is up" : "never came up")}, {sw.Elapsed.TotalSeconds:0.0} s");
    }
    public override void Prepare(string rom, string pad, string res) => Wait();   // (Windows; Linux: Launcher.cs)
    public override void Done(string rom) { try { File.WriteAllText(Out + ".gone", ""); } catch (Exception e) { Log(e.Message); } Ps2Card.Back(); }
}

/// one PlayStation 2 game with a friend, either side
public sealed class Ps2Play : RoomPlay
{
    public const int Door = DsLine.Door + 5, Desk = Door + 1;
    /// (what PCSX2 takes besides, .zso, .gz and .mdf, is not looked into here: those go over the screen)
    static readonly string[] Kinds = { ".iso", ".chd", ".cso", ".bin", ".img", ".m3u" };
    public static bool Can(string emu, string sys, string file = "") => sys == "ps2" && Ps2Room.Takes(emu) && RuntimeInformation.ProcessArchitecture == Architecture.X64 && (file == "" || Kinds.Contains(Path.GetExtension(file).ToLowerInvariant()));

    string print = "", serial = "", bios = ""; bool weak; DsLine? line; CardDesk? desk; volatile bool both, other, up; List<PsxBios.One> sys = new();
    public Ps2Play(bool host, string rom) : base("ps2 online", host, rom) { }
    /// (a test with both sides on one PC: the friend's side opens other ports)
    internal static readonly int Shift = int.TryParse(Environment.GetEnvironmentVariable("OASIS_TEST_SHIFT"), out var n) ? n : 0;
    protected override FriendTunnel Tunnel() => new(host, host ? 0 : Shift, tcp: new[] { Door, Desk }, packed: new[] { Door });
    protected override void Said(Mate m, string w) { if (w == "both") both = true; else if (w == "here") other = true; else if (w == "up") up = true; else if (w == "cut") Ui_(() => End("quiet")); }
    protected override void Look()
    {
        (serial, print) = PsxDisc.Of(rom); sys = Ps2Bios.Here().Where(b => Ps2Bios.Fits(serial, b.Region)).ToList(); weak = !VulkanGpu.Good;
        if (!OnlineKit.HasPs2) OnlineKit.GetPs2(_ => { }); Log($"{(serial == "" ? "no number" : serial)}, {sys.Count} system files of its region, graphics {(weak ? "not enough" : "good")}");
    }
    protected override void About(JsonObject j) { j["kit"] = OnlineKit.Ps2Version; j["game"] = print; j["weak"] = weak; j["bios"] = new JsonArray(sys.Take(40).Select(b => (JsonNode?)b.Sum).ToArray()); }
    protected override string Differs(Mate m, JsonNode j)
    {
        Mine = OnlineKit.Ps2Version; Theirs = (string?)j["kit"] ?? ""; if (Theirs != Mine) return "version";
        if ((string?)j["game"] is not { Length: > 0 } g || g != print) return "game";
        bool slow = (bool?)j["weak"] ?? false; if (weak || slow) { Mine = weak ? "weak" : ""; Theirs = slow ? "weak" : ""; return "weak"; }
        var t = (j["bios"] as JsonArray)?.Select(x => (string?)x ?? "").ToHashSet() ?? new(); bios = Ps2Bios.Pick(sys, t); Mine = sys.Count == 0 ? "none" : ""; Theirs = t.Count == 0 ? "none" : ""; return bios == "" ? "bios" : "";
    }
    // (none is too far, but the host waits a moment for more answers, as with PlayStation 1)
    protected override int Farthest => 5000;
    protected override FriendRoom Make()
    {
        // (RetroArch makes the wait for the buttons longer by itself when the friend is far)
        var r = new Ps2Room(host, host ? Door : Door + Shift, 1, Path.Combine(Folder, "ps2.txt")); Directory.CreateDirectory(r.Dir); Ps2Bios.Put(sys.First(b => b.Sum == bios), Path.Combine(r.System, "bios")); Ps2Card.Give(rom, serial, host, r.Cards);
        if (host) { line = new DsLine(Door, asks: true); desk = new CardDesk(Desk, Log); desk.HandOut(Ps2Card.All.Pack(r.Cards)); } return r;
    }
    protected override void Watch()
    {
        var room = (Ps2Room)Room!; var sw = Stopwatch.StartNew(); var cut = new Stopwatch(); int told = 0, ups = 0; bool cards = host, settled = false;
        if (!host) { if (!CardDesk.Fetch(Desk + Shift, 80 << 20, b => Ps2Card.All.Take(b, room.Cards), () => over, Log)) { if (over) return; Tell("bye", true); Ui_(() => End("program")); return; } cards = true; }
        while (!over)
        {
            Thread.Sleep(200); if (File.Exists(room.Out + ".gone")) { gone = "here"; Tell("bye", true); return; }
            // the host's console is on: the friend's may start (Ps2Room.Wait)
            if (line is { Ready: true, Met: false } && ups++ % 5 == 0) Tell("up"); if (up && cards && !File.Exists(room.Out + ".go")) File.WriteAllText(room.Out + ".go", "");
            if (host && !settled && line is { Met: true } && Joined(room.Told)) { settled = true; Settle(room); }
            // the two RetroArchs talked, and do not any more: each would play on alone, and nobody would know
            if (line is { } l) { if (l.Seconds > 0) cut.Reset(); else if (l.Met) { cut.Start(); if (cut.Elapsed.TotalSeconds > 8) { Log("the two are not in step any more"); Tell("cut", true); Ui_(() => End("quiet")); return; } } }
            if (settled && told++ % 10 == 0 && (told < 300 || !other)) { Tell("both"); both = true; }
            if (both && !started) { started = true; if (!host) Tell("here", true); Log($"both play, {sw.Elapsed.TotalSeconds:0} s after the way was open, {Least:0} ms"); Playing(); }
            if (!started && sw.Elapsed.TotalSeconds > 180) { Log("the game did not start in three minutes"); Tell("bye", true); Ui_(() => End("program")); return; }
        }
    }
    static bool Joined(string log)
    {
        try { using var f = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); return new StreamReader(f).ReadToEnd().Contains("joined as player 2"); } catch (IOException) { return false; }
    }
    /// The friend's side begins with the host's state, which starts its compiled code anew there; the host's goes on with the old one, and the two part after a
    /// while. So the host's takes the same state back. RetroArch refuses it as it was kept: the friend measured a state's size before its picture ran, and it was
    /// smaller by Gap then, the netplay took that size for both, and all of the difference is empty (Cut). The number is this build's (OnlineKit.Ps2Version)
    const int Gap = 4194534;
    void Settle(Ps2Room room)
    {
        var w = Stopwatch.StartNew(); string f = room.State; bool Go() => !over && !File.Exists(room.Out + ".gone") && w.Elapsed.TotalSeconds < 12;
        try
        {
            Thread.Sleep(500); File.Delete(f); long size = 0; for (int n = 0; Go(); n++) { if (n % 20 == 0 && size == 0) RetroArch.Send("SAVE_STATE", log: false); Thread.Sleep(100); long now = File.Exists(f) ? new FileInfo(f).Length : 0; if (now > 0 && now == size) break; size = now; }
            string cut = size > 0 ? Cut(f, Gap) : "no state was kept"; if (cut == "" && Go()) RetroArch.Send("LOAD_STATE", log: false); Log(cut == "" ? $"settled, {w.ElapsedMilliseconds} ms" : "not settled: " + cut);
        }
        catch (Exception e) { Log("not settled: " + e.Message); }
    }
    /// takes the last run of so many zeros out of a kept state: [16: "RASTATE", 1, "MEM ", its size][the state, filled up to 8][the rest]. "": done
    internal static string Cut(string file, int need)
    {
        var b = File.ReadAllBytes(file); if (b.Length < 24 || b[0] != 'R' || b[8] != 'M') return "a state of another form";
        int n = BitConverter.ToInt32(b, 12); if (n <= need || 16L + n > b.Length) return $"a state of {n} bytes"; int run = 0, at = -1;
        for (int i = 15 + n; i >= 16; i--) { if (b[i] != 0) run = 0; else if (++run == need) { at = i; break; } } if (at < 0) return "no empty part in the state";
        int less = n - need, to = (less + 7) & ~7, was = Math.Min((n + 7) & ~7, b.Length - 16); var o = new byte[16 + to + (b.Length - 16 - was)];
        Buffer.BlockCopy(b, 0, o, 0, at); Buffer.BlockCopy(b, at + need, o, at, 16 + n - at - need); BitConverter.GetBytes(less).CopyTo(o, 12); Buffer.BlockCopy(b, 16 + was, o, 16 + to, b.Length - 16 - was);
        File.WriteAllBytes(file, o); return "";
    }
    protected override void Closing() { base.Closing(); if (line is { } l) { line = null; Task.Run(l.Dispose); } desk?.Dispose(); }
}

/// the PlayStation 2's system file: the same one on both PCs, and of the game's region, as the console's own start looks at that
public static class Ps2Bios
{
    /// the letters the consoles' regions have in it, in the core's order (America's second: Mexico)
    const string Regions = "JAEOHRCM"; static readonly string[] Says = { "JJjpnJJ", "AAengAU", "EEengEE", "EEengEO", "HHengJA", "ERengER", "CCschJC", "AAspaAM" };
    /// is a console of this region one the game starts on
    internal static bool Fits(string serial, char region) => (serial.Length > 3 ? serial[..4] : "") switch { "SLES" or "SCES" or "SLED" or "SCED" => "EOR", "SLPS" or "SLPM" or "SCPS" or "PAPX" or "PCPX" => "J", "SCAJ" or "SLAJ" => "HJ", "SLKA" or "SCKA" => "HJ", "SCCS" or "SCCH" => "C", "" => Regions, _ => "AM" } is var s && s.Contains(region);
    public static List<PsxBios.One> Here() => Here(Path.Combine(Paths.Root, "BIOS", "PS2"));
    internal static List<PsxBios.One> Here(string dir)
    {
        var l = new List<PsxBios.One>(); if (!Directory.Exists(dir)) return l;
        foreach (var f in new DirectoryInfo(dir).EnumerateFiles().Where(f => f.Length == 4 << 20).OrderBy(f => f.Name, StringComparer.Ordinal))
            try { if (Version(File.ReadAllBytes(f.FullName)) is { Length: 14 } v && Setup.Bios.Sum(f) is { Length: 32 } s && !l.Any(x => x.Sum == s)) l.Add(new(s, f.FullName, v[4])); } catch (Exception e) { Ui.Log("ps2 system files: " + e.Message); }
        return l;
    }
    /// the console's version as the file says it itself ("0230AC20080220"), from its own list of files: [10 name][2][4 size], each file filled up to 16
    internal static string Version(byte[] b)
    {
        int at = b.AsSpan(0, Math.Min(b.Length, 1 << 19)).IndexOf("RESET\0\0\0\0\0"u8); if (at < 0) return ""; long place = 0;
        for (int i = at; i + 16 <= b.Length && b[i] != 0; i += 16)
        {
            int size = BitConverter.ToInt32(b, i + 12); if (Encoding.ASCII.GetString(b, i, 10).TrimEnd('\0') == "ROMVER") return place + 14 <= b.Length && Encoding.ASCII.GetString(b, (int)place, 14) is var v && Regex.IsMatch(v, @"^\d{4}[A-Z]{2}\d{8}$") ? v : "";
            place += (size + 15L) & ~15L; if (size < 0 || place > b.Length) break;
        }
        return "";
    }
    /// one both have; both sides find the same one. "": none
    public static string Pick(List<PsxBios.One> mine, HashSet<string> theirs) => mine.Where(b => theirs.Contains(b.Sum)).OrderBy(b => b.Region is 'A' or 'E' or 'J' ? 0 : 1).ThenByDescending(b => Version(File.ReadAllBytes(b.File)), StringComparer.Ordinal).ThenBy(b => b.Sum, StringComparer.Ordinal).FirstOrDefault()?.Sum ?? "";
    /// into the folder this start looks in, with the console's settings: set up already (a new one asks for its language first), and the same on both
    public static void Put(PsxBios.One b, string dir)
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir); var all = File.ReadAllBytes(b.File); var v = Version(all);
        File.WriteAllBytes(Path.Combine(dir, "bios.bin"), all); File.WriteAllBytes(Path.Combine(dir, "bios.nvm"), Nvm(v)); File.WriteAllBytes(Path.Combine(dir, "bios.mec"), new byte[] { 3, 6, 2, 0 }); Ui.Log($"ps2 system file: {Path.GetFileName(b.File)} ({v})");
    }
    /// a new console's settings memory as the core itself makes it, with "set up already" on. Where things are changed with version 1.70
    internal static byte[] Nvm(string version)
    {
        var b = new byte[1024]; int v = int.Parse(version[..2]) << 8 | int.Parse(version[2..4]); bool late = v >= (1 << 8 | 70); int at = Regions.IndexOf(version[4]); if (at < 0) at = 1;
        int link = late ? 0x1E0 : 0x1C0, set = late ? 0x2C0 : 0x310; new byte[] { 0, 0xAC, 0xFF, 0xFF, 0xFF, 0xFF, 0xB9, 0x86 }.CopyTo(b, link); if (late) { b[link + 9] = 0x18; Encoding.ASCII.GetBytes(Says[at]).CopyTo(b, 0x180); }
        new byte[] { 0x30, (byte)(at == 0 ? 0x20 : 0x21), 0x80, 0, 0, 0x70 }.CopyTo(b, set); int sum = 0; for (int i = 0; i < 15; i++) sum += b[set + i]; b[set + 15] = (byte)sum; return b;
    }
}

/// the host's memory cards, PCSX2's own (files, or folders as on a new PC): the two of the player who is on now, for all games
public static class Ps2Card
{
    static readonly byte[] Name = Encoding.ASCII.GetBytes("Sony PS2 Memory Card Format ");
    /// (8 MB as the console's own, or 2, 4, 8 times that; one that was made ready for use begins with that name, and a new one, as PCSX2 and the core make it, is all FF)
    static bool New(byte[] b) => !b.AsSpan().ContainsAnyExcept((byte)0xFF);
    public static readonly FriendCards All = new("ps2", new[] { "Mcd001.ps2", "Mcd002.ps2" }, new[] { 1, 2, 4, 8 }.Select(x => x * 8650752).ToArray(), b => b.AsSpan(0, Name.Length).SequenceEqual(Name) || New(b), New, folders: true);
    static string[] Own(string serial)
    {
        string d = Setup.EmuDirs.Ps2, ini = Path.Combine(d, "inis", "PCSX2.ini"); var player = Players.Base(Players.Current());
        // (a game can have cards of its own in PCSX2: its file's name is the number and a sum)
        var game = serial != "" && Directory.Exists(Path.Combine(d, "gamesettings")) ? Directory.EnumerateFiles(Path.Combine(d, "gamesettings"), serial + "_*.ini").FirstOrDefault() ?? "" : "";
        string dir = Path.Combine(player ?? d, player != null ? "PCSX2" : "", "memcards");   // (not what PCSX2.ini says: that is of whoever played last, and is set again before every start)
        return new[] { 1, 2 }.Select(i => Path.Combine(dir, (game == "" ? null : PsxData.Ini(game, "MemoryCards", $"Slot{i}_Filename")) is { Length: > 0 } g ? g : PsxData.Ini(ini, "MemoryCards", $"Slot{i}_Filename") is { Length: > 0 } n ? n : $"Mcd00{i}.ps2")).ToArray();
    }
    public static void Give(string rom, string serial, bool host, string dir) => All.Give(rom, host, Own(serial), dir, serial);
    public static void Back() => All.Back();
}

/// has this PC a graphics card with Vulkan 1.3 (the PlayStation 2's picture in step is made with it; asked once). Not one the processor plays
public static unsafe class VulkanGpu
{
    static bool? good; public static bool Good { get { lock (Lib) return good ??= Look(); } }
    static readonly string Lib = OperatingSystem.IsWindows() ? "vulkan-1.dll" : "libvulkan.so.1";
    static bool Look()
    {
        if (Environment.GetEnvironmentVariable("OASIS_TEST_GPU") is { Length: > 0 } t) return t == "1";   // (a test: 1 good enough, 0 not)
        if (!NativeLibrary.TryLoad(Lib, out var l)) { Ui.Log("graphics: no Vulkan"); return false; }
        try
        {
            var create = (delegate* unmanaged<void*, void*, nint*, int>)NativeLibrary.GetExport(l, "vkCreateInstance"); var list = (delegate* unmanaged<nint, uint*, nint*, int>)NativeLibrary.GetExport(l, "vkEnumeratePhysicalDevices");
            var props = (delegate* unmanaged<nint, byte*, void>)NativeLibrary.GetExport(l, "vkGetPhysicalDeviceProperties"); var drop = (delegate* unmanaged<nint, void*, void>)NativeLibrary.GetExport(l, "vkDestroyInstance");
            // [kind 0][next][name][version][engine][version][Vulkan 1.3]; then the instance's own: [kind 1][next][flags][that one][nothing more]
            byte* app = stackalloc byte[48]; new Span<byte>(app, 48).Clear(); *(uint*)(app + 44) = 1u << 22 | 3u << 12; byte* info = stackalloc byte[64]; new Span<byte>(info, 64).Clear(); *(int*)info = 1; *(void**)(info + 24) = app;
            nint inst; if (create(info, null, &inst) != 0) { Ui.Log("graphics: Vulkan does not start"); return false; }
            bool ok = false; uint n = 16; nint* all = stackalloc nint[16]; if (list(inst, &n, all) >= 0) for (int i = 0; i < n; i++)
            {
                // ([4 the Vulkan it has][driver][maker][card][4 its kind][256 name]...: 824 bytes)
                var p = new byte[2048]; fixed (byte* q = p) props(all[i], q); uint api = BitConverter.ToUInt32(p), kind = BitConverter.ToUInt32(p, 16); bool yes = api >= (1u << 22 | 3u << 12) && kind != 4;
                Ui.Log($"graphics: {Encoding.UTF8.GetString(p, 20, 256).Split('\0')[0]}, Vulkan {api >> 22}.{api >> 12 & 1023}{(yes ? "" : ", not for this")}"); ok |= yes;
            }
            drop(inst, null); return ok;
        }
        catch (Exception e) { Ui.Log("graphics: " + e.Message); return true; }   // (can't tell: tried)
    }
}
