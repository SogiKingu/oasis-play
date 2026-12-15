// Settings from the games with no waiting (Windows): a few seconds after the games open, Settings (Install.ps1 -Settings -FromGames
// -Warm <pid>) is started hidden and waits, ready. Opening Settings then only wakes it (the event below) and it shows at once, over
// the games' window in the same place and size (%TEMP%\oasis-settings-place.txt). When it closes, a new one is started hidden.
// No warm one (not started yet, or it closed by itself): Settings starts as before, reading the same place file.
// Linux keeps starting it when it is asked for (oasis-play settings --from-games).
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    EventWaitHandle? settingsWake;   // Local\OasisPlay.Settings.<pid>: the warm Settings waits on it
    Process? settingsWarm;
    bool closing;

    /// pictures, tests and the speed test: no Settings waiting behind them
    static bool WarmWanted => OperatingSystem.IsWindows() && !Offscreen && !App.Args.Contains("--shot") && !App.Args.Contains("--bench") && !App.Args.Contains("--size");

    void SettingsInit()
    {
        if (!WarmWanted) return;
        try { settingsWake = new EventWaitHandle(false, EventResetMode.AutoReset, $"Local\\OasisPlay.Settings.{Environment.ProcessId}"); }
        catch (Exception e) { Ui.Log("library: settings event: " + e.Message); return; }
        Closed += (_, _) => SettingsStop();
    }

    /// a warm Settings about 3 s from now (after the window first shows, and after each one closes)
    void SettingsWarmLater() { if (settingsWake != null && !closing) DispatcherTimer.RunOnce(SettingsWarmStart, TimeSpan.FromSeconds(3)); }

    void SettingsWarmStart()
    {
        if (settingsWake == null || closing || LibData.KidsOnly || settingsWarm is { HasExited: false }) return;
        var ps1 = Path.Combine(Paths.Root, "Tools", "Setup", "Install.ps1");
        if (!File.Exists(ps1)) { Ui.Log("library: settings warm: no " + ps1); return; }
        try
        {
            var psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };   // (no console flashing up behind the games)
            foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-STA", "-WindowStyle", "Hidden", "-File", ps1, "-Settings", "-FromGames", "-Warm", Environment.ProcessId.ToString() }) psi.ArgumentList.Add(a);
            settingsWarm = Process.Start(psi);
            Ui.Log($"library: settings warm started (pid {settingsWarm?.Id})");
        }
        catch (Exception e) { Ui.Log("library: settings warm: " + e.Message); settingsWarm = null; }
    }

    /// the games close: the hidden Settings with them
    void SettingsStop()
    {
        closing = true;
        try { if (settingsWarm is { HasExited: false } p) { p.Kill(true); Ui.Log("library: settings warm stopped"); } } catch { }
        settingsWarm = null;
        try { settingsWake?.Dispose(); } catch { }
        settingsWake = null;
    }

    /// Settings, from the systems' tile, the top bar or the menu: "Close" there closes the games too, "Back to games" reads them again
    void OpenSettings()
    {
        Action after = () => { if (ClosedForGood()) Close(); else Reload(); };
        if (!OperatingSystem.IsWindows()) { Run(Lang.Tr("يفتح الإعدادات...", "Opening Settings..."), SettingsCommand(), after); return; }
        SettingsPlace();
        if (settingsWarm is { HasExited: false } p && settingsWake != null)
        {
            settingsWarm = null;
            try
            {
                Topmost = false; AllowSetForegroundWindow(-1);   // (as Run does: the hidden Settings, a process in the background, may come over the games and get the keys)
                settingsWake.Set();
                Ui.Log("library: settings shown (warm)");
                running = p; v.Busy = null; v.InvalidateVisual();
                Watch(p, () => { after(); SettingsWarmLater(); });
                return;
            }
            catch (Exception e) { Ui.Log("library: settings warm: " + e.Message); running = null; }
        }
        Ui.Log("library: settings shown (cold)");
        Run(Lang.Tr("يفتح الإعدادات...", "Opening Settings..."), SettingsCommand(), () => { after(); SettingsWarmLater(); });
    }

    /// where the games' window is, for Settings to open in the same place: "x y w h state" (pixels; state full, max or normal)
    void SettingsPlace()
    {
        try
        {
            double k = RenderScaling;
            var state = WindowState == WindowState.FullScreen ? "full" : WindowState == WindowState.Maximized ? "max" : "normal";
            var line = $"{Position.X} {Position.Y} {Math.Round(Bounds.Width * k)} {Math.Round(Bounds.Height * k)} {state}";
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "oasis-settings-place.txt"), line + Environment.NewLine);
            Ui.Log("library: settings place " + line);
        }
        catch (Exception e) { Ui.Log("library: settings place: " + e.Message); }
    }
}
