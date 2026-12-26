using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace OasisPlay;

/// the mouse chooses what is under it only when it really moves. A mouse left in the middle of the screen used to take the choice away
/// from the controller as soon as a card opened under it (the "entered" event comes then too): ✕ pressed quickly chose another button
/// than the first one (seen 2026-12-26 on «العب مع صاحبك»)
public static class MouseMoved
{
    static Point? last; static long movedAt = -1000; static bool on;
    static void Watch()
    {
        if (on) return; on = true;
        InputElement.PointerMovedEvent.AddClassHandler<TopLevel>((top, e) =>
        {
            var p = e.GetPosition(top); if (last == p) return;   // (Windows sends one without a move when a window opens under the mouse)
            if (last != null) movedAt = Environment.TickCount64; last = p;
        }, RoutingStrategies.Tunnel, true);
    }
    /// what to do when the mouse, moving, is over this control
    public static void Over(Control c, Action go) { Watch(); c.PointerMoved += (_, _) => { if (Environment.TickCount64 - movedAt < 60) go(); }; }
}
