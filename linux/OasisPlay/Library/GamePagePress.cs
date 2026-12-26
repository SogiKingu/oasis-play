// The buttons pressed on a game's page, in its settings, its cheats and its manual (what they look like: GamePage.cs).
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    void OpenPage()
    {
        if (v.CurSystem is not { } s || v.CurGame is not { } g || g.Name.StartsWith("━━")) return;   // (a title row of the multiplayer list has no page)
        v.InPage = true; v.ShotBig = false; v.ShotAt = null; v.PageFocus = 0; v.OptSel = 0; v.View = PageView.Main; v.Said = ""; v.ModType = "";
        var info = v.Info = s.Name == "bench" ? null : GameInfo.For(s, g); SetHelp(); if (info == null) return;
        _ = Task.Run(() => { info.More(); Dispatcher.UIThread.Post(() => { if (v.Info == info) { if (info.Emu is "cemu" or "rpcs3" || LibraryView.IsMods(v.TabNow)) LoadMods(info); SetHelp(); v.InvalidateVisual(); } });
            // a Switch game whose file does not say its number: by its name in the store's list (the internet: after the rest of the page)
            if (info.Emu == "lichii" && info.TitleId == "" && ModStore.IdByName(info.Rom) is { } byName) Dispatcher.UIThread.Post(() => { info.TitleId = byName; if (v.Info == info) { if (LibraryView.IsMods(v.TabNow)) LoadMods(info); SetHelp(); v.InvalidateVisual(); } });
        });   // (Wii U / PS3: on the PC, looked at once, so a game with none has no Mods tab)
    }
    void LeavePage() { v.InPage = v.ShotBig = false; v.View = PageView.Main; v.Info = null; SetHelp(); }

    // The arrows on the page go by what is on the screen: the cover's column («الغلاف غلط؟» over Favourite over Play) at the start side, the tabs and their rows
    // at the end side. Play: ▲ Favourite, ▼ or the arrow towards the end side the rows. Favourite: ▼ Play, towards the end side the rows.
    // The tab pills: ◀ ▶ the tabs (past the first one, towards the start side: Favourite), ▼ / ✕ the rows. The rows: ▲ ▼ one row (above
    // the first one the tabs, under the last one the picture from inside the game, then Play), ◀ ▶ the value, ✕ the next value or a cheat's switch, □ all back to Setup / off.
    // L1 / R1 the tabs from anywhere, △ Favourite, ○ back to the games from anywhere.
    void PagePress(int b, Func<int, int> side, LibSystem s)
    {
        if (v.CurGame is not { } game) { LeavePage(); return; }
        if (v.View == PageView.Manual) { ManualPress(b); return; }
        if (v.ShotBig) { ShotPress(b, side(b)); return; }   // (the bigger picture: LibraryShot.cs)
        var tabs = v.Tabs(); bool rows = tabs.Count > 0, shot = v.ShotAt != null;
        if (v.PageFocus == LibraryView.FocusShot && !shot) v.PageFocus = rows ? LibraryView.FocusRows : LibraryView.FocusPlay;
        if (!rows && v.PageFocus is LibraryView.FocusRows or LibraryView.FocusTabs) v.PageFocus = LibraryView.FocusPlay;
        // the shoulders: the tab before / after as seen on the screen (L1 left, R1 right; in Arabic the first tab is on the right)
        if (b is Pads.L1 or Pads.R1)
        {
            if (tabs.Count > 1)
            {
                int dir = (b == Pads.R1) == Lang.En ? 1 : -1, at = tabs.IndexOf(v.TabNow);
                int to = Math.Clamp(at + dir, 0, tabs.Count - 1); if (to != at) { ShowTab(tabs[to]); v.OptSel = 0; if (v.PageFocus == LibraryView.FocusShot) v.PageFocus = LibraryView.FocusRows; }
            }
            SetHelp(); return;
        }
        if (b == Pads.North) { Favorite(s, game); SetHelp(); return; }
        if (v.ModSide && (!LibraryView.IsMods(v.TabNow) || v.PageFocus != LibraryView.FocusRows || v.ModNow is not { Opts.Count: > 0 })) v.ModSide = false;
        if (v.ModSide) { ModSidePress(b, side(b)); SetHelp(); return; }
        if (b == Pads.East) { LeavePage(); return; }   // (○: back to the games, wherever the arrows are)
        int sd = side(b);   // (1: towards the end side, where the tabs and rows are; -1: towards the cover)
        switch (v.PageFocus)
        {
            case LibraryView.FocusPlay:
                if (b == Pads.Up) v.PageFocus = v.FriendOn ? LibraryView.FocusFriend : LibraryView.FocusFav;
                else if (rows && (b == Pads.Down || sd == 1)) EnterRows();
                else if (shot && sd == 1) v.PageFocus = LibraryView.FocusShot;
                else if (b == Pads.South) Play(s, game);
                else if (b == Pads.West) { LeavePage(); return; }   // (□ again: the page closes, as it opened)
                break;
            case LibraryView.FocusCover:
                if (b == Pads.Down) v.PageFocus = LibraryView.FocusFav;
                else if (sd == 1 && v.FilmOn) v.PageFocus = LibraryView.FocusVideo;
                else if (sd == 1 && rows) EnterRows();
                else if (b == Pads.South) { ShowCoverFix(); return; }   // (LibraryCover.cs)
                else if (b == Pads.West) { LeavePage(); return; }
                break;
            case LibraryView.FocusVideo:
                if (b == Pads.Down) v.PageFocus = LibraryView.FocusFav;
                else if (sd == -1) v.PageFocus = LibraryView.FocusCover;
                else if (rows && sd == 1) EnterRows();
                else if (b == Pads.South) { ShowVideo(); return; }   // (LibraryVideo.cs)
                else if (b == Pads.West) { LeavePage(); return; }
                break;
            case LibraryView.FocusFriend:   // («العب مع صاحبك»: LibraryFriends.cs)
                if (b == Pads.Up) v.PageFocus = LibraryView.FocusCover;
                else if (b == Pads.Down) v.PageFocus = LibraryView.FocusPlay;
                else if (sd == 1) v.PageFocus = LibraryView.FocusFav;
                else if (b == Pads.South) { WithFriend(); return; }
                else if (b == Pads.West) { LeavePage(); return; }
                break;
            case LibraryView.FocusFav:
                if (sd == -1 && v.FriendOn) { v.PageFocus = LibraryView.FocusFriend; break; }
                if (b == Pads.Up) v.PageFocus = LibraryView.FocusCover;
                else if (b == Pads.Down) v.PageFocus = LibraryView.FocusPlay;
                else if (rows && sd == 1) EnterRows();
                else if (b == Pads.South) Favorite(s, game);
                else if (b == Pads.West) { LeavePage(); return; }
                break;
            case LibraryView.FocusTabs:
                if (b is Pads.Down or Pads.South) EnterRows();
                else if (sd != 0)
                {
                    int to = tabs.IndexOf(v.TabNow) + sd;
                    if (to < 0) v.PageFocus = LibraryView.FocusFav;   // (past the first tab: the cover's column)
                    else if (to < tabs.Count) { ShowTab(tabs[to]); v.OptSel = 0; }
                    else if (shot) v.PageFocus = LibraryView.FocusShot;   // (past the last one: the picture beside the rows)
                }
                else if (b == Pads.West) { LeavePage(); return; }
                break;
            case LibraryView.FocusShot:
                if (b == Pads.South) { ShowShot(true); return; }
                if (b == Pads.Down) v.PageFocus = LibraryView.FocusPlay;
                else if (b == Pads.Up && rows) v.PageFocus = LibraryView.FocusTabs;
                else if (sd == -1) { if (rows) EnterRows(); else v.PageFocus = LibraryView.FocusPlay; }
                else if (b == Pads.West) { LeavePage(); return; }
                break;
            default: RowPress(b, sd); break;
        }
        SetHelp();
    }
    void EnterRows() { v.PageFocus = LibraryView.FocusRows; v.OptSel = Math.Clamp(v.OptSel, 0, Math.Max(0, v.Options - 1)); }
    void RowPress(int b, int sd)
    {
        int n = v.Options; var tab = v.TabNow;
        if (b == Pads.Down) { if (v.OptSel < n - 1) v.OptSel++; else v.PageFocus = tab == PageView.Settings && v.ShotAt != null ? LibraryView.FocusShot : LibraryView.FocusPlay; }   // (under the last row: the picture from inside the game, then Play)
        else if (b == Pads.Up) { if (v.OptSel > 0) v.OptSel--; else v.PageFocus = LibraryView.FocusTabs; }
        else if (tab == PageView.Manual) { if (b == Pads.South) OpenManual(); }
        else if (LibraryView.IsMods(tab))
        {
            // ✕ on / off; towards the box beside (◀ in Arabic): into the mod's choices, when it has some
            if (v.ModNow is { Source: "filter" }) { if (sd != 0) ModTypeStep(sd); else if (b == Pads.South) ModTypeStep(1); }   // (the kind filter: ◀ ▶ or ✕, like a setting's value)
            else if (sd == 1 && v.ModNow is { Opts.Count: > 0 } om) { if (om.Installed) { v.ModSide = true; v.ModSideSel = 0; } else Say(Lang.Tr("شغّله أول عشان تغيّر خياراته", "Turn it on first to change its choices")); }
            else if (b == Pads.South) ToggleMod();   // (◀ ▶ never switch a mod: only ✕ does, so an arrow pressed by mistake installs nothing)
        }   // (no □ here: taking every mod out at once is too much for one button)
        else if (b == Pads.West)
        {
            // □: every setting back to Setup / every cheat off, kept at once
            for (int i = 0; i < n; i++) OptSet(i, 0); SaveOptions();
        }
        else if (b == Pads.South) ChangeOpt(1);   // (✕ on a row: its next value, a cheat's switch on / off; never the game)
        else if (sd != 0) ChangeOpt(sd);
    }
    /// the chosen row's next (1) or previous (-1) value, kept at once, round at the ends. As seen on the screen: the arrow towards the end
    /// side is the next one. A setting on Setup shows what Setup is ("4:3" with a small "Setup"): its own "4:3" next to it would look like
    /// no change, so a press goes on to the first value that looks different
    void ChangeOpt(int by)
    {
        if (v.Info == null || v.OptSel >= v.Options || v.TabNow == PageView.Manual) return;
        if (LibraryView.IsMods(v.TabNow))
        {
            if (v.ModNow is { Source: "filter" }) ModTypeStep(by); else ToggleMod();
            return;
        }
        bool set = v.TabNow == PageView.Settings; int i = v.OptSel;
        int count = set ? v.Info.Settings[i].Values.Length + 1 : v.Info.Cheats!.items[i].opts.Count;
        string Looks(int k) { if (!set) return k.ToString(); var st = v.Info.Settings[i]; return k > 0 ? st.Values[k - 1] : v.Info.Basic[i] is { Length: > 0 } bs ? bs : "setup"; }
        int now = v.OptNow()[i], to = (now + by + count) % count;
        // (a value of its own that is what Setup is: skipped, Setup stands for it; so the same steps both ways)
        bool Same(int k) => Looks(k) == Looks(now) || set && k > 0 && v.Info.Basic[i] != "" && Looks(k) == v.Info.Basic[i];
        for (int guard = 0; guard < count - 1 && to != now && Same(to); guard++) to = (to + by + count) % count;
        v.ArrowRow = i; v.ArrowDir = by; v.ArrowAt = DateTime.Now;
        DispatcherTimer.RunOnce(v.InvalidateVisual, TimeSpan.FromMilliseconds(260));   // (the lit arrow goes back)
        OptSet(i, to); SaveOptions();
    }

    // ---------------- settings and cheats
    /// a tab shown (its values read again: the in-game menu may have changed them since the page was opened)
    void ShowTab(PageView which)
    {
        var info = v.Info; if (info == null) return;
        if (which == PageView.Settings) { foreach (var x in info.Settings) x.Value = 0; GameSetting.Load(info.Key, info.Settings); }
        else if (LibraryView.IsMods(which)) { if (info.Emu == "lichii" && info.Mods is { } have) try { FpsSettle(info, false); ModStore.OwnAgain(info.TitleId, have); } catch (Exception e) { Ui.Log("mods: own: " + e.Message); } LoadMods(info); }
        else if (which == PageView.Cheats) try { info.CheatVals = Setup.Cheats.Values(info.Cheats!); } catch (Exception e) { Ui.Log("library: cheats: " + e.Message); }
        v.Tab = which; v.Said = "";
    }
    /// the page with a tab shown and its rows chosen (the round buttons under the row, a test's --page)
    void OpenOptions(PageView which) { if (v.Info == null) return; if (which == PageView.Manual) { OpenManual(); return; } ShowTab(which); v.PageFocus = 1; v.OptSel = 0; SetHelp(); }
    void OptSet(int i, int val) { if (v.TabNow == PageView.Settings) { v.Info!.Settings[i].Value = val; v.Info.ScreensBasic(); } else if (i < v.Info!.CheatVals.Length) v.Info.CheatVals[i] = val; }
    /// a change is kept at once (for this game only): "saved" said under the rows for a moment
    void SaveOptions()
    {
        var info = v.Info!; var tab = v.TabNow;
        try
        {
            if (tab == PageView.Settings) { GameSetting.Save(info.Key, info.Settings); Ui.Log($"library: settings of {info.Key}: {string.Join(", ", info.Settings.Where(x => x.Value > 0).Select(x => x.Id + "=" + x.Saved))}"); }
            else if (GameSetting.TestStore is { } ts) { Directory.CreateDirectory(ts); File.WriteAllText(Path.Combine(ts, "cheats.txt"), Path.GetFileName(info.Rom) + ": " + string.Join(",", info.CheatVals)); Ui.Log($"library: cheats (test, kept in {ts}): {string.Join(",", info.CheatVals)}"); }
            else { Setup.Cheats.Set(info.Cheats!, info.CheatVals); Setup.Cheats.SetVersions(info.Emu, info.Rom, info.Cheats!, info.CheatVals); Ui.Log($"library: cheats of {Path.GetFileName(info.Rom)}: {string.Join(",", info.CheatVals)}"); }
            var said = v.Said = Lang.Tr("انحفظت، وتشتغل لما تفتح اللعبة", "Saved: it works when you start the game");
            DispatcherTimer.RunOnce(() => { if (v.Said == said) { v.Said = ""; v.InvalidateVisual(); } }, TimeSpan.FromMilliseconds(1600));
        }
        catch (Exception e) { Ui.Log("library: not saved: " + e.Message); v.Said = Lang.Tr("ما انحفظت: ", "Not saved: ") + e.Message; }
    }

    // ---------------- the mods (ModStore.cs)
    /// the catalog's mods for this game, asked once a page (off the screen's thread)
    void LoadMods(GameInfo info)
    {
        if (info.TitleId == "" || info.Mods != null && info.ModsWhy == "" || info.ModsAsked) return;   // (the store not reached: asked again when the tab opens again)
        info.ModsAsked = true; info.ModsWhy = "";
        _ = Task.Run(() =>
        {
            List<StoreMod>? l = null; string why = "";
            if (info.Emu == "rpcs3") try { l = ModStore.Ps3List(info.Rom); } catch (Exception e) { Ui.Log("mods: RPCS3 patches: " + e.Message); why = e.Message; }
            else if (info.Emu == "cemu") try { l = ModStore.CemuList(info.TitleId, (info.Cheats?.items ?? new()).SelectMany(c => c.opts).SelectMany(o => o.codes).Select(c => c.Split('|')[0]).ToHashSet(StringComparer.OrdinalIgnoreCase)); } catch (Exception e) { Ui.Log("mods: Cemu packs: " + e.Message); why = e.Message; }
            else
            {
                // Switch: «أضف مود من جهازك» and the player's own mods at once, then the store's under them (no internet: his own still work)
                if (info.Mods == null) { var own = OwnMods(info); Dispatcher.UIThread.Post(() => { info.ModsComing = true; SetMods(info, own); }); }
                else Dispatcher.UIThread.Post(() => { info.ModsComing = true; v.InvalidateVisual(); });
                List<StoreMod> store = new(); StoreMod? f60 = null; var offNow = new List<string>();
                try { store = ModStore.List(info.TitleId); f60 = ModStore.Fps60(info.TitleId, store); }
                catch (Exception e) { Ui.Log("mods: the store: " + e.Message); why = Lang.Tr("ما قدرنا نوصل لمتجر Lichii. تأكد إن الإنترنت شغّال وافتح «المودات» من جديد.", "Could not reach Lichii's store. Check the internet and open Mods again."); }
                Ui.Log($"mods: {store.Count} in the store for {info.TitleId}");
                // the store's part: the «60 إطار» card when the store has a 60 FPS mod for this game, the kind filter when it has more than one kind, then the mods
                var rows = new List<StoreMod>(); if (f60 != null) rows.Add(new StoreMod { Id = "+60", Source = "fps60", Type = "fps", Tag = f60, Installed = f60.Installed });
                if (store.Select(ModStore.Kind).Distinct().Count() > 1) rows.Add(new StoreMod { Id = "+type", Source = "filter" });
                rows.AddRange(store);
                try { offNow = ModStore.FpsOne(info.TitleId); } catch (Exception e) { Ui.Log("mods: frame-rate clash: " + e.Message); }
                Dispatcher.UIThread.Post(() =>
                {
                    info.ModsComing = false; info.ModsWhy = why; info.ModsAsked = why == ""; var mine = (info.Mods ?? new()).Where(LibraryView.Mine).ToList();
                    if (offNow.Count > 0) { try { ModStore.OwnAgain(info.TitleId, mine); } catch { } if (v.Info == info) Say(FpsOffWords(offNow), 5000); }
                    SetMods(info, mine.Concat(rows).ToList());
                });
                return;
            }
            if (l != null) Ui.Log($"mods: {l.Count} for {info.TitleId} ({info.Emu})");
            Dispatcher.UIThread.Post(() => { info.ModsWhy = why; info.ModsAsked = l != null && why == ""; SetMods(info, l?.OrderBy(m => !LibraryView.Mine(m)).ToList()); });
        });
    }
    /// the tab's list changed: his own first, the store's under them; the chosen row stays on the same mod
    void SetMods(GameInfo info, List<StoreMod>? l)
    {
        bool here = v.Info == info && LibraryView.IsMods(v.TabNow); var was = here ? v.ModNow : null; info.Mods = l; if (v.Info != info) return;
        if (v.ModType != "" && !v.ModTypes().Any(k => k.kind == v.ModType)) v.ModType = "";   // (the kind picked is not in the new list)
        l = v.ModList;   // (the rows shown: with a kind picked, only that kind of the store's)
        if (LibraryView.IsMods(v.TabNow)) { int at = was == null || l == null ? -1 : l.FindIndex(m => m.Id == was.Id && m.Source == was.Source); v.OptSel = at >= 0 ? at : Math.Clamp(v.OptSel, 0, Math.Max(0, v.Options - 1)); }
        SetHelp(); v.InvalidateVisual();
    }
    static List<StoreMod> OwnMods(GameInfo info)
    {
        var l = new List<StoreMod> { new() { Id = "+add", Source = "add" } };
        try { l.AddRange(ModStore.Own(info.TitleId, InCheats(info.Cheats))); } catch (Exception e) { Ui.Log("mods: own: " + e.Message); }
        return l;
    }
    /// the folders the cheats tab switches, each with the name it has there ("Damage: x2")
    static Dictionary<string, (string ar, string en)> InCheats(Setup.CheatList? cheats)
    {
        var d = new Dictionary<string, (string, string)>();
        foreach (var c in cheats?.items ?? new()) foreach (var o in c.opts) foreach (var f in o.codes) if (f != "") d.TryAdd(f, c.opts.Count > 2 ? ($"{c.ar}: {o.ar}", $"{c.en}: {o.en}") : (c.ar, c.en));
        return d;
    }
    /// the kind filter: the next (1) or the kind before (-1), round at the ends; the chosen row stays on the filter
    void ModTypeStep(int by)
    {
        var all = new List<string> { "" }; all.AddRange(v.ModTypes().Select(k => k.kind)); if (all.Count < 2) return;
        v.ModType = all[(Math.Max(0, all.IndexOf(v.ModType)) + by + all.Count) % all.Count]; v.Said = "";
        if (v.ModList?.FindIndex(m => m.Source == "filter") is >= 0 and var at) v.OptSel = at;
        v.ArrowRow = v.OptSel; v.ArrowDir = by; v.ArrowAt = DateTime.Now; DispatcherTimer.RunOnce(v.InvalidateVisual, TimeSpan.FromMilliseconds(260));
        Ui.Log($"mods: shown: {(v.ModType == "" ? "every kind" : v.ModType)}"); SetHelp(); v.InvalidateVisual();
    }
    static string FpsOffWords(List<string> off) => Lang.Tr($"انطفى \u200E{string.Join("، ", off)}\u200E: مود الإطارات حق المتجر مثبّت، وما يشتغلون مع بعض", $"Switched off: {string.Join(", ", off)}. The store's frame-rate mod is installed, and the two never run together");
    /// a store frame-rate mod and a community frame-rate cheat never on together (ModStore.FpsOne): looked at when the tab opens, said when one was switched off
    void FpsSettle(GameInfo info, bool rows)
    {
        try
        {
            var off = ModStore.FpsOne(info.TitleId); if (off.Count == 0) return;
            if (rows && info.Mods is { } have) ModStore.OwnAgain(info.TitleId, have);
            DispatcherTimer.RunOnce(() => { if (v.Info == info) Say(FpsOffWords(off), 5000); }, TimeSpan.FromMilliseconds(50));   // (after the tab cleared its line)
        }
        catch (Exception e) { Ui.Log("mods: frame-rate clash: " + e.Message); }
    }
    /// ✕ on a mod: downloads and installs it, or takes it out. One at a time; a child's account cannot
    void ToggleMod()
    {
        var info = v.Info; if (info == null || v.ModList is not { } l || v.OptSel >= l.Count) return;
        if (l[v.OptSel].Source == "filter") { ModTypeStep(1); return; }   // (not a mod: anyone can change what is shown)
        if (info.ModBusy != "") { v.Said = info.ModBusy; return; }
        if (Players.Kind(Players.Current()) == "child") { Say(Lang.Tr("المودات يثبّتها الكبار بس", "Only a grown-up can install mods")); return; }
        var m = l[v.OptSel]; StoreMod? card = null;
        if (m is { Source: "fps60", Tag: StoreMod target }) { card = m; m = target; }   // (the «60 إطار» card: the store mod it stands for)
        bool take = m.Installed;
        if (card != null && !take && m.Fit != 2 && !fpsSure)
        {
            // not known to be written for this copy of the game: said plainly, and asked, before anything comes down
            var why = m.Fit == 0 ? ("This mod is written for another version than your copy of the game" + (m.Ver != "" ? $" ({m.Ver})" : "") + ". It will most likely not work with it.", "هالمود مكتوب لنسخة ثانية غير نسخة لعبتك" + (m.Ver != "" ? $" (\u200E{m.Ver}\u200E)" : "") + "، وغالباً ما يشتغل معها.")
                : !m.Known ? ("Your game's version is not known yet, so we cannot say this mod is written for it. Start the game once and come back, and we can check. Or install it now and see.", "ما نعرف نسخة لعبتك للحين، فما نقدر نقول إن هالمود لها. شغّل اللعبة مرة وارجع ونتأكد لك، أو ثبّته الحين وجرّب.")
                : ("We cannot tell whether this mod is written for your copy of the game" + (m.Ver != "" ? $" ({m.Ver})" : "") + ": its file does not say which version it is for.", "ما نقدر نتأكد إن هالمود لنسخة لعبتك" + (m.Ver != "" ? $" (\u200E{m.Ver}\u200E)" : "") + ": ملفه ما يقول لأي نسخة هو.");
            Pickers.Ask("60 FPS: not sure it fits your game", "60 إطار: مو أكيد إنه يناسب لعبتك", why.Item1 + " If the game looks wrong after, turn it off here.", why.Item2 + " لو صار شي غريب في اللعبة بعدها، طفّه من هنا.",
                new[] { ("Install it anyway", "ثبّته على أي حال", "", ""), ("Leave it", "خلّه", "", "") },
                r => { if (r != 0 || v.Info != info) return; fpsSure = true; try { if (v.ModList is { } now && now.IndexOf(card) is >= 0 and var at) { v.OptSel = at; ToggleMod(); } } finally { fpsSure = false; } });
            return;
        }
        if (m.Source == "add") { AddOwnMod(info); return; }
        if (m.Source == "own" && !take && ModStore.CommunityFps(m.Id) && ModStore.HasStoreFps(info.TitleId))
        {
            // (a community frame-rate cheat while a store frame-rate mod is in: one of the two only)
            Say(Lang.Tr("مود الإطارات حق المتجر مثبّت، وما يشتغلون مع بعض. شيله أول من «مودات المتجر».", "The store's frame-rate mod is installed, and the two never run together. Take it out first under Store mods."), 5000); return;
        }
        if (m.Source == "own")   // (the player's own mod: Lichii's on / off, its files stay)
        {
            try { ModStore.OwnSet(info.TitleId, m, !take); Say(take ? Lang.Tr("انطفى، وملفاته باقية", "Off: its files stay") : Lang.Tr("اشتغل، من أول ما تفتح اللعبة", "On from the next start of the game")); }
            catch (Exception e) { Ui.Log($"mods: {m.Id}: {e.Message}"); Say(Lang.Tr("ما انحفظ: ", "Not saved: ") + e.Message, 4000); }
            SetHelp(); return;
        }
        if (m.Source == "tex")   // (the game's texture packs: kept with its settings, the launcher does the rest)
        {
            try { GameSetting.SetTextures(info.Key, !take); m.Installed = !take; Say(take ? Lang.Tr("انطفت، وملفاتها باقية", "Off: the files stay") : Lang.Tr("اشتغلت، من أول ما تفتح اللعبة", "On from the next start of the game")); }
            catch (Exception e) { Ui.Log($"mods: textures: {e.Message}"); Say(Lang.Tr("ما انحفظ: ", "Not saved: ") + e.Message, 4000); }
            SetHelp(); return;
        }
        if (m.Source == "cemu")   // (a Wii U graphic pack: on or off at once, nothing to download)
        {
            try { ModStore.CemuSet(m, !take); Say(take ? Lang.Tr("انطفى، من أول ما تفتح اللعبة", "Off from the next start of the game") : Lang.Tr("اشتغل، من أول ما تفتح اللعبة", "On from the next start of the game")); }
            catch (Exception e) { Ui.Log($"mods: {m.Id}: {e.Message}"); Say(Lang.Tr("ما انحفظ: ", "Not saved: ") + e.Message, 4000); }
            SetHelp(); return;
        }
        if (m.Source == "rpcs3")   // (a PS3 patch: on or off in RPCS3's patch list at once)
        {
            try { ModStore.Ps3Set(m, !take); Say(take ? Lang.Tr("انطفى، من أول ما تفتح اللعبة", "Off from the next start of the game") : Lang.Tr("اشتغل، من أول ما تفتح اللعبة", "On from the next start of the game")); }
            catch (Exception e) { Ui.Log($"mods: {m.Id}: {e.Message}"); Say(Lang.Tr("ما انحفظ: ", "Not saved: ") + e.Message, 4000); }
            SetHelp(); return;
        }
        info.ModBusy = take ? Lang.Tr($"يشيل \u200E{m.Name}\u200E…", $"Taking out {m.Name}…") : Lang.Tr($"ينزّل \u200E{m.Name}\u200E…", $"Downloading {m.Name}…"); v.Said = info.ModBusy; v.InvalidateVisual();
        _ = Task.Run(() =>
        {
            string done; var offNow = new List<string>(); var out60 = new List<StoreMod>();
            try
            {
                if (take) ModStore.Remove(info.TitleId, m);
                else ModStore.Install(info.TitleId, m, pick: Which, say: p => Dispatcher.UIThread.Post(() => { if (info.ModBusy == "") return; info.ModBusy = Lang.Tr($"ينزّل \u200E{m.Name}\u200E… {p}", $"Downloading {m.Name}… {p}"); if (v.Info == info) { v.Said = info.ModBusy; v.InvalidateVisual(); } }));
                done = take ? Lang.Tr("انشال من Lichii", "Taken out of Lichii") : Lang.Tr("انثبّت، ويشتغل لما تفتح اللعبة", "Installed: it works when you start the game");
                if (!take && info.Emu == "lichii")
                {
                    // one frame rate only: the card takes the store's other frame-rate mods out, and a store one switches the community's cheats off
                    if (card != null) foreach (var o in (info.Mods ?? new()).Where(x => x != m && x.Installed && x.Type == "fps" && !LibraryView.Mine(x) && !LibraryView.Extra(x)).ToList())
                        try { ModStore.Remove(info.TitleId, o); out60.Add(o); } catch (Exception e) { Ui.Log($"mods: {o.Id}: {e.Message}"); }
                    try { offNow = ModStore.FpsOne(info.TitleId); } catch (Exception e) { Ui.Log("mods: frame-rate clash: " + e.Message); }
                    var gone = out60.Select(o => o.Name).Concat(offNow).ToList();
                    if (gone.Count > 0) done += Lang.Tr($". وانطفى: \u200E{string.Join("، ", gone)}\u200E", $". Switched off: {string.Join(", ", gone)}");
                }
            }
            catch (Exception e) { Ui.Log($"mods: {m.Id}: {e.Message}"); done = (take ? Lang.Tr("ما انشال: ", "Not taken out: ") : Lang.Tr("ما انثبّت: ", "Not installed: ")) + e.Message; }
            Dispatcher.UIThread.Post(() =>
            {
                info.ModBusy = ""; foreach (var c in (info.Mods ?? new()).Where(x => x is { Source: "fps60", Tag: StoreMod })) c.Installed = ((StoreMod)c.Tag!).Installed;   // (the card's switch is its mod's)
                if (offNow.Count > 0 && info.Mods is { } have) try { ModStore.OwnAgain(info.TitleId, have); } catch { }
                if (v.Info == info) { Say(done, offNow.Count + out60.Count > 0 ? 6000 : 4000); SetHelp(); v.InvalidateVisual(); }
            });
        });
    }
    bool fpsSure;   // (the card's question was answered "install it anyway")
    /// «أضف مود من جهازك»: a .zip / .rar / .7z picked on the PC becomes the game's own mod (or mods), on at once
    async void AddOwnMod(GameInfo info)
    {
        try
        {
            // (a test: OASIS_TEST_ADDFILE with OASIS_TEST_STORE is the file picked, no picker on the screen)
            string? file = GameSetting.TestStore != null ? Environment.GetEnvironmentVariable("OASIS_TEST_ADDFILE") : null;
            if (file == null)
            {
                if (await FilePick.File(this, Lang.Tr("اختر ملف المود (zip أو rar أو 7z)", "Pick the mod's file (zip, rar or 7z)"), Lang.Tr("ملف مود", "Mod file"), new[] { ".zip", ".rar", ".7z" }, FilePick.Downloads, ByPad) is not { } f) return;
                file = f;
            }
            info.ModBusy = Lang.Tr("يضيف المود…", "Adding the mod…"); v.Said = info.ModBusy; v.InvalidateVisual();
            var added = await Task.Run(() => ModStore.AddOwn(info.TitleId, file, p => Dispatcher.UIThread.Post(() => { v.Said = p; v.InvalidateVisual(); }), Which));
            var own = await Task.Run(() => OwnMods(info)); info.ModBusy = ""; SetMods(info, own.Concat((info.Mods ?? new()).Where(m => !LibraryView.Mine(m))).ToList());
            Say(Lang.Tr($"انضاف وصار شغّال: {string.Join("، ", added.Select(a => "\u200E" + a + "\u200E"))}", $"Added and on: {string.Join(", ", added)}"), 4000);
        }
        catch (Exception e) { info.ModBusy = ""; Ui.Log("mods: add: " + e.Message); Say(Lang.Tr("ما انضاف: ", "Not added: ") + e.Message, 5000); }
    }
    /// a file with several versions of a mod in it (30 / 60 FPS…): which one, asked on the screen; the download waits for the answer
    static int Which(List<string> names)
    {
        var done = new TaskCompletionSource<int>();
        Dispatcher.UIThread.Post(() => Pickers.Ask("Which one?", "أي واحد؟", "The file holds more than one version of the mod. Pick the one you want.", "الملف فيه أكثر من نسخة من المود. اختر اللي تبغاه.",
            names.Select(n => (n, n, "", "")).ToArray(), r => done.TrySetResult(r)));
        return done.Task.Result;
    }
    /// in the box beside the list: ▲ ▼ the mod's choices, ◀ ▶ / ✕ the value, ○ back to the list
    void ModSidePress(int b, int sd)
    {
        int n = v.ModNow!.Opts.Count;
        if (b == Pads.East) v.ModSide = false;
        else if (b == Pads.Up) v.ModSideSel = Math.Max(0, v.ModSideSel - 1);
        else if (b == Pads.Down) v.ModSideSel = Math.Min(n - 1, v.ModSideSel + 1);
        else if (b == Pads.South) ModPick(1);
        else if (sd != 0) ModPick(sd);
    }
    /// the chosen choice's next (1) or previous (-1) value, kept at once (a Wii U pack's settings.xml, a PS3 patch's size)
    void ModPick(int by)
    {
        if (v.ModNow is not { Opts.Count: > 0 } m) return; int i = Math.Clamp(v.ModSideSel, 0, m.Opts.Count - 1); var c = m.Opts[i];
        if (!m.Installed) { Say(Lang.Tr("شغّله أول عشان تغيّر خياراته", "Turn it on first to change its choices")); return; }
        if (Players.Kind(Players.Current()) == "child") { Say(Lang.Tr("المودات يغيّرها الكبار بس", "Only a grown-up can change mods")); return; }
        if (c.Choices.Count < 2) return;
        try
        {
            ModStore.Pick(c, (c.Pick + by + c.Choices.Count) % c.Choices.Count);
            var back = m.Opts.FindIndex(x => x.Id == c.Id); v.ModSideSel = back >= 0 ? back : Math.Min(i, m.Opts.Count - 1);   // (a choice can bring or hide others)
            Say(Lang.Tr("انحفظ، من أول ما تفتح اللعبة", "Saved: from the next start of the game"));
        }
        catch (Exception e) { Ui.Log($"mods: {c.Id}: {e.Message}"); Say(Lang.Tr("ما انحفظ: ", "Not saved: ") + e.Message, 4000); }
    }
    void Say(string what, int ms = 2200)
    {
        v.Said = what; v.InvalidateVisual();
        DispatcherTimer.RunOnce(() => { if (v.Said == what) { v.Said = ""; v.InvalidateVisual(); } }, TimeSpan.FromMilliseconds(ms));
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
