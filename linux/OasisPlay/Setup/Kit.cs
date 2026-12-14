// The redesign's page parts (the "Desert" mockups L-n1-*): a page is boxes on the window's paper, each with its title and a short line,
// choices as cards (the one picked framed in the accent), small round buttons, and button pictures drawn in the text colour.
// A page made of these is shown as it is in Settings' big window (no card round it: SettingsShell.CardOf).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace OasisPlay.Setup;

public partial class SetupWindow
{
    static IBrush ShText3 => P("#7A8090", "#7A8090");
    static IBrush ShTeal => P("#2CC4B3", "#11998A");

    /// a page of the new look: shown without a card round it (its boxes are the cards)
    static StackPanel KitPage() { var p = new StackPanel { Margin = new Thickness(0) }; p.Classes.Add("kit"); return p; }

    /// a box: the white (or dark) card of the mockups, with its title and a short line under it
    static StackPanel KBox(Panel page, string? title = null, string? sub = null, Thickness? pad = null)
    {
        var sp = new StackPanel();
        page.Children.Add(new Border { Background = ShPanel, BorderBrush = ShLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(20), Padding = pad ?? new Thickness(26, 20), Margin = new Thickness(0, 0, 0, 14), Child = sp });
        if (title != null) sp.Children.Add(new TextBlock { Text = title, FontSize = 23, FontWeight = FontWeight.SemiBold, Foreground = ShText, Margin = new Thickness(0, 0, 0, 4) });
        if (sub != null) sp.Children.Add(KSmall(sub));
        return sp;
    }
    static TextBlock KSmall(string s, double size = 16) => new() { Text = s, FontSize = size, Foreground = ShText2, TextWrapping = TextWrapping.Wrap, LineHeight = size * 1.55 };

    /// something the mouse and the controller press: a border that takes the highlight (PadNav presses its Tag)
    static void KPress(Border b, Action a)
    {
        b.Focusable = true; b.Tag = a; b.Cursor = new Cursor(StandardCursorType.Hand);
        b.PointerPressed += (_, e) => { if (e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) { try { a(); } catch (Exception x) { Ui.Log("kit: " + x.Message); } } };
    }

    /// a small round button with an icon (the mockups' "جرّبها", "اضبط الأزرار")
    static Border KChip(int icon, string text, Action a)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(FaIcon(icon, 15, ShText)); sp.Children.Add(new TextBlock { Text = text, FontSize = 17, FontWeight = FontWeight.SemiBold, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center });
        var b = new Border { Height = 42, CornerRadius = new CornerRadius(21), Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(18, 0), Child = sp, VerticalAlignment = VerticalAlignment.Center };
        KPress(b, a); return b;
    }

    /// a button's picture (Kenney's white prompts) drawn in the text colour: ink on the light look, white on the dark one
    static Control KKey(string set, string name, double h)
    {
        var was = Prompts.Set; Prompts.Set = set; var bmp = Prompts.Get(name); Prompts.Set = was;
        if (bmp == null) return new TextBlock { Text = name.ToUpperInvariant(), FontSize = h * 0.45, FontWeight = FontWeight.Bold, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center };
        return new Border { Width = h, Height = h, Background = ShText, OpacityMask = new ImageBrush(bmp) { Stretch = Stretch.Uniform }, VerticalAlignment = VerticalAlignment.Center };
    }
    /// buttons joined by "+", left to right as on the controller
    static StackPanel KKeys(string set, string[] names, double h)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < names.Length; i++)
        {
            if (i > 0) row.Children.Add(new TextBlock { Text = "+", FontSize = 16, Foreground = ShText3, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(KKey(set, names[i], h));
        }
        return row;
    }

    /// a choice as a card: its pictures on top, its name and a line; framed in the accent when it is the one picked.
    /// The choice itself stays in a RadioButton (what the page saves reads it): the card shows and sets it.
    static Border KChoice(Panel host, Control? top, string title, string sub, RadioButton state, string? badge = null, bool enabled = true)
    {
        var sp = new StackPanel();
        if (top != null) { top.HorizontalAlignment = HorizontalAlignment.Left; top.Margin = new Thickness(0, 0, 0, 10); sp.Children.Add(top); }
        sp.Children.Add(new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeight.SemiBold, Foreground = ShText });
        sp.Children.Add(KSmall(sub, 15));
        if (badge != null) sp.Children.Add(new TextBlock { Text = badge, FontSize = 14, Foreground = ShAcc, Margin = new Thickness(0, 6, 0, 0) });
        var card = new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(2), Padding = new Thickness(18, 16), Child = sp };
        void Paint() { bool on = state.IsChecked == true; card.BorderBrush = on ? ShAcc : ShLine; card.Background = on ? ShAccSoft : ShGlass; }
        state.IsCheckedChanged += (_, _) => Paint(); Paint();
        if (enabled) KPress(card, () => state.IsChecked = true); else card.Opacity = 0.45;
        host.Children.Add(card); return card;
    }

    /// radio buttons kept off the page (the cards show them): only one of a group on
    static void KGroup(params RadioButton[] rs)
    {
        foreach (var r in rs) r.IsCheckedChanged += (_, _) => { if (r.IsChecked == true) foreach (var o in rs) if (o != r) o.IsChecked = false; };
    }
}
