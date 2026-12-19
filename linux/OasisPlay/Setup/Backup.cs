// Settings > "Backup" (Windows and Linux; Windows' uninstall.ps1 makes its own with Tools/GameLauncher/backup.ps1): everything that is the person's in one zip, and back.
//   Every player's saves and save states (SaveBackup.Map: the same names as Windows, so a backup moves between Windows and Linux), the players
//   with their codes and play time, favorites and last played, the choices in Settings and each game's own settings.
//   Not the games, BIOS, firmware or online sign-ins. Restore keeps this PC's own in <root>/Backups/before-restore-<time>.zip first.
//   Inside: oasis-backup.json, saves/<name>/..., settings/<name>/..., tools/<file>, files/<name>, rpcs3-users/<id>/<file>, lists.json
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public static class Backup
{
    static string R => Paths.Root;
    static readonly string[] ListKeys = { "favorite", "lastplayed", "playcount", "completed" };
    /// each game's own settings in each emulator (names as on Windows)
    static List<(string dir, string name)> SettingsMap() => new()
    {
        (Path.Combine(EmuDirs.Ds, "gamesettings"), "DuckStation-gamesettings"), (Path.Combine(EmuDirs.Ps2, "gamesettings"), "PCSX2-gamesettings"),
        (Path.Combine(EmuDirs.DolData, "GameSettings"), "Dolphin-GameSettings"), (Path.Combine(EmuDirs.RpCfg, "custom_configs"), "RPCS3-custom_configs"),
        (Path.Combine(EmuDirs.CemuData, "gameProfiles"), "Cemu-gameProfiles"), (Path.Combine(EmuDirs.LiCfg, "custom"), "Lichii-custom"),
        (Path.Combine(EmuDirs.Ra, "config"), "RetroArch-config"),
    };
    /// Oasis Play's own files: players, play time, each player's lists, the choices in Settings, each game's emulator and settings
    static Dictionary<string, string> ToolFiles() => new[] { "players.json", "playtime.json", "player-lists.json", "emu-settings.json", "game-emulators.json", "game-settings.json", "game-ids-played.json", "language.txt", "handheld.json", "metadata.json" }
        .ToDictionary(n => n, n => Path.Combine(R, "Tools", n));
    static Dictionary<string, string> OtherFiles() => new() { ["Lichii-profiles.dat"] = Path.Combine(EmuDirs.LiData, "nand/system/save/8000000000000010/su/avators/profiles.dat") };   // the Switch users
    static string RpHome => Path.Combine(EmuDirs.Rp, "dev_hdd0/home");

    static JsonObject Lists()
    {
        var o = new JsonObject(); var dir = Path.Combine(R, "ES-DE", "ES-DE", "gamelists"); if (!Directory.Exists(dir)) return o;
        foreach (var gl in Directory.GetFiles(dir, "gamelist.xml", SearchOption.AllDirectories))
        {
            XDocument x; try { x = XDocument.Load(gl); } catch { continue; }
            var s = new JsonObject();
            foreach (var g in x.Root!.Elements("game"))
            {
                var v = new JsonObject(); foreach (var k in ListKeys) if (g.Element(k) is { } e && e.Value != "") v[k] = e.Value;
                if (v.Count > 0) s[(string?)g.Element("path") ?? ""] = v;
            }
            if (s.Count > 0) o[Path.GetFileName(Path.GetDirectoryName(gl)!)] = s;
        }
        return o;
    }

    public record Result(string file, int files, int skipped, long size);
    /// the backup in this file
    public static Result Make(string file, Action<string>? say = null)
    {
        var entries = new Dictionary<string, FileInfo>();
        void Add(string dir, string prefix, bool skipOnline)
        {
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 }))
            {
                var rel = Path.GetRelativePath(dir, f).Replace('\\', '/');
                if (skipOnline && rel.StartsWith("Online/")) continue;   // a player's online sign-ins stay on this PC
                var k = prefix + "/" + rel; var fi = new FileInfo(f);
                if (!entries.TryGetValue(k, out var had) || fi.LastWriteTime > had.LastWriteTime) entries[k] = fi;   // (two folders with one name: the newer)
            }
        }
        foreach (var (dir, name) in SaveBackup.Map()) Add(dir, "saves/" + name, name.StartsWith("Players-"));
        foreach (var (dir, name) in SettingsMap()) Add(dir, "settings/" + name, false);
        foreach (var (n, p) in ToolFiles()) if (File.Exists(p)) entries["tools/" + n] = new FileInfo(p);
        foreach (var (n, p) in OtherFiles()) if (File.Exists(p)) entries["files/" + n] = new FileInfo(p);
        if (Directory.Exists(RpHome)) foreach (var d in Directory.GetDirectories(RpHome).Where(d => Path.GetFileName(d) != "00000001"))
                foreach (var n in new[] { "localusername", "oasis.txt" }) { var p = Path.Combine(d, n); if (File.Exists(p)) entries[$"rpcs3-users/{Path.GetFileName(d)}/{n}"] = new FileInfo(p); }
        var players = new JsonArray(); try { foreach (var p in Players.Load().list.Where(p => p.where != "online")) players.Add(p.name); } catch { }
        string ver = ""; try { ver = File.ReadAllText(Path.Combine(R, "Tools", "oasis-version.txt")).Trim(); } catch { }
        var info = new JsonObject { ["format"] = 1, ["app"] = "Oasis Play", ["version"] = ver, ["made"] = DateTime.Now.ToString("s"), ["from"] = OperatingSystem.IsWindows() ? "windows" : "linux", ["pc"] = Environment.MachineName, ["players"] = players,
            ["saves"] = entries.Keys.Count(k => k.StartsWith("saves/")), ["settings"] = entries.Keys.Count(k => k.StartsWith("settings/")) };
        var tmp = file + ".part"; Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!); if (File.Exists(tmp)) File.Delete(tmp);
        int skipped = 0, i = 0;
        using (var z = ZipFile.Open(tmp, ZipArchiveMode.Create))
        {
            using (var w = new StreamWriter(z.CreateEntry("oasis-backup.json").Open())) w.Write(info.ToJsonString());
            using (var w = new StreamWriter(z.CreateEntry("lists.json").Open())) w.Write(Lists().ToJsonString());
            foreach (var (k, f) in entries)
            {
                if (++i % 50 == 0) say?.Invoke(Tr($"جاري حفظ النسخة ({i} من {entries.Count})", $"Making the backup ({i} of {entries.Count})"));
                try { z.CreateEntryFromFile(f.FullName, k, CompressionLevel.Fastest); } catch { skipped++; }   // (a file an emulator holds open)
            }
        }
        File.Move(tmp, file, true);
        return new(file, entries.Count, skipped, new FileInfo(file).Length);
    }

    /// what the backup says about itself (null: not an Oasis Play backup)
    public static JsonObject? Read(string file)
    {
        try { using var z = ZipFile.OpenRead(file); var e = z.GetEntry("oasis-backup.json"); if (e == null) return null; using var r = new StreamReader(e.Open()); return JsonNode.Parse(r.ReadToEnd()) as JsonObject; }
        catch { return null; }
    }

    static readonly string[] Busy = { "es-de", "retroarch", "duckstation", "pcsx2", OperatingSystem.IsWindows() ? "dolphin" : "dolphin-emu", "rpcs3", "cemu", "lichii" };   // (Windows: Dolphin.exe)
    /// everything in the backup back on this PC (ES-DE and the emulators closed); returns how many files, how many did not come back, this PC's copy before
    public static (int files, int failed, string before) Restore(string file, Action<string>? say = null)
    {
        var open = System.Diagnostics.Process.GetProcesses().Select(p => { try { return p.ProcessName.ToLowerInvariant(); } catch { return ""; } }).Where(n => Busy.Any(b => n.Contains(b))).Distinct().ToList();
        if (open.Count > 0) throw new InvalidOperationException("close first: " + string.Join(", ", open));
        if (Read(file) == null) throw new InvalidOperationException("not an Oasis Play backup");
        say?.Invoke(Tr("جاري حفظ نسخة من اللي على هالجهاز أول", "Keeping a copy of this PC first"));
        var bf = Path.Combine(R, "Backups", $"before-restore-{DateTime.Now:yyyy-MM-dd_HHmmss}.zip"); if (Path.GetFullPath(bf) == Path.GetFullPath(file)) bf = bf[..^4] + "-2.zip";   // (never the file being put back)
        var before = Make(bf).file;
        var map = SaveBackup.Map(); var sets = SettingsMap().ToDictionary(x => x.name, x => x.dir); var tools = ToolFiles(); var other = OtherFiles();
        IEnumerable<string> DirsFor(string name)
        {
            var m = map.Where(x => x.name == name).Select(x => x.dir).ToList();
            if (m.Count > 0) { var have = m.Where(Directory.Exists).ToList(); return have.Count > 0 ? have : m.Take(1); }
            if (name.StartsWith("RetroArch-saves-")) return new[] { Path.Combine(EmuDirs.Ra, "saves", name["RetroArch-saves-".Length..]) };
            if (name.StartsWith("Players-")) return new[] { Path.Combine(R, "Players", name["Players-".Length..]) };
            var rm = System.Text.RegularExpressions.Regex.Match(name, @"^RPCS3-savedata-(\d{8})$"); if (rm.Success) return new[] { Path.Combine(RpHome, rm.Groups[1].Value, "savedata") };
            return Array.Empty<string>();
        }
        int n = 0, failed = 0;
        using var z = ZipFile.OpenRead(file);
        foreach (var e in z.Entries)
        {
            if (e.FullName.EndsWith('/')) continue;
            if (++n % 50 == 0) say?.Invoke(Tr($"جاري الترجيع ({n} من {z.Entries.Count})", $"Restoring ({n} of {z.Entries.Count})"));
            var parts = e.FullName.Split('/', 3); var rest = parts.Length > 2 ? parts[2] : "";
            if (rest.Split('/').Contains("..") || parts.Length > 1 && parts[1].Contains("..")) { failed++; continue; }   // (never outside the folders)
            IEnumerable<string> targets = parts[0] switch
            {
                "saves" => DirsFor(parts[1]).Select(d => Path.Combine(d, rest)),
                "settings" => sets.TryGetValue(parts[1], out var sd) ? new[] { Path.Combine(sd, rest) } : Array.Empty<string>(),
                "tools" => tools.TryGetValue(parts[1], out var tf) ? new[] { tf } : Array.Empty<string>(),
                "files" => other.TryGetValue(parts[1], out var of) ? new[] { of } : Array.Empty<string>(),
                "rpcs3-users" => System.Text.RegularExpressions.Regex.IsMatch(parts[1], @"^\d{8}$") && rest is "localusername" or "oasis.txt" ? new[] { Path.Combine(RpHome, parts[1], rest) } : Array.Empty<string>(),
                _ => Array.Empty<string>(),
            };
            foreach (var t in targets) try { Directory.CreateDirectory(Path.GetDirectoryName(t)!); e.ExtractToFile(t, true); } catch { failed++; }
        }
        // favorites, last played...: put on the same games in ES-DE's lists (the lists themselves stay this PC's: they are made from its games)
        if (z.GetEntry("lists.json") is { } le)
        {
            JsonObject? lists; using (var r = new StreamReader(le.Open())) lists = JsonNode.Parse(r.ReadToEnd()) as JsonObject;
            foreach (var (sys, games) in lists ?? new JsonObject())
            {
                var gl = Path.Combine(R, "ES-DE", "ES-DE", "gamelists", sys, "gamelist.xml"); if (!File.Exists(gl) || games is not JsonObject want) continue;
                XDocument x; try { x = XDocument.Load(gl, LoadOptions.PreserveWhitespace); } catch { continue; }
                foreach (var g in x.Root!.Elements("game"))
                {
                    var w = want[(string?)g.Element("path") ?? ""] as JsonObject;
                    foreach (var k in ListKeys) { var v = (string?)w?[k]; var el = g.Element(k); if (!string.IsNullOrEmpty(v)) { if (el == null) g.Add(new XElement(k, v)); else el.Value = v; } else el?.Remove(); }
                }
                File.WriteAllText(gl, "<?xml version=\"1.0\"?>\n" + x.Root + "\n");
            }
        }
        // the "Switch player" tile and ES-DE's language follow the players and the language that came back
        try { Lang.En = File.ReadAllText(Lang.FilePath).Trim() == "en"; } catch { }
        try { Players.SyncTile(); } catch { }
        try { GameList.EsLanguage(); } catch { }
        return (n, failed, before);
    }

    static string Size(long b) => b >= 1L << 30 ? $"{b / (double)(1L << 30):0.0} GB" : b >= 1L << 20 ? $"{b / (1L << 20)} MB" : $"{Math.Max(1, b / 1024)} KB";

    /// the weekly backup (Settings > Saves > Backup and import): on or off, and when it was last made; the zips in <root>/Backups/Auto, the newest 4 kept
    static string AutoFile => Path.Combine(Paths.Root, "Tools", "backup-auto.json");
    static string AutoDir => Path.Combine(Paths.Root, "Backups", "Auto");
    static JsonObject AutoCfg() { try { return JsonNode.Parse(File.ReadAllText(AutoFile)) as JsonObject ?? new(); } catch { return new(); } }
    static void SaveAuto(JsonObject j) { try { File.WriteAllText(AutoFile, j.ToJsonString()); } catch (Exception e) { Ui.Log("auto backup: " + e.Message); } }
    /// the games window, a minute after it opens: a backup when it is on and the last one is a week old or more (not in the offscreen tests)
    public static void AutoIfDue()
    {
        try
        {
            if (Environment.GetCommandLineArgs().Contains("--offscreen")) return;
            var j = AutoCfg(); if ((bool?)j["on"] != true) return;
            if (DateTime.TryParse((string?)j["last"], null, System.Globalization.DateTimeStyles.RoundtripKind, out var last) && DateTime.Now - last < TimeSpan.FromDays(7)) return;
            Directory.CreateDirectory(AutoDir);
            var r = Make(Path.Combine(AutoDir, $"Oasis-Backup-{DateTime.Now:yyyy-MM-dd}.zip"));
            j["last"] = DateTime.Now.ToString("o"); SaveAuto(j); Ui.Log($"auto backup: {r.file} ({r.size} bytes, {r.skipped} skipped)");
            foreach (var old in new DirectoryInfo(AutoDir).GetFiles("Oasis-Backup-*.zip").OrderByDescending(f => f.LastWriteTime).Skip(4)) { try { old.Delete(); } catch { } }
        }
        catch (Exception e) { Ui.Log("auto backup: " + e.Message); }
    }

    /// the Settings page
    public static StackPanel Page(Window owner, Dictionary<Control, string> titles)
    {
        var p = new StackPanel { Margin = new Thickness(28, 20, 28, 20) }; titles[p] = Tr("نسخة احتياطية", "Backup");
        SettingsView.Text(p, Tr("نسخة احتياطية", "Backup"), 26, SettingsView.White, true, "0,0,0,4");
        SettingsView.Text(p, Tr("كل شي يخصك في ملف واحد: ملفات حفظ كل لاعب وحفظ حالته، واللاعبين ورموزهم ووقت لعبهم، والمفضلة وآخر ما لعبت، واختياراتك في الإعدادات، وإعدادات كل لعبة. لو خرب الجهاز أو ركّبت Oasis Play على جهاز جديد (ويندوز أو لينكس)، ترجّعه وكل شي يرجع زي ما كان.", "Everything that is yours in one file: every player's saves and save states, the players with their codes and play time, favorites and last played, your choices in Settings and each game's own settings. If the PC breaks or you install Oasis Play on a new one (Windows or Linux), bring it back and everything is as it was."), 15, SettingsView.Gray, false, "0,0,0,8");
        SettingsView.Text(p, Tr("ما فيه الألعاب ولا ملفات النظام (BIOS)، لأنك أنت تحطها، ولا حسابات الأونلاين، لأنك تسجّل فيها من جديد. احفظ الملف في فلاشة، أو في مجلد Google Drive أو OneDrive عندك.", "The games and BIOS are not in it (you add those), nor the online sign-ins (you sign in again). Keep the file on a USB drive or in a Google Drive or OneDrive folder."), 13, SettingsView.Gray, false, "0,0,0,14");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; p.Children.Add(row);
        var mk = SettingsView.Btn(Tr("سوّ نسخة احتياطية", "Make a backup")); row.Children.Add(mk);
        var rs = SettingsView.Btn(Tr("رجّع من نسخة احتياطية", "Restore a backup")); row.Children.Add(rs);
        var msg = new TextBlock { FontSize = 14, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap, Foreground = SettingsView.Gray }; p.Children.Add(msg);
        {
            var ac = AutoCfg(); var ab = new CheckBox { IsChecked = (bool?)ac["on"] == true };
            var dp = new DockPanel { Margin = new Thickness(0, 18, 0, 0) }; p.Children.Add(dp);
            var sw = SettingsView.KSwitch(ab); sw.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(sw, Dock.Right); dp.Children.Add(sw);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
            tx.Children.Add(new TextBlock { Text = Tr("نسخة تلقائية كل أسبوع", "A backup every week by itself"), FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = SettingsView.ShText, TextWrapping = TextWrapping.Wrap });
            var when = DateTime.TryParse((string?)ac["last"], null, System.Globalization.DateTimeStyles.RoundtripKind, out var lw) ? Tr($" آخر وحدة: {lw:yyyy/MM/dd}.", $" The last one: {lw:yyyy/MM/dd}.") : "";
            tx.Children.Add(SettingsView.KSmall(Tr($"تنحفظ في {AutoDir} لما تفتح البرنامج، ويبقى آخر 4 نسخ.", $"Kept in {AutoDir} when you open Oasis Play; the newest 4 stay.") + when));
            ab.IsCheckedChanged += (_, _) => { var j = AutoCfg(); j["on"] = ab.IsChecked == true; SaveAuto(j); };
        }
        void Busy(bool b) { mk.IsEnabled = rs.IsEnabled = !b; }
        void Say(string t) => Avalonia.Threading.Dispatcher.UIThread.Post(() => { msg.Text = t + " …"; msg.Foreground = SettingsView.White; });
        async Task<IStorageFolder?> Docs() { try { return await owner.StorageProvider.TryGetFolderFromPathAsync(Directory.Exists(Path.Combine(Paths.Home, "Documents")) ? Path.Combine(Paths.Home, "Documents") : Paths.Home); } catch { return null; } }
        var zipType = new FilePickerFileType("Oasis Play backup (*.zip)") { Patterns = new[] { "*.zip" } };
        mk.Click += async (_, _) =>
        {
            if (SettingsView.Walking) return;   // (the settings test: the picker is "cancelled")
            var f = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = Tr("وين تحفظ النسخة الاحتياطية؟", "Where to keep the backup?"), SuggestedFileName = $"Oasis-Backup-{DateTime.Now:yyyy-MM-dd}.zip", DefaultExtension = "zip", SuggestedStartLocation = await Docs(), FileTypeChoices = new[] { zipType } });
            var path = f?.TryGetLocalPath(); if (path == null) return;
            Busy(true); Say(Tr("جاري حفظ النسخة", "Making the backup"));
            try
            {
                var r = await Task.Run(() => Make(path, Say));
                msg.Text = Tr($"✓ انحفظت النسخة ({Size(r.size)}):\n{r.file}", $"✓ The backup is made ({Size(r.size)}):\n{r.file}")
                    + (r.skipped > 0 ? Tr($"\n{r.skipped} ملف ما انحفظ لأن لعبة كانت مفتوحة. اقفل الألعاب وسوّها مرة ثانية.", $"\n{r.skipped} files were not kept because a game was open. Close the games and make it again.") : "");
                msg.Foreground = SettingsView.Green;
            }
            catch (Exception x) { msg.Text = Tr("ما زبط: ", "It did not work: ") + x.Message; msg.Foreground = SettingsView.Amber; Ui.Log("backup: " + x); }
            Busy(false);
        };
        rs.Click += async (_, _) =>
        {
            if (SettingsView.Walking || await PadNav.NoPicker(owner)) return;
            var fs = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = Tr("اختار ملف النسخة الاحتياطية", "Pick the backup file"), AllowMultiple = false, SuggestedStartLocation = await Docs(), FileTypeFilter = new[] { zipType, FilePickerFileTypes.All } });
            var path = fs.FirstOrDefault()?.TryGetLocalPath(); if (path == null) return;
            var info = Read(path);
            if (info == null) { msg.Text = Tr("هذا الملف مو نسخة احتياطية من Oasis Play.", "This file is not an Oasis Play backup."); msg.Foreground = SettingsView.Amber; return; }
            var when = DateTime.TryParse((string?)info["made"], out var dt) ? dt.ToString("yyyy/MM/dd HH:mm") : (string?)info["made"] ?? "";
            var from = (string?)info["from"] == "linux" ? Tr("لينكس", "Linux") : Tr("ويندوز", "Windows");
            var who = string.Join(Tr("، ", ", "), (info["players"] as JsonArray ?? new JsonArray()).Select(x => (string?)x));
            if (SettingsView.Of(owner) is not { } sw || !await sw.Msg(Tr($"النسخة من {when} ({from})\nاللاعبين: {who}\n\nملفات حفظ هالجهاز وإعداداته تتبدّل باللي في النسخة. قبلها ينحفظ اللي عندك الحين في مجلد Backups، تقدر ترجّعه لو احتجت.\n\nترجّعها؟", $"The backup is from {when} ({from})\nPlayers: {who}\n\nThis PC's saves and settings are replaced by the ones in the backup. What you have now is kept in the Backups folder first, so it can come back.\n\nRestore it?"), Tr("رجّع من نسخة احتياطية", "Restore a backup"), yesNo: true)) return;
            Busy(true); Say(Tr("جاري الترجيع", "Restoring"));
            try
            {
                var (n, failed, before) = await Task.Run(() => Restore(path, Say));
                msg.Text = Tr($"✓ رجعت النسخة. نسخة من اللي كان على هالجهاز قبلها في:\n{before}", $"✓ The backup is back. A copy of what this PC had before is in:\n{before}") + (failed > 0 ? Tr($"\n{failed} ملف ما رجع.", $"\n{failed} files did not come back.") : "");
                msg.Foreground = SettingsView.Green;
            }
            catch (Exception x)
            {
                msg.Text = x.Message.StartsWith("close first: ") ? Tr($"اقفل الألعاب أول، وبعدها جرّب مرة ثانية ({x.Message[13..]}).", $"Close the games first, then try again ({x.Message[13..]}).") : Tr("ما زبط: ", "It did not work: ") + x.Message;
                msg.Foreground = SettingsView.Amber; Ui.Log("restore: " + x);
            }
            Busy(false);
        };
        return p;
    }

    /// test: oasis-play backup --make <zip> | --read <zip> | --restore <zip>
    public static int Cli(string[] a)
    {
        string? Arg(string n) => a.SkipWhile(x => x != n).Skip(1).FirstOrDefault();
        try
        {
            if (Arg("--make") is { } m) { var r = Make(m, Console.WriteLine); Console.WriteLine($"made {r.file}: {r.files} files, {r.skipped} skipped, {r.size} bytes"); }
            else if (Arg("--read") is { } rd) Console.WriteLine(Read(rd)?.ToJsonString() ?? "not a backup");
            else if (Arg("--restore") is { } rs) { var (n, f, b) = Restore(rs, Console.WriteLine); Console.WriteLine($"restored {n} files, {f} failed, before: {b}"); }
            return 0;
        }
        catch (Exception x) { Console.WriteLine("fail: " + x.Message); return 1; }
    }
}
