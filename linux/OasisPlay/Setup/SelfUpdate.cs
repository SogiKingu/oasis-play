// Oasis Play updates itself from its releases (Update-OasisPlay.ps1 + Show-WhatsNew.ps1 on Windows):
//   Check (in the background when Oasis Play opens, once a day): a newer release than Tools/oasis-version.txt -> its Linux package
//          (oasis-play, libSDL3.so.0, CHANGELOG.md) unpacked into <root>/Updates/oasis-staged
//   Install (when Oasis Play opens, before anything else): the new program goes in (a running program can be replaced on Linux by
//          renaming over it), then it starts itself again; saves, settings and this PC's choices are not touched
//   WhatsNew: what is new, once, from the package's CHANGELOG (the Arabic part of each newer version); any button closes it
// A program built by hand (version 0.0.0, no Tools/oasis-version.txt) is never updated.
using System.Diagnostics;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public static class SelfUpdate
{
    static string Tools => Path.Combine(Paths.Root, "Tools");
    static string VerFile => Path.Combine(Tools, "oasis-version.txt");
    static string Stage => Path.Combine(Paths.Root, "Updates", "oasis-staged");
    public static string FlagFile => Path.Combine(Tools, "whats-new-show.txt");
    const string Repo = "SogiKingu/oasis-play";
    static void Log(string m) { try { File.AppendAllText(Path.Combine(Tools, "oasis-update.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {m}\n"); } catch { } Ui.Log("update: " + m); }

    /// this program's version (the release build sets it; a build by hand is 0.0.0)
    public static string Version => Regex.Replace(Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0", @"\+.*$", "");
    public static bool IsRelease => Version != "0.0.0";
    static Version? V(string s) { s = s.Trim().TrimStart('v'); if (!s.Contains('.')) s += ".0"; return System.Version.TryParse(s, out var v) ? v : null; }

    /// this PC's version (Tools/oasis-version.txt; "" on a PC not installed from a release)
    public static string Have { get { try { return File.Exists(VerFile) ? File.ReadAllText(VerFile).Trim() : ""; } catch { return ""; } } }
    /// a newer version already downloaded (it goes in the next time Oasis Play opens, or now from Settings); null when none
    public static string? Staged()
    {
        try { var r = Path.Combine(Stage, "ready.txt"); if (!File.Exists(r)) return null; var v = File.ReadAllText(r).Trim(); return V(v) is { } nv && V(Have) is { } hv && nv > hv ? v : null; }
        catch { return null; }
    }

    /// in the background, once a day: a newer release is downloaded (it goes in the next time Oasis Play opens).
    /// Settings > "Check for an update" (force): what happened comes back: newest, ready, offline, failed (and the version);
    /// downloading: called with the new version before its download starts
    public static (string state, string ver) Check(bool force = false, Action<string>? downloading = null)
    {
        if (!File.Exists(VerFile)) return ("failed", "");
        if (OperatingSystem.IsWindows()) return force ? CheckWindows(downloading) : ("newest", Have);   // (Windows: Update-OasisPlay.ps1 checks by itself when the games open)
        var have = File.ReadAllText(VerFile).Trim();
        var stamp = Path.Combine(Tools, "oasis-checked.txt");
        if (!force && File.Exists(stamp) && (DateTime.Now - File.GetLastWriteTime(stamp)).TotalHours < 20) return ("newest", have);
        File.WriteAllText(stamp, DateTime.Now.ToString("s"));
        // (a test: OASIS_UPDATE_TAG=v0.19 takes that release, also while it is still a pre-release nobody else gets: release.yml)
        var tag = Environment.GetEnvironmentVariable("OASIS_UPDATE_TAG") ?? "";
        var relUrl = Regex.IsMatch(tag, @"^v[\d.]+$") ? $"https://api.github.com/repos/{Repo}/releases/tags/{tag}" : $"https://api.github.com/repos/{Repo}/releases/latest";
        JsonNode rel; try { rel = JsonNode.Parse(Net.GetString(relUrl))!; } catch (Exception x) { Log("no answer from GitHub: " + x.Message); return ("offline", ""); }
        var ver = ((string)rel["tag_name"]!).TrimStart('v');
        if (V(ver) is not { } nv || V(have) is not { } hv) { Log($"unreadable version '{ver}' / '{have}'"); return ("failed", ver); }
        if (nv <= hv) return ("newest", have);
        var ready = Path.Combine(Stage, "ready.txt"); if (File.Exists(ready) && File.ReadAllText(ready).Trim() == ver) return ("ready", ver);
        var asset = rel["assets"]!.AsArray().FirstOrDefault(a => Regex.IsMatch((string)a!["name"]!, @"^OasisPlay-Linux-.*\.tar\.gz$"));
        if (asset == null) { Log($"{ver}: the release has no Linux package"); return ("failed", ver); }
        downloading?.Invoke(ver);
        try
        {
            if (Directory.Exists(Stage)) Directory.Delete(Stage, true); Directory.CreateDirectory(Stage);
            var tgz = Path.Combine(Stage, "oasis-play.tar.gz"); Net.Download((string)asset["browser_download_url"]!, tgz);
            var p = Process.Start(new ProcessStartInfo("tar") { UseShellExecute = false, ArgumentList = { "-xzf", tgz, "-C", Stage } })!; p.WaitForExit(120000);
            File.Delete(tgz);
            if (!File.Exists(Path.Combine(Stage, "oasis-play"))) throw new Exception("the package has no oasis-play");
            File.WriteAllText(ready, ver);
            Log($"{ver} downloaded: goes in the next time Oasis Play opens");
            return ("ready", ver);
        }
        catch (Exception x) { Log($"{ver}: download failed: {x.Message}"); try { Directory.Delete(Stage, true); } catch { } return ("failed", ver); }
    }

    /// Windows, Settings > "Check for an update": Update-OasisPlay.ps1 -Now (the Windows package, staged the same way), hidden; it says
    /// how it went in Tools\GameLauncher\updater\oasis-now.txt: looking, downloading|<v>, ready|<v>, newest|<v>, offline, failed|<v>
    static (string state, string ver) CheckWindows(Action<string>? downloading)
    {
        var ps = Path.Combine(Tools, "GameLauncher", "updater", "Update-OasisPlay.ps1"); var now = Path.Combine(Path.GetDirectoryName(ps)!, "oasis-now.txt");
        try { File.Delete(now); } catch { }
        var p = WinJobs.Ps(ps, "-Now"); if (p == null) return ("failed", "");
        bool said = false; var t0 = DateTime.Now;
        while (!p.WaitForExit(500))
        {
            var s = WinJobs.Read(now).Trim().Split('|');
            if (!said && s[0] == "downloading" && s.Length > 1) { said = true; downloading?.Invoke(s[1]); }
            if ((DateTime.Now - t0).TotalMinutes > 15) { WinJobs.Stop(p); break; }
        }
        var r = WinJobs.Read(now).Trim().Split('|'); var ver = r.Length > 1 ? r[1] : "";
        Log($"check (Windows): {string.Join('|', r)}");
        return r[0] is "ready" or "newest" or "offline" ? (r[0], ver) : ("failed", ver);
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
        if (ok) { if (ThemeOld()) Theme(); else DropStagedTheme(); Log($"Oasis Play {Version} put in place by the setup (was {have})"); }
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
    public static List<(string ver, List<string> lines)> News(string from, string to)
    {
        var md = NewsFile; var o = new List<(string, List<string>)>(); if (!File.Exists(md)) return o;
        (string ver, List<string> lines)? cur = null; bool ar = false, en = false;   // English: the lines before the Arabic part
        foreach (var l in File.ReadLines(md))
        {
            var m = Regex.Match(l, @"^##\s+(\S+)"); if (m.Success) { cur = (m.Groups[1].Value, new List<string>()); o.Add(cur.Value); ar = false; en = true; continue; }
            if (cur == null) continue;
            if (Regex.IsMatch(l, OtherOs ? @"^For \*\*Linux\*\* only|^لـ\*\*لينكس\*\* بس" : @"^For \*\*Windows\*\* only|^لـ\*\*ويندوز\*\* بس")) { cur.Value.lines.Clear(); cur = null; continue; }   // a version for the other system only: nothing in it for this PC
            if (l.Contains("<div dir=\"rtl\"")) { ar = true; en = false; continue; }
            if (l.Contains("</div>")) { ar = false; continue; }
            // the changes only (not the "For Windows and Linux" line), and not the ones marked for Windows only;
            // the bold name stays marked ("**name**: the rest"): the window shows the names apart; a line under another starts with two spaces
            if ((Lang.En ? en : ar) && Regex.IsMatch(l, @"^\s*[-*]\s") && !Regex.IsMatch(l, OtherOs ? @"\((Linux only|لينكس بس|Linux|لينكس)\)" : @"\((Windows only|ويندوز بس|Windows|ويندوز)\)"))
                cur.Value.lines.Add((Regex.IsMatch(l, @"^\s{2,}[-*]") ? "  " : "") + Regex.Replace(l.Trim(), @"^[-*]\s+", "").Replace("`", ""));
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
        var groups = new List<(string mark, string head, List<string> lines)> { ("✨", Tr("جديد", "New"), new()), ("🔧", Tr("تحسينات", "Improvements"), new()), ("🐛", Tr("إصلاحات", "Fixes"), new()) };
        int all = 0;
        foreach (var (_, lines) in news)
            foreach (var l in lines)
            {
                if (l.StartsWith("  ")) continue;   // (a line under another: the card keeps to the main ones)
                if (Regex.IsMatch(l, @"^\s*(✨|🔧|🐛)?\s*(Windows|ويندوز)\s*:")) continue;   // ("Windows: ...": not for this PC)
                var raw = l.Trim(); var g = groups.FirstOrDefault(x => raw.StartsWith(x.mark)); if (g.lines == null) g = groups[0];
                raw = Regex.Replace(raw, @"^(✨|🔧|🐛)\s*", "").Trim();
                raw = Regex.Replace(raw, @"\*\*(.+?)\*\*", "$1").Replace("**", "");
                all++; if (groups.Sum(x => x.lines.Count) < 8) g.lines.Add(raw);   // (8 at most: a PC that missed updates still gets a readable card)
            }
        int more = all - groups.Sum(x => x.lines.Count);

        var sp = new StackPanel();
        var newest = news.Count > 0 ? news[0].ver : "";
        sp.Children.Add(Dlg.Head("sparkle", Tr("وش الجديد", "What's new")));
        // the program's picture, the new version, and how many came since the last time
        var who = new DockPanel { Margin = new Thickness(0, 6, 0, 18) };
        try { var img = new Image { Width = 64, Height = 64, Margin = new Thickness(0, 0, 16, 0), Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://oasis-play/Setup/oasis-play.png"))) }; DockPanel.SetDock(img, Dock.Left); who.Children.Add(img); } catch { }
        var ws = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; who.Children.Add(ws);
        ws.Children.Add(new TextBlock { Text = Tr($"تحدّث Oasis Play للنسخة {newest}‏", $"Oasis Play is now {newest}"), FontSize = 26, FontWeight = FontWeight.SemiBold, Foreground = Dlg.Text, TextWrapping = TextWrapping.Wrap });
        ws.Children.Add(new TextBlock { Text = news.Count > 1 ? Tr($"{news.Count} نسخ جديدة من آخر مرة فتحته", $"{news.Count} new versions since you last opened it") : Tr("انتحدّث البرنامج من نفسه", "It updated itself"), FontSize = 18, Foreground = Dlg.Text2, Margin = new Thickness(0, 4, 0, 0) });
        sp.Children.Add(who);
        foreach (var (mark, head, lines) in groups)
        {
            if (lines.Count == 0) continue;
            sp.Children.Add(new TextBlock { Text = mark + " " + head, FontSize = 22, FontWeight = FontWeight.SemiBold, Foreground = Dlg.Text, Margin = new Thickness(0, 10, 0, 6) });
            foreach (var l in lines)
                sp.Children.Add(new TextBlock { Text = "• " + l, FontSize = 19, Foreground = Dlg.Text2, TextWrapping = TextWrapping.Wrap, LineHeight = 30, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(6, 0) });
        }
        if (more > 0)
        {
            string ar = more == 1 ? "تغيير ثاني" : more == 2 ? "تغييرين ثانيين" : more <= 10 ? $"{more} تغييرات ثانية" : $"{more} تغيير ثاني";
            sp.Children.Add(new TextBlock { Text = Tr($"وفيه {ar}.", $"And {more} more {(more == 1 ? "change" : "changes")}."), FontSize = 18, Foreground = Dlg.Text2, Margin = new Thickness(0, 10, 0, 0) });
        }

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
                BoxShadow = BoxShadows.Parse("0 30 80 0 #99000000"), ClipToBounds = true, Child = sp };
            Content = Dlg.Stage(card, Tr("✕ تمام", "✕ OK"));
        }
        KeyDown += (_, _) => Close(); if (!window) PointerPressed += (_, _) => Close();
        Opened += (_, _) => { Pads.Init(); Pads.Poll(); timer.Start(); Shot.After(this); };
        timer.Tick += (_, _) => { if (Pads.Poll() >= 0) Close(); };
        Closed += (_, _) => { timer.Stop(); Pads.Shutdown(); };
    }
}
