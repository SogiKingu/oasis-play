// Setup.exe at the top of the release zip: opens the setup window (installer\Install.ps1), like Setup.cmd.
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
    static void Main()
    {
        string here = AppDomain.CurrentDomain.BaseDirectory;
        string ps1 = Path.Combine(here, "installer", "Install.ps1");
        if (!File.Exists(ps1))
        {   // opened from inside the zip: Windows runs it alone from a temporary folder
            MessageBox.Show("Extract the zip first (right-click > Extract All), then open Setup.exe from the extracted folder.\n\n" +
                "فك الضغط أول (زر الفأرة اليمين ثم Extract All)، وبعدها شغّل Setup.exe من المجلد اللي طلع.",
                "Oasis Play", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var psi = new ProcessStartInfo("powershell.exe",
            "-NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File \"" + ps1 + "\"")
        { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = here };
        Process.Start(psi);
    }
}
