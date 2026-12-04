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

    /// in the background, once a day: a newer release is downloaded (it goes in the next time Oasis Play opens)
    public static void Check(bool force = false)
    {
        if (!File.Exists(VerFile)) return;
        var have = File.ReadAllText(VerFile).Trim();
        var stamp = Path.Combine(Tools, "oasis-checked.txt");
        if (!force && File.Exists(stamp) && (DateTime.Now - File.GetLastWriteTime(stamp)).TotalHours < 20) return;
        File.WriteAllText(stamp, DateTime.Now.ToString("s"));
        JsonNode rel; try { rel = JsonNode.Parse(Net.GetString($"https://api.github.com/repos/{Repo}/releases/latest"))!; } catch (Exception x) { Log("no answer from GitHub: " + x.Message); return; }
        var ver = ((string)rel["tag_name"]!).TrimStart('v');
        if (V(ver) is not { } nv || V(have) is not { } hv) { Log($"unreadable version '{ver}' / '{have}'"); return; }
        if (nv <= hv) return;
        var ready = Path.Combine(Stage, "ready.txt"); if (File.Exists(ready) && File.ReadAllText(ready).Trim() == ver) return;
        var asset = rel["assets"]!.AsArray().FirstOrDefault(a => Regex.IsMatch((string)a!["name"]!, @"^OasisPlay-Linux-.*\.tar\.gz$"));
        if (asset == null) { Log($"{ver}: the release has no Linux package"); return; }
        try
        {
            if (Directory.Exists(Stage)) Directory.Delete(Stage, true); Directory.CreateDirectory(Stage);
            var tgz = Path.Combine(Stage, "oasis-play.tar.gz"); Net.Download((string)asset["browser_download_url"]!, tgz);
            var p = Process.Start(new ProcessStartInfo("tar") { UseShellExecute = false, ArgumentList = { "-xzf", tgz, "-C", Stage } })!; p.WaitForExit(120000);
            File.Delete(tgz);
            if (!File.Exists(Path.Combine(Stage, "oasis-play"))) throw new Exception("the package has no oasis-play");
            File.WriteAllText(ready, ver);
            Log($"{ver} downloaded: goes in the next time Oasis Play opens");
        }
        catch (Exception x) { Log($"{ver}: download failed: {x.Message}"); try { Directory.Delete(Stage, true); } catch { } }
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
            File.WriteAllText(VerFile, ver);
            if (news) File.WriteAllText(FlagFile, $"{have}|{ver}");   // (not after a repair: the same version)
            Log($"Oasis Play {ver} installed (was {have})");
            Directory.Delete(Stage, true);
            return true;
        }
        catch (Exception x) { Log($"{ver}: install failed: {x.Message}"); try { Directory.Delete(Stage, true); } catch { } return false; }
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
    public WhatsNewWindow(List<(string ver, List<string> lines)> news)
    {
        Title = "Oasis Play"; SystemDecorations = SystemDecorations.None; WindowState = WindowState.FullScreen; Topmost = true; FontFamily = Ui.Font;
        Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#1B4350"), 0), new GradientStop(Color.Parse("#0C232B"), 1) } };
        var sp = new StackPanel { Width = 1100, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft };
        // the same as Windows: the new version in the title, a line under it, and the whole screen used on a big TV (it stayed small there)
        var newest = news.Count > 0 ? news[0].ver : "";
        sp.Children.Add(new TextBlock { Text = Tr($"وش الجديد في Oasis Play {newest}‏", $"What's new in Oasis Play {newest}"), FontSize = 46, FontWeight = FontWeight.Bold, Foreground = Ui.B("#FFF4E2"), Margin = new Thickness(0, 0, 0, 4) });
        sp.Children.Add(new TextBlock { Text = news.Count > 1 ? Tr("انتحدّث البرنامج من نفسه. أهم التغييرات:", "Oasis Play updated itself. The main changes:") : Tr("انتحدّث البرنامج من نفسه. هذي التغييرات:", "Oasis Play updated itself. Here is what changed:"), FontSize = 24, Foreground = Ui.B("#9DC4C6"), Margin = new Thickness(0, 0, 0, 20) });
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
            if (many && it.ver != last) { last = it.ver; sp.Children.Add(new TextBlock { Text = it.ver, FontSize = 26, FontWeight = FontWeight.Bold, Foreground = Ui.B("#F3C98B"), Margin = new Thickness(0, 16, 0, 2) }); }
            var row = new StackPanel { Margin = it.sub ? new Thickness(36, 3, 0, 3) : new Thickness(0, many ? 5 : 9, 0, many ? 5 : 9) };
            if (it.head != "") row.Children.Add(new TextBlock { Text = "• " + it.head, FontSize = 30, FontWeight = FontWeight.Bold, Foreground = Ui.B("#FFF4E2"), TextWrapping = TextWrapping.Wrap });
            if ((!many || it.head == "") && it.body != "") row.Children.Add(new TextBlock { Text = (it.head == "" ? "• " : "") + it.body, FontSize = it.sub ? 21 : 23, Foreground = Ui.B(it.head == "" ? "#FFF4E2" : "#C9DCDD"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(it.head == "" ? 0 : 22, 2, 0, 0) });
            sp.Children.Add(row);
        }
        if (more > 0)
        {
            string ar = more == 1 ? "تغيير ثاني" : more == 2 ? "تغييرين ثانيين" : more <= 10 ? $"{more} تغييرات ثانية" : $"{more} تغيير ثاني";
            sp.Children.Add(new TextBlock { Text = Tr($"وفيه {ar} في الإصدارات اللي قبل.", $"And {more} more {(more == 1 ? "change" : "changes")} in the versions before."), FontSize = 23, Foreground = Ui.B("#9DC4C6"), Margin = new Thickness(0, 16, 0, 0) });
        }
        sp.Children.Add(new TextBlock { Text = Tr("اضغط أي زر للمتابعة", "Press any button to go on"), FontSize = 22, Foreground = Ui.B("#9DC4C6"), Margin = new Thickness(0, 36, 0, 0) });
        Content = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, Margin = new Thickness(60), Child = sp };
        KeyDown += (_, _) => Close(); PointerPressed += (_, _) => Close();
        Opened += (_, _) => { Pads.Init(); Pads.Poll(); timer.Start(); Shot.After(this); };
        timer.Tick += (_, _) => { if (Pads.Poll() >= 0) Close(); };
        Closed += (_, _) => { timer.Stop(); Pads.Shutdown(); };
    }
}
