// The arrows (and the d-pad) over the whole games screen, not only the row: Up from the row goes to the chips (the systems), Up
// again to the top bar (the logo, Settings, the search, the view, the player, the window's buttons); Down from the row goes to Play and the
// round buttons under it. Left / Right along each one as it is seen on the screen, ✕ / Enter presses, ○ / Esc back to the games.
// What is where comes from the last picture drawn (LibraryView.Spots), so the order is always the one on the screen.
using Zone = OasisPlay.Library.LibraryView.Zone;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    /// a button on the games screen (not in the search, the page or the menu: Press sends those elsewhere); side: Left / Right as seen
    void ZonePress(int b, Func<int, int> side)
    {
        switch (v.Area)
        {
            case Zone.Row:
                if (b == Pads.Up) To(Zone.Chips, v.Sys);
                else if (b == Pads.Down && Along(Zone.Buttons).Count > 0) To(Zone.Buttons, Pads.South);   // (Play first)
                return;
            case Zone.Chips:
                // (the same way the shoulders go: in Arabic the next one is on the left)
                if (side(b) != 0) { NextSystem(side(b)); v.AreaCode = v.Sys; }
                else if (b == Pads.Up && Along(Zone.Top).Count > 0) ToTop();
                else if (b is Pads.Down or Pads.South or Pads.East) To(Zone.Row, 0);
                return;
            case Zone.Top:
                if (b is Pads.Left or Pads.Right) Step(Zone.Top, b == Pads.Right ? 1 : -1, LibraryView.TopSettings);
                else if (b == Pads.Down && v.InGames) To(Zone.Chips, v.Sys);
                else if (b is Pads.Down or Pads.East) To(Zone.Row, 0);   // (the systems' own screens have no chips)
                else if (b == Pads.South)
                {
                    int code = v.AreaCode;
                    // what leaves this screen (Settings, the player, the search) leaves the games' row with the arrows when it is back
                    if (code is LibraryView.TopSettings or LibraryView.TopPlayers or LibraryView.TopSearch) To(Zone.Row, 0);
                    TopAction(code);
                }
                return;
            case Zone.Buttons:
                if (b is Pads.Left or Pads.Right) Step(Zone.Buttons, b == Pads.Right ? 1 : -1, Pads.South);
                else if (b is Pads.Up or Pads.East) To(Zone.Row, 0);
                else if (b == Pads.South)
                {
                    int code = v.AreaCode;
                    if (code >= 2000) { RowAction(code); return; }   // (settings, cheats, the manual: the game's page there)
                    v.Area = Zone.Row; Press(code);   // (Play, favourite, about: as their buttons on the controller)
                    if (v.InGames && !v.MenuOpen) v.Area = Zone.Buttons;
                }
                return;
        }
    }

    /// up into the top bar: on Settings, else the start side's first
    void ToTop() { var top = Along(Zone.Top); To(Zone.Top, top.Contains(LibraryView.TopSettings) ? LibraryView.TopSettings : top[Lang.En ? 0 : ^1]); }
    void To(Zone z, int code) { v.Area = z; v.AreaCode = code; SetHelp(); }

    /// the codes of a zone from left to right on the screen
    List<int> Along(Zone z) => v.Spots.Where(s => s.zone == z).OrderBy(s => s.box.Center.X).Select(s => s.code).ToList();

    /// one to the right (by 1) or the left (-1) as seen; the one there is gone (another game, another list): first
    void Step(Zone z, int by, int first)
    {
        var l = Along(z); if (l.Count == 0) { To(Zone.Row, 0); return; }
        int i = l.IndexOf(v.AreaCode);
        v.AreaCode = i < 0 ? (l.Contains(first) ? first : l[Lang.En ? 0 : ^1]) : l[Math.Clamp(i + by, 0, l.Count - 1)];
    }

    /// back to the games' row (a click, the wheel, another list opened)
    void RowAgain() { if (v.Area == Zone.Row) return; v.Area = Zone.Row; SetHelp(); }

    /// the bar at the bottom while the arrows are off the row
    List<(string, string)> ZoneHelp() => v.Area == Zone.Chips
        ? new() { (LeftRight, Lang.Tr("الأجهزة", "Systems")), ("✕", Lang.Tr("ألعابه", "Its games")), ("○", Lang.Tr("رجوع", "Back")) }
        : new() { (LeftRight, Lang.Tr("تنقّل", "Move")), ("✕", Lang.Tr("اختر", "Select")), ("○", Lang.Tr("رجوع", "Back")) };
}
