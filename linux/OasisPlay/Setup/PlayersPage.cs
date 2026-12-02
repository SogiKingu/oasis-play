// Settings > Players, the same as Windows (installer/Players.ps1): who plays on this PC (each with their own saves when it is on) and the people on
// another PC to play with online. Kept at once in Tools/players.json (Players.cs). The code is set here with the mouse (the controller's buttons:
// ✕ ○ ▢ △ and the arrows); "Who are you?" when Oasis Play opens asks it on the controller.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public static class PlayersPage
{
    static readonly string[] Colors = { "#378ADD", "#D4537E", "#639922", "#EF9F27", "#7F77DD", "#1D9E75" };
    const string LRM = "‎";
    static StackPanel list = null!; static Window owner = null!;

    public static StackPanel Build(Window w, Dictionary<Control, string> titles)
    {
        owner = w;
        var p = new StackPanel { Margin = new Thickness(28, 20, 28, 20) }; titles[p] = Tr("اللاعبين", "Players");
        SetupWindow.Text(p, Tr("اللاعبين", "Players"), 26, SetupWindow.White, true, "0,0,0,4");
        SetupWindow.Text(p, Tr("اللي يلعبون على هالجهاز، واللي تلعب معهم أونلاين من جهاز ثاني. التغييرات تنحفظ على طول.", "Who plays on this PC, and the people you play with online from another PC. Changes are kept at once."), 15, SetupWindow.Gray, false, "0,0,0,14");
        var (own0, _, _) = Players.Load();
        var ob = new StackPanel();
        var own = new CheckBox { Content = Tr("كل لاعب له سيفاته", "Every player has their own saves"), FontSize = 16, IsChecked = own0 }; ob.Children.Add(own);
        SetupWindow.Text(ob, Tr("أول ما تفتح Oasis Play يسألك \"مين أنت؟\" (بيد التحكم)، وكل لاعب يلعب على سيفاته وحفظ حالته. اللاعب الأول يكمّل على السيفات اللي عندك الحين. طافي: الكل يلعب على نفس السيفات مثل ما كان.", "When Oasis Play opens it asks \"Who are you?\" (with the controller), and every player plays on their own saves and save states. The first player keeps the saves you have now. Off: everyone plays on the same saves, as before."), 13, SetupWindow.Gray, false, "26,4,0,2");
        SetupWindow.Text(ob, Tr("في سويتش وPS3 ووي يو كل لاعب يصير له مستخدم باسمه داخل المحاكي. بطاقة ذاكرة الدريمكاست وDolphin، وPPSSPP وmelonDS وFlycast لما تختارها للعبة، تبقى مشتركة.", "On Switch, PS3 and Wii U every player becomes a user with their name inside the emulator. The Dreamcast memory card and Dolphin, and PPSSPP, melonDS and Flycast when picked for a game, stay shared."), 12, SetupWindow.Gray, false, "26,0,0,2");
        own.IsCheckedChanged += (_, _) => { var (_, c, l) = Players.Load(); Players.Save(own.IsChecked == true, c, l); };
        p.Children.Add(new Border { Background = SetupWindow.Box, CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10), Margin = new Thickness(0, 0, 0, 14), Child = ob });
        list = new StackPanel(); p.Children.Add(list);
        var add = SetupWindow.Btn(Tr("+  أضف لاعب", "+  Add a player")); add.Margin = new Thickness(0, 8, 0, 0); add.HorizontalAlignment = HorizontalAlignment.Left; p.Children.Add(add);
        add.Click += async (_, _) => await Edit(null);
        // play time of every player (today, this week, their games)
        var stats = SetupWindow.Btn(Tr("ساعات اللعب", "Play time")); stats.Margin = new Thickness(0, 8, 0, 0); stats.HorizontalAlignment = HorizontalAlignment.Left; p.Children.Add(stats);
        stats.Click += async (_, _) => await Stats();
        // Settings' password (this window), and the weekend days for children's time
        var sp2 = new StackPanel();
        SetupWindow.Text(sp2, Tr("كلمة سر الإعدادات", "Settings' password"), 16, SetupWindow.White, true, "0,0,0,2");
        SetupWindow.Text(sp2, Tr("تنسأل كل ما تنفتح هالنافذة (الإعدادات). اختيارية، بس لو فيه حساب طفل ننصح فيها، عشان ما يغيّر وقته بنفسه.", "Asked every time this window (Settings) opens. Optional, but with a child's account we recommend it, so they can't change their own time."), 13, SetupWindow.Gray, false, "0,0,0,8");
        var passRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 }; sp2.Children.Add(passRow);
        passTxt = new TextBlock { FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 420 }; passRow.Children.Add(passTxt);
        passSet = SetupWindow.Btn("", pad: "12,4"); passRow.Children.Add(passSet);
        passClr = SetupWindow.Btn(Tr("شيل كلمة السر", "Remove the password"), pad: "12,4"); passRow.Children.Add(passClr);
        passSet.Click += async (_, _) => { var v = await PassDialog(); if (v != null) { var (o, c, l) = Players.Load(); Players.Pass = v; Players.Save(o, c, l); Refresh(); } };
        passClr.Click += (_, _) => { var (o, c, l) = Players.Load(); Players.Pass = ""; Players.Save(o, c, l); Refresh(); };
        var weekRow = new DockPanel { Margin = new Thickness(0, 14, 0, 0) }; sp2.Children.Add(weekRow);
        var wt = new TextBlock { Text = Tr("الويكند (لوقت الأطفال)", "The weekend (for children's time)"), Foreground = SetupWindow.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) }; weekRow.Children.Add(wt);
        var wk = new ComboBox { MinWidth = 190, ItemsSource = new[] { Tr("الجمعة والسبت", "Friday and Saturday"), Tr("السبت والأحد", "Saturday and Sunday") }, SelectedIndex = Players.Weekend == "satsun" ? 1 : 0, HorizontalAlignment = HorizontalAlignment.Left }; weekRow.Children.Add(wk);
        wk.SelectionChanged += (_, _) => { var (o, c, l) = Players.Load(); Players.Weekend = wk.SelectedIndex == 1 ? "satsun" : "frisat"; Players.Save(o, c, l); Refresh(); };
        p.Children.Add(new Border { Background = SetupWindow.Box, CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10), Margin = new Thickness(0, 18, 0, 0), Child = sp2 });
        Refresh();
        return p;
    }
    static TextBlock? passTxt; static Button? passSet, passClr;
    /// to check the look (SetupWindow test hooks): a player's window (null id: the play time)
    public static void Test(string? id) { _ = id == null ? Stats() : Edit(id == "new" ? null : id); }

    static Control Badge(Player pl, double size = 40)
    {
        var g = new Grid { Width = size, Height = size };
        g.Children.Add(new Ellipse { Fill = Ui.B(pl.color) });
        g.Children.Add(new TextBlock { Text = pl.name.Length > 0 ? pl.name[..1] : "?", FontSize = size * 0.45, FontWeight = FontWeight.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        return g;
    }

    static void Refresh()
    {
        list.Children.Clear(); var (own, cur, players) = Players.Load();
        // Settings' password: set or not, and a warning when a child could open Settings
        if (passTxt != null)
        {
            bool kid = Players.HasChild(players);
            passTxt.Text = Players.Pass != "" ? Tr("فيه كلمة سر ●●●●", "Has a password ●●●●") : kid ? Tr("ما فيه كلمة سر: الطفل يقدر يفتح الإعدادات ويغيّر وقته", "No password: a child could open Settings and change their time") : Tr("ما فيه كلمة سر", "No password");
            passTxt.Foreground = Players.Pass == "" && kid ? SetupWindow.Amber : SetupWindow.White;
            passSet!.Content = Players.Pass != "" ? Tr("غيّر كلمة السر", "Change the password") : Tr("حط كلمة سر", "Set a password");
            passClr!.IsVisible = Players.Pass != "";
        }
        var now = DateTime.Now; var times = Players.PlayTime();
        foreach (var pl in players)
        {
            var dp = new DockPanel();
            var b = Badge(pl); b.Margin = new Thickness(0, 0, 12, 0); DockPanel.SetDock(b, Dock.Left); dp.Children.Add(b);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(btns, Dock.Right); dp.Children.Add(btns);
            var ed = SetupWindow.Btn(Tr("تعديل", "Edit"), pad: "12,4"); btns.Children.Add(ed); var id = pl.id; ed.Click += async (_, _) => await Edit(id);
            if (pl.id != "main") { var del = SetupWindow.Btn(Tr("شيل", "Remove"), pad: "12,4"); btns.Children.Add(del); del.Click += async (_, _) => await Remove(id); }
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(info);
            SetupWindow.Text(info, pl.name, 16, SetupWindow.White, true, "0,0,0,0");
            var sub = new List<string> { pl.where == "online" ? Tr($"أونلاين من جهاز ثاني: {pl.host}", $"Online from another PC: {pl.host}") : Tr("هذا الجهاز", "This PC") };
            if (pl.id == "main") sub.Add(Tr("السيفات اللي عندك الحين", "The saves you have now"));
            var kd = Players.Kind(pl);
            if (pl.where != "online") sub.Add(kd == "admin" ? Tr("مسؤول", "Admin") : kd == "child" ? Tr("طفل", "Child") : Tr("لاعب", "Player"));
            if (kd == "child" && pl.where != "online")
            {
                int used = (int)Math.Ceiling(Players.DaySeconds(times, pl.id, now) / 60.0), lim = Players.DayLimit(pl, now);
                sub.Add(lim > 0 ? Tr($"اليوم لعب {Players.Minutes(used, false)} من {Players.Minutes(lim, false)}", $"Today {Players.Minutes(used, true)} of {Players.Minutes(lim, true)}") : Tr($"اليوم لعب {Players.Minutes(used, false)}", $"Today {Players.Minutes(used, true)}"));
            }
            if (pl.code != "") sub.Add(Tr("له رمز", "Has a code"));
            if (own && pl.id == cur) sub.Add(Tr("يلعب الحين", "Playing now"));
            SetupWindow.Text(info, string.Join(" · ", sub), 13, SetupWindow.Gray, false, "0,2,0,0");
            list.Children.Add(new Border { Background = SetupWindow.Box, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8), Margin = new Thickness(0, 0, 0, 6), Child = dp });
        }
    }

    static Window Dialog(string title, double width = 520)
    {
        var d = new Window { Title = title, Width = width, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, FontSize = 16, Background = Ui.B("#14343E") };
        SetupWindow.Look(owner, d); return d;
    }

    static async Task Remove(string id)
    {
        var (own, cur, players) = Players.Load(); var pl = players.FirstOrDefault(x => x.id == id); if (pl == null) return;
        var saves = System.IO.Path.Combine(Paths.Root, "Players", id);
        if (owner is not SetupWindow sw || !await sw.Msg(Tr($"تشيل {pl.name} من اللاعبين؟" + (Directory.Exists(saves) ? $"\n\nسيفاته ما تنحذف: تبقى في {saves} لو احتجتها." : ""), $"Remove {pl.name} from the players?" + (Directory.Exists(saves) ? $"\n\nTheir saves are not deleted: they stay in {saves} in case you need them." : "")), Tr("اللاعبين", "Players"), yesNo: true)) return;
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
        SetupWindow.Text(sp, Tr("الاسم", "Name"), 13, SetupWindow.Gray);
        var nm = new TextBox { Text = pl?.name ?? "", FontSize = 16, Margin = new Thickness(0, 0, 0, 12) }; sp.Children.Add(nm);
        SetupWindow.Text(sp, Tr("اللون", "Color"), 13, SetupWindow.Gray);
        var cr = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 12) }; sp.Children.Add(cr);
        var dots = new List<Border>();
        foreach (var c in Colors)
        {
            var b = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = Ui.B(c), BorderBrush = Brushes.White, BorderThickness = new Thickness(c == color ? 3 : 0), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand), Tag = c };
            b.PointerPressed += (_, _) => { color = (string)b.Tag!; foreach (var x in dots) x.BorderThickness = new Thickness(x == b ? 3 : 0); };
            dots.Add(b); cr.Children.Add(b);
        }
        RadioButton? rOn = null; TextBox? hb = null; var rk = new Dictionary<string, RadioButton>(); ComboBox? cbSchool = null, cbWeekend = null, cbFrom = null, cbTo = null;
        if (!isMain)
        {
            SetupWindow.Text(sp, Tr("يلعب من", "Plays from"), 13, SetupWindow.Gray);
            var rHere = new RadioButton { GroupName = "plwhere", Content = Tr("هذا الجهاز (له سيفاته هنا)", "This PC (their saves are here)"), IsChecked = pl?.where != "online" }; sp.Children.Add(rHere);
            rOn = new RadioButton { GroupName = "plwhere", Content = Tr("جهاز ثاني، نلعب أونلاين", "Another PC, we play online"), IsChecked = pl?.where == "online" }; sp.Children.Add(rOn);
            var hostRow = new StackPanel { Margin = new Thickness(26, 0, 0, 10), IsVisible = pl?.where == "online" }; sp.Children.Add(hostRow);
            SetupWindow.Text(hostRow, Tr("اسم جهازه أو عنوانه في البيت (مثلاً KIDS-PC أو 192.168.1.20)", "Their PC name or address at home (e.g. KIDS-PC or 192.168.1.20)"), 12, SetupWindow.Gray);
            hb = new TextBox { Text = pl?.host ?? "", FlowDirection = FlowDirection.LeftToRight }; hostRow.Children.Add(hb);
            // the account: a player, a child (play time), or an admin (opens Settings, adds a child's time)
            var kindBox = new StackPanel { IsVisible = pl?.where != "online" }; sp.Children.Add(kindBox);
            SetupWindow.Text(kindBox, Tr("الحساب", "Account"), 13, SetupWindow.Gray);
            var kind = pl != null ? Players.Kind(pl) : "player";
            foreach (var (k, label) in new[] { ("player", Tr("لاعب", "Player")), ("child", Tr("طفل: وقت لعب محدد", "Child: limited play time")), ("admin", Tr("مسؤول: يفتح الإعدادات ويزيد وقت الأطفال", "Admin: opens Settings and adds children's time")) })
            { var r = new RadioButton { GroupName = "plkind", Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap }, IsChecked = kind == k }; kindBox.Children.Add(r); rk[k] = r; }
            var lim = pl?.limit ?? new Limit();
            var limBox = new StackPanel { Margin = new Thickness(26, 4, 0, 10), IsVisible = kind == "child", Spacing = 6 }; kindBox.Children.Add(limBox);
            ComboBox Combo(string label, (string val, string text)[] items, string value)
            {
                // the label at the start, the box fills the rest (the window can be narrow)
                var row = new DockPanel(); limBox.Children.Add(row);
                var lt = new TextBlock { Text = label, Width = 120, Foreground = SetupWindow.White, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap }; DockPanel.SetDock(lt, Dock.Left); row.Children.Add(lt);
                var cb = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = items.Select(i => i.text).ToArray(), Tag = items.Select(i => i.val).ToArray() }; row.Children.Add(cb);
                cb.SelectedIndex = Math.Max(0, Array.FindIndex(items, i => i.val == value)); return cb;
            }
            var mins = new[] { ("0", Tr("بدون حد", "No limit")) }.Concat(new[] { 30, 45, 60, 90, 120, 150, 180, 240, 300 }.Select(m => (m.ToString(), Players.Minutes(m, En)))).ToArray();
            cbSchool = Combo(Tr("يوم دراسة", "A school day"), mins, lim.school.ToString());
            cbWeekend = Combo(Tr("الويكند", "The weekend"), mins, lim.weekend.ToString());
            cbFrom = Combo(Tr("يلعب من الساعة", "Plays from"), new[] { ("", Tr("أي وقت", "Any time")) }.Concat(Enumerable.Range(6, 15).Select(h => ($"{h:D2}:00", $"{h:D2}:00"))).ToArray(), lim.from);
            cbTo = Combo(Tr("إلى الساعة", "Until"), Enumerable.Range(8, 16).Select(h => ($"{h:D2}:00", $"{h:D2}:00")).Concat(new[] { ("23:59", Tr("منتصف الليل", "Midnight")) }).ToArray(), lim.to);
            var cf = cbFrom; var ct = cbTo; cf.SelectionChanged += (_, _) => ct.IsEnabled = cf.SelectedIndex > 0; ct.IsEnabled = cf.SelectedIndex > 0;
            SetupWindow.Text(limBox, Tr("الوقت ينحسب داخل الألعاب بس. قبل ما يخلص بـ10 دقايق يطلع له تنبيه، وبعدها تنحفظ اللعبة وتتسكّر (وفي السويتش وPS3 ووي يو ياخذ 3 دقايق يحفظ فيها بنفسه). المسؤول يقدر يزيده 30 دقيقة برمزه.", "Only time in games counts. 10 minutes before the end a notice shows, then the game keeps the spot and closes (on Switch, PS3 and Wii U they get 3 minutes to save first). An admin can add 30 minutes with their code."), 12, SetupWindow.Gray, false, "0,2,0,0");
            var lb = limBox; rk["child"].IsCheckedChanged += (_, _) => lb.IsVisible = rk["child"].IsChecked == true;
            var r1 = rOn; var kb = kindBox; rOn.IsCheckedChanged += (_, _) => { hostRow.IsVisible = r1.IsChecked == true; kb.IsVisible = r1.IsChecked != true; };
        }
        SetupWindow.Text(sp, Tr("الرمز (اختياري)", "Code (optional)"), 13, SetupWindow.Gray, false, "0,4,0,4");
        var codeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 14) }; sp.Children.Add(codeRow);
        var codeTxt = new TextBlock { FontSize = 14, Foreground = SetupWindow.White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) }; codeRow.Children.Add(codeTxt);
        var setCode = SetupWindow.Btn("", pad: "12,4"); codeRow.Children.Add(setCode);
        var clrCode = SetupWindow.Btn(Tr("امسح الرمز", "Clear the code"), pad: "12,4"); codeRow.Children.Add(clrCode);
        void ShowCode() { codeTxt.Text = code != "" ? Tr("فيه رمز ●●●●", "Has a code ●●●●") : Tr("ما فيه رمز", "No code"); setCode.Content = code != "" ? Tr("غيّر الرمز", "Change the code") : Tr("سوّ رمز", "Make a code"); clrCode.IsVisible = code != ""; }
        ShowCode();
        setCode.Click += async (_, _) => { var h = await Code(d, pid); if (h != null) { code = h; ShowCode(); } };
        clrCode.Click += (_, _) => { code = ""; ShowCode(); };
        var err = new TextBlock { Foreground = SetupWindow.Amber, FontSize = 13, Margin = new Thickness(0, 0, 0, 8) }; sp.Children.Add(err);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 }; sp.Children.Add(row);
        var ok = SetupWindow.Btn(pl != null ? Tr("حفظ", "Save") : Tr("أضف", "Add"), main: true); ok.Width = 110; row.Children.Add(ok);
        var cn = SetupWindow.Btn(Tr("إلغاء", "Cancel")); cn.Width = 110; row.Children.Add(cn); cn.Click += (_, _) => d.Close();
        ok.Click += (_, _) =>
        {
            var n = nm.Text?.Trim() ?? ""; if (n == "") { err.Text = Tr("اكتب اسم اللاعب أول.", "Write the player's name first."); return; }
            var (own, cur, players) = Players.Load();
            if (players.Any(x => x.id != pid && x.name.Trim() == n)) { err.Text = Tr("فيه لاعب بنفس الاسم.", "There is a player with this name."); return; }
            var where = !isMain && rOn?.IsChecked == true ? "online" : "here"; var host = where == "online" ? hb?.Text?.Trim() ?? "" : "";
            if (where == "online" && host == "") { err.Text = Tr("اكتب اسم جهازه أو عنوانه.", "Write their PC name or address."); return; }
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

    // a new password for Settings, twice: the value to keep (Players.NewPass), or null
    static async Task<string?> PassDialog()
    {
        var d = Dialog(Tr("كلمة سر الإعدادات", "Settings' password"), 440);
        var sp = new StackPanel { Margin = new Thickness(22, 18) }; d.Content = sp; string? result = null;
        SetupWindow.Text(sp, Tr("كلمة السر", "Password"), 13, SetupWindow.Gray);
        var a = new TextBox { PasswordChar = '●', FontSize = 16, Margin = new Thickness(0, 0, 0, 10), FlowDirection = FlowDirection.LeftToRight }; sp.Children.Add(a);
        SetupWindow.Text(sp, Tr("مرة ثانية للتأكيد", "Once more to make sure"), 13, SetupWindow.Gray);
        var b = new TextBox { PasswordChar = '●', FontSize = 16, Margin = new Thickness(0, 0, 0, 10), FlowDirection = FlowDirection.LeftToRight }; sp.Children.Add(b);
        var err = new TextBlock { Foreground = SetupWindow.Amber, FontSize = 13, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap }; sp.Children.Add(err);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 }; sp.Children.Add(row);
        var ok = SetupWindow.Btn(Tr("حفظ", "Save"), main: true); ok.Width = 110; row.Children.Add(ok);
        var cn = SetupWindow.Btn(Tr("إلغاء", "Cancel")); cn.Width = 110; row.Children.Add(cn); cn.Click += (_, _) => d.Close();
        ok.Click += (_, _) =>
        {
            if ((a.Text ?? "").Length < 4) { err.Text = Tr("كلمة السر لازم تكون 4 حروف أو أرقام على الأقل.", "The password needs at least 4 letters or numbers."); return; }
            if (a.Text != b.Text) { err.Text = Tr("الكلمتين مو نفس بعض.", "The two don't match."); return; }
            result = Players.NewPass(a.Text!); d.Close();
        };
        d.Opened += (_, _) => a.Focus();
        await d.ShowDialog(owner); return result;
    }

    // play time per player: today, the last 7 days, and their games with the most time
    static async Task Stats()
    {
        var d = Dialog(Tr("ساعات اللعب", "Play time"), 560);
        var sp = new StackPanel { Margin = new Thickness(22, 18), MinWidth = 500 }; d.Content = sp;   // (the window takes its content's width)
        var (_, _, players) = Players.Load(); var j = Players.PlayTime(); var now = DateTime.Now;
        foreach (var pl in players.Where(x => x.where != "online"))
        {
            var box = new StackPanel();
            SetupWindow.Text(box, pl.name, 16, SetupWindow.White, true, "0,0,0,2");
            int today = (int)Math.Ceiling(Players.DaySeconds(j, pl.id, now) / 60.0), week = (int)Math.Ceiling(Enumerable.Range(0, 7).Sum(i => Players.DaySeconds(j, pl.id, now.AddDays(-i))) / 60.0);
            SetupWindow.Text(box, Tr($"اليوم: {Players.Minutes(today, false)}   ·   آخر 7 أيام: {Players.Minutes(week, false)}", $"Today: {Players.Minutes(today, true)}   ·   Last 7 days: {Players.Minutes(week, true)}"), 13, SetupWindow.Gray);
            var games = (j["games"]?[pl.id] as System.Text.Json.Nodes.JsonObject)?.Select(g => (name: System.IO.Path.GetFileNameWithoutExtension(g.Key.Replace('\\', '/').Split('/').Last()), secs: (int?)g.Value?["secs"] ?? 0)).OrderByDescending(g => g.secs).Take(5).ToList();
            if (games == null || games.Count == 0) SetupWindow.Text(box, Tr("ما لعب للحين.", "Has not played yet."), 13, SetupWindow.Gray);
            else foreach (var g in games)
            {
                // the time, then the game's name in a box of its own (an English name inside an Arabic line comes out jumbled)
                var gr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 2) }; box.Children.Add(gr);
                gr.Children.Add(new TextBlock { Text = Players.Minutes((int)Math.Ceiling(g.secs / 60.0), En), FontSize = 13, Foreground = SetupWindow.Amber, MinWidth = 120 });
                gr.Children.Add(new TextBlock { Text = g.name, FontSize = 13, Foreground = SetupWindow.White, Margin = new Thickness(10, 0, 0, 0), FlowDirection = System.Text.RegularExpressions.Regex.IsMatch(g.name, "[؀-ۿ]") ? FlowDirection.RightToLeft : FlowDirection.LeftToRight });
            }
            sp.Children.Add(new Border { Background = SetupWindow.Box, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8), Margin = new Thickness(0, 0, 0, 8), Child = box });
        }
        var cn = SetupWindow.Btn(Tr("تم", "Done")); cn.Width = 110; cn.HorizontalAlignment = HorizontalAlignment.Center; cn.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(cn); cn.Click += (_, _) => d.Close();
        await d.ShowDialog(owner);
    }

    /// Settings' password before the Settings window opens (App.cs): ok() when it is right, cancel() for Cancel
    public static Window AskPass(Action ok, Action cancel)
    {
        var w = new Window { Title = Tr("إعدادات Oasis Play", "Oasis Play Settings"), Width = 420, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            FlowDirection = En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, FontSize = 16, Background = Ui.B("#14343E") };
        var sp = new StackPanel { Margin = new Thickness(22, 18) }; w.Content = sp; bool done = false;
        sp.Children.Add(new TextBlock { Text = Tr("كلمة سر الإعدادات", "Settings' password"), FontSize = 18, FontWeight = FontWeight.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 10) });
        var pb = new TextBox { PasswordChar = '●', FontSize = 16, FlowDirection = FlowDirection.LeftToRight }; sp.Children.Add(pb);
        var pe = new TextBlock { Foreground = Ui.B("#FFB03C"), Margin = new Thickness(0, 8) }; sp.Children.Add(pe);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 }; sp.Children.Add(row);
        var bOk = new Button { Content = Tr("دخول", "Open"), Width = 100, IsDefault = true }; row.Children.Add(bOk);
        var bCn = new Button { Content = Tr("إلغاء", "Cancel"), Width = 100, IsCancel = true }; row.Children.Add(bCn);
        bOk.Click += (_, _) => { Players.Load(); if (Players.PassOk(Players.Pass, pb.Text ?? "")) { done = true; ok(); w.Close(); } else { pe.Text = Tr("كلمة السر غلط.", "Wrong password."); pb.Text = ""; pb.Focus(); } };
        bCn.Click += (_, _) => w.Close();
        w.Closed += (_, _) => { if (!done) cancel(); };
        w.Opened += (_, _) => pb.Focus();
        return w;
    }

    // the code: 4 presses of ✕ ○ ▢ △ ↑ ↓ ← → (the controller's buttons), twice; its SHA-256 (Players.CodeHash), or null
    static async Task<string?> Code(Window parent, string id)
    {
        var d = Dialog(Tr("الرمز", "The code"), 460);
        var sp = new StackPanel { Margin = new Thickness(22, 18) }; d.Content = sp;
        var hint = SetupWindow.Text(sp, Tr("اضغط 4 أزرار، مثل ما بتضغطها على اليد.", "Press 4 buttons, as you will on the controller."), 15);
        var dotsT = new TextBlock { FontSize = 30, HorizontalAlignment = HorizontalAlignment.Center, Foreground = SetupWindow.White, Margin = new Thickness(0, 6, 0, 12) }; sp.Children.Add(dotsT);
        var grid = new WrapPanel { FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Center }; sp.Children.Add(grid);
        var msg = new TextBlock { FontSize = 13, Foreground = SetupWindow.Amber, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10) };
        var got = new List<string>(); string[]? first = null; string? result = null;
        void Draw() => dotsT.Text = string.Join("  ", Enumerable.Range(0, 4).Select(i => i < got.Count ? "●" : "○"));
        foreach (var (k, label) in new[] { ("triangle", "△"), ("circle", "○"), ("cross", "✕"), ("square", "□"), ("up", "↑"), ("down", "↓"), ("left", "←"), ("right", "→") })
        {
            var b = SetupWindow.Btn(label, pad: "0"); b.FontSize = 20; b.Width = 52; b.Height = 46; b.Margin = new Thickness(4); grid.Children.Add(b);
            b.Click += (_, _) =>
            {
                got.Add(k); Draw(); if (got.Count < 4) return;
                if (first == null) { first = got.ToArray(); got.Clear(); Draw(); hint.Text = Tr("مرة ثانية للتأكيد.", "Once more to make sure.") + LRM; msg.Text = ""; return; }
                if (got.SequenceEqual(first)) { result = Players.CodeHash(id, got); d.Close(); return; }
                first = null; got.Clear(); Draw(); hint.Text = Tr("اضغط 4 أزرار، مثل ما بتضغطها على اليد.", "Press 4 buttons, as you will on the controller.") + LRM; msg.Text = Tr("ما تطابقت. نبدأ من جديد.", "They didn't match. Starting again.");
            };
        }
        sp.Children.Add(msg);
        var cn = SetupWindow.Btn(Tr("إلغاء", "Cancel")); cn.Width = 110; cn.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(cn); cn.Click += (_, _) => d.Close();
        Draw(); await d.ShowDialog(parent);
        return result;
    }
}
