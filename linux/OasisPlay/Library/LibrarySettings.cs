// Settings from the games with no waiting.
// Linux (and Windows with OASIS_INAPP_SETTINGS=1, to try it): Settings are a page of this window. Setup/SettingsView is a layer over the
// games, under the games' own top bar (Settings lit in it, so Games | Settings stay where they are). It is made the first time it is
// asked for and kept, so it shows at once after that. "Games" in the bar, ○ / Esc at a section's top, or "Save and back to games" hide it
// and read the games again (as when the Settings program closed); "Close" there closes the games too. While it shows, the controller is
// Settings' (PadNav) and the games read none. An admin's code is asked first, as for Settings from the desktop.
// Windows: a few seconds after the games open, Settings (Install.ps1 -Settings -FromGames -Warm <pid>) is started hidden and waits, ready.
// Opening Settings then only wakes it (the event below) and it shows at once, over the games' window in the same place and size
// (%TEMP%\oasis-settings-place.txt). When it closes, a new one is started hidden. No warm one (not started yet, or it closed by itself):
// Settings starts as before, reading the same place file.
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow : Setup.ISettingsHost
{
    /// Settings in this window: Linux; on Windows only to try it for now (its Windows work runs the PowerShell jobs: Setup/WinJobs.cs)
    static bool InAppSettings => OperatingSystem.IsLinux() || Environment.GetEnvironmentVariable("OASIS_INAPP_SETTINGS") == "1";
    Setup.SettingsView? sView; ThemeVariantScope? sLayer;
    bool settingsShown, settingsGate, padsToSettings;

    /// Settings shown over the games (made the first time), on a section if one is given; an admin's code first when there is one
    void ShowSettings(string? section = null)
    {
        if (settingsShown || settingsGate) return;
        var admins = SettingsAdmins();
        if (admins.Count > 0)
        {
            settingsGate = true; PadsTo(true);   // (the code pad takes the controller's buttons as its numbers)
            var w = Setup.PlayersPage.AskCode(admins, () => { settingsGate = false; Reveal(section); }, () => { settingsGate = false; PadsTo(false); v.Focus(); });
            _ = w.ShowDialog(this);
            return;
        }
        Reveal(section);
    }
    /// the grown-ups whose code opens Settings (as App.cs asks it for Settings from the desktop); none for pictures and tests
    static List<Player> SettingsAdmins()
    {
        if (Offscreen || App.Args.Contains("--shot")) return new();
        try { return Players.Load().list.Where(p => p.where != "online" && Players.Kind(p) == "admin" && p.code != "").ToList(); } catch { return new(); }
    }
    void Reveal(string? section)
    {
        var sw = Stopwatch.StartNew(); bool made = sView == null;
        if (sView == null) MakeSettings();
        if (section != null) sView!.GoTo(section);
        sLayer!.Margin = new Thickness(0, v.SettingsBarPx, 0, 0); sLayer.IsVisible = true;
        v.SettingsOn = true; v.MenuOpen = false; v.Focusable = false; settingsShown = true;   // (not focusable: the controller's highlight never lands on the games' picture)
        PadsTo(true); FocusManager?.ClearFocus(); v.InvalidateVisual();
        sView!.RaiseOpened();
        Ui.Log($"library: settings shown in the games window ({(made ? "made now" : "kept from before")}, {sw.ElapsedMilliseconds} ms)");
    }
    void MakeSettings()
    {
        Setup.SettingsView.InGames = true;
        Ui.Day = v.Th.Id.EndsWith("-light"); Setup.SettingsView.Recolor();   // (Settings in the games' own look, dark or light)
        sView = new Setup.SettingsView(this);
        sLayer = new ThemeVariantScope { RequestedThemeVariant = Ui.Day ? ThemeVariant.Light : ThemeVariant.Dark, Child = sView, IsVisible = false };
        layers.Children.Insert(1, sLayer);   // (over the games, under the starting card)
        if (!barFollows) { barFollows = true; v.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty && sLayer != null) sLayer.Margin = new Thickness(0, v.SettingsBarPx, 0, 0); }; }
    }
    bool barFollows;
    DispatcherTimer? warmTimer; DateTime lastPress;
    /// Settings made ahead, hidden, a few seconds after the games open (and again after a save): the first press on Settings shows them
    /// at once. Made when nothing was pressed for 2 seconds and nothing moves (making them holds the window for about a second).
    /// Not for pictures and tests (--settings-warm: this too, to try it)
    void InAppWarm()
    {
        if (warmTimer != null || LibData.KidsOnly || (Offscreen || App.Args.Contains("--shot")) && !App.Args.Contains("--settings-warm")) return;
        var from = DateTime.Now; warmTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        warmTimer.Tick += (_, _) =>
        {
            if (sView != null || !IsVisible) { warmTimer?.Stop(); warmTimer = null; return; }
            if ((DateTime.Now - from).TotalSeconds < 4 || Starting || running != null || settingsGate || animating || (DateTime.Now - lastPress).TotalSeconds < 2) return;
            warmTimer?.Stop(); warmTimer = null;
            var sw = Stopwatch.StartNew(); MakeSettings(); Ui.Log($"library: settings made ahead, hidden ({sw.ElapsedMilliseconds} ms)");
        };
        warmTimer.Start();
    }
    /// Settings hidden: the games again, read again (Settings may have changed them); forGood: "Close" in Settings, the games close too
    void HideSettings(bool forGood)
    {
        if (!settingsShown) return;
        settingsShown = false; Setup.PadNav.Clear(); PadsTo(false);
        sLayer!.IsVisible = false; v.SettingsOn = false; v.Focusable = true;
        Ui.Log("library: settings hidden" + (forGood ? " with Close: the games close too" : ""));
        if (forGood) { Close(); return; }
        if (sView!.Finished) { DropSettings(); InAppWarm(); }   // (saved: the next one is made again, with what is on the PC now)
        Reload(); v.Focus(); SetHelp(); v.InvalidateVisual();
    }
    void DropSettings() { sView?.Drop(); if (sLayer != null) layers.Children.Remove(sLayer); sView = null; sLayer = null; }
    /// the controller to Settings (PadNav) or back to the games (this window's Tick): one reader at a time
    void PadsTo(bool settings)
    {
        padsToSettings = settings; Setup.PadNav.Paused = !settings;
        if (settings && !NoPads && Pads.Ok) Setup.PadNav.StartShared();
        if (!settings) { heldBtn = -1; if (!NoPads) Pads.Poll(); }   // (the press that closed Settings is not the games' first one)
    }
    /// a key while Settings show: theirs (Tab, the arrows, Enter, typing); Esc goes back as ○ does, F11 the window as on the games
    void SettingsKey(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None) { e.Handled = true; Setup.PadNav.Feed(this, "b"); return; }
        if (e.Key == Key.F11 && running == null) { e.Handled = true; ToggleWindow(); }
    }
    /// a test press (--press) while Settings show: as the controller's there
    void SettingsTestPress(char k)
    {
        if (k == 'Z') { ((Setup.ISettingsHost)this).Rebuild(sView?.SectionKey ?? ""); return; }   // (Z: made again in place, as a language or look change does; nothing written)
        var p = k switch { 'U' => "up", 'D' => "down", 'L' => "left", 'R' => "right", 'A' => "a", 'B' => "b", 'X' => "x", 'Y' => "y", 'M' => "start", 'S' => "select", '[' => "l1", ']' => "r1", _ => "" };
        if (p != "") Setup.PadNav.Feed(this, p);
    }
    // the view's host (Setup/SetupHostWindow.cs ISettingsHost)
    Window Setup.ISettingsHost.Window => this;
    void Setup.ISettingsHost.Size(double width, double height, double minWidth, double minHeight) { }   // (it fills the place under the bar)
    void Setup.ISettingsHost.CloseView(bool forGood) => HideSettings(forGood);
    /// the language or the look changed in Settings: a new view in place, on the same section (no new program, no code again)
    void Setup.ISettingsHost.Rebuild(string section)
    {
        bool shown = settingsShown; settingsShown = false;
        DropSettings(); Lang.Reread(); v.Th = Library.Theme.Load(Arg("--theme") is { Length: > 0 } t ? t : null);
        if (shown) Reveal(section != "" ? section : null);
        Ui.Log("library: settings made again in place (language or look)");
    }

    EventWaitHandle? settingsWake;   // Local\OasisPlay.Settings.<pid>: the warm Settings waits on it
    Process? settingsWarm;
    bool closing;

    /// pictures, tests and the speed test: no Settings waiting behind them
    static bool WarmWanted => OperatingSystem.IsWindows() && !InAppSettings && !Offscreen && !App.Args.Contains("--shot") && !App.Args.Contains("--bench") && !App.Args.Contains("--size");

    void SettingsInit()
    {
        if (!WarmWanted) return;
        try { settingsWake = new EventWaitHandle(false, EventResetMode.AutoReset, $"Local\\OasisPlay.Settings.{Environment.ProcessId}"); }
        catch (Exception e) { Ui.Log("library: settings event: " + e.Message); return; }
        Closed += (_, _) => SettingsStop();
    }

    /// a warm Settings about 3 s from now (after the window first shows, and after each one closes)
    void SettingsWarmLater() { if (InAppSettings) { InAppWarm(); return; } if (settingsWake != null && !closing) DispatcherTimer.RunOnce(SettingsWarmStart, TimeSpan.FromSeconds(3)); }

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
        if (InAppSettings) { ShowSettings(); return; }   // (a page of this window: above)
        Action after = () => { if (ClosedForGood()) Close(); else Reload(); };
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
