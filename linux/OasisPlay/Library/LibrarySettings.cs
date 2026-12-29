// Settings from the games with no waiting.
// Linux and Windows: Settings are a page of this window. Setup/SettingsView is a layer over the
// games, under the games' own top bar (Settings lit in it, so Games | Settings stay where they are). It is made the first time it is
// asked for and kept, so it shows at once after that. "Games" in the bar, ○ / Esc at a section's top, or "Save and back to games" hide it
// and read the games again (as when the Settings program closed); "Close" there closes the games too. While it shows, the controller is
// Settings' (PadNav) and the games read none. An admin's code is asked first, as for Settings from the desktop.
// Windows: Settings' jobs run the PowerShell scripts hidden (Setup/WinJobs.cs); the PowerShell Settings program (Install.ps1 -Settings)
// is not started from here any more. OASIS_INAPP_SETTINGS=0 only keeps Settings from opening here (a way to tell a problem apart).
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow : Setup.ISettingsHost
{
    /// Settings in this window (Linux and Windows); OASIS_INAPP_SETTINGS=0: off, the Settings tile does nothing
    static bool InAppSettings => Environment.GetEnvironmentVariable("OASIS_INAPP_SETTINGS") != "0";
    Setup.SettingsView? sView; ThemeVariantScope? sLayer;
    bool settingsShown, settingsGate, padsToSettings;

    /// Settings shown over the games (made the first time), on a section if one is given; an admin's code first when there is one
    /// (unlocked: just after an update from Settings, the same person)
    void ShowSettings(string? section = null, bool unlocked = false)
    {
        if (settingsShown || settingsGate) return;
        if (Setup.SaveJob.FullRunning) { Notify(Lang.Tr("لسا نجهّز اللي غيّرته. الإعدادات تفتح لك أول ما يخلص", "Still setting up what you changed. Settings open again once it is done"), ms: 6000); return; }
        if (!InAppSettings) { Ui.Log("library: settings off (OASIS_INAPP_SETTINGS=0)"); return; }
        var admins = unlocked ? new() : SettingsAdmins();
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
        if (sView == null) MakeSettings(); else sView.FpsAgain();
        sSeen = true;
        if (section == "systems" && foundSystems is { } fs) sView!.AddSystems(fs); else if (section != null) sView!.GoTo(section);
        foundSystems = null;
        sLayer!.Margin = new Thickness(0, v.SettingsBarPx, 0, 0); sLayer.IsVisible = true;
        Setup.SettingsView.KeysLast = v.KeyMode;   // (the keyboard or the mouse used last on the games: its keys in Settings' bar too)
        v.SettingsOn = true; v.MenuOpen = false; v.Focusable = false; settingsShown = true;   // (not focusable: the controller's highlight never lands on the games' picture)
        PadsTo(true); FocusManager?.ClearFocus(); v.Area = LibraryView.Zone.Row; settingsTop = false; Setup.PadNav.Away = false; v.InvalidateVisual();
        Setup.PadNav.SizeOut = w => w == this && settingsShown && OpenSize();
        Setup.PadNav.UpOut = w => w == this && settingsShown && SettingsTopIn();
        sView!.RaiseOpened();
        Ui.Log($"library: settings shown in the games window ({(made ? "made now" : "kept from before")}, {sw.ElapsedMilliseconds} ms)");
    }
    void MakeSettings()
    {
        Setup.SettingsView.InGames = true; Setup.SettingsView.GamesUnit = () => v.SettingsBarPx / Ds.TopBarH; Setup.SettingsView.RescanGames = Rescan; Setup.SettingsView.OpenFriends = () => { if (Starting || running != null) return; HideSettings(false); ShowFriends(); }; Setup.SettingsView.GamesList = () => v.Systems;
        Setup.Shrink.Playing = () => running != null || Starting; Task.Run(Setup.Shrink.Leftovers);   // (games made smaller go on behind the games: ShrinkPage.cs)
        Setup.Shrink.Renamed = (was, now) => Dispatcher.UIThread.Invoke(() => { if (running != null || Starting) return false; v.Renamed(was, now); return true; });
        Setup.Repair.ListsChanged = () => Dispatcher.UIThread.Post(() => { foreach (var l in v.Systems) foreach (var g in l.Games) foreach (var f in new[] { g.Cover, g.Shot, g.Title }) Images.Forget(f); reloadWanted = true; TryReload(); });   // (Check and fix's «دوّر وحمّل»: new games and pictures, read once Settings close)
        Setup.SaveJob.Say = (text, bad) => Notify(text, bad, ms: bad ? 0 : 6000); Setup.SaveJob.Ended = () => { Setup.Repair.ListsChanged?.Invoke(); NewCovers(1); };   // (a save goes on behind the games)
        Setup.SettingsView.LookChanged = () =>
        {
            // (the view: shown when Settings close; the size: at once, Settings with it)
            var k = SavedLook(); if (k != v.Look) { v.Look = k; pendingLook = true; }
            v.SetCover(SavedCoverSize());   // (the grid's covers' size: shown as it is when Settings close)
            if (SavedSort() is var so && so != v.SortBy) { v.SortBy = so; v.ListChanged(); }   // (the order picked in Settings)
            Ds.TenFoot = Ds.TenFootNow(v.Handheld); if (sLayer != null) sLayer.Margin = new Thickness(0, v.SettingsBarPx, 0, 0); sView?.InvalidateMeasure(); v.InvalidateVisual();
        };   // (Settings at the games' own size)
        Ui.Day = v.Th.Id.EndsWith("-light"); Setup.SettingsView.Recolor();   // (Settings in the games' own look, dark or light)
        sView = new Setup.SettingsView(this);
        sLayer = new ThemeVariantScope { RequestedThemeVariant = Ui.Day ? ThemeVariant.Light : ThemeVariant.Dark, Child = sView, IsVisible = false };
        layers.Children.Insert(1, sLayer);   // (over the games, under the starting card)
        if (!barFollows) { barFollows = true; v.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty && sLayer != null) sLayer.Margin = new Thickness(0, v.SettingsBarPx, 0, 0); }; }
    }
    bool barFollows, pendingLook;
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
            if ((DateTime.Now - from).TotalSeconds < 4 || Starting || running != null || Setup.SaveJob.FullRunning || settingsGate || animating || (DateTime.Now - lastPress).TotalSeconds < 2) return;
            warmTimer?.Stop(); warmTimer = null;
            var sw = Stopwatch.StartNew(); MakeSettings(); Ui.Log($"library: settings made ahead, hidden ({sw.ElapsedMilliseconds} ms)");
            DispatcherTimer.RunOnce(() => Mem.Tidy(true), TimeSpan.FromSeconds(3));   // (the start's work is over: what it left goes back)
        };
        warmTimer.Start();
    }
    /// Settings hidden: the games again, read again (Settings may have changed them); forGood: "Close" in Settings, the games close too
    void HideSettings(bool forGood)
    {
        if (!settingsShown) return;
        settingsShown = false; settingsTop = false; Setup.PadNav.Away = false; v.Area = LibraryView.Zone.Row; Setup.PadNav.Clear(); PadsTo(false);
        if (foundLater is { } fl) { foundLater = null; SayNewSystems(fl); }
        sLayer!.IsVisible = false; v.SettingsOn = false; v.Focusable = true;
        Ui.Log("library: settings hidden" + (forGood ? " with Close: the games close too" : ""));
        if (forGood) { Close(); return; }
        if (sView!.Finished) { DropSettings(); InAppWarm(); }   // (saved: the next one is made again, with what is on the PC now)
        Reload(); if (pendingLook) { pendingLook = false; SetLook(v.Look, false); } v.Focus(); SetHelp(); v.InvalidateVisual();
    }
    bool sSeen;   // (they were opened: a job of theirs may still be going, covers coming down for one, so a game does not take them away)
    void DropSettings() { sSeen = false; sView?.Drop(); if (sLayer != null) layers.Children.Remove(sLayer); sView = null; sLayer = null; }
    /// the controller to Settings (PadNav) or back to the games (this window's Tick): one reader at a time
    void PadsTo(bool settings)
    {
        padsToSettings = settings; Setup.PadNav.Paused = !settings;
        if (settings && !NoPads && Pads.Ok) Setup.PadNav.StartShared(this);
        if (!settings) { heldBtn = -1; if (!NoPads) Pads.Poll(); }   // (the press that closed Settings is not the games' first one)
    }
    /// a key while Settings show: theirs (Tab, the arrows, Enter, typing); Esc goes back as ○ does, F11 the window as on the games
    // ---------- up from Settings' top: the window's bar (the logo's card, Games, the player, the window's buttons); it had no way
    // there with the controller or the arrows (only the mouse). Left / right along it, ✕ / Enter presses, down / ○ / Esc back to Settings
    bool settingsTop;
    bool SettingsTopIn()
    {
        var l = Along(LibraryView.Zone.Top); if (l.Count == 0) return false;
        settingsTop = true; PadsTo(false); v.Area = LibraryView.Zone.Top; v.AreaCode = l.Contains(LibraryView.TopGames) ? LibraryView.TopGames : l[Lang.En ? 0 : ^1];
        v.InvalidateVisual(); return true;
    }
    void SettingsTopOut() { settingsTop = false; v.Area = LibraryView.Zone.Row; PadsTo(true); Setup.PadNav.Return(this); v.InvalidateVisual(); }
    void SettingsTopPress(int b)
    {
        if (b is Pads.Left or Pads.Right) { Step(LibraryView.Zone.Top, b == Pads.Right ? 1 : -1, LibraryView.TopGames); v.InvalidateVisual(); }
        else if (b is Pads.Down or Pads.East) SettingsTopOut();
        else if (b == Pads.South) { int code = v.AreaCode; if (code is not (LibraryView.TopGames or LibraryView.TopBrand)) SettingsTopOut(); TopAction(code); }
    }
    void SettingsKey(KeyEventArgs e)
    {
        Setup.SettingsView.KeysLast = true;   // (the keyboard used: its keys in Settings' bar)
        if (settingsTop && e.KeyModifiers == KeyModifiers.None && e.Key is Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter or Key.Escape)
        { e.Handled = true; SettingsTopPress(e.Key switch { Key.Up => Pads.Up, Key.Down => Pads.Down, Key.Left => Pads.Left, Key.Right => Pads.Right, Key.Enter => Pads.South, _ => Pads.East }); return; }
        if (sView?.SearchKey(e) == true) return;   // (Ctrl+F or /: Settings' own search, SettingsSearch.cs)
        if (e.Key == Key.Escape && updCard.IsVisible) { e.Handled = true; HideUpdates(); return; }   // (the updates' card first)
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None) { e.Handled = true; Setup.PadNav.Feed(this, "b"); return; }
        // the arrows and Enter as the controller's (PadNav: left / right as seen on the screen, the one sand ring, a section tile or a choice
        // pressed). Settings open with nothing focused (Reveal clears it), so the arrows did nothing and Tab gave no ring (seen in the VM, 4K)
        // (not while writing in a box: the arrows and Enter are the box's there)
        if (e.KeyModifiers == KeyModifiers.None && e.Key is Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter && FocusManager?.GetFocusedElement() is not TextBox)
        { e.Handled = true; Setup.PadNav.Feed(this, e.Key switch { Key.Up => "up", Key.Down => "down", Key.Left => "left", Key.Right => "right", _ => "a" }); return; }
        // Q / E (Page Up / Page Down): the section before / after, as L1 / R1 (not while writing in a box)
        if (e.KeyModifiers == KeyModifiers.None && e.Key is Key.Q or Key.E or Key.PageUp or Key.PageDown && FocusManager?.GetFocusedElement() is not TextBox && sView != null)
        { e.Handled = true; if (!Setup.PadNav.Section(this, e.Key is Key.E or Key.PageDown ? 1 : -1)) sView.ShellStep(e.Key is Key.E or Key.PageDown ? 1 : -1); return; }
        if (e.Key == Key.F11 && running == null) { e.Handled = true; ToggleWindow(); }
    }
    /// a test press (--press) while Settings show: as the controller's there
    void SettingsTestPress(char k)
    {
        if (k == 'Z') { ((Setup.ISettingsHost)this).Rebuild(sView?.SectionKey ?? ""); return; }   // (Z: made again in place, as a language or look change does; nothing written)
        var p = k switch { 'U' => "up", 'D' => "down", 'L' => "left", 'R' => "right", 'A' => "a", 'B' => "b", 'X' => "x", 'Y' => "y", 'M' => "start", 'S' => "select", '[' => "l1", ']' => "r1", '{' => "l2", '}' => "r2", _ => "" };
        if (SizePanel.On is { } sz) { sz.Press(p); return; }
        if (settingsTop && p is "up" or "down" or "left" or "right" or "a" or "b") { SettingsTopPress(p switch { "up" => Pads.Up, "down" => Pads.Down, "left" => Pads.Left, "right" => Pads.Right, "a" => Pads.South, _ => Pads.East }); return; }
        if (p != "") Setup.PadNav.Feed(this, p);
    }
    // the view's host (Setup/SetupHostWindow.cs ISettingsHost)
    Window Setup.ISettingsHost.Window => this;
    void Setup.ISettingsHost.Size(double width, double height, double minWidth, double minHeight) { }   // (it fills the place under the bar)
    void Setup.ISettingsHost.CloseView(bool forGood) => HideSettings(forGood);
    /// the language or the look changed in Settings: a new view in place, on the same section (no new program, no code again)
    void Setup.ISettingsHost.Rebuild(string section)
    {
        bool shown = settingsShown, closed = sView == null; settingsShown = false;
        if (!quickAgain) lookNow = null;   // (Settings > Look picked one: its file from now on, not the quick button's)
        DropSettings(); Lang.Reread(); v.Th = Library.Theme.Load(ThemeId());
        if (shown) Reveal(section != "" ? section : null);
        else if (closed) { Reload(); v.InvalidateVisual(); }   // (Settings closed by their save just before: the games in the new language and look)
        Ui.Log("library: settings made again in place (language or look)");
    }

    /// Settings, from the systems' tile, the top bar or the menu: always a page of this window ("Close" there closes the games too,
    /// "Back to games" reads them again)
    void OpenSettings() => ShowSettings();

    /// started again right after "Install it now" in Settings (Update-OasisPlay.ps1 -FromLibrary on Windows, SettingsHub.InstallNow on
    /// Linux): the same person who was in Settings, so no code again. The mark is used once, and only when the games open with --settings
    static bool TakeUnlock()
    {
        if (Setup.SettingsView.TakeUnlock()) return true;   // (Linux: the update's own mark)
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            var f = new FileInfo(Path.Combine(Path.GetTempPath(), "oasis-settings-unlocked.txt")); if (!f.Exists) return false;
            var ok = (DateTime.Now - f.LastWriteTime).TotalMinutes < 3; f.Delete();   // (minutes: Start-Games.ps1 gets ready in between)
            return ok;
        }
        catch { return false; }
    }
}
