// Settings > Online (Windows and Linux): everything about playing with a friend outside the home, in one place, set up once: the account,
// this PC's two programs (OnlineKit), the connection's check, the picture's quality, who may use it, and how each system plays online.
// Nothing here has to be visited: the first invite asks for the same things by itself (LibraryScreen.cs).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public static class OnlinePage
{
    /// one of the three lines at the top: a round mark, what it is and how it stands, one button
    sealed class Row
    {
        public readonly Border Mark = new() { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        public readonly TextBlock State = SettingsView.KSmall(""); public readonly Border Chip; readonly int icon;
        public Row(Panel box, int icon, string title, int chipIcon, string chip, Action press)
        {
            this.icon = icon; var dp = new DockPanel { Margin = new Thickness(0, 16, 0, 0) }; box.Children.Add(dp);
            DockPanel.SetDock(Mark, Dock.Left); dp.Children.Add(Mark);
            Chip = SettingsView.KChip(chipIcon, chip, press); Chip.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(Chip, Dock.Right); dp.Children.Add(Chip);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
            tx.Children.Add(new TextBlock { Text = title, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = SettingsView.ShText }); tx.Children.Add(State); Say(false, "");
        }
        /// chip: its words now ("" = no button)
        public void Say(bool ok, string state, string? chip = null)
        {
            State.Text = state; Mark.Background = ok ? Ds.AccGrad : SettingsView.ShGlass; Mark.Child = SettingsView.Ico(ok ? 0xf00c : icon, Ds.IconM, ok ? Ds.AccInk : SettingsView.ShText2);
            if (chip != null) { Chip.IsVisible = chip != ""; SettingsView.ChipText(Chip).Text = chip; }
        }
    }

    /// the connection's last answer, kept while Oasis Play is open ("" = not checked)
    static string checkedSay = ""; static bool checkedOk; static int busy = -1; static bool checking; static string kitErr = "";
    static event Action? Now;   // (a download goes on while the page is closed, and Settings may be made anew meanwhile)

    public static StackPanel Build(Window w, Dictionary<Control, string> titles)
    {
        var p = SettingsView.KitPage(); titles[p] = Tr("الأونلاين", "Online");
        var qs = SettingsView.KSmall(""); qs.Margin = new Thickness(0, 10, 0, 0); Row me = null!, pc = null!, net = null!; Border? del = null; TextBlock? disk = null;
        var top = SettingsView.KBox(p, Tr("العب مع أصحابك من بيوتهم", "Play with friends from their homes"),
            Tr("جهّز هالثلاث مرة وحدة، وبعدها افتح أي لعبة واضغط «العب مع صاحبك». ولو نسيت شي منها، يطلع لك لحاله أول ما تدعو أحد.", "Set these three up once, then open any game and press \"Play with a friend\". Anything you skip is asked for by itself the first time you invite someone."));
        me = new Row(top, 0xf007, Tr("حسابك", "Your account"), 0xf0c0, Tr("الأصدقاء", "Friends"), () => SettingsView.OpenFriends?.Invoke());
        pc = new Row(top, 0xf108, Tr("جهازك", "This PC"), 0xf019, "", () => Get());
        net = new Row(top, 0xf1eb, Tr("اتصالك", "Your connection"), 0xf1eb, Tr("افحص الاتصال", "Check the connection"), () => Check());

        // the PS3 games' own online: the account, made and signed in here (Ps3Account.cs)
        Row? ps3 = null; string Who() { var (own, _, _) = Players.Load(); return own && !Players.ShareOnline ? Players.Active().id : "main"; }
        if (Ps3Account.Here)
        {
            var gb = SettingsView.KBox(p, Tr("أونلاين اللعبة نفسها", "The game's own online"), Tr("ألعاب فيها أونلاين من قائمتها، تلعبه مع أي أحد في العالم.", "Games with online in their own menu, played with anyone in the world."));
            ps3 = new Row(gb, 0xf0ac, "PlayStation 3", 0xf007, "", () =>
            {
                var id = Who(); if (Players.RpcnName(id) != "" && !Ps3Account.On) { Ps3Account.Turn(w, true); return; }
                _ = Ps3Account.Open(w, id, id == "main" ? "" : Players.Active().name);
            });
        }

        // the picture a friend sees
        var qb = SettingsView.KBox(p, Tr("جودة الصورة عند صاحبك", "The picture your friend sees"), Tr("للألعاب اللي تلعبونها على شاشتك. لو الصورة تقطّع عنده، اختر أخف.", "For the games you play on your screen. If it stutters on their side, pick a lighter one."));
        SettingsView.KPills(qb, Tr("الجودة", "Quality"), new[] { ("light", Tr("خفيفة", "Light")), ("normal", Tr("متوسطة", "Medium")), ("high", Tr("عالية", "High")) }, OnlineKit.Quality, k => { OnlineKit.Quality = k; Show(); });
        qb.Children.Add(qs);

        // who may: the button for friends and the invites, on or off; children only when allowed too
        var far = new CheckBox { IsChecked = Players.FriendsOn }; var kids = new CheckBox { IsChecked = Players.FriendsKids, IsVisible = Players.FriendsOn, Margin = new Thickness(0, 10, 0, 0), Content = Tr("الأطفال يقدرون بعد", "Children can too") };
        var fb = SettingsView.KSwitchBox(p, Tr("الأصدقاء واللعب برا البيت", "Friends and play outside the home"), Tr("شغّال: يطلع لك زر الأصدقاء فوق في شاشة الألعاب، وزر «العب مع صاحبك» في صفحة اللعبة. طافي: ما يطلع منها شي، وما يتصل Oasis Play بخدمة الأصدقاء.", "On: a friends button on top of the games screen, and \"Play with a friend\" on a game's page. Off: none of it shows, and Oasis Play never connects to the friends service."), far);
        fb.Children.Add(kids);
        far.IsCheckedChanged += (_, _) => { var (o, c, l) = Players.Load(); Players.FriendsOn = far.IsChecked == true; Players.Save(o, c, l); kids.IsVisible = Players.FriendsOn; Players.FriendsSwitched?.Invoke(); Show(); };
        kids.IsCheckedChanged += (_, _) => { var (o, c, l) = Players.Load(); Players.FriendsKids = kids.IsChecked == true; Players.Save(o, c, l); Players.FriendsSwitched?.Invoke(); };

        // how a friend joins, and on which systems, each by its name
        var hb = SettingsView.KBox(p, Tr("كيف تشتغل كل لعبة", "How each game plays online"));
        void How(int icon, string title, string sub, params (string who, string names)[] on)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 14, 0, 0) }; hb.Children.Add(dp); var ic = SettingsView.Ico(icon, Ds.IconL, SettingsView.ShAccW); ic.Margin = new Thickness(0, 4, 18, 0); ic.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(ic, Dock.Left); dp.Children.Add(ic);
            var tx = new StackPanel(); dp.Children.Add(tx); tx.Children.Add(new TextBlock { Text = title, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = SettingsView.ShText, TextWrapping = TextWrapping.Wrap }); tx.Children.Add(SettingsView.KSmall(sub));
            foreach (var (who, names) in on)
            {
                var ln = SettingsView.KSmall(""); ln.Margin = new Thickness(0, 4, 0, 0); ln.Inlines = new Avalonia.Controls.Documents.InlineCollection(); tx.Children.Add(ln);
                ln.Inlines.Add(new Avalonia.Controls.Documents.Run(who + ": ") { FontWeight = Ds.Medium, Foreground = SettingsView.ShText }); ln.Inlines.Add(new Avalonia.Controls.Documents.Run(names));
            }
        }
        string ps = Tr("بلايستيشن", "PlayStation"), nin = Tr("نينتندو", "Nintendo"), sega = Tr("سيجا", "Sega"), and = Tr("، ", ", ");
        string L(params string[] names) => string.Join(and, names);
        How(0xf108, Tr("على شاشتي: صاحبك يلعب معك على شاشتك", "On my screen: your friend plays on your screen"), Tr("اللعبة عندك بس. صاحبك يشوف شاشتك ويلعب بيده كلاعب ثاني، في أي لعبة لأكثر من لاعب على هالأجهزة:", "Only you need the game. Your friend sees your screen and plays with their own controller as player two, in any game for more than one player on:"),
            (ps, L("PlayStation 1", "PlayStation 2", "PlayStation 3")), (nin, L("NES", "SNES", "Nintendo 64", "GameCube", "Wii", "Wii U", "Switch", "Switch 2")), (sega, L("Master System", "Genesis", "Sega CD", "Sega 32X", "Saturn", "Dreamcast")), (Tr("غيرها", "Other"), "MSX"));
        How(0xf0c0, Tr("كل واحد من جهازه: تشغّلون نفس اللعبة سوا", "Each on their own PC: you both run the same game"), Tr("لازم نفس اللعبة عند الاثنين. أخف على الإنترنت، وصورتها عند كل واحد كاملة. تختارها من بطاقة «العب مع صاحبك»، على هالأجهزة. كلها تنفع برمز بدون حساب، إلا Nintendo 64 وGameCube وWii وSwitch و3DS وDS وPSP فهي بدعوة صديق:", "You both need the same game. Lighter on the internet, with the full picture on both sides. Pick it on the \"Play with a friend\" card, on the systems below. All of them also work with a code and no account, except Nintendo 64, GameCube, Wii, Switch, 3DS, DS and PSP: those go by inviting a friend."),
            (nin, L("NES", "SNES", "Nintendo 64", "GameCube", "Wii")), (sega, L("Master System", "Genesis", "Sega CD", "Sega 32X")), ("Switch", Tr("الألعاب اللي فيها لعب محلي لاسلكي، ومعها Switch 2، وكل واحد يلعب على حفظه", "games with local wireless play, on Switch 2 too, each on their own save")),
            ("3DS", Tr("الألعاب اللي فيها لعب محلي، وكل واحد يلعب على حفظه", "games with local wireless play, each on their own save")),
            ("DS", Tr("الألعاب اللي فيها لعب لاسلكي، وكل واحد يلعب على حفظه. وأنتم في نفس البيت، أو قريبين جداً من بعض", "games with wireless play, each on their own save. When you are in the same home, or very close to each other")),
            ("PSP", Tr("الألعاب اللي فيها Ad\u00a0Hoc، وكل واحد يلعب على حفظه", "games with Ad Hoc play, each on their own save")));
        How(0xf0ac, Tr("أونلاين اللعبة نفسها: من قائمة اللعبة", "The game's own online: from the game's menu"), Tr("تلعبه مع أي أحد في العالم، بحساب مجاني تسجّله مرة وحدة:", "Played with anyone in the world, with a free account signed in once:"),
            ("PlayStation 3", Tr("سجّل دخولك فوق، وبعدها ادخله من قائمة اللعبة", "sign in above, then enter it from the game's menu")), ("Switch", Tr("ما له الحين. خدمة Nextendo اللي كان يشتغل عليها قفلت في ديسمبر 2026، فالعب مع أصحابك بالطريقتين اللي فوق", "none now. Nextendo, the service it used, closed in December 2026, so play with friends in the two ways above")));
        How(0xf11b, Tr("ما ينفع معها للحين", "Not these yet"), Tr("شاشتها للاعب واحد، فما يطلع في ألعابها زر «العب مع صاحبك».", "Their screen is for one player, so their games have no \"Play with a friend\" button."),
            (nin, L("Game Boy", "Game Boy Color", "Game Boy Advance")), (sega, "Game Gear"));

        // what goes where, plainly; and the way out
        var sb = SettingsView.KBox(p, Tr("خصوصيتك", "Your privacy"), Tr("لما تلعبون على شاشتك، صاحبك يشوف شاشتك كلها، وجهازك وجهازه يتصلون ببعض مباشرة ومشفّر، فكل جهاز يعرف عنوان الثاني على الإنترنت. ما يقدر يستخدم ماوس ولا كيبورد، يد تحكم بس. وفي ألعاب Nintendo 64 وGameCube وWii وSwitch و3DS وDS وPSP اللي كل واحد يلعبها من جهازه، الجهازين يتصلون ببعض مباشرة بعد، بس ما أحد يشوف شاشة الثاني. لا تدعو إلا أحد تعرفه.", "When you play on your screen your friend sees all of it, and the two PCs connect straight to each other, encrypted, so each knows the other's internet address. They can't use a mouse or a keyboard, only a controller. Nintendo 64, GameCube, Wii, Switch, 3DS, DS and PSP games you each play on your own PC connect the two PCs directly too, but nobody sees the other's screen. Only invite people you know."));
        disk = SettingsView.KSmall(""); disk.Margin = new Thickness(0, 12, 0, 0); sb.Children.Add(disk);
        del = SettingsView.KChip(0xf1f8, Tr("احذف برامج الأونلاين", "Remove the online programs"), () => { if (ScreenPlay.Now != null || busy >= 0) return; OnlineKit.Remove(); (ps3 ?? net).Chip.Focus(Avalonia.Input.NavigationMethod.Directional); Now?.Invoke(); });   // (this button goes: the controller stays beside it)
        del.HorizontalAlignment = HorizontalAlignment.Left; del.Margin = new Thickness(0, 10, 0, 0); sb.Children.Add(del);

        void Show()
        {
            if (ps3 != null) { var (ok, state, chip) = Ps3Account.Now(Who()); ps3.Say(ok, state, chip); }
            bool inGames = SettingsView.OpenFriends != null, on = Players.FriendsOn;
            me.Say(on && Friends.State != "out", !on ? Tr("الأصدقاء طافي. شغّله من تحت.", "Friends is off. Turn it on below.") : Friends.State != "out" ? Tr($"مسجّل باسم {Friends.Name}.", $"Signed in as {Friends.Name}.") : inGames ? Tr("ما سجّلت دخولك. يوزر وكلمة سر بس، بدون إيميل ولا جوال.", "Not signed in. Just a username and a password, no email and no phone.") : Tr("سجّل من زر الأصدقاء فوق في شاشة الألعاب.", "Sign in from the friends button on top of the games screen."),
                !on || !inGames ? "" : Friends.State != "out" ? Tr("الأصدقاء", "Friends") : Tr("سجّل دخولك", "Sign in"));
            bool host = OnlineKit.CanHost, ready = host ? OnlineKit.Ready : OnlineKit.CanJoin; long mb = Math.Max(1, (OnlineKit.Need(!host) + 524288) / 1048576);
            pc.Say(ready && busy < 0, busy >= 0 ? Tr($"نجهّزه الحين: {busy}%. تقدر تكمّل شغلك.", $"Getting it ready: {busy}%. You can go on meanwhile.")
                : kitErr == "pad" ? Tr("باقي الموافقة على يد صاحبك: اضغط جهّزه، ولما يطلع لك السؤال اختر نعم.", "Your friend's controller still needs your yes: press the button, and answer yes when asked.")
                : kitErr != "" ? Tr("ما اكتمل التنزيل. تأكد من الإنترنت وجرّب مرة ثانية.", "The download did not finish. Check the internet and try again.")
                : ready ? host ? Tr("جاهز. تدعو أصحابك وتنضم لهم.", "Ready. You can invite friends and join them.") : Tr("جاهز تنضم لأصحابك. عشان تدعوهم على شاشتك افتح Oasis Play من سطح المكتب.", "Ready to join friends. To invite them to your screen, open Oasis Play from the desktop.")
                : OnlineKit.Programs ? OperatingSystem.IsWindows() ? Tr("باقي خطوة صغيرة عشان توصل يد صاحبك. بيسألك ويندوز مرة وحدة، اختر نعم.", "One small step is left, for your friend's controller. Windows asks once: choose yes.") : Tr("باقي خطوة صغيرة عشان توصل يد صاحبك. بيطلب منك كلمة مرور جهازك مرة وحدة.", "One small step is left, for your friend's controller. It asks for this PC's password once.")
                : Tr($"ينزل {mb} ميجا مرة وحدة، ويشتغل وقت اللعب مع صاحبك بس.", $"Downloads {mb} MB once, and runs only while you play with a friend."),
                busy >= 0 ? $"{busy}%" : ready ? "" : Tr("جهّزه", "Get it ready"));   // (the button stays while it works: the controller's place would jump)
            net.Say(checkedOk, checking ? Tr("نفحص...", "Checking...") : checkedSay != "" ? checkedSay : Tr("يتأكد إن شبكتك تسمح لأصحابك يوصلون لك. ياخذ ثواني.", "Makes sure your network lets friends reach you. It takes seconds."), checking ? Tr("نفحص...", "Checking...") : checkedSay != "" ? Tr("افحص مرة ثانية", "Check again") : Tr("افحص الاتصال", "Check the connection"));
            qs.Text = OnlineKit.Quality switch { "light" => Tr("720p، يحتاج رفع 5 ميجابت عندك.", "720p, needs 5 Mbps of upload on your side."), "high" => Tr("1080p بأعلى وضوح، يحتاج رفع 20 ميجابت عندك.", "1080p at its clearest, needs 20 Mbps of upload on your side."), _ => Tr("1080p، يحتاج رفع 10 ميجابت عندك.", "1080p, needs 10 Mbps of upload on your side.") };
            long d = busy >= 0 ? 0 : OnlineKit.OnDisk; del!.IsVisible = disk!.IsVisible = d > 0; disk.Text = Tr($"برامج الأونلاين ماخذة {Math.Max(1, d / 1048576)} ميجا. لو حذفتها تنزل مرة ثانية أول ما تحتاجها.", $"The online programs take {Math.Max(1, d / 1048576)} MB. If you remove them, they come down again when needed.");
        }
        void Again() => Dispatcher.UIThread.Post(Show);
        p.AttachedToVisualTree += (_, _) => { Now += Again; Friends.Changed += Again; Ps3Account.Changed += Again; Show(); }; p.DetachedFromVisualTree += (_, _) => { Now -= Again; Friends.Changed -= Again; Ps3Account.Changed -= Again; };
        Show(); return p;
    }

    static void Get()
    {
        if (busy >= 0) return; busy = 0; kitErr = ""; Now?.Invoke(); bool join = !OnlineKit.CanHost;
        Task.Run(() =>
        {
            string err = ""; int said = 0;
            try { OnlineKit.Get(x => { if (x != said) { said = busy = x; Now?.Invoke(); } }, join); if (!join && !OnlineKit.GetPadDriver()) err = "pad"; } catch (Exception e) { Ui.Log("online parts: " + e.Message); err = "net"; }
            busy = -1; kitErr = err; Now?.Invoke();
        });
    }
    /// the internet with UDP, the kind of router, the friends service: one plain sentence
    static void Check()
    {
        if (checking) return; checking = true; checkedOk = false; Now?.Invoke();
        Task.Run(async () =>
        {
            bool seen = false, strict = false, site = false;
            try { using var t = new FriendTunnel(true); strict = await t.Look(); seen = t.Seen; } catch (Exception e) { Ui.Log("online check: " + e.Message); }
            try { using var h = new HttpClient { Timeout = TimeSpan.FromSeconds(6) }; using var r = await h.GetAsync(Friends.Site + "/"); site = (int)r.StatusCode < 500; } catch (Exception e) { Ui.Log("online check: service: " + e.Message); }
            checkedOk = seen && !strict && site;
            checkedSay = !seen && !site ? Tr("ما قدرت أوصل للإنترنت. تأكد من الشبكة وجرّب مرة ثانية.", "Couldn't reach the internet. Check the network and try again.")
                : !site ? Tr("الإنترنت عندك تمام، بس خدمة الأصدقاء ما ردت الحين. اللعب برمز يشتغل بدونها.", "Your internet is fine, but the friends service did not answer now. Playing with a code works without it.")
                : !seen ? Tr("شبكتك تمنع الاتصال المباشر، فاللعب على الشاشة وألعاب Nintendo 64 وGameCube وWii وSwitch و3DS وDS وPSP ما راح تشتغل منها. باقي ألعاب «كل واحد من جهازه» تشتغل.", "Your network blocks direct connections, so playing over the screen, Nintendo 64, GameCube, Wii, Switch, 3DS, DS and PSP won't work from it. The other games \"each on their own PC\" do.")
                : strict ? Tr("شبكتك تصعّب الاتصال المباشر، مثل بعض شبكات الجوال. يشتغل مع أغلب أصحابك، ولو ما زبط مع واحد جرّبوا من شبكة ثانية.", "Your network makes direct connections harder, as some phone networks do. It works with most friends; if it doesn't with one, try another network.")
                : Tr("تمام. أصحابك يقدرون يوصلون لك.", "All good. Friends can reach you.");
            Ui.Log($"online check: udp {seen}, strict {strict}, service {site}"); checking = false; Now?.Invoke();
        });
    }
}
