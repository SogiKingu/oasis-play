// The setup on a PC that already has Oasis Play (like Windows: installer/Found.ps1): before its pages, a small window says where it is
// and offers "Update and repair": this setup's program goes in the same way as an update (SelfUpdate.InstallFrom), then the checks of
// Settings > "Check and fix" run and what is missing comes back (Repair.Fix). Games, saves, players and every choice made in Settings
// stay as they are. "Or install a new copy somewhere else": the setup's pages, as before.
//   Find(): the installed folder (~/.config/oasis-play/root.txt with Tools/oasis-play in it), or null; null too when this setup IS that program
//   setup --found [running|work|done] --shot <file.png>: a picture of the window in that state (tests)
using System.Diagnostics;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public class FoundWindow : Window
{
    public static string? Find()
    {
        try
        {
            var f = Path.Combine(Paths.Config, "root.txt"); if (!File.Exists(f)) return null;
            var r = File.ReadAllText(f).Trim().TrimEnd('/'); if (r == "") return null;
            var prog = Path.Combine(r, "Tools", "oasis-play"); if (!File.Exists(prog)) return null;
            return Paths.Real(prog) == Paths.Real(Environment.ProcessPath!) ? null : r;   // (the installed program itself: Settings and the rest)
        }
        catch { return null; }
    }
    /// what of Oasis Play is open now (ES-DE, the games, an emulator): a program started from the install folder
    public static List<string> Running(string root)
    {
        var r = new List<string>(); var me = Environment.ProcessId.ToString(); var pre = root.TrimEnd('/') + "/";
        foreach (var d in Directory.GetDirectories("/proc"))
        {
            var id = Path.GetFileName(d); if (!id.All(char.IsDigit) || id == me) continue;
            try
            {
                var args = File.ReadAllText(Path.Combine(d, "cmdline")).Split('\0');
                var exe = args[0]; if (!exe.StartsWith(pre)) continue;
                var name = Path.GetFileNameWithoutExtension(exe); if (name == "oasis-play") name = "Oasis Play";
                if (!r.Contains(name)) r.Add(name);
            }
            catch { }
        }
        return r;
    }
    static string P(string path) => "‎" + path + "‎";   // (a path in Arabic text: its slashes stay where they are)
    static System.Version? V(string s) { s = s.Trim().TrimStart('v'); if (!s.Contains('.')) s += ".0"; return System.Version.TryParse(s, out var v) ? v : null; }

    /// Linux "Update and repair" (the setup's found page, SetupShell.cs): this setup's program in the same way as an update, then the checks
    /// of "Check and fix" and what is missing put back; each step said; false when something failed
    public static bool Work(string root, bool older, string mine, JsonArray catalog, Action<string, string> say)
    {
        bool copied = false, failed = false;
        try
        {
            var dir = Path.GetDirectoryName(Environment.ProcessPath!)!;
            if (!older && mine != "") { say("Copying Oasis Play's files", "جاري نسخ ملفات Oasis Play"); copied = SelfUpdate.InstallFrom(dir); if (!copied) failed = true; }
            say("Checking everything Oasis Play needs", "جاري فحص كل شي يحتاجه Oasis Play");
            var fix = Repair.Checks(catalog).Where(c => !c.ok && c.fix != null && !(copied && c.id == "program")).Select(c => c.fix!).Distinct().ToList();
            if (fix.Count > 0) { Ui.Log("found: fixing " + string.Join(",", fix)); Repair.Fix(fix, (en, ar) => { if (en.Contains("failed")) failed = true; say(en, ar); }); }
        }
        catch (Exception x) { Ui.Log("found: " + x.Message); failed = true; }
        return !failed;
    }

    public bool New;   // "install a new copy somewhere else": the setup's pages come next
    bool busy;

    public FoundWindow(string root)
    {
        Title = "Oasis Play"; Width = 620; SizeToContent = SizeToContent.Height; CanResize = false; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft; FontFamily = Ui.Font; FontSize = 16; Background = Ui.B("#1A1D25");
        try { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://oasis-play/Setup/oasis-play.png"))); } catch { }
        SettingsView.OasisTheme(this);
        string have = SelfUpdate.Have, mine = SelfUpdate.IsRelease ? SelfUpdate.Version : "";
        bool older = V(have) is { } hv && V(mine) is { } mv && mv < hv, same = mine != "" && mine == have;
        var sp = new StackPanel { Margin = new Thickness(28, 22, 28, 22) }; Content = sp;
        TextBlock Txt(Panel p, string s, double size, IBrush b, bool bold = false, string m = "0,0,0,0")
        { var t = new TextBlock { Text = s + (Lang.En ? "" : "‏"), FontSize = size, Foreground = b, TextWrapping = TextWrapping.Wrap, Margin = Thickness.Parse(m), FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal }; p.Children.Add(t); return t; }
        var title = Txt(sp, Tr("Oasis Play موجود في جهازك", "Oasis Play is already on this PC"), 24, SettingsView.White, true, "0,0,0,6");
        var where = Txt(sp, have != "" ? Tr($"النسخة {have}، في {P(root)}", $"Version {have}, in {root}") : Tr($"في {P(root)}", $"In {root}"), 15, SettingsView.Gray, false, "0,0,0,14");
        var bp = new StackPanel();
        var box = new Border { CornerRadius = new CornerRadius(10), Background = Ui.B("#262A33"), Padding = new Thickness(16, 12), Margin = new Thickness(0, 0, 0, 16), Child = bp }; sp.Children.Add(box);
        Txt(bp, older ? Tr($"برنامج التثبيت هذا أقدم ({mine}) من اللي في جهازك، فملفات البرنامج تبقى زي ما هي. بس يفحص كل شي ويرجّع الناقص.", $"This setup ({mine}) is older than the one on this PC, so the program files stay as they are. It only checks everything and puts back what is missing.")
            : same ? Tr($"نفس النسخة ({mine}): يرجّع ملفات البرنامج زي ما كانت، ويفحص كل شي ويرجّع الناقص.", $"The same version ({mine}): it puts the program files back as they were, checks everything and puts back what is missing.")
            : mine != "" ? Tr($"يحدّث Oasis Play للنسخة {mine}، ويفحص كل شي ويرجّع الناقص.", $"Updates Oasis Play to {mine}, checks everything and puts back what is missing.")
            : Tr("يفحص كل شي ويرجّع الناقص.", "Checks everything and puts back what is missing."), 15, SettingsView.White, true, "0,0,0,6");
        Txt(bp, Tr("ألعابك وملفات الحفظ واللاعبين واختياراتك في الإعدادات ما تتغير.", "Your games, saves, players and choices in Settings stay as they are."), 14, SettingsView.Gray, false, "0,0,0,4");
        Txt(bp, Tr("ياخذ دقيقة تقريباً. لو في محاكي أو شي ناقص، ينزل من الإنترنت وياخذ وقت أكثر.", "About a minute. If an emulator or something else is missing, it is downloaded, which takes longer."), 14, SettingsView.Gray);
        var msg = Txt(sp, "", 15, SettingsView.Amber, false, "0,0,0,8"); msg.IsVisible = false;
        var bar = new ProgressBar { IsIndeterminate = true, Height = 6, MinHeight = 6, Margin = new Thickness(0, 0, 0, 14), Foreground = SettingsView.Accent, IsVisible = false }; sp.Children.Add(bar);
        var rest = new StackPanel { Margin = new Thickness(0, 0, 0, 10) }; sp.Children.Add(rest);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; sp.Children.Add(row);
        var go = SettingsView.Btn(older || mine == "" ? Tr("افحص وصلّح", "Check and fix") : Tr("تحديث وإصلاح", "Update and repair"), true, "16,8"); row.Children.Add(go);
        var play = SettingsView.Btn(Tr("افتح Oasis Play", "Open Oasis Play"), true, "16,8"); play.IsVisible = false; row.Children.Add(play);
        var close = SettingsView.Btn(Tr("اقفل", "Close"), false, "16,8"); row.Children.Add(close);
        // (a button, not only words: reached with Tab and the controller too)
        var fresh = new Button { Content = new TextBlock { Text = Tr("أو ثبّت نسخة جديدة في مكان ثاني", "Or install a new copy somewhere else"), FontSize = 14, Foreground = SettingsView.Gray, TextDecorations = TextDecorations.Underline },
            Margin = new Thickness(-6, 10, -6, 0), Padding = new Thickness(6, 4), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), HorizontalAlignment = HorizontalAlignment.Left, Cursor = new Cursor(StandardCursorType.Hand) };
        fresh.Classes.Add("link");
        sp.Children.Add(fresh);
        var catalog = (JsonArray)JsonNode.Parse(new StreamReader(AssetLoader.Open(new Uri("avares://oasis-play/Setup/catalog.json"))).ReadToEnd())!["emulators"]!;
        if (Lang.En) SettingsView.UseEnglish(catalog);
        bool failed = false;

        void Done()
        {
            busy = false; bar.IsVisible = false; box.IsVisible = false; fresh.IsVisible = false;
            var now = SelfUpdate.Have;
            title.Text = (older || mine == "" ? Tr("تم الفحص والإصلاح", "Checked and fixed") : Tr("تم التحديث والإصلاح", "Updated and repaired")) + (Lang.En ? "" : "‏"); title.Foreground = SettingsView.Green;
            where.Text = (now != "" ? Tr($"النسخة {now}، في {P(root)}", $"Version {now}, in {root}") : P(root)) + (Lang.En ? "" : "‏");
            msg.Text = (failed ? Tr("في شي ما ضبط، والباقي تم. جرّب مرة ثانية بعد ما تقفل Oasis Play، أو افتح الإعدادات > افحص وصلّح.", "Something did not work; the rest is done. Try again after closing Oasis Play, or open Settings > Check and fix.")
                : Tr("كل شي تمام. ألعابك وملفات الحفظ زي ما هي.", "All good. Your games and saves are as they were.")) + (Lang.En ? "" : "‏");
            msg.Foreground = failed ? SettingsView.Amber : SettingsView.White; msg.IsVisible = true;
            // what only the person can add (BIOS, free space): shown, nothing to press
            rest.Children.Clear();
            try { foreach (var c in Repair.Checks(catalog).Where(c => !c.ok)) Txt(rest, "• " + (Lang.En ? $"{c.en}: {c.dEn}" : $"{c.ar}: {c.dAr}"), 13, SettingsView.Gray, false, "0,0,0,4"); } catch { }
            go.IsVisible = false; play.IsVisible = true; close.IsEnabled = true; play.Focus();
        }
        void Say(string en, string ar) => Dispatcher.UIThread.Post(() => { msg.Text = (Lang.En ? en : ar) + " …"; });
        go.Click += (_, _) =>
        {
            var open = Running(root);
            if (open.Count > 0) { msg.Text = Tr($"Oasis Play مفتوح الحين ({string.Join("، ", open)}). اقفله أول، وبعدين اضغط مرة ثانية.‏", $"Oasis Play is open now ({string.Join(", ", open)}). Close it first, then press again."); msg.Foreground = SettingsView.Amber; msg.IsVisible = true; return; }
            busy = true; go.IsEnabled = false; close.IsEnabled = false; fresh.IsVisible = false; msg.Foreground = SettingsView.Amber; msg.IsVisible = true; bar.IsVisible = true;
            msg.Text = Tr("جاري التحديث …", "Updating …");
            var dir = Path.GetDirectoryName(Environment.ProcessPath!)!;
            Task.Run(() =>
            {
                bool copied = false;
                try
                {
                    if (!older && mine != "") { Say("Copying Oasis Play's files", "جاري نسخ ملفات Oasis Play"); copied = SelfUpdate.InstallFrom(dir); if (!copied) failed = true; }
                    Say("Checking everything Oasis Play needs", "جاري فحص كل شي يحتاجه Oasis Play");
                    var fix = Repair.Checks(catalog).Where(c => !c.ok && c.fix != null && !(copied && c.id == "program")).Select(c => c.fix!).Distinct().ToList();
                    if (fix.Count > 0) { Ui.Log("found: fixing " + string.Join(",", fix)); Repair.Fix(fix, (en, ar) => { if (en.Contains("failed")) failed = true; Say(en, ar); }); }
                }
                catch (Exception x) { Ui.Log("found: " + x.Message); failed = true; }
                Dispatcher.UIThread.Post(Done);
            });
        };
        play.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(Path.Combine(root, "Tools", "oasis-play")) { UseShellExecute = false, ArgumentList = { "play" }, WorkingDirectory = Path.Combine(root, "Tools") }); } catch (Exception x) { Ui.Log("found: open " + x.Message); } Close(); };
        close.Click += (_, _) => Close();
        fresh.Click += (_, _) => { New = true; Close(); };
        Closing += (_, e) => { if (busy) e.Cancel = true; };   // (its files are being copied: the window stays until it is done)
        KeyDown += (_, e) => { if (e.Key == Key.Escape && !busy) Close(); };
        Opened += (_, _) => go.Focus();
        // setup --found-press: "Update and repair" pressed through the window's own events 3 seconds after it opens, and again every 8 seconds
        // while it can be pressed (a test: something of Oasis Play open first, closed between the presses)
        if (App.Args.Contains("--found-press"))
        {
            int n = 0; var tm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            tm.Tick += (_, _) => { tm.Interval = TimeSpan.FromSeconds(8); if (!go.IsVisible || !go.IsEnabled || ++n > 5) { if (!busy) tm.Stop(); return; } Ui.Log("found: press " + n); go.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); };
            Opened += (_, _) => tm.Start();
        }
        // a picture of the window in a state (tests)
        var a = App.Args; int i = Array.IndexOf(a, "--found"); var state = i >= 0 && i + 1 < a.Length && !a[i + 1].StartsWith("--") ? a[i + 1] : "";
        if (Shot.File != null)
            Opened += (_, _) =>
            {
                if (state == "running") { msg.Text = Tr("Oasis Play مفتوح الحين (oasis-play). اقفله أول، وبعدين اضغط مرة ثانية.‏", "Oasis Play is open now (oasis-play). Close it first, then press again."); msg.IsVisible = true; }
                if (state == "work") { go.IsEnabled = false; close.IsEnabled = false; fresh.IsVisible = false; msg.Text = Tr("جاري نسخ ملفات Oasis Play …", "Copying Oasis Play's files …"); msg.IsVisible = true; bar.IsVisible = true; }
                if (state == "done") Done();
                Shot.After(this);
            };
        Shot.Away(this); // (offscreen hook)
    }
}
