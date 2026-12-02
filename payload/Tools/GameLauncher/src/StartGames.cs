// Desktop icons "Oasis Play - Admin" (full) and "Oasis Play" (locked):
// runs updater\Start-Games.ps1 (update check + waiting screen, then ES-DE) with no console window.
// Argument: full | kid (Just Play: locked, but ES-DE still shows Quit) | kiosk (ES-DE mode for this start). No argument = keep the current mode.
using System;
using System.Diagnostics;
using System.IO;

static class Program
{
    static void Main(string[] args)
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        string script = Path.Combine(dir, "updater", "Start-Games.ps1");
        string mode = args.Length > 0 && (args[0] == "full" || args[0] == "kid" || args[0] == "kiosk") ? " -Mode " + args[0] : "";
        var psi = new ProcessStartInfo("powershell.exe",
            "-NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File \"" + script + "\"" + mode)
        { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir };
        Process.Start(psi);
    }
}
