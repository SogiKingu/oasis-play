// The apps open on a Linux desktop, for "Apps closed while you play" (Setup/PlayModeBox.cs shows them, PlayMode.cs closes and reopens them).
//   Which app a process belongs to: KDE and GNOME start every app in its own systemd unit named after its .desktop file
//   (app-org.kde.kate-1234.scope, app-flatpak-org.mozilla.firefox-1234.scope, app-org.kde.kate@12ab.service).
//   Closing: KWin closes the windows as their X button does, so an app with something to save asks and stays. KDE only: other desktops have no
//   way in for that, and ending the program instead could lose the player's work, so there nothing is closed.
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OasisPlay;

public static class DesktopApps
{
    public static bool IsKde => (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("KDE", StringComparison.OrdinalIgnoreCase) || Environment.GetEnvironmentVariable("KDE_FULL_SESSION") == "true";
    /// one app: its .desktop file, its name, the memory it takes, its processes
    public record App(string Path, string Name, long Mem, List<int> Pids) { public string Id => System.IO.Path.GetFileNameWithoutExtension(Path); }

    // never offered: the desktop itself, terminals (as on Windows), Oasis Play's own icons and the emulators it starts
    static readonly Regex Skip = new(@"^(oasis-play.*|org\.kde\.(plasma.*|kwin.*|konsole|kded.*|krunner|polkit.*|kdeconnect\.(daemon|nonplasma).*|xwaylandvideobridge|discover\.notifier)|org\.gnome\.(Shell.*|Terminal|Console|Ptyxis)|com\.gerbilsoft.*|org\.freedesktop\..*|xdg-desktop-portal.*|.*ptyxis.*|xterm|org\.DolphinEmu\.dolphin-emu|org\.libretro\.RetroArch|org\.ppsspp\.PPSSPP|net\.pcsx2\.PCSX2|org\.duckstation\.DuckStation|net\.rpcs3\.RPCS3|info\.cemu\.Cemu)$", RegexOptions.IgnoreCase);
    static IEnumerable<string> AppDirs()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return Path.Combine(Paths.DataHome, "applications");
        yield return Path.Combine(home, ".local/share/flatpak/exports/share/applications");
        foreach (var d in (Environment.GetEnvironmentVariable("XDG_DATA_DIRS") ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries)) yield return Path.Combine(d, "applications");
        foreach (var d in new[] { "/var/lib/flatpak/exports/share", "/usr/local/share", "/usr/share" }) yield return Path.Combine(d, "applications");
    }
    static string? DesktopFile(string id) => AppDirs().Select(d => Path.Combine(d, id + ".desktop")).FirstOrDefault(File.Exists);
    /// the unit's name -> its .desktop file ("app-<launcher>-<id>-<number>.scope": the launcher part is not always there)
    static string? FromUnit(string unit)
    {
        var s = Regex.Replace(unit, @"^app-|\.(scope|service)$", "");
        s = unit.EndsWith(".service") ? Regex.Replace(s, "@[^@]*$", "") : Regex.Replace(s, "-[^-]*$", "");
        s = Regex.Replace(s, @"\\x([0-9a-fA-F]{2})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
        for (; ; )
        {
            if (s.Length > 0 && !s.Contains('/') && DesktopFile(s) is { } f) return f;
            int i = s.IndexOf('-'); if (i < 0) return null; s = s[(i + 1)..];
        }
    }
    static string? Unit(string pid)
    {
        try { var m = Regex.Matches(File.ReadAllText($"/proc/{pid}/cgroup"), @"(?<=/)app-[^/\n]+\.(?:scope|service)(?=[/\n]|$)"); return m.Count > 0 ? m[^1].Value : null; } catch { return null; }
    }
    static string DisplayName(string file)
    {
        try
        {
            var t = Regex.Match(File.ReadAllText(file), @"(?ms)^\[Desktop Entry\]\s*$(.*?)(?=^\[|\z)").Groups[1].Value;
            if (Regex.IsMatch(t, @"(?m)^NoDisplay\s*=\s*true")) return "";
            return Regex.Match(t, @"(?m)^Name\s*=\s*(.+?)\s*$") is { Success: true } m ? m.Groups[1].Value : Path.GetFileNameWithoutExtension(file);
        }
        catch { return ""; }
    }
    public static List<App> Running()
    {
        var by = new Dictionary<string, App>(); var units = new Dictionary<string, string?>(); var ours = Unit("self");
        foreach (var d in Directory.GetDirectories("/proc"))
        {
            var ps = Path.GetFileName(d); if (!int.TryParse(ps, out var pid)) continue;
            var u = Unit(ps); if (u == null || u == ours) continue;   // (what Oasis Play itself was started from: Steam, a terminal)
            if (!units.TryGetValue(u, out var f)) units[u] = f = FromUnit(u) is { } x && !Skip.IsMatch(Path.GetFileNameWithoutExtension(x)) ? x : null;
            if (f == null) continue;
            long mem = 0; try { var a = File.ReadAllText($"/proc/{ps}/statm").Split(' '); mem = (long.Parse(a[1]) - long.Parse(a[2])) * Environment.SystemPageSize; } catch { }   // (its own part, not what programs share)
            if (!by.TryGetValue(f, out var app)) { var n = DisplayName(f); if (n == "") { units[u] = null; continue; } by[f] = app = new(f, n, 0, new()); }
            app.Pids.Add(pid); by[f] = app with { Mem = app.Mem + mem };
        }
        return by.Values.OrderByDescending(a => a.Mem).ToList();
    }
    static string KwinName(string what) => $"oasis-{what}-{Environment.ProcessId}";
    static bool Kwin(string name, string js, bool stay)
    {
        var f = Path.Combine(Path.GetTempPath(), name + ".js"); File.WriteAllText(f, js);
        try
        {
            Desktop.Gdbus("/Scripting", "org.kde.kwin.Scripting.unloadScript", name);
            var id = Regex.Match(Desktop.Gdbus("/Scripting", "org.kde.kwin.Scripting.loadScript", f, name), @"-?\d+").Value; if (id == "" || id.StartsWith("-")) return false;
            Desktop.Gdbus("/Scripting/Script" + id, "org.kde.kwin.Script.run"); Thread.Sleep(200);   // (KWin reads the file a moment after)
            if (!stay) Desktop.Gdbus("/Scripting", "org.kde.kwin.Scripting.unloadScript", name); return true;
        }
        finally { try { File.Delete(f); } catch { } }
    }
    /// the picked apps that are open, closed as with their X button; the ones that really ended within 5 seconds (to open again after the game)
    public static List<string> Close(IReadOnlyCollection<string> files)
    {
        var gone = new List<string>(); if (!IsKde || files.Count == 0) return gone;
        var on = Running().Where(a => files.Contains(a.Path)).ToList(); if (on.Count == 0) return gone;
        var js = $$"""
            const pids = {{JsonSerializer.Serialize(on.SelectMany(a => a.Pids))}}, ids = {{JsonSerializer.Serialize(on.Select(a => a.Id))}};
            for (const w of (workspace.windowList ? workspace.windowList() : workspace.clientList()))
              if (w.pid !== {{Environment.ProcessId}} && w.closeable && (pids.includes(w.pid) || ids.includes(String(w.desktopFileName)))) w.closeWindow();
            """;
        if (!Kwin(KwinName("close"), js, false)) { Ui.Log("play mode: KWin not here, no app closed"); return gone; }
        bool Alive(App a) => a.Pids.Any(p => Directory.Exists("/proc/" + p) && Unit(p.ToString()) is { } u && FromUnit(u) == a.Path);
        var end = DateTime.Now.AddSeconds(5); while (DateTime.Now < end && on.Any(Alive)) Thread.Sleep(200);
        foreach (var a in on) if (Alive(a)) Ui.Log($"play mode: {a.Name}: still running (it may be asking something, or it stays in the background)"); else { gone.Add(a.Path); Ui.Log($"play mode: {a.Name} closed"); }
        return gone;
    }
    /// opened again after the game, minimized (as on Windows): KWin minimizes each one's first window for 20 seconds
    public static void Reopen(IEnumerable<string> files)
    {
        var on = Running().Select(a => a.Path).ToHashSet(); var l = files.Where(f => File.Exists(f) && !on.Contains(f)).Distinct().ToList(); if (l.Count == 0) return;
        if (IsKde) Kwin("oasis-reopen", $$"""
            const ids = {{JsonSerializer.Serialize(l.Select(Path.GetFileNameWithoutExtension))}}, t0 = Date.now();
            function put(w) {
              const i = ids.indexOf(String(w.desktopFileName)); if (i < 0 || Date.now() - t0 > 20000 || !w.normalWindow) return;
              ids.splice(i, 1); const t1 = Date.now(); w.minimized = true;
              w.minimizedChanged.connect(() => { if (!w.minimized && Date.now() - t1 < 2500) w.minimized = true; });   // (an app that just started brings itself to the front)
            }
            (workspace.windowAdded || workspace.clientAdded).connect(w => { put(w); if (w.desktopFileNameChanged) w.desktopFileNameChanged.connect(() => put(w)); });
            """, true);
        foreach (var f in l)
        {
            var id = Path.GetFileNameWithoutExtension(f); bool ok = false;
            // (KDE's own starter puts it in its own unit, so it does not end with Oasis Play)
            foreach (var (exe, args) in new[] { ("kstart", new[] { "--application", id }), ("kstart5", new[] { "--application", id }), ("gio", new[] { "launch", f }) })
                try
                {
                    var si = new ProcessStartInfo(exe) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true }; foreach (var x in args) si.ArgumentList.Add(x);
                    using var p = Process.Start(si)!; if (!p.WaitForExit(5000) || p.ExitCode == 0) { ok = true; break; }
                }
                catch { }   // (not on this system: the next one)
            Ui.Log($"play mode: {id} {(ok ? "opened again" : "could not be opened again")}");
        }
    }
}
