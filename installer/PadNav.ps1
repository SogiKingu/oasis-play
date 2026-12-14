<#
  The setup and Settings with a controller (any pad SDL reads: PlayStation, Xbox, the handhelds' own pads), next to the mouse and keyboard:
    D-pad or left stick  : the highlight (an amber ring) moves to the next button, box or choice that way (held: it keeps going)
    ✕ / A (south)        : presses it (a section tile, a button, a tick box, a list: opens it, then picks the highlighted line)
                           a box to write in: the highlight goes on it without going in (no on-screen keyboard pops up on its own);
                           ✕ / A goes in to write, and ○ / B comes out again
    ○ / B (east)         : back: closes a list or a small window, or presses the window's own "Back" / "Close" / "Back to games"
    L1 / R1              : scrolls the page up / down
  The code pad (CodePad.ps1) takes the controller's buttons as its numbers instead, like "Who are you?" (✕ 1, ○ 2, □ 3, △ 4, ↑ 5 ↓ 6 ← 7 → 8),
  L1 deletes one and Select cancels. Windows' own boxes (a message, a folder picker) get the keys a keyboard would press.
  It acts only while one of this program's windows is in front, and only on the controller: the mouse and keyboard stay as they were.
    Start-PadNav -Root <the folder with Tools\GameLauncher> [-Back <the main window's Back button>]
  Test: $env:OASIS_PADNAV_SCRIPT = <a file of presses, one per line: up/down/left/right/a/b/l1/r1/select, "wait <seconds>">, played instead of a
  controller (no controller needed); every press and where the highlight is after it go to $env:OASIS_PADNAV_LOG.
  Linux: Setup/PadNav.cs, the same.
#>
function global:Start-PadNav([string]$Root, $Back = $null) {
  if ($global:OasisPadNav) { if ($Back) { $global:OasisPadNav.back = $Back; try { [OasisPad.Nav]::Back = $Back } catch {} }; return }
  $gl = Join-Path $Root 'Tools\GameLauncher'
  $script_ = $env:OASIS_PADNAV_SCRIPT
  if (-not $script_ -and -not (Test-Path -LiteralPath (Join-Path $gl 'SDL3.dll'))) { return }   # (the setup's own folder without the launcher: no controller reading)
  $st = @{ gl = $gl; back = $Back; ready = $false; job = $null; ps = $null; lastCount = -1; countAt = [DateTime]::MinValue; held = ''; heldAt = [DateTime]::MinValue; repeatAt = [DateTime]::MinValue
    test = $null; testAt = [DateTime]::MinValue; log = $env:OASIS_PADNAV_LOG }
  if ($script_ -and (Test-Path -LiteralPath $script_)) { $st.test = New-Object System.Collections.Queue; foreach ($l in Get-Content -LiteralPath $script_) { if ($l.Trim()) { $st.test.Enqueue($l.Trim()) } } }
  $global:OasisPadNav = $st
  # the controller code (Pads.cs, as the game launcher builds it: its dll when it is newer than the code) and this file's own WPF helper (below),
  # made ready in the background: the window opens at once, the controller works a moment later
  $cs = $global:OasisPadNavCs
  $ps = [powershell]::Create(); $st.ps = $ps
  [void]$ps.AddScript({
    param($gl, $cs, $needPads)
    if (-not ('OasisPad.Nav' -as [type])) { Add-Type -TypeDefinition $cs -ReferencedAssemblies PresentationFramework, PresentationCore, WindowsBase, System.Xaml }
    if ($needPads -and -not ('GameLauncher.Pads' -as [type])) {
      $dll = Join-Path $gl 'bin\GameLauncher.Pads.dll'; $src = Join-Path $gl 'src'
      if ((Test-Path $dll) -and (Get-ChildItem $src -Filter *.cs | Measure-Object LastWriteTime -Maximum).Maximum -le (Get-Item $dll).LastWriteTime) { Add-Type -Path $dll }
      else { Add-Type -Path (Join-Path $src 'Pads.cs'), (Join-Path $src 'Menu.cs'), (Join-Path $src 'MenuLooks.cs'), (Join-Path $src 'Fps.cs') -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml }
    }
  }).AddArgument($gl).AddArgument($cs).AddArgument(-not $st.test)
  $st.job = $ps.BeginInvoke()
  $tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromMilliseconds(40); $st.timer = $tm
  $tm.Add_Tick({ try { Step-PadNav } catch { $s = $global:OasisPadNav; if ($s.log) { Add-Content -LiteralPath $s.log -Value "ERROR $($_.Exception.Message)" -Encoding UTF8 } } })
  $tm.Start()
}

function global:Step-PadNav {
  $st = $global:OasisPadNav
  if (-not $st.ready) {
    if (-not $st.job.IsCompleted) { return }
    try { $st.ps.EndInvoke($st.job) } catch { if ($st.log) { Add-Content -LiteralPath $st.log -Value "ERROR loading: $($_.Exception.Message)" -Encoding UTF8 } }
    $st.ps.Dispose(); $st.ready = $true
    if (-not ('OasisPad.Nav' -as [type])) { $st.timer.Stop(); return }
    if ($st.back) { [OasisPad.Nav]::Back = $st.back }
    if ($global:OasisShoulder) { [OasisPad.Nav]::Shoulder = $global:OasisShoulder }
    if (-not $st.test) { if (-not ('GameLauncher.Pads' -as [type]) -or [GameLauncher.Pads]::Init($st.gl)) { $st.timer.Stop(); return }
      # Steam's copy of a controller press (a key or a click) is dropped (Nav.Guard)
      if ([GameLauncher.Pads].GetMethod('Busy')) { [OasisPad.Nav]::PadBusy = [Func[bool]]{ [GameLauncher.Pads]::Busy() }
        [OasisPad.Nav]::PadTrigger = [Func[bool]]{ [GameLauncher.Pads]::AxisMax(4) -gt 8000 -or [GameLauncher.Pads]::AxisMax(5) -gt 8000 }; [OasisPad.Nav]::Guard() } }
  }
  if ($global:OasisPadNavHold) { return }   # ("Try your controller" reads the controller itself)
  $now = [DateTime]::Now
  $press = $null; $dir = ''
  if ($st.test) {
    if ($now -lt $st.testAt) { return }
    if (-not $st.test.Count) { return }
    $l = $st.test.Dequeue(); $st.testAt = $now.AddMilliseconds(500)
    if ($l -match '^wait\s+([\d.]+)') { $st.testAt = $now.AddSeconds([double]$matches[1]); return }
    $press = $l
  }
  else {
    # a controller plugged in or out: found again (every 2 seconds)
    if ($now -gt $st.countAt) { $st.countAt = $now.AddSeconds(2); $n = [GameLauncher.Pads]::CountConnected()
      if ($n -ne [GameLauncher.Pads]::List.Count) { [GameLauncher.Pads]::Shutdown(); [void][GameLauncher.Pads]::Init($st.gl) } }
    if (-not [GameLauncher.Pads]::List.Count) { return }
    # "Try your controller": every button is being tried there; ○ / B held for 2 seconds closes it
    $fw = [OasisPad.Nav]::FrontWindow()
    if ($fw -and $fw.Tag -eq 'oasis-padtest') {
      [void][GameLauncher.Pads]::Poll()
      if ([GameLauncher.Pads]::AnyHeld(1)) { if (-not $st.bAt) { $st.bAt = $now } elseif (($now - $st.bAt).TotalSeconds -ge 2) { $st.bAt = $null; $fw.Close() } } else { $st.bAt = $null }
      return
    }
    $hit = [GameLauncher.Pads]::Poll()
    $b = $(if ($hit -ge 0) { $hit % 100 } else { -1 })
    $press = switch ($b) { 0 { 'a' } 1 { 'b' } 2 { 'x' } 3 { 'y' } 4 { 'select' } 6 { 'start' } 9 { 'l1' } 10 { 'r1' } default { $null } }
    # directions: the D-pad or the left stick, held = again after a moment, then quicker
    $ax = [GameLauncher.Pads]::AxisMax(0); $axn = [GameLauncher.Pads]::AxisMin(0); $ay = [GameLauncher.Pads]::AxisMax(1); $ayn = [GameLauncher.Pads]::AxisMin(1)
    $dir = $(if ([GameLauncher.Pads]::AnyHeld(11) -or $ayn -lt -20000) { 'up' } elseif ([GameLauncher.Pads]::AnyHeld(12) -or $ay -gt 20000) { 'down' }
      elseif ([GameLauncher.Pads]::AnyHeld(13) -or $axn -lt -20000) { 'left' } elseif ([GameLauncher.Pads]::AnyHeld(14) -or $ax -gt 20000) { 'right' } else { '' })
    if ($dir -ne $st.held) { $st.held = $dir; if ($dir) { $st.repeatAt = $now.AddMilliseconds(420) } else { $dir = '' } }
    elseif ($dir -and $now -ge $st.repeatAt) { $st.repeatAt = $now.AddMilliseconds(110) }
    else { $dir = '' }
    if ($dir -and -not $press) { $press = $dir }
  }
  if (-not $press) { [OasisPad.Nav]::KeepRing(); return }
  $win = [OasisPad.Nav]::FrontWindow()
  if (-not $win) {
    # one of Windows' own boxes of this program (a message, a folder picker): the keys a keyboard would press
    if ([OasisPad.Nav]::FrontIsOurs()) { [OasisPad.Nav]::NativeKey($press) }
    return
  }
  # the code pad: the controller's buttons are its numbers
  if ($win.Tag -is [hashtable] -and $win.Tag.OasisCodePad) {
    $n = switch ($press) { 'a' { 1 } 'b' { 2 } 'x' { 3 } 'y' { 4 } 'up' { 5 } 'down' { 6 } 'left' { 7 } 'right' { 8 } default { 0 } }
    if ($n) { & $win.Tag.OasisCodePad $n } elseif ($press -eq 'l1') { & $win.Tag.Delete } elseif ($press -eq 'select') { $win.Close() }
  }
  else { [void][OasisPad.Nav]::Act($win, $press) }
  if ($st.log) { Add-Content -LiteralPath $st.log -Value "$press -> $([OasisPad.Nav]::Where())" -Encoding UTF8 }
}

$global:OasisPadNavCs = @'
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace OasisPad
{
    /// the amber ring around what the controller is on
    public class Ring : Adorner
    {
        public Ring(UIElement e) : base(e) { IsHitTestVisible = false; }
        protected override void OnRender(DrawingContext dc)
        {
            var r = new Rect(AdornedElement.RenderSize); r.Inflate(4, 4);
            dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Nav.RingColor), 3), r, 9, 9);
        }
    }

    public static class Nav
    {
        public static Color RingColor = Color.FromRgb(95, 224, 210);   // the frame round what the controller is on (the setup's day look: orange)
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

        public static Button Back;
        /// L1 / R1: Settings' big window goes to the section above / below (SettingsShell.ps1); false or none: the page scrolls
        public static Func<int, bool> Shoulder;
        /// Steam's desktop layout (Steam open, Oasis Play opened outside it) also sends a controller press as a key (A = Enter, B = Escape,
        /// the D-pad = arrows) or a trigger as a mouse click: we read the controller ourselves, so a key or click that comes with a press
        /// is that copy and is dropped (one press, one step). PadBusy / PadTrigger: the game launcher's Pads (set by Start-PadNav).
        public static Func<bool> PadBusy, PadTrigger;
        static bool guarded;
        public static void Guard()
        {
            if (guarded) return; guarded = true;
            EventManager.RegisterClassHandler(typeof(Window), Keyboard.PreviewKeyDownEvent, new KeyEventHandler((s, e) =>
            {
                var k = e.Key;
                if (Keyboard.Modifiers == ModifierKeys.None && (k == Key.Enter || k == Key.Space || k == Key.Escape || k == Key.Back || k == Key.Tab || k == Key.Up || k == Key.Down
                    || k == Key.Left || k == Key.Right || k == Key.PageUp || k == Key.PageDown) && PadBusy != null && PadBusy()) e.Handled = true;
            }), true);
            EventManager.RegisterClassHandler(typeof(Window), Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler((s, e) =>
            {
                if (e.StylusDevice == null && PadTrigger != null && PadTrigger()) e.Handled = true;
            }), true);
        }
        static Ring ring; static UIElement ringOn;
        /// a box to write in that the highlight is on without being in it (it has no keyboard focus, so no on-screen keyboard)
        static UIElement field;

        static bool IsField(UIElement e) { var t = e as TextBox; return t != null ? !t.IsReadOnly : e is PasswordBox; }
        /// the highlight on a box to write in, from outside: the focus leaves whatever had it (the on-screen keyboard goes away with it)
        static void Park(Window w, UIElement e)
        {
            field = e; FocusManager.SetFocusedElement(w, null); Keyboard.ClearFocus(); Show(e);
        }
        /// what the highlight is on: the box to write in it waits on, else what has the focus
        static UIElement Current(Window w)
        {
            if (field != null && field.IsVisible && Window.GetWindow(field) == w && Keyboard.FocusedElement == null) return field;
            field = null; return Focused(w);
        }
        static bool Go(Window w, UIElement e) { if (IsField(e)) { Park(w, e); return true; } field = null; return e.Focus(); }
        static DateTime lastUse = DateTime.MinValue;

        /// this program's window in front (a WPF window), or null
        public static Window FrontWindow()
        {
            var src = HwndSource.FromHwnd(GetForegroundWindow());
            return src == null ? null : src.RootVisual as Window;
        }
        public static bool FrontIsOurs()
        {
            uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            return pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        }
        public static void NativeKey(string press)
        {
            byte vk = press == "a" ? (byte)0x20 : press == "b" ? (byte)0x1B : press == "up" ? (byte)0x26 : press == "down" ? (byte)0x28 :
                      press == "left" ? (byte)0x25 : press == "right" ? (byte)0x27 : (byte)0;
            if (vk == 0) return;
            keybd_event(vk, 0, 0, UIntPtr.Zero); keybd_event(vk, 0, 2, UIntPtr.Zero);
        }

        static UIElement Focused(Window w)
        {
            var f = Keyboard.FocusedElement as UIElement;
            if (f == null) return null;
            if (f is ComboBoxItem) return f;   // (a list's lines live in their own popup)
            return Window.GetWindow(f) == w && f != w ? f : null;
        }

        /// what can take the highlight: the clickable boxes too (the Settings sections), not the scrolling areas themselves
        static void Prepare(DependencyObject d)
        {
            int n = VisualTreeHelper.GetChildrenCount(d);
            for (int i = 0; i < n; i++)
            {
                var c = VisualTreeHelper.GetChild(d, i);
                var b = c as Border;
                if (b != null && b.Cursor == Cursors.Hand && b.IsEnabled && !b.Focusable) { b.Focusable = true; b.FocusVisualStyle = null; }
                var sv = c as ScrollViewer;
                if (sv != null && sv.Focusable && !(sv.TemplatedParent is Control)) sv.Focusable = false;
                Prepare(c);
            }
        }

        static bool Usable(UIElement e) { return e != null && e.IsVisible && e.IsEnabled && e.Focusable; }

        /// the first thing on the page as it is seen: the highest one in view (then the one nearer the start of the line), so a page that
        /// opens starts at its top and not at the bar of buttons under it
        static bool First(Window w)
        {
            Prepare(w);
            UIElement best = null; double by = double.MaxValue, bx = double.MaxValue;
            foreach (var e in Focusables(w))
            {
                Point p;
                try { p = e.TranslatePoint(new Point(0, 0), w); } catch { continue; }
                if (p.Y < -1 || p.Y > w.ActualHeight) continue;
                var sv = Up<ScrollViewer>(VisualTreeHelper.GetParent(e));
                if (sv != null) { var q = e.TranslatePoint(new Point(0, 0), sv); if (q.Y < -1 || q.Y > sv.ViewportHeight - 4) continue; }
                double x = w.FlowDirection == FlowDirection.RightToLeft ? -(p.X + e.RenderSize.Width) : p.X;   // (Arabic: the line starts on the right)
                if (p.Y < by - 4 || (Math.Abs(p.Y - by) <= 4 && x < bx)) { best = e; by = p.Y; bx = x; }
            }
            if (best != null) return Go(w, best);
            bool ok = w.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            var f = Focused(w); if (f != null && IsField(f)) Park(w, f);
            return ok;
        }
        static System.Collections.Generic.IEnumerable<UIElement> Focusables(DependencyObject d)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                var c = VisualTreeHelper.GetChild(d, i) as UIElement;
                if (c == null || !c.IsVisible) continue;
                var fe = c as FrameworkElement;
                if (c.Focusable && c.IsEnabled && !(c is ScrollViewer) && (fe == null || fe.TemplatedParent == null) && KeyboardNavigation.GetIsTabStop(c)) yield return c;
                foreach (var e in Focusables(c)) yield return e;
            }
        }

        static void Show(UIElement e)
        {
            lastUse = DateTime.Now;
            if (e == ringOn && ring != null && AdornerLayer.GetAdornerLayer(e) != null) { ring.InvalidateVisual(); return; }
            Unmark();
            if (e == null || e is ComboBoxItem) return;   // (a list's line shows itself as picked)
            var layer = AdornerLayer.GetAdornerLayer(e); if (layer == null) return;
            ring = new Ring(e); layer.Add(ring); ringOn = e;
            var fe = e as FrameworkElement; if (fe != null) fe.BringIntoView(new Rect(-8, -24, fe.ActualWidth + 16, fe.ActualHeight + 48));
        }
        static void Unmark()
        {
            if (ring != null && ringOn != null) { var layer = AdornerLayer.GetAdornerLayer(ringOn); if (layer != null) layer.Remove(ring); }
            ring = null; ringOn = null;
        }
        /// between presses: the ring follows the focus (a page that changed, a click) for a while after the controller was used
        public static void KeepRing()
        {
            if (ringOn == null && (DateTime.Now - lastUse).TotalSeconds > 60) return;
            var w = FrontWindow(); if (w == null) return;
            var f = Current(w);
            if (f != ringOn || (ringOn != null && (!ringOn.IsVisible || AdornerLayer.GetAdornerLayer(ringOn) == null)))
            { if (f != null && f.IsVisible) Show(f); else Unmark(); }
        }

        /// where the highlight is, for the test log
        public static string Where()
        {
            var f = Keyboard.FocusedElement as FrameworkElement;
            if (f == null && field != null) return "field (not in it) '" + (field is TextBox ? ((TextBox)field).Text : "") + "'";
            if (f == null) return "(nothing)";
            string text = "";
            var cc = f as ContentControl; if (cc != null && cc.Content is string) text = (string)cc.Content;
            else text = string.Join(" ", All<TextBlock>(f).Select(t => t.Text).Where(t => t != null && t.Length > 1).Take(2));
            var w = Window.GetWindow(f);
            return f.GetType().Name + " '" + text.Replace("\n", " ") + "'" + (w != null ? " in '" + w.Title + "'" : "");
        }
        static System.Collections.Generic.IEnumerable<T> All<T>(DependencyObject d) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) { var c = VisualTreeHelper.GetChild(d, i); if (c is T) yield return (T)c; foreach (var r in All<T>(c)) yield return r; }
        }
        static T Up<T>(DependencyObject d) where T : DependencyObject
        {
            while (d != null && !(d is T)) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            return d as T;
        }

        static void Click(UIElement e)
        {
            var bb = e as ButtonBase;
            if (bb != null) { typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(bb, null); return; }
            var li = e as ListBoxItem; if (li != null) { li.IsSelected = true; return; }
            // a clickable box: the mouse's own press and release on it
            var down = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent };
            e.RaiseEvent(down);
            var up = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent };
            e.RaiseEvent(up);
        }

        /// after a press that may change the page: something on the new page takes the highlight
        static void Settle(Window w, bool top = false)
        {
            w.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                var f = Focused(w);
                if (f != null && IsField(f)) { Park(w, f); return; }   // (a page that put the focus in a box to write in: only the highlight)
                if (!top && f == null && Current(w) != null) { Show(field); return; }
                if (top || f == null || !f.IsVisible) First(w);
                var g = Current(w); if (g != null) Show(g);
            }));
        }

        public static bool Act(Window w, string press)
        {
            Prepare(w);
            var f = Current(w);
            // nothing highlighted yet: the first press only shows where it is
            if (f == null || !f.IsVisible)
            {
                if (press == "b") { PressBack(w); return true; }
                bool ok = First(w); var g = Current(w); if (g != null) Show(g); return ok;
            }
            var item = f as ComboBoxItem;
            var combo = item != null ? ItemsControl.ItemsControlFromItemContainer(item) as ComboBox : null;
            switch (press)
            {
                case "up": case "down": case "left": case "right":
                {
                    bool rtl = w.FlowDirection == FlowDirection.RightToLeft;
                    var slider = f as Slider;
                    if (slider != null && (press == "left" || press == "right"))
                    {
                        double step = slider.SmallChange > 0 ? slider.SmallChange : (slider.Maximum - slider.Minimum) / 20;
                        bool more = (press == "right") != (slider.FlowDirection == FlowDirection.RightToLeft);
                        slider.Value = Math.Max(slider.Minimum, Math.Min(slider.Maximum, slider.Value + (more ? step : -step))); Show(f); return true;
                    }
                    var d = press == "up" ? FocusNavigationDirection.Up : press == "down" ? FocusNavigationDirection.Down :
                            (press == "left") != rtl ? FocusNavigationDirection.Left : FocusNavigationDirection.Right;
                    bool moved = false;
                    if (item == null)
                    {
                        // where it would go, without going there yet: a box to write in only takes the highlight
                        var p = f.PredictFocus(d) as UIElement;
                        if (p != null && p != f && Usable(p) && Window.GetWindow(p) == w) moved = Go(w, p);
                    }
                    else moved = f.MoveFocus(new TraversalRequest(d));
                    if (!moved && item == null && (press == "up" || press == "down"))
                    {
                        moved = f.MoveFocus(new TraversalRequest(press == "down" ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous));
                        var n = Focused(w); if (moved && n != null && n != f) { if (IsField(n)) Park(w, n); else field = null; } else moved = false;
                    }
                    var g = Current(w);
                    if (!moved || g == null) { Scroll(f, press == "down" ? 1 : press == "up" ? -1 : 0); g = f; }
                    Show(g ?? f);
                    return moved;
                }
                case "a":
                    if (combo != null)
                    {
                        combo.SelectedItem = combo.ItemContainerGenerator.ItemFromContainer(item);
                        combo.IsDropDownOpen = false; combo.Focus(); Show(combo); return true;
                    }
                    var cb = f as ComboBox;
                    if (cb != null)
                    {
                        cb.IsDropDownOpen = true;
                        cb.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
                        {
                            var c = cb.SelectedItem != null ? cb.ItemContainerGenerator.ContainerFromItem(cb.SelectedItem) as UIElement : null;
                            if (c == null && cb.Items.Count > 0) c = cb.ItemContainerGenerator.ContainerFromIndex(0) as UIElement;
                            if (c != null) c.Focus();
                        }));
                        return true;
                    }
                    if (IsField(f))
                    {
                        // into the box to write in (the on-screen keyboard can come up now); ○ / B comes out again
                        if (Keyboard.FocusedElement != f) { field = null; f.Focus(); Show(f); }
                        return true;
                    }
                    if (f is TextBox) return true;   // (one that only shows words)
                    Click(f); Settle(w); return true;
                case "b":
                    if (combo != null) { combo.IsDropDownOpen = false; combo.Focus(); Show(combo); return true; }
                    if (IsField(f) && Keyboard.FocusedElement == f) { Park(w, f); return true; }   // (out of the box written in: the highlight stays on it)
                    PressBack(w); return true;
                case "l1": case "r1":
                    if (Shoulder != null && Shoulder(press == "r1" ? 1 : -1)) return true;
                    Scroll(f, press == "r1" ? 8 : -8); return true;
            }
            return false;
        }

        static void Scroll(UIElement from, int lines)
        {
            if (lines == 0) return;
            var sv = Up<ScrollViewer>(from); if (sv == null) return;
            for (int i = 0; i < Math.Abs(lines) * 2; i++) { if (lines > 0) sv.LineDown(); else sv.LineUp(); }
        }

        /// ○ / B: a small window: its cancel button or it closes; the main window: its own Back / Close / Back to games
        static void PressBack(Window w)
        {
            if (Back != null && Window.GetWindow(Back) == w)
            {
                if (Back.IsVisible && Back.IsEnabled) { Click(Back); Settle(w, true); }   // (the page before: from its top)
                return;
            }
            var cancel = AllButtons(w).FirstOrDefault(b => b.IsCancel && b.IsVisible && b.IsEnabled);
            if (cancel != null) { Click(cancel); return; }
            w.Close();
        }
        static System.Collections.Generic.IEnumerable<Button> AllButtons(DependencyObject d)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                var c = VisualTreeHelper.GetChild(d, i);
                if (c is Button) yield return (Button)c;
                foreach (var b in AllButtons(c)) yield return b;
            }
        }
    }
}
'@
