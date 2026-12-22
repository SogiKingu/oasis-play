// Handhelds and laptops (Steam Deck, ROG Ally / Legion Go with Linux, a laptop): Settings > Playing > "Handheld device", the same as Windows
// (payload/Tools/GameLauncher/handheld.ps1). The choices in <root>/Tools/handheld.json (the same file and keys on both).
// Tests on a PC without a battery: OASIS_FAKE_HANDHELD=device (a handheld on its own screen) or dock (one with a TV plugged in),
// OASIS_FAKE_BATTERY=<percent>[,charging].
using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

public static class Handheld
{
    public class Choices
    {
        public string Dock = "screen", DockQuality = "same";   // screen | keep; same | higher
        public bool BigText = true, SaveLow = true, SaveSleep = true, Saver = false;
    }
    public record Now(bool Device, bool External, bool Docked, Choices Settings);

    public static string FilePath => Path.Combine(Paths.Root, "Tools", "handheld.json");
    public static Choices Load()
    {
        var c = new Choices();
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(FilePath))!.AsObject();
            if ((string?)j["dock"] is "screen" or "keep") c.Dock = (string)j["dock"]!;
            if ((string?)j["dockQuality"] is "same" or "higher") c.DockQuality = (string)j["dockQuality"]!;
            bool B(string k, bool d) { try { return j[k] is JsonNode n ? (bool)n : d; } catch { return d; } }
            c.BigText = B("bigText", c.BigText); c.SaveLow = B("saveLow", c.SaveLow); c.SaveSleep = B("saveSleep", c.SaveSleep); c.Saver = B("saver", c.Saver);
        }
        catch { }
        return c;
    }
    /// (root: the setup's new install folder; else this PC's)
    public static void Save(Choices c, string? root = null)
    {
        var file = root == null ? FilePath : Path.Combine(root, "Tools", "handheld.json");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var j = new JsonObject { ["dock"] = c.Dock, ["dockQuality"] = c.DockQuality, ["bigText"] = c.BigText, ["saveLow"] = c.SaveLow, ["saveSleep"] = c.SaveSleep, ["saver"] = c.Saver };
        File.WriteAllText(file, j.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }

    // ---- the handhelds Oasis Play knows (payload Tools/GameLauncher/handhelds.json, inside the program; the same list as Windows)
    public record Device(string Name, string Match, int W, int H, int Score, bool Home = false);   // Home: its own controller has a Home button
    static (List<Device> devices, List<(string rx, int score)> chips)? db;
    static (List<Device> devices, List<(string rx, int score)> chips) Db => db ??= LoadDb();
    static (List<Device>, List<(string, int)>) LoadDb()
    {
        try
        {
            using var s = typeof(Handheld).Assembly.GetManifestResourceStream("handhelds.json")!;
            var j = JsonNode.Parse(s)!;
            var d = j["devices"]!.AsArray().Select(x => new Device((string)x!["name"]!, (string)x["match"]!, (int)x["screen"]![0]!, (int)x["screen"]![1]!, (int)x["score"]!, (bool?)x["home"] ?? false)).ToList();
            var c = j["chips"]!.AsArray().Select(x => ((string)x!["match"]!, (int)x["score"]!)).ToList();
            return (d, c);
        }
        catch (Exception e) { Ui.Log("handhelds list: " + e.Message); return (new(), new()); }
    }
    static string Dmi(string f)
    {
        if (OperatingSystem.IsWindows())   // (the same firmware names, from the registry: what handheld.ps1 reads from Win32_ComputerSystem / BIOS)
            try
            {
                var n = f switch { "sys_vendor" => "SystemManufacturer", "product_name" => "SystemProductName", "product_family" => "SystemFamily", "product_version" => "SystemVersion", "board_name" => "BaseBoardProduct", _ => "" };
                using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"); return n == "" ? "" : (k?.GetValue(n) as string ?? "").Trim();
            }
            catch { return ""; }
        try { return File.ReadAllText("/sys/class/dmi/id/" + f).Trim(); } catch { return ""; }
    }
    /// what the firmware says this PC is: maker | model | family | version | board (tests: OASIS_FAKE_MODEL, OASIS_FAKE_CPU, OASIS_FAKE_SCREEN=1280x800)
    public static string Ids() => Environment.GetEnvironmentVariable("OASIS_FAKE_MODEL") is { Length: > 0 } f ? f
        : $"{Dmi("sys_vendor")} | {Dmi("product_name")} | {Dmi("product_family")} | {Dmi("product_version")} | {Dmi("board_name")}";
    /// this PC in the list, or null
    public static Device? Find()
    {
        if (Fake is "device" or "dock" && Environment.GetEnvironmentVariable("OASIS_FAKE_MODEL") is null or "") return Db.devices.FirstOrDefault(d => d.Name == "Steam Deck");   // (the older test switch)
        var ids = Ids();
        return Db.devices.FirstOrDefault(d => Regex.IsMatch(ids, d.Match, RegexOptions.IgnoreCase));
    }
    /// the graphics' speed from the processor's name (handheld chips name their graphics just "AMD Radeon Graphics"), or null
    public static int? ChipScore(string cpu) { foreach (var (rx, s) in Db.chips) if (Regex.IsMatch(cpu, rx, RegexOptions.IgnoreCase)) return s; return null; }
    /// the device's own screen: the list's, else the built-in panel's best mode (/sys/class/drm/*-eDP-*/modes), held sideways (width x height)
    public static (int w, int h) Screen(Device? d)
    {
        int w = 0, h = 0;
        var m = Regex.Match(Environment.GetEnvironmentVariable("OASIS_FAKE_SCREEN") ?? "", @"^(\d+)x(\d+)$");
        if (m.Success) { w = int.Parse(m.Groups[1].Value); h = int.Parse(m.Groups[2].Value); }
        else if (d != null) { w = d.W; h = d.H; }
        else
            try
            {
                foreach (var c in Directory.GetDirectories("/sys/class/drm").Where(x => Regex.IsMatch(Path.GetFileName(x), @"-(eDP|LVDS|DSI)-")))
                {
                    var first = File.ReadAllLines(Path.Combine(c, "modes")).FirstOrDefault() ?? ""; var mm = Regex.Match(first, @"^(\d+)x(\d+)");
                    if (mm.Success) { w = int.Parse(mm.Groups[1].Value); h = int.Parse(mm.Groups[2].Value); break; }
                }
            }
            catch { }
        if (h > w) (w, h) = (h, w);   // (the Steam Deck's panel is portrait inside)
        return h > 0 ? (w, h) : (1920, 1080);
    }

    /// the handheld's name for the setup ("We found your device: Steam Deck"); "" on a laptop or any other PC
    public static string Name() => Find()?.Name ?? "";

    static string Fake => Environment.GetEnvironmentVariable("OASIS_FAKE_HANDHELD") ?? "";
    /// the device's own batteries (a controller's battery is there too, with scope "Device": not counted)
    static IEnumerable<string> Batteries()
    {
        const string ps = "/sys/class/power_supply";
        if (!Directory.Exists(ps)) yield break;
        foreach (var d in Directory.GetDirectories(ps))
        {
            string R(string f) { try { return File.ReadAllText(Path.Combine(d, f)).Trim(); } catch { return ""; } }
            if (R("type") == "Battery" && R("scope") != "Device") yield return d;
        }
    }
    /// a handheld or a laptop: a battery AND a portable case (the firmware's chassis type) or a known handheld's name, like Windows
    /// (a desktop with a UPS can show a battery too)
    public static bool HasBattery()
    {
        if (Fake is "device" or "dock" || Environment.GetEnvironmentVariable("OASIS_FAKE_MODEL") is { Length: > 0 }) return true;
        if (OperatingSystem.IsWindows() ? !WinBattery() : !Batteries().Any()) return false;
        if (Find() != null) return true;
        var ct = OperatingSystem.IsWindows() ? WinChassis() : int.TryParse(Dmi("chassis_type"), out int c0) ? c0 : 0;
        return ct is 8 or 9 or 10 or 11 or 12 or 14 or 30 or 31 or 32;
    }

    // ---- Windows (handheld.ps1 Test-HasBattery reads Win32_Battery and Win32_SystemEnclosure; the same facts without WMI)
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct PowerStatus { public byte AcLine, Flag, Percent, Saver; public int LifeTime, FullLifeTime; }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus s);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint GetSystemFirmwareTable(uint provider, uint id, byte[]? buffer, uint size);
    /// a system battery (128: none, 255: not known)
    static bool WinBattery() { try { return GetSystemPowerStatus(out var s) && s.Flag != 128 && s.Flag != 255; } catch { return false; } }
    /// the case's type from the firmware's SMBIOS table (type 3, the byte at 5): 8-14 and 30-32 are portable ones; 0 when not known
    static int WinChassis()
    {
        try
        {
            const uint RSMB = 0x52534D42; uint n = GetSystemFirmwareTable(RSMB, 0, null, 0); if (n == 0) return 0;
            var b = new byte[n]; if (GetSystemFirmwareTable(RSMB, 0, b, n) == 0) return 0;
            int at = 8, end = 8 + BitConverter.ToInt32(b, 4); end = Math.Min(end, b.Length);   // (8 bytes of header, then the structures)
            while (at + 4 <= end)
            {
                int type = b[at], len = b[at + 1]; if (len < 4) break;
                if (type == 3 && len > 5) return b[at + 5] & 0x7F;
                if (type == 127) break;
                int s = at + len; while (s + 1 < end && !(b[s] == 0 && b[s + 1] == 0)) s++;   // (its strings, up to two zero bytes)
                at = s + 2;
            }
        }
        catch { }
        return 0;
    }

    /// the device's battery now: percent and on the charger; false when there is none
    public static bool ReadBattery(out int pct, out bool ac)
    {
        pct = -1; ac = true;
        var fake = Environment.GetEnvironmentVariable("OASIS_FAKE_BATTERY");
        if (!string.IsNullOrEmpty(fake)) { var f = fake.Split(','); int.TryParse(f[0], out pct); ac = f.Length > 1 && f[1] == "charging"; return pct >= 0; }
        var b = Batteries().FirstOrDefault(); if (b == null) return false;
        try
        {
            pct = int.Parse(File.ReadAllText(Path.Combine(b, "capacity")).Trim());
            ac = File.ReadAllText(Path.Combine(b, "status")).Trim() != "Discharging";
            return pct is >= 0 and <= 100;
        }
        catch { return false; }
    }

    /// the screens (DRM connectors): name (eDP-1, HDMI-A-1, DP-1...), connected, its own panel
    static IEnumerable<(string name, bool connected, bool own, string dir)> Screens()
    {
        const string drm = "/sys/class/drm";
        if (!Directory.Exists(drm)) yield break;
        foreach (var d in Directory.GetDirectories(drm))
        {
            var m = Regex.Match(Path.GetFileName(d), @"^card\d+-(.+)$"); if (!m.Success) continue;
            string st; try { st = File.ReadAllText(Path.Combine(d, "status")).Trim(); } catch { continue; }
            var name = m.Groups[1].Value;
            yield return (name, st == "connected", Regex.IsMatch(name, "^(eDP|LVDS|DSI)"), d);
        }
    }
    /// a screen or TV plugged in (HDMI, DisplayPort, USB-C, a dock): a connected screen that is not the device's own panel
    public static bool ExternalScreen() => Fake == "dock" || (Fake != "device" && (OperatingSystem.IsWindows() ? WinExternal() : Screens().Any(s => s.connected && !s.own)));
    /// Windows: a screen the picture is on that is not the device's own panel (handheld.ps1 Test-ExternalScreen asks WMI the same:
    /// internal 0x80000000, LVDS 6, embedded DisplayPort 11, embedded UDI 13 are the panel; a virtual one, 17, is no TV). Without WMI:
    /// QueryDisplayConfig, the active paths (a TV plugged in but showing nothing is not counted: the game is not on it)
    static bool WinExternal()
    {
        try
        {
            const uint Active = 2; const int PathSize = 72, ModeSize = 64, TechAt = 36;
            if (GetDisplayConfigBufferSizes(Active, out uint np, out uint nm) != 0 || np == 0) return false;
            var paths = new byte[np * PathSize]; var modes = new byte[nm * ModeSize];
            if (QueryDisplayConfig(Active, ref np, paths, ref nm, modes, IntPtr.Zero) != 0) return false;
            for (int i = 0; i < np; i++)
            {
                uint t = BitConverter.ToUInt32(paths, i * PathSize + TechAt);
                if (t is not (0x80000000 or 6 or 11 or 13 or 17)) return true;
            }
        }
        catch { }
        return false;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint paths, byte[] pathInfo, ref uint modes, byte[] modeInfo, IntPtr topology);
    /// a handheld whose picture is on a TV or screen now (a battery, a known handheld or a portable case, and an external screen showing it):
    /// its own buttons are mostly not the ones played with there, so a game asks for the controller (Pickers.WaitForPad, «مين يلعب؟»)
    public static bool OnTv() { try { return Find() != null && HasBattery() && ExternalScreen(); } catch { return false; } }

    public static Now State()
    {
        var c = Load(); bool dev = HasBattery(); bool ext = dev && ExternalScreen();
        return new Now(dev, ext, ext && c.Dock == "screen", c);
    }

    // Steam's Game Mode (gamescope) shows the plugged-in screen by itself
    static bool GameMode => Environment.GetEnvironmentVariable("GAMESCOPE_WAYLAND_DISPLAY") != null || (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("gamescope", StringComparison.OrdinalIgnoreCase);
    static string? KscreenDoctor => new[] { "/usr/bin/kscreen-doctor", "/bin/kscreen-doctor" }.FirstOrDefault(File.Exists);
    static string Run(string exe, string args)
    {
        try { var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })!; var o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd(); p.WaitForExit(8000); return o.Trim(); }
        catch (Exception e) { return e.Message; }
    }
    /// docked: the picture on the plugged-in screen only (the device's own panel off), like Windows' "second screen only".
    /// Game Mode: Steam does it. The KDE desktop (Steam Deck's desktop mode, Bazzite): kscreen-doctor. Waits up to 8 s for the change.
    public static string BigScreen()
    {
        if (Fake != "") return "fake";
        if (GameMode) return "game mode: Steam shows the big screen";
        var kd = KscreenDoctor; if (kd == null) return "no kscreen-doctor: left as it is";
        var own = Screens().Where(s => s.own && s.connected).Select(s => s.name).ToList(); if (own.Count == 0) return "no own panel";
        var r = Run(kd, string.Join(' ', own.Select(n => $"output.{n}.disable")));
        for (int i = 0; i < 20; i++) { Thread.Sleep(400); if (Screens().Where(x => own.Contains(x.name)).All(x => ReadEnabled(x.dir) == "disabled")) break; }
        Thread.Sleep(800);
        return "kscreen-doctor: " + string.Join(", ", own) + " off " + r;
    }
    /// no screen plugged in: the device's own panel on again if it is still off (Oasis Play turned it off for the big screen last time)
    public static string? OwnScreenBack()
    {
        if (Fake != "" || GameMode || ExternalScreen()) return null;
        var kd = KscreenDoctor; if (kd == null) return null;
        var off = Screens().Where(s => s.own && s.connected && ReadEnabled(s.dir) == "disabled").Select(s => s.name).ToList(); if (off.Count == 0) return null;
        return "kscreen-doctor: " + string.Join(", ", off) + " on " + Run(kd, string.Join(' ', off.Select(n => $"output.{n}.enable")));
    }
    static string ReadEnabled(string dir) { try { return File.ReadAllText(Path.Combine(dir, "enabled")).Trim(); } catch { return ""; } }

    /// the main screen's refresh rate and VRR, for the V-Sync note in Settings: kscreen-doctor -o ("Modes: 1:1920x1080@143.98*!",
    /// "Vrr: incapable|Never|Automatic|Always", "priority 1" = the main one). (0, "") when unknown (Game Mode, no kscreen-doctor).
    /// OASIS_FAKE_HZ=<hz>[:<vrr>] for tests
    public static (int hz, string vrr) MainScreen()
    {
        var f = Environment.GetEnvironmentVariable("OASIS_FAKE_HZ");
        if (!string.IsNullOrEmpty(f)) { var p = f.Split(':'); return (int.TryParse(p[0], out var h) ? h : 0, p.Length > 1 ? p[1].ToLowerInvariant() : ""); }
        var kd = KscreenDoctor; if (kd == null || GameMode) return (0, "");
        var o = Regex.Replace(Run(kd, "-o"), @"\x1b\[[0-9;]*m", "");
        int best = int.MaxValue; (int, string) res = (0, "");
        foreach (var blk in Regex.Split(o, @"(?m)^Output: ").Skip(1))
        {
            if (!Regex.IsMatch(blk, @"(?m)^\s*enabled\s*$")) continue;
            var m = Regex.Match(blk, @"\d+x\d+@([\d.]+)\*"); if (!m.Success) continue;
            var pr = Regex.Match(blk, @"(?m)^\s*priority (\d+)"); int prio = pr.Success ? int.Parse(pr.Groups[1].Value) : 0;
            if (prio == 0) prio = 99;   // (0: no order given, as on a single screen)
            if (prio >= best) continue; best = prio;
            var v = Regex.Match(blk, @"(?m)^\s*Vrr: (\S+)");
            res = ((int)Math.Round(double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)), v.Success ? v.Groups[1].Value.ToLowerInvariant() : "");
        }
        return res;
    }

    /// the games screen's text: large on the device's own small screen (when chosen), medium on the big screen. The game browser reads
    /// Tools/text-size.txt (Library/Theme.cs)
    public static string? TextSize(Now s)
    {
        var tf = Path.Combine(Paths.Root, "Tools", "text-size.txt");
        if (!s.Device) { try { File.Delete(tf); } catch { } return null; }   // a desktop PC: as the theme has it
        var size = s.Settings.BigText && !s.Docked ? "large" : "medium";
        try { File.WriteAllText(tf, size); } catch (Exception e) { Ui.Log("handheld: text size: " + e.Message); }
        return size;
    }

    /// battery saver while a game plays on battery: the system's "power saver" profile (power-profiles-daemon / tuned-ppd), back after
    static string? profileBefore;
    public static void Saver(bool on)
    {
        var exe = new[] { "/usr/bin/powerprofilesctl", "/bin/powerprofilesctl" }.FirstOrDefault(File.Exists); if (exe == null) return;
        if (on && profileBefore == null)
        {
            var now = Run(exe, "get"); if (now == "power-saver" || now.Contains(' ')) return;   // (already, or an error)
            Run(exe, "set power-saver"); profileBefore = now; Ui.Log("device: battery saver on (was " + now + ")");
        }
        else if (!on && profileBefore != null) { Run(exe, "set " + profileBefore); Ui.Log("device: battery saver off (" + profileBefore + ")"); profileBefore = null; }
    }

    /// while a game runs (Settings > Playing > "save before the device sleeps"): logind says "PrepareForSleep" before it suspends
    /// (the power button, the lid, Steam's Sleep), and holds the suspend a few seconds while a "delay" lock of ours is open, so the game's spot is saved first
    public class SleepWatch
    {
        public volatile bool Soon; public bool Handled;
        Process? monitor, inhibit;
        public static SleepWatch? Start()
        {
            var gdbus = new[] { "/usr/bin/gdbus", "/bin/gdbus" }.FirstOrDefault(File.Exists);
            var inh = new[] { "/usr/bin/systemd-inhibit", "/bin/systemd-inhibit" }.FirstOrDefault(File.Exists);
            if (gdbus == null || inh == null) { Ui.Log("device: no sleep watch (gdbus / systemd-inhibit missing)"); return null; }
            var w = new SleepWatch();
            try
            {
                w.Lock(inh);
                w.monitor = Process.Start(new ProcessStartInfo(gdbus, "monitor --system --dest org.freedesktop.login1 --object-path /org/freedesktop/login1") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })!;
                w.monitor.OutputDataReceived += (_, e) =>
                {
                    if (e.Data == null || !e.Data.Contains("PrepareForSleep")) return;
                    if (e.Data.Contains("(true")) { w.Soon = true; Ui.Log("device: going to sleep"); }
                    else if (e.Data.Contains("(false")) { w.Soon = false; w.Handled = false; Ui.Log("device: awake"); try { w.Lock(inh); } catch { } }
                };
                w.monitor.BeginOutputReadLine();
            }
            catch (Exception e) { Ui.Log("device: sleep watch: " + e.Message); w.Stop(); return null; }
            return w;
        }
        void Lock(string inh)
        {
            if (inhibit is { HasExited: false }) return;
            // the lock lasts while this program does (a crash must not leave every later sleep waiting): it ends when our process is gone
            var psi = new ProcessStartInfo(inh) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var a in new[] { "--what=sleep", "--mode=delay", "--who=Oasis Play", "--why=Saving the game first", "sh", "-c", $"while kill -0 {Environment.ProcessId} 2>/dev/null; do sleep 2; done" }) psi.ArgumentList.Add(a);
            inhibit = Process.Start(psi);
        }
        /// the spot is saved: let the device sleep now
        public void Release() { try { if (inhibit is { HasExited: false }) inhibit.Kill(true); } catch { } }
        public void Stop() { Release(); try { if (monitor is { HasExited: false }) monitor.Kill(true); } catch { } }
    }

    /// in App "play": before the start screen and the game browser
    public static void BeforeGames()
    {
        try
        {
            var s = State();
            if (s.Docked) Ui.Log("handheld: big screen: " + BigScreen());
            else if (OwnScreenBack() is string r) Ui.Log("handheld: " + r);
            if (TextSize(s) is string f) Ui.Log("handheld: text " + f);
        }
        catch (Exception e) { Ui.Log("handheld: " + e.Message); }
    }
}
