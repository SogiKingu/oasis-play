// The setup and Settings with a controller, next to the mouse and keyboard (Windows and Linux):
//   D-pad or left stick : the highlight (an amber ring) moves to the next button, box or choice that way (held: it keeps going)
//   ✕ / A (south)       : presses it (a section tile, a button, a tick box; a list opens, then up / down pick a line and ✕ / A keeps it);
//                         a section in Settings' list opens its page and the highlight stays in the list (the arrow toward the page goes in)
//                         a box to write in: the highlight goes on it without going in (no on-screen keyboard pops up on its own);
//                         ✕ / A goes in to write, and ○ / B comes out again. The controller's own keyboard (ScreenKeys.cs) comes up
//                         by itself when what a press opened can't go on without writing: a small window that starts with an empty box
//                         (a new player's name), and a button that says a box is still empty (Write)
//   ○ / B (east)        : back: closes an open list or a small window, or presses the window's own "Back" / "Close" / "Back to games"
//   L1 / R1             : scrolls the page up / down
// The code pad (PlayersPage.CodePad) takes the controller's buttons as its numbers instead, like "Who are you?" (✕ 1, ○ 2, □ 3, △ 4,
// ↑ 5 ↓ 6 ← 7 → 8), L1 deletes one and Select cancels. "Try your controller": every button is tried there, ○ / B held 2 seconds closes it.
// It acts only while one of this program's windows is in front, and only on the controller.
// A button that opens the desktop's own file or folder picker (Browse…, Choose the file…) pressed with the controller (ByPad): that picker is
// another program, the controller can't move in it, so our own opens instead (FilePick.cs).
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
        // (the keyboard on the screen just closed: its dialog takes back what had the focus before, a moment later; the box keeps the highlight)
        if (stay != null && DateTime.Now < stayTill && !SettingsView.KeysLast && stay.IsEffectivelyVisible && TopLevel.GetTopLevel(stay) == w && Focused(w) is { } back && back != stay) Park(w, stay);
        if (field != null && field.IsEffectivelyVisible && TopLevel.GetTopLevel(field) == w && Focused(w) == null) return field;
        field = null; return Focused(w);
    }
    static TextBox? stay; static DateTime stayTill;
    static bool Go(Window w, InputElement e) { stay = null; if (e is TextBox t && IsField(t)) { Park(w, t); return true; } field = null; return e.Focus(NavigationMethod.Directional); }

    public static bool Running => ready && test == null && Pads.Ok;
    /// Settings inside the games window: the games read the controllers while Settings are hidden (one reader at a time)
    public static bool Paused;

    /// the games window: the controllers are open already (the games read them), so they are not opened again here. home: that window,
    /// which takes the controller's presses even when the system does not call it the active one (Steam's Game Mode, a dialog just closed)
    public static void StartShared(Window? home = null) { if (home != null) PadNav.home = home; if (timer != null) return; ready = true; Start(); }
    static Window? home;
    /// a press from elsewhere (the games window's keys and its tests), as if from the controller
    public static void Feed(Window w, string press) { MouseMoved.Mouse = false; marked = null; try { Act(w, press); LogLater(w, press); } catch (Exception e) { Log("ERROR " + e.Message); } }
    /// the test log once the press has settled (a new page laid out, the highlight moved by Settle)
    static void LogLater(Window w, string press) { if (log != "") Dispatcher.UIThread.Post(() => Dispatcher.UIThread.Post(() => Log(press + " -> " + Where(w)), DispatcherPriority.Background), DispatcherPriority.Background); }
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
            if (now < testAt || test.Count == 0) { KeepRing(); return; }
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
            if (dir == "" && SizePanel.On != null) dir = Pads.AxisMax(5) > (held == "r2" ? 8000 : 20000) ? "r2" : Pads.AxisMax(4) > (held == "l2" ? 8000 : 20000) ? "l2" : "";   // (the panel of sizes: L2 smaller, R2 bigger)
            // (held with the stick: let go only under a third of the way, so a stick near the line never presses twice)
            if (dir == "" && held != "" && (held == "up" ? Pads.AxisMin(1) < -12000 : held == "down" ? Pads.AxisMax(1) > 12000 : held == "left" ? Pads.AxisMin(0) < -12000 : held == "right" && Pads.AxisMax(0) > 12000)) dir = held;
            if (dir != held) { held = dir; if (dir != "") repeatAt = now.AddMilliseconds(420); }
            else if (dir != "" && now >= repeatAt) repeatAt = now.AddMilliseconds(110);
            else dir = "";
            if (press == "") press = dir;
            if (press != "") SettingsView.KeysLast = false;   // (the controller used: its buttons in Settings' bar again)
        }
        if (press == "") { KeepRing(); return; }
        MouseMoved.Mouse = false; marked = null;
        if (ScreenKeys.On is { } sk) { sk.Press(press); return; }   // (the keyboard on the screen: ScreenKeys.cs)
        if (FilePick.On is { } fp) { fp.Press(press); return; }   // (a file or a folder chosen: FilePick.cs)
        if (SizePanel.On is { } sz) { sz.Press(press); return; }   // (bigger or smaller: SizePanel.cs)
        var w = Front() ?? (home is { IsVisible: true } hw && SettingsView.Of(hw) != null ? hw : null); if (w == null) return;
        if (w.Tag is CodeKeys ck)
        {
            int n = press switch { "a" => 1, "b" => 2, "x" => 3, "y" => 4, "up" => 5, "down" => 6, "left" => 7, "right" => 8, _ => 0 };
            if (n > 0) ck.Press(n); else if (press == "l1") ck.Delete(); else if (press == "select") w.Close();
        }
        else Act(w, press);
        LogLater(w, press);
    }

    /// (only what is in this window: a dialog just opened, with the focus still on the button behind it, gave that button here, and ✕ opened
    /// the dialog again and again instead of pressing something in it)
    static InputElement? Focused(Window w) => w.FocusManager?.GetFocusedElement() as InputElement is { } f && f != w && f.IsVisible && TopLevel.GetTopLevel(f) == w ? f : null;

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
    static bool First(Window w, bool page = false)
    {
        Prepare(w);
        // Settings' big window: the page first (its cards, under its tabs), then the rest of the page area, the sections' list last
        // (the search box at the top of the sections was always the first before, so a new section's ring sat far from its page)
        if (SettingsView.Of(w) is { PadPage: { } pg } sv && (page || Focused(w) == null))
            foreach (var scope in new Visual?[] { pg, sv.PadTab, sv.PadMain, sv.PadSideSel })
                if (scope != null && (scope == sv.PadTab ? sv.PadTab : FirstIn(w, scope)) is { } fe) return Go(w, fe);   // (a page with nothing to press yet: its tab)
        if (FirstIn(w, w) is { } best) return Go(w, best);
        return KeyboardNavigationHandler.GetNext(w, NavigationDirection.Next) is InputElement ie && Go(w, ie);
    }
    /// the highest thing that can take the highlight inside scope and in sight (then the one nearer the start of the line)
    static InputElement? FirstIn(Window w, Visual scope)
    {
        InputElement? best = null; double by = double.MaxValue, bx = double.MaxValue;
        foreach (var (e, r) in Targets(w, scope))
        {
            if (r.Y < -1 || r.Y > w.Bounds.Height) continue;
            if (e.FindAncestorOfType<ScrollViewer>() is { } sv && e.TranslatePoint(new Point(0, 0), sv) is { } q && (q.Y < -1 || q.Y > sv.Viewport.Height - 4)) continue;
            double x = Flow(w) == FlowDirection.RightToLeft ? -r.Right : r.X;
            if (r.Y < by - 4 || (Math.Abs(r.Y - by) <= 4 && x < bx)) { best = e; by = r.Y; bx = x; }
        }
        return best;
    }

    // ---------------- the arrows by what is seen: the nearest thing that way on the screen (left is left in Arabic too). Avalonia's own
    // directional moves follow the order of the panels, not the screen: in Settings the arrows skipped the sections' list, Right in Arabic
    // stayed on the same card, Up from a page's top went round to its bottom, and a section's tabs could not be reached at all.
    /// what can take the highlight under scope, with where it is in the window
    static IEnumerable<(InputElement e, Rect r)> Targets(Window w, Visual scope)
    {
        foreach (var e in scope.GetVisualDescendants().OfType<InputElement>())
        {
            if (!e.Focusable || !e.IsEffectivelyVisible || !e.IsEffectivelyEnabled || e is ScrollViewer || (e as StyledElement)?.TemplatedParent != null || !KeyboardNavigation.GetIsTabStop(e)) continue;
            if (RectIn(e, w) is not { } r || r.Width < 2 || r.Height < 2) continue;
            yield return (e, r);
        }
    }
    static Rect? RectIn(Visual? v, Visual w)
    {
        if (v == null) return null;
        var a = v.TranslatePoint(new Point(0, 0), w); var b = v.TranslatePoint(new Point(v.Bounds.Width, v.Bounds.Height), w);
        if (a is not { } p || b is not { } q) return null;
        return new Rect(new Point(Math.Min(p.X, q.X), Math.Min(p.Y, q.Y)), new Point(Math.Max(p.X, q.X), Math.Max(p.Y, q.Y)));
    }
    static bool Inside(object? e, Visual? root) => e is Visual v && root != null && (v == root || v.GetVisualAncestors().Contains(root));
    /// Settings' big window: the part it is in (the sections' list or the page area); null: one part only (the setup, a small window)
    static Visual? Part(Window w, object? e) => SettingsView.Of(w) is { PadSide: { } side, PadMain: { } main } ? Inside(e, side) ? side : Inside(e, main) ? main : null : null;

    /// the best one from r towards dir among cands; across: also the ones not in line with r (a box beside it but lower)
    static InputElement? Nearest(Rect r, string dir, IEnumerable<(InputElement e, Rect r)> cands, bool across)
    {
        if (dir is "up" or "down")
        {
            // up / down: the next line first (never one skipped because its switch sits at the line's far end), then on that line the one
            // most in line with this one
            bool dn = dir == "down";
            var beyond = cands.Where(t => dn ? t.r.Center.Y > r.Center.Y + 2 && t.r.Top > r.Top + 2 : t.r.Center.Y < r.Center.Y - 2 && t.r.Bottom < r.Bottom - 2).ToList();
            if (beyond.Count == 0) return null;
            var near = dn ? beyond.MinBy(t => t.r.Center.Y) : beyond.MaxBy(t => t.r.Center.Y);
            var line = beyond.Where(t => Math.Min(t.r.Bottom, near.r.Bottom) - Math.Max(t.r.Top, near.r.Top) > Math.Min(t.r.Height, near.r.Height) * 0.3).ToList();
            return line.MinBy(t => Math.Max(0, Math.Max(t.r.Left, r.Left) - Math.Min(t.r.Right, r.Right)) * 3 + Math.Abs(t.r.Center.X - r.Center.X) * 0.2).e;
        }
        InputElement? best = null; double bs = double.MaxValue;
        foreach (var (e, c) in cands)
        {
            double main, over, off;
            switch (dir)
            {
                case "down": if (c.Center.Y <= r.Center.Y + 2 || c.Top <= r.Top + 2) continue; main = Math.Max(0, c.Top - r.Bottom); over = Math.Min(r.Right, c.Right) - Math.Max(r.Left, c.Left); off = Math.Abs(c.Center.X - r.Center.X); break;
                case "up": if (c.Center.Y >= r.Center.Y - 2 || c.Bottom >= r.Bottom - 2) continue; main = Math.Max(0, r.Top - c.Bottom); over = Math.Min(r.Right, c.Right) - Math.Max(r.Left, c.Left); off = Math.Abs(c.Center.X - r.Center.X); break;
                case "right": if (c.Center.X <= r.Center.X + 2 || c.Left <= r.Left + 2) continue; main = Math.Max(0, c.Left - r.Right); over = Math.Min(r.Bottom, c.Bottom) - Math.Max(r.Top, c.Top); off = Math.Abs(c.Center.Y - r.Center.Y); break;
                default: if (c.Center.X >= r.Center.X - 2 || c.Right >= r.Right - 2) continue; main = Math.Max(0, r.Left - c.Right); over = Math.Min(r.Bottom, c.Bottom) - Math.Max(r.Top, c.Top); off = Math.Abs(c.Center.Y - r.Center.Y); break;
            }
            bool side = dir is "left" or "right";
            // left / right: only what is on the same line (it overlaps r's height); up / down: the one under / over it first, else the nearest
            if (side && !across && over <= 0) continue;
            double s = main + Math.Max(0, -over) * (side ? 4 : 2) + off * (side ? 0.3 : 0.15);
            if (s < bs) { bs = s; best = e; }
        }
        return best;
    }
    /// the one the arrow goes to from f, or null (nothing that way: the page scrolls)
    static InputElement? Move(Window w, InputElement f, string dir)
    {
        if (RectIn(f, w) is not { } r) return null;
        var sv = SettingsView.Of(w); Visual scope = (Visual?)sv ?? w;
        var all = Targets(w, scope).Where(t => t.e != f && !Inside(t.e, f as Visual)).ToList();
        var part = Part(w, f);
        if (part == null) return Nearest(r, dir, all, dir is "up" or "down") ?? (dir is "left" or "right" ? Nearest(r, dir, all, true) : null);
        // Settings' big window: up and down stay in their part (the sections, or the page); left and right go along the line, then over
        // to the other part when it is that way: the sections' list on the open section, the page on its first thing in sight
        var mine = all.Where(t => Inside(t.e, part)).ToList();
        if (dir is "up" or "down") return Nearest(r, dir, mine, true);
        if (Nearest(r, dir, mine, false) is { } same) return same;
        var other = part == sv!.PadSide ? sv.PadMain : sv.PadSide;
        if (RectIn(other, w) is not { } or || RectIn(part, w) is not { } pr) return null;
        bool thatWay = dir == "left" ? or.Center.X < pr.Center.X : or.Center.X > pr.Center.X;
        if (!thatWay) return null;
        if (other == sv.PadSide) return sv.PadSideSel is InputElement sel && sel.IsEffectivelyVisible ? sel : Nearest(r, dir, all.Where(t => Inside(t.e, other)), true);
        return (sv.PadPage is { } pg ? FirstIn(w, pg) : null) ?? FirstIn(w, other) ?? Nearest(r, dir, all.Where(t => Inside(t.e, other)), true);
    }

    /// the mouse was used last: no ring, but on what a search in Settings found (it says where it is)
    static Control? marked;
    static bool NoRing(Control? c) => MouseMoved.Mouse && (c == null || c != marked);
    static PadNav() => MouseMoved.Changed += MouseOrKeys;   // (from the first ring on, also when no controller is looked for)
    static void MouseOrKeys() { if (NoRing(ringOn)) Unmark(); }
    static void Show(Control? c)
    {
        if (NoRing(c)) { Unmark(); return; }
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
    public static void Mark(Control c) { marked = c; ShowFor(c); }
    public static void ShowFor(Control c) { try { Show(c); } catch (Exception e) { Log("ERROR " + e.Message); } }
    static void Unmark() { if (ringOn != null) try { AdornerLayer.SetAdorner(ringOn, null); } catch { } ring = null; ringOn = null; }
    /// up with nothing above (the page at its top): the host's own row above Settings (the games window's top bar), true when it took
    /// the arrows. Away: the highlight is there now, not on Settings (Return brings it here again)
    public static Func<Window, bool>? UpOut;
    /// ▣ in Settings: the games window's size panel (LibraryQuick.cs)
    public static Func<Window, bool>? SizeOut;
    public static bool Away;
    public static void Return(Window w) { Away = false; if (Current(w) is Control c) Show(c); }
    static bool AtTop(InputElement f) => (f as Visual)?.FindAncestorOfType<ScrollViewer>() is not { } s || s.Offset.Y < 1;
    static void KeepRing()
    {
        if (Away) { Unmark(); return; }
        if (MouseMoved.Mouse) { if (NoRing(ringOn)) Unmark(); return; }
        if (ringOn == null && (DateTime.Now - lastUse).TotalSeconds > 60) return;
        var w = Front(); if (w == null) return;
        var f = Current(w) as Control;
        // a dialog just opened by a press: its first thing has the highlight at once (nothing had it, and the first press only showed it)
        if (f == null && w.Owner != null && w.Tag is not CodeKeys and not "oasis-padtest" && (DateTime.Now - lastUse).TotalSeconds < 60) { Prepare(w); if (First(w, true)) { f = Current(w) as Control; if (f is TextBox { Text: null or "" } nt && IsField(nt)) { Show(nt); Write(w, nt); } } }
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

    /// the keyboard on the screen closed: the highlight on the box it wrote in (a real keyboard goes on writing in it)
    public static void StayOn(Window w, TextBox t) => Dispatcher.UIThread.Post(() =>
    {
        if (!t.IsEffectivelyVisible || ScreenKeys.On != null || TopLevel.GetTopLevel(t) != w) return;
        if (SettingsView.KeysLast) t.Focus(); else if (IsField(t)) { stay = t; stayTill = DateTime.Now.AddSeconds(2); Park(w, t); }
    }, DispatcherPriority.Background);
    /// this box has to be filled before going on: the highlight on it, and with the controller its keyboard
    public static void Write(Window w, TextBox t)
    {
        if (SettingsView.KeysLast || !(ready || test != null || home != null)) { t.Focus(); return; }
        Dispatcher.UIThread.Post(() => { if (!t.IsEffectivelyVisible || ScreenKeys.On != null) return; Park(w, t); ScreenKeys.For(w, t); }, DispatcherPriority.Background);
    }
    static DateTime padClick;
    /// was the button that is being answered pressed with the controller just now? (which file picker opens: FilePick.cs)
    public static bool ByPad() { bool y = (DateTime.Now - padClick).TotalSeconds < 2 && !SettingsView.KeysLast; padClick = default; return y; }
    static void Click(Control c)
    {
        if (c is Button b) { typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(b, null); return; }
        if (c is ListBoxItem li) { li.IsSelected = true; return; }
        if (c.Tag is Action a) { try { a(); } catch (Exception e) { Ui.Log("pad: " + e.Message); } }
    }

    /// after a press that may change the page: something on the new page takes the highlight
    /// top: the new page's first thing (a section opened, the page before); else the highlight stays where it is while that is still there
    static void Settle(Window w, bool top = false) => Dispatcher.UIThread.Post(() =>
    {
        if (SettingsView.InGames && SettingsView.Of(w) == null) return;   // (the games window: Settings went away, the games have their own highlight)
        var f = Focused(w);
        if (f is TextBox t && IsField(t) && !top) { Park(w, t); return; }   // (a page that put the focus in a box to write in: only the highlight)
        bool gone = f is Visual fv && (!fv.IsAttachedToVisualTree() || !f.IsEffectivelyVisible);
        if (!top && f == null && Current(w) is Control c) { Show(c); return; }
        if (top || f == null || gone) { field = null; First(w, true); }   // (the page changed under it: its first thing, never the window's top-left)
        Show(Current(w) as Control);
    }, DispatcherPriority.Background);
    /// a section changed by L1 / R1 (the controller, Q / E): the highlight on the new section in the list when it was there, else the page's first
    static void AfterSection(Window w, bool wasInList) => Dispatcher.UIThread.Post(() =>
    {
        if (SettingsView.Of(w) is not { } sv) return;
        if (wasInList && sv.PadSideSel is InputElement sel) { Prepare(w); if (Go(w, sel)) { Show(sel as Control); return; } }
        field = null; First(w, true); Show(Current(w) as Control);
    }, DispatcherPriority.Background);
    /// L1 / R1 in Settings' big window (the keyboard's Q / E too): the section before / after, the highlight with it
    public static bool Section(Window w, int by)
    {
        if (SettingsView.Of(w) is not { } sv) return false;
        bool inList = Part(w, Current(w)) is { } p && p == sv.PadSide;
        if (!sv.ShellStep(by)) return false;
        AfterSection(w, inList); return true;
    }

    static void Act(Window w, string press)
    {
        if (ScreenKeys.On is { } sk) { sk.Press(press); return; }
        if (FilePick.On is { } fp) { fp.Press(press); return; }
        if (SizePanel.On is { } sz) { sz.Press(press); return; }
        if (press == "select" && openCombo == null && SettingsView.Of(w) is { PadSide: { } } && SizeOut?.Invoke(w) == true) return;   // (▣: bigger or smaller, over Settings in the games window)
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
            if (press == "b") { if (SettingsView.Of(w) is { PadSide: { } } sb0) { sb0.Back(); Settle(w, true); } else PressBack(w); return; }
            First(w, true); Show(Current(w) as Control); return;
        }
        switch (press)
        {
            case "up": case "down": case "left": case "right":
            {
                if (f is ScaleBar bar && press is "left" or "right") { bar.Go(press == "right" ? 1 : -1); Show(bar); return; }   // (as seen on the screen)
                if (f is Slider sl && press is "left" or "right")
                {
                    double step = sl.SmallChange > 0 ? sl.SmallChange : (sl.Maximum - sl.Minimum) / 20;
                    bool more = (press == "right") != (sl.FlowDirection == FlowDirection.RightToLeft);
                    sl.Value = Math.Clamp(sl.Value + (more ? step : -step), sl.Minimum, sl.Maximum); Show(sl); return;
                }
                // left / right as seen on the screen, in both languages (Move: by where things are drawn, a right-to-left page included)
                var next = Move(w, f, press);
                // (from a section in the list that is not the open one, over to the page: that section opens first, the ring on its page;
                // the page beside the list is always the section the ring came from)
                if (next != null && SettingsView.Of(w) is { } sv0 && sv0.IsSection((Control)f) && f != sv0.PadSideSel && sv0.PadMain is { } pm && Inside(next, pm)
                    && f is Border sideB && sideB.Tag is Action open) { open(); Settle(w, true); return; }
                if (press is "up" or "down" && next is Visual nv && FarOff(f, nv)) { Scroll(f, press == "down" ? 4 : -4); return; }   // (a long table between the two: read on the way, not jumped over)
                if (next != null && next != w && next != f && Go(w, next)) Show(Current(w) as Control);
                else if (press == "up" && AtTop(f) && UpOut?.Invoke(w) == true) { Away = true; Unmark(); }   // (the top: the window's bar above, LibrarySettings.cs)
                else Scroll(f, press == "down" ? 1 : press == "up" ? -1 : 0);
                return;
            }
            case "a":
                if (f is ComboBox combo) { comboWas = combo.SelectedIndex; combo.IsDropDownOpen = true; openCombo = combo; return; }
                if (f is TextBox tb && IsField(tb))
                {
                    // into the box to write in (the on-screen keyboard can come up now); ○ / B comes out again
                    // with the controller the keyboard on the screen writes in it, the box itself stays without the focus (no second keyboard)
                    if (!SettingsView.KeysLast) { if (Focused(w) == tb) Park(w, tb); ScreenKeys.For(w, tb); return; }
                    if (Focused(w) != tb) { field = null; tb.Focus(NavigationMethod.Pointer); Show(tb); }
                    return;
                }
                if (f is TextBox) return;   // (one that only shows words)
                if (f is Control c)
                {
                    // a section in the list opens its page and the highlight stays on it in the list (up / down go on along the list; the
                    // arrow toward the page goes into it); anything else: it stays, or the page's first
                    bool section = SettingsView.Of(w) is { } s0 && Part(w, c) == s0.PadSide && s0.IsSection(c);
                    stay = null; padClick = DateTime.Now; Click(c);
                    if (section) AfterSection(w, true); else Settle(w);
                }
                return;
            case "b":
                if (f is TextBox tx && IsField(tx) && Focused(w) == tx) { Park(w, tx); return; }   // (out of the box written in: the highlight stays on it)
                // Settings' big window, one level at a time: a page under a section (an emulator's) to its list, the page to the
                // sections' list (on the open section), the list back to the games (or Settings close)
                if (SettingsView.Of(w) is { PadSide: { } } sb)
                {
                    var part = Part(w, f);
                    if (part != null && part == sb.PadMain && sb.PadDeeper) { sb.Back(); Settle(w, true); return; }
                    if (part != null && part == sb.PadMain && sb.PadSideSel is InputElement sel && sel.IsEffectivelyVisible) { Prepare(w); if (Go(w, sel)) Show(sel as Control); return; }
                    sb.Back(); Settle(w, true); return;
                }
                PressBack(w); return;
            case "l1": case "r1": if (Section(w, press == "r1" ? 1 : -1)) return; Scroll(f, press == "r1" ? 8 : -8); return;   // (Settings' big window: the next / previous section)
        }
    }

    /// the next button is out of sight and most of a screen away: what lies between would never be seen with a controller
    static bool FarOff(InputElement from, Visual next)
    {
        var sv = (from as Visual)?.FindAncestorOfType<ScrollViewer>(); if (sv == null || next.FindAncestorOfType<ScrollViewer>() != sv) return false;
        if (from.TranslatePoint(default, sv) is not { } a || next.TranslatePoint(default, sv) is not { } b) return false;
        double view = sv.Viewport.Height, gap = b.Y > a.Y ? b.Y - a.Y - from.Bounds.Height : a.Y - b.Y - next.Bounds.Height;
        return gap > view * 0.6 && (b.Y > a.Y ? b.Y + next.Bounds.Height > view : b.Y < 0);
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
