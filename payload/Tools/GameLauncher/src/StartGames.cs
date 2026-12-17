// Desktop icons "Oasis Play - Admin" (full) and "Oasis Play" (locked): the games at once.
// Oasis Play's own game browser (oasis-play.exe library --start, beside this file) is started straight away: no PowerShell in front of
// it any more. What updater\Start-Games.ps1 did before the games could be played (the newest saves, the emulators' updates and settings
// guard, Steam's guide button, "Who are you?", a new Oasis Play) now runs behind the games (linux\OasisPlay\Library\LibraryJobs.cs).
// No oasis-play.exe (a broken copy): updater\Start-Games.ps1, with no console window, says how to get it back.
// Arguments: full | kid | kiosk (what older desktop icons pass; not used: the game browser has its own lock, a child's account);
// -Settings <section>: the games open with Settings shown on that section (the setup's Setup.exe -Settings);
// --at <system> --game-file <file>: the games open on that system and game (after an update);
// --no-apply: a downloaded update is not put in first (the apply step's own start of the games).
// A games window open already: brought to the front, nothing more (the game browser checks it too, for two clicks at once).
//
// A new Oasis Play downloaded behind the games (linux\OasisPlay\Setup\SelfUpdate.cs: <root>\Updates\oasis-play\<version>, pointed to by
// Updates\oasis-staged\ready.txt + dir.txt) goes in through this same program's apply step, never through the setup's pages:
//   StartGames.exe apply --root <root> [--wait <pid>] [--reopen [the games' arguments]]
// It runs from a copy outside Tools (Updates\oasis-play\apply\StartGames.exe), because Tools\GameLauncher\StartGames.exe is one of the files
// it replaces. It waits for <pid> (the games window) and for every program of Oasis Play's Tools folder to end, then puts the package's
// payload\Tools over Tools and its installer over Tools\Setup (Setup.exe beside it), a file only when it differs, moved from the download
// (the same drive: no copying); each file it replaces is moved to Updates\oasis-play\backup first, and any failure puts every one back
// (the update stays downloaded and is tried again, three times).
// Then Tools\oasis-version.txt, "What's new" once (Tools\whats-new-show.txt), and with --reopen the games again (the new StartGames.exe).
// After the games are open: the desktop icons (Tools\make-shortcuts.ps1), hidden, not waited for. The settings guard that runs behind the
// games at every start puts the emulators' new settings in and keeps Windows' Installed apps entry right (its version).
// When it takes longer than half a second and the games are to open again, a small line says so (bottom of the screen; no window
// otherwise). The games' own start (a click on the icon) with an update downloaded goes through the same step first.
// Tests: OASIS_TIMING=1 (its marks in %TEMP%\oasis-timing.txt, Timing.cs), OASIS_LIB_ARGS (more arguments for the game browser,
// e.g. --offscreen: the update's line is drawn off the screen too), OASIS_START_PS=1 (the old way through Start-Games.ps1),
// OASIS_APPLY_NO_SCRIPTS=1 (no desktop icons made after an update: a test copy must not touch this PC's desktop).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool DeleteFileW(string path);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryFullProcessImageNameW(IntPtr h, int flags, StringBuilder name, ref int size);

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "apply") return Apply(args);
        Mark("StartGames.exe: running");
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        string browser = Path.Combine(dir, "oasis-play.exe");
        string mode = args.Length > 0 && (args[0] == "full" || args[0] == "kid" || args[0] == "kiosk") ? args[0] : "";
        string settings = Opt(args, "-Settings"); if (settings == "") settings = Opt(args, "--settings");
        if (settings != "" && !System.Text.RegularExpressions.Regex.IsMatch(settings, "^[a-z]+$")) settings = "home";
        if (!File.Exists(browser) || Environment.GetEnvironmentVariable("OASIS_START_PS") == "1") { Ps(dir, mode, settings); return 0; }
        if (FrontIfOpen()) { Mark("StartGames.exe: open already, brought to the front"); return 0; }
        // the Oasis Play folder (Tools\GameLauncher is two below it); a drive's top folder goes as E: (the game browser adds its \)
        string root = Path.GetFullPath(Path.Combine(dir, "..", "..")).TrimEnd('\\');
        // a new version downloaded last time ("Later", or the games closed before it could go in): in first, seconds, then the games
        if (!Has(args, "--no-apply") && Pending(Slash(root)) != null && Handoff(root, args)) return 0;
        string extra = Environment.GetEnvironmentVariable("OASIS_LIB_ARGS");   // (first: a test's own --root wins)
        string a = "library " + (string.IsNullOrEmpty(extra) ? "" : extra + " ") + "--root \"" + root + "\" --start";
        if (settings != "") a += " --settings " + settings;
        string at = Opt(args, "--at"), gf = Opt(args, "--game-file");
        if (at != "") a += " --at \"" + at.Replace("\"", "") + "\"";
        if (gf != "") a += " --game-file \"" + gf.Replace("\"", "") + "\"";
        AllowSetForegroundWindow(-1);   // (started by the desktop: the games may come to the front)
        Process.Start(new ProcessStartInfo(browser, a) { UseShellExecute = false, WorkingDirectory = dir });
        Mark("StartGames.exe: game browser started");
        return 0;
    }

    static string Opt(string[] args, string name) { for (int i = 0; i + 1 < args.Length; i++) if (args[i] == name) return args[i + 1]; return ""; }
    static bool Has(string[] args, string name) { return Array.IndexOf(args, name) >= 0; }
    static string Slash(string root) { return root.Length == 2 && root[1] == ':' ? root + "\\" : root; }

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

    /// no game browser (or OASIS_START_PS=1): updater\Start-Games.ps1, hidden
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

    // =====================================================================================================================================
    // the update's apply step
    // =====================================================================================================================================
    static string ReadTrim(string f) { try { return File.Exists(f) ? File.ReadAllText(f).Trim() : ""; } catch { return ""; } }
    static Version Ver(string s) { s = (s ?? "").Trim().TrimStart('v'); if (s.IndexOf('.') < 0) s += ".0"; Version v; return Version.TryParse(s, out v) ? v : null; }
    static string logFile;
    static void Log(string m) { try { File.AppendAllText(logFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + m + "\r\n", Encoding.UTF8); } catch { } }

    /// a downloaded version that can go in: { version, the package's folder }, or null. The same version as this PC's is a repair
    /// (Check and fix's Update-OasisPlay.ps1 -Repair left it for the next start); an older one never goes in
    static string[] Pending(string root)
    {
        string st = Path.Combine(root, @"Updates\oasis-staged");
        string ver = ReadTrim(Path.Combine(st, "ready.txt")), top = ReadTrim(Path.Combine(st, "dir.txt")), have = ReadTrim(Path.Combine(root, @"Tools\oasis-version.txt"));
        if (ver == "" || top == "" || have == "" || !Directory.Exists(Path.Combine(top, @"payload\Tools"))) return null;
        Version nv = Ver(ver), hv = Ver(have);
        if (nv == null || hv == null || nv < hv) return null;
        return new[] { ver, top };
    }

    /// this program is one of the files replaced: its copy outside Tools does the apply step, and opens the games after it
    static bool Handoff(string root, string[] args)
    {
        try
        {
            string dir = Path.Combine(Slash(root), @"Updates\oasis-play\apply"); Directory.CreateDirectory(dir);
            string copy = Path.Combine(dir, "StartGames.exe");
            try { File.Copy(System.Reflection.Assembly.GetExecutingAssembly().Location, copy, true); } catch (IOException) { if (!File.Exists(copy)) throw; }   // (one running from there already: that copy)
            var a = new StringBuilder("apply --root \"" + root + "\" --wait " + Process.GetCurrentProcess().Id + " --reopen");
            foreach (var x in args) a.Append(" \"" + x.Replace("\"", "") + "\"");
            AllowSetForegroundWindow(-1);
            Process.Start(new ProcessStartInfo(copy, a.ToString()) { UseShellExecute = false, WorkingDirectory = dir });
            Mark("StartGames.exe: an update first (apply step started)");
            return true;
        }
        catch (Exception e) { logFile = Path.Combine(Slash(root), @"Tools\GameLauncher\updater\oasis-update.log"); Log("apply: could not start: " + e.Message); return false; }
    }

    static int Apply(string[] args)
    {
        Mark("apply: running");
        string root = Slash(Opt(args, "--root").Trim().Trim('"').TrimEnd('\\'));
        string tools = Path.Combine(root, "Tools");
        logFile = Path.Combine(tools, @"GameLauncher\updater\oasis-update.log");
        bool reopen = Has(args, "--reopen");
        // the games' own arguments (after --reopen): passed on to the new StartGames.exe
        var games = new List<string>(); int ri = Array.IndexOf(args, "--reopen");
        if (ri >= 0) for (int i = ri + 1; i < args.Length; i++) games.Add(args[i]);
        if (!Directory.Exists(tools)) return 1;

        // one apply step at a time (the games closed, then the icon clicked at once: the second waits, finds it done, opens the games)
        Mutex mx = null; bool mine = false;
        try { mx = new Mutex(false, @"Local\OasisPlay-Apply"); mine = mx.WaitOne(180000); } catch (AbandonedMutexException) { mine = true; } catch { }
        Line line = null;
        var watch = Stopwatch.StartNew();
        try
        {
            int wait; int.TryParse(Opt(args, "--wait"), out wait);
            if (wait > 0) try { using (var p = Process.GetProcessById(wait)) p.WaitForExit(60000); } catch { }
            Mark("apply: the games are closed");
            string[] pend = Pending(root);
            if (pend != null)
            {
                if (reopen) line = Line.After(500);
                if (!ToolsFree(tools, 20000)) Log("Oasis Play " + pend[0] + ": not put in now, a program of Tools is still open (tried again next time)");
                else ApplyFiles(root, tools, pend[0], pend[1]);
            }
        }
        catch (Exception e) { Log("apply: " + e.Message); }
        finally { if (mine) try { mx.ReleaseMutex(); } catch { } }
        Mark("apply: done (" + watch.ElapsedMilliseconds + " ms)");
        if (reopen)
        {
            // the games again: the new StartGames.exe (it does not try the update again: --no-apply)
            try
            {
                var a = new StringBuilder("--no-apply");
                foreach (var x in games) a.Append(" \"" + x.Replace("\"", "") + "\"");
                string sg = Path.Combine(tools, @"GameLauncher\StartGames.exe");
                AllowSetForegroundWindow(-1);
                Process.Start(new ProcessStartInfo(sg, a.ToString()) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(sg) });
                Mark("apply: the games started again");
            }
            catch (Exception e) { Log("apply: the games did not open again: " + e.Message); }
        }
        // the line (shown when all this took over half a second) stays until the games' window is up: the first start of a new 100 MB
        // game browser waits for Windows' file check (1-2 s), with nothing else on the screen
        if (line != null) line.Done(() => GamesUp(tools), 6000);
        // after the games are open, never waited for: what is left of the download and of an earlier backup; the desktop icons
        Cleanup(root);
        if (applied && Environment.GetEnvironmentVariable("OASIS_APPLY_NO_SCRIPTS") != "1")
            try
            {
                var ps = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + Path.Combine(tools, "make-shortcuts.ps1") + "\"") { UseShellExecute = false, CreateNoWindow = true };
                using (var p = Process.Start(ps)) { try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { } }
            }
            catch (Exception e) { Log("apply: desktop icons: " + e.Message); }
        if (line != null) line.Wait();
        return 0;
    }
    static bool applied;

    /// nothing of Oasis Play's Tools folder still running (its programs: the game browser, GameLauncher.exe with a game, Setup.exe)
    static bool ToolsFree(string tools, int ms)
    {
        string pre = Path.GetFullPath(tools).TrimEnd('\\') + "\\"; int me = Process.GetCurrentProcess().Id;
        var sw = Stopwatch.StartNew();
        while (true)
        {
            string busy = null;
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    if (p.Id == me || p.Id <= 4) continue;
                    IntPtr h = OpenProcess(0x1000, false, p.Id); if (h == IntPtr.Zero) continue;   // (PROCESS_QUERY_LIMITED_INFORMATION)
                    try { var sb = new StringBuilder(1024); int n = sb.Capacity; if (QueryFullProcessImageNameW(h, 0, sb, ref n) && sb.ToString().StartsWith(pre, StringComparison.OrdinalIgnoreCase)) { busy = sb.ToString(); break; } }
                    finally { CloseHandle(h); }
                }
            if (busy == null) return true;
            if (sw.ElapsedMilliseconds > ms) { Log("apply: still open: " + busy); return false; }
            Thread.Sleep(200);
        }
    }

    /// the games' window is up: a game browser of this Tools folder with a window (or running for 1.5 s: its window may not count as
    /// a main window, e.g. a test's off the screen)
    static DateTime gamesSeen = DateTime.MinValue;
    static bool GamesUp(string tools)
    {
        string pre = Path.GetFullPath(tools).TrimEnd('\\') + "\\";
        foreach (var p in Process.GetProcessesByName("oasis-play"))
            using (p)
            {
                IntPtr h = OpenProcess(0x1000, false, p.Id); if (h == IntPtr.Zero) continue;
                try
                {
                    var sb = new StringBuilder(1024); int n = sb.Capacity;
                    if (!QueryFullProcessImageNameW(h, 0, sb, ref n) || !sb.ToString().StartsWith(pre, StringComparison.OrdinalIgnoreCase)) continue;
                    if (gamesSeen == DateTime.MinValue) gamesSeen = DateTime.Now;
                    if (p.MainWindowHandle != IntPtr.Zero || (DateTime.Now - gamesSeen).TotalMilliseconds > 1500) return true;
                }
                finally { CloseHandle(h); }
            }
        return false;
    }

    /// the package's files over the program's: only what differs, each replaced file kept in Updates\oasis-play\backup; a failure puts all back
    static void ApplyFiles(string root, string tools, string ver, string top)
    {
        string have = ReadTrim(Path.Combine(tools, "oasis-version.txt"));
        string upd = Path.Combine(root, @"Updates\oasis-play"), backup = Path.Combine(upd, "backup");
        string st = Path.Combine(root, @"Updates\oasis-staged");
        Directory.CreateDirectory(upd);
        // the backup of the update before: out of the way now (deleted after the games are open again)
        if (Directory.Exists(backup)) try { Directory.Move(backup, backup + "-old-" + DateTime.Now.Ticks); } catch { }
        var done = new List<string[]>();   // { the file in Tools, its old copy in backup (null: a new file), the file in the download }
        int same = 0; long bytes = 0; var sw = Stopwatch.StartNew();
        // the files found the same behind the games (SelfUpdate.cs SameList): skipped while the PC's copy still has that size and time
        var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try { foreach (var l in File.ReadAllLines(Path.Combine(st, "same.txt"))) { var p = l.Split('\t'); if (p.Length == 3) known[p[0]] = p[1] + "\t" + p[2]; } } catch { }
        string topFull = Path.GetFullPath(top).TrimEnd('\\');
        try
        {
            var pairs = new List<string[]> { new[] { Path.Combine(top, @"payload\Tools"), tools }, new[] { Path.Combine(top, "installer"), Path.Combine(tools, "Setup") } };
            foreach (var pr in pairs)
            {
                if (!Directory.Exists(pr[0])) continue;
                string src = Path.GetFullPath(pr[0]).TrimEnd('\\');
                foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                    if (Put(f, Path.Combine(pr[1], f.Substring(src.Length + 1)), root, backup, done, ref bytes, Known(known, topFull, f))) { } else same++;
            }
            string sx = Path.Combine(top, "Setup.exe");   // (the full setup puts it beside the settings window: Install-Steps.ps1)
            if (File.Exists(sx)) { if (!Put(sx, Path.Combine(tools, @"Setup\Setup.exe"), root, backup, done, ref bytes, Known(known, topFull, Path.GetFullPath(sx)))) same++; }
            File.WriteAllText(Path.Combine(tools, "oasis-version.txt"), ver + "\r\n", Encoding.ASCII);
            Version nv = Ver(ver), hv = Ver(have);
            if (nv != null && hv != null && nv > hv) File.WriteAllText(Path.Combine(tools, "whats-new-show.txt"), have + "|" + ver + "\r\n", Encoding.ASCII);   // (the games' notice: "What's new", once)
            applied = true;
            Log("Oasis Play " + ver + " put in place (was " + have + "): " + done.Count + " files replaced or added (" + (bytes / 1048576.0).ToString("0.0") + " MB), " + same + " the same, " + sw.ElapsedMilliseconds + " ms; the old ones in Updates\\oasis-play\\backup");
            try { Directory.Delete(st, true); } catch (Exception e) { Log("apply: the download's pointer stays: " + e.Message); }
        }
        catch (Exception e)
        {
            Log("Oasis Play " + ver + ": putting it in failed at " + putting + " (" + e.Message + "): every file put back as it was");
            for (int i = done.Count - 1; i >= 0; i--)
                try
                {
                    if (File.Exists(done[i][0])) { if (!File.Exists(done[i][2])) File.Move(done[i][0], done[i][2]); else File.Delete(done[i][0]); }   // (the new one back into the download)
                    if (done[i][1] != null) File.Move(done[i][1], done[i][0]);
                }
                catch (Exception r) { Log("   could not put back " + done[i][0] + ": " + r.Message); }
            // tried again at the next close or start; three failures in a row: the download goes (it comes again, fresh)
            int tries = 0; int.TryParse(ReadTrim(Path.Combine(st, "tries.txt")), out tries); tries++;
            try { if (tries >= 3) { Directory.Delete(st, true); Log("   three tries: the download is dropped, it comes again"); } else File.WriteAllText(Path.Combine(st, "tries.txt"), tries.ToString()); } catch { }
        }
    }
    static string Known(Dictionary<string, string> known, string topFull, string f)
    {
        string v; return f.StartsWith(topFull + "\\", StringComparison.OrdinalIgnoreCase) && known.TryGetValue(f.Substring(topFull.Length + 1), out v) ? v : null;
    }
    /// one file: true when it was put in (it differed or was missing). sameAs: "<size>\t<ticks>" of the PC's copy when it was found the same
    static string putting = "";
    static bool Put(string src, string dest, string root, string backup, List<string[]> done, ref long bytes, string sameAs)
    {
        putting = dest; var si = new FileInfo(src); var di = new FileInfo(dest); long len = si.Length;   // (read before the move: a FileInfo reads lazily, and for a file new on this PC nothing read it before File.Move, so its size was asked of a file gone: every update adding a file failed and was put back)
        if (di.Exists && sameAs != null && sameAs == di.Length + "\t" + di.LastWriteTimeUtc.Ticks) return false;
        if (di.Exists && di.Length == si.Length && SameBytes(src, dest)) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        string bk = null;
        if (di.Exists)
        {
            bk = Path.Combine(backup, Path.GetFullPath(dest).Substring(Path.GetFullPath(root).TrimEnd('\\').Length + 1));
            Directory.CreateDirectory(Path.GetDirectoryName(bk));
            if ((di.Attributes & FileAttributes.ReadOnly) != 0) di.Attributes &= ~FileAttributes.ReadOnly;
            File.Move(dest, bk);
        }
        done.Add(new[] { dest, bk, src });
        // moved, not copied: the download's folder is on the same drive (Updates beside Tools), so even the 100 MB game browser goes in at
        // once; the folder is deleted after anyway (a rollback moves it back there)
        File.Move(src, dest);
        DeleteFileW(dest + ":Zone.Identifier");   // (no "from the internet" mark: Smart App Control and PowerShell ask about marked files; the setup's Unblock-File)
        bytes += len;
        return true;
    }
    static bool SameBytes(string a, string b)
    {
        try
        {
            using (var fa = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
            using (var fb = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
            {
                byte[] x = new byte[1 << 16], y = new byte[1 << 16];
                while (true)
                {
                    int n = fa.Read(x, 0, x.Length), m = 0;
                    while (m < n) { int k = fb.Read(y, m, n - m); if (k == 0) return false; m += k; }
                    if (n == 0) return fb.ReadByte() < 0;
                    for (int i = 0; i < n; i++) if (x[i] != y[i]) return false;
                }
            }
        }
        catch { return false; }
    }
    /// what is left: the download that went in (its folder), backups of updates before this one
    static void Cleanup(string root)
    {
        string upd = Path.Combine(root, @"Updates\oasis-play");
        try
        {
            if (!Directory.Exists(upd)) return;
            string staged = ReadTrim(Path.Combine(root, @"Updates\oasis-staged\ready.txt"));
            foreach (var d in Directory.GetDirectories(upd))
            {
                string n = Path.GetFileName(d);
                if (n == "apply" || n == "backup" || (staged != "" && n == staged)) continue;   // (a download still waiting to go in stays)
                try { Directory.Delete(d, true); } catch { }
            }
        }
        catch { }
    }

    /// the small line while an update goes in before the games open again: shown only when it takes longer than half a second
    sealed class Line
    {
        Form form; readonly ManualResetEvent shown = new ManualResetEvent(false), end = new ManualResetEvent(false); Thread t; volatile bool cancel;
        public static Line After(int ms)
        {
            var l = new Line();
            l.t = new Thread(() =>
            {
                if (l.end.WaitOne(ms) || l.cancel) return;
                bool en = false; try { en = ReadTrim(Path.Combine(Path.GetDirectoryName(logFile), @"..\..\language.txt")) == "en"; } catch { }
                string extra = Environment.GetEnvironmentVariable("OASIS_LIB_ARGS") ?? "";
                bool away = extra.Contains("--offscreen");   // (a test: drawn off the screen, never on this PC's screen)
                var f = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, TopMost = !away, StartPosition = FormStartPosition.Manual, BackColor = Color.FromArgb(17, 19, 24), Width = 460, Height = 64, Opacity = 0.96 };
                var lb = new Label { Dock = DockStyle.Fill, ForeColor = Color.FromArgb(244, 241, 236), TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 13f),
                    Text = en ? "Updating Oasis Play …" : "جاري تحديث Oasis Play …", RightToLeft = en ? RightToLeft.No : RightToLeft.Yes };
                f.Controls.Add(lb);
                var wa = Screen.PrimaryScreen.WorkingArea;
                f.Location = away ? new Point(-20000, -20000) : new Point(wa.Left + (wa.Width - f.Width) / 2, wa.Bottom - f.Height - 60);
                l.form = f; f.Shown += (s, e) => { l.shown.Set(); if (l.cancel) f.Close(); };   // (done while it was coming up: it goes at once)
                Application.Run(f);
            });
            l.t.IsBackground = true; l.t.SetApartmentState(ApartmentState.STA); l.t.Start();
            return l;
        }
        /// the line goes once up() says so (the games' window is there), or after maxMs
        public void Done(Func<bool> up, int maxMs)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < maxMs) { try { if (up()) break; } catch { break; } Thread.Sleep(100); }
            Mark("apply: the line goes (" + (shown.WaitOne(0) ? "it was shown" : "it was not needed") + ")");
            cancel = true; end.Set();
            if (form == null || !shown.WaitOne(0)) return;   // (not shown yet: its Shown closes it)
            try { form.BeginInvoke(new Action(() => form.Close())); } catch { }
        }
        public void Wait() { try { t.Join(3000); } catch { } }
    }
}
