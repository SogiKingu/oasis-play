// The buttons pressed on a game's page, in its settings, its cheats and its manual (what they look like: GamePage.cs).
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    void OpenPage()
    {
        if (v.CurSystem is not { } s || v.CurGame is not { } g || g.Name.StartsWith("━━")) return;   // (a title row of the multiplayer list has no page)
        v.InPage = true; v.PageSel = 0; v.View = PageView.Main; v.Said = "";
        var info = v.Info = s.Name == "bench" ? null : GameInfo.For(s, g); SetHelp(); if (info == null) return;
        _ = Task.Run(() => { info.More(); Dispatcher.UIThread.Post(() => { if (v.Info == info) v.InvalidateVisual(); }); });
    }
    void LeavePage() { v.InPage = false; v.View = PageView.Main; v.Info = null; SetHelp(); }

    void PagePress(int b, Func<int, int> side, LibSystem s)
    {
        if (v.CurGame is not { } game) { LeavePage(); return; }
        switch (v.View) { case PageView.Settings or PageView.Cheats: OptionPress(b, side); return; case PageView.Manual: ManualPress(b); return; }
        int one = v.Row1().Count, two = v.Row2().Count; v.PageSel = Math.Clamp(v.PageSel, 0, one + two - 1); bool second = v.PageSel >= one; int at = second ? v.PageSel - one : v.PageSel;
        if (side(b) != 0) v.PageSel = (second ? one : 0) + Math.Clamp(at + side(b), 0, (second ? two : one) - 1);
        else if (b == Pads.Down && !second && two > 0) v.PageSel = one + Math.Min(at, two - 1);
        else if (b == Pads.Up && second) v.PageSel = Math.Min(at, one - 1);
        else if (b == Pads.North) Favorite(s, game);
        else if (b is Pads.East or Pads.West) LeavePage();
        else if (b == Pads.South)
            switch (v.PageChosen())
            {
                case PageBtn.Play: Play(s, game); break;
                case PageBtn.Favorite: Favorite(s, game); break;
                case PageBtn.Settings: OpenOptions(PageView.Settings); break;
                case PageBtn.Cheats: OpenOptions(PageView.Cheats); break;
                case PageBtn.Manual: OpenManual(); break;
            }
    }

    // ---------------- settings and cheats
    void OpenOptions(PageView which)
    {
        var info = v.Info!;
        // (read again: the in-game menu may have changed them since the page was opened)
        if (which == PageView.Settings) { foreach (var x in info.Settings) x.Value = 0; GameSetting.Load(info.Key, info.Settings); }
        else try { info.CheatVals = Setup.Cheats.Values(info.Cheats!); } catch (Exception e) { Ui.Log("library: cheats: " + e.Message); }
        v.View = which; v.OptSel = 0; v.Said = ""; v.OptOld = v.OptNow(); SetHelp();
    }
    void OptSet(int i, int val) { if (v.View == PageView.Settings) v.Info!.Settings[i].Value = val; else v.Info!.CheatVals[i] = val; }
    void OptionPress(int b, Func<int, int> side)
    {
        int n = v.Options, rows = n + 2;
        if (b == Pads.Down) v.OptSel = (v.OptSel + 1) % rows;
        else if (b == Pads.Up) v.OptSel = (v.OptSel - 1 + rows) % rows;
        else if (b is Pads.East or Pads.West) { for (int i = 0; i < n; i++) OptSet(i, v.OptOld[i]); v.View = PageView.Main; v.Said = ""; }   // (back: nothing kept)
        else if (v.OptSel < n && (side(b) != 0 || b == Pads.South))
        {
            int count = v.View == PageView.Settings ? v.Info!.Settings[v.OptSel].Values.Length + 1 : v.Info!.Cheats!.items[v.OptSel].opts.Count;
            OptSet(v.OptSel, (v.OptNow()[v.OptSel] + (side(b) == -1 ? -1 : 1) + count) % count); v.Said = "";
        }
        else if (b == Pads.South && v.OptSel == n) { for (int i = 0; i < n; i++) OptSet(i, 0); v.Said = ""; }
        else if (b == Pads.South) SaveOptions();
        SetHelp();
    }
    void SaveOptions()
    {
        var info = v.Info!; var was = v.View;
        try
        {
            if (was == PageView.Settings) { GameSetting.Save(info.Key, info.Settings); Ui.Log($"library: settings of {info.Key}: {string.Join(", ", info.Settings.Where(x => x.Value > 0).Select(x => x.Id + "=" + x.Saved))}"); }
            else if (v.OptChanged) { Setup.Cheats.Set(info.Cheats!, info.CheatVals); Setup.Cheats.SetVersions(info.Emu, info.Rom, info.Cheats!, info.CheatVals); Ui.Log($"library: cheats of {Path.GetFileName(info.Rom)}: {string.Join(",", info.CheatVals)}"); }
            v.OptOld = v.OptNow(); v.Said = Lang.Tr("انحفظت، وتشتغل لما تفتح اللعبة", "Saved: they work when you start the game");
            // said for a moment, then back to the page
            DispatcherTimer.RunOnce(() => { if (v.Info == info && v.View == was && v.Said != "" && !v.OptChanged) { v.View = PageView.Main; v.Said = ""; v.PageSel = 0; SetHelp(); v.InvalidateVisual(); } }, TimeSpan.FromMilliseconds(1100));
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
        if (b is Pads.East or Pads.West) { v.View = PageView.Main; v.Pages = new(); }
        else if (b is Pads.Right or Pads.R1) Turn(1);
        else if (b is Pads.Left or Pads.L1) Turn(-1);
        else if (b == Pads.South) { v.Zoomed = !v.Zoomed; v.ZoomY = 0; }
        else if (b is Pads.Down or Pads.Up) { if (v.Zoomed) v.ZoomY = Math.Max(0, v.ZoomY + (b == Pads.Down ? 0.3 : -0.3)); else Turn(b == Pads.Down ? 1 : -1); }
        SetHelp();
    }
}
