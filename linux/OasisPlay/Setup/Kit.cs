// The redesign's page parts (the "Desert" mockups L-n1-*): a page is boxes on the window's paper, each with its title and a short line,
// choices as cards (the one picked framed in the accent), small round buttons, and button pictures drawn in the text colour.
// A page made of these is shown as it is in Settings' big window (no card round it: SettingsShell.CardOf).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;

namespace OasisPlay.Setup;

public partial class SettingsView
{
    internal static IBrush ShText3 => P("#ABA49A", "#625B53");   // (WCAG AA on the glass cards: 4.5:1 or more in both looks)
    internal static IBrush ShTeal => P("#2CC4B3", "#11998A");

    /// a page of the new look: shown without a card round it (its boxes are the cards)
    internal static StackPanel KitPage() { var p = new StackPanel { Margin = new Thickness(0) }; p.Classes.Add("kit"); return p; }

    /// a box: the white (or dark) card of the mockups, with its title and a short line under it
    internal static StackPanel KBox(Panel page, string? title = null, string? sub = null, Thickness? pad = null)
    {
        var sp = new StackPanel();
        var bx = new Border { Background = ShPanel, BorderBrush = ShLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(Ds.RBox), Padding = pad ?? new Thickness(Ds.BoxPadX, Ds.BoxPadY), Margin = new Thickness(0, 0, 0, Ds.BoxGap), Child = sp }; bx.Classes.Add("kbox"); page.Children.Add(bx);
        if (title != null) sp.Children.Add(new TextBlock { Text = title, FontSize = Ds.BoxTitle, FontWeight = Ds.Strong, Foreground = ShText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, Ds.S1) });
        if (sub != null) sp.Children.Add(KSmall(sub));
        return sp;
    }
    internal static TextBlock KSmall(string s, double size = Ds.Small) => new() { Text = s, FontSize = size, Foreground = ShText2, TextWrapping = TextWrapping.Wrap, LineHeight = size * Ds.LineK };

    /// every word of a page on the shared type ramp (Design.cs): a page built the old way had 13, 14 and 16 beside the boxes' 20 and 24,
    /// so its explanations read tiny. A wrapped line (an explanation) is never under Small; a short one never under Caption; the rest
    /// goes to the nearest size of the ramp. The same sizes again change nothing (a page shown twice stays as it is).
    internal static void KitSizes(Control page)
    {
        page.SetValue(TextElement.FontSizeProperty, Ds.Body);   // (what sets no size of its own: choices, lists, boxes to write in)
        foreach (var t in page.GetLogicalDescendants().OfType<TextBlock>().ToList())
        {
            double s = t.FontSize, to = s < 15.5 ? Ds.Caption : s < 17.5 ? Ds.Small : s < 18.5 ? Ds.Body : s < 19.5 ? Ds.Button : s < 21.5 ? Ds.Label : s < 23.5 ? Ds.Tab : s < 29 ? Ds.BoxTitle : s < 41 ? Ds.PageTitle : s;
            if (t.TextWrapping == TextWrapping.Wrap && to < Ds.Small) to = Ds.Small;
            if (Math.Abs(to - s) > 0.01) { t.FontSize = to; if (t.LineHeight > 0 && !double.IsNaN(t.LineHeight)) t.LineHeight = to * Ds.LineK; }
        }
        foreach (var b in page.GetLogicalDescendants().OfType<Button>().ToList()) { if (b.FontSize < Ds.Button) b.FontSize = Ds.Button; if (b.MinHeight < Ds.ChipH && !b.Classes.Contains("link")) b.MinHeight = Ds.ChipH; }
    }

    /// something the mouse and the controller press: a border that takes the highlight (PadNav presses its Tag)
    internal static void KPress(Border b, Action a)
    {
        b.Focusable = true; b.Tag = a; b.Cursor = new Cursor(StandardCursorType.Hand);
        b.PointerPressed += (_, e) => { if (e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) { try { a(); } catch (Exception x) { Ui.Log("kit: " + x.Message); } } };
    }

    /// a small round button with an icon (the mockups' "جرّبها", "اضبط الأزرار")
    internal static Border KChip(int icon, string text, Action a, bool main = false)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        var ink = main ? Ds.AccInk : ShText; sp.Children.Add(Ico(icon, Ds.IconM, ink)); sp.Children.Add(new TextBlock { Text = text, FontSize = Ds.Button, FontWeight = Ds.Medium, Foreground = ink, VerticalAlignment = VerticalAlignment.Center });
        var b = new Border { Height = Ds.ChipH, CornerRadius = new CornerRadius(Ds.ChipH / 2), Background = main ? Ds.AccGrad : ShGlassPill, BorderBrush = main ? Brushes.Transparent : ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(18, 0), Child = sp, VerticalAlignment = VerticalAlignment.Center };
        AddShine(b);   // (the pills' shine: KitMotion.cs)
        KPress(b, a); return b;
    }
    /// a chip's words (to change them later)
    internal static TextBlock ChipText(Border chip) => (TextBlock)((StackPanel)((Panel)chip.Child!).Children[0]).Children[1];

    /// a button's picture (Kenney's white prompts) drawn in the text colour: ink on the light look, white on the dark one
    static Control KKey(string set, string name, double h)
    {
        var was = Prompts.Set; Prompts.Set = set; var bmp = Prompts.Get(name); Prompts.Set = was;
        if (bmp == null) return new TextBlock { Text = name.ToUpperInvariant(), FontSize = h * 0.45, FontWeight = FontWeight.SemiBold, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center };
        return Ds.TintedImage(bmp, ShText, h, h);   // (a copy in the text colour: an opacity mask drew nothing on some graphics cards)
    }
    /// buttons joined by "+", left to right as on the controller
    static StackPanel KKeys(string set, string[] names, double h)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < names.Length; i++)
        {
            if (i > 0) row.Children.Add(new TextBlock { Text = "+", FontSize = Ds.Caption, Foreground = ShText3, VerticalAlignment = VerticalAlignment.Center });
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
        sp.Children.Add(new TextBlock { Text = title, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText, TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(KSmall(sub));
        if (badge != null) sp.Children.Add(new TextBlock { Text = badge, FontSize = Ds.Caption, Foreground = ShAccW, Margin = new Thickness(0, 6, 0, 0) });
        var card = new Border { CornerRadius = new CornerRadius(Ds.RCard + 4), BorderThickness = new Thickness(2), Padding = new Thickness(18, 16), Child = sp };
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

    /// a choice as a line with a round mark (the mockups' quality levels): its name, a badge, a short line; a soft frame when picked
    static Border KOption(Panel host, string title, string sub, RadioButton state, string? badge = null)
    {
        var dot = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = ShAcc, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var ring = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(3), Margin = new Thickness(0, 2, 14, 0), VerticalAlignment = VerticalAlignment.Top, Child = dot };
        var tx = new StackPanel();
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; tx.Children.Add(head);
        head.Children.Add(new TextBlock { Text = title, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center });
        if (badge != null) head.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = P("#262CC4B3", "#1F11998A"), Padding = new Thickness(10, 2), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = badge, FontSize = Ds.Caption, FontWeight = FontWeight.Medium, Foreground = ShTeal } });
        tx.Children.Add(KSmall(sub));
        var dp = new DockPanel(); DockPanel.SetDock(ring, Dock.Left); dp.Children.Add(ring); dp.Children.Add(tx);
        var card = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(16, 14), Margin = new Thickness(0, 8, 14, 0), Child = dp };
        void Paint() { bool on = state.IsChecked == true; card.Background = on ? ShAccSoft : Brushes.Transparent; card.BorderBrush = on ? P("#55FFB062", "#55D2711A") : Brushes.Transparent; ring.BorderBrush = on ? ShAcc : ShText3; dot.IsVisible = on; }
        state.IsCheckedChanged += (_, _) => Paint(); Paint();
        KPress(card, () => state.IsChecked = true);
        host.Children.Add(card); return card;
    }

    /// a switch (the mockups' on / off): the state stays in a CheckBox kept off the page
    internal static Border KSwitch(CheckBox state)
    {
        var knob = new Border { Width = Ds.SwitchH - 8, Height = Ds.SwitchH - 8, CornerRadius = new CornerRadius((Ds.SwitchH - 8) / 2), VerticalAlignment = VerticalAlignment.Center };
        var sw = new Border { Width = Ds.SwitchW, Height = Ds.SwitchH, CornerRadius = new CornerRadius(Ds.SwitchH / 2), Padding = new Thickness(4), Child = knob, VerticalAlignment = VerticalAlignment.Center };
        void Paint() { bool on = state.IsChecked == true; sw.Background = on ? ShAcc : ShGlass; knob.Background = on ? ShAccT : P("#5A6070", "#4A505C"); knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left; }   // (on: the end side, mirrored in Arabic: the left, as the mockups draw it)
        state.IsCheckedChanged += (_, _) => Paint(); Paint();
        KPress(sw, () => state.IsChecked = state.IsChecked != true);
        return sw;
    }
    /// a box with one switch: its name and a short line, the switch at the end; gives back the panel under the line (for a note)
    internal static StackPanel KSwitchBox(Panel page, string title, string sub, CheckBox state)
    {
        var b = KBox(page, pad: new Thickness(Ds.BoxPadX, Ds.BoxPadY - 4));
        var dp = new DockPanel(); b.Children.Add(dp);
        var sw = KSwitch(state); DockPanel.SetDock(sw, Dock.Right); sw.Margin = new Thickness(20, 0, 0, 0); dp.Children.Add(sw);
        var tx = new StackPanel(); dp.Children.Add(tx);
        tx.Children.Add(new TextBlock { Text = title, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText, TextWrapping = TextWrapping.Wrap });
        tx.Children.Add(KSmall(sub));
        return tx;
    }

    /// a small tile of facts (the mockups' processor / graphics card / memory / screen): a label with its icon, the value under it
    static Border KTile(int icon, string label, string value)
    {
        var sp = new StackPanel();
        var lb = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 }; sp.Children.Add(lb);
        lb.Children.Add(FaIcon(icon, 13, ShText3)); lb.Children.Add(new TextBlock { Text = label, FontSize = Ds.Caption, Foreground = ShText3 });
        sp.Children.Add(new TextBlock { Text = value, FontSize = Ds.Label, FontWeight = FontWeight.Medium, Foreground = ShText, Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
        return new Border { Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 12), Margin = new Thickness(0, 12, 12, 0), Child = sp };
    }

    /// a choice with its picture (the mockups' picture looks): the picture, its name and a line, a round mark at the end
    static Border KPicChoice(Panel host, string? pic, string title, string sub, RadioButton state, Control? art = null)
    {
        var sp = new StackPanel();
        var im = new Border { Height = 150, CornerRadius = new CornerRadius(12), ClipToBounds = true, Background = ShGlass, Margin = new Thickness(0, 0, 0, 10) };
        if (pic != null && HasPic(pic + ".webp")) im.Child = new Image { Source = Pic(pic + ".webp"), Stretch = Stretch.UniformToFill };
        if (art != null) im.Child = art; if (art is Image or Viewbox) im.Height = 210;   // (a picture from a game: as much of it as fits)
        if (im.Child != null) sp.Children.Add(im);   // (no picture for it: its words only)
        var dot = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = ShAcc, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var ring = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(3), VerticalAlignment = VerticalAlignment.Center, Child = dot };
        var row = new DockPanel(); DockPanel.SetDock(ring, Dock.Right); row.Children.Add(ring);
        var tx = new StackPanel(); row.Children.Add(tx);
        tx.Children.Add(new TextBlock { Text = title, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText });
        tx.Children.Add(KSmall(sub));
        sp.Children.Add(row);
        var card = new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(2), Padding = new Thickness(10), Margin = new Thickness(6, 0), Child = sp };
        void Paint() { bool on = state.IsChecked == true; card.BorderBrush = on ? ShAcc : ShLine; card.Background = on ? ShAccSoft : ShGlass; ring.BorderBrush = on ? ShAcc : ShText3; dot.IsVisible = on; }
        state.IsCheckedChanged += (_, _) => Paint(); Paint();
        KPress(card, () => state.IsChecked = true);
        host.Children.Add(card); return card;
    }

    /// a line of small choices (the mockups' aspect ratio): its label, then round pills; the one picked in teal
    internal static Action<string> KPills(Panel host, string label, (string key, string text)[] items, string now, Action<string> pick)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) }; host.Children.Add(row);
        row.Children.Add(new TextBlock { Text = label, FontSize = Ds.Body, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, Ds.S4, 0) });
        var pills = new List<(string key, Border b, TextBlock t)>();
        void Paint(string on) { foreach (var (k, b, t) in pills) { bool sel = k == on; b.Background = sel ? Ds.AccGrad : ShGlass; b.BorderBrush = sel ? Brushes.Transparent : ShLine; t.Foreground = sel ? Ds.AccInk : ShText; t.FontWeight = sel ? FontWeight.SemiBold : FontWeight.Normal; } }   // (the chosen one in the sand gradient: Design.cs)
        foreach (var (k, text) in items)
        {
            var t = new TextBlock { Text = text, FontSize = Ds.Button, VerticalAlignment = VerticalAlignment.Center };
            var b = new Border { Height = Ds.ChipH, CornerRadius = new CornerRadius(Ds.ChipH / 2), BorderThickness = new Thickness(1), Padding = new Thickness(18, 0), Margin = new Thickness(0, 4, 10, 4), Child = t };
            KPress(b, () => { pick(k); Paint(k); }); pills.Add((k, b, t)); row.Children.Add(b);
        }
        Paint(now); return Paint;   // (to show another one picked from outside)
    }
}
