// Settings > Online (Windows and Linux): everything about playing with a friend outside the home, in one place, set up once: the account,
// this PC's two programs (OnlineKit), the connection's check, the picture's quality, who may use it, and how each system plays online.
// Nothing here has to be visited: the first invite asks for the same things by itself (LibraryScreen.cs). From the top down: what is left before
// playing with a friend, and its button; the choices, one line each; the long words (each system, privacy, the disk) folded at the end.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public static class OnlinePage
{
    /// one of the three at the top: a round mark (a green tick when it is done), what it is and how it stands, a button only while there is something to press
    sealed class Tile
    {
        readonly Border mark = new() { Width = 36, Height = 36, CornerRadius = new CornerRadius(18), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        readonly TextBlock state = SettingsView.KSmall(""); public readonly Border Chip, Box; readonly int icon;
        public Tile(int icon, string title, int chipIcon, Action press)
        {
            this.icon = icon; Chip = SettingsView.KChip(chipIcon, "", press); Chip.HorizontalAlignment = HorizontalAlignment.Left; Chip.Margin = new Thickness(0, 12, 0, 0);
            var head = new StackPanel { Orientation = Orientation.Horizontal, Children = { mark, new TextBlock { Text = title, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = SettingsView.ShText, VerticalAlignment = VerticalAlignment.Center } } }; state.Margin = new Thickness(0, 10, 0, 0);
            Box = new Border { CornerRadius = new CornerRadius(Ds.RCard), Background = SettingsView.ShGlass, BorderBrush = SettingsView.ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(18, 16), Child = new StackPanel { Children = { head, state, Chip } } };
        }
        /// chip: its words now ("" = no button)
        public void Say(bool ok, string text, string chip)
        {
            state.Text = text; mark.Background = ok ? new SolidColorBrush(Color.Parse("#5AD1B0")) : SettingsView.ShGlass; mark.Child = SettingsView.Ico(ok ? 0xf00c : icon, Ds.IconM, ok ? new SolidColorBrush(Color.Parse("#0E1B17")) : SettingsView.ShText2);
            Chip.IsVisible = chip != ""; SettingsView.ChipText(Chip).Text = chip;
        }
    }
    /// a line of the box of choices: an icon, its name and a short line under it, what is pressed at the end (narrow: under the words)
    static (TextBlock sub, Control line) Line(Panel box, int icon, string title, string sub, Control end)
    {
        var o = new StackPanel(); if (box.Children.Count > 0) o.Children.Add(new Border { Height = 1, Background = SettingsView.ShLine, Margin = new Thickness(0, 14) });
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") }; o.Children.Add(g); box.Children.Add(o);
        var ic = SettingsView.Ico(icon, Ds.IconL, SettingsView.ShText2); ic.VerticalAlignment = VerticalAlignment.Center; ic.Margin = new Thickness(0, 0, 18, 0); g.Children.Add(ic);
        var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(tx, 1); g.Children.Add(tx); var s = SettingsView.KSmall(sub);
        tx.Children.Add(new TextBlock { Text = title, FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = SettingsView.ShText, TextWrapping = TextWrapping.Wrap }); tx.Children.Add(s);
        end.VerticalAlignment = VerticalAlignment.Center; end.Margin = new Thickness(20, 0, 0, 0); Grid.SetColumn(end, 2); g.Children.Add(end); return (s, o);
    }
    /// round choices for a line's end
    static Control Choice((string key, string text)[] items, string now, Action<string> pick)
    {
        var sp = new StackPanel(); SettingsView.KPills(sp, "", items, now, pick); var row = (WrapPanel)sp.Children[0]; row.Children.RemoveAt(0); row.Margin = default; if (row.Children[^1] is Border last) last.Margin = new Thickness(0, 4); return sp;
    }

    /// the connection's last answer, kept while Oasis Play is open ("" = not checked)
    static string checkedSay = ""; static bool checkedOk; static int busy = -1; static bool checking; static string kitErr = "";
    static event Action? Now;   // (a download goes on while the page is closed, and Settings may be made anew meanwhile)

    public static StackPanel Build(Window w, Dictionary<Control, string> titles)
    {
        var p = SettingsView.KitPage(); titles[p] = Tr("الأونلاين", "Online");
        Tile me = null!, pc = null!, net = null!; Border? del = null; TextBlock? disk = null;
        // ---- what is left before playing, and its button
        var top = SettingsView.KBox(p); var hd = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }; top.Children.Add(hd);
        var ht = new TextBlock { FontSize = Ds.BoxTitle, FontWeight = Ds.Strong, Foreground = SettingsView.ShText, TextWrapping = TextWrapping.Wrap }; var hs = SettingsView.KSmall(""); hd.Children.Add(new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { ht, hs } });
        Action todo = () => { }; var main = SettingsView.KChip(0xf00c, "", () => todo(), true); main.Margin = new Thickness(20, 0, 0, 0); Grid.SetColumn(main, 1); hd.Children.Add(main);
        if (top.Parent is Border tb) tb.Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse(Ui.Day ? "#40FFB062" : "#33FFB062"), 0), new GradientStop(Color.Parse(Ui.Day ? "#B3FFFFFF" : "#0DFFFFFF"), 0.75) } };
        var tiles = new Grid { ColumnDefinitions = new ColumnDefinitions("*,14,*,14,*"), Margin = new Thickness(0, 18, 0, 0) }; top.Children.Add(tiles);
        me = new Tile(0xf007, Tr("حسابك", "Your account"), 0xf0c0, () => SettingsView.OpenFriends?.Invoke());
        pc = new Tile(0xf108, Tr("جهازك", "This PC"), 0xf019, () => Get());
        net = new Tile(0xf1eb, Tr("اتصالك", "Your connection"), 0xf1eb, () => Check());
        foreach (var (t, c) in new[] { (me, 0), (pc, 2), (net, 4) }) { Grid.SetColumn(t.Box, c); tiles.Children.Add(t.Box); }

        // ---- the choices, one line each
        var box = SettingsView.KBox(p);
        var far = new CheckBox { IsChecked = Players.FriendsOn }; var kids = new CheckBox { IsChecked = Players.FriendsKids }; var farSw = SettingsView.KSwitch(far);
        Line(box, 0xf0c0, Tr("اللعب مع الأصدقاء", "Play with friends"), Tr("يطلع زر الأصدقاء فوق في شاشة الألعاب، وزر «العب مع صاحبك» في صفحة اللعبة. لو طفيته ما يتصل Oasis Play بخدمة الأصدقاء.", "A friends button on top of the games screen, and \"Play with a friend\" on a game's page. Off: Oasis Play never connects to the friends service."), farSw);
        var kidLine = Line(box, 0xf007, Tr("الأطفال بعد", "Children too"), Tr("يقدرون يدعون ويدخلون مع أصحابهم.", "They can invite their friends and join them."), SettingsView.KSwitch(kids)).line;
        string LookSay(string k) => k switch { "side" => Tr("لوحة على الجنب، والألعاب قدامك وأنت تختار وتنتظر.", "A panel at the side, with your games in view while you choose and wait."), "page" => Tr("أصحابك وألعابكم في صفحة وحدة، وتدعو من شريط تحت.", "Your friends and your games on one page, and you invite from a bar below."), _ => Tr("شاشة كاملة: أنت وصاحبك، واللعبة بينكم.", "A full screen: you, your friend, and the game between you.") };
        TextBlock lookSub = null!; var looks = Choice(new[] { ("room", Tr("غرفة اللعب", "Play room")), ("side", Tr("لوحة جانبية", "Side panel")), ("page", Tr("صفحة الأصدقاء", "Friends page")) }, OnlineKit.Look, k => { OnlineKit.Look = k; lookSub.Text = LookSay(k); });
        var lk = Line(box, 0xf108, Tr("شكل الأونلاين", "How it looks"), LookSay(OnlineKit.Look), looks); lookSub = lk.sub; var lookLine = lk.line;
        string QSay(string k) => k switch { "light" => Tr("720p، تحتاج رفع 5 ميجابت عندك. للألعاب على شاشتك.", "720p, needs 5 Mbps of upload on your side. For games on your screen."), "high" => Tr("1080p بأعلى وضوح، تحتاج رفع 20 ميجابت عندك. للألعاب على شاشتك.", "1080p at its clearest, needs 20 Mbps of upload on your side. For games on your screen."), _ => Tr("1080p، تحتاج رفع 10 ميجابت عندك. لو تقطّع عنده، اختر خفيفة.", "1080p, needs 10 Mbps of upload on your side. If it stutters for them, pick Light.") };
        TextBlock qSub = null!; var ql = Line(box, 0xf26c, Tr("الصورة عند صاحبك", "The picture your friend sees"), QSay(OnlineKit.Quality), Choice(new[] { ("light", Tr("خفيفة", "Light")), ("normal", Tr("متوسطة", "Medium")), ("high", Tr("عالية", "High")) }, OnlineKit.Quality, k => { OnlineKit.Quality = k; qSub.Text = QSay(k); })); qSub = ql.sub;
        // the PS3 games' own online: the account, made and signed in here (Ps3Account.cs)
        TextBlock? ps3 = null; Border? ps3Chip = null; string Who() { var (own, _, _) = Players.Load(); return own && !Players.ShareOnline ? Players.Active().id : "main"; }
        if (Ps3Account.Here)
        {
            ps3Chip = SettingsView.KChip(0xf007, "", () =>
            {
                var id = Who(); if (Players.RpcnName(id) != "" && !Ps3Account.On) { Ps3Account.Turn(w, true); return; }
                _ = Ps3Account.Open(w, id, id == "main" ? "" : Players.Active().name);
            });
            ps3 = Line(box, 0xf0ac, Tr("أونلاين PlayStation 3", "PlayStation 3 online"), "", ps3Chip).sub;
        }
        // the PSP games': a name and one program (PspAccount.cs)
        TextBlock? psp = null; Border? pspChip = null;
        if (PspAccount.Here)
        {
            pspChip = SettingsView.KChip(0xf007, "", () => { var id = Who(); _ = PspAccount.Open(w, id, id == "main" ? "" : Players.Active().name); });
            psp = Line(box, 0xf0ac, Tr("أونلاين PSP", "PSP online"), "", pspChip).sub;
        }
        far.IsCheckedChanged += (_, _) => { var (o, c, l) = Players.Load(); Players.FriendsOn = far.IsChecked == true; Players.Save(o, c, l); Players.FriendsSwitched?.Invoke(); Show(); };
        kids.IsCheckedChanged += (_, _) => { var (o, c, l) = Players.Load(); Players.FriendsKids = kids.IsChecked == true; Players.Save(o, c, l); Players.FriendsSwitched?.Invoke(); };

        // ---- the long words, folded
        var fold = SettingsView.KBox(p, pad: new Thickness(Ds.BoxPadX, 8)); var more = new StackPanel { IsVisible = false }; var chev = new Border { VerticalAlignment = VerticalAlignment.Center, Child = SettingsView.Ico(0xf078, Ds.IconM, SettingsView.ShText2) };
        var fg = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), VerticalAlignment = VerticalAlignment.Center }; var fi = SettingsView.Ico(0xf11b, Ds.IconL, SettingsView.ShText2); fi.Margin = new Thickness(0, 0, 18, 0); fi.VerticalAlignment = VerticalAlignment.Center; fg.Children.Add(fi);
        var ft = new TextBlock { Text = Tr("كيف تلعبون أونلاين؟ والأجهزة والخصوصية", "How do you play online? Systems and privacy"), FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = SettingsView.ShText, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(ft, 1); fg.Children.Add(ft); Grid.SetColumn(chev, 2); fg.Children.Add(chev);
        var fh = new Border { MinHeight = Ds.PillH, CornerRadius = new CornerRadius(Ds.RSmall), Background = Brushes.Transparent, BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent, Padding = new Thickness(6, 0), Margin = new Thickness(-6, 0), Child = fg };
        SettingsView.KPress(fh, () => { more.IsVisible = !more.IsVisible; chev.Child = SettingsView.Ico(more.IsVisible ? 0xf077 : 0xf078, Ds.IconM, SettingsView.ShText2); }); fold.Children.Add(fh); fold.Children.Add(more);

        // how it goes from the first press to playing, in the words of the buttons themselves
        more.Children.Add(Steps());
        // a system picked and its own ways drawn, every system in a table on asking (the owner's choice of three looks), then what the friend sees
        more.Children.Add(PickSystem());
        more.Children.Add(Note(Tr("كل هذا للألعاب اللي فيها أكثر من لاعب. وأونلاين Switch نفسه ما يشتغل الحين، لأن خدمته قفلت في ديسمبر 2026.", "All of this is for games with more than one player. The Switch's own online does not work now: its service closed in December 2026.")));

        // what goes where, plainly; and the way out
        var sb = more; more.Children.Add(new TextBlock { Text = Tr("خصوصيتك", "Your privacy"), FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = SettingsView.ShText, Margin = new Thickness(0, 22, 0, 10) });
        var pv = new Grid { ColumnDefinitions = new ColumnDefinitions("*,14,*"), RowDefinitions = new RowDefinitions("Auto,10,Auto") }; more.Children.Add(pv);
        Fact(pv, 0, 0, 0xf108, Tr("صاحبك يشوف شاشتك كلها في «على شاشتي» بس", "Your friend sees all of your screen only in \"On my screen\""));
        Fact(pv, 2, 0, 0xf11b, Tr("يتحكم بيد التحكم بس، بدون ماوس ولا كيبورد", "They only get a controller: no mouse, no keyboard"));
        Fact(pv, 0, 2, 0xf1eb, Tr("الجهازين يتصلون ببعض مباشرة، فكل واحد يعرف عنوان الثاني على الإنترنت", "The two PCs connect straight to each other, so each knows the other's internet address"));
        Fact(pv, 2, 2, 0xf007, Tr("لا تدعو إلا أحد تعرفه", "Only invite people you know"));
        disk = SettingsView.KSmall(""); disk.Margin = new Thickness(0, 12, 0, 0); sb.Children.Add(disk);
        del = SettingsView.KChip(0xf1f8, Tr("احذف برامج الأونلاين", "Remove the online programs"), () => { if (ScreenPlay.Now != null || RoomPlay.Now != null || busy >= 0) return; OnlineKit.Remove(); fh.Focus(Avalonia.Input.NavigationMethod.Directional); Now?.Invoke(); });   // (this button goes: the controller stays beside it)
        del.HorizontalAlignment = HorizontalAlignment.Left; del.Margin = new Thickness(0, 10, 0, 14); sb.Children.Add(del);

        void Show()
        {
            if (ps3 != null) { var (_, state, chip) = Ps3Account.Now(Who()); ps3.Text = state; ps3Chip!.IsVisible = chip != ""; SettingsView.ChipText(ps3Chip).Text = chip; }
            if (psp != null) { var (state, chip) = PspAccount.Now(Who()); psp.Text = state; SettingsView.ChipText(pspChip!).Text = chip; }
            bool held = main.IsFocused || me.Chip.IsFocused || pc.Chip.IsFocused || net.Chip.IsFocused;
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
            // the top: how many are left of the two that are needed (the connection's check is only to be sure)
            bool signed = Friends.State != "out", set = ready && busy < 0; int left = (signed ? 0 : 1) + (set ? 0 : 1); kidLine.IsVisible = lookLine.IsVisible = on;
            ht.Text = !on ? Tr("اللعب مع الأصدقاء طافي", "Playing with friends is off") : left == 2 ? Tr("خطوتين وتلعب مع أصحابك من بيوتهم", "Two steps and you can play with friends from their homes") : left == 1 ? Tr("باقي خطوة وحدة وتلعب مع أصحابك", "One step left and you can play with friends") : Tr("جاهز تلعب مع أصحابك", "You are ready to play with friends");
            hs.Text = !on ? Tr("شغّله ويطلع لك زر الأصدقاء في شاشة الألعاب.", "Turn it on and the friends button shows on the games screen.") : left > 0 ? Tr("بعدها افتح أي لعبة واضغط «العب مع صاحبك». ولو نسيت خطوة، تطلع لك لحالها أول ما تدعو أحد.", "Then open any game and press \"Play with a friend\". A step you skip is asked for by itself the first time you invite someone.") : Tr("افتح أي لعبة واضغط «العب مع صاحبك»، أو ادخل من زر الأصدقاء.", "Open any game and press \"Play with a friend\", or use the friends button.");
            string word = !on ? Tr("شغّله", "Turn it on") : !signed && inGames ? Tr("سجّل دخولك", "Sign in") : !set ? busy >= 0 ? $"{busy}%" : Tr("جهّز جهازك", "Set up this PC") : inGames ? Tr("الأصدقاء", "Friends") : "";
            todo = !on ? () => far.IsChecked = true : (signed || !inGames) && !set ? () => Get() : () => SettingsView.OpenFriends?.Invoke(); main.IsVisible = word != ""; SettingsView.ChipText(main).Text = word;
            if (held && !(main.IsFocused && main.IsVisible || me.Chip.IsFocused && me.Chip.IsVisible || pc.Chip.IsFocused && pc.Chip.IsVisible || net.Chip.IsFocused && net.Chip.IsVisible)) (main.IsVisible ? main : farSw).Focus(Avalonia.Input.NavigationMethod.Directional);   // (its button went: the controller stays near)
            long d = busy >= 0 ? 0 : OnlineKit.OnDisk; del!.IsVisible = disk!.IsVisible = d > 0; disk.Text = Tr($"برامج الأونلاين ماخذة {Math.Max(1, d / 1048576)} ميجا. لو حذفتها تنزل مرة ثانية أول ما تحتاجها.", $"The online programs take {Math.Max(1, d / 1048576)} MB. If you remove them, they come down again when needed.");
        }
        void Again() => Dispatcher.UIThread.Post(Show);
        p.AttachedToVisualTree += (_, _) => { Now += Again; Friends.Changed += Again; Ps3Account.Changed += Again; PspAccount.Changed += Again; Show(); }; p.DetachedFromVisualTree += (_, _) => { Now -= Again; Friends.Changed -= Again; Ps3Account.Changed -= Again; PspAccount.Changed -= Again; };
        Show(); return p;
    }

    // ---------------- "What plays online?": the three ways drawn, and the systems in a table (the owner, 0.33.1: the long words were too much)
    static string screenWay => Tr("على شاشتي", "On my screen"); static string eachWay => Tr("كل واحد من جهازه", "Each on their own PC"); static string worldWay => Tr("أونلاين اللعبة نفسها", "The game's own online");
    static readonly IBrush teal = new SolidColorBrush(Color.Parse("#5AD1B0"));
    static TextBlock Words(string t, double size, IBrush color, bool strong = false) => new() { Text = t, FontSize = size, FontWeight = strong ? Ds.Medium : FontWeight.Normal, Foreground = color, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    static Control Note(string t) { var n = SettingsView.KSmall(t); n.Margin = new Thickness(0, 12, 0, 0); return n; }
    /// one way: you and the other side with a line between them, who needs the game under each, its name and one short line
    static void Way(Grid g, int col, string title, string sub, (int icon, string name, string tag, bool on) a, (int icon, string name, string tag, bool on) b, Control? under = null)
    {
        Control Side((int icon, string name, string tag, bool on) s)
        {
            var ic = SettingsView.Ico(s.icon, Ds.IconL, SettingsView.ShAccW); ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center;
            var name = Words(s.name, Ds.Label, SettingsView.ShText, true); name.Margin = new Thickness(0, 8, 0, 2);
            return new StackPanel { Children = { new Border { Width = 58, Height = 58, CornerRadius = new CornerRadius(29), Background = SettingsView.ShGlass, BorderBrush = SettingsView.ShLine, BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, Child = ic }, name, Words(s.tag, Ds.Small, s.on ? SettingsView.ShTeal : SettingsView.ShText2) } };
        }
        var pic = new Grid { ColumnDefinitions = new ColumnDefinitions("3*,2*,3*") };
        var left = Side(a); var right = Side(b); Grid.SetColumn(right, 2); pic.Children.Add(left); pic.Children.Add(right);
        var line = new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Background = SettingsView.ShAccW, Opacity = 0.7, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 28, 0, 0) }; Grid.SetColumn(line, 1); pic.Children.Add(line);
        var name2 = Words(title, Ds.Label, SettingsView.ShText, true); var say = Words(sub, Ds.Small, SettingsView.ShText2); say.Margin = new Thickness(0, 4, 0, 16);
        var box = new Border { CornerRadius = new CornerRadius(Ds.RCard), Background = SettingsView.ShGlass, BorderBrush = SettingsView.ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(16, 16), Child = new StackPanel { Children = { name2, say, pic } } };
        if (under != null) ((StackPanel)box.Child).Children.Add(under);
        Grid.SetColumn(box, col); g.Children.Add(box);
    }
    /// the systems that play the same ways together, and what each way needs there (null: not that way; "": yes, nothing to add)
    static (string names, string? screen, string? each, string? world)[] Rows()
    {
        string sep = " · ", arcade = Tr("الأركيد", "Arcade"), invite = Tr("بدعوة صديق", "By inviting a friend"), code = Tr("بدعوة أو برمز", "An invite or a code"), local = Tr("ألعاب اللعب المحلي، بدعوة", "Local wireless games, by invite"), free = Tr("بحساب مجاني", "With a free account"), cable = Tr("ألعاب الكيبل", "Link cable games");
        return new (string names, string? screen, string? each, string? world)[]
        {
            ("PlayStation 1" + sep + "PlayStation 2", "", invite, null), ("PlayStation 3", "", null, free), ("PSP", null, Tr("ألعاب Ad\u00a0Hoc، بدعوة", "Ad Hoc games, by invite"), Tr("36 لعبة، باسم تختاره", "36 games, with a name you pick")),
            ("NES" + sep + "SNES", "", code, null), ("Nintendo 64" + sep + "GameCube" + sep + "Wii", "", invite, null), ("Wii U", "", null, null), ("Switch" + sep + "Switch 2", "", local, null),
            ("Nintendo 3DS", null, local, null), ("Nintendo DS", null, Tr("وأنتم في نفس البيت", "When in the same home"), null),
            ("Genesis" + sep + "Master System" + sep + "Sega CD" + sep + "Sega 32X", "", code, null), ("Saturn", "", invite, null), ("Dreamcast", "", Tr("ملفات chd، بدعوة", ".chd games, by invite"), Tr("ألعاب فيها أونلاين، بدون حساب", "Games with online, no account")), ("Xbox", "", Tr("ألعاب System\u00a0Link، بدعوة", "System Link games, by invite"), null), ("Xbox 360", "", null, null),
            (arcade + sep + "Atari 2600" + sep + "TurboGrafx-CD", "", code, null), ("Atari 7800" + sep + "MSX", "", invite, null), ("Game Boy" + sep + "Game Boy Color", null, Tr("ألعاب الكيبل، بدعوة", "Link cable games, by invite"), null),
            ("PS Vita", null, Tr("ألعاب Ad\u00a0Hoc، وأنتم في نفس البيت", "Ad\u00a0Hoc games, in the same home"), null), ("Game Boy Advance", cable, null, null), ("Game Gear", cable, Tr("ألعاب الكيبل، بدعوة", "Link cable games, by invite"), null),
        };
    }
    /// the systems, one line for those that play the same ways: a tick (and what it needs, in two or three words) or nothing
    static Control Table()
    {
        var rows = Rows();
        var g = new StackPanel(); int at = 0;
        Grid Row() => new() { ColumnDefinitions = new ColumnDefinitions("6*,3*,4*,4*"), MinHeight = 46 };
        void Put(Grid r, int col, Control c) { c.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(c, col); r.Children.Add(c); }
        var head = Row(); g.Children.Add(new Border { Padding = new Thickness(16, 6), Child = head });
        var first = Words(Tr("الجهاز", "System"), Ds.Small, SettingsView.ShText2, true); first.HorizontalAlignment = HorizontalAlignment.Left; Put(head, 0, first);
        foreach (var (w, i) in new[] { (screenWay, 1), (eachWay, 2), (worldWay, 3) }) Put(head, i, Words(w, Ds.Small, SettingsView.ShAccW, true));
        foreach (var (names, screen, each, world) in rows)
        {
            var r = Row(); var n = new TextBlock { Text = names, FontSize = Ds.Small, FontWeight = Ds.Medium, Foreground = SettingsView.ShText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0) }; Put(r, 0, n);
            if (screen == null && each == null && world == null) { var no = Words(Tr("شاشتها للاعب واحد، فما فيها لعب مع صاحبك", "One player's screen: no playing with a friend"), Ds.Small, SettingsView.ShText2); Grid.SetColumnSpan(no, 3); Put(r, 1, no); }
            else foreach (var (c, i) in new[] { (screen, 1), (each, 2), (world, 3) })
            {
                if (c == null) { Put(r, i, new Border { Width = 14, Height = 2, CornerRadius = new CornerRadius(1), Background = SettingsView.ShText2, Opacity = 0.45, HorizontalAlignment = HorizontalAlignment.Center }); continue; }
                var ic = SettingsView.Ico(0xf00c, Ds.Small * 0.8, new SolidColorBrush(Color.Parse("#0E1B17"))); ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center;
                var cell = new StackPanel { Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center, Children = { new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = teal, HorizontalAlignment = HorizontalAlignment.Center, Child = ic } } };
                if (c != "") cell.Children.Add(Words(c, Ds.Small * 0.9, SettingsView.ShText2)); Put(r, i, cell);
            }
            g.Children.Add(new Border { Padding = new Thickness(16, 7), CornerRadius = new CornerRadius(Ds.RSmall), Background = at++ % 2 == 0 ? SettingsView.ShGlass : Brushes.Transparent, Child = r });
        }
        return new Border { Margin = new Thickness(0, 14, 0, 0), CornerRadius = new CornerRadius(Ds.RCard), BorderBrush = SettingsView.ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(6), Child = g };
    }
    static void WayAt(Grid g, int col, int way, Control? under = null, string world = "")
    {
        string you = Tr("أنت", "You"), pal = Tr("صاحبك", "Your friend"), has = Tr("عنده اللعبة", "Has the game"), mine = Tr("عندك اللعبة", "You have the game");
        if (way == 0) Way(g, col, screenWay, Tr("يشوف شاشتك ويلعب معك بيده", "They see your screen and play with their controller"), (0xf108, you, mine, true), (0xf11b, pal, Tr("ما يحتاجها", "Doesn't need it"), false), under);
        else if (way == 1) Way(g, col, eachWay, Tr("نفس اللعبة عند الاثنين. أخف على الإنترنت", "The same game on both sides. Lighter on the internet"), (0xf108, you, mine, true), (0xf108, pal, has, true), under);
        else Way(g, col, worldWay, world, (0xf108, you, mine, true), (0xf0ac, Tr("أي أحد", "Anyone"), Tr("في العالم", "In the world"), false), under);
    }
    /// four numbered steps with a line between them, and what to do for a friend without an account
    static Control Steps()
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), Margin = new Thickness(0, 16, 0, 4) }; int n = 0;
        var line = new Border { Height = 2, Background = SettingsView.ShAccW, Opacity = 0.45, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 21, 0, 0) };
        var under = new Grid { ColumnDefinitions = new ColumnDefinitions("*,6*,*") }; Grid.SetColumn(line, 1); under.Children.Add(line); Grid.SetColumnSpan(under, 4); g.Children.Add(under);
        foreach (var (title, sub) in new[]
        {
            (Tr("افتح صفحة اللعبة", "Open the game's page"), Tr("أي لعبة فيها أكثر من لاعب", "Any game for more than one player")),
            (Tr("اضغط «العب مع صاحبك»", "Press \"Play with a friend\""), Tr("اختر صاحبك وادعه", "Choose your friend and invite them")),
            (Tr("توصله الدعوة", "They get the invite"), Tr("ويضغط «ادخل» من عنده", "And press \"Join\" on their side")),
            (Tr("تلعبون سوا", "You play together"), Tr("اللعبة تفتح لحالها", "The game opens by itself")),
        })
        {
            var num = new TextBlock { Text = (n + 1).ToString(), FontSize = Ds.Label, FontWeight = Ds.Strong, Foreground = SettingsView.ShAccT, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var name = Words(title, Ds.Label, SettingsView.ShText, true); name.Margin = new Thickness(0, 10, 0, 2);
            var c = new StackPanel { Margin = new Thickness(6, 0), Children = { new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = SettingsView.ShAcc, HorizontalAlignment = HorizontalAlignment.Center, Child = num }, name, Words(sub, Ds.Small, SettingsView.ShText2) } };
            Grid.SetColumn(c, n++); g.Children.Add(c);
        }
        var no = Note(Tr("ما عنده حساب؟ الأجهزة المكتوب عندها «بدعوة أو برمز» تطلّع لها رمز من نفس الزر، وترسله له بأي طريقة.", "No account? Systems marked \"An invite or a code\" give you a code from the same button: send it any way you like.")); no.HorizontalAlignment = HorizontalAlignment.Center;
        return new StackPanel { Children = { g, no } };
    }
    static Grid Three() => new() { ColumnDefinitions = new ColumnDefinitions("*,14,*,14,*"), Margin = new Thickness(0, 14, 0, 0) };
    /// a system picked, and only its own ways shown
    static Control PickSystem()
    {
        var all = Rows().SelectMany(r => r.names.Split(" · ").Select(n => (n, r))).ToList(); var show = new StackPanel(); var sp = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        void Show(string k)
        {
            var r = all.First(x => x.n == k).r; show.Children.Clear(); var g = Three(); int at = 0;
            foreach (var (how, i) in new[] { (r.screen, 0), (r.each, 1), (r.world, 2) })
                if (how != null) { var u = how == "" || i == 2 ? null : Words(how, Ds.Small, SettingsView.ShAccW, true); if (u != null) u.Margin = new Thickness(0, 12, 0, 0); WayAt(g, at++ * 2, i, u, k switch { "Dreamcast" => Tr("تدخله من قائمة اللعبة، بدون حساب", "Entered from the game's menu, no account needed"), "PSP" => Tr("لبعض الألعاب، باسم تختاره من هالصفحة", "For some games, with a name you pick on this page"), _ => Tr("تدخله من قائمة اللعبة، بحساب مجاني", "Entered from the game's menu, with a free account") }); }
            show.Children.Add(at > 0 ? g : Note(Tr("شاشته للاعب واحد، فما فيه لعب مع صاحبك.", "Its screen is for one player: no playing with a friend.")));
        }
        SettingsView.KPills(sp, Tr("اختر الجهاز وشف كيف تلعبون عليه:", "Pick a system to see how you play on it:"), all.Select(x => (x.n, x.n)).ToArray(), "PlayStation 3", Show); Show("PlayStation 3"); sp.Children.Add(show);
        // (made on the first press: fourteen lines nobody may ask for)
        Control? table = null; Border chip = null!; string Word() => table is { IsVisible: true } ? Tr("اخفِ الجدول", "Hide the table") : Tr("كل الأجهزة في جدول", "Every system in a table");
        chip = SettingsView.KChip(0xf03a, Word(), () => { if (table == null) { table = Table(); sp.Children.Add(table); } else table.IsVisible = !table.IsVisible; SettingsView.ChipText(chip).Text = Word(); });
        chip.HorizontalAlignment = HorizontalAlignment.Left; chip.Margin = new Thickness(0, 14, 0, 0); sp.Children.Add(chip); return sp;
    }
    /// one short fact with its icon
    static void Fact(Grid g, int col, int row, int icon, string text)
    {
        var ic = SettingsView.Ico(icon, Ds.IconM, SettingsView.ShAccW); ic.VerticalAlignment = VerticalAlignment.Center; ic.Margin = new Thickness(0, 0, 14, 0); DockPanel.SetDock(ic, Dock.Left);
        var tx = SettingsView.KSmall(text); tx.VerticalAlignment = VerticalAlignment.Center;
        var b = new Border { CornerRadius = new CornerRadius(Ds.RSmall), Background = SettingsView.ShGlass, Padding = new Thickness(16, 12), Child = new DockPanel { Children = { ic, tx } } }; Grid.SetColumn(b, col); Grid.SetRow(b, row); g.Children.Add(b);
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
                : !seen ? Tr("شبكتك تمنع الاتصال المباشر، فاللعب على الشاشة وألعاب PlayStation 1 و2 وSaturn وGame Boy وGame Gear وMSX وAtari 7800 وNintendo 64 وDreamcast وGameCube وWii وSwitch و3DS وDS وPSP وPS Vita وXbox ما راح تشتغل منها. باقي ألعاب «كل واحد من جهازه» تشتغل.", "Your network blocks direct connections, so playing over the screen, PlayStation 1 and 2, Saturn, Game Boy, Game Gear, MSX, Atari 7800, Nintendo 64, Dreamcast, GameCube, Wii, Switch, 3DS, DS, PSP, PS Vita and Xbox won't work from it. The other games \"each on their own PC\" do.")
                : strict ? Tr("شبكتك تصعّب الاتصال المباشر، مثل بعض شبكات الجوال. يشتغل مع أغلب أصحابك، ولو ما زبط مع واحد جرّبوا من شبكة ثانية.", "Your network makes direct connections harder, as some phone networks do. It works with most friends; if it doesn't with one, try another network.")
                : Tr("تمام. أصحابك يقدرون يوصلون لك.", "All good. Friends can reach you.");
            Ui.Log($"online check: udp {seen}, strict {strict}, service {site}"); checking = false; Now?.Invoke();
        });
    }
}
