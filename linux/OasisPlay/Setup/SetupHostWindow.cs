// The setup and Settings are one view (SettingsView, the partial files SetupWindow.cs, SettingsHub.cs, SettingsShell.cs, Kit.cs and
// SetupShell.cs). It lives in a host: a window of its own (this one: the first install, "oasis-play settings" from the desktop) or the
// games window (LibraryWindow: Settings as a page beside the games, LibrarySettings.cs). The view asks its host for what only a window does.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;

namespace OasisPlay.Setup;

public interface ISettingsHost
{
    /// the window the view is in: dialogs' owner, pickers, the position kept for a language switch
    Window Window { get; }
    /// the size the view would like (a window of its own only), and its least size
    void Size(double width, double height, double minWidth, double minHeight);
    /// the view's Close: its window closes, or the games come back (forGood: "Close" from the games: the games close too)
    void CloseView(bool forGood);
    /// the language or the look changed: a new view in place of this one, on that section (the games window; a window of its own opens again)
    void Rebuild(string section);
}

/// the window of the setup and of Settings from the desktop: the view as its whole content
public sealed class SetupHostWindow : Window, ISettingsHost
{
    public SettingsView View { get; private set; }

    public SetupHostWindow()
    {
        Title = App.Args.FirstOrDefault() == "settings" ? "Oasis Play - Settings" : "Oasis Play - Setup";
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft; FontFamily = Ui.Font; FontSize = 16; Background = Brushes.Black;
        try { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://oasis-play/Setup/oasis-play.png"))); } catch { }
        if (Ui.Day) RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;   // (the light look: the boxes' words and the lists in ink)
        Displays.Aim(this);   // (more than one screen: Displays.cs)
        View = new SettingsView(this); Content = View;
        // --offscreen: outside the screen, never in front (pictures on a PC in use, as the games window's); no frame, so FitScreen leaves it there
        if (App.Args.Contains("--offscreen")) { WindowStartupLocation = WindowStartupLocation.Manual; Position = new PixelPoint(-20000, -20000); ShowActivated = false; ShowInTaskbar = false; SystemDecorations = SystemDecorations.None; }
        // --size WxH (pictures): the window that big, whatever the page asks
        var sz = System.Text.RegularExpressions.Regex.Match(App.Args.SkipWhile(a => a != "--size").Skip(1).FirstOrDefault() ?? "", @"^(\d+)x(\d+)$");
        if (sz.Success) { fixedW = int.Parse(sz.Groups[1].Value); fixedH = int.Parse(sz.Groups[2].Value); Width = fixedW; Height = fixedH; }
        Opened += (_, _) =>
        {
            if (SettingsView.TakeStart() is { } p) Position = p;   // (the other language's window was there)
            if (SettingsView.FromGames && !App.Args.Contains("--offscreen")) WindowState = WindowState.FullScreen;
            // the first install on a handheld's own screen: the whole screen, like the games (SetupShell.cs draws it ten-foot)
            else if (App.Args.FirstOrDefault() == "setup" && !App.Args.Contains("--offscreen") && Handheld.Find() != null && !Handheld.ExternalScreen()) WindowState = WindowState.FullScreen;   // from the games screen (a TV, a handheld, Steam's Game Mode): the whole screen, like the games
            View.RaiseOpened();
        };
    }

    public Window Window => this;
    double fixedW, fixedH;
    public void Size(double width, double height, double minWidth, double minHeight)
    {
        if (fixedW > 0) { Width = fixedW; Height = fixedH; MinWidth = Math.Min(minWidth, fixedW); MinHeight = Math.Min(minHeight, fixedH); return; }
        Width = width; Height = height; MinWidth = minWidth; MinHeight = minHeight;
        var on = App.Args.Contains("--offscreen") ? null : Displays.Target(this); var scr = on?.Work;   // (a picture: the size asked, whatever this screen is)
        if (scr is { } wa) { Width = Math.Min(Width, wa.Width / on!.Scale * 0.94); Height = Math.Min(Height, wa.Height / on.Scale * 0.92); }
    }
    public void CloseView(bool forGood) => Close();
    /// the look changed (SettingsView.ReLook): a new view in place, at once (it opened again as a new program before: a 3 s blink)
    public void Rebuild(string section)
    {
        RequestedThemeVariant = Ui.Day ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Default;
        View.Drop();
        SettingsView.Rebuilding = true;
        try { View = new SettingsView(this); } finally { SettingsView.Rebuilding = false; }
        Content = View; View.RaiseOpened(); View.TakeCarry();
        if (section != "") View.GoTo(section);
        Ui.Log("setup: made again in place (look)");
    }
}
