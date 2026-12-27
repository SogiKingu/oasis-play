// The two quick switches: rows of the logo's card in the top bar (LibraryTopCard.cs), Ctrl+T / Ctrl+L and the ☰ menu's rows: dark ⇄ light and
// Arabic ⇄ English at once, in place (no new program, Settings made again on the same section). Kept in the same files Settings > Look
// keeps them in (Theme.LookFile, Tools/language.txt), so Settings shows the same choice. A test picture (--offscreen / --shot) never
// writes the look's file (it is this PC's own, outside the test's folder); the language goes to the test's own root.
using Avalonia;
using Avalonia.Input;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    /// the look switched here (a theme's id), over --theme and the file until the window closes
    string? lookNow; bool quickAgain;
    string? ThemeId() => lookNow ?? (Arg("--theme") is { Length: > 0 } t ? t : null);
    static bool TestRun => Offscreen || App.Args.Contains("--shot");

    /// Settings show with choices not saved: asked first (SettingsView.KeepFirst)
    async void AfterSettings(Action go) { if (!settingsShown || sView == null || await sView.KeepFirst()) go(); }
    /// dark ⇄ light: the same theme in its other look
    void SwitchLook() => AfterSettings(SwitchLookNow);
    void SwitchLookNow()
    {
        bool toDay = !v.Th.Id.EndsWith("-light");
        var baseId = v.Th.Id.EndsWith("-light") ? v.Th.Id[..^6] : v.Th.Id;
        var want = toDay ? baseId + "-light" : baseId;
        if (!Library.Theme.All().Any(t => t.Id == want)) want = toDay ? Library.Theme.Default + "-light" : Library.Theme.Default;
        if (!TestRun)
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(Library.Theme.LookFile)!); File.WriteAllText(Library.Theme.LookFile, toDay ? "day" : "night"); } catch (Exception e) { Ui.Log("library: look: " + e.Message); }
            Setup.SettingsView.IconsFollowLook();   // (Windows: the desktop's icon follows the look when it is on "auto", as Settings does)
        }
        lookNow = want; v.Th = Library.Theme.Load(want);
        Ui.Day = toDay; Setup.SettingsView.Recolor();
        AgainInPlace();
        Ui.Log($"library: look switched to {(toDay ? "light" : "dark")} (quick button)");
    }

    /// Arabic ⇄ English: the words, the side the screen reads from, the games' descriptions; Settings with them
    void SwitchLanguage() => AfterSettings(SwitchLanguageNow);
    void SwitchLanguageNow()
    {
        var code = Lang.En ? "ar" : "en";
        Lang.Save(Paths.Root, code); Lang.Live(code);
        Reload();
        AgainInPlace();
        Ui.Log($"library: language switched to {code} (quick button)");
    }

    /// the videos' sound off / on: the button on the video, Ctrl+M, Select + □ (the panel of sizes is open while Select is held: SizePanel.cs), the ☰ menu
    void SwitchSound()
    {
        if (!Videos.Any(v.Systems)) return;
        Videos.SaveSound(!Videos.Sound); if (v.MenuOpen) FillMenu();
        string on = Lang.Tr("رجع صوت الفيديوهات", "The videos' sound is on"), off = Lang.Tr("انكتم صوت الفيديوهات", "The videos' sound is off"), now = Videos.Sound ? on : off;
        if (v.StartNote == on || v.StartNote == off) { v.StartNote = now; noteUntil = DateTime.Now.AddMilliseconds(2000); } else Notify(now, ms: 2000);
        Ui.Log("library: videos' sound " + (Videos.Sound ? "on" : "off")); v.InvalidateVisual();
    }

    /// Settings (shown or made ahead) made again in the new look or language, on the section they were on; the bars' words again
    void AgainInPlace()
    {
        if (sView != null) { quickAgain = true; try { ((Setup.ISettingsHost)this).Rebuild(sView.SectionKey ?? ""); } finally { quickAgain = false; } }
        if (v.MenuOpen) FillMenu();
        SetHelp(); v.InvalidateVisual();
    }

    /// «تكبير وتصغير» over whatever is shown (▣, F3, the menu's row): every press shows at once, kept when the panel closes (SizePanel.cs)
    bool OpenSize()
    {
        if (SizePanel.On != null || ScreenKeys.On != null || running != null || v.Busy != null || Starting || card.Asking || GameHeld || WhoOpen || JoinOpen || CoverOpen || v.Pick != null || TopCardOpen) return false;
        if (v.TopCard != null) HideTopCard();
        if (v.MenuOpen) CloseMenu();
        int top = Ds.TopPercent(ClientSize.Width, ClientSize.Height, v.Handheld);
        var fit = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; fit.Tick += (_, _) => { fit.Stop(); sView?.Resized(); };
        int opened = Ds.NowPercent(top), was = (int)Math.Round(Ds.Scale * 100);   // (closed with nothing changed: the player's own size stays, also one bigger than this window has room for)
        SizePanel.Open(this, opened, top, v.Th.Id.EndsWith("-light"), (p, keep) =>
        {
            if (keep && p == opened) Ds.TryScale(was); else if (keep && !TestRun) Ds.SaveScale(p); else Ds.TryScale(p);
            if (sLayer != null) sLayer.Margin = new Thickness(0, v.SettingsBarPx, 0, 0);
            v.GamePos = v.GameTarget(); gameV = 0; v.InvalidateVisual();   // (other sizes, other columns: the chosen game in its place at once)
            if (settingsShown || keep) { fit.Stop(); if (keep) sView?.Resized(); else fit.Start(); }   // (Settings: a moment after the last press, the whole page is laid out again)
        }, settingsShown || v.InPage || v.Systems.Count == 0 ? null : b =>
        {
            if (b == Pads.R3) NextLook(); else if (b is Pads.L1 or Pads.R1 && v.InGames) NextSystem(b == Pads.R1 == Lang.En ? 1 : -1); else return false;
            v.InvalidateVisual(); return true;
        }, () => { SetHelp(); if (!settingsShown) v.Focus(); v.InvalidateVisual(); }, Videos.Any(v.Systems) ? SwitchSound : null);
        return SizePanel.On != null;
    }

    /// Ctrl+T / Ctrl+L / Ctrl+M (the videos' sound), on the games and in Settings (not while a game runs or the window is busy)
    bool QuickKey(KeyEventArgs e)
    {
        if (e.Key == Key.F3 && e.KeyModifiers == KeyModifiers.None) { if (!OpenSize()) return false; e.Handled = true; KeysUsed(true); return true; }
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.Key is not (Key.T or Key.L or Key.M) || running != null || v.Busy != null) return false;
        e.Handled = true; KeysUsed(true);
        if (e.Key == Key.T) SwitchLook(); else if (e.Key == Key.L) SwitchLanguage(); else SwitchSound();
        return true;
    }
}
