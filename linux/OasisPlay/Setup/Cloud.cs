// Saves in the cloud through rclone (rclone.org, MIT): OneDrive, Google Drive, Dropbox, the same way on Windows and Linux.
//   <root>/Tools/rclone/rclone (+ rclone.conf, only this PC's sign-in, 0600); the cloud folder: <remote>:EmuSaves/<the save folder names of SaveBackup.Map>
//   SignIn:  "rclone config create" opens the browser once; Google Drive with the drive.file scope (only what Oasis Play puts there)
//   Test:    a test file uploaded, read back from the cloud, removed: the real proof the saves get there
//   BringIn: when Oasis Play opens, the newer saves from the cloud come down (another PC played)
//   Upload:  after each game, the saves changed since it started go up; UploadAll: everything newer (Settings "upload now")
//   Compare: the save files on this PC that the cloud does not have yet (or has older)
// Newer wins both ways; nothing is ever deleted in the cloud.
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
    static string Conf => Path.Combine(Dir, "rclone.conf");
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
            var a = rel["assets"]!.AsArray().First(x => ((string)x!["name"]!).EndsWith("-linux-amd64.zip"))!;
            Directory.CreateDirectory(Dir); var z = Path.Combine(Dir, "rclone.zip"); Net.Download((string)a["browser_download_url"]!, z);
            using (var zip = System.IO.Compression.ZipFile.OpenRead(z))
            {
                var e = zip.Entries.First(x => x.Name == "rclone"); System.IO.Compression.ZipFileExtensions.ExtractToFile(e, Exe, true);
            }
            File.Delete(z); File.SetUnixFileMode(Exe, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            Log($"rclone {rel["tag_name"]} downloaded");
            return true;
        }
        catch (Exception x) { Log("rclone download: " + x.Message); return false; }
    }

    /// rclone with our config; returns exit code, output, errors
    static (int code, string output, string error) Run(int timeoutMs, params string[] args)
    {
        var psi = new ProcessStartInfo(Exe) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        psi.ArgumentList.Add("--config"); psi.ArgumentList.Add(Conf);
        foreach (var f in new[] { "--contimeout", "15s", "--timeout", "60s", "--retries", "2", "--low-level-retries", "3" }) psi.ArgumentList.Add(f);   // no internet: it says so soon, it does not hang
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!; var o = p.StandardOutput.ReadToEndAsync(); var e = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeoutMs)) { try { p.Kill(true); } catch { } return (-1, "", "timed out"); }
        p.WaitForExit(); return (p.ExitCode, o.Result, e.Result);
    }
    static void Private() { try { if (File.Exists(Conf)) File.SetUnixFileMode(Conf, UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { } }   // the sign-in token: this user only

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

    /// the saves changed since a game started (or everything newer: since = null) go up
    public static int Upload(string kind, DateTime? since = null)
    {
        int n = 0, bad = 0;
        foreach (var (dir, name) in SaveBackup.Map())
        {
            var changed = LocalFiles(dir).Where(f => since == null || File.GetLastWriteTime(f) >= since.Value.AddSeconds(-10)).ToList(); if (changed.Count == 0) continue;
            var args = new List<string> { "copy", dir, $"{Root(kind)}/{name}", "--update" };
            if (since != null) { args.Add("--max-age"); args.Add($"{(int)(DateTime.Now - since.Value).TotalMinutes + 2}m"); args.Add("--no-traverse"); }   // only those files, without listing the cloud folder
            var r = Run(600000, args.ToArray()); if (r.code == 0) n += changed.Count; else { bad++; Log($"{kind} upload {name}: {Short(r.error)}"); }
        }
        Log($"cloud upload ({Name(kind)}): {n} files" + (bad > 0 ? $", {bad} folders failed" : ""));
        return bad == 0 ? n : -1;
    }

    /// newer saves from the cloud come down (another PC played): only the folders that have some
    public static int BringIn(string kind)
    {
        var cloud = List(kind); if (cloud == null) return -1;
        int n = 0;
        foreach (var (dir, name) in SaveBackup.MapWith(cloud.Keys.Select(k => k.Split('/')[0])))   // (two places can share one cloud folder, like Dolphin and RetroArch's Dolphin: both get it)
        {
            var newer = cloud.Where(c => c.Key.StartsWith(name + "/")).Count(c => { var p = Path.Combine(dir, c.Key[(name.Length + 1)..]); return !File.Exists(p) || File.GetLastWriteTimeUtc(p) < c.Value.time.AddSeconds(-1); });
            if (newer == 0) continue;
            var r = Run(600000, "copy", $"{Root(kind)}/{name}", dir, "--update"); if (r.code == 0) n += newer; else Log($"{kind} download {name}: {Short(r.error)}");
        }
        Log($"cloud download ({Name(kind)}): {n} newer files");
        return n;
    }
}
