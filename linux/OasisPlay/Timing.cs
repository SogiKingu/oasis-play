// OASIS_TIMING=1: how long Oasis Play takes to open, as marks in one file (Windows %TEMP%\oasis-timing.txt, Linux $TMPDIR or /tmp).
// Each line: the clock in ms (Unix time, so the marks of several programs line up), ms since this program started, its pid, what.
// StartGames.exe and Start-Games.ps1 write their marks into the same file.
namespace OasisPlay;

public static class Timing
{
    public static readonly bool On = Environment.GetEnvironmentVariable("OASIS_TIMING") == "1";
    public static string File => Path.Combine(Path.GetTempPath(), "oasis-timing.txt");
    static readonly DateTime started = Started();
    static DateTime Started() { try { return System.Diagnostics.Process.GetCurrentProcess().StartTime; } catch { return DateTime.Now; } }
    static readonly HashSet<string> once = new();

    public static void Mark(string what)
    {
        if (!On) return;
        var now = DateTime.Now;
        try { lock (once) System.IO.File.AppendAllText(File, $"{DateTimeOffset.Now.ToUnixTimeMilliseconds()}\t+{(now - started).TotalMilliseconds:0} ms\t{Environment.ProcessId}\t{what}\n"); } catch { }
    }
    /// a mark written only the first time (the first frame drawn)
    public static void Once(string what) { if (!On) return; lock (once) if (!once.Add(what)) return; Mark(what); }
}
