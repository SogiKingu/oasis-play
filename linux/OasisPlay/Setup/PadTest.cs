// "Try your controller" (setup, controller page): finds the pad, shows its own buttons, and lights each shortcut while it is held.
// (It was Show-PadTest in the PowerShell setup, installer/Install.ps1, before 0.27.)
// Every pad connected is listed too: working or not opened (and why), and the name of each button pressed on it right away, so a pad that is
// seen but sends nothing shows at once; "the other way to read controllers" (Pads.Compat) and "Save a controller report" for a friend to send.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public class PadTest : Window
{
    const string R = "‏";
    readonly StackPanel root = new() { Margin = new Thickness(44, 36, 44, 24) };
    readonly HashSet<Border> worked = new();   // (a shortcut that lit once keeps its tick)
    TextBlock? chip; Border? chipBox;
    readonly List<(Border box, int[] need)> rows = new();
    readonly List<(Pad pad, Border box, TextBlock last)> padRows = new();
    readonly DispatcherTimer tm = new() { Interval = TimeSpan.FromMilliseconds(50) };
    readonly HashSet<uint> seen = new();
    bool own, gone; DateTime bAt = DateTime.MaxValue;
    // the controller moves over the buttons at the foot (⇧⇩ / ⇦⇨ or the left stick, ✕ presses): «اقفل» is the last one. None is chosen
    // until the first move, so ✕ tried as a button closes nothing. (Only ○ held 2 s closed it, and nothing said so)
    readonly List<Button> navBtns = new(); Border? closePill; int navAt = -1; bool navUp = true, navDown = true, navA = true;
    static readonly string[] BtnName = { "A / ✕", "B / ○", "X / □", "Y / △", "Select / Back", "Home", "Start", "L3", "R3", "L1 / LB", "R1 / RB", "↑", "↓", "←", "→", "Share", "R4", "L4", "R5", "L5", "Touchpad", "Misc 2", "Misc 3", "Misc 4", "Misc 5", "Misc 6" };

    public PadTest(Window owner)
    {
        Title = Tr("جرّب يد التحكم", "Try your controller"); Width = 860 * Dlg.K; SizeToContent = SizeToContent.Height; WindowStartupLocation = WindowStartupLocation.CenterOwner; CanResize = false;
        Background = Dlg.WinBg; FontFamily = Ui.Font; FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
        // the redesign's n4 picture: the card is the window, Close in the strip at its foot
        var dock = new DockPanel();
        var close = Dlg.Pill(Tr("اقفل", "Close"), "", Dlg.Acc, Ui.B("#1A1D25"), Close); close.HorizontalAlignment = HorizontalAlignment.Right; closePill = close;
        close.BorderBrush = Dlg.Text; close.BorderThickness = new Thickness(0);
        var footRow = new DockPanel(); DockPanel.SetDock(close, Dock.Right); footRow.Children.Add(close);
        footRow.Children.Add(new TextBlock { Text = Tr("بيد التحكم: انزل بالأسهم لين «اقفل» واضغط ✕", "With the controller: go down to «Close» and press ✕") + R, FontSize = 15, Foreground = Dlg.Text2, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 20, 0) });
        var foot = new Border { Background = Dlg.FootBg, Padding = new Thickness(44, 18), Child = footRow }; DockPanel.SetDock(foot, Dock.Bottom); dock.Children.Add(foot);
        dock.Children.Add(new ScrollViewer { Content = root, MaxHeight = 760 }); Content = Dlg.Small(dock);
        SettingsView.OasisTheme(this);   // the same look (its own copy: a style can belong to one window only)
        Tag = "oasis-padtest";   // (PadNav: every button is tried here; ○ / B held for 2 seconds closes it)
        KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) { e.Handled = true; Close(); } };   // (Esc closes it too: it had no key at all)
        // (the controller in Settings, PadNav, already reads the pads: the same list, not opened twice)
        own = !(PadNav.Running && Pads.List.Count > 0);
        var err = own ? Pads.Init() : null;
        if (err != null) { SettingsView.Text(root, Tr("ما قدرت أقرأ الأيادي: ", "Couldn't read the controllers: ") + err, 16); return; }
        // a picture of it without a controller: OASIS_FAKE_PADTEST=1 (two made-up pads, never read; the first two shortcuts shown as worked)
        bool fake = Environment.GetEnvironmentVariable("OASIS_FAKE_PADTEST") == "1";
        var fakes = new List<Pad>();
        if (fake)
        {
            fakes.Add(new Pad { Id = 901, Name = "DualSense Wireless Controller", Vendor = 0x054C, Product = 0x0CE6, Handle = 1, HasTouchpad = true, HasGuide = true, HasStickClicks = true });
            fakes.Add(new Pad { Id = 902, Name = "Xbox Wireless Controller", Vendor = 0x045E, Product = 0x0B13, Handle = 1, HasGuide = true, HasStickClicks = true, HasShare = true });
            Pads.List.AddRange(fakes);
            Closed += (_, _) => { foreach (var f in fakes) Pads.List.Remove(f); };   // (before the pads close: these have nothing to close)
        }
        Fill();
        if (fake)
        {
            foreach (var (box, _) in rows.Take(2)) { worked.Add(box); if (((DockPanel)box.Child!).Children[0] is TextBlock tk) tk.Text = "✓"; box.Background = Raw(Ui.Day ? "#1A11998A" : "#1F5FE0D2"); box.BorderBrush = Raw(Ui.Day ? "#6611998A" : "#665FE0D2"); }
            if (rows.Count > 0) rows[0].box.BorderBrush = Dlg.Teal;
            if (chip != null && chipBox != null) { chip.Text = Tr("ينضغط: ", "Pressed: ") + "Home"; chipBox.IsVisible = true; }
            if (padRows.Count > 0) { padRows[0].last.Text = Tr("ينضغط: ", "Pressed: ") + "Home"; padRows[0].last.Foreground = Dlg.Teal; padRows[0].box.BorderBrush = Dlg.Teal; }
            return;
        }
        tm.Tick += (_, _) =>
        {
            foreach (var (box, need) in rows)
            {
                bool on = need.All(b => b == -1 ? Pads.AxisMax(5) > 20000 : Pads.AnyHeld(b));
                if (on && worked.Add(box) && ((DockPanel)box.Child!).Children[0] is TextBlock tick) tick.Text = "✓";
                box.Background = worked.Contains(box) ? Raw(Ui.Day ? "#1A11998A" : "#1F5FE0D2") : Brushes.Transparent;
                box.BorderBrush = on ? Dlg.Teal : worked.Contains(box) ? Raw(Ui.Day ? "#6611998A" : "#665FE0D2") : Brushes.Transparent;
            }
            // each pad: the buttons held on it right now (a pad that sends nothing stays dark)
            foreach (var (pad, box, last) in padRows)
            {
                if (pad.Handle == IntPtr.Zero) continue;
                var held = Enumerable.Range(0, BtnName.Length).Where(b => Pads.Held(pad, b)).Select(b => BtnName[b]).ToList();
                if (Pads.Axis(pad, 5) > 20000) held.Add("R2 / RT"); if (Pads.Axis(pad, 4) > 20000) held.Add("L2 / LT");
                if (held.Count > 0)
                {
                    last.Text = Tr("ينضغط: ", "Pressed: ") + string.Join(" + ", held); last.Foreground = Dlg.Teal; box.BorderBrush = Dlg.Teal; seen.Add(pad.Id);
                    if (chip != null && chipBox != null) { chip.Text = last.Text; chipBox.IsVisible = true; }
                }
                else box.BorderBrush = Dlg.Line;
            }
            // ○ / B held 2 s closes it here too (PadNav did it only while this window was the active one: in Steam's Game Mode or with
            // another window in front it never did)
            // the buttons at the foot with the controller (the D-pad isn't one of the shortcuts tried above)
            int sy = Pads.List.Where(p => p.Handle != IntPtr.Zero).Select(p => Pads.Axis(p, 1)).OrderByDescending(Math.Abs).FirstOrDefault();
            bool up = Pads.AnyHeld(Pads.Up) || Pads.AnyHeld(Pads.Left) || sy < -20000, down = Pads.AnyHeld(Pads.Down) || Pads.AnyHeld(Pads.Right) || sy > 20000, a = Pads.AnyHeld(Pads.South);
            if (down && !navDown) NavMove(1);
            if (up && !navUp) NavMove(-1);
            if (a && !navA && navAt >= 0) { if (navAt >= navBtns.Count) { if (!gone) { gone = true; Close(); } return; } navBtns[navAt].RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
            navUp = up; navDown = down; navA = a;
            if (Pads.AnyHeld(Pads.East)) { if (bAt == DateTime.MaxValue) bAt = DateTime.Now; else if ((DateTime.Now - bAt).TotalMilliseconds >= 2200 && !gone) { gone = true; Close(); } }
            else bAt = DateTime.MaxValue;
        };
        tm.Start();
        Closed += (_, _) => { gone = true; tm.Stop(); if (own) { Pads.Shutdown(); PadNav.Restart(); } };   // (the controller in Settings goes on)
        Shot.Away(this); // (offscreen hook)
    }

    /// the highlight one button on (the last place: «اقفل»), kept in view
    void NavMove(int d)
    {
        int n = navBtns.Count + 1; navAt = navAt < 0 ? (d > 0 ? 0 : n - 1) : Math.Clamp(navAt + d, 0, n - 1);
        for (int i = 0; i < navBtns.Count; i++) { navBtns[i].BorderBrush = i == navAt ? Dlg.Acc : null; navBtns[i].BorderThickness = new Thickness(i == navAt ? 2.5 : 1); }
        if (closePill != null) closePill.BorderThickness = new Thickness(navAt == navBtns.Count ? 3 : 0);
        if (navAt < navBtns.Count) navBtns[navAt].BringIntoView();
    }
    static IBrush Raw(string hex) => new SolidColorBrush(Color.Parse(hex));   // (a colour as written: Ui.B turns the old teal into sand)
    static Bitmap? Asset(string path) { var u = new Uri("avares://oasis-play/Assets/" + path); return AssetLoader.Exists(u) ? new Bitmap(AssetLoader.Open(u)) : null; }

    void Fill()
    {
        root.Children.Clear(); rows.Clear(); padRows.Clear(); navBtns.Clear(); navAt = -1;
        // (the first pad that opened: one seen but not opened can't light anything)
        var pad = Pads.List.FirstOrDefault(p => p.Handle != IntPtr.Zero && Pads.Leader != 0 && p.Id == Pads.Leader) ?? Pads.List.FirstOrDefault(p => p.Handle != IntPtr.Zero) ?? Pads.LeaderPad();
        if (pad == null)
        {
            root.Children.Add(Dlg.Head("pad", Tr("جرّب يد التحكم", "Try your controller")));
            SettingsView.Text(root, Tr("ما لقيت يد تحكم. شبّك يد التحكم (سلك أو بلوتوث أو الدونقل حقها) واضغط \"دوّر مرة ثانية\".", "No controller found. Connect your controller (cable, Bluetooth or its dongle) and press \"Search again\"."), 16);
            Footer(); return;
        }
        string kind = Pads.Kind(pad), mode = Pads.MenuMode(pad), set = Pads.PromptSet(pad);
        root.Children.Add(Dlg.Head("pad", Tr("جرّب يد التحكم", "Try your controller")));
        // the controller found: its picture, its name, what to do, and what is pressed on it right now
        var head = new DockPanel();
        root.Children.Add(new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(20, 14), Margin = new Thickness(0, 0, 0, 10), Background = Raw(Ui.Day ? "#1411998A" : "#1A5FE0D2"),
            BorderBrush = Raw(Ui.Day ? "#5511998A" : "#555FE0D2"), BorderThickness = new Thickness(1.5), Child = head });
        var img = new Image { Width = 64, Height = 64, Source = Asset($"pads/{kind}.png") };
        var imgBox = new Border { Margin = new Thickness(0, 0, 16, 0), CornerRadius = new CornerRadius(14), Padding = new Thickness(Ui.Day ? 6 : 0), Background = Ui.Day ? Raw("#2A2E37") : Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center, Child = img };
        DockPanel.SetDock(imgBox, Dock.Left); head.Children.Add(imgBox);
        chip = new TextBlock { FontSize = 16, FontWeight = FontWeight.Medium, Foreground = Dlg.Teal, VerticalAlignment = VerticalAlignment.Center };
        chipBox = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 5), Background = Raw(Ui.Day ? "#1F11998A" : "#265FE0D2"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), IsVisible = false, Child = chip, MaxWidth = 300 };
        DockPanel.SetDock(chipBox, Dock.Right); head.Children.Add(chipBox);
        var hs = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; head.Children.Add(hs);
        hs.Children.Add(new TextBlock { Text = Tr("لقيت يد التحكم", "Found your controller"), FontSize = 22, FontWeight = FontWeight.SemiBold, Foreground = Dlg.Text });
        hs.Children.Add(new TextBlock { Text = pad.Name + " · " + Tr("اضغط كل اختصار، ويضيء لما يشتغل.", "press each shortcut; it lights up when it works."), FontSize = 16, Foreground = Dlg.Text2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
        // [what, buttons (pictures), SDL buttons that must be held (-1 = R2 trigger)]
        var menu = mode switch { "startselect" => (Tr("فتح القائمة (اضغطهم مع بعض)", "Open the menu (press them together)"), new[] { "select", "options" }, new[] { Pads.Back, Pads.Start }), "home" => (Tr("فتح القائمة (زر الهوم)", "Open the menu (the Home button)"), new[] { "home" }, new[] { Pads.Guide }), "share" => (Tr("فتح القائمة", "Open the menu"), new[] { "share" }, new[] { Pads.Misc1 }), "sticks" => (Tr("فتح القائمة (اضغط العصاتين)", "Open the menu (press both sticks in)"), new[] { "l3", "r3" }, new[] { Pads.L3, Pads.R3 }), _ => (Tr("فتح القائمة", "Open the menu"), new[] { "touchpad" }, new[] { Pads.Touchpad }) };
        var list = new[] { menu, (Tr("احفظ مكانك", "Save your spot"), new[] { "select", "r1" }, new[] { Pads.Back, Pads.R1 }), (Tr("رجّع مكان محفوظ", "Load a saved spot"), new[] { "select", "l1" }, new[] { Pads.Back, Pads.L1 }), (Tr("فك الفريمات", "Frame Unlock"), new[] { "select", "r2" }, new[] { Pads.Back, -1 }), (Tr("قفل اللعبة (ثبّتهم ثانية)", "Close the game (hold them a second)"), new[] { "select", "options" }, new[] { Pads.Back, Pads.Start }) }.ToList();
        if (Pads.AlsoMode(pad) is { Length: > 0 } also) list.Insert(1, also == "share" ? (Tr("فتح القائمة بعد (زر Share)", "Opens the menu too (Share)"), new[] { "share" }, new[] { Pads.Misc1 }) : (Tr("فتح القائمة بعد (التاتش باد)", "Opens the menu too (the touchpad)"), new[] { "touchpad" }, new[] { Pads.Touchpad }));
        if (mode == "none")   // no touchpad, no Share, sticks that do not press in (older than PS2-era): not supported
        {
            root.Children.Add(new TextBlock { Text = Tr("يد التحكم هذي ما يدعمها البرنامج: عصيّها ما تنضغط (L3 و R3)، فما تقدر تفتح القائمة داخل اللعبة. استخدم يد بلايستيشن أو Xbox.", "This controller is not supported: its sticks do not press in (L3 and R3), so it cannot open the in-game menu. Use a PlayStation or Xbox controller."), FontSize = 15, Foreground = SettingsView.Amber, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
            list.RemoveAt(0);
        }
        foreach (var (what, pics, need) in list)
        {
            var row = new DockPanel();
            var bd = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(20, 10), Margin = new Thickness(0, 3), Background = Brushes.Transparent, BorderThickness = new Thickness(1.5), BorderBrush = Brushes.Transparent, Child = row };
            var tick = new TextBlock { Width = 30, FontSize = 22, FontWeight = FontWeight.SemiBold, Foreground = Dlg.Teal, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center }; DockPanel.SetDock(tick, Dock.Right); row.Children.Add(tick);
            var bp = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(bp, Dock.Right);
            for (int k = 0; k < pics.Length; k++)
            {
                if (k > 0) bp.Children.Add(new TextBlock { Text = "+", Foreground = Ui.Day ? Brushes.White : Dlg.Text2, FontSize = 18, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0) });
                bp.Children.Add(new Image { Width = 34, Height = 34, Source = Asset($"prompts/{set}/{pics[k]}.png") });
            }
            if (Ui.Day) { row.Children.Remove(bp); var dark = new Border { Background = Raw("#2A2E37"), CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 4), VerticalAlignment = VerticalAlignment.Center, Child = bp }; DockPanel.SetDock(dark, Dock.Right); row.Children.Add(dark); }
            else row.Children.Add(bp);
            row.Children.Add(new TextBlock { Text = what, FontSize = 21, FontWeight = FontWeight.Medium, Foreground = Dlg.Text, VerticalAlignment = VerticalAlignment.Center });
            root.Children.Add(bd); rows.Add((bd, need));
        }
        Footer();
    }

    // every pad connected, its state and the buttons pressed on it; the buttons for a pad that sends nothing
    void Footer()
    {
        SettingsView.Text(root, Tr("الأيادي المتوصلة", "Connected controllers"), 16, Dlg.Text2, false, "0,18,0,6");
        if (Pads.List.Count == 0) SettingsView.Text(root, Tr("ولا يد تحكم.", "None."), 14, Dlg.Text2);
        foreach (var p in Pads.List)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = p.Name == "" ? Tr("يد بدون اسم", "A controller with no name") : p.Name, FontSize = 15, FontWeight = FontWeight.Medium, Foreground = Dlg.Text });
            var ok = p.Handle != IntPtr.Zero;
            string how = Pads.MenuMode(p) switch { "home" => Tr("زر الهوم", "the Home button"), "share" => "Share", "touch" => Tr("التاتش باد", "the touchpad"), "sticks" => "L3 + R3", "startselect" => "Select + Start", _ => "" };
            how += Pads.AlsoMode(p) switch { "share" => Tr(" أو Share", " or Share"), "touch" => Tr(" أو التاتش باد", " or the touchpad"), _ => "" };
            bool old = ok && how == "";   // sticks that do not press in: not supported
            sp.Children.Add(new TextBlock { Text = old ? Tr("ما يدعمها البرنامج: عصيّها ما تنضغط (L3 و R3)", "Not supported: its sticks do not press in (L3 and R3)") + R
                : ok ? Tr($"شغّالة · تفتح القائمة بـ {how}", $"Working · opens the menu with {how}") + R
                : Tr("ما انفتحت: البرنامج يشوفها بس ما يقدر يقرا أزرارها", "Not opened: seen, but its buttons can't be read") + (p.OpenError != "" ? $" ({p.OpenError})" : "") + R, FontSize = 13, Foreground = ok && !old ? SettingsView.Green : SettingsView.Amber, TextWrapping = TextWrapping.Wrap });
            var last = new TextBlock { Text = ok ? Tr("اضغط أي زر فيها…", "Press any button on it…") : "", FontSize = 13, Foreground = Dlg.Text2 };
            sp.Children.Add(last);
            var box = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 8), Margin = new Thickness(0, 3), Background = Dlg.BoxBg, BorderThickness = new Thickness(1.5), BorderBrush = Dlg.Line, Child = sp };
            root.Children.Add(box); padRows.Add((p, box, last));
        }
        SettingsView.Text(root, Tr("ما يتغيّر شي؟ جرّب الطريقة الثانية تحت، أو شبّكها بسلك، أو اقفل Steam. وإذا ما ضبط، بلّغنا.", "Nothing changes? Try the other way below, a cable, or closing Steam. Still nothing? Tell us.") + R, 13, Dlg.Text2, false, "0,10,0,4").TextWrapping = TextWrapping.Wrap;
        var btns = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) }; root.Children.Add(btns);
        var again = SettingsView.Btn(Tr("دوّر مرة ثانية", "Search again"), pad: "12,4,12,4"); again.Margin = new Thickness(0, 0, 8, 6); btns.Children.Add(again); navBtns.Add(again);
        again.Click += (_, _) => Reopen();
        var compat = SettingsView.Btn(Pads.Compat ? Tr("ارجع للطريقة العادية لقراءة الأيادي", "Back to the usual way to read controllers") : Tr("جرّب الطريقة الثانية لقراءة الأيادي", "Try the other way to read controllers"), pad: "12,4,12,4"); compat.Margin = new Thickness(0, 0, 8, 6); btns.Children.Add(compat); navBtns.Add(compat);
        compat.Click += (_, _) => { Pads.Compat = !Pads.Compat; Pads.SaveCompat(Pads.Compat); Ui.Log($"pads: compatibility {(Pads.Compat ? "on" : "off")} by hand"); Reopen(); };
        // "Report a problem": the report saved, then the person's email or the GitHub issue page, filled in (BugReport.cs)
        var rep = SettingsView.Btn(Tr("بلّغ عن مشكلة في يد التحكم", "Report a controller problem"), pad: "12,4,12,4"); rep.Margin = new Thickness(0, 0, 8, 6); btns.Children.Add(rep); navBtns.Add(rep);
        var repBox = new StackPanel { IsVisible = false, Margin = new Thickness(0, 6, 0, 0) }; root.Children.Add(repBox);
        rep.Click += (_, _) =>
        {
            repBox.Children.Clear(); repBox.IsVisible = true;
            string? f = null; try { f = PadReport.Write(seen); } catch (Exception x) { Ui.Log("controller report: " + x.Message); }
            var sum = BugReport.Summary(seen.Count > 0 ? "Controller test: buttons reached" : "Controller test: no button reached");
            repBox.Children.Add(new TextBlock { Text = (f != null ? Tr($"جهّزنا تقرير يد التحكم ({Path.GetFileName(f)}). اختر وين ترسله، وحط الملف مع رسالتك:", $"The controller report is ready ({Path.GetFileName(f)}). Choose where to send it, and add the file to your message:") : Tr("اختر وين ترسل المشكلة:", "Choose where to send the problem:")) + R, FontSize = 13, Foreground = Dlg.Text, TextWrapping = TextWrapping.Wrap });
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) }; repBox.Children.Add(row);
            var em = SettingsView.Btn(Tr("ارسلها بالإيميل", "Send it by email"), pad: "12,4,12,4"); em.Margin = new Thickness(0, 0, 8, 6); row.Children.Add(em); navBtns.Remove(em); navBtns.Add(em);
            em.Click += (_, _) => BugReport.ByEmail(Tr("مشكلة في يد التحكم", "Controller problem"), sum, f);
            var gh = SettingsView.Btn(Tr("افتح صفحة المشاكل في GitHub", "Open the GitHub issues page"), pad: "12,4,12,4"); gh.Margin = new Thickness(0, 0, 8, 6); row.Children.Add(gh); navBtns.Remove(gh); navBtns.Add(gh);
            gh.Click += (_, _) => BugReport.OnGitHub(Tr("مشكلة في يد التحكم", "Controller problem"), sum, f);
            repBox.Children.Add(new TextBlock { Text = Tr("صفحة GitHub تحتاج حساب GitHub. الإيميل ما يحتاج شي.", "The GitHub page needs a GitHub account. Email needs nothing.") + R, FontSize = 12, Foreground = Dlg.Text2, TextWrapping = TextWrapping.Wrap });
        };
    }
    // the pads read again (after "Search again" or a change of the way to read them): this window owns them from then on
    void Reopen() { Pads.Shutdown(); Pads.Init(); own = true; seen.Clear(); Fill(); }
}

/// what a friend sends when a controller doesn't work: every pad as SDL sees it, the programs that can take pads (Steam, InputPlumber,
/// Handheld Daemon), and the input devices with whether they can be read. Saved as ~/oasis-play-controller-report.txt
public static class PadReport
{
    public static string Write(HashSet<uint>? pressed = null)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Oasis Play {SelfUpdate.Version} · {DateTime.Now:yyyy-MM-dd HH:mm} · compatibility {(Pads.Compat ? "on" : "off")}");
        try { sb.AppendLine("system: " + File.ReadLines("/etc/os-release").FirstOrDefault(l => l.StartsWith("PRETTY_NAME"))); } catch { }
        sb.AppendLine("started by Steam: " + (Pads.SteamPadsSet ? string.Join(" ", Pads.SteamPadVars.Where(v => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(v))).Select(v => v + "=" + Environment.GetEnvironmentVariable(v))) + $" · Steam's virtual pad left out: {(Pads.SteamBypassed ? "yes" : "no")}" : "no"));
        sb.AppendLine("\n== controllers (SDL)");
        foreach (var p in Pads.List)
            sb.AppendLine($"- {p.Name} | {p.Vendor:X4}:{p.Product:X4} | SDL type {p.SdlType} | kind {Pads.Kind(p)} | menu {Pads.MenuMode(p)} | opened {(p.Handle != IntPtr.Zero ? "yes" : "NO: " + p.OpenError)} | share {p.HasShare} | touchpad {p.HasTouchpad} | pressed in the test {(pressed?.Contains(p.Id) == true ? "yes" : "no")}\n  guid {p.Guid}\n  mapping {p.Mapping}");
        if (Pads.List.Count == 0) sb.AppendLine("(none)");
        sb.AppendLine("\n== programs that can take the pads");
        foreach (var n in new[] { "steam", "inputplumber", "hhd", "handygccs", "sc-controller", "ds4drv", "xboxdrv", "antimicrox" })
            try { if (System.Diagnostics.Process.GetProcessesByName(n).Length > 0) sb.AppendLine($"- {n} running"); } catch { }
        sb.AppendLine("\n== input devices");
        try
        {
            foreach (var d in Directory.GetDirectories("/sys/class/input", "event*").OrderBy(x => x))
            {
                var name = File.Exists(Path.Combine(d, "device/name")) ? File.ReadAllText(Path.Combine(d, "device/name")).Trim() : "";
                string Id(string f) { var p = Path.Combine(d, "device/id", f); return File.Exists(p) ? File.ReadAllText(p).Trim() : "?"; }
                var dev = "/dev/input/" + Path.GetFileName(d); string read; try { using var fs = File.OpenRead(dev); read = "can read"; } catch (Exception x) { read = "CANNOT read (" + x.GetType().Name + ")"; }
                if (name != "") sb.AppendLine($"- {Path.GetFileName(d)} {Id("vendor")}:{Id("product")} {name} · {read}");
            }
            foreach (var h in Directory.GetFiles("/dev", "hidraw*").OrderBy(x => x))
            {
                string read; try { using var fs = File.OpenRead(h); read = "can read"; } catch (Exception x) { read = "CANNOT read (" + x.GetType().Name + ")"; }
                var u = Path.Combine("/sys/class/hidraw", Path.GetFileName(h), "device/uevent"); var hn = File.Exists(u) ? File.ReadLines(u).FirstOrDefault(l => l.StartsWith("HID_NAME="))?[9..] ?? "" : "";
                sb.AppendLine($"- {Path.GetFileName(h)} {hn} · {read}");
            }
        }
        catch (Exception x) { sb.AppendLine("(could not list: " + x.Message + ")"); }
        try { sb.AppendLine("\n== log (pads)"); var lg = Path.Combine(AppContext.BaseDirectory, "oasis-log.txt"); if (File.Exists(lg)) foreach (var l in File.ReadLines(lg).Where(l => l.Contains("pad", StringComparison.OrdinalIgnoreCase)).TakeLast(30)) sb.AppendLine(l); } catch { }
        var f = Path.Combine(Paths.Home, "oasis-play-controller-report.txt"); File.WriteAllText(f, sb.ToString());
        Ui.Log("controller report: " + f);
        return f;
    }
}
