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
        try { var md = Path.Combine(Tools, "whats-new.md"); return File.Exists(md) ? File.ReadLines(md).Select(l => Regex.Match(l, @"^##\s+(\d[\d.]*)\s*$")).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList() : new(); }
        catch { return new(); }
    }
    public static List<(string ver, List<string> lines)> News(string from, string to)
    {
        var md = Path.Combine(Tools, "whats-new.md"); var o = new List<(string, List<string>)>(); if (!File.Exists(md)) return o;
        (string ver, List<string> lines)? cur = null; bool ar = false, en = false;   // English: the lines before the Arabic part
        foreach (var l in File.ReadLines(md))
        {
            var m = Regex.Match(l, @"^##\s+(\S+)"); if (m.Success) { cur = (m.Groups[1].Value, new List<string>()); o.Add(cur.Value); ar = false; en = true; continue; }
            if (cur == null) continue;
            if (Regex.IsMatch(l, @"^For \*\*Windows\*\* only|^لـ\*\*ويندوز\*\* بس")) { cur.Value.lines.Clear(); cur = null; continue; }   // a Windows-only version: nothing in it for this PC
            if (l.Contains("<div dir=\"rtl\"")) { ar = true; en = false; continue; }
            if (l.Contains("</div>")) { ar = false; continue; }
            // the changes only (not the "For Windows and Linux" line), and not the ones marked for Windows only;
            // the bold name stays marked ("**name**: the rest"): the window shows the names apart; a line under another starts with two spaces
            if ((Lang.En ? en : ar) && Regex.IsMatch(l, @"^\s*[-*]\s") && !Regex.IsMatch(l, @"\((Windows only|ويندوز بس|Windows|ويندوز)\)"))
                cur.Value.lines.Add((Regex.IsMatch(l, @"^\s{2,}[-*]") ? "  " : "") + Regex.Replace(l.Trim(), @"^[-*]\s+", "").Replace("`", ""));
        }
        var vf = V(from); var vt = V(to);
        return o.Where(s => V(s.Item1) is { } v && (vf == null || v > vf) && (vt == null || v <= vt) && s.Item2.Count > 0).ToList();
    }
}

/// "What's new" after Oasis Play updated itself: full screen, the Oasis colors, any controller button, key or click closes it
public class WhatsNewWindow : Window
{
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    /// window: a normal window in the middle of the screen (Settings opened on the desktop, "What's new in this version"), not the whole screen
    public WhatsNewWindow(List<(string ver, List<string> lines)> news, bool window = false)
    {
        Title = "Oasis Play"; FontFamily = Ui.Font;
        if (window)
        {
            Title = Tr("وش الجديد", "What's new"); WindowStartupLocation = WindowStartupLocation.CenterScreen;
            // 16:9, about two thirds of the screen it opens on, the text scaled to it (the Viewbox below)
            Opened += (_, _) => { var s = Screens.ScreenFromWindow(this) ?? Screens.Primary; if (s == null) return; var wa = s.WorkingArea.Size.ToSize(s.Scaling);
                var w = Math.Min(wa.Width * 0.66, wa.Height * 0.8 * 16 / 9); Width = w; Height = w * 9 / 16;
                Position = new PixelPoint(s.WorkingArea.X + (int)((s.WorkingArea.Width - w * s.Scaling) / 2), s.WorkingArea.Y + (int)((s.WorkingArea.Height - w * 9 / 16 * s.Scaling) / 2)); };
            Width = 1100; Height = 620;
        }
        else { SystemDecorations = SystemDecorations.None; WindowState = WindowState.FullScreen; Topmost = true; }
        Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#0B1428"), 0), new GradientStop(Color.Parse("#0C1830"), 1) } };
        var sp = new StackPanel { Width = 1100, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft };
        // the same as Windows: the new version in the title, a line under it, and the whole screen used on a big TV (it stayed small there)
        var newest = news.Count > 0 ? news[0].ver : "";
        sp.Children.Add(new TextBlock { Text = Tr($"وش الجديد في Oasis Play {newest}‏", $"What's new in Oasis Play {newest}"), FontSize = 46, FontWeight = FontWeight.SemiBold, Foreground = Ui.B("#F3F7F7"), Margin = new Thickness(0, 0, 0, 4) });
        sp.Children.Add(new TextBlock { Text = news.Count > 1 ? Tr("انتحدّث البرنامج من نفسه. أهم التغييرات:", "Oasis Play updated itself. The main changes:") : Tr("انتحدّث البرنامج من نفسه. هذي التغييرات:", "Oasis Play updated itself. Here is what changed:"), FontSize = 24, Foreground = Ui.B("#A9C0D8"), Margin = new Thickness(0, 0, 0, 20) });
        // each change: its bold name ("**Handheld devices**: ...") and the rest. One version: the name and the rest under it.
        // Several (a device that missed updates): only the names, newest first, at most 8, so the screen stays big and readable
        // (it once showed every line of 6 versions in tiny letters); the count of the others under them. Same as Show-WhatsNew.ps1.
        var items = new List<(string ver, string head, string body, bool sub)>();
        foreach (var (ver, lines) in news)
            foreach (var l in lines)
            {
                // ("**name** (a note): the rest": a note in brackets goes with the name, but not "Linux only" itself: this is a Linux PC, and
                // the lines for Windows are left out above; the rest starts with a capital letter in English)
                bool sub = l.StartsWith("  "); var raw = l.Trim(); var m = Regex.Match(raw, @"^\*\*(.+?)\*\*\s*(\([^)]*\))?\s*:?\s*(.*)$");
                string Cap(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;
                bool note = m.Groups[2].Success && !Regex.IsMatch(m.Groups[2].Value, @"^\((Linux only|Linux|لينكس بس|لينكس)\)$");
                items.Add(m.Success ? (ver, m.Groups[1].Value.Trim().TrimEnd(':') + (note ? " " + m.Groups[2].Value : ""),Cap(m.Groups[3].Value.Replace("**", "").Trim()), sub) : (ver, "", raw.Replace("**", ""), sub));
            }
        bool many = news.Count > 1;
        var top = many ? items.Where(i => !i.sub).Take(8).ToList() : items;
        int more = many ? items.Count(i => !i.sub) - top.Count : 0;
        string? last = null;
        foreach (var it in top)
        {
            if (many && it.ver != last) { last = it.ver; sp.Children.Add(new TextBlock { Text = it.ver, FontSize = 26, FontWeight = FontWeight.SemiBold, Foreground = Ui.B("#5FE0D2"), Margin = new Thickness(0, 16, 0, 2) }); }
            var row = new StackPanel { Margin = it.sub ? new Thickness(36, 3, 0, 3) : new Thickness(0, many ? 5 : 9, 0, many ? 5 : 9) };
            if (it.head != "") row.Children.Add(new TextBlock { Text = "• " + it.head, FontSize = 30, FontWeight = FontWeight.SemiBold, Foreground = Ui.B("#F3F7F7"), TextWrapping = TextWrapping.Wrap });
            if ((!many || it.head == "") && it.body != "") row.Children.Add(new TextBlock { Text = (it.head == "" ? "• " : "") + it.body, FontSize = it.sub ? 21 : 23, Foreground = Ui.B(it.head == "" ? "#F3F7F7" : "#C8D6E6"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(it.head == "" ? 0 : 22, 2, 0, 0) });
            sp.Children.Add(row);
        }
        if (more > 0)
        {
            string ar = more == 1 ? "تغيير ثاني" : more == 2 ? "تغييرين ثانيين" : more <= 10 ? $"{more} تغييرات ثانية" : $"{more} تغيير ثاني";
            sp.Children.Add(new TextBlock { Text = Tr($"وفيه {ar} في الإصدارات اللي قبل.", $"And {more} more {(more == 1 ? "change" : "changes")} in the versions before."), FontSize = 23, Foreground = Ui.B("#A9C0D8"), Margin = new Thickness(0, 16, 0, 0) });
        }
        sp.Children.Add(new TextBlock { Text = window ? Tr("اضغط أي زر أو انقر عشان تقفلها", "Press any key or button, or click, to close it") : Tr("اضغط أي زر للمتابعة", "Press any button to go on"), FontSize = 22, Foreground = Ui.B("#A9C0D8"), Margin = new Thickness(0, 36, 0, 0) });
        Content = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, Margin = new Thickness(60), Child = sp };
        KeyDown += (_, _) => Close(); PointerPressed += (_, _) => Close();
        Opened += (_, _) => { Pads.Init(); Pads.Poll(); timer.Start(); Shot.After(this); };
        timer.Tick += (_, _) => { if (Pads.Poll() >= 0) Close(); };
        Closed += (_, _) => { timer.Stop(); Pads.Shutdown(); };
    }
}
