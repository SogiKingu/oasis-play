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
        Refresh();
        return p;
    }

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
        RadioButton? rOn = null; TextBox? hb = null;
        if (!isMain)
        {
            SetupWindow.Text(sp, Tr("يلعب من", "Plays from"), 13, SetupWindow.Gray);
            var rHere = new RadioButton { GroupName = "plwhere", Content = Tr("هذا الجهاز (له سيفاته هنا)", "This PC (their saves are here)"), IsChecked = pl?.where != "online" }; sp.Children.Add(rHere);
            rOn = new RadioButton { GroupName = "plwhere", Content = Tr("جهاز ثاني، نلعب أونلاين", "Another PC, we play online"), IsChecked = pl?.where == "online" }; sp.Children.Add(rOn);
            var hostRow = new StackPanel { Margin = new Thickness(26, 0, 0, 10), IsVisible = pl?.where == "online" }; sp.Children.Add(hostRow);
            SetupWindow.Text(hostRow, Tr("اسم جهازه أو عنوانه في البيت (مثلاً KIDS-PC أو 192.168.1.20)", "Their PC name or address at home (e.g. KIDS-PC or 192.168.1.20)"), 12, SetupWindow.Gray);
            hb = new TextBox { Text = pl?.host ?? "", FlowDirection = FlowDirection.LeftToRight }; hostRow.Children.Add(hb);
            var r1 = rOn; rOn.IsCheckedChanged += (_, _) => hostRow.IsVisible = r1.IsChecked == true;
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
            var me = players.FirstOrDefault(x => x.id == pid); if (me == null) { me = new Player { id = pid }; players.Add(me); }
            me.name = n; me.color = color; me.code = code; me.where = where; me.host = host;
            Players.Save(own, cur, players); d.Close(); Refresh();
        };
        await d.ShowDialog(owner);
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
