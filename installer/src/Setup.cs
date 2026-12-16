// Setup.exe at the top of the release zip: opens the setup, Oasis Play's own program (payload\Tools\GameLauncher\oasis-play.exe setup),
// the same setup as Linux and Settings; the Windows work stays in installer\Install-Steps.ps1, run hidden by it.
// Why an exe: Windows' Smart App Control blocks a .cmd that came from the internet ("Dangerous file extension from the web"),
// so on a PC with it on, Setup.cmd from the zip did not open at all. Setup.cmd stays for older updaters, which look for it.
// A copy sits in an installed PC's Tools\Setup: there it opens the games with Settings shown (an old "Oasis Play - Settings" icon).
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
        // -RunPs <file.ps1>: the setup's steps that need Windows' permission (Install-Steps.ps1), started as administrator through this exe so
        // Windows' box names Oasis Play, not PowerShell; hidden, and back when they are done
        if (args.Length == 2 && args[0] == "-RunPs" && File.Exists(args[1]))
        {
            var rp = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + args[1] + "\"")
            { UseShellExecute = false, CreateNoWindow = true };
            using (var p = Process.Start(rp)) { p.WaitForExit(); Environment.ExitCode = p.ExitCode; }
            return;
        }
        // the first install: Oasis Play's own setup (one look with the games and Settings); its install runs installer\Install-Steps.ps1
        // hidden, and that asks Windows' permission through this exe (-RunPs above), so nothing here needs to be administrator
        string gl0 = Path.Combine(Path.Combine(Path.Combine(here, "payload"), "Tools"), "GameLauncher"), app = Path.Combine(gl0, "oasis-play.exe");
        if (Array.IndexOf(args, "-Settings") < 0 && File.Exists(app) && File.Exists(Path.Combine(Path.Combine(here, "installer"), "Install-Steps.ps1")))
        {
            try
            {
                var ap = new ProcessStartInfo(app, "setup") { UseShellExecute = false, WorkingDirectory = gl0 };
                ap.EnvironmentVariables["OASIS_SETUP_TOP"] = here.TrimEnd('\\');
                Process.Start(ap);
            }
            catch (Exception e)
            {
                MessageBox.Show("The setup could not start: " + e.Message + "\n\nما قدر برنامج التثبيت يشتغل: " + e.Message,
                    "Oasis Play", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return;
        }
        // an installed PC (this copy in Tools\Setup, or -Settings: an old "Oasis Play - Settings" icon): Settings are a page of the games
        // window, so the games open (StartGames.exe, as the "Oasis Play" icon; updater\Start-Games.ps1 for an install from before it) with Settings shown
        string gl = Path.Combine(Path.GetDirectoryName(here.TrimEnd('\\')) ?? here, "GameLauncher");
        string startGames = Path.Combine(gl, "updater", "Start-Games.ps1"), startExe = Path.Combine(gl, "StartGames.exe");
        if (File.Exists(startExe) && File.Exists(Path.Combine(gl, "oasis-play.exe")))
        {
            Process.Start(new ProcessStartInfo(startExe, "-Settings home") { UseShellExecute = false, WorkingDirectory = gl });
            return;
        }
        if (File.Exists(startGames))
        {
            Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File \"" + startGames + "\" -Settings home")
            { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(startGames) });
            return;
        }
        // opened from inside the zip: Windows runs it alone from a temporary folder
        MessageBox.Show("Extract the zip first (right-click > Extract All), then open Setup.exe from the extracted folder.\n\n" +
            "فك الضغط أول (زر الفأرة اليمين ثم Extract All)، وبعدها شغّل Setup.exe من المجلد اللي طلع.",
            "Oasis Play", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
