// «مين يلعب؟» in the games window: the player's pill in the top bar (and the ☰ menu's «بدّل اللاعب») opens a desk-size card over the
// games, not a placeholder and not a full-screen window of its own. A round circle per player in their colour with their first letter,
// the name and one line under it (admin, a child's time today, own saves, the one playing now); the chosen one in the sand ring. A player
// with a code: the code's 4 presses right in the card (✕ ○ □ △ and the D-pad, or the keys 1-8 as Settings writes them). Picked: kept in
// players.json (Players.Save), their favourites and last played put in the lists (Players.SwapLists), the games read again, the pill
// shows the new name. Accounts off (one player, or no own saves and no child): the card says who plays and how to turn players on
// (Settings > Players). The mouse, the keyboard (arrows, Enter, Esc, 1-8) and the controller (through Press: no second reading of the
// pads) all work on it. Tests: --who opens it at the start (a picture).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    readonly Grid whoLayer = new() { IsVisible = false };
    readonly List<(Border cell, Player p)> whoCells = new();
    readonly List<(Border b, Action act)> whoButtons = new();
    int whoSel;                    // the player the arrows are on (whoCells), or a button (whoCells.Count + i)
    Player? whoCodeFor; readonly List<string> whoCode = new(); bool whoWrong; string? whoSaid;
    bool WhoOpen => whoLayer.IsVisible;

    void WhoInit()
    {
        layers.Children.Add(whoLayer);
        if (App.Args.Contains("--who")) Opened += (_, _) => DispatcherTimer.RunOnce(ShowWho, TimeSpan.FromMilliseconds(300));
    }

    void ShowWho()
    {
        if (updCard.IsVisible) HideUpdates();
        whoCodeFor = null; whoCode.Clear(); whoWrong = false; whoSaid = null;
        var (_, cur, list) = Players.Load(); var here = list.Where(p => p.where != "online").ToList();
        whoSel = Math.Max(0, here.FindIndex(p => p.id == (Players.AccountsOn() ? cur : "main")));
        BuildWho(); whoLayer.IsVisible = true; v.InvalidateVisual();
        if (whoLayer.Children.Count > 1) Drop(whoLayer.Children[1] as Control ?? whoLayer);
        Ui.Log("library: who's playing card");
    }
    void HideWho() { whoLayer.IsVisible = false; whoCodeFor = null; v.TipQuiet = LibraryView.TopPlayers; v.InvalidateVisual(); if (!settingsShown) v.Focus(); }

    void BuildWho()
    {
        bool day = v.Th.Id.EndsWith("-light"), rtl = !Lang.En;
        IBrush P(string night, string light) => new SolidColorBrush(Color.Parse(day ? light : night));
        IBrush text = P("#F4F1EC", "#1A1D25"), text2 = P("#B9B2A8", "#4A443D"), line = P("#1AFFFFFF", "#1A000000"), glass = P("#0DFFFFFF", "#0D000000"), warn = P("#FF8A5C", "#B4471B");
        TextBlock Tx(string s, double size, IBrush fg, FontWeight w = default, bool center = false) => new()
        { Text = s, FontSize = size, Foreground = fg, FontWeight = w == default ? Ds.Regular : w, TextWrapping = TextWrapping.Wrap, TextAlignment = center ? TextAlignment.Center : TextAlignment.Start, HorizontalAlignment = center ? HorizontalAlignment.Center : HorizontalAlignment.Stretch };
        whoCells.Clear(); whoButtons.Clear();
        var (own, cur, list) = Players.Load(); bool on = Players.AccountsOn(); var now = DateTime.Now;
        var here = list.Where(p => p.where != "online").ToList(); string playing = on ? cur : "main";
        if (!on) here = here.Where(p => p.id == "main").ToList();   // (accounts off: everyone plays as the first player; only that one)

        var sp = new StackPanel { Spacing = Ds.S3 };
        sp.Children.Add(Tx(Lang.Tr("مين يلعب؟", "Who's playing?"), Ds.PageTitle * 0.8, text, Ds.Strong, true));
        sp.Children.Add(Tx(whoCodeFor != null ? Lang.Tr($"رمز {whoCodeFor.name}", $"{whoCodeFor.name}'s code")
            : on ? Lang.Tr("كل لاعب له ملفات حفظه ومفضلته، ويكمل من مكانه.", "Every player has their own saves and favourites, and goes on where they left off.")
            : Lang.Tr("الحين فيه لاعب واحد. تبي كل واحد يلعب بملفات حفظه؟ ضيف اللاعبين من الإعدادات.", "There is one player now. Want everyone to play with their own saves? Add players in Settings."),
            Ds.Small, text2, Ds.Medium, true));

        if (whoCodeFor != null)
        {
            // the code: 4 dots, what to press, the keys' numbers (as Settings writes the code)
            var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, Ds.S4, 0, Ds.S2), FlowDirection = FlowDirection.LeftToRight };
            for (int i = 0; i < 4; i++) dots.Children.Add(new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = i < whoCode.Count ? text : null, BorderBrush = text2, BorderThickness = new Thickness(i < whoCode.Count ? 0 : 1.5) });
            sp.Children.Add(dots);
            sp.Children.Add(Tx(whoWrong ? Lang.Tr("الرمز غلط. جرّب مرة ثانية", "Wrong code. Try again") : Lang.Tr("اضغط أزرار رمزك", "Press your code's buttons"), Ds.Label, whoWrong ? warn : text, Ds.Medium, true));
            var keys = Tx("✕ 1    ○ 2    □ 3    △ 4    ⇧ 5    ⇩ 6    ◀ 7    ▶ 8", Ds.Small, text2, Ds.Medium, true); keys.FlowDirection = FlowDirection.LeftToRight; sp.Children.Add(keys);
        }
        else
        {
            var row = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, Ds.S4, 0, Ds.S2) };
            string[] colors = { "#FFB062", "#FF6B93", "#2F7A6E", "#8A93AA", "#6E8BFF", "#C98BFF" };
            for (int i = 0; i < here.Count; i++)
            {
                var p = here[i]; IBrush fill; try { fill = new SolidColorBrush(Color.Parse(p.color != "" ? p.color : colors[i % colors.Length])); } catch { fill = new SolidColorBrush(Color.Parse(colors[i % colors.Length])); }
                string tag = ""; bool faded = false; var kind = Players.Kind(p);
                if (p.id == playing) tag = Lang.Tr("يلعب الحين", "Playing now");
                else if (kind == "admin") tag = Lang.Tr("مسؤول", "Admin");
                else if (kind == "child")
                {
                    var a = Players.Allowance(p, now);
                    if (!a.ok) { faded = true; tag = a.why == "hours" ? Lang.Tr("مو وقت لعبه الحين", "Not play time now") : Lang.Tr("خلص وقته", "No time left today"); }
                    else if (a.left >= 0) tag = Lang.Tr($"باقي {Players.Minutes(a.left, false)}", $"{Players.Minutes(a.left, true)} left");
                }
                else if (own) tag = Lang.Tr("ملفات حفظه لحاله", "Own saves");
                var letter = new TextBlock { Text = p.name.Trim().Length > 0 ? p.name.Trim()[..1].ToUpperInvariant() : "?", FontSize = 30, FontWeight = Ds.Strong, Foreground = new SolidColorBrush(Color.Parse("#15171D")), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                var circle = new Border { Width = 72, Height = 72, CornerRadius = new CornerRadius(36), Background = fill, Opacity = faded ? 0.55 : 1, Child = letter, HorizontalAlignment = HorizontalAlignment.Center };
                var ringed = new Border { CornerRadius = new CornerRadius(44), Padding = new Thickness(4), BorderThickness = new Thickness(3), HorizontalAlignment = HorizontalAlignment.Center, Child = circle };
                var cs = new StackPanel { Spacing = 4, Width = 132 };
                cs.Children.Add(ringed);
                if (p.code != "") cs.Children.Add(Tx("🔒", Ds.Caption, text2, default, true));
                cs.Children.Add(Tx(p.name, Ds.Label, faded ? text2 : text, Ds.Medium, true));
                if (tag != "") cs.Children.Add(Tx(tag, Ds.Caption, faded ? warn : text2, Ds.Medium, true));
                var cell = new Border { Padding = new Thickness(6, 8), CornerRadius = new CornerRadius(Ds.RCard), Background = Brushes.Transparent, Child = cs, Cursor = new Cursor(StandardCursorType.Hand), Tag = ringed };
                int idx = i; cell.PointerPressed += (_, e) => { e.Handled = true; whoSel = idx; WhoPick(); };
                cell.PointerEntered += (_, _) => { whoSel = idx; PaintWho(); };
                row.Children.Add(cell); whoCells.Add((cell, p));
            }
            sp.Children.Add(row);
            if (whoSaid != null) sp.Children.Add(Tx(whoSaid, Ds.Small, warn, Ds.Medium, true));
        }

        // the buttons: the players' settings (not on a child's account), close
        Border Button(string word, bool main, Action act)
        {
            var b = new Border { Height = Ds.PillH, CornerRadius = new CornerRadius(Ds.PillH / 2), Padding = new Thickness(22, 0), Background = main ? Ds.AccGrad : glass, BorderBrush = main ? null : line, BorderThickness = new Thickness(main ? 0 : 1), Cursor = new Cursor(StandardCursorType.Hand),
                Child = new TextBlock { Text = word, FontSize = Ds.Button, FontWeight = main ? Ds.Strong : Ds.Medium, Foreground = main ? Ds.AccInk : text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            b.PointerPressed += (_, e) => { e.Handled = true; act(); };
            whoButtons.Add((b, act)); return b;
        }
        var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Ds.S3, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, Ds.S3, 0, 0) };
        if (whoCodeFor != null) btns.Children.Add(Button(Lang.Tr("رجوع", "Back"), false, () => { whoCodeFor = null; whoCode.Clear(); whoWrong = false; BuildWho(); }));
        else
        {
            if (!LibData.KidsOnly) btns.Children.Add(Button(on ? Lang.Tr("إعدادات اللاعبين", "Players settings") : Lang.Tr("ضيف لاعبين", "Add players"), !on, () => { HideWho(); ShowSettings("players"); }));
            btns.Children.Add(Button(Lang.Tr("اقفل", "Close"), false, HideWho));
        }
        sp.Children.Add(btns);

        var card = new Border { Width = 640, CornerRadius = new CornerRadius(Ds.RBox), Background = P("#F51A1D25", "#FAFFFFFF"), BorderBrush = line, BorderThickness = new Thickness(1), Padding = new Thickness(Ds.S6, Ds.S5),
            BoxShadow = BoxShadows.Parse("0 24 70 0 #80000000"), Child = sp, FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        double k = v.SettingsBarPx / Ds.TopBarH;   // (the games screen's own unit: medium leaning small on a desk, bigger on a TV)
        var scrim = new Border { Background = new SolidColorBrush(Color.Parse(day ? "#66000000" : "#8C000000")) };
        scrim.PointerPressed += (_, e) => { e.Handled = true; HideWho(); };   // (a click outside puts it away)
        whoLayer.Children.Clear(); whoLayer.Children.Add(scrim);
        whoLayer.Children.Add(new LayoutTransformControl { LayoutTransform = new ScaleTransform(k, k), Child = card, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        int count = whoCells.Count + whoButtons.Count; whoSel = Math.Clamp(whoSel, 0, Math.Max(0, count - 1));
        if (whoCodeFor != null) whoSel = whoCells.Count;   // (the code: the arrows are the code's, Back is the one button)
        PaintWho();
    }

    /// the sand ring on the player or the button the arrows are on
    void PaintWho()
    {
        var sand = new SolidColorBrush(v.Th.Selected); bool day = v.Th.Id.EndsWith("-light");
        for (int i = 0; i < whoCells.Count; i++)
        {
            bool on = i == whoSel; var (cell, _) = whoCells[i];
            if (cell.Tag is Border ring) { ring.BorderBrush = on ? sand : Brushes.Transparent; ring.BoxShadow = on ? BoxShadows.Parse("0 0 22 2 #55FFB062") : default; }
            cell.Background = on ? new SolidColorBrush(Color.Parse(day ? "#0D000000" : "#0DFFFFFF")) : Brushes.Transparent;
        }
        for (int i = 0; i < whoButtons.Count; i++)
        {
            var b = whoButtons[i].b; bool on = whoCells.Count + i == whoSel; bool main = b.Background == Ds.AccGrad;
            b.BorderBrush = on ? (main ? new SolidColorBrush(v.Th.Text) : sand) : main ? null : new SolidColorBrush(Color.Parse(day ? "#1A000000" : "#1AFFFFFF"));
            b.BorderThickness = new Thickness(on ? 2 : main ? 0 : 1);
        }
    }

    /// the player the arrows are on: theirs now (with their code first when they have one)
    void WhoPick()
    {
        if (whoSel >= whoCells.Count) { if (whoSel - whoCells.Count < whoButtons.Count) whoButtons[whoSel - whoCells.Count].act(); return; }
        var p = whoCells[whoSel].p; var (_, cur, _) = Players.Load();
        if (p.id == (Players.AccountsOn() ? cur : "main")) { HideWho(); return; }   // (the one playing now: nothing to change)
        if (Players.Kind(p) == "child" && !Players.Allowance(p, DateTime.Now).ok) { whoSaid = Lang.Tr($"{p.name} ما يقدر يلعب الحين", $"{p.name} can't play now"); BuildWho(); return; }
        if (p.code != "") { whoCodeFor = p; whoCode.Clear(); whoWrong = false; BuildWho(); return; }
        WhoKeep(p);
    }
    void WhoKeep(Player p)
    {
        try
        {
            var (own, _, list) = Players.Load(); Players.Save(own, p.id, list);
            try { Players.SwapLists(Players.ListsWanted()); } catch (Exception e) { Ui.Log("library: lists: " + e.Message); }
            Ui.Log("library: player now " + p.name);
        }
        catch (Exception e) { Ui.Log("library: player: " + e.Message); }
        HideWho(); Reload();
        try { v.PlayerName = Players.Current().name ?? ""; } catch { }
        Notify(Lang.Tr($"يلعب الحين: {p.name}", $"Playing now: {p.name}"), ms: 3500);
        v.InvalidateVisual();
    }
    /// a press of the code (its name as Players.CodeHash takes it)
    void WhoCodePress(string name)
    {
        if (whoCodeFor == null) return;
        whoCode.Add(name); whoWrong = false;
        if (whoCode.Count >= 4)
        {
            var p = whoCodeFor;
            if (Players.CodeHash(p.id, whoCode) == p.code) { whoCodeFor = null; whoCode.Clear(); WhoKeep(p); return; }
            whoCode.Clear(); whoWrong = true;
        }
        BuildWho();
    }

    /// a button while the card is open: the arrows between the players (as seen: in Arabic the next one is on the left) and the buttons,
    /// ✕ picks, ○ back (out of the code, then away)
    bool WhoPress(int b)
    {
        if (!WhoOpen) return false;
        if (whoCodeFor != null)
        {
            var names = new Dictionary<int, string> { [Pads.South] = "cross", [Pads.East] = "circle", [Pads.West] = "square", [Pads.North] = "triangle", [Pads.Up] = "up", [Pads.Down] = "down", [Pads.Left] = "left", [Pads.Right] = "right" };
            if (b is Pads.Start or Pads.Back) { whoCodeFor = null; whoCode.Clear(); whoWrong = false; BuildWho(); return true; }
            if (names.TryGetValue(b, out var n)) WhoCodePress(n);
            return true;
        }
        int nc = whoCells.Count, nb = whoButtons.Count; bool rtl = !Lang.En;
        int side = b == Pads.Right ? (rtl ? -1 : 1) : b == Pads.Left ? (rtl ? 1 : -1) : 0;
        if (b is Pads.East or Pads.Start) { HideWho(); return true; }
        if (b == Pads.South) { WhoPick(); return true; }
        if (side != 0)
        {
            if (whoSel < nc) whoSel = Math.Clamp(whoSel + side, 0, nc - 1);
            else whoSel = nc + Math.Clamp(whoSel - nc + side, 0, nb - 1);
        }
        else if (b == Pads.Down && whoSel < nc && nb > 0) whoSel = nc + (whoButtons.Count > 1 ? 0 : 0);
        else if (b == Pads.Up && whoSel >= nc && nc > 0) whoSel = Math.Max(0, whoCells.FindIndex(c => c.p.id == (Players.AccountsOn() ? Players.Load().current : "main")));
        PaintWho(); return true;
    }
    /// the keyboard while it is open: the arrows, Enter, Esc as the controller's; 1-8 type the code (✕ ○ □ △ ⇧ ⇩ ◀ ▶, as Settings writes it)
    bool WhoKey(KeyEventArgs e)
    {
        if (!WhoOpen) return false;
        e.Handled = true;
        if (whoCodeFor != null && e.Key is >= Key.D1 and <= Key.D8 or >= Key.NumPad1 and <= Key.NumPad8)
        {
            int n = e.Key >= Key.NumPad1 ? e.Key - Key.NumPad1 : e.Key - Key.D1;
            WhoCodePress(new[] { "cross", "circle", "square", "triangle", "up", "down", "left", "right" }[n]); return true;
        }
        if (whoCodeFor != null && e.Key is Key.Escape or Key.Back) { whoCodeFor = null; whoCode.Clear(); whoWrong = false; BuildWho(); return true; }
        int b = e.Key switch { Key.Left => Pads.Left, Key.Right => Pads.Right, Key.Up => Pads.Up, Key.Down => Pads.Down, Key.Enter or Key.Space => Pads.South, Key.Escape or Key.Back => Pads.East, _ => -1 };
        if (b >= 0 && whoCodeFor == null) WhoPress(b);
        return true;
    }
}
