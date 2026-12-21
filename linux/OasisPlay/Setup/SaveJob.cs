// Settings' "Save" without a loading page. A choice (the picture, the quality, while you play, the frame counter, the achievements'
// sign-in) is written to its file at once and Settings close; what takes time runs here, behind the games:
//   Emulators(): the settings guard puts the choices into every emulator (Update-Emulators.ps1 -GuardOnly on Windows, "oasis-play guard"
//                on Linux: about two seconds). Before, one changed switch ran every install step, a look for new versions included (20 s).
//   Full():      the install steps, for what really needs them (a system added, another games folder, covers, Steam).
// A game picked meanwhile waits for it (Holds: LibraryJobs.cs), so it never starts on half-written settings; what fails is said (Say).
using System.Diagnostics;

namespace OasisPlay.Setup;

public static class SaveJob
{
    /// one at a time: the start's own settings guard too (LibraryJobs.EmuGuard)
    public static readonly object Gate = new();
    static int jobs, full; static volatile string? words;
    /// what a game waits for (null: nothing), and whether the install steps are running
    public static string? Holds => Volatile.Read(ref jobs) > 0 ? words ?? Checking : GuardElsewhere() ? Checking : null;
    public static bool FullRunning => Volatile.Read(ref full) > 0;
    static string Checking => Tr("جاري تجهيز الإعدادات …", "Checking the settings …");
    /// a word for the person (the games' notice, or Settings' own window), true: something went wrong
    public static Action<string, bool>? Say;
    /// the install steps ended (the games are read again)
    public static Action? Ended;

    /// the choices just written go into every emulator, behind the window
    public static void Emulators()
    {
        Interlocked.Increment(ref jobs);
        new Thread(() =>
        {
            bool ok = false; var sw = Stopwatch.StartNew();
            try { lock (Gate) { words = Checking; ok = Guard(); } }
            catch (Exception e) { Ui.Log("save: emulators: " + e.Message); }
            finally { words = null; Interlocked.Decrement(ref jobs); }
            Ui.Log($"save: the emulators' settings {(ok ? "are in" : "did NOT go in")} ({sw.ElapsedMilliseconds} ms)");
            if (!ok) Say?.Invoke(Tr("انحفظت اختياراتك، بس ما وصلت للمحاكيات. نجرّب مرة ثانية لحالنا أول ما تفتح Oasis Play", "Your choices are saved, but they did not reach the emulators. Oasis Play tries again by itself the next time it opens"), true);
        }) { IsBackground = true, Name = "save: emulators" }.Start();
    }

    /// true: it ran to its end and the choices are in
    static bool Guard()
    {
        if (GameSetting.TestStore != null && Environment.GetEnvironmentVariable("OASIS_SAVE_REAL") != "1") { Thread.Sleep(1500); return Environment.GetEnvironmentVariable("OASIS_SAVE_FAKE") != "fail"; }   // (a test: nothing of this PC's is touched)
        Process? p = OperatingSystem.IsWindows() ? WinJobs.Ps(Path.Combine(WinJobs.Tools, "GameLauncher", "updater", "Update-Emulators.ps1"), "-GuardOnly")
            : Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "guard", "--root", Paths.Root } });
        if (p == null) return false;
        if (!p.WaitForExit(5 * 60000)) { WinJobs.Stop(p); Ui.Log("save: the emulators' settings took over 5 minutes: stopped"); return false; }
        if (p.ExitCode != 0) Ui.Log($"save: the settings guard ended with {p.ExitCode}" + (p.ExitCode == 3 ? " (an emulator is open: it leaves them alone)" : ""));
        return p.ExitCode == 0;   // (1: something went wrong, 3: an emulator is open; the next start puts them in)
    }

    /// the install steps behind the games; run: them, to their end (null, or what went wrong); notes: what is still needed on this PC
    public static void Full(Func<Action<string>, string?> run, Func<List<string>> notes)
    {
        Interlocked.Increment(ref jobs); Interlocked.Increment(ref full); words = Tr("جاري تجهيز اللي غيّرته …", "Setting up what you changed …");
        Say?.Invoke(Tr("انحفظت، ونجهّز اللي غيّرته بالخلفية. تصفّح ألعابك، ونقول لك أول ما يخلص", "Saved. What you changed is being set up in the background; go on, you will be told when it is done"), false);
        new Thread(() =>
        {
            string? err; var sw = Stopwatch.StartNew(); var still = new List<string>();
            try
            {
                if (GameSetting.TestStore != null) { Thread.Sleep(3000); err = Environment.GetEnvironmentVariable("OASIS_SAVE_FAKE") == "fail" ? "test" : null; }   // (a test: nothing is installed)
                else { lock (Gate) err = run(s => words = s); still = notes(); }
            } catch (Exception e) { err = e.Message; }
            words = null; Interlocked.Decrement(ref full); Interlocked.Decrement(ref jobs);
            Ui.Log($"save: the install steps ended ({sw.ElapsedMilliseconds} ms){(err != null ? ": " + err : "")}");
            Ended?.Invoke();
            if (err != null) Say?.Invoke(Tr("ما كمل التجهيز: ", "The setup of your changes did not finish: ") + err.Trim(), true);
            else Say?.Invoke(Tr("✓ جاهز، كل اللي غيّرته صار شغّال", "✓ Ready: everything you changed is in place"), false);
            foreach (var n in still) Say?.Invoke(n, true);
        }) { IsBackground = false, Name = "save: install steps" }.Start();   // (not cut in the middle when the window goes)
    }

    // ---- Settings can be a program of their own beside the games (the desktop icon), with a guard of its own: Windows' holds a mutex while it
    // writes (Update-Emulators.ps1 Ensure-Settings), Linux' this file (Guard.Run)
    public static string LockFile => Path.Combine(Paths.Config, "guard.lock");
    static DateTime looked; static bool elsewhere;
    static bool GuardElsewhere()
    {
        if (!OperatingSystem.IsWindows() && !File.Exists(LockFile)) return false;
        if ((DateTime.Now - looked).TotalMilliseconds < 300) return elsewhere;
        looked = DateTime.Now;
        if (OperatingSystem.IsWindows())
        {
            elsewhere = false;
            try { if (Mutex.TryOpenExisting(@"Local\OasisPlayGuard", out var m)) using (m) { elsewhere = !m.WaitOne(0); if (!elsewhere) m.ReleaseMutex(); } } catch (AbandonedMutexException) { } catch { }
            return elsewhere;
        }
        try { using var f = new FileStream(LockFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None); elsewhere = false; } catch (IOException) { elsewhere = true; } catch { elsewhere = false; }
        return elsewhere;
    }

    /// a file written whole or not at all (a game reads it at the same time, the PC may turn off)
    public static void Write(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!); var t = file + ".new";
        File.WriteAllText(t, text, new System.Text.UTF8Encoding(false)); File.Move(t, file, true);
    }
}
