// The controller check (oasis-play padcheck): before the game browser until it is done once (Windows: Start-Games.ps1, Linux: Start.cs),
// and again from Settings. The player sets up and tries every shortcut, and is done when all of them work (out at any time: ○ back /
// held a second, Esc, «اقفل»):
//   1. the button for the in-game menu: the one pressed is the one (Home, the touchpad, Share, L3+R3 held, Select+Start pressed and let go).
//      When Steam opens itself
//      with Home, "Home for Oasis Play only" turns that off in Steam (SteamHome.cs); Home picked while Steam still takes it cannot be kept.
//   2. Select+R1 save, Select+L1 load, Select+R2 fast forward, Select+Start held a second closes the game (that one can be turned off:
//      some other program may use it). Each must light up once. A press to hold fills a bar under it (quick press vs. hold made plain),
//      and "Select + Start for Oasis Play only" (on unless turned off: Tools/startselect-shared.txt) keeps RetroArch from closing the
//      game or opening its own menu with them (EmuDeck's and RetroBat's settings do; Launch.ps1 / PadSetup.RetroArchLines).
// "Done" works only when everything is ticked; "Skip for now" (for a controller that does not work) leaves it for the next start.
// With the controller: up / down move between the buttons, ✕ / A presses (the tests use none of these). Mouse and keyboard work too.
// Saved: Tools/menu-button.json (home / sticks; the touchpad and Share open the menu either way), Tools/close-game-off.txt (Select+Start
// off), Tools/pad-check.txt (done). Pads.MenuButton / play-mode.ps1: until it is done, Steam open = L3+R3.
// No controller connected: nothing is shown, and it comes again at the next start.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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

    readonly StackPanel col = new() { Width = 940 };
    readonly Dictionary<string, (Border box, TextBlock state)> menuRows = new();
    readonly List<(string id, string what, Border box, TextBlock state, Func<bool> held, int holdMs)> keyRows = new();
    readonly HashSet<string> works = new();
    readonly Dictionary<string, Border> bars = new();   // the bars of the presses to hold (L3+R3, Select+Start to close)
    bool ssOurs = true; Button? ssBtn, ssPick; Border? ssBox; TextBlock? ssLong;
    readonly Dictionary<string, DateTime> heldSince = new();
    readonly DispatcherTimer tm = new() { Interval = TimeSpan.FromMilliseconds(30) };
    readonly List<Button> nav = new(); int navAt = -1;
    string? picked; DateTime sticksSince = DateTime.MaxValue, ssSince = DateTime.MaxValue; bool finished, closeOn = true, steamTakes, busy, viaSteam;
    /// Steam's own copy of a controller ("Steam Virtual Gamepad", 28DE:11FF), what Steam Input shows instead of the real one
    static bool SteamPad(Pad p) => p.Vendor == 0x28DE && p.Product == 0x11FF;
    TextBlock? homeNote, steamState, left; Button? steamBtn, closeBtn, doneBtn, nextBtn; Border? steamBox;
    // two steps: 1. the menu button, 2. the shortcuts and Done (one long page was too much at once)
    readonly StackPanel step1 = new(), step2 = new(); int step = 1;
    bool Step1Ok() => menuRows.Count == 0 || (picked != null && !(picked == "home" && steamTakes));
    bool upWas = true, downWas = true, aWas = true;
    readonly string set;

    /// the check, or null when no controller is connected (then nothing is shown)
    /// shared: from Settings inside the games window, whose controllers are already open (this program's own): they are read here while
    /// it shows and stay open after (the games read them again), as a window over the games, not a program of its own
    public static PadCheck? Make(bool shared = false)
    {
        var fake = Environment.GetEnvironmentVariable("OASIS_FAKE_PADCHECK");   // (a picture of it without a controller: xboxseries, ps5 ...)
        if (shared && string.IsNullOrEmpty(fake))
        {
            if (!Pads.Ok) return null;
            Pads.Poll();   // (a pad plugged in since: the list is read again)
            if (!Pads.List.Any(p => p.Handle != IntPtr.Zero)) { Ui.Log("pad check: no controller"); return null; }
            return new PadCheck(null) { shared = true };
        }
        if (string.IsNullOrEmpty(fake))
        {
            var err = Pads.Init(); if (err != null) { Ui.Log("pad check: " + err); return null; }
            for (int i = 0; i < 8 && !Pads.List.Any(p => p.Handle != IntPtr.Zero); i++) { Thread.Sleep(200); Pads.Shutdown(); Pads.Init(); }   // (a wireless pad shows up a moment later)
            if (!Pads.List.Any(p => p.Handle != IntPtr.Zero)) { Ui.Log("pad check: no controller, next time"); Pads.Shutdown(); return null; }
        }
        return new PadCheck(fake);
    }

    bool shared;
    static Bitmap? Asset(string path) { var u = new Uri("avares://oasis-play/Assets/" + path); return AssetLoader.Exists(u) ? new Bitmap(AssetLoader.Open(u)) : null; }

    PadCheck(string? fake)
    {
        Title = Tr("جرّب يد التحكم", "Try your controller"); Background = SettingsView.Dark; FontFamily = Ui.Font;
        FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
        Displays.Aim(this); SettingsView.OasisTheme(this); Tag = "oasis-padcheck";
        if (Shot.File == null) WindowState = WindowState.FullScreen; else { Width = 1280; Height = 1000; }
        Shot.Away(this);   // (--offscreen: a picture outside the screen)
        // the column at any screen size, drawn sharp (text scales as vectors, the button pictures are 256 px)
        // the redesign's n4 picture: over the night oasis (blurred), the keys in the bar at the bottom (Dlg.cs)
        col.Width = 1000;
        Content = Dlg.Stage(new Border { Padding = new Thickness(16), Child = col }, small: false, keys: Tr("✕ اختر      ⇧⇩ فوق وتحت      ○ رجوع      Esc خروج", "✕ Choose      ⇧⇩ Up and down      ○ Back      Esc Leave"));

        // (a real controller before Steam's own copy of one, when both are there)
        var pad = string.IsNullOrEmpty(fake) ? Pads.List.FirstOrDefault(p => p.Handle != IntPtr.Zero && Pads.Leader != 0 && p.Id == Pads.Leader && !SteamPad(p))
            ?? Pads.List.Where(p => p.Handle != IntPtr.Zero).OrderBy(SteamPad).First() : null;
        string kind = pad != null ? Pads.Kind(pad) : fake!; set = pad != null ? Pads.PromptSet(pad) : kind is "ps4" or "ps5" ? kind : "xbox";
        bool hasHome = !Pads.SteamGameMode && (pad == null || (pad.HasGuide && !pad.BuiltIn)),   // (a handheld's own pad: L3+R3; Game Mode: Home is Steam's)
            hasTouch = pad?.HasTouchpad ?? kind is "ps4" or "ps5", hasSticks = pad?.HasStickClicks ?? true,
            // Share: only on a controller that has it (an Xbox Series pad, or one SDL says has it). Not for every Xbox pad: Steam Input
            // turns any controller into an "Xbox 360" one, which has no Share
            hasShare = pad != null ? pad.HasShare || kind == "xboxseries" : kind == "xboxseries";
        // the controller comes as Steam's copy of it (Steam Input on: started from Steam before Oasis Play could turn it off for itself):
        // an "Xbox 360" pad, no touchpad, no Share. Said so, and the check is not kept as done: it comes again with the real controller.
        // Not on the Steam Deck (its own controls are Steam's). OASIS_FAKE_VIASTEAM=1 for a picture
        viaSteam = pad != null ? SteamPad(pad) && !Pads.SteamDeck : Environment.GetEnvironmentVariable("OASIS_FAKE_VIASTEAM") == "1";
        steamTakes = hasHome && (Environment.GetEnvironmentVariable("OASIS_FAKE_STEAMHOME") == "1" || (fake == null && SteamHome.TakesHome()));

        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) }; col.Children.Add(head);
        var img = new Image { Width = 88, Height = 88, Margin = new Thickness(0, 0, 18, 0), Source = Asset($"pads/{kind}.png") };
        // (a white picture: on a dark tile by day, as the buttons' are)
        var pic = Ui.Day && img.Source != null ? new Border { Background = new SolidColorBrush(Color.Parse("#2A2E37")), CornerRadius = new CornerRadius(20), Padding = new Thickness(8, 0), Margin = new Thickness(0, 0, 18, 0), Child = img } : (Control)img; if (pic != img) { img.Margin = default; img.Width = img.Height = 72; } DockPanel.SetDock(pic, Dock.Left); head.Children.Add(pic);
        var hs = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; head.Children.Add(hs);
        hs.Children.Add(new TextBlock { Text = Tr("جرّب يد التحكم قبل ما تلعب", "Try your controller before you play") + R, FontSize = 32, FontWeight = FontWeight.SemiBold, Foreground = SettingsView.White });
        hs.Children.Add(new TextBlock { Text = pad?.Name ?? "Controller", FontSize = 16, Foreground = SettingsView.Gray, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });   // (Left = the start side, in either direction)
        if (viaSteam)
            col.Children.Add(new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 10), Margin = new Thickness(0, 4, 0, 8), Background = SettingsView.Box, BorderThickness = new Thickness(2), BorderBrush = SettingsView.Amber,
                Child = new TextBlock { FontSize = 16, Foreground = SettingsView.Amber, TextWrapping = TextWrapping.Wrap, Text = Tr(
                    "يدك جاية عن طريق Steam Input، عشان كذا تطلع كأنها يد إكس بوكس 360 وبعض أزرارها ما توصل. Oasis Play يطفي Steam Input لنفسه أول مرة تفتحه من برا Steam. أو طفّه أنت الحين: في مكتبة Steam اضغط على Oasis Play بالزر اليمين، وبعدين الخصائص، وبعدين يد التحكم، وافتحه من جديد. وبنسألك هالأسئلة مرة ثانية لما توصل يدك الحقيقية." + R,
                    "Your controller comes through Steam Input, so it shows up as an Xbox 360 controller and some of its buttons don't get through. Oasis Play turns Steam Input off for itself the first time you open it outside Steam. Or turn it off now: in your Steam library right-click Oasis Play, then Properties, then Controller, and open it again. We'll ask these again once your real controller comes through.") } });

        if (viaSteam && SteamHelp.SteamHere)
        {
            var hb = NavBtn(Tr("اقرأ الشرح: يد التحكم وSteam", "Read how: the controller and Steam"), Help); hb.Margin = new Thickness(0, 0, 0, 8); hb.HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right; col.Children.Add(hb);
        }

        // 1. the menu button: the one pressed is the one
        int s1 = col.Children.Count;
        Section(Tr("١. أي زر يفتح قائمة اللعب؟", "1. Which button opens the game menu?"),
            Tr("اضغط الزر اللي تبيه. إذا ما ضاء، برنامج ثاني ماخذه.", "Press the one you want. If it doesn't light up, another program takes it."));
        if (hasHome)
        {
            var (hb, _, htx) = Row(new[] { "home" }, set, Tr("زر الهوم", "The Home button"), null); menuRows["home"] = (hb, RowState(hb));
            homeNote = new TextBlock { FontSize = 14, Foreground = SettingsView.Amber, TextWrapping = TextWrapping.Wrap, IsVisible = false }; htx.Children.Add(homeNote);
            if (steamTakes)
            {
                // Steam opens itself with Home: give it to Oasis Play alone (Steam closes and opens again)
                var sp = new StackPanel(); steamBox = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 10), Margin = new Thickness(0, 3), Background = SettingsView.Box, BorderThickness = new Thickness(2), BorderBrush = SettingsView.Amber, Child = sp };
                sp.Children.Add(new TextBlock { Text = Tr("Steam يفتح نفسه بزر الهوم. تقدر تخلي زر الهوم لـ Oasis Play بس: Steam ينقفل ويرجع يفتح (نص دقيقة)، وزر الهوم ما عاد يفتحه.", "Steam opens itself with the Home button. You can give the Home button to Oasis Play alone: Steam closes and opens again (half a minute), and Home no longer opens it.") + R, FontSize = 15, Foreground = SettingsView.White, TextWrapping = TextWrapping.Wrap });
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0), Spacing = 12 }; sp.Children.Add(row);
                steamBtn = NavBtn(Tr("خلّ زر الهوم لـ Oasis Play بس", "Home for Oasis Play only"), ReleaseSteam); row.Children.Add(steamBtn);
                steamState = new TextBlock { FontSize = 15, Foreground = SettingsView.Accent, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap }; row.Children.Add(steamState);
                col.Children.Add(steamBox);
            }
        }
        if (hasTouch) MenuRow("touch", new[] { "touchpad" }, set, Tr("التاتش باد (اضغطه)", "The touchpad (press it)"));
        if (hasShare) MenuRow("share", new[] { "share" }, "xbox", Tr("زر Share", "The Share button"));
        if (hasSticks) MenuRow("sticks", new[] { "l3", "r3" }, set, Tr("العصاتين: اضغطهم لتحت وثبّتهم شوي", "Both sticks: press them in and hold a moment"), "sticks");
        MenuRow("startselect", new[] { "select", "options" }, set, Tr("Select و Start: ضغطة سريعة مع بعض", "Select and Start: a quick press together"));
        // once another button is picked, Select + Start pressed while trying the shortcuts below (closing the game uses them too) no longer
        // takes the menu: this button does (it shows only then)
        ssPick = NavBtn(Tr("خلّه زر القائمة", "Make it the menu button"), () => Pick("startselect")); ssPick.IsVisible = false;
        { var sb = menuRows["startselect"].box; var dp = (DockPanel)sb.Child!; ssPick.VerticalAlignment = VerticalAlignment.Center; ssPick.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(ssPick, Dock.Right); dp.Children.Insert(1, ssPick); }
        ssLong = new TextBlock { FontSize = 14, Foreground = SettingsView.Amber, TextWrapping = TextWrapping.Wrap, IsVisible = false, Text = Tr("طوّلت: تثبيتهم يقفل اللعبة. للقائمة اضغطهم وفكّهم على طول.", "Held too long: holding them closes the game. For the menu, press and let go at once.") + R };
        ((StackPanel)((DockPanel)menuRows["startselect"].box.Child!).Children.OfType<StackPanel>().Last()).Children.Add(ssLong);
        // the one to take when unsure: Home (when Steam is not on it), else the touchpad, Share, the sticks, Select + Start
        var rec = new[] { hasHome && !steamTakes ? "home" : "", "touch", hasShare ? "share" : "", "sticks", "startselect" }.FirstOrDefault(k => k != "" && menuRows.ContainsKey(k));
        if (rec != null) ((StackPanel)((DockPanel)menuRows[rec].box.Child!).Children.OfType<StackPanel>().Last()).Children.Add(new TextBlock { Text = Tr("موصى به ليدك", "Recommended for your controller") + R, FontSize = 14, FontWeight = FontWeight.Medium, Foreground = SettingsView.Accent, Margin = new Thickness(0, 2, 0, 0) });
        if (menuRows.Count == 0) SettingsView.Text(col, Tr("يد التحكم هذي ما فيها زر يفتح القائمة داخل اللعبة. استخدم يد بلايستيشن أو إكس بوكس.", "This controller has no button that can open the in-game menu. Use a PlayStation or Xbox controller."), 16, SettingsView.Amber);

        // step 1's end: Next (once a button is picked), Skip
        var foot1 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(0, 18, 0, 0) }; col.Children.Add(foot1);
        nextBtn = NavBtn(Tr("التالي", "Next"), () => ShowStep(2), main: true); nextBtn.FontSize = 18; foot1.Children.Add(nextBtn);
        foot1.Children.Add(NavBtn(Tr("اقفل", "Close"), Skip));

        // 2. the shortcuts while playing: each must light up once
        int s2 = col.Children.Count;
        Section(Tr("٢. جرّب الاختصارات وقت اللعب", "2. Try the shortcuts for playing"), Tr("اضغط كل واحد، ويضيء لما يوصل.", "Press each one; it lights up when it gets through."));
        KeyRow("save", new[] { "select", "r1" }, Tr("احفظ مكانك", "Save your spot"), () => Both(Pads.Back, Pads.R1), 0, null);
        KeyRow("load", new[] { "select", "l1" }, Tr("رجّع مكان محفوظ", "Load a saved spot"), () => Both(Pads.Back, Pads.L1), 0, null);
        KeyRow("fast", new[] { "select", "r2" }, Tr("فك الفريمات", "Frame Unlock"), () => Held(Pads.Back) && Trigger(), 0, null);
        closeBtn = NavBtn("", ToggleClose);
        KeyRow("close", new[] { "select", "options" }, Tr("قفل اللعبة: ثبّت Select و Start ثانية", "Close the game: hold Select and Start a second"), () => Both(Pads.Back, Pads.Start), Pads.CloseHoldMs, closeBtn);
        // Select + Start for Oasis Play only: RetroArch neither closes the game nor opens its menu with them (shown while they are ours)
        {
            var sp = new StackPanel(); ssBox = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 10), Margin = new Thickness(0, 3), Background = SettingsView.Box, BorderThickness = new Thickness(2), BorderBrush = SettingsView.Dim, Child = sp };
            var top = new DockPanel(); sp.Children.Add(top);
            ssBtn = NavBtn("", () => { ssOurs = !ssOurs; Ui.Log("pad check: Select+Start for Oasis Play only: " + (ssOurs ? "on" : "off")); ShowSs(); }); DockPanel.SetDock(ssBtn, Dock.Right); top.Children.Add(ssBtn);
            top.Children.Add(new TextBlock { Text = Tr("Select و Start لـ Oasis Play بس", "Select and Start for Oasis Play only") + R, FontSize = 18, Foreground = SettingsView.White, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = Tr("عشان RetroArch ما يقفل اللعبة فيهم بالغلط.", "So RetroArch can't close the game with them by mistake.") + R, FontSize = 14, Foreground = SettingsView.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });
            col.Children.Add(ssBox);
        }
        closeOn = !File.Exists(Pads.CloseOffFile); ssOurs = !File.Exists(Pads.StartSelectSharedFile); ShowClose();

        // what is left, then Done / Skip
        left = new TextBlock { FontSize = 17, FontWeight = FontWeight.Medium, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 18, 0, 8) }; col.Children.Add(left);
        var foot = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 }; col.Children.Add(foot);
        doneBtn = NavBtn(Tr("خلّصت، كل شي تمام", "Done, everything works"), Finish, main: true); doneBtn.FontSize = 18; foot.Children.Add(doneBtn);
        foot.Children.Add(NavBtn(Tr("رجوع", "Back"), () => ShowStep(1)));
        var skip = NavBtn(Tr("اقفل", "Close"), Skip); foot.Children.Add(skip);
        if (SteamHelp.SteamHere && !viaSteam) foot.Children.Add(NavBtn(Tr("يد التحكم وSteam", "The controller and Steam"), Help));   // (Steam on this PC: what it does to the controller)
        var aName = set == "xbox" ? "A" : "✕";
        SettingsView.Text(col, Tr($"امشِ بين الأزرار بالأسهم واضغط {aName}. «اقفل» يطلّعك الحين، وإذا ما خلّصت ترجع لك الصفحة المرة الجاية.", $"Move between the buttons with the arrows and press {aName}. \"Close\" leaves now; if you didn't finish, this page comes back next time."), 14, SettingsView.Gray, false, "0,12,0,0");
        // the two steps out of the column into their own panels (the last line, how to move, stays under both)
        {
            var kids = col.Children.ToList(); int end = kids.Count - 1;
            for (int i = s1; i < end; i++) { col.Children.Remove(kids[i]); (i < s2 ? step1 : step2).Children.Add(kids[i]); }
            col.Children.Insert(s1, step2); col.Children.Insert(s1, step1);
            ((Control)step1.Children[0]).Margin = ((Control)step2.Children[0]).Margin = new Thickness(0, 14, 0, 4);
        }
        step = menuRows.Count == 0 ? 2 : 1; step1.IsVisible = step == 1; step2.IsVisible = step == 2;
        Refresh();

        KeyDown += (_, e) => { if (e.Key == Key.Escape && !helpOpen) Skip(); };
        if (fake != null && Environment.GetEnvironmentVariable("OASIS_FAKE_PICK") is { Length: > 0 } fp) Pick(fp);
        if (fake != null && Environment.GetEnvironmentVariable("OASIS_FAKE_STEP") == "2") ShowStep(2);   // (a picture of step 2, with OASIS_FAKE_PICK)
        // (test without a controller: OASIS_FAKE_PRESS=3:guide,5:l3+r3,7:select+r1 ... seconds after it opens, each held 0.7 s, 1.2 s with start;
        // r2 = the trigger; up / down / a = the buttons below)
        if (fake != null && Environment.GetEnvironmentVariable("OASIS_FAKE_PRESS") is { Length: > 0 } fpr)
        {
            var t0 = DateTime.Now; var names = new Dictionary<string, int> { ["guide"] = Pads.Guide, ["touchpad"] = Pads.Touchpad, ["share"] = Pads.Misc1, ["l3"] = Pads.L3, ["r3"] = Pads.R3, ["select"] = Pads.Back, ["r1"] = Pads.R1, ["l1"] = Pads.L1, ["start"] = Pads.Start, ["up"] = Pads.Up, ["down"] = Pads.Down, ["a"] = Pads.South, ["b"] = Pads.East, ["r2"] = -1 };
            var plan = fpr.Split(',').Select(x => x.Split(':')).Select(x => (t: double.Parse(x[0], System.Globalization.CultureInfo.InvariantCulture), b: x[1].Split('+').Select(k => names[k]).ToArray(), d: x.Length > 2 ? double.Parse(x[2], System.Globalization.CultureInfo.InvariantCulture) : -1)).ToList();
            heldNow = b => plan.Any(p => p.b.Contains(b) && (DateTime.Now - t0).TotalSeconds is var s && s >= p.t && s < p.t + (p.d > 0 ? p.d : p.b.Contains(Pads.Start) ? 1.2 : 0.4));
        }
        if (fake == null || heldNow != null) { tm.Tick += (_, _) => Tick(); tm.Start(); }
        Opened += (_, _) => { Shot.Activate(this); if (navAt < 0) Move(1); Shot.After(this); };   // (the highlight on the first button from the start)
        Closed += (_, _) => { tm.Stop(); if (fake == null && !shared) Pads.Shutdown(); if (!finished) Ui.Log("pad check: closed before done, again next time"); };
    }

    static Func<int, bool>? heldNow;   // (the test's presses)
    static bool Held(int b) => heldNow?.Invoke(b) ?? b >= 0 && Pads.List.Any(p => p.Handle != IntPtr.Zero && Pads.Held(p, b));
    static bool Both(int a, int b) => heldNow != null ? heldNow(a) && heldNow(b) : Pads.List.Any(p => p.Handle != IntPtr.Zero && Pads.Held(p, a) && Pads.Held(p, b));
    static bool Trigger() => heldNow?.Invoke(-1) ?? Pads.List.Any(p => p.Handle != IntPtr.Zero && Pads.Axis(p, 5) > 20000);

    void Section(string title, string hint)
    {
        SettingsView.Text(col, title, 22, SettingsView.White, true, "0,30,0,4");
        SettingsView.Text(col, hint, 15, SettingsView.Gray, false, "0,0,0,10");
    }
    Button NavBtn(string text, Action click, bool main = false)
    {
        var b = SettingsView.Btn(text, main, "22,9,22,9"); b.FontSize = 16; b.BorderThickness = new Thickness(3);
        SettingsView.Pill(b, main);   // (Settings' pill: round, the shine as the highlight comes on it; Ring paints the highlight's line)
        b.Click += (_, _) => click(); b.GotFocus += (_, _) => { navAt = nav.IndexOf(b); Ring(); };
        nav.Add(b); return b;
    }
    /// by day: the buttons' pictures (white lines) on a dark tile, as "Try your controller" has them (PadTest.cs)
    static Border DarkTile(StackPanel bp)
    {
        var t = new Border { Background = new SolidColorBrush(Color.Parse("#2A2E37")), CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 4), VerticalAlignment = VerticalAlignment.Center, Child = bp }; DockPanel.SetDock(t, Dock.Left); return t;
    }
    static TextBlock RowState(Border b) => ((DockPanel)b.Child!).Children.OfType<TextBlock>().First();
    (Border box, TextBlock state, StackPanel text) Row(string[] pics, string pset, string what, Control? extra, string? bar = null)
    {
        var row = new DockPanel();
        var bd = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(18, 10), Margin = new Thickness(0, 4), Background = SettingsView.Box, BorderThickness = new Thickness(2), BorderBrush = SettingsView.Dim, Child = row };
        var bp = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(bp, Dock.Left);
        for (int k = 0; k < pics.Length; k++)
        {
            if (k > 0) bp.Children.Add(new TextBlock { Text = "+", Foreground = Ui.Day ? Brushes.White : SettingsView.Gray, FontSize = 22, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0) });
            bp.Children.Add(new Image { Width = 42, Height = 42, Source = Asset($"prompts/{pset}/{pics[k]}.png") });
        }
        if (Ui.Day) row.Children.Add(DarkTile(bp)); else row.Children.Add(bp);
        var state = new TextBlock { FontSize = 16, FontWeight = FontWeight.Medium, Foreground = SettingsView.Accent, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        DockPanel.SetDock(state, Dock.Right); row.Children.Add(state);
        if (extra != null) { extra.VerticalAlignment = VerticalAlignment.Center; extra.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(extra, Dock.Right); row.Children.Add(extra); }
        var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
        tx.Children.Add(new TextBlock { Text = what + R, FontSize = 19, Foreground = SettingsView.White, TextWrapping = TextWrapping.Wrap });
        if (bar != null)   // a press to hold: a bar that fills while it is held
        {
            var fill = new Border { Width = 0, Height = 6, CornerRadius = new CornerRadius(3), Background = SettingsView.Accent, HorizontalAlignment = HorizontalAlignment.Left };
            tx.Children.Add(new Border { Width = 240, Height = 6, CornerRadius = new CornerRadius(3), Background = SettingsView.Dim, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 2), Child = fill });
            bars[bar] = fill;
        }
        row.Children.Add(tx);
        col.Children.Add(bd); return (bd, state, tx);
    }
    void MenuRow(string id, string[] pics, string pset, string what, string? bar = null) { var (b, s, _) = Row(pics, pset, what, null, bar); menuRows[id] = (b, s); }
    void SetBar(string id, double part) { if (bars.TryGetValue(id, out var f)) f.Width = 240 * Math.Clamp(part, 0, 1); }
    void KeyRow(string id, string[] pics, string what, Func<bool> held, int holdMs, Control? extra) { var (b, s, _) = Row(pics, set, what, extra, holdMs > 0 ? id : null); keyRows.Add((id, what, b, s, held, holdMs)); }

    void Pick(string id)
    {
        if (picked == id || !menuRows.ContainsKey(id)) return;
        picked = id; Ui.Log("pad check: the menu button is " + id);
        foreach (var (k, (box, state)) in menuRows)
        {
            box.BorderBrush = k == id ? SettingsView.Accent : SettingsView.Dim;
            state.Text = k == id ? Tr("✓ هذا اللي يفتح القائمة", "✓ This one opens the menu") : "";
        }
        if (ssLong != null) ssLong.IsVisible = false;
        if (ssPick != null) { bool was = ssPick.IsFocused; ssPick.IsVisible = id != "startselect"; if (was && !ssPick.IsVisible) Move(1); }
        ShowSs(); Refresh();
    }

    void ToggleClose()
    {
        closeOn = !closeOn; Ui.Log("pad check: Select+Start closes the game: " + (closeOn ? "on" : "off")); ShowClose(); Refresh();
    }
    void ShowClose()
    {
        if (closeBtn == null) return;
        closeBtn.Content = closeOn ? Tr("شغّال · طفّه", "On · turn off") : Tr("مطفي · شغّله", "Off · turn on");
        var r = keyRows.FirstOrDefault(k => k.id == "close"); if (r.box == null) return;
        r.box.Opacity = closeOn ? 1 : 0.6;
        r.state.Text = closeOn && works.Contains("close") ? Tr("✓ يشتغل", "✓ Works") : "";
        ShowSs();
    }
    void ShowSs()
    {
        if (ssBox == null) return;
        ssBox.IsVisible = picked == "startselect" || closeOn;   // (only while Select + Start do something of ours)
        ssBox.BorderBrush = ssOurs ? SettingsView.Accent : SettingsView.Dim;
        ssBtn!.Content = ssOurs ? Tr("شغّال · طفّه", "On · turn off") : Tr("مطفي · شغّله", "Off · turn on");
    }

    void ReleaseSteam()
    {
        if (busy || !steamTakes) return; busy = true; steamBtn!.IsEnabled = false;
        void Say(string s) => Dispatcher.UIThread.Post(() => { steamState!.Foreground = SettingsView.Gray; steamState.Text = s; });
        Task.Run(() =>
        {
            string? err = Environment.GetEnvironmentVariable("OASIS_FAKE_STEAMHOME") == "1" ? null : SteamHome.Release(Say);
            Dispatcher.UIThread.Post(() =>
            {
                busy = false;
                if (err == null) { steamTakes = false; steamState!.Foreground = SettingsView.Accent; steamState.Text = Tr("✓ زر الهوم صار لـ Oasis Play بس", "✓ The Home button is Oasis Play's alone"); steamBox!.BorderBrush = SettingsView.Accent; steamBtn.IsVisible = false; }
                else { steamBtn.IsEnabled = true; steamState!.Foreground = SettingsView.Amber; steamState.Text = err; }
                Refresh(); Activate();
            });
        });
    }

    /// what is left: Done only when nothing is
    List<string> Left()
    {
        var l = new List<string>();
        if (picked == null && menuRows.Count > 0) l.Add(Tr("اختر زر القائمة", "pick the menu button"));
        else if (picked == "home" && steamTakes) l.Add(Tr("زر الهوم يفتح Steam بعد: خلّه لـ Oasis Play بس، أو اختر زر ثاني", "Home still opens Steam: make it Oasis Play's alone, or pick another button"));
        foreach (var k in keyRows) if (!works.Contains(k.id) && (k.id != "close" || closeOn)) l.Add(Tr("جرّب «", "try \"") + k.what + Tr("»", "\""));
        return l;
    }
    void ShowStep(int s)
    {
        if (s == 2 && !Step1Ok()) return;
        step = s; step1.IsVisible = s == 1; step2.IsVisible = s == 2; Ui.Log("pad check: step " + s);
        navAt = -1; Move(1); Refresh();
    }
    void Refresh()
    {
        if (homeNote != null) { homeNote.IsVisible = steamTakes; homeNote.Text = Tr("Steam ياخذه بعد: يفتح Steam مع القائمة", "Steam takes it too: it opens Steam with the menu") + R; }
        var l = Left();
        left!.Text = (l.Count == 0 ? Tr("✓ كل شي تمام", "✓ Everything works") : Tr("باقي: ", "Left: ") + string.Join(Tr("، ", ", "), l)) + R;
        left.Foreground = l.Count == 0 ? SettingsView.Accent : SettingsView.Amber;
        doneBtn!.IsEnabled = l.Count == 0;
        if (nextBtn != null) nextBtn.IsEnabled = Step1Ok();
        if (step == 1) { if (nextBtn != null && Step1Ok() && navAt != nav.IndexOf(nextBtn)) { navAt = nav.IndexOf(nextBtn); nextBtn.Focus(); Ring(); } }
        else if (l.Count == 0 && navAt != nav.IndexOf(doneBtn)) { navAt = nav.IndexOf(doneBtn); Ring(); }
    }
    void Ring()
    {
        for (int i = 0; i < nav.Count; i++) { nav[i].BorderBrush = i == navAt ? SettingsView.Amber : SettingsView.BtnLine; SettingsView.SetPillRing(nav[i], i == navAt ? SettingsView.Amber : null); }
    }
    void Move(int d)
    {
        var on = nav.Where(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled).ToList(); if (on.Count == 0) return;
        int at = navAt >= 0 && navAt < nav.Count ? on.IndexOf(nav[navAt]) : -1;
        at = at < 0 ? (d > 0 ? 0 : on.Count - 1) : (at + d + on.Count) % on.Count;
        navAt = nav.IndexOf(on[at]); on[at].Focus(); Ring();
    }

    // "The controller and Steam" (SteamHelp.cs) over this page; the page's own reading of the controller waits while it is open
    bool helpOpen;
    async void Help()
    {
        if (helpOpen) return; helpOpen = true;
        try { await new SteamHelp(true).ShowDialog(this); } catch (Exception e) { Ui.Log("steam help: " + e.Message); }
        helpOpen = false; upWas = downWas = aWas = true; bBlock = true;   // (the press that closed it is not taken here too)
    }
    DateTime bSince = DateTime.MaxValue; bool bBlock = true;   // (○: held from before the page opened is not a press here)

    void Tick()
    {
        if (finished || helpOpen) return;
        if (heldNow == null) Pads.Poll();   // (reads the controllers once; Held below uses what it read)
        if (Held(Pads.Guide)) Pick("home");
        else if (Held(Pads.Touchpad)) Pick("touch");
        else if (Held(Pads.Misc1)) Pick("share");
        if (Both(Pads.L3, Pads.R3)) { if (sticksSince == DateTime.MaxValue) sticksSince = DateTime.Now; else if ((DateTime.Now - sticksSince).TotalMilliseconds >= Pads.SticksHoldMs) Pick("sticks"); }
        else sticksSince = DateTime.MaxValue;
        SetBar("sticks", sticksSince == DateTime.MaxValue ? 0 : (DateTime.Now - sticksSince).TotalMilliseconds / Pads.SticksHoldMs);
        // Select+Start pressed together and let go before a second (held a second, it is the close row below; then a word on the difference)
        if (Both(Pads.Back, Pads.Start)) { if (ssSince == DateTime.MaxValue) ssSince = DateTime.Now; }
        else
        {
            if (ssSince != DateTime.MaxValue)
            {
                bool quick = (DateTime.Now - ssSince).TotalMilliseconds < Pads.CloseHoldMs;
                // (only while nothing is picked: after that they are the close test's and the shortcuts' below; "Make it the menu button" takes it)
                if (picked == null) { if (quick) Pick("startselect"); else if (ssLong != null) ssLong.IsVisible = true; }
            }
            ssSince = DateTime.MaxValue;
        }
        foreach (var (id, _, box, state, held, holdMs) in keyRows)
        {
            bool on = held() && (id != "close" || closeOn);
            if (!on) { heldSince.Remove(id); SetBar(id, 0); box.BorderBrush = works.Contains(id) && (id != "close" || closeOn) ? SettingsView.Green : SettingsView.Dim; continue; }
            box.BorderBrush = SettingsView.Accent;
            if (!heldSince.ContainsKey(id)) heldSince[id] = DateTime.Now;
            if (holdMs > 0) SetBar(id, (DateTime.Now - heldSince[id]).TotalMilliseconds / holdMs);
            if (!works.Contains(id) && (DateTime.Now - heldSince[id]).TotalMilliseconds >= holdMs) { works.Add(id); state.Text = Tr("✓ يشتغل", "✓ Works"); Ui.Log("pad check: works: " + id); Refresh(); }
        }
        // ○ / B (none of the tests uses it): a press goes back (step 2 to step 1, step 1 out: "Skip for now"), held a second it leaves from
        // anywhere. (There was no ○ at all: the only way out with a controller was down to «تخطّي الحين» and ✕, and players stayed stuck)
        if (Held(Pads.East))
        {
            if (!bBlock) { if (bSince == DateTime.MaxValue) bSince = DateTime.Now; else if ((DateTime.Now - bSince).TotalMilliseconds >= 1000) { Ui.Log("pad check: ○ held: out"); Skip(); return; } }
        }
        else
        {
            if (!bBlock && bSince != DateTime.MaxValue) { bSince = DateTime.MaxValue; if (step == 2 && menuRows.Count > 0) ShowStep(1); else { Ui.Log("pad check: ○: out"); Skip(); return; } }
            bSince = DateTime.MaxValue; bBlock = false;
        }
        // the buttons below: up / down (the D-pad or the left stick), ✕ / A (none of the tests uses them)
        int sy = heldNow != null ? 0 : Pads.List.Where(p => p.Handle != IntPtr.Zero).Select(p => Pads.Axis(p, 1)).OrderByDescending(Math.Abs).FirstOrDefault();
        bool up = Held(Pads.Up) || sy < -20000 || (upWas && sy < -10000), down = Held(Pads.Down) || sy > 20000 || (downWas && sy > 10000), a = Held(Pads.South);
        if (up && !upWas) Move(-1);
        if (down && !downWas) Move(1);
        if (a && !aWas && navAt >= 0 && navAt < nav.Count && nav[navAt].IsEffectivelyEnabled && nav[navAt].IsEffectivelyVisible) nav[navAt].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        upWas = up; downWas = down; aWas = a;
    }

    void Skip()
    {
        if (finished) return; finished = true;
        Ui.Log("pad check: skipped, again next time (" + string.Join(", ", Left()) + ")");
        Close();
    }
    void Finish()
    {
        if (finished || Left().Count > 0) return; finished = true;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MenuFile)!);
            if (picked != null) File.WriteAllText(MenuFile, $"{{ \"button\": \"{(picked is "home" or "startselect" ? picked : "sticks")}\", \"own\": {(picked is "touch" or "share" ? "true" : "false")} }}\n"); Pads.RereadMenu();
            if (closeOn) File.Delete(Pads.CloseOffFile); else File.WriteAllText(Pads.CloseOffFile, "off\n");
            if (ssOurs) File.Delete(Pads.StartSelectSharedFile); else File.WriteAllText(Pads.StartSelectSharedFile, "shared\n");
            if (!viaSteam) File.WriteAllText(DoneFile, $"picked={picked ?? "none"} close={(closeOn ? "on" : "off")} {DateTime.Now:yyyy-MM-dd HH:mm}\n");
            Ui.Log($"pad check: done (menu {picked ?? "none"}, Select+Start close {(closeOn ? "on" : "off")}, works: {string.Join(" ", works)})");
        }
        catch (Exception e) { Ui.Log("pad check: " + e.Message); }
        Close();
    }
}
