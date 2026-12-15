// Settings inside the games window (SettingsView.InGames): its small windows (an emulator's "games and their files", their questions,
// "Cover and info", "Check the game copy", Settings' own messages) must not look like another program. No Windows title bar or frame:
// the games' own card, Settings' colours, the title inside it, "Close" where the window has no button of its own, Esc / ○ closes it.
// Outside the games window (the setup, Settings on their own) nothing changes.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;

namespace OasisPlay.Setup;

public static class InAppDialog
{
    /// d made a card of the games window (call it once its Content is set, before it shows); closeChip: a "Close" at the title's end
    /// (for a window with no button of its own); cover: as large as the games window, less a margin (the big "games and their files")
    public static void Card(Window d, string? title, bool closeChip = false, bool cover = false)
    {
        if (!SettingsView.InGames || d.Content is not Control inner) return;
        d.SystemDecorations = SystemDecorations.None; d.ShowInTaskbar = false; d.CanResize = false;
        d.TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent }; d.Background = Brushes.Transparent;
        d.Content = null;
        // a list's chosen line in Settings' sand, not the theme's blue
        foreach (var s in new[] { "Selected", "SelectedPointerOver", "SelectedPressed" }) { d.Resources["ListBoxItemBackground" + s] = SettingsView.ShAccSoft; d.Resources["ListBoxItemForeground" + s] = SettingsView.ShText; }
        // (the theme's own accent, what the list's chosen line and the ticks are drawn with: Settings' sand too)
        var sand = ((ISolidColorBrush)SettingsView.ShAcc).Color;
        foreach (var k in new[] { "SystemAccentColor", "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3", "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3" }) d.Resources[k] = sand;
        d.Resources["SystemControlHighlightListAccentLowBrush"] = d.Resources["SystemControlHighlightListAccentMediumBrush"] = d.Resources["SystemControlHighlightListAccentHighBrush"] = SettingsView.ShAccSoft;
        var dock = new DockPanel();
        if (title != null || closeChip)
        {
            var head = new DockPanel { Margin = new Thickness(22, 16, 16, 0) }; DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
            if (closeChip)
            {
                var x = SettingsView.KChip(0xf00d, Lang.Tr("اقفل", "Close"), () => d.Close()); x.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(x, Dock.Right); head.Children.Add(x);
            }
            head.Children.Add(new TextBlock { Text = title ?? "", FontSize = 20, FontWeight = FontWeight.Medium, Foreground = SettingsView.ShText, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        }
        dock.Children.Add(inner);
        // (Settings' card: the same radius, line and colours; it comes in as Settings' pages do)
        d.Content = new Border { Background = SettingsView.ShPanel, BorderBrush = SettingsView.ShLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(20), ClipToBounds = true, Child = dock };
        // its buttons as Settings' pills (round, the shine on the mouse or the highlight); ticks, switches and links stay as they are.
        // Looked for again while it shows: a page in it makes new buttons (a game picked in "games and their files")
        void Pills() { foreach (var b in inner.GetLogicalDescendants().OfType<Button>().ToList()) if (b is not Avalonia.Controls.Primitives.ToggleButton && !b.Classes.Contains("link") && !SettingsView.IsPill(b)) SettingsView.Pill(b); }
        var pt = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; pt.Tick += (_, _) => Pills();
        d.Opened += (_, _) => { Pills(); pt.Start(); SettingsView.PageIn(dock); };
        d.Closed += (_, _) => pt.Stop();
        // Esc closes it, as ○ does (PadNav: its cancel button, else the window)
        d.KeyDown += (_, e) => { if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None) { e.Handled = true; d.Close(); } };
        if (cover && d.Owner == null)
            d.Opened += (_, _) =>
            {
                if (d.Owner is not Window o) return;
                d.Width = Math.Max(700, o.ClientSize.Width - 120); d.Height = Math.Max(500, o.ClientSize.Height - 120);
                d.Position = new PixelPoint(o.Position.X + (int)((o.ClientSize.Width - d.Width) / 2 * o.RenderScaling), o.Position.Y + (int)((o.ClientSize.Height - d.Height) / 2 * o.RenderScaling));
            };
    }
}
