// "Oasis Play is already on this PC" as the setup's first page (the mockup n5-found; the PowerShell setup had it in installer/FoundPage.ps1 before 0.27): the
// version and folder found, two choices as cards (Update and repair, recommended / Install a new copy somewhere else), what stays and
// how long it takes. "Update and repair" runs in the background and the page shows each step it says, then what is done and
// "Open Oasis Play"; "a new copy" takes this page away and the setup goes on from its welcome page.
//   Windows: the copies from Found.ps1, the work by Found-Work.ps1 (hidden; WinSetup.cs). Linux: root.txt, the work by FoundWindow.Work.
//   Tests: setup --found [work|done|running|new] --shot <file.png> (no work runs); Windows: OASIS_FOUND_ROOT=<folder> looks only there.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public partial class SettingsView
{
    StackPanel? pFound;
    List<WinSetup.Copy> fAll = new(); WinSetup.Copy fCur = new("", "", 0);
    bool fChosen = true, fOlder, fSame, fFailed; string fPick = "fix", fState = "ask", fNew = "";
    TextBlock fTitle = null!, fLead = null!, fMsg = null!; StackPanel fCopies = null!, fCards = null!, fRest = null!; Border fInfo = null!; ProgressBar fBar = null!;
    (string t, string s)? fStepWas;

    /// the setup only: a copy already on this PC looked for (Windows: a hidden PowerShell, so in the background); found: its page first
    void SuFindCopies()
    {
        var a = App.Args;
        if (CarryPage >= 0) return;   // (the view made again for a look change: the player was past this already)
        if (settings || a.Contains("--walk") || a.Contains("--wizwalk") || a.Contains("--go") || (Shot.File != null && !a.Contains("--found"))) return;
        static List<WinSetup.Copy> Look()
        {
            if (OperatingSystem.IsWindows()) return WinSetup.Active ? WinSetup.Find() : new();
            return FoundWindow.FindAll().Select(r => new WinSetup.Copy(r, FoundWindow.Version(r), FoundWindow.Games(r))).ToList();   // (each copy's own version: on a reset system root.txt is not there)
        }
        if (a.Contains("--found")) { SuFound(Look()); return; }   // (a picture of it: there before the window opens)
        Task.Run(Look).ContinueWith(t => Dispatcher.UIThread.Post(() => { if (t.Result.Count > 0 && !running && !finished) SuFound(t.Result); }));
    }

    static string FPath(string p) => "‎" + (p.Length == 2 && p[1] == ':' ? p + "\\" : p) + "‎";   // (a folder in an Arabic line: its own left-to-right run, "E:\" not ":E")
    void SuFVer()
    {
        System.Version? V(string s) { s = s.Trim().TrimStart('v'); if (!s.Contains('.')) s += ".0"; return System.Version.TryParse(s, out var v) ? v : null; }
        fOlder = V(fCur.ver) is { } hv && V(fNew) is { } mv && mv < hv; fSame = fNew != "" && fNew == fCur.ver;
    }
    void SuFLead() => fLead.Text = (fAll.Count > 1 && !fChosen ? Tr($"لقينا {fAll.Count} نسخ من Oasis Play في جهازك. اختار النسخة اللي تبيها:", $"We found {fAll.Count} copies of Oasis Play on this PC. Pick the one you want:")
        : fCur.ver != "" ? Tr($"النسخة {fCur.ver}، في {FPath(fCur.root)}. وش تبي تسوي؟", $"Version {fCur.ver}, in {fCur.root}. What would you like to do?") : Tr($"في {FPath(fCur.root)}. وش تبي تسوي؟", $"In {fCur.root}. What would you like to do?")) + (Lang.En ? "" : R);

    void SuFound(List<WinSetup.Copy> list)
    {
        if (list.Count == 0 || pFound != null || suParts.Count == 0) return;
        fAll = list; fCur = list[0]; fChosen = list.Count == 1;
        fNew = OperatingSystem.IsWindows() ? WinSetup.Version : SelfUpdate.IsRelease ? SelfUpdate.Version : "";
        SuFVer();
        var p = new StackPanel { Margin = new Thickness(0, 0, 0, 10), MaxWidth = 1240, HorizontalAlignment = HorizontalAlignment.Stretch }; pFound = p; titles[p] = Tr("موجود عندك", "Already here");
        fTitle = new TextBlock { Text = Tr("Oasis Play موجود في جهازك", "Oasis Play is already on this PC"), FontSize = 42, FontWeight = FontWeight.SemiBold, Foreground = ShText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) }; p.Children.Add(fTitle);
        fLead = new TextBlock { FontSize = 19, Foreground = ShText2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 26) }; p.Children.Add(fLead); SuFLead();
        fCopies = new StackPanel { Margin = new Thickness(0, 0, 0, 18) }; p.Children.Add(fCopies);
        fCards = new StackPanel(); p.Children.Add(fCards);
        // what stays as it is and how long it takes
        var ip = new StackPanel();
        fInfo = new Border { CornerRadius = new CornerRadius(18), Background = SuCard(false), BorderBrush = ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(26, 20), Margin = new Thickness(0, 4, 0, 0), Child = ip }; p.Children.Add(fInfo);
        foreach (var (ic, t) in new[] { (0xf3ed, Tr("ألعابك وملفات الحفظ واللاعبين واختياراتك في الإعدادات ما تتغير.", "Your games, saves, players and choices in Settings stay as they are.")),
            (0xf017, Tr("ياخذ دقيقة تقريباً. لو في محاكي أو شي ناقص، ينزل من الإنترنت وياخذ وقت أكثر.", "About a minute. If an emulator or something else is missing, it is downloaded, which takes longer.")) })
        {
            var r = new DockPanel { Margin = new Thickness(0, ip.Children.Count > 0 ? 12 : 0, 0, 0) };
            var i = FaIcon(ic, 17, ShText2); i.Margin = new Thickness(0, 3, 14, 0); i.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(i, Dock.Left); r.Children.Add(i);
            r.Children.Add(new TextBlock { Text = t + (Lang.En ? "" : R), FontSize = 18, Foreground = ShText2, TextWrapping = TextWrapping.Wrap }); ip.Children.Add(r);
        }
        fMsg = new TextBlock { FontSize = 20, FontWeight = FontWeight.Medium, Foreground = ShText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 14), IsVisible = false }; p.Children.Add(fMsg);
        fBar = new ProgressBar { IsIndeterminate = true, Height = 8, MinHeight = 8, Foreground = ShAcc, Background = ShGlass, Margin = new Thickness(0, 0, 0, 18), IsVisible = false }; p.Children.Add(fBar);
        fRest = new StackPanel(); p.Children.Add(fRest);
        SuFCopies(); SuFCards();
        // the first step on the side reads "Already here / Update and repair" while this page is there
        var s0 = suParts[0]; fStepWas = (s0.title.Text ?? "", s0.sub.Text ?? ""); s0.title.Text = Tr("موجود عندك", "Already here"); s0.sub.Text = Tr("تحديث وإصلاح", "Update and repair");
        Win.Closing += (_, e) => { if (fState == "work") e.Cancel = true; };   // (its files are being copied: the window stays until it is done)
        pages.Insert(0, p); at = 0; ShowPage();
        Ui.Log($"setup: found {fAll.Count} copies, first {fCur.root} ({fCur.ver}), this setup {fNew}");
        // tests: a state drawn without running anything
        var a = App.Args; int k = Array.IndexOf(a, "--found"); var st = k >= 0 && k + 1 < a.Length && !a[k + 1].StartsWith("--") ? a[k + 1] : "";
        if (st == "work") { SuFWork(); fMsg.Text = Tr("جاري نسخ ملفات Oasis Play …", "Copying Oasis Play's files …"); }
        else if (st == "done") SuFDone(true, new() { Tr("• ملفات النظام (BIOS) للبلايستيشن 2: ناقصة. حطها في مجلد BIOS\\PS2.", "• PlayStation 2 BIOS: missing. Put it in the BIOS\\PS2 folder.") });
        else if (st == "running") { fMsg.Text = Tr("Oasis Play مفتوح الحين (oasis-play). اقفله أول، وبعدين اضغط مرة ثانية.", "Oasis Play is open now (oasis-play). Close it first, then press again.") + (Lang.En ? "" : R); fMsg.Foreground = ShAccW; fMsg.IsVisible = true; }
        else if (st == "new") { fPick = "new"; SuFCards(); _ = SuFNext(); }
        else if (a.Contains("--found-press")) _ = SuFNext();   // (a test: "Update and repair" pressed; the real work runs)
    }
    void SuFCopies()
    {
        fCopies.Children.Clear(); fCopies.IsVisible = fAll.Count > 1 && fState == "ask"; if (!fCopies.IsVisible) return;
        foreach (var c in fAll)
        {
            var sub = new List<string>(); if (c.ver != "") sub.Add(Tr($"النسخة {c.ver}", $"Version {c.ver}")); sub.Add(Lang.Games(c.games));
            var cc = c; SuChoice(fCopies, FPath(c.root), string.Join(" · ", sub) + (Lang.En ? "" : R), fChosen && fCur.root == c.root, null, () => { fCur = cc; fChosen = true; SuFVer(); SuFLead(); SuFCopies(); SuFCards(); SuFButton(); });
        }
    }
    void SuFCards()
    {
        fCards.Children.Clear(); fCards.IsVisible = fState == "ask";
        string sub = fOlder ? Tr($"برنامج التثبيت هذا أقدم ({fNew}) من اللي في جهازك، فملفات البرنامج تبقى زي ما هي. بس يفحص كل شي ويرجّع الناقص.", $"This setup ({fNew}) is older than the one on this PC, so the program files stay as they are. It only checks everything and puts back what is missing.")
            : fSame ? Tr($"نفس النسخة ({fNew}): يرجّع ملفات البرنامج زي ما كانت، ويفحص كل شي ويرجّع الناقص.", $"The same version ({fNew}): it puts the program files back as they were, checks everything and puts back what is missing.")
            : fNew != "" ? Tr($"يحدّث Oasis Play للنسخة {fNew}، ويفحص كل شي ويرجّع الناقص.", $"Updates Oasis Play to {fNew}, checks everything and puts back what is missing.")
            : Tr("يحط ملفات البرنامج من برنامج التثبيت هذا، ويفحص كل شي ويرجّع الناقص.", "Puts in this setup's program files, checks everything and puts back what is missing.");
        SuChoice(fCards, fOlder ? Tr("فحص وإصلاح", "Check and fix") : Tr("تحديث وإصلاح", "Update and repair"), sub + (Lang.En ? "" : R), fPick == "fix", Tr("موصى به", "Recommended"), () => { fPick = "fix"; SuFCards(); SuFButton(); }, 104);
        SuChoice(fCards, Tr("ثبّت نسخة جديدة في مكان ثاني", "Install a new copy somewhere else"), Tr("نسخة ثانية منفصلة، بألعاب وملفات حفظ لحالها.", "A second, separate copy with its own games and saves."), fPick == "new", null, () => { fPick = "new"; SuFCards(); SuFButton(); }, 104);
    }
    /// Next on this page: what it does now
    void SuFButton()
    {
        if (pFound == null || pages[at] != pFound) return;
        next.Content = fState == "done" ? Tr("افتح Oasis Play", "Open Oasis Play") : fPick == "fix" && !fChosen ? Tr("اختار النسخة أول", "Pick a copy first") : fPick == "fix" ? (fOlder ? Tr("افحص وصلّح", "Check and fix") : Tr("حدّث وصلّح", "Update and repair")) : Tr("التالي", "Next");
        next.IsEnabled = fState != "work" && (fChosen || fPick != "fix"); back.IsEnabled = false;
    }
    /// the games open (the setup's end, and after "Update and repair"), on both systems
    static void OpenGames(string root)
    {
        if (OperatingSystem.IsWindows()) WinSetup.OpenGames(root);
        else try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(root, "Tools", "oasis-play")) { UseShellExecute = false, ArgumentList = { "play" }, WorkingDirectory = Path.Combine(root, "Tools") }); } catch (Exception x) { Ui.Log("found: open " + x.Message); }
    }
    /// Next pressed on this page; false: it is not this page
    async Task<bool> SuFNext()
    {
        if (pFound == null || pages[at] != pFound) return false;
        if (fState == "done")
        {
            OpenGames(fCur.root);
            Close(); return true;
        }
        if (fState == "work") return true;
        if (fPick == "fix")
        {
            if (!fChosen) return true;
            var root = fCur.root;
            var open = await Task.Run(() => OperatingSystem.IsWindows() ? WinSetup.Running(root) : FoundWindow.Running(root));
            if (open.Count > 0) { fMsg.Text = Tr($"Oasis Play مفتوح الحين ({string.Join("، ", open)}). اقفله أول، وبعدين اضغط مرة ثانية.", $"Oasis Play is open now ({string.Join(", ", open)}). Close it first, then press again.") + (Lang.En ? "" : R); fMsg.Foreground = ShAccW; fMsg.IsVisible = true; return true; }
            SuFWork();
            bool older = fOlder; var mine = fNew; var cat = catalog;
            void Say(string en, string ar) => Dispatcher.UIThread.Post(() => fMsg.Text = (Lang.En ? en : ar) + " …");
            var ok = await Task.Run(() => OperatingSystem.IsWindows() ? WinSetup.Repair(root, line => Dispatcher.UIThread.Post(() => fMsg.Text = line + " …")) : FoundWindow.Work(root, older, mine, cat, Say));
            var rest = await Task.Run(() =>
            {
                try { return OperatingSystem.IsWindows() ? WinSetup.Rest(root).Select(x => "• " + x).ToList() : Repair.Checks(cat).Where(c => !c.ok).Select(c => "• " + (Lang.En ? $"{c.en}: {c.dEn}" : $"{c.ar}: {c.dAr}")).ToList(); }
                catch (Exception x) { Ui.Log("found: rest " + x.Message); return new List<string>(); }
            });
            SuFDone(ok, rest);
            return true;
        }
        // a new copy: this page goes, the setup goes on from its welcome page
        pages.Remove(pFound); pFound = null; at = 0;
        if (fStepWas is { } w) { suParts[0].title.Text = w.t; suParts[0].sub.Text = w.s; }
        ShowPage(); return true;
    }
    void SuFWork()
    {
        fState = "work"; fCards.IsVisible = false; fCopies.IsVisible = false; fInfo.IsVisible = false;
        fMsg.Text = Tr("جاري التحديث …", "Updating …"); fMsg.Foreground = ShText; fMsg.IsVisible = true; fBar.IsVisible = true; SuFButton();
    }
    void SuFDone(bool ok, List<string> rest)
    {
        fState = "done"; fFailed = !ok; fBar.IsVisible = false; fCards.IsVisible = false; fCopies.IsVisible = false; fInfo.IsVisible = false;
        var now = OperatingSystem.IsWindows() ? WinSetup.VersionOf(fCur.root) : SelfUpdate.Have; if (now == "") now = fCur.ver;
        fTitle.Text = fOlder ? Tr("تم الفحص والإصلاح", "Checked and fixed") : Tr("تم التحديث والإصلاح", "Updated and repaired");
        fLead.Text = (now != "" ? Tr($"النسخة {now}، في {FPath(fCur.root)}", $"Version {now}, in {fCur.root}") : FPath(fCur.root)) + (Lang.En ? "" : R);
        fMsg.Text = (ok ? Tr("كل شي تمام. ألعابك وملفات الحفظ زي ما هي.", "All good. Your games and saves are as they were.")
            : Tr("في شي ما ضبط، والباقي تم. جرّب مرة ثانية بعد ما تقفل Oasis Play، أو افتح الإعدادات > افحص وصلّح.", "Something did not work; the rest is done. Try again after closing Oasis Play, or open Settings > Check and fix.")) + (Lang.En ? "" : R);
        fMsg.Foreground = ok ? ShTeal : ShAccW; fMsg.IsVisible = true;
        fRest.Children.Clear();
        foreach (var l in rest) fRest.Children.Add(new TextBlock { Text = l + (Lang.En ? "" : R), FontSize = 17, Foreground = ShText2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
        SuSideOnly(); SuFButton();
    }
}
