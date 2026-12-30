// Controller access for the game launcher (SDL3 for live input, SDL2 only to mirror RetroArch's device order).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace GameLauncher
{
    public class PadInfo
    {
        public uint Id;
        public string Path;       // where Windows has it: tells two identical pads apart (their GUID is the same)
        public string Name;
        public ushort Vendor;
        public ushort Product;
        public int PlayerIndex;   // SDL3 player index
        public int SdlType;       // what SDL says the pad is (SDL_GamepadType): licensed pads from other makers (Nacon, Hori...) are known by it
        public int SdlSlot;       // "SDL-n" number used by DuckStation / PCSX2
        public int Sdl2Index;     // device index used by RetroArch (sdl2 driver)
        public string RawName;    // name as SDL reports it (Dolphin uses this)
        public string Guid;       // SDL GUID as hex, CRC included (Cemu)
        public string GuidNoCrc;  // SDL GUID with CRC bytes zeroed (yuzu-based: Lichii, Fritchii, Citra)
        public bool HasTouchpad;         // PlayStation / Nacon: the touchpad opens our menu. Xbox and others have none: no menu, plain play
        public int TouchpadButton = -1, BackButton = -1;   // (BackButton: Select / Create the same way, "back:b4")  // raw joystick button of the touchpad (from the SDL mapping, e.g. "touchpad:b11"), -1 if none
        public bool HasShare;            // a Share / Capture button that reaches us (SDL Misc1): it opens our menu when there is no touchpad
        public bool HasStickClicks;      // both sticks click (L3 / R3): holding the two together opens our menu on any pad
        public bool HasGuide;            // a Home button (Xbox logo, PS button, Home): opens our menu when the player chose it (Pads.MenuButton)
        public bool BuiltIn;             // a handheld's own controller with no Home button on it (Pads.NoHomeHandheld): both sticks clicked in open our menu
        public string Guid2;      // SDL2 GUID of the same pad (Cemu 2.x is built on SDL2; its bus byte can differ from SDL3)
        public IntPtr Handle;
        public bool Far;          // a friend's, played from their own PC (ScreenPlay.cs): a player in the game only, never our menu or the shortcuts
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SdlGuid { public ulong A; public ulong B; }

    internal static class Sdl3
    {
        const string D = "SDL3.dll";
        const CallingConvention C = CallingConvention.Cdecl;
        [DllImport(D, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool SDL_SetHint(string name, string value);
        [DllImport(D, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool SDL_Init(uint flags);
        [DllImport(D, CallingConvention = C)] public static extern void SDL_Quit();
        [DllImport(D, CallingConvention = C)] public static extern IntPtr SDL_GetError();
        [DllImport(D, CallingConvention = C)] public static extern void SDL_PumpEvents();
        [DllImport(D, CallingConvention = C)] public static extern void SDL_UpdateGamepads();
        [DllImport(D, CallingConvention = C)] public static extern IntPtr SDL_GetGamepads(out int count);
        [DllImport(D, CallingConvention = C)] public static extern void SDL_free(IntPtr p);
        [DllImport(D, CallingConvention = C)] public static extern IntPtr SDL_GetGamepadNameForID(uint id);
        [DllImport(D, CallingConvention = C)] public static extern IntPtr SDL_GetGamepadPathForID(uint id);
        [DllImport(D, CallingConvention = C)] public static extern ushort SDL_GetGamepadVendorForID(uint id);
        [DllImport(D, CallingConvention = C)] public static extern int SDL_GetGamepadTypeForID(uint id);   // 2 Xbox 360, 3 Xbox One, 4 PS3, 5 PS4, 6 PS5, 7+ Nintendo
        [DllImport(D, CallingConvention = C)] public static extern ushort SDL_GetGamepadProductForID(uint id);
        [DllImport(D, CallingConvention = C)] public static extern int SDL_GetGamepadPlayerIndexForID(uint id);
        [DllImport(D, CallingConvention = C)] public static extern SdlGuid SDL_GetGamepadGUIDForID(uint id);
        [DllImport(D, CallingConvention = C)] public static extern IntPtr SDL_OpenGamepad(uint id);
        [DllImport(D, CallingConvention = C)] [return: MarshalAs(UnmanagedType.U1)] public static extern bool SDL_GamepadHasButton(IntPtr gamepad, int button);
        [DllImport(D, CallingConvention = C)] public static extern int SDL_GetNumGamepadTouchpads(IntPtr gamepad);
        [DllImport(D, CallingConvention = C)] public static extern IntPtr SDL_GetGamepadMappingForID(uint id);
        [DllImport(D, CallingConvention = C)] public static extern void SDL_CloseGamepad(IntPtr g);
        [DllImport(D, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool SDL_GetGamepadButton(IntPtr g, int button);
        [DllImport(D, CallingConvention = C)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool SDL_GetGamepadTouchpadFinger(IntPtr g, int touchpad, int finger, [MarshalAs(UnmanagedType.I1)] out bool down, out float x, out float y, out float pressure);
        [DllImport(D, CallingConvention = C)] public static extern short SDL_GetGamepadAxis(IntPtr g, int axis);
        [DllImport(D, CallingConvention = C)] public static extern int SDL_GetGamepadPowerInfo(IntPtr g, out int percent);   // -1 error, 0 unknown, 1 on battery, 2 wired, 3 charging, 4 full
    }

    internal static class Sdl2
    {
        const string D = "SDL2.dll";
        const CallingConvention C = CallingConvention.Cdecl;
        [DllImport(D, CallingConvention = C)] public static extern int SDL_SetHint(string name, string value);
        [DllImport(D, CallingConvention = C)] public static extern int SDL_Init(uint flags);
        [DllImport(D, CallingConvention = C)] public static extern void SDL_Quit();
        [DllImport(D, CallingConvention = C)] public static extern int SDL_NumJoysticks();
        [DllImport(D, CallingConvention = C)] public static extern ushort SDL_JoystickGetDeviceVendor(int index);
        [DllImport(D, CallingConvention = C)] public static extern ushort SDL_JoystickGetDeviceProduct(int index);
        [DllImport(D, CallingConvention = C)] public static extern SdlGuid SDL_JoystickGetDeviceGUID(int index);
    }

    public static class Pads
    {
        // SDL3 gamepad buttons
        public const int South = 0, East = 1, West = 2, North = 3, Back = 4, Guide = 5, Start = 6, LeftStick = 7, RightStick = 8;
        const int ButtonCount = 26;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool SetDllDirectory(string path);

        public static List<PadInfo> List = new List<PadInfo>();
        static bool[][] prev;

        static string U8(IntPtr p)
        {
            if (p == IntPtr.Zero) return "";
            int n = 0; while (Marshal.ReadByte(p, n) != 0) n++;
            byte[] b = new byte[n]; Marshal.Copy(p, b, 0, n);
            return Encoding.UTF8.GetString(b);
        }

        /// <summary>Finds all controllers. Returns null on success or an error message.</summary>
        static string initDir;   // GameLauncher folder (icons, fonts)
        public static string Dir { get { return initDir; } }
        public static string Init(string dllDir)
        {
            initDir = dllDir;
            SetDllDirectory(dllDir);

            // 1) RetroArch order (SDL2), probed first and released before SDL3 opens the pads.
            var sdl2 = new List<KeyValuePair<ushort, ushort>>();
            var sdl2Guid = new List<string>();
            Sdl2.SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
            if (Sdl2.SDL_Init(0x200) == 0)
            {
                int n = Sdl2.SDL_NumJoysticks();
                for (int j = 0; j < n; j++)
                {
                    sdl2.Add(new KeyValuePair<ushort, ushort>(Sdl2.SDL_JoystickGetDeviceVendor(j), Sdl2.SDL_JoystickGetDeviceProduct(j)));
                    var g2 = Sdl2.SDL_JoystickGetDeviceGUID(j); var b2 = new byte[16];
                    Array.Copy(BitConverter.GetBytes(g2.A), 0, b2, 0, 8); Array.Copy(BitConverter.GetBytes(g2.B), 0, b2, 8, 8);
                    sdl2Guid.Add(BitConverter.ToString(b2).Replace("-", "").ToLowerInvariant());
                }
                Sdl2.SDL_Quit();
            }

            // 2) Live input (SDL3), same library the PS1/PS2 emulators use.
            Sdl3.SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
            Sdl3.SDL_SetHint("SDL_JOYSTICK_HIDAPI_PS5_PLAYER_LED", "0");
            if (!Sdl3.SDL_Init(0x2000)) return U8(Sdl3.SDL_GetError());
            for (int i = 0; i < 10; i++) { Sdl3.SDL_PumpEvents(); Thread.Sleep(30); }

            int count; IntPtr arr = Sdl3.SDL_GetGamepads(out count);
            var takenSlots = new HashSet<int>();
            var used2 = new bool[sdl2.Count];
            for (int i = 0; i < count; i++)
            {
                uint id = (uint)Marshal.ReadInt32(arr, i * 4);
                var p = new PadInfo();
                p.Id = id;
                p.Name = U8(Sdl3.SDL_GetGamepadNameForID(id));
                try { p.Path = U8(Sdl3.SDL_GetGamepadPathForID(id)); } catch { }
                p.Vendor = Sdl3.SDL_GetGamepadVendorForID(id);
                p.Product = Sdl3.SDL_GetGamepadProductForID(id);
                p.PlayerIndex = Sdl3.SDL_GetGamepadPlayerIndexForID(id);
                try { p.SdlType = Sdl3.SDL_GetGamepadTypeForID(id); } catch { }
                p.RawName = p.Name;
                var g = Sdl3.SDL_GetGamepadGUIDForID(id);
                var gb = new byte[16];
                Array.Copy(BitConverter.GetBytes(g.A), 0, gb, 0, 8);
                Array.Copy(BitConverter.GetBytes(g.B), 0, gb, 8, 8);
                p.Guid = BitConverter.ToString(gb).Replace("-", "").ToLowerInvariant();
                gb[2] = 0; gb[3] = 0;
                p.GuidNoCrc = BitConverter.ToString(gb).Replace("-", "").ToLowerInvariant();

                // Same rule as DuckStation/PCSX2: use the player index, or the lowest free number.
                int slot = p.PlayerIndex;
                if (slot < 0 || takenSlots.Contains(slot)) { slot = 0; while (takenSlots.Contains(slot)) slot++; }
                takenSlots.Add(slot); p.SdlSlot = slot;

                // Match to the SDL2 device with the same vendor/product (first unused).
                p.Sdl2Index = -1;
                for (int j = 0; j < sdl2.Count; j++)
                    if (!used2[j] && sdl2[j].Key == p.Vendor && sdl2[j].Value == p.Product) { p.Sdl2Index = j; p.Guid2 = sdl2Guid[j]; used2[j] = true; break; }

                // touchpad button number for emulators that read raw buttons (Lichii/Fritchii)
                IntPtr mp = Sdl3.SDL_GetGamepadMappingForID(id);
                if (mp != IntPtr.Zero)
                {
                    var mapping = U8(mp); Sdl3.SDL_free(mp);
                    var m = System.Text.RegularExpressions.Regex.Match(mapping, @"(?:^|,)touchpad:b(\d+)");
                    if (m.Success) p.TouchpadButton = int.Parse(m.Groups[1].Value);
                    m = System.Text.RegularExpressions.Regex.Match(mapping, @"(?:^|,)back:b(\d+)");
                    if (m.Success) p.BackButton = int.Parse(m.Groups[1].Value);
                }
                p.Handle = Sdl3.SDL_OpenGamepad(id);
                if (p.Handle != IntPtr.Zero) p.HasTouchpad = Sdl3.SDL_GamepadHasButton(p.Handle, Touchpad) || Sdl3.SDL_GetNumGamepadTouchpads(p.Handle) > 0;
                if (p.Handle != IntPtr.Zero) p.HasShare = Sdl3.SDL_GamepadHasButton(p.Handle, Misc1);   // Share / Capture button that Windows passes on (Xbox Series, licensed Xbox pads, Switch...)
                if (p.Handle != IntPtr.Zero) p.HasStickClicks = Sdl3.SDL_GamepadHasButton(p.Handle, LeftStick) && Sdl3.SDL_GamepadHasButton(p.Handle, RightStick);
                if (p.Handle != IntPtr.Zero) p.HasGuide = Sdl3.SDL_GamepadHasButton(p.Handle, Guide);
                p.BuiltIn = p.HasStickClicks && !p.HasTouchpad && (p.Vendor == 0x0B05 || (p.Vendor == 0x045E && p.Product == 0x028E)) && NoHomeHandheld;
                List.Add(p);
            }
            if (arr != IntPtr.Zero) Sdl3.SDL_free(arr);

            // Any pad SDL2 could not match takes the next unused SDL2 index.
            foreach (var p in List)
                if (p.Sdl2Index < 0)
                    for (int j = 0; j < used2.Length; j++) if (!used2[j]) { p.Sdl2Index = j; used2[j] = true; break; }
            // SDL2 did not list it at all (a pad that just connected): the index after the ones SDL2 saw.
            // Never leave -1: RetroArch crashes on a player bound to joypad -1.
            int next = used2.Length;
            foreach (var p in List) if (p.Sdl2Index < 0) p.Sdl2Index = next++;

            MarkFar();
            prev = new bool[List.Count][];
            for (int i = 0; i < List.Count; i++) prev[i] = new bool[ButtonCount];
            Poll(); // prime: buttons already held now do not count as a new press
            return null;
        }

        // ---------- a friend's controllers (the same rules as linux/OasisPlay/Pads.cs MarkFar, which says why)
        static bool farOn; static string[] farBase; static HashSet<string> farPaths = new HashSet<string>(), herePaths = new HashSet<string>();
        /// ids: the friend's now; made: the made-up controllers there were before the friend came (known: false when that is not known)
        public static void SetFar(uint[] ids, string[] made, bool known)
        {
            farOn = true; farBase = known ? made : null; farPaths.Clear(); herePaths.Clear();
            foreach (var p in List) { p.Far = Array.IndexOf(ids, p.Id) >= 0; if (!string.IsNullOrEmpty(p.Path)) (p.Far ? farPaths : herePaths).Add(p.Path); }
            InGameMenu.Log("a friend plays: " + Describe());
        }
        static int FarRank(PadInfo p, int most) { string at = p.Path ?? ""; return farPaths.Contains(at) ? 1 : !herePaths.Contains(at) ? 2 : most == 99 ? 9 : 3; }
        static void MarkFar()
        {
            if (!farOn) return;
            var now = MadeUp(); int most = 99, n = 0; if (farBase != null && now != null) { most = 0; foreach (var d in now) if (Array.FindIndex(farBase, x => string.Equals(x, d, StringComparison.OrdinalIgnoreCase)) < 0) most++; }
            for (int rank = 1; rank <= 3; rank++) foreach (var p in List) if (n < most && !p.Far && p.Vendor == 0x045E && p.Product == 0x028E && FarRank(p, most) == rank) { p.Far = true; n++; }
            if (n > 0) { farPaths.Clear(); foreach (var p in List) if (p.Far && !string.IsNullOrEmpty(p.Path)) farPaths.Add(p.Path); }
        }
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out int len, string filter, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] buffer, int len, uint flags);
        static string[] DevIds(string filter, uint flags)
        {
            int n; if (CM_Get_Device_ID_List_SizeW(out n, filter, flags) != 0 || n < 2) return new string[0];
            var b = new char[n]; return CM_Get_Device_ID_ListW(filter, b, n, flags) != 0 ? new string[0] : new string(b).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        }
        static List<string> MadeUp()
        {
            try { var bus = DevIds("ViGEmBus", 0x102); if (bus.Length == 0) return null; var r = new List<string>(); foreach (var b in bus) foreach (var d in DevIds(b, 0x120)) if (d.ToUpperInvariant().Contains("VID_045E&PID_028E")) r.Add(d); return r; }
            catch { return null; }
        }

        static void Pump() { Sdl3.SDL_PumpEvents(); Sdl3.SDL_UpdateGamepads(); }

        /// <summary>Returns pad*100+button for the first new button press, or -1.</summary>
        public static int Poll()
        {
            Pump(); IdlePads.Tick();
            int hit = -1;
            for (int i = 0; i < List.Count; i++)
            {
                if (List[i].Handle == IntPtr.Zero || List[i].Far) continue;
                for (int b = 0; b < ButtonCount; b++)
                {
                    bool d = Sdl3.SDL_GetGamepadButton(List[i].Handle, b);
                    if (d && !prev[i][b] && hit < 0) hit = i * 100 + b;
                    prev[i][b] = d;
                }
            }
            if (hit >= 0) PressedAt = DateTime.UtcNow;
            return hit;
        }

        /// <summary>
        /// A controller is pressed right now, or was a moment ago. Steam's desktop layout (Steam open, Oasis Play opened outside it) also
        /// sends a press as a key (A = Enter, B = Escape, the D-pad = arrows) or a trigger as a mouse click; we read the controller
        /// ourselves, so a key or click that comes with a press is that copy and is dropped: one press, one step.
        /// </summary>
        public static bool Busy()
        {
            if ((DateTime.UtcNow - PressedAt).TotalMilliseconds < 300) return true;
            Pump();
            foreach (var p in List)
            {
                if (p.Handle == IntPtr.Zero || p.Far) continue;
                for (int b = 0; b < ButtonCount; b++) if (Sdl3.SDL_GetGamepadButton(p.Handle, b)) return true;
                for (int a = 0; a < 4; a++) if (Math.Abs((int)Sdl3.SDL_GetGamepadAxis(p.Handle, a)) > 20000) return true;
                if (Sdl3.SDL_GetGamepadAxis(p.Handle, 4) > 8000 || Sdl3.SDL_GetGamepadAxis(p.Handle, 5) > 8000) return true;
            }
            return false;
        }
        public static DateTime PressedAt = DateTime.MinValue;

        public const int Touchpad = 20, Misc1 = 15;   // Misc1: the Share button of Xbox Series pads (on other pads it is another extra button: PS5 mic, Switch capture)
        /// which button pictures our screens show for this pad: ps4 / ps5 / xbox (Xbox and any other pad)
        public static string PromptSet(PadInfo p) { if (p == null) return "ps5"; string k = PadKind(p); return k == "ps4" || k == "ps5" ? k : "xbox"; }
        /// how this pad opens our menu: touch (a touchpad: PlayStation, Nacon...), share (a Share / Capture button, any maker: Xbox Series, GameSir, PowerA...),
        /// sticks (any other pad: both sticks clicked in and held), none (no touchpad, no Share and sticks that do not click: older than PS2-era pads,
        /// not supported: it plays, but cannot open our menu). Holding L3+R3 opens the menu on every pad whose sticks click, whatever its main way.
        public static string MenuMode(PadInfo p)
        {
            if (MenuButton == "startselect") return "startselect";   // (the player's pick in the controller check: any pad)
            if (p != null && p.BuiltIn) return "sticks"; if (p != null && MenuButton == "home" && p.HasGuide) return "home";
            if (p != null && p.HasStickClicks && MenuButton == "sticks" && !(OwnPicked && ExtraWays)) return "sticks";   // (both sticks picked: they are what the hint names, not the touchpad / Share, which still open it)
            return OwnMode(p);
        }
        /// This PC is a handheld whose own controller has no Home button (ROG Ally, Legion Go, MSI Claw...: handhelds.json, "home": true for the
        /// ones that have it). Windows shows that controller as an Xbox 360 pad, so SDL says it has a Home button, and the menu waited for a
        /// button that is not there while L3+R3 was off (0.23). Windows' own names are in the registry (no WMI: it is slow).
        static bool? noHome;
        public static bool NoHomeHandheld { get { if (noHome == null) noHome = FindNoHome(); return noHome.Value; } }
        static bool FindNoHome()
        {
            try
            {
                string ids = Environment.GetEnvironmentVariable("OASIS_FAKE_MODEL");
                if (string.IsNullOrEmpty(ids))
                    using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))
                    {
                        if (k == null) return false;
                        ids = k.GetValue("SystemManufacturer") + " | " + k.GetValue("SystemProductName") + " | " + k.GetValue("SystemFamily") + " | " + k.GetValue("SystemVersion") + " | " + k.GetValue("BaseBoardProduct");
                    }
                foreach (var line in System.IO.File.ReadAllLines(System.IO.Path.Combine(initDir, "handhelds.json")))   // (one device a line; the first match is the device)
                {
                    var m = System.Text.RegularExpressions.Regex.Match(line, @"""name"": ""([^""]+)"", ""match"": ""([^""]*)""");
                    if (!m.Success || !System.Text.RegularExpressions.Regex.IsMatch(ids, m.Groups[2].Value.Replace(@"\\", @"\"), System.Text.RegularExpressions.RegexOptions.IgnoreCase)) continue;
                    bool home = line.Contains("\"home\": true"); InGameMenu.Log("handheld: " + m.Groups[1].Value + (home ? "" : ": no Home button, L3+R3 opens the menu")); return !home;
                }
            }
            catch (Exception e) { InGameMenu.Log("handheld: " + e.Message); }
            return false;
        }
        /// the pad's own second way, whatever the player chose: touch (touchpad), share, sticks (L3+R3) or none
        public static string OwnMode(PadInfo p) { if (p == null || p.HasTouchpad) return "touch"; if (PadKind(p) == "xboxseries" || p.HasShare) return "share"; return p.HasStickClicks ? "sticks" : "none"; }
        /// the button the player chose for our menu (Tools\menu-button.json, the controller check / Settings): home (the Home button, the default),
        /// sticks (L3+R3 held) or startselect
        /// (Select+Start pressed together and let go: held a second they close the game). The touchpad / Share keep working too. Home on a pad without one falls back to L3+R3.
        public static string MenuButton = "home";
        /// the touchpad / Share was the one pressed in the controller check (saved as sticks with "own": true: play-mode.ps1 Get-MenuOwn)
        public static bool OwnPicked = false;
        /// Select+Start held 1 second closes the game (on unless the player turned it off in the controller check: Tools\close-game-off.txt)
        public static bool CloseCombo = true;
        public const int CloseHoldMs = 1000;
        /// the touchpad / Share open the menu too (on unless the player turned it off in Settings: Tools\menu-extra-off.txt): off, only the
        /// button picked, when this pad has it (a pad without it keeps its own way)
        public static bool ExtraWays = true;
        static bool OnlyChosen(PadInfo p) { if (ExtraWays || p == null) return false; string m = MenuMode(p); return m == "home" || m == "startselect" || (MenuButton == "sticks" && p.HasStickClicks); }
        /// L3+R3 held: picked, or the only way on a pad with no Home button / a handheld's own controller (ROG Ally...). There they are the
        /// "too" way when Select+Start is picked: off with the touchpad / Share switch (or a game's own pick, Watch.ps1), so only Select+Start opens it.
        static bool SticksOpen(PadInfo p) { return p.HasStickClicks && (MenuButton == "sticks" || (!p.HasGuide || p.BuiltIn) && !(MenuButton == "startselect" && !ExtraWays)); }
        /// how long L3+R3 are held before the menu opens (a quick press of both, as in sprint + melee, stays the game's)
        public const int SticksHoldMs = 400;
        /// player 1's pad (the first pad when one plays)
        public static PadInfo LeaderPad()
        {
            foreach (var q in List) if (Leader != 0 && q.Id == Leader && !q.Far) return q;
            if (Leader != 0 && leaderGuid != null) foreach (var q in List) if (q.Guid == leaderGuid && !q.Far) return q;
            foreach (var q in List) if (!q.Far) return q;
            return null;
        }
        // ---------- controller batteries (in the in-game menu, and a notice when one runs low) ----------
        public class BattInfo { public string Kind; public int Player; public int Pct; public int State; }   // State: 1 battery, 3 charging, 4 full
        /// the controller's shape for the battery badge: ps4 (DualShock 4) / ps5 (DualSense, DualSense Edge, Nacon's PS5 pads) / xbox360 / xboxone / xboxseries / generic (any other pad)
        public static string PadKind(PadInfo p)
        {
            if (p.Vendor == 0x054C) return (p.Product == 0x05C4 || p.Product == 0x09CC || p.Product == 0x0BA0) ? "ps4" : "ps5";
            if (p.Vendor == 0x146B) return "ps5";
            // Nacon Revolution 5 Pro (SDL's usb_ids.h): PS4 mode 0D16 receiver / 0D17 cable, PS5 mode 0D18 / 0D19 (in PS5 mode SDL also reads its battery)
            if (p.Vendor == 0x3285 && (p.Product == 0x0D16 || p.Product == 0x0D17)) return "ps4";
            if (p.Vendor == 0x3285 && (p.Product == 0x0661 || p.Product == 0x0D18 || p.Product == 0x0D19)) return "ps5";
            if (p.Vendor == 0x045E)
            {
                switch (p.Product)
                {
                    case 0x028E: case 0x028F: case 0x0719: case 0x02A1: return "xbox360";   // Xbox 360 (wired, wireless receiver); also what SDL reports for many XInput pads
                    case 0x0B12: case 0x0B13: case 0x0B20: case 0x0B21: return "xboxseries";
                    case 0x02D1: case 0x02DD: case 0x02E0: case 0x02E3: case 0x02EA: case 0x02FD: case 0x0B00: case 0x0B02: case 0x0B05: case 0x0B22: return "xboxone";   // Xbox One, One S, Elite 1 and 2
                    default: return "xboxseries";
                }
            }
            // other makers: what SDL knows the pad as (a Nacon Revolution 5 Pro is a PS5 pad, a PowerA Xbox pad an Xbox One one)
            switch (p.SdlType)
            {
                case 6: return "ps5";
                case 4: case 5: return "ps4";
                case 3: return "xboxone";
                case 2: return "xbox360";
            }
            return "generic";   // any other pad
        }
        /// the players' pads in player order (the launcher sets it after "who's playing"); null = the pads in the order Windows lists them
        public static uint[] Order;
        /// a pad's player number: its place in Order (0 = not playing), or its place in the list when there is no order
        public static int PlayerNo(PadInfo p, int listNo)
        {
            if (Order == null || Order.Length == 0) return listNo;
            int i = Array.IndexOf(Order, p.Id); return i >= 0 ? i + 1 : 0;
        }
        /// every playing pad, in player order: with its battery (State 1 on battery, 3 charging, 4 full), or State 2 (on a cable, no battery)
        /// or 0 (the pad does not say, e.g. some other makers' receivers) with Pct -1, so each player still sees their pad in the menu
        public static List<BattInfo> Batteries()
        {
            var r = new List<BattInfo>(); int n = 0;
            var dev = Device.Battery(); if (dev != null) r.Add(dev);   // a handheld or laptop: its own battery first (Player 0)
            foreach (var p in List)
            {
                n++; if (p.Handle == IntPtr.Zero) continue;
                int no = PlayerNo(p, n); if (no == 0) continue;
                int pct; int st = Sdl3.SDL_GetGamepadPowerInfo(p.Handle, out pct);
                if (st == 4) pct = 100;
                if ((st == 1 || st == 3 || st == 4) && pct >= 0) r.Add(new BattInfo { Kind = PadKind(p), Player = no, Pct = pct, State = st });
                else r.Add(new BattInfo { Kind = PadKind(p), Player = no, Pct = -1, State = st == 2 ? 2 : 0 });
            }
            r.Sort((a, b) => a.Player.CompareTo(b.Player));   // (the device is Player 0: it stays first)
            return r;
        }
        /// "P1 80%   P2 15%" (charging: "P1 +60%"); empty when no pad reports a battery
        public static string BatteryLine()
        {
            var parts = new List<string>(); int n = 0;
            foreach (var p in List)
            {
                n++; if (p.Handle == IntPtr.Zero) continue;
                int no = PlayerNo(p, n); if (no == 0) continue;
                int pct; int st = Sdl3.SDL_GetGamepadPowerInfo(p.Handle, out pct);
                if (st == 1 && pct >= 0) parts.Add("P" + no + " " + pct + "%");
                else if (st == 3) parts.Add("P" + no + " +" + (pct >= 0 ? pct + "%" : ""));
                else if (st == 4) parts.Add("P" + no + " 100%");
            }
            return string.Join("   ", parts.ToArray());
        }
        static Dictionary<uint, int> battWarned = new Dictionary<uint, int>();
        static Stopwatch battCheck = Stopwatch.StartNew();
        /// once a minute: a pad on battery at 20% or less (again at 10%) shows a short notice on top of the game
        static void CheckBatteries()
        {
            if (battCheck.ElapsedMilliseconds < 60000) return; battCheck.Restart();
            int n = 0;
            foreach (var p in List)
            {
                n++; if (p.Handle == IntPtr.Zero) continue;
                int no = PlayerNo(p, n); if (no == 0) continue;   // the notice names the player
                int pct; if (Sdl3.SDL_GetGamepadPowerInfo(p.Handle, out pct) != 1 || pct < 0) continue;
                int level = pct <= 10 ? 10 : pct <= 20 ? 20 : 0; if (level == 0) continue;
                int done; if (battWarned.TryGetValue(p.Id, out done) && done <= level) continue;
                battWarned[p.Id] = level;
                InGameMenu.Log("battery low: P" + no + " " + pct + "%");
                Notice.Show("Controller " + no + " battery: " + pct + "%", "بطارية يد التحكم " + no + ": " + pct + "٪، اشحنها", 6000, new BattInfo { Kind = PadKind(p), Player = no, Pct = pct, State = 1 });
            }
        }
        // Player 1 (first in the player picker) is the only one whose touchpad / Share / L3+R3 opens our menu
        // and whose Select combos save, load or fast-forward. The other pads are plain controllers.
        public static uint Leader;            // SDL3 instance id of player 1; 0 = every pad (one player)
        static string leaderGuid;
        public static void SetLeader(uint id)
        {
            Leader = id; leaderGuid = null;
            foreach (var p in List) if (p.Id == id) leaderGuid = p.Guid;
        }
        static bool IsLeader(PadInfo p)
        {
            if (p.Far) return false;
            if (Leader == 0) return true;
            bool present = false;
            foreach (var q in List) if (q.Id == Leader && !q.Far) present = true;
            if (!present)
            {
                return true;   // player 1's pad is gone: any pad may open the menu until it is back (Reopen finds it)
            }
            return p.Id == Leader;
        }
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);

        public static void TapVk(int vk) { TapKey(vk); }   // (Device: the save state key)
        // Frame Unlock on / off (the menu and Select + R2). Dolphin unlocks the speed only while its key is held (spec.FastHold):
        // the key stays down until it is turned off, or the game ends (FastLetGo)
        static string fastDown;
        public static void FastSwitch(MenuSpec spec, int ffKey)
        {
            if (spec.FastHold) { if (fastDown == null) { Keys2.Down(spec.FastForward); fastDown = spec.FastForward; } else FastLetGo(); }
            else if (ffKey > 0) TapKey(ffKey); else Keys2.Tap(spec.FastForward);
            FpsOverlay.FastToggled();
        }
        static void FastLetGo() { if (fastDown != null) { Keys2.Up(fastDown); fastDown = null; } }
        static void TapKey(int vk)
        {
            byte sc = (byte)MapVirtualKey((uint)vk, 0);
            keybd_event((byte)vk, sc, 0, UIntPtr.Zero);
            Thread.Sleep(60);
            keybd_event((byte)vk, sc, 2, UIntPtr.Zero); // KEYUP
        }

        public const int LeftShoulder = 9, RightShoulder = 10, AxisRightTrigger = 5;

        /// the trigger / stick held furthest on any pad (the setup's controller test: R2 is an axis)
        public static int AxisMax(int axis)
        {
            Pump(); int m = 0;
            foreach (var p in List) if (p.Handle != IntPtr.Zero && !p.Far) m = Math.Max(m, (int)Sdl3.SDL_GetGamepadAxis(p.Handle, axis));
            return m;
        }

        /// the lowest of an axis over all pads (a stick pushed left or up: the setup and Settings with a controller, PadNav.ps1)
        public static int AxisMin(int axis)
        {
            Pump(); int m = 0;
            foreach (var p in List) if (p.Handle != IntPtr.Zero && !p.Far) m = Math.Min(m, (int)Sdl3.SDL_GetGamepadAxis(p.Handle, axis));
            return m;
        }

        public static bool AnyHeld(int button)
        {
            Pump();
            foreach (var p in List) if (p.Handle != IntPtr.Zero && !p.Far && Sdl3.SDL_GetGamepadButton(p.Handle, button)) return true;
            return false;
        }

        /// <summary>
        /// Waits for the game to end; player 1 opens the in-game menu: the button the player chose (Home, or L3+R3 held), and also
        /// the touchpad (or, with spec.TriggerSelectTap, a lone Select press) or Share. Select+R1 / L1 / R2 = save / load / fast-forward keys as before.
        /// Select+Start held a second closes the game (CloseCombo; a quick press stays the game's). holdMs: no longer used (kept for the callers).
        /// </summary>
        /// Returns 0 = game exited, 1 = closed by the player, 2 = restart keeping the spot (cheats), 3 = restart (cheats).
        public static int WatchWithMenu(Process proc, int holdMs, MenuSpec spec, int saveKey, int loadKey, int ffKey)
        {
            Device.Begin(spec);   // a handheld or laptop: its battery, saving before it runs out or sleeps, battery saver (Settings > Playing)
            MenuKey.Start();      // Ctrl+Shift+M on the keyboard opens the menu too (with or without a controller)
            try { return Watch(proc, holdMs, spec, saveKey, loadKey, ffKey); }
            finally { MenuKey.Stop(); FastLetGo(); Device.End(); }
        }
        static int Watch(Process proc, int holdMs, MenuSpec spec, int saveKey, int loadKey, int ffKey)
        {
            var selSw = new Stopwatch();
            var touchPrev = new bool[List.Count]; var selPrev = new bool[List.Count]; var selDirty = new bool[List.Count];
            var r1Prev = new bool[List.Count]; var l1Prev = new bool[List.Count]; var r2Prev = new bool[List.Count];
            var ffHeld = new bool[List.Count]; var miscPrev = new bool[List.Count];
            var sticksSw = new Stopwatch[List.Count]; for (int k = 0; k < sticksSw.Length; k++) sticksSw[k] = new Stopwatch(); var sticksDone = new bool[List.Count];
            var homePrev = new bool[List.Count];
            var closeSw = new Stopwatch[List.Count]; for (int k = 0; k < closeSw.Length; k++) closeSw[k] = new Stopwatch(); var ssWait = new bool[List.Count];
            var padCheck = Stopwatch.StartNew(); int most = List.Count; uint[] lastSeen = ListIds();
            int warned = 0; bool grace = false;
            while (!proc.HasExited)
            {
                // play time (a child's account): a notice 10 and 2 minutes before, then the game closes
                // (its spot kept by the emulator; one without that first gives 3 minutes to save in the game)
                if (spec.Deadline > 0)
                {
                    double left = (new DateTime(spec.Deadline) - DateTime.Now).TotalMinutes;
                    if (left <= 10 && left > 2 && warned < 1) { warned = 1; var t = InGameMenu.Minutes((int)Math.Ceiling(left)).Split('|'); Notice.Show(t[0] + " of play time left", "باقي " + t[1] + " من وقت اللعب", 6000); InGameMenu.Log("play time: " + (int)Math.Ceiling(left) + " min left"); }
                    if (left <= 2 && left > 0 && warned < 2 && !grace)
                    {
                        warned = 2;
                        if (spec.TimeKeepsSpot) Notice.Show("2 minutes of play time left: the game keeps your spot", "باقي دقيقتين من وقت اللعب، واللعبة بتحفظ مكانك", 8000);
                        else Notice.Show("2 minutes of play time left: save your game", "باقي دقيقتين من وقت اللعب: احفظ لعبتك", 8000);
                    }
                    if (left <= 0)
                    {
                        if (!spec.TimeKeepsSpot && !grace)
                        {
                            grace = true; spec.Deadline = DateTime.Now.AddMinutes(3).Ticks;
                            Notice.Show("Play time is over: save now, the game closes in 3 minutes", "خلص وقت اللعب: احفظ الحين، اللعبة تنقفل بعد 3 دقايق", 12000);
                            InGameMenu.Log("play time over: 3 minutes to save");
                        }
                        else
                        {
                            InGameMenu.Log("play time over: closing the game");
                            Notice.Show("Play time is over", "خلص وقت اللعب", 6000); Thread.Sleep(3000);
                            Close(proc); return InGameMenu.TimeUp;
                        }
                    }
                }
                // a controller was connected, lost, or went and came back (same pads twice in a row): open the pads again.
                // A pad that comes back gets a new SDL id, so the ids are compared, not the count: Steam taking the pad
                // (the PS button), a pad that slept or a wireless drop leave the count the same, and the old handle reads nothing.
                if (padCheck.ElapsedMilliseconds > 1500)
                {
                    padCheck.Restart(); uint[] now = ConnectedIds();
                    if (!SameIds(now, ListIds()) && SameIds(now, lastSeen) && now.Length > 0)
                    {
                        for (int i = 0; i < ffHeld.Length; i++) if (ffHeld[i]) FastSwitch(spec, ffKey);
                        Reopen(); int c = List.Count; now = ListIds();
                        touchPrev = new bool[c]; selPrev = new bool[c]; selDirty = new bool[c]; r1Prev = new bool[c]; l1Prev = new bool[c]; r2Prev = new bool[c]; ffHeld = new bool[c]; miscPrev = new bool[c];
                        sticksSw = new Stopwatch[c]; for (int k = 0; k < c; k++) sticksSw[k] = new Stopwatch(); sticksDone = new bool[c]; homePrev = new bool[c];
                        closeSw = new Stopwatch[c]; for (int k = 0; k < c; k++) closeSw[k] = new Stopwatch(); ssWait = new bool[c];
                        // buttons already down now (the touchpad still held) do not count as a press
                        for (int i = 0; i < c; i++) if (List[i].Handle != IntPtr.Zero) { touchPrev[i] = Sdl3.SDL_GetGamepadButton(List[i].Handle, Touchpad); miscPrev[i] = Sdl3.SDL_GetGamepadButton(List[i].Handle, Misc1); }
                        InGameMenu.Log("controllers now: " + c + " (" + Describe() + ")");
                        // one more than ever in this game (a pad that slept and came back does not ask again)
                        if (c > most)
                        {
                            most = c;
                            int np = spec.Net != "" ? InGameMenu.Stay : InGameMenu.AskPlayers(proc, spec, Poll);   // (with a friend, each on their own PC: one player here, and the game cannot start again)
                            InGameMenu.Log("new controller: " + np);
                            if (np != InGameMenu.Stay) { Close(proc); return np; }
                        }
                    }
                    lastSeen = now;
                }
                Pump(); CheckBatteries(); IdlePads.Tick(); Device.Check(spec, saveKey);
                bool open = false;
                for (int i = 0; i < List.Count; i++)
                {
                    var p = List[i];
                    if (p.Handle == IntPtr.Zero) continue;
                    bool lead = IsLeader(p);   // only player 1: menu, Select combos
                    bool sel = lead && Sdl3.SDL_GetGamepadButton(p.Handle, Back);
                    string mode = OwnMode(p);
                    // the Home button (the player's choice): the menu
                    bool home = MenuButton == "home" && p.HasGuide && Sdl3.SDL_GetGamepadButton(p.Handle, Guide);
                    if (lead && home && !homePrev[i]) open = true;
                    homePrev[i] = home;
                    // L3+R3 held a moment (the player's choice, or a pad with no Home button): the menu (once per hold: let go of them to open it again)
                    bool sticks = lead && SticksOpen(p) && Sdl3.SDL_GetGamepadButton(p.Handle, LeftStick) && Sdl3.SDL_GetGamepadButton(p.Handle, RightStick);
                    if (!sticks) { sticksSw[i].Reset(); sticksDone[i] = false; }
                    else if (!sticksSw[i].IsRunning) sticksSw[i].Restart();
                    else if (!sticksDone[i] && sticksSw[i].ElapsedMilliseconds >= SticksHoldMs) { sticksDone[i] = true; open = true; }
                    bool t = Sdl3.SDL_GetGamepadButton(p.Handle, Touchpad);
                    if (lead && mode == "touch" && !spec.TriggerSelectTap && t && !touchPrev[i] && !OnlyChosen(p)) open = true;
                    touchPrev[i] = t;
                    // Xbox Series: Share opens the menu
                    bool ms = Sdl3.SDL_GetGamepadButton(p.Handle, Misc1);
                    if (lead && mode == "share" && ms && !miscPrev[i] && !OnlyChosen(p)) open = true;
                    miscPrev[i] = ms;
                    // Select+Start held a second: the game closes (a quick press of both stays the game's: many reset with it).
                    // Picked for the menu (startselect): pressed together and let go before that, the menu (at the press when closing is off)
                    bool both = sel && Sdl3.SDL_GetGamepadButton(p.Handle, Start), ssMenu = MenuButton == "startselect";
                    if (ssWait[i]) { if (!both) ssWait[i] = false; }   // (still down from the menu: let go first)
                    else if (!both) { if (ssMenu && CloseCombo && closeSw[i].IsRunning && closeSw[i].ElapsedMilliseconds < CloseHoldMs) open = true; closeSw[i].Reset(); }
                    else if (!closeSw[i].IsRunning) { closeSw[i].Restart(); if (ssMenu && !CloseCombo) open = true; }
                    else if (CloseCombo && closeSw[i].ElapsedMilliseconds >= CloseHoldMs) { InGameMenu.Log("Select+Start held: closing the game"); Close(proc); return InGameMenu.CloseGame; }
                    bool r1 = Sdl3.SDL_GetGamepadButton(p.Handle, RightShoulder);
                    bool l1 = Sdl3.SDL_GetGamepadButton(p.Handle, LeftShoulder);
                    bool r2 = Sdl3.SDL_GetGamepadAxis(p.Handle, AxisRightTrigger) > 20000;
                    if (sel && r1 && !r1Prev[i] && saveKey > 0) { SlotPics.Snap(spec, InGameMenu.SlotAt); TapKey(saveKey); }   // (the screen as it was: the slot's picture in the menu)
                    if (sel && l1 && !l1Prev[i] && loadKey > 0) TapKey(loadKey);
                    // fast forward only while Select+R2 is held: toggle on at the press, toggle back off at the release
                    if (sel && r2 && !r2Prev[i] && !ffHeld[i] && (ffKey > 0 || spec.FastForward != "")) { FastSwitch(spec, ffKey); ffHeld[i] = true; }
                    if (ffHeld[i] && !r2) { FastSwitch(spec, ffKey); ffHeld[i] = false; }
                    // lone Select tap: pressed and released quickly with no other button in between
                    if (sel && !selPrev[i]) { selDirty[i] = false; selSw.Restart(); }
                    if (sel) for (int b = 0; b < ButtonCount; b++) if (b != Back && Sdl3.SDL_GetGamepadButton(p.Handle, b)) selDirty[i] = true;
                    if (sel && (r2 || Sdl3.SDL_GetGamepadAxis(p.Handle, 4) > 20000)) selDirty[i] = true;
                    // (only pads with a touchpad: on the others Select stays the game's own "-" button)
                    if (!sel && selPrev[i] && !selDirty[i] && spec.TriggerSelectTap && p.HasTouchpad && !OnlyChosen(p) && selSw.ElapsedMilliseconds < 600) open = true;
                    selPrev[i] = sel;
                    r1Prev[i] = r1; l1Prev[i] = l1; r2Prev[i] = r2;
                }
                if (MenuKey.Pressed) { MenuKey.Pressed = false; open = true; InGameMenu.Log("menu: Ctrl+Shift+M on the keyboard"); }
                if (open)
                {
                    if (prev != null) for (int i = 0; i < prev.Length; i++) for (int b = 0; b < ButtonCount; b++) prev[i][b] = true;   // ignore buttons already down
                    InGameMenu.Log("menu opened");
                    int r = InGameMenu.Show(proc, spec, Poll, () => AnyHeld(South));
                    InGameMenu.Log("menu closed: " + r); MenuKey.Pressed = false;   // (pressed again while it was open: not a new open)
                    if (r != InGameMenu.Stay) { Close(proc); return r; }
                    // the Select (or touchpad) that closed the menu is still down: its release must not open it again
                    for (int i = 0; i < selPrev.Length; i++) { selPrev[i] = true; selDirty[i] = true; touchPrev[i] = true; miscPrev[i] = true; sticksDone[i] = true; homePrev[i] = true; ssWait[i] = true; closeSw[i].Reset(); }
                    continue;
                }
                Thread.Sleep(40);
            }
            return 0;
        }

        /// <summary>
        /// The keyboard's shortcut for the in-game menu: Ctrl+Shift+M (M for menu). No emulator here uses it: RetroArch (F1 menu, F2/F4 states,
        /// M = next shader, modifiers ignored), PCSX2 / DuckStation (Esc, Space, F-keys, Tab, Ctrl+Alt+letters), Dolphin (F-keys, Shift+F-keys,
        /// Alt+Enter), PPSSPP (F-keys, Esc), Cemu (Alt+Enter, Esc), RPCS3 (Ctrl+E/P/R/S, F10-F12, Alt+Enter) have nothing on Ctrl+Shift+M, and
        /// the F-keys are all taken (DuckStation's fast forward is F12 here). A low-level keyboard hook sees it whichever window is in front and
        /// swallows the M, so RetroArch's "next shader" (it ignores Ctrl and Shift) never sees it. Keys we press ourselves (injected) pass.
        /// </summary>
        public static class MenuKey
        {
            public static volatile bool Pressed;
            delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
            [StructLayout(LayoutKind.Sequential)] struct KbInfo { public uint Vk, Scan, Flags, Time; public IntPtr Extra; }
            [StructLayout(LayoutKind.Sequential)] struct Msg { public IntPtr Hwnd; public uint Message; public IntPtr W, L; public uint Time; public int X, Y; }
            [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc fn, IntPtr mod, uint thread);
            [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
            [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
            [DllImport("user32.dll")] static extern int GetMessage(out Msg m, IntPtr h, uint min, uint max);
            [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
            [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
            [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
            const int VkM = 0x4D, VkShift = 0x10, VkCtrl = 0x11;
            static HookProc keep; static IntPtr hook; static Thread thread; static uint threadId;
            public static void Start()
            {
                if (thread != null) return;
                Pressed = false;
                thread = new Thread(() =>
                {
                    threadId = GetCurrentThreadId(); keep = OnKey;
                    hook = SetWindowsHookEx(13 /* WH_KEYBOARD_LL */, keep, GetModuleHandle(null), 0);
                    if (hook == IntPtr.Zero) { InGameMenu.Log("keyboard shortcut: no hook (" + Marshal.GetLastWin32Error() + ")"); return; }
                    Msg m; while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { }
                    UnhookWindowsHookEx(hook); hook = IntPtr.Zero;
                });
                thread.IsBackground = true; thread.Start();
            }
            public static void Stop()
            {
                if (thread == null) return;
                if (threadId != 0) PostThreadMessage(threadId, 0x0012 /* WM_QUIT */, IntPtr.Zero, IntPtr.Zero);
                thread = null; threadId = 0;
            }
            static IntPtr OnKey(int code, IntPtr w, IntPtr l)
            {
                try
                {
                    if (code >= 0)
                    {
                        var k = (KbInfo)Marshal.PtrToStructure(l, typeof(KbInfo));
                        if (k.Vk == VkM && (k.Flags & 0x10) == 0 && (GetAsyncKeyState(VkCtrl) & 0x8000) != 0 && (GetAsyncKeyState(VkShift) & 0x8000) != 0)
                        {
                            int msg = w.ToInt32();
                            if (msg == 0x0100 || msg == 0x0104) Pressed = true;   // WM_KEYDOWN / WM_SYSKEYDOWN (its release is swallowed too)
                            return (IntPtr)1;
                        }
                    }
                }
                catch { }
                return CallNextHookEx(hook, code, w, l);
            }
        }

        static void Close(Process proc)
        {
            try { proc.Refresh(); proc.CloseMainWindow(); } catch { }
            if (proc.WaitForExit(4000)) return;
            // its window is gone: it is on its way out and still writes (xemu: the console's whole disk, and a cut there broke one). One that is stuck keeps its window
            bool going = false; try { proc.Refresh(); going = proc.MainWindowHandle == IntPtr.Zero || proc.ProcessName == "xemu"; } catch { }
            if (going && proc.WaitForExit(16000)) return;
            InGameMenu.Log("it did not close by itself: stopped");
            try
            {
                var k = Process.Start(new ProcessStartInfo("taskkill", "/T /F /PID " + proc.Id) { CreateNoWindow = true, UseShellExecute = false });
                if (k != null) k.WaitForExit(5000);
            }
            catch { }
        }

        public static void Shutdown()
        {
            foreach (var p in List) if (p.Handle != IntPtr.Zero) Sdl3.SDL_CloseGamepad(p.Handle);
            List.Clear();
            Sdl3.SDL_Quit();
        }

        /// <summary>How many controllers are connected right now (to notice a pad plugged in later).</summary>
        public static int CountConnected() { return ConnectedIds().Length; }

        /// the SDL ids of the controllers connected now, sorted. A pad that went and came back has a new id.
        public static uint[] ConnectedIds()
        {
            Pump(); int n; IntPtr a = Sdl3.SDL_GetGamepads(out n);
            var r = new uint[Math.Max(n, 0)];
            for (int i = 0; i < r.Length; i++) r[i] = (uint)Marshal.ReadInt32(a, i * 4);
            if (a != IntPtr.Zero) Sdl3.SDL_free(a);
            Array.Sort(r); return r;
        }
        /// the SDL ids of the pads we have open, sorted
        static uint[] ListIds()
        {
            var r = new uint[List.Count]; for (int i = 0; i < r.Length; i++) r[i] = List[i].Id;
            Array.Sort(r); return r;
        }
        static bool SameIds(uint[] a, uint[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
        /// the open pads for the log: "Nacon Revolution 5 Pro touch #1; Xbox Controller combo #2" (#n = player, # = not playing)
        public static string Describe()
        {
            var s = new List<string>(); int n = 0;
            foreach (var p in List) { n++; s.Add(p.Name + " " + MenuMode(p) + " #" + (PlayerNo(p, n) > 0 ? PlayerNo(p, n).ToString() : "") + (Leader != 0 && p.Id == Leader ? " lead" : "") + (p.Far ? " friend" : "")); }
            return string.Join("; ", s.ToArray());
        }

        // the players' pads by GUID, to find them again after the pads were opened again (their SDL ids change)
        static uint[] orderFor; static string[] orderGuids, orderPaths;
        /// opens the pads again (one came, went or came back) and finds the players' pads by GUID: player 1 keeps the menu,
        /// the batteries keep P1, P2... Every id is new after Init, so a player's pad is the same GUID in the same place (Path) first, then the
        /// same GUID among the pads no player has. A player whose pad is away keeps the place until it is back.
        public static void Reopen()
        {
            if (Order != null && Order.Length > 0 && orderFor != Order)
            {
                orderFor = Order; orderGuids = new string[Order.Length]; orderPaths = new string[Order.Length];
                for (int k = 0; k < Order.Length; k++) foreach (var p in List) if (p.Id == Order[k]) { orderGuids[k] = p.Guid; orderPaths[k] = p.Path; }
            }
            int lead = Order == null ? -1 : Array.IndexOf(Order, Leader);
            Shutdown(); Init(initDir);
            if (Order != null && orderFor == Order && orderGuids != null)
            {
                var used = new HashSet<uint>();
                var found = new bool[Order.Length];
                for (int pass = 0; pass < 2; pass++)
                    for (int k = 0; k < Order.Length; k++)
                    {
                        if (found[k] || orderGuids[k] == null || (pass == 0 && string.IsNullOrEmpty(orderPaths[k]))) continue;
                        foreach (var p in List)
                            if (p.Guid == orderGuids[k] && !used.Contains(p.Id) && (pass == 1 || p.Path == orderPaths[k])) { Order[k] = p.Id; orderPaths[k] = p.Path; used.Add(p.Id); found[k] = true; break; }
                    }
            }
            if (lead >= 0) Leader = Order[lead];
            else if (Leader != 0 && leaderGuid != null) foreach (var p in List) if (p.Guid == leaderGuid) { Leader = p.Id; break; }
        }
    }

    /// <summary>
    /// A Bluetooth controller nobody used for a while turns off by itself (its battery): Tools\pad-idle.txt (minutes, 0 = never, no file = 10),
    /// with a notice half a minute before. The same rules as linux/OasisPlay/IdlePads.cs (the games window and Linux), which says why.
    /// </summary>
    public static class IdlePads
    {
        const int WarnSecs = 30;
        class Seen { public DateTime Used, Last, Off = DateTime.MinValue; public uint Id; public bool Warned, Leave; public int Back; public bool[] Btn = new bool[26]; public int[] Ax = new int[6]; public bool Finger; public float X, Y; }
        static Dictionary<string, Seen> seen = new Dictionary<string, Seen>();     // by address: a pad opened again has a new SDL id
        static Dictionary<uint, string> addrOf = new Dictionary<uint, string>();   // SDL id -> address, "" = not a pad we can turn off
        static DateTime tickAt; static double limit = -1; static string noteFor = "";
        static int test;   // OASIS_IDLE_TEST=<seconds>: that long, every pad counts as Bluetooth, nothing is turned off (the log says so)

        static double Limit()
        {
            if (limit >= 0) return limit;   // (Settings are not open while a game runs)
            int m = 10; int.TryParse(Environment.GetEnvironmentVariable("OASIS_IDLE_TEST"), out test);
            try { int v; var f = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Pads.Dir.TrimEnd('\\')), "pad-idle.txt"); if (System.IO.File.Exists(f) && int.TryParse(System.IO.File.ReadAllText(f).Trim(), out v) && v >= 0) m = v; } catch { }
            return limit = test > 0 ? test : m * 60;
        }
        public static void Tick()
        {
            var now = DateTime.UtcNow; bool slept = (now - tickAt).TotalSeconds > 5; tickAt = now;   // (nobody read the pads for a while: the PC slept)
            double lim = Limit(); if (lim <= 0) return;
            double warn = Math.Min(WarnSecs, lim / 2); int n = 0;
            foreach (var p in Pads.List)
            {
                n++; if (p.Handle == IntPtr.Zero) continue;
                string a; if (!addrOf.TryGetValue(p.Id, out a)) { try { a = (test > 0 ? "test" + p.Id : Address(p.Path)) ?? ""; } catch (Exception x) { a = ""; InGameMenu.Log("idle pad: " + x.Message); } addrOf[p.Id] = a; InGameMenu.Log("idle pad: " + p.Name + ": " + (a != "" ? "Bluetooth, turns off when not used" : "not over Bluetooth, left on")); }
                if (a == "") continue;
                Seen s; bool isNew = !seen.TryGetValue(a, out s); if (isNew) seen[a] = s = new Seen { Used = now, Id = p.Id };
                if (s.Id != p.Id)
                {
                    s.Id = p.Id;
                    // (every pad gets a new id when they are opened again: only one that was away came back)
                    if (s.Off != DateTime.MinValue && (now - s.Off).TotalSeconds < 8 && ++s.Back >= 2) { s.Leave = true; InGameMenu.Log("idle pad: " + p.Name + " connects again by itself: left on"); }
                }
                bool used = Moved(p, s) || isNew || slept || (now - s.Last).TotalSeconds > 3;   // (away for a while: turned on again)
                s.Last = now;
                if (used) { s.Used = now; if (s.Warned) { s.Warned = false; if (noteFor == a) Unnote(); InGameMenu.Log("idle pad: " + p.Name + " used, stays on"); } continue; }
                if (s.Leave) continue;
                double idle = (now - s.Used).TotalSeconds; if (idle < lim - warn) continue;
                if (!s.Warned)
                {
                    int pct, st = Sdl3.SDL_GetGamepadPowerInfo(p.Handle, out pct); if (test == 0 && st >= 2) { s.Used = now; continue; }   // (on its charger)
                    s.Warned = true; int no = Pads.PlayerNo(p, n); InGameMenu.Log("idle pad: " + p.Name + " (P" + no + ") not used for " + (int)idle + " s: notice");
                    string en, ar; Words(no, Pads.List.Count, (int)warn, out en, out ar); Unnote(); noteFor = a; Notice.ShowIdle(en, ar, 10000);
                }
                else if (idle >= lim)
                {
                    s.Used = s.Off = now; s.Warned = false; if (noteFor == a) Unnote(); string name = p.Name, addr = a; var me = s; InGameMenu.Log("idle pad: turning off " + name);
                    if (test == 0) ThreadPool.QueueUserWorkItem(o => { bool ok = false; try { ok = Disconnect(addr); } catch (Exception x) { InGameMenu.Log("idle pad: " + x.Message); } InGameMenu.Log("idle pad: " + name + ": " + (ok ? "off" : "could not be turned off, left on")); if (!ok) me.Leave = true; });
                }
            }
        }
        static void Unnote() { noteFor = ""; Notice.DropIdle(); }
        static void Words(int no, int pads, int secs, out string en, out string ar)
        {
            if (pads < 2) { en = "The controller turns off in " + secs + " seconds. Press any button to keep it on"; ar = "يد التحكم بتنطفي بعد " + secs + " ثانية. اضغط أي زر وتبقى شغّالة"; }
            else if (no > 0) { en = "Controller " + no + " turns off in " + secs + " seconds. Press any button on it"; ar = "يد التحكم " + no + " بتنطفي بعد " + secs + " ثانية. اضغط أي زر فيها وتبقى شغّالة"; }
            else { en = "The controller nobody plays with turns off in " + secs + " seconds"; ar = "يد التحكم اللي ما أحد يلعب فيها بتنطفي بعد " + secs + " ثانية"; }
        }
        /// what changes counts, not what is held: a stick resting off its middle or a stuck button is not somebody playing
        static bool Moved(PadInfo p, Seen s)
        {
            bool m = false;
            for (int b = 0; b < s.Btn.Length; b++) { bool d = Sdl3.SDL_GetGamepadButton(p.Handle, b); if (d != s.Btn[b]) { s.Btn[b] = d; m = true; } }
            for (int x = 0; x < s.Ax.Length; x++) { int v = Sdl3.SDL_GetGamepadAxis(p.Handle, x); if (Math.Abs(v - s.Ax[x]) > 6000) { s.Ax[x] = v; m = true; } }
            bool f; float fx, fy, fp;
            if (p.HasTouchpad && Sdl3.SDL_GetGamepadTouchpadFinger(p.Handle, 0, 0, out f, out fx, out fy, out fp) && (f != s.Finger || f && Math.Abs(fx - s.X) + Math.Abs(fy - s.Y) > 0.05f)) { s.Finger = f; s.X = fx; s.Y = fy; m = true; }
            return m;
        }
        /// \\?\HID#{00001124-...}_VID&...#b&1f...&0000#{...}: the device above it is BTHENUM\{00001124-...}_VID&...\a&...&0&<address>_C00000000
        static string Address(string path)
        {
            if (path == null || path.IndexOf("{00001124-", StringComparison.OrdinalIgnoreCase) < 0) return null;
            var parts = path.Replace(@"\\?\", "").Split('#'); if (parts.Length < 3) return null;
            uint dev, up; if (CM_Locate_DevNodeW(out dev, parts[0] + "\\" + parts[1] + "\\" + parts[2], 0) != 0 || CM_Get_Parent(out up, dev, 0) != 0) return null;
            var sb = new StringBuilder(400); if (CM_Get_Device_IDW(up, sb, 400, 0) != 0) return null;
            var m = System.Text.RegularExpressions.Regex.Match(sb.ToString(), "&([0-9A-Fa-f]{12})_C"); return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
        }
        static bool Disconnect(string a)
        {
            bool ok = false; int size = 4; IntPtr radio; IntPtr find = BluetoothFindFirstRadio(ref size, out radio); if (find == IntPtr.Zero) return false;
            do { long addr = Convert.ToInt64(a, 16); int got; ok |= DeviceIoControl(radio, 0x41000C /* IOCTL_BTH_DISCONNECT_DEVICE */, ref addr, 8, IntPtr.Zero, 0, out got, IntPtr.Zero); CloseHandle(radio); }
            while (!ok && BluetoothFindNextRadio(find, out radio));
            BluetoothFindRadioClose(find); return ok;
        }
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint dev, string id, int flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Parent(out uint parent, uint dev, int flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_IDW(uint dev, StringBuilder buffer, int length, int flags);
        [DllImport("bthprops.cpl")] static extern IntPtr BluetoothFindFirstRadio(ref int size, out IntPtr radio);   // (the parameter is one int: its own size)
        [DllImport("bthprops.cpl")] static extern bool BluetoothFindNextRadio(IntPtr find, out IntPtr radio);
        [DllImport("bthprops.cpl")] static extern bool BluetoothFindRadioClose(IntPtr find);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(IntPtr h, uint code, ref long input, int inSize, IntPtr output, int outSize, out int got, IntPtr overlapped);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    }

    /// <summary>
    /// A handheld or laptop while a game runs (Settings > Playing > Handheld device; Launch.ps1 fills the spec from Tools\handheld.json):
    /// its battery in the game menu, a notice at 15% and 10%, the game's spot saved at 5% and before the device sleeps
    /// (the screen goes off: the power button, the lid), and Windows' "best power efficiency" while it plays on battery.
    /// Test without a battery: OASIS_FAKE_BATTERY=<percent>[,charging].
    /// </summary>
    public static class Device
    {
        static MenuSpec spec; static Stopwatch check = new Stopwatch(); static int warned = 100; static bool savedLow;
        static bool overlaySet; static Guid overlayBefore;
        public static volatile bool SleepSoon;   // the screen went off or Windows is suspending (PowerWindow)
        static bool sleepDone;
        static PowerWindow win;

        /// the device's battery now: percent (0-100) and on the charger; null when there is none (a desktop PC) or the game has no device
        public static Pads.BattInfo Battery()
        {
            if (spec == null || !spec.Device) return null;
            int pct; bool ac;
            if (!Read(out pct, out ac)) return null;
            return new Pads.BattInfo { Kind = "device", Player = 0, Pct = pct, State = ac ? (pct >= 100 ? 4 : 3) : 1 };
        }
        static bool Read(out int pct, out bool ac)
        {
            pct = -1; ac = true;
            string fake = Environment.GetEnvironmentVariable("OASIS_FAKE_BATTERY");
            if (!string.IsNullOrEmpty(fake)) { var f = fake.Split(','); int.TryParse(f[0], out pct); ac = f.Length > 1 && f[1] == "charging"; return pct >= 0; }
            try
            {
                var ps = System.Windows.Forms.SystemInformation.PowerStatus;
                if ((ps.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) != 0) return false;
                if (ps.BatteryLifePercent < 0 || ps.BatteryLifePercent > 1) return false;
                pct = (int)Math.Round(ps.BatteryLifePercent * 100); ac = ps.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Offline; return true;
            }
            catch { return false; }
        }

        public static void Begin(MenuSpec s)
        {
            spec = s; warned = 100; savedLow = false; SleepSoon = false; sleepDone = false; check.Restart();
            if (s == null || !s.Device) return;
            int pct; bool ac;
            if (s.SaveOnSleep) try { if (win == null) win = PowerWindow.Start(); } catch (Exception e) { InGameMenu.Log("device: no sleep watch: " + e.Message); }
            if (s.BatterySaver && Read(out pct, out ac) && !ac) Saver(true);
            if (Read(out pct, out ac)) InGameMenu.Log("device: battery " + pct + "%" + (ac ? " (charger)" : "") + (s.SaveOnLow ? ", save at 5%" : "") + (s.SaveOnSleep ? ", save before sleep" : "") + (s.BatterySaver ? ", battery saver" : ""));
        }
        public static void End() { Saver(false); spec = null; }

        /// in the game's loop (every 40 ms): the sleep flag at once, the battery every 20 seconds
        public static void Check(MenuSpec s, int saveKey)
        {
            if (s == null || !s.Device) return;
            if (SleepSoon && !sleepDone)
            {
                sleepDone = true;
                if (!s.SaveOnSleep) { }
                else if (SaveNow(s, saveKey)) { InGameMenu.Log("device: going to sleep: spot saved"); Notice.Show("Saved your spot before the device slept", "انحفظ مكانك قبل ما ينام الجهاز", 6000); }
                else InGameMenu.Log("device: going to sleep: no save state in this emulator");
            }
            if (!SleepSoon) sleepDone = false;
            if (check.ElapsedMilliseconds < 20000) return; check.Restart();
            int pct; bool ac; if (!Read(out pct, out ac)) return;
            if (s.BatterySaver) Saver(!ac);   // the charger plugged in or pulled out while playing
            if (ac) { warned = 100; savedLow = false; return; }
            if (pct <= 5 && !savedLow && s.SaveOnLow)
            {
                savedLow = true; warned = 5;
                bool ok = SaveNow(s, saveKey); InGameMenu.Log("device: battery " + pct + "%: " + (ok ? "spot saved" : "no save state in this emulator"));
                if (ok) Notice.Show("Battery " + pct + "%: your spot is saved. Plug in the charger", "البطارية " + pct + "٪: انحفظ مكانك. اشبك الشاحن", 10000, Battery());
                else Notice.Show("Battery " + pct + "%: save your game and plug in the charger", "البطارية " + pct + "٪: احفظ لعبتك واشبك الشاحن", 10000, Battery());
                return;
            }
            int level = pct <= 10 ? 10 : pct <= 15 ? 15 : 100;
            if (level < warned) { warned = level; InGameMenu.Log("device: battery low " + pct + "%"); Notice.Show("Device battery: " + pct + "%", "بطارية الجهاز: " + pct + "٪، اشبك الشاحن", 6000, Battery()); }
        }
        /// the save state key, as Select+R1 does (the current slot); false when this emulator has none
        static bool SaveNow(MenuSpec s, int saveKey)
        {
            if (saveKey > 0) { SlotPics.Snap(s, InGameMenu.SlotAt); Pads.TapVk(saveKey); return true; }
            if (!string.IsNullOrEmpty(s.Save)) { SlotPics.Snap(s, InGameMenu.SlotAt); Keys2.Tap(s.Save); return true; }
            return false;
        }

        // Windows' power mode (Settings > System > Power): "Best power efficiency" while a game plays on battery, back to what it was after
        [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid g);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveOverlayScheme(Guid g);
        static readonly Guid BestEfficiency = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");
        static void Saver(bool on)
        {
            try
            {
                if (on && !overlaySet)
                {
                    Guid g; if (PowerGetEffectiveOverlayScheme(out g) != 0) g = Guid.Empty;
                    if (g == BestEfficiency) return;   // already
                    if (PowerSetActiveOverlayScheme(BestEfficiency) == 0) { overlaySet = true; overlayBefore = g; InGameMenu.Log("device: battery saver on"); }
                }
                else if (!on && overlaySet) { PowerSetActiveOverlayScheme(overlayBefore); overlaySet = false; InGameMenu.Log("device: battery saver off"); }
            }
            catch (Exception e) { InGameMenu.Log("device: battery saver: " + e.Message); }
        }
    }

    /// a hidden window on its own thread: Windows tells it when the screen goes off (the power button, the lid) or the PC suspends
    class PowerWindow : System.Windows.Forms.NativeWindow
    {
        [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid g, int flags);
        static Guid DisplayState = new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47");   // GUID_CONSOLE_DISPLAY_STATE: 0 off, 1 on, 2 dimmed
        public static PowerWindow Start()
        {
            PowerWindow w = null; var ready = new ManualResetEvent(false);
            var t = new Thread(() =>
            {
                try { w = new PowerWindow(); w.CreateHandle(new System.Windows.Forms.CreateParams()); RegisterPowerSettingNotification(w.Handle, ref DisplayState, 0); }
                catch (Exception e) { InGameMenu.Log("device: power window: " + e.Message); }
                ready.Set(); System.Windows.Forms.Application.Run();
            });
            t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start(); ready.WaitOne(3000);
            return w;
        }
        protected override void WndProc(ref System.Windows.Forms.Message m)
        {
            if (m.Msg == 0x0218)   // WM_POWERBROADCAST
            {
                int ev = m.WParam.ToInt32();
                if (ev == 0x0004) Device.SleepSoon = true;   // PBT_APMSUSPEND
                else if (ev == 0x0012 || ev == 0x0007) Device.SleepSoon = false;   // resumed
                else if (ev == 0x8013 && m.LParam != IntPtr.Zero)   // PBT_POWERSETTINGCHANGE: { GUID, DWORD length, data }
                {
                    var g = (Guid)Marshal.PtrToStructure(m.LParam, typeof(Guid));
                    if (g == DisplayState) { int v = Marshal.ReadInt32(m.LParam, 20); Device.SleepSoon = v == 0; }
                }
            }
            base.WndProc(ref m);
        }
    }
}
