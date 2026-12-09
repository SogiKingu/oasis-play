// Before a game, like the Windows launcher (Launch.ps1):
//   "Which version?"  when "<game> - AR" (translated) or "<game> - Mod" (modded), or the same game from another region, sits next to the game (ES-DE shows only the game itself)
//   "Who's playing?"  with 2 or more pads: each player presses a button in turn, ✕ / Options plays, ○ undoes, Select starts over
// Full-screen, black, English on top and Arabic under it (smaller), the pad's own button pictures.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay;

public static class Pickers
{
    static Window Screen()
    {
        var w = new Window { Background = Brushes.Black, FontFamily = Ui.Font, SystemDecorations = SystemDecorations.None, WindowState = WindowState.FullScreen, Topmost = true, CanResize = false, Title = "Oasis Play" };
        w.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.None);
        return w;
    }
    /// English, then Arabic under it at 0.7 of the size; ✕ ○ ▣ ☰ become button pictures
    static StackPanel Bi(string en, string ar, double size, IBrush fg, bool bold = false, double arScale = 0.7, HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var sp = new StackPanel { HorizontalAlignment = align };
        var a = Prompts.Rich(en, size, fg, false); a.HorizontalAlignment = align; sp.Children.Add(a);
        if (!Lang.En && ar != en) { var b = Prompts.Rich(ar, size * arScale, fg, true); b.HorizontalAlignment = align; sp.Children.Add(b); }   // English: no Arabic line under it (nor when both say the same: a player's name)
        if (bold) foreach (var t in sp.GetLogicalDescendants().OfType<TextBlock>()) t.FontWeight = FontWeight.Bold;
        return sp;
    }

    /// a short notice at the top of the screen over the game, not taking the focus (like Windows Notice: e.g. play time almost over)
    public static void Notice(string en, string ar, int ms)
    {
        try
        {
            var w = new Window { Background = Ui.B("#12203A"), FontFamily = Ui.Font, SystemDecorations = SystemDecorations.None, Topmost = true, CanResize = false, ShowActivated = false, ShowInTaskbar = false, Title = "Oasis Play",
                SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = WindowStartupLocation.Manual, BorderBrush = Ui.B("#5FE0D2"), BorderThickness = new Thickness(4) };
            var sp = Bi(en, ar, 34, Brushes.White, true, 0.9); sp.Margin = new Thickness(40, 18); w.Content = sp;
            w.Opened += (_, _) => { var s = w.Screens.Primary?.Bounds ?? new PixelRect(0, 0, 1920, 1080); var sc = w.Screens.Primary?.Scaling ?? 1; w.Position = new PixelPoint(s.X + (int)((s.Width - w.Bounds.Width * sc) / 2), s.Y + (int)(s.Height * 0.04)); };
            w.Show();
            DispatcherTimer.RunOnce(() => w.Close(), TimeSpan.FromMilliseconds(ms));
            Test(w, "notice");
        }
        catch (Exception x) { Ui.Log("notice: " + x.Message); }
    }

    // ---------------- which version
    /// the other versions of a game next to it: (file, English, Arabic), the game itself first
    public static List<(string file, string en, string ar)> Versions(string rom)
    {
        // the same game from other regions (Setup/Regions.cs: ES-DE shows one of them): a row each, this one first
        var l = Setup.Regions.Copies(rom, Setup.Regions.Exts(rom)); if (l.Count == 0) l.Add((rom, "Original", "الأصلية"));
        var dir = Path.GetDirectoryName(rom)!; var name = Path.GetFileNameWithoutExtension(rom);
        foreach (var (suffix, en, ar) in new[] { (" - AR", "Translated", "مترجمة"), (" - Mod", "Modded", "معدّلة") })
            foreach (var x in new[] { ".m3u", ".cue", Path.GetExtension(rom), ".chd", ".iso", ".pbp" })   // a .cue first: its .bin may sit next to an older copy
            { var q = Path.Combine(dir, name + suffix + x); if (File.Exists(q)) { l.Add((q, en, ar)); break; } }
        return l;
    }
    /// the mouse on a picker's rows: pointing selects one, a click chooses it (a player with no controller)
    static void Mouse(List<Border> rows, Action<int> point, Action<int> click)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            int k = i;
            rows[k].PointerEntered += (_, _) => point(k);
            rows[k].PointerPressed += (_, e) => { e.Handled = true; click(k); };
        }
    }
    /// a choice on the controller (titled "Which version?" unless another title is given: "Online", "Who are you?")
    public static void PickVersion(List<(string file, string en, string ar)> v, Action<int> done, string titleEn = "Which version?", string titleAr = "أي نسخة؟")
    {
        var w = Screen(); int sel = 0; bool closed = false;
        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Width = 900 };
        root.Children.Add(Bi(titleEn, titleAr, 64, Brushes.White, true)); ((Control)root.Children[0]).Margin = new Thickness(0, 0, 0, 40);
        var rows = new List<Border>();
        foreach (var (_, en, ar) in v)
        {
            var b = new Border { CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 8), Padding = new Thickness(28, 18), Child = Bi(en, ar, 40, Brushes.White, true) };
            rows.Add(b); root.Children.Add(b);
        }
        var hint = Bi("✕ = Play        ○ = Back", "✕ = العب        ○ = رجوع", 26, Brushes.DimGray, false, 0.9); hint.Margin = new Thickness(0, 40, 0, 0); root.Children.Add(hint);
        w.Content = root;
        void Paint() { for (int i = 0; i < rows.Count; i++) { rows[i].Background = new SolidColorBrush(i == sel ? Color.FromRgb(0, 112, 204) : Color.FromRgb(34, 34, 40)); } }
        Paint();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(int r) { if (closed) return; closed = true; t.Stop(); w.Close(); Ui.Log("version picker: " + (r < 0 ? "back" : v[r].en)); done(r); }
        t.Tick += (_, _) =>
        {
            int hit = Pads.Poll(); if (hit < 0) return; int btn = hit % 100;
            if (btn is Pads.Up) { sel = (sel + rows.Count - 1) % rows.Count; Paint(); }
            else if (btn is Pads.Down) { sel = (sel + 1) % rows.Count; Paint(); }
            else if (btn is Pads.South or Pads.Start) Finish(sel);
            else if (btn is Pads.East) Finish(-1);
        };
        w.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Up) { sel = (sel + rows.Count - 1) % rows.Count; Paint(); } else if (e.Key == Avalonia.Input.Key.Down) { sel = (sel + 1) % rows.Count; Paint(); } else if (e.Key is Avalonia.Input.Key.Enter or Avalonia.Input.Key.Space) Finish(sel); else if (e.Key is Avalonia.Input.Key.Escape or Avalonia.Input.Key.Back) Finish(-1); };
        Mouse(rows, i => { sel = i; Paint(); }, Finish);
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); w.Activate();
        Test(w, "version");
    }

    /// a question before a game starts (e.g. its BIOS is missing), like Windows InGameMenu.Ask: what it is about in gold on top,
    /// then the choices, with the selected one's hint (English, Arabic) under them. done gets the choice, or -1 for ○ (back).
    public static void Ask(string titleEn, string titleAr, string infoEn, string infoAr, (string en, string ar, string hintEn, string hintAr)[] opts, Action<int> done)
    {
        var w = Screen(); int sel = 0; bool closed = false;
        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Width = 1100 };
        root.Children.Add(Bi(titleEn, titleAr, 64, Brushes.White, true)); ((Control)root.Children[0]).Margin = new Thickness(0, 0, 0, 16);
        var info = Bi(infoEn, infoAr, 40, Ui.B("#5FE0D2"), true, 0.9); info.Margin = new Thickness(0, 0, 0, 32); root.Children.Add(info);
        var rows = new List<Border>();
        foreach (var o in opts)
        {
            var b = new Border { CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 8), Padding = new Thickness(28, 18), Child = Bi(o.en, o.ar, 40, Brushes.White, true) };
            rows.Add(b); root.Children.Add(b);
        }
        var hintBox = new Border { CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 24, 0, 0), Padding = new Thickness(28, 16), Background = new SolidColorBrush(Color.FromRgb(40, 44, 56)), MinHeight = 110 };
        root.Children.Add(hintBox);
        var keys = Bi("✕ = Choose        ○ = Back", "✕ = اختيار        ○ = رجوع", 26, Brushes.DimGray, false, 0.9); keys.Margin = new Thickness(0, 32, 0, 0); root.Children.Add(keys);
        w.Content = root;
        void Paint()
        {
            for (int i = 0; i < rows.Count; i++) rows[i].Background = new SolidColorBrush(i == sel ? Color.FromRgb(0, 112, 204) : Color.FromRgb(34, 34, 40));
            hintBox.Child = Bi(opts[sel].hintEn, opts[sel].hintAr, 28, Brushes.LightSkyBlue, false, 1); hintBox.Opacity = opts[sel].hintEn != "" ? 1 : 0;
        }
        Paint();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(int r) { if (closed) return; closed = true; t.Stop(); w.Close(); Ui.Log($"ask ({titleEn}): " + (r < 0 ? "back" : opts[r].en)); done(r); }
        t.Tick += (_, _) =>
        {
            int hit = Pads.Poll(); if (hit < 0) return; int btn = hit % 100;
            if (btn is Pads.Up) { sel = (sel + rows.Count - 1) % rows.Count; Paint(); }
            else if (btn is Pads.Down) { sel = (sel + 1) % rows.Count; Paint(); }
            else if (btn is Pads.South) Finish(sel);
            else if (btn is Pads.East) Finish(-1);
        };
        w.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Up) { sel = (sel + rows.Count - 1) % rows.Count; Paint(); } else if (e.Key == Avalonia.Input.Key.Down) { sel = (sel + 1) % rows.Count; Paint(); } else if (e.Key is Avalonia.Input.Key.Enter or Avalonia.Input.Key.Space) Finish(sel); else if (e.Key is Avalonia.Input.Key.Escape or Avalonia.Input.Key.Back) Finish(-1); };
        Mouse(rows, i => { sel = i; Paint(); }, Finish);
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); w.Activate();
        Test(w, "ask");
    }

    // ---------------- who's playing
    public static void PickPlayers(int max, Action<List<int>> done)
    {
        int n = Math.Min(Pads.List.Count, max); var order = new List<int>(); bool confirm = false, closed = false; var started = DateTime.Now; DateTime? doneAt = null;
        var w = Screen();
        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Width = 900 };
        var title = new ContentControl { Margin = new Thickness(0, 0, 0, 40), HorizontalAlignment = HorizontalAlignment.Center }; root.Children.Add(title);
        string[] colors = { "#2F80ED", "#EB5757", "#27AE60", "#F2C94C" };
        var rows = new List<(Border box, ContentControl state)>();
        for (int i = 0; i < n; i++)
        {
            var g = new DockPanel();
            var label = Bi($"Player {i + 1}", $"اللاعب {i + 1}", 40, Ui.B(colors[i % 4]), true, 0.7, HorizontalAlignment.Left); label.Width = 260; DockPanel.SetDock(label, Dock.Left); g.Children.Add(label);
            var st = new ContentControl { VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(st);
            var b = new Border { CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 8), Padding = new Thickness(28, 18), Child = g };
            root.Children.Add(b); rows.Add((b, st));
        }
        var hint = new ContentControl { Margin = new Thickness(0, 40, 0, 0), HorizontalAlignment = HorizontalAlignment.Center }; root.Children.Add(hint);
        w.Content = root;
        void Refresh()
        {
            title.Content = confirm ? Bi("All set?", "كذا تمام؟", 64, Brushes.White, true) : Bi("Who's playing?", "مين يلعب؟", 64, Brushes.White, true);
            hint.Content = confirm ? Bi("✕ or ☰ = Play        ○ = Back        ▣ = Start over", "✕ أو ☰ = ابدأ اللعب        ○ = تراجع        ▣ = من جديد", 26, Brushes.White, false, 0.9)
                                   : Bi("Each player presses any button, in turn        ○ = Back        ▣ = Start over", "كل لاعب يضغط أي زر بالدور        ○ = تراجع        ▣ = من جديد", 26, Brushes.DimGray, false, 0.9);
            for (int i = 0; i < n; i++)
            {
                var (box, st) = rows[i];
                if (i < order.Count) { st.Content = new TextBlock { Text = "✔  " + Pads.List[order[i]].Name, FontSize = 32, Foreground = Brushes.White }; box.Background = new SolidColorBrush(Color.FromRgb(48, 52, 64)); }
                else if (i == order.Count) { st.Content = Bi("Press any button on your controller…", "اضغط أي زر في يد التحكم…", 32, Brushes.Gray, false, 0.7, HorizontalAlignment.Left); box.Background = new SolidColorBrush(Color.FromRgb(34, 34, 40)); }
                else { st.Content = Bi("Waiting…", "ينتظر…", 32, Brushes.DimGray, false, 0.7, HorizontalAlignment.Left); box.Background = new SolidColorBrush(Color.FromRgb(34, 34, 40)); }
            }
        }
        Refresh();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish() { if (closed) return; closed = true; t.Stop(); w.Close(); var r = order.Count > 0 ? order : new List<int> { 0 }; Ui.Log("players: " + string.Join(" > ", r.Select(i => Pads.List[i].Name))); done(r); }
        t.Tick += (_, _) =>
        {
            if (doneAt != null && DateTime.Now >= doneAt) { Finish(); return; }
            if ((DateTime.Now - started).TotalSeconds > 60) { Finish(); return; }   // nobody pressed: the first pad is player 1
            int hit = Pads.Poll(); if (hit < 0 || doneAt != null) return;
            int pad = hit / 100, btn = hit % 100; bool joined = order.Contains(pad);
            if (btn == Pads.Back) { order.Clear(); confirm = false; Refresh(); return; }                                   // Select: start over
            if (btn == Pads.East && joined) { order.RemoveAt(order.Count - 1); confirm = false; Refresh(); return; }        // ○: undo the last one
            if (confirm)
            {
                if (joined && btn is Pads.South or Pads.Start) { doneAt = DateTime.Now.AddMilliseconds(150); return; }
                if (!joined && order.Count < n) { order.Add(pad); Refresh(); }                                             // a late player joins while there is room
                return;
            }
            if (btn == Pads.Start && joined) { confirm = true; Refresh(); return; }                                         // play with the ones who joined
            if (!joined) { order.Add(pad); if (order.Count == n) confirm = true; Refresh(); }
        };
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); w.Activate();
        Test(w, "players");
    }

    // ---------------- who are you (Settings > Players, "every player has their own saves" on): when Oasis Play opens, before ES-DE
    /// done(true) once a player is chosen (and their code was right), done(false) for back (the last player stays)
    public static void PickWho(Action<bool> done)
    {
        var (own, cur, list) = Players.Load(); var here = list.Where(p => p.where != "online").ToList(); var now = DateTime.Now;
        // a child: the time left today, or that it is over (like Windows)
        string Tag(Player p, bool en)
        {
            var s = p.id == cur ? (en ? "   (now)" : "   (الحين)") : "";
            if (Players.Kind(p) != "child") return s;
            var a = Players.Allowance(p, now);
            return s + (!a.ok ? (a.why == "hours" ? (en ? "   · not play time now" : "   · مو وقت لعبه الحين") : (en ? "   · no time left today" : "   · خلص وقته")) : a.left >= 0 ? (en ? $"   · {Players.Minutes(a.left, true)} left" : $"   · باقي {Players.Minutes(a.left, false)}") : "");
        }
        var items = here.Select(p => ("", p.name + Tag(p, true), p.name + Tag(p, false))).ToList();
        // with a child on this PC someone has to be picked (back would leave a child on the last grown-up's account)
        bool must = Players.HasChild(list);
        void Ask() => PickVersion(items, i =>
        {
            if (i < 0) { if (must) Ask(); else done(false); return; }
            var p = here[i];
            void Keep() { var (o, _, l) = Players.Load(); Players.Save(o, p.id, l); Ui.Log("player: " + p.name); done(true); }
            if (p.code == "") Keep();
            else EnterCode(p.name + "'s code", "رمز " + p.name, presses => Players.CodeHash(p.id, presses) == p.code, ok => { if (ok) Keep(); else Ask(); });
        }, "Who are you?", "مين أنت؟");
        Ask();
    }
    /// a player's code: 4 presses of ✕ ○ ▢ △ and the D-pad, shown as dots; Select starts it again, Start goes back
    public static void EnterCode(string titleEn, string titleAr, Func<string[], bool> check, Action<bool> done)
    {
        var w = Screen(); bool closed = false; var got = new List<string>();
        var names = new Dictionary<int, string> { [Pads.South] = "cross", [Pads.East] = "circle", [Pads.West] = "square", [Pads.North] = "triangle", [Pads.Up] = "up", [Pads.Down] = "down", [Pads.Left] = "left", [Pads.Right] = "right" };
        var root = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Width = 900 };
        root.Children.Add(Bi(titleEn, titleAr, 64, Brushes.White, true)); ((Control)root.Children[0]).Margin = new Thickness(0, 0, 0, 40);
        var dots = new TextBlock { FontSize = 72, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 24) }; root.Children.Add(dots);
        var info = new ContentControl { HorizontalAlignment = HorizontalAlignment.Center }; root.Children.Add(info);
        // the same code is typed as numbers in Settings: each button's number (like Windows)
        var keys = new TextBlock { Text = "✕ 1    ○ 2    ▢ 3    △ 4    ↑ 5    ↓ 6    ← 7    → 8", FontSize = 30, Foreground = Brushes.LightGray, FontFamily = Ui.Font, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 30, 0, 0) }; root.Children.Add(keys);
        var hint = Bi("Select = Start again        Start = Back", "Select = من جديد        Start = رجوع", 26, Brushes.DimGray, false, 0.9); hint.Margin = new Thickness(0, 40, 0, 0); root.Children.Add(hint);
        w.Content = root;
        void Paint(bool wrong = false) { dots.Text = string.Join("  ", Enumerable.Range(0, 4).Select(i => i < got.Count ? "●" : "○")); info.Content = wrong ? Bi("Wrong code. Try again", "الرمز غلط. جرّب مرة ثانية", 32, Ui.B("#5FE0D2")) : Bi("Press your code's buttons", "اضغط أزرار رمزك", 32, Brushes.Gray); }
        Paint();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        void Finish(bool ok) { if (closed) return; closed = true; t.Stop(); w.Close(); done(ok); }
        t.Tick += (_, _) =>
        {
            int hit = Pads.Poll(); if (hit < 0) return; int btn = hit % 100;
            if (btn == Pads.Start) { Finish(false); return; }
            if (btn == Pads.Back) { got.Clear(); Paint(); return; }
            if (!names.TryGetValue(btn, out var n)) return;
            got.Add(n); Paint();
            if (got.Count < 4) return;
            if (check(got.ToArray())) Finish(true); else { got.Clear(); Paint(true); }
        };
        w.Opened += (_, _) => { Pads.Poll(); t.Start(); };
        w.Show(); w.Activate();
        Test(w, "code");
    }

    // OASIS_PICKER_SHOT=<file>: the screen saves a picture of itself (to check the look)
    static void Test(Window w, string what)
    {
        var f = Environment.GetEnvironmentVariable("OASIS_PICKER_SHOT"); if (string.IsNullOrEmpty(f)) return;
        DispatcherTimer.RunOnce(() => { try { Shot.Save(w, f.Replace("{}", what)); } catch (Exception e) { Ui.Log("shot: " + e.Message); } }, TimeSpan.FromMilliseconds(1500));
    }
}
