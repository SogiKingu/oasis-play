// Controllers through SDL3, on Linux (libSDL3.so.0) and Windows (SDL3.dll), same rules as the Windows launcher (GameLauncher\src\Pads.cs):
// the kind of pad (PlayStation 4 / 5, Xbox 360 / One / Series, any other), how it opens our menu, which button pictures it gets.
using System.Reflection;
using System.Runtime.InteropServices;

namespace OasisPlay;

static class Sdl
{
    const string D = "SDL3";
    static Sdl()
    {
        // look next to the program first (we ship libSDL3 with it), then the system's own
        NativeLibrary.SetDllImportResolver(typeof(Sdl).Assembly, (name, asm, path) =>
        {
            if (name != D) return IntPtr.Zero;
            string here = AppContext.BaseDirectory;
            foreach (var f in OperatingSystem.IsWindows() ? new[] { "SDL3.dll" } : new[] { "libSDL3.so.0", "libSDL3.so" })
            {
                var p = Path.Combine(here, f);
                if (File.Exists(p) && NativeLibrary.TryLoad(p, out var h)) return h;
                if (NativeLibrary.TryLoad(f, out h)) return h;
            }
            return IntPtr.Zero;
        });
    }
    public static void Touch() { }
    [DllImport(D)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool SDL_SetHint(string name, string value);
    [DllImport(D)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool SDL_SetHintWithPriority(string name, string value, int priority);   // 2: over the environment
    [DllImport(D)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool SDL_ResetHint(string name);
    [DllImport(D)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool SDL_Init(uint flags);
    [DllImport(D)] public static extern void SDL_Quit();
    [DllImport(D)] public static extern IntPtr SDL_GetError();
    [DllImport(D)] public static extern void SDL_PumpEvents();
    [DllImport(D)] public static extern void SDL_UpdateGamepads();
    [DllImport(D)] public static extern IntPtr SDL_GetGamepads(out int count);
    [DllImport(D)] public static extern void SDL_free(IntPtr p);
    [DllImport(D)] public static extern IntPtr SDL_GetGamepadNameForID(uint id);
    [DllImport(D)] public static extern IntPtr SDL_GetJoystickNameForID(uint id);
    [DllImport(D)] public static extern ushort SDL_GetGamepadVendorForID(uint id);
    [DllImport(D)] public static extern ushort SDL_GetGamepadProductForID(uint id);
    [DllImport(D)] public static extern int SDL_GetGamepadTypeForID(uint id);   // 2 Xbox 360, 3 Xbox One, 4 PS3, 5 PS4, 6 PS5
    [DllImport(D)] public static extern IntPtr SDL_OpenGamepad(uint id);
    [DllImport(D)] public static extern void SDL_CloseGamepad(IntPtr g);
    [DllImport(D)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool SDL_GamepadHasButton(IntPtr g, int button);
    [DllImport(D)] public static extern int SDL_GetNumGamepadTouchpads(IntPtr g);
    [DllImport(D)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool SDL_GetGamepadButton(IntPtr g, int button);
    [DllImport(D)] public static extern IntPtr SDL_GetGamepadPathForID(uint id);
    [DllImport(D)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool SDL_GetGamepadTouchpadFinger(IntPtr g, int touchpad, int finger, [MarshalAs(UnmanagedType.U1)] out bool down, out float x, out float y, out float pressure);
    [DllImport(D)] public static extern short SDL_GetGamepadAxis(IntPtr g, int axis);
    [DllImport(D)] public static extern int SDL_GetGamepadPowerInfo(IntPtr g, out int percent);   // 1 battery, 2 wired, 3 charging, 4 full
    [DllImport(D)] public static extern int SDL_GetGamepadPlayerIndexForID(uint id);
    [DllImport(D)] public static extern Guid16 SDL_GetGamepadGUIDForID(uint id);
    [DllImport(D)] public static extern IntPtr SDL_GetGamepadMappingForID(uint id);
    public static string Error() => Marshal.PtrToStringUTF8(SDL_GetError()) ?? "";
}
[StructLayout(LayoutKind.Sequential)] public struct Guid16 { public ulong A, B; }

public class Pad
{
    public uint Id; public string Name = ""; public ushort Vendor, Product; public IntPtr Handle; public bool HasTouchpad, HasShare, HasStickClicks, HasGuide, BuiltIn, Far;   /* Far: a friend's, played from their own PC (ScreenPlay) */   // HasShare: a Share / Capture button that reaches us (SDL Misc1); HasStickClicks: L3 and R3 (both held = our menu)
    public int SdlType;   // what SDL says the pad is: licensed pads from other makers (Nacon, Hori...) are known by it
    public string OpenError = "", Mapping = "";   // why SDL could not open it (Handle 0); its SDL mapping (the pad report, PadTest)
    // how each emulator knows this pad (same as the Windows launcher's PadInfo)
    public int PlayerIndex = -1, SdlSlot, TouchpadButton = -1, BackButton = -1;   // SdlSlot: "SDL-n" in DuckStation / PCSX2; TouchpadButton, BackButton (Select / Create): raw buttons (Lichii)
    public string Guid = "", GuidNoCrc = "";                     // SDL GUID (Cemu), and with the CRC bytes zeroed (Lichii)
}

public record Battery(string Kind, int Player, int Pct, int State);

/// Windows: the Xbox 360 controllers the made-up controllers' driver (ViGEmBus) shows now, by their numbers; null: no such driver
public static class MadeUp
{
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out int len, string? filter, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string? filter, [Out] char[] buffer, int len, uint flags);
    static string[] Ids(string filter, uint flags) { if (CM_Get_Device_ID_List_SizeW(out int n, filter, flags) != 0 || n < 2) return Array.Empty<string>(); var b = new char[n]; return CM_Get_Device_ID_ListW(filter, b, n, flags) != 0 ? Array.Empty<string>() : new string(b).Split('\0', StringSplitOptions.RemoveEmptyEntries); }
    public static string[]? Now()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try { var bus = Ids("ViGEmBus", 0x102); return bus.Length == 0 ? null : bus.SelectMany(b => Ids(b, 0x120)).Where(d => d.Contains("VID_045E&PID_028E", StringComparison.OrdinalIgnoreCase)).ToArray(); }   // (by service / what hangs on it; the ones there now)
        catch (Exception e) { Ui.Log("made-up controllers: " + e.Message); return null; }
    }
}

public static class Pads
{
    public const int South = 0, East = 1, West = 2, North = 3, Back = 4, Guide = 5, Start = 6, L3 = 7, R3 = 8, L1 = 9, R1 = 10, Up = 11, Down = 12, Left = 13, Right = 14, Misc1 = 15, Touchpad = 20;
    const int ButtonCount = 26;
    public static readonly List<Pad> List = new();
    static bool[][] prev = Array.Empty<bool[]>();
    public static uint Leader;   // player 1 (0 = the first pad)
    /// a friend's controller, while they see this PC's screen and play on it (ScreenPlay): a player in the game only. It never moves our menus,
    /// opens the game's menu or is player 1. Known by its name on Linux (Sunshine gives it); on Windows it is an Xbox 360 one like any
    /// other: the one that came while the friend was coming (FarFrom: the pads here before), and never more of them than the driver made
    /// meanwhile, so a pad of this PC that slept, or was turned on late, stays this PC's
    public static HashSet<uint>? FarFrom; static readonly HashSet<uint> farIds = new(); static HashSet<string> farPaths = new(), herePaths = new();
    /// the made-up controllers there were before the friend came (this PC's own, as DS4Windows makes; null: not known)
    public static string[]? FarBase;
    public static void FarWatch(bool on)
    {
        farIds.Clear(); farPaths = new(); herePaths = new(); FarFrom = null; foreach (var p in List) p.Far = false; if (!on) return;
        FarBase = MadeUp.Now(); FarFrom = List.Select(p => p.Id).ToHashSet(); herePaths = List.Select(PathOf).Where(x => x != "").ToHashSet(); MarkFar();
    }
    internal static string PathOf(Pad p) { try { return Marshal.PtrToStringUTF8(Sdl.SDL_GetGamepadPathForID(p.Id)) ?? ""; } catch { return ""; } }
    static void MarkFar()
    {
        if (OperatingSystem.IsLinux())
        {
            // (the kernel's own name for it: SDL says "Xbox 360 Controller" for one with that number, whatever it is called)
            foreach (var p in List) try { var f = $"/sys/class/input/{Path.GetFileName(PathOf(p))}/device/name"; p.Far = (File.Exists(f) ? File.ReadAllText(f) : Marshal.PtrToStringUTF8(Sdl.SDL_GetJoystickNameForID(p.Id)) ?? "").StartsWith("Sunshine "); } catch { p.Far = false; }
            return;
        }
        foreach (var p in List) p.Far = false; if (FarFrom == null) return;
        int most = FarBase == null || MadeUp.Now() is not { } now ? 99 : now.Except(FarBase, StringComparer.OrdinalIgnoreCase).Count();
        int Rank(Pad p) { var at = PathOf(p); return farIds.Contains(p.Id) ? 0 : FarFrom.Contains(p.Id) ? 9 : farPaths.Contains(at) ? 1 : !herePaths.Contains(at) ? 2 : most == 99 ? 9 : 3; }
        foreach (var p in List.Where(p => p.Vendor == 0x045E && p.Product == 0x028E && Rank(p) < 9).OrderBy(Rank).Take(most).ToList()) { p.Far = true; farIds.Add(p.Id); }
        if (List.Any(p => p.Far)) farPaths = List.Where(p => p.Far).Select(PathOf).ToHashSet();
    }
    public static bool Ok;       // SDL3 is there and started

    /// "compatibility": SDL reads the pads through the system's own driver (evdev) and not its own HIDAPI drivers. Turned on by itself when a
    /// pad is seen but cannot be opened (a third-party Xbox dongle, like a GameSir G7 Pro's, the HIDAPI Xbox driver fails on), and kept on for
    /// this PC in <root>/Tools/pads-compat.txt; "Try your controller" can turn it on or off by hand. OASIS_PADS_COMPAT=1 forces it (tests).
    public static bool Compat;
    static string CompatFile => Path.Combine(Paths.Root, "Tools", "pads-compat.txt");
    public static bool CompatSaved => File.Exists(CompatFile);
    /// Steam started Oasis Play (a Steam shortcut, Game Mode) with Steam Input on: it hides the real controllers from SDL
    /// (SDL_GAMECONTROLLER_IGNORE_DEVICES) and shows its own "Steam Virtual Gamepad" (28DE:11FF), an Xbox 360 pad to SDL: no touchpad,
    /// no Share, its Home is Steam's, and the emulators' settings did not match it. With Steam Input off for it, Steam's pad could still be
    /// there next to the real one (a friend's GameSir G7 Pro came as "Xbox 360" and "G7 Pro"). So we read the real controllers and leave
    /// Steam's out, and so do the emulators (Emulators.Launch), only when that finds a controller (else Steam's way, as before). Not on
    /// the Steam Deck (its own controller is Steam's), and Linux only (Windows: Steam's XInput pads, the launcher's own way). OASIS_STEAM_PADS=1: Steam's way (tests, or a player who wants Steam Input).
    public static bool SteamBypassed;
    static bool steamWay;
    public static readonly string[] SteamPadVars = { "SDL_GAMECONTROLLER_IGNORE_DEVICES", "SDL_GAMECONTROLLER_IGNORE_DEVICES_EXCEPT", "SDL_GAMECONTROLLER_ALLOW_STEAM_VIRTUAL_GAMEPAD", "SteamVirtualGamepadInfo" };
    public static bool SteamPadsSet => SteamPadVars.Any(v => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(v)));
    static bool? deck;
    public static bool SteamDeck => deck ??= (Handheld.Find()?.Name ?? "").StartsWith("Steam Deck", StringComparison.OrdinalIgnoreCase);
    public static void SaveCompat(bool on) { try { if (on) { Directory.CreateDirectory(Path.GetDirectoryName(CompatFile)!); File.WriteAllText(CompatFile, "on"); } else File.Delete(CompatFile); } catch { } }
    public static string? Init()
    {
        bool bypass = false;
        Sdl.Touch();
        if (!Compat && (CompatSaved || Environment.GetEnvironmentVariable("OASIS_PADS_COMPAT") == "1")) Compat = true;
        try
        {
            Sdl.SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
            Sdl.SDL_SetHint("SDL_JOYSTICK_HIDAPI_PS5_PLAYER_LED", "0");
            Sdl.SDL_SetHint("SDL_JOYSTICK_HIDAPI", Compat ? "0" : "1");
            bypass = OperatingSystem.IsLinux() && !steamWay && SteamPadsSet && Environment.GetEnvironmentVariable("OASIS_STEAM_PADS") != "1" && !SteamDeck;
            foreach (var h in SteamPadVars) { if (bypass) Sdl.SDL_SetHintWithPriority(h, h == "SDL_GAMECONTROLLER_ALLOW_STEAM_VIRTUAL_GAMEPAD" ? "0" : "", 2); else Sdl.SDL_ResetHint(h); }
            if (!Sdl.SDL_Init(0x2000 /*GAMEPAD*/)) return Sdl.Error();
        }
        catch (DllNotFoundException) { return "SDL3 library not found"; }   // the screens still work, without controllers
        Ok = true;
        for (int i = 0; i < 10; i++) { Sdl.SDL_PumpEvents(); Thread.Sleep(30); }
        Open();
        SteamBypassed = bypass;
        if (bypass)
        {
            if (List.Count == 0) { Ui.Log("pads: started by Steam: no controller without Steam's own, so Steam's way"); Shutdown(); steamWay = true; return Init(); }
            Ui.Log("pads: started by Steam with Steam Input: the real controllers, Steam's virtual one left out");
        }
        // a pad seen but not opened: once more through the system's own driver (and kept that way for this PC when it helps)
        if (!Compat && List.Any(p => p.Handle == IntPtr.Zero))
        {
            Ui.Log("pads: " + string.Join("; ", List.Where(p => p.Handle == IntPtr.Zero).Select(p => $"{p.Name} {p.Vendor:X4}:{p.Product:X4} not opened ({p.OpenError})")) + " - trying compatibility");
            Shutdown(); Compat = true;
            var e = Init(); if (e != null) return e;
            if (List.All(p => p.Handle != IntPtr.Zero)) { SaveCompat(true); Ui.Log("pads: compatibility opened them all, kept on"); }
        }
        return null;
    }
    static void Open()
    {
        List.Clear();
        IntPtr arr = Sdl.SDL_GetGamepads(out int n);
        for (int i = 0; i < n; i++)
        {
            uint id = (uint)Marshal.ReadInt32(arr, i * 4);
            var p = new Pad { Id = id, Name = Marshal.PtrToStringUTF8(Sdl.SDL_GetGamepadNameForID(id)) ?? "", Vendor = Sdl.SDL_GetGamepadVendorForID(id), Product = Sdl.SDL_GetGamepadProductForID(id), Handle = Sdl.SDL_OpenGamepad(id) };
            try { p.SdlType = Sdl.SDL_GetGamepadTypeForID(id); } catch { }
            try
            {
                p.PlayerIndex = Sdl.SDL_GetGamepadPlayerIndexForID(id);
                var g = Sdl.SDL_GetGamepadGUIDForID(id); var gb = new byte[16];
                BitConverter.GetBytes(g.A).CopyTo(gb, 0); BitConverter.GetBytes(g.B).CopyTo(gb, 8);
                p.Guid = Convert.ToHexString(gb).ToLowerInvariant(); gb[2] = 0; gb[3] = 0; p.GuidNoCrc = Convert.ToHexString(gb).ToLowerInvariant();
                // DuckStation / PCSX2 number pads by the player index, or the lowest free number
                int slot = p.PlayerIndex; if (slot < 0 || List.Any(q => q.SdlSlot == slot)) { slot = 0; while (List.Any(q => q.SdlSlot == slot)) slot++; }
                p.SdlSlot = slot;
                var mp = Sdl.SDL_GetGamepadMappingForID(id);
                if (mp != IntPtr.Zero) { p.Mapping = Marshal.PtrToStringUTF8(mp) ?? ""; var m = System.Text.RegularExpressions.Regex.Match(p.Mapping, @"(?:^|,)touchpad:b(\d+)"); if (m.Success) p.TouchpadButton = int.Parse(m.Groups[1].Value); m = System.Text.RegularExpressions.Regex.Match(p.Mapping, @"(?:^|,)back:b(\d+)"); if (m.Success) p.BackButton = int.Parse(m.Groups[1].Value); Sdl.SDL_free(mp); }
            }
            catch (Exception e) { Ui.Log("pad ids: " + e.Message); }
            if (p.Handle == IntPtr.Zero) { p.OpenError = Sdl.Error(); Ui.Log($"pad not opened: {p.Name} {p.Vendor:X4}:{p.Product:X4} type {p.SdlType}: {p.OpenError}"); }
            if (p.Handle != IntPtr.Zero) { p.HasTouchpad = Sdl.SDL_GamepadHasButton(p.Handle, Touchpad) || Sdl.SDL_GetNumGamepadTouchpads(p.Handle) > 0; p.HasShare = Sdl.SDL_GamepadHasButton(p.Handle, Misc1); p.HasStickClicks = Sdl.SDL_GamepadHasButton(p.Handle, L3) && Sdl.SDL_GamepadHasButton(p.Handle, R3); p.HasGuide = Sdl.SDL_GamepadHasButton(p.Handle, Guide); p.BuiltIn = p.HasStickClicks && !p.HasTouchpad && (p.Vendor == 0x0B05 || (p.Vendor == 0x045E && p.Product == 0x028E)) && Handheld.Find() is { Home: false }; }   // (a handheld's own controller with no Home button: L3+R3, as on Windows)
            List.Add(p);
        }
        if (arr != IntPtr.Zero) Sdl.SDL_free(arr);
        MarkFar();
        prev = List.Select(_ => new bool[ButtonCount]).ToArray();
        Poll();
    }
    public static void Shutdown() { if (!Ok) return; foreach (var p in List) if (p.Handle != IntPtr.Zero) Sdl.SDL_CloseGamepad(p.Handle); List.Clear(); Sdl.SDL_Quit(); farIds.Clear(); FarFrom?.Clear(); }   // (every id is new after it: the friend's is known by its place again)

    /// the open pads for the log: "Nacon Revolution 5 Pro touch #1 lead; Xbox Controller combo #2"
    public static string Describe() => string.Join("; ", List.Select((p, i) =>
    {
        int no = Order is { Length: > 0 } ? Array.IndexOf(Order, p.Id) + 1 : i + 1;
        return $"{p.Name} {MenuMode(p)} #{(no > 0 ? no.ToString() : "")}{(Leader != 0 && p.Id == Leader ? " lead" : "")}";
    }));

    // the players' pads by GUID, to find them again after the pads were opened again (their SDL ids change)
    static uint[]? orderFor; static string?[]? orderGuids; static uint leaderFor; static string? leaderGuid;
    /// opens the pads again (one came, went or came back) and finds the players' pads by GUID:
    /// player 1 keeps the menu, the batteries keep P1, P2... A pad still connected keeps its id, so only the players whose pad went look
    /// for theirs, among the pads no player has (two identical pads have one GUID). Player 1's pad away: the place waits for it.
    public static void Reopen()
    {
        if (!Ok) return;
        if (Order is { Length: > 0 } && !ReferenceEquals(orderFor, Order)) { orderFor = Order; orderGuids = Order.Select(id => List.FirstOrDefault(p => p.Id == id)?.Guid).ToArray(); }
        if (Leader != 0 && leaderFor != Leader) { leaderFor = Leader; leaderGuid = List.FirstOrDefault(p => p.Id == Leader)?.Guid; }
        int lead = Order == null ? -1 : Array.IndexOf(Order, Leader);
        foreach (var p in List) if (p.Handle != IntPtr.Zero) Sdl.SDL_CloseGamepad(p.Handle);
        Open();
        if (Order != null && ReferenceEquals(orderFor, Order) && orderGuids != null)
        {
            var used = Order.Where(id => List.Any(p => p.Id == id)).ToHashSet();
            for (int k = 0; k < Order.Length; k++)
            {
                if (List.Any(p => p.Id == Order[k])) continue;
                var q = orderGuids[k] == null ? null : List.FirstOrDefault(p => p.Guid == orderGuids[k] && !used.Contains(p.Id));
                if (q != null) { Order[k] = q.Id; used.Add(q.Id); }
            }
        }
        if (lead >= 0) Leader = leaderFor = Order![lead];
        else if (Leader != 0 && leaderGuid != null && !List.Any(p => p.Id == Leader) && List.FirstOrDefault(p => p.Guid == leaderGuid) is { } l) { Leader = l.Id; leaderFor = l.Id; }
    }
    static void Pump() { Sdl.SDL_PumpEvents(); Sdl.SDL_UpdateGamepads(); }
    static DateTime checkAt;
    /// A controller that turned itself off and on again comes back with a new id, and one plugged in later is not in the list yet:
    /// about once a second the list is compared with the connected ones and opened again when it differs (every screen polls through
    /// here: the game browser, the controller check, the update question, the Steam help). Before this the old handle stayed and no
    /// press counted until Oasis Play was opened again. In a game too (Launcher.PadTick polls here): player 1 keeps the menu (Reopen).
    static void Recheck()
    {
        var now = DateTime.UtcNow; if (now < checkAt) return; checkAt = now.AddSeconds(1);
        IntPtr arr = Sdl.SDL_GetGamepads(out int n); var ids = new HashSet<uint>();
        for (int i = 0; i < n; i++) ids.Add((uint)Marshal.ReadInt32(arr, i * 4));
        if (arr != IntPtr.Zero) Sdl.SDL_free(arr);
        if (ids.SetEquals(List.Select(p => p.Id))) return;
        Ui.Log($"pads: {List.Count} -> {n} connected (turned off/on or plugged in), opened again");
        Reopen(); Ui.Log("pads: " + Describe());
    }

    // tests without a controller: OASIS_FAKE_PRESSES=0,100,101,... (pad*100+button), one every 1.6 s after 2 s, no real pad read
    static readonly int[]? Fake = Environment.GetEnvironmentVariable("OASIS_FAKE_PRESSES") is { Length: > 0 } fp ? fp.Split(',').Select(int.Parse).ToArray() : null;
    public static int FakeStep; static DateTime fakeNext = DateTime.UtcNow.AddSeconds(2);
    public static bool Faking => Fake != null;
    /// <summary>pad*100+button of the first new press, or -1</summary>
    /// eachPad: every controller counts on its own (players joining a game press together on purpose)
    public static int Poll(bool eachPad = false)
    {
        if (Fake is { } f) { if (FakeStep >= f.Length || DateTime.UtcNow < fakeNext) return -1; fakeNext = DateTime.UtcNow.AddSeconds(1.6); return f[FakeStep++]; }
        if (!Ok) return -1;
        Pump(); Recheck(); IdlePads.Tick(); int hit = -1;
        for (int i = 0; i < List.Count && i < prev.Length; i++)
        {
            if (List[i].Handle == IntPtr.Zero || List[i].Far) continue;
            for (int b = 0; b < ButtonCount; b++)
            {
                bool d = Sdl.SDL_GetGamepadButton(List[i].Handle, b);
                // (the same button on ANOTHER pad a moment after: one controller seen twice (Steam's virtual pad beside the real one, a
                // frame later) is one press, not two: the grid went two rows at a press)
                if (d && !prev[i][b] && hit < 0 && (eachPad || !(b == lastHitBtn && i != lastHitPad && (DateTime.UtcNow - lastHitAt).TotalMilliseconds < 90))) hit = i * 100 + b;
                prev[i][b] = d;
            }
        }
        if (hit >= 0) { PressedAt = lastHitAt = DateTime.UtcNow; lastHitBtn = hit % 100; lastHitPad = hit / 100; }
        return hit;
    }
    /// A controller is pressed right now, or was a moment ago. Steam's desktop layout (Steam open, Oasis Play opened outside it) also sends
    /// a press as a key (A = Enter, B = Escape, the D-pad = arrows) or a trigger as a mouse click; we read the controller ourselves, so a
    /// key or click that comes with a press is that copy and is dropped (App.cs): one press, one step. Same as GameLauncher\src\Pads.cs.
    public static bool Busy(bool triggersOnly = false)
    {
        if (!Ok) return false;
        if (!triggersOnly && (DateTime.UtcNow - PressedAt).TotalMilliseconds < 300) return true;
        Pump();
        bool trig = false, held = false;
        foreach (var p in List)
        {
            if (p.Handle == IntPtr.Zero || p.Far) continue;
            if (Sdl.SDL_GetGamepadAxis(p.Handle, 4) > 8000 || Sdl.SDL_GetGamepadAxis(p.Handle, 5) > 8000) trig = true;
            if (triggersOnly) continue;
            for (int b = 0; b < ButtonCount; b++) if (Sdl.SDL_GetGamepadButton(p.Handle, b)) held = true;
            for (int a = 0; a < 4; a++) if (Math.Abs((int)Sdl.SDL_GetGamepadAxis(p.Handle, a)) > 20000) held = true;
        }
        // (held without a break for 8 s: a stuck button, a stick resting off its middle, a trigger resting half-way (a pad in a
        // compatibility mode, a second pad on the table) is not a press, and the keyboard's Esc / Enter and the mouse work again: before,
        // they were dropped as long as it lasted, and «جرّب يد التحكم» could not be left with Esc or the mouse)
        var now = DateTime.UtcNow;
        if (trig) { if (trigSince == DateTime.MaxValue) trigSince = now; else if ((now - trigSince).TotalSeconds > 8) trig = false; } else trigSince = DateTime.MaxValue;
        if (!triggersOnly) { if (held) { if (heldSince == DateTime.MaxValue) heldSince = now; else if ((now - heldSince).TotalSeconds > 8) held = false; } else heldSince = DateTime.MaxValue; }
        return trig || held;
    }
    static DateTime trigSince = DateTime.MaxValue, heldSince = DateTime.MaxValue;
    public static DateTime PressedAt = DateTime.MinValue;
    static DateTime lastHitAt = DateTime.MinValue; static int lastHitBtn = -1, lastHitPad = -1;
    public static bool AnyHeld(int button) { if (!Ok) return false; Pump(); return List.Any(p => p.Handle != IntPtr.Zero && !p.Far && Sdl.SDL_GetGamepadButton(p.Handle, button)); }
    public static int AxisMax(int axis) { if (!Ok) return 0; Pump(); return List.Where(p => p.Handle != IntPtr.Zero && !p.Far).Select(p => (int)Sdl.SDL_GetGamepadAxis(p.Handle, axis)).DefaultIfEmpty(0).Max(); }
    /// the lowest of an axis (a stick pushed left or up: the setup and Settings with a controller, Setup/PadNav.cs)
    public static int AxisMin(int axis) { if (!Ok) return 0; Pump(); return List.Where(p => p.Handle != IntPtr.Zero && !p.Far).Select(p => (int)Sdl.SDL_GetGamepadAxis(p.Handle, axis)).DefaultIfEmpty(0).Min(); }
    /// how many controllers are connected right now (to notice one plugged in later)
    public static int Connected() { if (!Ok) return 0; Pump(); var a = Sdl.SDL_GetGamepads(out int n); if (a != IntPtr.Zero) Sdl.SDL_free(a); return n; }
    public static int Axis(Pad p, int axis) => p.Handle == IntPtr.Zero ? 0 : Sdl.SDL_GetGamepadAxis(p.Handle, axis);   // (one pad's trigger: "Try your controller")
    public static bool Held(Pad p, int button) => p.Handle != IntPtr.Zero && Sdl.SDL_GetGamepadButton(p.Handle, button);

    // ---- kinds (same as the Windows launcher)
    public static string Kind(Pad p)
    {
        if (p.Vendor == 0x054C) return p.Product is 0x05C4 or 0x09CC or 0x0BA0 ? "ps4" : "ps5";
        if (p.Vendor == 0x146B) return "ps5";
        if (p.Vendor == 0x3285 && p.Product is 0x0D16 or 0x0D17) return "ps4";               // Nacon Revolution 5 Pro in PS4 mode (receiver / cable)
        if (p.Vendor == 0x3285 && p.Product is 0x0661 or 0x0D18 or 0x0D19) return "ps5";     // in PS5 mode (SDL reads its battery then)
        if (p.Vendor == 0x045E) return p.Product switch
        {
            0x028E or 0x028F or 0x0719 or 0x02A1 => "xbox360",
            0x0B12 or 0x0B13 or 0x0B20 or 0x0B21 => "xboxseries",
            0x02D1 or 0x02DD or 0x02E0 or 0x02E3 or 0x02EA or 0x02FD or 0x0B00 or 0x0B02 or 0x0B05 or 0x0B22 => "xboxone",
            _ => "xboxseries"
        };
        return p.SdlType switch { 6 => "ps5", 4 or 5 => "ps4", 3 => "xboxone", 2 => "xbox360", _ => "generic" };   // other makers: what SDL knows them as
    }
    /// touch (a touchpad), share (a Share / Capture button, any maker), sticks (any other: L3+R3 held), none (none of the three:
    /// older than PS2-era pads, not supported: it plays, but cannot open our menu). L3+R3 held opens the menu on every pad whose sticks click.
    public static string MenuMode(Pad? p) => MenuButton == "startselect" ? "startselect" : p is { BuiltIn: true } ? "sticks" : p != null && MenuButton == "home" && p.HasGuide ? "home"
        : p is { HasStickClicks: true } && MenuButton == "sticks" && !(OwnPicked && ExtraWays) ? "sticks" : OwnMode(p);   // (both sticks picked: they are what the hint names, not the touchpad / Share, which still open it)
    /// the touchpad / Share that open the menu as well as the button MenuMode names: "touch", "share", or "" when there is none (or it is off)
    public static string AlsoMode(Pad? p) => p != null && !OnlyChosen(p) && OwnMode(p) is "touch" or "share" && OwnMode(p) != MenuMode(p) ? OwnMode(p) : "";
    /// the touchpad / Share was the one pressed in the controller check: saved as "sticks" (the way every pad has) with "own": true; a check
    /// done before that was written down has it in its own file (pad-check.txt: "picked=share")
    public static bool OwnPicked => GameMenu == null && (ownPicked ??= ReadOwn());
    static bool? ownPicked;
    static bool ReadOwn()
    {
        try
        {
            var j = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(Paths.Root, "Tools", "menu-button.json")));
            if ((string?)j?["button"] != "sticks") return false;
            if ((bool?)j["own"] is { } o) return o;
            return System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(Setup.PadCheck.DoneFile), @"^picked=(touch|share)\b");
        }
        catch { return false; }
    }
    /// read again: Settings or the controller check, in this same program, wrote them
    public static void RereadMenu() { menuButton = null; ownPicked = extraWays = closeCombo = null; }
    /// the pad's own second way, whatever the player chose (the touchpad and Share keep opening the menu too)
    public static string OwnMode(Pad? p) => p == null || p.HasTouchpad ? "touch" : Kind(p) == "xboxseries" || p.HasShare ? "share" : p.HasStickClicks ? "sticks" : "none";
    /// the button the player chose for our menu (<root>/Tools/menu-button.json, the same file as on Windows): home (the Home button, the default)
    /// or sticks (L3+R3 held). In Steam's Game Mode the Home (Steam) button is Steam's own, so it is L3+R3 there. A pad with no Home: L3+R3.
    public static string MenuButton => GameMenu is { } g ? (g == "home" && SteamGameMode ? "sticks" : g) : menuButton ??= ReadMenuButton();   // (Game Mode: Home is Steam's, also when a game picks it)
    /// this game's own pick (Game settings «زر القائمة», GameSetting "menubtn"): only that way opens the menu in this game, the touchpad /
    /// Share and a handheld's sticks too (Launcher.Run sets it; each game is its own process). null: Settings' pick for every game.
    public static string? GameMenu;
    /// the touchpad / Share open the menu too (Settings > Playing > the controller, on by default); off (this file): only the button the
    /// player picked, when this pad has it (a pad without it keeps its own way). The same file on Windows (play-mode.ps1 Get-MenuExtra).
    public static string ExtraOffFile => Path.Combine(Paths.Root, "Tools", "menu-extra-off.txt");
    static bool? extraWays;
    public static bool ExtraWays => GameMenu == null && (extraWays ??= !File.Exists(ExtraOffFile));
    public static bool OnlyChosen(Pad? p) => !ExtraWays && p != null && (MenuMode(p) is "home" or "startselect" || (MenuButton == "sticks" && p.HasStickClicks));
    /// Select+Start held a second closes the game: on unless the player turned it off in the controller check (Tools/close-game-off.txt;
    /// its own file: Settings writes menu-button.json over)
    public static bool CloseCombo => closeCombo ??= ReadClose();
    static bool? closeCombo;
    public static string CloseOffFile => Path.Combine(Paths.Root, "Tools", "close-game-off.txt");
    static bool ReadClose() => !File.Exists(CloseOffFile);
    /// Select+Start are Oasis Play's alone (the controller check, on unless turned off: this file): RetroArch neither closes the game
    /// nor opens its own menu with them (EmuDeck's and RetroBat's settings do). Only while they do something of ours.
    public static string StartSelectSharedFile => Path.Combine(Paths.Root, "Tools", "startselect-shared.txt");
    public static bool StartSelectOurs => !File.Exists(StartSelectSharedFile) && (MenuButton == "startselect" || CloseCombo);
    public const int CloseHoldMs = 1000;
    static string? menuButton;
    static string ReadMenuButton()
    {
        // (Game Mode takes only Home: Select+Start and the sticks picked before stay there too. It answered L3+R3 before the file was read)
        try { var j = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(Paths.Root, "Tools", "menu-button.json"))); if ((string?)j?["button"] is { } b && b is "sticks" or "startselect") return b; } catch { }   // (startselect: Select+Start pressed together and let go)
        if (SteamGameMode) return "sticks";
        // Steam open on the desktop (Bazzite's and SteamOS' desktop, any PC): its Home button opens Steam as well, and a pad with a Home
        // button had no other way to our menu. Until the player picks Home in the first-start check (Setup/PadCheck.cs), L3+R3 then
        if (!File.Exists(Setup.PadCheck.DoneFile) && SteamRunning()) { Ui.Log("menu: Steam is open and the Home button is its own: L3+R3 (and the touchpad / Share)"); return "sticks"; }
        return "home";
    }
    /// the Steam program running (not only its Game Mode)
    public static bool SteamRunning()
    {
        try
        {
            if (!OperatingSystem.IsLinux()) return System.Diagnostics.Process.GetProcessesByName("steam").Length > 0;
            foreach (var d in Directory.GetDirectories("/proc"))
                if (char.IsDigit(Path.GetFileName(d)[0])) try { if (File.ReadAllText(Path.Combine(d, "comm")).Trim() == "steam") return true; } catch { }
        }
        catch { }
        return false;
    }
    /// Steam's Game Mode (gamescope): its Home (Steam) button is Steam's own
    public static bool SteamGameMode => Environment.GetEnvironmentVariable("GAMESCOPE_WAYLAND_DISPLAY") != null || (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("gamescope", StringComparison.OrdinalIgnoreCase)
        || Environment.GetEnvironmentVariable("OASIS_FAKE_GAMEMODE") == "1";   // (the test hook: the page as Game Mode shows it)
    /// L3+R3 held: picked, or the only way on a pad with no Home button / a handheld's own controller (ROG Ally...). There they are the
    /// "too" way when Select+Start is picked: off with the touchpad / Share switch (or a game's own pick), so only Select+Start opens it.
    /// the handheld's own controller (a TV plugged in: Handheld.OnTv asks for another): the ROG Ally's (Windows shows it as an Xbox 360
    /// pad, BuiltIn), the Steam Deck's own (28DE:1205) or Steam's virtual one on a Deck (28DE:11FF, Game Mode: the Deck's pad goes through it)
    public static bool DevicePad(Pad p) => !p.Far && (p.BuiltIn || p.Vendor == 0x0B05 || p.Vendor == 0x28DE && (p.Product == 0x1205 || p.Product == 0x11FF && SteamDeck) || XboxLike(p) && !SteamDeck && Handheld.Find() != null);
    /// a Windows handheld's own pad by its ids, whether it has a Home button (ROG Xbox Ally: BuiltIn is only for those without) or not: shown
    /// as an Xbox 360 pad, or Lenovo's (Legion Go) or MSI's (Claw)
    static bool XboxLike(Pad p) => p.Vendor == 0x045E && p.Product == 0x028E || p.Vendor is 0x17EF or 0x0DB0;
    public static bool SticksOpen(Pad p) => p.HasStickClicks && (MenuButton == "sticks" || (!p.HasGuide || p.BuiltIn) && !(MenuButton == "startselect" && !ExtraWays));
    /// how long L3+R3 are held before the menu opens (a quick press of both, as in sprint + melee, stays the game's), as on Windows
    public const int SticksHoldMs = 400;
    public static string PromptSet(Pad? p) { if (p == null) return "ps5"; var k = Kind(p); return k is "ps4" or "ps5" ? k : "xbox"; }
    public static Pad? LeaderPad() => List.FirstOrDefault(q => Leader != 0 && q.Id == Leader && !q.Far) ?? List.FirstOrDefault(q => !q.Far) ?? fakeLead.Value;   // (never a friend's from their own PC)
    /// a made-up pad, never read, for a picture or the words with no controller here: OASIS_FAKE_LEAD=xboxseries | ps5 (a real one connected wins)
    static readonly Lazy<Pad?> fakeLead = new(() => Environment.GetEnvironmentVariable("OASIS_FAKE_LEAD") switch
    {
        "xboxseries" => new Pad { Name = "Xbox Wireless Controller", Vendor = 0x045E, Product = 0x0B13, HasGuide = true, HasStickClicks = true, HasShare = true },
        "ps5" => new Pad { Name = "DualSense Wireless Controller", Vendor = 0x054C, Product = 0x0CE6, HasTouchpad = true, HasGuide = true, HasStickClicks = true },
        _ => null
    });

    /// the players' pads in player order (set after "who's playing"); null = the order SDL lists them
    public static uint[]? Order;
    /// every playing pad in player order: its battery, or Pct -1 with State 2 (on a cable) / 0 (the pad does not say), as on Windows
    public static List<Battery> Batteries()
    {
        // tests without a controller: OASIS_FAKE_PADS=ps5:1:80:1,xboxseries:2:-1:2 (kind, player, percent, state)
        if (Environment.GetEnvironmentVariable("OASIS_FAKE_PADS") is { Length: > 0 } fake) return fake.Split(',').Select(x => x.Split(':')).Select(x => new Battery(x[0], int.Parse(x[1]), int.Parse(x[2]), int.Parse(x[3]))).ToList();
        var r = new List<Battery>(); int n = 0;
        foreach (var p in List)
        {
            n++; if (p.Handle == IntPtr.Zero) continue;
            int no = Order is { Length: > 0 } ? Array.IndexOf(Order, p.Id) + 1 : n; if (no == 0) continue;
            int st = Sdl.SDL_GetGamepadPowerInfo(p.Handle, out int pct); if (st == 4) pct = 100;
            if (!((st is 1 or 3 or 4) && pct >= 0) && st != 2 && OperatingSystem.IsLinux() && SysBattery(p) is { } sb) (pct, st) = sb;   // (SDL does not know it: the system may)
            r.Add((st is 1 or 3 or 4) && pct >= 0 ? new Battery(Kind(p), no, pct, st) : new Battery(Kind(p), no, -1, st == 2 ? 2 : 0));
        }
        return r.OrderBy(b => b.Player).ToList();
    }
    /// a pad's battery as Linux has it (/sys/class/power_supply, the pad's own driver: some pads tell the system but not SDL):
    /// the one under this pad's vendor:product, or the only controller battery there is when one pad plays
    static (int, int)? SysBattery(Pad p)
    {
        try
        {
            string R(string d, string f) { try { return File.ReadAllText(Path.Combine(d, f)).Trim(); } catch { return ""; } }
            var all = Directory.GetDirectories("/sys/class/power_supply").Where(d => R(d, "scope") == "Device").ToList();
            var vp = $"{p.Vendor:X4}:{p.Product:X4}";
            string Dev(string d) { try { return new DirectoryInfo(Path.Combine(d, "device")).ResolveLinkTarget(true)?.FullName.ToUpperInvariant() ?? ""; } catch { return ""; } }
            var pick = all.FirstOrDefault(d => Dev(d).Contains(vp));
            if (pick == null && List.Count(q => q.Handle != IntPtr.Zero) == 1)
            {
                var pads = all.Where(d => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(d) + " " + Dev(d), "gip|xpad|xbox|controller|gamepad|joy", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToList();
                if (pads.Count == 1) pick = pads[0];
            }
            if (pick == null) return null;
            int pct = int.TryParse(R(pick, "capacity"), out var c) ? c : R(pick, "capacity_level") switch { "Full" => 100, "High" => 80, "Normal" => 55, "Low" => 20, "Critical" => 5, _ => -1 };
            if (pct < 0) return null;
            int st = R(pick, "status") switch { "Charging" => 3, "Full" => 4, _ => 1 };
            return (pct, st);
        }
        catch { return null; }
    }
}
