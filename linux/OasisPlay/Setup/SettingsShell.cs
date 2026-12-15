using Avalonia.LogicalTree;
// Settings in the redesign's big window (the "Desert" mockups, 3-settings / L-n1-*): a bar on top (Oasis Play and its version, Games |
// Settings, the player, the update button, the clock), the sections down the start side (Arabic: the right), and the section's page
// beside them: where you are, its title and what it holds, its parts as tabs, and its boxes as cards. The pages themselves are the ones
// SettingsView / SettingsHub build; this file only lays them out. Dark or light: the look picked in the setup (setup-look.txt).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public partial class SettingsView
{
    // the mockups' colours: the night (sand-black, glass, the sand accent) and the day (warm paper, white cards, a deeper orange)
    internal static IBrush P(string night, string day) => new SolidColorBrush(Color.Parse(Ui.Day ? day : night));
    internal static IBrush ShBg => P("#111318", "#F4F1EC");
    internal static IBrush ShPanel => P("#1A1D25", "#FFFFFF");
    internal static IBrush ShGlass => P("#0DFFFFFF", "#0F000000");
    internal static IBrush ShLine => P("#1AFFFFFF", "#1A000000");
    internal static IBrush ShText => P("#F5F7FB", "#1A1D25");
    internal static IBrush ShText2 => P("#98A2B8", "#565C6A");
    internal static IBrush ShAcc => P("#FFB062", "#D2711A");
    internal static IBrush ShAccT => P("#1B1208", "#1B1208");
    internal static IBrush ShAccSoft => P("#1FFFB062", "#14D2711A");

    Grid? shell; StackPanel sideList = null!; TextBlock crumb = null!, bigTitle = null!, bigSub = null!, clock = null!;
    StackPanel tabRow = null!; string curKey = ""; readonly Dictionary<string, Border> sideItems = new();
    StackPanel pLookSec = null!, pUpdates = null!;
    Control[]? tabPages; int tabAt;

    /// the hub's window becomes the big one (called once the hub's pages are built)
    void BuildShell(DockPanel oldDock)
    {
        host.Size(1560, 960, 1180, 720);   // (a window of its own; in the games window it fills the place under the games' top bar)
        Background = ShBg;
        // the same desert as the setup behind every page, dimmer (the dunes only show at the edges: the pages are read here)
        try { Background = new ImageBrush(Pic(Ui.Day ? "background-day.jpg" : "background-desert.jpg")) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Bottom }; } catch { }

        // the two sections the old home page held at its bottom: the look (dark / light, the language) and Oasis Play itself (updates)
        pLookSec = LookSection();
        pUpdates = KitPage(); titles[pUpdates] = Tr("التحديثات", "Updates");
        foreach (var c in pHome.Children.ToList())
        {
            if (c is UniformGrid || pHome.Children.IndexOf(c) < 2) continue;
            Detach(c); if (c != langRowCtl) pUpdates.Children.Add(c);   // (the old language row: the Look section has its own)
        }
        sections.Insert(2, new("look", 0xf53f, Tr("الشكل", "Look"), Tr("فاتح أو داكن، واللغة", "Light or dark, and the language"), () => new Control[] { pLookSec }));
        sections.Add(new("updates", 0xf2f1, Tr("التحديثات", "Updates"), Tr($"نسختك {Ver()}", $"Your version {Ver()}"), () => new Control[] { pUpdates }));

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), ClipToBounds = true };
        // the desert slightly blurred (9, as agreed for Settings), a little past the window so the soft edge never shows
        var pic = new Border { Background = Background, Margin = new Thickness(-30), Effect = new BlurEffect { Radius = 9 } }; Grid.SetRowSpan(pic, 3); root.Children.Add(pic);
        var shade = new Border { Background = P("#A6111318", "#CCF4F1EC") }; Grid.SetRowSpan(shade, 3); root.Children.Add(shade);
        if (!InGames) root.Children.Add(TopBar());   // (in the games window the games' own top bar stays over it: Games | Settings in the same place)
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("380,*") }; Grid.SetRow(body, 1); root.Children.Add(body);
        body.Children.Add(Sidebar());
        var main = MainArea(oldDock); Grid.SetColumn(main, 1); body.Children.Add(main);
        var bottom = BottomBar(); Grid.SetRow(bottom, 2); root.Children.Add(bottom);
        shell = root;
        // the mockups' canvas: every part is drawn for a 1920x1080 window (1600x900 on a handheld's small one, as the games screen), and the
        // whole window is that canvas made smaller or bigger to fit, so a page looks as its mockup at any window size and nothing grows past it
        var zoom = new Viewbox { Stretch = Stretch.Uniform, Child = root }; Content = zoom;
        void Fit()
        {
            double w = Bounds.Width, h = Bounds.Height; if (w < 10 || h < 10) return;
            double cw = w < 1400 ? 1600 : 1920, ch = (w < 1400 ? 900 : 1080) - (InGames ? 84 : 0), s = Math.Min(w / cw, h / ch);   // (under the games' bar: the canvas without its own bar)
            root.Width = w / s; root.Height = h / s;   // (the Viewbox makes it s times its size: the same shape as the window)
        }
        Fit(); PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Fit(); };
        if (InGames) return;   // (the test hooks below read the program's own arguments: not the games window's)
        var sk = App.Args.SkipWhile(x => x != "--section").Skip(1).FirstOrDefault(); var tk = App.Args.SkipWhile(x => x != "--tab").Skip(1).FirstOrDefault();
        if (int.TryParse(App.Args.SkipWhile(x => x != "--scroll").Skip(1).FirstOrDefault(), out var sy)) Opened += (_, _) => Avalonia.Threading.DispatcherTimer.RunOnce(() => sv.Offset = new Vector(0, sy), TimeSpan.FromMilliseconds(1500));   // (a test: a picture further down)
        if (sk != null) Opened += (_, _) => { GoSection(sk); if (int.TryParse(tk, out var tn) && tabPages != null && tn < tabPages.Length) { tabAt = tn; ShowTab(); }
            var ek = App.Args.SkipWhile(x => x != "--emu").Skip(1).FirstOrDefault(); if (ek != null && emuPages.FirstOrDefault(x => (string)x.Item1["id"]! == ek) is { Item2: { } ep }) OpenSection(titles[ep], new[] { ep }, pEmus); };   // (a test: --section emus --emu RPCS3)   // (a test: settings --section play --tab 1)
    }

    // ---------------- the bar on top
    Control TopBar()
    {
        var bar = new Border { Height = 84, Background = P("#99111318", "#E6F4F1EC"), BorderBrush = ShLine, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(32, 0) };
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto") }; bar.Child = g;
        // Oasis Play, its version and the system
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        try { brand.Children.Add(new Image { Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri(Ui.Day ? "avares://oasis-play/Setup/brand-day.png" : "avares://oasis-play/Setup/brand-night.png"))), Width = 46, Height = 46 }); } catch { }
        var bt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        bt.Children.Add(new TextBlock { Text = "Oasis Play", FontSize = 23, FontWeight = FontWeight.Medium, Foreground = ShText });
        var ver = Ver();
        bt.Children.Add(new TextBlock { Text = ver + " · " + (OperatingSystem.IsWindows() ? Tr("ويندوز", "Windows") : Tr("لينكس", "Linux")) + L, FontSize = 14, Foreground = ShText2 });
        brand.Children.Add(bt); g.Children.Add(brand);
        // Games | Settings
        var tabs = new Border { CornerRadius = new CornerRadius(999), Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(4), Margin = new Thickness(26, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var tp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 }; tabs.Child = tp;
        tp.Children.Add(TopTab(0xf11b, Tr("الألعاب", "Games"), false, ToGames));
        tp.Children.Add(TopTab(0xf013, Tr("الإعدادات", "Settings"), true, null));
        Grid.SetColumn(tabs, 1); g.Children.Add(tabs);
        // the end side: the player, the update, the clock
        var end = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(end, 3); g.Children.Add(end);
        if (PlayersOn() is { } who)
        {
            var pill = Pill(); var pc = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; pill.Child = pc;
            pc.Children.Add(new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = new LinearGradientBrush { StartPoint = Rel(0, 0), EndPoint = Rel(1, 1), GradientStops = { new GradientStop(Color.Parse("#F5B971"), 0), new GradientStop(Color.Parse("#E0705A"), 1) } }, Child = FaIcon(0xf007, 13, P("#1B1208", "#1B1208")) });
            pc.Children.Add(new TextBlock { Text = who + L, FontSize = 17, FontWeight = FontWeight.Medium, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center });
            ClickTo(pill, () => GoSection("players")); end.Children.Add(pill);
        }
        var upd = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(24), Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1) };
        var ug = new Grid(); upd.Child = ug; ug.Children.Add(FaIcon(0xf2f1, 17, ShText));
        ToolTip.SetTip(upd, Tr("التحديثات", "Updates")); ClickTo(upd, () => GoSection("updates")); end.Children.Add(upd);
        clock = new TextBlock { FontSize = 19, FontWeight = FontWeight.Medium, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        end.Children.Add(new Border { Width = 1, Height = 30, Background = ShLine, Margin = new Thickness(6, 0) }); end.Children.Add(clock);
        void Tick() => clock.Text = DateTime.Now.ToString(Lang.En ? "h:mm tt" : "h:mm") + (Lang.En ? "" : (DateTime.Now.Hour < 12 ? " ص" : " م"));
        Tick(); DispatcherTimer.Run(() => { Tick(); return !dropped; }, TimeSpan.FromSeconds(15));
        return bar;
    }
    static string Ver() => SelfUpdate.Have != "" ? SelfUpdate.Have : SelfUpdate.IsRelease ? SelfUpdate.Version : SelfUpdate.Versions().FirstOrDefault() ?? "";
    Border Pill() => new() { Height = 48, CornerRadius = new CornerRadius(24), Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(16, 0), VerticalAlignment = VerticalAlignment.Center };
    Border TopTab(int icon, string text, bool on, Action? click)
    {
        var b = new Border { CornerRadius = new CornerRadius(999), Padding = new Thickness(22, 8), Background = on ? ShAcc : Brushes.Transparent };
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 }; b.Child = sp;
        sp.Children.Add(FaIcon(icon, 15, on ? ShAccT : ShText2));
        sp.Children.Add(new TextBlock { Text = text, FontSize = 18, FontWeight = FontWeight.Medium, Foreground = on ? ShAccT : ShText2, VerticalAlignment = VerticalAlignment.Center });
        if (click != null) ClickTo(b, click);
        return b;
    }
    void ClickTo(Border b, Action a) { b.Cursor = new Cursor(StandardCursorType.Hand); b.PointerPressed += (_, e) => { if (e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) Guard(a); }; }
    /// "Games": back to the games (from the games screen: Settings close and the games come back; from the desktop: the games screen opens)
    void ToGames()
    {
        if (InGames) { Close(); return; }   // (the games window: the games come back, from any page)
        if (FromGames) { HubBack(); return; }
        try { var psi = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false }; psi.ArgumentList.Add("play"); System.Diagnostics.Process.Start(psi); } catch (Exception e) { Ui.Log("games: " + e.Message); }
    }
    static string? PlayersOn() { try { return Players.AccountsOn() ? Players.Active().name : null; } catch { return null; } }

    // ---------------- the sections down the start side
    Control Sidebar()
    {
        var side = new Border { BorderBrush = ShLine, BorderThickness = Lang.En ? new Thickness(0, 0, 1, 0) : new Thickness(0, 0, 1, 0), Padding = new Thickness(14, 22) };
        sideList = new StackPanel { Spacing = 6 };
        side.Child = new ScrollViewer { Content = sideList, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        foreach (var s in sections)
        {
            var b = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 12) };
            var dp = new DockPanel(); b.Child = dp;
            var ic = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(ic, Dock.Left); dp.Children.Add(ic);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
            tx.Children.Add(new TextBlock { Text = s.Name + L, FontSize = 18, FontWeight = FontWeight.Medium, TextTrimming = TextTrimming.CharacterEllipsis });
            bool off = Limited && s.Key is "saves" or "players" or "look";
            tx.Children.Add(new TextBlock { Text = (off ? DesktopOnly : s.Sub) + L, FontSize = 14, Foreground = ShText2, TextWrapping = TextWrapping.Wrap, MaxLines = 2, Margin = new Thickness(0, 3, 0, 0) });
            var sec = s; ClickTo(b, () => OpenHub(sec));
            if (off) Lock(b);
            sideItems[s.Key] = b; sideList.Children.Add(b);
        }
        PaintSide();
        return side;
    }
    void PaintSide()
    {
        foreach (var s in sections)
        {
            if (!sideItems.TryGetValue(s.Key, out var b)) continue;
            bool on = s.Key == curKey;
            b.Background = on ? ShAccSoft : Brushes.Transparent;
            var dp = (DockPanel)b.Child!; var ic = (Border)dp.Children[0]; var tx = (StackPanel)dp.Children[1];
            ic.Background = on ? ShAcc : ShGlass; ic.Child = FaIcon(s.Icon, 19, on ? ShAccT : ShText2);
            ((TextBlock)tx.Children[0]).Foreground = on ? ShAcc : ShText;
        }
    }
    /// L1 / R1 on a controller: the section above / below (the ones greyed out from the games screen are passed); false: not the big window
    public bool ShellStep(int by)
    {
        if (shell == null) return false;
        int i = sections.FindIndex(s => s.Key == curKey);
        for (int n = 0; n < sections.Count; n++)
        {
            i = ((i + by) % sections.Count + sections.Count) % sections.Count;
            if (sideItems.TryGetValue(sections[i].Key, out var b) && b.IsEnabled) { Guard(() => OpenHub(sections[i])); return true; }
        }
        return true;
    }
    void GoSection(string key) { if (sections.FirstOrDefault(s => s.Key == key) is { } s) OpenHub(s); }

    // ---------------- the page: where you are, the title, its tabs, the page in cards
    Control MainArea(DockPanel oldDock)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*"), Margin = new Thickness(48, 26, 48, 0) };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }; g.Children.Add(head);
        var tx = new StackPanel(); head.Children.Add(tx);
        crumb = new TextBlock { FontSize = 15, Foreground = ShText2 }; tx.Children.Add(crumb);
        bigTitle = new TextBlock { FontSize = 34, FontWeight = FontWeight.SemiBold, Foreground = ShText, Margin = new Thickness(0, 6, 0, 4) }; tx.Children.Add(bigTitle);
        bigSub = new TextBlock { FontSize = 16, Foreground = ShText2, TextWrapping = TextWrapping.Wrap }; tx.Children.Add(bigSub);
        // "Save the changes" (it stays a button: saving writes the emulators' settings and can take a moment) and Back for the controller
        foreach (var c in new Control[] { next, back, quit }) Detach(c);
        var acts = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Bottom }; Grid.SetColumn(acts, 1); head.Children.Add(acts);
        back.IsVisible = false; acts.Children.Add(back); if (FromGames) acts.Children.Add(quit);
        next.Width = double.NaN; next.Padding = new Thickness(26, 10); acts.Children.Add(next);
        tabRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 18, 0, 6) }; Grid.SetRow(tabRow, 1); g.Children.Add(tabRow);
        Detach(sv); sv.Margin = new Thickness(0, 8, -20, 0); sv.Padding = new Thickness(0, 0, 20, 24); Grid.SetRow(sv, 2); g.Children.Add(sv);
        return g;
    }
    Control BottomBar()
    {
        var b = new Border { Height = 52, BorderBrush = ShLine, BorderThickness = new Thickness(0, 1, 0, 0), Background = P("#CC0C0D11", "#ECE8E1"), Padding = new Thickness(32, 0) };
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }; b.Child = g;
        var ver = Ver();
        g.Children.Add(new TextBlock { Text = "Oasis Play " + ver + L, FontSize = 15, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center });
        // the controller's buttons, drawn here (ink on the light look, white on the dark one): ✕ Select, ○ Back, L1 R1 Sections
        var hints = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(hints, 1); g.Children.Add(hints);
        foreach (var (keys, what) in new[] { (new[] { "✕" }, Tr("اختر", "Select")), (new[] { "○" }, Tr("رجوع", "Back")), (new[] { "L1", "R1" }, Tr("الأقسام", "Sections")) })
        {
            var h = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            foreach (var k in keys)
                h.Children.Add(new Border { MinWidth = 26, Height = 26, CornerRadius = new CornerRadius(k.Length > 1 ? 7 : 13), Background = ShText, Padding = new Thickness(k.Length > 1 ? 5 : 0, 0), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = k, FontSize = k.Length > 1 ? 12 : 14, FontWeight = FontWeight.SemiBold, Foreground = ShBg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
            h.Children.Add(new TextBlock { Text = what, FontSize = 15, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) });
            hints.Children.Add(h);
        }
        return b;
    }

    /// the page area after the hub opened something (OpenSection / ShowEmus call UpdateHubBar): the side, the title, the tabs, the cards
    void ShellShow()
    {
        if (shell == null) return;
        var sec = sections.FirstOrDefault(s => s.Key == curKey);
        string secName = sec?.Name ?? secTitle;
        bool deeper = secUp == pEmus || (curKey == "emus" && secTitle != titles[pEmus]);
        crumb.Text = Tr("الإعدادات", "Settings") + "  ›  " + secName + (deeper ? "  ›  " + secTitle : "") + L;
        bigTitle.Text = (deeper ? secTitle : secName) + L;
        bigSub.Text = (deeper ? "" : sec?.Sub ?? "") + L; bigSub.IsVisible = bigSub.Text.Trim('‎') != "";
        PaintSide();
        // a section of several pages: one at a time, as tabs
        tabRow.Children.Clear(); tabRow.IsVisible = tabPages is { Length: > 1 };
        if (tabPages is { Length: > 1 } tp)
            for (int i = 0; i < tp.Length; i++)
            {
                int k = i; bool on = i == tabAt;
                var t = new Border { CornerRadius = new CornerRadius(999), Padding = new Thickness(20, 8), Background = on ? ShAcc : ShGlass, BorderBrush = on ? ShAcc : ShLine, BorderThickness = new Thickness(1) };
                t.Child = new TextBlock { Text = titles.GetValueOrDefault(tp[i], "") + L, FontSize = 16, FontWeight = FontWeight.Medium, Foreground = on ? ShAccT : ShText };
                ClickTo(t, () => { tabAt = k; ShowTab(); }); tabRow.Children.Add(t);
            }
    }
    void ShowTab()
    {
        if (tabPages == null) return;
        var box = new StackPanel(); var pg = tabPages[Math.Clamp(tabAt, 0, tabPages.Length - 1)];
        Detach(pg); box.Children.Add(CardOf(pg)); sv.Content = box; sv.Offset = default; ShellShow();
    }
    /// a page in a card of the new look (its own title line is the window's title now: hidden while it is in the shell)
    Control CardOf(Control pg)
    {
        if (pg is StackPanel rp && (!pg.Classes.Contains("kit") || pg.Classes.Contains("kitr"))) { KitRegroup(rp); return pg; }   // (a page built the old way: put in the new look)
        if (pg.Classes.Contains("kit")) return pg;   // (a page of the new look: its boxes are the cards, Kit.cs)
        return new Border { Background = ShPanel, CornerRadius = new CornerRadius(18), BorderBrush = ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(28, 24), Margin = new Thickness(0, 6, 0, 10), Child = pg };
    }

    // ---- the Look section, as the mockup light-2-look draws it: light or dark as two pictures to pick, the language as pills
    //   (each opens the window again in the one picked, on this section; from the games screen they stay greyed, like before)
    StackPanel LookSection()
    {
        var p = KitPage(); titles[p] = Tr("الشكل", "Look");
        var b = KBox(p, Tr("فاتح أو داكن", "Light or dark"));
        var g = new UniformGrid { Columns = 2, Margin = new Thickness(-6, 12, -6, 0) }; b.Children.Add(g);
        var rn = new RadioButton { IsChecked = !Ui.Day }; var rd = new RadioButton { IsChecked = Ui.Day };
        KPicChoice(g, null, Tr("داكن", "Dark"), Tr("مريح للعين في الليل (موصى به)", "Easy on the eyes at night (recommended)"), rn, LookArt(false));
        KPicChoice(g, null, Tr("فاتح", "Light"), Tr("واضح في الغرفة المنوّرة", "Clear in a bright room"), rd, LookArt(true));
        KGroup(rn, rd);
        rn.IsCheckedChanged += (_, _) => { if (rn.IsChecked == true && Ui.Day) ReLook("night"); };
        rd.IsCheckedChanged += (_, _) => { if (rd.IsChecked == true && !Ui.Day) ReLook("day"); };
        // (the light look: a joke, his own words; never soften it)
        if (Ui.Day) { var j = KSmall(Tr("😄 عزيزي مستخدم Oasis Play، إن استخدامك للوضع الفاتح دليل على إنك شخص معتوه ونظرك مفقّعك. ننصحك باستخدام الوضع الداكن.", "😄 Dear Oasis Play user: using the light mode is proof that you are a lunatic whose eyes are fried. We recommend the dark mode.")); j.Margin = new Thickness(0, 14, 0, 0); b.Children.Add(j); }
        IconLookBox(p);   // (Windows: the desktop's icon, night or day; WinExtras.cs)
        var lb = KBox(p, Tr("اللغة", "Language"),Tr("البرنامج كله يتغيّر للغة اللي تختارها.", "The whole program changes to the language you pick."));
        KPills(lb, Tr("اللغة", "Language"), new[] { ("ar", "عربي"), ("en", "English") }, Lang.Code, k => { if (k != Lang.Code) ReLang(k); });
        if (Limited) foreach (var c in p.Children.OfType<Control>()) Lock(c);
        return p;
    }
    // a small drawing of the window in that look: a bar at the top, three tiles under it
    static Control LookArt(bool day)
    {
        IBrush B(string c) => new SolidColorBrush(Color.Parse(c));
        var g = new Grid { Background = B(day ? "#F4F1EC" : "#111318") };
        g.Children.Add(new Border { Width = 120, Height = 9, CornerRadius = new CornerRadius(5), Background = B(day ? "#3A3F4B" : "#C9CED8"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(18, 20, 0, 0) });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18, 0, 0, 20) };
        for (int i = 0; i < 3; i++) row.Children.Add(new Border { Width = 64, Height = 64, CornerRadius = new CornerRadius(12), Background = B(day ? "#FFFFFF" : "#252A35") });
        g.Children.Add(row);
        return g;
    }

    // ---- "Systems and emulators" in the big window, as the mockup s-0-systems draws it: the systems picked, each in a line with its logo,
    //   its emulator and how many games it has, ready or what is missing, and a button to its emulator's page; the systems, the folders
    //   and the storage as buttons on top
    void KitEmus()
    {
        var p = pEmus; p.Margin = new Thickness(0, 4, 0, 0);
        var ids = Chosen();
        var top = new WrapPanel(); p.Children.Add(top);
        void Chip(int icon, string text, Action a, bool lockIt) { var c = KChip(icon, text, a); c.Margin = new Thickness(0, 0, 10, 14); if (lockIt) Lock(c); top.Children.Add(c); }
        Chip(0xf067, Tr($"أضف أو شيل أجهزة ({ids.Count})", $"Add or remove systems ({ids.Count})"), OpenSys, Limited);
        Chip(0xf07c, Tr("المجلدات", "Folders"), OpenFolders, Limited);
        if (pStorage != null) Chip(0xf0a0, Tr("المساحة", "Storage"), OpenStorage, false);
        var box = KBox(p, null, null, new Thickness(20, 8));
        bool first = true;
        foreach (var (e, pg) in emuPages)
        {
            string id = (string)e["id"]!; var page = pg;
            var files = e["files"]!.AsArray().Select(f => f!).ToList();
            foreach (var s in e["systems"]!.AsArray().Where(s => ids.Contains((string)s!["id"]!)))
            {
                string sid = (string)s!["id"]!;
                var miss = files.Where(f => (bool?)f["required"] == true && (f["system"] == null || (string)f["system"]! == sid) && !Have().ContainsKey((string)f["id"]!) && !(found.TryGetValue((string)f["id"]!, out var h) && h.Count > 0)).Select(f => (string)f["label"]!).ToList();
                var row = new DockPanel { Margin = new Thickness(0, 12) };
                var lg = new Border { Width = 150, Height = 48, Margin = new Thickness(0, 0, 22, 0), VerticalAlignment = VerticalAlignment.Center };
                var lf = Path.Combine(Paths.Root, "Tools", "Themes", Ui.Day ? "desert-light" : "desert", "logos", sid + ".png");
                try { if (File.Exists(lf)) lg.Child = new Image { Source = new Avalonia.Media.Imaging.Bitmap(lf), Stretch = Stretch.Uniform }; } catch { }
                if (lg.Child == null) { var ep = $"emus/{(id.StartsWith("RA-") ? "RetroArch" : id)}.png"; if (HasPic(ep)) lg.Child = new Image { Source = Pic(ep), Stretch = Stretch.Uniform, Width = 44, Height = 44 }; }
                DockPanel.SetDock(lg, Dock.Left); row.Children.Add(lg);
                var chip = KChip(0xf1de, Tr("إعداداته", "Settings"), () => OpenSection(titles[page], new[] { page }, pEmus)); DockPanel.SetDock(chip, Dock.Right); row.Children.Add(chip);
                var pill = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(14, 6), Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center,
                    Background = miss.Count > 0 ? P("#26FFB062", "#1FD2711A") : P("#262CC4B3", "#1C11998A"),
                    Child = new TextBlock { Text = miss.Count > 0 ? Tr("ناقص: ", "Missing: ") + string.Join(Tr("، ", ", "), miss) + L : Tr("جاهز", "Ready"), FontSize = 15, FontWeight = FontWeight.Medium, Foreground = miss.Count > 0 ? ShAcc : ShTeal, MaxWidth = 380, TextTrimming = TextTrimming.CharacterEllipsis } };
                DockPanel.SetDock(pill, Dock.Right); row.Children.Add(pill);
                var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; row.Children.Add(tx);
                tx.Children.Add(new TextBlock { Text = (string)s["name"]!, FontSize = 20, FontWeight = FontWeight.Medium, Foreground = ShText });
                int n = GamesIn(sid);
                tx.Children.Add(KSmall((string)e["name"]! + (n > 0 ? Tr($" · {n} لعبة", $" · {n} games") : ""), 15));
                if (!first) box.Children.Add(new Border { Height = 1, Background = ShLine });
                box.Children.Add(row); first = false;
            }
        }
        if (first) box.Children.Add(KSmall(Tr("ما اخترت أي جهاز. اضغط \"أضف أو شيل أجهزة\" فوق.", "No system is chosen. Press \"Add or remove systems\" above.")));
    }
    // how many games a system has in its folder (files and game folders, not the notes)
    static int GamesIn(string sid)
    {
        try
        {
            var d = Path.Combine(Paths.Games, sid); if (!Directory.Exists(d)) return 0;
            return Directory.EnumerateFileSystemEntries(d).Count(f => { var x = Path.GetExtension(f).ToLowerInvariant(); var nm = Path.GetFileName(f); return !nm.StartsWith('.') && x != ".txt" && x != ".xml" && x != ".json" && x != ".md"; });
        }
        catch { return 0; }
    }

    // ---- a page still built the old way, in the new look: its parts in boxes (each title starts one), round buttons, switches, and its
    //   choices as cards ("name: what it does" → the name, and the line under it). The boxes made before stay; what a page adds again later
    //   (a page that builds itself again) is put in boxes the next time it shows
    void KitRegroup(StackPanel page)
    {
        page.Margin = new Thickness(0); page.Classes.Add("kit"); page.Classes.Add("kitr");
        var kids = page.Children.ToList(); if (kids.All(c => c.Classes.Contains("kbox") || c is TextBlock { IsVisible: false })) return;
        page.Children.Clear();
        StackPanel? box = null;
        foreach (var c in kids)
        {
            if (c.Classes.Contains("kbox")) { page.Children.Add(c); box = null; continue; }
            if (c is TextBlock t && t.FontSize >= 24) { t.IsVisible = false; page.Children.Add(t); continue; }   // (the page's title: the big window shows its own)
            bool head = c is TextBlock h && h.FontSize >= 18 && h.FontWeight >= FontWeight.Medium;
            if (box == null || head && box.Children.Count > 0) box = KBox(page);
            if (head && c is TextBlock ht) { ht.FontSize = 22; ht.FontWeight = FontWeight.Medium; ht.Foreground = ShText; ht.Margin = new Thickness(0, 0, 0, 6); }
            box.Children.Add(c);
        }
        KitPolish(page);
        // the choices: cards in place of the round marks, each group still one choice
        foreach (var g in page.GetLogicalDescendants().OfType<RadioButton>().Where(r => (r.Content is string || r.Content is TextBlock) && r.Parent is Panel).GroupBy(r => (r.Parent, r.GroupName)).ToList())
        {
            var rs = g.ToArray();
            foreach (var r in rs)
            {
                var host = (Panel)r.Parent!; int i = host.Children.IndexOf(r); var words = (r.Content as string ?? ((TextBlock)r.Content!).Text ?? "").Replace(L, ""); r.Content = null; host.Children.Remove(r);
                int cut = words.IndexOf(": "); if (cut < 0) cut = words.IndexOf("، ");
                var tmp = new StackPanel(); var card = KOption(tmp, cut > 0 ? words[..cut] : words, cut > 0 ? words[(cut + 2)..] : "", r);
                tmp.Children.Remove(card); card.Margin = new Thickness(0, 4, 0, 4); host.Children.Insert(i, card);
            }
            KGroup(rs);
        }
    }
}
