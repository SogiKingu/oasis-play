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
    public static void Save(Choices c)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var j = new JsonObject { ["dock"] = c.Dock, ["dockQuality"] = c.DockQuality, ["bigText"] = c.BigText, ["saveLow"] = c.SaveLow, ["saveSleep"] = c.SaveSleep, ["saver"] = c.Saver };
        File.WriteAllText(FilePath, j.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }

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
        if (Fake is "device" or "dock") return true;
        if (!Batteries().Any()) return false;
        string R(string f) { try { return File.ReadAllText("/sys/class/dmi/id/" + f).Trim(); } catch { return ""; } }
        if (Regex.IsMatch(R("product_name") + " " + R("board_name"), "ROG Ally|RC71L|RC72L|Legion Go|Steam Deck|Jupiter|Galileo|Claw", RegexOptions.IgnoreCase)) return true;
        return int.TryParse(R("chassis_type"), out int c) && c is 8 or 9 or 10 or 11 or 12 or 14 or 30 or 31 or 32;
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
    public static bool ExternalScreen() => Fake == "dock" || (Fake != "device" && Screens().Any(s => s.connected && !s.own));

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

    /// ES-DE's text: large on the device's own small screen (when chosen), medium on the big screen; ES-DE closed
    public static string? EsdeFontSize(Now s)
    {
        if (!s.Device) return null;   // a desktop PC: as the theme has it
        var size = s.Settings.BigText && !s.Docked ? "large" : "medium";
        var es = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "settings", "es_settings.xml"); if (!File.Exists(es)) return null;
        var t = File.ReadAllText(es);
        var n = Regex.IsMatch(t, @"<string name=""ThemeFontSize"" value=""[^""]*"" />") ? Regex.Replace(t, @"<string name=""ThemeFontSize"" value=""[^""]*"" />", $"<string name=\"ThemeFontSize\" value=\"{size}\" />")
              : t.TrimEnd() + $"\n<string name=\"ThemeFontSize\" value=\"{size}\" />\n";
        if (n != t) File.WriteAllText(es, n);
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

    /// in App "play": before ES-DE opens
    public static void BeforeEsDe()
    {
        try
        {
            var s = State();
            if (s.Docked) Ui.Log("handheld: big screen: " + BigScreen());
            else if (OwnScreenBack() is string r) Ui.Log("handheld: " + r);
            if (EsdeFontSize(s) is string f) Ui.Log("handheld: ES-DE text " + f);
        }
        catch (Exception e) { Ui.Log("handheld: " + e.Message); }
    }
}
