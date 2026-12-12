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
        public int TouchpadButton = -1;  // raw joystick button of the touchpad (from the SDL mapping, e.g. "touchpad:b11"), -1 if none
        public bool HasShare;            // a Share / Capture button that reaches us (SDL Misc1): it opens our menu when there is no touchpad
        public bool HasStickClicks;      // both sticks click (L3 / R3): holding the two together opens our menu on any pad
        public bool HasGuide;            // a Home button (Xbox logo, PS button, Home): opens our menu when the player chose it (Pads.MenuButton)
        public bool BuiltIn;             // a handheld's own controller with no Home button on it (Pads.NoHomeHandheld): both sticks clicked in open our menu
        public string Guid2;      // SDL2 GUID of the same pad (Cemu 2.x is built on SDL2; its bus byte can differ from SDL3)
        public IntPtr Handle;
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

            prev = new bool[List.Count][];
            for (int i = 0; i < List.Count; i++) prev[i] = new bool[ButtonCount];
            Poll(); // prime: buttons already held now do not count as a new press
            return null;
        }

        static void Pump() { Sdl3.SDL_PumpEvents(); Sdl3.SDL_UpdateGamepads(); }

        /// <summary>Returns pad*100+button for the first new button press, or -1.</summary>
        public static int Poll()
        {
            Pump();
            int hit = -1;
            for (int i = 0; i < List.Count; i++)
            {
                if (List[i].Handle == IntPtr.Zero) continue;
                for (int b = 0; b < ButtonCount; b++)
                {
                    bool d = Sdl3.SDL_GetGamepadButton(List[i].Handle, b);
                    if (d && !prev[i][b] && hit < 0) hit = i * 100 + b;
                    prev[i][b] = d;
                }
            }
            return hit;
        }

        public const int Touchpad = 20, Misc1 = 15;   // Misc1: the Share button of Xbox Series pads (on other pads it is another extra button: PS5 mic, Switch capture)
        /// which button pictures our screens show for this pad: ps4 / ps5 / xbox (Xbox and any other pad)
        public static string PromptSet(PadInfo p) { if (p == null) return "ps5"; string k = PadKind(p); return k == "ps4" || k == "ps5" ? k : "xbox"; }
        /// how this pad opens our menu: touch (a touchpad: PlayStation, Nacon...), share (a Share / Capture button, any maker: Xbox Series, GameSir, PowerA...),
        /// sticks (any other pad: both sticks clicked in and held), none (no touchpad, no Share and sticks that do not click: older than PS2-era pads,
        /// not supported: it plays, but cannot open our menu). Holding L3+R3 opens the menu on every pad whose sticks click, whatever its main way.
        public static string MenuMode(PadInfo p)
        {
            if (MenuButton == "startselect") return "startselect";   // (the player's pick in the controller check: any pad)
            if (MenuButton == "armoury" || MenuButton == "command") { AllyButton.Start(); if (AllyButton.Present) return MenuButton; }   // (a ROG Ally's own button)
            if (p != null && p.BuiltIn) return "sticks"; if (p != null && MenuButton == "home" && p.HasGuide) return "home"; return OwnMode(p);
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
        /// sticks (L3+R3 held), startselect (Select+Start pressed together and let go: held a second they close the game), armoury / command
        /// (a ROG Ally's own buttons: AllyButton). The touchpad / Share keep working too. Home on a pad without one falls back to L3+R3.
        public static string MenuButton = "home";
        /// Select+Start held 1 second closes the game (on unless the player turned it off in the controller check: Tools\close-game-off.txt)
        public static bool CloseCombo = true;
        public const int CloseHoldMs = 1000;
        static bool SticksOpen(PadInfo p) { return p.HasStickClicks && (MenuButton == "sticks" || !p.HasGuide || p.BuiltIn); }
        /// how long L3+R3 are held before the menu opens (a quick press of both, as in sprint + melee, stays the game's)
        public const int SticksHoldMs = 400;
        /// player 1's pad (the first pad when one plays)
        public static PadInfo LeaderPad()
        {
            foreach (var q in List) if (Leader != 0 && q.Id == Leader) return q;
            if (Leader != 0 && leaderGuid != null) foreach (var q in List) if (q.Guid == leaderGuid) return q;
            return List.Count > 0 ? List[0] : null;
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
        static int PlayerNo(PadInfo p, int listNo)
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
            if (Leader == 0) return true;
            bool present = false;
            foreach (var q in List) if (q.Id == Leader) present = true;
            if (!present)
            {
                // pads were opened again (a controller came or went): find player 1 by its GUID
                foreach (var q in List) if (leaderGuid != null && q.Guid == leaderGuid) { Leader = q.Id; present = true; break; }
                if (!present) return true;   // player 1 is gone: any pad may open the menu
            }
            return p.Id == Leader;
        }
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);

        public static void TapVk(int vk) { TapKey(vk); }   // (Device: the save state key)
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
            foreach (var p in List) if (p.Handle != IntPtr.Zero) m = Math.Max(m, (int)Sdl3.SDL_GetGamepadAxis(p.Handle, axis));
            return m;
        }

        /// the lowest of an axis over all pads (a stick pushed left or up: the setup and Settings with a controller, PadNav.ps1)
        public static int AxisMin(int axis)
        {
            Pump(); int m = 0;
            foreach (var p in List) if (p.Handle != IntPtr.Zero) m = Math.Min(m, (int)Sdl3.SDL_GetGamepadAxis(p.Handle, axis));
            return m;
        }

        public static bool AnyHeld(int button)
        {
            Pump();
            foreach (var p in List) if (p.Handle != IntPtr.Zero && Sdl3.SDL_GetGamepadButton(p.Handle, button)) return true;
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
            bool ally = MenuButton == "armoury" || MenuButton == "command";   // ROG Ally: the picked button opens the menu while the game runs
            if (ally) { AllyButton.Which = MenuButton; AllyButton.Game = proc; AllyButton.Start(); AllyButton.Take(); AllyButton.Active = true; }
            try { return Watch(proc, holdMs, spec, saveKey, loadKey, ffKey); }
            finally { if (ally) AllyButton.Active = false; Device.End(); }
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
            var padCheck = Stopwatch.StartNew(); int most = List.Count, lastSeen = List.Count;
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
                // a controller was connected or lost (same count twice in a row): open the pads again
                if (padCheck.ElapsedMilliseconds > 1500)
                {
                    padCheck.Restart(); int now = CountConnected();
                    if (now != List.Count && now == lastSeen && now > 0)
                    {
                        for (int i = 0; i < ffHeld.Length; i++) if (ffHeld[i]) { if (ffKey > 0) TapKey(ffKey); else Keys2.Tap(spec.FastForward); FpsOverlay.FastToggled(); }
                        Shutdown(); Init(initDir); int c = List.Count;
                        touchPrev = new bool[c]; selPrev = new bool[c]; selDirty = new bool[c]; r1Prev = new bool[c]; l1Prev = new bool[c]; r2Prev = new bool[c]; ffHeld = new bool[c]; miscPrev = new bool[c];
                        sticksSw = new Stopwatch[c]; for (int k = 0; k < c; k++) sticksSw[k] = new Stopwatch(); sticksDone = new bool[c]; homePrev = new bool[c];
                        closeSw = new Stopwatch[c]; for (int k = 0; k < c; k++) closeSw[k] = new Stopwatch(); ssWait = new bool[c];
                        InGameMenu.Log("controllers now: " + c);
                        // one more than ever in this game (a pad that slept and came back does not ask again)
                        if (c > most)
                        {
                            most = c;
                            int np = InGameMenu.AskPlayers(proc, spec, Poll);
                            InGameMenu.Log("new controller: " + np);
                            if (np != InGameMenu.Stay) { Close(proc); return np; }
                        }
                    }
                    lastSeen = now;
                }
                Pump(); CheckBatteries(); Device.Check(spec, saveKey);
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
                    if (lead && mode == "touch" && !spec.TriggerSelectTap && t && !touchPrev[i]) open = true;
                    touchPrev[i] = t;
                    // Xbox Series: Share opens the menu
                    bool ms = Sdl3.SDL_GetGamepadButton(p.Handle, Misc1);
                    if (lead && mode == "share" && ms && !miscPrev[i]) open = true;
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
                    if (sel && r1 && !r1Prev[i] && saveKey > 0) TapKey(saveKey);
                    if (sel && l1 && !l1Prev[i] && loadKey > 0) TapKey(loadKey);
                    // fast forward only while Select+R2 is held: toggle on at the press, toggle back off at the release
                    if (sel && r2 && !r2Prev[i] && !ffHeld[i] && (ffKey > 0 || spec.FastForward != "")) { if (ffKey > 0) TapKey(ffKey); else Keys2.Tap(spec.FastForward); FpsOverlay.FastToggled(); ffHeld[i] = true; }
                    if (ffHeld[i] && !r2) { if (ffKey > 0) TapKey(ffKey); else Keys2.Tap(spec.FastForward); FpsOverlay.FastToggled(); ffHeld[i] = false; }
                    // lone Select tap: pressed and released quickly with no other button in between
                    if (sel && !selPrev[i]) { selDirty[i] = false; selSw.Restart(); }
                    if (sel) for (int b = 0; b < ButtonCount; b++) if (b != Back && Sdl3.SDL_GetGamepadButton(p.Handle, b)) selDirty[i] = true;
                    if (sel && (r2 || Sdl3.SDL_GetGamepadAxis(p.Handle, 4) > 20000)) selDirty[i] = true;
                    // (only pads with a touchpad: on the others Select stays the game's own "-" button)
                    if (!sel && selPrev[i] && !selDirty[i] && spec.TriggerSelectTap && p.HasTouchpad && selSw.ElapsedMilliseconds < 600) open = true;
                    selPrev[i] = sel;
                    r1Prev[i] = r1; l1Prev[i] = l1; r2Prev[i] = r2;
                }
                if (AllyButton.Take()) open = true;   // ROG Ally: the button the player picked
                if (open)
                {
                    if (prev != null) for (int i = 0; i < prev.Length; i++) for (int b = 0; b < ButtonCount; b++) prev[i][b] = true;   // ignore buttons already down
                    InGameMenu.Log("menu opened");
                    int r = InGameMenu.Show(proc, spec, Poll, () => AnyHeld(South));
                    InGameMenu.Log("menu closed: " + r);
                    if (r != InGameMenu.Stay) { Close(proc); return r; }
                    // the Select (or touchpad) that closed the menu is still down: its release must not open it again
                    for (int i = 0; i < selPrev.Length; i++) { selPrev[i] = true; selDirty[i] = true; touchPrev[i] = true; miscPrev[i] = true; sticksDone[i] = true; homePrev[i] = true; ssWait[i] = true; closeSw[i].Reset(); }
                    continue;
                }
                Thread.Sleep(40);
            }
            return 0;
        }

        static void Close(Process proc)
        {
            try { proc.CloseMainWindow(); } catch { }
            if (proc.WaitForExit(4000)) return;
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
        public static int CountConnected()
        {
            Pump(); int n; IntPtr a = Sdl3.SDL_GetGamepads(out n);
            if (a != IntPtr.Zero) Sdl3.SDL_free(a);
            return n;
        }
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
            if (saveKey > 0) { Pads.TapVk(saveKey); return true; }
            if (!string.IsNullOrEmpty(s.Save)) { Keys2.Tap(s.Save); return true; }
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

    /// <summary>
    /// The ROG Ally's Armoury Crate button (under Start) or Command Center button (under Select), when the player picked it for our menu
    /// in the controller check (menu-button.json: armoury / command). They are not gamepad buttons: ASUS's own HID device (vendor 0B05,
    /// page FF31, usage 0076) sends 5A 38 for a short press of Armoury Crate, 5A A6 for Command Center (5A A7 / A8 = Armoury Crate held).
    /// Any program may read it (no admin); Armoury Crate SE reads it too and opens itself (Command Center: unless the player turned its
    /// action off in Armoury Crate SE), so while a game runs it is closed again right after a press and the game put back in front.
    /// Measured on a ROG Ally X (RC72LA, 0B05:1B4C, Armoury Crate SE 3.1.7). Test without one: OASIS_FAKE_ALLY=1, then Press().
    /// </summary>
    public static class AllyButton
    {
        public static bool Present;          // the buttons were found (a ROG Ally)
        public static volatile bool Active;  // a game is running: a press of the picked button opens our menu and Armoury Crate is closed again
        public static string Which = "armoury";   // the button that counts: armoury (5A 38) or command (5A A6), Pads.MenuButton
        public static Process Game;          // the game, put back in front once Armoury Crate SE is closed
        static int presses; static long closeUntil; static bool started;
        [StructLayout(LayoutKind.Sequential)] struct Iface { public int cbSize; public Guid g; public int flags; public IntPtr r; }
        [StructLayout(LayoutKind.Sequential)] struct Caps { public ushort Usage, UsagePage, InLen, OutLen, FeatLen; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)] public ushort[] rest; }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(Microsoft.Win32.SafeHandles.SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out Caps c);
        [DllImport("setupapi.dll")] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr h, int f);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref Iface data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref Iface data, IntPtr detail, int size, out int req, IntPtr di);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string n, uint a, uint s, IntPtr sa, uint c, uint f, IntPtr t);

        /// Looks for the button once (cheap where there is none) and reads it on a background thread from then on.
        public static void Start()
        {
            if (started) return; started = true;
            if (Environment.GetEnvironmentVariable("OASIS_FAKE_ALLY") == "1") { Present = true; InGameMenu.Log("ally button: fake (OASIS_FAKE_ALLY)"); return; }
            try
            {
                Guid g; HidD_GetHidGuid(out g);
                IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);   // present | device interfaces
                try
                {
                    for (int i = 0; ; i++)
                    {
                        var d = new Iface(); d.cbSize = Marshal.SizeOf(typeof(Iface));
                        if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                        int req; SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                        IntPtr buf = Marshal.AllocHGlobal(req); Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        string path = SetupDiGetDeviceInterfaceDetail(set, ref d, buf, req, out req, IntPtr.Zero) ? Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4)) : null;
                        Marshal.FreeHGlobal(buf);
                        if (path == null || path.ToLowerInvariant().IndexOf("vid_0b05") < 0) continue;
                        var h = CreateFile(path, 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);   // read, shared with Armoury Crate
                        if (h.IsInvalid) continue;
                        IntPtr pp; var c = new Caps();
                        if (HidD_GetPreparsedData(h, out pp)) { HidP_GetCaps(pp, out c); HidD_FreePreparsedData(pp); }
                        if (c.UsagePage != 0xFF31 || c.Usage != 0x0076 || c.InLen == 0) { h.Dispose(); continue; }
                        Present = true; InGameMenu.Log("ally button: found " + path);
                        int len = c.InLen;
                        new Thread(() => Read(h, len)) { IsBackground = true, Name = "ally button" }.Start();
                        break;
                    }
                }
                finally { SetupDiDestroyDeviceInfoList(set); }
            }
            catch (Exception e) { InGameMenu.Log("ally button: " + e.Message); }
        }

        static void Read(Microsoft.Win32.SafeHandles.SafeFileHandle h, int len)
        {
            try
            {
                var fs = new System.IO.FileStream(h, System.IO.FileAccess.Read, len, false); var b = new byte[len];
                while (fs.Read(b, 0, len) > 0) if (b[0] == 0x5A && b[1] == (Which == "command" ? 0xA6 : 0x38)) Press();
            }
            catch (Exception e) { InGameMenu.Log("ally button: reading stopped: " + e.Message); }
        }

        /// A short press (from the device, or a test): counted only while a game runs; Armoury Crate SE's window, opening now, is closed again.
        public static void Press()
        {
            if (!Active) return;
            Interlocked.Increment(ref presses);
            Interlocked.Exchange(ref closeUntil, DateTime.UtcNow.AddMilliseconds(3000).Ticks);
            ThreadPool.QueueUserWorkItem(_ => CloseArmouryCrate());
        }

        /// True once for each press since the last call.
        public static bool Take() { return Interlocked.Exchange(ref presses, 0) > 0; }

        // Armoury Crate SE opens about half a second after the press: close it as it comes (its services stay: performance modes, fans, lights)
        static int closing; static bool failLogged;
        static void CloseArmouryCrate()
        {
            if (Interlocked.Exchange(ref closing, 1) == 1) return;   // one closer at a time (a second press only makes it watch longer)
            try
            {
                while (DateTime.UtcNow.Ticks < Interlocked.Read(ref closeUntil))
                {
                    foreach (var p in Process.GetProcessesByName("ArmouryCrateSE"))
                        try { p.Kill(); InGameMenu.Log("ally button: Armoury Crate SE closed"); }
                        catch (Exception e) { if (!failLogged) { failLogged = true; InGameMenu.Log("ally button: could not close Armoury Crate SE: " + e.Message); } }
                        finally { p.Dispose(); }
                    Thread.Sleep(50);
                }
                // the game in front again (it went behind Armoury Crate SE: on the ROG it stayed on the desktop now and then)
                var g = Game; if (g != null && !g.HasExited && !InGameMenu.MenuOpen) InGameMenu.GameToFront(g);
            }
            catch (Exception e) { InGameMenu.Log("ally button: " + e.Message); }
            finally { Interlocked.Exchange(ref closing, 0); }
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
