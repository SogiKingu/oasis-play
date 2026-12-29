// The emulators' new versions (Update-Emulators.ps1 on Windows): the same official sources and the same choice of build
// (PCSX2 and Cemu: their newest builds, the others: their releases). Dolphin and RetroArch come from Flathub, which updates them itself;
// RetroArch's cores do not, so they are looked at here (Cores): the arcade's learns new games every week.
// When, the same as on Windows (EmuStage.cs; the owner, 2026-12-29: one experience on both):
//   Run (behind the games, Library/StartSteps.cs): what was downloaded before goes in, then a look at the sources (at most every 20
//   minutes), a newer AppImage or core downloaded into <root>/Updates/emulators, and in while that emulator is closed: at once, or as soon
//   as it closes, or at the next start. A game whose emulator is being put in waits for it (EmuStage.Busy, a moment: a file is moved).
//   A new PCSX2 that does not open the spots kept here waits (Held, Ps2Spot.cs).
//   Not here: the 8-second start check of Windows (the emulator would open over the games; an AppImage is one whole file, checked by its size).
// Versions: Tools/emulator-versions.json (the setup writes it too). Tests: OASIS_EMU_FAKE, as in EmuStage.cs (<name>.json, core-<core>.json).
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class EmuUpdate
{
    static readonly Dictionary<string, (string repo, bool pre, string asset, bool idFromAsset)> Sources = new()
    {
        ["DuckStation"] = ("stenzek/duckstation", false, "^DuckStation-x64\\.AppImage$", true),   // one "latest" release, replaced in place: its file's date is the version
        ["PCSX2"] = ("PCSX2/pcsx2", true, "linux-appimage-x64-Qt\\.AppImage$", false),
        ["RPCS3"] = ("RPCS3/rpcs3-binaries-linux", false, "_linux64\\.AppImage$", false),
        ["Cemu"] = ("cemu-project/Cemu", true, "-x86_64\\.AppImage$", false),
        ["Lichii"] = ("zortos293/Lichii", false, "^lichii-linux-x86_64(-pgo)?\\.AppImage$", false),   // -pgo: the faster build, picked first
        ["xemu"] = ("xemu-project/xemu", false, "^xemu-[\\d.]+-x86_64\\.AppImage$", false),
        ["Xenia"] = ("xenia-canary/xenia-canary", false, "^xenia_canary_linux\\.AppImage$", false),
        ["Vita3K"] = ("Vita3K/Vita3K-builds", false, "^Vita3K-x86_64\\.AppImage$", false),
        // other emulators for one game (Game files: "Emulator"): only once a game is switched to one (UpdateNow puts it in), then updated like the rest
        ["Fritchii"] = ("Frizti/Fritchii", false, "-Linux-x86_64\\.AppImage$", false),
        ["PPSSPP"] = ("hrydgard/ppsspp", false, "-anylinux-x86_64\\.AppImage$", false),
        ["melonDS"] = ("melonDS-emu/melonDS", false, "-appimage-x86_64\\.zip$", false),   // the AppImage comes in a zip
        ["Flycast"] = ("flyinghead/flycast", false, "^flycast-x86_64-.*\\.AppImage$", false),
        // (ES-DE is not updated any more: since 0.23 the games open in Oasis Play's own game browser)
    };
    static string Target(string name) => Path.Combine(Paths.Root, "Emulators", name + ".AppImage");
    static bool EsDeOpen() => OperatingSystem.IsWindows() ? GameList.EsDeOpen() : Directory.GetDirectories("/proc").Any(d => { try { return File.ReadAllText(Path.Combine(d, "comm")).Trim().ToLowerInvariant().StartsWith("es-de"); } catch { return false; } });
    public static bool Has(string name) => Sources.ContainsKey(name);
    /// another emulator for one game: put in the first time a game is switched to it
    public static bool Optional(string name) => name is "Fritchii" or "PPSSPP" or "melonDS" or "Flycast";
    static string Tools => Path.Combine(Paths.Root, "Tools");
    static string VerFile => Path.Combine(Tools, "emulator-versions.json");
    static string Stage => Path.Combine(Paths.Root, "Updates", "emulators");
    static void Log(string m) { try { File.AppendAllText(Path.Combine(Tools, "emulator-update.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {m}\n"); } catch { } Ui.Log("emulators: " + m); }

    static string? Fake => Environment.GetEnvironmentVariable("OASIS_EMU_FAKE") is { Length: > 0 } f ? f : null;
    static (string id, string url)? Faked(string what)
    {
        if (Fake is not { } d) return null; var j = JsonNode.Parse(File.ReadAllText(Path.Combine(d, what + ".json")))!;
        return ((string)j["id"]!, Path.Combine(d, (string)j["file"]!));
    }
    static void Get(string url, string to)
    {
        if (Fake == null) { Net.Download(url, to); return; }
        if (int.TryParse(Environment.GetEnvironmentVariable("OASIS_EMU_FAKE_MS"), out var ms)) Thread.Sleep(ms); File.Copy(url, to, true);
    }
    /// the newest build of an emulator: its version and download address
    public static (string id, string url) Newest(string name)
    {
        if (Faked(name) is { } fk) return fk;
        var (repo, pre, asset, idFromAsset) = Sources[name];
        var j = JsonNode.Parse(Net.GetString($"https://api.github.com/repos/{repo}/releases" + (pre ? "?per_page=1" : "/latest")))!;
        var rel = pre ? j.AsArray()[0]! : j;
        // the faster build first when there is one (Lichii's -pgo: the same program, tuned with a profile of a game being played)
        var a = rel["assets"]!.AsArray().Where(x => Regex.IsMatch((string)x!["name"]!, asset)).OrderBy(x => ((string)x!["name"]!).Contains("-pgo") ? 0 : 1).First()!;
        return (idFromAsset ? (string)a["updated_at"]! : (string)rel["tag_name"]!, (string)a["browser_download_url"]!);
    }
    /// a download into the AppImage file "to": an AppImage as it is, a zip by the AppImage inside it (melonDS)
    static void Fetch(string url, string to)
    {
        if (!url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) { Get(url, to + ".part"); File.Move(to + ".part", to, true); return; }
        var z = to + ".zip"; Get(url, z);
        try
        {
            using var za = System.IO.Compression.ZipFile.OpenRead(z);
            var e = za.Entries.FirstOrDefault(x => x.Name.EndsWith(".AppImage", StringComparison.OrdinalIgnoreCase)) ?? throw new Exception("no AppImage in " + Path.GetFileName(url));
            System.IO.Compression.ZipFileExtensions.ExtractToFile(e, to, true);
        }
        finally { try { File.Delete(z); } catch { } }
    }
    static JsonObject Versions() { try { return JsonNode.Parse(File.ReadAllText(VerFile))!.AsObject(); } catch { return new(); } }

    // ---------------- RetroArch's cores: the newest nightly of each one this PC chose, known by its size (as on Windows, EmuStage.cs)
    static string CoreFile(string c) => Path.Combine(Paths.RetroArchDir, "cores", c + "_libretro.so");
    public static string CoreUrl(string c) => $"https://buildbot.libretro.com/nightly/linux/x86_64/latest/{c}_libretro.so.zip";
    static readonly object file = new();
    static void Save(string key, string id)
    {
        lock (file) { var have = Versions(); have[key] = id; File.WriteAllText(VerFile, have.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true })); }
    }
    /// one at a time for one emulator: the start's look, a press in Settings, "Check and fix"
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, object> gates = new();
    static object Gate(string name) => gates.GetOrAdd(name, _ => new object());

    /// only what this PC chose in the setup (Tools/installed.json), one deleted by hand too (it comes back); the ones for one game: once they are here
    static (List<string> emus, List<string> cores) Mine()
    {
        JsonNode? sel = null; try { sel = JsonNode.Parse(File.ReadAllText(Path.Combine(Tools, "installed.json"))); } catch { }
        HashSet<string?> Of(string k) => (sel?[k] as JsonArray)?.Select(x => (string?)x).ToHashSet() ?? new();
        var picked = Of("emulators");
        return (Sources.Keys.Where(n => File.Exists(Target(n)) || !Optional(n) && picked.Contains(n)).ToList(),
            Directory.Exists(Path.Combine(Paths.RetroArchDir, "cores")) ? Of("cores").Where(c => c != null).Select(c => c!).ToList() : new());
    }

    /// the whole job, behind the games (it returns when nothing is left to put in, or Oasis Play closes)
    public static void Run(Action<string> notify)
    {
        try
        {
            ApplyFree();
            Check(notify);
            // what is downloaded and waits for its emulator to close: looked at again every few seconds
            while (Pending().Count > 0) { Thread.Sleep(4000); ApplyFree(); }
        }
        catch (Exception e) { Log("background: " + e.Message); }
    }

    static void Check(Action<string> notify)
    {
        var stamp = Path.Combine(Tools, "emulators-checked.txt");
        if (File.Exists(stamp) && (DateTime.Now - File.GetLastWriteTime(stamp)).TotalMinutes is >= 0 and < 20) { Ui.Log("emulators: looked at less than 20 minutes ago"); return; }
        if (Fake == null)
            try { using var h = new HttpClient { Timeout = TimeSpan.FromSeconds(5) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("OasisPlay"); h.Send(new HttpRequestMessage(HttpMethod.Head, "https://api.github.com")); }
            catch { Ui.Log("emulators: no internet: not looked at"); return; }
        var (emus, cores) = Mine(); bool told = false;
        void Tell() { if (told) return; told = true; notify(Tr("تحديثات المحاكيات تتحمّل في الخلفية: العب عادي، وكل محاكي يتحدّث وهو مقفول", "Emulator updates are downloading in the background: play as usual, each emulator is updated while it is closed")); }
        foreach (var name in emus)
            lock (Gate(name))
                try
                {
                    if (name == "PCSX2" && Held()) { Log("PCSX2: the new version waits, the spots kept here do not open in it"); continue; }
                    if (Fake is { } fd && !File.Exists(Path.Combine(fd, name + ".json"))) continue;
                    var (id, url) = Newest(name); var have = (string?)Versions()[name];
                    if (have == id && File.Exists(Target(name))) continue;   // (its file deleted by hand: not "up to date", it comes back)
                    var idFile = Path.Combine(Stage, name + ".txt"); if (File.Exists(idFile) && File.ReadAllText(idFile).Trim() == id) continue;   // downloaded already: it waits to go in
                    Tell(); Directory.CreateDirectory(Stage); try { File.Delete(idFile); } catch { }
                    Fetch(url, Path.Combine(Stage, name + ".AppImage")); File.WriteAllText(idFile, id);
                    Log($"{name} {id} downloaded (have {have}): it goes in while {name} is closed");
                    ApplyFree();   // (closed now: at once)
                }
                catch (Exception x) { Log($"{name}: {x.Message}"); try { File.Delete(Path.Combine(Stage, name + ".AppImage.part")); } catch { } }
        try { Cores(cores, Tell); } catch (Exception x) { Log("cores: " + x.Message); }
        ApplyFree();
        Directory.CreateDirectory(Tools); File.WriteAllText(stamp, DateTime.Now.ToString("s"));
    }
    static void Cores(List<string> mine, Action tell)
    {
        if (mine.Count == 0) return;
        using var h = new HttpClient { Timeout = TimeSpan.FromSeconds(20) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("OasisPlay");
        foreach (var c in mine)
            lock (Gate("core:" + c))
                try
                {
                    string id, url; DateTimeOffset? made = null; var have = (string?)Versions()["core:" + c]; bool here = File.Exists(CoreFile(c));
                    if (Fake is { } fd) { if (!File.Exists(Path.Combine(fd, $"core-{c}.json"))) continue; (id, url) = Faked("core-" + c)!.Value; }
                    else
                    {
                        url = CoreUrl(c); using var r = h.Send(new HttpRequestMessage(HttpMethod.Head, url)); r.EnsureSuccessStatusCode();
                        id = "size:" + r.Content.Headers.ContentLength; made = r.Content.Headers.LastModified;
                    }
                    if (have == id && here) continue;
                    // the setup's own, not written down: its file has the day it was built (the zip keeps it, in the server's own hours)
                    if (have == null && here && made is { } m && File.GetLastWriteTimeUtc(CoreFile(c)) > m.UtcDateTime.AddHours(-14)) { Save("core:" + c, id); continue; }
                    var idFile = Path.Combine(Stage, c + ".core"); if (File.Exists(idFile) && File.ReadAllText(idFile).Trim() == id) continue;   // downloaded already
                    tell(); Directory.CreateDirectory(Stage); try { File.Delete(idFile); } catch { }
                    var zip = Path.Combine(Stage, c + ".core.zip"); Get(url, zip + ".part"); File.Move(zip + ".part", zip, true); File.WriteAllText(idFile, id);
                    Log($"core {c} downloaded ({id}): it goes in while RetroArch is closed");
                }
                catch (Exception x) { Log($"core {c}: {x.Message}"); try { File.Delete(Path.Combine(Stage, c + ".core.zip.part")); } catch { } }
    }

    /// a new PCSX2 that does not open the spots kept with this one waits up to two weeks (Ps2Spot.cs), and nothing newer is downloaded meanwhile
    static bool Held() => Path.Combine(Stage, "PCSX2.AppImage") is var a && File.Exists(a) && File.Exists(Path.Combine(Stage, "PCSX2.txt")) && File.Exists(Target("PCSX2")) && Ps2Spot.Holds(a) != null;
    /// downloaded, and nothing but its emulator (open, or in a game) keeps it from going in: the emulator's name, or a core's "core:<core>"
    static List<string> Pending()
    {
        try
        {
            if (!Directory.Exists(Stage)) return new();
            return Directory.GetFiles(Stage, "*.txt").Where(f => File.Exists(Path.ChangeExtension(f, ".AppImage"))).Select(f => Path.GetFileNameWithoutExtension(f)).Where(n => Sources.ContainsKey(n) && !(n == "PCSX2" && Held()))
                .Concat(Directory.GetFiles(Stage, "*.core").Where(f => File.Exists(f + ".zip")).Select(f => "core:" + Path.GetFileNameWithoutExtension(f))).ToList();
        }
        catch { return new(); }
    }
    /// a program of this emulator is open: its AppImage (the name every program inside one is given by it), RetroArch by its name
    static bool Running(string name)
    {
        // (the path as it is and as it really is: /home is a link to /var/home on Bazzite)
        var given = Target(name); var app = Paths.Real(given); string mark = "\0APPIMAGE=" + app + "\0", mark2 = "\0APPIMAGE=" + given + "\0";
        foreach (var d in Directory.GetDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(d), out var id) || id == Environment.ProcessId) continue;
            try
            {
                if (name == "RetroArch") { if (File.ReadAllText(Path.Combine(d, "comm")).StartsWith("retroarch", StringComparison.OrdinalIgnoreCase)) return true; continue; }
                if (File.ResolveLinkTarget(Path.Combine(d, "exe"), false)?.FullName is { } x && (x == app || x == app + " (deleted)")) return true;
                var env = "\0" + File.ReadAllText(Path.Combine(d, "environ")); if (env.Contains(mark) || env.Contains(mark2)) return true;
            }
            catch { }
        }
        return false;
    }
    /// every downloaded one whose emulator is closed now goes in
    static void ApplyFree()
    {
        foreach (var what in Pending())
        {
            var name = what.StartsWith("core:") ? "RetroArch" : what; var g = Gate(what); if (!Monitor.TryEnter(g)) continue;   // (Settings is at it)
            try
            {
                if (!EmuStage.TakeIfFree(name, () => Running(name), Tr($"جاري تحديث {name} …", $"Updating {name} …"))) continue;
                try { Put(what); } finally { EmuStage.Free(name); }
            }
            finally { Monitor.Exit(g); }
        }
    }
    /// a downloaded one in place of the old one, which stays until the new one is whole
    static void Put(string what)
    {
        bool core = what.StartsWith("core:"); var c = core ? what[5..] : what;
        var idFile = Path.Combine(Stage, c + (core ? ".core" : ".txt")); var src = core ? idFile + ".zip" : Path.Combine(Stage, c + ".AppImage");
        try
        {
            if (core)
            {
                var part = CoreFile(c) + ".new";
                using (var za = System.IO.Compression.ZipFile.OpenRead(src)) System.IO.Compression.ZipFileExtensions.ExtractToFile(za.GetEntry(c + "_libretro.so") ?? throw new Exception("no core in the download"), part, true);
                File.Move(part, CoreFile(c), true);
            }
            else
            {
                File.SetUnixFileMode(src, File.GetUnixFileMode(src) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
                Directory.CreateDirectory(Path.GetDirectoryName(Target(c))!); File.Move(src, Target(c), true);
            }
            var id = File.ReadAllText(idFile).Trim(); Save(what, id); Log($"{what} {id} installed");
        }
        catch (Exception x) { Log($"{what}: install failed: {x.Message}"); if (core) try { File.Delete(CoreFile(c) + ".new"); } catch { } }
        // (gone also when it failed: a broken download is not tried again and again, the next look takes a new one)
        try { File.Delete(idFile); File.Delete(src); } catch { }
    }

    /// Settings > "Check and fix": a missing emulator comes back now (its newest version)
    public static bool Restore(string name)
    {
        try
        {
            lock (Gate(name))
            {
                var (id, url) = Newest(name); Directory.CreateDirectory(Stage); var to = Path.Combine(Stage, name + ".AppImage");
                Fetch(url, to); File.WriteAllText(Path.Combine(Stage, name + ".txt"), id); Log($"{name} {id} downloaded (Check and fix)");
                Put(name); return File.Exists(Target(name));
            }
        }
        catch (Exception x) { Log($"{name}: restore: {x.Message}"); try { File.Delete(Path.Combine(Stage, name + ".AppImage.part")); } catch { } return false; }
    }

    /// Settings > an emulator's page > "update": that emulator to its newest version now (Dolphin and RetroArch: their Flathub app);
    /// returns (it worked, what to tell the person)
    public static (bool ok, string msg) UpdateNow(string name, string shown)
    {
        if (OperatingSystem.IsWindows()) return UpdateNowWindows(name, shown);
        if (GameFilesWindow.EmulatorOpen() || EsDeOpen()) return (false, Tr($"اقفل الألعاب و{shown} أول، وبعدها اضغط الزر.", $"Close the games and {shown} first, then press the button."));
        try
        {
            var flatpak = name switch { "Dolphin" => "org.DolphinEmu.dolphin-emu", "RetroArch" => "org.libretro.RetroArch", _ => null };
            if (flatpak != null)
            {
                var psi = new System.Diagnostics.ProcessStartInfo("flatpak") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                foreach (var a in new[] { "update", "-y", "--noninteractive", flatpak }) psi.ArgumentList.Add(a);
                using var p = System.Diagnostics.Process.Start(psi)!; var o = p.StandardOutput.ReadToEndAsync(); var er = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(30 * 60000)) { try { p.Kill(true); } catch { } return (false, Tr("التحديث طوّل كثير. حاول بعدين.", "The update took too long. Try again later.")); }
                var all = o.Result + er.Result; Log($"{name} (Flathub): exit {p.ExitCode} {all.Trim().Split('\n').LastOrDefault()}");
                bool cores = false; if (name == "RetroArch") { var was = Versions().ToJsonString(); Cores(Mine().cores, () => { }); foreach (var c in Pending().Where(x => x.StartsWith("core:"))) lock (Gate(c)) Put(c); cores = Versions().Count(k => k.Key.StartsWith("core:")) > 0 && was != Versions().ToJsonString(); }   // (its cores too, as on Windows)
                if (p.ExitCode != 0) return (false, Tr("ما قدرت أحدّثه الحين. تأكد إن الإنترنت شغّال وحاول مرة ثانية.", "Couldn't update it now. Check that the internet works and try again."));
                return (true, !cores && Regex.IsMatch(all, "Nothing to do|لا شيء", RegexOptions.IgnoreCase) ? Tr($"{shown} على آخر نسخة.", $"{shown} is up to date.") : Tr($"انحدّث {shown} لآخر نسخة.", $"{shown} is updated to the newest version."));
            }
            if (!Sources.ContainsKey(name) || (!File.Exists(Target(name)) && !Optional(name))) return (false, Tr("هالمحاكي ما يتحدّث من هنا.", "This emulator isn't updated from here."));
            lock (Gate(name))
            {
            var (id, url) = Newest(name); var have = Versions();
            // its file gone (deleted by hand): not "up to date", it comes back
            if ((string?)have[name] == id && File.Exists(Target(name))) { Log($"{name} up to date ({id})"); return (true, Tr($"{shown} على آخر نسخة.", $"{shown} is up to date.")); }
            Directory.CreateDirectory(Stage); var to = Path.Combine(Stage, name + ".AppImage");
            Fetch(url, to); File.WriteAllText(Path.Combine(Stage, name + ".txt"), id);
            Log($"{name} {id} downloaded (Settings: update now)");
            Put(name);   // in place now (nothing is open)
            return (string?)Versions()[name] == id ? (true, Tr($"انحدّث {shown} لآخر نسخة.", $"{shown} is updated to the newest version.")) : (false, Tr("ما قدرت أركّب النسخة الجديدة. حاول بعدين.", "Couldn't install the new version. Try again later."));
            }
        }
        catch (Exception x) { Log($"{name}: update now: {x.Message}"); try { File.Delete(Path.Combine(Stage, name + ".AppImage.part")); } catch { } return (false, Tr("ما قدرت أحدّثه الحين. تأكد إن الإنترنت شغّال وحاول مرة ثانية.", "Couldn't update it now. Check that the internet works and try again.")); }
    }
    /// Windows: Update-Emulators.ps1 -Only <name> in its own hidden process (zip / 7z downloads, the version put back when the new one does
    /// not start), what happened read from its log since it started, with the same words as the PowerShell Settings (Start-EmuUpdate)
    static (bool ok, string msg) UpdateNowWindows(string name, string shown)
    {
        var upd = Path.Combine(Tools, "GameLauncher", "updater", "Update-Emulators.ps1"); var log = Path.Combine(Path.GetDirectoryName(upd)!, "update-log.txt");
        if (!File.Exists(upd)) return (false, Tr("هالمحاكي ما يتحدّث من هنا.", "This emulator isn't updated from here."));
        var since = DateTime.Now.AddSeconds(-2);
        var (code, _) = WinJobs.PsWait(upd, 30 * 60000, "-Only", name);
        if (code == -1 && !File.Exists(log)) return (false, Tr("ما قدرت أحدّثه الحين. حاول بعدين.", "Couldn't update it now. Try again later."));
        var all = string.Join("\n", WinJobs.Read(log).Split('\n').Select(l => l.TrimEnd('\r').TrimStart('\uFEFF')).Where(l => l.Length > 19 && DateTime.TryParse(l[..19], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var t) && t >= since));
        var n = Regex.Escape(name);
        if (Regex.IsMatch(all, $"{n} FAILED")) return (false, Tr("النسخة الجديدة ما اشتغلت، فرجّعت النسخة اللي كانت عندك.", "The new version didn't work, so I put back the version you had."));
        if (Regex.IsMatch(all, $@"{n} skipped \(running\)")) return (false, Tr($"اقفل {shown} أول، وبعدها اضغط الزر.", $"Close {shown} first, then press the button."));
        if (all.Contains("no internet")) return (false, Tr("ما فيه إنترنت. تأكد إن الإنترنت شغّال وحاول مرة ثانية.", "No internet. Check that the internet works and try again."));
        if (Regex.IsMatch(all, $@"{n} updated OK|core \S+ updated")) return (true, Tr($"انحدّث {shown} لآخر نسخة.", $"{shown} is updated to the newest version."));
        if (Regex.IsMatch(all, $"{n} up to date")) return (true, Tr($"{shown} على آخر نسخة.", $"{shown} is up to date."));
        return (false, Tr("ما قدرت أحدّثه الحين. حاول بعدين.", "Couldn't update it now. Try again later."));
    }
}
