// --shot <file.png>: the window saves a picture of itself and closes (to check the look without a screen capture)
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;

namespace OasisPlay;

static class Shot
{
    public static string? File => App.Args.SkipWhile(a => a != "--shot").Skip(1).FirstOrDefault();
    /// --offscreen: pictures and tests on a PC in use, every window outside the screen and never in front
    public static bool Off => App.Args.Contains("--offscreen");
    /// a window of its own (a question, the controller check, "Who's playing?") put outside the screen for a picture (--offscreen): not
    /// full screen, not on top, the size of --size (else 1920x1080)
    public static void Away(Window w)
    {
        if (!Off) return;
        var m = System.Text.RegularExpressions.Regex.Match(App.Args.SkipWhile(a => a != "--size").Skip(1).FirstOrDefault() ?? "", @"^(\d+)x(\d+)$");
        w.WindowState = WindowState.Normal; w.SystemDecorations = SystemDecorations.None; w.Topmost = false; w.ShowActivated = false; w.ShowInTaskbar = false;
        w.Width = m.Success ? int.Parse(m.Groups[1].Value) : 1920; w.Height = m.Success ? int.Parse(m.Groups[2].Value) : 1080;
        w.WindowStartupLocation = WindowStartupLocation.Manual; w.Position = new PixelPoint(-20000, -20000); w.MaxWidth = w.MaxHeight = 20000;
    }
    /// the window in front, as asked; outside the screen (--offscreen) never (it would take the keys from the program in use)
    /// On Windows a window of its own (the questions before a game, the update question, Who are you?, the pad check) got no keys when
    /// the program was not in front just then (the games window under the taskbar, opened by the updater or the desktop): Avalonia's
    /// Activate asks, Windows says no, the keys went to the taskbar. It is taken as the in-game menu's questions take it (GameLauncher
    /// Menu.cs QuestionToFront): the front window's input joined for a moment, else a key press of ours (F24) first; again once shown
    public static void Activate(Window w)
    {
        if (Off) return;
        w.Activate();
        if (!OperatingSystem.IsWindows()) return;
        void Take() { try { if (w.IsVisible && w.TryGetPlatformHandle()?.Handle is { } h && h != 0 && WinFront.Take(h)) { w.Activate(); w.Focus(); } } catch (Exception e) { Ui.Log("front: " + e.Message); } }
        Take(); Dispatcher.UIThread.Post(Take, DispatcherPriority.Background); DispatcherTimer.RunOnce(Take, TimeSpan.FromMilliseconds(350));
    }
    public static void Save(Window w, string f)
    {
        double k = Zoom(w);   // (as After)
        var size = new PixelSize((int)(w.Bounds.Width * k), (int)(w.Bounds.Height * k));
        using var rtb = new RenderTargetBitmap(size, new Vector(96 * k, 96 * k)); rtb.Render(w); rtb.Save(f);
    }
    /// how much a design canvas in the window is made smaller (its Viewbox: the window's content, or the content of a view in it), else 1
    static double Zoom(Window w)
    {
        object? c = w.Content;
        for (int i = 0; i < 4 && c is not Viewbox; i++) c = c is ContentControl cc ? cc.Content : c is Decorator d ? d.Child : null;
        return c is Viewbox { Child: Control ch } vb && vb.Bounds.Width > 0 ? Math.Max(1, ch.Bounds.Width / vb.Bounds.Width) : 1;
    }
    /// the picture as the screen draws it: the window's own composition (the renderer the screen uses), at the window's real size.
    /// RenderTargetBitmap draws with another renderer that drops texts and pictures inside a Viewbox made smaller (Settings in the games
    /// window: buttons with no words, blank button pictures); this one has none of that. False: not possible here (then the old way)
    public static async Task<bool> SnapAsync(Window w, string f, double scale = 1)
    {
        try
        {
            if (ElementComposition.GetElementVisual(w) is not { } vis) return false;
            using var bmp = await vis.Compositor.CreateCompositionVisualSnapshot(vis, scale);
            bmp.Save(f); return true;
        }
        catch (Exception e) { Ui.Log("shot: " + e.Message); return false; }
    }
    /// a picture of a window that stays open after it: the screen's renderer, else the old way
    public static async void SaveLater(Window w, string f) { if (App.Args.Contains("--shot-rtb") || !await SnapAsync(w, f)) try { Save(w, f); } catch (Exception e) { Ui.Log("shot: " + e.Message); } }
    public static void After(Window w)
    {
        var f = File; if (f == null) return;
        DispatcherTimer.RunOnce(async () =>
        {
            // the screen's own renderer first; the old way only when that is not possible (--shot-rtb: the old way, to compare)
            if (App.Args.Contains("--shot-rtb") || !await SnapAsync(w, f))
            {
                // a window drawn on a design canvas made smaller (a Viewbox): the picture at the canvas's own size (a smaller render
                // target drops texts the Viewbox moved: a quirk of RenderTargetBitmap only)
                double k = Zoom(w);
                var size = new PixelSize((int)(w.Bounds.Width * k), (int)(w.Bounds.Height * k));
                using var rtb = new RenderTargetBitmap(size, new Vector(96 * k, 96 * k));
                rtb.Render(w); rtb.Save(f);
            }
            w.Close();
        }, TimeSpan.FromMilliseconds(int.TryParse(App.Args.SkipWhile(a => a != "--shot-wait").Skip(1).FirstOrDefault(), out var ms) ? ms : 800));   // --shot-wait <ms>: for a page that fills itself in
    }
}

/// the front window to one of ours on Windows (Windows lets only the program in front, or the one with the last key press, pick it)
static class WinFront
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool BringWindowToTop(nint h);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, nint p);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, nuint extra);
    /// true: it is in front (already, or now)
    public static bool Take(nint h, bool log = true)
    {
        nint fg = GetForegroundWindow(); if (fg == h) return true;
        uint me = GetCurrentThreadId(), ft = fg == 0 ? 0 : GetWindowThreadProcessId(fg, 0);
        bool join = ft != 0 && ft != me && AttachThreadInput(me, ft, true);
        try { BringWindowToTop(h); SetForegroundWindow(h); } finally { if (join) AttachThreadInput(me, ft, false); }
        if (GetForegroundWindow() != h) { keybd_event(0x87, 0, 0, 0); keybd_event(0x87, 0, 2, 0); SetForegroundWindow(h); }   // (F24: the last key press is ours)
        bool ok = GetForegroundWindow() == h; if (log) Ui.Log($"front: {(ok ? "taken" : "refused")}"); return ok;
    }
}
