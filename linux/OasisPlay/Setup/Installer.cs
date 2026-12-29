// The setup's work on Linux (the same 7 steps as installer/Install-Steps.ps1 on Windows); the window shows each step and the log.
//   1 (was ES-DE)   2 our files and this PC's choices   3 games folder   4 BIOS folders   5 emulators   6 this PC   7 game list
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OasisPlay.Setup;

public record PickedFiles(string Id, List<string> Sources, List<string> Dest, string? Post, bool SetsPcsx2Bios, List<string>? Names = null);   // Names: the name each one goes in under (Bios.NameOf)

public class Selection
{
    public string Root = "", Games = "", Profile = "", Saves = "None", SaveFolder = "", RaUser = "", RaToken = "";
    public List<string> Systems = new(), Emulators = new(), Cores = new(), Assets = new();
    public List<PickedFiles> Files = new();
    public JsonObject Settings = new();
    public bool Media, ShowFps, Steam, Modify;   // Modify: the Settings window on an installed PC (no ES-DE download, only new emulators)
    public Dictionary<string, string> Content = new();
    public Dictionary<string, string> GameFolders = new();   // the person's own folder for a system (the setup read their games folder): our folder name -> theirs
    public string FromKind = "", FromPath = "", FromName = "";   // the games of a program used before: keep / copy / move, or (Settings) revert-copy / revert-move (GamesFrom.cs)
    public List<(string path, string name)> FromMore = new();   // the other programs ticked (copy / move only): their games the same way, before the main one
    public List<string> BiosFrom = new();   // the BIOS folders of the programs ticked: all of their files (BiosImport.cs)
    public List<ImportSaves.Source> Import = new();   // saves from the emulators of before (ticked on the Saves page): copied in at step 6
}

public class Installer
{
    public const int Steps = 7;
    readonly Selection s;
    public event Action<int, string>? Step;
    public event Action<string>? Line;
    string log = "";

    public Installer(Selection sel) { s = sel; }
    (int n, string en, string ar) now = (0, "", "");   // the step on screen (a download adds its own line under it)
    void Do(int n, string en, string ar) { now = (n, en, ar); Step?.Invoke(n, Tr(ar, en)); Log("== " + en); }
    void Log(string m) { Line?.Invoke(m); try { File.AppendAllText(log, $"{DateTime.Now:HH:mm:ss}  {m}\n"); } catch { } Ui.Log("setup: " + m); }
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    /// null when done, else what went wrong (in Arabic, for the window)
    public string? Run()
    {
        try
        {
            Directory.CreateDirectory(s.Root);
            var tools = Path.Combine(s.Root, "Tools"); Directory.CreateDirectory(tools); log = Path.Combine(tools, "setup-log.txt");
            Lang.Save(s.Root, Lang.Code);   // the language picked in the window: every window, the in-game menu and the game browser follow it

            // downloads need OpenSSL (every desktop system has it; a bare one may not): say so instead of stopping hard
            if (Net.Missing() is { } need) return need;
            Log(Net.HasOpenSsl3 ? "downloads: .NET" : "downloads: curl / wget (no OpenSSL 3 here)");
            // 1. (was ES-DE: no longer used since 0.23, the games open in Oasis Play's own game browser, "oasis-play library";
            //    its folder ES-DE/ES-DE still holds the systems, the game lists and the pictures)

            // 2. this program and this PC's choices (the launcher and the settings window read them)
            Do(2, "Copying our settings and tools", "نسخ الإعدادات والأدوات");
            Existing.LinkRpcs3Hdd(Log);   // RPCS3's hard drive kept somewhere else (EmuDeck's storage folder): found where Oasis Play looks for it
            var me = Environment.ProcessPath!; var mine = Path.Combine(tools, "oasis-play");
            if (Paths.Real(me) != Paths.Real(mine))   // (the same file through a link, like /home -> /var/home on Bazzite, is not copied onto itself)
            {
                File.Copy(me, mine, true); Exec(mine);
                var sdl = Path.Combine(Path.GetDirectoryName(me)!, "libSDL3.so.0"); if (File.Exists(sdl)) File.Copy(sdl, Path.Combine(tools, "libSDL3.so.0"), true);   // our SDL goes with it
                var news = Path.Combine(Path.GetDirectoryName(me)!, "CHANGELOG.md"); if (File.Exists(news)) File.Copy(news, Path.Combine(tools, "whats-new.md"), true);   // Settings > "What's new" on a new install too (as Windows)
            }
            if (SelfUpdate.IsRelease) Write(Path.Combine(tools, "oasis-version.txt"), SelfUpdate.Version);   // the self-updater compares it with new releases
            Write(Path.Combine(tools, "emu-settings.json"), s.Settings.ToJsonString(Pretty));
            // (steam: Oasis Play put in Steam; a reset system gets it back from "Check and fix", Repair.cs. Settings keep it once it was chosen)
            // (Settings has no such choice: what was there stays; an install from before this key: in Steam now = true, else the key stays out)
            bool? steam = s.Steam;
            if (s.Modify && !s.Steam)
            {
                steam = null; try { steam = (bool?)JsonNode.Parse(File.ReadAllText(Path.Combine(tools, "installed.json")))?["steam"]; } catch { }
                try { if (SteamShortcut.Has(mine)) steam = true; } catch { }
            }
            var coresBefore = new HashSet<string>(); try { foreach (var c in JsonNode.Parse(File.ReadAllText(Path.Combine(tools, "installed.json")))!["cores"]!.AsArray()) coresBefore.Add((string)c!); } catch { }
            var inst = new JsonObject { ["systems"] = Arr(s.Systems), ["emulators"] = Arr(s.Emulators), ["cores"] = Arr(s.Cores) };
            if (steam != null) inst["steam"] = steam;
            Write(Path.Combine(tools, "installed.json"), inst.ToJsonString(Pretty));
            var ra = Path.Combine(tools, "retroachievements.json");
            var raOff = Path.Combine(tools, "retroachievements-off.txt");   // off: the settings guard signs every emulator out
            if (s.RaToken != "") { Write(ra, new JsonObject { ["user"] = s.RaUser, ["token"] = s.RaToken }.ToJsonString(Pretty)); File.Delete(raOff); } else { File.Delete(ra); Write(raOff, "off"); }
            var cfg = Paths.Config; Directory.CreateDirectory(cfg);
            Write(Path.Combine(cfg, "root.txt"), s.Root);   // where Oasis Play is on this PC (the launcher finds everything from here)
            if (s.Profile != "") Write(Path.Combine(cfg, "profile.txt"), s.Profile); else File.Delete(Path.Combine(cfg, "profile.txt"));
            if (s.ShowFps) File.Delete(Path.Combine(cfg, "fps-off.txt")); else Write(Path.Combine(cfg, "fps-off.txt"), "off");
            // where the saves go (Tools/save-sync.json): on this PC, or a backup copy in a server / network folder (the ones there come in now)
            // (Settings with the place saved before: left as it is; its saves already come and go around each game, and the window waited for a whole sync)
            var (svOld, svOldFolder) = SaveBackup.Config();
            bool savesSame = s.Modify && svOld == s.Saves && (s.Saves != "Folder" || svOldFolder == s.SaveFolder);
            if (savesSame) Log($"saves: the same place as before ({s.Saves}), left as it is");
            else {
            SaveBackup.SetConfig(s.Saves, s.Saves == "Folder" ? s.SaveFolder : "");
            // (a cloud: this PC's first sync with it may bring many saves down; the window says so while it runs, and its last page what it did)
            if (Cloud.IsCloud(s.Saves)) Do(2, $"Bringing your saves from {Cloud.Name(s.Saves)}", $"جاري جلب ملفات حفظك من {Cloud.Name(s.Saves)}");
            Cloud.Progress = t => Step?.Invoke(2, t);   // how much came down so far, in the window
            try { SaveBackup.Start(); Log("   saves: the ones in the backup folder / cloud brought in (" + s.Saves + ")"); } catch (Exception x) { Log("   saves: " + x.Message); }
            finally { Cloud.Progress = null; }
            }
            if (Cloud.FirstText() is { } ft) Notes.Insert(0, ft);
            Log("chosen: " + string.Join(", ", s.Systems));

            // 3. the games folder (a link when it is somewhere else) and a folder per system
            Do(3, "Linking the games folder", "ربط مجلد الألعاب");
            var gDir = Path.Combine(s.Root, "Games");
            var catalog = JsonNode.Parse(AssetText("catalog.json"))!["emulators"]!.AsArray();
            var games = s.Games;
            var gmap = s.GameFolders.Where(kv => Directory.Exists(kv.Value)).ToDictionary(kv => kv.Key, kv => kv.Value);
            // the games of a program used before (GamesFrom.cs): copied or moved into the games folder with our names, read where they
            // are ("keep"), or (Settings) put back as they were before a copy or a move
            if (s.FromKind is "copy" or "move" && s.FromPath != "" && Directory.Exists(s.FromPath) && games != "")
            {
                Directory.CreateDirectory(games);
                // the other programs ticked first, the main one last: its record (games-from) is the one Settings can put back (as Install-Steps.ps1)
                foreach (var (mp, mn) in s.FromMore.Where(m => m.path != "" && Directory.Exists(m.path)))
                {
                    Log($"Games: {(s.FromKind == "move" ? "moving" : "copying")} the games of {mn} from {mp}");
                    try { Log($"   {GamesFrom.Bring(s.FromKind, mp, mn, games, s.Root, catalog, Log)} games"); } catch (Exception x) { Log($"   {mn}: {x.Message}"); }
                }
                Log($"Games: {(s.FromKind == "move" ? "moving" : "copying")} the games of {s.FromName} from {s.FromPath}");
                Log($"   {GamesFrom.Bring(s.FromKind, s.FromPath, s.FromName, games, s.Root, catalog, Log)} games"); gmap.Clear();
            }
            else if (s.FromKind is "revert-copy" or "revert-move" && s.FromPath != "")
            {
                Log($"Games: back to {s.FromPath}"); GamesFrom.Revert(s.Root, Log); games = s.FromPath; gmap = GamesFrom.MapFor(s.FromPath, catalog);
            }
            else if (s.FromKind == "keep" && s.FromPath != "") GamesFrom.Write(s.Root, new GamesFrom.Record("keep", s.FromPath, s.FromName, new()));
            // an earlier run's Games: a link to the games folder, or a folder of links (only the links go, never what they point to)
            void ClearGamesLinks()
            {
                var fi = new FileInfo(gDir);
                if (fi.Exists && fi.LinkTarget != null) { fi.Delete(); return; }
                if (!Directory.Exists(gDir)) return;
                foreach (var c in Directory.GetFileSystemEntries(gDir)) { var ci = new FileInfo(c); if (ci.LinkTarget != null) ci.Delete(); }
                if (Directory.EnumerateFileSystemEntries(gDir).Any()) throw new Exception(Tr($"مجلد الألعاب اللي داخل مكان التثبيت فيه ألعاب من قبل، والمجلد اللي اخترته للألعاب فيه ألعاب بعد. ارجع واختار واحد منهم بس كمجلد الألعاب:\n{gDir}\n{games}", $"{gDir} already has files, and so does {games}. Go back and choose only one of them as the games folder."));
                Directory.Delete(gDir);
            }
            // a link the drive does not take (an SD card or USB drive in exFAT): said plainly
            void Link(string at, string to)
            {
                try { Directory.CreateSymbolicLink(at, to); }
                catch { throw new Exception(Tr($"ما قدرت أربط مجلد الألعاب على هالقرص (بطاقة الذاكرة والفلاش ما تقبل الربط). ارجع وخلّ مجلد الألعاب داخل مكان التثبيت:\n{gDir}", $"Couldn't link the games folder on this drive (an SD card or USB drive does not take links). Go back and keep the games folder inside the install folder:\n{gDir}")); }
            }
            // Games here already holds real games (an install folder filled before, e.g. an SD card copied from another PC) while the games
            // folder picked is empty (the one suggested, or made): the games here are used as they are, nothing is moved and nothing stops
            if (games != "" && Path.GetFullPath(games) != Path.GetFullPath(gDir) && Directory.Exists(gDir) && new DirectoryInfo(gDir).LinkTarget == null
                && Directory.EnumerateFileSystemEntries(gDir).Any(c => new FileInfo(c).LinkTarget == null)
                && !(Directory.Exists(games) && Directory.EnumerateFiles(games, "*", SearchOption.AllDirectories).Any()))
            {
                try { if (Directory.Exists(games) && !Directory.EnumerateFileSystemEntries(games).Any()) Directory.Delete(games); } catch { }   // (only an empty one)
                Log($"Games: {gDir} already has games: used as they are ({games} was empty)"); games = ""; gmap.Clear();
                try { File.Delete(Path.Combine(s.Root, "Tools", "games-folder.txt")); } catch { }
            }
            if (games != "" && Path.GetFullPath(games) != Path.GetFullPath(gDir) && gmap.Count > 0)
            {
                // their folders kept as they are: Games here holds a link per system, to their folder for it or a new one in their games folder
                Directory.CreateDirectory(games); ClearGamesLinks(); Directory.CreateDirectory(gDir);
                var names = catalog.SelectMany(e => e!["systems"]!.AsArray()).Where(x => s.Systems.Contains((string)x!["id"]!)).Select(x => (string)x!["folder"]!)
                    .Concat(new[] { "PS3 Updates & DLC", "Wii U Updates & DLC", "Switch Updates & DLC" }).Distinct();
                foreach (var n in names)
                {
                    var to = gmap.TryGetValue(n, out var theirs) ? theirs : Path.Combine(games, n); Directory.CreateDirectory(to);
                    Link(Path.Combine(gDir, n), to); if (theirs != null) Log($"   Games/{n} -> {to}");
                }
                Directory.CreateDirectory(Path.Combine(s.Root, "Tools")); File.WriteAllText(Path.Combine(s.Root, "Tools", "games-folder.txt"), games);   // (Settings shows it)
                Log($"Games: a link per system into {games}");
            }
            else if (games != "" && Path.GetFullPath(games) != Path.GetFullPath(gDir))
            {
                Directory.CreateDirectory(games); ClearGamesLinks();
                Link(gDir, games); Log($"Games -> {games}");
                try { File.Delete(Path.Combine(s.Root, "Tools", "games-folder.txt")); } catch { }
            }
            else Directory.CreateDirectory(gDir);
            foreach (var sys in catalog.SelectMany(e => e!["systems"]!.AsArray()))
                if (s.Systems.Contains((string)sys!["id"]!)) Directory.CreateDirectory(Path.Combine(gDir, (string)sys["folder"]!));
            foreach (var n in new[] { "PS3 Updates & DLC", "Wii U Updates & DLC", "Switch Updates & DLC" }) Directory.CreateDirectory(Path.Combine(gDir, n));

            // 4. BIOS folders with a note of the file names, and the files picked in the window where each emulator looks
            Do(4, "BIOS folders", "مجلدات ملفات النظام (BIOS)");
            foreach (var g in catalog.SelectMany(e => e!["files"]!.AsArray()).GroupBy(f => ((string)f!["dest"]![0]!).Replace('\\', '/')))   // (one folder can be for several systems: every name in its note)
                {
                    var dest = g.Key; if (!dest.StartsWith("BIOS/")) continue;
                    var d = Path.Combine(s.Root, dest); Directory.CreateDirectory(d);
                    var names = string.Join("\n", g.Select(f => ((string)f!["example"]!).Replace("\\n", "\n")));
                    Write(Path.Combine(d, "README.txt"), $"Put your own BIOS / firmware / key files for {dest[5..]} here. Names our setup uses:\n{names}\n\nحط هنا ملفات النظام (BIOS) أو نظام الجهاز أو المفاتيح حقتك لـ {dest[5..]}. الأسماء اللي فوق هي اللي يستخدمها برنامج التثبيت.\n");
                }
            foreach (var f in s.Files)
            {
                foreach (var d in f.Dest) { var dd = Path.Combine(s.Root, d); Directory.CreateDirectory(dd); for (int i = 0; i < f.Sources.Count; i++) if (File.Exists(f.Sources[i])) CopyInto(f.Sources[i], dd, f.Names?.ElementAtOrDefault(i)); }
                Log($"   {f.Id}: {f.Sources.Count} file(s) -> {string.Join(", ", f.Dest)}");
            }
            // all the other BIOS files of the programs ticked: for the systems not chosen, and for ones that may come later (BiosImport.cs)
            if (!s.Modify) { Do(4, "Copying the BIOS files you had", "نسخ ملفات النظام (BIOS) اللي عندك"); BiosImport.Setup(s.BiosFrom, m => Log("   " + m.Trim())); }

            // our shared files (ES-DE systems and settings): the release's payload, the same one Windows installs
            var payload = Payload();

            // 5. emulators from their official sources: AppImages in <root>/Emulators, Dolphin and RetroArch from Flathub, RetroArch cores from libretro
            Do(5, "Downloading the emulators (this takes a while)", "تنزيل المحاكيات (ياخذ وقت)");
            // the versions file keeps what is here already (Settings adds only new ones; the updater compares with it)
            var emuDir = Path.Combine(s.Root, "Emulators"); var verPath = Path.Combine(tools, "emulator-versions.json");
            JsonObject versions; try { versions = File.Exists(verPath) ? JsonNode.Parse(File.ReadAllText(verPath))!.AsObject() : new(); } catch { versions = new(); }
            foreach (var e in s.Emulators)
                try
                {
                    if (s.Modify && File.Exists(Path.Combine(emuDir, e + ".AppImage"))) { Log($"   {e}: already here"); continue; }   // Settings: only the new ones
                    versions[e] = GetEmulator(e, emuDir);
                }
                catch (Exception x) { Log($"   {e}: {x.InnerException?.Message ?? x.Message}"); }
            Write(Path.Combine(tools, "emulator-versions.json"), versions.ToJsonString(Pretty));
            var systemsXml = LinuxSystems(payload, mine);
            var cores = s.Cores.Concat(System.Text.RegularExpressions.Regex.Matches(systemsXml.ToString(), @"--core (\S+)").Select(m => m.Groups[1].Value)).Distinct().ToList();
            if (s.Emulators.Contains("RetroArch"))
            {
                Do(5, "Downloading the RetroArch cores", "تنزيل أنوية RetroArch");
                var cd = Path.Combine(Paths.RetroArchDir, "cores"); Directory.CreateDirectory(cd);
                foreach (var c in cores)
                    try
                    {
                        if (s.Modify && coresBefore.Contains(c) && File.Exists(Path.Combine(cd, c + "_libretro.so"))) continue;   // Settings: only the new ones (one another program left there can be old: an old arcade core does not know the newer games)
                        Unzip(EmuUpdate.CoreUrl(c), cd); Log($"   core {c}"); }
                    catch (Exception x) { Log($"   core {c}: {x.InnerException?.Message ?? x.Message}"); }
                // free system files some cores need (libretro's own), in the BIOS folder like Windows
                foreach (var a in s.Assets)
                    try { Unzip($"https://buildbot.libretro.com/assets/system/{a}", Path.Combine(s.Root, "BIOS", "RetroArch")); Log($"   system files: {a}"); }
                    catch (Exception x) { Log($"   {a}: {x.Message}"); }
            }

            // our settings in every emulator (the settings guard; Oasis Play runs it again each time it opens)
            Guard.Run(m => Log("   " + m));
            // firmware: PS3 (RPCS3 installs it in its own window) and Switch (the .nca files into Lichii)
            foreach (var f in s.Files.Where(f => f.Post == "rpcs3fw" && f.Sources.Count > 0)) InstallPs3Firmware(f.Sources[0]);
            foreach (var f in s.Files.Where(f => f.Post == "switchfw")) InstallSwitchFirmware(f.Sources);
            if (s.Emulators.Contains("Lichii")) Migrate.RyuFirmwareInto(Path.Combine(EmuDirs.LiData, "nand/system/Contents/registered"), Log);   // none given: the one the person had in Ryujinx
            // updates, DLC and PSN games from the folders picked in the window: Switch ones copied (Lichii reads them), PS3 / Wii U installed
            if (s.Content.TryGetValue("switch", out var swFrom) && Directory.Exists(swFrom))
            {
                Do(5, "Copying the Switch updates and DLC", "نسخ تحديثات وإضافات السويتش");
                var sw = Directory.EnumerateFiles(swFrom, "*", SearchOption.AllDirectories).Where(x => x.EndsWith(".nsp", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".nsz", StringComparison.OrdinalIgnoreCase)).ToList();
                foreach (var x in sw) CopyInto(x, Path.Combine(gDir, "Switch Updates & DLC"));
                Log($"   Switch updates / DLC: {sw.Count} file(s)");
            }
            if (s.Content.ContainsKey("ps3") || s.Content.ContainsKey("wiiu"))
            {
                Do(5, "Installing updates, DLC and PSN games", "تثبيت التحديثات والإضافات وألعاب PSN");
                var found = Content.List(new[] { "ps3", "wiiu" }, s.Content.GetValueOrDefault("ps3"), s.Content.GetValueOrDefault("wiiu"));
                Content.Install(found, (en, ar) => Log("   " + en));
            }

            // 6. this PC: icons in the app menu and on the desktop (Oasis Play, Oasis Play - Settings)
            Do(6, "Setting up this PC", "تجهيز الجهاز");
            // the rest of a program used before (Migrate.cs): favorites, Wii U updates and DLC, Switch mods, kept / copied / moved like its games
            if (s.FromKind is "keep" or "copy" or "move" && s.FromPath != "") try { Migrate.Run(s.FromPath, s.FromKind, m => Log(m)); } catch (Exception x) { Log("   moving over: " + x.Message); }
            foreach (var (mp, mn) in s.FromMore) try { Migrate.Run(mp, s.FromKind, m => Log(m)); } catch (Exception x) { Log($"   moving over ({mn}): " + x.Message); }   // (the other programs ticked)
            // saves from the emulators the person had before (ticked on the Saves page), for the first player; the old emulators keep theirs
            if (s.Import.Count > 0)
                try { var (done, kept, _, _) = ImportSaves.Import(s.Import); Log($"   saves from before: {done} copied, {kept} kept aside"); } catch (Exception x) { Log("   saves from before: " + x.Message); }
            var icons =Path.Combine(tools, "icons"); Directory.CreateDirectory(icons);
            foreach (var (file, name, arg, icon) in new[] { ("oasis-play.desktop", "Oasis Play", "play", "oasis-play.png"), ("oasis-play-settings.desktop", "Oasis Play - Settings", "settings", "oasis-play-admin.png") })
            {
                var text = $"[Desktop Entry]\nType=Application\nName={name}\nExec=\"{mine}\" {arg}\nIcon={Path.Combine(icons, icon)}\nTerminal=false\nCategories=Game;\n";
                var apps = Path.Combine(Paths.DataHome, "applications"); Write(Path.Combine(apps, file), text);
                var desk = DesktopDir();
                if (desk != null) { var d = Path.Combine(desk, file); Write(d, text); Exec(d); Hardware.Run("gio", $"set \"{d}\" metadata::trusted true"); }
            }
            ThemeFiles.Refresh(s.Root);
            AppIcons.Refresh(s.Root, force: true);   // (the pictures themselves, Steam's too: built into this program)
            Log("   menu and desktop icons");
            // Steam: Oasis Play in the library with its pictures (the setup's choice)
            if (s.Steam) Log("   " + SteamShortcut.Add(mine, Path.Combine(icons, "oasis-play.png"), Path.Combine(icons, "steam")));

            // 7. ES-DE: our systems (each game starts through this program), settings and theme, the games folder
            Do(7, "Preparing the game list", "تجهيز قائمة الألعاب");
            var esData = Path.Combine(s.Root, "ES-DE", "ES-DE");
            CopyDir(Path.Combine(payload, "ES-DE", "ES-DE"), esData);
            // the games screen's pictures (system pictures, the oasis, Ramadan's), where the game browser looks for them (Library/Theme.cs)
            // (in the Linux package they sit beside this program, not in its payload folder: one copy, the one an update takes too)
            var th = new[] { Path.Combine(payload, "Tools", "GameLauncher", "esde-theme"), Path.Combine(AppContext.BaseDirectory, "esde-theme") }.FirstOrDefault(Directory.Exists);
            if (th != null) CopyDir(th, Setup.SelfUpdate.ThemeDir);
            Directory.CreateDirectory(Path.Combine(esData, "custom_systems"));
            systemsXml.Save(Path.Combine(esData, "custom_systems", "es_systems.xml"));
            var st = Path.Combine(esData, "settings", "es_settings.xml");
            if (File.Exists(st)) File.WriteAllText(st, System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(st), @"(<string name=""ROMDirectory"" value="")[^""]*", m => m.Groups[1].Value + System.Security.SecurityElement.Escape(gDir)));
            Log($"   ES-DE: {systemsXml.Root!.Elements("system").Count()} systems, games in {gDir}");
            try { GameList.EsLanguage(); } catch (Exception x) { Log("   language: " + x.Message); }
            // the lists (clean names, extra discs and copies hidden), then the game info and pictures, then the lists again with the info in
            GameList.Build(m => Log("   " + m), force: true);
            if (s.Media)
            {
                // (libretro's pictures first, LaunchBox only for what it has not: the order of Windows and of "Check and fix"; the other way the
                //  games had other covers, and screenshots in a size Settings > Picture cannot show its 2D looks with)
                Log("   covers and pictures (libretro-thumbnails)"); try { Media.Covers(m => Log("   " + m)); } catch (Exception x) { Log("   covers: " + x.Message); }
                try { GameList.Info(m => Log("   " + m)); GameList.Build(m => Log("   " + m), force: true); } catch (Exception x) { Log("   game info: " + x.Message); }
            }
            Media.Copies(m => Log("   " + m));                                   // translated / modded copies: one game in the list
            try { GameList.Labels(m => Log("   " + m)); } catch (Exception x) { Log("   labels: " + x.Message); }   // and its cover says so
            // cheats and patches from each emulator's source, then every game's cheat list (needs the game lists above)
            // (Settings: not waited for: the games' start brings a new game its list and the newest lists once a week by itself (App: cheats --auto);
            //  here it took minutes on every save, 0.24.1)
            if (s.Modify) { Log("   cheats: updated by themselves when the games open"); return null; }
            Do(7, "Downloading cheats and patches", "تنزيل أكواد الغش والباتشات");
            try { CheatUpdate.Run(online: true, auto: false, (en, ar) => Log("   " + en)); } catch (Exception x) { Log("   cheats: " + x.Message); }
            return null;
        }
        catch (Exception e) { Log("FAILED: " + e); return e.InnerException?.Message ?? e.Message; }
    }

    // ---- the release's shared files: the payload folder in the Linux package, next to this program (ES-DE's systems and
    // settings: only what Linux uses), else (a build by hand, run from elsewhere) the newest Oasis Play zip from GitHub
    string Payload()
    {
        var here = AppContext.BaseDirectory;
        foreach (var p in new[] { Environment.GetEnvironmentVariable("OASIS_PAYLOAD") ?? "", Path.Combine(here, "payload"), Path.Combine(here, "..", "payload") })
            if (p != "" && Directory.Exists(Path.Combine(p, "ES-DE"))) { Log("payload: " + Path.GetFullPath(p)); return p; }
        var rel = JsonNode.Parse(Net.GetString("https://api.github.com/repos/SogiKingu/oasis-play/releases/latest"))!;
        var zips = rel["assets"]!.AsArray().Where(a => ((string)a!["name"]!).StartsWith("OasisPlay-") && ((string)a["name"]!).EndsWith(".zip")).ToList();
        var zip = zips.FirstOrDefault(a => ((string)a!["name"]!).StartsWith("OasisPlay-Windows-")) ?? zips.First()!;   // (the full package by name: 0.28.0 and 0.29.0 also carry OasisPlay-Update-<ver>.zip, without Setup.exe)
        var tmp = Path.Combine(Path.GetTempPath(), "oasis-play-release"); if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        Unzip((string)zip["browser_download_url"]!, tmp);
        var found = Directory.GetDirectories(tmp, "payload", SearchOption.AllDirectories).First();
        Log($"payload: Oasis Play {rel["tag_name"]}"); return found;
    }

    // ---- one emulator: its newest Linux build from its own official source; returns the version
    string GetEmulator(string e, string dir)
    {
        if (EmuUpdate.Has(e))   // the same build the updater picks (PCSX2 and Cemu: their newest, like Windows), so it does not download it again
        {
            var (id, url) = EmuUpdate.Newest(e); var to = Path.Combine(dir, e + ".AppImage"); Download(url, to, show: e); Exec(to); return id;
        }
        switch (e)
        {
            case "Dolphin": return Flatpak("org.DolphinEmu.dolphin-emu");
            case "RetroArch": return Flatpak("org.libretro.RetroArch");
            default: Log($"   {e}: not on Linux"); return "";
        }
    }
    public readonly List<string> Notes = new();   // what the person still has to do (shown at the end of the install)
    string Flatpak(string id)
    {
        if (!Paths.HasFlatpak)
        {
            var cmd = File.Exists("/usr/bin/pacman") ? "sudo pacman -S flatpak" : File.Exists("/usr/bin/apt") ? "sudo apt install flatpak" : File.Exists("/usr/bin/dnf") ? "sudo dnf install flatpak" : "flatpak";
            var n = Tr($"Dolphin وRetroArch ينزلون من Flathub، وهالجهاز ما فيه Flatpak. ثبّته بالأمر: {cmd}، وبعدها افتح Oasis Play - Settings واضغط حفظ.", $"Dolphin and RetroArch come from Flathub, and this PC has no Flatpak. Install it with: {cmd}, then open Oasis Play - Settings and press Save.");
            if (!Notes.Contains(n)) Notes.Add(n);
            throw new Exception("no flatpak on this system");
        }
        if (Code("flatpak", $"info {id}", 20000) == 0) { Log($"   {id}: already here"); return "flatpak"; }
        Code("flatpak", "remote-add --user --if-not-exists flathub https://dl.flathub.org/repo/flathub.flatpakrepo", 60000);
        var c = Code("flatpak", $"install --user -y --noninteractive flathub {id}", 30 * 60000);
        Log($"   {id}: " + (c == 0 ? "installed" : $"flatpak said {c}"));
        return c == 0 ? "flatpak" : throw new Exception($"flatpak {id} ({c})");
    }
    static int Code(string exe, string args, int ms)
    {
        try { using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })!; p.StandardOutput.ReadToEndAsync(); p.StandardError.ReadToEndAsync(); if (!p.WaitForExit(ms)) { p.Kill(true); return -1; } return p.ExitCode; }
        catch { return -2; }
    }

    // ---- ES-DE's systems for Linux, from the Windows ones (same systems, folders and file types): each game starts through "oasis-play launch"
    static readonly string[] LinuxEmus = { "retroarch", "duckstation", "pcsx2", "dolphin", "rpcs3", "cemu", "lichii", "xemu", "xenia", "vita3k" };
    static System.Xml.Linq.XDocument LinuxSystems(string payload, string app)
    {
        var x = System.Xml.Linq.XDocument.Load(Path.Combine(payload, "ES-DE", "ES-DE", "custom_systems", "es_systems.xml"));
        foreach (var sys in x.Root!.Elements("system").ToList())
        {
            var p = sys.Element("path"); if (p != null) p.Value = p.Value.Replace('\\', '/');
            foreach (var c in sys.Elements("command").ToList())
            {
                var m = System.Text.RegularExpressions.Regex.Match(c.Value, @"-Emu (\S+)(?: -Core (\S+))?");
                if (!m.Success || !LinuxEmus.Contains(m.Groups[1].Value)) { c.Remove(); continue; }
                c.Value = $"\"{app}\" launch --emu {m.Groups[1].Value}" + (m.Groups[2].Success ? $" --core {m.Groups[2].Value}" : "") + " --rom %ROM%";
            }
            if (!sys.Elements("command").Any()) sys.Remove();
        }
        return x;
    }

    // PS3: RPCS3 installs the firmware in its own window: it asks "Install firmware?" (and "overwrite?" when one is there) and stays open after.
    // Answer Yes (its window to the front, Alt+Y on our virtual keyboard, like the Windows setup presses Yes), wait until the version file is written, close it.
    void InstallPs3Firmware(string pup)
    {
        var rp = Paths.Emu("RPCS3.AppImage"); if (!File.Exists(rp)) return;
        Do(5, "Installing the PS3 system: the RPCS3 window (the PS3 emulator) opens and installs it. This is normal. If it asks, press Yes, and do not close it: it closes by itself in about a minute", "تركيب نظام بلايستيشن 3: بتطلع نافذة RPCS3 (محاكي بلايستيشن 3) وتركّبه. هذا طبيعي. لو سألك اضغط Yes، ولا تقفلها، بتنقفل لحالها بعد دقيقة تقريباً");
        Ps3Firmware(pup, Log);
    }
    /// the PS3 system from a PS3UPDAT.PUP, through RPCS3's own window (also Settings > "Check and fix" on a reset system: Repair.cs)
    internal static void Ps3Firmware(string pup, Action<string> Log)
    {
        var rp = Paths.Emu("RPCS3.AppImage"); if (!File.Exists(rp)) return;
        var ver = Path.Combine(Paths.Home, ".config/rpcs3/dev_flash/vsh/etc/version.txt"); var t0 = DateTime.Now;
        var log = Path.Combine(Paths.Home, ".cache/rpcs3/RPCS3.log");
        static string ReadShared(string f) { try { using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); return new StreamReader(s).ReadToEnd(); } catch { return ""; } }
        Keyboard.Open();
        var fwp = new ProcessStartInfo(rp) { UseShellExecute = false, ArgumentList = { "--installfw", pup } }; Paths.AppImageEnv(fwp);
        using var p = Process.Start(fwp)!;
        int quiet = 0;
        for (int i = 0; i < 600 && !p.HasExited; i++)
        {
            Thread.Sleep(2000);
            // done: RPCS3's log says so (the firmware's files keep their own dates on Linux, so the version file's date does not tell)
            bool written = File.Exists(log) && File.GetLastWriteTime(log) > t0 && ReadShared(log).Contains("Successfully installed PS3 firmware");
            if (!written && i < 15) { Desktop.Focus(Tree(p.Id)); Thread.Sleep(300); Keyboard.Tap("alt+y"); }   // the questions come before the install starts
            if (written) quiet += 2; else quiet = 0;
            if (quiet >= 10) break;
        }
        try { if (!p.HasExited) { p.Kill(true); p.WaitForExit(10000); } } catch { }
        Log("   PS3 firmware: " + (File.Exists(ver) ? File.ReadLines(ver).First() : "not installed"));
    }
    /// a program and everything it started (an AppImage runs the real program as its child)
    internal static List<int> Tree(int root)
    {
        var all = new List<int> { root }; bool more = true;
        while (more)
        {
            more = false;
            foreach (var d in Directory.GetDirectories("/proc"))
            {
                if (!int.TryParse(Path.GetFileName(d), out int pid) || all.Contains(pid)) continue;
                try { var st = File.ReadAllText(Path.Combine(d, "stat")); if (all.Contains(int.Parse(st[(st.LastIndexOf(')') + 2)..].Split(' ')[1]))) { all.Add(pid); more = true; } } catch { }
            }
        }
        return all;
    }
    // Switch: the firmware's .nca files where Lichii reads them
    void InstallSwitchFirmware(List<string> sources) => SwitchFirmware(sources, Log);
    /// the Switch firmware into Lichii (.nca files, or a .zip of them); also the settings guard's, when Lichii has none (a reset system:
    /// the copy in <root>/BIOS/Switch/Firmware put back)
    internal static void SwitchFirmware(IEnumerable<string> sources, Action<string> Log)
    {
        var reg = Path.Combine(Paths.Home, ".local/share/lichii/nand/system/Contents/registered"); Directory.CreateDirectory(reg);
        foreach (var src in sources)
        {
            if (src.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                using (var z = System.IO.Compression.ZipFile.OpenRead(src)) foreach (var e in z.Entries.Where(e => e.Name.EndsWith(".nca", StringComparison.OrdinalIgnoreCase))) System.IO.Compression.ZipFileExtensions.ExtractToFile(e, Path.Combine(reg, e.Name), true);
            else if (src.EndsWith(".nca", StringComparison.OrdinalIgnoreCase)) CopyInto(src, reg);
        }
        Log($"   Switch firmware: {Directory.GetFiles(reg, "*.nca").Length} files");
    }
    // a picked file into a folder, unless it is already there (a BIOS folder picked inside this install folder: copying a file onto
    // itself throws, and the setup stopped)
    static void CopyInto(string src, string dir, string? name = null)
    {
        var to = Path.Combine(dir, name ?? Path.GetFileName(src));
        if (Path.GetFullPath(src).TrimEnd('/') == Path.GetFullPath(to).TrimEnd('/')) return;
        File.Copy(src, to, true);
    }

    static string? DesktopDir()
    {
        var d = Hardware.Run("xdg-user-dir", "DESKTOP").Trim();
        if (d == "" || d == Paths.Home) d = Path.Combine(Paths.Home, "Desktop");
        return Directory.Exists(d) ? d : null;
    }
    static void CopyDir(string from, string to)
    {
        if (!Directory.Exists(from)) return;
        foreach (var f in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        { var t = Path.Combine(to, Path.GetRelativePath(from, f)); Directory.CreateDirectory(Path.GetDirectoryName(t)!); File.Copy(f, t, true); }
    }
    void Unzip(string url, string to)
    {
        var z = Path.Combine(Path.GetTempPath(), "oasis-" + Guid.NewGuid().ToString("N") + ".zip");
        try { Download(url, z, quiet: true); Directory.CreateDirectory(to); System.IO.Compression.ZipFile.ExtractToDirectory(z, to, true); }
        finally { File.Delete(z); }
    }

    static JsonArray Arr(IEnumerable<string> l) => new(l.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
    static void Write(string f, string t) { Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, t); }
    public static string AssetText(string n) { using var r = new StreamReader(Avalonia.Platform.AssetLoader.Open(new Uri($"avares://oasis-play/Setup/{n}"))); return r.ReadToEnd(); }
    static void Exec(string f) { try { File.SetUnixFileMode(f, File.GetUnixFileMode(f) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute); } catch { } }
    // show: its name in a line under the step while it comes down ("ES-DE: 45 of 167 MB downloaded (27%)"); size (from the release): a
    // part left by a stopped setup goes on from there
    void Download(string url, string to, bool quiet = false, string? show = null, long size = 0)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!); var tmp = to + ".part";
        var step = now;
        Action<long, long, int>? progress = show == null ? null : (done, total, again) =>
        {
            var t = total > 0 ? total : size; var p = t > 0 ? (int)(100 * done / t) : 0;
            var line = again > 0 ? Tr($"{show}: الإنترنت وقف، جاري المحاولة مرة ثانية ({again}/8)… نزل {Net.Size(done, true)}", $"{show}: the internet stopped, trying again ({again}/8)… {Net.Size(done, false)} so far")
                     : t > 0 ? Tr($"{show}: نزل {Net.Size(done, true)} من {Net.Size(t, true)} ({p}%)", $"{show}: {Net.Size(done, false)} of {Net.Size(t, false)} downloaded ({p}%)")
                     : Tr($"{show}: نزل {Net.Size(done, true)}", $"{show}: {Net.Size(done, false)} downloaded");
            Step?.Invoke(step.n, Tr(step.ar, step.en) + "\n" + line);
        };
        Net.Download(url, tmp, progress, size, Log);
        if (show != null) Step?.Invoke(step.n, Tr(step.ar, step.en));   // (its line goes)
        File.Move(tmp, to, true); if (!quiet) Log($"   {Path.GetFileName(to)}: {new FileInfo(to).Length / 1048576} MB");
    }
}
