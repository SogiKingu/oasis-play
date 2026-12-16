// The first install on Windows in this program (the same pages as Linux and Settings): Setup.exe at the top of the release zip starts
// payload\Tools\GameLauncher\oasis-play.exe setup (installer\src\Setup.cs). The work only Windows does stays in the PowerShell scripts that
// already do it, run hidden from the zip's installer folder:
//   Install-Steps.ps1  the install itself (the same selection file and arguments as Install.ps1's Start-Save); it asks Windows' permission
//                      once by itself for the few steps that need it, through Setup.exe -RunPs (so the box names Oasis Play)
//   Found.ps1          the copies of Oasis Play already on this PC (Find-OasisInstall)
//   Found-Work.ps1     "Update and repair" of the copy found, its "English|Arabic" lines shown in the setup's progress
//   import-saves.ps1   saves from emulators the person had before (payload\Tools\GameLauncher)
// Test: OASIS_SETUP_TOP=<folder with installer and payload> for a build outside the zip; OASIS_SETUP_DRYRUN=1 is read by Install-Steps.ps1
// (the selection and arguments written, its steps faked, nothing installed).
using System.Text.Json.Nodes;

namespace OasisPlay.Setup;

public static class WinSetup
{
    /// the setup's own folder (Setup.exe, installer, payload, version.txt), or null when this program is not inside one
    public static string? Top => top ??= FindTop();
    static string? top;
    static string? FindTop()
    {
        var env = Environment.GetEnvironmentVariable("OASIS_SETUP_TOP");
        if (!string.IsNullOrEmpty(env) && File.Exists(Path.Combine(env, "installer", "Install-Steps.ps1"))) return Path.GetFullPath(env);
        // (in the zip: <top>\payload\Tools\GameLauncher\oasis-play.exe)
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 5 && d != null; i++, d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "installer", "Install-Steps.ps1")) && Directory.Exists(Path.Combine(d.FullName, "payload", "Tools"))) return d.FullName;
        return null;
    }
    /// the release's payload (what goes into the install folder)
    public static string? Payload => Environment.GetEnvironmentVariable("OASIS_PAYLOAD") is { Length: > 0 } p && Directory.Exists(p) ? p : Top is { } t ? Path.Combine(t, "payload") : null;
    public static string? Installer => Top is { } t ? Path.Combine(t, "installer") : null;
    /// this setup's version (the zip's version.txt), "" when it has none
    public static string Version { get { try { return Top is { } t ? File.ReadAllText(Path.Combine(t, "version.txt")).Trim() : ""; } catch { return ""; } } }
    /// the first install on Windows from a setup folder: the work goes to its installer scripts
    public static bool Active => OperatingSystem.IsWindows() && Top != null;

    public record Copy(string root, string ver, int games);
    /// the copies of Oasis Play on this PC (Found.ps1 Find-OasisInstall, hidden: Installed apps, the desktop and Start icons, each drive);
    /// OASIS_FOUND_ROOT=<folder> (tests): only that folder looked at
    public static List<Copy> Find()
    {
        var l = new List<Copy>(); if (Installer is not { } inst) return l;
        var only = Environment.GetEnvironmentVariable("OASIS_FOUND_ROOT") ?? "";
        var cmd = $". {WinJobs.Q(Path.Combine(inst, "Found.ps1"))}; $f = Find-OasisInstall {WinJobs.Q(only)}; if ($f) {{ ConvertTo-Json -Compress -Depth 3 @($f.all | ForEach-Object {{ @{{ root = $_.root; ver = $_.ver; games = $_.games }} }}) }}";
        var (code, o) = WinJobs.PsCommand(cmd, 60000, "found: Find-OasisInstall");
        try
        {
            var t = o.Trim().TrimStart('﻿'); if (t == "") return l;
            var n = JsonNode.Parse(t); var arr = n as JsonArray ?? new JsonArray(n!.DeepClone());
            foreach (var x in arr.OfType<JsonObject>()) l.Add(new((string?)x["root"] ?? "", (string?)x["ver"] ?? "", (int?)x["games"] ?? 0));
        }
        catch (Exception e) { Ui.Log("found: " + e.Message + " (" + code + ")"); }
        Ui.Log($"found: {l.Count} copies ({string.Join("; ", l.Select(c => c.root))})");
        return l.Where(c => c.root != "").ToList();
    }
    /// what of the copy is open now (its files can't be replaced while they run): Found.ps1 Get-OasisRunning
    public static List<string> Running(string root)
    {
        if (Installer is not { } inst) return new();
        var (_, o) = WinJobs.PsCommand($". {WinJobs.Q(Path.Combine(inst, "Found.ps1"))}; (Get-OasisRunning {WinJobs.Q(root)}) -join '|'", 60000, "found: Get-OasisRunning");
        return o.Trim().Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
    }
    /// "Update and repair" (Found-Work.ps1 hidden): each line it says, in the window's language, then whether something failed
    public static bool Repair(string root, Action<string> say)
    {
        if (Installer is not { } inst || Top is not { } t) { say(Lang.Tr("ما لقيت ملفات برنامج التثبيت.", "Couldn't find the setup's files.")); return false; }
        var st = Path.Combine(Path.GetTempPath(), $"oasis-found-{Environment.ProcessId}.txt"); try { File.WriteAllText(st, ""); } catch { }
        var p = WinJobs.Ps(Path.Combine(inst, "Found-Work.ps1"), "-Root", root.TrimEnd('\\'), "-Top", t.TrimEnd('\\'), "-Status", st);
        if (p == null) { say(Lang.Tr("ما قدرت أبدأ.", "Couldn't start.")); return false; }
        int seen = 0; bool failed = false;
        while (true)
        {
            bool ended = p.WaitForExit(500);
            var lines = WinJobs.Read(st).Replace("\r", "").TrimStart('﻿').Split('\n', StringSplitOptions.RemoveEmptyEntries);
            for (; seen < lines.Length; seen++)
            {
                var parts = lines[seen].Split('|', 2); if (parts[0] == "FINISHED") continue;
                if (parts[0].Contains("failed", StringComparison.OrdinalIgnoreCase)) failed = true;
                say(Lang.En || parts.Length < 2 ? parts[0] : parts[1]);
            }
            if (ended || lines.Any(l => l.StartsWith("FINISHED|"))) break;
        }
        try { File.Delete(st); } catch { }
        return !failed;
    }
    /// what only the person can add after a repair (BIOS, free space): repair.ps1's checks that are not fine, one line each
    public static List<string> Rest(string root)
    {
        var rp = Path.Combine(root, "Tools", "GameLauncher", "repair.ps1"); if (!File.Exists(rp)) return new();
        var (_, o) = WinJobs.PsCommand($". {WinJobs.Q(rp)}; Get-RepairChecks {WinJobs.Q(root)} | Where-Object {{ -not $_.ok }} | ForEach-Object {{ {(Lang.En ? "\"$($_.en): $($_.dEn)\"" : "\"$($_.ar): $($_.dAr)\"")} }}", 120000, "found: Get-RepairChecks");
        return o.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x != "").ToList();
    }
    /// the copy's version now (Tools\oasis-version.txt)
    public static string VersionOf(string root) { try { return File.ReadAllText(Path.Combine(root, "Tools", "oasis-version.txt")).Trim(); } catch { return ""; } }
    /// the games open after the install or the repair (StartGames.exe kiosk, as Install.ps1)
    public static void OpenGames(string root)
    {
        var gl = Path.Combine(root, "Tools", "GameLauncher");
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(gl, "StartGames.exe")) { UseShellExecute = false, WorkingDirectory = gl, ArgumentList = { "kiosk" } }); }
        catch (Exception e) { Ui.Log("setup: open the games: " + e.Message); }
    }
}
