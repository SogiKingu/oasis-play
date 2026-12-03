// Settings ("Oasis Play - Settings"): a home page with the sections, like Windows (installer/Install.ps1, "Settings: a home page").
// Not every page one after another (with the emulators they were 21): each section opens its page(s), "Systems and emulators" lists
// every emulator in a line with its picture, and "Save the changes" is always at the bottom. The first install stays step by step.
// The icons: Font Awesome Free (solid; payload/Tools/GameLauncher/fonts/fa-solid-900.ttf inside the program, CC BY 4.0 / OFL).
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

public partial class SetupWindow
{
    bool hub, inSection; Control? secUp; string secTitle = "";
    StackPanel pHome = null!, pEmus = null!;
    Control? advBtn, langRowCtl;
    readonly List<(JsonNode e, Control page)> emuPages = new();
    record Section(string Key, int Icon, string Name, string Sub, Func<Control[]> Pages);
    List<Section> sections = new();
    static readonly FontFamily IconFont = new("avares://oasis-play/Assets/fa#Font Awesome 7 Free");
    static IBrush OasisTile() => new LinearGradientBrush { StartPoint = Rel(0, 0), EndPoint = Rel(1, 1), GradientStops = { new GradientStop(Color.Parse("#FFC27A"), 0), new GradientStop(Color.Parse("#F39A4C"), 1) } };
    static TextBlock FaIcon(int code, double size, IBrush fg) => new() { Text = char.ConvertFromUtf32(code), FontFamily = IconFont, FontWeight = FontWeight.Black, FontSize = size, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };

    void BuildHub()
    {
        hub = true; BuildPages();
        // something going wrong in a click must not close Settings: it says so and stays open
        Dispatcher.UIThread.UnhandledException += (_, e) => { e.Handled = true; HubError(e.Exception); };
        pHome = Page(); titles[pHome] = Tr("الإعدادات", "Settings");
        Text(pHome, Tr("الإعدادات", "Settings"), 28, White, true, "0,0,0,2");
        Text(pHome, Tr("اختار وش تبي تغيّر. التغييرات تنحفظ لما تضغط \"احفظ التغييرات\" تحت.", "Pick what you want to change. The changes are kept when you press \"Save the changes\" below."), 15, Gray, false, "0,0,0,14");
        var grid = new UniformGrid { Columns = 2 }; pHome.Children.Add(grid);
        sections = new()
        {
            new("players", 0xf0c0, Tr("اللاعبين", "Players"), Tr("الحسابات والرموز، وقت لعب الأطفال، حسابات الأونلاين", "Accounts and codes, children's play time, online accounts"), () => new[] { pPlayers! }),
            new("emus", 0xf5fd, Tr("الأجهزة والمحاكيات", "Systems and emulators"), Tr("أجهزتك وإعدادات محاكياتها، والمجلدات", "Your systems, their emulators' settings, and the folders"), () => new[] { (Control)pEmus }),
            new("saves", 0xf0c7, Tr("السيفات والنسخ الاحتياطية", "Saves and backup"), Tr("وين تنحفظ السيفات، والنسخة الاحتياطية الكاملة", "Where the saves go, and the full backup"), () => new[] { pSaves, pBackup! }),
            new("play", 0xf085, Tr("اللعب", "Playing"), Tr("الجودة وشكل الصورة، وزر القائمة والاختصارات، وجرّب يدك", "The quality and the picture, the menu button and shortcuts, and try your controller"), () => { BuildPages(); return pages.Contains(pLook) ? new[] { pPc, pLook, pPad } : new[] { pPc, pPad }; }),
            new("extras", 0xf12e, Tr("إضافات", "Extras"), Tr("الإنجازات، عدّاد الإطارات، Steam، والصور والمعلومات", "Achievements, the frame counter, Steam, pictures and game info"), () => new[] { pExtras }),
            new("repair", 0xf7d9, Tr("افحص وصلّح", "Check and fix"), Tr("يتأكد إن كل شي سليم، ويرجّع الناقص بضغطة", "Makes sure everything is fine, and puts back what is missing with one press"), () => new[] { pRepair! }),
        };
        foreach (var s in sections)
        {
            var bd = new Border { CornerRadius = new CornerRadius(10), Background = Box, BorderBrush = Dim, BorderThickness = new Thickness(1), Padding = T("14,12,14,12"), Margin = T("6"), Cursor = new Cursor(StandardCursorType.Hand) };
            var dp = new DockPanel(); bd.Child = dp;
            var ib = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(12), Background = OasisTile(), Margin = T("0,0,12,0"), VerticalAlignment = VerticalAlignment.Center, Child = FaIcon(s.Icon, 22, Dark) };
            DockPanel.SetDock(ib, Dock.Left); dp.Children.Add(ib);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
            Text(tx, s.Name, 18, White, true, "0"); Text(tx, s.Sub, 13, Gray, false, "0,3,0,0");
            Clickable(bd, () => OpenHub(s)); grid.Children.Add(bd);
        }
        // the language and ES-DE with full control: at the bottom of the home page
        foreach (var el in new[] { langRowCtl, advBtn }) if (el != null) { Detach(el); pHome.Children.Add(el); }
        if (advBtn != null) advBtn.HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        pEmus = Page(); titles[pEmus] = Tr("الأجهزة والمحاكيات", "Systems and emulators");
    }

    // a tile or a line: the border lights up under the mouse, a click opens it (the action also rides in Tag, for the settings test)
    void Clickable(Border bd, Action open)
    {
        bd.Tag = open;
        bd.PointerEntered += (_, _) => bd.BorderBrush = Amber; bd.PointerExited += (_, _) => bd.BorderBrush = Dim;
        bd.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == MouseButton.Left) Guard(open); };
    }
    void Guard(Action a) { try { a(); } catch (Exception x) { HubError(x); } }
    async Task GuardAsync(Func<Task> a) { try { await a(); } catch (Exception x) { HubError(x); } }
    void HubError(Exception x)
    {
        Ui.Log("settings: " + x);
        if (Walking) { WalkLog?.Invoke("ERROR " + x.Message + " | " + x.StackTrace?.Split('\n').FirstOrDefault()?.Trim()); return; }
        _ = Msg(Tr("صار خطأ، والإعدادات باقية مفتوحة:\n", "Something went wrong; Settings stay open:\n") + x.Message, "Oasis Play");
    }
    static void Detach(Control c)
    {
        switch (c.Parent) { case Panel p: p.Children.Remove(c); break; case ContentControl cc: cc.Content = null; break; case Decorator d: d.Child = null; break; }
    }

    // a section's pages, one under the other ($up: the page "back" goes to; the home page when null)
    void OpenSection(string title, Control[] pgs, Control? up)
    {
        var box = new StackPanel();
        foreach (var pg in pgs) { Detach(pg); box.Children.Add(pg); }
        sv.Content = box; sv.Offset = default; inSection = true; secUp = up; secTitle = title; UpdateHubBar();
        if (pgs.Contains(pSaves) && !saveChecksRunning) ShowSaveChecks();   // checked when it opens
    }
    void OpenHub(Section s) { if (s.Key == "emus") ShowEmus(); else OpenSection(s.Name, s.Pages(), null); }
    // a page by itself (the test hooks: --page players / backup / emu:<name> ...): the section it is in
    void OpenFor(Control pg)
    {
        if (pg == pWelcome) { ShowHome(); return; }
        if (pg == pSys) { OpenSys(); return; }
        if (pg == pWhere) { OpenFolders(); return; }
        if (pg == pPc || pg == pLook || pg == pPad) { OpenHub(sections.First(s => s.Key == "play")); return; }
        var sec = sections.FirstOrDefault(s => s.Key is not ("play" or "emus") && s.Pages().Contains(pg));
        if (sec != null) OpenHub(sec); else OpenSection(titles.GetValueOrDefault(pg, ""), new[] { pg }, pEmus);
    }
    // two lines of "Systems and emulators" ("back" goes to the list)
    void OpenSys() => OpenSection(Tr("الأجهزة", "Systems"), new[] { pSys }, pEmus);
    void OpenFolders() => OpenSection(Tr("المجلدات", "Folders"), new[] { pWhere }, pEmus);
    void ShowHome() { Detach(pHome); sv.Content = pHome; sv.Offset = default; inSection = false; UpdateHubBar(); }
    void HubBack() { if (!inSection) Close(); else if (secUp == pEmus) ShowEmus(); else ShowHome(); }
    void UpdateHubBar()
    {
        steps.IsVisible = false;
        stepText.Text = (inSection ? Tr($"الإعدادات  ›  {secTitle}", $"Settings  ›  {secTitle}") : Tr("الإعدادات", "Settings")) + L;
        if (!running && !finished)
        {
            next.Content = Tr("احفظ التغييرات", "Save the changes"); back.IsEnabled = true;
            back.Content = !inSection ? Tr("سكّر", "Close") : secUp != null ? Tr($"→  {titles[secUp]}", $"←  {titles[secUp]}") : Tr("→  الإعدادات", "←  Settings");
        }
        next.Width = 190; back.Width = 200;
    }

    // "Systems and emulators": the systems picked, then every emulator in a line (its picture, its systems, its files there or missing)
    void ShowEmus()
    {
        BuildPages(); pEmus.Children.Clear();
        Text(pEmus, Tr("الأجهزة والمحاكيات", "Systems and emulators"), 26, White, true, "0,0,0,2");
        Text(pEmus, Tr("اضغط على أي محاكي تشوف إعداداته وملفاته وألعابه.", "Press an emulator to see its settings, files and games."), 15, Gray, false, "0,0,0,14");
        var ids = Chosen();
        EmuLine(Tr("الأجهزة اللي عندك", "Your systems"), Tr($"{ids.Count} جهاز مختار. اضغط تضيف أو تشيل.", $"{ids.Count} chosen. Press to add or remove."), "", false, null, OpenSys);
        EmuLine(Tr("المجلدات", "Folders"), Tr("مكان البرنامج والألعاب والبايوس", "Where the program, the games and the BIOS are"), "", false, null, OpenFolders, 0xf07c);
        foreach (var (e, pg) in emuPages)
        {
            string id = (string)e["id"]!;
            var sys = string.Join(Tr("، ", ", "), e["systems"]!.AsArray().Where(s => ids.Contains((string)s!["id"]!)).Select(s => (string)s!["name"]!));
            var files = e["files"]!.AsArray().Select(f => f!).ToList();
            var miss = files.Where(f => (bool?)f["required"] == true && (f["system"] == null || ids.Contains((string)f["system"]!)) && !Have().ContainsKey((string)f["id"]!) && !(found.TryGetValue((string)f["id"]!, out var h) && h.Count > 0)).Select(f => (string)f["label"]!).ToList();
            var state = miss.Count > 0 ? Tr("! ناقص: ", "! Missing: ") + string.Join(Tr("، ", ", "), miss) : files.Count > 0 ? Tr("✓ ملفاته موجودة", "✓ Its files are here") : "";
            var page = pg; EmuLine((string)e["name"]!, sys, state, miss.Count > 0, $"emus/{(id.StartsWith("RA-") ? "RetroArch" : id)}.png", () => OpenSection(titles[page], new[] { page }, pEmus));
        }
        Detach(pEmus); sv.Content = pEmus; sv.Offset = default; inSection = true; secUp = null; secTitle = titles[pEmus]; UpdateHubBar();
    }
    void EmuLine(string title, string sub, string state, bool warn, string? logo, Action open, int icon = 0xf5fd)
    {
        var bd = new Border { CornerRadius = new CornerRadius(8), Background = Box, BorderBrush = Dim, BorderThickness = new Thickness(1), Padding = T("12,7,14,7"), Margin = T("0,0,0,6"), Cursor = new Cursor(StandardCursorType.Hand) };
        var dp = new DockPanel(); bd.Child = dp;
        var lg = new Border { Width = 40, Height = 40, Margin = T("0,0,12,0"), VerticalAlignment = VerticalAlignment.Center };
        if (logo != null && HasPic(logo)) lg.Child = new Image { Source = Pic(logo), Stretch = Stretch.Uniform };
        else { lg.CornerRadius = new CornerRadius(10); lg.Background = OasisTile(); lg.Child = FaIcon(icon, 18, Dark); }
        DockPanel.SetDock(lg, Dock.Left); dp.Children.Add(lg);
        var ar = FaIcon(Lang.En ? 0xf054 : 0xf053, 14, Gray); DockPanel.SetDock(ar, Dock.Right); dp.Children.Add(ar);
        if (state != "") { var st = new TextBlock { Text = state + L, FontSize = 13, Margin = T("0,0,14,0"), VerticalAlignment = VerticalAlignment.Center, Foreground = warn ? Amber : Green }; DockPanel.SetDock(st, Dock.Right); dp.Children.Add(st); }
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(sp);
        Text(sp, title, 17, White, true, "0"); if (sub != "") Text(sp, sub, 13, Gray, false, "0,2,0,0");
        Clickable(bd, open); pEmus.Children.Add(bd);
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
                else if (sections.FirstOrDefault(s => s.Key is not ("play" or "emus") && s.Pages().Contains(pg)) is { } sec) OpenHub(sec);
                return;
            }
        BuildPages(); at = pages.IndexOf(pEnd); ShowPage();   // the last page: what is saved, then its progress
        inSection = true; secUp = null; secTitle = titles[pEnd]; UpdateHubBar(); back.IsEnabled = false;
        await Install();
    }

    // ================= the language switch: the window opens again in the other language, for the same person (no code again) and in the same place
    static string UnlockFile => Path.Combine(Path.GetTempPath(), $"oasis-settings-unlocked-{Environment.UserName}.txt");
    void KeepUnlocked() { try { File.WriteAllText(UnlockFile, $"{Position.X},{Position.Y}"); } catch { } }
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
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (startAt is { } p) { Position = p; startAt = null; }
    }

    // ================= the settings test (settings --walk <log> [--walk-save]): every section and every emulator page opened, and in each one
    // every box turned on and back, every choice picked and put back, every list moved and back, every button pressed (as a person does with
    // the mouse). A window it opens is closed after a moment, like Cancel; pickers are "cancelled" and the internet is off (Net.Offline).
    // Each step goes to the log; an error is an "ERROR" line. --walk-save: then a real save, and "DONE". Emulators a button opened are the
    // test's to close (the VM script does it).
    public static bool Walking;
    static Action<string>? WalkLog;
    async Task Walk(string log, bool save)
    {
        Walking = true; Net.Offline = true;
        File.WriteAllText(log, ""); void W(string s) { try { File.AppendAllText(log, s + "\n"); } catch { } } WalkLog = W;
        var closer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        closer.Tick += (_, _) => { foreach (var w in OwnedWindows.ToList()) { W($"    window opened: '{w.Title}' (closed)"); try { w.Close(); } catch { } } };
        closer.Start();
        var skip = new HashSet<Control> { next, back }; if (advBtn != null) skip.Add(advBtn);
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
            await Task.Delay(800);
            foreach (var s in sections.Where(s => s.Key != "emus"))
            {
                OpenHub(s); W("== " + stepText.Text.Replace(L, "")); await Task.Delay(500); await PressAll(); HubBack(); W("  back: " + stepText.Text.Replace(L, "")); await Task.Delay(400);
            }
            ShowEmus(); W("== " + stepText.Text.Replace(L, ""));
            var lines = pEmus.Children.OfType<Border>().ToList();
            for (int i = 0; i < lines.Count; i++)
            {
                ShowEmus(); var row = pEmus.Children.OfType<Border>().ElementAt(i); ((Action)row.Tag!)(); W("== " + stepText.Text.Replace(L, "")); await Task.Delay(500);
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
        closer.Tick += (_, _) => { foreach (var w in OwnedWindows.ToList()) { W($"    message: '{w.Title}' (closed)"); try { w.Close(); } catch { } } };
        closer.Start();
        int last = -1, tries = 0; bool backDone = false;
        await Task.Delay(1500);
        try
        {
            while (true)
            {
                if (pages[at] == pEnd) { W("last page: " + stepText.Text.Replace(L, "") + " | button: " + next.Content); W("summary: " + summary.Text?.Replace(L, "").Replace(Environment.NewLine, " / ")); break; }
                if (at == last) { if (++tries > 15) { W("ERROR stuck on: " + stepText.Text.Replace(L, "")); break; } }
                else { tries = 0; W("page: " + stepText.Text.Replace(L, "")); }
                if (at == 3 && !backDone) { backDone = true; back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); W("  back: " + stepText.Text.Replace(L, "")); last = -1; await Task.Delay(800); continue; }
                last = at; next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Task.Delay(1000);
            }
        }
        catch (Exception x) { W("ERROR " + x); }
        W("DONE"); closer.Stop(); Close();
    }
}
