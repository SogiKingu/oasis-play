using System.Diagnostics;
// oasis-play launch --emu retroarch --core snes9x --rom <file>
// Starts the game, watches the controllers while it runs, and opens our menu over it (same rules as the Windows launcher, Launch.ps1 + Menu.cs):
//   PlayStation touchpad / Xbox Series Share / any other pad L3 + R3 held -> the menu (a pad whose sticks do not click is not supported)
//   Select + R1 save state, Select + L1 load state, Select + Options held -> close the game
// Each emulator is driven its own way (Emulators.cs): RetroArch by its network commands, the others by their keyboard shortcuts
// (the same keys as on Windows) pressed on a virtual keyboard.
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace OasisPlay;

public class GameSession
{
    Emulator emu; string rom; string emuName, core;
    string manual = "";   // the game's manual: the folder of its pages (Manual.cs)
    MenuWindow? menu;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    readonly IClassicDesktopStyleApplicationLifetime life;
    DateTime sticksAt = DateTime.MaxValue, closeAt = DateTime.MaxValue; bool closeDone, ssWait;
    bool sticksDone;   // L3+R3 opened the menu: let go of them before they open it again
    // «Select على التاتش باد» (Game settings): the touchpad is the game's Select, a quick lone press of Select opens the menu
    bool touchSel, selPrev, selDirty; DateTime selAt;
    bool relaunching, resumeAfter = true;
    public static int Slot = 1;
    // cheats: this game's list, each item's option, written into the emulator's files when it has closed (cheatsDue)
    Setup.CheatList? cheats; int[] cheatVals = Array.Empty<int>(); bool cheatsDue; string cheatHint = ""; int raPtr; DateTime playStart;

    static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    // the game's name in game-settings.json: its path from the home folder (Windows: from the install folder).
    // listed = the game as the games screen lists it: its settings are for all of its versions, whichever one is picked to play
    string listed = "";
    string GameKey => KeyOf(listed == "" ? rom : listed);
    static string KeyOf(string file) => Path.GetRelativePath(Home, file).Replace('\\', '/');

    public GameSession(IClassicDesktopStyleApplicationLifetime life, string emu, string core, string rom)
    {
        this.life = life; this.rom = Path.GetFullPath(rom);
        // this game's own emulator, picked in Game files (Tools/game-emulators.json: { "<game path from the root>": "ppsspp" }); the main one when it is not here
        try
        {
            var f = Path.Combine(Paths.Root, "Tools", "game-emulators.json");
            var alt = File.Exists(f) ? (string?)System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(f))?[Path.GetRelativePath(Paths.Root, this.rom)] : null;
            var app = alt switch { "fritchii" => "Fritchii.AppImage", "ppsspp" => "PPSSPP.AppImage", "melonds" => "melonDS.AppImage", "flycast" => "Flycast.AppImage", _ => null };
            if (app != null && File.Exists(Paths.Emu(app)) && (alt != "fritchii" || Setup.EmuDirs.FritchiiRuns)) { Ui.Log($"this game's emulator: {alt} (instead of {emu} {core})"); emu = alt!; core = ""; }
            else if (alt != null) Ui.Log($"this game's emulator {alt} is not usable here: {emu}");
        }
        catch (Exception x) { Ui.Log("game emulator: " + x.Message); }
        if (emu is "retroarch" or "dolphin" or "lichii" or "xemu" or "duckstation" or "flycast" or "pcsx2" or "vita3k") want = FriendTalk.Want(); var room = want?.Room;   // (room: each on their own PC, RoomPlay.cs)
        if (room is StepRoom px && px.Fits(emu, core)) { px.Was = emu; emu = "retroarch"; core = px.CoreFile; Ui.Log($"with a friend, each on their own PC: RetroArch (alone: {px.Was})"); }
        if (room is Ps2Room && Ps2Room.Takes(emu)) { emu = "retroarch"; core = Ps2Room.CoreFile; Ui.Log("with a friend, each on their own PC: RetroArch's PlayStation 2 core"); }
        if (emu == "retroarch" && want != null && room == null) core = FriendPlay.CoreFor(core, this.rom, Path.Combine(Setup.EmuDirs.Ra, "cores"));   // (a core both systems can play with)
        emuName = emu; this.core = core; this.emu = Emulator.For(emu, core, this.rom);
        if (room is DolphinRoom && this.emu is Dolphin d) { d.Room = room; d.Nick = want!.Me; }
        else if (room is N64Room) this.emu = new Gopher64 { Name = room.Emu, Rom = this.rom, Room = room };
        else if (room is FlycastRoom) this.emu = new FlycastNet { Name = room.Emu, Rom = this.rom, Room = room };
        else if (room is AzaharRoom) this.emu = new AzaharOwn { Name = room.Emu, Rom = this.rom, Room = room, Nick = want!.Me };
        else if (room is LichiiRoom && this.emu is Lichii l) { l.Room = room; l.Nick = want!.Me; }
        else if (room is XboxRoom or VitaRoom && this.emu is NewConsole x) { x.Room = room; if (room is VitaRoom vr) vr.Nick = want!.Me; }
        else if (room is Ps2Room && emu == "retroarch") this.emu = new KitRetroArch { Name = emu, Core = core, Rom = this.rom, Room = room, Nick = want!.Me };
        else if (room is RaRoom && this.emu is RetroArch ra) { ra.Room = room; ra.Nick = want!.Me; }
    }

    public void Start()
    {
        var err = Pads.Init(); Ui.Log($"launch {emu.Name} {emu.Core} {rom}, SDL: {err ?? "ok"}, pads: {Pads.List.Count}");
        Prompts.Set = Pads.PromptSet(Pads.List.FirstOrDefault());   // button pictures: the first pad's until the players are picked (like Windows)
        CheckTime(Versions);
    }

    // ---------- play time (Settings > Players): a child plays only in their hours and for their time today; an admin can add 30 minutes (like Windows)
    Player? active; DateTime? deadline; bool keepsSpot, grace, switchAfter; int warned;
    void CheckTime(Action go)
    {
        try { active = OasisPlay.Players.Active(); } catch (Exception x) { active = null; Ui.Log("play time: " + x.Message); }
        if (active == null || OasisPlay.Players.Kind(active) != "child") { go(); return; }
        var a = OasisPlay.Players.Allowance(active, DateTime.Now);
        if (a.ok) { deadline = a.until; if (deadline != null) Ui.Log($"play time: {active.name} until {deadline:HH:mm}"); go(); return; }
        Ui.Log($"play time: {active.name} may not play now ({a.why})");
        var lim = active.limit!; var kid = active;
        var items = new List<(string file, string en, string ar)> { ("", "Back to the games", "رجوع للألعاب"), ("", "Admin: 30 more minutes", "المسؤول: 30 دقيقة زيادة") };
        Pickers.PickVersion(items, i =>
        {
            if (i != 1) { Pads.Shutdown(); life.Shutdown(); return; }
            var admins = OasisPlay.Players.Load().list.Where(p => OasisPlay.Players.Kind(p) == "admin" && p.code != "").ToList();
            if (admins.Count == 0) { CheckTime(go); return; }
            Pickers.EnterCode("Admin's code", "رمز المسؤول", x => admins.Any(p => OasisPlay.Players.CodeHash(p.id, x) == p.code), ok =>
            {
                if (ok) { OasisPlay.Players.Grant(kid.id, 30); Ui.Log("play time: the admin added 30 minutes"); }
                CheckTime(go);
            });
        }, a.why == "hours" ? $"Play time is {lim.from} to {lim.to}" : "No play time left today", a.why == "hours" ? $"وقت اللعب من {lim.from} إلى {lim.to}" : "خلص وقت لعبك اليوم");
    }
    /// while the game runs: a notice 10 and 2 minutes before, then the game closes (its spot kept by RetroArch / DuckStation / PCSX2; the others first give 3 minutes to save)
    void TimeTick()
    {
        double left = (deadline!.Value - DateTime.Now).TotalMinutes;
        if (left <= 10 && left > 2 && warned < 1) { warned = 1; int m = (int)Math.Ceiling(left); Pickers.Notice($"{OasisPlay.Players.Minutes(m, true)} of play time left", $"باقي {OasisPlay.Players.Minutes(m, false)} من وقت اللعب", 6000); Ui.Log($"play time: {m} min left"); }
        if (left <= 2 && left > 0 && warned < 2 && !grace)
        {
            warned = 2;
            if (keepsSpot) Pickers.Notice("2 minutes of play time left: the game keeps your spot", "باقي دقيقتين من وقت اللعب، واللعبة بتحفظ مكانك", 8000);
            else Pickers.Notice("2 minutes of play time left: save your game", "باقي دقيقتين من وقت اللعب: احفظ لعبتك", 8000);
        }
        if (left > 0) return;
        if (!keepsSpot && !grace)
        {
            grace = true; deadline = DateTime.Now.AddMinutes(3);
            Pickers.Notice("Play time is over: save now, the game closes in 3 minutes", "خلص وقت اللعب: احفظ الحين، اللعبة تنقفل بعد 3 دقايق", 12000); Ui.Log("play time over: 3 minutes to save");
            return;
        }
        deadline = null; Ui.Log("play time over: closing the game");
        Pickers.Notice("Play time is over", "خلص وقت اللعب", 6000);
        DispatcherTimer.RunOnce(() => Shut(), TimeSpan.FromSeconds(3));
    }

    // ---------- a handheld or laptop (Settings > Playing > Handheld device, Handheld.cs), like Windows (Pads.cs Device): a notice at 15% and 10%,
    // the spot saved at 5% and before the device sleeps, the system's power saver while it plays on battery
    Handheld.Choices? device; DateTime devCheck; int devWarned = 100; bool devSavedLow; Handheld.SleepWatch? sleep;
    void DeviceStart()
    {
        try
        {
            if (!Handheld.HasBattery()) return;
            device = Handheld.Load(); devCheck = DateTime.Now;
            if (device.SaveSleep) sleep = Handheld.SleepWatch.Start();
            bool has = Handheld.ReadBattery(out int pct, out bool ac);
            if (device.Saver && has && !ac) Handheld.Saver(true);
            Ui.Log($"device: battery {pct}%{(ac ? " (charger)" : "")}{(device.SaveLow ? ", save at 5%" : "")}{(sleep != null ? ", save before sleep" : "")}{(device.Saver ? ", battery saver" : "")}");
        }
        catch (Exception x) { Ui.Log("device: " + x.Message); }
    }
    void DeviceEnd() { try { Handheld.Saver(false); sleep?.Stop(); sleep = null; } catch { } }
    /// the save state, as Select + R1 does (the current slot); false when this emulator has none
    bool SaveSpot() { if (emu.NotHere("Save") != null) return false; emu.Do("Save"); return true; }
    /// a controller's battery at 20% and 10%: a notice once for each, checked every minute (as on Windows: Pads.cs CheckBatteries)
    DateTime padCheck = DateTime.Now; readonly Dictionary<int, int> padWarned = new();
    void PadTick()
    {
        if ((DateTime.Now - padCheck).TotalSeconds < PadCheckSecs) return; padCheck = DateTime.Now;
        foreach (var b in Pads.Batteries())
        {
            if (b.State is 3 or 4) padWarned.Remove(b.Player);
            if (b.State != 1 || b.Pct < 0) continue;
            int level = b.Pct <= 10 ? 10 : b.Pct <= 20 ? 20 : 0; if (level == 0 || padWarned.TryGetValue(b.Player, out int done) && done <= level) continue;
            padWarned[b.Player] = level; Ui.Log($"battery low: P{b.Player} {b.Pct}%");
            Pickers.Notice($"Controller {b.Player} battery: {b.Pct}%", $"بطارية يد التحكم {b.Player}: {b.Pct}٪، اشحنها", 6000, b);
        }
    }
    static readonly int PadCheckSecs = Environment.GetEnvironmentVariable("OASIS_FAKE_PADS") is { Length: > 0 } ? 5 : 60;
    void DeviceTick()
    {
        if (device == null) return;
        if (sleep != null && sleep.Soon && !sleep.Handled)
        {
            sleep.Handled = true; var w = sleep;
            if (SaveSpot()) { Ui.Log("device: going to sleep: spot saved"); Pickers.Notice("Saved your spot before the device slept", "انحفظ مكانك قبل ما ينام الجهاز", 6000); }
            else Ui.Log("device: going to sleep: no save state in this emulator");
            DispatcherTimer.RunOnce(w.Release, TimeSpan.FromMilliseconds(1500));   // the save written: now it may sleep
        }
        if ((DateTime.Now - devCheck).TotalSeconds < 20) return; devCheck = DateTime.Now;
        if (!Handheld.ReadBattery(out int pct, out bool ac)) return;
        if (device.Saver) Handheld.Saver(!ac);   // the charger plugged in or pulled out while playing
        if (ac) { devWarned = 100; devSavedLow = false; return; }
        if (pct <= 5 && !devSavedLow && device.SaveLow)
        {
            devSavedLow = true; devWarned = 5; bool ok = SaveSpot();
            Ui.Log($"device: battery {pct}%: " + (ok ? "spot saved" : "no save state in this emulator"));
            if (ok) Pickers.Notice($"Battery {pct}%: your spot is saved. Plug in the charger", $"البطارية {pct}٪: انحفظ مكانك. اشبك الشاحن", 10000, BattBadge.Device());
            else Pickers.Notice($"Battery {pct}%: save your game and plug in the charger", $"البطارية {pct}٪: احفظ لعبتك واشبك الشاحن", 10000, BattBadge.Device());
            return;
        }
        int level = pct <= 10 ? 10 : pct <= 15 ? 15 : 100;
        if (level < devWarned) { devWarned = level; Ui.Log($"device: battery low {pct}%"); Pickers.Notice($"Device battery: {pct}%", $"بطارية الجهاز: {pct}٪، اشبك الشاحن", 6000, BattBadge.Device()); }
    }

    void Versions()
    {
        // "which version?" when a translated / modded copy sits next to the game, then "who's playing?" with 2 or more pads (like Windows)
        if (Net is StepRoom or FlycastRoom or Ps2Room) { Players(); return; }   // (PlayStation 2: both sides have looked already, Ps2Bios; PlayStation's core has a free system file of its own, Flycast its built-in system; the others in step: looked at before the friend was asked in)
        if (Net != null) { Missing(Players); return; }   // (with a friend: the game they were invited to, on both PCs)
        var versions = Pickers.Versions(rom);
        if (versions.Count > 1) Pickers.PickVersion(versions, i =>
        {
            if (i < 0) { Pads.Shutdown(); life.Shutdown(); return; }
            if (i > 0) { listed = rom; rom = versions[i].file; GameSetting.Adopt(GameKey, k => k == KeyOf(rom)); emu = Emulator.For(emuName, core, rom); Ui.Log("other version: " + rom); }
            AskOnline(() => Missing(Players));
        });
        else AskOnline(() => Missing(Players));
    }
    /// a PSP game that has online again: the usual way, or online with people (PspNet.cs; the same as on Windows, WinLaunch.cs)
    void AskOnline(Action go)
    {
        void Back() { Pads.Shutdown(); life.Shutdown(); }
        if (want == null && Pads.List.Count > 1 && LinkPlay.Most(emuName, core, rom) is >= 2 and var most) { AskLink(most, go, Back); return; }
        if (want != null || !PspNet.Offers(emuName, core, rom)) { go(); return; }
        Pickers.PickVersion(PspNet.Ways, i =>
        {
            if (i < 0) { Ui.Log("psp online: back"); Back(); return; }
            if (i == 0) { go(); return; }
            Action? note = null; void Tell(string en, string ar) => Dispatcher.UIThread.Post(() => { note?.Invoke(); note = en == "" ? null : Pickers.Busy(en, ar, () => NewConsoles.Stop = true); });
            System.Threading.Tasks.Task.Run(() =>
            {
                bool ok = PspNet.Fetch(Tell);
                Dispatcher.UIThread.Post(() =>
                {
                    if (ok) { var w = PspNet.Want(); emuName = "pspnet"; core = ""; emu = new PspNetEmu { Name = emuName, Rom = rom, Room = w.Room!, Nick = w.Me }; Ui.Log("online with people: PPSSPP"); go(); return; }
                    if (NewConsoles.Stop) { Back(); return; }
                    Pickers.Ask("The program did not download", "ما اكتمل تنزيل البرنامج", "Check the internet and try again. You can play normally meanwhile.", "تأكد من الإنترنت وجرّب مرة ثانية. وتقدر تلعب عادي الحين.", new[] { ("Back to the games", "ارجع للألعاب", "", "") }, _ => Back());
                });
            });
        }, PspNet.AskEn, PspNet.AskAr);
    }

    /// a Game Boy Advance or Game Gear game for the link cable: alone, or a console for each on this screen (LinkPlay.cs; the same as on Windows, WinLaunch.cs)
    void AskLink(int most, Action go, Action back)
    {
        void Joined()
        {
            var w = LinkPlay.Want(core, most, Pads.List.Count); var r = (LinkRoom)w.Room!; r.Rom = rom;
            Action? note = null; void Tell(string en, string ar) => Dispatcher.UIThread.Post(() => { note?.Invoke(); note = en == "" ? null : Pickers.Busy(en, ar, () => NewConsoles.Stop = true); });
            System.Threading.Tasks.Task.Run(() =>
            {
                bool ok = LinkPlay.Fetch(r, Tell);
                Dispatcher.UIThread.Post(() =>
                {
                    if (ok) { want = w; core = r.CoreFile; var ra = r.Kit ? new KitRetroArch { Name = emuName, Core = core, Rom = rom } : (RetroArch)Emulator.For(emuName, core, rom); ra.Room = r; emu = ra; Ui.Log($"consoles joined on this screen, {most} at most: {core}"); go(); return; }
                    if (NewConsoles.Stop) { back(); return; }
                    Pickers.Ask("The program did not download", "ما اكتمل تنزيل البرنامج", "Check the internet and try again. You can play alone meanwhile.", "تأكد من الإنترنت وجرّب مرة ثانية. وتقدر تلعب لحالك الحين.", new[] { ("Back to the games", "ارجع للألعاب", "", "") }, _ => back());
                });
            });
        }
        if (Pads.List.Any(p => p.Far)) { Joined(); return; }   // (a friend's controller is here, over the screen: that is what they came for)
        Pickers.PickVersion(LinkPlay.Ways, i => { if (i < 0) { Ui.Log("link: back"); back(); } else if (i == 0) go(); else Joined(); }, LinkPlay.AskEn, LinkPlay.AskAr);
    }

    /// BIOS, firmware or keys this game's system needs and this PC does not have (the setup's catalog, as the Check and fix page checks):
    /// which and where they go, instead of the emulator's own error; "Try to play anyway" goes on (like Windows Launch.ps1)
    void Missing(Action go)
    {
        List<System.Text.Json.Nodes.JsonNode> miss;
        try { miss = MissingFiles(rom); } catch (Exception x) { Ui.Log("missing files check: " + x.Message); go(); return; }
        if (miss.Count == 0) { go(); return; }
        string L(System.Text.Json.Nodes.JsonNode it, string k) => (string?)it[k] ?? (string?)it["label"] ?? "";
        var where = (((string?)(miss[0]["dest"] is System.Text.Json.Nodes.JsonArray da ? da[0] : miss[0]["dest"])) ?? "BIOS").Replace('\\', '/');
        string what = string.Join(" and ", miss.Select(m => L(m, "label_en"))), whatAr = string.Join(" و", miss.Select(m => L(m, "label")));
        Ui.Log("missing for this game: " + what);
        // (the same words as Windows, WinLaunch.cs: which file, where it goes, and a button that opens that folder)
        string file = ((string?)miss[0]["example"] ?? "").Split('\n')[0].Trim().Split("   ")[0].Trim(), folder = Path.Combine(Paths.Root, where);
        string infoEn = $"This is a file from your own console, we can't give it to you. Put it in the folder and the game starts right away.\nThe file: {file}\nWhere: {folder}";
        string infoAr = $"هذا ملف من جهازك الأصلي، وما نقدر نعطيك إياه. حطه في المجلد، وبعدها اللعبة تشتغل على طول.\nالملف المطلوب: \u2066{file}\u2069\nمكانه: \u2066\u200E{folder}\u2069";
        if (miss.Count > 1)
        {
            folder = Path.Combine(Paths.Root, "BIOS");
            infoEn = $"These are files from your own console, we can't give them to you: {what}.\nWhere: {folder} (each folder in it says what goes there)";
            infoAr = $"هذي ملفات من جهازك الأصلي، وما نقدر نعطيك إياها: {whatAr}.\nمكانها: \u2066\u200E{folder}\u2069 (كل مجلد فيه يقول وش ينحط فيه)";
        }
        var rows = new List<(string, string, string, string)>();
        bool open = !Pads.SteamGameMode;   // (Game Mode shows no file manager)
        if (open) rows.Add(("Open the folder", "افتح المجلد", "Once the file is there we find it by ourselves: start the game again", "أول ما تحط الملف نلقاه لحالنا: شغّل اللعبة مرة ثانية"));
        rows.Add(("Back to the games", "ارجع للألعاب", "", ""));
        rows.Add(("Try to play anyway", "جرّب تشغّلها كذا", "The emulator will most likely stop with its own error", "غالباً المحاكي بيوقف ويطلع خطأ"));
        string askEn = miss.Count == 1 ? $"This game needs the {L(miss[0], "label_en")}" : "This game needs system files (BIOS)", askAr = miss.Count == 1 ? $"اللعبة تحتاج {L(miss[0], "label")}" : "اللعبة تحتاج ملفات النظام (BIOS)";
        if (Setup.Arcade.Words(miss[0], folder) is { } aw) (askEn, askAr, infoEn, infoAr) = aw;   // (an arcade game's own words)
        Pickers.Ask(askEn, askAr, infoEn, infoAr, rows.ToArray(), i =>
        {
            if (open && i == 0) try { Directory.CreateDirectory(folder); Process.Start(new ProcessStartInfo("xdg-open") { UseShellExecute = false, ArgumentList = { folder } }); } catch (Exception x) { Ui.Log("open the BIOS folder: " + x.Message); }
            if (i != rows.Count - 1) { Pads.Shutdown(); life.Shutdown(); return; }
            Ui.Log("missing files: played anyway"); go();
        });
    }
    /// the catalog's required files for the system of this game (the nearest folder above it named like a system's folder or id) that are nowhere
    public static List<System.Text.Json.Nodes.JsonNode> MissingFiles(string romPath, System.Text.Json.Nodes.JsonArray? catalog = null)
    {
        catalog ??= System.Text.Json.Nodes.JsonNode.Parse(Setup.Installer.AssetText("catalog.json"))!["emulators"]!.AsArray();
        var sysOf = new Dictionary<string, (System.Text.Json.Nodes.JsonNode e, string id)>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in catalog.Select(x => x!)) foreach (var s in e["systems"]!.AsArray().Select(x => x!)) { sysOf[(string)s["folder"]!] = (e, (string)s["id"]!); sysOf.TryAdd((string)s["id"]!, (e, (string)s["id"]!)); }
        (System.Text.Json.Nodes.JsonNode e, string id)? hit = null;
        for (var d = Path.GetDirectoryName(romPath); hit == null && !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d)) if (sysOf.TryGetValue(Path.GetFileName(d), out var h)) hit = h;
        var miss = new List<System.Text.Json.Nodes.JsonNode>(); if (hit == null) return miss;
        var H = Paths.Home;   // where the emulators keep what was put straight into them
        var also = new Dictionary<string, (string dir, string pat)[]> {
            ["ps3fw"] = new[] { (Path.Combine(H, ".config/rpcs3/dev_flash/vsh/module"), "*.self") },
            ["swfw"] = new[] { (Path.Combine(H, ".local/share/lichii/nand/system/Contents/registered"), "*.nca"), (Path.Combine(H, ".local/share/fritchii/nand/system/Contents/registered"), "*.nca") },
            ["prodkeys"] = new[] { (Path.Combine(H, ".local/share/lichii/keys"), "prod.keys"), (Path.Combine(H, ".local/share/fritchii/keys"), "prod.keys") } };
        var opt = new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive, IgnoreInaccessible = true };
        foreach (var it in hit.Value.e["files"]!.AsArray().Select(x => x!))
        {
            if ((bool?)it["required"] != true || ((string?)it["system"] is { } s0 && s0 != hit.Value.id)) continue;
            if (NewConsoles.Have((string)it["id"]!) is { } there) { if (!there) miss.Add(it); continue; }
            var dests = it["dest"] is System.Text.Json.Nodes.JsonArray da ? da.Select(x => (string)x!) : new[] { (string?)it["dest"] ?? "" };
            bool have = dests.Any(d => d != "" && Directory.Exists(Path.Combine(Paths.Root, d.Replace('\\', '/'))) && Setup.SettingsView.FindFiles(it, Path.Combine(Paths.Root, d.Replace('\\', '/'))) is { Count: > 0 } ff && Setup.Bios.Enough(it, ff))
                || (also.TryGetValue((string)it["id"]!, out var al) && al.Any(a => Directory.Exists(a.dir) && Directory.EnumerateFiles(a.dir, a.pat, opt).Any()));
            // (by what is inside the files and by the game's region, found under another name too: Setup/Bios.cs)
            if (Setup.Bios.Lack(it, romPath, () => have) is { } lack) miss.Add(lack);
        }
        if (hit.Value.id == Setup.Arcade.System && Setup.Arcade.Lack(romPath) is { } arc) miss.Insert(0, arc);
        return miss;
    }
    /// a game with a friend, each on their own PC
    FriendRoom? Net => (emu as Dolphin)?.Room ?? (emu as Gopher64)?.Room ?? (emu as Lichii)?.Room ?? (emu as RetroArch)?.Room ?? (emu as NewConsole)?.Room;
    bool tvAsked;   // (a handheld on a TV: «وصّل يد التحكم» once)
    void Players()
    {
        int max = (emuName == "retroarch" && Net is not LinkRoom && core is "ppsspp" or "melondsds" or "azahar" or "mgba" or "gearsystem") || emuName is "ppsspp" or "melonds" or "vita3k" ? 1 : 4;   // handhelds: one player
        // a handheld on a TV: its own buttons are mostly not the ones played with there. Only them: wait for a controller.
        // 2 or more controllers: «مين يلعب؟» even for a one-player game, so the one in the player's hands is player 1 (like Windows)
        bool tv = Handheld.OnTv();
        if (tv) Ui.Log($"handheld on a TV: {Pads.List.Count} controllers");
        // (with a friend, each on their own PC, and one player on this one: the controller in their hands now)
        int with = Net?.Here ?? (want != null && FriendPlay.Can(emuName, core) ? want.Here : 0);
        if (with > 1 && Pads.List.Count > 1) max = with;   // (two beside each other here, with a friend on another PC: who plays, as always)
        else if (with > 0) { if (Pads.LeaderPad() is { } mine) { Pads.Order = new[] { mine.Id }; Pads.Leader = mine.Id; Prompts.Set = Pads.PromptSet(mine); } Continue(); return; }
        var here = Pads.List.Where(p => !p.Far).ToList(); var far = Pads.List.Where(p => p.Far).ToList();   // (far: a friend's on their own PC, ScreenPlay: they are the players after the ones here, and nobody asks)
        if (tv && !tvAsked && here.Count == 1 && Pads.DevicePad(here[0]))
        {
            tvAsked = true;
            Pickers.WaitForPad(a => { if (a < 0) { Ui.Log("connect a controller: back to the games (nothing started)"); Pads.Shutdown(); life.Shutdown(); } else Players(); });
            return;
        }
        if (far.Count > 0 && here.Count < 2)
        {
            Pads.Order = here.Concat(far).Take(max).Select(p => p.Id).ToArray(); if (here.Count > 0) { Pads.Leader = here[0].Id; Prompts.Set = Pads.PromptSet(here[0]); }
            Ui.Log($"players: {here.Count} here, {far.Count} of a friend's"); Continue(); return;
        }
        if (Pads.List.Count >= 2) Pickers.PickPlayers(far.Count > 0 ? Math.Max(1, max - far.Count) : max, order =>
        {
            if (order.Count == 0) { Ui.Log("who's playing: back to the games (nothing started)"); Pads.Shutdown(); life.Shutdown(); return; }   // (○ / Esc / «رجوع»)
            Pads.Order = order.Select(i => Pads.List[i].Id).Concat(far.Select(p => p.Id)).Take(max).ToArray(); Pads.Leader = Pads.List[order[0]].Id;   // player 1 opens the menu; the batteries say P1, P2... as picked
            Prompts.Set = Pads.PromptSet(Pads.List[order[0]]);
            Continue();
        });
        else Continue();
    }

    // ---------- "Continue where you left off?" (like Windows, WinLaunch.cs): RetroArch, DuckStation and PCSX2 keep the spot when the game is
    // closed. RetroArch: <game>.state.auto in this player's states; the other two: <config>/resume.json, the spot file by player and game
    bool resumeNow, spotStart;   // (spotStart: this start goes to a spot; one that stops at once gets its own card)
    static string ResumeFile => Path.Combine(Paths.Config, "resume.json");
    static System.Text.Json.Nodes.JsonObject ResumeMap() { try { return System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(ResumeFile)) as System.Text.Json.Nodes.JsonObject ?? new(); } catch { return new(); } }
    string ResumeKey { get { var p = OasisPlay.Players.Current(); return $"{emuName}|{(OasisPlay.Players.Base(p) != null ? p.id + "|" : "")}{rom}"; } }
    /// where this emulator keeps this player's save states
    string StatesDir(string own) => OasisPlay.Players.Base(OasisPlay.Players.Current()) is { } b
        ? Path.Combine(b, emuName switch { "retroarch" => "RetroArch/states", "duckstation" => "DuckStation/savestates", _ => "PCSX2/sstates" }) : own;
    static readonly EnumerationOptions Deep = new() { RecurseSubdirectories = true, IgnoreInaccessible = true };
    /// the spot kept for this game, or null (off in Settings or for this game, hardcore: none)
    string? Spot()
    {
        if (emuName is not ("retroarch" or "duckstation" or "pcsx2")) return null;
        var l = GameSetting.For(emu.Name, emu.Core); GameSetting.Load(GameKey, l);
        bool On(string id, bool def) => l.FirstOrDefault(s => s.Id == id)?.Saved is { Length: > 0 } v ? v == "on" : Paths.Play(id, def);
        if (!On("resume", true) || On("hardcore", false)) return null;
        if (emuName != "retroarch") return (string?)ResumeMap()[ResumeKey] is { } f && File.Exists(f) && !OldSpot.Is(rom, f) ? f : null;
        var d = StatesDir(Path.Combine(Setup.EmuDirs.Ra, "states")); var name = Path.GetFileNameWithoutExtension(rom) + ".state.auto";
        return Directory.Exists(d) ? Directory.EnumerateFiles(d, "*.state.auto", Deep).FirstOrDefault(x => Path.GetFileName(x) == name && !OldSpot.Is(rom, x, emu.Core)) : null;   // (compared, not searched for: a name can have [ ] or *)
    }
    FriendWant? want;   // (a game with a friend, picked in the games window: Online.cs)
    void Continue()
    {
        if (Net is LinkRoom joined) joined.Consoles = Math.Min(joined.Here, Pads.Order?.Length ?? 2);
        want ??= FriendTalk.Want(); FriendTalk.Listen(() => { if (!emu.Running) return false; Ui.Log("the friend is gone: closing the game"); menu?.Close(); Shut(); return true; }); if (want != null) { resumeNow = false; Online(); return; }   // (the host's game is the one both play)
        StepRoom.AllBack();
        if (Ps2Room.Takes(emuName)) Ps2Card.Back();
        if (emuName == "flycast" || emuName == "retroarch" && core == "flycast") DcCard.Back();
        if (emuName == "retroarch" && core == "mupen64plus_next") N64Save.Back();   // (a game with a friend that was cut off: its save)
        string? spot = null; try { spot = Spot(); } catch (Exception x) { Ui.Log("resume: " + x.Message); }
        if (spot != null && Environment.GetEnvironmentVariable("OASIS_FROM_START") == "1") { Ui.Log("resume: from the beginning, chosen on the card"); Ps2Spot.Keep(spot); spot = null; }
        if (spot != null && emuName == "pcsx2" && Ps2Spot.Old(spot)) { Ps2Spot.Keep(spot); spot = null; Pickers.Notice(Ps2Spot.Words.en, Ps2Spot.Words.ar, 7000); }   // (an update of PCSX2 closed the door on it)
        if (spot == null) { Online(); return; }
        Pickers.PickVersion(new() { ("", "Continue", "كمّل من وين وقفت"), ("", "Start over", "ابدأ من جديد") }, i =>
        {
            if (i < 0) { Ui.Log("resume picker: back"); Pads.Shutdown(); life.Shutdown(); return; }
            resumeNow = spotStart = i == 0; Ui.Log("resume: " + resumeNow); if (resumeNow) emu.Spot = spot;
            Online();
        }, "Continue where you left off?", "تكمّل من وين وقفت؟", emuName == "pcsx2" ? Ps2Spot.Note() : default);
    }
    /// the game closed: the spot DuckStation (SaveStateOnExit) and PCSX2 (SaveStateOnShutdown) wrote on the way out, for the next start
    void KeepSpot()
    {
        if (emuName is not ("duckstation" or "pcsx2")) return;
        try
        {
            bool ds = emuName == "duckstation"; var d = StatesDir(ds ? Path.Combine(Setup.EmuDirs.Ds, "savestates") : Path.Combine(Setup.EmuDirs.Ps2, "sstates")); if (!Directory.Exists(d)) return;
            var f = new DirectoryInfo(d).GetFiles(ds ? "*_resume.sav" : "*.resume.p2s").Where(x => x.LastWriteTime > playStart).OrderByDescending(x => x.LastWriteTime).FirstOrDefault(); if (f == null) return;
            var m = ResumeMap(); m[ResumeKey] = f.FullName; Directory.CreateDirectory(Paths.Config); File.WriteAllText(ResumeFile, m.ToJsonString()); Ui.Log("resume spot: " + f.Name);
        }
        catch (Exception x) { Ui.Log("resume spot: " + x.Message); }
    }
    // play online with someone on another PC (Settings > Players, "another PC"): RetroArch's netplay, for the systems it plays in step (like Windows)
    void Online()
    {
        RetroArch.NetArgs = new(); RetroArch.NetLines = new(); FriendLink.Current?.Dispose();
        bool net = FriendPlay.Can(emuName, core) && Net == null;
        var friends = net ? OasisPlay.Players.Load().list.Where(p => p.where == "online" && p.host != "").ToList() : new();
        var me = OasisPlay.Players.Current(); var nick = (OasisPlay.Players.Active() ?? me).name;   // (the one who is playing, also with shared saves)
        // a friend outside the home: picked in the games window («العب مع صاحبك» on the game's page, or the friends list), nothing to ask here
        if (net && want is { } fw && OasisPlay.Players.FriendsFor(OasisPlay.Players.Active()))
        {
            FriendPlay.Go(fw, nick, Paths.Root, core: this.emu.Core, rom: rom, done: s =>
            {
                if (s == null) { Ui.Log("a friend's game: back"); Pads.Shutdown(); life.Shutdown(); return; }
                RetroArch.NetArgs = s.Args; RetroArch.NetLines = s.Lines; resumeNow = false; Go();
            });
            return;
        }
        if (friends.Count == 0) { Go(); return; }
        var items = new List<(string file, string en, string ar)> { ("", "Play here", "العب هنا") };
        int lan = items.Count;
        foreach (var f in friends) { items.Add(("", $"Open the game for {f.name}", $"افتح اللعبة لـ {f.name}")); items.Add(("", $"Join {f.name}'s game", $"ادخل لعبة {f.name}")); }
        Pickers.PickVersion(items, i =>
        {
            if (i < 0) { Pads.Shutdown(); life.Shutdown(); return; }
            if (i >= lan)
            {
                int k = i - lan; var f = friends[k / 2]; this.emu.Core = FriendPlay.CoreFor(core, rom, Path.Combine(Setup.EmuDirs.Ra, "cores"));
                RetroArch.NetArgs = k % 2 == 0 ? new() { "-H", "--nick", nick } : new() { "-C", f.host, "--nick", nick };
                RetroArch.NetLines = FriendPlay.NotPublic.ToList();
                resumeNow = false;   // (the host's game is the one both play)
                Ui.Log($"online: {(k % 2 == 0 ? "hosting for" : "joining")} {f.name} ({f.host})");
            }
            Go();
        }, "Online", "أونلاين");
    }
    void Go()
    {
        if (emuName == "retroarch") DcNet.Set(core, rom);
        if (emu is not NewConsole { Set: null } nc) { Going(); return; }
        // Xbox, Xbox 360, PS Vita: the console's files, the player's own saves and (Vita, the first time) the game's installation
        Action? note = null;
        void Tell(string en, string ar) => Dispatcher.UIThread.Post(() => { note?.Invoke(); note = en == "" ? null : Pickers.Busy(en, ar, () => NewConsoles.Stop = true); });
        var l = GameSetting.For(emu.Name, emu.Core, rom); GameSetting.Load(GameKey, l); nc.ApplySettings(l.Where(s => s.Value > 0).ToDictionary(s => s.Id, s => s.Saved));
        System.Threading.Tasks.Task.Run(() =>
        {
            string en = "", ar = ""; try { nc.Ready(Tell); en = nc.Set!.WhyEn; ar = nc.Set.WhyAr; }
            catch (Exception x) { Ui.Log("getting the console ready: " + x); Tell("", ""); en = "Something went wrong while getting the game ready"; ar = "صار خطأ واحنا نجهّز اللعبة"; }
            Dispatcher.UIThread.Post(() =>
            {
                if (nc.Set is { Stopped: true }) { Pads.Shutdown(); life.Shutdown(); return; }
                if (en == "") { Going(); return; }
                Pickers.Ask("The game can't start yet", "اللعبة ما تشتغل الحين", en, ar, new[] { ("Back to the games", "ارجع للألعاب", "", "") }, _ => { Pads.Shutdown(); life.Shutdown(); });
            });
        });
    }
    bool waited;
    void Going()
    {
        // (a game in step with a friend's: until the host's side is up; Dreamcast: until the host's memory cards are here)
        if (Net is StepRoom or FlycastRoom or Ps2Room && !waited) { waited = true; System.Threading.Tasks.Task.Run(Net!.Wait).ContinueWith(_ => Avalonia.Threading.Dispatcher.UIThread.Post(Going)); return; }
        // this game's cheats (Setup/Cheats.cs lists); why there are none, like the Windows menu says
        try { cheats = Setup.Cheats.For(emuName, rom); if (cheats != null) cheatVals = Setup.Cheats.Values(cheats); } catch (Exception x) { Ui.Log("cheats: " + x.Message); }
        Ui.Log($"cheats: {cheats?.items.Count ?? 0} ({cheats?.mode})");
        cheatHint = emuName switch
        {
            "ppsspp" or "melonds" or "flycast" => "Cheats for this game are in the main emulator (RetroArch)|أكواد غش اللعبة في المحاكي الأساسي (RetroArch)",
            "lichii" or "fritchii" => "On Switch, cheats come as mods (add-ons). None are installed for this game|في السويتش أكواد الغش تجي على شكل مودات (إضافات)، وما فيه أكواد غش مركّبة لهاللعبة",
            "cemu" => "Only Breath of the Wild has cheats in Cemu|بس Breath of the Wild فيها أكواد غش في Cemu",
            "dolphin" when rom.Contains("Mario Kart Wii") => "No useful cheats for Mario Kart Wii|ما فيه أكواد غش مفيدة لماريو كارت وي",
            "retroarch" when core == "azahar" => "No cheats for 3DS games|ما فيه أكواد غش لألعاب 3DS",
            "retroarch" when core is "mednafen_psx_hw" or "pcsx2" or "dolphin" => "Cheats are set up in the main emulator: start the game with it|أكواد الغش مضبوطة في المحاكي الأساسي: شغّل اللعبة فيه",
            _ => "No cheats found for this game|ما لقيت أكواد غش لهاللعبة"
        };
        playStart = DateTime.Now; SlotPics.Session = playStart;
        // the player (Settings > Players): their own saves in each emulator when "every player has their own saves" is on (like Windows)
        OasisPlay.Players.Apply(emu.Name, out var raLines, out var rpUser); RetroArch.PlayerLines = raLines; Rpcs3.User = rpUser;
        if (emu.Name is "lichii" or "fritchii") ModStore.FpsAtStart();   // (one frame rate only: the store's mod wins over a community cheat)
        emu.Prepare();   // the virtual keyboard is made now, so the desktop knows it before the first key
        keepsSpot = Net == null && emuName is "retroarch" or "duckstation" or "pcsx2";   // these keep the spot when the game is closed (play time over)
        DeviceStart();
        PlayMode.Enter();   // the desktop's notifications quiet while playing (PlayMode.cs; the same Tools/play-mode.json as Windows)
        try { if (Manual.Find(rom) is { } mp) { manual = Manual.Pages(mp); Ui.Log("manual: " + mp); } } catch (Exception x) { Ui.Log("manual: " + x.Message); }   // "Game Manual" in the menu (Manual.cs)
        Run(resumeNow);
        timer.Tick += (_, _) => Tick(); timer.Start();
        // Ctrl+Shift+M on the keyboard opens the menu too (MenuKeyboard.cs: KDE's global shortcut, or the keyboards themselves)
        menuKeys = MenuKeyboard.Start(() => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (menu == null && emu.Running) { Ui.Log("shortcut: menu (" + MenuKeyboard.Keys + ")"); OpenMenu(); } }));
        MenuHint();
    }

    /// the first 3 games with each kind of pad (touchpad / Share / L3+R3 / not supported): once the game is up, which button opens our menu
    /// (<config>/menu-hint.json: { "touch": 2, ... }), like Windows Notice.MenuHint
    MenuKeyboard? menuKeys;
    void MenuHint()
    {
        try
        {
            if (Pads.List.Count == 0 && menuKeys != null)   // (no controller: the keyboard's shortcut, the first 3 games, like Windows)
            {
                string kf = Path.Combine(Paths.Config, "menu-hint.json");
                var kh = File.Exists(kf) ? System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(kf))!.AsObject() : new System.Text.Json.Nodes.JsonObject();
                int kn = (int?)kh["keyboard"] ?? 0; if (kn >= 3) return;
                kh["keyboard"] = kn + 1; Directory.CreateDirectory(Paths.Config); File.WriteAllText(kf, kh.ToJsonString());
                Avalonia.Threading.DispatcherTimer.RunOnce(() => { if (emu.Running && menu == null) Hint($"Press {MenuKeyboard.Keys} for the menu: save, load, settings, close", $"اضغط {MenuKeyboard.Keys} عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"); }, TimeSpan.FromSeconds(7));
                return;
            }
            if (Pads.List.Count == 0) return;
            string mode = Pads.MenuMode(Pads.LeaderPad()), f = Path.Combine(Paths.Config, "menu-hint.json");
            if (mode == "touch" && touchSel && Pads.LeaderPad() is { HasTouchpad: true }) mode = "select";
            var h = File.Exists(f) ? System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(f))!.AsObject() : new System.Text.Json.Nodes.JsonObject();
            int n = (int?)h[mode] ?? 0; if (n >= 3) return;
            h[mode] = n + 1; Directory.CreateDirectory(Paths.Config); File.WriteAllText(f, h.ToJsonString());
            var (en, ar) = mode switch
            {
                "home" => ("Press ⌂ (the Home button) for the menu: save, load, settings, close", "اضغط ⌂ (زر الهوم) عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"),
                "startselect" => ("Press ▣ + ☰ together for the menu: save, load, settings, close", "اضغط ▣ و ☰ مع بعض عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"),
                "share" => ("Press ⎙ (Share) for the menu: save, load, settings, close", "اضغط ⎙ عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"),
                "sticks" => ("Press both sticks in (◐ + ◑) for the menu: save, load, settings, close", "اضغط العصاتين ◐ و ◑ مع بعض عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"),
                "none" => ("This controller can't open the menu: it needs sticks that press in (◐ + ◑)", "يد التحكم هذي ما تفتح القائمة: لازم يد عصيّها تنضغط ◐ و ◑"),
                "select" => ("In this game the touchpad is the game's Select. Press ▣ (Select) quickly for the menu", "في هاللعبة التاتش باد هو Select حق اللعبة. اضغط ▣ (Select) ضغطة سريعة عشان تفتح القائمة"),
                _ => ("Press ⊡ (the touchpad) for the menu: save, load, settings, close", "اضغط ⊡ (التاتش باد) عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج")
            };
            Ui.Log($"menu hint ({mode}, {n + 1} of 3)");
            Avalonia.Threading.DispatcherTimer.RunOnce(() => { if (emu.Running && menu == null) Hint(en, ar); }, TimeSpan.FromSeconds(7));
        }
        catch (Exception x) { Ui.Log("menu hint: " + x.Message); }
    }

    /// (a game with no save states, or one online: the hint does not name them. Menu.cs MenuHintText does the same)
    void Hint(string en, string ar)
    {
        if (emu.NotHere("Save") != null) { en = en.Replace("save, load, ", ""); ar = ar.Replace("حفظ، تحميل، ", ""); }
        Pickers.Notice(en, ar, 9000);
    }

    bool weClosed;   // closed from here (the menu, Select + Start, play time over), not by itself
    void Shut() { weClosed = true; emu.Do("Close"); }
    /// the emulator stopped by itself as soon as it started (an error in the first 15 seconds, or gone in under 3): the games window says so
    /// (LibraryWindow.Failed, the same card as on Windows)
    static string FailFile => Path.Combine(Paths.Root, "Tools", "last-fail.txt");
    void NoteFail()
    {
        try
        {
            double up = (DateTime.Now - emu.Began).TotalSeconds; int code = emu.ExitCode;
            if (weClosed || Net is not (null or PspNetRoom or LinkRoom) || !(up < 3 || up < 15 && code != 0 || up < 8 && spotStart)) { File.Delete(FailFile); return; }
            File.WriteAllText(FailFile, WinGame.EmuTitle(emu.Name) + (spotStart ? "|spot" : "")); Ui.Log($"the emulator closed by itself after {up:0.0} s (code {code})");
        }
        catch (Exception x) { Ui.Log("last fail: " + x.Message); }
    }
    void Run(bool resume = false)
    {
        weClosed = false;
        var list = GameSetting.For(emu.Name, emu.Core, rom); GameSetting.Load(GameKey, list);
        var ts = list.FirstOrDefault(s => s.Id == "touchsel");
        touchSel = GameSetting.TouchSel(emu.Name, emu.Core, rom + " " + listed, ts is { Value: > 0 } ? ts.Saved : null); MenuWindow.SelectMenu = touchSel;
        if (touchSel) Ui.Log("Select on the touchpad: on (the menu: a quick press of Select)");
        // «زر القائمة» of this game (before PadSetup: RetroArch's and RPCS3's Home follow it): only that way opens the menu here
        var mb = list.FirstOrDefault(s => s.Id == "menubtn"); Pads.GameMenu = mb is { Value: > 0 } && GameSetting.MenuWays.Contains(mb.Saved) ? mb.Saved : null;
        if (Pads.GameMenu != null) Ui.Log($"menu button for this game: {Pads.GameMenu} only");
        var wii = emu.Name == "dolphin" && WiiPads.IsWii(rom) ? Net is DolphinRoom { Pads: not "" } r ? r.Pads : WiiPads.Of(rom, list.FirstOrDefault(s => s.Id == "wiipad") is { Value: > 0 } wp ? wp.Saved : null) : "gc"; if (wii != "gc") Ui.Log("Wii controller: " + wii);
        PadSetup.Apply(emu.Name, emu.Core, rom, touchSel, wii);   // each player's buttons on their own pad (before the game's own settings, which are put back after)
        var own = list.Where(s => s.Value > 0).ToDictionary(s => s.Id, s => s.Saved);
        if (TexPacks.Has(emu.Name, emu.Core) && GameSetting.TexturesOff(GameKey)) own[TexPacks.Key] = "off";   // (its texture packs off on its page)
        FpsCounter.Set(own.GetValueOrDefault("fps")); emu.ApplySettings(own);
        Slot = slotAt = 1;   // every emulator starts on its first slot, after a restart for cheats or settings too
        DiscNames.Fix(rom);   // (a .cue from Windows that names its .bin in other letters: DiscNames.cs)
        if (Net is { Stopped: true }) { Ui.Log("the friend left before the start"); weClosed = true; return; }   // (nothing runs: Tick ends it)
        emu.Start(Slot, resume);
    }

    void Tick()
    {
        if (!emu.Running)
        {
            if (cheatsDue) WriteCheats();   // the emulator has closed (it writes its own settings on the way out): now the cheats
            if (relaunching) { relaunching = false; spotStart = false; Run(resume: resumeAfter); resumeAfter = true; return; }
            NoteFail(); KeepSpot(); FriendLink.Current?.Dispose();   // (a game with a friend is over)
            Ui.Log("game closed"); timer.Stop(); menuKeys?.Dispose(); menuKeys = null; Desktop.StopScreen(); DeviceEnd(); PlayMode.Exit(); emu.Finish(); LearnId(); Pads.Shutdown();
            // (first: a save folder this game made in the home folder, RetroArch's for a core played the first time, goes to the games' drive: SaveDrive.cs)
            // a dated copy of the saves this game changed (Settings > Saves > "Restore a save"), and the backup folder if this PC uses one
            var since = playStart; var game = Path.GetFileNameWithoutExtension(rom); var en = emuName;
            System.Threading.Tasks.Task.Run(() => { Thread.Sleep(1500); try { Setup.SaveDrive.Run(m => Ui.Log(m)); } catch (Exception x) { Ui.Log("saves drive: " + x.Message); } Setup.SaveBackup.Snapshot(since, game, en); }).Wait(TimeSpan.FromSeconds(60));
            // the changed saves to the backup folder or the cloud: in its own process, so the game list comes back at once
            try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "saves", "--upload", since.ToString("o") } }); } catch (Exception x) { Ui.Log("saves upload: " + x.Message); }
            // play time: this player's time today and in this game (Settings > Players)
            try { if (active != null) { var rel = Path.GetRelativePath(Paths.Root, rom); OasisPlay.Players.AddPlayTime(active.id, rel.StartsWith("..") ? rom : rel, playStart, DateTime.Now); } } catch (Exception x) { Ui.Log("play time: " + x.Message); }
            // how long the game was up, for the game browser: it marks a game played (last played, times played) only after one that really ran
            try { File.WriteAllText(Path.Combine(Paths.Root, "Tools", "last-run.txt"), ((int)(DateTime.Now - playStart).TotalSeconds).ToString()); } catch (Exception x) { Ui.Log("last run: " + x.Message); }
            // "Switch player" in the menu: who plays from now on, then back to the games
            if (switchAfter) { Pads.Init(); Pickers.PickWho(_ => { Pads.Shutdown(); OasisPlay.Players.RestartEsDeLater(); life.Shutdown(); }); return; }   // (ES-DE again with the new player's lists)
            life.Shutdown(); return;
        }
        if (deadline != null && menu == null) TimeTick();
        if (menu == null) { DeviceTick(); PadTick(); }
        // test mode (OASIS_TEST=1): /tmp/oasis-cmd "menu down,south,..." opens the menu and presses those buttons; "press east" presses in the open menu
        if (Environment.GetEnvironmentVariable("OASIS_TEST") == "1" && File.Exists("/tmp/oasis-cmd"))
        {
            var c = File.ReadAllText("/tmp/oasis-cmd").Trim().Split(' ', 2); File.Delete("/tmp/oasis-cmd");
            if (c[0] == "menu" && menu == null) { OpenMenu(); if (c.Length > 1) menu!.Script(c[1].Split(',')); }
            else if (c[0] == "press" && menu != null && c.Length > 1) menu.Script(c[1].Split(','));
            return;
        }
        if (menu != null && Net is { Stopped: true }) { menu.Close(); return; }   // (the friend is gone)
        if (menu != null) return;   // the menu reads the controller itself
        int b = Pads.Poll(); var pad = Pads.LeaderPad(); string mode = Pads.MenuMode(pad);
        bool sel = Pads.AnyHeld(Pads.Back);
        if (b >= 0)
        {
            int btn = b % 100;
            if (sel && btn == Pads.R1) { emu.Do("Save"); Ui.Log("shortcut: save"); }
            else if (sel && btn == Pads.L1) { emu.Do("Load"); Ui.Log("shortcut: load"); }
            else if (mode == "home" && btn == Pads.Guide) { Ui.Log("shortcut: menu (Home)"); OpenMenu(); }
            else if (Pads.OwnMode(pad) == "touch" && btn == Pads.Touchpad && !Pads.OnlyChosen(pad) && !touchSel) OpenMenu();
            else if (Pads.OwnMode(pad) == "share" && btn == Pads.Misc1 && !Pads.OnlyChosen(pad)) OpenMenu();
        }
        // Select on the touchpad: a quick press of Select alone opens the menu (pads with a touchpad: on the others Select stays the game's)
        if (touchSel && pad != null && pad.HasTouchpad && !Pads.OnlyChosen(pad))
        {
            bool s = Pads.Held(pad, Pads.Back);
            if (s && !selPrev) { selDirty = false; selAt = DateTime.Now; }
            if (s) { for (int k = 0; k < 26; k++) if (k != Pads.Back && Pads.Held(pad, k)) selDirty = true; if (Pads.Axis(pad, 4) > 20000 || Pads.Axis(pad, 5) > 20000) selDirty = true; }
            bool tap = !s && selPrev && !selDirty && (DateTime.Now - selAt).TotalMilliseconds < 600;
            selPrev = s;
            if (tap) { Ui.Log("shortcut: menu (a quick press of Select)"); OpenMenu(); return; }
        }
        // L3 + R3 held a moment: the menu (the player's choice, or a pad with no Home button; once per hold)
        if (pad != null && Pads.SticksOpen(pad) && Pads.AnyHeld(Pads.L3) && Pads.AnyHeld(Pads.R3))
        {
            if (sticksAt == DateTime.MaxValue) sticksAt = DateTime.Now;
            else if (!sticksDone && (DateTime.Now - sticksAt).TotalMilliseconds >= Pads.SticksHoldMs) { sticksDone = true; Ui.Log("shortcut: menu (L3+R3)"); OpenMenu(); return; }
        }
        else { sticksAt = DateTime.MaxValue; sticksDone = false; }
        // Select + Start held a second: the game closes (a quick press of both stays the game's: many reset with it; off in the controller check).
        // Picked for the menu (startselect): pressed together and let go before that, the menu (at the press when closing is off)
        bool both = pad != null && Pads.Held(pad, Pads.Back) && Pads.Held(pad, Pads.Start), ssMenu = mode == "startselect";
        if (ssWait) { if (!both) ssWait = false; }   // (still down from the menu: let go first)
        else if (!both)
        {
            bool quick = closeAt != DateTime.MaxValue && !closeDone && (DateTime.Now - closeAt).TotalMilliseconds < Pads.CloseHoldMs;
            closeAt = DateTime.MaxValue; closeDone = false;
            if (ssMenu && Pads.CloseCombo && quick) { Ui.Log("shortcut: menu (Select+Start)"); OpenMenu(); return; }
        }
        else if (closeAt == DateTime.MaxValue)
        {
            closeAt = DateTime.Now;
            if (ssMenu && !Pads.CloseCombo) { ssWait = true; Ui.Log("shortcut: menu (Select+Start)"); OpenMenu(); return; }
        }
        else if (Pads.CloseCombo && !closeDone && (DateTime.Now - closeAt).TotalMilliseconds >= Pads.CloseHoldMs) { closeDone = true; Ui.Log("shortcut: Select+Start held, closing the game"); Shut(); return; }
    }

    // keys only reach the window in front: whatever the game must do while our menu is open waits until the menu has closed
    readonly List<string> later = new();

    void OpenMenu()
    {
        bool wasPaused = emu.Pause();
        Ui.Log("menu opened" + (wasPaused ? " (already paused)" : ""));
        later.Clear();
        menu = MenuWindow.ForGame(emu.Name, emu.Core, GameKey, Slot, Act, emu.NotHere, cheats, (int[])cheatVals.Clone(), cheatHint, OasisPlay.Players.AccountsOn(), deadline, manual); menu.EndsForAll = Net is DolphinRoom or N64Room or StepRoom or FlycastRoom or Ps2Room;
        menu.Closed += (_, _) =>
        {
            var m = menu!; var c = m.Chosen; menu = null; selPrev = selDirty = true;   // (a Select that closed the menu: its release does not open it again)
            if (m.CheatsChanged) { cheatVals = m.CheatVals; cheatsDue = true; }   // written once the emulator has closed (RetroArch: now, below)
            if (m.RaFlips.Count > 0) raFlips = m.RaFlips;
            AfterMenu(c, wasPaused);
        };
        menu.Show(); menu.Activate();
    }

    // things chosen while the menu stays open (Save, Slot)
    void Act(string what)
    {
        if (what == "Slot") Slot = Slot % 4 + 1;   // only counted: the emulator goes there once, before a save or a load, or when the menu closes
        else if (emu.Live) { SyncSlot(); emu.Do(what); } else later.Add(what);
    }
    int slotAt = 1;   // the slot the emulator is on
    /// the emulator goes to the menu's slot (each press had its own turn before, and 4 to 1 in an emulator with keys ended on another slot)
    void SyncSlot()
    {
        if (slotAt == Slot) return;
        Ui.Log($"save slot {slotAt} -> {Slot}"); emu.Slot(slotAt, Slot); slotAt = Slot;
    }

    void AfterMenu(string? chosen, bool wasPaused)
    {
        Ui.Log("menu: " + (chosen ?? "back"));
        Pads.Poll();   // drop the press that closed the menu
        emu.Refocus();   // keys: the game window gets the keyboard back first
        SyncSlot();
        foreach (var a in later) emu.Do(a);
        later.Clear();
        void Resume() { if (!wasPaused) emu.Resume(); }
        switch (chosen)
        {
            case "Load": emu.Do("Load"); Resume(); break;
            case "Rewind": Resume(); Rewind(); break;
            case "Fast": Resume(); emu.Do("Fast"); FpsCounter.FastToggled(); break;
            case "Disc": Resume(); emu.Do("Disc"); break;   // (the next disc in RetroArch; DuckStation and PCSX2: their own menu, Change Disc)
            case "Shot": emu.Do("Shot"); Resume(); break;
            case "Fps": if (FpsCounter.Ready) FpsCounter.Toggle(); else emu.Do("Fps"); Resume(); break;
            case "Mute": emu.Do("Mute"); Resume(); break;
            case "Restart": Resume(); emu.Do("Restart"); break;
            case "Close": Resume(); Shut(); break;
            case "Player": switchAfter = true; Resume(); Shut(); break;   // closed like "Close Game", then "Who are you?"
            case "Settings:apply" or "Cheats:apply":   // the game restarts with them, at the same spot (like Windows: save, then start again from that save)
                relaunching = true; Resume(); Thread.Sleep(200);
                if (!emu.Live) { emu.Do("Save"); Thread.Sleep(2500); }
                Shut(); break;
            case "Settings:restart" or "Cheats:restart":   // no save states here: started again from the beginning (the person saved inside the game)
                relaunching = true; resumeAfter = false; Resume(); Shut(); break;
            case "Cheats:live":   // RetroArch: the cheats flip while the game runs, and are written for next time
                Resume(); SendRaCheats(); WriteCheats(); break;
            default: Resume(); break;
        }
    }

    // ---------- cheats
    HashSet<int> raFlips = new();
    /// RetroArch's network commands: move to each cheat, then flip it
    void SendRaCheats()
    {
        int n = cheats?.items.Count ?? 0; if (n == 0 || raFlips.Count == 0) return;
        Thread.Sleep(400);
        foreach (var k in raFlips.OrderBy(x => x))
        {
            int steps = ((k - raPtr) % n + n) % n;
            for (int i = 0; i < steps; i++) RetroArch.Command("CHEAT_INDEX_PLUS");
            raPtr = k; RetroArch.Command("CHEAT_TOGGLE");
        }
        Ui.Log($"cheats: {raFlips.Count} flipped in RetroArch"); raFlips.Clear();
    }
    void WriteCheats()
    {
        cheatsDue = false; if (cheats == null) return;
        try { Thread.Sleep(500); Setup.Cheats.Set(cheats, cheatVals); Ui.Log("cheats saved: " + string.Join(",", cheatVals)); } catch (Exception x) { Ui.Log("cheats not saved: " + x.Message); }
    }

    /// the game's number in its emulator, for the game files list and the cheat lists (what the scan cannot read: PCSX2 / DuckStation games
    /// not listed by the emulator yet, encrypted Switch files): PCSX2 and Lichii write it in their log, DuckStation names its resume state after it
    void LearnId()
    {
        try
        {
            string? id = null, crc = null; var since = playStart.AddSeconds(-5);
            string Shared(string f) { try { using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); return new StreamReader(s).ReadToEnd(); } catch { return ""; } }
            switch (emuName)
            {
                case "pcsx2":
                {
                    var lg = Path.Combine(Setup.EmuDirs.Ps2, "logs/emulog.txt");
                    if (File.Exists(lg) && File.GetLastWriteTime(lg) > since) { var t = Shared(lg); var m = System.Text.RegularExpressions.Regex.Match(t, @"Serial: ([A-Z]{4}-\d{5})"); var c = System.Text.RegularExpressions.Regex.Match(t, @"(?m)CRC: ([0-9A-F]{8})"); if (m.Success) id = m.Groups[1].Value; if (c.Success) crc = c.Groups[1].Value; }
                    break;
                }
                case "lichii" or "fritchii":
                {
                    var lg = Path.Combine(Setup.EmuDirs.LiData, "log/eden_log.txt");
                    if (File.Exists(lg) && File.GetLastWriteTime(lg) > since) { var m = System.Text.RegularExpressions.Regex.Match(Shared(lg), "title_id=([0-9A-Fa-f]{16})"); if (m.Success) id = m.Groups[1].Value.ToUpperInvariant(); }
                    break;
                }
                case "duckstation":
                {
                    var st = Path.Combine(Setup.EmuDirs.Ds, "savestates");
                    var f = Directory.Exists(st) ? new DirectoryInfo(st).GetFiles("*_resume.sav").Where(x => x.LastWriteTime > since).OrderByDescending(x => x.LastWriteTime).FirstOrDefault() : null;
                    if (f != null) id = f.Name[..^"_resume.sav".Length];
                    break;
                }
            }
            if (id != null) { Setup.GameScan.NotePlayed(rom, emuName, id, crc); Ui.Log($"game id: {id} {crc}"); }
        }
        catch (Exception x) { Ui.Log("game id: " + x.Message); }
    }

    // rewind while ✕ is held
    void Rewind()
    {
        Ui.Log("rewind on"); emu.Rewind(true);
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        t.Tick += (_, _) =>
        {
            if (!Pads.AnyHeld(Pads.South) || !emu.Running) { emu.Rewind(false); Ui.Log("rewind off"); t.Stop(); return; }
            emu.RewindTick();
        };
        t.Start();
    }
}
