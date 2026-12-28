using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace OasisPlay;

/// what was used last, the mouse or the keys / a controller, for every window; and the mouse chooses what is under it only when it really
/// moves. A mouse left in the middle of the screen used to take the choice away from the controller as soon as a card opened under it (the
/// "entered" event comes then too): ✕ pressed quickly chose another button than the first one (seen 2026-12-26 on «العب مع صاحبك»)
public static class MouseMoved
{
    static Point? last, from; static WeakReference<TopLevel>? lastIn; static long movedAt = -1000; static bool on;

    /// the mouse was used last: no focus ring anywhere (the controller's and the keyboard's), only a light mark on what is under the
    /// pointer (the owner, 0.33.0: the ring stayed on a tile while the mouse went about on others). The first key or button brings it back
    public static bool Mouse { get => mouse; set { if (value) Ds.SetKeyMode(true); if (mouse == value) return; mouse = value; Changed?.Invoke(); } }   // (the lines of keys show the keys then: each is a button for the mouse, Ds.Keys)
    static bool mouse;
    public static event Action? Changed;

    /// once, when the program starts (App.Initialize)
    public static void Watch()
    {
        if (on) return; on = true;
        InputElement.PointerMovedEvent.AddClassHandler<TopLevel>((top, e) =>
        {
            var p = e.GetPosition(top);
            // (another window or an opened list: its places are its own, so this is where the pointer is, not a move)
            if (lastIn == null || !lastIn.TryGetTarget(out var was) || was != top) { lastIn = new(top); last = from = p; return; }
            if (last == p) return;   // (Windows sends one without a move when a window opens under the mouse)
            movedAt = Environment.TickCount64; last = p;
            // (three pixels: a mouse shaken by the table while a controller is played with is not a hand on it)
            if (from is { } f && Math.Abs(p.X - f.X) + Math.Abs(p.Y - f.Y) < 3) return;
            from = p; Mouse = true;
        }, RoutingStrategies.Tunnel, true);
        InputElement.PointerExitedEvent.AddClassHandler<TopLevel>((top, e) => { if (ReferenceEquals(e.Source, top)) lastIn = null; }, RoutingStrategies.Direct, true);
        Window.WindowClosedEvent.AddClassHandler<Window>((_, _) => lastIn = null);
        // (not a click Steam's desktop layout makes of a controller's trigger: App.cs drops it)
        // the wheel over a closed list of choices scrolls the page it is on (it changed the choice, unseen, where the list was used last)
        InputElement.PointerWheelChangedEvent.AddClassHandler<Avalonia.Controls.ComboBox>((c, e) =>
        {
            if (c.IsDropDownOpen) return; e.Handled = true;
            if (c.FindAncestorOfType<Avalonia.Controls.ScrollViewer>() is { } s) s.Offset = new Vector(s.Offset.X, Math.Clamp(s.Offset.Y - e.Delta.Y * 50, 0, Math.Max(0, s.Extent.Height - s.Viewport.Height)));
        }, RoutingStrategies.Tunnel);
        // the mouse's own back button: Esc, on every screen and in every window
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>((top, e) => { if (e.GetCurrentPoint(top).Properties.PointerUpdateKind != PointerUpdateKind.XButton1Pressed) return; e.Handled = true; SendKey(top, Key.Escape); }, RoutingStrategies.Tunnel);
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>((_, e) => { if (e.Pointer.Type != PointerType.Mouse || Pads.SteamDeck || !Pads.Busy(triggersOnly: true)) Mouse = true; }, RoutingStrategies.Tunnel, true);
        InputElement.PointerWheelChangedEvent.AddClassHandler<TopLevel>((_, _) => Mouse = true, RoutingStrategies.Tunnel, true);
        // (a key that moves, chooses or writes; not Ctrl and the like beside the mouse, nor the function keys)
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>((_, e) =>
        {
            if (sending) return;   // (a click on a key's name: still the mouse)
            if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0 || e.Key is >= Key.F1 and <= Key.F24 or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
                or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.CapsLock or Key.NumLock or Key.PrintScreen or Key.VolumeUp or Key.VolumeDown or Key.VolumeMute) return;
            Mouse = false;
        }, RoutingStrategies.Tunnel, true);
    }
    static bool sending;
    /// a click that stands for a key ("[Esc] رجوع" at the bottom of a card, the wheel in the in-game menu): the key itself, where the keyboard's would go
    public static void SendKey(Visual at, Key key, KeyModifiers with = KeyModifiers.None)
    {
        if ((at as TopLevel ?? TopLevel.GetTopLevel(at)) is not { } top) return;
        var to = top.FocusManager?.GetFocusedElement() as Interactive ?? top;
        sending = true; try { to.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = with, Source = to }); } finally { sending = false; }
    }
    /// the window went behind (a game over it): where the pointer is next is its place, not a move
    public static void Forget() => lastIn = null;
    /// what to do when the mouse, moving, is over this control; off: when it has left it (its light mark goes)
    public static void Over(Control c, Action go, Action? off = null)
    {
        Watch(); c.PointerMoved += (_, _) => { if (Environment.TickCount64 - movedAt < 60) go(); };
        if (off != null) c.PointerExited += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(off);
    }
    /// a card's chosen button is lit: with the arrows on it, or with the pointer over it
    public static bool Lit(Control c, bool chosen) => chosen && (!mouse || c.IsPointerOver);
}
