// The emulators' new versions (Update-Emulators.ps1 on Windows): the same official sources and the same choice of build
// (PCSX2 and Cemu: their newest builds, the others: their releases). Dolphin and RetroArch come from Flathub, which updates them itself;
// RetroArch's cores do not, so they are looked at here once a week (Cores): the arcade's learns new games every week.
//   Check (in the background when Oasis Play opens, once a day): a newer AppImage is downloaded into <root>/Updates/emulators
//   Install (when Oasis Play opens): the downloaded ones go in place of the old ones (an emulator that is running is left for next time)
// Versions: Tools/emulator-versions.json (the setup writes it too).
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

    /// the newest build of an emulator: its version and download address
    public static (string id, string url) Newest(string name)
    {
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
        if (!url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) { Net.Download(url, to + ".part"); File.Move(to + ".part", to, true); return; }
        var z = to + ".zip"; Net.Download(url, z);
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
    static void Save(JsonObject have) => File.WriteAllText(VerFile, have.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    static void Cores(bool force)
    {
        var stamp = Path.Combine(Tools, "cores-checked.txt");
        if (!force && File.Exists(stamp) && (DateTime.Now - File.GetLastWriteTime(stamp)).TotalDays < 7) return;
        List<string> mine; try { mine = JsonNode.Parse(File.ReadAllText(Path.Combine(Tools, "installed.json")))!["cores"]!.AsArray().Select(x => (string)x!).ToList(); } catch { return; }
        mine = mine.Where(c => File.Exists(CoreFile(c))).ToList(); if (mine.Count == 0) return;
        File.WriteAllText(stamp, DateTime.Now.ToString("s")); var have = Versions();
        using var h = new HttpClient { Timeout = TimeSpan.FromSeconds(20) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("OasisPlay");
        foreach (var c in mine)
            try
            {
                using var r = h.Send(new HttpRequestMessage(HttpMethod.Head, CoreUrl(c))); r.EnsureSuccessStatusCode();
                var id = "size:" + r.Content.Headers.ContentLength; if ((string?)have["core:" + c] == id) continue;
                // the setup's own, not written down: its file has the day it was built (the zip keeps it, in the server's own hours)
                if (have["core:" + c] == null && r.Content.Headers.LastModified is { } made && File.GetLastWriteTimeUtc(CoreFile(c)) > made.UtcDateTime.AddHours(-14)) { have["core:" + c] = id; Save(have); continue; }
                var idFile = Path.Combine(Stage, c + ".core"); if (File.Exists(idFile) && File.ReadAllText(idFile).Trim() == id) continue;   // downloaded already
                Directory.CreateDirectory(Stage); var zip = Path.Combine(Stage, c + ".core.zip"); Net.Download(CoreUrl(c), zip + ".part"); File.Move(zip + ".part", zip, true); File.WriteAllText(idFile, id);
                Log($"core {c} downloaded ({id}): goes in the next time Oasis Play opens");
            }
            catch (Exception x) { Log($"core {c}: {x.Message}"); try { File.Delete(Path.Combine(Stage, c + ".core.zip.part")); } catch { } }
    }
    /// the downloaded cores go in (the old file stays until the new one is whole)
    static void PutCores()
    {
        foreach (var idFile in Directory.GetFiles(Stage, "*.core"))
        {
            var c = Path.GetFileNameWithoutExtension(idFile); var zip = idFile + ".zip"; if (!File.Exists(zip)) { File.Delete(idFile); continue; }
            if (GameFilesWindow.EmulatorOpen() || EsDeOpen()) { Log($"core {c}: an emulator or ES-DE is open, next time"); return; }
            try
            {
                var to = CoreFile(c); var part = to + ".new";
                using (var za = System.IO.Compression.ZipFile.OpenRead(zip)) System.IO.Compression.ZipFileExtensions.ExtractToFile(za.GetEntry(c + "_libretro.so") ?? throw new Exception("no core in the download"), part, true);
                File.Move(part, to, true);
                var have = Versions(); have["core:" + c] = File.ReadAllText(idFile).Trim(); Save(have); Log($"core {c} updated ({have["core:" + c]})");
            }
            catch (Exception x) { Log($"core {c}: install failed: {x.Message}"); try { File.Delete(CoreFile(c) + ".new"); } catch { } }
            File.Delete(zip); File.Delete(idFile);
        }
    }

    public static void Check(bool force = false)
    {
        try { Cores(force); } catch (Exception x) { Log("cores: " + x.Message); }
        var stamp = Path.Combine(Tools, "emulators-checked.txt");
        if (!force && File.Exists(stamp) && (DateTime.Now - File.GetLastWriteTime(stamp)).TotalHours < 20) return;
        Directory.CreateDirectory(Tools); File.WriteAllText(stamp, DateTime.Now.ToString("s"));
        var have = Versions();
        foreach (var name in Sources.Keys)
        {
            var exe = Target(name); if (!File.Exists(exe)) continue;
            try
            {
                if (name == "PCSX2" && Held()) { Log("PCSX2: the new version waits, the spots kept here do not open in it"); continue; }
                var (id, url) = Newest(name);
                if ((string?)have[name] == id) continue;
                var idFile = Path.Combine(Stage, name + ".txt"); if (File.Exists(idFile) && File.ReadAllText(idFile).Trim() == id) continue;   // downloaded already
                Directory.CreateDirectory(Stage); var to = Path.Combine(Stage, name + ".AppImage");
                Fetch(url, to); File.WriteAllText(idFile, id);
                Log($"{name} {id} downloaded (have {have[name]}): goes in the next time Oasis Play opens");
            }
            catch (Exception x) { Log($"{name}: {x.Message}"); try { File.Delete(Path.Combine(Stage, name + ".AppImage.part")); } catch { } }
        }
    }

    /// a new PCSX2 that does not open the spots kept with this one waits up to two weeks (Ps2Spot.cs), and nothing newer is downloaded meanwhile
    static bool Held() => Path.Combine(Stage, "PCSX2.AppImage") is var a && File.Exists(a) && File.Exists(Path.Combine(Stage, "PCSX2.txt")) && Ps2Spot.Holds(a) != null;
    /// now: asked for in Settings, nothing waits
    public static void Install() => Install(false);
    static void Install(bool now)
    {
        if (!Directory.Exists(Stage)) return;
        try { PutCores(); } catch (Exception x) { Log("cores: " + x.Message); }
        var have = Versions(); bool changed = false;
        foreach (var idFile in Directory.GetFiles(Stage, "*.txt"))
        {
            var name = Path.GetFileNameWithoutExtension(idFile); var src = Path.Combine(Stage, name + ".AppImage"); if (!File.Exists(src) || !now && name == "PCSX2" && File.Exists(Target(name)) && Held()) continue;
            if (GameFilesWindow.EmulatorOpen() || EsDeOpen()) { Log($"{name}: an emulator or ES-DE is open, next time"); return; }
            try
            {
                var to = Target(name);
                File.SetUnixFileMode(src, File.GetUnixFileMode(src) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
                File.Move(src, to, true);
                have[name] = File.ReadAllText(idFile).Trim(); File.Delete(idFile); changed = true;
                Log($"{name} {have[name]} installed");
            }
            catch (Exception x) { Log($"{name}: install failed: {x.Message}"); }
        }
        if (changed) File.WriteAllText(VerFile, have.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }

    /// Settings > "Check and fix": a missing emulator comes back now (its newest version)
    public static bool Restore(string name)
    {
        try
        {
            var (id, url) = Newest(name); Directory.CreateDirectory(Stage); var to = Path.Combine(Stage, name + ".AppImage");
            Fetch(url, to); File.WriteAllText(Path.Combine(Stage, name + ".txt"), id); Log($"{name} {id} downloaded (Check and fix)");
            Install(true); return File.Exists(Target(name));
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
                bool cores = false; if (name == "RetroArch") { var was = Versions().ToJsonString(); Cores(true); if (Directory.Exists(Stage)) PutCores(); cores = Versions().Count(k => k.Key.StartsWith("core:")) > 0 && was != Versions().ToJsonString(); }   // (its cores too, as on Windows)
                if (p.ExitCode != 0) return (false, Tr("ما قدرت أحدّثه الحين. تأكد إن الإنترنت شغّال وحاول مرة ثانية.", "Couldn't update it now. Check that the internet works and try again."));
                return (true, !cores && Regex.IsMatch(all, "Nothing to do|لا شيء", RegexOptions.IgnoreCase) ? Tr($"{shown} على آخر نسخة.", $"{shown} is up to date.") : Tr($"انحدّث {shown} لآخر نسخة.", $"{shown} is updated to the newest version."));
            }
            if (!Sources.ContainsKey(name) || (!File.Exists(Target(name)) && !Optional(name))) return (false, Tr("هالمحاكي ما يتحدّث من هنا.", "This emulator isn't updated from here."));
            var (id, url) = Newest(name); var have = Versions();
            // its file gone (deleted by hand): not "up to date", it comes back
            if ((string?)have[name] == id && File.Exists(Target(name))) { Log($"{name} up to date ({id})"); return (true, Tr($"{shown} على آخر نسخة.", $"{shown} is up to date.")); }
            Directory.CreateDirectory(Stage); var to = Path.Combine(Stage, name + ".AppImage");
            Fetch(url, to); File.WriteAllText(Path.Combine(Stage, name + ".txt"), id);
            Log($"{name} {id} downloaded (Settings: update now)");
            Install(true);   // in place now (nothing is open)
            return (string?)Versions()[name] == id ? (true, Tr($"انحدّث {shown} لآخر نسخة.", $"{shown} is updated to the newest version.")) : (false, Tr("ما قدرت أركّب النسخة الجديدة. حاول بعدين.", "Couldn't install the new version. Try again later."));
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
