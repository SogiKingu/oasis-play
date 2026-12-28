// «مين يلعب؟» in the games window: the player's pill in the top bar (and the ☰ menu's «بدّل اللاعب») opens a desk-size card over the
// games, not a placeholder and not a full-screen window of its own. A round circle per player in their colour with their first letter,
// the name and one line under it (admin, a child's time today, own saves, the one playing now); the chosen one in the sand ring. A player
// with a code: the code's 4 presses right in the card (✕ ○ □ △ and the D-pad, or the keys 1-8 as Settings writes them). Picked: kept in
// players.json (Players.Save), their favourites and last played put in the lists (Players.SwapLists), the games read again, the pill
// shows the new name. Accounts off (one player, or no own saves and no child): the card says who plays and how to turn players on
// (Settings > Players). The mouse, the keyboard (arrows, Enter, Esc, 1-8) and the controller (through Press: no second reading of the
// pads) all work on it. Tests: --who opens it at the start (a picture).
// WhoLook: this card's look (colours, words, circles, the sand ring, the pills) for every card of its kind: the controllers' «مين يلعب؟»
// before a game (LibraryJoin.cs, in this window) and every question before a game in a window of its own (Pickers.cs).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Library;

/// the who's-playing card's look, one place for every card of its kind (night or day)
public sealed class WhoLook
{
    public readonly bool Day, Rtl = !Lang.En;
    public readonly IBrush Text, Text2, Line, Glass, Warn, CardBg, Sand, SandFill, SandText;   // (SandText: words in the accent, dark enough by day)
    public readonly Color SandColor;
    public static readonly string[] Colors = { "#FFB062", "#FF6B93", "#2F7A6E", "#8A93AA", "#6E8BFF", "#C98BFF" };
    public WhoLook(bool day, Color? sand = null)
    {
        Day = day;
        IBrush P(string night, string light) => new SolidColorBrush(Color.Parse(day ? light : night));
        Text = P("#F4F1EC", "#1A1D25"); Text2 = P("#B9B2A8", "#4A443D"); Line = P("#1AFFFFFF", "#1A000000"); Glass = P("#0DFFFFFF", "#0D000000");
        Warn = P("#FF8A5C", "#B4471B"); CardBg = P("#F51A1D25", "#FAFFFFFF");
        SandColor = sand ?? Ds.RingColor(day); Sand = new SolidColorBrush(SandColor);
        SandText = day ? new SolidColorBrush(Ds.AccTextDay) : Sand;
        SandFill = new SolidColorBrush(Color.FromArgb(day ? (byte)0x1F : (byte)0x26, SandColor.R, SandColor.G, SandColor.B));
    }
    public TextBlock Tx(string s, double size, IBrush fg, FontWeight w = default, bool center = false) => new()
    { Text = s, FontSize = size, Foreground = fg, FontWeight = w == default ? Ds.Regular : w, TextWrapping = TextWrapping.Wrap, TextAlignment = center ? TextAlignment.Center : TextAlignment.Start, HorizontalAlignment = center ? HorizontalAlignment.Center : HorizontalAlignment.Stretch };
    /// the title and the line under it
    public void Head(Panel sp, string title, string sub, bool subWarn = false)
    {
        sp.Children.Add(Tx(title, Ds.PageTitle * 0.8, Text, Ds.Strong, true));
        if (sub != "") sp.Children.Add(Tx(sub, Ds.Small, subWarn ? Warn : Text2, Ds.Medium, true));
    }
    /// a button pill: main in the sand gradient, the rest glass (a click does act)
    public Border Pill(string word, bool main, Action act)
    {
        var b = new Border { Height = Ds.PillH, MinWidth = 120, CornerRadius = new CornerRadius(Ds.PillH / 2), Padding = new Thickness(22, 0), Background = main ? Ds.AccGrad : Glass, BorderBrush = main ? null : Line, BorderThickness = new Thickness(main ? 0 : 1), Cursor = new Cursor(StandardCursorType.Hand), Tag = main ? "main" : null,
            Child = new TextBlock { Text = word, FontSize = Ds.Button, FontWeight = main ? Ds.Strong : Ds.Medium, Foreground = main ? Ds.AccInk : Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        b.PointerPressed += (_, e) => { e.Handled = true; act(); };
        return b;
    }
    public void PaintPill(Border b, bool on)
    {
        bool main = b.Tag is "main";
        b.BorderBrush = on ? (main ? Text : Sand) : main ? null : Line;
        b.BorderThickness = new Thickness(on ? 2 : main ? 0 : 1);
    }
    public StackPanel Pills(params Border[] pills)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Ds.S3, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, Ds.S3, 0, 0) };
        foreach (var p in pills) sp.Children.Add(p);
        return sp;
    }
    /// a player's circle (72 design px) in a ring that shows when chosen; mark: a letter or a number (or null: the tick)
    public Border Circle(string? mark, IBrush fill, bool faded = false, IBrush? border = null, IBrush? markInk = null)
    {
        Control face = mark != null
            ? new TextBlock { Text = mark, FontSize = 30, FontWeight = Ds.Strong, Foreground = markInk ?? new SolidColorBrush(Color.Parse("#15171D")), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight }
            : new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M2,9 L7,14 L16,3"), Stroke = new SolidColorBrush(Color.Parse("#15171D")), StrokeThickness = 4, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, Stretch = Stretch.Uniform, Width = 28, Height = 22, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
        var circle = new Border { Width = 72, Height = 72, CornerRadius = new CornerRadius(36), Background = fill, BorderBrush = border, BorderThickness = new Thickness(border != null ? 2 : 0), Opacity = faded ? 0.55 : 1, Child = face, HorizontalAlignment = HorizontalAlignment.Center };
        return new Border { CornerRadius = new CornerRadius(44), Padding = new Thickness(4), BorderThickness = new Thickness(3), BorderBrush = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Center, Child = circle };
    }
    /// a player's cell: the circle, its name and one line under it (Tag: the ring, PaintCell)
    public Border Cell(Border ringed, string name, string tag, bool faded = false, bool locked = false, IBrush? tagInk = null)
    {
        var cs = new StackPanel { Spacing = 4, Width = 132 };
        cs.Children.Add(ringed);
        if (locked) { var lk = Setup.SettingsView.Ico(0xf023, Ds.IconS, Text2); lk.HorizontalAlignment = HorizontalAlignment.Center; cs.Children.Add(lk); }   // (the players page's lock; the emoji was yellow on Windows)
        cs.Children.Add(Tx(name, Ds.Label, faded ? Text2 : Text, Ds.Medium, true));
        if (tag != "") cs.Children.Add(Tx(tag, Ds.Caption, tagInk ?? (faded ? Warn : Text2), Ds.Medium, true));
        return new Border { Padding = new Thickness(6, 8), CornerRadius = new CornerRadius(Ds.RCard), Background = Brushes.Transparent, Child = cs, Cursor = new Cursor(StandardCursorType.Hand), Tag = ringed };
    }
    public void PaintCell(Border cell, bool on)
    {
        if (cell.Tag is Border ring) { ring.BorderBrush = on ? Sand : Brushes.Transparent; ring.BoxShadow = on ? new BoxShadows(new BoxShadow { Blur = 22, Spread = 2, Color = Color.FromArgb(0x55, SandColor.R, SandColor.G, SandColor.B) }) : default; }
        cell.Background = on ? new SolidColorBrush(Color.Parse(Day ? "#0D000000" : "#0DFFFFFF")) : Brushes.Transparent;
    }
    /// the cells in a row (as seen: the first at the start side)
    public WrapPanel Row() => new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, Ds.S4, 0, Ds.S2) };
    /// the buttons' pictures and words in one line (✕ ○ □ △ ☰ ▣ drawn as the controller's own)
    /// keys: the keyboard's own line when it is not the marks' keys one for one (Ds.KeysOf); shown while the keyboard was used last (Ds.KeyMode)
    public Control Keys(string text, string? keys = null) { var k = Ds.Keys(text, Text, Text2, Rtl, 1, keys); k.HorizontalAlignment = HorizontalAlignment.Center; k.Margin = new Thickness(0, Ds.S3, 0, 0); return k; }
    /// the card itself
    public Border Card(Control content, double width = 640) => new()
    {
        Width = width, CornerRadius = new CornerRadius(Ds.RBox), Background = CardBg, BorderBrush = Line, BorderThickness = new Thickness(1), Padding = new Thickness(Ds.S6, Ds.S5),
        BoxShadow = BoxShadows.Parse("0 24 70 0 #80000000"), Child = content, FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
    };
    /// what is behind the card, dimmed
    public Border Scrim() => new() { Background = new SolidColorBrush(Color.Parse(Day ? "#66000000" : "#8C000000")) };
}

public sealed partial class LibraryWindow
{
    readonly Grid whoLayer = new() { IsVisible = false };
    readonly List<(Border cell, Player p)> whoCells = new();
    readonly List<(Border b, Action act)> whoButtons = new();
    int whoSel;                    // the player the arrows are on (whoCells), or a button (whoCells.Count + i)
    Player? whoCodeFor; readonly List<string> whoCode = new(); bool whoWrong; string? whoSaid;
    bool WhoOpen => whoLayer.IsVisible;
    WhoLook WhoLookNow() => new(v.Th.Id.EndsWith("-light"), v.Th.Selected);
    /// a card of this kind on a layer of this window: the dimmed games behind it (a click there: away), the card at the games' own unit
    void WhoPut(Grid layer, Border card, WhoLook L, Action away)
    {
        double k = v.SettingsBarPx / Ds.TopBarH;   // (the games screen's own unit: medium leaning small on a desk, bigger on a TV)
        var scrim = L.Scrim(); scrim.PointerPressed += (_, e) => { e.Handled = true; away(); };
        layer.Children.Clear(); layer.Children.Add(scrim);
        layer.Children.Add(new LayoutTransformControl { LayoutTransform = new ScaleTransform(k, k), Child = card, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
    }

    void WhoInit()
    {
        layers.Children.Add(whoLayer); JoinInit();   // (the controllers' «مين يلعب؟» before a game: LibraryJoin.cs)
        FriendsInit();   // (the friends' list and invites: LibraryFriends.cs)
        CoverInit();   // («الغلاف غلط؟» on a game's page: LibraryCover.cs)
        if (App.Args.Contains("--who")) Opened += (_, _) => DispatcherTimer.RunOnce(ShowWho, TimeSpan.FromMilliseconds(300));
    }

    void ShowWho()
    {
        HideTopCard(); if (updCard.IsVisible) HideUpdates();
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
        var L = WhoLookNow();
        whoCells.Clear(); whoButtons.Clear();
        var (own, cur, list) = Players.Load(); bool on = Players.AccountsOn(); var now = DateTime.Now;
        var here = list.Where(p => p.where != "online").ToList(); string playing = Players.Guest != null ? "" : on ? cur : "main";
        if (!on) here = here.Where(p => p.id == "main").ToList();   // (accounts off: everyone plays as the first player; only that one)

        var sp = new StackPanel { Spacing = Ds.S3 };
        L.Head(sp, Lang.Tr("مين يلعب؟", "Who's playing?"), whoCodeFor != null ? Lang.Tr($"رمز {whoCodeFor.name}", $"{whoCodeFor.name}'s code")
            : on ? Lang.Tr("كل لاعب له ملفات حفظه ومفضلته، ويكمل من مكانه.", "Every player has their own saves and favourites, and goes on where they left off.")
            : Lang.Tr("الحين فيه لاعب واحد. تبي كل واحد يلعب بملفات حفظه؟ ضيف اللاعبين من الإعدادات.", "There is one player now. Want everyone to play with their own saves? Add players in Settings."));

        if (whoCodeFor != null)
        {
            // the code: 4 dots, what to press, the keys' numbers (as Settings writes the code)
            var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, Ds.S4, 0, Ds.S2), FlowDirection = FlowDirection.LeftToRight };
            for (int i = 0; i < 4; i++) dots.Children.Add(new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = i < whoCode.Count ? L.Text : null, BorderBrush = L.Text2, BorderThickness = new Thickness(i < whoCode.Count ? 0 : 1.5) });
            sp.Children.Add(dots);
            sp.Children.Add(L.Tx(whoWrong ? Lang.Tr("الرمز غلط. جرّب مرة ثانية", "Wrong code. Try again") : Lang.Tr("اضغط أزرار رمزك", "Press your code's buttons"), Ds.Label, whoWrong ? L.Warn : L.Text, Ds.Medium, true));
            var keys = L.Tx("✕ 1    ○ 2    □ 3    △ 4    ⇧ 5    ⇩ 6    ◀ 7    ▶ 8", Ds.Small, L.Text2, Ds.Medium, true); keys.FlowDirection = FlowDirection.LeftToRight; sp.Children.Add(keys);
        }
        else
        {
            var row = L.Row();
            for (int i = 0; i < here.Count; i++)
            {
                var p = here[i]; IBrush fill; try { fill = new SolidColorBrush(Color.Parse(p.color != "" ? p.color : WhoLook.Colors[i % WhoLook.Colors.Length])); } catch { fill = new SolidColorBrush(Color.Parse(WhoLook.Colors[i % WhoLook.Colors.Length])); }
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
                var cell = L.Cell(L.Circle(p.name.Trim().Length > 0 ? p.name.Trim()[..1].ToUpperInvariant() : "?", fill, faded), p.name, tag, faded, p.code != "");
                int idx = i; cell.PointerPressed += (_, e) => { e.Handled = true; whoSel = idx; WhoPick(); };
                MouseMoved.Over(cell, () => { whoSel = idx; PaintWho(); }, PaintWho);
                row.Children.Add(cell); whoCells.Add((cell, p));
            }
            // a visitor on their own friends account: the one who plays until they leave (LibraryFriends.cs)
            if (Players.Guest is { } gn)
            {
                var gc = L.Cell(L.Circle(gn[..1].ToUpperInvariant(), new SolidColorBrush(Color.Parse("#8A93AA"))), gn, Lang.Tr("ضيف، يلعب الحين", "Guest, playing now"));
                int gi = whoCells.Count; gc.PointerPressed += (_, e) => { e.Handled = true; HideWho(); }; MouseMoved.Over(gc, () => { whoSel = gi; PaintWho(); }, PaintWho);
                row.Children.Add(gc); whoCells.Add((gc, Players.Current()));
            }
            sp.Children.Add(row);
            if (whoSaid != null) sp.Children.Add(L.Tx(whoSaid, Ds.Small, L.Warn, Ds.Medium, true));
        }

        // the buttons: the players' settings (not on a child's account), close
        Border Button(string word, bool main, Action act) { var b = L.Pill(word, main, act); whoButtons.Add((b, act)); return b; }
        var btns = L.Pills();
        if (whoCodeFor != null) btns.Children.Add(Button(Lang.Tr("رجوع", "Back"), false, () => { whoCodeFor = null; whoCode.Clear(); whoWrong = false; BuildWho(); }));
        else
        {
            if (!LibData.KidsOnly) btns.Children.Add(Button(on ? Lang.Tr("إعدادات اللاعبين", "Players settings") : Lang.Tr("ضيف لاعبين", "Add players"), !on, () => { HideWho(); ShowSettings("players"); }));
            if (Players.Guest != null) btns.Children.Add(Button(Lang.Tr("طلّع الضيف", "Sign the guest out"), false, () => { HideWho(); GuestOut(); }));
            else if (Players.FriendsOn && !LibData.KidsOnly) btns.Children.Add(Button(Lang.Tr("دخول ضيف", "Guest sign-in"), false, () => { HideWho(); ShowFriends("signin", true); }));
            btns.Children.Add(Button(Lang.Tr("اقفل", "Close"), false, HideWho));
        }
        sp.Children.Add(btns);

        WhoPut(whoLayer, L.Card(sp), L, HideWho);   // (a click outside puts it away)
        int count = whoCells.Count + whoButtons.Count; whoSel = Math.Clamp(whoSel, 0, Math.Max(0, count - 1));
        if (whoCodeFor != null) whoSel = whoCells.Count;   // (the code: the arrows are the code's, Back is the one button)
        PaintWho();
    }

    /// the sand ring on the player or the button the arrows are on
    void PaintWho()
    {
        var L = WhoLookNow();
        for (int i = 0; i < whoCells.Count; i++) L.PaintCell(whoCells[i].cell, MouseMoved.Lit(whoCells[i].cell, i == whoSel));
        for (int i = 0; i < whoButtons.Count; i++) L.PaintPill(whoButtons[i].b, MouseMoved.Lit(whoButtons[i].b, whoCells.Count + i == whoSel));
    }

    /// the player the arrows are on: theirs now (with their code first when they have one)
    void WhoPick()
    {
        if (whoSel >= whoCells.Count) { if (whoSel - whoCells.Count < whoButtons.Count) whoButtons[whoSel - whoCells.Count].act(); return; }
        var p = whoCells[whoSel].p; var (_, cur, _) = Players.Load();
        if (p.id.StartsWith("g-")) { HideWho(); return; }
        if (Players.Guest != null && (p.code == "" || p.id == "main" && !Players.AccountsOn())) { GuestOut(); if (p.id == (Players.AccountsOn() ? cur : "main")) { HideWho(); return; } }   // (one of the home again: the visitor leaves)
        if (Players.Guest == null && p.id == (Players.AccountsOn() ? cur : "main")) { HideWho(); return; }   // (the one playing now: nothing to change)
        if (Players.Kind(p) == "child" && !Players.Allowance(p, DateTime.Now).ok) { whoSaid = Lang.Tr($"{p.name} ما يقدر يلعب الحين", $"{p.name} can't play now"); BuildWho(); return; }
        if (p.code != "") { whoCodeFor = p; whoCode.Clear(); whoWrong = false; BuildWho(); return; }
        WhoKeep(p);
    }
    void WhoKeep(Player p)
    {
        try
        {
            if (Players.Guest != null) GuestOut();
            var (own, _, list) = Players.Load(); Players.Save(own, p.id, list);
            try { Players.SwapLists(Players.ListsWanted()); } catch (Exception e) { Ui.Log("library: lists: " + e.Message); }
            Ui.Log("library: player now " + p.id);
        }
        catch (Exception e) { Ui.Log("library: player: " + e.Message); }
        HideWho(); Reload();
        try { v.PlayerName = Players.Current().name ?? ""; } catch { }
        FriendsSync();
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
        else if (b == Pads.Down && whoSel < nc && nb > 0) whoSel = nc;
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
