// Windows: a game started from the games window, in C# (it was GameLauncher.exe -> powershell Launch.ps1 for every game: ~1-2 s of
// PowerShell before the emulator). The same steps in the same order as Launch.ps1, the same files written the same way (its INI helpers,
// Latin-1 reads and writes, its regular expressions); launch-port.md in the build notes lists each part of Launch.ps1 and where it is now.
//   Launch.ps1 + GameLauncher.exe stay: the fallback (OASIS_LAUNCH_PS=1); the systems' commands in es_systems.xml still name GameLauncher.exe (read here).
//   The questions before a game ("Which version?", missing BIOS, "Who's playing?", play time, "Continue?", online) are the C# ones of
//   Pickers.cs (the same as Linux), over the games window.
//   The in-game menu (GameLauncher\src\Menu.cs, a .NET Framework library) runs beside the game in a hidden PowerShell (Watch.ps1),
//   started right after the emulator: it never holds the start. Play mode (closing the player's programs, Windows' notifications)
//   runs hidden behind the game too (play-mode.ps1: it needs WMI and the notification service), and so do the saves' backup / upload
//   and their dated copy after the game (save-backup.ps1, save-snapshot.ps1).
// Tests: OASIS_LAUNCH_DRYRUN=1 does every step (the emulators' settings written as for the real game) but starts a hidden
// "cmd /c exit" instead of the emulator and writes what would start into %TEMP%\oasis-launch-dry\<n>.json (command line, working folder,
// environment, the menu's plan); nothing is shown (the questions answer themselves: OASIS_LAUNCH_PICK=version=0,missing=1,resume=0,
// online=0,time=0,players=0;1), play mode, the uploads and the dated copy are only written down. OASIS_FAKE_PADS_JSON=<file>: the
// controllers from that file (a list of WinPad), OASIS_LAUNCH_DRYRUN_RESULT=<n>: how the menu's helper says the game ended (1 closed).
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia.Threading;

namespace OasisPlay;

/// a controller as each emulator knows it on Windows (GameLauncher\src\Pads.cs PadInfo): SDL3's numbers, and the SDL2 order RetroArch,
/// Flycast and melonDS use (Sdl2Index) with the SDL2 GUID Cemu uses (Guid2)
public sealed class WinPad
{
    public uint Id { get; set; }
    public string Name { get; set; } = "";
    public string RawName { get; set; } = "";
    public string Guid { get; set; } = "";
    public string GuidNoCrc { get; set; } = "";
    public string Guid2 { get; set; } = "";
    public string Mapping { get; set; } = "";   // (SDL's list of its buttons: NewConsoles.cs)
    public ushort Vendor { get; set; }
    public ushort Product { get; set; }
    public int PlayerIndex { get; set; } = -1;
    public int SdlSlot { get; set; }
    public int Sdl2Index { get; set; } = -1;
    public int TouchpadButton { get; set; } = -1;
    public int BackButton { get; set; } = -1;   // (Select / Create, raw: Lichii)
    public bool HasTouchpad { get; set; }
    public bool Far { get; set; }
    public bool Device { get; set; }   // the handheld's own controller (Pads.DevicePad): on a TV a game asks for another

    /// SDL2's list of controllers, in its order (vendor, product, GUID): asked in a process of its own (oasis-play sdl2-probe), as
    /// Pads.cs asked it before SDL3 started (SDL2 and SDL3 in one program would take Windows' raw input from each other)
    /// the last answer, for these controllers (vendor:product of each, in SDL3's order): asked again only when they change, so a game
    /// picked with the same controllers does not wait for it (~0.3 s). The games window asks it when it opens and when a pad comes or goes
    static Task<List<(ushort v, ushort p, string guid)>>? cached; static string cachedFor = ""; static volatile List<string> maps = new();
    /// SDL2's list of each controller's buttons, from the same question (not on the UI thread)
    public static List<string> Sdl2Maps() { if (Pads.List.Count == 0) return new(); try { Sdl2Order().Wait(5000); } catch { } return maps; }
    static string Signature() => string.Join(",", Pads.List.Select(p => $"{p.Vendor}:{p.Product}"));
    public static Task<List<(ushort v, ushort p, string guid)>> Sdl2Order()
    {
        var sig = Signature();
        if (cached == null || sig != cachedFor || cached.IsFaulted) { cachedFor = sig; cached = ProbeSdl2(); }
        return cached;
    }
    /// (the games window: the controllers changed or it just opened, Windows only, controllers there)
    public static void Warm() { if (OperatingSystem.IsWindows() && Pads.List.Count > 0 && Signature() != cachedFor) Sdl2Order(); }
    static Task<List<(ushort v, ushort p, string guid)>> ProbeSdl2()
    {
        return Task.Run(() =>
        {
            var l = new List<(ushort, ushort, string)>(); var mp = new List<string>();
            var f = Path.Combine(Path.GetTempPath(), $"oasis-sdl2-{Environment.ProcessId}-{Environment.TickCount64}.txt");
            try
            {
                var psi = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, ArgumentList = { "sdl2-probe", f } };
                using var p = Process.Start(psi)!;
                if (!p.WaitForExit(4000)) { try { p.Kill(); } catch { } return l; }
                foreach (var line in File.ReadAllLines(f)) { var a = line.Split('\t'); if (a.Length < 3) continue; l.Add((ushort.Parse(a[0]), ushort.Parse(a[1]), a[2])); if (a.Length > 3 && a[3] != "") mp.Add(a[3]); }
                maps = mp;
            }
            catch (Exception e) { Ui.Log("sdl2 probe: " + e.Message); }
            finally { try { File.Delete(f); } catch { } }
            return l;
        });
    }
    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)] static extern int SDL_SetHint(string name, string value);
    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)] static extern int SDL_Init(uint flags);
    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)] static extern void SDL_Quit();
    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)] static extern int SDL_NumJoysticks();
    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SDL_GameControllerMappingForDeviceIndex(int index);
    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)] static extern ushort SDL_JoystickGetDeviceVendor(int index);
    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)] static extern ushort SDL_JoystickGetDeviceProduct(int index);
    [DllImport("SDL2.dll", CallingConvention = CallingConvention.Cdecl)] static extern Guid16 SDL_JoystickGetDeviceGUID(int index);
    /// oasis-play sdl2-probe <file>: SDL2's controllers, one "vendor TAB product TAB guid TAB its buttons" line each (SDL2.dll next to the program)
    public static int Probe(string? file)
    {
        var sb = new StringBuilder();
        try
        {
            NativeLibrary.TryLoad(Path.Combine(AppContext.BaseDirectory, "SDL2.dll"), out _);
            SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
            if (SDL_Init(0x2200) == 0)
            {
                int n = SDL_NumJoysticks();
                for (int j = 0; j < n; j++)
                {
                    var g = SDL_JoystickGetDeviceGUID(j); var b = new byte[16]; BitConverter.GetBytes(g.A).CopyTo(b, 0); BitConverter.GetBytes(g.B).CopyTo(b, 8);
                    sb.Append($"{SDL_JoystickGetDeviceVendor(j)}\t{SDL_JoystickGetDeviceProduct(j)}\t{Convert.ToHexString(b).ToLowerInvariant()}\t{Marshal.PtrToStringUTF8(SDL_GameControllerMappingForDeviceIndex(j))}\n");
                }
                SDL_Quit();
            }
        }
        catch (Exception e) { Ui.Log("sdl2 probe: " + e.Message); }
        if (!string.IsNullOrEmpty(file)) try { File.WriteAllText(file, sb.ToString()); } catch { }
        return 0;
    }
}


public sealed class WinGame
{
    // ---------------- what started it: the system's command in es_systems.xml (GameLauncher.exe -Emu <emu> [-Core <core>] -Rom %ROM%)
    /// this game is started here (Windows, a GameLauncher.exe command, not OASIS_LAUNCH_PS=1); null: the old way (the command as it is)
    public static WinGame? For(string file, List<string> args)
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("OASIS_LAUNCH_PS") == "1") return null;
        if (!Path.GetFileName(file).Equals("GameLauncher.exe", StringComparison.OrdinalIgnoreCase)) return null;
        string Opt(string n) { int i = args.FindIndex(a => a.Equals("-" + n, StringComparison.OrdinalIgnoreCase)); return i >= 0 && i + 1 < args.Count ? args[i + 1] : ""; }
        string emu = Opt("Emu"), core = Opt("Core"), rom = Opt("Rom");
        if (emu == "" || emu is "players" or "settings" or "exit") return null;   // (the tiles: the games window opens them itself)
        return new WinGame(emu, core, rom);
    }

    public static bool DryRun => Environment.GetEnvironmentVariable("OASIS_LAUNCH_DRYRUN") == "1";
    readonly string root = Paths.Root, here = Path.Combine(Paths.Root, "Tools", "GameLauncher");
    string Emu, Core, Rom;
    readonly string coreAsked;   // the core as the command gave it (a restart for a new controller starts from it again)
    string listed = ""; bool resumed, joinedBefore; string resumeState = "";   // after "New controller": the same game again (Launch.ps1 -Listed -Resumed -ResumeState)
    public DateTime Picked = DateTime.Now;
    /// the emulator started (the games window: the game is on), the game over (back to the games)
    public Action<Process?>? Started; public Action? Ended;
    /// the emulator stopped by itself with an error in its first seconds (not closed by the player): the games screen says so
    public bool FailedFast;
    /// it stopped at once on its way back to a spot: the card offers the beginning (FromStart: that was chosen, no question)
    public bool SpotFailed, FromStart;
    /// the emulator's name as people know it (the games screen's words)
    public string EmuName => EmuTitle(Emu);
    /// an emulator's name as it is written for people (the cards, both systems)
    public static string EmuTitle(string id) => id switch { "duckstation" => "DuckStation", "pcsx2" => "PCSX2", "rpcs3" => "RPCS3", "ppsspp" => "PPSSPP", "retroarch" => "RetroArch", "melonds" => "melonDS", "xemu" => "xemu", "vita3k" => "Vita3K", "flynet" => "Flycast", "" => "", var n => char.ToUpperInvariant(n[0]) + n[1..] };
    /// "Switch player" was picked in the game's menu: the games window takes the new player's lists
    public bool SwitchedPlayer;

    WinGame(string emu, string core, string rom) { Emu = emu; Core = core; Rom = rom; coreAsked = core; }

    /// PCSX2 opens no playlist: an .m3u's first disc (Launch.ps1 First-Disc, Emulators.cs on Linux)
    string FirstDisc => Rom.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase) && Setup.GameScan.FirstOfM3u(Rom) is { } d && File.Exists(d) ? d : Rom;

    // ---------------- the log: Tools\GameLauncher\logs\launcher.log, as Launch.ps1 writes it (and Oasis Play's own)
    string LogFile => Path.Combine(here, "logs", "launcher.log");
    void Log(string m)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!); File.AppendAllText(LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {m}\r\n", new UTF8Encoding(false)); } catch { }
        Ui.Log("launch: " + m);
    }

    // ---------------- the emulators (Launch.ps1 $Emulators)
    sealed record EmuDef(string Exe, Func<WinGame, List<string>> Args, string Adapter = "", string Ini = "", string Template = "",
        (string Section, string Key, string On, string Off)? Multitap = null, bool Borderless = false);
    static readonly Dictionary<string, EmuDef> Emus = new()
    {
        ["retroarch"] = new(@"Emulators\RetroArch\retroarch.exe", g => new List<string> { "-L", (g.Room as RaRoom)?.CorePath() ?? $@"cores\{g.Core}_libretro.dll", "--appendconfig=" + g.raCfg }.Concat((g.Room as RaRoom)?.Content(g.Rom) ?? new() { g.Rom }).ToList(), "retroarch"),
        ["duckstation"] = new(@"Emulators\DuckStation\duckstation-qt-x64-ReleaseLTCG.exe", g => new() { "-batch", "-fullscreen", "--", g.Rom }, "sdlslots", @"Emulators\DuckStation\settings.ini", "duckstation-pad.txt", ("ControllerPorts", "MultitapMode", "Port1Only", "Disabled")),
        ["pcsx2"] = new(@"Emulators\PCSX2\pcsx2-qt.exe", g => new() { "-batch", "-fullscreen", "--", g.FirstDisc }, "sdlslots", @"Emulators\PCSX2\inis\PCSX2.ini", "pcsx2-pad.txt", ("Pad", "MultitapPort1", "true", "false")),
        ["rpcs3"] = new(@"Emulators\RPCS3\rpcs3.exe", g => new() { "--no-gui", g.Rom }, "rpcs3"),
        ["dolphin"] = new(@"Emulators\Dolphin\Dolphin.exe", g => new() { "-b", "-e", g.Rom }, "dolphin"),
        // no -f: Cemu's own fullscreen hides our menu and FPS counter; its window is made to cover the screen instead (Watch.ps1)
        ["cemu"] = new(@"Emulators\Cemu\Cemu.exe", g => new() { "-g", g.Rom }, "cemu", Borderless: true),
        ["lichii"] = new(@"Emulators\Lichii\lichii.exe", g => new() { "-f", "-g", g.Rom }, "yuzu", @"Emulators\Lichii\user\config\qt-config.ini"),
        // Xbox, Xbox 360 and PS Vita: how each game is started is worked out right before (NewConsoles.cs)
        ["xemu"] = new(@"Emulators\xemu\xemu.exe", g => g.console?.Args.ToList() ?? new() { "-dvd_path", g.Rom }),
        ["xenia"] = new(@"Emulators\Xenia\xenia_canary.exe", g => g.console?.Args.ToList() ?? new() { g.Rom }),
        ["vita3k"] = new(@"Emulators\Vita3K\Vita3K.exe", g => g.console?.Args.ToList() ?? new() { g.Rom }),
        // other emulators for one game (picked in Game files, Tools\game-emulators.json)
        ["fritchii"] = new(@"Emulators\Fritchii\fritchii.exe", g => new() { "-f", "-g", g.Rom }, "yuzu", @"Emulators\Fritchii\user\config\qt-config.ini"),
        ["ppsspp"] = new(@"Emulators\PPSSPP\PPSSPPWindows64.exe", g => new() { "--fullscreen", g.Rom }),
        ["melonds"] = new(@"Emulators\melonDS\melonDS.exe", g => new() { "-f", g.Rom }, "melonds"),
        ["flycast"] = new(@"Emulators\Flycast\flycast.exe", g => new() { g.Rom }, "flycast"),
        // Nintendo 64 with a friend, each on their own PC (N64Play.cs says how it is started): its window covers the screen as Cemu's
        ["gopher64"] = new(@"Tools\online\gopher64\gopher64.exe", g => new() { g.Rom }, Borderless: true),
        // Dreamcast with a friend, the same (DreamcastPlay.cs)
        ["flynet"] = new(@"Tools\online\flycast\flycast.exe", g => new() { g.Rom }),
        // PlayStation 2 with a friend, and Game Boy Advances joined on this PC (LinkPlay.cs): RetroArch as for the other systems, only the one and the core both PCs have (Ps2Play.cs)
        [Ps2Room.Exe] = new(@"Tools\online\ps2\retroarch.exe", g => ((RaRoom)g.Room!).Start(g.raCfg).ToList(), "retroarch"),
        // 3DS with a friend, the same (ThreeDsPlay.cs)
        ["pspnet"] = new(@"Tools\online\ppsspp\PPSSPPWindows64.exe", g => new() { "--fullscreen", g.Rom }),
        ["azahar"] = new(@"Tools\online\azahar\azahar-windows-msvc-2127.1.1\azahar.exe", g => new() { "-f", g.Rom }),
    };
    // Select+R1 save, Select+L1 load, Select+R2 fast forward: each emulator's keys (the watcher presses them)
    static readonly Dictionary<string, int[]> StateKeys = new()
    {
        ["retroarch"] = new[] { 0x71, 0x73, 0x20 }, ["duckstation"] = new[] { 0x71, 0x73, 0x7B }, ["pcsx2"] = new[] { 0x71, 0x73, 0x09 }, ["dolphin"] = new[] { 0x71, 0x73, 0x09 },
        ["ppsspp"] = new[] { 0x71, 0x73, 0x09 }, ["flycast"] = new[] { 0x71, 0x73, 0x09 }, ["melonds"] = new[] { 0, 0x70, 0x09 },
    };
    EmuDef E = null!;
    NewConsoles.Ready? console;
    string raCfg = "", romListed = "", gsRom = "", gameFile = "";   // (gameFile: the .game file of a PS3 or Wii U game that is a folder)
    bool arabic;

    // ---------------- Launch.ps1's INI helpers, the same way (the same regular expressions, case rules and line ends)
    static readonly Encoding Latin = Encoding.Latin1;
    static string ReadRaw(string p) => File.Exists(p) ? Latin.GetString(File.ReadAllBytes(p)) : "";   // a file the emulator has not made yet = empty
    static void WriteRaw(string p, string t) { Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllBytes(p, Latin.GetBytes(t)); }
    const RegexOptions I = RegexOptions.IgnoreCase;   // PowerShell's -match / -replace / -like ignore the case ([regex]:: does not)
    static string? GetSection(string text, string name) { var m = Regex.Match(text, $@"(?ms)^\[{Regex.Escape(name)}\]\r?\n(.*?)(?=^\[|\z)"); return m.Success ? m.Groups[1].Value : null; }
    static string SetSection(string text, string name, string body)
    {
        var nl = text.Contains("\r\n") ? "\r\n" : "\n";
        body = Regex.Replace(body.TrimEnd(), @"\r?\n", nl, I) + nl + nl;
        var rx = $@"(?ms)^\[{Regex.Escape(name)}\]\r?\n.*?(?=^\[|\z)";
        if (Regex.IsMatch(text, rx)) return new Regex(rx).Replace(text, _ => $"[{name}]{nl}{body}", 1);
        return text.TrimEnd() + $"{nl}{nl}[{name}]{nl}{body}";
    }
    static string SetKey(string text, string section, string key, string value)
    {
        var body = GetSection(text, section);
        if (body == null) return SetSection(text, section, $"{key} = {value}");
        var rx = $@"(?m)^{Regex.Escape(key)}\s*=.*$";
        if (Regex.IsMatch(body, rx, I)) body = Regex.Replace(body, rx, $"{key} = {value}"); else body = $"{key} = {value}\r\n" + body;
        return SetSection(text, section, body);
    }
    static string Quote(string a) => Regex.IsMatch(a, @"[\s""]", I) ? "\"" + Regex.Replace(a, "\"", "\\\"", I) + "\"" : a;
    /// the part of a path after the root folder, as Launch.ps1 cuts it ($x.Substring($root.TrimEnd('\').Length + 1))
    string Cut(string p) { int n = root.TrimEnd('\\').Length + 1; return p.Length >= n ? p[n..] : p; }

    // ---------------- the menu button and Select+Start (play-mode.ps1 Get-MenuButton, Get-CloseCombo, Get-StartSelectOurs)
    string Tools => Path.Combine(root, "Tools");
    string MenuButton()
    {
        if (GameMenu() is { } g) return g;   // (this game's own «زر القائمة»)
        string? b = null; try { b = (string?)JsonNode.Parse(File.ReadAllText(Path.Combine(Tools, "menu-button.json")))?["button"]; } catch { }
        if (b is "sticks" or "startselect") return b;
        if (!File.Exists(Path.Combine(Tools, "pad-check.txt")) && Process.GetProcessesByName("steam").Length > 0) return "sticks";
        return "home";
    }
    bool CloseCombo() => !File.Exists(Path.Combine(Tools, "close-game-off.txt"));
    /// «زر القائمة» of this game (Game settings, GameSetting "menubtn"): only that way opens the menu in it (Watch.ps1: Pads.MenuButton, no
    /// touchpad / Share / handheld sticks too); null before the game is known (gsRom) or when it follows Settings
    string? GameMenu()
    {
        if (gsRom == "") return null;
        if (gsKey == "") LoadGameSettings();
        return gsMine.GetValueOrDefault("menubtn") is { } g && GameSetting.MenuWays.Contains(g) ? g : null;
    }
    bool StartSelectOurs() => !File.Exists(Path.Combine(Tools, "startselect-shared.txt")) && (MenuButton() == "startselect" || CloseCombo());

    // ---------------- the questions: the C# pickers over the games window; in a dry run they answer themselves (nothing on the screen)
    Task<int> Ask(string what, int dryDefault, Action<Action<int>> show)
    {
        if (DryRun)
        {
            int a = dryDefault; var m = Regex.Match(Environment.GetEnvironmentVariable("OASIS_LAUNCH_PICK") ?? "", $@"(?:^|,){what}=(-?\d+)");
            if (m.Success) a = int.Parse(m.Groups[1].Value);
            Log($"dry run: the {what} question answered {a}"); return Task.FromResult(a);
        }
        var t = new TaskCompletionSource<int>();
        Dispatcher.UIThread.Post(() => { try { show(i => t.TrySetResult(i)); } catch (Exception e) { Log($"{what} question: {e.Message}"); t.TrySetResult(-1); } });
        return t.Task;
    }
    /// the games window asks «مين يلعب؟» in itself (LibraryJoin.cs): the places, the controllers' names; null back = nothing starts
    public Action<int, List<string>, Action<List<int>?>>? AskPlayersHere;
    /// a game with a friend, picked in the games window (Online.cs): opened for them or joined, with no question before it
    public FriendWant? Friend;
    /// with a friend, each on their own PC (RoomPlay.cs): what the emulator is started with. A game started again is not the friend's any more
    FriendRoom? Room => resumed && Friend?.Room is not LinkRoom ? null : Friend?.Room;
    /// who plays in which order (the pads' numbers); empty: ○ / Esc / «رجوع» on it, back to the games and nothing starts
    Task<List<int>> AskPlayers(int max, int count)
    {
        bool showDry = Regex.IsMatch(Environment.GetEnvironmentVariable("OASIS_LAUNCH_PICK") ?? "", @"(?:^|,)players=ask") && AskPlayersHere != null;   // (a test: the card shown in a dry run)
        if (DryRun && !showDry)
        {
            var m = Regex.Match(Environment.GetEnvironmentVariable("OASIS_LAUNCH_PICK") ?? "", @"(?:^|,)players=([\d;]+)");
            var l = m.Success ? m.Groups[1].Value.Split(';').Select(int.Parse).ToList() : Enumerable.Range(0, Math.Min(count, max)).ToList();
            Log("dry run: who's playing answered " + string.Join(";", l)); return Task.FromResult(l);
        }
        var t = new TaskCompletionSource<List<int>>();
        var here = AskPlayersHere; var names = pads.Select(p => p.Name).ToList();
        Dispatcher.UIThread.Post(() =>
        {
            try { if (here != null) here(max, names, o => t.TrySetResult(o ?? new())); else Pickers.PickPlayers(max, o => t.TrySetResult(o)); }
            catch (Exception e) { Log("players question: " + e.Message); t.TrySetResult(new() { 0 }); }
        });
        return t.Task;
    }
    Task<bool> AskCode(List<Player> admins)
    {
        if (DryRun) { Log("dry run: the admin's code not asked"); return Task.FromResult(false); }
        var t = new TaskCompletionSource<bool>();
        Dispatcher.UIThread.Post(() => Pickers.EnterCode("Admin's code", "رمز المسؤول", x => admins.Any(p => Players.CodeHash(p.id, x) == p.code), ok => t.TrySetResult(ok)));
        return t.Task;
    }
    void Say(string ar, string en) { if (!DryRun) Dispatcher.UIThread.Post(() => Pickers.Notice(en, ar, 7000)); Log("said: " + en); }

    // ---------------- the controllers
    List<WinPad> pads = new(); List<WinPad> players = new();
    Task<List<(ushort v, ushort p, string guid)>>? sdl2;
    bool fakePads;
    // clear names for the known controllers (the log and the questions; RawName stays SDL's, Dolphin and Cemu want it)
    static readonly Dictionary<string, string> Known = new()
    {
        ["12933:1633"] = "Nacon Revolution 5 Pro", ["12933:3350"] = "Nacon Revolution 5 Pro", ["12933:3351"] = "Nacon Revolution 5 Pro", ["12933:3352"] = "Nacon Revolution 5 Pro", ["12933:3353"] = "Nacon Revolution 5 Pro",
        ["1356:3302"] = "PS5 Controller", ["1356:3570"] = "PS5 Edge Controller", ["1356:2508"] = "PS4 Controller", ["1356:1476"] = "PS4 Controller", ["1118:2834"] = "Xbox Controller",
    };
    List<WinPad> ReadPads()
    {
        var fake = Environment.GetEnvironmentVariable("OASIS_FAKE_PADS_JSON");
        if (!string.IsNullOrEmpty(fake))
        {
            fakePads = true;
            return System.Text.Json.JsonSerializer.Deserialize<List<WinPad>>(File.ReadAllText(fake), new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        }
        return Pads.List.Select(p => new WinPad
        {
            Id = p.Id, Name = Known.GetValueOrDefault($"{p.Vendor}:{p.Product}") ?? p.Name, RawName = p.Name, Vendor = p.Vendor, Product = p.Product, PlayerIndex = p.PlayerIndex, SdlSlot = p.SdlSlot, Guid = p.Guid, GuidNoCrc = p.GuidNoCrc, Mapping = p.Mapping,
            TouchpadButton = p.TouchpadButton, BackButton = p.BackButton, HasTouchpad = p.HasTouchpad, Device = Pads.DevicePad(p), Far = p.Far
        }).ToList();
    }
    /// RetroArch's order (SDL2), asked when the game was picked and needed only now (the emulator's settings): each pad the first unused
    /// SDL2 one with its vendor and product, the rest the next unused, then after them (Pads.cs Init)
    async Task Sdl2Order()
    {
        if (fakePads) return;
        var s2 = sdl2 != null ? await sdl2 : new(); var used = new bool[s2.Count];
        foreach (var p in pads) for (int j = 0; j < s2.Count; j++) if (!used[j] && s2[j].v == p.Vendor && s2[j].p == p.Product) { p.Sdl2Index = j; p.Guid2 = s2[j].guid; used[j] = true; break; }
        foreach (var p in pads) if (p.Sdl2Index < 0) for (int j = 0; j < used.Length; j++) if (!used[j]) { p.Sdl2Index = j; used[j] = true; break; }
        int next = used.Length; foreach (var p in pads) if (p.Sdl2Index < 0) p.Sdl2Index = next++;
    }

    // ---------------- the start, in Launch.ps1's order
    public async void Start()
    {
        bool startedOne = false;
        try { startedOne = await Flow(); }
        catch (Exception e) { Log("launch failed: " + e); Say("ما قدرت أشغّل اللعبة، صار خطأ", "Couldn't start the game: something went wrong"); }
        finally { if (!startedOne) Started?.Invoke(null); Ended?.Invoke(); }
    }

    /// true when an emulator was started
    async Task<bool> Flow()
    {
        Directory.CreateDirectory(Path.Combine(here, "runtime")); Directory.CreateDirectory(Path.Combine(here, "logs"));
        if (DryRun) DryInit();
        // a row of the multiplayer list: its .mp file says the game's emulator, core and file; a title row starts nothing
        if (Emu == "mp")
        {
            string row = ""; try { row = File.ReadAllText(Rom, Encoding.UTF8).Trim(); } catch { }
            var mm = Regex.Match(row, @"^([^|]+)\|([^|]*)\|(.+)$", I);
            if (!mm.Success) { Log("multiplayer list: title row " + Path.GetFileName(Rom)); return false; }
            Emu = mm.Groups[1].Value; Core = mm.Groups[2].Value; Rom = mm.Groups[3].Value; Log("multiplayer list: " + Rom);
        }
        if (!Emus.ContainsKey(Emu)) throw new Exception("Unknown emulator: " + Emu);
        // this game's own emulator, picked in Game files (Tools\game-emulators.json); the main one when it is not there
        var altFile = Path.Combine(root, @"Tools\game-emulators.json");
        if (Rom != "" && File.Exists(altFile))
            try
            {
                var full = Path.GetFullPath(Path.IsPathRooted(Rom) ? Rom : Path.Combine(root, Rom)); var rel = Cut(full);
                var alt = (string?)JsonNode.Parse(File.ReadAllText(altFile, Encoding.UTF8))?[rel];
                if (alt != null && !alt.Equals(Emu, StringComparison.OrdinalIgnoreCase) && Emus.ContainsKey(alt))
                {
                    if (File.Exists(Path.Combine(root, Emus[alt].Exe))) { Log($"this game's emulator: {alt} (instead of {Emu}{(Core != "" ? " / " + Core : "")})"); Emu = alt; Core = ""; }
                    else Log($"this game's emulator {alt} is not installed: {Emu}");
                }
            }
            catch (Exception e) { Log("game emulator: " + e.Message); }
        if (Emu == "retroarch" && Room is N64Room) { Emu = "gopher64"; Core = ""; Log("with a friend, each on their own PC: gopher64"); }
        if (Emu is "retroarch" or "flycast" && Room is FlycastRoom) { Emu = "flynet"; Core = ""; Log("with a friend, each on their own PC: Flycast"); }
        if (Emu == "retroarch" && Room is AzaharRoom) { Emu = "azahar"; Core = ""; Log("with a friend, each on their own PC: Azahar"); }
        if (Room is StepRoom px && px.Fits(Emu, Core)) { px.Was = Emu; Emu = "retroarch"; Core = px.CoreFile; Log($"with a friend, each on their own PC: RetroArch (alone: {px.Was})"); }
        if (Room is Ps2Room && Ps2Room.Takes(Emu)) { Emu = "retroarch"; Core = Ps2Room.CoreFile; Log("with a friend, each on their own PC: RetroArch's PlayStation 2 core"); }
        if (Friend != null && Emu == "retroarch" && Room is not Ps2Room) Core = FriendPlay.CoreFor(Core, Rom, Path.Combine(root, @"Emulators\RetroArch\cores"));   // (a core both systems can play with)
        E = Emus[Room is Ps2Room ? Ps2Room.Exe : Emu];
        // the SDL2 order, asked at once (meanwhile the questions): only these emulators use it
        if (Emu is "retroarch" or "flycast" or "melonds" or "cemu" && Pads.List.Count > 0 && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("OASIS_FAKE_PADS_JSON"))) sdl2 = WinPad.Sdl2Order();
        int maxPlayers = Emu is "ppsspp" or "melonds" or "vita3k" ? 1 : 4;
        if (Emu == "retroarch" && Core is "ppsspp" or "melondsds" or "azahar" or "mgba" or "gearsystem") maxPlayers = 1;
        // the game's path may be from the root (Games\NES\...); a .game file points at the real one (PS3 and Wii U games that are folders)
        if (Rom != "" && !Path.IsPathRooted(Rom)) Rom = Path.Combine(root, Rom);
        romListed = gameFile != "" ? gameFile : Rom;   // (started again: still the game of the list)
        if (Rom != "" && Rom.EndsWith(".game", StringComparison.OrdinalIgnoreCase) && File.Exists(Rom))
        {
            gameFile = Rom; Rom = (File.ReadLines(Rom, Encoding.UTF8).FirstOrDefault() ?? "").Trim();
            if (!Path.IsPathRooted(Rom)) Rom = Path.Combine(root, Rom);
        }
        raCfg = Path.Combine(here, @"runtime\retroarch-players.cfg");
        pads = ReadPads();
        Log($"Start emu={Emu} core={Core} rom={Rom} pads={pads.Count}: {string.Join("; ", pads.Select(p => $"{p.Name} [slot {p.SdlSlot}, ra {p.Sdl2Index}]"))}");
        bool homeMenu = MenuButton() == "home";

        // ---------- other versions next to the game (translated, modded, other regions): which one
        gsRom = listed != "" ? listed : Rom;   // the game itself: its settings are for all of its versions
        arabic = resumed && Rom != "" && Regex.IsMatch(Path.GetFileNameWithoutExtension(Rom), " - (AR|Mod)$", I);
        var room = Emu == Room?.Emu ? Room : null;   // (a game with a friend, each on their own PC: RoomPlay.cs. The one they were invited to, no other version)
        if (!resumed && room == null && Rom != "" && File.Exists(Rom))
        {
            List<(string file, string en, string ar)> v;
            try { v = Pickers.Versions(Rom); } catch (Exception e) { Log("regions: " + e.Message); v = new() { (Rom, "Original", "الأصلية") }; }
            if (v.Count > 1)
            {
                int c = await Ask("version", 0, done => Pickers.PickVersion(v, done));
                if (c < 0) { Log("version picker: back"); return false; }
                if (c > 0) { Rom = v[c].file; arabic = Regex.IsMatch(Path.GetFileNameWithoutExtension(Rom), " - (AR|Mod)$", I); Log("other version: " + Rom); }
            }
        }

        // ---------- a PSP game that has online again: the usual way, or online with people (PspNet.cs)
        if (!resumed && Friend == null && await Task.Run(() => PspNet.Offers(Emu, Core, Rom)))
        {
            int c = await Ask("pspnet", 0, done => Pickers.PickVersion(PspNet.Ways, done, PspNet.AskEn, PspNet.AskAr));
            if (c < 0) { Log("psp online: back"); return false; }
            if (c == 1)
            {
                Action? note = null; void Tell(string en, string ar) => Dispatcher.UIThread.Post(() => { note?.Invoke(); note = en == "" || DryRun ? null : Pickers.Busy(en, ar, () => NewConsoles.Stop = true); });
                if (!DryRun && !await Task.Run(() => PspNet.Fetch(Tell)))
                {
                    if (!NewConsoles.Stop) await Ask("console", 0, done => Pickers.Ask("The program did not download", "ما اكتمل تنزيل البرنامج", "Check the internet and try again. You can play normally meanwhile.", "تأكد من الإنترنت وجرّب مرة ثانية. وتقدر تلعب عادي الحين.", new[] { ("Back to the games", "ارجع للألعاب", "", "") }, done));
                    return false;
                }
                Friend = PspNet.Want(); room = Room; Emu = "pspnet"; Core = ""; E = Emus[Emu]; Log("online with people: PPSSPP");
            }
        }

        // ---------- a Game Boy Advance or Game Gear game for the link cable: alone, or a console for each on this screen (LinkPlay.cs). With a friend's controller here nobody is asked
        if ((!resumed || joinedBefore) && Friend == null && Rom != "" && pads.Count > 1 && await Task.Run(() => LinkPlay.Most(Emu, Core, Rom)) is >= 2 and var consoles)
        {
            int c = joinedBefore || pads.Any(p => p.Far) ? 1 : await Ask("link", 0, done => Pickers.PickVersion(LinkPlay.Ways, done, LinkPlay.AskEn, LinkPlay.AskAr));
            if (c < 0) { Log("link: back"); return false; }
            if (c == 1)
            {
                var w = LinkPlay.Want(Core, consoles, pads.Count); var lr = (LinkRoom)w.Room!; lr.Rom = Rom;
                Action? note = null; void Tell(string en, string ar) => Dispatcher.UIThread.Post(() => { note?.Invoke(); note = en == "" || DryRun ? null : Pickers.Busy(en, ar, () => NewConsoles.Stop = true); });
                if (!DryRun && !await Task.Run(() => LinkPlay.Fetch(lr, Tell)))
                {
                    if (!NewConsoles.Stop) await Ask("console", 0, done => Pickers.Ask("The program did not download", "ما اكتمل تنزيل البرنامج", "Check the internet and try again. You can play alone meanwhile.", "تأكد من الإنترنت وجرّب مرة ثانية. وتقدر تلعب لحالك الحين.", new[] { ("Back to the games", "ارجع للألعاب", "", "") }, done));
                    return false;
                }
                Friend = w; room = lr; Core = lr.CoreFile; maxPlayers = 4; if (lr.Kit) E = Emus[Ps2Room.Exe]; Log($"consoles joined on this screen, {consoles} at most: {lr.CoreFile}");
            }
        }

        // ---------- BIOS, firmware or keys the game's system needs and this PC does not have
        if (!resumed && romListed != "" && Room is not (StepRoom or FlycastRoom or Ps2Room))   // (PlayStation 2: both sides have looked already, Ps2Bios) (in step with a friend's: PlayStation's core has a free system file of its own, the others' were looked at before; Dreamcast: Flycast its built-in system)
            try
            {
                var miss = await Task.Run(() => MissingFiles(romListed, root));
                if (miss.Count > 0)
                {
                    var whereTo = miss[0]["dest"] is JsonArray da ? (string?)da[0] ?? "" : (string?)miss[0]["dest"] ?? "";
                    string what = string.Join(" and ", miss.Select(x => (string?)x["label_en"] ?? "")), whatAr = string.Join(" و", miss.Select(x => (string?)x["label"] ?? ""));
                    Log("missing for this game: " + what);
                    // (the states mockup 6: which file, where it goes, and a button that opens that folder)
                    string file = ((string?)miss[0]["example"] ?? "").Split('\n')[0].Trim().Split("   ")[0].Trim(), folder = Path.Combine(root, whereTo);
                    string infoEn = $"This is a file from your own console, we can't give it to you. Put it in the folder and the game starts right away.\nThe file: {file}\nWhere: {folder}";
                    string infoAr = $"هذا ملف من جهازك الأصلي، وما نقدر نعطيك إياه. حطه في المجلد، وبعدها اللعبة تشتغل على طول.\nالملف المطلوب: \u2066{file}\u2069\nمكانه: \u2066{folder}\u2069";
                    if (miss.Count > 1) { infoEn = $"These are files from your own console, we can't give them to you: {what}.\nWhere: {Path.Combine(root, "BIOS")} (each folder in it says what goes there)"; infoAr = $"هذي ملفات من جهازك الأصلي، وما نقدر نعطيك إياها: {whatAr}.\nمكانها: \u2066{Path.Combine(root, "BIOS")}\u2069 (كل مجلد فيه يقول وش ينحط فيه)"; folder = Path.Combine(root, "BIOS"); }
                    var label = (string?)miss[0]["label"] ?? whatAr; var labelEn = (string?)miss[0]["label_en"] ?? what;
                    string askEn = miss.Count == 1 ? $"This game needs the {labelEn}" : "This game needs system files (BIOS)", askAr = miss.Count == 1 ? $"اللعبة تحتاج {label}" : "اللعبة تحتاج ملفات النظام (BIOS)";
                    if (Setup.Arcade.Words(miss[0], folder) is { } aw) (askEn, askAr, infoEn, infoAr) = aw;   // (an arcade game's own words)
                    int a = await Ask("missing", 2, done => Pickers.Ask(askEn, askAr, infoEn, infoAr, new[] {
                        ("Open the folder", "افتح المجلد", "Once the file is there we find it by ourselves: start the game again", "أول ما تحط الملف نلقاه لحالنا: شغّل اللعبة مرة ثانية"),
                        ("Back to the games", "ارجع للألعاب", "", ""),
                        ("Try to play anyway", "جرّب تشغّلها كذا", "The emulator will most likely stop with its own error", "غالباً المحاكي بيوقف ويطلع خطأ") }, done));
                    if (a == 0) { try { Directory.CreateDirectory(folder); if (!DryRun) Process.Start(new ProcessStartInfo("explorer.exe", Quote(folder)) { UseShellExecute = false }); } catch (Exception e) { Log("open the BIOS folder: " + e.Message); } }
                    if (a != 2) { Log("missing files: back"); return false; }
                    Log("missing files: played anyway");
                }
            }
            catch (Exception e) { Log("missing files check: " + e.Message); }

        // ---------- a handheld on a TV (Handheld.OnTv): its own buttons are mostly not the ones played with there. Only them: «وصّل يد
        // التحكم» waits for a controller (it closes by itself when one connects); with others, «مين يلعب؟» below as always
        int farN = pads.Count(p => p.Far), hereN = pads.Count - farN;   // (far: a friend's on their own PC, ScreenPlay: they are the players after the ones here, and nobody asks)
        if (hereN == 1 && pads.First(p => !p.Far).Device && Handheld.OnTv())
        {
            Log("handheld on a TV with only its own controller: asking for another");
            int a = await Ask("connectpad", 0, done => Pickers.WaitForPad(done));
            if (a < 0) { Log("connect a controller: back to the games (nothing started)"); return false; }
            if (a == 1)
            {
                pads = ReadPads(); if (Emu is "retroarch" or "flycast" or "melonds" or "cemu" && !fakePads) sdl2 = WinPad.Sdl2Order();   // (RetroArch's order with the new one)
                Log($"controllers now: {string.Join("; ", pads.Select(p => p.Name))}");
            }
        }
        // ---------- who's playing (2 or more controllers): each player presses a button in turn
        farN = pads.Count(p => p.Far); hereN = pads.Count - farN;
        // (with a friend, each on their own PC: one player on this one, the controller in their hands now; two beside each other here: who plays, as always)
        int with = room?.Here ?? (Friend != null && !resumed && FriendPlay.Can(Emu, Core) ? Friend.Here : 0); if (with > 1) maxPlayers = Math.Min(maxPlayers, with);
        List<int> order = with > 0 && (with == 1 || pads.Count < 2) ? new() { Math.Max(0, pads.FindIndex(p => p.Id == Pads.LeaderPad()?.Id)) } : hereN >= 2 ? await AskPlayers(farN > 0 ? Math.Max(1, maxPlayers - farN) : maxPlayers, pads.Count) : hereN == 1 ? new() { pads.FindIndex(p => !p.Far) } : new() { 0 };
        if (order.Count == 0) { Log("who's playing: back to the games (nothing started)"); return false; }   // (○ / Esc / «رجوع»: no emulator, no watcher, the games again)
        if (farN > 0) { order = order.Where(i => i < pads.Count && !pads[i].Far).Concat(Enumerable.Range(0, pads.Count).Where(i => pads[i].Far)).ToList(); Log($"players: {hereN} here, {farN} of a friend's"); }
        players = order.Where(i => i < pads.Count).Take(maxPlayers).Select(i => pads[i]).ToList();
        Log("Order: " + string.Join(" > ", players.Select(p => p.Name))); if (room is LinkRoom joined) joined.Consoles = players.Count;

        // ---------- the player (Settings > Players): their own saves in each emulator
        Player? who = null; try { who = Players.Current(); } catch (Exception e) { Log("players: " + e.Message); }
        var pBase = Players.Base(who);
        if (pBase != null) Log($"player: {who!.name} ({who.id}), saves in {pBase}");
        // ---------- play time: a child plays only in their hours and for their time today; the admin can add 30 minutes
        Player? active = null; try { active = Players.Active(); } catch (Exception e) { Log("play time: " + e.Message); }
        DateTime? until = null;
        if (active != null && Players.Kind(active) == "child")
            try
            {
                var al = Players.Allowance(active, DateTime.Now);
                while (!al.ok)
                {
                    Log($"play time: {active.name} may not play now ({al.why})");
                    var lim = active.limit!;
                    string tEn = al.why == "hours" ? $"Play time is {lim.from} to {lim.to}" : "No play time left today", tAr = al.why == "hours" ? $"وقت اللعب من {lim.from} إلى {lim.to}" : "خلص وقت لعبك اليوم";
                    var items = new List<(string file, string en, string ar)> { ("", "Back to the games", "رجوع للألعاب"), ("", "Admin: 30 more minutes", "المسؤول: 30 دقيقة زيادة") };
                    int c = await Ask("time", 0, done => Pickers.PickVersion(items, done, tEn, tAr));
                    if (c != 1) return false;
                    var admins = Players.Load().list.Where(p => Players.Kind(p) == "admin" && p.code != "").ToList();
                    if (admins.Count > 0 && await AskCode(admins)) { Players.Grant(active.id, 30); Log("play time: the admin added 30 minutes"); }
                    al = Players.Allowance(active, DateTime.Now);
                }
                until = al.until; if (until != null) Log($"play time: {active.name} until {until:HH:mm}");
            }
            catch (Exception e) { Log("play time: " + e.Message); }

        // ---------- the emulator's settings for these players (fast: files of a few KB)
        string? ruser = null;
        await Sdl2Order();
        homeMenu = MenuButton() == "home";   // (again: the game is known now, and it may have its own menu button)
        if (GameMenu() is { } gm) Log($"menu button for this game: {gm} only");
        await Task.Run(() =>
        {
            ruser = PlayerSaves(who, pBase);
            if (players.Count == 0) Log("No controllers found: the emulator's controller settings left as they are");
            if (players.Count > 0 || E.Adapter == "retroarch") Adapter(homeMenu);   // (RetroArch: its file also has the video driver and the cheats' commands, the keyboard needs them too)
        });
        try { return await Run(who, pBase, active, until, homeMenu, ruser); }
        finally { FriendLink.Current?.Dispose(); }   // (a game with a friend is over, also when the start went wrong on the way)
    }

    // ---------------- each emulator keeps this player's saves apart ("main": the emulator's own places); RPCS3's user back
    string? PlayerSaves(Player? who, string? pBase)
    {
        string? ruser = null;
        string PDir(string rel) { var d = Path.Combine(pBase!, rel); Directory.CreateDirectory(d); return d; }
        try
        {
            switch (Emu)
            {
                case "retroarch":
                {
                    var l = pBase != null ? new[] { $"savefile_directory = \"{PDir(@"RetroArch\saves")}\"", $"savestate_directory = \"{PDir(@"RetroArch\states")}\"" } : Array.Empty<string>();
                    var f = Path.Combine(here, @"runtime\retroarch-player.cfg"); Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllLines(f, l, new UTF8Encoding(false));
                    break;
                }
                case "duckstation":
                {
                    var f = Path.Combine(root, E.Ini); var t = ReadRaw(f);
                    t = SetKey(t, "Folders", "MemoryCards", pBase != null ? PDir(@"DuckStation\memcards") : "memcards"); t = SetKey(t, "Folders", "SaveStates", pBase != null ? PDir(@"DuckStation\savestates") : "savestates"); WriteRaw(f, t);
                    break;
                }
                case "pcsx2":
                {
                    var f = Path.Combine(root, E.Ini); var t = ReadRaw(f);
                    t = SetKey(t, "Folders", "MemoryCards", pBase != null ? PDir(@"PCSX2\memcards") : "memcards"); t = SetKey(t, "Folders", "Savestates", pBase != null ? PDir(@"PCSX2\sstates") : "sstates"); WriteRaw(f, t);
                    break;
                }
                case "dolphin":
                {
                    var f = Path.Combine(root, @"Emulators\Dolphin\User\Config\Dolphin.ini"); var t = ReadRaw(f);
                    t = SetKey(t, "General", "NANDRootPath", pBase != null ? PDir(@"Dolphin\Wii") : "");
                    t = SetKey(t, "Core", "GCIFolderAPathOverride", pBase != null ? PDir(@"Dolphin\GC\Card A") : ""); WriteRaw(f, t);
                    break;
                }
                case "lichii" or "fritchii":
                {
                    ModStore.FpsAtStart();   // (one frame rate only: the store's mod wins over a community cheat)
                    int ix = 0;
                    if (pBase != null)
                    {
                        var me = who!; var was = me.yuzu;
                        ix = Players.YuzuUser(me); if (me.yuzu != null && me.yuzu != was) Players.KeepYuzu(me);
                    }
                    var f = Path.Combine(root, E.Ini); var t = ReadRaw(f);
                    t = Regex.Replace(t, @"(?m)^current_user\\default=.*$", @"current_user\default=false"); t = Regex.Replace(t, @"(?m)^current_user=.*$", "current_user=" + ix); WriteRaw(f, t);
                    break;
                }
                case "cemu":
                {
                    uint cid = pBase != null ? Players.CemuUser(who!) : 0x80000001;
                    if (pBase != null) { Players.Load(); Players.UseCemuOnline(who!, cid, Players.OnlineUser(who)); }   // online: main's Pretendo sign-in (sharing on) or their own
                    var f = Path.Combine(root, @"Emulators\Cemu\settings.xml"); var t = ReadRaw(f); var t2 = Regex.Replace(t, @"(?s)(<Account>\s*<PersistentId>)\d+(</PersistentId>)", "${1}" + cid + "${2}");
                    if (t2 != t) WriteRaw(f, t2);
                    break;
                }
                case "rpcs3":
                {
                    ruser = Players.Rpcs3User(pBase != null ? who! : new Player { id = "main" });
                    Players.Load(); bool rpcn = Players.UseRpcs3Online(pBase != null ? Players.OnlineUser(who) : "main");   // online: main's RPCN sign-in (sharing on) or their own
                    Log("RPCN: " + (rpcn ? "signed in" : "none (offline)"));
                    break;
                }
            }
        }
        catch (Exception e) { Log("player saves: " + e.Message); }
        return ruser;
    }

    // ---------------- each player's buttons on their own controller, as each emulator wants it
    /// «Select على لوحة اللمس» for this game (Game settings; Setup: on for TOTK, Super Mario Odyssey and Breath of the Wild only)
    bool? touchSel;
    bool TouchSel()
    {
        if (touchSel is { } b) return b;
        if (gsKey == "") LoadGameSettings();
        touchSel = GameSetting.TouchSel(Emu, Core, Rom + " " + gsRom, gsMine.GetValueOrDefault("touchsel"));
        if (touchSel == true) Log("Select on the touchpad: on (the menu: a quick press of Select)");
        return touchSel.Value;
    }
    /// a Wii game: what the players have in it (WiiPads.Kinds; a GameCube game: "gc"). With a friend, each on their own PC: what the two sides settled on
    string WiiKind()
    {
        if (!WiiPads.IsWii(Rom)) return "gc"; if (Room is DolphinRoom { Pads: not "" } r) return r.Pads;
        if (gsKey == "") LoadGameSettings();
        return WiiPads.Of(Rom, gsMine.GetValueOrDefault("wiipad"));
    }
    void Adapter(bool homeMenu)
    {
        if (E.Adapter == "") return;
        switch (E.Adapter)
        {
            case "retroarch":
            {
                var lines = new List<string>();
                // (Ps2Play: that RetroArch counts the controllers as this program does, with SDL 3)
                if (Room is RaRoom { Kit: true }) { for (int i = 0; i < 4; i++) lines.Add($"input_player{i + 1}_joypad_index = \"{(i < players.Count && pads.IndexOf(players[i]) is >= 0 and var at ? at : 15)}\""); }
                else if (players.Count > 0) for (int i = 0; i < 4; i++) lines.Add($"input_player{i + 1}_joypad_index = \"{(i < players.Count && players[i].Sdl2Index >= 0 ? players[i].Sdl2Index : 15)}\"");   // 15 = none (never -1: RetroArch crashes on it)
                if (Core == "azahar") lines.Add("video_driver = \"glcore\"");
                else if (RaVideo.Driver(root) is var vd && vd != "vulkan") lines.Add($"video_driver = \"{vd}\"");   // (no Vulkan on this PC, or it failed here: RaVideo.cs)
                // in-game menu cheats: the game's cheat list loads by itself, the menu turns cheats on/off over the network command port
                lines.AddRange(new[] { "network_cmd_enable = \"true\"", "network_cmd_port = \"55355\"", "apply_cheats_after_load = \"true\"" });
                if (homeMenu) lines.Add("input_menu_toggle_btn = \"99\"");   // Home is our menu: RetroArch's own menu stays on F1 only
                // Select on the touchpad (SDL2's touchpad button, 20) for each player whose pad has one
                if (TouchSel()) for (int i = 0; i < Math.Min(4, players.Count); i++) if (players[i].HasTouchpad) lines.Add($"input_player{i + 1}_select_btn = \"20\"");
                if (StartSelectOurs()) lines.AddRange(new[] { "input_exit_emulator_btn = \"nul\"", "input_menu_toggle_gamepad_combo = \"0\"", "input_quit_gamepad_combo = \"0\"" });
                File.WriteAllLines(raCfg, lines, new UTF8Encoding(false));
                break;
            }
            case "sdlslots":
            {
                var ini = Path.Combine(root, E.Ini); var t = ReadRaw(ini);
                var tpl = File.ReadAllText(Path.Combine(here, "templates", E.Template));
                if (homeMenu) tpl = Regex.Replace(tpl, @"(?m)^Analog = SDL-0/Guide\r?\n", "", I);   // (Home is our menu; the analog mode turns on by itself)
                // 2 players or fewer: no Multitap (player 1 = Pad1, player 2 = Pad2); 3 or 4: Multitap on port 1, players on Pad1 Pad3 Pad4 Pad5
                bool multi = players.Count > 2; int[] padFor = multi ? new[] { 1, 3, 4, 5 } : new[] { 1, 2 };
                var mt = E.Multitap!.Value; t = SetKey(t, mt.Section, mt.Key, multi ? mt.On : mt.Off);
                for (int pad = 1; pad <= 5; pad++)
                {
                    int pi = Array.IndexOf(padFor, pad);
                    var body = pi >= 0 && pi < players.Count ? Regex.Replace(tpl, @"SDL-\d+/", $"SDL-{players[pi].SdlSlot}/", I) : "Type = None";
                    if (pi >= 0 && pi < players.Count && players[pi].HasTouchpad && TouchSel()) body = Regex.Replace(body, @"(?m)^(Select = SDL-\d+/)Back\b", "${1}Touchpad", I);   // (Select on the touchpad)
                    t = SetSection(t, "Pad" + pad, body);
                }
                if (players.Count >= 1) { var hk = GetSection(t, "Hotkeys"); if (!string.IsNullOrEmpty(hk)) t = SetSection(t, "Hotkeys", Regex.Replace(hk, @"SDL-\d+/", $"SDL-{players[0].SdlSlot}/", I)); }
                WriteRaw(ini, t);
                break;
            }
            case "dolphin":
            {
                // a GameCube controller for each player, the Wii Remote off (it would use the keyboard); a Wii game that takes no such controller: a
                // Wii Remote for each player, the GameCube controllers off (WiiPads.cs)
                var wii = WiiKind(); if (wii != "gc") Log("Wii controller: " + wii);
                var cfg = Path.Combine(root, @"Emulators\Dolphin\User\Config");
                var tpl = File.ReadAllText(Path.Combine(here, @"templates\dolphin-gcpad.txt"));
                // Zelda Wind Waker / Twilight Princess (GameCube): the C-stick camera turns the other way and the game has no option: flipped
                if (Regex.IsMatch(Rom, @"\\GameCube\\", I) && Regex.IsMatch(Rom, "Wind Waker|Twilight Princess", I))
                    tpl = Regex.Replace(Regex.Replace(tpl, "C-Stick/Left = `Right X-`", "C-Stick/Left = `Right X+`", I), @"C-Stick/Right = `Right X\+`", "C-Stick/Right = `Right X-`", I);
                string gc = ReadRaw(cfg + @"\GCPadNew.ini"), dolIni = ReadRaw(cfg + @"\Dolphin.ini"), wm = ReadRaw(cfg + @"\WiimoteNew.ini");
                for (int i = 0; i < 4; i++)
                {
                    if (i < players.Count && wii != "gc")
                    {
                        var p = players[i]; var same = pads.Where(x => x.RawName.Equals(p.RawName, StringComparison.OrdinalIgnoreCase)).ToList(); int n = same.IndexOf(p);
                        wm = SetSection(wm, $"Wiimote{i + 1}", WiiPads.Body(wii, $"SDL/{n}/{p.RawName}", !homeMenu).Replace("\n", "\r\n")); gc = SetSection(gc, $"GCPad{i + 1}", "Device = "); dolIni = SetKey(dolIni, "Core", $"SIDevice{i}", "0"); continue;
                    }
                    if (i < players.Count)
                    {
                        var p = players[i]; var same = pads.Where(x => x.RawName.Equals(p.RawName, StringComparison.OrdinalIgnoreCase)).ToList(); int n = same.IndexOf(p);
                        gc = SetSection(gc, $"GCPad{i + 1}", $"Device = SDL/{n}/{p.RawName}\r\n" + tpl);
                        dolIni = SetKey(dolIni, "Core", $"SIDevice{i}", "6");
                    }
                    else { gc = SetSection(gc, $"GCPad{i + 1}", "Device = "); dolIni = SetKey(dolIni, "Core", $"SIDevice{i}", "0"); }
                    wm = SetKey(wm, $"Wiimote{i + 1}", "Source", "0");
                }
                WriteRaw(cfg + @"\GCPadNew.ini", gc); WriteRaw(cfg + @"\Dolphin.ini", dolIni); WriteRaw(cfg + @"\WiimoteNew.ini", wm);
                break;
            }
            case "flycast":
            {
                // Dreamcast (Flycast, picked for this game): each controller on its own port (0-3), keyboard and mouse off
                var ini = Path.Combine(root, @"Emulators\Flycast\emu.cfg"); var t = ReadRaw(ini);
                for (int j = 0; j < 8; j++) if (Regex.IsMatch(t, $@"(?m)^maple_sdl_joystick_{j}\s*=", I)) t = SetKey(t, "input", $"maple_sdl_joystick_{j}", "-1");
                for (int i = 0; i < 4; i++)
                {
                    var dev = i < players.Count ? "0" : "10";
                    t = SetKey(t, "input", $"device{i + 1}", dev);
                    t = SetKey(t, "input", $"device{i + 1}.1", dev == "0" ? "1" : "10");
                    t = SetKey(t, "input", $"device{i + 1}.2", dev == "0" ? "1" : "10");
                    if (i < players.Count) t = SetKey(t, "input", $"maple_sdl_joystick_{players[i].Sdl2Index}", $"{i}");
                }
                t = SetKey(t, "input", "maple_sdl_keyboard", "-1"); t = SetKey(t, "input", "maple_sdl_mouse", "-1");
                WriteRaw(ini, t);
                break;
            }
            case "melonds":
            {
                // DS (melonDS, picked for this game): one player. Button numbers differ between Sony controllers (HIDAPI) and Xbox ones (XInput)
                var ini = Path.Combine(root, @"Emulators\melonDS\melonDS.toml"); var p = players[0]; var t = ReadRaw(ini);
                var m = p.Guid.Length >= 30 && p.Guid.Substring(28, 2).Equals("78", StringComparison.OrdinalIgnoreCase)
                    ? new List<(string k, int v)> { ("A", 1), ("B", 0), ("X", 3), ("Y", 2), ("L", 4), ("R", 5), ("Select", 6), ("Start", 7), ("Up", 257), ("Right", 258), ("Down", 260), ("Left", 264) }
                    : new List<(string k, int v)> { ("A", 1), ("B", 0), ("X", 3), ("Y", 2), ("L", 9), ("R", 10), ("Select", 4), ("Start", 6), ("Up", 11), ("Down", 12), ("Left", 13), ("Right", 14) };
                if (!Regex.IsMatch(t, @"(?m)^\[Instance0\.Joystick\]", I)) t = t.TrimEnd() + "\r\n\r\n[Instance0.Joystick]\r\n" + string.Join("\r\n", m.Select(x => $"{x.k} = -1")) + "\r\n";
                if (!Regex.IsMatch(t, @"(?m)^\[Instance0\]", I)) t = t.TrimEnd() + "\r\n\r\n[Instance0]\r\nJoystickID = 0\r\n";
                if (!Regex.IsMatch(t, @"(?ms)^\[Instance0\]\r?\n(?:(?!^\[).)*?^JoystickID = ", I)) t = new Regex(@"(?m)^\[Instance0\]\r?\n").Replace(t, "[Instance0]\r\nJoystickID = 0\r\n", 1);
                foreach (var (k, v) in m)
                {
                    if (Regex.IsMatch(t, $@"(?ms)^\[Instance0\.Joystick\]\r?\n(?:(?!^\[).)*?^{k} = ", I)) t = Regex.Replace(t, $@"(?ms)(^\[Instance0\.Joystick\]\r?\n(?:(?!^\[).)*?^){k} = -?\d+", "${1}" + $"{k} = {v}");
                    else t = new Regex(@"(?m)^\[Instance0\.Joystick\]\r?\n").Replace(t, $"[Instance0.Joystick]\r\n{k} = {v}\r\n", 1);
                }
                t = Regex.Replace(t, @"(?ms)(^\[Instance0\]\r?\n(?:(?!^\[).)*?^)JoystickID = -?\d+", "${1}" + $"JoystickID = {p.Sdl2Index}");
                WriteRaw(ini, t);
                break;
            }
            case "yuzu":
            {
                // Lichii / Fritchii: player 1's buttons for every player, each on their own controller (guid + port)
                var ini = Path.Combine(root, E.Ini); var t = ReadRaw(ini);
                var lines = (GetSection(t, "Controls") ?? "").Split('\n').Select(x => x.TrimEnd('\r')).Where(x => x != "").ToList();
                var tplLines = File.ReadAllLines(Path.Combine(here, @"templates\lichii-controls.txt")).Where(x => Regex.IsMatch(x, "^player_0_", I)).ToList();
                var output = new List<string>();
                // handheld mode (weak PCs): player 1 is the Switch's own "handheld" controller (type 4, slot 8), or the games ignore it
                bool handheld = Regex.IsMatch(t, @"(?m)^use_docked_mode\\default=false", I) && Regex.IsMatch(t, @"(?m)^use_docked_mode=0\b", I);
                var p0 = new List<string>();
                output.AddRange(lines.Where(x => !Regex.IsMatch(x, "^player_[0-8]_", I)));
                for (int i = 0; i < 8; i++)
                {
                    output.Add($"player_{i}_type\\default=false"); output.Add($"player_{i}_type={(i == 0 && handheld ? 4 : 0)}");   // (\default=false: else Lichii keeps its own)
                    if (i < players.Count)
                    {
                        var p = players[i]; var same = pads.Where(x => x.GuidNoCrc.Equals(p.GuidNoCrc, StringComparison.OrdinalIgnoreCase)).ToList(); int port = same.IndexOf(p);
                        output.Add($"player_{i}_connected\\default=false"); output.Add($"player_{i}_connected=true");
                        foreach (var l in tplLines)
                        {
                            var nl = Regex.Replace(l, "^player_0_", $"player_{i}_", I);
                            var gid = p.GuidNoCrc;   // (Launch.ps1's SDL2 GUID way is for an emulator marked Sdl2Guid: none is)
                            if (Regex.IsMatch(nl, "engine:sdl", I)) nl = Regex.Replace(Regex.Replace(nl, "guid:[0-9a-f]+", "guid:" + gid, I), @"port:\d+", "port:" + port, I);
                            // Select on the touchpad (on by itself in TOTK / Super Mario Odyssey: their PS button mods show the touchpad for "−")
                            // ("−" in the template is the touchpad of a DualSense: off, it goes on Select / Create)
                            if (Regex.IsMatch(nl, @"^player_\d+_button_minus=", I) && Regex.IsMatch(nl, "engine:sdl", I) && (TouchSel() ? p.TouchpadButton : p.BackButton) is >= 0 and var mb)
                                nl = Regex.Replace(nl, @"button:\d+", "button:" + mb, I);
                            if (homeMenu && Regex.IsMatch(nl, @"^player_\d+_button_home=", I)) nl = Regex.Replace(nl, "=.*$", "=\"engine:keyboard,code:0,toggle:0\"", I);   // (Home is our menu)
                            output.Add(nl); if (i == 0) p0.Add(nl);
                        }
                    }
                    else { output.Add($"player_{i}_connected\\default=false"); output.Add($"player_{i}_connected=false"); }
                }
                output.Add("player_8_type\\default=false"); output.Add("player_8_type=4"); output.Add("player_8_connected\\default=false"); output.Add($"player_8_connected={(handheld && p0.Count > 0 ? "true" : "false")}");
                if (handheld) foreach (var l in p0) output.Add(Regex.Replace(l, "^player_0_", "player_8_", I));
                WriteRaw(ini, SetSection(t, "Controls", string.Join("\r\n", output)));
                break;
            }
            case "cemu":
            {
                // Wii U: a file for each player (controller0..3), each a Pro Controller
                var dir = Path.Combine(root, @"Emulators\Cemu\controllerProfiles"); Directory.CreateDirectory(dir);   // (a Cemu never opened has no such folder yet)
                var blk = File.ReadAllText(Path.Combine(here, @"templates\cemu-controller-block.xml"));
                for (int i = 0; i < 8; i++)
                {
                    var f = Path.Combine(dir, $"controller{i}.xml");
                    if (i < players.Count)
                    {
                        var p = players[i];
                        var cg = p.Guid2 != "" ? p.Guid2 : p.Guid;   // Cemu 2.x uses SDL2: that GUID (its bus byte can differ from SDL3)
                        var same = pads.Where(x => (x.Guid2 != "" ? x.Guid2 : x.Guid).Equals(cg, StringComparison.OrdinalIgnoreCase)).ToList(); int k = same.IndexOf(p);
                        var b = blk.Replace("{UUID}", $"{k}_{cg}").Replace("{NAME}", System.Security.SecurityElement.Escape(p.RawName));
                        if (!p.HasTouchpad || !TouchSel()) b = Regex.Replace(b, @"(<mapping>10</mapping>\s*<button>)20(</button>)", "${1}4${2}");   // "−" on the touchpad (Select on the touchpad), else on Select
                        var xml = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<emulated_controller>\n\t<type>Wii U Pro Controller</type>\n" + b + "\n</emulated_controller>\n";
                        File.WriteAllText(f, xml, new UTF8Encoding(false));
                    }
                    else if (File.Exists(f)) File.Delete(f);
                }
                break;
            }
            case "rpcs3":
            {
                // PS3: a Sony controller = the DualSense handler, Xbox / Nacon = XInput; every player gets player 1's buttons
                var xmap = new (string k, string v)[] { ("Cross", "A"), ("Circle", "B"), ("Square", "X"), ("Triangle", "Y"), ("Options", "Start"), ("Share", "Back"), ("PS Button", "Guide"), ("L1", "LB"), ("R1", "RB"), ("L2", "LT"), ("R2", "RT"), ("L3", "LS"), ("R3", "RS") };
                int sonyCount = 0; var plan = new List<(string h, string dev)>();
                for (int i = 0; i < players.Count; i++)
                {
                    var p = players[i];
                    if (p.Vendor == 1356) { sonyCount++; plan.Add(("DualSense", $"DualSense Pad #{sonyCount}")); }
                    else if (p.Guid.Length >= 30 && p.Guid.Substring(28, 2).Equals("78", StringComparison.OrdinalIgnoreCase)) plan.Add(("XInput", $"XInput Pad #{p.PlayerIndex + 1}"));
                    else { plan.Add(("Null", "Null")); Log($"RPCS3: {p.Name} is not DualSense/XInput, player {i + 1} left empty"); }
                }
                // no controller settings yet (a fresh RPCS3): ours as the global profile
                var gy = Path.Combine(root, @"Emulators\RPCS3\config\input_configs\global\Default.yml");
                if (!File.Exists(gy)) { Directory.CreateDirectory(Path.GetDirectoryName(gy)!); File.Copy(Path.Combine(here, @"templates\rpcs3-input.yml"), gy); }
                var cfgs = Path.Combine(root, @"Emulators\RPCS3\config\input_configs");
                foreach (var yml in Directory.Exists(cfgs) ? Directory.EnumerateFiles(cfgs, "*.yml", SearchOption.AllDirectories).ToList() : new())
                {
                    var dirName = Path.GetFileName(Path.GetDirectoryName(yml)!); if (dirName.Equals("input_configs", StringComparison.OrdinalIgnoreCase)) continue;
                    var t = ReadRaw(yml);
                    var blocks = Regex.Matches(t, @"(?ms)^Player (\d) Input:\r?\n.*?(?=^\S|\z)");
                    if (blocks.Count == 0) continue;
                    var cfgPart = Regex.Match(blocks[0].Value, @"(?ms)^  Config:\r?\n.*").Value;   // player 1's buttons
                    var sb = new StringBuilder(); int last = 0;
                    foreach (Match bm in blocks)
                    {
                        sb.Append(t, last, bm.Index - last); last = bm.Index + bm.Length;
                        int n = int.Parse(bm.Groups[1].Value); string body;
                        if (n <= plan.Count)
                        {
                            var (h, dev) = plan[n - 1]; var c = cfgPart;
                            // the PS button: our menu when the player chose Home (empty here), else RPCS3's
                            c = Regex.Replace(c, @"(?m)^(\s*PS Button:\s).*$", "${1}" + (homeMenu ? "\"\"" : "PS Button"));
                            if (h == "XInput") foreach (var (k, v) in xmap) c = Regex.Replace(c, $@"(?m)(:\s){Regex.Escape(k)}\s*$", "${1}" + v);
                            body = $"Player {n} Input:\r\n  Handler: {h}\r\n  Device: \"{dev}\"\r\n" + c;
                            if (h == "Null") body = $"Player {n} Input:\r\n  Handler: \"Null\"\r\n  Device: \"Null\"\r\n" + c;
                        }
                        else
                        {
                            body = Regex.Replace(bm.Value, @"(?m)^  Handler:.*$", "  Handler: \"Null\"");
                            body = Regex.Replace(body, @"(?m)^  Device:.*$", "  Device: \"Null\"");
                        }
                        sb.Append(body);
                    }
                    sb.Append(t, last, t.Length - last);
                    var bak = Path.Combine(here, @"backup\rpcs3", dirName + "-" + Path.GetFileName(yml)); if (!File.Exists(bak)) { Directory.CreateDirectory(Path.GetDirectoryName(bak)!); File.Copy(yml, bak); }
                    WriteRaw(yml, sb.ToString());
                }
                break;
            }
        }
    }

    // ---------------- BIOS, firmware or keys the game's system needs (Tools\Setup\catalog.json, as the Repair page checks)
    internal static List<JsonNode> MissingFiles(string romPath, string root)
    {
        var catFile = Path.Combine(root, @"Tools\Setup\catalog.json");
        var cat = JsonNode.Parse(File.Exists(catFile) ? File.ReadAllText(catFile, Encoding.UTF8) : Setup.Installer.AssetText("catalog.json"))!;
        var sysOf = new Dictionary<string, (JsonNode e, string id)>(StringComparer.OrdinalIgnoreCase);
        foreach (var ce in cat["emulators"]!.AsArray().Select(x => x!))
            foreach (var cs in (ce["systems"] as JsonArray ?? new()).Select(x => x!)) { sysOf[(string?)cs["folder"] ?? ""] = (ce, (string?)cs["id"] ?? ""); sysOf.TryAdd((string?)cs["id"] ?? "", sysOf[(string?)cs["folder"] ?? ""]); }
        (JsonNode e, string id)? hit = null;
        for (var d = Path.GetDirectoryName(romPath); hit == null && !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d)) if (sysOf.TryGetValue(Path.GetFileName(d), out var h)) hit = h;
        var miss = new List<JsonNode>(); if (hit == null) return miss;
        var alsoIn = new Dictionary<string, string[]> { ["ps3fw"] = new[] { @"Emulators\RPCS3\dev_flash\vsh\module" }, ["swfw"] = new[] { @"Emulators\Lichii\user\nand\system\Contents\registered", @"Emulators\Fritchii\user\nand\system\Contents\registered" } };
        foreach (var it in (hit.Value.e["files"] as JsonArray ?? new()).Select(x => x!))
        {
            if ((bool?)it["required"] != true || ((string?)it["system"] is { Length: > 0 } s0 && s0 != hit.Value.id)) continue;
            if (NewConsoles.Have((string?)it["id"] ?? "") is { } there) { if (!there) miss.Add(it); continue; }
            var id = (string?)it["id"] ?? ""; var extra = alsoIn.GetValueOrDefault(id) ?? Array.Empty<string>();
            var dests = (it["dest"] is JsonArray da ? da.Select(x => (string?)x ?? "") : new[] { (string?)it["dest"] ?? "" }).Concat(extra);
            bool have = false;
            foreach (var dd in dests)
            {
                if (dd == "") continue; var p = Path.Combine(root, dd); if (!Directory.Exists(p) && !File.Exists(p)) continue;
                var pats = (it["match"] is JsonArray ma ? ma.Select(x => (string?)x ?? "") : new[] { (string?)it["match"] ?? "" }).Where(x => x != "").ToList();
                if (extra.Contains(dd)) pats.AddRange(new[] { "*.self", "*.nca" });
                IEnumerable<string> files; try { files = Directory.Exists(p) ? Directory.EnumerateFiles(p, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }) : new[] { p }; } catch { continue; }
                var ff = files.Where(f => pats.Any(m => Like(Path.GetFileName(f), m))).ToList();
                if (ff.Count > 0 && Setup.Bios.Enough(it, ff)) { have = true; break; }
            }
            // (by what is inside the files and by the game's region, found under another name too: Setup/Bios.cs)
            if (Setup.Bios.Lack(it, romPath, () => have) is { } lack) miss.Add(lack);
        }
        if (hit.Value.id == Setup.Arcade.System && Setup.Arcade.Lack(romPath) is { } al) miss.Insert(0, al);
        return miss;
    }
    /// PowerShell's -like (* and ?, any case)
    static bool Like(string s, string pat) => Regex.IsMatch(s, "^" + Regex.Escape(pat).Replace(@"\*", ".*").Replace(@"\?", ".") + "$", I | RegexOptions.Singleline);

    // ---------------- game settings (the in-game menu's "Game Settings", the game's page): picture settings for this game only
    // Tools\game-settings.json: { "<game path from the root>": { "res": "high", "wide": "on", "aspect": "4:3", "shader": "crt" } }
    string gsFile = "", gsKey = ""; JsonObject gsAll = new(); readonly Dictionary<string, string> gsMine = new();
    readonly Dictionary<string, string> gsRestore = new(); readonly Dictionary<string, List<string>> gsPatchBack = new();
    static readonly Dictionary<string, string> RaCoreDir = new() { ["mesen"] = "Mesen", ["snes9x"] = "Snes9x", ["genesis_plus_gx"] = "Genesis Plus GX", ["picodrive"] = "PicoDrive", ["bluemsx"] = "blueMSX", ["mupen64plus_next"] = "Mupen64Plus-Next", ["mednafen_saturn"] = "Beetle Saturn", ["flycast"] = "Flycast", ["mgba"] = "mGBA", ["gearsystem"] = "Gearsystem", ["stella"] = "Stella", ["prosystem"] = "ProSystem", ["mednafen_pce_fast"] = "Beetle PCE Fast", ["fbneo"] = "FinalBurn Neo", ["azahar"] = "Azahar", ["melondsds"] = "melonDS DS", ["ppsspp"] = "PPSSPP" };
    string GsKey(string file, string orElse) { try { var f = Path.GetFullPath(file); var r0 = Path.GetFullPath(root).TrimEnd('\\') + "\\"; return f.StartsWith(r0, StringComparison.OrdinalIgnoreCase) ? f[r0.Length..] : f; } catch { return orElse; } }
    void LoadGameSettings()
    {
        gsFile = Path.Combine(root, @"Tools\game-settings.json");
        var gsOld = gsRom != "" ? gsRom[Math.Min(gsRom.Length, root.TrimEnd('\\').Length)..].TrimStart('\\') : "";   // (how it was written until 0.23)
        gsKey = gsRom != "" ? GsKey(gsRom, gsOld) : "";
        if (File.Exists(gsFile)) try { gsAll = JsonNode.Parse(File.ReadAllText(gsFile, Encoding.UTF8)) as JsonObject ?? new(); } catch (Exception e) { Log("game settings: " + e.Message); }
        // (keys in any case, as PowerShell's hashtable had them)
        void Move(string from)
        {
            if (from == "" || from.Equals(gsKey, StringComparison.OrdinalIgnoreCase) || RealKey(gsAll, from) is not { } f || gsAll[f] == null) return;
            if (RealKey(gsAll, gsKey) is not { } k || gsAll[k] == null) gsAll[gsKey] = gsAll[f]!.DeepClone();
            gsAll.Remove(f);
        }
        Move(gsOld);
        // until 0.24 a translated or modded version had settings of its own: they become the game's, if it has none
        Move(Rom != "" && !Rom.Equals(gsRom, StringComparison.OrdinalIgnoreCase) ? GsKey(Rom, "") : "");
        if (gsKey != "" && Prop(gsAll, gsKey) is JsonObject mine) foreach (var kv in mine) gsMine[kv.Key] = kv.Value?.ToString() ?? "";
    }
    void EditGameFile(string f, Func<string, string> fn)
    {
        if (!File.Exists(f)) return;
        if (!gsRestore.ContainsKey(f)) gsRestore[f] = ReadRaw(f);
        WriteRaw(f, fn(ReadRaw(f)));
    }
    /// this PS2 game's own PCSX2 file (gamesettings\<serial>_<CRC>.ini), from the game files scan or the number noted after it was played
    string? Ps2GameIni()
    {
        int r0 = root.TrimEnd('\\').Length + 1; string rel = Path.GetFullPath(romListed), relRaw = romListed; rel = rel.Length >= r0 ? rel[r0..] : rel; relRaw = relRaw.Length >= r0 ? relRaw[r0..] : relRaw;
        string? id = null, crc = null;
        try { foreach (var g in JsonNode.Parse(File.ReadAllText(Path.Combine(root, @"Tools\game-files.json"), Encoding.UTF8))?["games"]?.AsArray() ?? new()) if (((string?)g?["file"] ?? "").Equals(rel, StringComparison.OrdinalIgnoreCase)) { id = (string?)g!["id"]; crc = (string?)g["crc"]; break; } } catch { }
        if (id == null || crc == null)
            try { var pj = JsonNode.Parse(File.ReadAllText(Path.Combine(root, @"Tools\game-ids-played.json"), Encoding.UTF8)) as JsonObject; var p = Prop(pj, relRaw) ?? Prop(pj, rel); if (p != null) { id = (string?)p["id"]; crc = (string?)p["crc"]; } } catch { }
        if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(crc)) { var f = Path.Combine(root, $@"Emulators\PCSX2\gamesettings\{id}_{crc}.ini"); if (File.Exists(f)) return f; }
        return null;
    }
    /// a property of a JSON object by name, any case (PowerShell's $obj.$name)
    static JsonNode? Prop(JsonObject? o, string name) => o == null ? null : o.FirstOrDefault(kv => kv.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
    static string? RealKey(JsonObject o, string name) => o.Select(kv => kv.Key).FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase));
    /// this PS1 game's own DuckStation files (gamesettings\<serial>.ini), every disc's, from the game files scan
    List<string> DsGameInis()
    {
        var files = new List<string> { romListed }; int r0 = root.TrimEnd('\\').Length + 1;
        try
        {
            if (romListed.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase)) files.AddRange(File.ReadAllLines(romListed).Select(l => l.Trim()).Where(l => l != "" && !l.StartsWith('#')).Select(l => Path.Combine(Path.GetDirectoryName(romListed)!, l)));
            var rels = files.Select(f => Path.GetFullPath(f)).Where(f => f.Length > r0).Select(f => f[r0..]).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return (JsonNode.Parse(File.ReadAllText(Path.Combine(root, @"Tools\game-files.json"), Encoding.UTF8))?["games"]?.AsArray() ?? new()).Where(g => rels.Contains((string?)g?["file"] ?? "") && !string.IsNullOrEmpty((string?)g!["id"]))
                .Select(g => Path.Combine(root, $@"Emulators\DuckStation\gamesettings\{(string)g!["id"]!}.ini")).Distinct().Where(File.Exists).ToList();
        }
        catch { return new(); }
    }
    /// the 16:9 patch lines of a game's own file, out for this game (UndoGameSettings puts them back)
    void NoWidePatch(string? gi)
    {
        if (gi == null || gsPatchBack.ContainsKey(gi)) return;
        var t = ReadRaw(gi); var ps = Regex.Match(t, @"(?ms)^\[Patches\]\r?\n(.*?)(?=^\[|\z)");
        const string W = @"^\s*Enable\s*=.*(Widescreen|16:9|16x9)";
        var gone = ps.Success ? Regex.Split(ps.Groups[1].Value, @"\r?\n").Where(l => Regex.IsMatch(l, W, I)).ToList() : new();
        if (gone.Count == 0) return;
        gsPatchBack[gi] = gone;
        var kept = string.Concat(Regex.Split(ps.Groups[1].Value, @"(?<=\n)").Where(l => !Regex.IsMatch(l, W, I)));
        WriteRaw(gi, t[..ps.Groups[1].Index] + kept + t[(ps.Groups[1].Index + ps.Groups[1].Length)..]);
    }
    void UndoGameSettings()
    {
        foreach (var (f, t) in gsRestore) WriteRaw(f, t); if (gsRestore.Count > 0) Log("game settings: put back"); gsRestore.Clear();
        foreach (var (f, lines) in gsPatchBack)
        {
            var t = ReadRaw(f); var add = string.Join("\r\n", lines.Where(l => !Regex.IsMatch(t, $@"(?m)^{Regex.Escape(l.Trim())}\s*$", I)));
            if (add != "") { t = Regex.IsMatch(t, @"(?m)^\[Patches\]\r?\n", I) ? new Regex(@"(?m)^\[Patches\]\r?\n").Replace(t, $"[Patches]\r\n{add}\r\n", 1) : $"[Patches]\r\n{add}\r\n\r\n" + t; WriteRaw(f, t); }
        }
        gsPatchBack.Clear();
    }
    void ApplyGameSettings(Dictionary<string, string> v)
    {
        var er = Path.Combine(root, "Emulators");
        string? res = v.GetValueOrDefault("res"), wide = v.GetValueOrDefault("wide"), shader = v.GetValueOrDefault("shader"), aspect = v.GetValueOrDefault("aspect"), hc = v.GetValueOrDefault("hardcore");
        bool noTex = v.GetValueOrDefault(TexPacks.Key) == "off";   // (its texture packs off on its page, «المودات»: for this game only)
        static string Of(string? k, params (string k, string v)[] m) => m.FirstOrDefault(x => x.k == k).v ?? "";
        switch (Emu)
        {
            case "duckstation":
                EditGameFile(er + @"\DuckStation\settings.ini", t =>
                {
                    if (!string.IsNullOrEmpty(res)) t = SetKey(t, "GPU", "ResolutionScale", Of(res, ("handheld", "4"), ("desktop", "8"), ("high", "9")));
                    if (!string.IsNullOrEmpty(wide)) { t = SetKey(t, "GPU", "WidescreenHack", wide == "on" ? "true" : "false"); t = SetKey(t, "Display", "AspectRatio", wide == "on" ? "16:9" : "Auto (Game Native)"); }
                    if (!string.IsNullOrEmpty(shader)) { bool on = shader == "crt"; t = SetKey(t, "PostProcessing", "Enabled", on ? "true" : "false"); if (on) { t = SetKey(t, "PostProcessing", "StageCount", "1"); t = SetKey(t, "PostProcessing", "Stage1", "crt-lottes"); } }
                    if (!string.IsNullOrEmpty(hc)) t = SetKey(t, "Cheevos", "ChallengeMode", hc == "on" ? "true" : "false");
                    if (noTex) t = SetKey(t, "TextureReplacements", "EnableTextureReplacements", "false");
                    return t;
                });
                if (wide == "off") foreach (var gi in DsGameInis()) NoWidePatch(gi);
                break;
            case "pcsx2":
                EditGameFile(er + @"\PCSX2\inis\PCSX2.ini", t =>
                {
                    if (!string.IsNullOrEmpty(res)) t = SetKey(t, "EmuCore/GS", "upscale_multiplier", Of(res, ("handheld", "2"), ("desktop", "5"), ("high", "6")));
                    // 16:9 also sets the picture shape: a game with its own 16:9 choice (I-Ninja) has no patch, and PCSX2 kept showing it at 4:3
                    if (!string.IsNullOrEmpty(wide)) { t = SetKey(t, "EmuCore", "EnableWideScreenPatches", wide == "on" ? "true" : "false"); t = SetKey(t, "EmuCore/GS", "AspectRatio", wide == "on" ? "16:9" : "Auto 4:3/3:2"); }
                    if (!string.IsNullOrEmpty(shader)) t = SetKey(t, "EmuCore/GS", "TVShader", Of(shader, ("off", "0"), ("scanlines", "1"), ("crt", "5")));   // (5 = Lottes CRT)
                    if (!string.IsNullOrEmpty(hc)) t = SetKey(t, "Achievements", "ChallengeMode", hc == "on" ? "true" : "false");
                    if (noTex) t = SetKey(t, "EmuCore/GS", "LoadTextureReplacements", "false");
                    return t;
                });
                // the game's own file turns its 16:9 patch on ([Patches] Enable = Widescreen 16:9): off means that line goes too, for this game
                if (wide == "off") NoWidePatch(Ps2GameIni());
                break;
            case "dolphin":
                EditGameFile(er + @"\Dolphin\User\Config\GFX.ini", t =>
                {
                    if (!string.IsNullOrEmpty(res)) t = SetKey(t, "Settings", "InternalResolution", Of(res, ("handheld", "2"), ("desktop", "4"), ("high", "6")));
                    if (!string.IsNullOrEmpty(wide)) t = SetKey(t, "Settings", "wideScreenHack", wide == "on" ? "True" : "False");
                    if (noTex) t = SetKey(t, "Settings", "HiresTextures", "False");
                    return t;
                });
                if (!string.IsNullOrEmpty(hc)) EditGameFile(er + @"\Dolphin\User\Config\RetroAchievements.ini", t => SetKey(t, "Achievements", "HardcoreEnabled", hc == "on" ? "True" : "False"));
                break;
            case "rpcs3":
                if (!string.IsNullOrEmpty(res)) EditGameFile(er + @"\RPCS3\config\config.yml", t => Regex.Replace(t, @"(?m)^(\s+Resolution Scale:) \d+", "${1} " + Of(res, ("handheld", "100"), ("desktop", "200"), ("high", "300")), I));
                break;
            case "ppsspp":
                if (!string.IsNullOrEmpty(res) || noTex)
                {
                    var ms = PpssppMemstick(er + @"\PPSSPP\memstick");
                    EditGameFile(ms + @"\PSP\SYSTEM\ppsspp.ini", t =>
                    {
                        if (!string.IsNullOrEmpty(res)) t = SetKey(t, "Graphics", "InternalResolution", Of(res, ("handheld", "3"), ("desktop", "6"), ("high", "8")));
                        return noTex ? SetKey(t, "Graphics", "ReplaceTextures", "False") : t;
                    });
                }
                break;
            case "lichii" or "fritchii":
                if (!string.IsNullOrEmpty(res)) EditGameFile(Path.Combine(root, E.Ini), t => Regex.Replace(Regex.Replace(t, @"(?m)^resolution_setup\\default=[^\r\n]*", @"resolution_setup\default=false", I), @"(?m)^resolution_setup=[^\r\n]*", "resolution_setup=" + Of(res, ("handheld", "3"), ("desktop", "5"), ("high", "6")), I));
                break;
            case "retroarch":
            {
                if (!RaCoreDir.TryGetValue(Core, out var cdName)) return;
                var cd = Path.Combine(er, "RetroArch", "config", cdName); var b = Path.GetFileNameWithoutExtension(Rom);
                string gcfg = Path.Combine(cd, b + ".cfg"), gsp = Path.Combine(cd, b + ".slangp");
                // this game's own settings over everything else (aspect ratio, rewind, less input delay, sharp pixels, hardcore)
                var cfgText = GameSetting.RaCfg(v.Where(kv => kv.Value != "").ToDictionary(kv => kv.Key, kv => kv.Value), false, "\r\n");
                if (cfgText != "") { Directory.CreateDirectory(cd); File.WriteAllText(gcfg, cfgText); }
                else if (File.Exists(gcfg) && GameSetting.RaOurs(ReadRaw(gcfg))) File.Delete(gcfg);   // only ours
                GameSetting.WriteRaOpt(cd, b, GameSetting.RaOpt(Core, v.Where(kv => kv.Value != "").ToDictionary(kv => kv.Key, kv => kv.Value), root), "\r\n");   // N64, Dreamcast, 3DS: resolution, 16:9
                if (!string.IsNullOrEmpty(shader)) { Directory.CreateDirectory(cd); File.WriteAllText(gsp, $"#reference \"../../shaders/shaders_slang/{GameSetting.RaShader(shader)}\"\r\n"); }
                else if (File.Exists(gsp) && Regex.IsMatch(ReadRaw(gsp), "^#reference \"\\.\\./\\.\\./shaders/shaders_slang/[^\"]+\"\\r?\\n$", I)) File.Delete(gsp);   // only ours
                break;
            }
        }
    }
    static string PpssppMemstick(string orElse) { try { return File.ReadAllText(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(orElse)!)!, "PPSSPP", "installed.txt")).Trim(); } catch { return orElse; } }
    Dictionary<string, string> SaveGameSettings(Dictionary<string, string> v)
    {
        // (the in-game menu knows only its own rows: the texture packs' switch of the game's page stays)
        if (gsMine.TryGetValue(TexPacks.Key, out var tex) && tex != "") v[TexPacks.Key] = tex;
        if (RealKey(gsAll, gsKey) is { } old) gsAll.Remove(old);
        if (v.Count > 0) { var o = new JsonObject(); foreach (var (k, x) in v) o[k] = x; gsAll[gsKey] = o; }
        File.WriteAllText(gsFile, gsAll.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), new UTF8Encoding(false));
        Log("game settings saved: " + string.Join(", ", v.Select(kv => $"{kv.Key}={kv.Value}")));
        return v;
    }

    /// the newest save state written in the last 2 minutes (to come back to the same spot after cheats or settings change)
    string? FreshState()
    {
        var (dir, pat) = Emu switch
        {
            "pcsx2" => (Path.Combine(root, @"Emulators\PCSX2\sstates"), "*.p2s"),
            "duckstation" => (Path.Combine(root, @"Emulators\DuckStation\savestates"), "*.sav"),
            "dolphin" => (Path.Combine(root, @"Emulators\Dolphin\User\StateSaves"), "*.s??"),
            _ => ("", "")
        };
        if (dir == "" || !Directory.Exists(dir)) return null;
        return new DirectoryInfo(dir).GetFiles(pat).Where(f => f.LastWriteTime > DateTime.Now.AddMinutes(-2)).OrderByDescending(f => f.LastWriteTime).FirstOrDefault()?.FullName;
    }
    static void ResetSlotKey(string file, string key, Action<string> log)
    {
        if (!File.Exists(file)) return;
        var t = File.ReadAllText(file); var n = Regex.Replace(t, $@"(?m)^({key}\s*=\s*)\d+", "${1}0");
        if (n != t) { File.WriteAllText(file, n); log("save slot: back to the first"); }
    }

    // ---------------- settings for one version only (DuckStation keeps game settings by disc serial, shared with the original)
    //   Silent Hill Arabic (from its translators, 2026-11-28): normal speed, PGXP Culling Correction off, no widescreen, no 60 FPS patch; texture pack on
    sealed record DsVersion(string Serial, (string s, string k, string v)[] Keys, bool NoPatches, bool NoFast, bool Textures);
    static readonly Dictionary<string, DsVersion> DsVersions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Silent Hill (USA) - AR"] = new("SLUS-00707", new[] { ("CPU", "OverclockEnable", "false"), ("GPU", "PGXPCulling", "false"), ("GPU", "WidescreenHack", "false") }, true, false, true),
    };

    // ---------------- from the game's settings to its end (Launch.ps1 from "game settings" to the last line)
    async Task<bool> Run(Player? who, string? pBase, Player? active, DateTime? until, bool homeMenu, string? ruser)
    {
        var exe = Path.Combine(root, E.Exe);
        string manual = "";
        try { if (Manual.Find(Rom) is { } mp) { manual = Manual.Pages(mp); Log("manual: " + mp); } } catch (Exception e) { Log("manual: " + e.Message); }

        LoadGameSettings();
        if (gsMine.Count > 0 || Emu == "retroarch") try { ApplyGameSettings(gsMine); if (gsMine.Count > 0) Log("game settings: " + string.Join(", ", gsMine.Select(kv => $"{kv.Key}={kv.Value}"))); } catch (Exception e) { Log("game settings not applied: " + e.Message); }

        // Arabic version on DuckStation: the texture pack (made for the original) would cover the Arabic text, so it is off for this run
        var duckIni = Path.Combine(root, @"Emulators\DuckStation\settings.ini");
        var dsv = Emu == "duckstation" && Rom != "" ? DsVersions.GetValueOrDefault(Path.GetFileNameWithoutExtension(Rom)) : null;
        string dsGameIni = "", dsGameOld = "";
        if (dsv != null)
        {
            dsGameIni = Path.Combine(root, $@"Emulators\DuckStation\gamesettings\{dsv.Serial}.ini");
            dsGameOld = File.Exists(dsGameIni) ? ReadRaw(dsGameIni) : "";
            var t = dsGameOld; foreach (var (s, k, v) in dsv.Keys) t = SetKey(t, s, k, v);
            if (dsv.NoPatches) t = Regex.Replace(t, @"(?ms)^\[Patches\]\r?\n.*?(?=^\[|\z)", "");   // no game patches (the 60 FPS one among them)
            WriteRaw(dsGameIni, t); Log("version settings on: " + dsv.Serial);
        }
        bool texturesOff = arabic && Emu == "duckstation" && !(dsv?.Textures ?? false);
        if (texturesOff) { WriteRaw(duckIni, SetKey(ReadRaw(duckIni), "TextureReplacements", "EnableTextureReplacements", "false")); Log("texture replacements off (Arabic version)"); }

        // DS: RetroArch's core keeps <game>.srm and melonDS <game>.sav in the same folder: the newer goes over the one this emulator reads
        if (Rom != "" && (Emu == "melonds" || (Emu == "retroarch" && Core == "melondsds")))
            try
            {
                var dsd = Path.Combine(root, @"Emulators\RetroArch\saves\melonDS DS"); var b = Path.GetFileNameWithoutExtension(Rom);
                string mine = Path.Combine(dsd, b + (Emu == "melonds" ? ".sav" : ".srm")), other = Path.Combine(dsd, b + (Emu == "melonds" ? ".srm" : ".sav"));
                if (File.Exists(other) && (!File.Exists(mine) || File.GetLastWriteTime(other) > File.GetLastWriteTime(mine).AddSeconds(2))) { File.Copy(other, mine, true); Log($"DS save: {Path.GetFileName(other)} -> {Path.GetExtension(mine)}"); }
            }
            catch (Exception e) { Log("DS save: " + e.Message); }
        // PPSSPP: a start cut short leaves a note that asks about the graphics: not for a normal start
        if (Emu == "ppsspp") { string ms = ""; try { ms = File.ReadAllText(Path.Combine(root, @"Emulators\PPSSPP\installed.txt")).Trim(); } catch { } if (ms != "") try { File.Delete(Path.Combine(ms, @"PSP\SYSTEM\FailedGraphicsBackends.txt")); } catch { } }
        // Cemu's own FPS counter off: ours is used
        if (Emu == "cemu")
        {
            var cs = Path.Combine(root, @"Emulators\Cemu\settings.xml"); var t = ReadRaw(cs);
            var t2 = Regex.Replace(Regex.Replace(t, @"(?s)(<Overlay>\s*<Position>)\d+(</Position>)", "${1}0${2}", I), @"(?s)(<Overlay>.*?<FPS>)(true|false)(</FPS>)", "${1}false${3}", I);
            if (t2 != t) { WriteRaw(cs, t2); Log("Cemu own FPS counter off"); }
        }

        var extra = new List<string>(); int result = 0; bool spotTried = false; string? playerState = null;
        if (resumeState != "" && File.Exists(resumeState)) extra = Emu == "dolphin" ? new() { "-s", resumeState } : new() { "-statefile", resumeState };

        if (Room == null && !DryRun) await Task.Run(StepRoom.AllBack);
        if (Room == null && Ps2Room.Takes(Emu) && !DryRun) await Task.Run(Ps2Card.Back);
        if (Room == null && (Emu == "flycast" || Emu == "retroarch" && Core == "flycast") && !DryRun) await Task.Run(DcCard.Back);
        if (Emu == "retroarch" && Core == "mupen64plus_next" && !DryRun) await Task.Run(N64Save.Back);   // (a game with a friend that was cut off: its save)
        // ---------- continue where you left off (RetroArch, DuckStation and PCSX2 keep the spot when the game is closed)
        var resumeFile = Path.Combine(here, @"runtime\resume.json");
        JsonObject resumeMap = new(); try { if (File.Exists(resumeFile)) resumeMap = JsonNode.Parse(File.ReadAllText(resumeFile)) as JsonObject ?? new(); } catch { }
        var resumeKey = pBase != null ? $"{who!.id}|{Rom}" : Rom; var pcsx2Key = "pcsx2|" + resumeKey;
        var raStates = pBase != null ? Path.Combine(pBase, @"RetroArch\states") : Path.Combine(root, @"Emulators\RetroArch\states");
        bool canResume = false; string? spotFile = null;
        if (resumeState == "")
        {
            if (Emu == "retroarch") { var b = Path.GetFileNameWithoutExtension(Rom); try { canResume = Directory.Exists(raStates) && Directory.EnumerateFiles(raStates, b + ".state.auto", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MatchType = MatchType.Win32 }).FirstOrDefault(f => !OldSpot.Is(Rom, f, Core)) is { } sf && (spotFile = sf) != ""; } catch { } }
            else if (Emu == "duckstation") canResume = Prop(resumeMap, resumeKey) is { } dp && !OldSpot.Since(Rom, dp.ToString());
            else if (Emu == "pcsx2") canResume = Prop(resumeMap, pcsx2Key) is { } rp && File.Exists(spotFile = rp.ToString()) && !OldSpot.Is(Rom, spotFile);
        }
        bool resumeNow = false; if (Friend != null) canResume = false;   // (the host's game is the one both play)
        bool PlayOn(string id, bool def) => gsMine.TryGetValue(id, out var gv) && gv != "" ? gv == "on" : Paths.Play(id, def, root);   // this game's own choice, else Settings > Playing
        if (canResume && (!PlayOn("resume", true) || PlayOn("hardcore", false))) { canResume = false; Log("resume: off in Settings"); }   // (Settings > Playing: always from the start; hardcore: no states)
        if (canResume && FromStart) { canResume = false; Log("resume: from the beginning, chosen on the card"); if (spotFile != null && !DryRun) Ps2Spot.Keep(spotFile); }
        if (canResume && Emu == "pcsx2" && await Task.Run(() => Ps2Spot.Old(spotFile!))) { canResume = false; if (!DryRun) Ps2Spot.Keep(spotFile!); Say(Ps2Spot.Words.ar, Ps2Spot.Words.en); }   // (an update of PCSX2 closed the door on it)
        if (canResume)
        {
            var waits = Emu == "pcsx2" ? await Task.Run(Ps2Spot.Note) : ("", "");
            int c = await Ask("resume", 0, done => Pickers.PickVersion(new() { ("", "Continue", "كمّل من وين وقفت"), ("", "Start over", "ابدأ من جديد") }, done, "Continue where you left off?", "تكمّل من وين وقفت؟", waits));
            if (c < 0) { Log("resume picker: back"); return false; }
            resumeNow = c == 0; Log("resume: " + resumeNow);
        }
        // ---------- play online with someone on another PC: RetroArch's netplay, for the systems it plays in step
        var friendLines = new List<string>(); var netArgs = new List<string>();   // (netArgs: kept for a start again after the cheats or settings)
        if (Emu == "retroarch" && Room is { Dir: not "" } own) { friendLines = own.Lines(Rom, Friend!.Me); netArgs.AddRange(own.Args(Rom, Friend.Me)); }   // (each on their own PC, in RetroArch: RaRoom.cs)
        if (FriendPlay.Can(Emu, Core) && !resumed && Room == null)
            try
            {
                FriendLink.Current?.Dispose();
                var friends = Players.Load().list.Where(p => p.where == "online" && p.host != "").ToList();
                var nick = (active ?? who)?.name ?? Environment.MachineName;   // (the one who is playing, also with shared saves)
                // a friend outside the home: picked in the games window («العب مع صاحبك» on the game's page, or the friends list), nothing to ask here
                if (Friend is { } fw && Players.FriendsFor(Players.Active()))
                {
                    var t = new TaskCompletionSource<FriendPlay.Start?>();
                    Dispatcher.UIThread.Post(() => { try { FriendPlay.Go(fw, nick, root, s => t.TrySetResult(s), Core, Rom); } catch (Exception e) { Log("online: " + e.Message); t.TrySetResult(null); } });
                    var s = await t.Task; if (s == null) { Log("online: back"); return false; }
                    netArgs.AddRange(s.Args); friendLines = s.Lines; Log($"online: {(fw.Kind == "host" ? "a game opened for a friend" : "joining a friend's game")}");
                }
                else if (friends.Count > 0 && ScreenPlay.Now == null)
                {
                    var items = new List<(string file, string en, string ar)> { ("", "Play here", "العب هنا") };
                    int lan = items.Count;
                    foreach (var f in friends) { items.Add(("", $"Open the game for {f.name}", $"افتح اللعبة لـ {f.name}")); items.Add(("", $"Join {f.name}'s game", $"ادخل لعبة {f.name}")); }
                    int c = await Ask("online", 0, done => Pickers.PickVersion(items, done, "Online", "أونلاين"));
                    if (c < 0) { Log("online picker: back"); return false; }
                    if (c >= lan)
                    {
                        int k = c - lan; var f = friends[k / 2]; Core = FriendPlay.CoreFor(Core, Rom, Path.Combine(root, @"Emulators\RetroArch\cores"));
                        if (k % 2 == 0) { netArgs.AddRange(new[] { "-H", "--nick", nick }); Log($"online: hosting for {f.name}"); }
                        else { netArgs.AddRange(new[] { "-C", f.host, "--nick", nick }); Log($"online: joining {f.name} at {f.host}"); }
                        friendLines = FriendPlay.NotPublic.ToList();
                        resumeNow = false;   // the host's game is the one both play
                    }
                }
            }
            catch (Exception e) { Log("online: " + e.Message); }

        var playStart = DateTime.Now; var ranAt = playStart;   // (ranAt: when the emulator itself was started: a PS Vita game is put in for minutes before it)
        // play mode: Windows' notifications quiet, the apps the player picked closed, until the game closes (hidden, behind the game)
        var playMode = PlayMode(true);
        if (Emu == "duckstation" && resumeNow) extra.Add("-resume");
        if (Emu == "pcsx2" && resumeNow) extra.AddRange(new[] { "-statefile", Prop(resumeMap, pcsx2Key)?.ToString() ?? "" });
        if (Emu == "pcsx2") { var f = Path.Combine(root, E.Ini); var t = ReadRaw(f); var t2 = SetKey(t, "EmuCore", "SaveStateOnShutdown", "true"); if (t2 != t) WriteRaw(f, t2); }   // its spot kept when the game is closed
        if (Emu == "rpcs3" && ruser != null) extra.AddRange(new[] { "--user-id", ruser });   // this player's PS3 user (main: 00000001)
        string raResume = Path.Combine(here, @"runtime\retroarch-resume.cfg"), raPlayerCfg = Path.Combine(here, @"runtime\retroarch-player.cfg");
        var (scr, scrNo) = Displays.GameScreen();   // (more than one screen: the one Oasis Play is on; RetroArch is told its number, the others' windows are moved)
        void RaStart(bool load) => File.WriteAllText(raResume, $"savestate_auto_load = \"{(load ? "true" : "false")}\"\r\nvideo_monitor_index = \"{scrNo}\"\r\n");
        if (Emu == "retroarch")   // RetroArch loads <game>.state.auto only when asked to
        {
            RaStart(resumeNow);
            raCfg = $"{raCfg}|{raResume}|{raPlayerCfg}";   // (the player's saves folders last)
            if (friendLines.Count > 0)   // (a game with a friend: its settings after everything else)
            { var raFriend = Path.Combine(here, @"runtime\retroarch-friend.cfg"); File.WriteAllText(raFriend, string.Join("\r\n", friendLines) + "\r\n"); raCfg += "|" + raFriend; }
        }

        Process? proc = null; WatchResult w; bool first = true, videoRetried = false;
        do
        {
            // Xbox, Xbox 360, PS Vita: the console's files, the player's own saves and (Vita, the first time) the game's installation
            if (NewConsoles.Is(Emu) && File.Exists(exe) && !(DryRun && Emu == "vita3k"))
            {
                Action? note = null; var was = console;
                void Tell(string en, string ar) => Dispatcher.UIThread.Post(() => { note?.Invoke(); note = en == "" || DryRun ? null : Pickers.Busy(en, ar, () => NewConsoles.Stop = true); });
                console = await Task.Run(() =>
                {
                    NewConsoles.Done(was, Log);   // (started again from the menu: what the first start unpacked)
                    try { return NewConsoles.Prepare(Emu, Rom, who, players.Select(p => p.Guid).ToList(), players.Select(p => p.Mapping).ToList(), gsMine.GetValueOrDefault("res", ""), homeMenu, Tell, Log); }
                    catch (Exception x) { Log("getting the console ready: " + x); Tell("", ""); return new NewConsoles.Ready { WhyEn = "Something went wrong while getting the game ready", WhyAr = "صار خطأ واحنا نجهّز اللعبة" }; }
                });
                if (console.Stopped) break;
                if (console.WhyEn != "")
                {
                    await Ask("console", 0, done => Pickers.Ask("The game can't start yet", "اللعبة ما تشتغل الحين", console.WhyEn, console.WhyAr, new[] { ("Back to the games", "ارجع للألعاب", "", "") }, done));
                    break;
                }
                if (Emu == "xenia" && !DryRun) NewConsoles.XeniaQuiet();
            }
            if (Emu == "retroarch" && !DryRun) DcNet.Set(Core, Rom);
            var args0 = E.Args(this);
            var before = extra.Concat(netArgs).ToList();
            if (before.Count > 0) { int k = args0.IndexOf("--"); args0 = k <= 0 ? before.Concat(args0).ToList() : args0.Take(k).Concat(before).Concat(args0.Skip(k)).ToList(); }
            // every emulator starts on its first save slot, and so does the menu (PPSSPP and Flycast remember theirs)
            try
            {
                if (Emu == "flycast") ResetSlotKey(Path.Combine(root, @"Emulators\Flycast\emu.cfg"), @"Dreamcast\.SavestateSlot", Log);
                else if (Emu == "ppsspp") { string pm; try { pm = File.ReadAllText(Path.Combine(root, @"Emulators\PPSSPP\installed.txt")).Trim(); } catch { pm = Path.Combine(root, @"Emulators\PPSSPP\memstick"); } ResetSlotKey(pm + @"\PSP\SYSTEM\ppsspp.ini", "StateSlot", Log); }
            }
            catch (Exception e) { Log("save slot: " + e.Message); }
            var room = Emu == Room?.Emu ? Room : null;
            if (room == null && Emu == "lichii" && !DryRun) LichiiRoom.Back();   // (a game with a friend that was cut off: Lichii gets its own back)
            if (room == null && Emu == "vita3k" && !DryRun) VitaRoom.Back();
            if (room is VitaRoom vr) vr.Nick = Friend!.Me;
            if (room != null) { room.Wide = gsMine.GetValueOrDefault("wide", ""); if (!DryRun) await Task.Run(() => room.Prepare(Rom, Pads.LeaderPad() is { } mine ? Pads.PathOf(mine) : "", gsMine.GetValueOrDefault("res", ""))); if (room.Dir == "" && room is not VitaRoom) args0 = room.Args(Rom, Friend!.Me); }
            if (room is { Stopped: true } && !DryRun) { Log("the friend left before the start"); await Task.Run(() => room.Done(Rom)); break; }
            var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, Arguments = string.Join(' ', args0.Select(Quote)), UseShellExecute = false };
            if (room != null) { foreach (var (k, x) in room.Env(Rom)) psi.Environment[k] = x; room.Going(); }
            if (console != null) foreach (var (k, x) in console.Env) psi.Environment[k] = x;
            ranAt = DateTime.Now; Log($"Run: {exe} {Regex.Replace(psi.Arguments, @"(-C 127\.0\.0\.1\|\d+\||ws://\S+?\?)\S+", "$1(not written)")}");   // (a friend's game: its session is the way in, not for a log)
            if (!DryRun && !File.Exists(exe))
            {
                Log("emulator not found: " + exe);
                Say($"ما لقيت المحاكي ({Path.GetFileNameWithoutExtension(exe)}). جرّب «افحص وصلّح» من الإعدادات", $"Couldn't find the emulator ({Path.GetFileNameWithoutExtension(exe)}). Try \"Check and fix\" in Settings");
                break;
            }
            proc = DryRun ? DryStart(psi) : Process.Start(psi);
            if (!DryRun && proc != null) Displays.KeepGame(proc, scr);
            Timing.Mark($"game: emulator started ({(DateTime.Now - Picked).TotalMilliseconds:0} ms after the pick){(DryRun ? " (dry run)" : "")}");
            if (first) { Started?.Invoke(proc); first = false; }
            w = await Watch(proc!, homeMenu, until, manual, dsv, result is not (2 or 3 or 4));
            result = w.Result;
            Log(result switch { 1 => "Closed by the player", 2 => "Restart for cheats (keep spot)", 3 => "Restart for cheats", 4 => "New controller: choose players", 5 => "Play time over", 6 => "Switch player", _ => $"Exited (code {w.ExitCode})" });
            FailedFast = room is null or PspNetRoom or LinkRoom && result == 0 && (w.ExitCode != 0 && (DateTime.Now - ranAt).TotalSeconds < 15 || (DateTime.Now - ranAt).TotalSeconds < 3);   // (the games screen's "didn't start" card; also gone in under 3 s with code 0: RetroArch with no Vulkan quits so, and the player saw nothing)
            if (resumeNow && !spotTried && room == null && result == 0 && (DateTime.Now - ranAt).TotalSeconds < 8) FailedFast = true;   // (PCSX2 with a spot it does not open: code 0 after about 3 s)
            // RetroArch gone at once on Vulkan (a PC whose Vulkan does not work): this PC keeps Direct3D 11 from now on, and the game starts
            // again on it right away, once (RaVideo.cs; the settings guard reads the same mark, so update and repair leave it)
            if (FailedFast && Emu == "retroarch" && Core != "azahar" && !videoRetried && !DryRun && RaVideo.Driver(root) == "vulkan")
            {
                videoRetried = true; RaVideo.KeepD3d11(root);
                try { File.AppendAllText(Path.Combine(here, @"runtime\retroarch-players.cfg"), "video_driver = \"d3d11\"\r\n"); } catch (Exception e) { Log("video driver: " + e.Message); }
                Log("RetroArch quit at once on Vulkan: again on d3d11, kept for this PC"); FailedFast = false; result = 3; continue;
            }
            SpotFailed = resumeNow && !spotTried && FailedFast; spotTried = true; if (SpotFailed) Log("it stopped on its way back to the spot: the card offers the beginning");
            extra = new();
            if (result == 4) playerState = FreshState();
            if (result == 2)
            {
                var st = FreshState();
                if (st != null) extra = Emu == "dolphin" ? new() { "-s", st } : new() { "-statefile", st };
                else Log("no fresh save state found: restarting without it");
            }
            if (w.SettingsChanged && result is 2 or 3)
            {
                await Task.Run(() => { try { proc!.WaitForExit(15000); } catch { } Thread.Sleep(500); });   // the emulator writes its settings when it closes
                UndoGameSettings(); try { ApplyGameSettings(SaveGameSettings(w.Settings)); } catch (Exception e) { Log("game settings: " + e.Message); }
                bool tsChanged = w.Settings.GetValueOrDefault("touchsel", "") != gsMine.GetValueOrDefault("touchsel", "");
                bool wpChanged = w.Settings.GetValueOrDefault("wiipad", "") != gsMine.GetValueOrDefault("wiipad", "");
                gsMine.Clear(); foreach (var (k, x) in w.Settings) gsMine[k] = x;   // (the menu's next start shows them)
                bool hm = MenuButton() == "home", mbChanged = hm != homeMenu; homeMenu = hm;   // (this game's own menu button changed: the emulator's own Home follows it)
                if ((tsChanged || mbChanged || wpChanged) && (players.Count > 0 || E.Adapter == "retroarch")) { touchSel = null; try { Adapter(homeMenu); } catch (Exception e) { Log("pads: " + e.Message); } }   // (Select on the touchpad, or a Wii game's controller, changed: the buttons again)
                w.SettingsChanged = false;
                if (result == 2 && Emu == "retroarch") RaStart(true);   // back to the spot RetroArch kept when it closed
            }
            if (result is 2 or 3) continue;
            // this game's settings back to the setup's (standalone emulators); "save for next time" is written now
            await Task.Run(() => { try { proc!.WaitForExit(10000); } catch { } Thread.Sleep(300); });
            UndoGameSettings();
            if (w.SettingsChanged) try { SaveGameSettings(w.Settings); } catch (Exception e) { Log("game settings: " + e.Message); }
        }
        while (result is 2 or 3);
        if (console?.Junk is { Length: > 0 }) await Task.Run(() => NewConsoles.Done(console, Log));
        if (proc == null) { if (dsv != null) WriteRaw(dsGameIni, dsGameOld); if (texturesOff) WriteRaw(duckIni, SetKey(ReadRaw(duckIni), "TextureReplacements", "EnableTextureReplacements", "true")); await EndPlayMode(playMode); UndoGameSettings(); return false; }

        await Task.Run(() => After(proc, result, playStart, resumeMap, resumeFile, resumeKey, pcsx2Key, pBase, active, texturesOff, duckIni, dsv, dsGameIni, dsGameOld));
        if (result == 6) await Task.Run(SwitchPlayer);
        if (result != 4) await EndPlayMode(playMode);   // (a new controller: the same game again, still playing)
        // the saves this game changed: up to the cloud or the backup server, if this PC uses one (Tools\save-sync.json); quiet, behind the games
        Script(Path.Combine(root, @"Tools\save-backup.ps1"), "-Since", playStart.ToString("s"));
        LearnId(proc, playStart);
        // a dated copy of the saves this game changed (Settings > Saves > "Restore a save")
        Script(Path.Combine(root, @"Tools\save-snapshot.ps1"), "-Since", playStart.ToString("s"), "-Game", Rom != "" ? Path.GetFileNameWithoutExtension(gameFile != "" ? gameFile : Rom) : Emu, "-Emu", Emu is "gopher64" or "azahar" or "pspnet" or "flynet" ? "retroarch" : Room is StepRoom pr ? pr.Was : Room is Ps2Room ? "pcsx2" : Emu);
        if (result == 4)
        {
            // the same game again: all the controllers found, "Who's playing?", the emulator set up for them
            await Task.Run(() => { try { proc.WaitForExit(15000); } catch { } Thread.Sleep(500); });
            if (!Pads.Faking && Pads.Ok) { Pads.Shutdown(); Pads.Init(); }
            var again = new WinGame(Emu, coreAsked, Rom) { listed = gsRom, gameFile = gameFile, resumed = true, joinedBefore = Room is LinkRoom, resumeState = playerState ?? "", Picked = DateTime.Now, AskPlayersHere = AskPlayersHere };
            Log("new controller: the launcher again for the same game");
            await again.Flow();
        }
        return true;
    }

    /// after the game: its spot for "Continue", the version settings and textures back, play time, how long it ran
    void After(Process proc, int result, DateTime playStart, JsonObject resumeMap, string resumeFile, string resumeKey, string pcsx2Key, string? pBase, Player? active, bool texturesOff, string duckIni, DsVersion? dsv, string dsGameIni, string dsGameOld)
    {
        void SaveMap() { try { File.WriteAllText(resumeFile, resumeMap.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false)); } catch { } }
        void Wait(int ms) { try { proc.WaitForExit(ms); } catch { } }
        if (Emu == Room?.Emu) { Wait(10000); Room.Done(Rom); }   // (the save the friend's game left, before the copies of the saves are made)
        // DuckStation saved its spot on the way out (SaveStateOnExit): "Continue" next time
        if (Emu == "duckstation" && result is 0 or 1 or 5 or 6) { resumeMap[resumeKey] = DateTime.Now.ToString("s"); SaveMap(); }
        // PCSX2 too (SaveStateOnShutdown): "<serial> (<crc>).resume.p2s" in this player's states folder
        if (Emu == "pcsx2" && result is 0 or 1 or 5 or 6)
        {
            Wait(10000);
            var sd = pBase != null ? Path.Combine(pBase, @"PCSX2\sstates") : Path.Combine(root, @"Emulators\PCSX2\sstates");
            var rs = Directory.Exists(sd) ? new DirectoryInfo(sd).GetFiles("*.resume.p2s").Where(f => f.LastWriteTime > playStart).OrderByDescending(f => f.LastWriteTime).FirstOrDefault() : null;
            if (rs != null) { resumeMap[pcsx2Key] = rs.FullName; SaveMap(); Log("resume spot: " + rs.Name); }
        }
        if (texturesOff) { Wait(10000); Thread.Sleep(500); WriteRaw(duckIni, SetKey(ReadRaw(duckIni), "TextureReplacements", "EnableTextureReplacements", "true")); Log("texture replacements back on"); }
        if (dsv != null) { Wait(10000); Thread.Sleep(500); WriteRaw(dsGameIni, dsGameOld); Log("version settings back: " + dsv.Serial); }
        // play time: this player's time today and their time in this game (Settings > Players)
        try { if (active != null) Players.AddPlayTime(active.id, romListed != "" ? Cut(romListed) : Path.GetFileName(Rom), playStart, DateTime.Now); } catch (Exception e) { Log("play time: " + e.Message); }
        // how long the game was up, for the game browser: it marks a game played only after one that really ran
        try { File.WriteAllText(Path.Combine(root, @"Tools\last-run.txt"), ((int)(DateTime.Now - playStart).TotalSeconds).ToString()); } catch (Exception e) { Log("last run: " + e.Message); }
    }

    /// the game's number in its emulator, for Settings > Game files: Lichii and PCSX2 write it in their log, DuckStation names its resume state after it
    void LearnId(Process proc, DateTime playStart)
    {
        try
        {
            string? gid = null, gcrc = null; var since = playStart.AddSeconds(-5);
            string Shared(string f) { try { using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); return new StreamReader(s).ReadToEnd(); } catch { return ""; } }
            switch (Emu)
            {
                case "lichii":
                {
                    var lg = Path.Combine(root, @"Emulators\Lichii\user\log\eden_log.txt");
                    if (File.Exists(lg) && File.GetLastWriteTime(lg) > since) { var m = Regex.Match(Shared(lg), "title_id=([0-9A-Fa-f]{16})", I); if (m.Success) gid = m.Groups[1].Value.ToUpperInvariant(); }
                    break;
                }
                case "pcsx2":
                {
                    var lg = Path.Combine(root, @"Emulators\PCSX2\logs\emulog.txt");
                    if (File.Exists(lg) && File.GetLastWriteTime(lg) > since) { var t = Shared(lg); var m = Regex.Match(t, @"Serial: ([A-Z]{4}-\d{5})"); var c = Regex.Match(t, @"(?m)CRC: ([0-9A-F]{8})"); if (m.Success) gid = m.Groups[1].Value; if (c.Success) gcrc = c.Groups[1].Value; }
                    break;
                }
                case "duckstation":
                {
                    try { proc.WaitForExit(10000); } catch { }
                    var st = Path.Combine(root, @"Emulators\DuckStation\savestates");
                    var f = Directory.Exists(st) ? new DirectoryInfo(st).GetFiles("*_resume.sav").Where(x => x.LastWriteTime > since).OrderByDescending(x => x.LastWriteTime).FirstOrDefault() : null;
                    if (f != null) gid = Regex.Replace(f.Name, @"_resume\.sav$", "", I);
                    break;
                }
            }
            if (gid != null && romListed != "")
            {
                var pf = Path.Combine(root, @"Tools\game-ids-played.json");
                var pm = File.Exists(pf) ? JsonNode.Parse(File.ReadAllText(pf, Encoding.UTF8)) as JsonObject ?? new() : new JsonObject();
                pm[Cut(romListed)] = new JsonObject { ["id"] = gid, ["crc"] = gcrc, ["emu"] = Emu };
                File.WriteAllText(pf, pm.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), new UTF8Encoding(false));
                Log($"game number: {gid} {gcrc}");
            }
        }
        catch (Exception e) { Log("game number: " + e.Message); }
    }

    // ---------------- scripts that stay scripts: hidden, never in front of the game, never waited for (a dry run only writes them down)
    void Script(string script, params string[] args)
    {
        if (DryRun) { DryNote("script", script + " " + string.Join(' ', args.Select(Quote))); Log($"dry run: not started: {Path.GetFileName(script)} {string.Join(' ', args)}"); return; }
        try { Setup.WinJobs.Ps(script, args); } catch (Exception e) { Log(Path.GetFileName(script) + ": " + e.Message); }
    }
    /// play mode (play-mode.ps1 Enter-PlayMode / Exit-PlayMode): hidden, behind the game. Enter closes the apps the player picked (up to
    /// 5 s each) and restarts Windows' notification service: before, the game waited for it
    Process? PlayMode(bool enter)
    {
        var pm = Path.Combine(here, "play-mode.ps1");
        var cmd = $"function Log($m) {{ \"$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $m\" | Out-File {Setup.WinJobs.Q(LogFile)} -Append -Encoding utf8 }}; . {Setup.WinJobs.Q(pm)}; {(enter ? "Enter-PlayMode" : "Exit-PlayMode")}";
        if (DryRun)
        {
            string what = "";
            try { var j = JsonNode.Parse(File.ReadAllText(Path.Combine(Tools, "play-mode.json"))); what = $"quiet {(bool?)j?["quiet"] ?? true}, close {string.Join(", ", (j?["close"] as JsonArray ?? new()).Select(x => (string?)x?["name"]))}"; } catch { what = "quiet (no play-mode.json)"; }
            DryNote(enter ? "play mode on" : "play mode off", what); Log($"dry run: play mode {(enter ? "on" : "off")} not done ({what})"); return null;
        }
        try
        {
            var psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = here };
            foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-Command", cmd }) psi.ArgumentList.Add(a);
            return Process.Start(psi);
        }
        catch (Exception e) { Log("play mode: " + e.Message); return null; }
    }
    async Task EndPlayMode(Process? entering)
    {
        if (entering != null) await Task.Run(() => { try { entering.WaitForExit(60000); } catch { } });   // (on before it goes off)
        PlayMode(false);
    }
    /// "Switch player" in the game's menu: "Who are you?" (the same as at the games window's start, StartSteps.AskWho)
    void SwitchPlayer()
    {
        if (DryRun) { DryNote("switch player", "Who are you?"); Log("dry run: Who are you? not shown"); return; }
        try
        {
            string was = Players.Load().current; AllowSetForegroundWindow(-1);
            using (var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "who", "--root", Paths.Root } })!) p.WaitForExit(60 * 60000);
            Players.SwapLists(Players.ListsWanted()); Log($"switch player: {was} -> {Players.Load().current}"); SwitchedPlayer = true;
        }
        catch (Exception e) { Log("switch player: " + e.Message); }
    }

    // ---------------- the in-game menu beside the game: Watch.ps1, hidden (Menu.cs, the .NET Framework library the menu is made of)
    public sealed class WatchResult { public int Result, ExitCode; public bool SettingsChanged; public Dictionary<string, string> Settings = new(); }
    async Task<WatchResult> Watch(Process proc, bool homeMenu, DateTime? until, string manual, DsVersion? dsv, bool hint)
    {
        var dir = Path.Combine(here, "runtime"); var stamp = $"{Environment.ProcessId}-{Environment.TickCount64}";
        string planFile = Path.Combine(dir, $"watch-{stamp}.json"), resultFile = Path.Combine(dir, $"watch-{stamp}-result.json");
        var forAll = TwoScreens.ForAll(root);   // (Settings' two-screen choice for every game: the menu draws what "Setup" is)
        bool Own(string id, bool def) => gsMine.TryGetValue(id, out var gv) && gv != "" ? gv == "on" : Paths.Play(id, def, root);   // (askClose: the next start does not go on from here)
        var plan = new JsonObject
        {
            ["pid"] = proc.Id, ["emu"] = Emu, ["core"] = Core, ["rom"] = Rom, ["listed"] = gameFile, ["root"] = root, ["result"] = resultFile,
            ["players"] = new JsonArray(players.Select(p => (JsonNode)new JsonObject { ["guid"] = p.Guid, ["nth"] = pads.Where(x => x.Guid == p.Guid).ToList().IndexOf(p), ["name"] = p.Name }).ToArray()),
            // a friend's controllers from their own PC (ScreenPlay): they play, and never touch the menu or close the game
            ["friend"] = Pads.FarFrom != null, ["farKnown"] = Pads.FarBase != null, ["farBase"] = new JsonArray((Pads.FarBase ?? Array.Empty<string>()).Select(x => (JsonNode)x).ToArray()), ["far"] = new JsonArray(pads.Where(p => p.Far).Select(p => (JsonNode)new JsonObject { ["guid"] = p.Guid, ["nth"] = pads.Where(x => x.Guid == p.Guid).ToList().IndexOf(p) }).ToArray()),
            ["deadline"] = until?.Ticks ?? 0, ["playerBase"] = Players.Base(Players.Current()) ?? "", ["keepsSpot"] = Emu != Room?.Emu && Emu is "retroarch" or "duckstation" or "pcsx2", ["askClose"] = Emu == Room?.Emu || !(Emu is "retroarch" or "duckstation" or "pcsx2" && Own("resume", true) && !Own("hardcore", false)), ["manual"] = manual, ["noFast"] = dsv?.NoFast ?? false,
            ["noDisc"] = Room is StepRoom { Host: false } ? StepRoom.NoDisc : Room is Ps2Room ? Ps2Room.NoDisc : "", ["net"] = Emu == Room?.Emu && Room is not LinkRoom ? Room.Out : "", ["link"] = Room is LinkRoom ? LinkPlay.NotNow : "",   // (with a friend, each on their own PC: RoomPlay.cs; consoles joined on this one: LinkPlay.cs)
            ["borderless"] = E.Borderless, ["hint"] = hint, ["stateKeys"] = new JsonArray((StateKeys.GetValueOrDefault(Emu) ?? new[] { 0, 0, 0 }).Select(x => (JsonNode)x).ToArray()),
            ["settings"] = new JsonObject(gsMine.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value))),
            ["touchSelect"] = TouchSel(),   // (the game's Select on the touchpad: the menu is a quick press of Select)
            ["menuOnly"] = GameMenu() ?? "",   // (this game's own menu button: that way only)
            // the Game Settings page's rows (the same list as the game's page in the games window)
            ["settingDefs"] = new JsonArray(GameSetting.For(Emu, Core, Rom).Select(s => (JsonNode)new JsonObject { ["id"] = s.Id, ["en"] = s.En, ["ar"] = s.Ar, ["basic"] = s.Id == "wiipad" ? WiiPads.For(Rom) : forAll.GetValueOrDefault(s.Id, ""),
                ["values"] = new JsonArray(s.Values.Select(x => (JsonNode)x).ToArray()), ["optEn"] = new JsonArray(s.OptEn.Select(x => (JsonNode)x).ToArray()), ["optAr"] = new JsonArray(s.OptAr.Select(x => (JsonNode)x).ToArray()) }).ToArray()),
        };
        File.WriteAllText(planFile, plan.ToJsonString(), new UTF8Encoding(false));
        var script = Path.Combine(here, "Watch.ps1"); var r = new WatchResult();
        if (DryRun) DryNote("watch", plan);
        if (!File.Exists(script))
        {
            // (an older install without the helper: no menu over the game, it is only waited for)
            Log("in-game menu: Watch.ps1 is not there"); await Task.Run(() => { try { proc.WaitForExit(); r.ExitCode = proc.ExitCode; } catch { } });
            r.Result = DryResult(); return r;
        }
        var psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = here };
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-STA", "-WindowStyle", "Hidden", "-File", script, "-Plan", planFile }.Concat(DryRun ? new[] { "-DryRun" } : Array.Empty<string>())) psi.ArgumentList.Add(a);
        try
        {
            AllowSetForegroundWindow(-1);   // (its menu and notices come to the front over the game)
            using var wp = Process.Start(psi)!;
            await Task.Run(() => wp.WaitForExit());
            var j = File.Exists(resultFile) ? JsonNode.Parse(File.ReadAllText(resultFile)) : null;
            r.Result = (int?)j?["result"] ?? 0; r.ExitCode = (int?)j?["exitCode"] ?? 0; r.SettingsChanged = (bool?)j?["settingsChanged"] ?? false;
            try { if (r.ExitCode == 0 && proc.HasExited) r.ExitCode = proc.ExitCode; } catch { }   // (the helper only finds the game by its number: a crash it was too late for reads as 0 there, and the player saw nothing)
            if (j?["settings"] is JsonObject so) foreach (var kv in so) r.Settings[kv.Key] = kv.Value?.ToString() ?? "";
            if (DryRun) { DryNote("watch result", j?.DeepClone()); r.Result = DryResult(); }
            if (j == null) { Log("in-game menu: no answer from Watch.ps1 (exit " + wp.ExitCode + "): the game is waited for"); await Task.Run(() => { try { proc.WaitForExit(); r.ExitCode = proc.ExitCode; } catch { } }); }
        }
        catch (Exception e) { Log("in-game menu: " + e.Message); await Task.Run(() => { try { proc.WaitForExit(); } catch { } }); }
        finally { try { File.Delete(planFile); File.Delete(resultFile); } catch { } }
        return r;
    }
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    static int DryResult() => DryRun && int.TryParse(Environment.GetEnvironmentVariable("OASIS_LAUNCH_DRYRUN_RESULT"), out var n) ? n : DryRun ? 1 : 0;

    // ---------------- the dry run: a hidden stand-in instead of the emulator, and what would have started written down
    static string DryDir => Path.Combine(Path.GetTempPath(), "oasis-launch-dry");
    JsonObject? dry;
    string DryFile = "";
    void DryInit()
    {
        if (dry != null) return;
        Directory.CreateDirectory(DryDir);
        DryFile = Path.Combine(DryDir, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{Emu}.json");
        dry = new JsonObject { ["asked"] = new JsonObject { ["emu"] = Emu, ["core"] = Core, ["rom"] = Rom, ["resumed"] = resumed }, ["steps"] = new JsonArray() };
    }
    void DryNote(string what, JsonNode? v)
    {
        if (dry == null) return;
        var steps = dry["steps"] as JsonArray; steps!.Add(new JsonObject { ["step"] = what, ["value"] = v?.DeepClone() });
        File.WriteAllText(DryFile, dry.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }
    void DryNote(string what, string v) => DryNote(what, (JsonNode)v);
    Process DryStart(ProcessStartInfo psi)
    {
        DryInit();
        var env = new JsonObject(); foreach (System.Collections.DictionaryEntry kv in Environment.GetEnvironmentVariables()) if (kv.Key.ToString()!.StartsWith("OASIS", StringComparison.OrdinalIgnoreCase) || kv.Key.ToString()!.StartsWith("SDL", StringComparison.OrdinalIgnoreCase)) env[kv.Key.ToString()!] = kv.Value?.ToString();
        var start = new JsonObject
        {
            ["emu"] = Emu, ["core"] = Core, ["rom"] = Rom, ["exe"] = psi.FileName, ["arguments"] = psi.Arguments, ["commandLine"] = Quote(psi.FileName) + " " + psi.Arguments,
            ["workingDirectory"] = psi.WorkingDirectory, ["useShellExecute"] = psi.UseShellExecute, ["createNoWindow"] = psi.CreateNoWindow, ["environment (OASIS*, SDL*)"] = env,
            ["players"] = new JsonArray(players.Select(p => (JsonNode)p.Name).ToArray()), ["instead"] = "cmd /c exit (hidden)"
        };
        bool firstStart = dry!["commandLine"] == null;
        if (firstStart) foreach (var kv in start.ToList()) { start.Remove(kv.Key); dry[kv.Key] = kv.Value; }
        DryNote(firstStart ? "start" : "start again", firstStart ? (JsonNode)"(above)" : start);
        File.AppendAllText(Path.Combine(DryDir, "commandlines.txt"), Quote(psi.FileName) + " " + psi.Arguments + "\r\n");
        // (OASIS_LAUNCH_DRYRUN_HOLD=<s>: the stand-in stays that long, as a game would: the emulators' settings can be read while it "runs")
        var hold = int.TryParse(Environment.GetEnvironmentVariable("OASIS_LAUNCH_DRYRUN_HOLD"), out var hs) && hs > 0 ? $"/c ping -n {hs + 1} 127.0.0.1 >nul" : "/c exit";
        return Process.Start(new ProcessStartInfo("cmd.exe", hold) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden })!;
    }
}
