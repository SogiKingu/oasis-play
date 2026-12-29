// Saves (save-folders.ps1, save-snapshot.ps1, save-backup.ps1 and "Restore a save" on Windows):
//   every save folder of every emulator, named like on Windows (a server folder can hold the saves of a Windows PC and a Linux PC alike)
//   Snapshot: after each game, a dated copy of the saves it changed in <root>/Backups/Saves (the last 10 per game)
//   Backup:   with "server or network folder" picked, new and changed saves are copied to <folder>/EmuSaves/<name> (never deleted there);
//             BringIn copies the ones there to this PC at setup
//   ShowRestore: the window to bring back an older copy (the current save is copied first, so it can come back too)
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static OasisPlay.Setup.SettingsView;

namespace OasisPlay.Setup;

public static class SaveBackup
{
    static string R => Paths.Root;
    static string Base => Path.Combine(R, "Backups", "Saves");
    public static string ConfigFile => Path.Combine(R, "Tools", "save-sync.json");
    static void Log(string m) { try { File.AppendAllText(Path.Combine(R, "Tools", "save-sync-log.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {m}\n"); } catch { } Ui.Log("saves: " + m); }

    /// every save folder on this PC -> its name in the shared folder (the names save-folders.ps1 uses)
    public static List<(string dir, string name)> Map()
    {
        var ra = EmuDirs.Ra;
        var m = new List<(string, string)>
        {
            (Path.Combine(ra, "states"), "RetroArch-states"), (Path.Combine(R, "BIOS/RetroArch/dc"), "RetroArch-Dreamcast-VMU"),
            (Path.Combine(ra, "saves/dolphin-emu/User/GC"), "RetroArch-saves-dolphin-GC"), (Path.Combine(ra, "saves/dolphin-emu/User/Wii"), "RetroArch-saves-dolphin-Wii"),
            (Path.Combine(ra, "saves/dolphin-emu/User/StateSaves"), "RetroArch-saves-dolphin-StateSaves"),
            (Path.Combine(ra, "saves/PPSSPP/PSP/SAVEDATA"), "RetroArch-saves-PPSSPP-SAVEDATA"), (Path.Combine(ra, "saves/PPSSPP/PSP/PPSSPP_STATE"), "RetroArch-saves-PPSSPP-STATE"),
            (Path.Combine(EmuDirs.DolData, "GC"), "RetroArch-saves-dolphin-GC"), (Path.Combine(EmuDirs.DolData, "Wii"), "RetroArch-saves-dolphin-Wii"), (Path.Combine(EmuDirs.DolData, "StateSaves"), "RetroArch-saves-dolphin-StateSaves"),
            (Path.Combine(EmuDirs.Ds, "memcards"), "DuckStation-memcards"), (Path.Combine(EmuDirs.Ds, "savestates"), "DuckStation-savestates"),
            (Path.Combine(EmuDirs.Ps2, "memcards"), "PCSX2-memcards"), (Path.Combine(EmuDirs.Ps2, "sstates"), "PCSX2-sstates"),
            (Path.Combine(EmuDirs.LiData, "nand/user/save"), "Lichii-save"), (Path.Combine(EmuDirs.Mlc, "usr/save"), "Cemu-save"), (Path.Combine(EmuDirs.VitaFs, "ux0/user"), "Vita3K-user"),
            (Path.Combine(EmuDirs.Rp, "dev_hdd0/home/00000001/savedata"), "RPCS3-savedata"),
        };
        // Xbox 360: each profile's folder (its saves), not the installed DLC and updates beside them
        if (Directory.Exists(EmuDirs.XeniaContent)) foreach (var d in Directory.GetDirectories(EmuDirs.XeniaContent)) { var n = Path.GetFileName(d); if (System.Text.RegularExpressions.Regex.IsMatch(n, "^E0[0-9A-Fa-f]{14}$")) m.Add((d, "Xenia-content-" + n)); }
        var rs = Path.Combine(ra, "saves");   // every other core folder in RetroArch's saves
        if (Directory.Exists(rs)) foreach (var d in Directory.GetDirectories(rs)) { var n = Path.GetFileName(d); if (n is not ("dolphin-emu" or "PPSSPP")) m.Add((d, "RetroArch-saves-" + n)); }
        // every player's own saves (Settings > Players, like Windows save-folders.ps1) and their PS3 users (Lichii's and Cemu's are in the folders above)
        var pl = Path.Combine(R, "Players"); if (Directory.Exists(pl)) foreach (var d in Directory.GetDirectories(pl)) m.Add((d, "Players-" + Path.GetFileName(d)));
        var rh = Path.Combine(EmuDirs.Rp, "dev_hdd0/home"); if (Directory.Exists(rh)) foreach (var d in Directory.GetDirectories(rh).Where(d => Path.GetFileName(d) != "00000001")) m.Add((Path.Combine(d, "savedata"), "RPCS3-savedata-" + Path.GetFileName(d)));
        return m;
    }
    /// the map plus the RetroArch core folders the backup has that this PC does not have yet (a new PC gets them too)
    public static List<(string dir, string name)> MapWith(IEnumerable<string> backupNames)
    {
        var m = Map(); var known = m.Select(x => x.name).ToHashSet();
        foreach (var n in backupNames.Distinct().Where(n => n.StartsWith("RetroArch-saves-") && !known.Contains(n))) m.Add((Path.Combine(EmuDirs.Ra, "saves", n["RetroArch-saves-".Length..]), n));
        foreach (var n in backupNames.Distinct().Where(n => n.StartsWith("Xenia-content-") && !known.Contains(n))) m.Add((Path.Combine(EmuDirs.XeniaContent, n["Xenia-content-".Length..]), n));
        return m;
    }
    static string? ToLocal(string key)   // "DuckStation-memcards/x.mcd" -> its file on this PC
    {
        // Windows' own copies (save-snapshot.ps1, save-conflicts.ps1) name a file by its place in the install folder: "Emulators\PCSX2\memcards\Mcd001.ps2"
        if (System.Text.RegularExpressions.Regex.IsMatch(key, @"^(Emulators|BIOS|Players)[\\/]") && !key.Contains(".."))
            return OperatingSystem.IsWindows() ? Path.Combine(R, key.Replace('/', '\\')) : null;
        var i = key.IndexOf('/'); if (i < 0) return null; var name = key[..i];
        var dir = Map().FirstOrDefault(m => m.name == name).dir; return dir == null ? null : Path.Combine(dir, key[(i + 1)..]);
    }

    /// a dated copy of the saves changed since a game started (or exactly these keys, before a restore)
    public static void Snapshot(DateTime since, string game, string emu, List<string>? keys = null, string kind = "after", int keep = 10)
    {
        try
        {
            var files = new List<(string key, string path)>();
            if (keys != null) foreach (var k in keys) { var p = ToLocal(k); if (p != null && File.Exists(p)) files.Add((k, p)); }
            else
            {
                var from = since.AddSeconds(-10); var seen = new HashSet<string>();
                foreach (var (dir, name) in Map())
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (var f in Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 }))
                        if (File.GetLastWriteTime(f) >= from) { var k = name + "/" + Path.GetRelativePath(dir, f); if (seen.Add(k)) files.Add((k, f)); }
                }
            }
            if (files.Count == 0) return;
            var stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"); var dest = Path.Combine(Base, stamp); int i = 1;
            while (Directory.Exists(dest)) dest = Path.Combine(Base, $"{stamp}-{i++}");
            var copied = new List<string>();
            foreach (var (k, p) in files) try { var to = Path.Combine(dest, k); Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(p, to, true); copied.Add(k); } catch { }
            if (copied.Count == 0) { try { Directory.Delete(dest, true); } catch { } return; }
            File.WriteAllText(Path.Combine(dest, "info.json"), new JsonObject { ["game"] = game, ["emu"] = emu, ["time"] = DateTime.Now.ToString("s"), ["kind"] = kind, ["files"] = new JsonArray(copied.Select(c => (JsonNode?)c).ToArray()) }.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            // the last copies of this game stay (a copy made just before a restore removes nothing: the copy being restored may be the oldest one)
            if (kind != "before-restore") foreach (var o in All().Where(s => s.game == game).OrderByDescending(s => s.time).Skip(keep)) try { Directory.Delete(o.dir, true); } catch { }
            Log($"save copy ({kind}): {game}, {copied.Count} files -> {dest}");
        }
        catch (Exception x) { Log("save copy: " + x.Message); }
    }
    public record Snap(string dir, string game, string emu, DateTime time, string kind, List<string> files);
    public static List<Snap> All()
    {
        var l = new List<Snap>(); if (!Directory.Exists(Base)) return l;
        foreach (var d in Directory.GetDirectories(Base))
            try { var o = JsonNode.Parse(File.ReadAllText(Path.Combine(d, "info.json")))!; l.Add(new(d, (string?)o["game"] ?? "", (string?)o["emu"] ?? "", DateTime.Parse((string)o["time"]!), (string?)o["kind"] ?? "", o["files"]!.AsArray().Select(x => (string)x!).ToList())); } catch { }
        return l.OrderByDescending(s => s.time).ToList();
    }

    // ---- server / network folder
    public static (string provider, string folder) Config()
    {
        try { var j = JsonNode.Parse(File.ReadAllText(ConfigFile))!; return ((string?)j["provider"] ?? "None", (string?)j["folder"] ?? ""); } catch { return ("None", ""); }
    }
    public static void SetConfig(string provider, string folder)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigFile)!);
        File.WriteAllText(ConfigFile, new JsonObject { ["provider"] = provider, ["folder"] = folder }.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
    /// new and changed saves to their place (after each game: since = when it started): the backup folder, or the cloud through rclone
    /// (skip: a save folder left for later, a game is playing on it: SaveSync.cs)
    public static void Backup(DateTime? since = null, Func<string, bool>? skip = null)
    {
        var (p, folder) = Config();
        if (Cloud.IsCloud(p)) { if (Cloud.SignedIn(p)) Cloud.Upload(p, since, skip); return; }
        if (p != "Folder" || folder == "" || !Directory.Exists(folder)) return;
        var dest = Path.Combine(folder, "EmuSaves"); int n = 0;
        foreach (var (dir, name) in Map()) if (skip?.Invoke(name) != true) n += SaveConflicts.CopyNewer(dir, Path.Combine(dest, name), name, false);   // (a save changed here and there too: the one replaced is kept)
        Log($"save backup: {n} files -> {dest}");
    }
    /// the saves already in the backup folder, to this PC (the setup)
    public static string BringIn(string folder)
    {
        var src = Path.Combine(folder, "EmuSaves"); if (!Directory.Exists(src)) return "nothing in the backup folder yet";
        int n = 0; foreach (var (dir, name) in MapWith(Directory.GetDirectories(src).Select(d => Path.GetFileName(d)!))) n += SaveConflicts.CopyNewer(dir, Path.Combine(src, name), name, true);
        Log($"save backup: {n} files brought in from {src}"); return $"{n} save files brought in from {src}";
    }
    /// when Oasis Play opens: the newer saves from the backup folder or the cloud (another PC played); quiet when it cannot be reached
    public static void Start()
    {
        var (p, folder) = Config();
        if (Cloud.IsCloud(p)) { if (Cloud.SignedIn(p)) Cloud.BringIn(p); }
        else if (p == "Folder" && folder != "" && Directory.Exists(folder)) BringIn(folder);
    }
    /// the save files on this PC the backup folder does not have yet (or has older)
    static (int all, List<string> missing) CompareFolder(string dest)
    {
        int all = 0; var missing = new List<string>();
        foreach (var (dir, name) in Map())
            if (Directory.Exists(dir))
                foreach (var f in Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 }))
                {
                    all++; var t = Path.Combine(dest, name, Path.GetRelativePath(dir, f));
                    if (!File.Exists(t) || File.GetLastWriteTimeUtc(t) < File.GetLastWriteTimeUtc(f).AddSeconds(-1)) missing.Add(name + "/" + Path.GetRelativePath(dir, f));
                }
        return (all, missing);
    }

    // ---- the saves' place, checked step by step (the saves page shows them; Next waits while one fails or is still running)
    //   cloud (OneDrive, Google Drive, Dropbox through rclone): rclone here, signed in (button), a test file up and read back from the cloud,
    //     Settings: every save on this PC also in the cloud (button: upload now)
    //   Folder: reachable, a test file written and read back; Settings: every save also on the server (button: make a copy now)
    public record Check(bool? Ok, string Text, string? Path = null, string? FixLabel = null, Func<Task>? Fix = null);   // Ok: true pass, false fail, null a note
    // a log line's time, the Arabic way (1/12/2026، الساعة 7:38 م): numbers in a row read right in a right-to-left line
    static string When(string? logLine)
    {
        if (logLine == null) return "";
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        return DateTime.TryParseExact(logLine[..19], "yyyy-MM-dd HH:mm:ss", inv, System.Globalization.DateTimeStyles.None, out var d) ? Tr($"{d.ToString("d/M/yyyy", inv)}، الساعة {d.ToString("h:mm", inv)} {(d.Hour < 12 ? "ص" : "م")}", $"{d.ToString("d/M/yyyy", inv)}, {d.ToString("h:mm", inv)} {(d.Hour < 12 ? "AM" : "PM")}") : logLine[..16];
    }
    /// progress: the steps so far and the one being done now (the page shows each as it comes: a cloud takes half a minute or more)
    public static List<Check> Checks(string kind, string folder, bool settings, Action<List<Check>, string?>? progress = null)
    {
        var r = new List<Check>();
        void Add(Check c) { r.Add(c); progress?.Invoke(r.ToList(), null); }
        void Doing(string what) => progress?.Invoke(r.ToList(), what);
        if (kind == "None") { Add(new(null, Tr("ملفات الحفظ بتكون على هالجهاز بس: لو خرب الجهاز أو انمسح، تروح. النسخ اللي بالتاريخ بعد كل لعبة تبقى على نفس الجهاز.", "The saves will be on this PC only: if the PC breaks or is wiped, they are gone. The dated copies after each game stay on the same PC."))); return r; }
        var (p0, f0) = Config(); bool current = settings && p0 == kind && (kind != "Folder" || f0 == folder);
        string? LastLog(string what) { try { return File.ReadLines(System.IO.Path.Combine(R, "Tools", "save-sync-log.txt")).LastOrDefault(l => l.Contains(what) && !l.Contains("failed")); } catch { return null; } }
        if (Cloud.IsCloud(kind))
        {
            var name = Cloud.Name(kind);
            Doing(Tr("أتأكد إن برنامج rclone جاهز", "Making sure rclone is ready"));
            if (!Cloud.Ensure()) { Add(new(false, Tr("ما قدرت أنزّل rclone (البرنامج اللي يوصّل ملفات الحفظ للسحابة). تأكد إن الإنترنت شغّال.", "Couldn't download rclone (the program that takes the saves to the cloud). Check that the internet works."), null, Tr("حاول مرة ثانية", "Try again"), () => Task.CompletedTask)); return r; }
            Add(new(true, Tr("برنامج rclone جاهز، وهو اللي يوصّل ملفات الحفظ للسحابة.", "rclone is ready (it takes the saves to the cloud).")));
            Doing(Tr($"أتأكد من دخولك في {name}", $"Checking your {name} sign-in"));
            if (!Cloud.SignedIn(kind)) { Add(new(false, Tr($"ما سجّلت دخول {name} للحين: اضغط الزر، وبينفتح المتصفح، سجّل دخولك ووافق، وبعدها ارجع هنا.", $"You haven't signed in to {name} yet: press the button, the browser opens; sign in and allow, then come back here."), null, Tr($"سجّل دخول {name}", $"Sign in to {name}"), () => Task.Run(() => Cloud.SignIn(kind)))); return r; }
            Add(new(true, Tr($"مسجّل دخول {name}.", $"Signed in to {name}.")));
            if (kind == "OneDrive") Cloud.SetOneDriveDrive();   // (signed in before this step was there)
            Doing(Tr("أجرّب أرفع ملف صغير للسحابة وأقراه منها", "Trying a small file up to the cloud and back"));
            var (ok, err) = Cloud.Test(kind);
            if (!ok && System.Text.RegularExpressions.Regex.IsMatch(err, "rateLimitExceeded|RATE_LIMIT|too_many_requests|activityLimitReached")) { Add(new(false, Tr($"{name} مشغول الحين ورفض الطلب (مو مشكلة في تسجيل دخولك). حاول بعد شوي.", $"{name} is busy right now and refused the request (not a problem with your sign-in). Try again in a little while."), null, Tr("حاول مرة ثانية", "Try again"), () => Task.CompletedTask)); return r; }
            if (!ok) { Add(new(false, Tr("ملف التجربة ما وصل للسحابة. تأكد إن الإنترنت شغّال، أو سجّل دخولك من جديد.", "The test file didn't reach the cloud. Check that the internet works, or sign in again."), null, Tr("سجّل دخول من جديد", "Sign in again"), () => Task.Run(() => Cloud.SignIn(kind)))); return r; }
            Add(new(true, Tr("تجربة: ملف انرفع للسحابة وانقرى منها نفسها وانمسح. ملفات الحفظ توصل صح.", "Test: a file went up to the cloud, was read back from it and deleted. The saves get there fine.")));
            // what the cloud has already, and what the first sync of this PC will do with it (a new PC: the cloud's saves are not overwritten)
            if (!current || !Cloud.FirstSyncDone(kind))
            {
                Doing(Tr($"أشوف وش فيه ملفات حفظ في {name}", $"Looking at the saves {name} has already"));
                if (Cloud.List(kind) is { } cl)
                {
                    var cnt = cl.Keys.Count(k => !k.StartsWith("oasis-check-"));
                    Add(new(true, cnt > 0
                        ? Tr($"في {name} {cnt} ملف حفظ من أجهزتك الثانية. أول مزامنة في هالجهاز تنزّلها كلها قبل أي شي، وما ينرفع شي فوقها. ولو فيه ملف حفظ بنفس الاسم في هالجهاز، ينحفظ في مجلد Backups.", $"{name} has {cnt} save files from your other devices. The first sync on this PC brings them all down before anything else, and nothing goes up over them. A save of the same name on this PC is kept in the Backups folder.")
                        : Tr($"{name} ما فيه ملفات حفظ للحين، يعني هالجهاز هو الأول، وملفات حفظه بترتفع له.", $"{name} has no saves yet: this PC is the first, and its saves will go up to it.")));
                }
            }
            if (!current) { if (settings) Add(new(null, Tr("هالجهاز للحين على خيار ثاني: اضغط \"حفظ\" تحت عشان ينتقل لهالخيار.", "This PC is still on another choice: press \"Save\" below to move it to this one."))); return r; }
            Doing(Tr("أقارن ملفات حفظ هالجهاز باللي في السحابة", "Comparing this PC's saves with the cloud"));
            var c = Cloud.Compare(kind);
            Func<Task> up = () => Task.Run(() => Cloud.Upload(kind));
            if (c == null) Add(new(false, Tr("ما قدرت أقرا قائمة ملفات الحفظ من السحابة.", "Couldn't read the list of saves from the cloud."), null, Tr("ارفع الحين", "Upload now"), up));
            else if (c.Value.missing.Count == 0) Add(new(true, Tr($"كل ملفات الحفظ اللي في هالجهاز ({c.Value.all}) موجودة في السحابة.", $"All the saves on this PC ({c.Value.all}) are in the cloud.") + (LastLog("cloud upload") is { } l ? Tr($" آخر رفع: {When(l)}.", $" Last upload: {When(l)}.") : "")));
            else Add(new(false, Tr($"{c.Value.missing.Count} من {c.Value.all} ملف حفظ للحين ما ارتفعت للسحابة.", $"{c.Value.missing.Count} of {c.Value.all} save files are not in the cloud yet."), null, Tr("ارفع الحين", "Upload now"), up));
            return r;
        }
        Doing(Tr("أحاول أوصل للمجلد", "Reaching the folder"));
        if (folder == "" || !Directory.Exists(folder)) { Add(new(false, Tr("ما قدرت أوصل للمجلد. تأكد إن السيرفر شغّال، والمجلد مركّب (mount) في الجهاز، وإن المسار صحيح:", "Couldn't reach the folder. Check that the server is on, the folder is mounted on this PC, and the path is right:"), folder)); return r; }
        Add(new(true, Tr("المجلد موجود ونقدر نوصل له.", "The folder is there and reachable.")));
        var dest = System.IO.Path.Combine(folder, "EmuSaves");
        try
        {
            Directory.CreateDirectory(dest); var f = System.IO.Path.Combine(dest, "oasis-check.txt"); var v = Guid.NewGuid().ToString();
            File.WriteAllText(f, v); var ok = File.ReadAllText(f) == v; File.Delete(f);
            r.Add(ok ? new(true, Tr("تجربة: انكتب ملف تجربة في مجلد ملفات الحفظ وانقرى ورجع انمسح:", "Test: a test file was written in the saves folder, read back and deleted:"), dest) : new(false, Tr("الملف اللي انكتب ما انقرى صح:", "The file that was written didn't read back right:"), dest));
            if (!ok) return r;
        }
        catch { Add(new(false, Tr("ما قدرت أكتب في مجلد ملفات الحفظ. تأكد إن عندك صلاحية الكتابة فيه:", "Couldn't write in the saves folder. Check that you may write in it:"), dest)); return r; }
        if (settings)
        {
            if (!current) { Add(new(null, Tr("هالجهاز للحين على خيار ثاني: اضغط \"حفظ\" تحت عشان ينتقل لهالخيار.", "This PC is still on another choice: press \"Save\" below to move it to this one."))); return r; }
            Doing(Tr("أقارن ملفات حفظ هالجهاز باللي في السيرفر", "Comparing this PC's saves with the server"));
            var (all, missing) = CompareFolder(dest); Func<Task> now = () => Task.Run(() => Backup());
            if (missing.Count == 0) Add(new(true, Tr($"كل ملفات الحفظ اللي في هالجهاز ({all}) موجودة في السيرفر.", $"All the saves on this PC ({all}) are on the server.") + (LastLog("  save backup: ") is { } l ? Tr($" آخر نسخة: {When(l)}.", $" Last copy: {When(l)}.") : "")));
            else Add(new(false, Tr($"{missing.Count} من {all} ملف حفظ للحين ما انحفظت في السيرفر.", $"{missing.Count} of {all} save files are not on the server yet."), null, Tr("سوّ نسخة الحين", "Make a copy now"), now));
        }
        return r;
    }

    // ---- "Restore a save"
    public static async Task ShowRestore(Window owner, string? pick = null)
    {
        var snaps = All();
        async Task Say(string t) { var d = new GameFilesWindowMsg(t); await d.ShowDialog(owner); }
        if (snaps.Count == 0) { await Say(Tr("ما فيه نسخ للحين. تنحفظ أول نسخة بعد ما تلعب لعبة وتقفلها.", "No copies yet. The first copy is kept after you play a game and close it.")); return; }
        if (pick != null && !snaps.Any(s => s.game == pick)) { await Say(Tr($"ما فيه نسخ لملفات حفظ {pick} للحين. تنحفظ نسخة بعد كل مرة تلعبها وتقفلها.", $"No copies of {pick}'s saves yet. A copy is kept each time you play it and close it.")); return; }
        var w = new Window { Title = Tr("استرجاع ملف حفظ", "Restore a save"), Width = 760, Height = 560, WindowStartupLocation = WindowStartupLocation.CenterOwner, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, Background = SettingsView.ShPanel };
        var g = new DockPanel { Margin = new Thickness(22, 18) }; w.Content = g;
        var t = new TextBlock { Text = Tr("اختار اللعبة، وبعدها النسخة اللي تبي ترجع لها:", "Choose the game, then the copy you want to go back to:"), Foreground = White, FontSize = 16, Margin = new Thickness(0, 0, 0, 10) }; DockPanel.SetDock(t, Dock.Top); g.Children.Add(t);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) }; DockPanel.SetDock(bar, Dock.Bottom); g.Children.Add(bar);
        var go = Btn(Tr("استرجع هالنسخة", "Restore this copy"), main: true); go.Width = 180; go.IsEnabled = false; bar.Children.Add(go);
        bar.Children.Add(new TextBlock { Text = Tr("ملف الحفظ الحالي ينحفظ كنسخة قبل الاسترجاع، فتقدر ترجع له.", "The current save is kept as a copy before restoring, so you can go back to it."), Foreground = Gray, FontSize = 14, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        var cols = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") }; g.Children.Add(cols);
        var games = new ListBox { Background = Box, Foreground = White, FontSize = 15 }; cols.Children.Add(games);
        var copies = new ListBox { Background = Box, Foreground = White, FontSize = 15, Margin = new Thickness(10, 0, 0, 0) }; Grid.SetColumn(copies, 1); cols.Children.Add(copies);
        foreach (var n in snaps.Select(s => s.game).Distinct()) games.Items.Add(new ListBoxItem { Tag = n, Content = n + "‎" });   // the mark keeps "(USA)" whole in a right-to-left list
        static string When(DateTime d) => Tr($"{d:d/M/yyyy}، الساعة {d.ToString("h:mm", System.Globalization.CultureInfo.InvariantCulture)} {(d.Hour < 12 ? "ص" : "م")}", $"{d:d/M/yyyy}, {d.ToString("h:mm", System.Globalization.CultureInfo.InvariantCulture)} {(d.Hour < 12 ? "AM" : "PM")}");
        games.SelectionChanged += (_, _) =>
        {
            copies.Items.Clear(); go.IsEnabled = false;
            foreach (var s in snaps.Where(s => s.game == (string?)(games.SelectedItem as ListBoxItem)?.Tag)) copies.Items.Add(new ListBoxItem { Tag = s, Content = When(s.time) + s.kind switch { "before-restore" => Tr("، قبل استرجاع", ", before a restore"), "conflict-here" => Tr("، نسخة هالجهاز قبل ما تجي نسخة الجهاز الثاني", ", this PC's copy before the other device's came"), "conflict-there" => Tr("، نسخة الجهاز الثاني قبل ما تروح نسخة هالجهاز", ", the other device's copy before this PC's went"), _ => "" } + "‏" });
        };
        copies.SelectionChanged += (_, _) => go.IsEnabled = copies.SelectedItem != null;
        if (pick != null) foreach (var gi in games.Items.OfType<ListBoxItem>()) if ((string?)gi.Tag == pick) { games.SelectedItem = gi; break; }
        go.Click += async (_, _) =>
        {
            if ((copies.SelectedItem as ListBoxItem)?.Tag is not Snap s) return;
            if (GameFilesWindow.EmulatorOpen()) { await new GameFilesWindowMsg(Tr("اقفل اللعبة أول، وبعدها استرجع.", "Close the game first, then restore.")).ShowDialog(w); return; }
            var q = new GameFilesWindowMsg(Tr($"ترجّع ملف حفظ {s.game} لنسخة {When(s.time)}؟\n\nملف الحفظ الحالي ينحفظ كنسخة قبلها.", $"Restore {s.game}'s save to the copy from {When(s.time)}?\n\nThe current save is kept as a copy before it."), yesNo: true); await q.ShowDialog(w); if (!q.Ok) return;
            Snapshot(DateTime.Now, s.game, s.emu, s.files, "before-restore");   // the current save first: a copy to come back to
            int bad = 0;
            foreach (var k in s.files) try { var to = ToLocal(k)!; Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(Path.Combine(s.dir, k), to, true); File.SetLastWriteTimeUtc(to, DateTime.UtcNow); } catch { bad++; }   // (now: newer than the cloud's copy, so it goes up and is not replaced by it)
            await new GameFilesWindowMsg(bad > 0 && bad == s.files.Count ? Tr("ما قدرت أرجع النسخة، وملف حفظك باقي مثل ما هو.", "The copy could not be restored. Your save is still as it was.") : bad > 0 ? Tr($"رجعت النسخة، بس {bad} ملف ما قدرت أرجعه.", $"The copy is back, but {bad} file(s) could not be restored.") : Tr($"رجع ملف حفظ {s.game}. شغّل اللعبة وتأكد.", $"{s.game}'s save is back. Start the game and check.")).ShowDialog(w);
            w.Close();
        };
        Look(owner, w);
        await w.ShowDialog(owner);
    }
}

/// a small message window (Oasis colors, our font)
public class GameFilesWindowMsg : Window
{
    public bool Ok;
    public GameFilesWindowMsg(string text, bool yesNo = false)
    {
        Title = "Oasis Play"; Width = 480; SizeToContent = SizeToContent.Height; WindowStartupLocation = WindowStartupLocation.CenterOwner; CanResize = false;
        FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft; FontFamily = Ui.Font; FontSize = 16; Background = SettingsView.ShPanel;
        var sp = new StackPanel { Margin = new Thickness(22, 18) }; Content = sp;
        sp.Children.Add(new TextBlock { Text = text, FontSize = 16, Foreground = White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; sp.Children.Add(row);
        var yes = Btn(yesNo ? Tr("نعم", "Yes") : Tr("تمام", "OK"), main: true); yes.Width = 110; yes.Click += (_, _) => { Ok = true; Close(); }; row.Children.Add(yes);
        if (yesNo) { var no = Btn(Tr("لا", "No")); no.Width = 110; no.Click += (_, _) => Close(); row.Children.Add(no); }
        Opened += (_, _) => { if (Owner is Window o) Look(o, this); };
        InAppDialog.Card(this, null);   // (in the games window: a card of it, no title bar)
    }
}
