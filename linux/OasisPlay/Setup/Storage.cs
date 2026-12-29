// Settings > Systems and emulators > "Storage", on Windows and Linux: how much each system's games take, and the emulators,
// the games' pictures and videos (ES-DE/ES-DE/downloaded_media), the BIOS and the backups; how much is left on each disk (the install's, the games' when they are on another one).
// Only shown: a line opens its folder. Counted in the background the first time the page shows (a big games folder takes a while).
using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public static class Storage
{
    public record Item(bool system, string en, string ar, string path);

    /// the folders to count, and the games folder (its target when it is a link to another disk)
    public static (List<Item> items, string games) Items(JsonArray catalog)
    {
        var games = Paths.Games;
        try { var t = new DirectoryInfo(games).ResolveLinkTarget(true); if (t != null && t.Exists) games = t.FullName; } catch { }
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in catalog.Select(x => x!)) foreach (var s in e["systems"]!.AsArray().Select(x => x!)) names[(string)s["folder"]!] = (string)s["name"]!;
        var l = new List<Item>();
        if (Directory.Exists(games)) foreach (var d in new DirectoryInfo(games).GetDirectories().OrderBy(d => d.Name)) { var n = names.GetValueOrDefault(d.Name, d.Name); l.Add(new(true, n, n, d.FullName)); }
        var R = Paths.Root;
        if (OperatingSystem.IsWindows()) l.Add(new(false, "Emulators (with their saves)", "المحاكيات (مع ملفات الحفظ)", Path.Combine(R, "Emulators")));   // (Windows: portable copies, their data inside: Storage.ps1)
        else
        {
            l.Add(new(false, "Emulators", "المحاكيات", Path.Combine(R, "Emulators")));
            l.Add(new(false, "Emulators' data and saves (in your home folder)", "بيانات المحاكيات وملفات الحفظ (في مجلدك الرئيسي)", ""));
        }
        l.Add(new(false, "Game pictures and videos", "صور وفيديوهات الألعاب", Path.Combine(R, "ES-DE", "ES-DE", "downloaded_media")));
        l.Add(new(false, "BIOS", "ملفات النظام (BIOS)", Path.Combine(R, "BIOS")));
        l.Add(new(false, "Backups and older saves", "النسخ الاحتياطية وملفات الحفظ القديمة", Path.Combine(R, "Backups")));
        return (l.Where(i => i.path == "" || Directory.Exists(i.path)).ToList(), games);
    }
    /// the emulators' own folders in the home folder (their saves, PS3 / Switch installs and caches)
    static string[] EmuHomeDirs => new[] { EmuDirs.Ds, EmuDirs.Ps2, EmuDirs.Rp, EmuDirs.RpCache, EmuDirs.CemuCfg, EmuDirs.CemuData, EmuDirs.CemuCache, EmuDirs.LiData, EmuDirs.LiCfg, EmuDirs.LiCache, EmuDirs.Xemu, EmuDirs.Xenia, EmuDirs.VitaCfg,
        Path.Combine(Paths.Home, ".var/app/org.DolphinEmu.dolphin-emu"), Path.Combine(Paths.Home, ".var/app/org.libretro.RetroArch") };
    /// the size of a folder, following no links inside it
    public static long Bytes(string path)
    {
        long sum = 0; var st = new Stack<string>(); st.Push(path);
        while (st.Count > 0)
        {
            var d = st.Pop();
            try { foreach (var f in new DirectoryInfo(d).EnumerateFiles()) try { if (f.LinkTarget == null) sum += f.Length; } catch { } } catch { }
            try { foreach (var s in new DirectoryInfo(d).EnumerateDirectories()) if (s.LinkTarget == null) st.Push(s.FullName); } catch { }
        }
        return sum;
    }
    public static string Size(long b) => b >= 1L << 40 ? Tr($"{b / (double)(1L << 40):0.0} تيرا", $"{b / (double)(1L << 40):0.0} TB") : b >= 1 << 30 ? Tr($"{b / (double)(1 << 30):0.0} جيجا", $"{b / (double)(1 << 30):0.0} GB")
        : b >= 1 << 20 ? Tr($"{b / (1 << 20)} ميجا", $"{b / (1 << 20)} MB") : b > 0 ? Tr("أقل من ميجا", "Under 1 MB") : Tr("فاضي", "Empty");

    static Control Bar(double frac, IBrush color)
    {
        var g = new Grid { Height = 8, Margin = new Thickness(0, 6, 0, 0), ColumnDefinitions = new ColumnDefinitions($"{Math.Max(0.001, frac).ToString(System.Globalization.CultureInfo.InvariantCulture)}*,{Math.Max(0.001, 1 - frac).ToString(System.Globalization.CultureInfo.InvariantCulture)}*") };
        g.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = SettingsView.Dim, [Grid.ColumnSpanProperty] = 2 });
        g.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = color });
        return g;
    }
    static Border Line(string title, string right, double? frac, IBrush color, string? path)
    {
        var sp = new StackPanel(); var dp = new DockPanel(); sp.Children.Add(dp);
        var rt = new TextBlock { Text = right, FontSize = 14, Foreground = SettingsView.White, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(rt, Dock.Right); dp.Children.Add(rt);
        dp.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.SemiBold, Foreground = SettingsView.White, TextWrapping = TextWrapping.Wrap });
        if (frac != null) sp.Children.Add(Bar(frac.Value, color));
        var bd = new Border { CornerRadius = new CornerRadius(8), Background = SettingsView.Box, BorderBrush = SettingsView.Dim, BorderThickness = new Thickness(1), Padding = new Thickness(12, 8), Margin = new Thickness(0, 0, 0, 6), Child = sp };
        if (!string.IsNullOrEmpty(path))
        {
            bd.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand); ToolTip.SetTip(bd, path);
            bd.PointerEntered += (_, _) => bd.BorderBrush = SettingsView.Accent; bd.PointerExited += (_, _) => bd.BorderBrush = SettingsView.Dim;
            bd.PointerReleased += (_, _) => WinJobs.Open(path);   // (Windows: Explorer)
        }
        return bd;
    }

    public static StackPanel Page(Dictionary<Control, string> titles, JsonArray catalog)
    {
        var p = new StackPanel { Margin = new Thickness(28, 20, 28, 20) }; titles[p] = Tr("المساحة", "Storage");
        SettingsView.Text(p, Tr("المساحة", "Storage"), 26, SettingsView.White, true, "0,0,0,4");
        SettingsView.Text(p, Tr("كم ياخذ كل جهاز من المساحة، وكم باقي في القرص. اضغط على أي سطر يفتح لك مجلده.", "How much space each system takes, and how much is left on the disk. Press a line to open its folder."), 15, SettingsView.Gray, false, "0,0,0,14");
        var disks = new StackPanel(); p.Children.Add(disks);
        var msg = new TextBlock { FontSize = 14, Margin = new Thickness(0, 10, 0, 8), TextWrapping = TextWrapping.Wrap, Foreground = SettingsView.Gray }; p.Children.Add(msg);
        var list = new StackPanel(); p.Children.Add(list);
        var again = SettingsView.Btn(Tr("احسب من جديد", "Count again")); again.Margin = new Thickness(0, 8, 0, 0); p.Children.Add(again);
        List<Item> items = new(); var res = new ConcurrentDictionary<Item, long>(); bool started = false; int shown = -1;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; System.Threading.Tasks.Task? job = null;
        void Disks(string games)
        {
            disks.Children.Clear(); var seen = new HashSet<string>();
            foreach (var pp in new[] { Paths.Root, games })
            {
                DriveInfo? dr = Paths.Disk(pp);
                if (dr == null || !seen.Add(dr.RootDirectory.FullName)) continue;
                long used = dr.TotalSize - dr.AvailableFreeSpace; bool low = dr.AvailableFreeSpace < Math.Max(20L << 30, dr.TotalSize / 20);
                var what = pp == games && pp != Paths.Root ? Tr("الألعاب", "Games") : "Oasis Play";
                var mp = dr.RootDirectory.FullName.TrimEnd('/'); var name = mp is "" or "/home" or "/var/home" or "/var" ? "" : Path.GetFileName(mp);   // the system disk: no name; an SD card or a second disk: its label (its mount folder)
                if (OperatingSystem.IsWindows()) name = dr.RootDirectory.FullName.Equals(Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase) ? "" : dr.RootDirectory.FullName.TrimEnd('\\');   // (Windows: the drive letter, E:; the Windows drive has none)
                disks.Children.Add(Line(name == "" ? Tr($"قرص الجهاز، فيه {what}", $"This device's disk, with {what}") : Tr($"القرص {name}‏، فيه {what}", $"Disk {name}, with {what}"), Tr($"باقي {Size(dr.AvailableFreeSpace)} من {Size(dr.TotalSize)}", $"{Size(dr.AvailableFreeSpace)} free of {Size(dr.TotalSize)}"),
                    dr.TotalSize > 0 ? used / (double)dr.TotalSize : 0, low ? SettingsView.Amber : SettingsView.Green, dr.RootDirectory.FullName));
                if (low) SettingsView.Text(disks, Tr("المساحة الباقية قليلة: الألعاب الكبيرة والتحديثات تحتاج مكان.", "Little space is left: big games and updates need room."), 13, SettingsView.Amber, false, "4,-2,0,8");
            }
        }
        void Paint()
        {
            list.Children.Clear();
            var done = items.Where(res.ContainsKey).ToList(); long max = Math.Max(1, done.Select(i => res[i]).DefaultIfEmpty(0).Max());
            foreach (var sys in new[] { true, false })
            {
                var grp = done.Where(i => i.system == sys && (!sys || res[i] > 0)).OrderByDescending(i => res[i]).ToList(); if (grp.Count == 0) continue;   // (a system's folder with nothing in it: not shown)
                SettingsView.Text(list, sys ? Tr("الألعاب", "Games") : Tr("الباقي", "The rest"), 18, SettingsView.White, true, "0,10,0,6");
                foreach (var i in grp) list.Children.Add(Line(En ? i.en : i.ar, Size(res[i]), res[i] / (double)max, Ui.B("#3B82F6"), i.path == "" ? null : i.path));
            }
            int left = items.Count - done.Count;
            msg.Text = left > 0 ? Tr($"جاري الحساب … باقي {left} (المجلدات الكبيرة تاخذ دقيقة أو أكثر)", $"Counting … {left} to go (big folders take a minute or more)") : Tr($"✓ المجموع: {Size(items.Sum(i => res.GetValueOrDefault(i)))}", $"✓ All together: {Size(items.Sum(i => res.GetValueOrDefault(i)))}");
        }
        timer.Tick += (_, _) => { if (res.Count != shown) { shown = res.Count; Paint(); } if (job?.IsCompleted == true) { timer.Stop(); Paint(); again.IsEnabled = true; } };
        void Start()
        {
            var (it, games) = Items(catalog); items = it; Disks(games); res.Clear(); shown = -1; again.IsEnabled = false; list.Children.Clear();
            var mine = items.ToList();
            job = System.Threading.Tasks.Task.Run(() => { foreach (var i in mine) res[i] = i.path == "" ? EmuHomeDirs.Where(Directory.Exists).Sum(Bytes) : Bytes(i.path); });
            timer.Start(); Paint();
        }
        again.Click += (_, _) => { try { Start(); } catch (Exception x) { msg.Text = x.Message; } };
        p.PropertyChanged += (_, e) => { if (e.Property == Visual.IsVisibleProperty || e.Property == Visual.BoundsProperty) if (!started && p.IsEffectivelyVisible && p.Bounds.Height > 0) { started = true; try { Start(); } catch (Exception x) { msg.Text = x.Message; } } };
        return p;
    }
}
