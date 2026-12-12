// Steam's Home button (Windows and Linux): Steam's setting "Guide button focuses Steam" opens Steam with the Home (Xbox / PS) button,
// on top of our in-game menu. The player can give the Home button to Oasis Play alone (the controller check, Setup/PadCheck.cs):
// Steam closes, the setting goes off in each Steam account on this PC (Controller_CheckGuideButton "0" in
// userdata/<id>/config/localconfig.vdf, a copy kept once as localconfig.vdf.oasis-backup), and Steam opens again.
// Steam writes that file when it closes, so it is changed only while Steam is closed. Steam's Game Mode (gamescope) keeps it: Home is Steam's there.
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class SteamHome
{
    const string Key = "Controller_CheckGuideButton";

    /// Steam's own folder (the one with userdata), or null when Steam is not on this PC
    public static string? Dir()
    {
        var c = new List<string>();
        if (OperatingSystem.IsWindows())
        {
            try { if (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string s && s != "") c.Add(s.Replace('/', '\\')); } catch { }
            c.Add(@"C:\Program Files (x86)\Steam");
        }
        else
        {
            var h = Paths.Home;
            c.AddRange(new[] { Path.Combine(h, ".local/share/Steam"), Path.Combine(h, ".steam/steam"), Path.Combine(h, ".var/app/com.valvesoftware.Steam/.local/share/Steam") });
        }
        return c.FirstOrDefault(d => Directory.Exists(Path.Combine(d, "userdata")));
    }
    static List<string> Configs(string dir)
    {
        try { return Directory.GetDirectories(Path.Combine(dir, "userdata")).Select(u => Path.Combine(u, "config", "localconfig.vdf")).Where(File.Exists).ToList(); }
        catch { return new(); }
    }
    /// Steam is on this PC and its Home button opens Steam (the setting is on, or never set: on is Steam's default)
    public static bool TakesHome()
    {
        if (Pads.SteamGameMode) return false;   // (there it is Steam's anyway; nothing to change)
        var d = Dir(); if (d == null) return false;
        return Configs(d).Any(f => { try { return Regex.Match(File.ReadAllText(f), $"(?m)^\\t\"{Key}\"\\t\\t\"(\\d)\"").Groups[1].Value != "0"; } catch { return false; } });
    }

    /// Steam's Home button off, Steam closed first and opened again if it was open; say: what is happening now. Null = done, else the problem.
    public static string? Release(Action<string> say)
    {
        var d = Dir(); if (d == null) return Tr("ما لقيت Steam في الجهاز.", "Steam was not found on this PC.");
        bool was = Pads.SteamRunning();
        if (was)
        {
            say(Tr("جاري قفل Steam …", "Closing Steam …"));
            try { Steam(d, "-shutdown"); } catch (Exception e) { Ui.Log("steam home: " + e.Message); }
            var sw = Stopwatch.StartNew();
            while (Pads.SteamRunning() && sw.Elapsed.TotalSeconds < 60) Thread.Sleep(500);
            if (Pads.SteamRunning()) return Tr("Steam ما انقفل. اقفله بنفسك وجرّب مرة ثانية.", "Steam did not close. Close it yourself and try again.");
            Thread.Sleep(1500);   // (its last writes)
        }
        say(Tr("جاري تغيير إعداد Steam …", "Changing Steam's setting …"));
        int n = 0;
        foreach (var f in Configs(d))
            try
            {
                var t = File.ReadAllText(f);
                var bk = f + ".oasis-backup"; if (!File.Exists(bk)) File.Copy(f, bk);
                var rx = new Regex($"(?m)^(\\t\"{Key}\"\\t\\t\")\\d(\")");
                var nt = rx.IsMatch(t) ? rx.Replace(t, "${1}0${2}", 1) : new Regex("^(\"UserLocalConfigStore\"\\r?\\n\\{\\r?\\n)").Replace(t, m => m.Value + $"\t\"{Key}\"\t\t\"0\"" + (m.Value.Contains('\r') ? "\r\n" : "\n"), 1);
                if (nt != t) { File.WriteAllText(f, nt); n++; }
            }
            catch (Exception e) { Ui.Log("steam home: " + f + ": " + e.Message); }
        Ui.Log($"steam home: Steam's Home button off in {n} account(s)");
        if (was) { say(Tr("جاري فتح Steam …", "Opening Steam …")); try { Steam(d, "-silent"); } catch (Exception e) { Ui.Log("steam home: " + e.Message); } }
        return TakesHome() ? Tr("ما قدرت أغيّر إعداد Steam.", "Couldn't change Steam's setting.") : null;
    }

    static void Steam(string dir, string arg)
    {
        if (OperatingSystem.IsWindows()) { Process.Start(new ProcessStartInfo(Path.Combine(dir, "steam.exe"), arg) { UseShellExecute = true }); return; }
        // Linux: the steam command, on its own (it stays after this program ends); the flatpak one when that is the Steam here
        var cmd = (dir.Contains("com.valvesoftware.Steam") ? "flatpak run com.valvesoftware.Steam " : "steam ") + arg;
        var psi = new ProcessStartInfo("sh") { UseShellExecute = false }; psi.ArgumentList.Add("-c"); psi.ArgumentList.Add($"setsid {cmd} >/dev/null 2>&1 < /dev/null &");
        Process.Start(psi)?.WaitForExit(3000);
    }
}
