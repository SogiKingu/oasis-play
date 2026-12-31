// Oasis Play updates itself from its releases:
//   Check (in the background when Oasis Play opens, once a day): a newer release than Tools/oasis-version.txt -> its package downloaded,
//          checked (size, sha256) and unpacked. Linux: oasis-play, libSDL3.so.0, CHANGELOG.md into <root>/Updates/oasis-staged.
//          Windows: the release zip into <root>\Updates\oasis-play\<version>, Updates\oasis-staged pointing to it; it goes in through
//          StartGames.exe apply (StartApply) when the games close or before they open, in seconds, no setup pages
//          (Update-OasisPlay.ps1 stays for the PowerShell Settings, Check and fix's -Repair and Start-Games.ps1)
//   Install (Linux: once the games have closed, Start.ApplyAfter, or when Oasis Play opens, before anything else): the new program goes in (a running program can be replaced on Linux by
//          renaming over it), then it starts itself again; saves, settings and this PC's choices are not touched
//   WhatsNew: what is new, once, from the package's CHANGELOG (the Arabic part of each newer version); any button closes it
// A program built by hand (version 0.0.0, no Tools/oasis-version.txt) is never updated, and neither is a developer's copy
// (Tools/oasis-dev.txt: the PC Oasis Play is made on, fed new builds by hand; it never asks GitHub for a newer Oasis Play).
using System.Diagnostics;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace OasisPlay.Setup;

public static class SelfUpdate
{
    static string Tools => Path.Combine(Paths.Root, "Tools");
    static string VerFile => Path.Combine(Tools, "oasis-version.txt");
    static string Stage => Path.Combine(Paths.Root, "Updates", "oasis-staged");
    public static string FlagFile => Path.Combine(Tools, "whats-new-show.txt");
    const string Repo = "SogiKingu/oasis-play";
    /// (Windows: the log Update-OasisPlay.ps1 and the apply step write, Tools\GameLauncher\updater\oasis-update.log)
    static void Log(string m)
    {
        var f = OperatingSystem.IsWindows() ? Path.Combine(Tools, "GameLauncher", "updater", "oasis-update.log") : Path.Combine(Tools, "oasis-update.log");
        try { File.AppendAllText(f, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {m}{(OperatingSystem.IsWindows() ? "\r\n" : "\n")}"); } catch { }
        Ui.Log("update: " + m);
    }

    /// this program's version (the release build sets it; a build by hand is 0.0.0)
    public static string Version => Regex.Replace(Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0", @"\+.*$", "");
    public static bool IsRelease => Version != "0.0.0";
    /// a developer's copy (Tools/oasis-dev.txt): no update is looked for, downloaded or put in, whatever oasis-version.txt says
    public static bool DevCopy => File.Exists(Path.Combine(Tools, "oasis-dev.txt"));
    static Version? V(string s) { s = s.Trim().TrimStart('v'); if (!s.Contains('.')) s += ".0"; return System.Version.TryParse(s, out var v) ? v : null; }

    /// this PC's version (Tools/oasis-version.txt; "" on a PC not installed from a release)
    public static string Have { get { try { return File.Exists(VerFile) ? File.ReadAllText(VerFile).Trim() : ""; } catch { return ""; } } }
    /// a newer version already downloaded (it goes in the next time Oasis Play opens, or now from Settings); null when none
    public static string? Staged()
    {
        try
        {
            var r = Path.Combine(Stage, "ready.txt"); if (DevCopy || !File.Exists(r)) return null; var v = File.ReadAllText(r).Trim();
            if (OperatingSystem.IsWindows() && StagedDir() == null) return null;   // (Windows: the pointer's package folder must be there)
            return V(v) is { } nv && V(Have) is { } hv && nv > hv ? v : null;
        }
        catch { return null; }
    }

    /// in the background, once a day: a newer release is downloaded, checked and unpacked (it goes in the next time Oasis Play opens or
    /// closes). Settings > "Check for an update" and the update card (force): what happened
    /// comes back: newest, ready, offline, failed (and the version); downloading: called with the new version before its download starts.
    /// Windows and Linux share the release lookup, the once-a-day stamp and the size / sha256 check; the package and its unpacking differ.
    public static (string state, string ver) Check(bool force = false, Action<string>? downloading = null)
    {
        if (!File.Exists(VerFile)) return ("failed", "");
        var have = File.ReadAllText(VerFile).Trim();
        if (DevCopy) { Ui.Log("update: a developer's copy (Tools/oasis-dev.txt): no update looked for"); return ("newest", have); }
        lock (checking)   // (the background check and a press in Settings or on the card: one download at a time)
        {
            // (Windows keeps its stamp where Update-OasisPlay.ps1 kept it: one daily check for both)
            var stamp = OperatingSystem.IsWindows() ? Path.Combine(Tools, "GameLauncher", "updater", "oasis-checked.txt") : Path.Combine(Tools, "oasis-checked.txt");
            if (!force && File.Exists(stamp) && (DateTime.Now - File.GetLastWriteTime(stamp)).TotalHours < 20) return Staged() is { } sv ? ("ready", sv) : ("newest", have);
            // (the day's look is over once it is answered and the download is done: closed in the middle of it, the next opening goes on)
            void Looked() { try { File.WriteAllText(stamp, DateTime.Now.ToString("s")); } catch { } }
            JsonNode rel; try { rel = Release(); } catch (Exception x) { Log("no answer from GitHub: " + x.Message); Looked(); return ("offline", ""); }
            var ver = ((string)rel["tag_name"]!).TrimStart('v');
            if (V(ver) is not { } nv || V(have) is not { } hv) { Log($"unreadable version '{ver}' / '{have}'"); return ("failed", ver); }
            if (nv <= hv) { Looked(); return ("newest", have); }
            if (Staged() == ver) { Looked(); return ("ready", ver); }
            var asset = rel["assets"]!.AsArray().FirstOrDefault(a => Regex.IsMatch((string)a!["name"]!, OperatingSystem.IsWindows() ? @"^OasisPlay-Windows-.*\.zip$" : @"^OasisPlay-Linux-.*\.tar\.gz$"))
                ?? rel["assets"]!.AsArray().FirstOrDefault(a => OperatingSystem.IsWindows() && Regex.IsMatch((string)a!["name"]!, @"^OasisPlay-(?!Linux).*\.zip$"));   // (the full package by name: 0.28.0 and 0.29.0 also carry OasisPlay-Update-<ver>.zip, without Setup.exe)
            if (asset == null) { Log($"{ver}: the release has no {(OperatingSystem.IsWindows() ? "Windows" : "Linux")} package"); Looked(); return ("failed", ver); }
            downloading?.Invoke(ver);
            var done = OperatingSystem.IsWindows() ? StageWindows(ver, asset) : StageLinux(ver, asset); Looked(); return done;
        }
    }
    static readonly object checking = new();

    /// the release to compare with: GitHub's newest (a test: OASIS_UPDATE_TAG=v0.19 takes that release, also while it is still a pre-release
    /// nobody else gets: release.yml). A test without GitHub: OASIS_UPDATE_SOURCE=<folder> with a release.json in GitHub's shape
    /// (tag_name, body, assets: name, size, digest, browser_download_url), whose files may be paths in that folder
    public static JsonNode Release()
    {
        if (Environment.GetEnvironmentVariable("OASIS_UPDATE_SOURCE") is { Length: > 0 } src) return JsonNode.Parse(File.ReadAllText(Path.Combine(src, "release.json")))!;
        var tag = Environment.GetEnvironmentVariable("OASIS_UPDATE_TAG") ?? "";
        var relUrl = Regex.IsMatch(tag, @"^v[\d.]+$") ? $"https://api.github.com/repos/{Repo}/releases/tags/{tag}" : $"https://api.github.com/repos/{Repo}/releases/latest";
        return JsonNode.Parse(Net.GetString(relUrl))!;
    }
    /// a release's file to "to" (it goes on from a part left by a stopped download), then checked: the size the release gives, and the
    /// sha256 GitHub gives for every file it holds ("digest"); a file that does not match is deleted and not used
    static void Fetch(JsonNode asset, string to)
    {
        var url = (string)asset["browser_download_url"]!; long size = (long?)asset["size"] ?? 0;
        if (Environment.GetEnvironmentVariable("OASIS_UPDATE_SOURCE") is { Length: > 0 } src && !url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            File.Copy(Path.IsPathRooted(url) ? url : Path.Combine(src, url), to, true);   // (the test's own release)
        else Net.Download(url, to, size: size, log: Log);
        var len = new FileInfo(to).Length;
        if (size > 0 && len != size) { File.Delete(to); throw new Exception($"the download has {len} bytes, the release says {size}"); }
        if ((string?)asset["digest"] is { } d && d.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            string got; using (var f = File.OpenRead(to)) got = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(f));
            if (!got.Equals(d[7..], StringComparison.OrdinalIgnoreCase)) { File.Delete(to); throw new Exception($"the download's sha256 {got} is not the release's {d[7..]}"); }
            Log($"checked: {len} bytes, sha256 as the release gives it");
        }
        else Log($"checked: {len} bytes (the release gives no sha256)");
    }

    /// Linux: the package (oasis-play, libSDL3.so.0, CHANGELOG.md, esde-theme) unpacked into Updates/oasis-staged
    static (string state, string ver) StageLinux(string ver, JsonNode asset)
    {
        var ready = Path.Combine(Stage, "ready.txt");
        try
        {
            if (Directory.Exists(Stage)) Directory.Delete(Stage, true); Directory.CreateDirectory(Stage);
            var tgz = Path.Combine(Stage, "oasis-play.tar.gz"); Fetch(asset, tgz);
            var p = Process.Start(new ProcessStartInfo("tar") { UseShellExecute = false, ArgumentList = { "-xzf", tgz, "-C", Stage } })!; p.WaitForExit(120000);
            File.Delete(tgz);
            if (!File.Exists(Path.Combine(Stage, "oasis-play"))) throw new Exception("the package has no oasis-play");
            File.WriteAllText(ready, ver);
            Log($"{ver} downloaded: goes in when Oasis Play closes, or the next time it opens");
            return ("ready", ver);
        }
        catch (Exception x) { Log($"{ver}: download failed: {x.Message}"); try { Directory.Delete(Stage, true); } catch { } return ("failed", ver); }
    }

    // ---------- Windows: the release zip unpacked into <root>\Updates\oasis-play\<version> (the zip's own top: Setup.exe, installer, payload,
    // version.txt). Updates\oasis-staged holds only the pointer to it, in the shape Update-OasisPlay.ps1 has always written (ready.txt = the
    // version, dir.txt = the package's folder), so its PowerShell readers (Settings, Check and fix, Start-Games.ps1) keep working.
    // It goes in through StartGames.exe apply (payload\Tools\GameLauncher\src\StartGames.cs): when the games close, or before they open. ----------
    static string WinUpdates => Path.Combine(Paths.Root, "Updates", "oasis-play");
    static (string state, string ver) StageWindows(string ver, JsonNode asset)
    {
        var into = Path.Combine(WinUpdates, ver); var tmp = into + ".new"; var zip = Path.Combine(WinUpdates, ver + ".zip");
        var sw = Stopwatch.StartNew();
        try
        {
            Directory.CreateDirectory(WinUpdates);
            Fetch(asset, zip);
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            System.IO.Compression.ZipFile.ExtractToDirectory(zip, tmp);
            // the package's top: the folder with payload\Tools (the zip has it at its top; one folder down is taken too)
            string? Top(string d) => new[] { d }.Concat(Directory.GetDirectories(d)).FirstOrDefault(x => File.Exists(Path.Combine(x, "payload", "Tools", "GameLauncher", "StartGames.exe")) && File.Exists(Path.Combine(x, "payload", "Tools", "GameLauncher", "oasis-play.exe")));
            var top = Top(tmp) ?? throw new Exception("the zip has no payload\\Tools with StartGames.exe and oasis-play.exe");
            var rel = Path.GetRelativePath(tmp, top);
            if (Directory.Exists(into)) Directory.Delete(into, true);
            Directory.Move(tmp, into); File.Delete(zip);
            top = Path.GetFullPath(Path.Combine(into, rel));
            // the pointer: ready.txt last (a pointer cut short is not taken)
            if (Directory.Exists(Stage)) Directory.Delete(Stage, true); Directory.CreateDirectory(Stage);
            File.WriteAllText(Path.Combine(Stage, "same.txt"), SameList(top));
            File.WriteAllText(Path.Combine(Stage, "dir.txt"), top);
            File.WriteAllText(Path.Combine(Stage, "ready.txt"), ver);
            // older versions' folders (a download stopped halfway, one replaced by this one): not kept
            foreach (var d in Directory.GetDirectories(WinUpdates))
            {
                var n = Path.GetFileName(d); if (n == ver || n == "apply" || n.StartsWith("backup")) continue;
                try { Directory.Delete(d, true); } catch { }
            }
            Log($"Oasis Play {ver} downloaded and unpacked ({sw.ElapsedMilliseconds} ms): goes in when the games close or open next");
            return ("ready", ver);
        }
        catch (Exception x)
        {
            Log($"Oasis Play {ver}: download failed: {x.Message}");
            try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }   // (the zip stays when it is a part: the next try goes on from it)
            return ("failed", ver);
        }
    }
    /// the package's files that are the same as this PC's already (read through here, behind the games, so the apply step does not have to):
    /// "<file in the package>\t<size>\t<the PC's file's last write, UTC ticks>" per line. The apply step skips such a file while the PC's
    /// copy still has that size and time, and compares the rest itself (StartGames.cs, the same three places)
    static string SameList(string top)
    {
        var sb = new System.Text.StringBuilder(); var tools = Tools;
        void Dir(string src, string dst)
        {
            if (!Directory.Exists(src)) return;
            foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories)) One(f, Path.Combine(dst, Path.GetRelativePath(src, f)));
        }
        void One(string f, string d)
        {
            try
            {
                var fi = new FileInfo(f); var di = new FileInfo(d);
                if (di.Exists && di.Length == fi.Length && SameBytes(f, d)) sb.Append(Path.GetRelativePath(top, f)).Append('\t').Append(di.Length).Append('\t').Append(di.LastWriteTimeUtc.Ticks).Append('\n');
            }
            catch { }
        }
        Dir(Path.Combine(top, "payload", "Tools"), tools);
        Dir(Path.Combine(top, "installer"), Path.Combine(tools, "Setup"));
        One(Path.Combine(top, "Setup.exe"), Path.Combine(tools, "Setup", "Setup.exe"));
        return sb.ToString();
    }
    static bool SameBytes(string a, string b)
    {
        using var fa = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);
        using var fb = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);
        if (fa.Length != fb.Length) return false;
        byte[] x = new byte[1 << 16], y = new byte[1 << 16];
        while (true)
        {
            int n = fa.ReadAtLeast(x, x.Length, false); if (n == 0) return true;
            if (fb.ReadAtLeast(y.AsSpan(0, n), n, false) != n ||!x.AsSpan(0, n).SequenceEqual(y.AsSpan(0, n))) return false;
        }
    }
    /// Windows: the downloaded package's folder (dir.txt), or null
    public static string? StagedDir()
    {
        if (!OperatingSystem.IsWindows()) return Directory.Exists(Stage) ? Stage : null;
        try { var d = File.ReadAllText(Path.Combine(Stage, "dir.txt")).Trim(); return Directory.Exists(Path.Combine(d, "payload", "Tools")) ? d : null; } catch { return null; }
    }

    /// the apply step started (the games close after this): not started twice (Update now, then the window's close)
    public static bool ApplyStarted;
    /// Windows: the downloaded version goes in once this program has closed. A running program's files cannot be replaced, so a small
    /// helper does it: StartGames.exe apply, copied out of Tools first (Updates\oasis-play\apply), because Tools\GameLauncher\StartGames.exe
    /// is one of the files it replaces. It waits for this program, copies the new files over the old ones (each one it replaces kept in
    /// Updates\oasis-play\backup; any failure puts them all back), writes the version, and with reopen starts the games again (more: the
    /// arguments for them, e.g. --at <system> --game-file <file>, -Settings updates). No PowerShell, no window but a small line when it
    /// takes longer than half a second while the games are to open again.
    public static bool StartApply(bool reopen, params string[] more)
    {
        if (ApplyStarted) return true;
        if (!OperatingSystem.IsWindows())   // (the games open again: LibraryWindow.UpdateNow has its own way)
        {
            if (reopen) return false;
            Process.Start(new ProcessStartInfo(Path.Combine(Tools, "oasis-play")) { UseShellExecute = false, ArgumentList = { "apply", "--wait", Environment.ProcessId.ToString() } })?.Dispose();
            Log("apply: once the games are closed"); return ApplyStarted = true;
        }
        try
        {
            var sg = Path.Combine(Tools, "GameLauncher", "StartGames.exe"); if (!File.Exists(sg)) { Log("apply: no StartGames.exe"); return false; }
            var dir = Path.Combine(WinUpdates, "apply"); Directory.CreateDirectory(dir);
            var copy = Path.Combine(dir, "StartGames.exe");
            try { File.Copy(sg, copy, true); } catch (IOException) when (File.Exists(copy)) { }   // (one running from there already: that copy)
            var psi = new ProcessStartInfo(copy) { UseShellExecute = false, WorkingDirectory = dir };
            foreach (var a in new[] { "apply", "--root", Paths.Root.TrimEnd('\\'), "--wait", Environment.ProcessId.ToString() }) psi.ArgumentList.Add(a);
            if (reopen) psi.ArgumentList.Add("--reopen");
            foreach (var a in more) psi.ArgumentList.Add(a);
            Process.Start(psi)?.Dispose(); ApplyStarted = true;
            Log($"apply started ({(reopen ? "the games open again after it" : "the games stay closed")})");
            return true;
        }
        catch (Exception x) { Log("apply: " + x.Message); return false; }
    }

    /// a downloaded version goes in; true = it did (the caller starts the new program)
    /// Settings > "Check and fix": this same version again from its own release, in place now (no "What's new")
    public static bool Repair()
    {
        if (!File.Exists(VerFile)) return false; var ver = File.ReadAllText(VerFile).Trim();
        try
        {
            if (Directory.Exists(Stage)) Directory.Delete(Stage, true); Directory.CreateDirectory(Stage);
            var tgz = Path.Combine(Stage, "oasis-play.tar.gz"); Net.Download($"https://github.com/{Repo}/releases/download/v{ver}/OasisPlay-Linux-{ver}.tar.gz", tgz);
            var p = Process.Start(new ProcessStartInfo("tar") { UseShellExecute = false, ArgumentList = { "-xzf", tgz, "-C", Stage } })!; p.WaitForExit(120000);
            File.Delete(tgz);
            if (!File.Exists(Path.Combine(Stage, "oasis-play"))) throw new Exception("the package has no oasis-play");
            File.WriteAllText(Path.Combine(Stage, "ready.txt"), ver);
        }
        catch (Exception x) { Log($"{ver}: repair download failed: {x.Message}"); try { Directory.Delete(Stage, true); } catch { } return false; }
        var ok = Install(news: false); if (ok) Log($"Oasis Play {ver} repaired"); return ok;
    }

    /// the setup on a PC that already has Oasis Play ("Update and repair", FoundWindow): this setup's own package (the folder the setup runs
    /// from: oasis-play, libSDL3.so.0, CHANGELOG.md, esde-theme) put in place the same way as a downloaded update, then the games screen's look
    public static bool InstallFrom(string dir)
    {
        if (!IsRelease) return false; var have = Have;
        try
        {
            if (Directory.Exists(Stage)) Directory.Delete(Stage, true); Directory.CreateDirectory(Stage);
            foreach (var f in new[] { "oasis-play", "libSDL3.so.0", "CHANGELOG.md" }) { var src = Path.Combine(dir, f); if (File.Exists(src)) File.Copy(src, Path.Combine(Stage, f), true); }
            var th = Path.Combine(dir, "esde-theme");
            if (Directory.Exists(th)) foreach (var f in Directory.GetFiles(th, "*", SearchOption.AllDirectories)) { var to = Path.Combine(Stage, "esde-theme", Path.GetRelativePath(th, f)); Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(f, to, true); }
            File.WriteAllText(Path.Combine(Stage, "ready.txt"), Version);
            if (have == "") File.WriteAllText(VerFile, Version);   // (an install without a version: a build by hand; now it gets updates like any other)
        }
        catch (Exception x) { Log($"{Version}: the setup's update failed: {x.Message}"); try { Directory.Delete(Stage, true); } catch { } return false; }
        var ok = Install(news: have != "" && have != Version);   // ("What's new" once, only for a newer version)
        if (ok) { ThemeFiles.Refresh(Paths.Root); if (ThemeOld()) Theme(); else DropStagedTheme(); Log($"Oasis Play {Version} put in place by the setup (was {have})"); }
        return ok;
    }

    public static bool Install(bool news = true)
    {
        var ready = Path.Combine(Stage, "ready.txt"); if (!File.Exists(ready) || !File.Exists(VerFile)) return false;
        var ver = File.ReadAllText(ready).Trim(); var have = File.ReadAllText(VerFile).Trim();
        try
        {
            // every part of this program loaded first: it is one file, and it reads a part from that file the first time the part is
            // needed. Once the new file is in its place, a part not loaded yet cannot be read any more: 0.16.1 put 0.17 in, then could
            // not start it (Process: "could not load System.Threading") and closed, and the first click after an update did nothing.
            LoadEverything();
            foreach (var f in new[] { "oasis-play", "libSDL3.so.0" })
            {
                var src = Path.Combine(Stage, f); if (!File.Exists(src)) continue;
                var to = Path.Combine(Tools, f); var tmp = to + ".new";
                File.Copy(src, tmp, true);
                if (f == "oasis-play") File.SetUnixFileMode(tmp, File.GetUnixFileMode(tmp) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
                File.Move(tmp, to, true);   // a new file in its place: the running one keeps its old copy until it ends
            }
            var log = Path.Combine(Stage, "CHANGELOG.md"); if (File.Exists(log)) File.Copy(log, Path.Combine(Tools, "whats-new.md"), true);
            // the games screen's look of this version, in the same package (since 0.20.2): kept for Theme() after the restart
            var th = Path.Combine(Stage, "esde-theme");
            if (Directory.Exists(th)) { try { if (Directory.Exists(ThemeStaged)) Directory.Delete(ThemeStaged, true); Directory.Move(th, ThemeStaged); } catch (Exception x) { Log("theme kept: " + x.Message); } }
            File.WriteAllText(VerFile, ver);
            if (news) File.WriteAllText(FlagFile, $"{have}|{ver}");   // (not after a repair: the same version)
            Log($"Oasis Play {ver} installed (was {have})");
            Directory.Delete(Stage, true);
            return true;
        }
        catch (Exception x) { Log($"{ver}: install failed: {x.Message}"); try { Directory.Delete(Stage, true); } catch { } return false; }
    }

    // ---------- the games screen's look (ES-DE theme): it comes in the Linux package itself (esde-theme, since 0.20.2; before, a third file
    // OasisPlay-Theme-<ver>.tar.gz) and goes in once, when the theme's stamp differs from the one built into this program (oasis-stamp.txt,
    // the same stamp Windows compares in its settings guard). Install() keeps the package's theme in Updates/theme-staged; not there (an
    // update put in by an older version): this version's package is downloaded for it. Not reachable: it tries again at the next start. ----------
    static string ThemeStaged => Path.Combine(Paths.Root, "Updates", "theme-staged");
    public static void DropStagedTheme() { try { if (Directory.Exists(ThemeStaged)) Directory.Delete(ThemeStaged, true); } catch { } }
    /// where the game browser's pictures go (Library/Theme.cs SharedDir); ES-DE's theme folder until 0.23.1
    public static string ThemeDir => Path.Combine(Paths.Root, "Tools", "esde-theme");
    static string ThemeWanted { get { try { using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("theme-stamp.txt"); return s == null ? "" : new StreamReader(s).ReadToEnd().Trim(); } catch { return ""; } } }
    static string ThemeHave { get { try { var f = Path.Combine(ThemeDir, "oasis-stamp.txt"); return File.Exists(f) ? File.ReadAllText(f).Trim() : ""; } catch { return ""; } } }
    /// this version's pictures are not in Tools/esde-theme yet (a release build; the first start on 0.23.1 too: they were in ES-DE's theme folder)
    /// it came with the update's package and only has to be copied (no download)
    public static bool ThemeHere { get { try { var f = Path.Combine(ThemeStaged, "oasis-stamp.txt"); if (!File.Exists(f)) return false; if (ThemeOld() && File.ReadAllText(f).Trim() == ThemeWanted) return true; DropStagedTheme(); return false; } catch { return false; } } }
    public static bool ThemeOld() => IsRelease && ThemeWanted != "" && ThemeHave != ThemeWanted;
    public static void Theme()
    {
        var want = ThemeWanted; var tmp = Path.Combine(Paths.Root, "Updates", "theme-new");
        try
        {
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true); Directory.CreateDirectory(tmp);
            var src = ThemeStaged; var got = Path.Combine(src, "oasis-stamp.txt");
            if (!File.Exists(got) || File.ReadAllText(got).Trim() != want)
            {
                // (a test: OASIS_THEME_URL=<address of a package with esde-theme in it> takes that one instead of this version's release)
                var url = Environment.GetEnvironmentVariable("OASIS_THEME_URL") is { Length: > 0 } u ? u : $"https://github.com/{Repo}/releases/download/v{Version}/OasisPlay-Linux-{Version}.tar.gz";
                var tgz = Path.Combine(tmp, "package.tar.gz"); Net.Download(url, tgz);
                var p = Process.Start(new ProcessStartInfo("tar") { UseShellExecute = false, ArgumentList = { "-xzf", tgz, "-C", tmp, "esde-theme" } })!; p.WaitForExit(120000);
                src = Path.Combine(tmp, "esde-theme"); got = Path.Combine(src, "oasis-stamp.txt");
            }
            if (!File.Exists(got) || File.ReadAllText(got).Trim() != want) throw new Exception("the theme package is not this version's");
            foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(f) == "oasis-stamp.txt") continue;   // (last: a theme copied halfway is copied again next time)
                var to = Path.Combine(ThemeDir, Path.GetRelativePath(src, f)); Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(f, to, true);
            }
            // what this version no longer has goes (ES-DE's theme files, until 0.23.1): the folder becomes the package's copy
            var keep = Directory.GetFiles(src, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(src, f)).ToHashSet();
            foreach (var f in Directory.GetFiles(ThemeDir, "*", SearchOption.AllDirectories))
                if (!keep.Contains(Path.GetRelativePath(ThemeDir, f))) try { File.Delete(f); } catch { }
            foreach (var d in Directory.GetDirectories(ThemeDir, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
                try { if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch { }
            File.Copy(got, Path.Combine(ThemeDir, "oasis-stamp.txt"), true);
            Log($"games screen theme updated ({want})");
        }
        catch (Exception x) { Log("games screen theme: " + x.Message); }
        try { Directory.Delete(tmp, true); } catch { }
        try { if (Directory.Exists(ThemeStaged)) Directory.Delete(ThemeStaged, true); } catch { }
    }

    /// every assembly this program uses, loaded now (and with them what starting a program needs)
    static void LoadEverything()
    {
        var seen = new HashSet<string>(); var q = new Queue<Assembly>(AppDomain.CurrentDomain.GetAssemblies());
        while (q.Count > 0)
            foreach (var n in q.Dequeue().GetReferencedAssemblies())
                if (seen.Add(n.FullName)) try { q.Enqueue(Assembly.Load(n)); } catch { }
        try { using var me = Process.GetCurrentProcess(); _ = me.Id; _ = new ProcessStartInfo("true") { UseShellExecute = false }; } catch { }
    }

    /// the Arabic lines of each version newer than the old one (newest first, as in the file)
    /// the versions in Tools/whats-new.md, newest first (Settings: this version's "What's new" goes from the one before it)
    public static List<string> Versions()
    {
        try { var md = NewsFile; return File.Exists(md) ? File.ReadLines(md).Select(l => Regex.Match(l, @"^##\s+(\d[\d.]*)\s*$")).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList() : new(); }
        catch { return new(); }
    }
    /// the changes file: Tools/whats-new.md (Linux), Tools\GameLauncher\whats-new.md (Windows, where Update-OasisPlay.ps1 puts it)
    static string NewsFile => OperatingSystem.IsWindows() ? Path.Combine(Tools, "GameLauncher", "whats-new.md") : Path.Combine(Tools, "whats-new.md");
    /// Windows: the points marked for Linux only are the ones left out (on Linux, the Windows ones)
    static bool OtherOs => OperatingSystem.IsWindows();
    /// a point's words as they are read on this system: null when it is marked for the other one only ("Linux only: ...", "Linux: ...", also
    /// after its group's mark); this system's own tag is dropped (nothing to say here)
    public static string? ForHere(string t)
    {
        const string start = @"^(\s*(?:(?:✨|🔧|🐛|🙏)\s*)?(?:\*\*)?)", end = @"(?: only| بس)?\s*:(?:\*\*)?\s*";
        if (Regex.IsMatch(t, start + (OtherOs ? "(?:Linux|لينكس)" : "(?:Windows|ويندوز)") + end)) return null;
        return Regex.Replace(t, start + (OtherOs ? "(?:Windows|ويندوز)" : "(?:Linux|لينكس)") + end, "$1");
    }
    public static List<(string ver, List<string> lines)> News(string from, string to)
    {
        var md = NewsFile; var o = new List<(string, List<string>)>(); if (!File.Exists(md)) return o;
        // each version: "### العربية" (in a right-to-left part) then "### English"; the points sit under "**✨ الجديد**" / "**🔧 تحسينات**" /
        // "**🐛 إصلاحات**" and each gets its group's mark here (the older layout: English first, a mark at the start of each point)
        (string ver, List<string> lines)? cur = null; bool ar = false, en = false; var mark = "";
        foreach (var l in File.ReadLines(md))
        {
            var m = Regex.Match(l, @"^##\s+(\S+)"); if (m.Success) { cur = (m.Groups[1].Value, new List<string>()); o.Add(cur.Value); ar = false; en = true; mark = ""; continue; }
            if (cur == null) continue;
            if (Regex.IsMatch(l, OtherOs ? @"^For \*\*Linux\*\* only|^لـ\*\*لينكس\*\* بس" : @"^For \*\*Windows\*\* only|^لـ\*\*ويندوز\*\* بس")) { cur.Value.lines.Clear(); cur = null; continue; }   // a version for the other system only: nothing in it for this PC
            if (l.Contains("<div dir=\"rtl\"") || l.StartsWith("### العربية")) { ar = true; en = false; mark = ""; continue; }
            if (l.StartsWith("### English")) { en = true; ar = false; mark = ""; continue; }
            if (l.Contains("</div>")) { ar = false; continue; }
            if (Regex.Match(l, @"^\*\*(✨|🔧|🐛)") is { Success: true } g) { mark = g.Groups[1].Value; continue; }
            // the changes only (not the "For Windows and Linux" line), and not the ones marked for Windows only;
            // the bold name stays marked ("**name**: the rest"): the window shows the names apart; a line under another starts with two spaces
            if ((Lang.En ? en : ar) && Regex.IsMatch(l, @"^\s*[-*]\s") && !Regex.IsMatch(l, OtherOs ? @"\((Linux only|لينكس بس|Linux|لينكس)\)" : @"\((Windows only|ويندوز بس|Windows|ويندوز)\)"))
            {
                var t = Regex.Replace(l.Trim(), @"^[-*]\s+", "").Replace("`", "");
                t = Regex.Replace(t, OtherOs ? @"\s*\((Windows only|ويندوز بس)\)$" : @"\s*\((Linux only|لينكس بس)\)$", "");   // (this PC's own system: nothing to say)
                if (ForHere(t) is not { } here) continue; t = here;
                if (mark != "" && !Regex.IsMatch(t, @"^(✨|🔧|🐛)")) t = mark + " " + t;
                cur.Value.lines.Add((Regex.IsMatch(l, @"^\s{2,}[-*]") ? "  " : "") + t);
            }
        }
        var vf = V(from); var vt = V(to);
        return o.Where(s => V(s.Item1) is { } v && (vf == null || v > vf) && (vt == null || v <= vt) && s.Item2.Count > 0).ToList();
    }
}

/// "What's new" after Oasis Play updated itself (the redesign's n4 picture): a card with the new version, the changes under
/// ✨ new / 🔧 better / 🐛 fixed, "OK" at the bottom. After an update: over the night oasis, the whole screen; any controller button,
/// key or click closes it. From Settings on the desktop (window): the card is the window, with "All the changes" (the releases page)
public class WhatsNewWindow : Window
{
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    const string Releases = "https://github.com/SogiKingu/oasis-play/releases";
    public WhatsNewWindow(List<(string ver, List<string> lines)> news, bool window = false)
    {
        Title = Tr("وش الجديد", "What's new"); FontFamily = Ui.Font;
        FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
        if (window) { WindowStartupLocation = WindowStartupLocation.CenterScreen; Width = 900 * Dlg.K; SizeToContent = SizeToContent.Height; CanResize = false; Background = Dlg.WinBg; }
        else { SystemDecorations = SystemDecorations.None; WindowState = WindowState.FullScreen; Topmost = true; Background = Ui.B("#0D0F13"); }

        // each line as the reader sees it: "**name**: the rest" becomes "name: the rest"; the mark at its start says its group
        var groups = new List<(string mark, string head, List<string> lines)> { ("✨", Tr("الجديد", "New"), new()), ("🔧", Tr("تحسينات", "Improvements"), new()), ("🐛", Tr("إصلاحات", "Fixes"), new()) };
        // (several versions missed: the new things first, then the improvements, then the fixes, each newest first; a PC on 0.26 gets
        // 0.27's new look on the card, not only the fixes of the versions after it)
        var cand = new List<(int g, string text)>();
        foreach (var (_, lines) in news)
            foreach (var l in lines)
            {
                if (l.StartsWith("  ")) continue;   // (a line under another: the card keeps to the main ones)
                var raw = l.Trim(); var g = groups.FirstOrDefault(x => raw.StartsWith(x.mark)); if (g.lines == null) g = groups[0];
                raw = Regex.Replace(raw, @"^(✨|🔧|🐛)\s*", "").Trim();
                raw = Regex.Replace(raw, @"\*\*(.+?)\*\*", "$1").Replace("**", "");
                cand.Add((groups.IndexOf(g), raw));
            }
        foreach (var c in cand) groups[c.g].lines.Add(c.text);

        var sp = new StackPanel();
        var newest = news.Count > 0 ? news[0].ver : "";
        sp.Children.Add(Dlg.Head("sparkle", Tr("وش الجديد", "What's new")));
        // the program's picture, the new version, and how many came since the last time
        var who = new DockPanel { Margin = new Thickness(0, 6, 0, 18) };
        try { var img = new Image { Width = 64, Height = 64, Margin = new Thickness(0, 0, 16, 0), Source = Skin.On ? Skin.Brand(false) : new Avalonia.Media.Imaging.Bitmap(AppIcons.Open("oasis-play.png")!) }; DockPanel.SetDock(img, Dock.Left); who.Children.Add(img); } catch { }
        var ws = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; who.Children.Add(ws);
        ws.Children.Add(new TextBlock { Text = Tr($"تحدّث Oasis Play للنسخة {newest}‏", $"Oasis Play is now {newest}"), FontSize = 26, FontWeight = FontWeight.SemiBold, Foreground = Dlg.Text, TextWrapping = TextWrapping.Wrap });
        ws.Children.Add(new TextBlock { Text = news.Count > 1 ? Tr($"{news.Count} نسخ جديدة من آخر مرة فتحته", $"{news.Count} new versions since you last opened it") : Tr("تحدّث البرنامج من نفسه", "It updated itself"), FontSize = 18, Foreground = Dlg.Text2, Margin = new Thickness(0, 4, 0, 0) });
        sp.Children.Add(who);
        // all of them, in a part of the card that scrolls (before: eight, and "33 more" with no way to read them on a TV)
        var list = new StackPanel { Margin = new Thickness(0, 0, 22, 0) };
        foreach (var (mark, head, lines) in groups)
        {
            if (lines.Count == 0) continue;
            var hr = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 10, 0, 6) };
            hr.Children.Add(new TextBlock { Text = mark, FontSize = 22, Foreground = Dlg.Acc }); hr.Children.Add(new TextBlock { Text = head, FontSize = 22, FontWeight = FontWeight.SemiBold, Foreground = Dlg.Text }); list.Children.Add(hr);
            foreach (var l in lines)
                list.Children.Add(new TextBlock { Text = "• " + l, FontSize = 19, Foreground = Dlg.Text2, TextWrapping = TextWrapping.Wrap, LineHeight = 30, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(6, 0) });
        }
        var scroll = new ScrollViewer { MaxHeight = window ? 470 : 580, AllowAutoHide = false, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = list };
        sp.Children.Add(scroll);
        void Go(double by) => scroll.Offset = scroll.Offset.WithY(Math.Clamp(scroll.Offset.Y + by, 0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height)));

        // the strip at the bottom: OK at the end, All the changes at the start (on the desktop only: a web page on a TV in Game Mode is no use)
        var foot = new DockPanel();
        var footBox = new Border { Background = Dlg.FootBg, Padding = new Thickness(50, 20), Margin = new Thickness(-50, 30, -50, -44), CornerRadius = new CornerRadius(0, 0, 30, 30), Child = foot };
        var ok = Dlg.Pill(Tr("تمام", "OK"), "", Dlg.Acc, Ui.B("#1A1D25"), Close); DockPanel.SetDock(ok, Dock.Right); foot.Children.Add(ok);
        if (window)
        {
            var allBtn = Dlg.Pill(Tr("كل التغييرات", "All the changes"), "", Brushes.Transparent, Dlg.Text, () =>
            {
                try { if (OperatingSystem.IsWindows()) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Releases) { UseShellExecute = true });
                      else System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("xdg-open", Releases) { UseShellExecute = false }); } catch (Exception e) { Ui.Log("what's new: " + e.Message); }
            });
            allBtn.BorderBrush = Dlg.Line; allBtn.BorderThickness = new Thickness(1.5); allBtn.HorizontalAlignment = HorizontalAlignment.Left; foot.Children.Add(allBtn);
        }
        else foot.Children.Add(new Border());
        sp.Children.Add(footBox);

        if (window) Content = Dlg.Small(new Border { Padding = new Thickness(50, 40, 50, 44), Child = sp });
        else
        {
            var card = new Border { Width = 980, CornerRadius = new CornerRadius(30), Background = Dlg.CardBg, BorderBrush = Dlg.Line, BorderThickness = new Thickness(1.5), Padding = new Thickness(50, 40, 50, 44),
                BoxShadow = Dlg.Shade, ClipToBounds = true, Child = sp };
            Content = Dlg.Stage(card, Tr("⇧⇩ فوق وتحت      ✕ تمام", "⇧⇩ Up and down      ✕ OK"), small: false);   // (on a TV at its drawn size, not 0.78: read from the couch, it was too small)
        }
        SettingsView.SoftBar(this); Ds.KeysFollow(this);
        AddHandler(KeyDownEvent, (_, e) =>
        {
            double page = Math.Max(100, scroll.Viewport.Height - 60); e.Handled = true;
            switch (e.Key)
            {
                case Key.Down: Go(90); break; case Key.Up: Go(-90); break; case Key.PageDown: Go(page); break; case Key.PageUp: Go(-page); break;
                case Key.Home: Go(-1e6); break; case Key.End: Go(1e6); break;
                case Key.Enter or Key.Space or Key.Escape or Key.Back: Close(); break;
                default: e.Handled = false; break;
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        // (full screen: a click beside the card closes it; one in the list, or on its bar, reads on)
        if (!window) PointerPressed += (_, e) => { if (e.Source is Visual v && !v.GetSelfAndVisualAncestors().Contains(sp)) Close(); };
        int held = 0;
        Opened += (_, _) => { if (!window) Shot.Activate(this); Pads.Init(); Pads.Poll(); timer.Start(); Shot.After(this); };
        timer.Tick += (_, _) =>
        {
            int b = Pads.Poll(); if (b >= 0) { b %= 100; Ds.SetKeyMode(false); }
            if (b == Pads.Down) Go(90); else if (b == Pads.Up) Go(-90); else if (b == Pads.R1) Go(scroll.Viewport.Height - 60); else if (b == Pads.L1) Go(60 - scroll.Viewport.Height);
            else if (b is Pads.South or Pads.East or Pads.Start) { Close(); return; }
            // the arrows held, or a stick: it goes on
            bool dn = Pads.AnyHeld(Pads.Down), up = Pads.AnyHeld(Pads.Up); held = dn || up ? held + 1 : 0; if (held > 7) Go(dn ? 26 : -26);
            int y = Math.Max(Pads.AxisMax(1), Pads.AxisMax(3)), y2 = Math.Min(Pads.AxisMin(1), Pads.AxisMin(3)); if (y > 16000) Go(26); else if (y2 < -16000) Go(-26);
        };
        Closed += (_, _) => { timer.Stop(); Pads.Shutdown(); };
        Shot.Away(this); // (offscreen hook)
    }
}
