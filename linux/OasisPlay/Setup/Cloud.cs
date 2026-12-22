// Saves in the cloud through rclone (rclone.org, MIT): OneDrive, Google Drive, Dropbox, the same way on Windows and Linux.
//   <root>/Tools/rclone/rclone (+ rclone.conf, only this PC's sign-in, 0600); the cloud folder: <remote>:EmuSaves/<the save folder names of SaveBackup.Map>
//   SignIn:  "rclone config create" opens the browser once; Google Drive with the drive.file scope (only what Oasis Play puts there)
//   Test:    a test file uploaded, read back from the cloud, removed: the real proof the saves get there
//   BringIn: when Oasis Play opens, the newer saves from the cloud come down (another PC played)
//   Upload:  after each game, the saves changed since it started go up; UploadAll: everything newer (Settings "upload now")
//   Compare: the save files on this PC that the cloud does not have yet (or has older)
//   FirstSync: this PC's first sync with this cloud (a new PC): the cloud's saves win (BringIn and Upload run it instead until it is done)
// Newer wins both ways after that; nothing is ever deleted in the cloud.
using System.Diagnostics;
using System.Text.Json.Nodes;

namespace OasisPlay.Setup;

public static class Cloud
{
    public static readonly string[] Kinds = { "OneDrive", "GoogleDrive", "Dropbox" };
    public static bool IsCloud(string kind) => Kinds.Contains(kind);
    static (string remote, string type, string[] extra) Remote(string kind) => kind switch
    {
        "OneDrive" => ("onedrive", "onedrive", Array.Empty<string>()),
        "GoogleDrive" => ("gdrive", "drive", GDriveApp.id == "" ? new[] { "scope=drive.file" } : new[] { "scope=drive.file", "client_id=" + GDriveApp.id, "client_secret=" + GDriveApp.secret }),   // only the files Oasis Play makes: it cannot see the rest of the person's Drive
        "Dropbox" => ("dropbox", "dropbox", Array.Empty<string>()),
        _ => throw new ArgumentException(kind)
    };
    /// Google Drive: Oasis Play's own Google app (rclone's shared one is out of Google's quota for everyone): Google Cloud project oasis-play-516417
    static readonly (string id, string secret) GDriveApp = ("973168761548-ta9r9i469plalp173gqrbkdu6umd2i19.apps.googleusercontent.com", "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");   // (a desktop app's secret is not secret: Google says so, it ships inside the program)
    public static string Name(string kind) => kind switch { "OneDrive" => "OneDrive", "GoogleDrive" => "Google Drive", _ => "Dropbox" };
    /// the install folder while the setup runs (root.txt is written later); else this PC's
    public static string? Base;
    static string Dir => Path.Combine(Base ?? Paths.Root, "Tools", "rclone");
    public static string Exe => Path.Combine(Dir, OperatingSystem.IsWindows() ? "rclone.exe" : "rclone");
    /// (tests: OASIS_RCLONE_CONF=<a config whose remote is a local folder>: nothing goes to the person's real cloud)
    static string Conf => Environment.GetEnvironmentVariable("OASIS_RCLONE_CONF") is { Length: > 0 } t ? t : Path.Combine(Dir, "rclone.conf");
    static void Log(string m) { try { File.AppendAllText(Path.Combine(Paths.Root, "Tools", "save-sync-log.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {m}\n"); } catch { } Ui.Log("cloud: " + m); }

    /// rclone itself: the newest Linux build from its GitHub releases, once
    static readonly object downloading = new();
    public static bool Ensure(Action<string>? say = null)
    {
        lock (downloading) return EnsureOnce(say);   // two checks at once: one download, the other waits for it
    }
    static bool EnsureOnce(Action<string>? say)
    {
        if (File.Exists(Exe)) return true;
        try
        {
            say?.Invoke(Tr("جاري تنزيل rclone…", "Downloading rclone…"));
            var rel = JsonNode.Parse(Net.GetString("https://api.github.com/repos/rclone/rclone/releases/latest"))!;
            var a = rel["assets"]!.AsArray().First(x => ((string)x!["name"]!).EndsWith(OperatingSystem.IsWindows() ? "-windows-amd64.zip" : "-linux-amd64.zip"))!;
            Directory.CreateDirectory(Dir); var z = Path.Combine(Dir, "rclone.zip"); Net.Download((string)a["browser_download_url"]!, z);
            using (var zip = System.IO.Compression.ZipFile.OpenRead(z))
            {
                var e = zip.Entries.First(x => x.Name == Path.GetFileName(Exe)); System.IO.Compression.ZipFileExtensions.ExtractToFile(e, Exe, true);
            }
            File.Delete(z); if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Exe, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            Log($"rclone {rel["tag_name"]} downloaded");
            return true;
        }
        catch (Exception x) { Log("rclone download: " + x.Message); return false; }
    }

    /// rclone with our config; returns exit code, output, errors
    static (int code, string output, string error) Run(int timeoutMs, params string[] args) => Run(timeoutMs, null, args);
    /// bytes: called with the bytes this copy moved so far (rclone's stats line each second), for the setup's progress
    static (int code, string output, string error) Run(int timeoutMs, Action<long>? bytes, params string[] args) => Run(timeoutMs, bytes, Slow, default, args);
    static readonly string[] Slow = { "--contimeout", "15s", "--timeout", "60s", "--retries", "2", "--low-level-retries", "3" };   // no internet: it says so soon, it does not hang
    /// a game waiting for its saves: no internet is known in seconds, not in a minute
    static readonly string[] Quick = { "--contimeout", "4s", "--timeout", "10s", "--retries", "1", "--low-level-retries", "1" };   // (offline: told in about 4 seconds)
    static (int code, string output, string error) Run(int timeoutMs, Action<long>? bytes, string[] net, CancellationToken stop, params string[] args)
    {
        var psi = new ProcessStartInfo(Exe) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };   // (Windows: no console over the games)
        psi.ArgumentList.Add("--config"); psi.ArgumentList.Add(Conf);
        foreach (var f in net) psi.ArgumentList.Add(f);
        if (bytes != null) foreach (var f in new[] { "--stats", "1s", "--stats-one-line", "--stats-log-level", "NOTICE" }) psi.ArgumentList.Add(f);
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = new Process { StartInfo = psi }; var err = new System.Text.StringBuilder();
        p.ErrorDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            var m = bytes == null ? null : System.Text.RegularExpressions.Regex.Match(e.Data, @"([\d.]+) ?([KMGT]?i?B) / [\d.]+ ?[KMGT]?i?B, \d+%");
            if (m is { Success: true }) { try { bytes!((long)(double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) * (m.Groups[2].Value[0] switch { 'K' => 1024.0, 'M' => 1048576.0, 'G' => 1073741824.0, 'T' => 1099511627776.0, _ => 1.0 }))); } catch { } }
            else lock (err) err.AppendLine(e.Data);
        };
        p.Start(); var o = p.StandardOutput.ReadToEndAsync(); p.BeginErrorReadLine();
        var until = DateTime.Now.AddMilliseconds(timeoutMs);
        while (!p.WaitForExit(200))
        {
            if (stop.IsCancellationRequested) { try { p.Kill(true); } catch { } return (-1, "", "stopped"); }
            if (DateTime.Now > until) { try { p.Kill(true); } catch { } return (-1, "", "timed out"); }
        }
        p.WaitForExit(); lock (err) return (p.ExitCode, o.Result, err.ToString());
    }
    /// the setup's status line while saves come down: "جاري جلب ملفات حفظك من OneDrive: 1.2 من 3.4 جيجا (35%)" (Installer sets it)
    public static Action<string>? Progress;
    static string Size(long b, bool ar) => b >= 1073741824 ? (b / 1073741824.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + (ar ? " جيجا" : " GB") : Math.Max(1, (int)Math.Ceiling(b / 1048576.0)) + (ar ? " ميجا" : " MB");
    static void Say(string kind, long done, long total)
    {
        if (Progress == null || total < 1048576) return; done = Math.Min(done, total); var pct = (int)(100 * done / total); var nm = Name(kind);
        Progress(Tr($"جاري جلب ملفات حفظك من {nm}: {Size(done, true)} من {Size(total, true)} ({pct}%)", $"Bringing your saves from {nm}: {Size(done, false)} of {Size(total, false)} ({pct}%)"));
    }
    static void Private() { try { if (!OperatingSystem.IsWindows() && File.Exists(Conf)) File.SetUnixFileMode(Conf, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { } }   // the sign-in token: this user only

    public static bool SignedIn(string kind)
    {
        if (!File.Exists(Conf)) return false;
        var (remote, _, _) = Remote(kind); var t = File.ReadAllText(Conf);
        var i = t.IndexOf($"[{remote}]"); if (i < 0) return false;
        var end = t.IndexOf("\n[", i + 1); var sec = end > 0 ? t[i..end] : t[i..];
        if (!System.Text.RegularExpressions.Regex.IsMatch(sec, @"(?m)^token = \S")) return false;
        // Google Drive signed in through rclone's own Google app (before 0.10): a new sign-in, through Oasis Play's
        return !(kind == "GoogleDrive" && GDriveApp.id != "" && !sec.Contains("client_id = " + GDriveApp.id));
    }
    /// the browser opens for the person to sign in; returns when rclone has the token (or after 10 minutes)
    public static bool SignIn(string kind)
    {
        if (!Ensure()) return false;
        var (remote, type, extra) = Remote(kind);
        Run(30000, "config", "delete", remote);   // a new sign-in replaces the old one
        var r = Run(600000, new[] { "config", "create", remote, type }.Concat(extra).ToArray());
        Private();
        if (kind == "OneDrive" && SignedIn(kind)) SetOneDriveDrive();
        Log($"{kind} sign-in: " + (SignedIn(kind) ? "ok" : $"not done ({r.code}) {r.error.Trim().Split('\n').LastOrDefault()}"));
        return SignedIn(kind);
    }
    /// OneDrive: rclone also needs which drive (it asks that after the sign-in, and nobody is there to answer):
    /// the person's own drive from Microsoft Graph with the new sign-in, written into rclone.conf
    public static bool SetOneDriveDrive()
    {
        try
        {
            var t = File.ReadAllText(Conf); var i = t.IndexOf("[onedrive]"); if (i < 0) return false;
            var end = t.IndexOf("\n[", i + 1); var sec = end > 0 ? t[i..end] : t[i..];
            if (System.Text.RegularExpressions.Regex.IsMatch(sec, @"(?m)^drive_id = \S")) return true;
            var m = System.Text.RegularExpressions.Regex.Match(sec, @"(?m)^token = (.+)$"); if (!m.Success) return false;
            var token = (string)JsonNode.Parse(m.Groups[1].Value.Trim())!["access_token"]!;
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            var d = JsonNode.Parse(http.GetStringAsync("https://graph.microsoft.com/v1.0/me/drive").Result)!;
            t = t.Insert(i + "[onedrive]".Length, $"\ndrive_id = {d["id"]}\ndrive_type = {d["driveType"]}");
            File.WriteAllText(Conf, t); Private(); Log($"OneDrive drive: {d["driveType"]}"); return true;
        }
        catch (Exception x) { Log("OneDrive drive: " + x.Message); return false; }
    }
    public static void SignOut(string kind) { var (remote, _, _) = Remote(kind); if (File.Exists(Exe)) Run(30000, "config", "delete", remote); }
    static string Root(string kind) => Remote(kind).remote + ":EmuSaves";

    /// a test file up, read back from the cloud, removed: (ok, what went wrong)
    public static (bool ok, string error) Test(string kind)
    {
        var v = Guid.NewGuid().ToString("N"); var name = $"oasis-check-{v[..8]}.txt"; var f = Path.Combine(Path.GetTempPath(), name); File.WriteAllText(f, v);   // its own name: two checks at once do not meet
        try
        {
            var up = Run(120000, "copyto", f, Root(kind) + "/" + name); if (up.code != 0) { Log($"{kind} test upload: {Short(up.error)}"); return (false, Short(up.error)); }
            var back = Run(120000, "cat", Root(kind) + "/" + name); if (back.code != 0) { Log($"{kind} test read: {Short(back.error)}"); return (false, Short(back.error)); }
            Run(60000, "deletefile", Root(kind) + "/" + name);
            Run(60000, "delete", Root(kind), "--include", "oasis-check-*.txt", "--max-depth", "1", "--min-age", "10m");   // test files a check left when it was stopped halfway
            return back.output.Trim() == v ? (true, "") : (false, "the file read back is not the same");
        }
        finally { File.Delete(f); }
    }
    static string Short(string e) => e.Trim().Split('\n').LastOrDefault()?.Trim() ?? "";

    /// every save file in the cloud: "<folder name>/<path>" -> (size, time)
    public static Dictionary<string, (long size, DateTime time)>? List(string kind)
    {
        // (--checkers 32: the folders listed side by side; one by one OneDrive took 25-33 s each time the games opened, this way 12-14 s)
        var r = Run(300000, "lsjson", "-R", "--files-only", "--checkers", "32", Root(kind)); if (r.code == 3) return new();   // no EmuSaves yet (a new cloud): nothing there
        if (r.code != 0) { Log($"{kind} list: {Short(r.error)}"); return null; }
        var d = new Dictionary<string, (long, DateTime)>();
        foreach (var e in JsonNode.Parse(r.output)!.AsArray()) d[(string)e!["Path"]!] = ((long)e["Size"]!, DateTime.Parse((string)e["ModTime"]!).ToUniversalTime());
        return d;
    }
    /// one folder's files in the cloud (keys "<name>/<path>", like List)
    static Dictionary<string, (long size, DateTime time)>? ListDir(string kind, string name)
    {
        var r = Run(120000, "lsjson", "-R", "--files-only", $"{Root(kind)}/{name}"); if (r.code == 3) return new();
        if (r.code != 0) { Log($"{kind} list {name}: {Short(r.error)}"); return null; }
        var d = new Dictionary<string, (long, DateTime)>();
        foreach (var e in JsonNode.Parse(r.output)!.AsArray()) d[name + "/" + (string)e!["Path"]!] = ((long)e["Size"]!, DateTime.Parse((string)e["ModTime"]!).ToUniversalTime());
        return d;
    }
    static IEnumerable<string> LocalFiles(string dir) => Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 }) : Enumerable.Empty<string>();

    /// the save files on this PC that the cloud does not have yet, or has older (1 s of clock difference allowed)
    public static (int all, List<string> missing)? Compare(string kind)
    {
        var cloud = List(kind); if (cloud == null) return null;
        int all = 0; var missing = new List<string>();
        foreach (var (dir, name) in SaveBackup.Map())
            foreach (var f in LocalFiles(dir))
            {
                all++; var k = name + "/" + Path.GetRelativePath(dir, f).Replace('\\', '/');
                if (!cloud.TryGetValue(k, out var c) || c.time < File.GetLastWriteTimeUtc(f).AddSeconds(-1)) missing.Add(k);
            }
        return (all, missing);
    }

    // ---- the first sync of this PC with this cloud (a new PC, or one that moves to it): the cloud's saves win.
    // "Newer wins" is not safe then: the setup makes empty save files itself (the PS2 memory card...), newer than the real ones in the cloud,
    // and they would go up over them. So: every save the cloud has comes down; a file of this PC with the same name that is not the same
    // (or a folder where the cloud has a file, or the other way round) goes to Backups/Saves/before-cloud-<time> first; then only what the
    // cloud does not have goes up. Done once per cloud: Tools/cloud-first-sync.txt (the same as Windows' cloud-sync.ps1).
    static string ToolsDir => Path.Combine(Base ?? Paths.Root, "Tools");
    static string FirstFile => Path.Combine(ToolsDir, "cloud-first-sync.txt");
    public record FirstResult(string Kind, int Down, int Kept, int Up, string Backup);
    /// this install's first sync, for the setup's last page
    public static FirstResult? LastFirst;
    public static bool FirstSyncDone(string kind)
    {
        try { if (File.Exists(FirstFile) && File.ReadAllLines(FirstFile).Contains(kind)) return true; } catch { }
        // a PC that already synced with this cloud before 0.21 (its log says so): not a first sync, its newer saves must still go up
        bool was = false; try { was = File.ReadLines(Path.Combine(ToolsDir, "save-sync-log.txt")).Any(l => l.Contains($"cloud upload ({Name(kind)})") || l.Contains($"cloud download ({Name(kind)})")); } catch { }
        if (was) try { Directory.CreateDirectory(ToolsDir); File.AppendAllText(FirstFile, kind + "\n"); } catch { }
        return was;
    }
    public static FirstResult? FirstSync(string kind)
    {
        var cloud = List(kind); if (cloud == null) { Log($"first sync ({Name(kind)}): could not list the cloud, tried again next time"); return null; }
        var map0 = SaveBackup.MapWith(cloud.Keys.Select(k => k.Split('/')[0])); var names = map0.Select(m => m.name).ToHashSet();
        long total = cloud.Where(c => names.Contains(c.Key.Split('/')[0])).Sum(c => c.Value.size), done = 0; Say(kind, 0, total);
        int down = 0, kept = 0, up = 0; var bk = Path.Combine(Base ?? Paths.Root, "Backups", "Saves", $"before-cloud-{DateTime.Now:yyyy-MM-dd-HHmm}");
        void Aside(string p, string name, string sub)
        {
            if (Directory.Exists(p) && !Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories).Any()) { Directory.Delete(p, true); return; }   // (the folder card the settings guard made)
            SaveDrive.Move(p, Path.Combine(bk, name, sub)); kept++;   // (a save folder can be on the games' drive: another one than Backups)
        }
        foreach (var (dir, name) in map0)
        {
            var theirs = cloud.Keys.Where(k => k.StartsWith(name + "/")).ToList(); if (theirs.Count == 0) continue;
            // a folder of this PC where the cloud has a file of that name, or the other way round (a PS2 folder card where the cloud has a card file)
            foreach (var top in theirs.Select(k => k[(name.Length + 1)..].Split('/')[0]).Distinct())
            {
                var p = Path.Combine(dir, top); bool cloudFile = cloud.ContainsKey(name + "/" + top);
                if ((cloudFile && Directory.Exists(p)) || (!cloudFile && File.Exists(p))) Aside(p, name, top);
            }
            foreach (var k in theirs)
            {
                var sub = k[(name.Length + 1)..]; var p = Path.Combine(dir, sub);
                if (Directory.Exists(p) || (File.Exists(p) && (new FileInfo(p).Length != cloud[k].size || Math.Abs((File.GetLastWriteTimeUtc(p) - cloud[k].time).TotalSeconds) > 2))) Aside(p, name, sub);
            }
            Directory.CreateDirectory(dir);
            var before = done; var r = Run(3600000, b => Say(kind, before + b, total), "copy", $"{Root(kind)}/{name}", dir); if (r.code == 0) down += theirs.Count; else { Log($"first sync {name} down: {Short(r.error)}"); return null; }
            done += theirs.Sum(k => cloud[k].size); Say(kind, done, total);
        }
        foreach (var (dir, name) in SaveBackup.Map())
        {
            var mine = LocalFiles(dir).Count(f => !cloud.ContainsKey(name + "/" + Path.GetRelativePath(dir, f).Replace('\\', '/'))); if (mine == 0) continue;
            var r = Run(600000, "copy", dir, $"{Root(kind)}/{name}", "--ignore-existing"); if (r.code == 0) up += mine; else Log($"first sync {name} up: {Short(r.error)}");
        }
        // every save is the same here and in the cloud now: their times noted (a later change on both sides is a conflict)
        var st = SaveConflicts.Load(); foreach (var (dir, _) in map0) foreach (var f in LocalFiles(dir)) SaveConflicts.Synced(st, f); SaveConflicts.Save(st);
        try { Directory.CreateDirectory(ToolsDir); File.AppendAllText(FirstFile, kind + "\n"); } catch { }
        Log($"first sync ({Name(kind)}): {down} files down from the cloud, {kept} of this PC's kept aside" + (kept > 0 ? " in " + bk : "") + $", {up} only this PC had went up");
        return LastFirst = new(kind, down, kept, up, kept > 0 ? bk : "");
    }
    /// the setup's last page: what this install's first sync did
    public static string? FirstText()
    {
        if (LastFirst is not { } f) return null; var nm = Name(f.Kind);
        if (f.Down > 0)
            return Tr($"☁ نزلت ملفات حفظك من {nm} لهالجهاز ({f.Down} ملف).", $"☁ Your saves came down from {nm} to this PC ({f.Down} files).")
                + (f.Kept > 0 ? " " + Tr("وملفات حفظ هالجهاز اللي كانت بنفس الأسماء ما انمسحت، انحفظت في مجلد Backups.", "This PC's saves with the same names were not deleted: they are in the Backups folder.") : "")
                + (f.Up > 0 ? " " + Tr($"و {f.Up} ملف كان في هالجهاز بس، ارتفع للسحابة.", $"{f.Up} files only this PC had went up to the cloud.") : "");
        if (f.Up > 0) return Tr($"☁ {nm} كان فاضي، فارتفعت له ملفات حفظ هالجهاز ({f.Up} ملف).", $"☁ {nm} was empty, so this PC's saves went up to it ({f.Up} files).");
        return Tr($"☁ {nm} جاهز، وأول ما تلعب بترتفع ملفات حفظك له.", $"☁ {nm} is ready: your saves go up to it as soon as you play.");
    }

    /// the saves changed since a game started (or everything newer: since = null) go up
    /// (this PC's first sync with this cloud instead, until it has had it)
    /// skip: a cloud folder left for later (a game is playing on it: SaveSync.cs)
    public static int Upload(string kind, DateTime? since = null, Func<string, bool>? skip = null)
    {
        if (!FirstSyncDone(kind)) return FirstSync(kind)?.Up ?? -1;
        int n = 0, bad = 0; var st = SaveConflicts.Load(); Dictionary<string, (long size, DateTime time)>? all = null; bool listed = false;
        foreach (var (dir, name) in SaveBackup.Map())
        {
            if (skip?.Invoke(name) == true) continue;
            var changed = LocalFiles(dir).Where(f => since == null || File.GetLastWriteTime(f) >= since.Value.AddSeconds(-10)).ToList(); if (changed.Count == 0) continue;
            // the cloud's times: a copy another device put there after the last sync, that ours (newer) is about to replace, is kept first
            // (after a game: only its folders, one by one; when the games open, every folder changed: the whole cloud once, 12-14 s)
            Dictionary<string, (long size, DateTime time)>? cl; if (since != null) cl = ListDir(kind, name); else { if (!listed) { listed = true; all = List(kind); } cl = all; }
            var keys = changed.ToDictionary(f => f, f => name + "/" + Path.GetRelativePath(dir, f).Replace('\\', '/'));
            if (cl != null)
                foreach (var (f, k) in keys)
                    if (cl.TryGetValue(k, out var c) && File.GetLastWriteTimeUtc(f) > c.time.AddSeconds(1) && SaveConflicts.ChangedThere(st, f, c.time) && SaveConflicts.ChangedHere(st, f))
                    {
                        var tmp = Path.Combine(Path.GetTempPath(), $"oasis-conflict-{Guid.NewGuid():N}.tmp");
                        var r0 = Run(300000, "copyto", $"{Root(kind)}/{k}", tmp); if (r0.code == 0) SaveConflicts.Keep(k, tmp, "there"); else Log($"{kind} conflict copy {k}: {Short(r0.error)}");
                        try { File.Delete(tmp); } catch { }
                    }
            var args = new List<string> { "copy", dir, $"{Root(kind)}/{name}", "--update" };
            if (since != null) { args.Add("--max-age"); args.Add($"{(int)(DateTime.Now - since.Value).TotalMinutes + 2}m"); args.Add("--no-traverse"); }   // only those files, without listing the cloud folder
            var r = Run(600000, args.ToArray());
            if (r.code == 0)
            {
                n += changed.Count;
                // the same here and there now (not when the cloud's was newer: --update left it there, and it comes down next time)
                if (cl != null) foreach (var (f, k) in keys) if (!cl.TryGetValue(k, out var c) || File.GetLastWriteTimeUtc(f) >= c.time.AddSeconds(-1)) SaveConflicts.Synced(st, f);
            }
            else { bad++; Log($"{kind} upload {name}: {Short(r.error)}"); }
        }
        SaveConflicts.Save(st);
        Log($"cloud upload ({Name(kind)}): {n} files" + (bad > 0 ? $", {bad} folders failed" : ""));
        return bad == 0 ? n : -1;
    }

    /// a folder of this PC where the cloud has a file of the same name, or the other way round: the copy down can never put the cloud's
    /// there (rclone: "Access is denied" at every sync). The PS2 card: the settings guard makes an empty folder card on a new PC, a PC
    /// that synced before the first sync existed (0.21) kept it, and the main PC's card file never came down. An empty folder: removed;
    /// one with files, or a file: kept in Backups/Saves/before-cloud-<time> (as the first sync does). keys: the cloud's files of this folder.
    static void Clash(string dir, string name, IEnumerable<string> keys, Func<string, bool> cloudHas)
    {
        foreach (var top in keys.Select(k => k[(name.Length + 1)..].Split('/')[0]).Distinct())
        {
            var p = Path.Combine(dir, top); bool cloudFile = cloudHas(name + "/" + top);
            if (!(cloudFile && Directory.Exists(p)) && !(!cloudFile && File.Exists(p))) continue;
            try
            {
                if (Directory.Exists(p) && !Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories).Any()) { Directory.Delete(p, true); Log($"{name}/{top}: an empty folder here where the cloud has a file: removed"); continue; }
                var to = Path.Combine(Base ?? Paths.Root, "Backups", "Saves", $"before-cloud-{DateTime.Now:yyyy-MM-dd-HHmm}", name, top);
                SaveDrive.Move(p, to); SaveConflicts.Tell(SaveConflicts.SaveName(name + "/" + top), "moved");
                Log($"{name}/{top}: a {(cloudFile ? "folder" : "file")} here where the cloud has a {(cloudFile ? "file" : "folder")}: kept in {to}");
            }
            catch (Exception e) { Log($"{name}/{top}: could not move it aside: {e.Message}"); }
        }
    }

    /// newer saves from the cloud come down (another PC played): only the folders that have some.
    /// skip: asked just before a folder would come down: true leaves it (a game is playing on it, or it was just fetched for one: SaveSync.cs);
    /// done: each folder that is up to date now (nothing newer there, or it came down)
    public static int BringIn(string kind, Func<string, bool>? skip = null, Action<string>? done = null)
    {
        if (!FirstSyncDone(kind)) return FirstSync(kind)?.Down ?? -1;
        var cloud = List(kind); if (cloud == null) return -1;
        int n = 0; var st = SaveConflicts.Load();
        // (two places can share one cloud folder, like Dolphin and RetroArch's Dolphin: both get it)
        var todo = new List<(string dir, string name, List<KeyValuePair<string, (long size, DateTime time)>> newer)>();
        foreach (var (dir, name) in SaveBackup.MapWith(cloud.Keys.Select(k => k.Split('/')[0])))
        {
            var newer = new List<KeyValuePair<string, (long size, DateTime time)>>();
            foreach (var c in cloud.Where(c => c.Key.StartsWith(name + "/")))
            {
                var p = Path.Combine(dir, c.Key[(name.Length + 1)..]);
                if (!File.Exists(p) || File.GetLastWriteTimeUtc(p) < c.Value.time.AddSeconds(-1)) newer.Add(c);
                else if (!SaveConflicts.Noted(st, p) && Math.Abs((File.GetLastWriteTimeUtc(p) - c.Value.time).TotalSeconds) <= 2) SaveConflicts.Synced(st, p);   // the same on both: its time noted
            }
            if (newer.Count > 0) todo.Add((dir, name, newer));
        }
        if (done != null) foreach (var (_, name) in SaveBackup.Map().Where(m => !todo.Any(t => t.name == m.name))) done(name);   // (nothing newer there)
        long total = todo.Sum(t => t.newer.Sum(c => c.Value.size)), moved = 0; int left = 0;
        foreach (var (dir, name, newer) in todo)
        {
            if (skip?.Invoke(name) == true) { left++; continue; }
            // this PC changed one too since the last sync (played offline): its copy is kept before the newer one comes over it
            foreach (var c in newer) { var p = Path.Combine(dir, c.Key[(name.Length + 1)..]); if (SaveConflicts.ChangedHere(st, p)) SaveConflicts.Keep(c.Key, p, "here"); }
            Clash(dir, name, newer.Select(c => c.Key), cloud.ContainsKey);
            var before = moved; var r = Run(1800000, b => Say(kind, before + b, total), "copy", $"{Root(kind)}/{name}", dir, "--update");
            if (r.code == 0) { n += newer.Count; foreach (var c in newer) SaveConflicts.Synced(st, Path.Combine(dir, c.Key[(name.Length + 1)..])); } else Log($"{kind} download {name}: {Short(r.error)}");
            done?.Invoke(name);   // (a folder shared by two places: told once per place, harmless)
            moved += newer.Sum(c => c.Value.size); Say(kind, moved, total);
        }
        if (left > 0) Log($"cloud download: {left} folders left for later (a game is using them, or they were just brought in for it)");
        SaveConflicts.Save(st);
        Log($"cloud download ({Name(kind)}): {n} newer files");
        return n;
    }

    /// one game's saves before it starts (SaveSync.cs): only its emulator's cloud folders are listed (sub: only that part of one, "" all
    /// of it), and only the files newer there come down, with the same "both changed" care as BringIn. Quick to give up: past timeoutMs,
    /// or stop, or no internet: -1 (the game starts with what this PC has). Else the files that came down.
    public static int BringInFor(string kind, List<(string dir, string name, string sub)> specs, int timeoutMs, CancellationToken stop)
    {
        if (specs.Count == 0) return 0;
        var until = DateTime.Now.AddMilliseconds(timeoutMs);
        int Left() => Math.Max(500, (int)(until - DateTime.Now).TotalMilliseconds);
        static string Glob(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"[\\\[\]{}*?]", m => "\\" + m.Value);
        var args = new List<string> { "lsjson", "-R", "--files-only", "--checkers", "32", Root(kind) };
        foreach (var inc in specs.Select(s => "/" + Glob(s.name) + "/" + (s.sub == "" ? "" : Glob(s.sub) + "/") + "**").Distinct()) { args.Add("--include"); args.Add(inc); }
        var r = Run(Left(), null, Quick, stop, args.ToArray()); if (r.code == 3) return 0;   // (no EmuSaves yet)
        if (r.code != 0) { Log($"{kind} list for a game: {Short(r.error)}"); return -1; }
        var cloud = new Dictionary<string, (long size, DateTime time)>();
        foreach (var e in JsonNode.Parse(r.output)!.AsArray()) cloud[(string)e!["Path"]!] = ((long)e["Size"]!, DateTime.Parse((string)e["ModTime"]!).ToUniversalTime());
        var st = SaveConflicts.Load(); int n = 0;
        try
        {
            foreach (var (dir, name, sub) in specs)   // (two places can share one cloud folder, like Dolphin and RetroArch's Dolphin: both get it)
            {
                var pre = name + "/" + (sub == "" ? "" : sub + "/"); var newer = new List<string>();
                foreach (var c in cloud.Where(c => c.Key.StartsWith(pre)))
                {
                    var p = Path.Combine(dir, c.Key[(name.Length + 1)..]);
                    if (!File.Exists(p) || File.GetLastWriteTimeUtc(p) < c.Value.time.AddSeconds(-1)) newer.Add(c.Key);
                    else if (!SaveConflicts.Noted(st, p) && Math.Abs((File.GetLastWriteTimeUtc(p) - c.Value.time).TotalSeconds) <= 2) SaveConflicts.Synced(st, p);
                }
                if (newer.Count == 0) continue;
                foreach (var k in newer) { var p = Path.Combine(dir, k[(name.Length + 1)..]); if (SaveConflicts.ChangedHere(st, p)) SaveConflicts.Keep(k, p, "here"); }
                Clash(dir, name, newer, cloud.ContainsKey);
                // only those files, without listing the folder again
                var list = Path.Combine(Path.GetTempPath(), $"oasis-files-{Guid.NewGuid():N}.txt");
                File.WriteAllLines(list, newer.Select(k => k[(name.Length + 1)..]));
                try
                {
                    Directory.CreateDirectory(dir);
                    var c = Run(Left(), null, Quick, stop, "copy", $"{Root(kind)}/{name}", dir, "--files-from-raw", list, "--no-traverse", "--update");
                    if (c.code != 0) { Log($"{kind} download for a game {name}: {Short(c.error)}"); return -1; }
                }
                finally { try { File.Delete(list); } catch { } }
                n += newer.Count; foreach (var k in newer) SaveConflicts.Synced(st, Path.Combine(dir, k[(name.Length + 1)..]));
            }
        }
        finally { SaveConflicts.Save(st); }
        Log($"cloud download for a game ({Name(kind)}): {n} newer files in {string.Join(", ", specs.Select(s => s.name + (s.sub == "" ? "" : "/" + s.sub)).Distinct())}");
        return n;
    }
}
