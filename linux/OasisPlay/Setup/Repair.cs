// Settings > "Check and fix", (Windows: the checks and fixes of Tools/GameLauncher/repair.ps1): everything Oasis Play needs on this PC, checked,
// and what is missing or broken put back with one press, without installing again. Saves and every choice made in Settings stay as they are.
//   program   : this program again from its own release (SelfUpdate.Repair)
//   emulators : an emulator (AppImage or Flathub app) or a RetroArch core missing: it comes back
//   lists     : a game list that cannot be read: kept in Backup, made again (GameList.Build)
// (ES-DE is not used since 0.23: the game browser is this program, so "program" covers it)
//   shortcuts : the menu and desktop icons
//   media     : always offered (not a fault): the games' folders looked at again (new games in the lists) and the pictures every game has
//               not got downloaded (covers, screenshots, title screens, game info; Windows: repair.ps1, the setup's scripts; Linux:
//               GameList / Media), then every cover there is asked whose it is: another game's is put right, one that may be is shown to
//               the person, who changes it or keeps it (Setup/CoverCheck.cs, both). By hand: the game's page, «الغلاف غلط؟» (CoverFix.cs)
//   videos    : always offered too: the videos the player has in EmuDeck, ES-DE, RetroBat... brought in for the games that have none
//               (VideoImport.cs), from the programs found on this PC or from a folder picked by hand
// BIOS and free space are only shown: the person adds those.
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public static class Repair
{
    /// (test: settings --page repair --fix presses "Fix" once the checks show; --fix media: «دوّر وحمّل»)
    public static Action<string?>? TestFix; static Action<string?>? testMedia, testRepair;
    /// the games window reads its lists again (new games, new pictures) once Settings close (LibrarySettings.cs)
    public static Action? ListsChanged;
    /// the page comes to the videos' row ("Look and layout" sends here); before the first check: once its rows are there
    public static Action? ShowVideos;
    /// to Games and library > covers and videos (SettingsShell.MediaPage)
    public static Action? ToMedia;
    public record Check(string id, bool ok, string ar, string en, string dAr, string dEn, string? fix);
    static string Tools => Path.Combine(Paths.Root, "Tools");
    static readonly Dictionary<string, string> Flatpaks = new() { ["Dolphin"] = "org.DolphinEmu.dolphin-emu", ["RetroArch"] = "org.libretro.RetroArch" };
    static JsonObject Installed() { try { return JsonNode.Parse(File.ReadAllText(Path.Combine(Tools, "installed.json")))!.AsObject(); } catch { return new(); } }
    static List<string> Arr(JsonObject j, string k) => (j[k] as JsonArray)?.Select(x => (string)x!).ToList() ?? new();
    static bool FlatpakHas(string id) { try { using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("flatpak") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "info", id } })!; p.StandardOutput.ReadToEnd(); p.WaitForExit(20000); return p.ExitCode == 0; } catch { return false; } }
    static string EsData => Path.Combine(Paths.Root, "ES-DE", "ES-DE");
    static IEnumerable<string> Lists() => new[] { Path.Combine(EsData, "custom_systems", "es_systems.xml") }.Where(File.Exists)
        .Concat(Directory.Exists(Path.Combine(EsData, "gamelists")) ? Directory.GetFiles(Path.Combine(EsData, "gamelists"), "gamelist.xml", SearchOption.AllDirectories) : Array.Empty<string>());
    static bool Readable(string f) { try { System.Xml.Linq.XDocument.Load(f); return true; } catch { return false; } }
    static (string file, string name, string arg, string icon)[] Icons => new[] { ("oasis-play.desktop", "Oasis Play", "play", "oasis-play.png"), ("oasis-play-settings.desktop", "Oasis Play - Settings", "settings", "oasis-play-admin.png") };
    static string Apps => Path.Combine(Paths.DataHome, "applications");

    // ---- Windows: the checks and the fixes of Tools\GameLauncher\repair.ps1 (the same as the PowerShell Settings' Repair.ps1 and the
    //   setup's FoundPage.ps1): Get-RepairChecks dot-sourced, its list as JSON; the fixes in their own hidden process (-Fix a,b -Status
    //   <file>), what it is doing read from its status file ("English|Arabic" lines, the last "done|done")
    static string WinRepair => Path.Combine(Tools, "GameLauncher", "repair.ps1");
    static List<Check> WinChecks()
    {
        var cmd = $"$ErrorActionPreference = 'SilentlyContinue'; $global:OasisLang = {WinJobs.Q(Lang.Code)}; . {WinJobs.Q(WinRepair)}; ConvertTo-Json -Compress -Depth 3 -InputObject @(Get-RepairChecks {WinJobs.Q(Paths.Root.TrimEnd('\\'))})";
        var r = new List<Check>();
        if (File.Exists(WinRepair))
            try
            {
                var (_, o) = WinJobs.PsCommand(cmd, 120000, "repair.ps1 Get-RepairChecks");
                var s = o.Trim(); int at = s.IndexOf('['); if (at > 0) s = s[at..];   // (anything printed before the list)
                foreach (var c in (JsonNode.Parse(s) as JsonArray ?? new()).Select(x => x!))
                    r.Add(new((string?)c["id"] ?? "", (bool?)c["ok"] == true, (string?)c["ar"] ?? "", (string?)c["en"] ?? "", (string?)c["dAr"] ?? "", (string?)c["dEn"] ?? "", (string?)c["fix"] is { Length: > 0 } f ? f : null));
            }
            catch (Exception e) { Ui.Log("repair: checks: " + e.Message); }
        if (r.Count == 0) r.Add(new("program", false, "ملفات Oasis Play", "Oasis Play's files", "ما قدرت أفحص: برنامج الفحص (repair.ps1) ناقص أو ما اشتغل.", "Couldn't check: the check (repair.ps1) is missing or did not run.", File.Exists(Path.Combine(Tools, "oasis-version.txt")) ? "program" : null));
        return r;
    }
    static void WinFix(IEnumerable<string> what, Action<string, string> say)
    {
        var status = Path.Combine(Path.GetTempPath(), $"oasis-repair-{Environment.ProcessId}.txt"); try { File.Delete(status); } catch { }
        var p = WinJobs.Ps(WinRepair, "-Fix", string.Join(',', what), "-Status", status); if (p == null) return;
        string last = "";
        void Read()
        {
            var l = WinJobs.Read(status).TrimStart('﻿').Replace("\r", "").Split('\n').LastOrDefault(x => x.Trim() != "")?.Trim() ?? "";
            if (l == "" || l == last || l == "done|done") return; last = l;
            var t = l.Split('|', 2); say(t[0], t.Length > 1 ? t[1] : t[0]);
        }
        while (!p.WaitForExit(500)) Read();
        Read(); p.Dispose();
        if (WinJobs.Read(status).Contains("GitHub busy|")) say("GitHub busy", "GitHub busy");   // (a line soon after another is not read above)
    }
    /// Windows: "program" put back while this program runs: its own files can't be replaced now, so the new copy waits and goes in when
    /// Oasis Play opens again (Update-OasisPlay.ps1 -Install keeps it staged when a file is in use)
    static bool WinWaitsForRestart => OperatingSystem.IsWindows() && File.Exists(Path.Combine(Paths.Root, "Updates", "oasis-staged", "ready.txt"));

    public static List<Check> Checks(JsonArray catalog, bool media = false)
    {
        var r = media ? new() : OperatingSystem.IsWindows() ? WinChecks() : LinuxChecks(catalog);
        // (Windows: repair.ps1 looks at the names only; this one also at the regions and at what is in the files)
        if (OperatingSystem.IsWindows() && r.FindIndex(c => c.id == "bios") is >= 0 and var at) try { r[at] = BiosCheck(catalog, Arr(Installed(), "systems")); } catch (Exception x) { Ui.Log("repair: BIOS: " + x.Message); }
        r.Add(MediaCheck());
        try { r.Add(VideoCheck()); } catch (Exception x) { Ui.Log("repair: videos: " + x.Message); }
        return r;
    }
    /// how many games there are and how many have no cover (the lists and the picture folders, nothing downloaded): quick
    public static (int games, int noCover) Pictures()
    {
        int n = 0, none = 0;
        try
        {
            var sf = Path.Combine(EsData, "custom_systems", "es_systems.xml"); if (!File.Exists(sf)) return (0, 0);
            foreach (var s in System.Xml.Linq.XDocument.Load(sf).Root!.Elements("system"))
            {
                var name = (string?)s.Element("name") ?? ""; if (name is "" or "players" or "multiplayer" or "settings" or "exit") continue;
                var gl = Path.Combine(EsData, "gamelists", name, "gamelist.xml"); if (!File.Exists(gl)) continue;
                var cov = Path.Combine(EsData, "downloaded_media", name, "covers");
                var have = Directory.Exists(cov) ? Directory.EnumerateFiles(cov, "*", SearchOption.AllDirectories).Select(f => Path.ChangeExtension(Path.GetRelativePath(cov, f), null)!.Replace('\\', '/')).ToHashSet(StringComparer.OrdinalIgnoreCase) : new HashSet<string>();
                foreach (var g in System.Xml.Linq.XDocument.Load(gl).Root!.Elements("game"))
                {
                    if ((string?)g.Element("hidden") == "true") continue;
                    var p = ((string?)g.Element("path") ?? "").TrimStart('.', '/'); if (p == "") continue;
                    n++; if (!have.Contains(Path.ChangeExtension(p, null)!)) none++;
                }
            }
        }
        catch (Exception e) { Ui.Log("repair: pictures: " + e.Message); }
        return (n, none);
    }
    static string Clips(int n) => Lang.Num(n, "فيديو واحد", "فيديوهين", "فيديوهات", "فيديو", "video", "videos");
    static string Size(long n) => n >= 1L << 30 ? Tr($"{n / (double)(1L << 30):0.#} جيجا", $"{n / (double)(1L << 30):0.#} GB") : Tr($"{BiosImport.Mb(n)} ميجا", $"{BiosImport.Mb(n)} MB");
    /// how many games have a video, and what the other programs on this PC have for the rest (fix "videos": there is something to bring)
    static Check VideoCheck()
    {
        var (n, with) = VideoImport.Count(); var (more, copy, from) = VideoImport.Sum(VideoImport.Look(VideoImport.Here()));
        string ar = with == 0 ? "ولا لعبة لها فيديو." : with == n ? $"كل الألعاب ({n}) لها فيديو." : $"{Lang.Games(with)} من {n} لها فيديو.", en = with == 0 ? "No game has a video." : with == n ? $"Every game ({n}) has a video." : $"{with} of {n} games have a video.";
        if (more > 0) { ar += $" لقينا {Clips(more)} لألعابك في {string.Join(" و ", from)}" + (copy > 0 ? $"، تاخذ {Size(copy)}." : "، وما تاخذ مساحة زيادة."); en += $" Found {Clips(more)} for your games in {string.Join(" and ", from)}" + (copy > 0 ? $"; they take {Size(copy)}." : "; they take no more space."); }
        else if (with < n) { ar += (with == 0 ? " وما لقينا فيديوهات لألعابك" : " ما لقينا غيرها") + " في برامج الألعاب الثانية على هالجهاز. عندك فيديوهات في قرص أو مجلد ثاني؟ اختاره."; en += (with == 0 ? " Found none for your games" : " Found no more") + " in the other game programs on this PC. Have videos on another drive or in another folder? Choose it."; }
        return new("videos", true, "فيديوهات الألعاب", "Games' videos", ar, en, more > 0 ? "videos" : null);
    }
    static Check MediaCheck()
    {
        var (n, none) = Pictures();
        const string howAr = " «دوّر وحمّل» يضيف الألعاب الجديدة، ويحمّل الصور الناقصة، ويصلّح الغلاف لو كان للعبة ثانية، والقديم ينحفظ في مجلد Backup. من دقيقة لكم دقيقة، ويحتاج الإنترنت.";
        const string howEn = " «Look and download» adds new games, downloads the missing pictures and puts right a cover that is another game's (the old one is kept in the Backup folder). A minute to a few minutes; it needs the internet.";
        return new("media", true, "الألعاب وصورها", "Games and their pictures",
            (none == 0 ? $"كل الألعاب ({n}) لها غلاف." : $"{Lang.Games(none)} من {n} بدون غلاف.") + howAr,
            (none == 0 ? $"Every game ({n}) has a cover." : $"{none} of {n} games have no cover.") + howEn, "media");
    }
    /// BIOS and firmware the chosen systems need and are not here (Windows and Linux the same: Bios.cs)
    static Check BiosCheck(JsonArray catalog, ICollection<string> sys)
    {
        var nb = new List<(string ar, string en)>();
        foreach (var e in catalog.Select(x => x!).Where(e => e["systems"]!.AsArray().Any(s => sys.Contains((string)s!["id"]!))))
            foreach (var it in e["files"]!.AsArray().Select(x => x!))
            {
                if ((bool?)it["required"] != true || ((string?)it["system"] is { } s0 && !sys.Contains(s0))) continue;
                var dests = it["dest"] is JsonArray da ? da.Select(x => (string)x!) : new[] { (string?)it["dest"] ?? "" };
                bool have = dests.Any(d => d != "" && Directory.Exists(Path.Combine(Paths.Root, d.Replace('\\', '/'))) && SettingsView.FindFiles(it, Path.Combine(Paths.Root, d.Replace('\\', '/'))) is { Count: > 0 } ff && Bios.Enough(it, ff));
                nb.AddRange(Bios.Missing(it, have).Select(m => ((string?)m["label"] ?? (string)it["id"]!, (string?)m["label_en"] ?? (string?)m["label"] ?? "")));
            }
        nb = nb.Distinct().ToList();
        return new("bios", nb.Count == 0, "ملفات النظام (BIOS) ونظام الجهاز", "BIOS and firmware", nb.Count == 0 ? "كل اللي تحتاجه الأجهزة اللي اخترتها موجود." : "ناقص (حطه في مجلد BIOS، وكل مجلد فيه ملف يقول وش يحتاج): " + string.Join("، ", nb.Select(x => x.ar)),
            nb.Count == 0 ? "Everything the systems you chose need is here." : "Missing (put it in the BIOS folder; each folder has a file that says what it needs): " + string.Join(", ", nb.Select(x => x.en)), null);
    }
    static List<Check> LinuxChecks(JsonArray catalog)
    {
        var r = new List<Check>(); var inst = Installed();
        // 1. the program
        var bad = new[] { "oasis-play", "libSDL3.so.0" }.Where(f => !File.Exists(Path.Combine(Tools, f))).ToList();
        bool canGet = File.Exists(Path.Combine(Tools, "oasis-version.txt"));
        r.Add(new("program", bad.Count == 0, "ملفات Oasis Play", "Oasis Play's files", bad.Count == 0 ? "كلها موجودة وسليمة." : "ناقص: " + string.Join("، ", bad), bad.Count == 0 ? "All there." : "Missing: " + string.Join(", ", bad), bad.Count > 0 && canGet ? "program" : null));
        // 2. the emulators and RetroArch's cores this PC chose
        var emus = Arr(inst, "emulators"); var miss = new List<string>();
        foreach (var e in emus)
            if (Flatpaks.TryGetValue(e, out var id)) { if (!FlatpakHas(id)) miss.Add(e); }
            else if (EmuUpdate.Has(e) && !File.Exists(Path.Combine(Paths.Root, "Emulators", e + ".AppImage"))) miss.Add(e);
        if (emus.Contains("RetroArch")) miss.AddRange(Arr(inst, "cores").Where(c => !File.Exists(Path.Combine(Paths.RetroArchDir, "cores", c + "_libretro.so"))).Select(c => "RetroArch: " + c));
        r.Add(new("emulators", miss.Count == 0, "المحاكيات", "The emulators", miss.Count == 0 ? $"كلها موجودة ({emus.Count})، وإعدادات Oasis Play ترجع فيها كل ما تفتح الألعاب." : "ناقص: " + string.Join("، ", miss),
            miss.Count == 0 ? $"All there ({emus.Count}); Oasis Play's settings go back into them every time the games open." : "Missing: " + string.Join(", ", miss), miss.Count > 0 ? "emulators" : null));
        // 3. the systems list and the game lists (in ES-DE/ES-DE, where they always were: the game browser reads them)
        var broken = Lists().Where(f => !Readable(f)).ToList(); bool sysBad = broken.Any(f => f.EndsWith("es_systems.xml")) || !File.Exists(Path.Combine(EsData, "custom_systems", "es_systems.xml"));
        var full = new Dictionary<string, string>(); try { foreach (var s in System.Xml.Linq.XDocument.Load(Path.Combine(EsData, "custom_systems", "es_systems.xml")).Root!.Elements("system")) if ((string?)s.Element("name") is { } sn) full[sn] = (string?)s.Element("fullname") ?? sn; } catch { }
        var names = broken.Select(f => Path.GetFileName(f) == "gamelist.xml" ? Path.GetFileName(Path.GetDirectoryName(f)!) : "es_systems.xml").Select(n => full.GetValueOrDefault(n, n)).ToList();   // the systems' names, as the games screen shows them
        if (sysBad && names.Count == 0) names.Add("es_systems.xml");
        r.Add(new("lists", names.Count == 0, "قوائم الألعاب", "The game lists", names.Count == 0 ? "كلها تنقرا." : "ما تنقرا: " + string.Join("، ", names) + (sysBad ? " (قائمة الأجهزة ترجع من التثبيت)" : ""),
            names.Count == 0 ? "All readable." : "Cannot be read: " + string.Join(", ", names) + (sysBad ? " (the systems list comes back from the setup)" : ""), names.Count > 0 && !sysBad ? "lists" : null));
        // 4. BIOS and firmware the chosen systems need (only shown)
        var sys = Arr(inst, "systems"); r.Add(BiosCheck(catalog, sys));
        // 4b. the PS3 system in RPCS3 (in the home folder: a reset or new system with the SD card or drive kept has none), from the
        //     PS3UPDAT.PUP the setup put in the BIOS folder
        var p3 = Path.Combine(Paths.Root, "BIOS", "PS3");
        var pup = sys.Contains("ps3") && emus.Contains("RPCS3") && Directory.Exists(p3) ? Directory.GetFiles(p3).FirstOrDefault(f => f.EndsWith(".pup", StringComparison.OrdinalIgnoreCase)) : null;
        if (pup != null)
        {
            bool fw = File.Exists(Path.Combine(EmuDirs.Rp, "dev_flash", "vsh", "etc", "version.txt"));
            r.Add(new("ps3fw", fw, "نظام PS3 في RPCS3", "The PS3 system in RPCS3", fw ? "مثبّت." : "مو مثبّت: يتثبّت من ملفه في مجلد BIOS، ونافذة RPCS3 تفتح دقيقة وتنقفل لحالها.",
                fw ? "Installed." : "Not installed: it goes in from its file in the BIOS folder; RPCS3's window opens for a minute and closes by itself.", fw ? null : "ps3fw"));
        }
        // 4c. Oasis Play in Steam (chosen in the setup; on SteamOS always): a reset system's new Steam has none
        var mineExe = Path.Combine(Tools, "oasis-play");
        if (((bool?)inst["steam"] ?? SteamShortcut.SteamOs) && SteamShortcut.SteamDir() != null)
        {
            bool st = SteamShortcut.Has(mineExe);
            r.Add(new("steam", st, "Oasis Play في Steam", "Oasis Play in Steam", st ? "موجود في مكتبة Steam." : Pads.SteamGameMode ? "مو موجود في مكتبة Steam. افتح هالصفحة من سطح المكتب عشان ترجّعه: وضع الألعاب ينقفل لو تقفل Steam." : "مو موجود في مكتبة Steam: يرجع له، وSteam ينقفل ويفتح لحاله.",
                st ? "In the Steam library." : Pads.SteamGameMode ? "Not in the Steam library. Open this page from the desktop to put it back: closing Steam closes Game Mode." : "Not in the Steam library: it goes back in; Steam closes and opens again by itself.", st || Pads.SteamGameMode ? null : "steam"));
        }
        // 5. the menu icons
        var ic = Icons.Where(i => !File.Exists(Path.Combine(Apps, i.file))).Select(i => i.name).ToList();
        r.Add(new("shortcuts", ic.Count == 0, "أيقونات القائمة وسطح المكتب", "The menu and desktop icons", ic.Count == 0 ? "موجودة." : "ناقص: " + string.Join("، ", ic), ic.Count == 0 ? "There." : "Missing: " + string.Join(", ", ic), ic.Count > 0 ? "shortcuts" : null));
        // 6. free space (only shown)
        long free = 0; try { free = new DriveInfo(Paths.Root).AvailableFreeSpace / (1L << 30); } catch { }
        r.Add(new("space", free >= 10, "المساحة الفاضية", "Free space", $"{free} جيجا فاضية في القرص" + (free < 10 ? ": قليلة، التحديثات وملفات الحفظ تحتاج مساحة." : "."), $"{free} GB free on the drive" + (free < 10 ? ": low, updates and saves need room." : "."), null));
        return r;
    }

    /// the fixes, one after the other (in the background); say(en, ar) = what it is doing
    public static void Fix(IEnumerable<string> what, Action<string, string> say)
    {
        var all = what.ToList(); if (OperatingSystem.IsWindows()) WinFix(all, say); else LinuxFix(all, say);
        if (all.Contains("media")) Covers(say);
    }
    /// what the check of the covers found the last time («دوّر وحمّل»)
    static CoverCheck.Result? covers; static int clips, shots;
    static void Covers(Action<string, string> say)
    {
        covers = null; clips = shots = 0;
        try
        {
            string en = "(5 of 5) Checking that each cover is its own game's", ar = "(5 من 5) جاري التأكد إن كل غلاف للعبته"; say(en, ar);
            try { LbIndex.Make((e, a) => say("(5 of 5) " + e, "(5 من 5) " + a)); } catch (Exception x) { Ui.Log("repair: game database: " + x.Message); }   // (without it: by libretro's list alone)
            covers = CoverCheck.Run(Ui.Log, (sys, i, n) => say($"{en}: {SysName(sys)} ({i} of {n})", $"{ar}: {SysName(sys)} ({i} من {n})")); if (covers.Failed) Media.Busy = true;
        }
        catch (Exception x) { Ui.Log("repair: covers: " + x.Message); }
        try { shots = CoverCheck.Shots(Ui.Log); } catch (Exception x) { Ui.Log("repair: screenshots: " + x.Message); }
        // (and each video its own game's: those that came from the program used before, by its own list)
        try { clips = VideoImport.Check(VideoImport.Here(), Ui.Log); if (clips > 0) Library.Videos.Forget(); } catch (Exception x) { Ui.Log("repair: videos: " + x.Message); }
    }
    static void LinuxFix(IEnumerable<string> what, Action<string, string> say)
    {
        foreach (var f in what)
            try
            {
                switch (f)
                {
                    case "program": say("Downloading Oasis Play's files again", "جاري تنزيل ملفات Oasis Play من جديد"); SelfUpdate.Repair(); break;
                    case "emulators":
                    {
                        say("Bringing the emulators back", "جاري إرجاع المحاكيات"); var inst = Installed(); var emus = Arr(inst, "emulators");
                        foreach (var e in emus)
                            if (Flatpaks.TryGetValue(e, out var id)) { if (!FlatpakHas(id)) Run("flatpak", "install", "--user", "-y", "--noninteractive", "flathub", id); }
                            else if (EmuUpdate.Has(e) && !File.Exists(Path.Combine(Paths.Root, "Emulators", e + ".AppImage"))) EmuUpdate.Restore(e);
                        if (emus.Contains("RetroArch"))
                        {
                            var cd = Path.Combine(Paths.RetroArchDir, "cores"); Directory.CreateDirectory(cd);
                            foreach (var c in Arr(inst, "cores").Where(c => !File.Exists(Path.Combine(cd, c + "_libretro.so"))))
                            {
                                var z = Path.Combine(Path.GetTempPath(), $"oasis-{c}.zip");
                                try { Net.Download($"https://buildbot.libretro.com/nightly/linux/x86_64/latest/{c}_libretro.so.zip", z); System.IO.Compression.ZipFile.ExtractToDirectory(z, cd, true); } finally { try { File.Delete(z); } catch { } }
                            }
                        }
                        Guard.Run(Ui.Log);   // Oasis Play's settings in every emulator
                        break;
                    }
                    case "lists":
                    {
                        say("Making the game lists again", "جاري تجهيز قوائم الألعاب من جديد");
                        var bk = Path.Combine(Paths.Root, "Backup", "broken-lists-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                        foreach (var l in Lists().Where(x => !Readable(x) && Path.GetFileName(x) == "gamelist.xml"))
                        { var to = Path.Combine(bk, Path.GetRelativePath(EsData, l)); Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Move(l, to, true); }
                        GameList.Build(Ui.Log, force: true); Players.SyncTile();
                        break;
                    }
                    case "ps3fw":
                    {
                        say("Installing the PS3 system: RPCS3's window opens and closes by itself", "جاري تثبيت نظام PS3: نافذة RPCS3 تفتح وتنقفل لحالها");
                        var p3 = Path.Combine(Paths.Root, "BIOS", "PS3");
                        var pup = Directory.Exists(p3) ? Directory.GetFiles(p3).FirstOrDefault(x => x.EndsWith(".pup", StringComparison.OrdinalIgnoreCase)) : null;
                        if (pup != null) Installer.Ps3Firmware(pup, Ui.Log);
                        break;
                    }
                    case "steam":
                    {
                        say("Putting Oasis Play in Steam", "جاري إضافة Oasis Play لـ Steam");
                        var icons = Path.Combine(Tools, "icons");
                        Ui.Log("repair: " + SteamShortcut.Add(Path.Combine(Tools, "oasis-play"), Path.Combine(icons, "oasis-play.png"), Path.Combine(icons, "steam")));
                        break;
                    }
                    case "media":
                    {
                        // the lists (new games), the pictures libretro-thumbnails has, the game info and the pictures still missing from
                        // LaunchBox, the lists again with the info in, and the translated copies' labels: as the setup does them
                        say("(1 of 5) Looking for new games", "(1 من 5) جاري البحث عن ألعاب جديدة");
                        GameList.Build(Ui.Log, force: true);
                        say("(2 of 5) Downloading the missing covers", "(2 من 5) جاري تنزيل الأغلفة الناقصة");
                        Media.Covers(Ui.Log, step: (sys, i, n) => say($"(2 of 5) Downloading the missing covers: {SysName(sys)} ({i} of {n})", $"(2 من 5) جاري تنزيل الأغلفة الناقصة: {SysName(sys)} ({i} من {n})"));
                        say("(3 of 5) Downloading the game info (the first time a big file, a few minutes)", "(3 من 5) جاري تنزيل معلومات الألعاب (أول مرة ملف كبير، كم دقيقة)");
                        try { GameList.Info(Ui.Log); } catch (Exception x) { Ui.Log("repair: game info: " + x.Message); }
                        say("(4 of 5) Updating the game lists", "(4 من 5) جاري تحديث قوائم الألعاب");
                        GameList.Build(Ui.Log, force: true); Media.Copies(Ui.Log);
                        try { GameList.Labels(Ui.Log); } catch (Exception x) { Ui.Log("repair: labels: " + x.Message); }
                        Players.SyncTile();
                        break;
                    }
                    case "shortcuts":
                    {
                        say("Making the icons", "جاري تجهيز الأيقونات");
                        var mine = Path.Combine(Tools, "oasis-play"); var icons = Path.Combine(Tools, "icons");
                        var desk = Hardware.Run("xdg-user-dir", "DESKTOP").Trim(); if (desk == "" || desk == Paths.Home) desk = Path.Combine(Paths.Home, "Desktop");
                        foreach (var (file, name, arg, icon) in Icons)
                        {
                            var text = $"[Desktop Entry]\nType=Application\nName={name}\nExec=\"{mine}\" {arg}\nIcon={Path.Combine(icons, icon)}\nTerminal=false\nCategories=Game;\n";
                            Directory.CreateDirectory(Apps); File.WriteAllText(Path.Combine(Apps, file), text);
                            if (Directory.Exists(desk)) { var d = Path.Combine(desk, file); File.WriteAllText(d, text); try { File.SetUnixFileMode(d, File.GetUnixFileMode(d) | UnixFileMode.UserExecute); } catch { } Hardware.Run("gio", $"set \"{d}\" metadata::trusted true"); }
                        }
                        AppIcons.Refresh(Paths.Root, true);   // (this version's pictures, and the icons point to them)
                        break;
                    }
                }
            }
            catch (Exception x) { Ui.Log($"repair {f}: {x.Message}"); }
    }
    /// a system's name as the games screen shows it ("gc" -> "Nintendo GameCube")
    static string SysName(string sys)
    {
        try { return System.Xml.Linq.XDocument.Load(Path.Combine(EsData, "custom_systems", "es_systems.xml")).Root!.Elements("system").FirstOrDefault(s => (string?)s.Element("name") == sys)?.Element("fullname")?.Value ?? sys; } catch { return sys; }
    }
    static void Run(string exe, params string[] a) { try { var psi = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false }; foreach (var x in a) psi.ArgumentList.Add(x); System.Diagnostics.Process.Start(psi)!.WaitForExit(30 * 60000); } catch (Exception e) { Ui.Log($"repair: {exe}: {e.Message}"); } }

    /// the Settings page, as the mockup s-6-repair draws it: a box with the last check's headline and "Check again" (and "Fix all" when more
    /// than one thing can be fixed), then one box of rows: a round mark (teal tick or amber "!"), the name and what was found, and "Fix" on
    /// a row that can be fixed here
    /// media: the page of the covers and the videos instead (Games and library), with those two rows; the other one has a row that leads there
    public static StackPanel Page(Dictionary<Control, string> titles, JsonArray catalog, bool media = false)
    {
        var p = SettingsView.KitPage(); titles[p] = Tr("افحص وصلّح", "Check and fix");
        var head = SettingsView.KBox(p, pad: new Thickness(26, 20));
        var hd = new DockPanel(); head.Children.Add(hd);
        var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(btns, Dock.Right); hd.Children.Add(btns);
        var htx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; hd.Children.Add(htx);
        var headline = new TextBlock { FontSize = 23, FontWeight = FontWeight.Medium, Foreground = SettingsView.ShText, TextWrapping = TextWrapping.Wrap }; htx.Children.Add(headline);
        var msg = SettingsView.KSmall(""); htx.Children.Add(msg);
        var ask = SettingsView.KBox(p, pad: new Thickness(26, 16)); ((Border)ask.Parent!).IsVisible = false;   // (the covers that may be another game's)
        var box = SettingsView.KBox(p, pad: new Thickness(26, 8));
        List<string> todo = new(); bool shown = false, busy = false, toVideos = false; int left = 0; StackPanel? vrow = null;
        void Top() { if (Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<ScrollViewer>(p) is { } sv) sv.Offset = default; }   // (what it is doing shows at the top, over the rows)
        void ToRow() => Avalonia.Threading.DispatcherTimer.RunOnce(() => { vrow?.BringIntoView(new Rect(0, 0, 10, vrow.Bounds.Height + 40)); vrow?.Children.OfType<Border>().FirstOrDefault()?.Focus(); }, TimeSpan.FromMilliseconds(350));
        if (media) ShowVideos = () => { if (vrow != null && !busy) ToRow(); else toVideos = true; };
        Border Pill(string text, Action a)
        {
            var b = new Border { Height = 40, CornerRadius = new CornerRadius(20), Background = SettingsView.ShAcc, Padding = new Thickness(20, 0), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeight.Medium, Foreground = SettingsView.ShAccT, VerticalAlignment = VerticalAlignment.Center } };
            SettingsView.KPress(b, a); return b;
        }
        // a picture of a cover, read behind the page
        static Control Cover(string? file, string word)
        {
            var im = new Image { Height = 150, MaxWidth = 140, Stretch = Stretch.Uniform }; var tx = new TextBlock { Text = word, FontSize = Ds.Caption, Foreground = SettingsView.ShText2, HorizontalAlignment = HorizontalAlignment.Center };
            Task.Run(() => { try { using var s = File.OpenRead(file!); var b = Avalonia.Media.Imaging.Bitmap.DecodeToHeight(s, 300); Avalonia.Threading.Dispatcher.UIThread.Post(() => im.Source = b); } catch { } });
            return new StackPanel { Spacing = 6, Width = 140, VerticalAlignment = VerticalAlignment.Center, Children = { new Border { Height = 150, Child = im }, tx } };
        }
        // «أغلفة نشك فيها»: each with the cover it has, the one found, and the person's choice. at: the row the controller goes to after one is done
        void Doubts(int at = -1, string? said = null)
        {
            var l = CoverCheck.Doubts; ask.Children.Clear(); ((Border)ask.Parent!).IsVisible = l.Count > 0 || said != null; if (l.Count == 0 && said == null) return;
            ask.Children.Add(new TextBlock { Text = l.Count == 0 ? Tr("خلصت الأغلفة اللي نشك فيها", "The covers we were not sure of are done") : Tr($"أغلفة نشك فيها ({l.Count})", $"Covers we are not sure of ({l.Count})"), FontSize = Ds.BoxTitle, FontWeight = Ds.Strong, Foreground = SettingsView.ShText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
            ask.Children.Add(SettingsView.KSmall(said ?? Tr("يمكن يكون الغلاف للعبة ثانية، ويمكن أنت اخترته. ما غيّرنا فيها شي: شوف الاثنين واختر.", "The cover may be another game's, or one you chose yourself. Nothing was changed: look at the two and choose.")));
            var first = new List<Border>();
            foreach (var d in l.ToList())
            {
                ask.Children.Add(new Border { Height = 1, Background = SettingsView.ShLine, Margin = new Thickness(0, 14) });
                var dp = new DockPanel(); ask.Children.Add(dp);
                var acts = new StackPanel { Spacing = 10, Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, MinWidth = 130 }; DockPanel.SetDock(acts, Dock.Right); dp.Children.Add(acts);
                int i = l.IndexOf(d);
                var yes = Pill(Tr("بدّله", "Change it"), async () =>
                {
                    if (busy) return; busy = true; ask.IsEnabled = false; ask.Opacity = 0.5; bool ok = false;
                    try { ok = await Task.Run(() => CoverCheck.Change(d)); } catch (Exception x) { Ui.Log("repair: cover: " + x.Message); }
                    busy = false; ask.IsEnabled = true; ask.Opacity = 1; if (ok) ListsChanged?.Invoke();
                    Doubts(i, ok ? null : Tr("ما نزل الغلاف. تأكد إن الإنترنت شغّال وجرّب مرة ثانية.", "The cover did not come. Check that the internet works and try again."));
                });
                var no = SettingsView.KChip(0xf00c, Tr("خله", "Keep it"), () => { if (busy) return; try { CoverCheck.Keep(d); } catch (Exception x) { Ui.Log("repair: cover: " + x.Message); } Doubts(i); });
                ((TextBlock)yes.Child!).HorizontalAlignment = HorizontalAlignment.Center; if (no.Child is StackPanel ns) ns.HorizontalAlignment = HorizontalAlignment.Center; acts.Children.Add(yes); acts.Children.Add(no); first.Add(yes);
                var pics = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 }; DockPanel.SetDock(pics, Dock.Right); dp.Children.Add(pics);
                pics.Children.Add(Cover(d.Now, Tr("اللي عندك", "What you have"))); pics.Children.Add(Cover(CoverFind.Look(d.New.Cover), Tr("اللي لقيناه", "What we found")));
                var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
                tx.Children.Add(new TextBlock { Text = d.Name, FontSize = 20, FontWeight = FontWeight.Medium, Foreground = SettingsView.ShText, TextWrapping = TextWrapping.Wrap }); tx.Children.Add(SettingsView.KSmall(SysName(d.Sys)));
            }
            if (at >= 0) Avalonia.Threading.DispatcherTimer.RunOnce(() => { if (first.Count > 0) { var b = first[Math.Min(at, first.Count - 1)]; b.Focus(); b.BringIntoView(new Rect(0, -60, 10, 260)); } else btns.Children.OfType<Border>().FirstOrDefault()?.Focus(); }, TimeSpan.FromMilliseconds(120));
        }
        Border Mark(bool ok)
        {
            var b = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center, Background = ok ? SettingsView.P("#262CC4B3", "#1F11998A") : SettingsView.ShAccSoft };
            var ic = ok ? SettingsView.FaIcon(0xf00c, 14, SettingsView.ShTeal) : (Control)new TextBlock { Text = "!", FontSize = 17, FontWeight = FontWeight.SemiBold, Foreground = SettingsView.ShAccW };
            ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center; b.Child = ic; return b;
        }
        async Task Show(string? after = null)
        {
            // (looked at in the background: Windows runs repair.ps1, Linux asks Flatpak; the page stays free meanwhile)
            busy = true; headline.Text = Tr("جاري الفحص …", "Checking …"); msg.Text = Tr("ثواني ويطلع وش لقينا.", "A few seconds, then what we found shows here."); msg.Foreground = SettingsView.ShText2;
            List<Check> checks; try { checks = await Task.Run(() => media ? Checks(catalog, true) : Checks(catalog)); } finally { busy = false; }
            box.Children.Clear(); bool first = true;
            // the covers and the videos: a page of their own, one row here that leads there
            if (!media && checks.FirstOrDefault(c => c.id == "media") is { } mc)
            {
                int at = checks.IndexOf(mc); checks.RemoveAll(c => c.id is "media" or "videos");
                checks.Insert(at, new("tomedia", true, "الأغلفة والفيديوهات", "Covers and videos", mc.dAr.Split(" «")[0] + " دوّر على الناقص والغلط، وجيب فيديوهات ألعابك من برنامج ثاني.", mc.dEn.Split(" «")[0] + " Look for missing and wrong ones, and bring your games' videos from another program.", null));
            }
            foreach (var c in checks)
            {
                if (!first) box.Children.Add(new Border { Height = 1, Background = SettingsView.ShLine }); first = false;
                var dp = new DockPanel { Margin = new Thickness(0, 14) }; box.Children.Add(dp);
                var mk = Mark(c.ok); DockPanel.SetDock(mk, Dock.Left); dp.Children.Add(mk);
                if ((!c.ok || c.id == "media") && c.fix != null) { var one = c.fix; var f = Pill(c.id == "media" ? Tr("دوّر وحمّل", "Look and download") : Tr("صلّح", "Fix"), () => Fix1(new() { one })); f.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(f, Dock.Right); dp.Children.Add(f); }
                if (c.id == "tomedia") { var go = SettingsView.KChip(0xf302, Tr("افتحها", "Open"), () => ToMedia?.Invoke()); go.Margin = new Thickness(20, 0, 0, 0); go.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(go, Dock.Right); dp.Children.Add(go); }
                if (c.id == "videos")
                {
                    var two = new StackPanel { Spacing = 10, Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(two, Dock.Right); dp.Children.Add(two); vrow = two;
                    if (c.fix != null) two.Children.Add(Pill(Tr("جيب الفيديوهات", "Bring them"), () => Bring(null)));
                    two.Children.Add(SettingsView.KChip(0xf07c, Tr("اختار مجلد", "Choose a folder"), PickVideos));
                    foreach (var b in two.Children.OfType<Border>()) if (b.Child is TextBlock t1) t1.HorizontalAlignment = HorizontalAlignment.Center; else if (b.Child is StackPanel s1) s1.HorizontalAlignment = HorizontalAlignment.Center;
                }
                var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
                tx.Children.Add(new TextBlock { Text = En ? c.en : c.ar, FontSize = 20, FontWeight = FontWeight.Medium, Foreground = SettingsView.ShText, TextWrapping = TextWrapping.Wrap });
                tx.Children.Add(SettingsView.KSmall(En ? c.dEn : c.dAr));
            }
            if (toVideos) { toVideos = false; ToRow(); }
            todo = checks.Where(c => !c.ok && c.fix != null && c.id is not ("media" or "videos")).Select(c => c.fix!).ToList();   // («دوّر وحمّل» is not a fault: never in "Fix all")
            left = checks.Count(c => !c.ok);
            headline.Text = Tr("آخر فحص: الحين", "Last check: just now");
            msg.Text = after ?? (left == 0 ? Tr("كل شي تمام.", "Everything is fine.") : left == 1 ? Tr("لقينا شي واحد يحتاج تصليح.", "We found one thing that needs fixing.") : left == 2 ? Tr("لقينا شيين يحتاجون تصليح.", "We found two things that need fixing.") : Tr($"لقينا {left} أشياء تحتاج تصليح.", $"We found {left} things that need fixing.")) + (after == null && todo.Count > 0 ? Tr(" بعض الإصلاحات تنزّل من الإنترنت.", " Some fixes download from the internet.") : "");
            msg.Foreground = SettingsView.ShText2;
            btns.Children.Clear();
            if (todo.Count > 1) btns.Children.Add(Pill(Tr($"صلّح الكل ({todo.Count})", $"Fix all ({todo.Count})"), () => Fix1(todo.ToList())));
            btns.Children.Add(SettingsView.KChip(0xf2f1, Tr("افحص مرة ثانية", "Check again"), () => { if (!busy) _ = Show(); }));
        }
        // a folder of theirs (another drive, an old disk): the program's, its games', or the videos' own
        async void PickVideos()
        {
            if (busy) return;
            try
            {
                var dir = Environment.GetEnvironmentVariable("OASIS_TEST_FOLDER");   // (a test: no picker on the screen)
                if (dir == null)
                {
                    if (SettingsView.Walking || TopLevel.GetTopLevel(p) is not Window w) return;
                    if (await FilePick.Folder(w, Tr("اختار مجلد البرنامج الثاني أو مجلد الفيديوهات", "Choose the other program's folder, or the videos' folder"), null, PadNav.ByPad()) is not { } d) return; dir = d;
                }
                Bring(dir);
            }
            catch (Exception x) { Ui.Log("repair: videos: " + x.Message); }
        }
        async void Bring(string? dir)
        {
            if (busy) return; busy = true; btns.IsEnabled = box.IsEnabled = false; btns.Opacity = box.Opacity = 0.5;
            Top();
            headline.Text = Tr("جاري جلب الفيديوهات …", "Bringing the videos …"); msg.Text = Tr("ندوّر على فيديوهات لألعابك …", "Looking for videos of your games …"); msg.Foreground = SettingsView.ShText2;
            int n = 0; bool done = false, fail = false; long at = 0;
            try
            {
                (n, done) = await Task.Run(() => VideoImport.Run(dir == null ? VideoImport.Here() : VideoImport.Picked(dir), Ui.Log, step: (i, of) =>
                {
                    if (i < of && Environment.TickCount64 - at < 200) return; at = Environment.TickCount64;
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (busy) msg.Text = Tr($"فيديو {i} من {of} …", $"Video {i} of {of} …"); });
                }));
            }
            catch (Exception x) { fail = true; Ui.Log("repair: videos: " + x.Message); }
            Library.Videos.Forget(); if (n > 0) ListsChanged?.Invoke();
            busy = false; btns.IsEnabled = box.IsEnabled = true; btns.Opacity = box.Opacity = 1;
            var say = n > 0 ? Tr($"خلص: أضفنا {Clips(n)} لألعابك، وملفاتك القديمة بقت مكانها.", $"Done: added {Clips(n)} for your games. Your old files stay where they were.")
                : fail ? Tr("ما ضبط. جرّب مرة ثانية.", "That did not work. Try again.")
                : !done ? "" : dir == null ? Tr("ما لقينا فيديوهات جديدة لألعابك.", "Found no new videos for your games.")
                : Tr("ما لقينا في هالمجلد فيديوهات لألعابك الناقصة. اختار مجلد البرنامج نفسه، مثل Emulation أو ES-DE أو RetroBat أو LaunchBox.\u200F", "Found no videos in that folder for the games that have none. Choose the program's own folder, such as Emulation, ES-DE, RetroBat or LaunchBox.");
            if (!done && !fail) say = (say + Tr(" المساحة ما كفّت للباقي. فضّي مساحة وجرّب مرة ثانية.", " There was no room for the rest. Free some space and try again.")).Trim();
            if (n > 0 && !Library.Videos.On) say += Tr(" الفيديوهات مطفية على هالجهاز، تشغّلها من تحت في هالصفحة.", " Videos are off on this device: the switch is below on this page.");
            await Show(say); msg.Foreground = n > 0 && done ? SettingsView.ShTeal : SettingsView.ShAccW;
        }
        async void Fix1(List<string> what)
        {
            if (busy) return; busy = true; btns.IsEnabled = box.IsEnabled = false; btns.Opacity = box.Opacity = 0.5;
            Top(); bool media = what.Contains("media"); var before = media ? await Task.Run(Pictures) : default;
            headline.Text = media ? Tr("جاري البحث والتنزيل …", "Looking and downloading …") : Tr("جاري الإصلاح …", "Fixing …");
            if (media) msg.Text = Tr("ياخذ من دقيقة لكم دقيقة حسب عدد الألعاب والإنترنت. تقدر تكمل وهو يشتغل.", "It takes a minute to a few minutes, by the number of games and the internet. You can go on meanwhile.");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Media.Busy = false;
            await Task.Run(() => Fix(what, (en, ar) => { if (en.StartsWith("GitHub busy")) { Media.Busy = true; return; } Avalonia.Threading.Dispatcher.UIThread.Post(() => msg.Text = (En ? en : ar) + " …" + (media && clock.Elapsed.TotalSeconds >= 60 ? Tr($"  (مرّت {(int)clock.Elapsed.TotalMinutes} دقيقة)", $"  ({(int)clock.Elapsed.TotalMinutes} min so far)") : "")); }));
            busy = false; btns.IsEnabled = box.IsEnabled = true; btns.Opacity = box.Opacity = 1;
            await Show();
            if (media)
            {
                Doubts();
                // what came: new games, covers; what is still without one (not found on the internet: the game's name shows instead)
                var (n, none) = await Task.Run(Pictures); int added = Math.Max(0, n - before.games), got = Math.Max(0, before.noCover + added - none);
                msg.Text = Tr($"خلص: {(added == 0 ? "ما فيه ألعاب جديدة" : $"انضافت {Lang.Games(added)}")}، {(got == 0 ? "وما نزل غلاف جديد" : $"ونزل غلاف {Lang.Games(got)}")}.", $"Done: {(added == 0 ? "no new games" : $"{Lang.Games(added)} added")}, {(got == 0 ? "no new covers" : $"covers for {Lang.Games(got)}")}.")
                    + (none > 0 ? Tr($" {Lang.Games(none)} ما لقينا لها غلاف على الإنترنت، ويطلع اسمها بداله.", $" {Lang.Games(none)} have no cover on the internet: their names show instead.") : "")
                    + (covers is { Changed: > 0 } cc ? Tr($" وصلّحنا غلاف {Lang.Games(cc.Changed)}، القديم محفوظ في مجلد Backup.", $" Put right the cover of {Lang.Games(cc.Changed)}; the old ones are in the Backup folder.") : "")
                    + (covers is { Gone: > 0 } cg ? Tr($" وشلنا غلاف {Lang.Games(cg.Gone)} لأنه للعبة ثانية.", $" Took away the cover of {Lang.Games(cg.Gone)}: it was another game's.") : "")
                    + (shots > 0 ? Tr($" ونزلت صور من داخل اللعبة: {Lang.Games(shots)}.", $" Pictures from inside the game came for {Lang.Games(shots)}.") : "")
                    + (clips > 0 ? Tr($" وصلّحنا فيديو {Lang.Games(clips)} كان للعبة ثانية.", $" Put right the video of {Lang.Games(clips)}: it was another game's.") : "")
                    + (CoverCheck.Doubts.Count > 0 ? Tr($" وفيه {Lang.Num(CoverCheck.Doubts.Count, "غلاف واحد نشك فيه", "غلافين نشك فيهم", "أغلفة نشك فيها", "غلاف نشك فيه", "", "")}: شوفها تحت واختر.", $" {Lang.Num(CoverCheck.Doubts.Count, "", "", "", "", "cover", "covers")} we are not sure of: look below and choose.")
                        : Tr(" غلاف غلط؟ افتح صفحة اللعبة واختر «الغلاف غلط؟».", " A wrong cover? Open the game's page and choose «Wrong cover?»."));
                // (a library's list could not be read: GitHub's limit, or the internet. Said, not "done" alone)
                if (Media.Busy) msg.Text += Tr(" بعض قوائم الأغلفة ما قدرنا نقراها الحين (الإنترنت أو ضغط على الموقع)، فممكن يكون فيه أغلفة ما نزلت. جرّب «دوّر وحمّل» مرة ثانية بعد ساعة.", " Some cover lists couldn't be read now (the internet, or the site is busy), so some covers may be missing. Try «Look and download» again in an hour.");
                msg.Foreground = Media.Busy ? SettingsView.ShAccW : SettingsView.ShTeal; ListsChanged?.Invoke();
                return;
            }
            var still = what.Count(w => todo.Contains(w));
            msg.Text = still > 0 ? Tr("خلص، بس فيه شي ما انصلح (يمكن الإنترنت). جرّب مرة ثانية.", "Done, but something was not fixed (maybe the internet). Try again.") : left > 0 ? Tr("خلص الإصلاح. الباقي تكمّله أنت: شوف المكتوب تحت.", "Fixed. What is left is yours to add: see what it says below.") : Tr("خلص الإصلاح، وكل شي تمام.", "Fixed: everything is fine.");
            msg.Foreground = still > 0 ? SettingsView.ShAccW : SettingsView.ShTeal;
            if (what.Contains("program") && WinWaitsForRestart)   // (Windows: the files in use go in at the next start)
            { msg.Text += Tr(" اقفل Oasis Play وافتحه من جديد عشان تكمل ملفات البرنامج.", " Close Oasis Play and open it again to finish the program's files."); msg.Foreground = SettingsView.ShAccW; }
        }
        Action<string?> test = async what => { if (!shown) { shown = true; await Show(); } while (busy) await Task.Delay(200); if (what == "media") Fix1(new() { "media" }); else if (what == "videos") Bring(null); else if (what == "pick") PickVideos(); else if (todo.Count > 0) Fix1(todo.ToList()); };
        // (a test: the covers and the videos on their own page)
        if (media) testMedia = test; else testRepair = test;
        TestFix = what => { if (what is "media" or "videos" or "pick") { ToMedia?.Invoke(); testMedia?.Invoke(what); } else testRepair?.Invoke(what); };
        // checked the first time the page shows (not when Settings opens)
        p.PropertyChanged += (_, e) => { if (e.Property == Visual.IsVisibleProperty && p.IsVisible && !shown) { shown = true; _ = Show(); } };
        p.AttachedToVisualTree += (_, _) => { if (p.IsVisible && !shown) { shown = true; _ = Show(); } };
        return p;
    }
}
