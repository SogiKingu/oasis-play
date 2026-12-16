// The setup and Settings with a controller, next to the mouse and keyboard (same as Windows installer/PadNav.ps1):
//   D-pad or left stick : the highlight (an amber ring) moves to the next button, box or choice that way (held: it keeps going)
//   ✕ / A (south)       : presses it (a section tile, a button, a tick box; a list opens, then up / down pick a line and ✕ / A keeps it)
//                         a box to write in: the highlight goes on it without going in (no on-screen keyboard pops up on its own);
//                         ✕ / A goes in to write, and ○ / B comes out again
//   ○ / B (east)        : back: closes an open list or a small window, or presses the window's own "Back" / "Close" / "Back to games"
//   L1 / R1             : scrolls the page up / down
// The code pad (PlayersPage.CodePad) takes the controller's buttons as its numbers instead, like "Who are you?" (✕ 1, ○ 2, □ 3, △ 4,
// ↑ 5 ↓ 6 ← 7 → 8), L1 deletes one and Select cancels. "Try your controller": every button is tried there, ○ / B held 2 seconds closes it.
// It acts only while one of this program's windows is in front, and only on the controller.
// A button that opens the desktop's own file or folder picker (Browse…, Choose the file…) pressed with the controller: NoPicker shows a
// small window instead (that picker is another program, the controller can't move in it): folders and files are picked with the mouse or
// touch, on a Steam Deck in Desktop Mode. They are rarely changed; what is changed while playing (sound, picture, games) needs none.
// Test: OASIS_PADNAV_SCRIPT=<a file of presses, one per line: up/down/left/right/a/b/l1/r1/select, "wait <seconds>"> is played instead of a
// controller; each press and where the highlight is after it go to OASIS_PADNAV_LOG.
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace OasisPlay.Setup;

public static class PadNav
{
    /// the main window's Back / Close / Back to games (SettingsView)
    public static Button? Back;
    /// "Try your controller" reads the pads itself while it is open
    public static bool Hold;
    /// the code pad's numbers and its "Delete one" (PlayersPage.CodePad puts this in its window's Tag)
    public record CodeKeys(Action<int> Press, Action Delete);

    static DispatcherTimer? timer;
    static bool ready;
    static Queue<string>? test;
    static DateTime testAt, countAt, repeatAt, bAt = DateTime.MinValue;
    static string held = "";
    static readonly string log = Environment.GetEnvironmentVariable("OASIS_PADNAV_LOG") ?? "";
    static Border? ring; static Control? ringOn; static DateTime lastUse = DateTime.MinValue;
    static ComboBox? openCombo; static int comboWas = -1;
    /// a box to write in that the highlight is on without being in it (it has no focus, so no on-screen keyboard)
    static TextBox? field;

    static bool IsField(object? e) => e is TextBox { IsReadOnly: false };
    /// the highlight on a box to write in, from outside: the focus goes to the window itself (the on-screen keyboard goes away with it)
    static void Park(Window w, TextBox t) { field = t; w.FocusManager?.ClearFocus(); if (Focused(w) != null) w.Focus(); Show(t); }
    /// what the highlight is on: the box to write in it waits on, else what has the focus
    static InputElement? Current(Window w)
    {
        if (field != null && field.IsEffectivelyVisible && TopLevel.GetTopLevel(field) == w && Focused(w) == null) return field;
        field = null; return Focused(w);
    }
    static bool Go(Window w, InputElement e) { if (e is TextBox t && IsField(t)) { Park(w, t); return true; } field = null; return e.Focus(NavigationMethod.Directional); }

    public static bool Running => ready && test == null && Pads.Ok;
    /// Settings inside the games window: the games read the controllers while Settings are hidden (one reader at a time)
    public static bool Paused;

    /// the games window: the controllers are open already (the games read them), so they are not opened again here
    public static void StartShared() { if (timer != null) return; ready = true; Start(); }
    /// a press from elsewhere (the games window's keys and its tests), as if from the controller
    public static void Feed(Window w, string press) { try { Act(w, press); Log(press + " -> " + Where(w)); } catch (Exception e) { Log("ERROR " + e.Message); } }
    /// the highlight off (Settings hidden in the games window)
    public static void Clear() { Unmark(); field = null; openCombo = null; }
    /// the way the page reads: Settings' own in the games window (the window itself is left to right there)
    static FlowDirection Flow(Window w) => SettingsView.Of(w)?.FlowDirection ?? w.FlowDirection;

    public static void Start()
    {
        if (timer != null) return;
        var f = Environment.GetEnvironmentVariable("OASIS_PADNAV_SCRIPT");
        if (!string.IsNullOrEmpty(f) && File.Exists(f)) test = new Queue<string>(File.ReadAllLines(f).Select(l => l.Trim()).Where(l => l != ""));
        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        timer.Tick += (_, _) => { try { Step(); } catch (Exception e) { Log("ERROR " + e.Message); } };
        timer.Start();
    }
    /// after "Try your controller" closed the pads: open them again
    public static void Restart() { if (ready && test == null) { Pads.Shutdown(); Pads.Init(); } }

    static void Log(string s) { if (log != "") try { File.AppendAllText(log, s + "\n"); } catch { } }

    static Window? Front() => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Windows.FirstOrDefault(w => w.IsActive);

    static void Step()
    {
        var now = DateTime.Now;
        if (!ready)
        {
            ready = true;
            if (test == null && Pads.Init() != null) { timer!.Stop(); return; }
        }
        if (Hold || Paused) return;
        string press = "";
        if (test != null)
        {
            if (now < testAt || test.Count == 0) return;
            var l = test.Dequeue(); testAt = now.AddMilliseconds(500);
            if (l.StartsWith("wait ")) { testAt = now.AddSeconds(double.Parse(l[5..], System.Globalization.CultureInfo.InvariantCulture)); return; }
            press = l;
        }
        else
        {
            // a controller plugged in or out: found again (every 2 seconds)
            if (now > countAt) { countAt = now.AddSeconds(2); if (Pads.Connected() != Pads.List.Count) { Pads.Shutdown(); Pads.Init(); } }
            if (Pads.List.Count == 0) return;
            var fw = Front();
            if (fw?.Tag is "oasis-padtest")
            {
                Pads.Poll();
                if (Pads.AnyHeld(Pads.East)) { if (bAt == DateTime.MinValue) bAt = now; else if ((now - bAt).TotalSeconds >= 2) { bAt = DateTime.MinValue; fw.Close(); } } else bAt = DateTime.MinValue;
                return;
            }
            int hit = Pads.Poll(), b = hit >= 0 ? hit % 100 : -1;
            press = b switch { Pads.South => "a", Pads.East => "b", Pads.West => "x", Pads.North => "y", Pads.Back => "select", Pads.Start => "start", Pads.L1 => "l1", Pads.R1 => "r1", _ => "" };
            // directions: the D-pad or the left stick, held = again after a moment, then quicker
            string dir = Pads.AnyHeld(Pads.Up) || Pads.AxisMin(1) < -20000 ? "up" : Pads.AnyHeld(Pads.Down) || Pads.AxisMax(1) > 20000 ? "down"
                       : Pads.AnyHeld(Pads.Left) || Pads.AxisMin(0) < -20000 ? "left" : Pads.AnyHeld(Pads.Right) || Pads.AxisMax(0) > 20000 ? "right" : "";
            if (dir != held) { held = dir; if (dir != "") repeatAt = now.AddMilliseconds(420); }
            else if (dir != "" && now >= repeatAt) repeatAt = now.AddMilliseconds(110);
            else dir = "";
            if (press == "") press = dir;
            if (press != "") SettingsView.KeysLast = false;   // (the controller used: its buttons in Settings' bar again)
        }
        if (press == "") { KeepRing(); return; }
        var w = Front(); if (w == null) return;
        if (w.Tag is CodeKeys ck)
        {
            int n = press switch { "a" => 1, "b" => 2, "x" => 3, "y" => 4, "up" => 5, "down" => 6, "left" => 7, "right" => 8, _ => 0 };
            if (n > 0) ck.Press(n); else if (press == "l1") ck.Delete(); else if (press == "select") w.Close();
        }
        else Act(w, press);
        Log(press + " -> " + Where(w));
    }

    static InputElement? Focused(Window w) => w.FocusManager?.GetFocusedElement() as InputElement is { } f && f != w && f.IsVisible ? f : null;

    /// what can take the highlight: the clickable boxes too (the Settings sections, the setup's system tiles), not the scrolling areas
    static void Prepare(Window w)
    {
        foreach (var v in w.GetVisualDescendants())
        {
            if (v is Border b && b.Tag is Action && !b.Focusable && b.IsEffectivelyEnabled) b.Focusable = true;
            if (v is ScrollViewer sv && sv.Focusable) sv.Focusable = false;
        }
    }
    /// the first thing on the page as it is seen: the highest one in view (then the one nearer the start of the line), so a page that opens
    /// starts at its top and not at the bar of buttons under it
    static bool First(Window w)
    {
        Prepare(w);
        InputElement? best = null; double by = double.MaxValue, bx = double.MaxValue;
        foreach (var e in w.GetVisualDescendants().OfType<InputElement>())
        {
            if (!e.Focusable || !e.IsEffectivelyVisible || !e.IsEffectivelyEnabled || e is ScrollViewer || (e as StyledElement)?.TemplatedParent != null || !KeyboardNavigation.GetIsTabStop(e)) continue;
            if (e.TranslatePoint(new Point(0, 0), w) is not { } p || p.Y < -1 || p.Y > w.Bounds.Height) continue;
            if (e.FindAncestorOfType<ScrollViewer>() is { } sv && e.TranslatePoint(new Point(0, 0), sv) is { } q && (q.Y < -1 || q.Y > sv.Viewport.Height - 4)) continue;
            double x = Flow(w) == FlowDirection.RightToLeft ? -(p.X + e.Bounds.Width) : p.X;
            if (p.Y < by - 4 || (Math.Abs(p.Y - by) <= 4 && x < bx)) { best = e; by = p.Y; bx = x; }
        }
        if (best != null) return Go(w, best);
        return KeyboardNavigationHandler.GetNext(w, NavigationDirection.Next) is InputElement ie && Go(w, ie);
    }

    static void Show(Control? c)
    {
        lastUse = DateTime.Now;
        if (c == ringOn && ring != null && ring.IsAttachedToVisualTree()) return;
        Unmark();
        if (c == null || c is Window) return;
        // (round as what it is around: a pill's ring is a pill, a box's has the box's corners)
        double r = c is Border cb ? cb.CornerRadius.TopLeft : c is TemplatedControl tc ? tc.CornerRadius.TopLeft : 5;
        r = Math.Min(Math.Max(r, 5), Math.Max(c.Bounds.Height, 10) / 2);
        // (the one focus ring of every screen: Design.cs Ds.RingBorder, the sand line a little outside with its soft glow)
        ring = Ds.RingBorder(r, Ui.Day);
        // (not cut to the thing it is around: it sits just outside it, so cut it showed only as a dot in one corner)
        AdornerLayer.SetIsClipEnabled(ring, false);
        try { AdornerLayer.SetAdorner(c, ring); ringOn = c; } catch { ring = null; }
        c.BringIntoView();
    }
    /// the keyboard's Tab put the focus on c: the same ring as the controller's highlight (App.cs; the theme's own focus line is off)
    public static void ShowFor(Control c) { try { Show(c); } catch (Exception e) { Log("ERROR " + e.Message); } }
    static void Unmark() { if (ringOn != null) try { AdornerLayer.SetAdorner(ringOn, null); } catch { } ring = null; ringOn = null; }
    static void KeepRing()
    {
        if (ringOn == null && (DateTime.Now - lastUse).TotalSeconds > 60) return;
        var w = Front(); if (w == null) return;
        var f = Current(w) as Control;
        if (f != ringOn || (ringOn != null && !ringOn.IsAttachedToVisualTree())) { if (f != null) Show(f); else Unmark(); }
    }

    static string Where(Window w)
    {
        var f = w.FocusManager?.GetFocusedElement() as Control;
        if (openCombo != null) return $"ComboBox (open) '{openCombo.SelectedItem}'";
        if (f == null && field != null) return $"field (not in it) '{field.Text}' in '{w.Title}'";
        if (f == null) return "(nothing)";
        string text = f is ContentControl { Content: string s } ? s : string.Join(" ", f.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").Where(t => t.Length > 1).Take(2));
        // (where it is on the screen, its middle in window pixels: the test log shows which way the highlight went)
        var at = f.TranslatePoint(new Point(f.Bounds.Width / 2, f.Bounds.Height / 2), w) is { } p ? $" at x={p.X:0} y={p.Y:0}" : "";
        return $"{f.GetType().Name} '{text.Replace("\n", " ")}'{at} in '{w.Title}'";
    }

    static DateTime padClick;
    /// pressed with the controller just now: the desktop's file / folder picker can't be used with it, so a small window says so instead (true: don't open it)
    public static async Task<bool> NoPicker(Window owner)
    {
        if ((DateTime.Now - padClick).TotalSeconds > 2) return false;
        padClick = default;
        string Tr(string ar, string en) => Lang.En ? en : ar;
        var d = new Window { Title = "Oasis Play", Width = 500, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, FontSize = 16, Background = SettingsView.ShPanel };
        var sp = new StackPanel { Margin = new Thickness(22, 18) }; d.Content = sp;
        sp.Children.Add(new TextBlock { Text = Tr("اختيار مجلد أو ملف يحتاج ماوس", "Picking a folder or a file needs a mouse"), FontSize = 19, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        sp.Children.Add(new TextBlock { Text = Tr("نافذة الاختيار من النظام نفسه، ويد التحكم ما تتحرك فيها. اضغط الزر بالماوس أو باللمس، وفي Steam Deck من وضع سطح المكتب (Desktop Mode).\nالإعدادات اللي تحتاجها وأنت تلعب (الصوت والصورة والألعاب) تشتغل كلها بيد التحكم.",
            "The picker belongs to the system, and the controller can't move in it. Press the button with the mouse or touch; on a Steam Deck, in Desktop Mode.\nThe settings you need while playing (sound, picture, games) all work with the controller."), FontSize = 15, Foreground = Ui.B("#C8D6E6"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) });
        var ok = new Button { Content = Tr("تمام", "OK"), Width = 110, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center, Classes = { "main" } }; ok.Click += (_, _) => d.Close(); sp.Children.Add(ok);
        SettingsView.Look(owner, d);
        Ui.Log("picker pressed with the controller: told to use the mouse");
        await d.ShowDialog(owner); return true;
    }
    static void Click(Control c)
    {
        if (c is Button b) { typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(b, null); return; }
        if (c is ListBoxItem li) { li.IsSelected = true; return; }
        if (c.Tag is Action a) { try { a(); } catch (Exception e) { Ui.Log("pad: " + e.Message); } }
    }

    /// after a press that may change the page: something on the new page takes the highlight
    static void Settle(Window w, bool top = false) => Dispatcher.UIThread.Post(() =>
    {
        if (SettingsView.InGames && SettingsView.Of(w) == null) return;   // (the games window: Settings went away, the games have their own highlight)
        var f = Focused(w);
        if (f is TextBox t && IsField(t)) { Park(w, t); return; }   // (a page that put the focus in a box to write in: only the highlight)
        if (!top && f == null && Current(w) is Control c) { Show(c); return; }
        if (top || f == null) First(w);
        Show(Current(w) as Control);
    }, DispatcherPriority.Background);

    static void Act(Window w, string press)
    {
        Prepare(w);
        // an open list: up / down pick a line, ✕ / A keeps it, ○ / B puts back the one before
        if (openCombo != null)
        {
            var cb = openCombo;
            if (!cb.IsDropDownOpen || !cb.IsAttachedToVisualTree()) { openCombo = null; }
            else
            {
                if (press is "up" or "down") { int i = cb.SelectedIndex + (press == "down" ? 1 : -1); if (i >= 0 && i < cb.ItemCount) cb.SelectedIndex = i; }
                else if (press == "a") { cb.IsDropDownOpen = false; openCombo = null; cb.Focus(NavigationMethod.Directional); Show(cb); }
                else if (press == "b") { cb.SelectedIndex = comboWas; cb.IsDropDownOpen = false; openCombo = null; cb.Focus(NavigationMethod.Directional); Show(cb); }
                return;
            }
        }
        var f = Current(w);
        if (f == null)
        {
            if (press == "b") { PressBack(w); return; }
            First(w); Show(Current(w) as Control); return;
        }
        switch (press)
        {
            case "up": case "down": case "left": case "right":
            {
                if (f is Slider sl && press is "left" or "right")
                {
                    double step = sl.SmallChange > 0 ? sl.SmallChange : (sl.Maximum - sl.Minimum) / 20;
                    bool more = (press == "right") != (sl.FlowDirection == FlowDirection.RightToLeft);
                    sl.Value = Math.Clamp(sl.Value + (more ? step : -step), sl.Minimum, sl.Maximum); Show(sl); return;
                }
                // left / right as seen on the screen, in both languages: Avalonia's own Left / Right already go by where things are drawn
                // (a right-to-left page included), so they are not turned round for Arabic (that sent the highlight the other way)
                var d = press == "up" ? NavigationDirection.Up : press == "down" ? NavigationDirection.Down : press == "left" ? NavigationDirection.Left : NavigationDirection.Right;
                var next = KeyboardNavigationHandler.GetNext(f, d) as InputElement;
                if (next == null && press is "up" or "down") next = KeyboardNavigationHandler.GetNext(f, press == "down" ? NavigationDirection.Next : NavigationDirection.Previous) as InputElement;
                if (next != null && next != w && next != f && Go(w, next)) Show(Current(w) as Control);
                else Scroll(f, press == "down" ? 1 : press == "up" ? -1 : 0);
                return;
            }
            case "a":
                if (f is ComboBox combo) { comboWas = combo.SelectedIndex; combo.IsDropDownOpen = true; openCombo = combo; return; }
                if (f is TextBox tb && IsField(tb))
                {
                    // into the box to write in (the on-screen keyboard can come up now); ○ / B comes out again
                    if (Focused(w) != tb) { field = null; tb.Focus(NavigationMethod.Pointer); Show(tb); }
                    return;
                }
                if (f is TextBox) return;   // (one that only shows words)
                if (f is Control c) { padClick = DateTime.Now; Click(c); Settle(w); }
                return;
            case "b":
                if (f is TextBox tx && IsField(tx) && Focused(w) == tx) { Park(w, tx); return; }   // (out of the box written in: the highlight stays on it)
                PressBack(w); return;
            case "l1": case "r1": if (SettingsView.Of(w) is { } sw && sw.ShellStep(press == "r1" ? 1 : -1)) return; Scroll(f, press == "r1" ? 8 : -8); return;   // (Settings' big window: the next / previous section)
        }
    }

    static void Scroll(InputElement from, int lines)
    {
        if (lines == 0) return;
        var sv = (from as Visual)?.FindAncestorOfType<ScrollViewer>(); if (sv == null) return;
        for (int i = 0; i < Math.Abs(lines) * 2; i++) { if (lines > 0) sv.LineDown(); else sv.LineUp(); }
    }

    /// ○ / B: a small window: its cancel button or it closes; the main window: its own Back / Close / Back to games
    static void PressBack(Window w)
    {
        if (Back != null && TopLevel.GetTopLevel(Back) == w)
        {
            if (Back.IsVisible && Back.IsEffectivelyEnabled) { Click(Back); Settle(w, true); }   // (the page before: from its top)
            else if (SettingsView.InGames && SettingsView.Of(w) is { } sv) { sv.Back(); Settle(w, true); }   // (the games window: back a page, or to the games)
            return;
        }
        var cancel = w.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsCancel && b.IsVisible && b.IsEffectivelyEnabled);
        if (cancel != null) { Click(cancel); return; }
        w.Close();
    }
}
