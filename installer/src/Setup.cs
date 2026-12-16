// Setup.exe at the top of the release zip: opens the setup window. Since 0.27 the first install is Oasis Play's own program, the same
// setup as Linux and Settings (payload\Tools\GameLauncher\oasis-play.exe setup; the Windows work stays in installer\*.ps1, run hidden by
// it); the PowerShell window (installer\Install.ps1, like Setup.cmd) when that program is not in the zip, can't start, or OASIS_SETUP_PS=1.
// Why an exe: Windows' Smart App Control blocks a .cmd that came from the internet ("Dangerous file extension from the web"),
// so on a PC with it on, Setup.cmd from the zip did not open at all. Setup.cmd stays for older updaters, which look for it.
// Built by installer\src\Build-Exes.ps1 (release.yml: on GitHub, then signed), which adds the product name and version.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("Oasis Play Setup")]
[assembly: AssemblyDescription("Opens the Oasis Play setup")]

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        string here = AppDomain.CurrentDomain.BaseDirectory;
        // the release zip (installer\Install.ps1), or a copy in an installed Tools\Setup (Install.ps1 beside it): there the desktop's
        // "Oasis Play - Settings" opens it with -Settings, so no PowerShell window or icon shows on the way
        string ps1 = Path.Combine(here, "installer", "Install.ps1");
        if (!File.Exists(ps1) && File.Exists(Path.Combine(here, "Install.ps1"))) ps1 = Path.Combine(here, "Install.ps1");
        // -RunPs <file.ps1>: the setup's steps that need Windows' permission (Install-Steps.ps1), started as administrator through this exe so
        // Windows' box names Oasis Play, not PowerShell; hidden, and back when they are done
        if (args.Length == 2 && args[0] == "-RunPs" && File.Exists(args[1]))
        {
            var rp = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + args[1] + "\"")
            { UseShellExecute = false, CreateNoWindow = true };
            using (var p = Process.Start(rp)) { p.WaitForExit(); Environment.ExitCode = p.ExitCode; }
            return;
        }
        // -Settings (an old "Oasis Play - Settings" icon, or anything else that still asks for Settings on an installed PC): Settings are a
        // page of the games window now, so the games open (updater\Start-Games.ps1, as the "Oasis Play" icon) with Settings shown;
        // Install.ps1 is only the first install
        // (StartGames.exe: the games at once, no PowerShell in front; Start-Games.ps1 for an install from before it could)
        string gl = Path.Combine(Path.GetDirectoryName(here.TrimEnd('\\')) ?? here, "GameLauncher");
        string startGames = Path.Combine(gl, "updater", "Start-Games.ps1"), startExe = Path.Combine(gl, "StartGames.exe");
        if (Array.IndexOf(args, "-Settings") >= 0 && File.Exists(startExe) && File.Exists(Path.Combine(gl, "oasis-play.exe")))
        {
            Process.Start(new ProcessStartInfo(startExe, "-Settings home") { UseShellExecute = false, WorkingDirectory = gl });
            return;
        }
        if (Array.IndexOf(args, "-Settings") >= 0 && File.Exists(startGames))
        {
            Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File \"" + startGames + "\" -Settings home")
            { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(startGames) });
            return;
        }
        string extra = "";
        foreach (string a in args) if (a == "-Settings" || a == "-FromGames") extra += " " + a;   // (only the switches it knows)
        // the first install: Oasis Play's own setup (one look with the games and Settings); its install still runs installer\Install-Steps.ps1
        // hidden, and that asks Windows' permission through this exe (-RunPs above), so nothing here needs to be administrator
        string gl0 = Path.Combine(Path.Combine(Path.Combine(here, "payload"), "Tools"), "GameLauncher"), app = Path.Combine(gl0, "oasis-play.exe");
        if (extra == "" && File.Exists(app) && File.Exists(Path.Combine(Path.Combine(here, "installer"), "Install-Steps.ps1")) && Environment.GetEnvironmentVariable("OASIS_SETUP_PS") != "1")
        {
            try
            {
                var ap = new ProcessStartInfo(app, "setup") { UseShellExecute = false, WorkingDirectory = gl0 };
                ap.EnvironmentVariables["OASIS_SETUP_TOP"] = here.TrimEnd('\\');
                Process.Start(ap);
                return;
            }
            catch { }   // (blocked or broken: the PowerShell window below, as before)
        }
        if (!File.Exists(ps1))
        {   // opened from inside the zip: Windows runs it alone from a temporary folder
            MessageBox.Show("Extract the zip first (right-click > Extract All), then open Setup.exe from the extracted folder.\n\n" +
                "فك الضغط أول (زر الفأرة اليمين ثم Extract All)، وبعدها شغّل Setup.exe من المجلد اللي طلع.",
                "Oasis Play", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var psi = new ProcessStartInfo("powershell.exe",
            "-NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File \"" + ps1 + "\"" + extra)
        { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = here };
        Process.Start(psi);
    }
}
