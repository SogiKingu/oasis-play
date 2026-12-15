// The buttons pressed on a game's page, in its settings, its cheats and its manual (what they look like: GamePage.cs).
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    void OpenPage()
    {
        if (v.CurSystem is not { } s || v.CurGame is not { } g || g.Name.StartsWith("━━")) return;   // (a title row of the multiplayer list has no page)
        v.InPage = true; v.PageFocus = 0; v.OptSel = 0; v.View = PageView.Main; v.Said = "";
        var info = v.Info = s.Name == "bench" ? null : GameInfo.For(s, g); SetHelp(); if (info == null) return;
        _ = Task.Run(() => { info.More(); Dispatcher.UIThread.Post(() => { if (v.Info == info) { SetHelp(); v.InvalidateVisual(); } }); });
    }
    void LeavePage() { v.InPage = false; v.View = PageView.Main; v.Info = null; SetHelp(); }

    void PagePress(int b, Func<int, int> side, LibSystem s)
    {
        if (v.CurGame is not { } game) { LeavePage(); return; }
        if (v.View == PageView.Manual) { ManualPress(b); return; }
        var tabs = v.Tabs(); bool rows = tabs.Count > 0;
        // the shoulders: the tab before / after as seen on the screen (L1 left, R1 right; in Arabic the first tab is on the right)
        if (b is Pads.L1 or Pads.R1 && tabs.Count > 1)
        {
            int dir = (b == Pads.R1) == Lang.En ? 1 : -1, at = tabs.IndexOf(v.TabNow);
            int to = Math.Clamp(at + dir, 0, tabs.Count - 1); if (to != at) { ShowTab(tabs[to]); v.OptSel = 0; }
            SetHelp(); return;
        }
        if (b == Pads.North) { Favorite(s, game); SetHelp(); return; }
        if (v.PageFocus == 0)
        {
            // Play: the rows are above it towards the end side (up, or the arrow towards them)
            if (rows && (b == Pads.Up || side(b) == 1)) { v.PageFocus = 1; v.OptSel = Math.Clamp(v.OptSel, 0, Math.Max(0, v.Options - 1)); }
            else if (b == Pads.South) Play(s, game);
            else if (b is Pads.East or Pads.West) LeavePage();
            SetHelp(); return;
        }
        // the rows
        int n = v.Options; var tab = v.TabNow;
        if (b == Pads.Down) { if (v.OptSel < n - 1) v.OptSel++; else v.PageFocus = 0; }
        else if (b == Pads.Up) v.OptSel = Math.Max(0, v.OptSel - 1);
        else if (b == Pads.East) v.PageFocus = 0;   // (back one step: to Play)
        else if (tab == PageView.Manual) { if (b == Pads.South || side(b) != 0) OpenManual(); }
        else if (b == Pads.West)
        {
            // □: every setting back to Setup / every cheat off, kept at once
            for (int i = 0; i < n; i++) OptSet(i, 0); SaveOptions();
        }
        else if (b == Pads.South) Play(s, game);   // (✕ plays from anywhere on the page, as the mockup's bar says)
        else if (side(b) != 0) ChangeOpt(side(b));
        SetHelp();
    }
    /// the chosen row's next (1) or previous (-1) value, kept at once. As seen on the screen: the arrow towards the end side is the next one
    void ChangeOpt(int by)
    {
        if (v.Info == null || v.OptSel >= v.Options || v.TabNow == PageView.Manual) return;
        int count = v.TabNow == PageView.Settings ? v.Info.Settings[v.OptSel].Values.Length + 1 : v.Info.Cheats!.items[v.OptSel].opts.Count;
        OptSet(v.OptSel, (v.OptNow()[v.OptSel] + by + count) % count); SaveOptions();
    }

    // ---------------- settings and cheats
    /// a tab shown (its values read again: the in-game menu may have changed them since the page was opened)
    void ShowTab(PageView which)
    {
        var info = v.Info; if (info == null) return;
        if (which == PageView.Settings) { foreach (var x in info.Settings) x.Value = 0; GameSetting.Load(info.Key, info.Settings); }
        else if (which == PageView.Cheats) try { info.CheatVals = Setup.Cheats.Values(info.Cheats!); } catch (Exception e) { Ui.Log("library: cheats: " + e.Message); }
        v.Tab = which; v.Said = "";
    }
    /// the page with a tab shown and its rows chosen (the round buttons under the row, a test's --page)
    void OpenOptions(PageView which) { if (v.Info == null) return; if (which == PageView.Manual) { OpenManual(); return; } ShowTab(which); v.PageFocus = 1; v.OptSel = 0; SetHelp(); }
    void OptSet(int i, int val) { if (v.TabNow == PageView.Settings) v.Info!.Settings[i].Value = val; else v.Info!.CheatVals[i] = val; }
    /// a change is kept at once (for this game only): "saved" said under the rows for a moment
    void SaveOptions()
    {
        var info = v.Info!; var tab = v.TabNow;
        try
        {
            if (tab == PageView.Settings) { GameSetting.Save(info.Key, info.Settings); Ui.Log($"library: settings of {info.Key}: {string.Join(", ", info.Settings.Where(x => x.Value > 0).Select(x => x.Id + "=" + x.Saved))}"); }
            else { Setup.Cheats.Set(info.Cheats!, info.CheatVals); Setup.Cheats.SetVersions(info.Emu, info.Rom, info.Cheats!, info.CheatVals); Ui.Log($"library: cheats of {Path.GetFileName(info.Rom)}: {string.Join(",", info.CheatVals)}"); }
            var said = v.Said = Lang.Tr("انحفظت، وتشتغل لما تفتح اللعبة", "Saved: it works when you start the game");
            DispatcherTimer.RunOnce(() => { if (v.Said == said) { v.Said = ""; v.InvalidateVisual(); } }, TimeSpan.FromMilliseconds(1600));
        }
        catch (Exception e) { Ui.Log("library: not saved: " + e.Message); v.Said = Lang.Tr("ما انحفظت: ", "Not saved: ") + e.Message; }
    }

    // ---------------- the manual
    string manualDir = ""; DateTime manualLook; bool manualAll;
    void OpenManual()
    {
        try { manualDir = OasisPlay.Manual.Pages(v.Info!.Manual!); } catch (Exception e) { Ui.Log("library: manual: " + e.Message); return; }
        Ui.Log("library: manual " + v.Info.Manual); v.View = PageView.Manual; v.PageNo = 0; v.Zoomed = false; v.ZoomY = 0; v.Pages = new(); v.PagesWhy = ""; manualAll = false; manualLook = default; ManualLook(); SetHelp();
    }
    /// the pages made so far (the first time they come one after another)
    void ManualLook()
    {
        if (manualAll || (DateTime.Now - manualLook).TotalSeconds < 0.7) return;
        manualLook = DateTime.Now; manualAll = OasisPlay.Manual.Done(manualDir); var l = OasisPlay.Manual.List(manualDir);
        if (!manualAll && !OperatingSystem.IsWindows() && l.Count > 0) l.RemoveAt(l.Count - 1);   // (pdftoppm is still writing the last one)
        var why = l.Count > 0 ? "" : manualAll ? OasisPlay.Manual.Why(manualDir) : "The manual is being prepared…|الكتيّب يتجهز…";
        if (l.Count != v.Pages.Count || why != v.PagesWhy) { v.Pages = l; v.PagesWhy = why; SetHelp(); v.InvalidateVisual(); }
    }
    void ManualPress(int b)
    {
        // (like the in-game menu's: right is the next page, as the pages of an English book turn)
        void Turn(int by) { int to = Math.Clamp(v.PageNo + by, 0, Math.Max(0, v.Pages.Count - 1)); if (to != v.PageNo) { v.PageNo = to; v.ZoomY = 0; } }
        if (b is Pads.East or Pads.West) { v.View = PageView.Main; v.Pages = new(); v.PageFocus = 1; v.Tab = PageView.Manual; }
        else if (b is Pads.Right or Pads.R1) Turn(1);
        else if (b is Pads.Left or Pads.L1) Turn(-1);
        else if (b == Pads.South) { v.Zoomed = !v.Zoomed; v.ZoomY = 0; }
        else if (b is Pads.Down or Pads.Up) { if (v.Zoomed) v.ZoomY = Math.Max(0, v.ZoomY + (b == Pads.Down ? 0.3 : -0.3)); else Turn(b == Pads.Down ? 1 : -1); }
        SetHelp();
    }
}
