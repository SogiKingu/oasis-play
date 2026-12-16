// Settings inside the games window on Windows: the page is C#, and the work that only Windows does keeps running in the PowerShell
// scripts that already do it (Install-Steps.ps1, cloud-sync.ps1, import-saves.ps1, Update-Emulators.ps1, Open-Rpcn.ps1 ...). They run
// hidden (no console flashing up over the games) and say what happened through their status files or their exit code, read here.
// Also: a folder or a web page opened the Windows way (Explorer), xdg-open on Linux.
using System.Diagnostics;

namespace OasisPlay.Setup;

public static class WinJobs
{
    public static string Tools => Path.Combine(Paths.Root, "Tools");

    static ProcessStartInfo Info(string script, IEnumerable<string> args, bool redirect)
    {
        var psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(script)! };
        if (redirect) { psi.RedirectStandardOutput = true; psi.RedirectStandardError = true; psi.StandardOutputEncoding = System.Text.Encoding.UTF8; }
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-STA", "-WindowStyle", "Hidden", "-File", script }.Concat(args)) psi.ArgumentList.Add(a);
        return psi;
    }

    /// a script started hidden, not waited for (a window it makes itself still shows: uninstall.ps1, the emulator Open-Rpcn.ps1 starts);
    /// null when it is not there or did not start
    public static Process? Ps(string script, params string[] args)
    {
        if (!File.Exists(script)) { Ui.Log("ps: not there: " + script); return null; }
        try { var p = Process.Start(Info(script, args, false)); Ui.Log($"ps: {Path.GetFileName(script)} {string.Join(' ', args)} (pid {p?.Id})"); return p; }
        catch (Exception e) { Ui.Log($"ps: {Path.GetFileName(script)}: {e.Message}"); return null; }
    }

    /// a script run to its end (or stopped with everything it started after timeoutMs): its exit code (-1: not there, did not start,
    /// took too long) and what it printed
    public static (int code, string output) PsWait(string script, int timeoutMs, params string[] args)
    {
        if (!File.Exists(script)) { Ui.Log("ps: not there: " + script); return (-1, ""); }
        return RunWait(Info(script, args, true), timeoutMs, $"{Path.GetFileName(script)} {string.Join(' ', args)}");
    }

    /// a few lines of PowerShell run to their end, hidden (a script dot-sourced for one of its functions, as Settings' Check and fix
    /// reads repair.ps1's Get-RepairChecks): its exit code (-1: did not start or took too long) and what it printed (UTF-8)
    public static (int code, string output) PsCommand(string command, int timeoutMs, string label)
    {
        var psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8, WorkingDirectory = Directory.Exists(Tools) ? Tools : Path.GetTempPath() };   // (the setup: no Tools yet)
        foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-EncodedCommand", Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes("[Console]::OutputEncoding = [Text.Encoding]::UTF8; " + command)) }) psi.ArgumentList.Add(a);
        return RunWait(psi, timeoutMs, label);
    }
    /// a quoted PowerShell string ('...', its own quotes doubled)
    public static string Q(string s) => "'" + s.Replace("'", "''") + "'";

    static (int code, string output) RunWait(ProcessStartInfo psi, int timeoutMs, string label)
    {
        try
        {
            using var p = Process.Start(psi)!;
            var o = p.StandardOutput.ReadToEndAsync(); _ = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs)) { Stop(p); Ui.Log($"ps: {label} took too long, stopped"); return (-1, ""); }
            p.WaitForExit(); var output = o.Wait(2000) ? o.Result : "";
            Ui.Log($"ps: {label} -> {p.ExitCode}");
            return (p.ExitCode, output);
        }
        catch (Exception e) { Ui.Log($"ps: {label}: {e.Message}"); return (-1, ""); }
    }

    /// a job stopped with everything it started (rclone waiting for the browser too)
    public static void Stop(Process? p) { try { if (p is { HasExited: false }) p.Kill(true); } catch { } }

    /// a text file another program is writing: "" while it is not there or half written
    public static string Read(string f) { try { using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var r = new StreamReader(s); return r.ReadToEnd(); } catch { return ""; } }

    /// an emulator opened on its online sign-in (Windows: Tools\Setup\Open-Rpcn.ps1 / Open-Nextendo.ps1 open RPCS3's RPCN window or Lichii's
    /// Multiplayer page for the person, as the PowerShell Settings does); kind: rpcs3 or lichii
    public static void OpenOnline(string kind, string exe) =>
        Ps(Path.Combine(Tools, "Setup", kind == "rpcs3" ? "Open-Rpcn.ps1" : "Open-Nextendo.ps1"), "-Exe", exe);

    /// a folder in Explorer (made first), a web page or a file in its own program; Linux: xdg-open
    public static void Open(string what)
    {
        try
        {
            bool web = what.StartsWith("http://") || what.StartsWith("https://");
            if (!OperatingSystem.IsWindows()) { Process.Start(new ProcessStartInfo("xdg-open") { UseShellExecute = false, ArgumentList = { what } }); return; }
            if (!web && Directory.Exists(what)) { Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = false, ArgumentList = { what } }); return; }
            Process.Start(new ProcessStartInfo(what) { UseShellExecute = true });
        }
        catch (Exception e) { Ui.Log("open: " + what + ": " + e.Message); }
    }
}

/// Windows: Settings' "Save" as the PowerShell Settings does it: the selection in %TEMP%\emu-setup-selection.json, Install-Steps.ps1 -Modify
/// run hidden, and its status file (%TEMP%\emu-setup-status.txt: "<n>|<en>|<ar>[|<detail en>|<detail ar>|<percent>]", "done",
/// "error|<en>|<ar>") and log (the same name, .log) read every 0.7 s
public class WinSave
{
    public static string StatusFile => Path.Combine(Path.GetTempPath(), "emu-setup-status.txt");
    public static string SelFile => Path.Combine(Path.GetTempPath(), "emu-setup-selection.json");
    static string LogFile => Path.ChangeExtension(StatusFile, ".log");
    readonly System.Text.Json.Nodes.JsonObject sel; readonly List<string> args; readonly string? script;
    public event Action<int, string>? Step;   // the step and its text in the window's language
    public event Action<string>? Detail;      // a download's "how much came down", "" when none
    public event Action<string>? Tail;        // the log's last lines
    /// script: Install-Steps.ps1 to run (the first install: the setup's own, installer\Install-Steps.ps1), else the installed one
    public WinSave(System.Text.Json.Nodes.JsonObject selection, List<string> arguments, string? script = null) { sel = selection; args = arguments; this.script = script; }

    /// the selection as written (for the test: compared with what Install.ps1 writes)
    public static void Write(System.Text.Json.Nodes.JsonObject sel, string file) =>
        File.WriteAllText(file, sel.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }), new System.Text.UTF8Encoding(false));

    /// null when done, else what went wrong (in the window's language)
    public string? Run()
    {
        var steps = script ?? Path.Combine(WinJobs.Tools, "Setup", "Install-Steps.ps1");
        if (!File.Exists(steps)) return Tr("ما لقيت برنامج الحفظ (Install-Steps.ps1) في مجلد Oasis Play. شغّل \"افحص وصلّح\".", "Couldn't find the save program (Install-Steps.ps1) in the Oasis Play folder. Run \"Check and fix\".");
        try { File.Delete(StatusFile); File.Delete(LogFile); } catch { }
        Write(sel, SelFile);
        var p = WinJobs.Ps(steps, args.ToArray()); if (p == null) return Tr("ما قدرت أبدأ الحفظ.", "Couldn't start the save.");
        string last = "", lastStep = "", lastDetail = "", lastTail = "";
        while (true)
        {
            bool ended = p.WaitForExit(700);
            var raw = WinJobs.Read(StatusFile).Trim(); var s = raw.Split('|');
            var tail = string.Join("\n", WinJobs.Read(LogFile).Replace("\r", "").TrimStart('\uFEFF').Split('\n').Where(l => l != "").TakeLast(14));
            if (tail != lastTail) { lastTail = tail; Tail?.Invoke(tail); }
            if (raw != "" && raw != last)
            {
                last = raw;
                if (s[0] == "done") return null;
                if (s[0] == "error") return s.Length > 2 ? (Lang.En ? s[1] : s[2]) : s.Length > 1 ? s[1] : "?";
                if (int.TryParse(s[0], out var n) && s.Length >= 3)
                {
                    var key = $"{n}|{s[1]}"; if (key != lastStep) { lastStep = key; lastDetail = ""; Step?.Invoke(n, Lang.En ? s[1] : s[2]); }
                    var d = s.Length >= 5 ? (Lang.En ? s[3] : s[4]) : ""; if (d != lastDetail) { lastDetail = d; Detail?.Invoke(d); }
                }
            }
            if (ended)
            {
                var end = WinJobs.Read(StatusFile).Trim().Split('|');   // (its last word, written just before it ended)
                if (end[0] == "done") return null;
                if (end[0] == "error") return end.Length > 2 ? (Lang.En ? end[1] : end[2]) : end.Length > 1 ? end[1] : "?";
                return Tr($"الحفظ وقف قبل ما يخلص (رقم {p.ExitCode}).", $"The save stopped before it finished (code {p.ExitCode}).");
            }
        }
    }
}
