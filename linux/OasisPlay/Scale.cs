// How large Oasis Play draws on a big screen (Linux). Avalonia takes the desktop's own scaling (Xft.dpi, set by KDE / GNOME) and, without
// it, guesses from the screen's size in millimetres. A TV gives no usable size and Steam's Game Mode (gamescope, Bazzite, SteamOS) sets no
// Xft.dpi, so a 4K TV was drawn at 1x: every screen tiny in a corner of the TV (a tester's Bazzite PC, 0.25.0, 2026-12-13).
// Now, with no scaling from the desktop: the screen's height over 1080, in quarter steps (4K = 2x, 1440p and smaller = 1x), the same size
// a 1080p screen shows. Windows scales by itself (its own display setting): nothing done there.
// OASIS_SCALE=<factor> (or Avalonia's own AVALONIA_GLOBAL_SCALE_FACTOR) wins; OASIS_FAKE_SCREEN=<w>x<h> tests the choice without a big screen.
using System.Runtime.InteropServices;

namespace OasisPlay;

static class Scale
{
    [DllImport("libX11.so.6")] static extern IntPtr XOpenDisplay(IntPtr name);
    [DllImport("libX11.so.6")] static extern int XCloseDisplay(IntPtr d);
    [DllImport("libX11.so.6")] static extern int XDefaultScreen(IntPtr d);
    [DllImport("libX11.so.6")] static extern int XDisplayWidth(IntPtr d, int screen);
    [DllImport("libX11.so.6")] static extern int XDisplayHeight(IntPtr d, int screen);
    [DllImport("libX11.so.6")] static extern IntPtr XGetDefault(IntPtr d, string program, string option);

    /// the factor for a screen this tall, with no scaling from the desktop
    public static double For(int height) => height < 1600 ? 1 : Math.Round(height / 1080.0 * 4) / 4;

    /// called once, before Avalonia starts (it reads the factor when it starts)
    public static void Pick()
    {
        if (!OperatingSystem.IsLinux()) return;
        try
        {
            const string Av = "AVALONIA_GLOBAL_SCALE_FACTOR";
            if (Environment.GetEnvironmentVariable("OASIS_SCALE") is { Length: > 0 } own) { Environment.SetEnvironmentVariable(Av, own); Ui.Log($"scale: {own} (OASIS_SCALE)"); return; }
            if (Environment.GetEnvironmentVariable(Av) is { Length: > 0 } set) { Ui.Log($"scale: {set} (already set)"); return; }   // (also the one a first oasis-play passed on to the next)
            if (Environment.GetEnvironmentVariable("AVALONIA_SCREEN_SCALE_FACTORS") is { Length: > 0 }) return;
            int w, h; string? dpi = null;
            var fake = System.Text.RegularExpressions.Regex.Match(Environment.GetEnvironmentVariable("OASIS_FAKE_SCREEN") ?? "", @"^(\d+)x(\d+)$");
            if (fake.Success) { w = int.Parse(fake.Groups[1].Value); h = int.Parse(fake.Groups[2].Value); }
            else
            {
                var d = XOpenDisplay(IntPtr.Zero); if (d == IntPtr.Zero) return;
                try { var s = XDefaultScreen(d); w = XDisplayWidth(d, s); h = XDisplayHeight(d, s); var p = XGetDefault(d, "Xft", "dpi"); if (p != IntPtr.Zero) dpi = Marshal.PtrToStringAnsi(p); }
                finally { XCloseDisplay(d); }
            }
            if (dpi != null) { Ui.Log($"scale: the desktop's own (Xft.dpi {dpi}), screen {w}x{h}"); return; }
            var f = For(h);
            Ui.Log($"scale: screen {w}x{h}, no desktop scaling: {f:0.##}x");
            if (f > 1) Environment.SetEnvironmentVariable(Av, f.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        catch (Exception e) { Ui.Log("scale: " + e.Message); }
    }
}
