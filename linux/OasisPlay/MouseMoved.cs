using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace OasisPlay;

/// what was used last, the mouse or the keys / a controller, for every window; and the mouse chooses what is under it only when it really
/// moves. A mouse left in the middle of the screen used to take the choice away from the controller as soon as a card opened under it (the
/// "entered" event comes then too): ✕ pressed quickly chose another button than the first one (seen 2026-12-26 on «العب مع صاحبك»)
public static class MouseMoved
{
    static Point? last, from; static WeakReference<TopLevel>? lastIn; static long movedAt = -1000; static bool on;

    /// the mouse was used last: no focus ring anywhere (the controller's and the keyboard's), only a light mark on what is under the
    /// pointer (the owner, 0.33.0: the ring stayed on a tile while the mouse went about on others). The first key or button brings it back
    public static bool Mouse { get => mouse; set { if (mouse == value) return; mouse = value; Changed?.Invoke(); } }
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
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>((_, e) => { if (e.Pointer.Type != PointerType.Mouse || Pads.SteamDeck || !Pads.Busy(triggersOnly: true)) Mouse = true; }, RoutingStrategies.Tunnel, true);
        InputElement.PointerWheelChangedEvent.AddClassHandler<TopLevel>((_, _) => Mouse = true, RoutingStrategies.Tunnel, true);
        // (a key that moves, chooses or writes; not Ctrl and the like beside the mouse, nor the function keys)
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>((_, e) =>
        {
            if ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0 || e.Key is >= Key.F1 and <= Key.F24 or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
                or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.CapsLock or Key.NumLock or Key.PrintScreen or Key.VolumeUp or Key.VolumeDown or Key.VolumeMute) return;
            Mouse = false;
        }, RoutingStrategies.Tunnel, true);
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
