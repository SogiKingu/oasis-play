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
            if (l.Contains("<div dir=\"rtl\"")) { ar = true; en = false; continue; }
            if (l.Contains("</div>")) { ar = false; continue; }
            // the changes only (not the "For Windows and Linux" line), and not the ones marked for Windows only
            if ((Lang.En ? en : ar) && Regex.IsMatch(l, @"^\s*[-*]\s") && !Regex.IsMatch(l, @"\((Windows only|ويندوز بس)\)")) cur.Value.lines.Add(Regex.Replace(l.Trim().TrimStart('-', ' '), @"\*\*|`", ""));   // plain words (no Markdown marks)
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
        sp.Children.Add(new TextBlock { Text = Tr("وش الجديد في Oasis Play", "What's new in Oasis Play"), FontSize = 46, FontWeight = FontWeight.Bold, Foreground = Ui.B("#FFF4E2"), Margin = new Thickness(0, 0, 0, 24) });
        foreach (var (ver, lines) in news)
        {
            sp.Children.Add(new TextBlock { Text = Tr("النسخة ", "Version ") + ver, FontSize = 28, FontWeight = FontWeight.SemiBold, Foreground = Ui.B("#F3C98B"), Margin = new Thickness(0, 14, 0, 8) });
            foreach (var l in lines) sp.Children.Add(new TextBlock { Text = "• " + l, FontSize = 24, Foreground = Ui.B("#FFF4E2"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4) });
        }
        sp.Children.Add(new TextBlock { Text = Tr("اضغط أي زر للمتابعة", "Press any button to go on"), FontSize = 22, Foreground = Ui.B("#9DC4C6"), Margin = new Thickness(0, 36, 0, 0) });
        Content = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(60), Child = sp };
        KeyDown += (_, _) => Close(); PointerPressed += (_, _) => Close();
        Opened += (_, _) => { Pads.Init(); Pads.Poll(); timer.Start(); Shot.After(this); };
        timer.Tick += (_, _) => { if (Pads.Poll() >= 0) Close(); };
        Closed += (_, _) => { timer.Stop(); Pads.Shutdown(); };
    }
}
