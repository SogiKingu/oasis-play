// The same save played on two devices before they synced (one offline): neither is lost. The same as Windows' Tools\save-conflicts.ps1.
//   Tools/save-sync-state.json: { "<the save file on this PC>": <its time (UTC ticks) when it was last the same here and in the cloud / backup folder> }
//   A file "changed here" when it is newer than that time; the other copy "changed there" when it is newer than that time.
//   Both changed: the copy about to be replaced goes to Backups/Saves/<time>-conflict (kind "conflict-here|there", in Settings > Saves >
//   "Restore a save"), the newer one is used, and Tools/save-conflicts.json gets a line the start screen says once.
//   No time noted for a file yet (the first sync after this came in): never a conflict, the time is just noted.
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OasisPlay.Setup;

public static class SaveConflicts
{
    static string R => Cloud.Base ?? Paths.Root;
    static string StateFile => Path.Combine(R, "Tools", "save-sync-state.json");
    static string ListFile => Path.Combine(R, "Tools", "save-conflicts.json");
    static readonly long Slack = TimeSpan.FromSeconds(2).Ticks;
    static readonly object gate = new();
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static Dictionary<string, long> Load()
    {
        var h = new Dictionary<string, long>();
        try { if (File.Exists(StateFile)) foreach (var kv in JsonNode.Parse(File.ReadAllText(StateFile))!.AsObject()) h[kv.Key] = (long)kv.Value!; } catch { }
        return h;
    }
    /// (another sync may have noted files meanwhile: theirs stay unless this one has a newer time)
    public static void Save(Dictionary<string, long> h)
    {
        lock (gate)
            try
            {
                var now = Load(); foreach (var (k, v) in h) if (!now.TryGetValue(k, out var o) || v > o) now[k] = v;
                var j = new JsonObject(); foreach (var (k, v) in now) j[k] = v;
                Directory.CreateDirectory(Path.GetDirectoryName(StateFile)!); File.WriteAllText(StateFile, j.ToJsonString());
            }
            catch { }
    }
    /// a save file's name in the state file: Linux its whole path; Windows its path from the install folder, as save-conflicts.ps1 writes
    /// it (cloud-sync.ps1 still uploads after each game there, and both must read the same times)
    static string Key(string path)
    {
        if (!OperatingSystem.IsWindows()) return path;
        var rel = Path.GetRelativePath(R, path); return rel.StartsWith("..") || Path.IsPathRooted(rel) ? path : rel;
    }
    /// the file here is the same as there now: its time noted
    public static void Synced(Dictionary<string, long> h, string path) { if (File.Exists(path)) h[Key(path)] = File.GetLastWriteTimeUtc(path).Ticks; }
    public static bool ChangedHere(Dictionary<string, long> h, string path) => h.TryGetValue(Key(path), out var t) && File.Exists(path) && File.GetLastWriteTimeUtc(path).Ticks > t + Slack;
    public static bool ChangedThere(Dictionary<string, long> h, string path, DateTime thereUtc) => h.TryGetValue(Key(path), out var t) && thereUtc.ToUniversalTime().Ticks > t + Slack;
    public static bool Noted(Dictionary<string, long> h, string path) => h.ContainsKey(Key(path));

    /// a readable name for the save: the game's file name for most emulators; the PS1 / PS2 memory card; a PS3 save folder
    public static string SaveName(string key)
    {
        var n = Path.GetFileNameWithoutExtension(key);
        if (key.Contains("-memcards/")) return (key.StartsWith("PCSX2") ? "PS2" : "PS1") + " memory card " + n;
        var m = System.Text.RegularExpressions.Regex.Match(key, @"^RPCS3-savedata[^/]*/([^/]+)/"); if (m.Success) return m.Groups[1].Value;
        return n;
    }
    /// keeps the copy about to be replaced. key: "<folder name>/<path>" (like the save copies); from: the file to keep
    /// (this PC's, or the other device's copy); whose: "here" (this PC's) or "there" (the other device's)
    public static void Keep(string key, string from, string whose)
    {
        try
        {
            var bs = Path.Combine(R, "Backups", "Saves"); var stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"); var dest = Path.Combine(bs, stamp + "-conflict"); int i = 1;
            while (Directory.Exists(dest)) dest = Path.Combine(bs, $"{stamp}-conflict-{i++}");
            var to = Path.Combine(dest, key); Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(from, to, true);
            var name = SaveName(key);
            File.WriteAllText(Path.Combine(dest, "info.json"), new JsonObject { ["game"] = name, ["emu"] = "", ["time"] = DateTime.Now.ToString("s"), ["kind"] = "conflict-" + whose, ["files"] = new JsonArray(key) }.ToJsonString(Pretty));
            lock (gate)
            {
                var l = new JsonArray(); try { if (File.Exists(ListFile)) l = JsonNode.Parse(File.ReadAllText(ListFile))!.AsArray(); } catch { }
                l.Add(new JsonObject { ["time"] = DateTime.Now.ToString("s"), ["name"] = name, ["whose"] = whose, ["seen"] = false });
                while (l.Count > 50) l.RemoveAt(0);
                File.WriteAllText(ListFile, l.ToJsonString(Pretty));
            }
            try { File.AppendAllText(Path.Combine(R, "Tools", "save-sync-log.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  conflict: {key} changed here and on another device; {(whose == "here" ? "this PC's" : "the other device's")} copy kept in {dest}\n"); } catch { }
        }
        catch (Exception x) { Ui.Log("save conflict: " + x.Message); }
    }

    /// a line for the start screen, said once. whose: "here" / "there" (Keep), "moved" (a folder here where the cloud has a file, or the
    /// other way round: Cloud.Clash), "away" (the drive the saves are on is not connected: SaveDrive)
    public static void Tell(string name, string whose)
    {
        lock (gate)
            try
            {
                var l = new JsonArray(); try { if (File.Exists(ListFile)) l = JsonNode.Parse(File.ReadAllText(ListFile))!.AsArray(); } catch { }
                if (whose == "away" && l.Any(x => (string?)x?["whose"] == "away" && x?["seen"]?.GetValue<bool>() != true)) return;
                l.Add(new JsonObject { ["time"] = DateTime.Now.ToString("s"), ["name"] = name, ["whose"] = whose, ["seen"] = false });
                while (l.Count > 50) l.RemoveAt(0);
                File.WriteAllText(ListFile, l.ToJsonString(Pretty));
            }
            catch { }
    }
    /// copies already in dir/<folder name>/... (SaveDrive): listed in "Restore a save". folder: the save folder's name; keys: "<folder>/<path>"
    public static void Kept(string dir, string folder, List<string> keys)
    {
        try
        {
            var f = Path.Combine(dir, "info.json"); var files = new JsonArray();
            if (File.Exists(f)) foreach (var x in JsonNode.Parse(File.ReadAllText(f))!["files"]!.AsArray()) files.Add((JsonNode?)(string)x!);
            foreach (var k in keys) files.Add((JsonNode?)k);
            File.WriteAllText(f, new JsonObject { ["game"] = Lang.Tr("ملفات حفظ أقدم لقيناها لما انتقلت لقرص الألعاب", "Older saves found when they moved to the games' drive"), ["emu"] = "", ["time"] = DateTime.Now.ToString("s"), ["kind"] = "moved", ["files"] = files }.ToJsonString(Pretty));
        }
        catch (Exception x) { Ui.Log($"saves kept ({folder}): {x.Message}"); }
    }

    /// the backup folder (Folder): the newer files one way, with the same check. there: the save folder's copy in <folder>/EmuSaves/<name>;
    /// inward: from there to this PC (when the games open), else from this PC to there (after a game). Returns the files copied
    public static int CopyNewer(string here, string there, string name, bool inward)
    {
        var st = Load(); int n = 0;
        string from = inward ? there : here, to = inward ? here : there;
        if (Directory.Exists(from))
            foreach (var f in Directory.EnumerateFiles(from, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 }))
            {
                var sub = Path.GetRelativePath(from, f); var t = Path.Combine(to, sub); var local = Path.Combine(here, sub); var key = name + "/" + sub.Replace('\\', '/');
                try
                {
                    if (File.Exists(t))
                    {
                        if (File.GetLastWriteTimeUtc(t) >= File.GetLastWriteTimeUtc(f)) continue;
                        if (inward) { if (ChangedHere(st, local)) Keep(key, t, "here"); }
                        else if (ChangedHere(st, local) && ChangedThere(st, local, File.GetLastWriteTimeUtc(t))) Keep(key, t, "there");
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(t)!); File.Copy(f, t, true); File.SetLastWriteTimeUtc(t, File.GetLastWriteTimeUtc(f)); n++;
                }
                catch { }
            }
        // the same on both now: their times noted
        if (Directory.Exists(here))
            foreach (var f in Directory.EnumerateFiles(here, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 }))
            {
                var o = Path.Combine(there, Path.GetRelativePath(here, f));
                try { if (File.Exists(o) && Math.Abs((File.GetLastWriteTimeUtc(o) - File.GetLastWriteTimeUtc(f)).TotalSeconds) <= 2) Synced(st, f); } catch { }
            }
        Save(st); return n;
    }

    /// the drive the saves are on is not connected, not told yet (Start.cs asks about it, once): true, and told from now on
    public static bool TakeAway()
    {
        lock (gate)
            try
            {
                if (!File.Exists(ListFile)) return false;
                var l = JsonNode.Parse(File.ReadAllText(ListFile))!.AsArray();
                var away = l.Where(x => (string?)x?["whose"] == "away" && x?["seen"]?.GetValue<bool>() != true).ToList(); if (away.Count == 0) return false;
                foreach (var x in away) x!["seen"] = true; File.WriteAllText(ListFile, l.ToJsonString(Pretty)); return true;
            }
            catch { return false; }
    }

    /// the start screen's line, once: the saves that changed here and on another device since it last said it (null: none)
    public static string? TakeNotice()
    {
        lock (gate)
            try
            {
                if (!File.Exists(ListFile)) return null;
                var l = JsonNode.Parse(File.ReadAllText(ListFile))!.AsArray();
                bool New(JsonNode? x) => x?["seen"]?.GetValue<bool>() != true && (string?)x?["whose"] != "away";   // (away: a question, TakeAway)
                if (l.FirstOrDefault(x => New(x) && (string?)x?["whose"] == "moved") is { } mv)
                {
                    mv["seen"] = true; File.WriteAllText(ListFile, l.ToJsonString(Pretty)); var nm = (string?)mv["name"] ?? "";
                    return Lang.Tr($"{nm}: استخدمنا اللي في السحابة، واللي كان في هالجهاز محفوظ في مجلد Backups", $"{nm}: the cloud's one is used now, and the one this device had is kept in the Backups folder");
                }
                var names = l.Where(New).Select(x => (string?)x!["name"] ?? "").Distinct().ToList(); if (names.Count == 0) return null;
                foreach (var x in l) x!["seen"] = true; File.WriteAllText(ListFile, l.ToJsonString(Pretty));
                return names.Count == 1
                    ? Lang.Tr($"ملف حفظ {names[0]} تغيّر في هالجهاز وفي جهاز ثاني: استخدمنا الأحدث، والثاني محفوظ في الإعدادات ← ملفات الحفظ ← استرجاع ملف حفظ", $"{names[0]}'s save changed here and on another device: the newer one is used, the other is kept in Settings > Saves > Restore a save")
                    : Lang.Tr($"{(names.Count == 2 ? "ملفين حفظ تغيّروا" : names.Count > 10 ? $"{names.Count} ملف حفظ تغيّرت" : $"{names.Count} ملفات حفظ تغيّرت")} في هالجهاز وفي جهاز ثاني: استخدمنا الأحدث، والثاني محفوظ في الإعدادات ← ملفات الحفظ ← استرجاع ملف حفظ", $"{names.Count} saves changed here and on another device: the newer ones are used, the others are kept in Settings > Saves > Restore a save");
            }
            catch { return null; }
    }
}
