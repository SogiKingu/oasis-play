// The mouse in the game browser, for a controller that is stuck or not there (the keys: LibraryWindow's KeyDown).
//   a click on a system's tile (the shelves) opens it; elsewhere a click on a system or a game brings it, a click on the chosen one (or a
//   double click) opens it, as ✕ does. No focus ring while the mouse is used: only a light mark under the pointer (MouseMoved.cs)
//   a click in the menu, on a button of a game's page or on a row of its settings does it at once (a setting: the chosen row changes)
//   the wheel moves the rows of the shelves' tiles and of the grid, the choice in the other views, the systems over the chips, the list of a
//   game's page; the right button opens / closes the menu; the mouse's back button goes back
//   the bar at the bottom: each item is a button (Exit closes Oasis Play)
// What is where comes from the last picture drawn (LibraryView.Hits), so every layout and theme works the same way.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Hit = OasisPlay.Library.LibraryView.HitKind;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    static readonly Cursor Arrow = new(StandardCursorType.Arrow), Hand = new(StandardCursorType.Hand), NoPointer = new(StandardCursorType.None);
    double wheelSum, zoomSum;   // (a touchpad turns the wheel in small parts: a step for every whole one)
    Point? lastPointer;

    void Mouse()
    {
        // (a question before a game, in this program on Windows, answered with the other one: the bar follows it too)
        Ds.KeyModeChanged += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (v.KeyMode != Ds.KeyMode) KeysUsed(Ds.KeyMode); });
        // (a card over the games takes its own clicks: a press on it is the mouse or touch too, before its button acts)
        MouseMoved.Changed += MouseOrKeys; Closed += (_, _) => MouseMoved.Changed -= MouseOrKeys;
        coverLayer.AddHandler(PointerPressedEvent, (_, _) => KeysUsed(true), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        v.PointerMoved += (_, e) =>
        {
            // (the first one comes from the window appearing under the pointer, not from a hand on the mouse)
            // (measured from the last place that counted, not from the last event: a mouse that reports every pixel moved less than
            // 3 px each time, so a slow hand never reached a button's highlight or its label)
            var p = e.GetPosition(v);
            if (lastPointer is not { } w) { lastPointer = p; return; }
            if (Math.Abs(p.X - w.X) + Math.Abs(p.Y - w.Y) < 3) return;
            lastPointer = p;
            KeysUsed(true);   // (a hand on the mouse: the bar shows the keys and Exit before the first click)
            v.MouseAt = e.Pointer.Type == PointerType.Mouse ? p : null; if (v.UnderChanged()) v.InvalidateVisual();   // (a finger leaves no mark behind)
            var at = v.HitAt(p);
            v.Cursor = at != null && running == null && v.Busy == null ? Hand : Arrow;
            int hov = at is { kind: Hit.Button } hb ? hb.i : at is { kind: Hit.PageButton, i: 3 } ? LibraryView.HoverBack : at is { kind: Hit.PageButton, i: 10 or 11 } hp ? LibraryView.HoverBefore + hp.i - 10 : at is { kind: Hit.PageButton, i: 4 } ? LibraryView.HoverFilm : at is { kind: Hit.PageButton, i: 5 } ? LibraryView.HoverShot : at is { kind: Hit.PageButton, i: 7 or 8 } sh ? LibraryView.HoverShot + sh.i - 6 : at is { kind: Hit.Top } ht ? 10000 + ht.i : at is { kind: Hit.OptArrow } ha ? 30000 + ha.i : at is { kind: Hit.ModOptArrow } hm ? 40000 + hm.i : -1;
            foreach (var (box, pad) in v.StateHits) if (box.Contains(p)) { hov = 20000 + pad; v.Cursor = Hand; }   // (a state's button: LibraryStates.cs)
            if (hov != v.Hover) { v.Hover = hov; v.TipQuiet = -1; v.InvalidateVisual(); }
        };
        // the mouse left the window (or the window went to the back): no button is under it any more, so no tip stays on screen
        v.PointerExited += (_, _) => { lastPointer = null; v.MouseAt = null; if (v.UnderChanged()) v.InvalidateVisual(); if (v.Hover != -1) { v.Hover = -1; v.InvalidateVisual(); } };
        Deactivated += (_, _) => { MouseMoved.Forget(); v.MouseAt = null; if (v.UnderChanged() || v.Hover != -1) { v.Hover = -1; v.InvalidateVisual(); } };
        v.PointerPressed += (_, e) =>
        {
            e.Handled = true; if (running != null || v.Busy != null) return;
            var pt = e.GetCurrentPoint(v); KeysUsed(true);
            if (e.ClickCount >= 2 && (DateTime.Now - clickOpened).TotalMilliseconds < 700) return;   // (a double click on a tile that one click opened: its second one is not for the game that came under it)
            if (settingsShown && pt.Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed) return;   // (Settings under the bar: only its tabs and the window's buttons)
            switch (pt.Properties.PointerUpdateKind)
            {
                case PointerUpdateKind.RightButtonPressed: if (!v.MenuOpen && v.InGames && !v.InPage && v.Look == "grid" && v.HitAt(pt.Position) is { kind: Hit.Game } rg) { v.ChooseHere(rg.i); SetHelp(); } Press(Pads.Start); return;   // (the menu, or closes it)
                case PointerUpdateKind.XButton1Pressed: Press(Pads.East); return;     // (the mouse's back button)
                case PointerUpdateKind.LeftButtonPressed:
                    // a window: the top bar's empty places move it, two clicks there make it big / small again
                    if (v.Windowed && v.HitAt(pt.Position) == null && pt.Position.Y < v.SettingsBarPx)
                    { if (e.ClickCount >= 2) MaxWindow(); else BeginMoveDrag(e); return; }
                    if (StateClick(pt.Position)) return;   // (a state's button, or beside an alert card: LibraryStates.cs)
                    Click(pt.Position, e.ClickCount >= 2); return;
            }
        };
        v.PointerWheelChanged += (_, e) =>
        {
            e.Handled = true; if (running != null || v.Busy != null || settingsShown) return;
            KeysUsed(true); RowAgain(); v.MouseAt = e.GetPosition(v);   // (what is under the pointer is what moves)
            // Ctrl + the wheel: the grid's covers bigger (up) / smaller (down), a step a notch (LibraryViews.cs)
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control)) { zoomSum += e.Delta.Y; while (Math.Abs(zoomSum) >= 1) { int by = Math.Sign(zoomSum); zoomSum -= by; CtrlWheel(by); } return; }
            wheelSum += -e.Delta.Y;
            while (Math.Abs(wheelSum) >= 1) { int by = Math.Sign(wheelSum); wheelSum -= by; Wheel(by); }
        };
    }

    /// the keyboard or the mouse (true), or the controller (false) was used last: the bar shows its keys or buttons; the pointer hides with the controller
    void KeysUsed(bool keys)
    {
        if (!keys) MouseMoved.Mouse = false;   // (a controller's press: the ring is back, MouseMoved.cs)
        Ds.SetKeyMode(keys);   // (the cards over the games and the questions before a game follow it: Ds.Keys)
        if (keys && v.Cursor == NoPointer) v.Cursor = Arrow;
        if (v.KeyMode == keys) return;
        v.KeyMode = keys; if (!keys) v.Cursor = NoPointer;
        SetHelp(); v.InvalidateVisual();
    }

    /// the wheel: by 1 the next one, -1 the one before, the way this screen moves (down a list, along a row)
    void Wheel(int by)
    {
        if (updCard.IsVisible) return;
        if (v.InPage && !v.MenuOpen && v.View != PageView.Manual) { if (!v.ShotBig) v.WheelPage(by); v.InvalidateVisual(); return; }   // (a game's page: its list, GamePage.cs)
        if (v.InGames && !v.MenuOpen && v.Query == null && v.MouseAt is { } mp && v.ChipsBox.Contains(mp)) { NextSystem(by, false); v.InvalidateVisual(); return; }   // (over the chips: the system before or after, its games under it)
        if (!v.InGames && !v.MenuOpen && v.Look == "wheel") { if (by > 0 || v.Sys > 0) Press(by > 0 ? Pads.Down : Pads.Up); return; }   // (the wheel's systems go up and down: the sides, sent here before, do nothing there)
        if (v.WheelRows(by)) { Moved(); v.InvalidateVisual(); return; }   // (the shelves' tiles and the grid: a row, as a page is scrolled)
        int next = Lang.En ? Pads.Right : Pads.Left, before = Lang.En ? Pads.Left : Pads.Right;   // (in Arabic the next one is on the left)
        bool row = !v.MenuOpen && !v.InPage;   // (the systems and the games are rows)
        if (row && v.InGames && v.OwnGames && v.Look is ("shelves" or "wheel")) { if (by > 0 || v.Look == "wheel" && v.Game > 0 || v.Look == "shelves" && v.ShelfNow > 0) Press(by > 0 ? Pads.Down : Pads.Up); return; }   // (theirs go down)
        Press(row ? (by > 0 ? next : before) : by > 0 ? Pads.Down : Pads.Up);
    }

    /// Ctrl + the wheel: up bigger, down smaller (the grid's covers; nothing on the other screens, the browser's way of zooming)
    void CtrlWheel(int by) { if (!v.MenuOpen && v.Query == null) CoverStep(by > 0 ? 1 : -1); }

    void Click(Point p, bool twice)
    {
        var hit = v.HitAt(p); RowAgain();   // (the arrows start from the games' row again)
        if (updCard.IsVisible && hit is not { kind: Hit.Top, i: LibraryView.TopBrand }) HideUpdates();   // (a click outside the updates' card puts it away)
        if (v.MenuOpen && hit is not { kind: Hit.Menu or Hit.MenuPanel or Hit.Button }) { Press(Pads.East); return; }   // (outside the menu: it closes)
        if (hit is not { } h)
        {
            if (v.InPage && v.View == PageView.Manual) Press(Pads.South);   // (the manual's page: bigger, or whole again)
            return;
        }
        switch (h.kind)
        {
            case Hit.Button: if (h.i == LibraryView.ExitCode) Close(); else if (h.i == LibraryView.WindowCode) ToggleWindow(); else if (h.i >= 2000) RowAction(h.i); else Press(h.i); break;
            case Hit.Menu: v.MenuSel = h.i; Press(Pads.South); break;
            case Hit.PageButton when h.i == 0: v.PageFocus = 0; Press(Pads.South); break;   // (Play)
            case Hit.PageButton when h.i == 2: v.PageFocus = LibraryView.FocusCover; ShowCoverFix(); break;   // («الغلاف غلط؟», LibraryCover.cs)
            case Hit.PageButton when h.i == 9: v.PageFocus = LibraryView.FocusFriend; WithFriend(); break;   // («العب مع صاحبك»: LibraryFriends.cs)
            case Hit.PageButton when h.i == 4: v.PageFocus = LibraryView.FocusVideo; ShowVideo(); break;   // (the game's video, LibraryVideo.cs)
            case Hit.PageButton when h.i is 7 or 8: ShotDo(h.i - 6); break;
            case Hit.PageButton when h.i is 5 or 6: v.ModSide = false; ShowShot(h.i == 5); break;   // (the picture from inside the game: LibraryShot.cs)
            case Hit.PageButton when h.i == 3: if (v.View == PageView.Manual || v.ShotBig) Press(Pads.East); else LeavePage(); break;   // («رجوع»)
            case Hit.PageButton when h.i is 10 or 11: Press(h.i == 11 ? Pads.Right : Pads.Left); break;   // (the manual's pages)
            case Hit.PageButton: if (v.CurSystem is { } fs && v.CurGame is { } fg) Favorite(fs, fg); break;
            case Hit.PageTab: ShowTab((PageView)h.i); v.OptSel = 0; SetHelp(); break;
            case Hit.Option:
                // a setting or a cheat: the first click chooses its row, the next ones change it (the manual's row opens it)
                // (a cheat, or on a mod's switch itself: at once)
                v.ModSide = false; if (v.TabNow == PageView.Manual) OpenManual(); else if (v.TabNow == PageView.Cheats || v.OnSwitch(p, h.i)) { v.PageFocus = 1; v.OptSel = h.i; ChangeOpt(1); SetHelp(); } else if (v.PageFocus == 1 && v.OptSel == h.i) ChangeOpt(1); else { v.PageFocus = 1; v.OptSel = h.i; SetHelp(); }
                break;
            case Hit.ModOpt:   // (a mod's choice in the box beside the list: the first click chooses it, the next ones change it)
                v.PageFocus = LibraryView.FocusRows; if (v.ModSide && v.ModSideSel == h.i) ModPick(1); else { v.ModSide = true; v.ModSideSel = h.i; } SetHelp(); break;
            case Hit.ModOptArrow:
                v.PageFocus = LibraryView.FocusRows; v.ModSide = true; v.ModSideSel = h.i / 2; ModPick(h.i % 2 == 1 ? 1 : -1); SetHelp(); break;
            case Hit.OptArrow:   // (an arrow of a setting's value: that row, the value before or the next one)
                v.PageFocus = LibraryView.FocusRows; v.OptSel = h.i / 2; ChangeOpt(h.i % 2 == 1 ? 1 : -1); SetHelp();
                break;
            // (a double click opens the one its first click chose: the row slides it away from under the pointer meanwhile)
            case Hit.System when !v.InGames:
                v.SysZone = 0; if (v.Look == "shelves") { v.ChooseTile(h.i); v.ListChanged(); clickOpened = DateTime.Now; Press(Pads.South); } else if (v.Sys == h.i || twice) { clickOpened = DateTime.Now; Press(Pads.South); } else { v.Sys = h.i; v.SysPick = 0; Moved(); }
                break;
            case Hit.SysGame when !v.InGames: v.SysZone = 1; v.SysPick = h.i; clickOpened = DateTime.Now; Press(Pads.South); break;
            case Hit.Chip: if (v.Query != null) EndSearch(); if (v.Sys != h.i) { v.Sys = h.i; v.ListChanged(); } Open(v.Systems[h.i]); break;
            case Hit.Top: TopAction(h.i); break;
            case Hit.Game when v.InGames && !v.InPage && v.OwnGames && v.Look == "shelves" && v.ShelfHits.FindLast(x => x.box.Contains(p)) is { box.Width: > 0 } on:   // (the same game can stand on two shelves)
                if (v.ShelfNow == on.shelf && v.Game == h.i || twice) Press(Pads.South); else { v.ShelfTo(on.shelf, on.at); v.GameSince = DateTime.Now; Moved(); }
                break;
            case Hit.Game when v.InGames && !v.InPage:
                if (v.Game == h.i || twice) Press(Pads.South); else { v.ChooseHere(h.i); v.GameSince = DateTime.Now; Moved(); }
                break;
        }
        v.InvalidateVisual();
    }
    /// a button of the top bar, clicked or pressed with the arrows on it (LibraryZones.cs)
    void TopAction(int code)
    {
        // Settings shown: the player and the update button open their sections there (a new version waiting still goes in at once)
        if (settingsShown && code == LibraryView.TopPlayers) { sView?.GoTo("players"); return; }
        if (settingsShown && code is not (LibraryView.TopGames or LibraryView.TopMin or LibraryView.TopMax or LibraryView.TopClose or LibraryView.TopWindow or LibraryView.TopBrand)) return;
        switch (code)
        {
            case LibraryView.TopGames: if (settingsShown) HideSettings(false); else if (v.InPage) LeavePage(); break;
            case LibraryView.TopSettings: Open(new LibSystem { Name = "settings" }); break;
            case LibraryView.TopPlayers: Open(new LibSystem { Name = "players" }); break;
            case LibraryView.TopBack: if (v.FavOnly || v.MultiOnly) Press(Pads.East); Press(Pads.East); break;   // (all the systems)
            case LibraryView.TopSearchOff: EndSearch(true); break;
            case LibraryView.TopSearchKeys: SearchKeys(); break;
            case LibraryView.TopSearch: if (v.KeyMode && !Ds.TenFoot) StartSearch(); else SearchKeys(); break;
            case LibraryView.TopSound: SwitchSound(); break;   // (LibraryQuick.cs)
            case LibraryView.TopFriends: ShowFriends(); break;   // (LibraryFriends.cs)
            case LibraryView.TopPick: PickGame(); break;   // («اختر لي لعبة»: LibraryPick.cs)
            case LibraryView.TopBrand: if (updCard.IsVisible) HideUpdates(); else ShowTopCard("brand"); break;   // (the logo: Oasis Play's own card, the same in Games and Settings: LibraryTopCard.cs)
            case LibraryView.TopView: ShowTopCard("view"); break;   // (the views and the covers' size)
            case LibraryView.TopWindow: ToggleWindow(); break;
            case LibraryView.TopMin: WindowState = WindowState.Minimized; break;
            case LibraryView.TopMax: MaxWindow(); break;
            case LibraryView.TopClose: Close(); break;
            case LibraryView.TopUpdate: ShowUpdateAsk(); break;   // (a new Oasis Play: the question, LibraryJobs.cs)
            case LibraryView.TopNote: NoteClick(); break;   // (a notice: what it says, or away)
            case LibraryView.TopSort: v.SortBy = (v.SortBy + 1) % LibraryView.SortNames.Length; v.ListChanged(); v.Game = 0; v.GamePos = v.GameTarget(); break;
        }
        v.InvalidateVisual();
    }
    DateTime clickOpened;   // when a click opened a system
    /// the mouse taken up, or a key or a controller after it: the ring goes or comes back, in the cards over the games too
    void MouseOrKeys()
    {
        // (the shelves' tiles show no chosen one with the mouse: the first key only shows where it is, LibraryWindow.Press)
        ringAt = !MouseMoved.Mouse && !v.InGames && v.Look == "shelves" && !v.MenuOpen && v.Area == LibraryView.Zone.Row && v.Query == null && !v.NoGames && v.Pick == null && v.Alert == null && v.Busy == null
            && !(settingsShown || WhoOpen || FriendsOpen || CoverOpen || JoinOpen || TopCardOpen || updCard.IsVisible || Starting || card.Asking || GameHeld) ? Environment.TickCount64 : -1000;
        if (!MouseMoved.Mouse) v.LetGo();
        if (MouseMoved.Mouse && settingsShown) Setup.SettingsView.KeysLast = true;
        if (WhoOpen) PaintWho(); if (FriendsOpen) PaintFriends(false); if (CoverOpen) PaintCover(); if (JoinOpen) PaintJoin(); if (TopCardOpen) CardAgain();
        SetHelp(); if (Away()) Kick(); v.InvalidateVisual();
    }
    long ringAt = -1000;   // when a press brought the ring back on the shelves' tiles: that press only shows it (not one that comes later)
    void Moved() { SetHelp(); if (Away()) Kick(); }

    /// a test: clicks one after another, every 0.4 s, after the presses: "x:y" parts of the screen (0..1), "x:y:2" a double click, "x:y:0" only moved there, "r" the right button
    void Clicks(string list)
    {
        if (list == "") return;
        var q = new Queue<string>(list.Split(',', StringSplitOptions.RemoveEmptyEntries));
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        t.Tick += (_, _) =>
        {
            if (!q.TryDequeue(out var c)) { t.Stop(); return; }
            if (running != null || v.Busy != null) return;
            KeysUsed(true); MouseMoved.Mouse = true;
            if (c == "r") { Press(Pads.Start); return; }
            var a = c.Split(':'); if (a.Length < 2) return;
            var p = new Point(double.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture) * v.Bounds.Width, double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) * v.Bounds.Height);
            Ui.Log($"library: test click {c} on {v.HitAt(p)?.ToString() ?? "nothing"}");
            v.MouseAt = p; v.InvalidateVisual(); if (a.Length > 2 && a[2] == "0") return;   // (only there, no click)
            if (StateClick(p)) return;   // (as a real click: a state's button, or a card over the games, first)
            Click(p, a.Length > 2 && a[2] == "2");
        };
        DispatcherTimer.RunOnce(t.Start, TimeSpan.FromMilliseconds(Arg("--press").Length * 250 + 600));
    }
}
