// The first start (oasis-play padcheck, before the game browser; Windows: Start-Games.ps1, Linux: Start.cs): the controller is tried
// before the first game. The player presses the button they want for the in-game menu (Home, the touchpad, Share, or L3+R3 held)
// and tries the shortcuts; what lights up works. A button that does not light up is taken by another program (Steam, the Xbox app),
// so they pick another one. The pick goes to Tools/menu-button.json (home / sticks: the touchpad and Share open the menu either
// way), and Tools/pad-check.txt says it was done (no check again; Pads.MenuButton / play-mode.ps1: until then, Steam open = L3+R3).
// No controller connected: nothing is shown, and it comes again at the next start.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public class PadCheck : Window
{
    public static string DoneFile => Path.Combine(Paths.Root, "Tools", "pad-check.txt");
    static string MenuFile => Path.Combine(Paths.Root, "Tools", "menu-button.json");
    const string R = "‏";

    readonly StackPanel col = new() { Width = 900 };
    readonly Dictionary<string, (Border box, TextBlock state)> menuRows = new();
    readonly List<(Border box, TextBlock state, Func<bool> held, bool[] done)> keyRows = new();
    readonly DispatcherTimer tm = new() { Interval = TimeSpan.FromMilliseconds(30) };
    string? picked; DateTime sticksSince = DateTime.MaxValue; bool startWas = true, finished;
    readonly bool steam = Pads.SteamRunning();

    /// the check, or null when no controller is connected (then nothing is shown)
    public static PadCheck? Make()
    {
        var fake = Environment.GetEnvironmentVariable("OASIS_FAKE_PADCHECK");   // (a picture of it without a controller: xboxseries, ps5 ...)
        if (string.IsNullOrEmpty(fake))
        {
            var err = Pads.Init(); if (err != null) { Ui.Log("pad check: " + err); return null; }
            for (int i = 0; i < 8 && !Pads.List.Any(p => p.Handle != IntPtr.Zero); i++) { Thread.Sleep(200); Pads.Shutdown(); Pads.Init(); }   // (a wireless pad shows up a moment later)
            if (!Pads.List.Any(p => p.Handle != IntPtr.Zero)) { Ui.Log("pad check: no controller, next time"); Pads.Shutdown(); return null; }
        }
        return new PadCheck(fake);
    }

    static Bitmap? Asset(string path) { var u = new Uri("avares://oasis-play/Assets/" + path); return AssetLoader.Exists(u) ? new Bitmap(AssetLoader.Open(u)) : null; }

    PadCheck(string? fake)
    {
        Title = Tr("جرّب يد التحكم", "Try your controller"); Background = SetupWindow.Dark; FontFamily = Ui.Font;
        FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
        SetupWindow.OasisTheme(this); Tag = "oasis-padcheck";
        if (Shot.File == null) WindowState = WindowState.FullScreen; else { Width = 1280; Height = 900; }
        // the column at any screen size, drawn sharp (text and pictures scale as vectors / 256 px pictures)
        Content = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, Margin = new Thickness(40), Child = new Border { Padding = new Thickness(20), Child = col } };

        var pad = string.IsNullOrEmpty(fake) ? Pads.List.FirstOrDefault(p => p.Handle != IntPtr.Zero && Pads.Leader != 0 && p.Id == Pads.Leader) ?? Pads.List.First(p => p.Handle != IntPtr.Zero) : null;
        string kind = pad != null ? Pads.Kind(pad) : fake!, set = pad != null ? Pads.PromptSet(pad) : kind is "ps4" or "ps5" ? kind : "xbox";
        bool hasHome = pad == null || (pad.HasGuide && !pad.BuiltIn),   // (a handheld's own pad: L3+R3 always, its Home-like button is the maker's)
             hasTouch = pad?.HasTouchpad ?? kind is "ps4" or "ps5", hasShare = pad != null ? pad.HasShare || kind == "xboxseries" : kind == "xboxseries", hasSticks = pad?.HasStickClicks ?? true;

        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; col.Children.Add(head);
        var img = new Image { Width = 96, Height = 96, Margin = new Thickness(0, 0, 18, 0), Source = Asset($"pads/{kind}.png") }; DockPanel.SetDock(img, Dock.Left); head.Children.Add(img);
        var hs = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; head.Children.Add(hs);
        hs.Children.Add(new TextBlock { Text = Tr("جرّب يد التحكم قبل ما تلعب", "Try your controller before you play") + R, FontSize = 30, FontWeight = FontWeight.Bold, Foreground = SetupWindow.White });
        hs.Children.Add(new TextBlock { Text = pad?.Name ?? "Controller", FontSize = 16, Foreground = SetupWindow.Gray, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right });

        // 1. the menu button: the one pressed is the one
        Section(Tr("١. أي زر يفتح قائمة اللعبة؟", "1. Which button opens the game menu?"),
            Tr("اضغط الزر اللي تبيه الحين. إذا ضغطته وما ضاء، معناه برنامج ثاني ماخذه (مثل Steam): اختار غيره.", "Press the one you want now. If it doesn't light up, another program takes it (like Steam): pick another one."));
        if (hasHome) MenuRow("home", new[] { "home" }, set, Tr("زر الهوم", "The Home button"), steam ? Tr("Steam مفتوح: زر الهوم ممكن يفتح Steam معه", "Steam is open: the Home button may open Steam too") : null);
        if (hasTouch) MenuRow("touch", new[] { "touchpad" }, set, Tr("التاتش باد (اضغطه)", "The touchpad (press it)"), null);
        if (hasShare) MenuRow("share", new[] { "share" }, "xbox", Tr("زر Share", "The Share button"), null);
        if (hasSticks) MenuRow("sticks", new[] { "l3", "r3" }, set, Tr("اضغط العصاتين مع بعض وثبّتهم شوي", "Press both sticks in and hold a moment"), null);
        if (menuRows.Count == 0) SetupWindow.Text(col, Tr("يد التحكم هذي ما فيها زر يفتح القائمة داخل اللعبة. استخدم يد بلايستيشن أو إكس بوكس.", "This controller has no button that can open the in-game menu. Use a PlayStation or Xbox controller."), 16, SetupWindow.Amber);

        // 2. the shortcuts while playing (the same as "Try your controller" in Settings, PadTest.cs)
        Section(Tr("٢. جرّب الاختصارات وقت اللعب", "2. Try the shortcuts for playing"), Tr("اضغط كل واحد، ويضيء لما يوصل.", "Press each one; it lights up when it gets through."));
        KeyRow(new[] { "select", "r1" }, set, Tr("حفظ الحالة", "Save state"), () => Both(Pads.Back, Pads.R1));
        KeyRow(new[] { "select", "l1" }, set, Tr("تحميل الحالة", "Load state"), () => Both(Pads.Back, Pads.L1));
        KeyRow(new[] { "select", "r2" }, set, Tr("تسريع اللعبة", "Fast forward"), () => Held(Pads.Back) && Trigger());

        // done: Start, Enter, or the button
        var foot = new DockPanel { Margin = new Thickness(0, 22, 0, 0) }; col.Children.Add(foot);
        var done = SetupWindow.Btn(Tr("خلّصت", "Done"), main: true, pad: "28,8,28,8"); done.FontSize = 18; DockPanel.SetDock(done, Dock.Right); foot.Children.Add(done);
        done.Click += (_, _) => Finish();
        var fs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foot.Children.Add(fs);
        fs.Children.Add(new Image { Width = 40, Height = 40, Source = Asset($"prompts/{set}/options.png"), Margin = new Thickness(0, 0, 10, 0) });
        fs.Children.Add(new TextBlock { Text = Tr("اضغط Start إذا خلّصت", "Press Start when you're done") + R, FontSize = 18, Foreground = SetupWindow.White, VerticalAlignment = VerticalAlignment.Center });
        SetupWindow.Text(col, Tr("تقدر تجربها مرة ثانية من الإعدادات، صفحة اللعب، «جرّب يد التحكم».", "You can try it again in Settings, the Playing page, \"Try your controller\"."), 14, SetupWindow.Gray, false, "0,12,0,0");

        KeyDown += (_, e) => { if (e.Key is Key.Enter or Key.Escape) Finish(); };
        if (fake != null && Environment.GetEnvironmentVariable("OASIS_FAKE_PICK") is { Length: > 0 } fp) Pick(fp);
        // (test without a controller: OASIS_FAKE_PRESS=3:guide,5:l3+r3,7:select+r1 ... seconds after it opens, each held 0.7 s; r2 = the trigger)
        if (fake != null && Environment.GetEnvironmentVariable("OASIS_FAKE_PRESS") is { Length: > 0 } fpr)
        {
            var t0 = DateTime.Now; var names = new Dictionary<string, int> { ["guide"] = Pads.Guide, ["touchpad"] = Pads.Touchpad, ["share"] = Pads.Misc1, ["l3"] = Pads.L3, ["r3"] = Pads.R3, ["select"] = Pads.Back, ["r1"] = Pads.R1, ["l1"] = Pads.L1, ["start"] = Pads.Start, ["r2"] = -1 };
            var plan = fpr.Split(',').Select(x => x.Split(':')).Select(x => (t: double.Parse(x[0], System.Globalization.CultureInfo.InvariantCulture), b: x[1].Split('+').Select(k => names[k]).ToArray())).ToList();
            heldNow = b => plan.Any(p => p.b.Contains(b) && (DateTime.Now - t0).TotalSeconds is var s && s >= p.t && s < p.t + 0.7);
        }
        if (fake == null || heldNow != null) { tm.Tick += (_, _) => Tick(); tm.Start(); }
        Opened += (_, _) => { Activate(); Shot.After(this); };
        Closed += (_, _) => { tm.Stop(); if (fake == null) Pads.Shutdown(); };
    }

    static Func<int, bool>? heldNow;   // (the test's presses)
    static bool Held(int b) => heldNow?.Invoke(b) ?? Pads.List.Any(p => p.Handle != IntPtr.Zero && Pads.Held(p, b));
    static bool Both(int a, int b) => heldNow != null ? heldNow(a) && heldNow(b) : Pads.List.Any(p => p.Handle != IntPtr.Zero && Pads.Held(p, a) && Pads.Held(p, b));
    static bool Trigger() => heldNow?.Invoke(-1) ?? Pads.List.Any(p => p.Handle != IntPtr.Zero && Pads.Axis(p, 5) > 20000);

    void Section(string title, string hint)
    {
        SetupWindow.Text(col, title, 22, SetupWindow.White, true, "0,18,0,2");
        SetupWindow.Text(col, hint, 15, SetupWindow.Gray, false, "0,0,0,6");
    }
    (Border, TextBlock) Row(string[] pics, string set, string what, string? note)
    {
        var row = new DockPanel();
        var bd = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 10), Margin = new Thickness(0, 4), Background = SetupWindow.Box, BorderThickness = new Thickness(3), BorderBrush = SetupWindow.Dim, Child = row };
        var bp = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(bp, Dock.Left);
        for (int k = 0; k < pics.Length; k++)
        {
            if (k > 0) bp.Children.Add(new TextBlock { Text = "+", Foreground = SetupWindow.Gray, FontSize = 22, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0) });
            bp.Children.Add(new Image { Width = 44, Height = 44, Source = Asset($"prompts/{set}/{pics[k]}.png") });
        }
        row.Children.Add(bp);
        var state = new TextBlock { FontSize = 16, FontWeight = FontWeight.SemiBold, Foreground = SetupWindow.Accent, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        DockPanel.SetDock(state, Dock.Right); row.Children.Add(state);
        var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
        tx.Children.Add(new TextBlock { Text = what + R, FontSize = 19, Foreground = SetupWindow.White, TextWrapping = TextWrapping.Wrap });
        if (note != null) tx.Children.Add(new TextBlock { Text = note + R, FontSize = 14, Foreground = SetupWindow.Amber, TextWrapping = TextWrapping.Wrap });
        row.Children.Add(tx);
        col.Children.Add(bd); return (bd, state);
    }
    void MenuRow(string id, string[] pics, string set, string what, string? note) => menuRows[id] = Row(pics, set, what, note);
    void KeyRow(string[] pics, string set, string what, Func<bool> held) { var (b, s) = Row(pics, set, what, null); keyRows.Add((b, s, held, new bool[1])); }

    void Pick(string id)
    {
        if (picked == id || !menuRows.ContainsKey(id)) return;
        picked = id; Ui.Log("pad check: the menu button is " + id);
        foreach (var (k, (box, state)) in menuRows)
        {
            box.BorderBrush = k == id ? SetupWindow.Accent : SetupWindow.Dim;
            state.Text = k == id ? Tr("✓ هذا اللي يفتح القائمة", "✓ This one opens the menu") : "";
        }
    }

    void Tick()
    {
        if (finished) return;
        if (heldNow == null) Pads.Poll();   // (reads the controllers once; Held below uses what it read)
        if (Held(Pads.Guide)) Pick("home");
        else if (Held(Pads.Touchpad)) Pick("touch");
        else if (Held(Pads.Misc1)) Pick("share");
        if (Both(Pads.L3, Pads.R3)) { if (sticksSince == DateTime.MaxValue) sticksSince = DateTime.Now; else if ((DateTime.Now - sticksSince).TotalMilliseconds >= Pads.SticksHoldMs) Pick("sticks"); }
        else sticksSince = DateTime.MaxValue;
        foreach (var (box, state, held, d) in keyRows)
        {
            bool on = held(); box.BorderBrush = on ? SetupWindow.Accent : SetupWindow.Dim;
            if (on && !d[0]) { d[0] = true; state.Text = Tr("✓ يشتغل", "✓ Works"); }
        }
        bool start = Held(Pads.Start) && !Held(Pads.Back);
        if (start && !startWas) Finish();
        startWas = start;
    }

    void Finish()
    {
        if (finished) return; finished = true;
        // nothing picked: L3+R3 while Steam is open (its Home button is Steam's), else what was there
        var button = picked == "home" ? "home" : picked != null || steam ? "sticks" : null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MenuFile)!);
            if (button != null) File.WriteAllText(MenuFile, $"{{ \"button\": \"{button}\" }}\n");
            File.WriteAllText(DoneFile, $"picked={picked ?? "none"} steam={(steam ? "open" : "closed")} {DateTime.Now:yyyy-MM-dd HH:mm}\n");
            Ui.Log($"pad check: done (picked {picked ?? "none"}, menu button {button ?? "as it was"}; " + string.Join(", ", keyRows.Select((k, i) => $"shortcut {i + 1} {(k.done[0] ? "works" : "not tried")}")) + ")");
        }
        catch (Exception e) { Ui.Log("pad check: " + e.Message); }
        Close();
    }
}
