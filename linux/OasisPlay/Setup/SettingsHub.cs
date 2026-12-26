// Settings ("Oasis Play - Settings"): a home page with the sections (Windows and Linux).
// Not every page one after another (with the emulators they were 21): each section opens its page(s), "Systems and emulators" lists
// every emulator in a line with its picture, and "Save the changes" is always at the bottom. The first install stays step by step.
// The icons: Font Awesome Free (solid; payload/Tools/GameLauncher/fonts/fa-solid-900.ttf inside the program, CC BY 4.0 / OFL).
using Avalonia.VisualTree;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public partial class SettingsView
{
    bool hub, inSection; Control? secUp; string secTitle = "";
    DispatcherUnhandledExceptionEventHandler? onError;
    StackPanel pHome = null!, pEmus = null!;
    Control? advBtn, unBtn, langRowCtl;
    readonly List<(JsonNode e, Control page)> emuPages = new();
    record Section(string Key, int Icon, string Name, string Sub, Func<Control[]> Pages);
    List<Section> sections = new();
    static readonly FontFamily IconFont = new("avares://oasis-play/Assets/fa#Font Awesome 7 Free");
    static IBrush OasisTile() => new LinearGradientBrush { StartPoint = Rel(0, 0), EndPoint = Rel(1, 1), GradientStops = { new GradientStop(Color.Parse(Ui.C("#8AEBE0")), 0), new GradientStop(Color.Parse(Ui.C("#3FC7B8")), 1) } };   // (the look's accent: sand, or orange in the light look)
    /// the mockups' line icon for this Font Awesome code (LineIcons.cs; a bit bigger than the mark it replaces), else Font Awesome's
    internal static Control Ico(int code, double size, IBrush fg) => LineIcons.Make(code, size, fg) ?? FaIcon(code, size * 0.8, fg);
    internal static TextBlock FaIcon(int code, double size, IBrush fg) => new() { Text = char.ConvertFromUtf32(code), FontFamily = IconFont, FontWeight = FontWeight.Black, FontSize = size, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };

    // ---- Settings > Playing > "Handheld device": only on a device with a battery (a Steam Deck, a handheld, a laptop); Tools/handheld.json (Handheld.cs), as on Windows
    StackPanel? pHandheld; RadioButton? hhDockKeep, hhQHigh; CheckBox? hhSaveLow, hhSaveSleep, hhSaver, hhBigText;
    void BuildHandheld()
    {
        if (!Handheld.HasBattery()) return;
        var now = Handheld.Load();
        // the first install shows it as a step (after "Your PC") with its choices ready, and the welcome page says what was found
        var name = Handheld.Name();
        var p = settings ? Step(Tr("الجهاز المحمول", "Handheld device"), Tr("لأجهزة مثل Steam Deck وROG Ally وLegion Go، واللابتوب. هالصفحة تطلع بس في الأجهزة اللي فيها بطارية.", "For devices like the Steam Deck, ROG Ally and Legion Go, and laptops. This page shows only on devices with a battery."))
            : name != "" ? Step(Tr("الجهاز المحمول", "Handheld device"), Tr($"جهازك {name}، فاخترنا لك إعدادات المحمول وهذي جاهزة. غيّر اللي تبيه، وتلقاها بعدين في الإعدادات › اللعب › الجهاز المحمول.", $"Your device is a {name}, so the handheld settings are chosen for you and ready below. Change what you like; they are in Settings › Playing › Handheld device later too."))
            : Step(Tr("جهاز فيه بطارية", "A device with a battery"), Tr("جهازك فيه بطارية (لابتوب أو جهاز محمول)، فهذي إعدادات الشاشة والبطارية جاهزة. غيّر اللي تبيه، وتلقاها بعدين في الإعدادات › اللعب › الجهاز المحمول.", "Your device has a battery (a laptop or a handheld), so these screen and battery settings are ready. Change what you like; they are in Settings › Playing › Handheld device later too."));
        pHandheld = p; titles[p] = settings || name != "" ? Tr("الجهاز المحمول", "Handheld device") : Tr("جهاز فيه بطارية", "A device with a battery");
        if (!settings)
        {
            var box = new Border { Background = Ui.B("#1A1D25"), BorderBrush = Sand, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 10), Margin = T("0,12,0,4") };
            var bs = new StackPanel(); box.Child = bs;
            Text(bs, name != "" ? Tr($"لقينا جهازك: {name}", $"We found your device: {name}") : Tr("جهازك فيه بطارية", "Your device has a battery"), 18, Sand, true, "0,0,0,4");
            var lv = Hardware.Auto switch { "small" => Tr("حوالي 720p إلى 900p", "about 720p to 900p"), "mid" => Tr("1440p، والأجهزة الثقيلة على 1080p", "1440p, the heavy systems at 1080p"), "desktop" => "1440p", "high" => "4K", _ => Tr("حوالي 1080p", "about 1080p") };
            var scr = $"\u2066{Hardware.ScreenW}×{Hardware.ScreenH}\u2069";   // (left-to-right isolate: 1280×800 stays in that order inside an Arabic line; marks alone did not do it here)
            Text(bs, name != "" ? Tr($"شاشته {scr}، فاخترنا لك دقة على قدها وعلى قد قوته: {lv}، والأداء أولاً. وفيه خطوة \"الجهاز المحمول\": وش يصير لما تشبكه على شاشة أو تلفزيون، والبطارية، والخط.", $"Its screen is {scr}, so the resolution is chosen to fit it and its strength: {lv}, performance first. A \"Handheld device\" step has what happens when you plug it into a screen or TV, the battery and the text size.")
                : Tr("فيه خطوة لإعدادات الشاشة والبطارية: وش يصير لما تشبكه على شاشة، وتنبيهات البطارية، والحفظ قبل ما تخلص.", "A step has the screen and battery settings: what happens when you plug in a screen, battery notices, and saving before it runs out."), 14, White, false, "0,0,0,0");
            var wp = (Panel)pWelcome; var idx = langRowCtl != null ? wp.Children.IndexOf(langRowCtl) : -1; wp.Children.Insert(idx < 0 ? wp.Children.Count : idx, box);
        }
        // (the words under a choice belong to it: inside it, so its box holds both and a press on them picks it)
        Control Both(string t, string w)
        {
            var sp = new StackPanel(); sp.Children.Add(new TextBlock { Text = t + L, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.Medium });
            if (w != "") sp.Children.Add(new TextBlock { Text = w + L, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = Gray, Margin = new Thickness(0, 2, 0, 0) }); return sp;
        }
        RadioButton R(string group, string text, bool on, string what) { var r = new RadioButton { GroupName = group, Content = settings ? new TextBlock { Text = text + L } : Both(text, what), Tag = what, IsChecked = on, FontSize = 16, Margin = T("0,4,0,4") }; p.Children.Add(r); return r; }
        CheckBox C(string text, bool on, string what) { var c = new CheckBox { Content = Both(text, what), IsChecked = on, FontSize = 16, Margin = T("0,4,0,6") }; p.Children.Add(c); return c; }
        Text(p, Tr("لما تشبكه على شاشة أو تلفزيون", "When you plug it into a screen or TV"), 18, White, true, "0,8,0,4");
        R("hhdock", Tr("العب على الشاشة الكبيرة (موصى به)", "Play on the big screen (recommended)"), now.Dock == "screen", Tr("لما تفتح Oasis Play والجهاز شابك على شاشة، شاشة الجهاز تطفى، والقوائم والألعاب تطلع على الشاشة الكبيرة بس، والسويتش يشتغل زي لما يكون في الـDock. ولما تفصل الشاشة، كل شي يرجع لشاشة الجهاز. في وضع الألعاب حق Steam، ‏Steam هو اللي ينقل الصورة.", "When Oasis Play opens with a screen plugged in, the device's own screen goes dark, the menus and games show on the big screen only, and the Switch plays as if in its dock. Unplug the screen and everything goes back to the device. In Steam's Game Mode, Steam moves the picture itself."));
        hhDockKeep = R("hhdock", Tr("لا تغيّر الشاشات", "Don't change the screens"), now.Dock == "keep", Tr("يفتح Oasis Play على الشاشات زي ما هي.", "Oasis Play opens on the screens as they are."));
        Text(p, Tr("شبكت الشاشة وOasis Play مفتوح؟ اقفله وافتحه من جديد.", "Plugged in the screen while Oasis Play is open? Close it and open it again."), 14, Amber, false, "0,0,0,8");
        Text(p, Tr("الجودة على الشاشة الكبيرة", "Quality on the big screen"), 18, White, true, "0,14,0,4");
        R("hhq", Tr("نفس جودة الجهاز (موصى به)", "The same as on the device (recommended)"), now.DockQuality == "same", Tr("نفس الأداء اللي على شاشة الجهاز.", "The same smooth play as on its own screen."));
        hhQHigh = R("hhq", Tr("أعلى", "Higher"), now.DockQuality == "higher", Hardware.Auto == "small" ? Tr("دقة 1080p على الشاشة الكبيرة. بعض الألعاب ممكن تثقل.", "1080p on the big screen. Some games may slow down.") : Tr("دقة 1440p للأجهزة الخفيفة، و1080p لبلايستيشن 3 والسويتش ووي يو. بعض الألعاب ممكن تثقل.", "1440p for the lighter systems, 1080p for PlayStation 3, Switch and Wii U. Some games may slow down."));
        Text(p, Tr("البطارية", "Battery"), 18, White, true, "0,14,0,4");
        Text(p, Tr("نسبة بطارية الجهاز تطلع في القائمة داخل اللعبة جنب بطارية يد التحكم، ويطلع تنبيه فوق اللعبة لما تنزل لـ15٪ ثم 10٪.", "The device's battery shows in the in-game menu next to the controllers', and a notice shows over the game at 15% and again at 10%."), 14, Gray, false, "0,0,0,8");
        hhSaveLow = C(Tr("احفظ مكانك لما توصل البطارية 5٪", "Save your spot when the battery reaches 5%"), now.SaveLow, Tr("ينحفظ مكانك لحاله (زي Select + R1، في نفس الخانة)، وتطلع لك رسالة تقول اشبك الشاحن.", "The game's state is saved by itself (like Select + R1, in the same slot), and a message tells you to plug in the charger."));
        hhSaveSleep = C(Tr("احفظ مكانك قبل ما ينام الجهاز", "Save your spot before the device sleeps"), now.SaveSleep, Tr("لما تضغط زر التشغيل أو ينام الجهاز وأنت تلعب، ينحفظ مكانك أول. ترجع له بـ Select مع L1، أو من «رجّع مكان محفوظ» في قائمة اللعب.", "When you press the power button or the device goes to sleep mid-game, your spot is saved first. Get back to it with Select + L1, or \"Load a saved spot\" in the in-game menu."));
        hhSaver = C(Tr("وفّر البطارية وأنت تلعب بدون شاحن", "Save battery while playing without the charger"), now.Saver, Tr("النظام يشتغل على وضع \"توفير الطاقة\" طول ما اللعبة شغّالة والجهاز مو على الشاحن، ويرجع زي ما كان بعدها. البطارية تطوّل، بس الألعاب الثقيلة ممكن تصير أبطأ.", "The system runs in \"power saver\" while a game plays and the device is not on the charger, and goes back to how it was after. The battery lasts longer, but heavy games may run slower."));
        Text(p, Tr("الخط", "Text"), 18, White, true, "0,14,0,4");
        hhBigText = C(Tr("خط أكبر على شاشة الجهاز", "Larger text on the device's screen"), now.BigText, Tr("قائمة الألعاب تكبر خطوطها على شاشة الجهاز الصغيرة، وترجع عادية على الشاشة الكبيرة. تتغير لما تفتح البرنامج.", "The game list's text is larger on the device's small screen, and normal on a big screen. It changes when Oasis Play opens."));
        Text(p, Tr("أزرار الجهاز نفسه تشتغل كيد تحكم للاعب الأول.", "The device's own buttons work as player 1's controller."), 14, Gray, false, "0,10,0,0");
    }
    /// the page's choices into Tools/handheld.json (when "Save the changes" is pressed)
    void SaveHandheld()
    {
        if (pHandheld == null) return;
        Handheld.Save(HandheldChoices());
    }
    Handheld.Choices HandheldChoices() => new() { Dock = hhDockKeep!.IsChecked == true ? "keep" : "screen", DockQuality = hhQHigh!.IsChecked == true ? "higher" : "same", BigText = hhBigText!.IsChecked == true, SaveLow = hhSaveLow!.IsChecked == true, SaveSleep = hhSaveSleep!.IsChecked == true, Saver = hhSaver!.IsChecked == true };

    void BuildHub()
    {
        hub = true; BuildPages();
        TakeOpenPrint();   // (what a save would hand the install steps, to see later what changed)
        if (!InGames) SaveJob.Say = (text, bad) => { if (bad) Dispatcher.UIThread.Post(() => { if (!dropped) _ = Msg(text, Tr("انتبه", "Note")); }); };   // (the games window has its own notices: LibrarySettings.cs)
        // something going wrong in a click must not close Settings: it says so and stays open (in the games window only while Settings
        // show: the games' own errors are not Settings'; the handler goes with the view, Drop)
        onError = (_, e) => { if (dropped || InGames && !IsEffectivelyVisible) return; e.Handled = true; HubError(e.Exception); };
        Dispatcher.UIThread.UnhandledException += onError;
        pHome = Page(); titles[pHome] = Tr("الإعدادات", "Settings");
        Text(pHome, Tr("الإعدادات", "Settings"), 28, White, true, "0,0,0,2");
        Text(pHome, Limited ? Tr("هذي إعدادات الألعاب. الباهت تغيّره من الإعدادات في سطح المكتب. لما تخلص اضغط \"احفظ وارجع للعب\" تحت.", "These are the game settings. What is greyed out is changed in Settings on the desktop. When you are done, press \"Save and back to games\" below.") : Tr("اختار وش تبي تغيّر. التغييرات تنحفظ لما تضغط \"احفظ التغييرات\" تحت.", "Pick what you want to change. The changes are kept when you press \"Save the changes\" below."), 15, Gray, false, "0,0,0,14");
        var grid = new UniformGrid { Columns = 2 }; pHome.Children.Add(grid);
        BuildHandheld();
        sections = new()
        {
            new("emus", 0xf5fd, Tr("الأجهزة والمحاكيات", "Systems and emulators"), Limited ? Tr("إعدادات المحاكيات وملفاتها وألعابها", "The emulators' settings, files and games") : Tr("أجهزتك وإعدادات محاكياتها، والمجلدات", "Your systems, their emulators' settings, and the folders"), () => new[] { (Control)pEmus }),
            new("play", 0xf085, Tr("اللعب", "Playing"), pHandheld != null ? Tr("الجودة والصورة، وأنت تلعب، ويد التحكم، والإنجازات، والجهاز المحمول", "Quality, picture, controller, achievements, handheld") : Tr("الجودة والصورة، وأنت تلعب، ويد التحكم، والإنجازات", "Quality, picture, controller, achievements"),
                () => { BuildPages(); var l = new List<Control> { pPc }; l.Add(pLook); if (pPlay != null) l.Add(pPlay); l.Add(pPad); l.Add(pExtras); if (pHandheld != null) l.Add(pHandheld); return l.ToArray(); }),
            new("saves", 0xf0c7, Tr("ملفات الحفظ والنسخ الاحتياطية", "Saves and backup"), Tr("مكان ملفات الحفظ، والنسخ الاحتياطية، والاستيراد", "Where the saves go, backups, and import"), () => { if (importHold.Parent == null && pBackup is Panel bp) bp.Children.Add(importHold); return new[] { pSaves, pBackup! }; }),
            new("players", 0xf0c0, Tr("اللاعبين", "Players"), Tr("الحسابات والرموز، وقت لعب الأطفال، حسابات الأونلاين", "Accounts and codes, children's play time, online accounts"), () => new[] { pPlayers! }),
            new("online", 0xf0ac, Tr("الأونلاين", "Online"), Tr("العب مع أصحابك من بيوتهم: الحساب والتجهيز والاتصال", "Play with friends from their homes: account, setup, connection"), () => new[] { pOnline! }),
            new("repair", 0xf7d9, Tr("افحص وصلّح", "Check and fix"), Tr("يتأكد إن كل شي سليم، ويرجّع الناقص بضغطة", "Makes sure everything is fine, and puts back what is missing with one press"), () => new[] { pRepair! }),
        };
        foreach (var s in sections)
        {
            var bd = new Border { CornerRadius = new CornerRadius(10), Background = Box, BorderBrush = Dim, BorderThickness = new Thickness(1), Padding = T("14,12,14,12"), Margin = T("6"), Cursor = new Cursor(StandardCursorType.Hand) };
            var dp = new DockPanel(); bd.Child = dp;
            var ib = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(12), Background = OasisTile(), Margin = T("0,0,12,0"), VerticalAlignment = VerticalAlignment.Center, Child = FaIcon(s.Icon, 22, Dark) };
            DockPanel.SetDock(ib, Dock.Left); dp.Children.Add(ib);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
            bool off = Limited && s.Key is "saves" or "players" or "online";   // from the games screen: only what changes the games; the rest greyed out
            Text(tx, s.Name, 18, White, true, "0"); Text(tx, off ? DesktopOnly : s.Sub, 13, Gray, false, "0,3,0,0");
            Clickable(bd, () => OpenHub(s)); grid.Children.Add(bd);
            if (off) Lock(bd);
        }
        // Oasis Play itself, in a box under the sections: its version, an update now, what is new in it, and "Remove Oasis Play" (AboutBox)
        AboutBox(pHome);   // (from the games screen too: Steam's Game Mode has no desktop, and players there need the update; "Remove Oasis Play" stays desktop only)
        // the language and ES-DE with full control: at the bottom of the home page
        // the language at the bottom of the home page ("Advanced" in Extras: only if a button for it comes back)
        if (langRowCtl != null) { Detach(langRowCtl); pHome.Children.Add(langRowCtl); if (Limited) Lock(langRowCtl); }
        if (advBtn != null && pExtras is Panel pxp) { Detach(advBtn); Text(pxp, Tr("متقدم", "Advanced"), 18, White, true, "0,22,0,4"); pxp.Children.Add(advBtn); }
        if (advBtn != null) { advBtn.HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right; if (Limited) advBtn.IsVisible = false; }   // (from the games screen: the games open again after Settings anyway)
        pEmus = Page(); titles[pEmus] = Tr("الأجهزة والمحاكيات", "Systems and emulators");
    }

    // ---- Oasis Play itself (like Windows, Install.ps1 New-AboutBox): its version (always), what is new in it, and on a PC installed from a
    //   release an update now (SelfUpdate.Check; it also updates itself when Oasis Play opens) and "Remove Oasis Play" (unBtn).
    //   A program not installed from a release (built by hand) shows its version and says why the other two are not there.
    Button? aboutUpdate, aboutNews;
    void AboutBox(Panel page)
    {
        var have = SelfUpdate.Have; var rel = have != "";
        var heads = SelfUpdate.Versions();
        if (!rel) have = SelfUpdate.IsRelease ? SelfUpdate.Version : heads.FirstOrDefault() ?? "";
        // the new look (the mockup s-7-updates): a box with the state of this version and its button, then what is new in it, then "Remove"
        var all = new StackPanel(); page.Children.Add(all);
        var bx = new Border { CornerRadius = new CornerRadius(20), Background = ShPanel, BorderBrush = ShLine, BorderThickness = new Thickness(1), Padding = T("24,20"), Margin = T("0,0,0,14") };
        all.Children.Add(bx);
        var bar = new DockPanel(); bx.Child = bar;
        var ico = FaIcon(0xf2f1, 24, ShAccT); ico.HorizontalAlignment = HorizontalAlignment.Center; ico.VerticalAlignment = VerticalAlignment.Center;
        var tile = new Border { Width = 60, Height = 60, CornerRadius = new CornerRadius(16), Background = ShAcc, Margin = T("0,0,18,0"), VerticalAlignment = VerticalAlignment.Center, Child = ico };
        DockPanel.SetDock(tile, Dock.Left); bar.Children.Add(tile);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center, Margin = T("18,0,0,0") }; DockPanel.SetDock(row, Dock.Right); bar.Children.Add(row);
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; bar.Children.Add(sp);
        var head = new TextBlock { FontSize = 23, FontWeight = FontWeight.Medium, Foreground = ShText, TextWrapping = TextWrapping.Wrap,
            Text = have == "" ? "Oasis Play" : rel ? Tr($"نسختك {have}", $"Your version {have}") : Tr($"نسختك {have} (نسخة المطوّر)\u200F", $"Your version {have} (developer copy)") };
        sp.Children.Add(head);
        var txt = KSmall(""); txt.Margin = T("0,4,0,0"); sp.Children.Add(txt);
        void Say(string s, IBrush b) { txt.Text = s + L; txt.Foreground = b == Gray ? ShText2 : b; }
        Button Pill(Button b) { b.CornerRadius = new CornerRadius(22); b.Padding = T("22,10"); b.FontSize = 17; b.VerticalAlignment = VerticalAlignment.Center; SettingsView.Pill(b); return b; }
        if (rel)
        {
            var ub = Pill(Btn(Tr("دوّر على تحديث", "Check for an update"))); row.Children.Add(ub); aboutUpdate = ub;
            string? ready = null;
            void Ready(string v)
            {
                ready = v; head.Text = Tr($"فيه تحديث جديد: {v}", $"A new version is out: {v}"); ico.Text = char.ConvertFromUtf32(0xf019);
                // from the games screen the games stay open under Settings: it goes in when Oasis Play opens again (UpdateAsk asks first)
                // (inside the games window it goes in now: Oasis Play closes, the new version goes in and the games open again on Settings)
                if (Limited) { ub.IsVisible = false; Say(Tr($"النسخة الجديدة {v} نزلت. اضغط \"اقفل\" تحت وافتح Oasis Play من جديد، وأول ما يفتح يسألك تركّبها.", $"The new version {v} is downloaded. Press \"Close\" below and open Oasis Play again: it asks you to install it as it opens."), Green); return; }
                ub.Content = Tr("ركّبها الحين", "Install it now"); ub.Classes.Add("main"); ub.FontWeight = FontWeight.SemiBold; SettingsView.Pill(ub, true);
                Say(InGames ? Tr($"النسخة الجديدة {v} جاهزة. وقت التركيب ينقفل Oasis Play ثواني ويرجع ينفتح على الإعدادات، فاحفظ أي تغيير قبلها.", $"The new version {v} is ready. Oasis Play closes for a few seconds while it goes in and opens again on Settings, so save any change first.")
                    : Tr($"النسخة الجديدة {v} جاهزة. وقت التركيب تنقفل الإعدادات وترجع تنفتح، فاحفظ أي تغيير قبلها.", $"The new version {v} is ready. Settings close while it goes in and open again, so save any change first."), Green);
            }
            Say(Tr("يتحدّث بروحه لما تفتح Oasis Play، وتقدر تدوّر على نسخة جديدة الحين.", "It updates itself when Oasis Play opens, and you can look for a new version now."), Gray);
            if (SelfUpdate.Staged() is { } sv0) Ready(sv0);   // already downloaded (in the background, or a press before): it can go in now
            ub.Click += async (_, _) => await GuardAsync(async () =>
            {
                if (ready != null) { await InstallNow(ub, Say); return; }
                ub.IsEnabled = false; Say(Tr("جاري البحث عن نسخة جديدة…", "Looking for a new version…"), Gray);
                var r = await Task.Run(() => SelfUpdate.Check(true, v => Dispatcher.UIThread.Post(() => Say(Tr($"فيه نسخة جديدة {v}، جاري تنزيلها…", $"A new version {v} is out, downloading it…"), Gray))));
                ub.IsEnabled = true;
                if (r.state == "ready") { Ready(r.ver); return; }
                if (r.state == "newest") { head.Text = Tr("عندك آخر نسخة", "You have the newest version"); ico.Text = char.ConvertFromUtf32(0xf00c); }
                if (r.state == "newest") Say("✓ " + Tr("عندك آخر نسخة من Oasis Play.", "You have the newest version of Oasis Play."), Green);
                else if (r.state == "offline") Say("✗ " + Tr("ما قدرت أوصل لـ GitHub. تأكد إن الإنترنت شغّال وحاول مرة ثانية.", "Couldn't reach GitHub. Check that the internet works and try again."), Amber);
                else Say("✗ " + Tr("ما قدرت أنزّل النسخة الجديدة الحين. حاول بعدين.", "Couldn't download the new version now. Try again later."), Amber);
            });
        }
        else Say(Tr("هذا الجهاز تركّب عليه Oasis Play من ملفات المشروع، فما يتحدّث ولا ينحذف من هنا.", "Oasis Play was put on this PC from the project files, so it is not updated or removed from here."), Gray);
        // what is new in this version: the "What's new" window of an update, for this version (whatsnew --from <the one before> --to <this one>)
        var i = heads.IndexOf(have);
        if (have != "" && i >= 0)
        {
            var prev = i + 1 < heads.Count ? heads[i + 1] : "0.0";
            // the changes of this version in a box (the full "What's new" window from its button)
            var nw = KBox(all, Tr("وش الجديد في نسختك", "What's new in your version"));
            foreach (var (_, ls) in SelfUpdate.News(prev, have).Take(1))
                foreach (var ln in ls.Where(x => !x.StartsWith("  ") && !System.Text.RegularExpressions.Regex.IsMatch(x, OperatingSystem.IsWindows() ? @"^(\*\*)?(Linux|لينكس)\s*:" : @"^(\*\*)?(Windows|ويندوز)\s*:")).Take(8))   // (a point for the other system only: not on this PC)
                {
                    var s = System.Text.RegularExpressions.Regex.Replace(ln.Replace("**", ""), @"^(✨|🔧|🐛|🙏)\s*", "");
                    var tl = KSmall("•  " + s, 17); tl.Foreground = ShText; tl.Margin = T("0,6,0,0"); nw.Children.Add(tl);
                }
            var nb = Pill(Btn(Tr("كل اللي تغيّر", "Everything that changed"))); nb.Margin = T("0,16,0,0"); nb.HorizontalAlignment = HorizontalAlignment.Left; nw.Children.Add(nb); aboutNews = nb;
            nb.Click += (_, _) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "whatsnew", "--from", prev, "--to", have, FromGames ? "--full" : "--window", "--root", Paths.Root } }); } catch (Exception x) { HubError(x); } };
        }
        if (unBtn != null)
        {
            var ux = KBox(all, Tr("شيل Oasis Play", "Remove Oasis Play"));
            Detach(unBtn); unBtn.Margin = T("0,12,0,0"); unBtn.HorizontalAlignment = HorizontalAlignment.Left; if (unBtn is Button b) Pill(b); ux.Children.Add(unBtn); if (Limited) Lock(unBtn);
        }
    }
    // "Install it now": the games closed first; the new program goes in (a running program can be replaced on Linux), then Settings close,
    // the new program shows what is new and opens Settings again (the same person: not asked for the code again, like a language switch)
    async Task InstallNow(Button ub, Action<string, IBrush> say)
    {
        if (GameFilesWindow.EmulatorOpen() || GameList.EsDeOpen()) { say(Tr("اقفل الألعاب أول، وبعدها اضغط الزر.", "Close the games first, then press the button."), Amber); return; }
        ub.IsEnabled = false; say(Tr("جاري التركيب…", "Installing…"), Gray);
        if (OperatingSystem.IsWindows())
        {
            // Windows: a running program's files can't be replaced, so Oasis Play closes and the new version goes in once it has.
            // Inside the games window: StartGames.exe apply (SelfUpdate.StartApply, seconds), the games again with Settings on Updates (the
            // same person: no code again); "What's new" is the games' notice. A Settings program of its own: Update-OasisPlay.ps1 -InstallNow
            // as before (Settings again after it)
            bool started;
            if (InGames) { KeepUnlocked(); started = SelfUpdate.StartApply(true, "-Settings", "updates"); }
            else
            {
                var up = Path.Combine(Paths.Root, "Tools", "GameLauncher", "updater", "Update-OasisPlay.ps1");
                var a = new List<string> { "-InstallNow", "-After", Environment.ProcessId.ToString() }; if (FromGames) a.Add("-FromGames");
                started = WinJobs.Ps(up, a.ToArray()) != null;
            }
            if (!started) { ub.IsEnabled = true; say("✗ " + Tr("ما قدرت أركّبها الحين. دوّر على تحديث مرة ثانية بعدين.", "Couldn't install it now. Check for an update again later."), Amber); return; }
            if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime lt) lt.Shutdown(); else Environment.Exit(0);
            return;
        }
        if (!await Task.Run(() => SelfUpdate.Install()))
        {
            ub.IsEnabled = true; ub.Content = Tr("دوّر على تحديث", "Check for an update"); ub.Classes.Remove("main"); ub.FontWeight = FontWeight.Normal; SettingsView.Pill(ub, false);
            say("✗ " + Tr("ما قدرت أركّبها الحين. دوّر على تحديث مرة ثانية بعدين.", "Couldn't install it now. Check for an update again later."), Amber); return;
        }
        var prog = Path.Combine(Paths.Root, "Tools", "oasis-play");
        // (inside the games window: the games again, with Settings shown on Updates; this program closes for the new one)
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/bin/sh") { UseShellExecute = false, ArgumentList = { "-c", InGames ? "\"$0\" whatsnew; : > \"$1\"; exec \"$0\" library --settings updates" : "\"$0\" whatsnew; : > \"$1\"; exec \"$0\" settings $2", prog, UnlockFile, FromGames ? "--from-games" : "" } }); }
        catch (Exception x) { Ui.Log("update: settings again: " + x.Message); }
        if (InGames) { if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime lt) lt.Shutdown(); else Environment.Exit(0); return; }
        Close();
    }

    // a tile or a line: the border lights up under the mouse, a click opens it (the action also rides in Tag, for the settings test)
    void Clickable(Border bd, Action open)
    {
        bd.Tag = open;
        bd.PointerEntered += (_, _) => bd.BorderBrush = Accent; bd.PointerExited += (_, _) => bd.BorderBrush = Dim;
        bd.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == MouseButton.Left) Guard(open); };
    }
    void Guard(Action a) { try { a(); } catch (Exception x) { HubError(x); } }
    // Settings opened from the games screen (FromGames) are the game settings: the rest shows greyed out, and the controller and the mouse pass it by
    // (it is changed in Settings on the desktop: the folders, the systems, saves, players, the language, the update and "Remove"; "Check and fix" stays: a game that will not start)
    string DesktopOnly => Tr("تغيّره من الإعدادات في سطح المكتب", "Changed in Settings on the desktop");
    static void Lock(Control c) { c.IsEnabled = false; c.Opacity = 0.4; c.Cursor = Cursor.Default; }
    async Task GuardAsync(Func<Task> a) { try { await a(); } catch (Exception x) { HubError(x); } }
    void HubError(Exception x)
    {
        Ui.Log("settings: " + x);
        if (Walking) { WalkLog?.Invoke("ERROR " + x.Message + " | " + x.StackTrace?.Split('\n').FirstOrDefault()?.Trim()); return; }
        if (App.Args.Contains("--offscreen")) return;   // (a picture outside the screen: no message window on the screen of a PC in use)
        _ = Msg(Tr("صار خطأ، والإعدادات باقية مفتوحة:\n", "Something went wrong; Settings stay open:\n") + x.Message + Tr("\n\nجرّب مرة ثانية. لو تكرر، اقفل الإعدادات وافتحها من جديد، أو اكتب لنا في صفحة المشاكل في GitHub مع هالرسالة.", "\n\nTry again. If it happens again, close Settings and open them again, or tell us on the GitHub Issues page with this message."), "Oasis Play");
    }
    static void Detach(Control c)
    {
        switch (c.Parent) { case Panel p: p.Children.Remove(c); break; case ContentControl cc: cc.Content = null; break; case Decorator d: d.Child = null; break; }
    }

    // a section's pages, one under the other ($up: the page "back" goes to; the home page when null)
    void OpenSection(string title, Control[] pgs, Control? up)
    {
        if (shell != null)   // the big window: the pages as tabs, one at a time, each in a card
        {
            if (up == pEmus) curKey = "emus";
            inSection = true; secUp = up; secTitle = title; tabPages = pgs; tabAt = 0; ShowTab(); UpdateHubBar();
            if (pgs.Contains(pSaves) && !saveChecksRunning) ShowSaveChecks();
            return;
        }
        var box = new StackPanel();
        foreach (var pg in pgs) { Detach(pg); box.Children.Add(pg); }
        sv.Content = box; sv.Offset = default; inSection = true; secUp = up; secTitle = title; UpdateHubBar();
        if (pgs.Contains(pSaves) && !saveChecksRunning) ShowSaveChecks();   // checked when it opens
    }
    void OpenHub(Section s) { curKey = s.Key; if (s.Key == "emus") ShowEmus(); else OpenSection(s.Name, s.Pages(), null); }
    // a page by itself (the test hooks: --page players / backup / emu:<name> ...): the section it is in
    void OpenFor(Control pg)
    {
        if (pg == pWelcome) { ShowHome(); return; }
        if (pg == pSys) { OpenSys(); return; }
        if (pg == pWhere) { OpenFolders(); return; }
        if (pg == pPc || pg == pLook || pg == pPad || pg == pExtras || (pg != null && pg == pPlay)) { OpenHub(sections.First(s => s.Key == "play")); if (shell != null && tabPages != null && Array.IndexOf(tabPages, pg) is var ti and > 0) { tabAt = ti; ShowTab(); } return; }   // (the big window: on that page's tab)
        if (pg == pHandheld) { OpenSection(titles[pHandheld], new Control[] { pHandheld }, null); return; }   // (--page handheld: the page by itself, to check it)
        var sec = sections.FirstOrDefault(s => s.Key is not ("play" or "emus") && s.Pages().Contains(pg));
        if (sec != null) { OpenHub(sec); if (shell != null && tabPages != null && Array.IndexOf(tabPages, pg) is var si and > 0) { tabAt = si; ShowTab(); } } else OpenSection(titles.GetValueOrDefault(pg, ""), new[] { pg }, pEmus);
    }
    // two lines of "Systems and emulators" ("back" goes to the list)
    void OpenSys() => OpenSection(Tr("الأجهزة", "Systems"), new[] { pSys }, pEmus);
    void OpenFolders() => OpenSection(Tr("المجلدات", "Folders"), new[] { pWhere }, pEmus);
    void OpenStorage() { if (pStorage != null) OpenSection(Tr("المساحة", "Storage"), new[] { pStorage }, pEmus); }
    void ShowHome() { if (shell != null) { OpenHub(sections[0]); return; } Detach(pHome); sv.Content = pHome; sv.Offset = default; inSection = false; UpdateHubBar(); }
    void HubBack() { if (!inSection || shell != null && secUp != pEmus) Leave(Close); else if (secUp == pEmus) ShowEmus(); else ShowHome(); }
    void UpdateHubBar()
    {
        steps.IsVisible = false;
        stepText.Text = (inSection ? Tr($"الإعدادات  ›  {secTitle}", $"Settings  ›  {secTitle}") : Tr("الإعدادات", "Settings")) + L;
        if (!running && !finished)
        {
            next.Content = FromGames ? Tr("احفظ وارجع للعب", "Save and back to games") : Tr("احفظ التغييرات", "Save the changes"); back.IsEnabled = true;
            back.Content = !inSection ? (FromGames ? Tr("ارجع للعب", "Back to games") : Tr("اقفل", "Close")) : secUp != null ? Tr($"→  {titles[secUp]}", $"←  {titles[secUp]}") : Tr("→  الإعدادات", "←  Settings");
        }
        next.Width = FromGames ? 250 : 190; back.Width = 200;
        if (shell != null)
        {
            // the big window: the pills sized by their words; a section's top goes back to the games (or closes), a page under it to the list
            next.Width = back.Width = quit.Width = double.NaN;
            if (!running && !finished) { back.Content = secUp != null ? Tr($"→  {titles[secUp]}", $"←  {titles[secUp]}") : FromGames ? Tr("ارجع للعب", "Back to games") : Tr("اقفل", "Close"); back.IsVisible = true; }
            ShellShow();
        }
    }

    // "Systems and emulators": the systems picked, then every emulator in a line (its picture, its systems, its files there or missing)
    void ShowEmus()
    {
        BuildPages(); pEmus.Children.Clear();
        if (shell != null) { KitEmus(); curKey = "emus"; tabPages = null; Detach(pEmus); sv.Content = pEmus; sv.Offset = default; inSection = true; secUp = null; secTitle = titles[pEmus]; UpdateHubBar(); PageIn(pEmus); return; }   // (the big window: the new look, coming in)
        Text(pEmus, Tr("الأجهزة والمحاكيات", "Systems and emulators"), 26, White, true, "0,0,0,2");
        Text(pEmus, Tr("اضغط على أي محاكي تشوف إعداداته وملفاته وألعابه.", "Press an emulator to see its settings, files and games."), 15, Gray, false, "0,0,0,14");
        var ids = Chosen();
        var sysLine = EmuLine(Tr("الأجهزة اللي عندك", "Your systems"), Limited ? DesktopOnly : Tr($"اخترت {Lang.Systems(ids.Count)}. اضغط تضيف أو تشيل.", $"{Lang.Systems(ids.Count)} chosen. Press to add or remove."), "", false, null, OpenSys);
        var foldLine = EmuLine(Tr("المجلدات", "Folders"), Limited ? DesktopOnly : Tr("مكان البرنامج والألعاب وملفات النظام (BIOS)", "Where the program, the games and the BIOS are"), "", false, null, OpenFolders, 0xf07c);
        if (Limited) { Lock(sysLine); Lock(foldLine); }   // (from the games screen: the emulators' settings, not what is installed or where)
        if (pStorage != null) EmuLine(Tr("المساحة", "Storage"), Tr("كم ياخذ كل جهاز، وكم باقي في القرص", "How much each system takes, and what is left on the disk"), "", false, null, OpenStorage, 0xf0a0);
        foreach (var (e, pg) in emuPages)
        {
            string id = (string)e["id"]!;
            var sys = string.Join(Tr("، ", ", "), e["systems"]!.AsArray().Where(s => ids.Contains((string)s!["id"]!)).Select(s => (string)s!["name"]!));
            var files = e["files"]!.AsArray().Select(f => f!).ToList();
            var miss = files.Where(f => (bool?)f["required"] == true && (f["system"] == null || ids.Contains((string)f["system"]!))).SelectMany(FileLack).ToList();
            var state = miss.Count > 0 ? Tr("! ناقص: ", "! Missing: ") + string.Join(Tr("، ", ", "), miss) : files.Count > 0 ? Tr("✓ ملفاته موجودة", "✓ Its files are here") : "";
            var page = pg; EmuLine((string)e["name"]!, sys, state, miss.Count > 0, $"emus/{(id.StartsWith("RA-") ? "RetroArch" : id)}.webp", () => OpenSection(titles[page], new[] { page }, pEmus));
        }
        if (shell != null) { curKey = "emus"; tabPages = null; for (int i = 0; i < 2 && i < pEmus.Children.Count; i++) pEmus.Children[i].IsVisible = false; pEmus.Margin = new Thickness(0, 4, 0, 0); }   // (the big window has its own title)
        Detach(pEmus); sv.Content = pEmus; sv.Offset = default; inSection = true; secUp = null; secTitle = titles[pEmus]; UpdateHubBar();
    }
    Border EmuLine(string title, string sub, string state, bool warn, string? logo, Action open, int icon = 0xf5fd)
    {
        var bd = new Border { CornerRadius = new CornerRadius(8), Background = Box, BorderBrush = Dim, BorderThickness = new Thickness(1), Padding = T("12,7,14,7"), Margin = T("0,0,0,6"), Cursor = new Cursor(StandardCursorType.Hand) };
        var dp = new DockPanel(); bd.Child = dp;
        var lg = new Border { Width = 40, Height = 40, Margin = T("0,0,12,0"), VerticalAlignment = VerticalAlignment.Center };
        if (logo != null && HasPic(logo)) lg.Child = new Image { Source = Pic(logo), Stretch = Stretch.Uniform };
        else { lg.CornerRadius = new CornerRadius(10); lg.Background = OasisTile(); lg.Child = FaIcon(icon, 18, Dark); }
        DockPanel.SetDock(lg, Dock.Left); dp.Children.Add(lg);
        var ar = FaIcon(Lang.En ? 0xf054 : 0xf053, 14, Gray); DockPanel.SetDock(ar, Dock.Right); dp.Children.Add(ar);
        if (state != "") { var st = new TextBlock { Text = state + L, FontSize = 14, Margin = T("0,0,14,0"), VerticalAlignment = VerticalAlignment.Center, Foreground = warn ? Amber : Green }; DockPanel.SetDock(st, Dock.Right); dp.Children.Add(st); }
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(sp);
        Text(sp, title, 17, White, true, "0"); if (sub != "") Text(sp, sub, 13, Gray, false, "0,2,0,0");
        Clickable(bd, open); pEmus.Children.Add(bd); return bd;
    }

    // "Save the changes": the pages that check their choices first (the folders, the systems, the saves place, achievements), then the save
    async Task SaveFromHub()
    {
        if (finished) { Close(); return; }
        if (running) return;
        foreach (var pg in new[] { pWhere, pSys, pSaves, pExtras })
            if (!await PageOk(pg))
            {
                if (pg == pSys) OpenSys();
                else if (pg == pWhere) OpenFolders();
                else OpenFor(pg);
                return;
            }
        try { SaveHandheld(); } catch (Exception x) { HubError(x); }   // the handheld page (Settings > Playing): its choices straight into Tools/handheld.json
        try { SaveMenuLook(); } catch (Exception x) { HubError(x); }   // the in-game menu's look (the controller page)
        try { SaveMenuButton(); } catch (Exception x) { HubError(x); }   // the button that opens it (Tools/menu-button.json)
        next.IsEnabled = false;   // (not pressed twice while it looks at what changed)
        var need = Need.Full; try { need = await WhatChanged(); } finally { next.IsEnabled = true; }
        if (need != Need.Full)
        {
            try { if (WriteChoices()) SaveJob.Emulators(); }
            catch (Exception x)
            {
                Ui.Log("settings: save: " + x); await Msg(Tr("ما قدرت أحفظ اختياراتك: ", "Couldn't save your choices: ") + x.Message + Tr("\nتأكد إن القرص فيه مساحة وجرّب مرة ثانية.", "\nMake sure the drive has room and try again."), Tr("ما انحفظت", "Not saved")); return;
            }
            SavedAtOnce(); return;
        }
        if (FromGames && !LongSave()) { await SaveBehind(); return; }
        BuildPages(); at = pages.IndexOf(pEnd); ShowPage();   // the last page: what is saved, then its progress
        inSection = true; secUp = null; secTitle = titles[pEnd]; UpdateHubBar(); back.IsEnabled = false;
        await Install();
    }

    // ================= a save with no loading page. What the install steps are given (the selection, the arguments, the games folders) is
    // kept when Settings open, in parts; at the save only what changed is done:
    //   nothing (the look, the size, the handheld page ...: written by their pages): back at once
    //   choices (the picture, the quality, while you play, the frame counter, the achievements' sign-in, this PC's level): written here, back
    //     at once, and the settings guard puts them into the emulators behind the games (SaveJob.Emulators, about 2 s). Every one of them
    //     ran all the install steps before, a look for new versions of every emulator included (20 s on his PC, 2026-12-21)
    //   the rest (a system, a folder, covers, Steam, files): the install steps, behind the games too (SaveBehind); only what is long or asks
    //     something of the person keeps the progress page (LongSave)
    enum Need { Nothing, Choices, Full }
    string? openRest; Dictionary<string, string>? openChoices; string openBios = ""; (string saves, string folder, string content) openLong;
    /// the small choices, each as its file has it
    static Dictionary<string, string> ChoicesOf(Selection s) => new()
    {
        ["settings"] = s.Settings.ToJsonString(), ["fps"] = s.ShowFps ? "on" : "off", ["profile"] = s.Profile, ["ra"] = s.RaToken != "" ? s.RaUser + "\n" + s.RaToken : "off",
    };
    /// everything else the install steps are given; not the BIOS files (they need a look through their folder: FilesChanged)
    string RestOf(Selection s, List<JsonNode> emus)
    {
        var o = WinSelection(s, emus); foreach (var k in new[] { "settings", "showFps", "ra", "files" }) o.Remove(k);
        var args = WinSaveArgs(s); int p = args.IndexOf("-Profile"); if (p >= 0) args.RemoveRange(p, 2);
        return o.ToJsonString() + "\n" + string.Join("\n", args) + "\n" + string.Join("\n", s.GameFolders.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value))
               + "\n" + string.Join("\n", s.FromMore.Select(m => m.path)) + "\n" + s.Import.Count;
    }
    static (string, string, string) LongOf(Selection s) => (s.Saves, s.SaveFolder, string.Join("\n", s.Content.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value)));
    /// Settings kept from before a game: the in-game menu's "Show FPS" may have changed the counter since they were made. The switch showed
    /// the old state, and a save compared with it
    internal void FpsAgain()
    {
        if (openChoices == null) return;
        var now = Paths.FpsOn ? "on" : "off"; if (openChoices.GetValueOrDefault("fps") == now) return;
        openChoices["fps"] = now; curFps = now == "on"; fpsBox.IsChecked = curFps;
    }
    /// the choices no install step is given, written by their own pages (SaveFromHub): the handheld page, the menu button, the idle controller
    string PagesNow() => string.Join("\n", pHandheld != null ? System.Text.Json.JsonSerializer.Serialize(HandheldChoices()) : "", menuSticks?.IsChecked, menuSS?.IsChecked, menuHome?.IsChecked, menuExtra?.IsChecked, padIdle);
    string openPages = ""; bool leaving;
    /// out of Settings (○, "Back to games", "Close"): with choices not saved it asks first; "Don't save" throws them away with the view.
    /// They were dropped without a word before
    async void Leave(Action go)
    {
        if (leaving) return;
        if (!settings || finished || running || Walking || openRest == null) { go(); return; }
        leaving = true;
        try
        {
            if (PagesNow() == openPages && await WhatChanged() == Need.Nothing) { go(); return; }
            int r = await AskSave(); Ui.Log("settings: left with changes: " + (r == 1 ? "saved" : r == 0 ? "not saved" : "stays"));
            if (r == 1) { await GuardAsync(SaveFromHub); return; }   // (saved: Settings close by themselves; the program stays open, the save may go on behind the games)
            if (r == 0) { thrownAway = true; go(); }
        }
        catch (Exception x) { HubError(x); }
        finally { leaving = false; }
    }
    /// 1 save, 0 don't, -1 stay here (○ / Esc)
    async Task<int> AskSave()
    {
        var d = new Window { Title = Tr("تحفظ التغييرات؟", "Save the changes?"), Width = 540, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font };
        var sp = new StackPanel { Margin = T("22,18,22,18") }; d.Content = sp; int r = -1;
        Text(sp, Tr("غيّرت إعدادات وما حفظتها.", "You changed settings and haven't saved them."), 16, White, false, "0,0,0,16");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; sp.Children.Add(row);
        void B(string w, int v, bool main) { var b = Btn(w, main: main); b.MinWidth = 130; b.Click += (_, _) => { r = v; d.Close(); }; row.Children.Add(b); }
        B(Tr("احفظ", "Save"), 1, true); B(Tr("لا تحفظ", "Don't save"), 0, false); B(Tr("كمّل هنا", "Stay here"), -1, false);
        OasisTheme(d); InAppDialog.Card(d, d.Title); await d.ShowDialog(Win); return r;
    }
    /// before Settings are made again in another language or look (that drops what is not saved): with choices not saved it asks. true: go on
    internal async Task<bool> KeepFirst()
    {
        if (leaving) return false;
        if (!settings || finished || running || Walking || openRest == null) return true;
        leaving = true;
        try
        {
            var need = await WhatChanged(); if (need == Need.Nothing && PagesNow() == openPages) return true;
            int r = await AskSave(); Ui.Log("settings: another language or look with changes: " + (r == 1 ? "saved" : r == 0 ? "not saved" : "stays"));
            if (r != 1) return r == 0;
            if (need == Need.Full) { await SaveFromHub(); return finished && !running && !InGames || dropped || !IsEffectivelyVisible; }   // (the install steps: Settings close, and go on in the new one; a page that asks for something, or its progress: stays)
            if (raOn.IsChecked == true && !await PageOk(pExtras)) { OpenFor(pExtras); return false; }
            try { SaveHandheld(); SaveMenuLook(); SaveMenuButton(); if (need == Need.Choices && WriteChoices()) SaveJob.Emulators(); }
            catch (Exception x) { HubError(x); return false; }
            return true;
        }
        catch (Exception x) { HubError(x); return false; }
        finally { leaving = false; }
    }
    void TakeOpenPrint()
    {
        openPages = PagesNow();
        try { var (s, emus) = BuildSelection(); openChoices = ChoicesOf(s); openRest = RestOf(s, emus); openLong = LongOf(s); openBios = (biosBox.Text ?? "").Trim(); }
        catch (Exception x) { openRest = null; openChoices = null; Ui.Log("settings: what is saved now: " + x.Message + " (the next save runs every step)"); }
    }
    /// files picked on an emulator's page, or another BIOS folder with something in it (the folder's own look-through, when Settings open,
    /// only finds what is there already: it holds no save up)
    async Task<bool> FilesChanged()
    {
        if (found.Any(k => k.Value.Count > 0 && !biosAuto.Contains(k.Key))) return true;
        if ((biosBox.Text ?? "").Trim() == openBios) return false;
        if (biosTimer.IsEnabled) { biosTimer.Stop(); ScanBios(); }
        for (int i = 0; i < 1200 && biosBusy; i++) await Task.Delay(100);
        return found.Any(k => k.Value.Count > 0);
    }
    async Task<Need> WhatChanged()
    {
        bool files = await FilesChanged();
        try
        {
            if (openRest == null || openChoices == null) return Need.Full;
            var (s, emus) = BuildSelection(); var rest = RestOf(s, emus); var now = ChoicesOf(s);
            var changed = now.Where(k => openChoices.GetValueOrDefault(k.Key) != k.Value).Select(k => k.Key).ToList();
            var need = files || rest != openRest ? Need.Full : changed.Count > 0 ? Need.Choices : Need.Nothing;
            Ui.Log($"settings: save: {need}" + (changed.Count > 0 ? " (" + string.Join(", ", changed) + ")" : "") + (files ? " (files)" : ""));
            return need;
        }
        catch (Exception x) { Ui.Log("settings: what changed: " + x.Message); return Need.Full; }
    }
    /// each changed choice into its own file, the same words Install-Steps.ps1 and Installer.cs write; true: something for the emulators
    bool WriteChoices(string? only = null)
    {
        var (s, _) = BuildSelection(); var now = ChoicesOf(s); bool any = false;
        string tools = GameSetting.TestStore ?? Path.Combine(Paths.Root, "Tools"), pc = GameSetting.TestStore ?? Paths.UserState;
        foreach (var (k, val) in now)
        {
            if (only != null && k != only || openChoices!.GetValueOrDefault(k) == val) continue;
            string F(string dir, string name) => Path.Combine(dir, name);
            if (k == "settings") SaveJob.Write(F(tools, "emu-settings.json"), s.Settings.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            else if (k == "fps") { if (s.ShowFps) File.Delete(F(pc, "fps-off.txt")); else SaveJob.Write(F(pc, "fps-off.txt"), "off"); }
            else if (k == "profile") { if (s.Profile != "") SaveJob.Write(F(pc, "profile.txt"), s.Profile); else File.Delete(F(pc, "profile.txt")); }
            else if (s.RaToken != "") { SaveJob.Write(F(tools, "retroachievements.json"), new JsonObject { ["user"] = s.RaUser, ["token"] = s.RaToken }.ToJsonString()); File.Delete(F(tools, "retroachievements-off.txt")); }
            else { SaveJob.Write(F(tools, "retroachievements-off.txt"), ""); File.Delete(F(tools, "retroachievements.json")); }
            openChoices[k] = val; any = true;
        }
        return any;
    }
    /// games to copy or move, updates and DLC, a PS3 or Switch system file (RPCS3's own window), another place for the saves: their progress stays in sight
    bool LongSave()
    {
        var (s, _) = BuildSelection();
        return s.FromPath != "" || LongOf(s) != openLong || s.Files.Any(f => !string.IsNullOrEmpty(f.Post) && !biosAuto.Contains(f.Id));
    }
    /// the install steps behind the games (SaveJob.Full), and back to them
    async Task SaveBehind()
    {
        try { SaveMenuLook(); } catch { }
        var (sel, emus) = BuildSelection();
        Func<Action<string>, string?> run; Func<List<string>> notes = () => new();
        if (OperatingSystem.IsWindows())
        {
            var win = new WinSave(WinSelection(sel, emus), WinSaveArgs(sel));
            if (sel.Games != "") try { Directory.CreateDirectory(sel.Games); } catch { }
            run = say => { win.Step += (_, w) => say(w); return win.Run(); };
        }
        else { var inst = new Installer(sel); run = say => { inst.Step += (_, w) => say(w); return inst.Run(); }; notes = () => inst.Notes.ToList(); }
        SaveJob.Full(run, notes); finished = true; Close(); await Task.CompletedTask;
    }
    /// saved: from the games straight back to them; from the desktop the same page stays, and the button says so for a moment
    void SavedAtOnce()
    {
        if (FromGames) { finished = true; Close(); return; }
        next.Content = Tr("✓ انحفظت", "✓ Saved");
        DispatcherTimer.RunOnce(() => { if (!dropped && !running && !finished) UpdateHubBar(); }, TimeSpan.FromSeconds(2.5));
    }

    // ================= the language switch: the window opens again in the other language, for the same person (no code again) and in the same place
    static string UnlockFile => Path.Combine(Path.GetTempPath(), $"oasis-settings-unlocked-{Environment.UserName}.txt");
    void KeepUnlocked() { try { File.WriteAllText(UnlockFile, $"{Win.Position.X},{Win.Position.Y}"); } catch { } }
    static PixelPoint? startAt;
    /// App.cs, before asking for the code: true when the other language's window just closed (under a minute ago); the file is used once
    public static bool TakeUnlock()
    {
        try
        {
            var f = new FileInfo(UnlockFile); if (!f.Exists) return false;
            var ok = (DateTime.Now - f.LastWriteTime).TotalSeconds < 60; var xy = File.ReadAllText(f.FullName).Split(','); f.Delete();
            if (ok && xy.Length == 2 && int.TryParse(xy[0], out var x) && int.TryParse(xy[1], out var y)) startAt = new PixelPoint(x, y);
            return ok;
        }
        catch { return false; }
    }
    /// where the window of the other language was (its host window opens there), once
    internal static PixelPoint? TakeStart() { var p = startAt; startAt = null; return p; }

    // ================= the settings test (settings --walk <log> [--walk-save]): every section and every emulator page opened, and in each one
    // every box turned on and back, every choice picked and put back, every list moved and back, every button pressed (as a person does with
    // the mouse). A window it opens is closed after a moment, like Cancel; pickers are "cancelled" and the internet is off (Net.Offline).
    // Each step goes to the log; an error is an "ERROR" line. --walk-save: then a real save, and "DONE". Emulators a button opened are the
    // test's to close (the VM script does it).
    // (test, OASIS_LAYOUT_AUDIT set) what a small or scaled screen breaks under a page or a dialog, the same as Windows' dev\layout-audit.ps1:
    //   OUT = something drawn past the side (cut off, no way to scroll to it)   CUT = a line of text that does not wrap, with less room than it needs
    static List<string> LayoutProblems(Control root)
    {
        var o = new List<string>(); double w = root.Bounds.Width; var bad = new HashSet<Visual>();
        static string Words(Control c) { var s = (c is TextBlock t ? t.Text : c is ContentControl { Content: string cs } ? cs : "") ?? ""; s = s.Replace(L, "").Replace("\n", " "); return s.Length > 46 ? s[..46] : s; }
        foreach (var v in root.GetVisualDescendants().OfType<Control>())
        {
            if (!v.IsEffectivelyVisible || v.Bounds.Width <= 0 || v is ScrollBar) continue;
            if (v.GetVisualAncestors().Any(x => x is TextBox or ScrollBar || bad.Contains(x))) continue;   // (a text box scrolls its own words; inside a flagged one: one line is enough)
            var p1 = v.TranslatePoint(new Point(0, 0), root); var p2 = v.TranslatePoint(new Point(v.Bounds.Width, 0), root); if (p1 == null || p2 == null) continue;
            double l = Math.Min(p1.Value.X, p2.Value.X), r = Math.Max(p1.Value.X, p2.Value.X);
            if (r > w + 1.5 || l < -1.5) { o.Add($"OUT  {l:0}..{r:0} of {w:0}: {v.GetType().Name} '{Words(v)}'"); bad.Add(v); continue; }
            if (v is TextBlock tb && tb.TextWrapping == TextWrapping.NoWrap && tb.TextTrimming == TextTrimming.None && !string.IsNullOrEmpty(tb.Text))
            {
                double need = tb.TextLayout.WidthIncludingTrailingWhitespace + tb.Padding.Left + tb.Padding.Right;
                if (need > tb.Bounds.Width + 1.5) o.Add($"CUT  needs {need:0}, has {tb.Bounds.Width:0}: TextBlock '{Words(tb)}'");
            }
        }
        return o.Distinct().ToList();
    }
    static bool Auditing => Environment.GetEnvironmentVariable("OASIS_LAYOUT_AUDIT") != null;
    static void Audit(Control? root, Action<string> say)
    {
        if (!Auditing || root == null) return;
        try { var p = LayoutProblems(root); say(p.Count == 0 ? "  layout: ok" : $"  layout: {p.Count} PROBLEMS"); foreach (var x in p.Take(10)) say("      " + x); }
        catch (Exception x) { say("  layout: audit error " + x.Message); }
    }
    public static bool Walking;
    static Action<string>? WalkLog;
    async Task Walk(string log, bool save)
    {
        Walking = true; Net.Offline = true;
        File.WriteAllText(log, ""); void W(string s) { try { File.AppendAllText(log, s + "\n"); } catch { } } WalkLog = W;
        var closer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        closer.Tick += (_, _) => { foreach (var w in Win.OwnedWindows.ToList()) { W($"    window opened: '{w.Title}' {w.Bounds.Width:0}x{w.Bounds.Height:0} (closed)"); Audit(w.Content as Control, W); try { w.Close(); } catch { } } };
        closer.Start();
        var skip = new HashSet<Control> { next, back }; if (advBtn != null) skip.Add(advBtn); if (unBtn != null) skip.Add(unBtn); if (aboutUpdate != null) skip.Add(aboutUpdate); if (aboutNews != null) skip.Add(aboutNews);   // ("Remove Oasis Play", the update and "What's new" are never pressed by a test)
        if (langRowCtl != null) foreach (var c in langRowCtl.GetLogicalDescendants().OfType<Control>()) skip.Add(c);   // (the language and "ES-DE full control" close the window)
        static string Name(Control c) => $"{c.GetType().Name} '{(c is ContentControl { Content: string s } ? s : c is ContentControl { Content: TextBlock tb } ? tb.Text : c is ComboBox ? "list" : "")}'".Replace(L, "");
        async Task PressAll()
        {
            var all = ((Control)sv.Content!).GetLogicalDescendants().OfType<Control>().Where(c => !skip.Contains(c) && (c is ToggleButton or Button or ComboBox)).ToList();
            var snap = all.Select(c => (c, c is ToggleButton t ? (object?)t.IsChecked : c is ComboBox cb ? cb.SelectedIndex : null)).ToList();
            var sysSnap = sysOn.ToDictionary(k => k.Key, k => k.Value);   // the systems are tiles, not boxes: put back by hand below
            W($"  ({all.Count} controls)");
            if (((Control)sv.Content!).GetLogicalDescendants().Contains(pSys))   // every system tile pressed and back
            {
                foreach (var id in sysTiles.Keys.ToList()) { var was = sysOn.GetValueOrDefault(id); SetTile(id, !was); await Task.Delay(60); SetTile(id, was); }
                W($"  ✓ {sysTiles.Count} system tiles on and back");
            }
            foreach (var c in all)
            {
                try
                {
                    if (!c.IsEffectivelyEnabled) { W($"  - {Name(c)} (off: not pressed)"); continue; }
                    switch (c)
                    {
                        case RadioButton rb:
                            if (rb.IsChecked != true)
                            {
                                var was = all.OfType<RadioButton>().FirstOrDefault(x => x != rb && x.IsChecked == true && (rb.GroupName != null ? x.GroupName == rb.GroupName : x.Parent == rb.Parent));
                                rb.IsChecked = true; await Task.Delay(200); if (was != null) was.IsChecked = true;
                            }
                            W($"  ✓ {Name(c)} picked and back"); break;
                        case ToggleButton tg: tg.IsChecked = !(tg.IsChecked == true); await Task.Delay(200); tg.IsChecked = !(tg.IsChecked == true); W($"  ✓ {Name(c)} on and back"); break;
                        case ComboBox cb: { var i0 = cb.SelectedIndex; if (cb.ItemCount > 1) { cb.SelectedIndex = (i0 + 1) % cb.ItemCount; await Task.Delay(200); cb.SelectedIndex = i0; } W($"  ✓ {Name(c)} moved and back ({cb.ItemCount} items)"); break; }
                        case Button b: W($"  • {Name(c)}"); b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Task.Delay(1300); break;
                    }
                }
                catch (Exception x) { W($"ERROR {Name(c)}: {x.Message}"); }
                await Task.Delay(120);
            }
            int n = 0;   // every choice as it was ("select all / none" and the like moved them)
            foreach (var (c, v) in snap)
            {
                if (c is ComboBox cb && v is int i && cb.SelectedIndex != i) { cb.SelectedIndex = i; n++; }
                else if (c is ToggleButton t && t.IsChecked != (bool?)v) { t.IsChecked = (bool?)v; n++; }
            }
            foreach (var (id, v) in sysSnap) if (sysOn.GetValueOrDefault(id) != v) { SetTile(id, v); n++; }
            W($"  (put back: {n})");
        }
        try
        {
            await Task.Delay(800); W("== home"); Audit(sv.Content as Control, W);
            foreach (var s in sections.Where(s => s.Key != "emus"))
            {
                OpenHub(s); W("== " + stepText.Text.Replace(L, "")); await Task.Delay(500); Audit(sv.Content as Control, W); await PressAll(); HubBack(); W("  back: " + stepText.Text.Replace(L, "")); await Task.Delay(400);
            }
            ShowEmus(); W("== " + stepText.Text.Replace(L, "")); await Task.Delay(300); Audit(sv.Content as Control, W);
            var lines = pEmus.Children.OfType<Border>().ToList();
            for (int i = 0; i < lines.Count; i++)
            {
                ShowEmus(); var row = pEmus.Children.OfType<Border>().ElementAt(i); ((Action)row.Tag!)(); W("== " + stepText.Text.Replace(L, "")); await Task.Delay(500); Audit(sv.Content as Control, W);
                await PressAll(); HubBack(); W("  back: " + stepText.Text.Replace(L, "")); await Task.Delay(400);
            }
            HubBack(); W("  back: " + stepText.Text.Replace(L, ""));
            if (save)
            {
                Walking = false; Net.Offline = false; closer.Stop();
                W("== Save the changes"); await SaveFromHub();
                W("finished: " + endTitle.Text.Replace(L, "") + " | " + status.Text.Replace(L, ""));
            }
        }
        catch (Exception x) { W("ERROR " + x); }
        W("DONE"); closer.Stop(); Walking = false; Net.Offline = false; Close();
    }

    // the first install's test (setup --wizwalk <log>): "Next" on every step with what it chose by itself, "Back" once on the way, up to
    // "Ready to install"; the install itself is not pressed. A message on the way (a choice missing) is closed and shows in the log.
    async Task WizWalk(string log)
    {
        File.WriteAllText(log, ""); void W(string s) { try { File.AppendAllText(log, s + Environment.NewLine); } catch { } }
        var closer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        closer.Tick += (_, _) => { foreach (var w in Win.OwnedWindows.ToList()) { W($"    message: '{w.Title}' (closed)"); try { w.Close(); } catch { } } };
        closer.Start();
        int last = -1, tries = 0; bool backDone = false;
        await Task.Delay(1500);
        try
        {
            while (true)
            {
                if (pages[at] == pEnd) { Audit(sv.Content as Control, W); W("last page: " + stepText.Text.Replace(L, "") + " | button: " + next.Content); W("summary: " + summary.Text?.Replace(L, "").Replace(Environment.NewLine, " / ")); break; }
                if (at == last) { if (++tries > 15) { W("ERROR stuck on: " + stepText.Text.Replace(L, "")); break; } }
                else { tries = 0; W("page: " + stepText.Text.Replace(L, "")); Audit(sv.Content as Control, W); }
                if (at == 3 && !backDone) { backDone = true; back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); W("  back: " + stepText.Text.Replace(L, "")); last = -1; await Task.Delay(800); continue; }
                last = at; next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Task.Delay(1000);
            }
        }
        catch (Exception x) { W("ERROR " + x); }
        W("DONE"); closer.Stop(); Close();
    }
}
