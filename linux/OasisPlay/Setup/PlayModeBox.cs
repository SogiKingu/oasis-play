// Settings > Playing > Quality > "While you play" (as the PowerShell Settings had it, installer/PlayMode.ps1 before 0.27; the work is done by
// Tools/GameLauncher/play-mode.ps1 on Windows and PlayMode.cs on Linux when a game starts, and put back when it closes):
//   the notifications quiet while playing (on by default), and the apps the player picks closed while playing, opened again after.
//   The apps offered: the ones running now that take the most memory (not Windows' own, not Oasis Play's), and the ones picked before.
//   Every change is written at once to Tools/play-mode.json ({ "quiet": true, "close": [ { "name", "path" } ] }, the same file on both).
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public partial class SettingsView
{
    static string PlayModeFile => Path.Combine(Paths.Root, "Tools", "play-mode.json");
    // the same programs PlayMode.ps1 never offers (Windows' own, the console, the old games screen)
    static readonly Regex PlaySkip = new(@"^(explorer|dwm|csrss|winlogon|svchost|System|Idle|Registry|smss|lsass|services|wininit|fontdrvhost|sihost|ctfmon|taskhostw|RuntimeBroker|SearchHost|StartMenuExperienceHost|ShellExperienceHost|TextInputHost|ApplicationFrameHost|SystemSettings|MsMpEng|NisSrv|SecurityHealth.*|audiodg|conhost|powershell|pwsh|WindowsTerminal|OpenConsole|LockApp|Widgets|WidgetService|PhoneExperienceHost|CrossDeviceService|dllhost|smartscreen|SgrmBroker|spoolsv|WmiPrvSE|ES-DE|StartGames|GameLauncher)$", RegexOptions.IgnoreCase);

    void PlayModeKit(Panel page)
    {
        JsonObject cfg; try { cfg = JsonNode.Parse(File.ReadAllText(PlayModeFile)) as JsonObject ?? new(); } catch { cfg = new(); }
        bool quiet = true; try { if (cfg["quiet"] is JsonNode q) quiet = (bool)q; } catch { }
        var close = new List<(string name, string path)>();
        try { if (cfg["close"] is JsonArray ca) foreach (var a in ca) if ((string?)a?["path"] is { Length: > 0 } p) close.Add(((string?)a!["name"] ?? Path.GetFileNameWithoutExtension(p), p)); } catch { }
        void Save()
        {
            try
            {
                cfg["quiet"] = quiet; cfg["close"] = new JsonArray(close.Select(c => (JsonNode?)new JsonObject { ["name"] = c.name, ["path"] = c.path }).ToArray());
                Directory.CreateDirectory(Path.GetDirectoryName(PlayModeFile)!);
                File.WriteAllText(PlayModeFile, cfg.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }), new System.Text.UTF8Encoding(false));
            }
            catch (Exception e) { Ui.Log("play mode: " + e.Message); }
        }
        var qb = new CheckBox { IsChecked = quiet };
        KSwitchBox(page, OperatingSystem.IsWindows() ? Tr("سكّت إشعارات ويندوز وأنت تلعب", "Quiet Windows' notifications while you play") : Tr("سكّت الإشعارات وأنت تلعب", "Quiet the notifications while you play"),
            Tr("ترجع أول ما تقفل اللعبة.", "They come back as soon as the game closes."), qb);
        qb.IsCheckedChanged += (_, _) => { quiet = qb.IsChecked == true; Save(); };

        var box = KBox(page, Tr("برامج تنقفل وأنت تلعب", "Apps closed while you play"), Tr("تنقفل مثل زر X وترجع بعد اللعبة. لو برنامج يبي يحفظ شي يبقى مفتوح، فما يضيع شي.", "Closed as with X, opened again after the game. An app that wants to save something stays open, so nothing is lost."));
        bool can = OperatingSystem.IsWindows() || DesktopApps.IsKde;   // (elsewhere on Linux nothing can close an app as its X does: DesktopApps.cs)
        if (OperatingSystem.IsLinux()) box.Children.Add(KSmall(Tr("هذا الخيار يشتغل على سطح مكتب KDE بس. على واجهات لينكس الثانية تبقى البرامج مفتوحة.", "Works on the KDE desktop only. On other Linux desktops the apps stay open.")));
        var list = new StackPanel { Margin = new Thickness(0, 10, 0, 0) }; box.Children.Add(list);
        var wait = KSmall(Tr("جاري قراية البرامج الشغّالة…", "Reading the apps running now…"), 15); list.Children.Add(wait);
        void Add(string path, string name, long mem)
        {
            if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(path);   // (a program with no name of its own showed an empty line)
            var cb = new CheckBox { IsChecked = close.Any(c => string.Equals(c.path, path, StringComparison.OrdinalIgnoreCase)) };
            var dp = new DockPanel();
            var sw = KSwitch(cb); sw.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(sw, Dock.Right); dp.Children.Add(sw);
            var sz = new TextBlock { Text = mem <= 0 ? Tr("مو شغّال الحين", "not running now") : mem >= 1L << 30 ? Tr($"{mem / (double)(1L << 30):0.0} جيجا", $"{mem / (double)(1L << 30):0.0} GB") : Tr($"{mem / (1L << 20):N0} ميجا", $"{mem / (1L << 20):N0} MB"),
                FontSize = 15, Foreground = ShText3, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            DockPanel.SetDock(sz, Dock.Right); dp.Children.Add(sz);
            var nm = new TextBlock { Text = name, FontSize = 17, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };   // (its own text: an English name inside an Arabic line put the size away from its word)
            ToolTip.SetTip(nm, path); dp.Children.Add(nm);
            list.Children.Add(new Border { BorderBrush = ShLine, BorderThickness = new Thickness(0, list.Children.Count > 0 ? 1 : 0, 0, 0), Padding = new Thickness(2, 10), Child = dp });
            cb.IsCheckedChanged += (_, _) => { close.RemoveAll(c => string.Equals(c.path, path, StringComparison.OrdinalIgnoreCase)); if (cb.IsChecked == true) close.Add((name, path)); Save(); };
        }
        Task.Run(RunningApps).ContinueWith(t => Dispatcher.UIThread.Post(() =>
        {
            list.Children.Remove(wait);
            var running = t.IsCompletedSuccessfully ? t.Result : new();
            var shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, path) in close.ToList()) { var r = running.FirstOrDefault(x => string.Equals(x.path, path, StringComparison.OrdinalIgnoreCase)); Add(path, name, r.path != null ? r.mem : 0); shown.Add(path); }
            foreach (var r in running) if (shown.Add(r.path)) Add(r.path, r.name, r.mem);
            if (list.Children.Count == 0 && can) list.Children.Add(KSmall(Tr("ما فيه برامج كبيرة شغّالة الحين.", "No big apps are running now."), 15));
        }));
    }

    /// the apps running now, biggest first (one line per program file, as PlayMode.ps1: Get-Process grouped by its Path), at most 8
    static List<(string path, string name, long mem)> RunningApps()
    {
        if (OperatingSystem.IsLinux()) return DesktopApps.IsKde ? DesktopApps.Running().Take(8).Select(a => (a.Path, a.Name, a.Mem)).ToList() : new();
        var root = Paths.Root.TrimEnd('\\') + "\\"; var win = (Environment.GetEnvironmentVariable("windir") ?? @"C:\Windows").TrimEnd('\\') + "\\";
        var by = new Dictionary<string, (string name, long mem)>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
            using (p)
                try
                {
                    if (PlaySkip.IsMatch(p.ProcessName) || p.ProcessName.Equals("oasis-play", StringComparison.OrdinalIgnoreCase)) continue;   // (another copy of this program too)
                    var path = ImagePath(p.Id); if (path == null) continue;
                    if (path.StartsWith(root, StringComparison.OrdinalIgnoreCase) || path.StartsWith(win, StringComparison.OrdinalIgnoreCase)) continue;
                    long mem = 0; try { mem = p.WorkingSet64; } catch { }
                    if (by.TryGetValue(path, out var had)) { by[path] = (had.name, had.mem + mem); continue; }
                    string name = p.ProcessName; try { if (FileVersionInfo.GetVersionInfo(path).FileDescription is { Length: > 0 } d) name = d.Trim(); } catch { }   // (Get-Process' Description)
                    by[path] = (name, mem);
                }
                catch { }
        return by.OrderByDescending(x => x.Value.mem).Take(8).Select(x => (x.Key, x.Value.name, x.Value.mem)).ToList();
    }
    /// a running program's file, without opening its memory (the limited right works for most programs not run as administrator)
    static string? ImagePath(int pid)
    {
        if (!OperatingSystem.IsWindows()) return null;
        var h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return null;   // PROCESS_QUERY_LIMITED_INFORMATION
        try { var sb = new System.Text.StringBuilder(1024); int n = sb.Capacity; return QueryFullProcessImageNameW(h, 0, sb, ref n) ? sb.ToString(0, n) : null; }
        finally { CloseHandle(h); }
    }
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, int flags, System.Text.StringBuilder name, ref int size);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
}
