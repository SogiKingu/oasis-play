// The updates, from the logo's card in the top bar (LibraryTopCard.cs; in Settings that row opens Settings > Updates). A small card drops under the logo: this version, whether a
// new Oasis Play is ready («حدّث الحين») or not («تأكد من التحديثات»), the emulators' new versions waiting to go in (their names), and
// «كل التفاصيل» (Settings > Updates). The logo's dot: something to put in. Reading the games again is not here any more: the list
// reads itself again after the start's jobs, and «دوّر على ألعاب جديدة» is in the menu (☰) and in Settings > Systems and emulators.
// The mouse, the keyboard (the arrows, Enter, Esc) and the controller (the arrows, ✕, ○) all work on it.
// Tests: --updates opens it at the start (a picture); OASIS_FAKE_UPDATE=<version> (a new version ready), OASIS_FAKE_EMU_WAITING=<names,..>.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    readonly Border updCard = new() { IsVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    readonly List<(Border b, Action act)> updButtons = new();
    int updSel; bool updChecking; string? updSaid;

    void UpdatesInit()
    {
        layers.Children.Add(updCard);
        v.EmuWaiting = EmuWaiting();
        v.PropertyChanged += (_, e) => { if (e.Property == BoundsProperty && updCard.IsVisible) PlaceUpdates(); };
        if (App.Args.Contains("--updates")) Opened += (_, _) => DispatcherTimer.RunOnce(ShowUpdates, TimeSpan.FromMilliseconds(300));
    }

    /// the emulators whose new version is downloaded and waits to go in (Windows: Updates\emulators\<name>\ready.json, EmuStage.cs;
    /// Linux: Updates/emulators/<name>.txt, EmuUpdate.cs)
    static List<string> EmuWaiting()
    {
        if (Environment.GetEnvironmentVariable("OASIS_FAKE_EMU_WAITING") is { Length: > 0 } f) return f.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        try
        {
            var d = Path.Combine(Paths.Root, "Updates", "emulators"); if (!Directory.Exists(d)) return new();
            return OperatingSystem.IsWindows()
                ? Directory.GetDirectories(d).Where(x => File.Exists(Path.Combine(x, "ready.json"))).Select(x => Path.GetFileName(x)!).OrderBy(x => x).ToList()
                : Directory.GetFiles(d, "*.txt").Select(x => Path.GetFileNameWithoutExtension(x)).OrderBy(x => x).ToList();
        }
        catch { return new(); }
    }

    void HideUpdates() { updCard.IsVisible = false; v.UpdOpen = false; v.TipQuiet = LibraryView.TopBrand; v.InvalidateVisual(); if (!settingsShown) v.Focus(); }
    void ShowUpdates()
    {
        v.EmuWaiting = EmuWaiting(); v.UpdateWaiting = StagedVer() != null;
        BuildUpdates(); updCard.IsVisible = true; v.UpdOpen = true; PlaceUpdates(); v.InvalidateVisual();
        Drop(updCard);
        Ui.Log("library: updates card");
    }
    /// a card dropping under its button: from a little higher and see-through to its place (Ds.MsUi, eased; nothing with the motion off)
    static void Drop(Control c)
    {
        if (!Ds.MotionNow || TopLevel.GetTopLevel(c) is not { } top) { c.Opacity = 1; c.RenderTransform = null; return; }
        var start = TimeSpan.MinValue; var token = new object(); c.Tag = token;
        void Set(double k) { double e = Ds.Ease(k); c.Opacity = e; c.RenderTransform = k >= 1 ? null : new TranslateTransform(0, -14 * (1 - e)); }
        Set(0);
        void Frame(TimeSpan t) { if (c.Tag != token) return; if (start == TimeSpan.MinValue) start = t; double k = (t - start).TotalMilliseconds / Ds.MsUi; Set(Math.Min(1, k)); if (k < 1) top.RequestAnimationFrame(Frame); }
        top.RequestAnimationFrame(Frame);
    }
    /// under the logo, kept inside the window
    void PlaceUpdates()
    {
        var b = v.BrandBox; if (b.Width <= 0) return;
        double k = v.SettingsBarPx / Ds.TopBarH, w = 380 * k;
        double x = Lang.En ? 24 * k : Math.Max(10 * k, v.Bounds.Width - w - 24 * k);
        updCard.Margin = new Thickness(x, v.SettingsBarPx + 10 * k, 0, 0);
        if (updCard.Child is LayoutTransformControl lt) lt.LayoutTransform = new ScaleTransform(k, k);
    }

    void BuildUpdates()
    {
        bool day = v.Th.Id.EndsWith("-light");
        IBrush P(string night, string light) => new SolidColorBrush(Color.Parse(day ? light : night));
        IBrush text = P("#F4F1EC", "#1A1D25"), text2 = P("#B9B2A8", "#4A443D"), line = P("#1AFFFFFF", "#1A000000"), glass = P("#0DFFFFFF", "#0D000000"), teal = P("#2CC4B3", "#11998A");
        bool rtl = !Lang.En; updButtons.Clear();
        TextBlock Tx(string s, double size, IBrush fg, FontWeight w = default) => new() { Text = s, FontSize = size, Foreground = fg, FontWeight = w == default ? Ds.Regular : w, TextWrapping = TextWrapping.Wrap };
        Control Icon(int code, double size, IBrush fg) => new TextBlock { Text = char.ConvertFromUtf32(code), FontFamily = new FontFamily("avares://oasis-play/Assets/fa#Font Awesome 7 Free"), FontSize = size, Foreground = fg, VerticalAlignment = VerticalAlignment.Center };
        Border Button(string word, bool main, Action act)
        {
            var b = new Border { Height = Ds.PillH, CornerRadius = new CornerRadius(Ds.PillH / 2), Padding = new Thickness(22, 0), Background = main ? Ds.AccGrad : glass, BorderBrush = main ? null : line, BorderThickness = new Thickness(main ? 0 : 1), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                Child = new TextBlock { Text = word, FontSize = Ds.Button, FontWeight = main ? Ds.Strong : Ds.Medium, Foreground = main ? Ds.AccInk : text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            b.PointerPressed += (_, e) => { e.Handled = true; act(); };
            updButtons.Add((b, act)); return b;
        }
        var sp = new StackPanel { Spacing = Ds.S3 };
        // the head: «التحديثات» and this version
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Ds.S3 };
        head.Children.Add(Icon(0xf2f1, Ds.IconL, text)); head.Children.Add(Tx(Lang.Tr("التحديثات", "Updates"), Ds.BoxTitle, text, Ds.Strong));
        sp.Children.Add(head);
        sp.Children.Add(Tx(Lang.Tr("نسختك ", "Your version ") + Setup.SelfUpdate.Version + "  ·  " + (OperatingSystem.IsWindows() ? Lang.Tr("ويندوز", "Windows") : Lang.Tr("لينكس", "Linux")), Ds.Small, text2, Ds.Medium));
        // Oasis Play: a new version ready, or up to date (and the button that asks GitHub)
        var box = new Border { CornerRadius = new CornerRadius(Ds.RCard), Background = glass, BorderBrush = line, BorderThickness = new Thickness(1), Padding = new Thickness(Ds.S4), Margin = new Thickness(0, Ds.S2, 0, 0) };
        var bs = new StackPanel { Spacing = Ds.S3 }; box.Child = bs; sp.Children.Add(box);
        var staged = StagedVer(); var found = updateFound?.ver;
        string? nv = staged ?? found;
        if (nv != null)
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Ds.S3 };
            r.Children.Add(new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(Color.Parse("#E5484D")), VerticalAlignment = VerticalAlignment.Center });
            r.Children.Add(Tx(Lang.Tr($"نسخة جديدة {nv} جاهزة", $"A new version {nv} is ready"), Ds.Label, text, Ds.Medium));
            bs.Children.Add(r);
            bs.Children.Add(Tx(Lang.Tr("تقفل الألعاب ثواني، تنحط النسخة الجديدة، وترجع لنفس اللعبة.", "The games close for a few seconds, the new version goes in, and you are back on the same game."), Ds.Small, text2));
            bs.Children.Add(Button(Lang.Tr("حدّث الحين", "Update now"), true, () => { HideUpdates(); if (staged != null) UpdateNow(); else ShowUpdateAsk(); }));
        }
        else
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Ds.S3 };
            r.Children.Add(Icon(0xf00c, Ds.IconS, teal));
            r.Children.Add(Tx(updSaid ?? (updChecking ? Lang.Tr("يتأكد من التحديثات …", "Checking for updates …") : Lang.Tr("عندك آخر نسخة", "You have the newest version")), Ds.Label, text, Ds.Medium));
            bs.Children.Add(r);
            var chk = Button(Lang.Tr("تأكد من التحديثات", "Check for updates"), false, CheckUpdates); chk.HorizontalAlignment = HorizontalAlignment.Left; chk.IsEnabled = !updChecking; chk.Opacity = updChecking ? 0.5 : 1;
            bs.Children.Add(chk);
        }
        // the emulators' new versions waiting (each goes in when that emulator is closed)
        if (v.EmuWaiting.Count > 0)
        {
            var eb = new Border { CornerRadius = new CornerRadius(Ds.RCard), Background = glass, BorderBrush = line, BorderThickness = new Thickness(1), Padding = new Thickness(Ds.S4) };
            var es = new StackPanel { Spacing = Ds.S2 }; eb.Child = es;
            es.Children.Add(Tx(Lang.Tr("تحديثات المحاكيات تنتظر", "Emulator updates waiting"), Ds.Label, text, Ds.Medium));
            es.Children.Add(Tx(string.Join(Lang.Tr("، ", ", "), v.EmuWaiting), Ds.Small, P("#FFB062", "#D2711A"), Ds.Medium));
            es.Children.Add(Tx(Lang.Tr("كل واحد ينحط بروحه لما يكون المحاكي مقفل.", "Each goes in by itself while its emulator is closed."), Ds.Caption, text2));
            sp.Children.Add(eb);
        }
        // all the details: Settings > Updates
        var more = Button(Lang.Tr("كل التفاصيل", "All the details"), false, () => { HideUpdates(); if (settingsShown) sView?.GoTo("updates"); else ShowSettings("updates"); });
        more.HorizontalAlignment = HorizontalAlignment.Stretch; more.Margin = new Thickness(0, Ds.S2, 0, 0);
        if (LibData.KidsOnly) more.IsVisible = false; else sp.Children.Add(more);
        var cardBox = new Border { Width = 380, CornerRadius = new CornerRadius(Ds.RBox), Background = P("#F51A1D25", "#FAFFFFFF"), BorderBrush = line, BorderThickness = new Thickness(1), Padding = new Thickness(Ds.S5),
            BoxShadow = BoxShadows.Parse("0 18 50 0 #73000000"), Child = sp, FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        updCard.Child = new LayoutTransformControl { Child = cardBox };
        updSel = Math.Clamp(updSel, 0, Math.Max(0, updButtons.Count - 1)); PaintUpdates();
    }
    /// the button the arrows are on: a ring
    void PaintUpdates()
    {
        for (int i = 0; i < updButtons.Count; i++)
        {
            var b = updButtons[i].b; bool on = i == updSel && !v.KeyMode;
            if (b.Background != Ds.AccGrad) b.BorderBrush = on ? new SolidColorBrush(v.Th.Selected) : new SolidColorBrush(Color.Parse(v.Th.Id.EndsWith("-light") ? "#1A000000" : "#1AFFFFFF"));
            b.BorderThickness = new Thickness(on ? 2 : b.Background == Ds.AccGrad ? 0 : 1);
            if (b.Background == Ds.AccGrad) b.BorderBrush = on ? new SolidColorBrush(v.Th.Text) : null;
        }
    }
    /// asks GitHub for a new version (UpdateAsk.Find, 4 s at most), the card says what it found
    void CheckUpdates()
    {
        if (updChecking) return; updChecking = true; updSaid = null; BuildUpdates();
        Task.Run(() =>
        {
            (string ver, bool ready, List<string> notes)? up = null;
            try { up = Setup.UpdateAsk.Find(); } catch (Exception e) { Ui.Log("library: updates card: " + e.Message); }
            Dispatcher.UIThread.Post(() =>
            {
                updChecking = false;
                if (up != null) { updateFound = up; v.NewVersion = up.Value.ver; } else updSaid = Lang.Tr("تأكدت الحين: عندك آخر نسخة", "Checked now: you have the newest version");
                if (updCard.IsVisible) { BuildUpdates(); PlaceUpdates(); }
                v.InvalidateVisual();
            });
        });
    }
    /// a button while the card is down: the arrows go between its buttons, ✕ presses, ○ (or the logo again) puts it away
    bool UpdatesPress(int b)
    {
        if (!updCard.IsVisible) return false;
        if (b is Pads.East or Pads.Start) { HideUpdates(); return true; }
        if (b is Pads.Down or Pads.Right or Pads.R1) updSel = Math.Min(updButtons.Count - 1, updSel + 1);
        else if (b is Pads.Up or Pads.Left or Pads.L1) updSel = Math.Max(0, updSel - 1);
        else if (b == Pads.South && updSel < updButtons.Count) { updButtons[updSel].act(); return true; }
        PaintUpdates(); return true;
    }
}

public sealed partial class LibraryWindow
{
    bool rescanning; List<Setup.NewSystems.Found>? foundLater;
    /// «دوّر على ألعاب جديدة» (the menu, Settings > Systems and emulators): the game lists made again from the games' folders (Windows:
    /// build-esde.ps1, hidden; Linux: GameList.Build), then read again; a notice says how many new ones
    public void Rescan()
    {
        if (rescanning) return; rescanning = true;
        var askedOn = settingsShown ? sView?.PageNow : null;
        int before = v.Systems.Where(LibData.Real).Sum(s => s.Games.Count);
        Notify(Lang.Tr("يدوّر على ألعاب جديدة …", "Looking for new games …"), ms: 4000);
        Task.Run(() =>
        {
            try
            {
                if (OperatingSystem.IsWindows()) Setup.WinJobs.PsWait(Path.Combine(Paths.Root, "Tools", "GameLauncher", "build-esde.ps1"), 5 * 60000);
                else Setup.GameList.Build(Ui.Log);
            }
            catch (Exception e) { Ui.Log("library: rescan: " + e.Message); }
            var others = LibData.KidsOnly ? new() : Setup.NewSystems.Find();   // (games of a system that is not chosen: not in the lists)
            Dispatcher.UIThread.Post(() =>
            {
                rescanning = false; Reload();
                int now = v.Systems.Where(LibData.Real).Sum(s => s.Games.Count), added = now - before;
                if (others.Count == 0) { } else if (!settingsShown) SayNewSystems(others); else if (askedOn != null && ReferenceEquals(sView?.PageNow, askedOn)) sView!.AddSystems(others); else foundLater = others;   // (another page by now: said when the games are back)
                if (added > 0 || others.Count == 0) Notify(added > 0 ? Lang.Tr($"انضافت {Lang.Games(added)}", $"Found {Lang.Games(added)} more") : Lang.Tr("ما لقيت ألعاب جديدة", "No new games found"), ms: 6000);
                NewCovers(0);
            });
        });
    }
}
