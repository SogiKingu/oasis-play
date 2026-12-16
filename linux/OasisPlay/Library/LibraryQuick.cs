// The top bar's two quick switches (LibraryTop.cs TopTheme / TopLang), Ctrl+T / Ctrl+L and the ☰ menu's rows: dark ⇄ light and
// Arabic ⇄ English at once, in place (no new program, Settings made again on the same section). Kept in the same files Settings > Look
// keeps them in (Theme.LookFile, Tools/language.txt), so Settings shows the same choice. A test picture (--offscreen / --shot) never
// writes the look's file (it is this PC's own, outside the test's folder); the language goes to the test's own root.
using Avalonia.Input;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    /// the look switched here (a theme's id), over --theme and the file until the window closes
    string? lookNow; bool quickAgain;
    string? ThemeId() => lookNow ?? (Arg("--theme") is { Length: > 0 } t ? t : null);
    static bool TestRun => Offscreen || App.Args.Contains("--shot");

    /// dark ⇄ light: the same theme in its other look
    void SwitchLook()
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
    void SwitchLanguage()
    {
        var code = Lang.En ? "ar" : "en";
        Lang.Save(Paths.Root, code); Lang.Live(code);
        Reload();
        AgainInPlace();
        Ui.Log($"library: language switched to {code} (quick button)");
    }

    /// Settings (shown or made ahead) made again in the new look or language, on the section they were on; the bars' words again
    void AgainInPlace()
    {
        if (sView != null) { quickAgain = true; try { ((Setup.ISettingsHost)this).Rebuild(sView.SectionKey ?? ""); } finally { quickAgain = false; } }
        if (v.MenuOpen) FillMenu();
        SetHelp(); v.InvalidateVisual();
    }

    /// Ctrl+T / Ctrl+L, on the games and in Settings (not while a game runs or the window is busy)
    bool QuickKey(KeyEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.Key is not (Key.T or Key.L) || running != null || v.Busy != null) return false;
        e.Handled = true; KeysUsed(true);
        if (e.Key == Key.T) SwitchLook(); else SwitchLanguage();
        return true;
    }
}
