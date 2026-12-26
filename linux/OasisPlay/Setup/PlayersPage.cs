// Settings > Players (Windows and Linux): who plays on this PC (each with their own saves when it is on) and the people on
// another PC to play with online. Kept at once in Tools/players.json (Players.cs). The code is 4 numbers from 1 to 8, each a controller button
// (1 ✕ 2 ○ 3 ▢ 4 △ 5 ↑ 6 ↓ 7 ← 8 →): typed here, pressed in "Who are you?" and the game menu. An admin's code also opens Settings (App.cs);
// with a child's account every grown-up needs a code. "Move saves" copies or moves a player's saves and save states to another player (SaveTransfer.cs).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public static class PlayersPage
{
    static readonly string[] Colors = { "#378ADD", "#D4537E", "#639922", "#EF9F27", "#7F77DD", "#1D9E75" };
    const string LRM = "‎";
    static Panel list = null!; static Window owner = null!;

    // Players, as the mockup s-4-players draws it: each player as a card (their colour and first letter, their name, what they are; the one
    // playing now framed in the accent), a card to add one; then every player's own saves and the online accounts as switches, the
    // children's time (the weekend, the report) and Settings' lock, each in its box. The changes are kept at once, as before
    public static StackPanel Build(Window w, Dictionary<Control, string> titles)
    {
        owner = w;
        var p = SettingsView.KitPage(); titles[p] = Tr("اللاعبين", "Players");
        var (own0, _, _) = Players.Load();
        var pb = SettingsView.KBox(p, Tr("اللاعبين", "Players"), Tr("اللي يلعبون على هالجهاز، واللي تلعب معهم أونلاين من جهاز ثاني.", "Who plays on this PC, and the people you play with online from another PC."));
        list = new UniformGrid { Columns = 4, Margin = new Thickness(0, 14, -14, 0) }; pb.Children.Add(list);
        // every player's own saves (a switch), the note under it; sharing the online accounts (a switch) when it is on; moving saves
        var own = new CheckBox { IsChecked = own0 };
        var ob = SettingsView.KSwitchBox(p, Tr("كل لاعب له ملفات حفظه", "Every player has their own saves"), Tr("أول ما تفتح Oasis Play يسألك \"مين أنت؟\" (بيد التحكم)، وكل لاعب يلعب على ملفات حفظه وأماكنه المحفوظة. اللاعب الأول يكمّل على ملفات الحفظ اللي عندك الحين. طافي: الكل يلعب على نفس ملفات الحفظ مثل ما كان.", "When Oasis Play opens it asks \"Who are you?\" (with the controller), and every player plays on their own saves and saved spots. The first player keeps the saves you have now. Off: everyone plays on the same saves, as before."), own);
        ob.Children.Add(SettingsView.KSmall(Tr("في سويتش وPS3 ووي يو كل لاعب يصير له مستخدم باسمه داخل المحاكي. بطاقة ذاكرة الدريمكاست وDolphin، وPPSSPP وmelonDS وFlycast لما تختارها للعبة، تبقى مشتركة.", "On Switch, PS3 and Wii U every player becomes a user with their name inside the emulator. The Dreamcast memory card and Dolphin, and PPSSPP, melonDS and Flycast when picked for a game, stay shared."), 14));
        own.IsCheckedChanged += (_, _) => { var (_, c, l) = Players.Load(); Players.Save(own.IsChecked == true, c, l); Refresh(); };
        var mainName = Players.Load().list.First(x => x.id == "main").name;
        var share = new CheckBox { IsChecked = Players.ShareOnline };
        shareBox = SettingsView.KSwitchBox(p, Tr("شارك حسابات الأونلاين مع كل اللاعبين", "Share the online accounts with every player"), Tr($"شغّال: كل اللاعبين يلعبون أونلاين بحسابات {mainName} في بلايستيشن 3 والسويتش ووي يو. طافي: كل لاعب يسجّل بحسابه هو من زر \"حسابات الأونلاين\" جنب اسمه، ولين يسجّل يلعب بدون أونلاين.", $"On: every player plays online with {mainName}'s accounts (RPCN on PlayStation 3, Nextendo on Switch, Pretendo on Wii U). Off: each player signs in with their own from the \"Online accounts\" button by their name, and plays without online until they do."), share);
        share.IsCheckedChanged += (_, _) => { var (o, c, l) = Players.Load(); Players.ShareOnline = share.IsChecked == true; Players.Save(o, c, l); Refresh(); };
        // friends outside the home (Friends.cs, Online.cs): nothing goes out before the player opens the list; children only when allowed too
        var far = new CheckBox { IsChecked = Players.FriendsOn }; var farKids = new CheckBox { IsChecked = Players.FriendsKids, IsVisible = Players.FriendsOn, Margin = new Thickness(0, 10, 0, 0), Content = Tr("الأطفال يقدرون بعد", "Children can too") };
        var fb = SettingsView.KSwitchBox(p, Tr("الأصدقاء واللعب برا البيت", "Friends and play outside the home"), Tr("شغّال: يطلع لك زر الأصدقاء فوق في شاشة الألعاب، وزر «العب مع صاحبك» في صفحة كل لعبة تنفع أونلاين (ألعاب نينتندو وسيجا القديمة). تدعو صاحبك وتشتغل عنده نفس اللعبة، أو تعطيه رمز بدون حساب. بدون إعدادات راوتر، وما أحد يشوف عنوان جهاز الثاني. اللعب يمر على سيرفرات RetroArch، ويحتاج نفس ملف اللعبة ونفس نسخة Oasis Play عند الاثنين.", "On: a friends button on top of the games screen, and \"Play with a friend\" on the page of every game that can be played online (the old Nintendo and Sega systems). Invite a friend and the same game opens on their PC, or give them a code with no account. No router settings, and neither PC sees the other's address. The game goes through RetroArch's servers, and needs the same game file and the same version of Oasis Play on both."), far);
        fb.Children.Add(farKids);
        far.IsCheckedChanged += (_, _) => { var (o, c, l) = Players.Load(); Players.FriendsOn = far.IsChecked == true; Players.Save(o, c, l); farKids.IsVisible = Players.FriendsOn; };
        farKids.IsCheckedChanged += (_, _) => { var (o, c, l) = Players.Load(); Players.FriendsKids = farKids.IsChecked == true; Players.Save(o, c, l); };
        move = SettingsView.KChip(0xf362, Tr("انقل ملفات الحفظ بين اللاعبين", "Move saves between players"), async () => await MoveSaves()); move.HorizontalAlignment = HorizontalAlignment.Left; move.Margin = new Thickness(0, 12, 0, 0);
        ob.Children.Add(move);
        // the children's time: the weekend days, the report
        var kb = SettingsView.KBox(p, Tr("وقت اللعب للأطفال", "Children's play time"), Tr("الوقت ينحسب داخل الألعاب بس. قبل ما يخلص بـ10 دقايق يطلع تنبيه، وبعدها تنحفظ اللعبة وتنقفل.", "Only time in games counts. 10 minutes before it ends a notice shows, then the game is saved and closed."));
        SettingsView.KPills(kb, Tr("الويكند", "The weekend"), new[] { ("frisat", Tr("الجمعة والسبت", "Friday and Saturday")), ("satsun", Tr("السبت والأحد", "Saturday and Sunday")) }, Players.Weekend == "satsun" ? "satsun" : "frisat",
            k => { var (o, c, l) = Players.Load(); Players.Weekend = k; Players.Save(o, c, l); Refresh(); });
        var stats = SettingsView.KChip(0xf080, Tr("تقرير وقت اللعب", "Play time report"), async () => await Stats()); stats.HorizontalAlignment = HorizontalAlignment.Left; stats.Margin = new Thickness(0, 14, 0, 0); kb.Children.Add(stats);
        // Settings' lock (an admin's code)
        var lb = SettingsView.KBox(p, Tr("قفل الإعدادات", "Settings' lock"), Tr("الإعدادات تنفتح برمز أي مسؤول، نفس رمزه على الذراع. لو فيه حساب طفل، لازم كل الكبار يكون لهم رمز، عشان الطفل ما يغيّر وقته بنفسه.", "Settings open with any admin's code, the same as their code on the controller. With a child's account every grown-up needs a code, so the child can't change their own time."));
        var passRow = new DockPanel { Margin = new Thickness(0, 12, 0, 0) }; lb.Children.Add(passRow);
        passSet = SettingsView.KChip(0xf023, "", async () => { var h = await Code(owner, "main"); if (h != null) { var (o, c, l) = Players.Load(); l.First(x => x.id == "main").code = h; Players.Save(o, c, l); Refresh(); } });
        DockPanel.SetDock(passSet, Dock.Right); passRow.Children.Add(passSet);
        passTxt = new TextBlock { FontSize = 16, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap }; passRow.Children.Add(passTxt);
        Refresh();
        return p;
    }
    static TextBlock? passTxt; static Border? passSet, move; static StackPanel? shareBox;
    /// to check the look (SettingsView test hooks): a player's window (null id: the play time)
    public static void Test(string? id) { autoRun = id == "movesaves-run"; _ = id == null ? Stats() : id.StartsWith("playstats:") ? Stats(id[10..]) : id.StartsWith("online:") ? OnlineAccounts(id[7..]) : id is "movesaves" or "movesaves-run" ? MoveSaves() : id == "codepad" ? Code(owner, "main") : Edit(id == "new" ? null : id); }
    static bool autoRun;   // (test: --player movesaves-run ticks every game and copies them)

    static Control Badge(Player pl, double size = 40)
    {
        var g = new Grid { Width = size, Height = size };
        g.Children.Add(new Ellipse { Fill = Ui.B(pl.color) });
        g.Children.Add(new TextBlock { Text = pl.name.Length > 0 ? pl.name[..1] : "?", FontSize = size * 0.45, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        return g;
    }

    static void Refresh()
    {
        list.Children.Clear(); var (own, cur, players) = Players.Load();
        // Settings' lock: which admins have a code, and a warning when a child could open Settings
        if (passTxt != null)
        {
            bool kid = Players.HasChild(players);
            var withCode = players.Where(x => x.where != "online" && Players.Kind(x) == "admin" && x.code != "").Select(x => x.name).ToList();
            var main = players.First(x => x.id == "main");
            passTxt.Text = withCode.Count > 0 ? Tr("مقفلة برمز: " + string.Join("، ", withCode), "Locked with the code of: " + string.Join(", ", withCode))
                : kid ? Tr("ما فيه رمز مسؤول: الطفل يقدر يفتح الإعدادات ويغيّر وقته. سوّ رمز للمسؤول.", "No admin's code: a child could open Settings and change their time. Make the admin a code.")
                : Tr("مو مقفلة: ما فيه مسؤول له رمز.", "Not locked: no admin has a code.");
            passTxt.Foreground = withCode.Count == 0 && kid ? SettingsView.ShAccW : SettingsView.ShText;
            SettingsView.ChipText(passSet!).Text =main.code != "" ? Tr($"غيّر رمز {main.name}", $"Change {main.name}'s code") : Tr($"سوّ رمز لـ{main.name}", $"Make {main.name} a code");
        }
        // moving saves: only when every player has their own saves and there are two players here
        if (move != null) move.IsVisible = own && players.Count(x => x.where != "online") > 1;
        // sharing the online accounts: only with every player's own saves (without it everyone is the first player anyway)
        if (shareBox?.Parent?.Parent?.Parent is Control sbx) sbx.IsVisible = own;
        var now = DateTime.Now; var times = Players.PlayTime();
        var on = own ? cur : "main";
        foreach (var pl in players)
        {
            var id = pl.id; bool sel = pl.id == on;
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var b = Badge(pl, 84); b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(0, 4, 0, 12); sp.Children.Add(b);
            sp.Children.Add(new TextBlock { Text = pl.name, FontSize = 20, FontWeight = FontWeight.Medium, Foreground = SettingsView.ShText, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var sub = new List<string>();
            var kd = Players.Kind(pl);
            if (pl.where == "online") sub.Add(Tr($"أونلاين من {pl.host}", $"Online from {pl.host}"));
            else sub.Add(kd == "admin" ? Tr("المسؤول", "Admin") : kd == "child" ? Tr("طفل", "Child") : Tr("لاعب", "Player"));
            if (kd == "child" && pl.where != "online")
            {
                int used = (int)Math.Ceiling(Players.DaySeconds(times, pl.id, now) / 60.0), lim = Players.DayLimit(pl, now);
                sub.Add(lim > 0 ? Tr($"اليوم {Players.Minutes(used, false)} من {Players.Minutes(lim, false)}", $"Today {Players.Minutes(used, true)} of {Players.Minutes(lim, true)}") : Tr($"اليوم {Players.Minutes(used, false)}", $"Today {Players.Minutes(used, true)}"));
            }
            if (own && pl.id == cur) sub.Add(Tr("يلعب الحين", "Playing now"));
            sp.Children.Add(new TextBlock { Text = string.Join(" · ", sub), FontSize = 15, Foreground = SettingsView.ShText2, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
            // its small buttons: online accounts (each with their own), remove; the card itself opens it
            var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) }; sp.Children.Add(tools);
            tools.Children.Add(Small(0xf304, Tr("تعديل", "Edit"), async () => await Edit(id)));
            if (own && !Players.ShareOnline && pl.where != "online") tools.Children.Add(Small(0xf0ac, Tr("حسابات الأونلاين", "Online accounts"), async () => await OnlineAccounts(id)));
            if (pl.id != "main") tools.Children.Add(Small(0xf2ed, Tr("شيل", "Remove"), async () => await Remove(id)));
            var card = new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(2), Padding = new Thickness(16, 18), Margin = new Thickness(0, 0, 14, 14), Child = sp,
                BorderBrush = sel ? SettingsView.ShAcc : SettingsView.ShLine, Background = sel ? SettingsView.ShAccSoft : SettingsView.ShGlass };
            SettingsView.KPress(card, async () => await Edit(id));
            list.Children.Add(card);
        }
        // a new player: a dashed card
        var ng = new Grid { MinHeight = 200, Margin = new Thickness(0, 0, 14, 14), Cursor = new Cursor(StandardCursorType.Hand) };
        ng.Children.Add(new Avalonia.Controls.Shapes.Rectangle { RadiusX = 18, RadiusY = 18, Stroke = SettingsView.ShText3, StrokeThickness = 1.5, StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 3 } });
        var np = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 10 }; ng.Children.Add(np);
        np.Children.Add(new TextBlock { Text = "+", FontSize = 34, Foreground = SettingsView.ShText2, HorizontalAlignment = HorizontalAlignment.Center });
        np.Children.Add(new TextBlock { Text = Tr("لاعب جديد", "New player"), FontSize = 18, Foreground = SettingsView.ShText2, HorizontalAlignment = HorizontalAlignment.Center });
        var nb = new Border { Child = ng, Background = Brushes.Transparent }; SettingsView.KPress(nb, async () => await Edit(null)); list.Children.Add(nb);
    }
    /// a small round button on a player's card (its tip says what it does); it does not open the card too
    static Border Small(int icon, string tip, Action a)
    {
        var b = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Background = SettingsView.ShGlass, BorderBrush = SettingsView.ShLine, BorderThickness = new Thickness(1), Cursor = new Cursor(StandardCursorType.Hand),
            Child = SettingsView.FaIcon(icon, 14, SettingsView.ShText2), Focusable = true, Tag = a };
        ToolTip.SetTip(b, tip);
        b.PointerPressed += (_, e) => { e.Handled = true; if (e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) try { a(); } catch (Exception x) { Ui.Log("players: " + x.Message); } };
        return b;
    }

    /// a player's own online sign-ins (sharing off): RPCS3's RPCN and Lichii's Nextendo, each opened for this player only
    static async Task OnlineAccounts(string id)
    {
        var pl = Players.Load().list.FirstOrDefault(x => x.id == id); if (pl == null) return;
        var d = Dialog(Tr($"حسابات الأونلاين: {pl.name}", $"Online accounts: {pl.name}"), 600);
        var sp = new StackPanel { Margin = new Thickness(22, 18, 22, 18) }; d.Content = sp;
        SettingsView.Text(sp, Tr($"حسابات الأونلاين: {pl.name}", $"Online accounts: {pl.name}"), 20, SettingsView.White, true, "0,0,0,6");
        SettingsView.Text(sp, Tr($"كل حساب هنا يخص {pl.name} بس. اضغط \"سجّل\"، وينفتح المحاكي: سوّ حساب جديد أو سجّل دخولك، وبعدها اقفل المحاكي. بدون حساب يلعب بدون أونلاين.", $"Every account here is {pl.name}'s only. Press \"Sign in\" and the emulator opens: make a new account or sign in, then close the emulator. Without an account they play without online."), 13, SettingsView.Gray, false, "0,0,0,12");
        var rows = new List<(string kind, TextBlock text, Button btn)>();
        foreach (var (kind, label, app) in new[] { ("rpcs3", Tr("حساب RPCN لبلايستيشن 3", "PlayStation 3 (RPCN)"), "RPCS3.AppImage"), ("lichii", Tr("حساب Nextendo للسويتش", "Switch (Nextendo)"), "Lichii.AppImage") })
        {
            var exe = OperatingSystem.IsWindows() ? Paths.EmuExe(kind == "rpcs3" ? "RPCS3" : "Lichii")! : Paths.Emu(app); if (!File.Exists(exe)) continue;
            var dp = new DockPanel();
            var b = SettingsView.Btn("", pad: "12,4"); b.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(b, Dock.Right); dp.Children.Add(b);
            var info = new StackPanel(); dp.Children.Add(info);
            SettingsView.Text(info, label, 15, SettingsView.White, true, "0,0,0,0");
            var st = new TextBlock { FontSize = 14, Margin = new Thickness(0, 2, 0, 0) }; info.Children.Add(st);
            sp.Children.Add(new Border { Background = SettingsView.Box, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8), Margin = new Thickness(0, 0, 0, 6), Child = dp });
            b.Click += async (_, _) =>
            {
                try
                {
                    if (kind == "rpcs3") Players.UseRpcs3Online(id);
                    else
                    {
                        int ix = 0;
                        if (id != "main") { var (o, c, l) = Players.Load(); var me = l.First(x => x.id == id); ix = Players.YuzuUser(me); Players.Save(o, c, l); Players.UseLichiiOnline(me, id); }   // their Switch user, without main's copied sign-in
                        Players.SetLichiiCurrentUser(ix);
                    }
                    if (OperatingSystem.IsWindows()) WinJobs.OpenOnline(kind, exe);   // (Windows: the emulator opened on its sign-in page, Open-Rpcn.ps1 / Open-Nextendo.ps1)
                    else
                    {
                        var psi = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false }; Paths.AppImageEnv(psi); if (kind == "lichii") psi.Environment["QT_QPA_PLATFORM"] = "xcb";
                        System.Diagnostics.Process.Start(psi);
                    }
                }
                catch (Exception x) { Ui.Log("online account: " + x.Message); }
                if (SettingsView.Of(owner) is { } sw) await sw.Msg(kind == "rpcs3"
                    ? Tr("انفتح RPCS3. من القائمة فوق اختار Manage، بعدها Network Services، بعدها RPCN. هناك تسوي حساب مجاني أو تسجّل دخولك، وبعدها اقفل RPCS3.", "RPCS3 opened. From the menu at the top choose Manage, then Network Services, then RPCN. There you make a free account or sign in, then close RPCS3.")
                    : Tr("انفتح Lichii. اضغط زر الترس (Settings) فوق، بعدها Multiplayer، وبعدها Sign in to Nextendo. سجّل دخولك في المتصفح، ولما يطلع اسمك في Lichii اقفله.", "Lichii opened. Press the gear (Settings) at the top, then Multiplayer, then Sign in to Nextendo. Sign in in the browser, and when Lichii shows your name close it."), "RPCN / Nextendo");
            };
            rows.Add((kind, st, b));
        }
        if (rows.Count == 0) SettingsView.Text(sp, Tr("ما فيه محاكي له حساب أونلاين مركّب (RPCS3 أو Lichii).", "No emulator with an online account is installed (RPCS3 or Lichii)."), 14, SettingsView.White);
        SettingsView.Text(sp, Tr("وي يو: حساب Pretendo يتسجّل داخل Cemu نفسه، ولكل لاعب مستخدمه هناك.", "Wii U (Pretendo): the account is signed in inside Cemu itself, on each player's own user."), 12, SettingsView.Gray, false, "0,6,0,12");
        void Show()
        {
            var me = Players.Load().list.FirstOrDefault(x => x.id == id) ?? pl;
            foreach (var (kind, text, btn) in rows)
            {
                bool signed = kind == "rpcs3" ? Players.TestRpcs3Online(id) : Players.TestLichiiOnline(me);
                text.Text = signed ? Tr("✓ مسجّل", "✓ Signed in") : Tr("ما سجّل: يلعب بدون أونلاين", "Not signed in: plays without online");
                text.Foreground = signed ? SettingsView.Green : SettingsView.Gray;
                btn.Content = signed ? Tr("غيّر الحساب", "Change account") : Tr("سجّل", "Sign in");
            }
        }
        Show(); d.Activated += (_, _) => Show();
        var done = SettingsView.Btn(Tr("تم", "Done"), main: true); done.Width = 110; done.Click += (_, _) => d.Close(); sp.Children.Add(done);
        await d.ShowDialog(owner);
    }

    static Window Dialog(string title, double width = 520)
    {
        var d = new Window { Title = title, Width = width, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, FontSize = 16, Background = SettingsView.ShPanel };
        SettingsView.Look(owner, d); return d;
    }

    static async Task Remove(string id)
    {
        var (own, cur, players) = Players.Load(); var pl = players.FirstOrDefault(x => x.id == id); if (pl == null) return;
        var saves = System.IO.Path.Combine(Paths.Root, "Players", id);
        if (SettingsView.Of(owner) is not { } sw || !await sw.Msg(Tr($"تشيل {pl.name} من اللاعبين؟" + (Directory.Exists(saves) ? $"\n\nملفات حفظه ما تنحذف: تبقى في {saves} لو احتجتها." : ""), $"Remove {pl.name} from the players?" + (Directory.Exists(saves) ? $"\n\nTheir saves are not deleted: they stay in {saves} in case you need them." : "")), Tr("اللاعبين", "Players"), yesNo: true)) return;
        players.Remove(pl); Players.Save(own, cur == id ? "main" : cur, players); Refresh();
    }

    // add (id null) or change a player
    static async Task Edit(string? id)
    {
        var (_, _, players0) = Players.Load(); var pl = id == null ? null : players0.FirstOrDefault(x => x.id == id);
        string pid = pl?.id ?? Players.NewId(players0), color = pl?.color ?? Colors[players0.Count % Colors.Length], code = pl?.code ?? "";
        bool isMain = pid == "main";
        var d = Dialog(pl != null ? Tr($"تعديل {pl.name}", $"Edit {pl.name}") : Tr("لاعب جديد", "New player"));
        var sp = new StackPanel { Margin = new Thickness(22, 18) }; d.Content = sp;
        SettingsView.Text(sp, Tr("الاسم", "Name"), 13, SettingsView.Gray);
        var nm = new TextBox { Text = pl?.name ?? "", FontSize = 16, Margin = new Thickness(0, 0, 0, 12) }; sp.Children.Add(nm);
        SettingsView.Text(sp, Tr("اللون", "Color"), 13, SettingsView.Gray);
        var cr = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 12) }; sp.Children.Add(cr);
        var dots = new List<Border>();
        foreach (var c in Colors)
        {
            var b = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = Ui.B(c), BorderBrush = Brushes.White, BorderThickness = new Thickness(c == color ? 3 : 0), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand), Focusable = true };
            // (an Action in Tag: the controller's ✕ / A picks it too, PadNav; only the mouse could before)
            var cc = c; Action pick = () => { color = cc; foreach (var x in dots) x.BorderThickness = new Thickness(x == b ? 3 : 0); }; b.Tag = pick;
            b.PointerPressed += (_, _) => pick();
            dots.Add(b); cr.Children.Add(b);
        }
        RadioButton? rOn = null; TextBox? hb = null; var rk = new Dictionary<string, RadioButton>(); ComboBox? cbSchool = null, cbWeekend = null, cbFrom = null, cbTo = null;
        if (!isMain)
        {
            SettingsView.Text(sp, Tr("يلعب من", "Plays from"), 13, SettingsView.Gray);
            var rHere = new RadioButton { GroupName = "plwhere", Content = Tr("هذا الجهاز (له ملفات حفظه هنا)", "This PC (their saves are here)"), IsChecked = pl?.where != "online" }; sp.Children.Add(rHere);
            rOn = new RadioButton { GroupName = "plwhere", Content = Tr("جهاز ثاني، نلعب أونلاين", "Another PC, we play online"), IsChecked = pl?.where == "online" }; sp.Children.Add(rOn);
            var hostRow = new StackPanel { Margin = new Thickness(26, 0, 0, 10), IsVisible = pl?.where == "online" }; sp.Children.Add(hostRow);
            SettingsView.Text(hostRow, Tr("اسم جهازه أو عنوانه في البيت (مثلاً KIDS-PC أو 192.168.1.20)", "Their PC name or address at home (e.g. KIDS-PC or 192.168.1.20)"), 12, SettingsView.Gray);
            hb = new TextBox { Text = pl?.host ?? "", FlowDirection = FlowDirection.LeftToRight }; hostRow.Children.Add(hb);
            // the account: a player, a child (play time), or an admin (opens Settings, adds a child's time)
            var kindBox = new StackPanel { IsVisible = pl?.where != "online" }; sp.Children.Add(kindBox);
            SettingsView.Text(kindBox, Tr("الحساب", "Account"), 13, SettingsView.Gray);
            var kind = pl != null ? Players.Kind(pl) : "player";
            foreach (var (k, label) in new[] { ("player", Tr("لاعب", "Player")), ("child", Tr("طفل: وقت لعب محدد", "Child: limited play time")), ("admin", Tr("مسؤول: يفتح الإعدادات ويزيد وقت الأطفال", "Admin: opens Settings and adds children's time")) })
            { var r = new RadioButton { GroupName = "plkind", Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap }, IsChecked = kind == k }; kindBox.Children.Add(r); rk[k] = r; }
            var lim = pl?.limit ?? new Limit();
            var limBox = new StackPanel { Margin = new Thickness(26, 4, 0, 10), IsVisible = kind == "child", Spacing = 6 }; kindBox.Children.Add(limBox);
            ComboBox Combo(string label, (string val, string text)[] items, string value)
            {
                // the label at the start, the box fills the rest (the window can be narrow)
                var row = new DockPanel(); limBox.Children.Add(row);
                var lt = new TextBlock { Text = label, Width = 120, Foreground = SettingsView.White, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap }; DockPanel.SetDock(lt, Dock.Left); row.Children.Add(lt);
                var cb = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = items.Select(i => i.text).ToArray(), Tag = items.Select(i => i.val).ToArray() }; row.Children.Add(cb);
                cb.SelectedIndex = Math.Max(0, Array.FindIndex(items, i => i.val == value)); return cb;
            }
            var mins = new[] { ("0", Tr("بدون حد", "No limit")) }.Concat(new[] { 30, 45, 60, 90, 120, 150, 180, 240, 300 }.Select(m => (m.ToString(), Players.Minutes(m, En)))).ToArray();
            cbSchool = Combo(Tr("يوم دراسة", "A school day"), mins, lim.school.ToString());
            cbWeekend = Combo(Tr("الويكند", "The weekend"), mins, lim.weekend.ToString());
            cbFrom = Combo(Tr("يلعب من الساعة", "Plays from"), new[] { ("", Tr("أي وقت", "Any time")) }.Concat(Enumerable.Range(6, 15).Select(h => ($"{h:D2}:00", $"{h:D2}:00"))).ToArray(), lim.from);
            cbTo = Combo(Tr("إلى الساعة", "Until"), Enumerable.Range(8, 16).Select(h => ($"{h:D2}:00", $"{h:D2}:00")).Concat(new[] { ("23:59", Tr("منتصف الليل", "Midnight")) }).ToArray(), lim.to);
            var cf = cbFrom; var ct = cbTo; cf.SelectionChanged += (_, _) => ct.IsEnabled = cf.SelectedIndex > 0; ct.IsEnabled = cf.SelectedIndex > 0;
            SettingsView.Text(limBox, Tr("الوقت ينحسب داخل الألعاب بس. قبل ما يخلص بـ10 دقايق يطلع له تنبيه، وبعدها تنحفظ اللعبة وتنقفل (وفي السويتش وPS3 ووي يو ياخذ 3 دقايق يحفظ فيها بنفسه). المسؤول يقدر يزيده 30 دقيقة برمزه.", "Only time in games counts. 10 minutes before the end a notice shows, then the game keeps the spot and closes (on Switch, PS3 and Wii U they get 3 minutes to save first). An admin can add 30 minutes with their code."), 12, SettingsView.Gray, false, "0,2,0,0");
            var lb = limBox; rk["child"].IsCheckedChanged += (_, _) => lb.IsVisible = rk["child"].IsChecked == true;
            var r1 = rOn; var kb = kindBox; rOn.IsCheckedChanged += (_, _) => { hostRow.IsVisible = r1.IsChecked == true; kb.IsVisible = r1.IsChecked != true; };
        }
        SettingsView.Text(sp, Tr("الرمز: 4 أرقام من 1 إلى 8، وكل رقم زر على الذراع (1 ✕  2 ○  3 ▢  4 △  5 ↑  6 ↓  7 ←  8 →). لازم لو فيه حساب طفل، وإلا اختياري.", "Code: 4 numbers from 1 to 8, each a button on the controller (1 ✕  2 ○  3 ▢  4 △  5 ↑  6 ↓  7 ←  8 →). Needed when there is a child's account, otherwise optional."), 13, SettingsView.Gray, false, "0,4,0,4");
        var codeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 14) }; sp.Children.Add(codeRow);
        var codeTxt = new TextBlock { FontSize = 14, Foreground = SettingsView.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) }; codeRow.Children.Add(codeTxt);
        var setCode = SettingsView.Btn("", pad: "12,4"); codeRow.Children.Add(setCode);
        var clrCode = SettingsView.Btn(Tr("امسح الرمز", "Clear the code"), pad: "12,4"); codeRow.Children.Add(clrCode);
        void ShowCode() { codeTxt.Text = code != "" ? Tr("فيه رمز ●●●●", "Has a code ●●●●") : Tr("ما فيه رمز", "No code"); setCode.Content = code != "" ? Tr("غيّر الرمز", "Change the code") : Tr("سوّ رمز", "Make a code"); clrCode.IsVisible = code != ""; }
        ShowCode();
        setCode.Click += async (_, _) => { var h = await Code(d, pid); if (h != null) { code = h; ShowCode(); } };
        clrCode.Click += (_, _) => { code = ""; ShowCode(); };
        var err = new TextBlock { Foreground = SettingsView.Amber, FontSize = 14, Margin = new Thickness(0, 0, 0, 8) }; sp.Children.Add(err);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 }; sp.Children.Add(row);
        var ok = SettingsView.Btn(pl != null ? Tr("حفظ", "Save") : Tr("أضف", "Add"), main: true); ok.Width = 110; row.Children.Add(ok);
        var cn = SettingsView.Btn(Tr("إلغاء", "Cancel")); cn.Width = 110; row.Children.Add(cn); cn.Click += (_, _) => d.Close();
        ok.Click += (_, _) =>
        {
            var n = nm.Text?.Trim() ?? ""; if (n == "") { err.Text = Tr("اكتب اسم اللاعب أول.", "Write the player's name first."); PadNav.Write(d, nm); return; }
            var (own, cur, players) = Players.Load();
            if (players.Any(x => x.id != pid && x.name.Trim() == n)) { err.Text = Tr("فيه لاعب بنفس الاسم.", "There is a player with this name."); return; }
            var where = !isMain && rOn?.IsChecked == true ? "online" : "here"; var host = where == "online" ? hb?.Text?.Trim() ?? "" : "";
            if (where == "online" && host == "") { err.Text = Tr("اكتب اسم جهازه أو عنوانه.", "Write their PC name or address."); PadNav.Write(d, hb!); return; }
            string Val(ComboBox cb) => ((string[])cb.Tag!)[Math.Max(0, cb.SelectedIndex)];
            var kd = isMain ? "admin" : where == "online" ? "player" : rk.FirstOrDefault(r => r.Value.IsChecked == true).Key ?? "player";
            Limit? limit = null;
            if (kd == "child")
            {
                limit = new Limit { school = int.Parse(Val(cbSchool!)), weekend = int.Parse(Val(cbWeekend!)), from = Val(cbFrom!), to = Val(cbFrom!) != "" ? Val(cbTo!) : "" };
                if (limit.from != "" && string.CompareOrdinal(limit.to, limit.from) <= 0) { err.Text = Tr("ساعة النهاية لازم تكون بعد ساعة البداية.", "The end hour has to be after the start hour."); return; }
            }
            var me = players.FirstOrDefault(x => x.id == pid); bool isNew = me == null; me ??= new Player { id = pid };
            me.name = n; me.color = color; me.code = code; me.where = where; me.host = host; me.kind = kd; me.limit = limit;
            if (isNew) players.Add(me);
            // with a child on this PC every grown-up's account needs a code, or the child could pick it on "Who are you?"
            if (Players.HasChild(players))
            {
                var open = players.Where(x => x.where != "online" && Players.Kind(x) != "child" && x.code == "").Select(x => x.name).ToList();
                if (open.Count > 0) { err.Text = Tr($"فيه حساب طفل، فلازم يكون رمز لـ: {string.Join("، ", open)}. بدونه الطفل يقدر يختار حسابهم.", $"There is a child's account, so these need a code: {string.Join(", ", open)}. Without one the child could pick their account."); return; }
            }
            Players.Save(own, cur, players); d.Close(); Refresh();
        };
        await d.ShowDialog(owner);
    }

    // the play time report (like Windows Show-PlayStats): one player's week (each day's time, a child's daily limit, the week's games), back to 8 weeks ago
    static async Task Stats(string? first = null)
    {
        var d = Dialog(Tr("تقرير وقت اللعب", "Play time report"), 660);
        var sp = new StackPanel { Margin = new Thickness(22, 18), Width = 616 }; d.Content = sp; d.SizeToContent = SizeToContent.WidthAndHeight;   // (the window takes its content's width, like Move saves)
        var (_, _, players0) = Players.Load(); var local = players0.Where(x => x.where != "online").ToList();
        string id = first ?? local[0].id; var thisWeek = Players.WeekStart(DateTime.Now); var w0 = thisWeek;
        var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) }; sp.Children.Add(chips);
        var nav = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; sp.Children.Add(nav);
        var prev = SettingsView.Btn(Tr("→  الأسبوع اللي قبل", "←  Week before"), pad: "10,4"); DockPanel.SetDock(prev, Dock.Left); nav.Children.Add(prev);
        var next = SettingsView.Btn(Tr("اللي بعده  ←", "Week after  →"), pad: "10,4"); DockPanel.SetDock(next, Dock.Right); nav.Children.Add(next);
        var wk = new TextBlock { FontSize = 17, FontWeight = FontWeight.SemiBold, Foreground = SettingsView.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; nav.Children.Add(wk);
        var body = new StackPanel(); sp.Children.Add(body);
        Border Box(Control c, string pad = "14,8", double bottom = 10) => new Border { Background = SettingsView.Box, CornerRadius = new CornerRadius(8), Padding = Thickness.Parse(pad), Margin = new Thickness(0, 0, 0, bottom), Child = c };
        void Draw()
        {
            var (_, _, players) = Players.Load(); var j = Players.PlayTime(); var pl = players.First(x => x.id == id); var today = DateTime.Today;
            chips.Children.Clear();
            foreach (var q in players.Where(x => x.where != "online"))
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 }; row.Children.Add(Badge(q, 24)); row.Children.Add(new TextBlock { Text = q.name, VerticalAlignment = VerticalAlignment.Center, Foreground = SettingsView.White });
                var b = SettingsView.Btn("", pad: "10,4"); b.Content = row; b.Margin = new Thickness(0, 0, 8, 6); var qid = q.id;
                if (qid == id) { b.BorderBrush = Ui.B(q.color); b.BorderThickness = new Thickness(2); }
                b.Click += (_, _) => { id = qid; Draw(); }; chips.Children.Add(b);
            }
            var w1 = w0.AddDays(6);
            wk.Text = w0 == thisWeek ? Tr("هالأسبوع", "This week") : w0 == thisWeek.AddDays(-7) ? Tr("الأسبوع اللي فات", "Last week")
                : Tr($"من {Players.ShortDate(w0, false)} إلى {Players.ShortDate(w1, false)}", $"{Players.ShortDate(w0, true)} to {Players.ShortDate(w1, true)}");
            next.IsEnabled = w0 < thisWeek; prev.IsEnabled = w0 > thisWeek.AddDays(-56);
            body.Children.Clear();
            var mins = Enumerable.Range(0, 7).Select(i => (int)Math.Ceiling(Players.DaySeconds(j, pl.id, w0.AddDays(i)) / 60.0)).ToArray();
            var lims = Enumerable.Range(0, 7).Select(i => Players.DayLimit(pl, w0.AddDays(i))).ToArray();
            int tot = mins.Sum(), before = (int)Math.Ceiling(Enumerable.Range(0, 7).Sum(i => Players.DaySeconds(j, pl.id, w0.AddDays(i - 7))) / 60.0);
            int sofar = Enumerable.Range(0, 7).Count(i => w0.AddDays(i) <= today), avg = sofar > 0 ? (int)Math.Round(tot / (double)sofar) : 0;
            // the totals
            var sg = new UniformGrid { Columns = 3 };
            foreach (var (label, val) in new[] { (Tr("المجموع", "Total"), Players.Minutes(tot, En)), (Tr("المعدل باليوم", "Daily average"), Players.Minutes(avg, En)), (Tr("الأسبوع اللي قبله", "The week before"), Players.Minutes(before, En)) })
            {
                var c = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                c.Children.Add(new TextBlock { Text = label, FontSize = 14, Foreground = SettingsView.Gray, HorizontalAlignment = HorizontalAlignment.Center });
                c.Children.Add(new TextBlock { Text = val, FontSize = 18, FontWeight = FontWeight.SemiBold, Foreground = SettingsView.White, HorizontalAlignment = HorizontalAlignment.Center });
                sg.Children.Add(c);
            }
            body.Children.Add(Box(sg));
            // the days: a bar for each, the child's limit as a line
            var cg = new UniformGrid { Columns = 7 }; double top = Math.Max(30, mins.Concat(lims).Max()), H = 150; var color = Ui.B(pl.color);
            for (int i = 0; i < 7; i++)
            {
                var day = w0.AddDays(i); int m = mins[i], lim = lims[i]; bool over = lim > 0 && m > lim;
                var col = new StackPanel();
                var hm = $"{m / 60}:{m % 60:D2}";   // short, so 7 fit: 50 د, 2:50 س
                col.Children.Add(new TextBlock { Text = m == 0 ? "" : m < 60 ? Tr($"{m} د", $"{m} min") : Tr($"{hm} س", $"{hm} h"), FontSize = 13, Foreground = over ? SettingsView.Amber : SettingsView.White, HorizontalAlignment = HorizontalAlignment.Center, Height = 22, FlowDirection = FlowDirection.LeftToRight });
                var cell = new Grid { Height = H }; col.Children.Add(cell);
                cell.Children.Add(new Border { Width = 34, CornerRadius = new CornerRadius(5, 5, 0, 0), VerticalAlignment = VerticalAlignment.Bottom, Height = Math.Max(m > 0 ? 3 : 0, H * m / top), Background = over ? SettingsView.Amber : color });
                if (lim > 0) cell.Children.Add(new Border { Height = 2, Width = 54, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, (int)(H * lim / top)), Background = SettingsView.Amber, Opacity = 0.8 });
                cell.Children.Add(new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Background = SettingsView.Gray, Opacity = 0.4 });
                col.Children.Add(new TextBlock { Text = Players.DayName(day, En), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0), Foreground = day == today ? SettingsView.Amber : SettingsView.White, FontWeight = day == today ? FontWeight.SemiBold : FontWeight.Normal });
                col.Children.Add(new TextBlock { Text = Players.ShortDate(day, En), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Foreground = SettingsView.Gray });
                cg.Children.Add(col);
            }
            body.Children.Add(Box(cg, "10,10,10,6"));
            if (lims.Max() > 0) SettingsView.Text(body, Tr("الخط البرتقالي: وقته المسموح لذاك اليوم.", "The orange line: the time allowed that day."), 12, SettingsView.Gray, false, "4,-4,0,8");
            // the week's games, the most time first
            var gl = new StackPanel();
            SettingsView.Text(gl, Tr("ألعاب الأسبوع", "The week's games"), 16, SettingsView.White, true, "0,0,0,6");
            var games = new Dictionary<string, int>();
            for (int i = 0; i < 7; i++) if (j["gdays"]?[pl.id]?[w0.AddDays(i).ToString("yyyy-MM-dd")] is System.Text.Json.Nodes.JsonObject gd) foreach (var g in gd) games[g.Key] = games.GetValueOrDefault(g.Key) + ((int?)g.Value ?? 0);
            if (games.Count > 0)
                foreach (var g in games.OrderByDescending(x => x.Value).Take(8))
                {
                    var (nm, sy) = Players.GameTitle(g.Key);
                    var gr = new DockPanel { Margin = new Thickness(0, 0, 0, 4) }; gl.Children.Add(gr);
                    var tt = new TextBlock { Text = Players.Minutes((int)Math.Ceiling(g.Value / 60.0), En), FontSize = 14, Foreground = SettingsView.Amber, Width = 130 }; DockPanel.SetDock(tt, Dock.Left); gr.Children.Add(tt);
                    // the game's name in a box of its own (an English name inside an Arabic line comes out jumbled), its system after it in gray
                    var nb = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; gr.Children.Add(nb);
                    FlowDirection Dir(string s) => System.Text.RegularExpressions.Regex.IsMatch(s, "[؀-ۿ]") ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                    nb.Children.Add(new TextBlock { Text = nm, FontSize = 14, Foreground = SettingsView.White, FlowDirection = Dir(nm) });
                    if (sy != "") nb.Children.Add(new TextBlock { Text = sy, FontSize = 13, Foreground = SettingsView.Gray, Margin = new Thickness(0, 1, 0, 0), FlowDirection = Dir(sy) });
                }
            else SettingsView.Text(gl, tot > 0 ? Tr("ألعاب كل أسبوع تنحفظ من هالإصدار وطالع.", "Each week's games are kept from this version on.") : Tr("ما لعب هالأسبوع.", "Did not play this week."), 13, SettingsView.Gray);
            body.Children.Add(Box(gl, "14,8", 0));
        }
        prev.Click += (_, _) => { w0 = w0.AddDays(-7); Draw(); };
        next.Click += (_, _) => { w0 = w0.AddDays(7); Draw(); };
        Draw();
        var cn = SettingsView.Btn(Tr("تم", "Done")); cn.Width = 110; cn.HorizontalAlignment = HorizontalAlignment.Center; cn.Margin = new Thickness(0, 10, 0, 0); sp.Children.Add(cn); cn.Click += (_, _) => d.Close();
        await d.ShowDialog(owner);
    }

    // ---------- the code pad: 4 numbers from 1 to 8 (typed or clicked), each a controller button (like Windows installer/CodePad.ps1);
    // the code is kept as Players.CodeHash of the button names, as before (codes made with the buttons stay the same)
    static readonly string[] CodeButtons = { "cross", "circle", "square", "triangle", "up", "down", "left", "right" };
    // the connected controller's button pictures (Kenney Input Prompts, CC0, inside the program): ps5 / xbox (ps4 shows as ps5); null = no controller: numbers only
    static string? PadSet()
    {
        var t = Environment.GetEnvironmentVariable("OASIS_CODEPAD_SET"); if (t != null) return t == "" ? null : t;   // (tests)
        try { bool was = Pads.Ok; if (!was && Pads.Init() != null) return null; var p = Pads.LeaderPad(); var s = p == null ? null : Pads.PromptSet(p); if (!was) Pads.Shutdown(); return s == "ps4" ? "ps5" : s; }
        catch { return null; }
    }
    /// fills w with the pad. check: null = make a code (twice the same), else says whether the presses are right. done(presses or null)
    static void CodePad(Window w, string title, string why, Func<string[], bool>? check, Action<string[]?> done)
    {
        var sp = new StackPanel { Margin = new Thickness(22, 18) }; w.Content = sp; bool closed = false;
        SettingsView.Text(sp, title, 18, SettingsView.White, true, "0,0,0,4");
        if (why != "") SettingsView.Text(sp, why, 13, SettingsView.Gray, false, "0,0,0,4");
        var set = PadSet();
        var first = set != null ? Tr("اكتب 4 أرقام (من 1 إلى 8) بالكيبورد أو اضغطها. نفس الرمز على الذراع: كل رقم زر، وتحته صورته.", "Type 4 numbers (1 to 8) on the keyboard or click them. The same code on the controller: every number is a button, its picture under it.") : Tr("اكتب 4 أرقام (من 1 إلى 8) بالكيبورد أو اضغطها.", "Type 4 numbers (1 to 8) on the keyboard or click them.");
        var hint =SettingsView.Text(sp, first, 13, SettingsView.Gray, false, "0,0,0,8");
        var dotsT = new TextBlock { FontSize = 30, HorizontalAlignment = HorizontalAlignment.Center, Foreground = SettingsView.White, Margin = new Thickness(0, 4, 0, 10), FlowDirection = FlowDirection.LeftToRight }; sp.Children.Add(dotsT);
        var grid = new UniformGrid { Columns = 4, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center }; sp.Children.Add(grid);
        var msg = new TextBlock { FontSize = 14, Foreground = SettingsView.Amber, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 6) }; sp.Children.Add(msg);
        var got = new List<string>(); string[]? firstCode = null;
        void Draw() => dotsT.Text = string.Join("  ", Enumerable.Range(0, 4).Select(i => i < got.Count ? "●" : "○"));
        void Finish(string[]? r) { if (closed) return; closed = true; done(r); w.Close(); }
        void Press(int n)
        {
            if (n < 1 || n > 8) return;
            msg.Text = ""; got.Add(CodeButtons[n - 1]); Draw(); if (got.Count < 4) return;
            var p = got.ToArray(); got.Clear();
            if (check != null) { if (check(p)) Finish(p); else { msg.Text = Tr("الرمز غلط. جرّب مرة ثانية.", "Wrong code. Try again."); Draw(); } return; }
            if (firstCode == null) { firstCode = p; hint.Text = Tr("مرة ثانية للتأكيد.", "Once more to make sure.") + LRM; Draw(); return; }
            if (p.SequenceEqual(firstCode)) { Finish(p); return; }
            firstCode = null; hint.Text = first + LRM; msg.Text = Tr("ما تطابقت. نبدأ من جديد.", "They didn't match. Starting again."); Draw();
        }
        for (int i = 1; i <= 8; i++)
        {
            var n = i;
            var c = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            c.Children.Add(new TextBlock { Text = n.ToString(), FontSize = 22, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
            if (set != null) try { c.Children.Add(new Image { Width = 26, Height = 26, Margin = new Thickness(0, 3, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri($"avares://oasis-play/Assets/prompts/{set}/{CodeButtons[n - 1]}.png"))) }); } catch { }
            var b = new Button { Content = c, Width = 78, Height = set != null ? 74 : 56, Background = Ui.B("#262A33"), Foreground = Ui.B("#F3F7F7"), Margin = new Thickness(4), Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
            b.Click += (_, _) => Press(n); grid.Children.Add(b);
        }
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) }; sp.Children.Add(row);
        var bk = new Button { Content = Tr("امسح رقم", "Delete one"), Width = 120, Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Center }; row.Children.Add(bk);
        bk.Click += (_, _) => { if (got.Count > 0) { got.RemoveAt(got.Count - 1); Draw(); } };
        var cn = new Button { Content = Tr("إلغاء", "Cancel"), Width = 120, HorizontalContentAlignment = HorizontalAlignment.Center }; row.Children.Add(cn); cn.Click += (_, _) => Finish(null);
        w.KeyDown += (_, e) =>
        {
            var k = e.Key.ToString();
            var m = System.Text.RegularExpressions.Regex.Match(k, @"^(D|NumPad)([1-8])$");
            if (m.Success) { Press(int.Parse(m.Groups[2].Value)); e.Handled = true; }
            else if (e.Key == Avalonia.Input.Key.Back) { if (got.Count > 0) { got.RemoveAt(got.Count - 1); Draw(); } e.Handled = true; }
        };
        w.Closed += (_, _) => { if (!closed) { closed = true; done(null); } };
        w.Tag = new PadNav.CodeKeys(Press, () => { if (got.Count > 0) { got.RemoveAt(got.Count - 1); Draw(); } });   // (a controller: its buttons are the numbers, PadNav)
        Draw();
    }

    // the code, twice: its SHA-256 (Players.CodeHash), or null
    static async Task<string?> Code(Window parent, string id)
    {
        var d = Dialog(Tr("الرمز", "The code"), 460); string? result = null;
        CodePad(d, Tr("الرمز", "The code"), "", null, p => { if (p != null) result = Players.CodeHash(id, p); });
        await d.ShowDialog(parent);
        return result;
    }

    /// any admin's code before the Settings window opens (App.cs): ok() when it is right, cancel() for Cancel
    public static Window AskCode(List<Player> admins, Action ok, Action cancel)
    {
        var w = new Window { Title = Tr("إعدادات Oasis Play", "Oasis Play Settings"), Width = 460, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            FlowDirection = En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, FontSize = 16, Background = SettingsView.ShPanel };
        CodePad(w, Tr("رمز المسؤول", "Admin's code"), Tr("الإعدادات تنفتح برمز مسؤول.", "Settings open with an admin's code."), p => admins.Any(a => Players.CodeHash(a.id, p) == a.code), p => { if (p != null) ok(); else cancel(); });
        w.Opened += (_, _) => Shot.Activate(w);   // (opened on its own before Settings: in front with the keys, Windows too)
        return w;
    }

    // ---------- move saves between players: from, to, copy or move, saves and/or save states, and the games (SaveTransfer.cs)
    static async Task MoveSaves()
    {
        var (_, _, pl0) = Players.Load(); var here = pl0.Where(x => x.where != "online").ToList();
        var d = Dialog(Tr("انقل ملفات الحفظ", "Move saves"), 640);
        var sp = new StackPanel { Margin = new Thickness(22, 18), Width = 600 }; d.Content = sp; d.SizeToContent = SizeToContent.WidthAndHeight;   // (the window takes its content's width)
        SettingsView.Text(sp, Tr("تنقل ملفات حفظ لاعب وأماكنه المحفوظة إلى لاعب ثاني، لعبة لعبة.", "Move a player's saves and saved spots to another player, game by game."), 13, SettingsView.Gray);
        ComboBox Pick(string label)
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 4, 0, 6) }; sp.Children.Add(r);
            r.Children.Add(new TextBlock { Text = label, Width = 60, Foreground = SettingsView.White, VerticalAlignment = VerticalAlignment.Center });
            var c = new ComboBox { MinWidth = 180, ItemsSource = here.Select(x => x.name).ToArray() }; r.Children.Add(c); return c;
        }
        var cFrom = Pick(Tr("من", "From")); var cTo = Pick(Tr("إلى", "To"));
        var modeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22, Margin = new Thickness(0, 0, 0, 6) }; sp.Children.Add(modeRow);
        var rCopy = new RadioButton { GroupName = "svmode", IsChecked = true }; modeRow.Children.Add(rCopy);
        var rMove = new RadioButton { GroupName = "svmode" }; modeRow.Children.Add(rMove);
        var kindRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22, Margin = new Thickness(0, 0, 0, 8) }; sp.Children.Add(kindRow);
        var kSaves = new CheckBox { Content = Tr("ملفات الحفظ", "Saves"), IsChecked = true }; kindRow.Children.Add(kSaves);
        var kStates = new CheckBox { Content = Tr("الأماكن المحفوظة", "Saved spots"), IsChecked = true }; kindRow.Children.Add(kStates);
        var all = new CheckBox { Content = Tr("كل الألعاب", "Every game"), Foreground = SettingsView.Gray, Margin = new Thickness(0, 4) }; sp.Children.Add(all);
        var listP = new StackPanel(); sp.Children.Add(new ScrollViewer { MaxHeight = 330, Content = listP, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
        var note = SettingsView.Text(sp, "", 12, SettingsView.Gray, false, "0,8,0,8");
        var err = SettingsView.Text(sp, "", 13, SettingsView.Amber, false, "0,0,0,8");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 }; sp.Children.Add(row);
        var go = SettingsView.Btn("", main: true); go.MinWidth = 200; row.Children.Add(go);
        var cn = SettingsView.Btn(Tr("إغلاق", "Close")); cn.Width = 110; row.Children.Add(cn); cn.Click += (_, _) => d.Close();
        var boxes = new List<(CheckBox cb, SaveTransfer.Item it)>();
        // names in Arabic lines: a right-to-left mark after each, or an English name pulls the words around it out of order
        const string RLM = "‏";
        (string f, string t) Names() => (RLM + (cFrom.SelectedItem as string ?? "") + RLM, RLM + (cTo.SelectedItem as string ?? "") + RLM);
        void Label()
        {
            var (f, t) = Names();
            rCopy.Content = Tr($"نسخ: تبقى عند {f} بعد", $"Copy: {f} keeps them too"); rMove.Content = Tr($"نقل: تروح من {f}", $"Move: they leave {f}");
            int n = boxes.Count(b => b.cb.IsChecked == true);
            go.Content = rMove.IsChecked == true ? Tr($"انقل {n} إلى {t}", $"Move {n} to {t}") : Tr($"انسخ {n} إلى {t}", $"Copy {n} to {t}");
            go.IsEnabled = n > 0 && (kSaves.IsChecked == true || kStates.IsChecked == true);
        }
        void Fill()
        {
            listP.Children.Clear(); boxes.Clear(); err.Text = "";
            if (cFrom.SelectedIndex < 0 || cTo.SelectedIndex < 0) return;
            var fid = here[cFrom.SelectedIndex].id; var tid = here[cTo.SelectedIndex].id; var (f, t) = Names();
            if (fid == tid) { note.Text = Tr("اختار لاعبين مختلفين.", "Pick two different players."); Label(); return; }
            List<SaveTransfer.Item> items; try { items = SaveTransfer.Items(fid, tid); } catch (Exception x) { items = new(); err.Text = x.Message; }
            if (items.Count == 0) SettingsView.Text(listP, Tr($"ما لقيت ملفات حفظ عند {f}.", $"No saves found for {f}."), 14, SettingsView.Gray);
            foreach (var it in items)
            {
                var tx = new StackPanel();
                tx.Children.Add(new TextBlock { Text = it.name, FontSize = 14, Foreground = SettingsView.White, FlowDirection = System.Text.RegularExpressions.Regex.IsMatch(it.name, "[؀-ۿ]") ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });
                var what = new List<string>(); if (it.saves > 0) what.Add(Tr("ملف حفظ", "save")); if (it.states > 0) what.Add(Tr(Lang.Num(it.states, "مكان محفوظ", "مكانين محفوظين", "أماكن محفوظة", "مكان محفوظ", "saved spot", "saved spots"), Lang.Num(it.states, "مكان محفوظ", "مكانين محفوظين", "أماكن محفوظة", "مكان محفوظ", "saved spot", "saved spots")));
                var sub = string.Join(" + ", what); if (it.sys == "ps2-card") sub += Tr("، وفيها ملفات حفظ كل ألعاب PS2 مع بعض", ", it holds every PS2 game's saves together");
                // what it has, then the system (English) in a box of its own
                var sr = new StackPanel { Orientation = Orientation.Horizontal }; tx.Children.Add(sr);
                sr.Children.Add(new TextBlock { Text = sub, FontSize = 13, Foreground = SettingsView.Gray });
                sr.Children.Add(new TextBlock { Text = "  ·  ", FontSize = 13, Foreground = SettingsView.Gray });
                sr.Children.Add(new TextBlock { Text = it.system, FontSize = 13, Foreground = SettingsView.Gray, FlowDirection = FlowDirection.LeftToRight });
                if (it.theirs) tx.Children.Add(new TextBlock { Text = Tr($"عند {t} ملف حفظ لهالعبة: بيتبدّل، وينحفظ نسخة احتياطية أول", $"{t} has a save for this game: it is replaced, after a backup"), FontSize = 13, Foreground = SettingsView.Amber });
                var cb = new CheckBox { Content = tx, Margin = new Thickness(0, 3) }; cb.IsCheckedChanged += (_, _) => Label(); listP.Children.Add(cb); boxes.Add((cb, it));
            }
            note.Text = Tr($"أي ملف حفظ بيتبدّل عند {t} ينحفظ نسخة احتياطية أول في مجلد Backups/Saves. والنقل يودّي ملفات حفظ {f} لسلة المحذوفات.", $"Anything of {t}'s that gets replaced is backed up first in Backups/Saves. Moving sends {f}'s files to the trash.");
            all.IsChecked = false; Label();
        }
        all.IsCheckedChanged += (_, _) => { foreach (var b in boxes) b.cb.IsChecked = all.IsChecked; Label(); };
        cFrom.SelectionChanged += (_, _) => Fill(); cTo.SelectionChanged += (_, _) => Fill();
        rCopy.IsCheckedChanged += (_, _) => Label(); kSaves.IsCheckedChanged += (_, _) => Label(); kStates.IsCheckedChanged += (_, _) => Label();
        go.Click += async (_, _) =>
        {
            var (f, t) = Names();
            if (SaveTransfer.EmulatorRunning()) { err.Text = Tr("فيه لعبة شغّالة. اقفلها أول.", "A game is running. Close it first."); return; }
            var sel = boxes.Where(b => b.cb.IsChecked == true).Select(b => b.it).ToList();
            if (rMove.IsChecked == true && SettingsView.Of(owner) is { } sw && !await sw.Msg(Tr($"تنقل {sel.Count} من {f} إلى {t}؟ ملفات {f} تروح لسلة المحذوفات.", $"Move {sel.Count} from {f} to {t}? {f}'s files go to the trash."), Tr("انقل ملفات الحفظ", "Move saves"), yesNo: true)) return;
            try
            {
                var (done, backup) = SaveTransfer.Run(here[cFrom.SelectedIndex].id, here[cTo.SelectedIndex].id, sel, rMove.IsChecked == true, kSaves.IsChecked == true, kStates.IsChecked == true);
                var m = (rMove.IsChecked == true ? Tr($"انتقلت {done} إلى {t}.", $"Moved {done} to {t}.") : Tr($"انتسخت {done} إلى {t}.", $"Copied {done} to {t}.")) + (backup != null ? Tr($"\n\nملفات حفظ {t} القديمة محفوظة في:\n{backup}", $"\n\n{t}'s old saves are kept in:\n{backup}") : "");
                if (SettingsView.Of(owner) is { } sw2) await sw2.Msg(m, Tr("انقل ملفات الحفظ", "Move saves"));
            }
            catch (Exception x) { err.Text = x.Message; return; }
            Fill();
        };
        cFrom.SelectedIndex = 0; cTo.SelectedIndex = here.Count > 1 ? 1 : 0;
        Fill();
        if (autoRun) Avalonia.Threading.DispatcherTimer.RunOnce(() => { all.IsChecked = true; go.Command?.Execute(null); go.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); }, TimeSpan.FromSeconds(2));
        await d.ShowDialog(owner);
    }
}