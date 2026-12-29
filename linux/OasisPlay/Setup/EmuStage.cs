// Windows: the emulators' new versions without holding the games. Update-Emulators.ps1 did all of it when Oasis Play opened (up to
// 20 minutes) and every game waited. Now (LibraryJobs.cs, after the settings guard, Update-Emulators.ps1 -GuardOnly):
//   Check:  the same official sources and builds as the script's $E (GitHub releases, PCSX2 and Cemu their newest builds, Lichii's
//           -pgo build first; Dolphin's own update API, its releases; RetroArch's buildbot and its cores by their size), the same "only what this PC
//           chose" (Tools\installed.json), at most every 20 minutes and a version that did not start not again for a week (the script's
//           updater\state.json, shared: lastCheck, failed:<name>, core:<core>)
//   Stage:  a newer one downloaded (it goes on where it stopped, Net.Download) and unpacked aside: <root>\Updates\emulators\<name>
//           (ready.json: its version). A game of that emulator plays meanwhile on the version it has.
//   Apply:  only while that emulator is closed and no game started from the games uses it: Update-Emulators.ps1 -Apply puts it in as
//           it always did (its settings and saves untouched by the Protect list, a copy of what it replaces, our settings back on top
//           (Ensure-Settings), an 8-second start check, the old version back when the new one does not start). At once when it is
//           closed; else when it closes (looked at every few seconds while Oasis Play is open); else at the next start.
//           RetroArch's cores here (one file each, the copy as the script made it).
// A game whose emulator is being put in waits for it (Busy: the card names it and says how far); the other systems play.
// Linux: Setup/EmuUpdate.cs, the same times and the same rules, for AppImages (Busy, TryStartGame and TakeIfFree here are for both).
// Tests: OASIS_EMU_FAKE=<folder> (no internet): <folder>\<name>.json {"id": "...", "file": "..."} is the newest version and
// <folder>\<file> its download (OASIS_EMU_FAKE_MS: a download takes that long); the script then skips its settings guard and start check.
using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class EmuStage
{
    record Src(string Name, string Repo, bool Pre, string Asset, bool IdFromAsset, string Dir, string Exe, bool Optional, string Kind = "gh");
    // (the same list as Update-Emulators.ps1's $E: change both)
    static readonly Src[] All =
    {
        new("DuckStation", "stenzek/duckstation", false, @"^duckstation-windows-x64-release\.zip$", true, "DuckStation", "duckstation-qt-x64-ReleaseLTCG.exe", false),
        new("PCSX2", "PCSX2/pcsx2", true, @"windows-x64-Qt\.7z$", false, "PCSX2", "pcsx2-qt.exe", false),
        new("RPCS3", "RPCS3/rpcs3-binaries-win", false, @"_win64_msvc\.7z$", false, "RPCS3", "rpcs3.exe", false),
        new("Cemu", "cemu-project/Cemu", true, @"windows-x64\.zip$", false, "Cemu", "Cemu.exe", false),
        new("Lichii", "zortos293/Lichii", false, @"^lichii-windows-x86_64(-pgo)?\.zip$", false, "Lichii", "lichii.exe", false),
        new("xemu", "xemu-project/xemu", false, @"^xemu-[\d.]+-windows-x86_64\.zip$", false, "xemu", "xemu.exe", false),
        new("Xenia", "xenia-canary/xenia-canary", false, @"^xenia_canary_windows\.7z$", false, "Xenia", "xenia_canary.exe", false),
        new("Vita3K", "Vita3K/Vita3K-builds", false, @"^vita3k-.*-windows-x86_64\.7z$", false, "Vita3K", "Vita3K.exe", false),
        new("Fritchii", "Frizti/Fritchii", false, @"-Windows-x64\.zip$", false, "Fritchii", "fritchii.exe", true),
        new("PPSSPP", "hrydgard/ppsspp", false, @"-Windows-x64\.zip$", false, "PPSSPP", "PPSSPPWindows64.exe", true),
        new("melonDS", "melonDS-emu/melonDS", false, @"-windows-x86_64\.zip$", false, "melonDS", "melonDS.exe", true),
        new("Flycast", "flyinghead/flycast", false, @"^flycast-win64-.*\.zip$", false, "Flycast", "flycast.exe", true),
        new("Dolphin", "", false, "", false, "Dolphin", "Dolphin.exe", false, "dolphin"),
        new("RetroArch", "libretro/RetroArch", false, "", false, "RetroArch", "retroarch.exe", false, "retroarch"),
    };
    static readonly string[] RaCores = { "mesen", "snes9x", "genesis_plus_gx", "picodrive", "mupen64plus_next", "bluemsx", "mgba", "gearsystem", "stella", "prosystem", "mednafen_pce_fast", "fbneo", "mednafen_saturn", "mednafen_psx_hw", "pcsx2", "ppsspp", "melondsds", "flycast", "dolphin", "azahar" };

    static string Emus => Path.Combine(Paths.Root, "Emulators");
    static string Upd => Path.Combine(Paths.Root, "Tools", "GameLauncher", "updater");
    static string StateFile => Path.Combine(Upd, "state.json");
    static string Stage => Path.Combine(Paths.Root, "Updates", "emulators");
    static string? Fake => Environment.GetEnvironmentVariable("OASIS_EMU_FAKE") is { Length: > 0 } f ? f : null;
    static void Log(string m) { try { File.AppendAllText(Path.Combine(Upd, "update-log.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {m}\r\n"); } catch { } Ui.Log("emulators: " + m); }

    /// a game's emulator (GameInfo's id: retroarch, pcsx2 ...) -> its name here (RetroArch's cores go with RetroArch)
    public static string NameOf(string emu) => All.FirstOrDefault(s => s.Name.Equals(emu, StringComparison.OrdinalIgnoreCase))?.Name ?? "";

    // ---------------- what a game waits for, and which emulators games started from here are using
    static readonly object gate = new();
    static readonly Dictionary<string, string> busy = new();   // name -> the card's words while it goes in
    static readonly Dictionary<string, int> inGame = new();
    /// the words for a game of this emulator while it goes in; null: it can start
    public static string? Busy(string name) { lock (gate) return busy.TryGetValue(name, out var s) ? s : null; }
    /// a game of this emulator starts now: true (nothing goes into it until GameEnded), false: it is going in (wait: Busy says why)
    public static bool TryStartGame(string name)
    {
        if (name == "") return true;
        lock (gate) { if (busy.ContainsKey(name)) return false; inGame[name] = inGame.GetValueOrDefault(name) + 1; return true; }
    }
    public static void GameEnded(string name) { if (name == "") return; lock (gate) { if (inGame.GetValueOrDefault(name) <= 1) inGame.Remove(name); else inGame[name]--; } }
    /// this emulator is closed and no game of ours uses it: it is "busy" from now (true) until the end of Apply
    internal static bool TakeIfFree(string name, Func<bool> running, string say)
    {
        if (running()) return false;
        lock (gate) { if (inGame.ContainsKey(name)) return false; busy[name] = say; return true; }
    }
    static void Say(string name, string s) { lock (gate) if (busy.ContainsKey(name)) busy[name] = s; }
    internal static void Free(string name) { lock (gate) busy.Remove(name); }
    /// a program running from the emulator's folder (the script: Get-Process whose path is in it)
    static bool Running(string dir)
    {
        var d = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
        foreach (var p in Process.GetProcesses())
            using (p)
                try { if (p.Id > 4 && p.MainModule?.FileName is { } f && f.StartsWith(d, StringComparison.OrdinalIgnoreCase)) return true; } catch { }
        return false;
    }

    // ---------------- state.json (the script's, read again before each change: the script writes it too)
    static JsonObject State() { try { return JsonNode.Parse(File.ReadAllText(StateFile))!.AsObject(); } catch { return new(); } }
    static void SetState(Action<JsonObject> change)
    {
        lock (gate)
            try { var s = State(); change(s); File.WriteAllText(StateFile, s.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), new System.Text.UTF8Encoding(false)); }
            catch (Exception e) { Log("state: " + e.Message); }
    }

    /// only what this PC chose in the setup (Tools\installed.json); another emulator for one game: once it is here
    static (List<Src> emus, List<string> cores) Mine()
    {
        JsonNode? sel = null; try { sel = JsonNode.Parse(File.ReadAllText(Path.Combine(Paths.Root, "Tools", "installed.json"))); } catch { }
        var picked = (sel?["emulators"] as JsonArray)?.Select(x => (string?)x).ToHashSet();
        var cores = (sel?["cores"] as JsonArray)?.Select(x => (string?)x).ToHashSet();
        var emus = All.Where(s => s.Optional ? File.Exists(Path.Combine(Emus, s.Dir, s.Exe)) : picked == null || picked.Contains(s.Name)).ToList();
        return (emus, RaCores.Where(c => cores == null || cores.Contains(c)).ToList());
    }

    /// the newest version of one: (version, download, file name)
    static (string id, string url, string file)? Newest(Src s)
    {
        if (Fake is { } fd)
        {
            var j = Path.Combine(fd, s.Name + ".json"); if (!File.Exists(j)) return null;
            var o = JsonNode.Parse(File.ReadAllText(j))!; var file = (string)o["file"]!; return ((string)o["id"]!, Path.Combine(fd, file), file);
        }
        if (s.Kind == "dolphin")
        {
            // its releases (the API's "beta"), as Flathub's on Linux: two friends play together only with the same version of it (DolphinPlay.cs)
            var j = JsonNode.Parse(Net.GetString("https://dolphin-emu.org/update/latest/beta"))!;
            if (DolphinWaits((string)j["shortrev"]!, (string?)j["date"])) return null;
            var u = (string?)j["artifacts"]?.AsArray().FirstOrDefault(a => (string?)a?["system"] == "Windows x64")?["url"]; if (u == null) { Log($"{s.Name} no download found"); return null; }
            return ((string)j["shortrev"]!, u, Path.GetFileName(new Uri(u).LocalPath));
        }
        var rj = JsonNode.Parse(Net.GetString($"https://api.github.com/repos/{s.Repo}/releases" + (s.Pre ? "?per_page=1" : "/latest")))!;
        var rel = s.Pre ? rj.AsArray()[0]! : rj; var tag = (string)rel["tag_name"]!;
        if (s.Kind == "retroarch") { var url = $"https://buildbot.libretro.com/stable/{tag.TrimStart('v')}/windows/x86_64/RetroArch.7z"; return (tag, url, "RetroArch.7z"); }
        // the faster build first when there is one (Lichii's -pgo)
        var a = rel["assets"]!.AsArray().Where(x => Regex.IsMatch((string)x!["name"]!, s.Asset)).OrderBy(x => ((string)x!["name"]!).Contains("-pgo") ? 0 : 1).FirstOrDefault();
        if (a == null) { Log($"{s.Name} no matching asset in {tag}"); return null; }
        return (s.IdFromAsset ? (string)a["updated_at"]! : tag, (string)a["browser_download_url"]!, (string)a["name"]!);
    }
    /// this PC has a daily build of Dolphin (Oasis Play took those until 0.33) and save states made with it: a release from before them may not
    /// open them, so the next release is waited for (the Dolphin page's "update" takes this one at once). Update-Emulators.ps1 the same
    static bool DolphinWaits(string rel, string? date)
    {
        var have = Str(State()["Dolphin"]) ?? ""; if (!Regex.IsMatch(have, @"^\d+[a-z]?-\d+$") || string.CompareOrdinal(have.Split('-')[0], rel) < 0 || !DateTime.TryParse(date, null, System.Globalization.DateTimeStyles.RoundtripKind, out var made)) return false;
        var d = Path.Combine(Emus, "Dolphin", "User", "StateSaves"); var newer = Directory.Exists(d) && Directory.EnumerateFiles(d, "*.s??").Any(f => File.GetLastWriteTimeUtc(f) > made.ToUniversalTime());
        if (newer) Log($"Dolphin {have} stays: save states newer than {rel}, the next release is waited for"); return newer;
    }
    static void Fetch(string url, string to, Action<long, long, int>? progress)
    {
        if (Fake != null)
        {
            if (int.TryParse(Environment.GetEnvironmentVariable("OASIS_EMU_FAKE_MS"), out var ms)) for (int i = 1; i <= 10; i++) { Thread.Sleep(ms / 10); progress?.Invoke(i * 10L << 20, 100L << 20, 0); }
            File.Copy(url, to, true); return;
        }
        Net.Download(url, to, progress, log: m => Log(m.Trim()));
    }
    static void Extract(string archive, string dest)
    {
        if (Directory.Exists(dest)) Directory.Delete(dest, true);
        Directory.CreateDirectory(dest);
        if (archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) { System.IO.Compression.ZipFile.ExtractToDirectory(archive, dest); return; }
        var psi = new ProcessStartInfo(Path.Combine(Upd, "7zr.exe")) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "x", archive, "-o" + dest, "-y" }) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!; _ = p.StandardOutput.ReadToEndAsync(); _ = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(10 * 60000)) { try { p.Kill(true); } catch { } throw new Exception("7z took too long"); }
        if (p.ExitCode != 0) throw new Exception($"7z failed ({p.ExitCode})");
    }

    /// the whole job, on the start jobs' thread (it returns when nothing is left to put in, or Oasis Play closes):
    /// the ones downloaded before, the check, the new ones; then it waits for the emulators still open
    public static void Run(Action<string> notify)
    {
        try
        {
            ApplyFree();
            Check(notify);
            // what is downloaded and waits for its emulator to close: looked at again every few seconds
            for (int i = 0; Pending().Count > 0; i++) { Thread.Sleep(4000); ApplyFree(); }
        }
        catch (Exception e) { Log("background: " + e.Message); }
    }

    static List<string> Pending() { try { return Directory.Exists(Stage) ? Directory.GetDirectories(Stage).Where(d => File.Exists(Path.Combine(d, "ready.json")) && !Held(d)).ToList() : new(); } catch { return new(); } }

    /// a new PCSX2 that does not open the spots kept with this one waits up to two weeks (Ps2Spot.cs), and nothing newer is downloaded meanwhile
    static bool Held(string sd) => Path.GetFileName(sd) == "PCSX2" && Path.Combine(sd, "x", "pcsx2-qt.exe") is var x && File.Exists(x) && Ps2Spot.Holds(x) != null;
    static void Check(Action<string> notify)
    {
        var st = State();
        if (DateTime.TryParse(Str(st["lastCheck"]), null, System.Globalization.DateTimeStyles.RoundtripKind, out var last) && (DateTime.Now - last).TotalMinutes < 20) { Log("skip: checked less than 20 min ago"); return; }
        Timing.Mark("emulators: check");
        if (Fake == null)
            try { using var h = new HttpClient { Timeout = TimeSpan.FromSeconds(5) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("OasisPlay"); h.Send(new HttpRequestMessage(HttpMethod.Head, "https://api.github.com")); }
            catch { Log("no internet: skipping updates"); return; }
        var (emus, cores) = Mine(); bool told = false;
        void Tell() { if (told) return; told = true; notify(Lang.Tr("تحديثات المحاكيات تتحمّل في الخلفية: العب عادي، وكل محاكي يتحدّث وهو مقفول", "Emulator updates are downloading in the background: play as usual, each emulator is updated while it is closed")); }
        foreach (var s in emus)
        {
            try
            {
                var dir = Path.Combine(Emus, s.Dir);
                if (File.Exists(Path.Combine(Stage, s.Name, "ready.json")) && Held(Path.Combine(Stage, s.Name))) { Log($"{s.Name}: the new version waits, the spots kept here do not open in it"); continue; }
                if (Newest(s) is not { } nw) continue;
                st = State();
                // its program gone (the folder deleted by hand): not "up to date", it comes back
                if (Str(st[s.Name]) == nw.id && File.Exists(Path.Combine(dir, s.Exe))) { Log($"{s.Name} up to date ({nw.id})"); continue; }
                // a version that did not start on this PC is not downloaded again for a week (or a newer one comes)
                if ((Str(st["failed:" + s.Name]) ?? "") is { Length: > 0 } fl && fl.StartsWith(nw.id + "|") && DateTime.TryParse(fl.Split('|')[^1], null, System.Globalization.DateTimeStyles.RoundtripKind, out var fd) && (DateTime.Now - fd).TotalDays < 7)
                { Log($"{s.Name} {nw.id} did not start on this PC ({fd:yyyy-MM-dd}): not tried again for a week"); continue; }
                var sd = Path.Combine(Stage, s.Name);
                if (ReadyId(sd) == nw.id) continue;   // (downloaded already: it waits to go in)
                Tell(); Timing.Mark($"emulators: {s.Name} download");
                Log($"{s.Name} downloading {nw.id} in the background ({nw.file}; have '{st[s.Name]}')");
                try { if (Directory.Exists(sd)) Directory.Delete(sd, true); } catch { }
                Directory.CreateDirectory(sd); var arc = Path.Combine(sd, nw.file);
                Fetch(nw.url, arc, null);
                Extract(arc, Path.Combine(sd, "x")); File.Delete(arc);
                File.WriteAllText(Path.Combine(sd, "ready.json"), new JsonObject { ["id"] = nw.id, ["file"] = nw.file, ["time"] = DateTime.Now.ToString("s") }.ToJsonString());
                Log($"{s.Name} {nw.id} downloaded: it goes in while {s.Name} is closed"); Timing.Mark($"emulators: {s.Name} downloaded");
                ApplyFree();   // (closed now: at once)
            }
            catch (Exception e) { Log($"{s.Name} ERROR: {e.Message}"); }
        }
        // RetroArch's cores: the newest nightly of each, known by its size (the script's way)
        var ra = Path.Combine(Emus, "RetroArch");
        if (File.Exists(Path.Combine(ra, "retroarch.exe")))
        {
            foreach (var d in new[] { "cores", "saves", "states", "system" }) Directory.CreateDirectory(Path.Combine(ra, d));   // (RetroArch's zip has none of them)
            foreach (var c in cores)
                try
                {
                    string url, id;
                    if (Fake is { } fdir) { var j = Path.Combine(fdir, $"core-{c}.json"); if (!File.Exists(j)) continue; var o = JsonNode.Parse(File.ReadAllText(j))!; id = (string)o["id"]!; url = Path.Combine(fdir, (string)o["file"]!); }
                    else
                    {
                        url = $"https://buildbot.libretro.com/nightly/windows/x86_64/latest/{c}_libretro.dll.zip";
                        using var h = new HttpClient { Timeout = TimeSpan.FromSeconds(20) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("OasisPlay");
                        using var r = h.Send(new HttpRequestMessage(HttpMethod.Head, url)); r.EnsureSuccessStatusCode();
                        id = "size:" + r.Content.Headers.ContentLength;
                    }
                    if (Str(State()["core:" + c]) == id && File.Exists(Path.Combine(ra, "cores", c + "_libretro.dll"))) continue;   // (a core deleted by hand comes back)
                    var sd = Path.Combine(Stage, "core-" + c); if (ReadyId(sd) == id) continue;
                    Tell();
                    Directory.CreateDirectory(sd); Fetch(url, Path.Combine(sd, c + ".zip"), null);
                    File.WriteAllText(Path.Combine(sd, "ready.json"), new JsonObject { ["id"] = id, ["core"] = c }.ToJsonString());
                    Log($"core {c} downloaded ({id}): it goes in while RetroArch is closed");
                }
                catch (Exception e) { Log($"core {c} ERROR: {e.Message}"); }
            ApplyFree();
        }
        SetState(s => s["lastCheck"] = DateTime.Now.ToString("o"));
        Timing.Mark("emulators: check done");
    }
    static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : n?.ToString();
    static string? ReadyId(string sd) { try { return (string?)JsonNode.Parse(File.ReadAllText(Path.Combine(sd, "ready.json")))?["id"]; } catch { return null; } }

    /// every downloaded one whose emulator is closed now goes in
    static void ApplyFree()
    {
        foreach (var sd in Pending())
        {
            var key = Path.GetFileName(sd); bool core = key.StartsWith("core-"); var name = core ? "RetroArch" : key;
            var s = All.FirstOrDefault(x => x.Name == name); if (s == null) { try { Directory.Delete(sd, true); } catch { } continue; }
            if (!TakeIfFree(name, () => Running(Path.Combine(Emus, s.Dir)), Lang.Tr($"جاري تحديث {name} …", $"Updating {name} …"))) continue;
            try { if (core) ApplyCore(sd, key[5..]); else Apply(s, sd); }
            catch (Exception e) { Log($"{key} apply ERROR: {e.Message}"); }
            finally { Free(name); }
        }
    }

    /// Update-Emulators.ps1 -Apply: in place, our settings on top, the 8-second start check, the old version back if it fails
    static void Apply(Src s, string sd)
    {
        var id = ReadyId(sd) ?? ""; var t0 = Stopwatch.StartNew();
        Timing.Mark($"emulators: {s.Name} goes in");
        var status = Path.Combine(Upd, "status.txt");
        var p = WinJobs.Ps(Path.Combine(Upd, "Update-Emulators.ps1"), "-Apply", s.Name, "-From", Path.Combine(sd, "x"), "-Id", id);
        if (p == null) return;
        string last = "";
        while (!p.WaitForExit(300))
        {
            if (t0.Elapsed > TimeSpan.FromMinutes(10)) { WinJobs.Stop(p); Log($"{s.Name} apply took over 10 minutes: stopped"); return; }
            var line = WinJobs.Read(status).Trim(); if (line != "" && line != last && !line.StartsWith("جاهز") && line != "Ready") { last = line; Say(s.Name, line); }
        }
        var code = p.ExitCode;
        Log($"{s.Name} apply: exit {code} ({t0.ElapsedMilliseconds} ms)"); Timing.Mark($"emulators: {s.Name} in ({code}, {t0.ElapsedMilliseconds} ms)");
        if (code == 3) return;   // (it was opened meanwhile: next time)
        try { Directory.Delete(sd, true); } catch { }
    }
    /// a RetroArch core: its one file, the old one kept until the new one is in
    static void ApplyCore(string sd, string c)
    {
        var id = ReadyId(sd) ?? ""; var zip = Path.Combine(sd, c + ".zip");
        var dll = Path.Combine(Emus, "RetroArch", "cores", c + "_libretro.dll"); var bak = dll + ".bak";
        Say("RetroArch", Lang.Tr($"جاري تحديث RetroArch ({c})‎ …", $"Updating RetroArch ({c}) …"));
        if (File.Exists(dll)) File.Copy(dll, bak, true);
        using (var za = System.IO.Compression.ZipFile.OpenRead(zip))
        {
            var e = za.Entries.FirstOrDefault(x => x.Name == c + "_libretro.dll") ?? throw new Exception("no " + c + "_libretro.dll in the download");
            System.IO.Compression.ZipFileExtensions.ExtractToFile(e, dll, true);
        }
        try { File.Delete(bak); } catch { }
        SetState(s => s["core:" + c] = id); Log($"core {c} updated ({id})");
        try { Directory.Delete(sd, true); } catch { }
    }
}
