// Desktop icons "Oasis Play - Admin" (full) and "Oasis Play" (locked): the games at once.
// Oasis Play's own game browser (oasis-play.exe library --start, beside this file) is started straight away: no PowerShell in front of
// it any more. What updater\Start-Games.ps1 did before the games could be played (the newest saves, the emulators' updates and settings
// guard, Steam's guide button, "Who are you?", a new Oasis Play) now runs behind the games (linux\OasisPlay\Library\LibraryJobs.cs).
// An install still on ES-DE (no oasis-play.exe): updater\Start-Games.ps1 as before, with no console window.
// Arguments: full | kid | kiosk (ES-DE's mode, for an install still on ES-DE; the game browser has its own lock: a child's account);
// -Settings <section>: the games open with Settings shown on that section (the setup's Setup.exe -Settings).
// A games window open already: brought to the front, nothing more (the game browser checks it too, for two clicks at once).
// Tests: OASIS_TIMING=1 (its marks in %TEMP%\oasis-timing.txt, Timing.cs), OASIS_LIB_ARGS (more arguments for the game browser,
// e.g. --offscreen), OASIS_START_PS=1 (the old way through Start-Games.ps1).
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

static class Program
{
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);

    static void Main(string[] args)
    {
        Mark("StartGames.exe: running");
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        string browser = Path.Combine(dir, "oasis-play.exe");
        string mode = args.Length > 0 && (args[0] == "full" || args[0] == "kid" || args[0] == "kiosk") ? args[0] : "";
        string settings = "";
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-Settings" || args[i] == "--settings") settings = args[i + 1];
        if (settings != "" && !System.Text.RegularExpressions.Regex.IsMatch(settings, "^[a-z]+$")) settings = "home";
        if (!File.Exists(browser) || Environment.GetEnvironmentVariable("OASIS_START_PS") == "1") { Ps(dir, mode, settings); return; }
        if (FrontIfOpen()) { Mark("StartGames.exe: open already, brought to the front"); return; }
        // the Oasis Play folder (Tools\GameLauncher is two below it); a drive's top folder goes as E: (the game browser adds its \)
        string root = Path.GetFullPath(Path.Combine(dir, "..", "..")).TrimEnd('\\');
        string extra = Environment.GetEnvironmentVariable("OASIS_LIB_ARGS");   // (first: a test's own --root wins)
        string a = "library " + (string.IsNullOrEmpty(extra) ? "" : extra + " ") + "--root \"" + root + "\" --start";
        if (settings != "") a += " --settings " + settings;
        AllowSetForegroundWindow(-1);   // (started by the desktop: the games may come to the front)
        Process.Start(new ProcessStartInfo(browser, a) { UseShellExecute = false, WorkingDirectory = dir });
        Mark("StartGames.exe: game browser started");
    }

    /// the games window of a start before (its lock, LibraryJobs.cs StartOnce): to the front
    static bool FrontIfOpen()
    {
        Mutex m;
        if (!Mutex.TryOpenExisting(@"Local\OasisPlay-Games", out m)) return false;
        m.Dispose();
        try
        {
            foreach (var p in Process.GetProcessesByName("oasis-play"))
                if (p.MainWindowHandle != IntPtr.Zero && p.MainWindowTitle == "Oasis Play")
                { if (IsIconic(p.MainWindowHandle)) ShowWindow(p.MainWindowHandle, 9); SetForegroundWindow(p.MainWindowHandle); break; }
        }
        catch { }
        return true;
    }

    /// an install still on ES-DE (or OASIS_START_PS=1): updater\Start-Games.ps1, hidden
    static void Ps(string dir, string mode, string settings)
    {
        string script = Path.Combine(dir, "updater", "Start-Games.ps1");
        string a = "-NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File \"" + script + "\"";
        if (mode != "") a += " -Mode " + mode;
        if (settings != "") a += " -Settings " + settings;
        Process.Start(new ProcessStartInfo("powershell.exe", a) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir });
    }

    static void Mark(string what)
    {
        if (Environment.GetEnvironmentVariable("OASIS_TIMING") != "1") return;
        try
        {
            var me = Process.GetCurrentProcess();
            long unix = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
            File.AppendAllText(Path.Combine(Path.GetTempPath(), "oasis-timing.txt"), unix + "\t+" + (DateTime.Now - me.StartTime).TotalMilliseconds.ToString("0") + " ms\t" + me.Id + "\t" + what + "\n");
        }
        catch { }
    }
}