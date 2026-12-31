// The first install in the redesign's look (the "Desert" mockups ten-*-su-*; Windows and Linux): the five steps down
// the start side (Arabic: the right) with the one you are on lit, the step's page beside them, Next / Back as round buttons at the bottom
// with the controller's buttons for them, and the whole window drawn on the design canvas of Design.cs (Ds): the mockups' 1920x1080 at
// the desktop unit (a 1440x810 window shows it whole), ten-foot on a handheld's own screen, a TV or Steam's Big Picture.
// The pages are the ones SettingsView builds: this file lays them out again and draws their parts as cards; what they save stays in
// their own controls (the path boxes, the radio buttons, the system tiles), hidden where a card shows them.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.Controls.Presenters;
using Avalonia.Styling;

namespace OasisPlay.Setup;

public partial class SettingsView
{
    readonly List<(Border row, Border circle, TextBlock num, TextBlock title, TextBlock sub)> suParts = new();
    Border suBar = null!, suPic = null!;
    static IBrush SuCard(bool on) => on ? P("#B3181B22", "#FFFFFFFF") : P("#80181B22", "#B3FFFFFF");

    /// the first install's window becomes the big one (called once the first pages are built)
    void BuildSetupShell(DockPanel dock, Control head, Control line, DockPanel bar)
    {
        host.Size(1440, 810, 1000, 600);   // (the mockups' canvas at the desktop unit, Ds.Desk)
        head.IsVisible = false; line.IsVisible = false;
        dock.Background = P("#8C0B0D12", "#40F4F1EC");
        sv.Margin = new Thickness(70, 40, 56, 10);

        // the bar at the bottom: Next and Back as round buttons on the end side, the controller's buttons for them on the start side
        bar.Children.Clear(); bar.Margin = new Thickness(56, 10, 56, 34);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft };
        DockPanel.SetDock(btns, Lang.En ? Dock.Right : Dock.Left); bar.Children.Add(btns);
        foreach (var (b, main) in new[] { (back, false), (next, true) })
        {
            b.Classes.Remove("main"); b.Width = double.NaN; b.MinWidth = main ? 170 : 120; b.Height = 56; b.CornerRadius = new CornerRadius(28); b.Padding = new Thickness(30, 0);
            b.FontSize = 19; b.FontWeight = main ? FontWeight.SemiBold : FontWeight.Medium; b.BorderThickness = new Thickness(1);
            b.Background = main ? Ds.AccGrad : ShGlass; b.Foreground = main ? Ds.AccInk : ShText; b.BorderBrush = main ? Brushes.Transparent : ShLine;   // (the main one in the one sand gradient: Design.cs)
            b.HorizontalAlignment = HorizontalAlignment.Left; b.VerticalContentAlignment = VerticalAlignment.Center; b.HorizontalContentAlignment = HorizontalAlignment.Center;
        }
        btns.Children.Add(back); btns.Children.Add(next);
        // Next's words with the arrow the mockups draw after them (whatever sets its words: a page, the found page, the end)
        void Arrow()
        {
            if (next.Content is not string t || t == "…" || running && !finished) return;   // (busy: its words alone, no arrow)
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = t, FontSize = 19, FontWeight = FontWeight.SemiBold, Foreground = Ds.AccInk, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(FaIcon(Lang.En ? 0xf061 : 0xf060, 15, Ds.AccInk));
            next.Content = sp;
        }
        next.PropertyChanged += (_, e) => { if (e.Property == ContentControl.ContentProperty) Arrow(); }; Arrow();
        // (the theme draws every button's inside itself, OasisTheme: these two draw their own, added after it so they win)
        foreach (var (cls, bg, fg, ln) in new[] { ("sunext", Ds.AccGrad, Ds.AccInk, (IBrush)Brushes.Transparent), ("suback", ShGlass, ShText, ShLine) })
        {
            (cls == "sunext" ? next : back).Classes.Add(cls);
            foreach (var state in new[] { "", ":pointerover", ":pressed", ":disabled" })
                Styles.Add(new Avalonia.Styling.Style(x => { var s = x.OfType<Button>().Class(cls); if (state != "") s = s.Class(state); return s.Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"); })
                { Setters = { new Avalonia.Styling.Setter(ContentPresenter.BackgroundProperty, bg), new Avalonia.Styling.Setter(ContentPresenter.ForegroundProperty, fg), new Avalonia.Styling.Setter(ContentPresenter.BorderBrushProperty, ln), new Avalonia.Styling.Setter(ContentPresenter.CornerRadiusProperty, new CornerRadius(28)) } });
        }
        // the hints as the games' own bar: the controller's pictures (✕ Next, ○ Back), the keyboard's Enter / Esc once it was used last
        suHints = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 30, VerticalAlignment = VerticalAlignment.Center, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right };
        bar.Children.Add(suHints); SuHintKeys(); DispatcherTimer.Run(() => { if (!dropped) SuHintKeys(); return !dropped; }, TimeSpan.FromSeconds(1));
        suBar = new Border { Child = null };

        // the start side: Oasis Play, the five steps, the version
        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("400,*") };
        // the desert slightly blurred (the welcome 3, the steps 7, as agreed), a little past the window so the soft edge never shows
        suPic = new Border { Background = Background, Margin = new Thickness(-30), Effect = new BlurEffect { Radius = 3 } }; Grid.SetColumnSpan(suPic, 2); root.Children.Add(suPic); root.ClipToBounds = true; Background = Brushes.Black;
        var side = new Border { Background = P("#E6111318", "#E6F4F1EC"), BorderBrush = ShLine, BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(26, 34, 26, 30) };
        root.Children.Add(side);
        var sg = new DockPanel(); side.Child = sg;
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(8, 0, 0, 46) }; DockPanel.SetDock(brand, Dock.Top); sg.Children.Add(brand);
        // our wordmark with the palm beside the app's icon, "Setup" under it (Design.cs: the same brand on every top bar)
        brand.Children.Add(Ds.Brand(Ui.Day, Tr("برنامج التثبيت", "Setup"), ShText2, 58, 26));
        var verT = new TextBlock { Text = Tr("النسخة ", "Version ") + (WinSetup.Active && WinSetup.Version != "" ? WinSetup.Version : SelfUpdate.IsRelease ? SelfUpdate.Version : Ver()) + " · " + (OperatingSystem.IsWindows() ? Tr("ويندوز", "Windows") : Tr("لينكس", "Linux")) + L, FontSize = 14, Foreground = ShText3, Margin = new Thickness(8, 0, 0, 0) };
        DockPanel.SetDock(verT, Dock.Bottom); sg.Children.Add(verT);
        var steps = new StackPanel(); sg.Children.Add(steps);
        var defs = new[] { (Tr("أهلاً", "Welcome"), Tr("اللغة والشكل", "Language and look")), (Tr("وين تثبّت", "Where"), Tr("البرنامج وألعابك", "The program and your games")),
            (Tr("الأجهزة", "Systems"), Tr("اللي عندك ألعابها", "The ones you have games for")), (Tr("ملفات الحفظ", "Saves"), Tr("وين تنحفظ", "Where they are kept")), (Tr("التثبيت", "Install"), Tr("دقايق وتخلص", "A few minutes")) };
        foreach (var (t, s) in defs)
        {
            var row = new Border { CornerRadius = new CornerRadius(18), Padding = new Thickness(18, 16), Margin = new Thickness(0, 0, 0, 10) };
            var dp = new DockPanel(); row.Child = dp;
            var num = new TextBlock { FontSize = 18, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var cir = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(24), BorderThickness = new Thickness(2), Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center, Child = num };
            DockPanel.SetDock(cir, Dock.Left); dp.Children.Add(cir);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
            var tt = new TextBlock { Text = t, FontSize = 21, FontWeight = FontWeight.Medium }; tx.Children.Add(tt);
            var st = new TextBlock { Text = s, FontSize = 15, Foreground = ShText3, Margin = new Thickness(0, 3, 0, 0) }; tx.Children.Add(st);
            steps.Children.Add(row); suParts.Add((row, cir, num, tt, st));
        }
        Grid.SetColumn(dock, 1); Content = null; root.Children.Add(dock);

        // the design canvas (Ds): the desktop unit on a PC (a bigger window shows more, never bigger words), ten-foot on a handheld's own
        // screen, a TV or Steam's Big Picture (the window's height over 1080 / 1160)
        var zoom = new Viewbox { Stretch = Stretch.Uniform, Child = root }; Content = zoom;
        Ds.TenFoot = Ds.TenFootNow(SuHandheld);
        void Fit()
        {
            double w = Bounds.Width, h = Bounds.Height; if (w < 10 || h < 10) return;
            var (cw, ch) = Ds.Canvas(w, h, SuHandheld); root.Width = cw; root.Height = ch;
        }
        Fit(); PropertyChanged += (_, e) => { if (e.Property == BoundsProperty) Fit(); };

        SuWelcome(bar);
        SuWhere();
        SuSystems();
        SuSaves();
        SuEnd();
        SuFindCopies();   // Oasis Play already on this PC: "Update and repair" first (SetupFound.cs)
        var tm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; tm.Tick += (_, _) => { try { SuEndUpdate(); Ds.MinText(root); } catch (Exception x) { Ui.Log("setup look: " + x.Message); } }; tm.Start(); Win.Closed += (_, _) => tm.Stop();
    }

    /// the setup on a handheld's own screen (--handheld for pictures): full screen, ten-foot sizes
    static bool SuHandheld => suHh ??= App.Args.Contains("--handheld") || (!App.Args.Contains("--desk") && Handheld.Find() != null && !Handheld.ExternalScreen());
    static bool? suHh;
    StackPanel suHints = null!; string suHintSet = "-";
    void SuHintKeys()
    {
        bool busyNow = running && !finished;   // (while it installs: nothing to press, so no hints)
        var set = PadSetNow(); var now = (set ?? "keys") + (busyNow ? "|busy" : "") + (finished ? "|end" : ""); if (now == suHintSet) return; suHintSet = now;
        suHints.Children.Clear(); if (busyNow) return;
        bool end = finished && !instFailed && !settings && !FromGames;
        foreach (var (pad, key, t) in end ? new[] { ("cross", "Enter", Tr("افتح Oasis Play", "Open Oasis Play")) } : new[] { ("cross", "Enter", Tr("التالي", "Next")), ("circle", "Esc", Tr("رجوع", "Back")) })
        {
            var one = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
            one.Children.Add(set != null ? KKey(set, pad, Ds.KeyCap) : KeyCap(key, Ds.KeyCap));
            one.Children.Add(new TextBlock { Text = t, FontSize = Ds.Hint, FontWeight = Ds.Medium, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center });
            suHints.Children.Add(one);
        }
        if (suGoKey != null) { suGoLine!.IsVisible = set != null; suGoKey.Child = set != null ? KKey(set, "cross", Ds.KeyCap) : KeyCap("Enter", Ds.KeyCap); }
    }
    Border? suGoKey; StackPanel? suGoLine;   // («your controller works already»: only with a controller connected)
    static Border SuKey(string k) => new()
    {
        Width = 30, Height = 30, CornerRadius = new CornerRadius(15), BorderThickness = new Thickness(2), BorderBrush = ShText2, VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = k, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = ShText2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
    };

    /// which of the five steps a page is (the pages "I want to choose myself" adds are part of the systems step)
    int SuStep(Control p) => p == pWelcome || p == pFound ? 0 : p == pWhere ? 1 : p == pSaves ? 3 : p == pEnd ? 4 : 2;
    /// the steps down the side: done ones with a tick, the one you are on lit (called by ShowPage)
    void SuSide()
    {
        if (suParts.Count == 0) return;
        int now = SuStep(pages[at]);
        if (suPic.Effect is BlurEffect be) be.Radius = pages[at] == pWelcome || finished ? 3 : 7;
        for (int i = 0; i < suParts.Count; i++)
        {
            var (row, cir, num, tt, st) = suParts[i]; bool on = i == now && !finished, done = i < now || finished;
            row.Background = on ? ShGlass : Brushes.Transparent;
            cir.Background = on ? ShAcc : done ? P("#1FFFB062", "#14D2711A") : Brushes.Transparent; cir.BorderBrush = on ? ShAcc : done ? P("#55FFB062", "#55D2711A") : ShLine;
            num.Text = done ? char.ConvertFromUtf32(0xf00c) : (i + 1).ToString(); num.FontFamily = done ? IconFont : Ui.Font; num.FontSize = done ? 16 : 18;
            num.Foreground = on ? ShAccT : done ? ShAccW : ShText3; tt.Foreground = on || done ? ShText : ShText2;
        }
        var bar = (Control)next.Parent!.Parent!; bar.IsVisible = pages[at] != pWelcome;
        if (pages[at] == pFound) SuFButton();   // (the found page: Next says what it does there)
        foreach (var c in new Control[] { (Control)pages[at] }) if (c is StackPanel sp && pages[at] != pWelcome) SuTitle(sp);
        if (pages[at] == pEnd) { SuSummary(); SuEndUpdate(); }
    }
    /// a page's title and line under it in the mockups' sizes
    static void SuTitle(StackPanel p)
    {
        var tb = p.Children.OfType<TextBlock>().Take(2).ToList();
        if (tb.Count > 0 && tb[0].FontSize >= 24) { tb[0].FontSize = 42; tb[0].Foreground = ShText; tb[0].Margin = new Thickness(0, 0, 0, 10); }
        if (tb.Count > 1 && p.Children.IndexOf(tb[1]) == 1) { tb[1].FontSize = 19; tb[1].Foreground = ShText2; tb[1].Margin = new Thickness(0, 0, 0, 26); }
    }

    /// a picture of the setup's (a wordmark) in one colour: its shape as a mask
    static Control? SuMark(string file, double h, IBrush brush)
    {
        if (!HasPic(file)) return null; var bmp = Pic(file);
        return new Image { FlowDirection = FlowDirection.LeftToRight, Height = h, Width = h * bmp.Size.Width / bmp.Size.Height, Source = Ds.Tint(bmp, Ds.ColorOf(brush), all: true) ?? bmp, Stretch = Stretch.Uniform };   // (a copy in the colour: an opacity mask drew nothing on some graphics cards)
    }
    /// a card with a round mark: its name, a badge, a line under it (the welcome's language and look, the saves' places)
    static Border SuChoice(Panel host, string title, string? sub, bool on, string? badge, Action? press, double h = 0)
    {
        var dot = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = ShAcc, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsVisible = on };
        var ring = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(3), BorderBrush = on ? ShAcc : ShText3, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center, Child = dot };
        var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var hd = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 }; tx.Children.Add(hd);
        hd.Children.Add(new TextBlock { Text = title, FontSize = 21, FontWeight = FontWeight.SemiBold, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center });
        if (badge != null) hd.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = ShAccSoft, Padding = new Thickness(10, 2, 10, 3), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = badge, FontSize = 14, FontWeight = FontWeight.Medium, Foreground = ShAccW } });
        if (!string.IsNullOrEmpty(sub)) tx.Children.Add(new TextBlock { Text = sub, FontSize = 16.5, Foreground = ShText2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
        var dp = new DockPanel(); DockPanel.SetDock(ring, Dock.Left); dp.Children.Add(ring); dp.Children.Add(tx);
        var card = new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(2), Padding = new Thickness(24, 14), MinHeight = h > 0 ? h : 78, Margin = new Thickness(0, 0, 0, 12), Child = dp };
        suMarks.Add(card, Tuple.Create(dot, ring));   // (not in Tag: KPress keeps its action there, and the mark was never painted again)
        SuPaint(card, on);
        if (press != null) KPress(card, press);
        host.Children.Add(card); return card;
    }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Border, Tuple<Border, Border>> suMarks = new();
    static void SuPaint(Border card, bool on)
    {
        card.Background = SuCard(on); card.BorderBrush = on ? ShAcc : ShLine;
        if (suMarks.TryGetValue(card, out var m)) { m.Item1.IsVisible = on; m.Item2.BorderBrush = on ? ShAcc : ShText3; }
    }

    // ---------------- welcome, as the mockup su-welcome: the wordmarks, a line on what comes, the language and the look as cards, "Let's start"
    /// the welcome's first line: as many steps as the side shows (the real pages: welcome, where, systems, saves, install)
    string StepsIntro()
    {
        int n = pages.Count;
        string ar = n switch { 3 => "ثلاث", 4 => "أربع", 5 => "خمس", 6 => "ست", 7 => "سبع", 8 => "ثمان", _ => n.ToString() };
        string en = n switch { 3 => "Three", 4 => "Four", 5 => "Five", 6 => "Six", 7 => "Seven", 8 => "Eight", _ => n.ToString() };
        return Tr($"{ar} خطوات قصيرة، وهذي أولها. بعدها: وين تثبّت ووين ألعابك، والأجهزة اللي عندك ألعابها، ومكان ملفات حفظك، وآخرها التثبيت. كل شي مضبوط لجهازك من البداية، وتقدر ترجع لأي خطوة. ",
                  $"{en} short steps, and this is the first. Then: where to install and where your games are, the systems you have games for, where your saves go, and last the install. Everything is set for your PC from the start, and you can go back to any step. ");
    }
    void SuWelcome(DockPanel bar)
    {
        var p1 = (StackPanel)pWelcome; p1.Children.Clear(); p1.Margin = new Thickness(0, 20, 0, 10); p1.MaxWidth = 760; p1.HorizontalAlignment = HorizontalAlignment.Center;
        if (SuMark("wordmark-en.webp", 96, ShText) is { } w1) { w1.HorizontalAlignment = HorizontalAlignment.Center; p1.Children.Add(w1); }
        if (SuMark("wordmark-ar.webp", 46, ShAcc) is { } w2) { w2.HorizontalAlignment = HorizontalAlignment.Center; w2.Margin = new Thickness(0, 18, 0, 0); p1.Children.Add(w2); }
        p1.Children.Add(new TextBlock { Text = Tr("أهلاً بك", "Welcome"), FontSize = 40, FontWeight = FontWeight.SemiBold, Foreground = ShText, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 34, 0, 16) });
        var intro = new TextBlock { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, FontSize = 21, LineHeight = 37, Foreground = ShText2, MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Center };
        intro.Inlines!.Add(new Avalonia.Controls.Documents.Run(StepsIntro()));
        intro.Inlines.Add(new Avalonia.Controls.Documents.Run(Tr("تاخذ تقريباً 5 دقايق.", "It takes about 5 minutes.")) { FontWeight = FontWeight.SemiBold, Foreground = ShText });
        p1.Children.Add(intro);
        var opts = new Grid { ColumnDefinitions = new ColumnDefinitions("*,40,*"), Margin = new Thickness(0, 46, 0, 0), Width = 700 }; p1.Children.Add(opts);
        var oLang = new StackPanel(); opts.Children.Add(oLang);
        var oLook = new StackPanel(); Grid.SetColumn(oLook, 2); opts.Children.Add(oLook);
        oLang.Children.Add(new TextBlock { Text = Tr("اللغة", "Language"), FontSize = 19, FontWeight = FontWeight.Medium, Foreground = ShText, Margin = new Thickness(4, 0, 4, 12) });
        SuChoice(oLang, "العربية", null, !Lang.En, null, Lang.En ? () => ReLang("ar") : null);
        SuChoice(oLang, "English", null, Lang.En, null, Lang.En ? null : () => ReLang("en"));
        oLook.Children.Add(new TextBlock { Text = Tr("الشكل", "Look"), FontSize = 19, FontWeight = FontWeight.Medium, Foreground = ShText, Margin = new Thickness(4, 0, 4, 12) });
        SuChoice(oLook, Tr("داكن", "Dark"), Tr("مريح للعين في الليل", "Easy on the eyes at night"), !Ui.Day, Tr("موصى به", "Recommended"), Ui.Day ? () => ReLook("night") : null, 104);
        SuChoice(oLook, Tr("فاتح", "Light"), Tr("واضح في الغرفة المنوّرة", "Clear in a bright room"), Ui.Day, null, Ui.Day ? null : () => ReLook("day"), 104);
        // (the light look: a joke, his own words, word for word; never soften it)
        if (Ui.Day) p1.Children.Add(new TextBlock { Text = Tr("😄 عزيزي مستخدم Oasis Play، إن استخدامك للوضع الفاتح دليل على إنك شخص معتوه ونظرك مفقّعك. ننصحك باستخدام الوضع الداكن.", "😄 Dear Oasis Play user: using the light mode is proof that you are a lunatic whose eyes are fried. We recommend the dark mode."),
            TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, FontSize = 17, Foreground = ShText2, MaxWidth = 700, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 22, 0, 0) });
        // "Let's start": Next of this page
        var gs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        gs.Children.Add(new TextBlock { Text = Tr("يلا نبدأ", "Let's start"), FontSize = 23, FontWeight = FontWeight.SemiBold, Foreground = Ds.AccInk, VerticalAlignment = VerticalAlignment.Center });
        gs.Children.Add(FaIcon(Lang.En ? 0xf061 : 0xf060, 18, Ds.AccInk));
        var go = new Border { Height = 66, MinWidth = 210, CornerRadius = new CornerRadius(33), Background = Ds.AccGrad, Padding = new Thickness(40, 0), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 50, 0, 0), Child = new Panel { Children = { gs } } };
        gs.HorizontalAlignment = HorizontalAlignment.Center; gs.VerticalAlignment = VerticalAlignment.Center;
        KPress(go, () => next.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent))); p1.Children.Add(go);
        var pl = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 30, 0, 0), Spacing = 10 }; p1.Children.Add(pl); suGoLine = pl;
        pl.Children.Add(FaIcon(0xf11b, 17, ShText2));
        pl.Children.Add(new TextBlock { Text = Tr("يد التحكم تشتغل من الحين: تمشي بالأسهم وتختار بزر", "Your controller works already: move with the arrows and pick with"), FontSize = 17, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center });
        suGoKey = new Border { VerticalAlignment = VerticalAlignment.Center }; pl.Children.Add(suGoKey); suHintSet = "-"; SuHintKeys();
    }

    // ---------------- where, as the mockup su-where: the program's drive and the games' folder as cards with the free space and a bar;
    // "Choose another folder" under them. The path boxes stay (hidden): the cards fill them.
    StackPanel suWhere = null!;
    static string SuSize(long b) => b >= 1L << 40 ? Tr($"{Math.Round(b / (double)(1L << 40), 1)} تيرا", $"{Math.Round(b / (double)(1L << 40), 1)} TB") : Tr($"{b >> 30} جيجا", $"{b >> 30} GB");
    static List<DriveInfo> SuDrives()
    {
        bool Ok(DriveInfo d) { try { return d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable && d.TotalSize > 8L << 30; } catch { return false; } }
        var all = DriveInfo.GetDrives().Where(Ok);
        if (!OperatingSystem.IsWindows()) all = all.Where(d => d.RootDirectory.FullName is "/" or "/home" || System.Text.RegularExpressions.Regex.IsMatch(d.RootDirectory.FullName, "^/(run/media|media|mnt|var/run/media)/"));
        return all.ToList();
    }
    static string SuBase(DriveInfo d) { var r = d.RootDirectory.FullName; r = r.TrimEnd('/', '\\') + Path.DirectorySeparatorChar; return r == "/" || Home.StartsWith(r) || RealHome.StartsWith(r) ? Home : d.RootDirectory.FullName; }
    /// the home folder where it really is: Bazzite and other Fedora Atomic systems have /home as a link to /var/home, and the drive is listed as /var/home
    static readonly string RealHome = Real();
    static string Real()
    {
        try { if (!OperatingSystem.IsWindows() && Home.StartsWith("/home/") && Directory.ResolveLinkTarget("/home", true) is { } t) return t.FullName.TrimEnd('/') + Home[5..]; } catch { }
        return Home;
    }
    Border SuDriveCard(DriveInfo d, string? badge, bool on, Action press)
    {
        var dot = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = ShAcc, IsVisible = on, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var ring = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(3), BorderBrush = on ? ShAcc : ShText3, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center, Child = dot };
        var root = d.RootDirectory.FullName; bool sys = !OperatingSystem.IsWindows() && SuBase(d) == Home || OperatingSystem.IsWindows() && root.StartsWith(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:");
        string name = sys ? Tr("قرص الجهاز", "System drive") : (d.VolumeLabel is { Length: > 0 } vl && vl != root ? vl : Path.GetFileName(root.TrimEnd('/', '\\')) is { Length: > 0 } fn ? fn : Tr("القرص", "Drive"));
        long free = 0, total = 1; try { free = d.AvailableFreeSpace; total = Math.Max(1, d.TotalSize); } catch { }
        var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var hd = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 }; tx.Children.Add(hd);
        hd.Children.Add(new TextBlock { Text = name, FontSize = 21, FontWeight = FontWeight.SemiBold, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center });
        hd.Children.Add(new TextBlock { Text = "‎(" + root.TrimEnd('/', '\\') + (root == "/" ? "/" : "") + ")‎", FontSize = 17, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center });
        if (badge != null) hd.Children.Add(new Border { CornerRadius = new CornerRadius(10), Background = ShAccSoft, Padding = new Thickness(10, 2, 10, 3), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = badge, FontSize = 14, FontWeight = FontWeight.Medium, Foreground = ShAccW } });
        var used = (double)(total - free) / total;
        var track = new Grid { Width = 420, Height = 8, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0), ColumnDefinitions = new ColumnDefinitions($"{Math.Max(0.01, used)}*,{Math.Max(0.01, 1 - used)}*") };
        var tbg = new Border { CornerRadius = new CornerRadius(4), Background = ShGlass }; Grid.SetColumnSpan(tbg, 2); track.Children.Add(tbg);
        track.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = used > 0.9 ? P("#F0A040", "#C07010") : ShTeal });
        tx.Children.Add(track);
        var fr = new TextBlock { Text = Tr("فاضي ", "Free ") + SuSize(free), FontSize = 18, FontWeight = FontWeight.Medium, Foreground = ShText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 0, 0) };
        var dp = new DockPanel(); DockPanel.SetDock(ring, Dock.Left); dp.Children.Add(ring); DockPanel.SetDock(fr, Dock.Right); dp.Children.Add(fr); dp.Children.Add(tx);
        var card = new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(2), Padding = new Thickness(24, 12), MinHeight = 92, Margin = new Thickness(0, 0, 0, 12), Child = dp, Background = SuCard(on), BorderBrush = on ? ShAcc : ShLine };
        if (!on) KPress(card, press);
        return card;
    }
    static Border SuLink(string text, Action a)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        sp.Children.Add(FaIcon(0xf07c, 15, ShAccW)); sp.Children.Add(new TextBlock { Text = text, FontSize = 17, FontWeight = FontWeight.Medium, Foreground = ShAccW, VerticalAlignment = VerticalAlignment.Center });
        var b = new Border { Child = sp, Padding = new Thickness(4, 6), Margin = new Thickness(0, 0, 0, 26), HorizontalAlignment = HorizontalAlignment.Left, Background = Brushes.Transparent };
        KPress(b, a); return b;
    }
    void SuWhere()
    {
        var pw = (StackPanel)pWhere;
        // the old parts the cards stand for: the numbered titles, the path rows, the free space and the "another drive" line
        foreach (var c in pw.Children.ToList())
            if (c is TextBlock t && (t.Text?.StartsWith("١.") == true || t.Text?.StartsWith("٢.") == true || t.Text?.StartsWith("1. ") == true || t.Text?.StartsWith("2. ") == true)) t.IsVisible = false;
        ((Control)rootBox.Parent!).IsVisible = false; ((Control)gamesBox.Parent!).IsVisible = false; spaceText.IsVisible = false; gamesNote.IsVisible = false;
        if (otherRow != null) { otherRow.IsVisible = false; otherRow.PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty && otherRow.IsVisible) otherRow.IsVisible = false; }; }
        foreach (var c in pw.Children.OfType<TextBlock>()) if (c == biosTitle) { c.FontSize = 22; c.Foreground = ShText; c.Margin = new Thickness(0, 18, 0, 8); }
        suWhere = new StackPanel(); pw.Children.Insert(2, suWhere);
        rootBox.TextChanged += (_, _) => Dispatcher.UIThread.Post(SuShowWhere); gamesBox.TextChanged += (_, _) => Dispatcher.UIThread.Post(SuShowWhere);
        SuShowWhere();
    }
    bool suSpaceMoved; string? suSpaceFrom;
    string SuDefRoot => Path.Combine(WinDrive ?? Home, "Emulation");   // (the folder the setup suggests, SetupWindow.cs)   // (too little room on the drive suggested: moved once to the roomiest, and from where)
    void SuShowWhere()
    {
        suWhere.Children.Clear();
        var r = rootBox.Text?.Trim() ?? ""; var g = gamesBox.Text?.Trim() ?? "";
        var drives = SuDrives(); DriveInfo? Of(string path) { try { return Paths.Disk(path) ?? (OperatingSystem.IsWindows() && Path.GetPathRoot(path) is { Length: > 0 } pr ? new DriveInfo(pr) : null); } catch { return null; } }
        var dr = Of(r);
        // too little room where the program goes (as the mockup: what it needs, what is there, the drive picked for it instead, check again)
        long Free(DriveInfo d) { try { return Environment.GetEnvironmentVariable("OASIS_FAKE_FREE_GB") is { } fk && d.RootDirectory.FullName == Path.GetPathRoot(Environment.SystemDirectory) ? (long)(double.Parse(fk, System.Globalization.CultureInfo.InvariantCulture) * (1L << 30)) : d.AvailableFreeSpace; } catch { return 0; } }
        const long roomy = 20L << 30;   // (Install.ps1's warning too: under 20 GB)
        var big = drives.Where(d => Free(d) >= roomy).OrderByDescending(Free).FirstOrDefault();
        if (dr != null && Free(dr) < roomy && !settings && !suSpaceMoved && big != null && big.RootDirectory.FullName != dr.RootDirectory.FullName && r.TrimEnd('\\', '/') == SuDefRoot.TrimEnd('\\', '/'))
        { suSpaceMoved = true; suSpaceFrom = dr.RootDirectory.FullName.TrimEnd('\\', '/', ':'); rootBox.Text = Path.Combine(SuBase(big), "Emulation"); return; }   // (its TextChanged shows the page again)
        if (dr != null && (Free(dr) < roomy || suSpaceFrom != null))
        {
            bool still = Free(dr) < roomy; var from = suSpaceFrom ?? dr.RootDirectory.FullName.TrimEnd('\\', '/', ':');
            var fromDrive = drives.FirstOrDefault(d => d.RootDirectory.FullName.TrimEnd('\\', '/', ':') == from);
            string have = SuSize(fromDrive != null ? Free(fromDrive) : Free(dr)), dn = dr.RootDirectory.FullName.TrimEnd('\\', '/');
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            tx.Children.Add(new TextBlock { Text = Tr($"القرص {from} ما فيه مكان كافي", $"Drive {from} doesn't have enough room") + L, FontSize = 21, FontWeight = FontWeight.SemiBold, Foreground = ShText });
            tx.Children.Add(new TextBlock { Text = (still
                ? Tr($"البرنامج يحتاج تقريباً 6 جيجا، والألعاب أكثر، وفيه {have} بس. اختر قرص ثاني تحت، أو فضّي مكان واضغط «افحص مرة ثانية».", $"The program needs about 6 GB, the games more, and there is only {have}. Pick another drive below, or free up room and press \"Check again\".")
                : Tr($"البرنامج يحتاج تقريباً 6 جيجا، وفيه {have} بس. اخترنا لك القرص ({dn}) بداله، وكل شي يشتغل نفس الشي. لو تبيه على {from}، فضّي فيه مكان واضغط «افحص مرة ثانية».", $"The program needs about 6 GB and there is only {have}. We picked drive ({dn}) instead, and everything works the same. To keep it on {from}, free up room there and press \"Check again\".")) + L,
                FontSize = 17, Foreground = ShText2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), LineHeight = 27 });
            var warn = FaIcon(0xf071, 26, P("#F0A040", "#C07010")); warn.Margin = new Thickness(0, 0, 18, 0);
            var again = KChip(0xf2f9, Tr("افحص مرة ثانية", "Check again"), () => { if (suSpaceFrom != null && fromDrive != null && Free(fromDrive) >= roomy) { rootBox.Text = Path.Combine(SuBase(fromDrive), "Emulation"); suSpaceFrom = null; } else SuShowWhere(); });
            again.VerticalAlignment = VerticalAlignment.Center; again.Margin = new Thickness(20, 0, 0, 0);
            var dpw = new DockPanel(); DockPanel.SetDock(warn, Dock.Left); dpw.Children.Add(warn); DockPanel.SetDock(again, Dock.Right); dpw.Children.Add(again); dpw.Children.Add(tx);
            suWhere.Children.Add(new Border { CornerRadius = new CornerRadius(18), Background = P("#1FF0A040", "#14C07010"), BorderBrush = P("#80F0A040", "#80C07010"), BorderThickness = new Thickness(1), Padding = new Thickness(26, 18), Margin = new Thickness(0, 0, 0, 22), Child = dpw });
        }
        suWhere.Children.Add(new TextBlock { Text = Tr("البرنامج", "The program"), FontSize = 22, FontWeight = FontWeight.Medium, Foreground = ShText, Margin = new Thickness(0, 0, 0, 12) });
        // the system drive, the one picked, the one with the most room: three at most
        var show = new List<DriveInfo>();
        void Add(DriveInfo? d) { if (d != null && show.Count < 3 && !show.Any(x => x.RootDirectory.FullName == d.RootDirectory.FullName)) show.Add(d); }
        Add(dr); Add(drives.FirstOrDefault(d => d.RootDirectory.FullName is "/" || OperatingSystem.IsWindows() && d.RootDirectory.FullName.StartsWith(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:")));
        foreach (var d in drives.OrderByDescending(d => { try { return d.AvailableFreeSpace; } catch { return 0; } })) Add(d);
        var best = drives.OrderByDescending(d => { try { return d.AvailableFreeSpace; } catch { return 0; } }).FirstOrDefault();
        foreach (var d in show)
        {
            bool on = dr != null && d.RootDirectory.FullName == dr.RootDirectory.FullName;
            var dd = d; var pc = SuDriveCard(d, d == best && drives.Count > 1 ? Tr("فيه أكثر مساحة", "Most room") : null, on, () => rootBox.Text = Path.Combine(SuBase(dd), "Emulation"));
            if (on && r != "") SuPathLine(pc, r);   // (the folder picked, as the games' card shows its own)
            suWhere.Children.Add(pc);
        }
        if (dr == null && r != "") suWhere.Children.Add(new TextBlock { Text = "‎" + r, FontSize = 16, Foreground = ShText2, Margin = new Thickness(0, 0, 0, 10) });
        suWhere.Children.Add(SuLink(Tr("اختر مجلد ثاني للبرنامج", "Choose another folder for the program"), async () => { var f = await PickFolder(rootBox.Text); if (f != null) rootBox.Text = f; }));
        // your games: the folder picked (with the games found in it), another drive with more room, another folder
        suWhere.Children.Add(new TextBlock { Text = Tr("ألعابك", "Your games"), FontSize = 22, FontWeight = FontWeight.Medium, Foreground = ShText, Margin = new Thickness(0, 0, 0, 12) });
        var dg = Of(g);
        int n = 0; try { if (Directory.Exists(g)) n = SuGamesIn(g); } catch { }
        if (dg != null)
        {
            var c = SuDriveCard(dg, n > 0 ? Tr($"لقينا فيه {Lang.Games(n)}", $"{Lang.Games(n)} found") : null, true, () => { });
            SuPathLine(c, g);
            suWhere.Children.Add(c);
        }
        if (OtherDrive(r) is { } od && (dg == null || !g.StartsWith(od.path)))
            if (drives.FirstOrDefault(d => d.RootDirectory.FullName.TrimEnd('/', '\\') == od.path.TrimEnd('/', '\\')) is { } odd) suWhere.Children.Add(SuDriveCard(odd, Tr("أحسن للألعاب", "Better for games"), false, () => gamesBox.Text = Path.Combine(od.path, "Games")));
        suWhere.Children.Add(SuLink(Tr("اختر مجلد ثاني للألعاب", "Choose another folder for the games"), async () => { var f = await PickFolder(gamesBox.Text); if (f != null) gamesBox.Text = f; }));
    }
    /// a drive's card: the folder on it, a small line under its name
    void SuPathLine(Border c, string path)
    {
        if (c.Child is DockPanel dp && dp.Children.OfType<StackPanel>().LastOrDefault() is { } tx) tx.Children.Add(new TextBlock { Text = "‎" + path, FontSize = 15, Foreground = ShText3, Margin = new Thickness(0, 6, 0, 0) });
    }
    /// games in a games folder: the files in each system's folder (not the notes beside them)
    int SuGamesIn(string g)
    {
        int n = 0;
        foreach (var s in AllSystems) { var f = Path.Combine(g, (string)s["folder"]!); if (Directory.Exists(f)) n += SuCount(f); }
        return n;
    }
    static int SuCount(string f)
    {
        bool mega = Path.GetFileName(f).Equals("Genesis", StringComparison.OrdinalIgnoreCase);   // (.md: a Mega Drive game there, a note anywhere else)
        try { return Directory.EnumerateFileSystemEntries(f).Count(x => !Path.GetFileName(x).StartsWith('.') && !x.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) && (!x.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || mega && !Path.GetFileName(x).StartsWith("readme", StringComparison.OrdinalIgnoreCase))); } catch { return 0; }
    }

    // ---------------- systems, as the mockup su-systems: a tile per system with its logo and how many games, the picked ones marked
    readonly Dictionary<string, (Border tile, Panel dash, Border mark, TextBlock count)> suTiles = new();
    StackPanel suSys = null!;
    static Avalonia.Media.Imaging.Bitmap? SuLogo(string id)
    {
        var look = Ui.Day ? "desert-light" : "desert";
        foreach (var b in new[] { Environment.GetEnvironmentVariable("OASIS_PAYLOAD") ?? "", WinSetup.Payload ?? "", Path.Combine(AppContext.BaseDirectory, "payload"), Path.Combine(AppContext.BaseDirectory, "..", "payload"), Paths.Root })
            if (b != "") { var f = Path.Combine(b, "Tools", "Themes", look, "logos", id + ".png"); if (File.Exists(f)) return new(f); }
        using var s = ThemeFiles.Open($"{look}/logos/{id}.png"); return s == null ? null : new(s);   // (Linux: inside this program)
    }
    void SuSystems()
    {
        var p = (StackPanel)pSys;
        foreach (var c in p.Children.ToList())
        {
            if (c is TextBlock t && t.Foreground == Sand && t.FontSize >= 17) t.IsVisible = false;
            if (c is WrapPanel w && w.Children.OfType<Border>().Any(b => sysTiles.ContainsValue(b))) w.IsVisible = false;
        }
        suSys = new StackPanel { Margin = new Thickness(0, 4, 0, 8) };
        p.Children.Insert(Math.Min(4, p.Children.Count), suSys);
        foreach (var x in p.Children.OfType<TextBlock>()) if (x.FontSize < 16) x.FontSize = 16;
        // the line on what is downloaded, as the mockup's card: its size, an icon before it
        if (dlText != null) { dlText.FontSize = 18; dlText.Foreground = ShText2; dlText.LineHeight = 28; if (dlText.Parent?.Parent is Border db) db.Padding = new Thickness(24, 14); }
        // the boxes under the tiles in the cards' look; "I want to choose myself" as a switch at the end of a line
        foreach (var b in p.Children.OfType<Border>()) if (b.Background == Box) { b.Background = SuCard(true); b.BorderBrush = ShLine; b.BorderThickness = new Thickness(1); b.CornerRadius = new CornerRadius(18); b.Padding = new Thickness(24, 18); }
        foreach (var sp in p.Children.OfType<Border>().Select(b => b.Child).OfType<StackPanel>())
        {
            var ts = sp.Children.OfType<TextBlock>().ToList(); var cb = sp.Children.OfType<CheckBox>().FirstOrDefault(); if (cb == null) continue;
            if (ts.Count > 0) { ts[0].FontSize = 22; ts[0].Foreground = ShText; ts[0].FontWeight = FontWeight.Medium; } if (ts.Count > 1) { ts[1].FontSize = 16; ts[1].Foreground = ShText2; }
            int i = sp.Children.IndexOf(cb); sp.Children.Remove(cb); cb.Content = null;
            var row = new DockPanel { Margin = new Thickness(0, 14, 0, 0) }; var sw = KSwitch(cb); sw.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(sw, Dock.Right); row.Children.Add(sw);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; row.Children.Add(tx);
            tx.Children.Add(new TextBlock { Text = Tr("أبي أختار بنفسي", "I want to choose myself"), FontSize = 18, FontWeight = FontWeight.Medium, Foreground = ShText });
            tx.Children.Add(KSmall(Tr("للمتقدمين: الدقة وشكل الصورة وكل محاكي والإضافات", "Advanced: resolution, picture, each emulator and the extras")));
            sp.Children.Insert(i, row);
        }
        gamesBox.TextChanged += (_, _) => Dispatcher.UIThread.Post(SuFillSystems);
        SuFillSystems();
    }
    void SuFillSystems()
    {
        suSys.Children.Clear(); suTiles.Clear();
        var g = gamesBox.Text?.Trim() ?? ""; var order = sysTiles.Keys.ToList();
        var list = AllSystems.Where(s => sysTiles.ContainsKey((string)s["id"]!)).Select(s => (s, n: Directory.Exists(g) ? SuCount(Path.Combine(g, (string)s["folder"]!)) : 0))
            .OrderByDescending(x => x.n).ThenBy(x => order.IndexOf((string)x.s["id"]!)).ToList();
        // as the mockup: the systems with games (or picked) as big tiles, four a row; the rest smaller under "Other systems"
        var main = list.Where(x => x.n > 0 || sysOn.GetValueOrDefault((string)x.s["id"]!)).ToList();
        var rest = list.Except(main).ToList();
        if (main.Count == 0) { main = rest; rest = new(); }
        var bigGrid = new UniformGrid { Columns = main.Count <= 8 ? 4 : 5, Margin = new Thickness(0, 0, -14, 0) }; suSys.Children.Add(bigGrid);
        UniformGrid? smallGrid = null;
        if (rest.Count > 0)
        {
            suSys.Children.Add(new TextBlock { Text = Tr("أجهزة ثانية", "Other systems"), FontSize = 22, FontWeight = FontWeight.Medium, Foreground = ShText, Margin = new Thickness(0, 18, 0, 4) });
            suSys.Children.Add(new TextBlock { Text = Tr("ما لقينا لها ألعاب. اضغط على أي جهاز تبي تضيفه.", "No games found for them. Press any system you want to add.") + L, FontSize = 17, Foreground = ShText2, Margin = new Thickness(0, 0, 0, 12) });
            smallGrid = new UniformGrid { Columns = 6, Margin = new Thickness(0, 0, -12, 0) }; suSys.Children.Add(smallGrid);
        }
        foreach (var (s, n) in main.Select(x => (x.s, x.n, big: true)).Concat(rest.Select(x => (x.s, x.n, big: false))).Select(x => (x.s, x.n)).ToList())
        {
            bool big = main.Any(m => m.s == s);
            var id = (string)s["id"]!;
            var g2 = new Grid();
            var dash = new Panel { IsVisible = false, Margin = new Thickness(-16, -12) };   // (unpicked: a dashed frame)
            dash.Children.Add(new Avalonia.Controls.Shapes.Rectangle { RadiusX = 16, RadiusY = 16, StrokeThickness = 2, Stroke = P("#40FFFFFF", "#40000000"), StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 3 } });
            g2.Children.Add(dash);
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            Control logo;
            double lh = big ? 30 : 22, lw = big ? (bigGrid.Columns == 4 ? 230 : 180) : 140;
            if (SuLogo(id) is { } bmp) { logo = new Image { FlowDirection = FlowDirection.LeftToRight, Height = lh, Width = Math.Min(lw, lh * bmp.Size.Width / bmp.Size.Height), Source = Ds.Tint(bmp, Ds.ColorOf(ShText)) ?? bmp, Stretch = Stretch.Uniform }; RenderOptions.SetBitmapInterpolationMode(logo, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality); }
            else logo = new TextBlock { Text = (string)s["name"]! + L, FontSize = big ? 20 : 17, FontWeight = FontWeight.Medium, Foreground = ShText, TextTrimming = TextTrimming.CharacterEllipsis };
            logo.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(logo);
            var cnt = new TextBlock { FontSize = big ? 18 : 15, Foreground = ShText2, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, big ? 18 : 8, 0, 0) }; sp.Children.Add(cnt);
            g2.Children.Add(sp);
            var mark = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = ShAcc, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-2, 0, 0, 0), Child = FaIcon(0xf00c, 12, ShAccT) };
            g2.Children.Add(mark);
            var tile = new Border { Height = big ? 148 : 92, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2), Padding = new Thickness(14, 10), Margin = new Thickness(0, 0, big ? 14 : 12, big ? 14 : 12), Child = g2 };
            ToolTip.SetTip(tile, (string)s["name"]! + L);
            KPress(tile, () => SetTile(id, !sysOn[id]));
            suTiles[id] = (tile, dash, mark, cnt); (big ? bigGrid : smallGrid!).Children.Add(tile);
            SuPaintTile(id, n);
        }
    }
    void SuPaintTile(string id, int n = -1)
    {
        if (!suTiles.TryGetValue(id, out var t)) return;
        bool on = sysOn.GetValueOrDefault(id);
        if (n >= 0) t.count.Tag = n; n = t.count.Tag is int k ? k : 0;
        t.tile.Background = on ? P("#B3181B22", "#FFFFFFFF") : P("#40181B22", "#66FFFFFF"); t.tile.BorderBrush = on ? P("#80FFB062", "#80D2711A") : P("#33FFFFFF", "#33000000");
        t.tile.BorderThickness = new Thickness(on ? 2 : 0); t.dash.IsVisible = !on;
        t.mark.IsVisible = on; t.tile.Opacity = on ? 1 : 0.7;
        t.count.Text = (n > 0 ? Lang.Games(n) : Tr("ما فيه ألعاب", "No games")) + (on ? "" : Tr(" · مو مختار", " · not picked"));
    }

    // ---------------- saves, as the mockup su-4-saves: where they are kept as cards with a round mark; the radio buttons stay (hidden)
    void SuSaves()
    {
        var ps = (StackPanel)pSaves;
        var clouds = new[] { ("OneDrive", "OneDrive"), ("GoogleDrive", "Google Drive"), ("Dropbox", "Dropbox") };
        foreach (var (k, r) in saveRadios.ToList())
        {
            if (r.Parent is not Panel host) continue;
            if (k is "GoogleDrive" or "Dropbox") { r.IsVisible = false; continue; }
            if (k == "OneDrive")
            {
                // the cloud as one card, as the mockup draws it: "In the cloud", and when it is the one, its three services as small
                // choices in it (each still its own radio button: each signs in its own way)
                var pills = new WrapPanel { Margin = T("0,10,0,0") };
                var cc = SuChoice(new StackPanel(), Tr("في السحابة", "In the cloud"), Tr("نفس ملفات الحفظ في كل أجهزتك: ترتفع بعد كل لعبة، وترجع لك حتى لو غيّرت الجهاز.", "The same saves on all your devices: uploaded after each game, and yours again even on a new PC."), false, null,
                    () => { if (!clouds.Any(c => saveRadios[c.Item1].IsChecked == true)) saveRadios["OneDrive"].IsChecked = true; }, 84);
                ((Panel)cc.Parent!).Children.Remove(cc); host.Children.Insert(host.Children.IndexOf(r), cc);
                if (cc.Child is DockPanel cdp && cdp.Children.OfType<StackPanel>().FirstOrDefault() is { } ctx) ctx.Children.Add(pills);
                var pb = new Dictionary<string, Border>();
                foreach (var (ck, cn) in clouds)
                {
                    var b = new Border { CornerRadius = new CornerRadius(19), BorderThickness = new Thickness(1), Padding = T("18,7,18,7"), Margin = T("0,4,10,0"), Child = new TextBlock { Text = cn, FontSize = 17, Foreground = ShText } };
                    var key = ck; KPress(b, () => saveRadios[key].IsChecked = true); pills.Children.Add(b); pb[ck] = b;
                }
                void Paint()
                {
                    var on = clouds.Select(c => c.Item1).FirstOrDefault(c => saveRadios[c].IsChecked == true);
                    SuPaint(cc, on != null); pills.IsVisible = on != null;
                    foreach (var (ck, b) in pb) { bool sel = ck == on; b.Background = sel ? P("#262CC4B3", "#1C11998A") : ShGlass; b.BorderBrush = sel ? Brushes.Transparent : ShLine; if (b.Child is TextBlock tb) { tb.Foreground = sel ? ShTeal : ShText; tb.FontWeight = sel ? FontWeight.Medium : FontWeight.Normal; } }
                }
                foreach (var (ck, _) in clouds) saveRadios[ck].IsCheckedChanged += (_, _) => Paint();
                r.IsVisible = false; Paint(); continue;
            }
            var txt = (r.Content as TextBlock)?.Text?.Replace(L, "") ?? r.Content as string ?? "";
            int i = txt.IndexOf(':'); if (i < 0) i = txt.IndexOf('،');
            var title = i > 0 ? txt[..i].Trim() : txt; var sub = i > 0 ? txt[(i + 1)..].Trim() : "";
            if (k == "None" && sub == "") sub = Tr("في مجلد Oasis Play، وتقدر تغيّرها بعدين من الإعدادات.", "In the Oasis Play folder. You can change it later in Settings.");
            var card = SuChoice(new StackPanel(), title, sub, r.IsChecked == true, k == "None" ? Tr("موصى به", "Recommended") : null, () => r.IsChecked = true, 84);
            ((Panel)card.Parent!).Children.Remove(card); host.Children.Insert(host.Children.IndexOf(r), card); r.IsVisible = false;
            r.IsCheckedChanged += (_, _) => SuPaint(card, r.IsChecked == true);
        }
        foreach (var b in ps.Children.OfType<Border>()) if (b.Background == Box || b.CornerRadius.TopLeft == 10) { b.Background = SuCard(true); b.BorderBrush = ShLine; b.BorderThickness = new Thickness(1); b.CornerRadius = new CornerRadius(18); b.Padding = new Thickness(24, 18); }
        // its buttons (Check now, See them, Look in another folder) as the kit's glass pills, as Windows draws them
        // (a class with its own style, added after the theme's: the theme's button style is on the template, over the button's own colours)
        foreach (var state in new[] { "", ":pointerover", ":pressed" })
        {
            var st = new Style(x => { var b = x.OfType<Button>().Class("kpill"); if (state != "") b = b.Class(state); return b.Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"); });
            st.Setters.Add(new Setter(ContentPresenter.BackgroundProperty, state == "" ? ShGlass : ShAccSoft));
            st.Setters.Add(new Setter(ContentPresenter.BorderBrushProperty, ShLine));
            st.Setters.Add(new Setter(ContentPresenter.ForegroundProperty, ShText));
            Styles.Add(st);
        }
        foreach (var b in Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(ps).OfType<Button>()) { if (b.Classes.Contains("main") || b.Classes.Contains("link")) continue; b.Classes.Add("kpill"); b.BorderThickness = new Thickness(1); b.CornerRadius = new CornerRadius(22); b.FontSize = 16; b.Padding = T("20,8,20,8"); }
    }

    // ---------------- install: ready (the summary as rows), installing (as su-installing: how far, the bar, the seven steps),
    // done (as su-done: a mark, games / systems / minutes as tiles). The old parts still say it all; a timer draws them in the new look.
    TextBlock suEndSub = null!, suPct = null!, suNow = null!, suStepOf = null!; Border suProg = null!, suDoneMark = null!, suLogChip = null!; Grid suTrack = null!;
    StackPanel suSum = null!; UniformGrid suEndTiles = null!; Border suSumCard = null!; bool suLogOpen; DateTime? suT0;
    readonly List<(Border mk, TextBlock t)> suInstRows = new();
    void SuEnd()
    {
        var pz = (StackPanel)pEnd;
        suEndSub = new TextBlock { Text = Tr("تقدر تستخدم جهازك عادي وهو يشتغل. لا تطفّي الجهاز.", "You can use your PC as usual while it works. Do not turn it off."), FontSize = 19, Foreground = ShText2, Margin = new Thickness(0, 0, 0, 26), IsVisible = false, TextWrapping = TextWrapping.Wrap };
        pz.Children.Insert(pz.Children.IndexOf(endTitle) + 1, suEndSub);
        suDoneMark = new Border { Width = 76, Height = 76, CornerRadius = new CornerRadius(38), Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 22), IsVisible = false, Child = FaIcon(0xf00c, 30, ShAcc) };
        pz.Children.Insert(pz.Children.IndexOf(endTitle), suDoneMark);
        // no internet (the mockup's banner): before the install and while it downloads; "Try now" looks again
        var otx = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        otx.Children.Add(new TextBlock { Text = Tr("انقطع الإنترنت", "The internet is off"), FontSize = 21, FontWeight = FontWeight.SemiBold, Foreground = ShText });
        suOffText = new TextBlock { FontSize = 17, Foreground = ShText2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), LineHeight = 27 }; otx.Children.Add(suOffText);
        var wifi = FaIcon(0xf1eb, 26, ShAcc); wifi.Margin = new Thickness(0, 0, 18, 0);
        var retry = KChip(0xf2f9, Tr("جرّب الحين", "Try now"), () => { suNetAt = DateTime.MinValue; SuEndUpdate(); }); retry.VerticalAlignment = VerticalAlignment.Center; retry.Margin = new Thickness(20, 0, 0, 0);
        var odp = new DockPanel(); DockPanel.SetDock(wifi, Dock.Left); odp.Children.Add(wifi); DockPanel.SetDock(retry, Dock.Right); odp.Children.Add(retry); odp.Children.Add(otx);
        suOffline = new Border { CornerRadius = new CornerRadius(18), Background = P("#1FF0A040", "#14C07010"), BorderBrush = P("#80F0A040", "#80C07010"), BorderThickness = new Thickness(1), Padding = new Thickness(26, 18), Margin = new Thickness(0, 0, 0, 22), Child = odp, IsVisible = false };
        pz.Children.Insert(pz.Children.IndexOf(endTitle) + 2, suOffline);
        // ready: the summary's lines as rows
        suSumCard = (Border)summary.Parent!.Parent!; suSumCard.Background = SuCard(true); suSumCard.BorderBrush = ShLine; suSumCard.BorderThickness = new Thickness(1); suSumCard.CornerRadius = new CornerRadius(18); suSumCard.Padding = new Thickness(28, 10, 28, 16);
        suSum = new StackPanel(); ((Panel)summary.Parent!).Children.Insert(0, suSum); summary.IsVisible = false;
        // installing
        var spP = new StackPanel();
        suProg = new Border { Background = SuCard(true), BorderBrush = ShLine, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(20), Padding = new Thickness(32, 26, 32, 24), IsVisible = false, Child = spP };
        pz.Children.Insert(pz.Children.IndexOf(suEndSub) + 1, suProg);
        var head = new DockPanel(); spP.Children.Add(head);
        suStepOf = new TextBlock { FontSize = 18, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 10) }; DockPanel.SetDock(suStepOf, Dock.Right); head.Children.Add(suStepOf);
        var hp = new StackPanel { Orientation = Orientation.Horizontal }; head.Children.Add(hp);
        suPct = new TextBlock { Text = "0%", FontSize = 64, FontWeight = FontWeight.SemiBold, Foreground = ShAccW, FlowDirection = FlowDirection.LeftToRight }; hp.Children.Add(suPct);
        suNow = new TextBlock { FontSize = 18, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(18, 0, 0, 16), MaxWidth = 700, TextTrimming = TextTrimming.CharacterEllipsis }; hp.Children.Add(suNow);
        suTrack = new Grid { Height = 10, Margin = new Thickness(0, 6, 0, 18), ColumnDefinitions = new ColumnDefinitions("0.01*,100*") };
        var tbg = new Border { CornerRadius = new CornerRadius(5), Background = ShGlass }; Grid.SetColumnSpan(tbg, 2); suTrack.Children.Add(tbg);
        suTrack.Children.Add(new Border { CornerRadius = new CornerRadius(5), Background = ShAcc }); spP.Children.Add(suTrack);
        foreach (var nm in new[] { Tr("نتأكد من الجهاز", "Checking this PC"), Tr("ننسخ الإعدادات والأدوات", "Copying the settings and tools"), Tr("نربط مجلد الألعاب", "Linking the games folder"), Tr("مجلدات ملفات النظام (BIOS)", "The BIOS folders"),
            Tr("ننزّل المحاكيات", "Downloading the emulators"), Tr("نجهّز الجهاز", "Setting up this PC"), Tr("نجهّز قائمة الألعاب", "Preparing the game list") })
        {
            var row = new DockPanel { Margin = new Thickness(0, 7) };
            var mk = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2), Margin = new Thickness(0, 0, 16, 0) }; DockPanel.SetDock(mk, Dock.Left); row.Children.Add(mk);
            var t = new TextBlock { Text = nm, FontSize = 19, Foreground = ShText2, VerticalAlignment = VerticalAlignment.Center }; row.Children.Add(t); spP.Children.Add(row); suInstRows.Add((mk, t));
        }
        // done: three tiles
        suEndTiles = new UniformGrid { Columns = 3, Margin = new Thickness(0, 8, -14, 8), IsVisible = false }; pz.Children.Insert(pz.Children.IndexOf(suProg) + 1, suEndTiles);
        addGames.Background = SuCard(true); addGames.BorderBrush = ShLine; addGames.BorderThickness = new Thickness(1); addGames.CornerRadius = new CornerRadius(18); addGames.Padding = new Thickness(24, 18);
        // the install's log: closed (the mockups have none), one press shows it
        suLogChip = KChip(0xf03a, Tr("التفاصيل", "Details"), () => { suLogOpen = !suLogOpen; logBox.IsVisible = suLogOpen; });
        suLogChip.HorizontalAlignment = HorizontalAlignment.Left; suLogChip.Margin = new Thickness(0, 14, 0, 10); suLogChip.IsVisible = false; pz.Children.Insert(pz.Children.IndexOf(logBox), suLogChip);
        foreach (var x in pz.Children.OfType<TextBlock>()) if (x.FontSize < 16) x.FontSize = 16;
    }
    void SuSummary()
    {
        suSum.Children.Clear(); bool first = true;
        foreach (var ln0 in (summary.Text ?? "").Split('\n'))
        {
            var ln = ln0.Replace(L, "").Trim(); if (ln == "") continue;
            int i = ln.IndexOf(':'); var k = i > 0 && i < 40 ? ln[..i].Trim() : ""; var v = i > 0 && i < 40 ? ln[(i + 1)..].Trim() : ln;
            var row = new DockPanel();
            var kt = new TextBlock { Text = k, FontSize = 18, Foreground = ShText2, Width = 190, VerticalAlignment = VerticalAlignment.Top, TextWrapping = TextWrapping.Wrap }; DockPanel.SetDock(kt, Dock.Left); row.Children.Add(kt);
            row.Children.Add(new TextBlock { Text = (v.StartsWith('/') || v.Length > 1 && v[1] == ':' ? "‎" : "") + v, FontSize = 18, FontWeight = FontWeight.Medium, Foreground = ShText, TextWrapping = TextWrapping.Wrap });
            suSum.Children.Add(new Border { BorderBrush = ShLine, BorderThickness = first ? new Thickness(0) : new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 14), Child = row }); first = false;
        }
    }
    Border suOffline = null!; TextBlock suOffText = null!; DateTime suNetAt; bool suNetOk = true;
    /// the internet there (a test: OASIS_FAKE_OFFLINE=1), looked at every 3 seconds at most
    bool SuOnline()
    {
        if (DateTime.Now < suNetAt) return suNetOk;
        suNetAt = DateTime.Now.AddSeconds(3);
        suNetOk = Environment.GetEnvironmentVariable("OASIS_FAKE_OFFLINE") != "1" && System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable();
        return suNetOk;
    }
    void SuEndUpdate()
    {
        if (suParts.Count == 0 || pages[at] != pEnd) return;
        bool inst = barRow.IsVisible && !finished, done = finished;
        bool off = !done && !settings && !SuOnline(); suOffline.IsVisible = off;
        if (off) suOffText.Text = (inst
            ? Tr("التنزيل يحتاج الإنترنت. رجّع الاتصال واضغط «جرّب الحين». لو وقف التثبيت بخطأ، شغّل برنامج التثبيت مرة ثانية واختر «تحديث وإصلاح»: ما يضيع شي من اللي نزل.", "The download needs the internet. Connect again and press \"Try now\". If the install stops with an error, run the setup again and choose \"Update and repair\": nothing already downloaded is lost.")
            : Tr("التثبيت ينزّل المحاكيات من مواقعها. وصّل الإنترنت قبل ما تضغط «ثبّت»، وبعدها اضغط «جرّب الحين».", "The install downloads the emulators from their sites. Connect to the internet before you press \"Install\", then press \"Try now\".")) + L;
        if (inst && suT0 == null) suT0 = DateTime.Now;
        suSumCard.IsVisible = !(inst || done); suEndSub.IsVisible = inst; suProg.IsVisible = inst; barRow.Opacity = 0; barRow.Height = 0;
        suDoneMark.IsVisible = done; suEndTiles.IsVisible = done;
        // done, as the mockup: the page in one narrower column, a bigger mark, one line on where Oasis Play is, the folder card under the tiles
        ((StackPanel)pEnd).MaxWidth = done ? 860 : double.PositiveInfinity; ((StackPanel)pEnd).HorizontalAlignment = done ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;   // (Left: the start side, mirrored in Arabic)
        if (done) { suDoneMark.Width = suDoneMark.Height = 120; suDoneMark.CornerRadius = new CornerRadius(60); suDoneMark.Child = FaIcon(0xf00c, 46, ShAcc); suDoneMark.HorizontalAlignment = HorizontalAlignment.Left; suDoneMark.Background = P("#2EFFB062", "#1FD2711A"); suDoneMark.BorderThickness = new Thickness(0); endTitle.FontSize = 54; }
        foreach (var c in ((StackPanel)pEnd).Children.OfType<TextBlock>()) if (c != endTitle && c != suEndSub && c != status && (c.Text?.Contains("يد التحكم") == true || c.Text?.StartsWith("Controller") == true)) c.IsVisible = !inst && !done;
        if (inst || done) { if (!suLogOpen) logBox.IsVisible = false; suLogChip.IsVisible = true; } else suLogChip.IsVisible = false;
        if (done && !instFailed && !FromGames) { back.IsVisible = true; back.IsEnabled = true; back.Content = Tr("اقفل", "Close"); SuSideOnly(); suHintSet = "-"; SuHintKeys(); }
        else if (done) { back.IsVisible = false; SuSideOnly(); }
        status.IsVisible = !inst; status.FontSize = 18; status.FontWeight = FontWeight.Normal; status.Foreground = ShText2;
        if (inst)
        {
            int v = (int)instBar.Value; suPct.Text = v + "%"; suTrack.ColumnDefinitions[0].Width = new GridLength(Math.Max(0.01, v), GridUnitType.Star); suTrack.ColumnDefinitions[1].Width = new GridLength(Math.Max(0.01, 100 - v), GridUnitType.Star);
            var st = (status.Text ?? "").Replace(L, ""); int n = 0;
            var m = System.Text.RegularExpressions.Regex.Match(st, @"(\d+)\s*(?:من|of)\s*\d+"); if (m.Success) n = int.Parse(m.Groups[1].Value);
            suStepOf.Text = n > 0 ? Tr($"الخطوة {n} من 7", $"Step {n} of 7") : "";
            var what = st.Split('\n')[0]; var ci = what.IndexOf(':'); suNow.Text = (ci > 0 ? what[(ci + 1)..] : "").Trim();
            for (int i = 0; i < suInstRows.Count; i++)
            {
                var (mk, t) = suInstRows[i]; var s = i + 1 < n ? "done" : i + 1 == n ? "now" : "wait";
                mk.BorderBrush = s == "done" ? ShTeal : s == "now" ? ShAcc : ShText3; mk.Background = s == "done" ? P("#262CC4B3", "#1F11998A") : Brushes.Transparent;
                mk.Child = s == "done" ? FaIcon(0xf00c, 12, ShTeal) : s == "now" ? new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = ShAcc } : null;
                t.Foreground = s == "wait" ? ShText3 : ShText; t.FontWeight = s == "now" ? FontWeight.Medium : FontWeight.Normal;
            }
        }
        if (done && suEndTiles.Children.Count == 0)
        {
            var ids = Chosen(); var g = gamesBox.Text?.Trim() ?? ""; int games = 0;
            if (Directory.Exists(g)) foreach (var s in AllSystems.Where(s => ids.Contains((string)s["id"]!))) games += SuCount(Path.Combine(g, (string)s["folder"]!));
            int mins = suT0 is { } t0 ? Math.Max(1, (int)Math.Round((DateTime.Now - t0).TotalMinutes)) : 0;
            Border Tile(string v, string label) { var sp = new StackPanel(); sp.Children.Add(new TextBlock { Text = v, FontSize = 40, FontWeight = FontWeight.SemiBold, Foreground = ShText }); sp.Children.Add(new TextBlock { Text = label, FontSize = 17, Foreground = ShText2 });
                return new Border { CornerRadius = new CornerRadius(18), Background = SuCard(true), BorderBrush = ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(26, 20), Margin = new Thickness(0, 0, 14, 0), Child = sp }; }
            suEndTiles.Children.Add(Tile(games.ToString(), Tr("لعبة", "games"))); suEndTiles.Children.Add(Tile(ids.Count.ToString(), Tr("جهاز", "systems")));
            if (mins > 0) suEndTiles.Children.Add(Tile(Lang.Minutes(mins), Tr("أخذ التثبيت", "the install took")));
            if (!instFailed && !settings)
            {
                // one line on where Oasis Play is (the long notes of the old last page stay in Details)
                status.Text = Tr("Oasis Play على سطح المكتب وفي قائمة ابدأ. افتحه والعب على طول، أو بالشاشة الكاملة من زر القائمة في يد التحكم.", "Oasis Play is on the desktop and in the Start menu. Open it and play, or full screen from the controller's menu button.") + L;
                if (!OperatingSystem.IsWindows()) status.Text = Tr("Oasis Play في قائمة البرامج. افتحه والعب على طول، أو بالشاشة الكاملة من زر القائمة في يد التحكم.", "Oasis Play is in your apps menu. Open it and play, or full screen from the controller's menu button.") + (instNotes != "" ? "\n\n" + instNotes : "") + L;   // (Linux: what is still needed, e.g. Flatpak, stays)
                status.FontSize = 20; var pz = (StackPanel)pEnd;
                pz.Children.Remove(status); pz.Children.Insert(pz.Children.IndexOf(endTitle) + 1, status); status.Margin = new Thickness(0, 4, 0, 26);
                pz.Children.Remove(addGames); pz.Children.Insert(pz.Children.IndexOf(suEndTiles) + 1, addGames);
                addGames.Margin = new Thickness(0, 18, 0, 0); addGames.Padding = new Thickness(24, 16); addGames.CornerRadius = new CornerRadius(18); agText.FontSize = 18; agText.Foreground = ShText;
                agOpen.Classes.Remove("main"); agOpen.Background = Brushes.Transparent; agOpen.BorderBrush = ShLine; agOpen.BorderThickness = new Thickness(1); agOpen.Foreground = ShText; agOpen.CornerRadius = new CornerRadius(20); agOpen.Padding = new Thickness(20, 8); agOpen.FontSize = 17;
                if (addGames.Child is DockPanel ad && ad.Children.OfType<TextBlock>().FirstOrDefault() is { } at0 && !ad.Children.OfType<Viewbox>().Any())
                { var ic = FaIcon(0xf07c, 22, ShAcc); ic.Margin = new Thickness(0, 0, 16, 0); ic.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ic, Dock.Left); ad.Children.Insert(0, ic); }
                suLogChip.HorizontalAlignment = HorizontalAlignment.Left;
            }
            if (status.Text?.StartsWith(Tr("صار خطأ", "Something went wrong")) != true) endTitle.Text = Tr("خلصنا، كل شي جاهز", "Done, everything's ready");
        }
    }
    void SuSideOnly() { var a = at; if (suParts.Count > 0) { for (int i = 0; i < suParts.Count; i++) { var (row, cir, num, tt, _) = suParts[i]; row.Background = Brushes.Transparent; cir.Background = P("#1FFFB062", "#14D2711A"); cir.BorderBrush = P("#55FFB062", "#55D2711A"); num.Text = char.ConvertFromUtf32(0xf00c); num.FontFamily = IconFont; num.FontSize = 16; num.Foreground = ShAccW; tt.Foreground = ShText; } } _ = a; }
}
