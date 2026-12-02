// GameLauncher.exe: runs Launch.ps1 with no console window and waits until the game ends,
// so Playnite can track play time on this process.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;

static class Program
{
    static string Quote(string a)
    {
        if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return a;
        return "\"" + a.Replace("\"", "\\\"") + "\"";
    }

    static int Main(string[] args)
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        var sb = new StringBuilder("-NoProfile -ExecutionPolicy Bypass -STA -File ");
        sb.Append(Quote(Path.Combine(dir, "Launch.ps1")));
        foreach (var a in args) { sb.Append(' '); sb.Append(Quote(a)); }

        var psi = new ProcessStartInfo("powershell.exe", sb.ToString())
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = dir
        };
        using (var p = Process.Start(psi))
        {
            p.WaitForExit();
            return p.ExitCode;
        }
    }
}
