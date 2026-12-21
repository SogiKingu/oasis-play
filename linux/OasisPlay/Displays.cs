// More than one screen: which one Oasis Play opens on. By itself the system's main screen; or one picked in Settings > Playing > Look,
// whatever the main one is (screen.json in the user's own state folder: it belongs to this PC, never to the games' drive).
// One rule for the rest: the emulators, their menu and the questions go to the screen Oasis Play is on.
//   Windows: a game's windows are moved there as they show (KeepGame; an emulator opens where it was closed last), RetroArch is told
//   its number before it starts. Linux: KWin moves them (Emulators.cs KeepScreen); other Wayland desktops let no program do that, and
//   Steam's Game Mode has one screen.
// A screen is known by the system's own path for it (its model and the socket it is in), not by its number, which changes. The one
// picked not there (off, unplugged, a handheld off its dock): the main screen, and the pick is kept for when it is back.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace OasisPlay;

public static class Displays
{
    /// a screen: Id is the steady one, Name for the person ("LG TV"), Area in the desktop's pixels
    public sealed record One(string Id, string Name, PixelRect Area, PixelRect Work, double Scale, bool Main);

    static string File_ => Path.Combine(GameSetting.TestStore ?? Paths.UserState, "screen.json");
    /// the one picked (null: the main screen)
    public static (string id, string name)? Picked()
    {
        try { var j = JsonNode.Parse(File.ReadAllText(File_)); return (string?)j?["id"] is { Length: > 0 } id ? (id, (string?)j["name"] ?? "") : null; } catch { return null; }
    }
    public static void Pick(One? s)
    {
        if (s == null) File.Delete(File_);
        else Setup.SaveJob.Write(File_, new JsonObject { ["id"] = s.Id, ["name"] = s.Name }.ToJsonString());
        Ui.Log("screen: opens on " + (s == null ? "the main one" : $"{s.Name} ({s.Id})") + " from now on");
    }

    // ---------------- the screens there are, left to right
    /// a test: OASIS_FAKE_SCREENS="id|name|x,y,w,h|main;..." (nothing is moved then)
    static string? Fake => Environment.GetEnvironmentVariable("OASIS_FAKE_SCREENS") is { Length: > 0 } f ? f : null;
    public static List<One> List(TopLevel w)
    {
        var l = new List<One>();
        try
        {
            if (Fake is { } f)
                foreach (var p in f.Split(';').Select(x => x.Split('|')))
                { var n = p[2].Split(',').Select(int.Parse).ToArray(); var r = new PixelRect(n[0], n[1], n[2], n[3]); l.Add(new One(p[0], p[1], r, r, 1, p.Length > 3 && p[3] == "main")); }
            else
            {
                var ids = OperatingSystem.IsWindows() ? WinIds() : new();
                foreach (var s in w.Screens!.All)
                {
                    var nm = s.DisplayName ?? ""; var id = ids.FirstOrDefault(x => x.area == s.Bounds).id ?? nm;
                    if (!OperatingSystem.IsWindows()) nm = EdidName(nm) ?? nm;
                    l.Add(new One(id != "" ? id : $"{s.Bounds}", nm, s.Bounds, s.WorkingArea, s.Scaling, s.IsPrimary));
                }
            }
        }
        catch (Exception e) { Ui.Log("screen: list: " + e.Message); }
        l = l.OrderBy(s => s.Area.X).ThenBy(s => s.Area.Y).ToList();
        // no name, or two of the same: with their number
        return l.Select((s, i) => s with { Name = s.Name.Trim() == "" || s.Name.StartsWith(@"\\") ? Lang.Tr($"شاشة {i + 1}", $"Screen {i + 1}") : l.Count(x => x.Name == s.Name) > 1 ? $"{s.Name} ({i + 1})" : s.Name }).ToList();
    }
    /// the one picked among these: the same path, else the same model when there is only one of it (another socket); null: not there
    public static One? Find(List<One> l, string id)
    {
        if (l.FirstOrDefault(s => s.Id == id) is { } same) return same;
        static string Model(string x) => x.Split('#') is { Length: > 2 } p ? p[1] : "";
        var m = l.Where(s => Model(id) != "" && Model(s.Id) == Model(id)).ToList(); return m.Count == 1 ? m[0] : null;
    }
    /// where Oasis Play opens
    public static One? Target(TopLevel w)
    {
        var l = List(w); var env = Environment.GetEnvironmentVariable("OASIS_SCREEN");   // (the games window's own screen, for the program it starts a game with)
        return (env is { Length: > 0 } ? Find(l, env) : null) ?? (Picked() is { } p ? Find(l, p.id) : null) ?? l.FirstOrDefault(s => s.Main) ?? l.FirstOrDefault();
    }

    // ---------------- Oasis Play's own windows
    static Window? home;
    /// the games window: the games and their questions go where it is
    public static void Home(Window w) { home = w; w.Closed += (_, _) => { if (home == w) home = null; }; }
    static One? Here(TopLevel w)
    {
        if (home is { } h && h != w && Fake == null && h.Screens.ScreenFromWindow(h) is { } s && List(h).FirstOrDefault(x => x.Area == s.Bounds) is { } o) return o;
        return Target(w);
    }
    /// the screen Oasis Play is on, for a window placed by hand (the notices over a game)
    public static One? Screen(TopLevel w) => Here(w);
    static bool Off(Window w) => Fake != null || App.Args.Contains("--offscreen") || App.Args.Contains("--shot") && w.Position.X < -10000;
    /// a window about to show: on the screen Oasis Play is on (nothing at all with one screen)
    public static void Aim(Window w)
    {
        try
        {
            if (Off(w) || w.Screens.All.Count < 2 || Here(w) is not { } t) return;
            w.Position = new PixelPoint(t.Work.X + t.Work.Width / 4, t.Work.Y + t.Work.Height / 4);   // (CenterScreen and full screen go by the screen it is on)
            w.Opened += (_, _) => { if (w.Screens.ScreenFromWindow(w) is { } s && s.Bounds != t.Area) { Ui.Log($"screen: {w.GetType().Name} opened on {s.DisplayName}: moved to {t.Name}"); Move(w, t); } };
        }
        catch (Exception e) { Ui.Log("screen: " + e.Message); }
    }
    /// a window that shows already: to that screen, full screen kept
    public static void Move(Window w, One t)
    {
        if (Off(w)) return;
        if (OperatingSystem.IsLinux() && w.WindowState != WindowState.Normal) { Task.Run(() => Desktop.OursTo(t.Id)); return; }   // (full screen: the window manager's to move)
        var was = w.WindowState; if (was != WindowState.Normal) w.WindowState = WindowState.Normal;
        if (was == WindowState.Normal)
        {
            double fw = Math.Min(w.Width, t.Work.Width / t.Scale * 0.94), fh = Math.Min(w.Height, t.Work.Height / t.Scale * 0.92); if (w.SizeToContent == SizeToContent.Manual) { w.Width = fw; w.Height = fh; }
            w.Position = new PixelPoint(t.Work.X + (int)((t.Work.Width - fw * t.Scale) / 2), t.Work.Y + (int)((t.Work.Height - fh * t.Scale) / 2));
        }
        else { w.Position = new PixelPoint(t.Work.X + t.Work.Width / 4, t.Work.Y + t.Work.Height / 4); w.WindowState = was; }
    }
    /// the screen this window is on
    public static One? Of(Window w) => Fake != null ? Target(w) : w.Screens.ScreenFromWindow(w) is { } s ? List(w).FirstOrDefault(x => x.Area == s.Bounds) : null;

    // ---------------- Linux: the screen's own name (its EDID), "HDMI-1" says little
    static string? EdidName(string port)
    {
        try
        {
            foreach (var d in Directory.GetDirectories("/sys/class/drm", "card*-*"))
            {
                static string N(string s) => s.Replace("-A-", "-").Replace("-", "").ToLowerInvariant();   // (X11 "HDMI-1", the kernel "card1-HDMI-A-1")
                var dn = Path.GetFileName(d); if (N(dn[(dn.IndexOf('-') + 1)..]) != N(port)) continue;
                var b = File.ReadAllBytes(Path.Combine(d, "edid"));
                for (int i = 54; i + 18 <= 126 && b.Length >= 128; i += 18) if (b[i] == 0 && b[i + 1] == 0 && b[i + 3] == 0xFC) return System.Text.Encoding.ASCII.GetString(b, i + 5, 13).Split('\n')[0].Trim() is { Length: > 0 } n ? n : null;
            }
        }
        catch { }
        return null;
    }

    // ---------------- Windows
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct MONITORINFOEX { public int cb; public RECT rcMonitor, rcWork; public uint flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dev; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DISPLAY_DEVICE { public int cb; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string text; public uint flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string key; }
    delegate bool MonProc(nint mon, nint dc, ref RECT r, nint data);
    delegate bool WinProc(nint h, nint data);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(nint dc, nint clip, MonProc f, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(nint mon, ref MONITORINFOEX mi);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string dev, uint i, ref DISPLAY_DEVICE dd, uint flags);
    [DllImport("user32.dll")] static extern bool EnumWindows(WinProc f, nint data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] static extern bool IsZoomed(nint h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out RECT r);
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint h, uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint h, int cmd);

    static List<(string id, PixelRect area, nint mon)> WinIds()
    {
        var l = new List<(string, PixelRect, nint)>();
        EnumDisplayMonitors(0, 0, (nint m, nint _, ref RECT _, nint _) =>
        {
            var mi = Info(m); var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            l.Add((EnumDisplayDevicesW(mi.dev, 0, ref dd, 1) && dd.id != "" ? dd.id : mi.dev, Rect(mi.rcMonitor), m)); return true;   // (1: the path, \\?\DISPLAY#GSM5B09#...)
        }, 0);
        return l;
    }
    static MONITORINFOEX Info(nint m) { var mi = new MONITORINFOEX { cb = Marshal.SizeOf<MONITORINFOEX>(), dev = "" }; GetMonitorInfoW(m, ref mi); return mi; }
    static PixelRect Rect(RECT r) => new(r.L, r.T, r.R - r.L, r.B - r.T);

    /// Windows: the screen a game goes to and its number as RetroArch counts them (from 1; 0: one screen, nothing to do). On the window's thread
    public static (nint mon, int number) GameScreen()
    {
        if (!OperatingSystem.IsWindows() || Fake != null) return (0, 0);
        try
        {
            var l = WinIds(); if (l.Count < 2) return (0, 0);
            nint mon = 0; if (home?.TryGetPlatformHandle()?.Handle is { } h && h != 0 && !App.Args.Contains("--offscreen")) mon = MonitorFromWindow(h, 2);
            if (mon == 0 && Picked() is { } p) mon = Find(l.Select(x => new One(x.id, "", x.area, x.area, 1, false)).ToList(), p.id) is { } o ? l.First(x => x.id == o.Id).mon : 0;
            if (mon == 0) mon = l.FirstOrDefault(x => (Info(x.mon).flags & 1) != 0).mon;
            return (mon, l.FindIndex(x => x.mon == mon) + 1);
        }
        catch (Exception e) { Ui.Log("screen: game: " + e.Message); return (0, 0); }
    }
    /// Windows: while the game runs, each new window of the emulator goes to that screen (and stays there for its first seconds, when
    /// emulators put back their old place or go full screen); after that it is the player's to move
    public static void KeepGame(Process p, nint mon)
    {
        if (mon == 0) return;
        new Thread(() =>
        {
            var seen = new Dictionary<nint, Stopwatch>(); var sw = Stopwatch.StartNew(); uint pid = (uint)p.Id;
            try
            {
                while (!p.HasExited)
                {
                    EnumWindows((h, _) =>
                    {
                        GetWindowThreadProcessId(h, out var wp); if (wp != pid || !IsWindowVisible(h) || IsIconic(h)) return true;
                        if (!GetWindowRect(h, out var r) || r.R - r.L < 200 || r.B - r.T < 120) return true;
                        if (!seen.TryGetValue(h, out var t)) seen[h] = t = Stopwatch.StartNew();
                        if (t.ElapsedMilliseconds < 12000 && MonitorFromWindow(h, 2) is var at && at != mon) Put(h, r, at, mon);
                        return true;
                    }, 0);
                    Thread.Sleep(sw.ElapsedMilliseconds < 30000 ? 40 : 400);
                }
            }
            catch (Exception e) { Ui.Log("screen: game: " + e.Message); }
        }) { IsBackground = true, Name = "the game's screen" }.Start();
    }
    static void Put(nint h, RECT r, nint from, nint to)
    {
        const uint F = 0x0004 | 0x0010 | 0x4000;   // (its place among the windows and the focus as they are; not waited for: a busy emulator)
        var a = Info(from); var b = Info(to); var A = Rect(a.rcMonitor); var B = Rect(b.rcMonitor); var W = Rect(b.rcWork); var R = Rect(r);
        if (Math.Abs(R.X - A.X) <= 2 && Math.Abs(R.Y - A.Y) <= 2 && Math.Abs(R.Width - A.Width) <= 4 && Math.Abs(R.Height - A.Height) <= 4) SetWindowPos(h, 0, B.X, B.Y, B.Width, B.Height, F);   // (full screen)
        else
        {
            bool max = IsZoomed(h); if (max) ShowWindowAsync(h, 9);
            int w = Math.Min(max ? W.Width * 8 / 10 : R.Width, W.Width), hh = Math.Min(max ? W.Height * 8 / 10 : R.Height, W.Height);
            SetWindowPos(h, 0, W.X + (W.Width - w) / 2, W.Y + (W.Height - hh) / 2, w, hh, F); if (max) ShowWindowAsync(h, 3);
        }
        Ui.Log($"screen: the game's window moved from {A} to {B}");
    }
}
