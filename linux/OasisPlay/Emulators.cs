// How each emulator is started and driven on Linux, same choices as the Windows launcher (Launch.ps1 $spec per emulator):
// RetroArch by its network commands; DuckStation (and the next ones) by the keyboard shortcuts of its settings, the same keys as on Windows.
using System.Diagnostics;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace OasisPlay;

public abstract class Emulator
{
    public string Name = "", Core = "", Rom = "";
    protected Process? Proc;
    public DateTime Began = DateTime.Now;   // when it was started (a failed start: Launcher.NoteFail)
    public int ExitCode { get { try { return Proc is { HasExited: true } p ? p.ExitCode : 0; } catch { return 0; } } }
    protected static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    protected static string OurDir => Paths.Config;
    protected static bool NoAudio => Environment.GetEnvironmentVariable("OASIS_NOAUDIO") == "1";   // test switch (a VM whose sound card stops the emulator)
    protected static string FpsOn => Paths.FpsOn ? "The frame counter is on: turn it off in Settings|عدّاد الفريمات شغّال، تطفيه من الإعدادات" : "The frame counter is off: turn it on in Settings|عدّاد الفريمات مطفي، تشغّله من الإعدادات";
    protected const string NoRewind = "This emulator has no rewind|المحاكي هذا ما فيه ترجيع";
    protected const string NoMute = "No mute key here: lower the TV volume|ما فيه كتم صوت هنا: نزّل صوت التلفزيون";
    protected const string NoRestart = "Not here: use Close Game, then start it again|مو متوفر هنا: اقفل اللعبة وشغّلها من جديد";
    protected const string NoStates = "This emulator has no save states: save inside the game|المحاكي هذا ما يدعم حفظ المكان: احفظ من داخل اللعبة";
    protected const string NotAvailable = "Not available in this emulator|غير متوفر في هالمحاكي";
    [DllImport("libc", SetLastError = true)] protected static extern int kill(int pid, int sig);

    public static Emulator For(string name, string core, string rom) => name switch
    {
        "retroarch" => new RetroArch { Name = name, Core = core, Rom = rom },
        "duckstation" => new DuckStation { Name = name, Rom = rom },
        "pcsx2" => new Pcsx2 { Name = name, Rom = rom },
        "dolphin" => new Dolphin { Name = name, Rom = rom },
        "rpcs3" => new Rpcs3 { Name = name, Rom = GameFile(rom) },
        "cemu" => new Cemu { Name = name, Rom = GameFile(rom) },
        "lichii" => new Lichii { Name = name, Rom = rom },
        "xemu" or "xenia" or "vita3k" => new NewConsole(name) { Name = name, Rom = rom },
        // other emulators for one game (Game files: "Emulator"; the launcher reads Tools/game-emulators.json)
        "fritchii" => new Lichii { Name = name, Rom = rom, App = "Fritchii.AppImage" },   // Lichii's own folders (~/.config/lichii): the same saves, mods and settings
        "ppsspp" => new Ppsspp { Name = name, Rom = rom },
        "melonds" => new MelonDs { Name = name, Rom = rom },
        "flycast" => new Flycast { Name = name, Rom = rom },
        _ => throw new ArgumentException("emulator not on Linux yet: " + name)
    };

    /// still running: the program, or anything of it that was asked to close and has not gone yet (a flatpak wrapper can end before the emulator inside)
    /// a .game file points to the real game (PS3 and Wii U games are folders): its first line, a path from the install folder written on Windows
    public static string GameFile(string rom)
    {
        if (!rom.EndsWith(".game", StringComparison.OrdinalIgnoreCase) || !File.Exists(rom)) return rom;
        var rel = File.ReadLines(rom).First().Trim().Replace('\\', '/');
        string Map(string from, string to) => rel.StartsWith(from, StringComparison.OrdinalIgnoreCase) ? Path.Combine(to, rel[from.Length..]) : "";
        var p = new[] { Map("Emulators/RPCS3/", Path.Combine(Home, ".config/rpcs3")), Map("Games/", Paths.Games) }.FirstOrDefault(x => x != "") ?? "";
        if (p == "") p = Path.Combine(Path.GetDirectoryName(rom)!, rel);
        Ui.Log($"game file: {rel} -> {p}");
        return p;
    }

    public virtual bool Running => (Proc != null && !Proc.HasExited) || closing.Any(p => Directory.Exists("/proc/" + p));
    readonly List<int> closing = new();
    /// commands reach it while our menu covers it (RetroArch); keys do not, so they wait until the menu has closed
    public virtual bool Live => false;
    public virtual void Prepare() { }
    /// the spot kept at the last close, when the player chose "Continue" (Launcher.cs Continue): PCSX2 opens this file; used once
    public string? Spot;
    /// resume: back to where it was closed ("Continue", and after Game Settings: Save & apply)
    public abstract void Start(int slot, bool resume = false);
    public virtual void Finish() { }
    public virtual void ApplySettings(Dictionary<string, string> mine) { }
    /// pauses; true if it was paused already
    public abstract bool Pause();
    public abstract void Resume();
    public abstract void Do(string what);   // Save Load Fast Shot Fps Mute Restart Close
    public abstract void Slot(int from, int to);
    public abstract void Rewind(bool on);
    public virtual void RewindTick() { }
    public virtual void Refocus() { }
    /// why a menu row is greyed out here ("English|Arabic"), or null when it works
    public virtual string? NotHere(string id) => null;

    /// settings the emulator is started with (Lichii: X11, which it asks for on Wayland)
    protected readonly Dictionary<string, string> Env = new();
    /// the folder it is started in, "": this program's
    protected string Dir = "";
    protected void Launch(string exe, params string[] args)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Dir };
        foreach (var e in Env) psi.Environment[e.Key] = e.Value;
        if (Pads.SteamBypassed) foreach (var v in Pads.SteamPadVars) psi.Environment.Remove(v);   // (the real controllers, as Oasis Play set them up; not Steam's virtual one)
        Paths.AppImageEnv(psi);
        var all = args.ToList(); FpsCounter.Start(psi, all); foreach (var a in all) psi.ArgumentList.Add(a);
        Desktop.KeepScreen();   // (two screens: the game where Oasis Play is)
        closing.Clear(); Began = DateTime.Now; Proc = Process.Start(psi); Ui.Log($"{Name} started {Proc?.Id}");
    }

    // ---- a polite close: SIGTERM to the program and everything it started (an AppImage runs the emulator as its child)
    /// the program and everything it started (an AppImage or flatpak runs the emulator as a child)
    protected List<int> Tree()
    {
        var all = new List<int>(); if (Proc == null) return all;
        all.Add(Proc.Id); bool more = true;
        while (more)
        {
            more = false;
            foreach (var d in Directory.GetDirectories("/proc"))
            {
                if (!int.TryParse(Path.GetFileName(d), out int pid) || all.Contains(pid)) continue;
                try { var st = File.ReadAllText(Path.Combine(d, "stat")); int ppid = int.Parse(st[(st.LastIndexOf(')') + 2)..].Split(' ')[1]); if (all.Contains(ppid)) { all.Add(pid); more = true; } } catch { }
            }
        }
        return all;
    }
    /// only: just the program of that name (a sandbox around it would take it down before it has saved)
    protected void Terminate(string only = "")
    {
        var all = Tree(); closing.AddRange(all); all.Reverse(); int n = 0; foreach (var p in all) { if (only != "") try { if (File.ReadAllText($"/proc/{p}/comm").Trim() != only) continue; } catch (IOException) { continue; } kill(p, 15); n++; }
        Ui.Log($"{Name}: asked to close ({n} processes)");
    }
}

// ---------------- RetroArch: network commands (UDP 55355) ----------------
public class RetroArch : Emulator
{
    static readonly string[] LightCores = { "mesen", "snes9x", "genesis_plus_gx", "picodrive", "bluemsx", "mgba", "gearsystem", "stella", "prosystem", "mednafen_pce_fast" };   // rewind is cheap only on these
    // RetroArch's folder for one core's own files (config/<name>/<game>.cfg), same names as on Windows
    static readonly Dictionary<string, string> CoreDir = new() { ["mesen"] = "Mesen", ["snes9x"] = "Snes9x", ["genesis_plus_gx"] = "Genesis Plus GX", ["picodrive"] = "PicoDrive", ["bluemsx"] = "blueMSX", ["mupen64plus_next"] = "Mupen64Plus-Next", ["mednafen_saturn"] = "Beetle Saturn", ["flycast"] = "Flycast", ["mgba"] = "mGBA", ["gearsystem"] = "Gearsystem", ["stella"] = "Stella", ["prosystem"] = "ProSystem", ["mednafen_pce_fast"] = "Beetle PCE Fast", ["fbneo"] = "FinalBurn Neo", ["azahar"] = "Azahar", ["melondsds"] = "melonDS DS", ["ppsspp"] = "PPSSPP" };
    /// this game's own settings (ApplySettings comes first), else Settings > Playing
    Dictionary<string, string> gs = new();
    bool On(string id, bool def) => gs.TryGetValue(id, out var v) ? v == "on" : Paths.Play(id, def);
    static string RaDir => Paths.RetroArchDir;
    public override bool Live => true;
    /// this player's saves folders (Players.Apply), and online with another PC: -H (open the game for them) or -C <their PC> (join theirs)
    public static List<string> PlayerLines = new(), NetArgs = new(), NetLines = new();   // (NetLines: a game with a friend, Online.cs)

    /// a game with a friend, each on their own PC, by the console's own wireless (RaRoom.cs)
    public FriendRoom? Room; public string Nick = "";
    public override void Finish() => Room?.Done(Rom);
    /// two consoles in one core (GbCable.cs) both read the controllers at the same moment of a frame, and RetroArch 1.22 forgets a network command at every
    /// reading, so none of them ever counts: its keys, and the system's own "please close", instead
    bool ByKeys => Room is KindRoom { Kind.Way: "gb" };
    public override void Prepare() { if (ByKeys) Keyboard.Open(); }
    public override void Refocus() { if (ByKeys && Proc != null) { Desktop.Focus(Tree()); Thread.Sleep(300); } }
    void KeyDo(string what)
    {
        switch (what)
        {
            case "Close": Terminate("retroarch"); break;
            case "Shot": Keyboard.Tap("f8"); break;
            case "Mute": Keyboard.Tap("f9"); break;
            case "Fps": Keyboard.Tap("f3"); break;
        }
        Ui.Log($"{Name}: {what} (keys)");
    }
    public override void Start(int slot, bool resume = false)   // RetroArch goes back to its spot itself (savestate_auto_load)
    {
        if (Core == "melondsds") Setup.EmuDirs.SyncDsSave(Rom, standalone: false);   // a DS game played in melonDS too: its newest save
        Directory.CreateDirectory(OurDir);
        // our settings on top of the user's: commands on, full screen, back to the same spot next time, rewind, no pause when our menu takes the focus
        var cfg = Path.Combine(OurDir, "retroarch-oasis.cfg");
        File.WriteAllText(cfg, FriendPlay.Over(string.Join("\n",
            "network_cmd_enable = \"true\"", "network_cmd_port = \"55355\"", "video_fullscreen = \"true\"",
            "apply_cheats_after_load = \"true\"",   // the game's cheat list (cheats/<core>/<game>.cht) loads with it; the menu flips them by command
            "savestate_auto_save = \"true\"", "savestate_auto_load = \"" + (resume && !On("hardcore", false) ? "true" : "false") + "\"",   // (back to the spot, or from the start: "Continue where you left off?")
            "rewind_enable = \"" + (LightCores.Contains(Core) && On("rewind", true) ? "true" : "false") + "\"",
            "pause_nonactive = \"false\"", "video_driver = \"" + (Core == "ppsspp" ? "vulkan" : "glcore") + "\"" /* (PSP with glcore on a Wayland desktop: glewInit fails and RetroArch crashes, Steam Deck 2026-12-22) */, "input_shader_next = \"nul\"" /* (M: our Ctrl+Shift+M menu key, MenuKeyboard.cs) */, "video_shader_enable = \"true\"", "quit_press_twice = \"false\"", "config_save_on_exit = \"false\"",
            "desktop_menu_enable = \"false\"",   // (its Qt window for the desktop is built at every start of the Flathub one, never shown, and at times crashes it there: RetroArch 1.22.2 with Qt 6, seen 2026-12-27)
            ByKeys ? "input_screenshot = \"f8\"\ninput_audio_mute = \"f9\"\ninput_fps_toggle = \"f3\"\ninput_enable_hotkey = \"nul\"" : "",
            NoAudio ? "audio_enable = \"false\"" : "") + "\n" + string.Join("\n", PadSetup.RetroArchLines(Core)) + "\n" + string.Join("\n", PlayerLines) + "\n", Room?.Lines(Rom, Nick) ?? NetLines));   // + which pad each player is, + this player's saves
        // (PlayStation with a friend: the core keeps a few bytes it never wrote in its state. On Linux they are leftovers of other memory, other ones on each PC,
        // and RetroArch took the two for out of step at every check and sent the whole state again. This has the C library hand out zeros, as Windows does)
        var args = new List<string> { "run" }; if (Room is StepRoom) args.Add("--env=MALLOC_PERTURB_=255"); args.Add("org.libretro.RetroArch"); Room?.Going(); args.AddRange(Room?.Args(Rom, Nick) ?? NetArgs);
        args.AddRange(new[] { "-L", (Room as RaRoom)?.CorePath() ?? Path.Combine(RaDir, "cores", Core + "_libretro.so"), "--appendconfig", cfg }); args.AddRange((Room as RaRoom)?.Content(Rom) ?? new() { Rom });
        if (Environment.GetEnvironmentVariable("OASIS_TEST") == "1") args.AddRange(new[] { "--verbose", "--log-file", Path.Combine(Home, "ra.log") });
        Launch("flatpak", args.ToArray());
    }

    public override string? NotHere(string id) => id == "Disc" && Room is StepRoom { Host: false } ? StepRoom.NoDisc : id == "Disc" && Room is Ps2Room ? Ps2Room.NoDisc : Room != null && id is "Save" or "Load" or "Slot" or "Rewind" or "Fast" or "Restart" or "Cheats" or "Settings" ? Room is LinkRoom ? LinkPlay.NotNow : "Not while you play with a friend|مو متوفر وأنت تلعب مع صاحبك" : id == "Rewind" && !LightCores.Contains(Core) ? "Rewind is only on the 2D classics (NES, SNES, Game Boy, Sega 8 and 16-bit, MSX, Atari) and PS1|الترجيع بس في الأجهزة الكلاسيكية 2D (NES وSNES وجيم بوي وأجهزة سيجا القديمة وMSX وAtari) وPS1" : null;

    // paused by us: RetroArch 1.22 (Flathub) crashes when asked GET_STATUS, so its state is not asked, the toggle is counted here
    bool paused;
    public override bool Pause() { if (Room is null or LinkRoom && !paused)   /* (with a friend: never, the two would lose each other) */ { Send("PAUSE_TOGGLE"); paused = true; } return false; }
    public override void Resume() { if (paused) { Send("PAUSE_TOGGLE"); paused = false; } }
    public override void Do(string what)
    {
        if (Room != null && NotHere(what) != null) { Ui.Log($"{Name}: {what}: not with a friend"); return; }
        if (ByKeys) { KeyDo(what); return; }
        var cmd = what switch { "Save" => "SAVE_STATE", "Load" => "LOAD_STATE", "Fast" => "FAST_FORWARD", "Shot" => "SCREENSHOT", "Fps" => "FPS_TOGGLE", "Mute" => "MUTE", "Restart" => "RESET", "Close" => "QUIT", _ => "" };
        if (cmd != "") Send(cmd);
        if (what == "Disc") foreach (var c in new[] { "DISK_EJECT_TOGGLE", "DISK_NEXT", "DISK_EJECT_TOGGLE" }) { Send(c); Thread.Sleep(400); }   // (eject, the next disc, close the tray)
    }
    public override void Slot(int from, int to) { Send(to < from ? "STATE_SLOT_MINUS" : "STATE_SLOT_PLUS", Math.Abs(to - from)); Thread.Sleep(80); }
    public override void Rewind(bool on) { }
    public override void RewindTick() => Send("REWIND", log: false);   // counts for one frame, so it is sent every frame

    // picture settings of this game: RetroArch's own per-game files, like Launch.ps1 Apply-GameSettings
    public override void ApplySettings(Dictionary<string, string> mine)
    {
        gs = mine;
        if (!CoreDir.TryGetValue(Core, out var dirName)) return;
        var cd = Path.Combine(RaDir, "config", dirName); var name = Path.GetFileNameWithoutExtension(Rom);
        var gcfg = Path.Combine(cd, name + ".cfg"); var gsp = Path.Combine(cd, name + ".slangp");
        mine.TryGetValue("aspect", out var aspect); mine.TryGetValue("shader", out var shader);
        // this game's own settings over everything else (aspect ratio, rewind, less input delay, sharp pixels, hardcore, frame counter)
        var cfgText = GameSetting.RaCfg(mine, true, "\n");
        if (cfgText != "") { Directory.CreateDirectory(cd); File.WriteAllText(gcfg, cfgText); }
        else if (File.Exists(gcfg) && GameSetting.RaOurs(File.ReadAllText(gcfg))) File.Delete(gcfg);   // only ours
        GameSetting.WriteRaOpt(cd, name, GameSetting.RaOpt(Core, mine), "\n");   // N64, Dreamcast, 3DS: resolution, 16:9
        if (shader != null) { Directory.CreateDirectory(cd); File.WriteAllText(gsp, $"#reference \"/app/share/libretro/shaders/shaders_slang/{GameSetting.RaShader(shader)}\"\n"); }
        else if (File.Exists(gsp) && File.ReadAllText(gsp).StartsWith("#reference \"/app/share/libretro/shaders/shaders_slang/")) File.Delete(gsp);   // only ours
        Ui.Log("game settings: " + (mine.Count == 0 ? "setup" : string.Join(", ", mine.Select(kv => kv.Key + "=" + kv.Value))));
    }

    public static void Command(string cmd) { Send(cmd); Thread.Sleep(120); }
    internal static void Send(string cmd, int times = 1, bool log = true)
    {
        try { using var u = new UdpClient(); var d = Encoding.ASCII.GetBytes(cmd); for (int i = 0; i < times; i++) { u.Send(d, d.Length, "127.0.0.1", 55355); if (times > 1) Thread.Sleep(60); } }
        catch (Exception e) { Ui.Log("ra " + cmd + ": " + e.Message); }
        if (log) Ui.Log("ra " + cmd + (times > 1 ? " x" + times : ""));
    }
}

/// a PlayStation 2 game with a friend, each on their own PC (Ps2Play.cs), and Game Boy Advances joined on this one (LinkPlay.cs): the RetroArch fetched for that, not the player's
public class KitRetroArch : RetroArch
{
    public override void Start(int slot, bool resume = false)
    {
        var room = (RaRoom)Room!; Directory.CreateDirectory(OurDir); var cfg = Path.Combine(OurDir, "retroarch-ps2.cfg");
        File.WriteAllText(cfg, string.Join("\n", PadSetup.RetroArchLines("").Concat(room is LinkRoom ? new[] { "video_driver = \"glcore\"" } : Array.Empty<string>()).Concat(room.Lines(Rom, Nick)).Concat(NoAudio ? new[] { "audio_enable = \"false\"" } : Array.Empty<string>())) + "\n");
        room.Going(); Launch(OnlineKit.Ps2Exe, room.Args(Rom, Nick).Concat(room.Start(cfg)).ToArray());
    }
}

// ---------------- emulators driven by their keyboard shortcuts ----------------
public abstract class KeysEmulator : Emulator
{
    protected string PauseKey = "", SaveKey = "", LoadKey = "", SlotNextKey = "", SlotPrevKey = "", RewindKey = "", FastKey = "", ShotKey = "", RestartKey = "", MuteKey = "", FpsKey = "", DiscKey = "";
    public override void Prepare() => Keyboard.Open();
    /// keys go to the window in front: after our menu, the game window gets the keyboard back first
    public override void Refocus() { if (Proc != null) { Desktop.Focus(Tree()); Thread.Sleep(300); } }
    // frozen while the menu is open (like Windows), so it does not read the controller under it. Not the pause key: it only
    // flips pause on and off, so a game paused already, or a key that went to another window, came back the wrong way round.
    bool frozen;
    public override bool Pause() { Freeze(true); return false; }
    public override void Resume() { Freeze(false); }
    protected void Freeze(bool on)
    {
        if (on == frozen) return; frozen = on;
        foreach (var p in Tree()) kill(p, on ? 19 /*SIGSTOP*/ : 18 /*SIGCONT*/);
        Ui.Log($"{Name}: " + (on ? "frozen" : "let go"));
    }
    public override void Do(string what)
    {
        if (frozen && what != "Close") { Freeze(false); Thread.Sleep(150); }   // a frozen emulator takes no keys: let it go first (like Windows)
        switch (what)
        {
            case "Save": Keyboard.Tap(SaveKey); break;
            case "Load": Keyboard.Tap(LoadKey); break;
            case "Fast": if (FastHold) { fastDown = !fastDown; Keyboard.Key(FastKey, fastDown); } else Keyboard.Tap(FastKey); break;   // (Dolphin: held until turned off)
            case "Shot": Keyboard.Tap(ShotKey); break;
            case "Disc": Keyboard.Tap(DiscKey); break;
            case "Fps": Keyboard.Tap(FpsKey); break;
            case "Mute": Keyboard.Tap(MuteKey); break;
            case "Restart": Keyboard.Tap(RestartKey); break;
            case "Close": Freeze(false); LetGoFast(); Terminate(); break;
        }
        Ui.Log($"{Name}: {what}");
    }
    /// Dolphin unlocks the speed only while its key is held: Frame Unlock keeps the key down until it is chosen again, or the game closes
    protected bool FastHold; bool fastDown;
    void LetGoFast() { if (fastDown) { Keyboard.Key(FastKey, false); fastDown = false; } }
    public override void Slot(int from, int to) { if (frozen) { Freeze(false); Thread.Sleep(150); } for (int i = from; i != to; i += to > from ? 1 : -1) Keyboard.Tap(to > from ? SlotNextKey : SlotPrevKey); }
    /// a slot the emulator kept from the last game, back to its first (the menu starts at slot 1)
    protected static void FirstSlot(string file, string key)
    {
        try { if (!File.Exists(file)) return; var t = File.ReadAllText(file); var n = Regex.Replace(t, $@"(?m)^({key}\s*=\s*)\d+", "${1}0"); if (n != t) File.WriteAllText(file, n); }
        catch (Exception e) { Ui.Log("save slot: " + e.Message); }
    }
    public override void Rewind(bool on) => Keyboard.Key(RewindKey, on);
    /// why a row is greyed out: this emulator's own words, else "not available" (like Windows: a row without a key is greyed)
    protected readonly Dictionary<string, string> Hints = new();
    public override string? NotHere(string id)
    {
        if (id == "Fps" && FpsCounter.Ready) return null;   // our own counter, in every emulator
        string key = id switch { "Save" => SaveKey, "Load" => LoadKey, "Slot" => SlotNextKey, "Rewind" => RewindKey, "Fast" => FastKey, "Shot" => ShotKey, "Fps" => FpsKey, "Mute" => MuteKey, "Restart" => RestartKey, "Disc" => DiscKey, _ => "x" };
        return key != "" ? null : Hints.TryGetValue(id, out var h) ? h : NotAvailable;
    }

    // ---- the emulator's settings.ini: a game's own settings for this run, put back when it closes (like Launch.ps1 Edit-GameFile / Undo-GameSettings)
    protected string Ini = ""; readonly Dictionary<string, string> before = new();
    protected void EditIni(Func<string, string> fn) => EditFile(Ini, fn);
    protected void EditFile(string f, Func<string, string> fn)
    {
        if (!File.Exists(f)) return;
        if (!before.ContainsKey(f)) before[f] = File.ReadAllText(f);
        File.WriteAllText(f, fn(File.ReadAllText(f)));
    }
    /// a setting that stays (not put back when the game closes; the kept copy gets it too)
    protected void EditFileKept(string f, Func<string, string> fn)
    {
        if (!File.Exists(f)) return; var t = File.ReadAllText(f); var n = fn(t); if (n != t) File.WriteAllText(f, n);
        if (before.TryGetValue(f, out var b)) before[f] = fn(b);
    }
    public override void Finish() { LetGoFast(); if (before.Count > 0) { Thread.Sleep(500); foreach (var (f, t) in before) File.WriteAllText(f, t); Ui.Log("game settings: put back"); before.Clear(); } }
    protected static string SetKey(string t, string section, string key, string val)
    {
        var m = Regex.Match(t, $@"(?ms)^\[{Regex.Escape(section)}\]\s*\n(.*?)(?=^\[|\z)");
        if (!m.Success) return t.TrimEnd() + $"\n\n[{section}]\n{key} = {val}\n";
        var body = m.Groups[1].Value;
        var nb = Regex.IsMatch(body, $@"(?m)^{Regex.Escape(key)}\s*=") ? Regex.Replace(body, $@"(?m)^{Regex.Escape(key)}\s*=.*$", $"{key} = {val}") : $"{key} = {val}\n" + body;
        return t[..m.Groups[1].Index] + nb + t[(m.Groups[1].Index + m.Groups[1].Length)..];
    }
}

public class DuckStation : KeysEmulator
{
    static string Exe => Paths.Emu("DuckStation.AppImage");
    public DuckStation()
    {
        // the keys of DuckStation's [Hotkeys] (same settings as Windows)
        PauseKey = "space"; SaveKey = "f2"; LoadKey = "f4"; SlotNextKey = "f7"; SlotPrevKey = "f6"; RewindKey = "r";
        FastKey = "f12"; ShotKey = "f10"; RestartKey = "f9"; MuteKey = "f8"; DiscKey = "escape"; Hints["Fps"] = FpsOn;
        Ini = Path.Combine(Home, ".local/share/duckstation/settings.ini");
    }
    public override void Start(int slot, bool resume = false) { if (resume) Launch(Exe, "-batch", "-fullscreen", "-resume", "--", Rom); else Launch(Exe, "-batch", "-fullscreen", "--", Rom); }
    public override void ApplySettings(Dictionary<string, string> mine)
    {
        mine.TryGetValue("res", out var res); mine.TryGetValue("wide", out var wide); mine.TryGetValue("shader", out var shader); mine.TryGetValue("hardcore", out var hc); mine.TryGetValue("fps", out var fps);
        if (mine.Count == 0) return;
        EditIni(t =>
        {
            if (hc != null) t = SetKey(t, "Cheevos", "ChallengeMode", hc == "on" ? "true" : "false");
            if (mine.ContainsKey(TexPacks.Key)) t = SetKey(t, "TextureReplacements", "EnableTextureReplacements", "false");
            if (fps != null) t = SetKey(t, "Display", "ShowFPS", fps == "on" && !FpsCounter.Ready ? "true" : "false");
            if (res != null) t = SetKey(t, "GPU", "ResolutionScale", new Dictionary<string, string> { ["handheld"] = "4", ["desktop"] = "8", ["high"] = "9" }[res]);
            if (wide != null) { t = SetKey(t, "GPU", "WidescreenHack", wide == "on" ? "true" : "false"); t = SetKey(t, "Display", "AspectRatio", wide == "on" ? "16:9" : "Auto (Game Native)"); }
            if (shader != null) { t = SetKey(t, "PostProcessing", "Enabled", shader == "crt" ? "true" : "false"); if (shader == "crt") { t = SetKey(t, "PostProcessing", "StageCount", "1"); t = SetKey(t, "PostProcessing", "Stage1", "crt-lottes"); } }   // the old TV look: DuckStation's own CRT shader
            return t;
        });
        Ui.Log("game settings: " + string.Join(", ", mine.Select(kv => kv.Key + "=" + kv.Value)));
    }
}

public class Pcsx2 : KeysEmulator
{
    static string Exe => Paths.Emu("PCSX2.AppImage");
    int slot = 1;
    public Pcsx2()
    {
        // the keys of PCSX2's [Hotkeys] (same settings as Windows); no rewind, mute or restart key there
        PauseKey = "space"; SaveKey = "f2"; LoadKey = "f4"; SlotNextKey = "f7"; SlotPrevKey = "f6"; FastKey = "tab"; ShotKey = "f8"; DiscKey = "escape";
        Hints["Rewind"] = NoRewind; Hints["Fps"] = FpsOn; Hints["Mute"] = NoMute; Hints["Restart"] = NoRestart;
        Ini = Path.Combine(Home, ".config/PCSX2/inis/PCSX2.ini");
    }
    /// resume: the state just saved in the current slot (PCSX2 has no "resume" switch)
    public override void Start(int slot, bool resume = false)
    {
        this.slot = slot;
        // a game of several discs as an .m3u (EmuDeck keeps them so, the discs in .hidden): PCSX2 opens no playlist, so its first disc
        // (the list shows the .m3u; the same as Windows: Launch.ps1 First-Disc)
        var rom = Rom.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase) && Setup.GameScan.FirstOfM3u(Rom) is { } d1 && File.Exists(d1) ? d1 : Rom;
        EditFileKept(Ini, t => SetKey(t, "EmuCore", "SaveStateOnShutdown", "true"));   // its spot kept when the game is closed (like Windows)
        if (resume && Spot is { } sp) { Spot = null; Launch(Exe, "-batch", "-fullscreen", "-statefile", sp, "--", rom); }
        else if (resume) Launch(Exe, "-batch", "-fullscreen", "-state", slot.ToString(), "--", rom); else Launch(Exe, "-batch", "-fullscreen", "--", rom);
    }
    public override void ApplySettings(Dictionary<string, string> mine)
    {
        mine.TryGetValue("res", out var res); mine.TryGetValue("wide", out var wide); mine.TryGetValue("shader", out var shader); mine.TryGetValue("hardcore", out var hc); mine.TryGetValue("fps", out var fps);
        if (mine.Count == 0) return;
        EditIni(t =>
        {
            if (hc != null) t = SetKey(t, "Achievements", "ChallengeMode", hc == "on" ? "true" : "false");
            if (mine.ContainsKey(TexPacks.Key)) t = SetKey(t, "EmuCore/GS", "LoadTextureReplacements", "false");
            if (fps != null) t = SetKey(t, "EmuCore/GS", "OsdShowFPS", fps == "on" && !FpsCounter.Ready ? "true" : "false");
            if (res != null) t = SetKey(t, "EmuCore/GS", "upscale_multiplier", new Dictionary<string, string> { ["handheld"] = "2", ["desktop"] = "5", ["high"] = "6" }[res]);
            // 16:9 also sets the picture shape: a game with its own 16:9 choice (I-Ninja) has no patch, and PCSX2 kept showing it at 4:3
            if (wide != null) { t = SetKey(t, "EmuCore", "EnableWideScreenPatches", wide == "on" ? "true" : "false"); t = SetKey(t, "EmuCore/GS", "AspectRatio", wide == "on" ? "16:9" : "Auto 4:3/3:2"); }
            if (shader != null) t = SetKey(t, "EmuCore/GS", "TVShader", new Dictionary<string, string> { ["off"] = "0", ["scanlines"] = "1", ["crt"] = "5" }[shader]);   // PCSX2's TV shaders (5 = Lottes CRT)
            return t;
        });
        Ui.Log("game settings: " + string.Join(", ", mine.Select(kv => kv.Key + "=" + kv.Value)));
    }
}
public class Dolphin : KeysEmulator
{
    const string App = "org.DolphinEmu.dolphin-emu";
    static string Data => Path.Combine(Home, ".var/app", App, "data/dolphin-emu");
    public Dolphin()
    {
        // the keys of Dolphin's Hotkeys.ini (same settings as Windows); no rewind
        PauseKey = "f10"; SaveKey = "f2"; LoadKey = "f4"; SlotNextKey = "f7"; SlotPrevKey = "f6"; FastKey = "tab"; ShotKey = "f9"; RestartKey = "home"; MuteKey = "f8"; FastHold = true;
        Hints["Rewind"] = NoRewind; Hints["Fps"] = FpsOn;
        Ini = Path.Combine(Home, ".var/app", App, "config/dolphin-emu/GFX.ini");
    }
    /// a game with a friend: its room, and the name shown there
    public FriendRoom? Room; public string Nick = "";
    /// (both PCs play the same moment: nothing that changes it on this one only)
    public override string? NotHere(string id) => Room != null && id is "Save" or "Load" or "Slot" or "Rewind" or "Fast" or "Restart" or "Cheats" or "Settings" ? "Not while you play with a friend|مو متوفر وأنت تلعب مع صاحبك" : base.NotHere(id);
    public override void Do(string what) { if (NotHere(what) != null) { Ui.Log($"{Name}: {what}: not with a friend"); return; } base.Do(what); }
    public override bool Pause() { if (Room == null) return base.Pause(); Room.Hold(true); return false; }
    public override void Resume() { if (Room == null) base.Resume(); else Room.Hold(false); }
    /// resume: the newest save state from the last 2 minutes (like Windows Get-FreshState)
    public override void Start(int slot, bool resume = false)
    {
        if (Room is { } r)   // (with a friend, each on their own PC: DolphinPlay.cs)
        {
            var a = new List<string> { "run", "--filesystem=" + DolphinPlay.Shared }; a.AddRange(r.Env(Rom).Select(e => $"--env={e.Key}={e.Value}")); a.Add(App); a.AddRange(r.Args(Rom, Nick));
            r.Going(); Launch("flatpak", a.ToArray()); return;
        }
        var args = new List<string> { "run", App, "-b", "-e", Rom };
        if (resume)
        {
            var st = new DirectoryInfo(Path.Combine(Data, "StateSaves"));
            var fresh = st.Exists ? st.GetFiles("*.s??").Where(x => x.LastWriteTime > DateTime.Now.AddMinutes(-2)).OrderByDescending(x => x.LastWriteTime).FirstOrDefault() : null;
            if (fresh != null) { args.Add("-s"); args.Add(fresh.FullName); Ui.Log("resume from " + fresh.Name); }
        }
        Launch("flatpak", args.ToArray());
    }
    public override void ApplySettings(Dictionary<string, string> mine)
    {
        mine.TryGetValue("res", out var res); mine.TryGetValue("wide", out var wide); mine.TryGetValue("hardcore", out var hc); mine.TryGetValue("fps", out var fps);
        if (mine.Count == 0) return;
        EditIni(t =>
        {
            if (res != null) t = SetKey(t, "Settings", "InternalResolution", new Dictionary<string, string> { ["handheld"] = "2", ["desktop"] = "4", ["high"] = "6" }[res]);
            if (wide != null) t = SetKey(t, "Settings", "wideScreenHack", wide == "on" ? "True" : "False");
            if (fps != null) t = SetKey(t, "Settings", "ShowFPS", fps == "on" && !FpsCounter.Ready ? "True" : "False");
            if (mine.ContainsKey(TexPacks.Key)) t = SetKey(t, "Settings", "HiresTextures", "False");
            return t;
        });
        if (hc != null) EditFile(Path.Combine(Home, ".var/app", App, "config/dolphin-emu/RetroAchievements.ini"), t => SetKey(t, "Achievements", "HardcoreEnabled", hc == "on" ? "True" : "False"));
        Ui.Log("game settings: " + string.Join(", ", mine.Select(kv => kv.Key + "=" + kv.Value)));
    }
}
/// a Nintendo 64 game with a friend, each on their own PC (N64Play.cs): only then; a game played alone is RetroArch's
public class Gopher64 : KeysEmulator
{
    public FriendRoom Room = null!; public string Nick = ""; string res = "", wide = ""; protected virtual string Exe => OnlineKit.N64Exe;
    public Gopher64()
    {
        Hints["Fps"] = FpsOn; Hints["Mute"] = NoMute;
    }
    /// (both PCs play the same moment, as Dolphin's)
    public override string? NotHere(string id) => id is "Save" or "Load" or "Slot" or "Rewind" or "Fast" or "Restart" or "Cheats" or "Settings" ? "Not while you play with a friend|مو متوفر وأنت تلعب مع صاحبك" : base.NotHere(id);
    public override void Do(string what) { if (NotHere(what) != null) { Ui.Log($"{Name}: {what}: not with a friend"); return; } base.Do(what); }
    /// (never frozen: the friend's side would give it up after five seconds. The game goes on under the menu)
    public override bool Pause() => false;
    public override void Resume() { }
    public override void ApplySettings(Dictionary<string, string> mine) { res = mine.GetValueOrDefault("res", ""); wide = mine.GetValueOrDefault("wide", ""); }
    public override void Start(int slot, bool resume = false)
    {
        Room.Wide = wide; Room.Prepare(Rom, Pads.LeaderPad() is { } p ? Pads.PathOf(p) : "", res);
        foreach (var (k, x) in Room.Env(Rom)) Env[k] = x;
        var a = Room.Args(Rom, Nick); Room.Going(); Launch(Exe, a.ToArray());
    }
    public override void Finish() => Room.Done(Rom);
}
/// a PSP game's own online, with people anywhere (PspNet.cs): PPSSPP itself
public class PspNetEmu : Gopher64
{
    public PspNetEmu() { ShotKey = "f8"; MuteKey = "f9"; Hints.Remove("Mute"); }
    protected override string Exe => OnlineKit.PpssppExe;
    public override string? NotHere(string id) => base.NotHere(id) is { } n ? n.StartsWith("Not while you play with") ? "Not while you play online|مو متوفر وأنت تلعب أونلاين" : n : null;
}
/// the same for a 3DS game (ThreeDsPlay.cs): Azahar itself
public class AzaharOwn : Gopher64
{
    public AzaharOwn() { MuteKey = "ctrl+m"; Hints.Remove("Mute"); Dir = OnlineKit.AzaharHome; }
    protected override string Exe => OnlineKit.AzaharExe;
}
/// the same for a Dreamcast game (DreamcastPlay.cs): Flycast itself
public class FlycastNet : Gopher64
{
    public FlycastNet() { ShotKey = "f8"; }
    protected override string Exe => OnlineKit.FlycastExe;
}
public class Rpcs3 : KeysEmulator
{
    static string Exe => Paths.Emu("RPCS3.AppImage");
    public Rpcs3() { Hints["Cheats"] = "PS3: no cheats, only performance patches|PS3: ما فيه أكواد غش، بس باتشات أداء"; }   // no keys: frozen under the menu, like Windows
    public static string? User;   // this player's PS3 user (Players.Apply; main: 00000001)
    public override void Start(int slot, bool resume = false) { if (User != null) Launch(Exe, "--user-id", User, "--no-gui", Rom); else Launch(Exe, "--no-gui", Rom); }
}

public class Cemu : KeysEmulator
{
    static string Exe => Paths.Emu("Cemu.AppImage");
    public Cemu()
    {
        ShotKey = "f12";
        foreach (var k in new[] { "Save", "Load", "Slot" }) Hints[k] = NoStates;
        Hints["Rewind"] = NoRewind; Hints["Fast"] = "Cemu has no fast forward|Cemu ما فيه تسريع"; Hints["Fps"] = FpsOn; Hints["Mute"] = NoMute; Hints["Restart"] = NoRestart;
    }
    // full screen: on Linux our menu covers full-screen games too (on Windows Cemu's own full screen hid it)
    public override void Start(int slot, bool resume = false) => Launch(Exe, "-f", "-g", Rom);
}

/// Xbox (xemu), Xbox 360 (Xenia) and PS Vita (Vita3K): how each game is started is worked out right before (NewConsoles.cs)
public class NewConsole : KeysEmulator
{
    public NewConsoles.Ready? Set; string res = "";
    /// an Xbox or PS Vita game with a friend, each on their own PC (XboxPlay.cs, VitaPlay.cs)
    public FriendRoom? Room;
    public override string? NotHere(string id) => Room != null && id is "Save" or "Load" or "Slot" or "Rewind" or "Fast" or "Restart" or "Cheats" or "Settings" ? "Not while you play with a friend|مو متوفر وأنت تلعب مع صاحبك" : base.NotHere(id);
    public override void Do(string what) { if (NotHere(what) != null) { Ui.Log($"{Name}: {what}: not with a friend"); return; } base.Do(what); }
    /// (with a friend never frozen: the game would lose the other consoles. It goes on under the menu)
    public override bool Pause() => Room == null && base.Pause();
    public override void Resume() { if (Room == null) base.Resume(); }
    string Exe => Paths.Emu(Name switch { "xemu" => "xemu.AppImage", "xenia" => "Xenia.AppImage", _ => "Vita3K.AppImage" });
    public NewConsole(string name)
    {
        ShotKey = "f12"; if (name == "xemu") RestartKey = "ctrl+r"; else Hints["Restart"] = NoRestart;
        foreach (var k in new[] { "Save", "Load", "Slot" }) Hints[k] = NoStates;
        Hints["Rewind"] = NoRewind; Hints["Fast"] = "This emulator has no fast forward|المحاكي هذا ما فيه تسريع"; Hints["Fps"] = FpsOn; Hints["Mute"] = NoMute;
    }
    public override void ApplySettings(Dictionary<string, string> mine) => res = mine.GetValueOrDefault("res", "");
    /// (a Vita game's installation takes minutes: the first time away from the screen's thread, Launcher.cs Go)
    public void Ready(Action<string, string> say)
    {
        var who = OasisPlay.Players.Current(); var on = Pads.Order is { Length: > 0 } o ? o.Select(id => Pads.List.FirstOrDefault(p => p.Id == id)).Where(p => p != null).Select(p => p!).ToList() : Pads.List.ToList();
        Set = NewConsoles.Prepare(Name, Rom, who, on.Select(p => p.Guid).ToList(), on.Select(p => p.Mapping).ToList(), res, Pads.MenuMode(Pads.LeaderPad()) == "home", say, m => Ui.Log(m));
    }
    bool started;
    public override void Start(int slot, bool resume = false)
    {
        if (Set == null || started) { NewConsoles.Done(Set, m => Ui.Log(m)); Ready((_, _) => { }); } started = true;
        foreach (var (k, x) in Set!.Env) Env[k] = x;
        if (Room == null && Name == "vita3k") VitaRoom.Back();   // (a game with a friend that was cut off)
        if (Room is { } r && Set.WhyEn == "") { r.Prepare(Rom, "", res); var a = r is VitaRoom ? Set.Args : r.Args(Rom, ""); r.Going(); Launch(Exe, a.ToArray()); return; }
        Launch(Exe, Set.Args.ToArray());
    }
    public override void Finish() { NewConsoles.Done(Set, m => Ui.Log(m)); Room?.Done(Rom); }
}

/// the Switch emulator: Lichii, the same as on Windows (its Linux AppImage from github.com/zortos293/Lichii)
public class Lichii : KeysEmulator
{
    public string App = "Lichii.AppImage";   // Fritchii (picked for a game in Game files): a Lichii made for Zelda: Ocarina of Time
    string Exe => Paths.Emu(App);
    public Lichii()
    {
        PauseKey = "f4"; FastKey = "ctrl+u"; ShotKey = "ctrl+p"; RestartKey = "f6"; FpsKey = "ctrl+v"; MuteKey = "ctrl+m";
        foreach (var k in new[] { "Save", "Load", "Slot" }) Hints[k] = NoStates;
        Hints["Rewind"] = NoRewind;
        Ini = Path.Combine(Home, ".config/lichii/qt-config.ini");
        Env["QT_QPA_PLATFORM"] = "xcb";   // X11: Lichii warns about Wayland and asks at every start
    }
    /// a game with a friend, each on their own PC (SwitchPlay.cs)
    public FriendRoom? Room; public string Nick = "";
    public override string? NotHere(string id) => Room != null && id is "Save" or "Load" or "Slot" or "Rewind" or "Fast" or "Restart" or "Cheats" or "Settings" ? "Not while you play with a friend|مو متوفر وأنت تلعب مع صاحبك" : base.NotHere(id);
    public override void Do(string what) { if (NotHere(what) != null) { Ui.Log($"{Name}: {what}: not with a friend"); return; } base.Do(what); }
    /// (with a friend never frozen: the game would lose the other console after a few seconds. It goes on under the menu)
    public override bool Pause() => Room == null && base.Pause();
    public override void Resume() { if (Room == null) base.Resume(); }
    public override void Start(int slot, bool resume = false)
    {
        if (Room is not { } r) { LichiiRoom.Back(); Launch(Exe, "-f", "-g", Rom); return; }   // (Back: a game with a friend that was cut off)
        foreach (var (k, x) in r.Env(Rom)) Env[k] = x;
        var a = r.Args(Rom, Nick); r.Going(); Launch(Exe, a.ToArray());
    }
    public override void Finish() => Room?.Done(Rom);
    public override void ApplySettings(Dictionary<string, string> mine)
    {
        if (!mine.TryGetValue("res", out var res)) return;
        EditIni(t => Regex.Replace(Regex.Replace(t, @"(?m)^resolution_setup\\default=[^\n]*", @"resolution_setup\default=false"), @"(?m)^resolution_setup=[^\n]*", "resolution_setup=" + new Dictionary<string, string> { ["handheld"] = "3", ["desktop"] = "5", ["high"] = "6" }[res]));
        Ui.Log($"game settings: res={res}");
    }
}
/// PSP: the PPSSPP program (picked for a game in Game files instead of RetroArch's core); its keys set in controls.ini by Guard (same as Windows)
public class Ppsspp : KeysEmulator
{
    static string Exe => Paths.Emu("PPSSPP.AppImage");
    public Ppsspp()
    {
        PauseKey = "f10"; SaveKey = "f2"; LoadKey = "f4"; SlotNextKey = "f7"; SlotPrevKey = "f6"; FastKey = "tab"; ShotKey = "f8"; RestartKey = "h"; MuteKey = "f9";
        Hints["Rewind"] = NoRewind; Hints["Fps"] = FpsOn;
        Ini = Path.Combine(Home, ".config/ppsspp/PSP/SYSTEM/ppsspp.ini");
    }
    public override void Start(int slot, bool resume = false)
    {
        try { File.Delete(Path.Combine(Home, ".config/ppsspp/PSP/SYSTEM/FailedGraphicsBackends.txt")); } catch { }   // a start cut short asks about the graphics next time: not for a normal start
        FirstSlot(Ini, "StateSlot"); Launch(Exe, "--fullscreen", Rom);
    }
    public override void ApplySettings(Dictionary<string, string> mine)
    {
        mine.TryGetValue("res", out var res); bool noTex = mine.ContainsKey(TexPacks.Key); if (res == null && !noTex) return;
        EditIni(t =>
        {
            if (res != null) t = SetKey(t, "Graphics", "InternalResolution", new Dictionary<string, string> { ["handheld"] = "3", ["desktop"] = "6", ["high"] = "8" }[res]);
            return noTex ? SetKey(t, "Graphics", "ReplaceTextures", "False") : t;
        });
        Ui.Log($"game settings: res={res}{(noTex ? ", textures=off" : "")}");
    }
}
/// DS: the melonDS program (picked for a game in Game files); save / load state are its own Shift+F1 / F1, the rest set in melonDS.toml by Guard
public class MelonDs : KeysEmulator
{
    static string Exe => Paths.Emu("melonDS.AppImage");
    public MelonDs()
    {
        PauseKey = "p"; SaveKey = "shift+f1"; LoadKey = "f1"; FastKey = "tab"; RestartKey = "h";
        Hints["Slot"] = "melonDS here keeps one save state per game|melonDS هنا يحفظ مكان واحد لكل لعبة"; Hints["Rewind"] = NoRewind; Hints["Mute"] = NoMute;
        Hints["Fps"] = "melonDS has no FPS counter|melonDS ما فيه عداد فريمات"; Hints["Shot"] = "melonDS has no screenshot key|melonDS ما فيه زر صورة شاشة";
    }
    public override void Start(int slot, bool resume = false) { Setup.EmuDirs.SyncDsSave(Rom, standalone: true); Launch(Exe, "-f", Rom); }
}
/// Dreamcast: the Flycast program (picked for a game in Game files); its keys in mappings/SDL_Keyboard.cfg by Guard
public class Flycast : KeysEmulator
{
    static string Exe => Paths.Emu("Flycast.AppImage");
    public Flycast()
    {
        PauseKey = "f10"; SaveKey = "f2"; LoadKey = "f4"; SlotNextKey = "f7"; SlotPrevKey = "f6"; FastKey = "tab"; ShotKey = "f8";
        Hints["Rewind"] = NoRewind; Hints["Fps"] = FpsOn; Hints["Mute"] = NoMute; Hints["Restart"] = NoRestart;
    }
    public override void Start(int slot, bool resume = false) { FirstSlot(Path.Combine(Home, ".config/flycast/emu.cfg"), @"Dreamcast\.SavestateSlot"); Launch(Exe, Rom); }
}
/// a virtual keyboard (Linux uinput) for emulator shortcuts; registered as a USB keyboard, which the desktop (KWin) takes keys from
public static class Keyboard
{
    static readonly Dictionary<string, int> Codes = new()
    {
        ["escape"] = 1, ["tab"] = 15, ["space"] = 57, ["enter"] = 28, ["ctrl"] = 29, ["shift"] = 42, ["alt"] = 56,
        ["f1"] = 59, ["f2"] = 60, ["f3"] = 61, ["f4"] = 62, ["f5"] = 63, ["f6"] = 64, ["f7"] = 65, ["f8"] = 66, ["f9"] = 67, ["f10"] = 68, ["f11"] = 87, ["f12"] = 88,
        ["home"] = 102, ["pageup"] = 104, ["pagedown"] = 109, ["end"] = 107,
        ["a"] = 30, ["b"] = 48, ["c"] = 46, ["d"] = 32, ["e"] = 18, ["f"] = 33, ["g"] = 34, ["h"] = 35, ["i"] = 23, ["j"] = 36, ["k"] = 37, ["l"] = 38, ["m"] = 50,
        ["n"] = 49, ["o"] = 24, ["p"] = 25, ["q"] = 16, ["r"] = 19, ["s"] = 31, ["t"] = 20, ["u"] = 22, ["v"] = 47, ["w"] = 17, ["x"] = 45, ["y"] = 21, ["z"] = 44,
    };
    static int fd = -1;
    [DllImport("libc", SetLastError = true)] static extern int open(string path, int flags);
    [DllImport("libc", SetLastError = true)] static extern int ioctl(int fd, ulong req, int arg);
    [DllImport("libc", SetLastError = true)] static extern int ioctl(int fd, ulong req, byte[] arg);
    [DllImport("libc", SetLastError = true)] static extern nint write(int fd, byte[] buf, nint n);

    public static bool Open()
    {
        if (fd >= 0) return true;
        if (!OperatingSystem.IsLinux()) return false;
        int f = open("/dev/uinput", 1 | 0x800 /*O_WRONLY|O_NONBLOCK*/); if (f < 0) { Ui.Log("keyboard: cannot open /dev/uinput (" + Marshal.GetLastWin32Error() + ")"); return false; }
        ioctl(f, 0x40045564 /*UI_SET_EVBIT*/, 1 /*EV_KEY*/);
        foreach (var k in Codes.Values.Distinct()) ioctl(f, 0x40045565 /*UI_SET_KEYBIT*/, k);
        var setup = new byte[92];   // struct uinput_setup: input_id (bustype, vendor, product, version), name[80], ff_effects_max
        BitConverter.GetBytes((ushort)0x03 /*BUS_USB: KWin ignores BUS_VIRTUAL keyboards*/).CopyTo(setup, 0); BitConverter.GetBytes((ushort)0x1209).CopyTo(setup, 2); BitConverter.GetBytes((ushort)0x0A51).CopyTo(setup, 4); BitConverter.GetBytes((ushort)1).CopyTo(setup, 6);
        Encoding.ASCII.GetBytes("Oasis Play keys").CopyTo(setup, 8);
        if (ioctl(f, 0x405c5503 /*UI_DEV_SETUP*/, setup) < 0 || ioctl(f, 0x5501 /*UI_DEV_CREATE*/, 0) < 0) { Ui.Log("keyboard: setup failed"); return false; }
        fd = f; Ui.Log("keyboard: ready");
        return true;
    }
    static void Ev(int type, int code, int value)
    {
        var e = new byte[24]; BitConverter.GetBytes((ushort)type).CopyTo(e, 16); BitConverter.GetBytes((ushort)code).CopyTo(e, 18); BitConverter.GetBytes(value).CopyTo(e, 20);
        write(fd, e, e.Length);
    }
    /// "f2", "ctrl+u"
    public static void Key(string keys, bool down)
    {
        if (keys == "" || !Open()) return;
        var parts = keys.Split('+'); if (!down) Array.Reverse(parts);
        foreach (var p in parts) if (Codes.TryGetValue(p, out var c)) { Ev(1, c, down ? 1 : 0); Ev(0, 0, 0); }
    }
    public static void Tap(string keys) { if (keys == "") return; Key(keys, true); Thread.Sleep(60); Key(keys, false); Thread.Sleep(40); }
}

/// the desktop's window manager (KDE's KWin): bring a program's window to the front with the keyboard
public static class Desktop
{
    public static void Focus(List<int> pids)
    {
        try
        {
            var js = Path.Combine(Path.GetTempPath(), "oasis-focus.js");
            File.WriteAllText(js, $"const p = [{string.Join(",", pids)}]; let pick = null; for (const w of workspace.windowList()) if (p.includes(w.pid) && (w.normalWindow || w.dialog) && (!pick || !pick.dialog)) pick = w; if (pick) workspace.activeWindow = pick;\n");   // a question window (dialog) first: the keys are for it
            string Call(string path, string method, params string[] a)
            {
                var psi = new ProcessStartInfo("gdbus") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                foreach (var x in new[] { "call", "--session", "--dest", "org.kde.KWin", "--object-path", path, "--method", method }.Concat(a)) psi.ArgumentList.Add(x);
                using var p = Process.Start(psi)!; var o = p.StandardOutput.ReadToEnd(); p.WaitForExit(2000); return o;
            }
            Call("/Scripting", "org.kde.kwin.Scripting.unloadScript", "oasis-focus");
            var id = Regex.Match(Call("/Scripting", "org.kde.kwin.Scripting.loadScript", js, "oasis-focus"), @"-?\d+").Value;
            Call("/Scripting/Script" + id, "org.kde.kwin.Script.run");
            Call("/Scripting", "org.kde.kwin.Scripting.unloadScript", "oasis-focus");
            Ui.Log($"focus: window of {pids.FirstOrDefault()}");
        }
        catch (Exception e) { Ui.Log("focus: " + e.Message); }
    }

    // ---- the game on the screen Oasis Play is on (two screens: the emulator opened on the other one, as Lichii did, 2026-12-12)
    const string ScreenJs = @"
const ws = workspace;
const all = () => ws.windowList ? ws.windowList() : ws.clientList();
const outOf = w => w.output !== undefined ? w.output : w.screen;
const mine = w => String(w.resourceClass || '').toLowerCase().indexOf('oasis') >= 0 || String(w.resourceName || '').toLowerCase().indexOf('oasis') >= 0;
let out = null;
for (const w of all()) if (w.normalWindow && mine(w) && (out === null || w === ws.activeWindow)) out = outOf(w);
if (out === null) out = ws.activeScreen;
function put(w) {
  if (!w || !w.normalWindow || mine(w) || out === null || outOf(w) === out) return;
  const fs = w.fullScreen; if (fs) w.fullScreen = false;
  ws.sendClientToScreen(w, out);
  if (fs) w.fullScreen = true;
}
(ws.windowAdded || ws.clientAdded).connect(w => { put(w); if (w.fullScreenChanged) w.fullScreenChanged.connect(() => put(w)); });
";
    /// while a game runs, every new window of another program (the emulator's) goes to the screen of Oasis Play's window (the game
    /// browser), full screen kept; StopScreen when the game ends. KDE (KWin) only: elsewhere (gamescope: one screen) nothing happens.
    public static void KeepScreen()
    {
        if (!OperatingSystem.IsLinux()) return;
        try
        {
            var js = Path.Combine(Path.GetTempPath(), "oasis-screen.js"); File.WriteAllText(js, ScreenJs);
            Gdbus("/Scripting", "org.kde.kwin.Scripting.unloadScript", "oasis-screen");
            var id = Regex.Match(Gdbus("/Scripting", "org.kde.kwin.Scripting.loadScript", js, "oasis-screen"), @"-?\d+").Value;
            if (id == "" || id.StartsWith("-")) { Ui.Log("screen: KWin not here"); return; }
            Gdbus("/Scripting/Script" + id, "org.kde.kwin.Script.run");
            Ui.Log("screen: the game goes to Oasis Play's screen");
        }
        catch (Exception e) { Ui.Log("screen: " + e.Message); }
    }
    /// our own full-screen windows (a question before a game, the in-game menu) to that screen, by its connector ("HDMI-A-1"): KWin puts a
    /// full-screen window where it likes, whatever place it asked for. KDE only, as above
    public static void OursTo(string screen)
    {
        if (!OperatingSystem.IsLinux()) return;
        try
        {
            var js = Path.Combine(Path.GetTempPath(), $"oasis-ours-{Environment.ProcessId}.js"); var name = "oasis-ours-" + Environment.ProcessId;
            File.WriteAllText(js, $$"""
                const ws = workspace; const out = (ws.screens || []).find(s => s.name === {{System.Text.Json.JsonSerializer.Serialize(screen)}});
                if (out) for (const w of ws.windowList()) if (w.pid === {{Environment.ProcessId}} && w.fullScreen && w.output !== out) { w.fullScreen = false; ws.sendClientToScreen(w, out); w.fullScreen = true; }
                """);
            Gdbus("/Scripting", "org.kde.kwin.Scripting.unloadScript", name);
            var id = Regex.Match(Gdbus("/Scripting", "org.kde.kwin.Scripting.loadScript", js, name), @"-?\d+").Value; if (id == "" || id.StartsWith("-")) return;
            Gdbus("/Scripting/Script" + id, "org.kde.kwin.Script.run"); Gdbus("/Scripting", "org.kde.kwin.Scripting.unloadScript", name); File.Delete(js);
        }
        catch (Exception e) { Ui.Log("screen: " + e.Message); }
    }
    public static void StopScreen() { if (OperatingSystem.IsLinux()) try { Gdbus("/Scripting", "org.kde.kwin.Scripting.unloadScript", "oasis-screen"); } catch { } }
    internal static string Gdbus(string path, string method, params string[] a)
    {
        var psi = new ProcessStartInfo("gdbus") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var x in new[] { "call", "--session", "--dest", "org.kde.KWin", "--object-path", path, "--method", method }.Concat(a)) psi.ArgumentList.Add(x);
        using var p = Process.Start(psi)!; var o = p.StandardOutput.ReadToEnd(); p.WaitForExit(2000); return o;
    }
}