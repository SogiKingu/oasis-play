// Players (Settings > Players), the same as Windows (Tools/GameLauncher/players.ps1): Tools/players.json, the same file and code on both systems.
//   "main" plays on the saves as they always were; every other player's saves are in <root>/Players/<id>/ (RetroArch, DuckStation, PCSX2),
//   or they are a user of their own in Lichii / Fritchii, Cemu and RPCS3 (the Switch shows their name).
//   The code: 4 controller presses (cross circle square triangle up down left right), kept as SHA-256 of "oasis-player|<id>|<presses joined by ,>".
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace OasisPlay;

/// a child's play time: minutes on a school day and on the weekend (0 = no limit), and the hours they may play ("" = any time)
public class Limit { public int school = 90, weekend = 180; public string from = "16:00", to = "21:00"; }
/// kind: "admin" (the first player always; opens Settings, adds a child's time), "player", "child" (play time limits)
public class Player { public string id = "", name = "", color = "#378ADD", code = "", where = "here", host = "", kind = ""; public string? yuzu; public Limit? limit; }

public static class Players
{
    static string FileName => Path.Combine(Paths.Root, "Tools", "players.json");
    static readonly System.Text.Json.JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    /// Settings' password ("<salt>:<sha256>", "" = none) and the weekend days ("frisat" / "satsun"): read by Load, written by Save
    public static string Pass = "", Weekend = "frisat";
    /// Settings turned friends on or off, or let children in or out: the games window goes by it at once
    public static Action? FriendsSwitched;
    public static (bool own, string current, List<Player> list) Load()
    {
        bool own = false; string cur = "main"; var list = new List<Player>(); Pass = ""; Weekend = "frisat"; ShareOnline = FriendsOn = true; FriendsKids = false;
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(FileName))!;
            own = (bool?)j["own"] ?? false; cur = (string?)j["current"] ?? "main";
            Pass = (string?)j["pass"] ?? ""; Weekend = (string?)j["weekend"] == "satsun" ? "satsun" : "frisat"; ShareOnline = (bool?)j["shareOnline"] ?? true; FriendsOn = (bool?)j["friends"] ?? true; FriendsKids = (bool?)j["friendsKids"] ?? false;
            foreach (var p in j["players"]?.AsArray() ?? new JsonArray())
                if ((string?)p?["id"] is { Length: > 0 } id)
                {
                    var l = p!["limit"];
                    list.Add(new Player { id = id, name = (string?)p!["name"] ?? "", color = (string?)p["color"] ?? "#378ADD", code = (string?)p["code"] ?? "", where = (string?)p["where"] ?? "here", host = (string?)p["host"] ?? "", yuzu = (string?)p["yuzu"], kind = (string?)p["kind"] ?? "",
                        limit = l == null ? null : new Limit { school = (int?)l["school"] ?? 0, weekend = (int?)l["weekend"] ?? 0, from = (string?)l["from"] ?? "", to = (string?)l["to"] ?? "" } });
                }
        }
        catch { }
        if (!list.Any(p => p.id == "main")) list.Insert(0, new Player { id = "main", name = Environment.UserName });
        if (!list.Any(p => p.id == cur && p.where != "online")) cur = "main";
        return (own, cur, list);
    }
    public static void Save(bool own, string current, List<Player> list)
    {
        var a = new JsonArray();
        foreach (var p in list)
        {
            var o = new JsonObject { ["id"] = p.id, ["name"] = p.name, ["color"] = p.color, ["code"] = p.code, ["where"] = p.where, ["host"] = p.host };
            if (p.yuzu != null) o["yuzu"] = p.yuzu;
            if (p.kind != "") o["kind"] = p.kind;
            if (p.limit != null) o["limit"] = new JsonObject { ["school"] = p.limit.school, ["weekend"] = p.limit.weekend, ["from"] = p.limit.from, ["to"] = p.limit.to };
            a.Add(o);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
        File.WriteAllText(FileName, new JsonObject { ["own"] = own, ["current"] = current, ["players"] = a, ["pass"] = Pass, ["weekend"] = Weekend, ["shareOnline"] = ShareOnline, ["friends"] = FriendsOn, ["friendsKids"] = FriendsKids }.ToJsonString(Json));
        SyncTile();
    }

    /// the "Switch player" tile in ES-DE (Linux only; Windows has no ES-DE since 0.23): the system "players" with one entry, only while accounts
    /// are on (no folder = ES-DE does not show it); picking it runs "oasis-play launch --emu players" ("Who are you?", then back to the games).
    /// Made again at every save of players.json and when Oasis Play opens; ES-DE shows a change at its next start.
    public static void SyncTile()
    {
        if (OperatingSystem.IsWindows()) return;   // (Windows: players.ps1 keeps its own; this one writes a Linux command into es_systems.xml)
        SyncSettingsTile();   // (the "Settings" tile: always there, made at the same times)
        try
        {
            var es = Path.Combine(Paths.Root, "ES-DE", "ES-DE"); var sysFile = Path.Combine(es, "custom_systems", "es_systems.xml");
            if (!File.Exists(sysFile)) return;
            var dir = Path.Combine(Paths.Root, "Tools", "players-tile");
            if (!AccountsOn()) { if (Directory.Exists(dir)) Directory.Delete(dir, true); return; }
            bool en = Lang.En; string name = en ? "Switch Player" : "غيّر اللاعب";
            string desc = en ? "Pick who plays now. Their saves and play time go with them." : "اختار مين يلعب الحين، وملفات حفظه ووقت لعبه يمشون معه.";
            Directory.CreateDirectory(dir);
            foreach (var f in Directory.GetFiles(dir)) if (Path.GetFileName(f) != name + ".player") File.Delete(f);   // (the other language's)
            var file = Path.Combine(dir, name + ".player"); if (!File.Exists(file)) File.WriteAllText(file, "");
            // its line in ES-DE (not marked "not a game": ES-DE greys those out, and the automatic collections are off; the theme hides its "1 game")
            var gl = Path.Combine(es, "gamelists", "players", "gamelist.xml"); Directory.CreateDirectory(Path.GetDirectoryName(gl)!);
            new System.Xml.Linq.XDocument(new System.Xml.Linq.XElement("gameList", new System.Xml.Linq.XElement("game",
                new System.Xml.Linq.XElement("path", "./" + name + ".player"), new System.Xml.Linq.XElement("name", name),
                new System.Xml.Linq.XElement("desc", desc)))).Save(gl);
            // the system, last in the list (Windows: build-esde.ps1)
            var app = Path.Combine(Paths.Root, "Tools", "oasis-play");
            var sys = new System.Xml.Linq.XElement("system", new System.Xml.Linq.XElement("name", "players"), new System.Xml.Linq.XElement("fullname", name),
                new System.Xml.Linq.XElement("systemsortname", "zzz"), new System.Xml.Linq.XElement("path", dir), new System.Xml.Linq.XElement("extension", ".player"),
                new System.Xml.Linq.XElement("command", new System.Xml.Linq.XAttribute("label", "Default"), $"\"{app}\" launch --emu players --rom %ROM%"),
                new System.Xml.Linq.XElement("platform", "ignore"), new System.Xml.Linq.XElement("theme", en ? "players-en" : "players"));   // (its picture has its name on it)
            var x = System.Xml.Linq.XDocument.Load(sysFile); var old = x.Root!.Elements("system").FirstOrDefault(s => (string?)s.Element("name") == "players");
            if (old == null || old.ToString() != sys.ToString()) { old?.Remove(); x.Root.Add(sys); x.Save(sysFile); }
        }
        catch (Exception e) { Ui.Log("players tile: " + e.Message); }
    }
    /// the "Settings" tile in ES-DE (Linux only): the system "settings" with one entry, always; picking it runs
    /// "oasis-play launch --emu settings": ES-DE closes, Settings open made for the games screen, and the games open again after (SettingsFromGames).
    /// After it the "Exit" tile ("launch --emu exit"): the games screen closes, like ES-DE's own Quit (for a controller, a TV, a handheld, Steam)
    public static void SyncSettingsTile()
    {
        try
        {
            var es = Path.Combine(Paths.Root, "ES-DE", "ES-DE"); var sysFile = Path.Combine(es, "custom_systems", "es_systems.xml");
            if (!File.Exists(sysFile)) return;
            bool en = Lang.En; var app = Path.Combine(Paths.Root, "Tools", "oasis-play");
            var x = System.Xml.Linq.XDocument.Load(sysFile); bool changed = false;
            foreach (var (id, full, sort, name, desc) in new[] {
                // (the description is a question: our ES-DE starts the tile's one entry straight from the tile and asks it first)
                ("settings", en ? "Settings" : "الإعدادات", "zzzz", en ? "Open Settings" : "افتح الإعدادات",
                 en ? "Are you sure you want to go to Settings?" : "متأكد تبغى تروح للإعدادات؟"),
                ("exit", en ? "Exit" : "خروج", "zzzzz", en ? "Close the games screen" : "اقفل شاشة الألعاب",
                 en ? "Are you sure you want to close the games screen?" : "متأكد تبغى تقفل شاشة الألعاب؟") })
            {
                var dir = Path.Combine(Paths.Root, "Tools", id + "-tile"); Directory.CreateDirectory(dir);
                foreach (var f in Directory.GetFiles(dir)) if (Path.GetFileName(f) != name + "." + id) File.Delete(f);   // (the other language's)
                var file = Path.Combine(dir, name + "." + id); if (!File.Exists(file)) File.WriteAllText(file, "");
                var gl = Path.Combine(es, "gamelists", id, "gamelist.xml"); Directory.CreateDirectory(Path.GetDirectoryName(gl)!);
                new System.Xml.Linq.XDocument(new System.Xml.Linq.XElement("gameList", new System.Xml.Linq.XElement("game",
                    new System.Xml.Linq.XElement("path", "./" + name + "." + id), new System.Xml.Linq.XElement("name", name),
                    new System.Xml.Linq.XElement("desc", desc)))).Save(gl);
                // the system, last in the list (Windows: build-esde.ps1)
                var sys = new System.Xml.Linq.XElement("system", new System.Xml.Linq.XElement("name", id), new System.Xml.Linq.XElement("fullname", full),
                    new System.Xml.Linq.XElement("systemsortname", sort), new System.Xml.Linq.XElement("path", dir), new System.Xml.Linq.XElement("extension", "." + id),
                    new System.Xml.Linq.XElement("command", new System.Xml.Linq.XAttribute("label", "Default"), $"\"{app}\" launch --emu {id} --rom %ROM%"),
                    new System.Xml.Linq.XElement("platform", "ignore"), new System.Xml.Linq.XElement("theme", en ? id + "-en" : id));   // (its picture has its name on it)
                var old = x.Root!.Elements("system").FirstOrDefault(s => (string?)s.Element("name") == id);
                if (old == null || old.ToString() != sys.ToString()) { old?.Remove(); x.Root.Add(sys); changed = true; }
            }
            if (changed) x.Save(sysFile);
        }
        catch (Exception e) { Ui.Log("settings tile: " + e.Message); }
    }
    /// the "Settings" tile, on its own after the launcher ended: ES-DE closes (like its Quit), Settings open made for the games screen
    /// (settings --from-games: full screen, "Save and back to games") and the games open again once no Settings window is left
    /// (the language switch and an update put in from Settings open it again). Under Steam this process keeps the game running meanwhile.
    public static void SettingsFromGames(int waitPid, bool exitOnly = false)
    {
        try { File.Delete(StayClosedFile); } catch { }   // (an old one)
        if (waitPid > 0) try { System.Diagnostics.Process.GetProcessById(waitPid).WaitForExit(120000); } catch { }
        var home = Path.Combine(Paths.Root, "ES-DE"); int pid = 0;
        foreach (var d in Directory.GetDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(d), out var n)) continue;
            try { var a = File.ReadAllText(Path.Combine(d, "cmdline")).Split('\0', StringSplitOptions.RemoveEmptyEntries); int h = Array.IndexOf(a, "--home"); if (h >= 0 && h + 1 < a.Length && a[h + 1].TrimEnd('/') == home && !a[0].EndsWith("oasis-play")) { pid = n; break; } } catch { }
        }
        if (pid > 0)
        {
            Thread.Sleep(1500);   // ES-DE back after the "game"
            try { System.Diagnostics.Process.Start("kill", new[] { "-TERM", pid.ToString() })!.WaitForExit(); } catch { }   // like its Quit (SDL: SIGTERM = quit; its lists were already kept)
            try { if (!System.Diagnostics.Process.GetProcessById(pid).WaitForExit(15000)) { Ui.Log("settings tile: ES-DE did not close"); return; } } catch { }
        }
        if (exitOnly) { Ui.Log("exit tile: ES-DE closed"); return; }   // the "Exit" tile: only that
        var app = Path.Combine(Paths.Root, "Tools", "oasis-play"); if (!File.Exists(app)) app = Environment.ProcessPath!;
        Ui.Log("settings tile: ES-DE closed, Settings");
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(app) { UseShellExecute = false, ArgumentList = { "settings", "--from-games" } })!.WaitForExit(); } catch (Exception e) { Ui.Log("settings tile: " + e.Message); }
        // a Settings window opened again by itself: wait until none has been open for 3 s in a row (at most 3 hours)
        bool Open() => Directory.GetDirectories("/proc").Any(d => { try { var a = File.ReadAllText(Path.Combine(d, "cmdline")).Split('\0', StringSplitOptions.RemoveEmptyEntries); return a.Length > 1 && a[0].EndsWith("oasis-play") && a[1] == "settings"; } catch { return false; } });
        var t0 = DateTime.Now; int quiet = 0; while (quiet < 3 && (DateTime.Now - t0).TotalHours < 3) { Thread.Sleep(1000); quiet = Open() ? 0 : quiet + 1; }
        if (File.Exists(StayClosedFile)) { try { File.Delete(StayClosedFile); } catch { } Ui.Log("settings tile: closed with \"Close\", the games stay closed"); return; }
        Ui.Log("settings tile: Settings closed, the games again");
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(app) { UseShellExecute = false, ArgumentList = { "play" } }); } catch (Exception e) { Ui.Log("settings tile: " + e.Message); }
    }
    /// written by "Close" in Settings opened from the games screen (SettingsView): the games stay closed after them
    public static string StayClosedFile => Path.Combine(Path.GetTempPath(), "oasis-stay-closed");
    /// the player whose saves this game uses ("main" when "own saves" is off)
    /// a visitor signed in on this PC with their own friends account (Library/LibraryFriends.cs): until they leave or Oasis Play closes they
    /// are the one who plays, on saves of their own (<root>/Players/g-<name>), found again on their next visit. Not in players.json.
    /// (Linux: the launcher is told by OASIS_GUEST)
    public static string? Guest = Environment.GetEnvironmentVariable("OASIS_GUEST") is { Length: > 0 } g && System.Text.RegularExpressions.Regex.IsMatch(g, "^[A-Za-z0-9_]{3,16}$") ? g : null;
    static Player? GuestPlayer()
    {
        if (Guest is not { } n) return null; var p = new Player { id = "g-" + n.ToLowerInvariant(), name = n, color = "#8A93AA", kind = "player" };
        try { var f = Path.Combine(Base(p)!, "switch-user.txt"); if (File.Exists(f)) p.yuzu = File.ReadAllText(f).Trim(); } catch { }
        return p;
    }
    /// this player's Switch user kept (players.json; a guest: a file in their folder)
    public static void KeepYuzu(Player p)
    {
        if (p.id.StartsWith("g-")) { Directory.CreateDirectory(Base(p)!); File.WriteAllText(Path.Combine(Base(p)!, "switch-user.txt"), p.yuzu ?? ""); return; }
        var (own, cur, list) = Load(); if (list.Find(x => x.id == p.id) is { } me && me.yuzu != p.yuzu) { me.yuzu = p.yuzu; Save(own, cur, list); }
    }
    public static Player Current() { if (GuestPlayer() is { } gp) return gp; var (own, cur, list) = Load(); var id = own ? cur : "main"; return list.First(p => p.id == id); }

    // ---------- accounts (the same rules as Windows, players.ps1)
    public static string Kind(Player? p) => p == null ? "player" : p.id == "main" ? "admin" : p.kind is "admin" or "child" ? p.kind : "player";
    public static bool HasChild(List<Player> list) => list.Any(p => p.where != "online" && Kind(p) == "child");
    /// "Who are you?" shows (and play time is counted per player) when every player has their own saves, or when there is a child
    public static bool AccountsOn() { var (own, _, list) = Load(); return (own || HasChild(list)) && list.Count(p => p.where != "online") > 1; }
    /// who plays now (for play time; the saves follow Current)
    public static Player Active() { if (GuestPlayer() is { } gp) return gp; var on = AccountsOn(); var (_, cur, list) = Load(); var id = on ? cur : "main"; return list.First(p => p.id == id); }
    static string PassHash(string salt, string pass) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"oasis-settings|{salt}|{pass}"))).ToLowerInvariant();
    public static string NewPass(string pass) { var salt = Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant(); return salt + ":" + PassHash(salt, pass); }
    public static bool PassOk(string value, string pass) { if (value == "") return true; var s = value.Split(':', 2); return s.Length == 2 && PassHash(s[0], pass) == s[1]; }

    // ---------- play time: Tools/playtime.json, the same file as Windows:
    //   { "days": { "<id>": { "yyyy-MM-dd": seconds } }, "extra": { "<id>": { "grant": "<until>" } }, "games": { "<id>": { "<game file>": { "secs": n, "last": "...", "n": times } } },
    //     "gdays": { "<id>": { "yyyy-MM-dd": { "<game file>": seconds } } } }   (gdays: the play time report, game by game for each day)
    static string TimeFile => Path.Combine(Paths.Root, "Tools", "playtime.json");
    public static JsonObject PlayTime()
    {
        JsonObject j; try { j = JsonNode.Parse(File.ReadAllText(TimeFile))!.AsObject(); } catch { j = new JsonObject(); }
        foreach (var k in new[] { "days", "extra", "games", "gdays" }) if (j[k] is not JsonObject) j[k] = new JsonObject();
        return j;
    }
    static void SavePlayTime(JsonObject j)
    {
        var old = DateTime.Now.AddDays(-60).ToString("yyyy-MM-dd");   // days older than 60 days go (the totals per game stay)
        foreach (var k in new[] { "days", "gdays" }) foreach (var id in j[k]!.AsObject().ToList()) foreach (var d in id.Value!.AsObject().Select(x => x.Key).ToList()) if (string.CompareOrdinal(d, old) < 0) id.Value!.AsObject().Remove(d);
        Directory.CreateDirectory(Path.GetDirectoryName(TimeFile)!); File.WriteAllText(TimeFile, j.ToJsonString(Json));
    }
    static JsonObject Sub(JsonObject j, string k, string id) { var o = j[k]!.AsObject(); if (o[id] is not JsonObject s) { s = new JsonObject(); o[id] = s; } return s; }
    public static int DaySeconds(JsonObject j, string id, DateTime day) => (int?)j["days"]?[id]?[day.ToString("yyyy-MM-dd")] ?? 0;
    /// a game was played from start to end: the seconds go to each day they fell on, and to the game's total
    public static void AddPlayTime(string id, string game, DateTime start, DateTime end)
    {
        if (id == "" || id.StartsWith("g-") || end <= start) return;   // (a visitor's time is not this home's)
        var j = PlayTime(); var days = Sub(j, "days", id); var gdays = Sub(j, "gdays", id);
        for (var s = start; s < end;)
        {
            var next = s.Date.AddDays(1); if (end < next) next = end; var k = s.ToString("yyyy-MM-dd"); int sec = (int)(next - s).TotalSeconds;
            days[k] = ((int?)days[k] ?? 0) + sec;
            if (game != "") { if (gdays[k] is not JsonObject gd) { gd = new JsonObject(); gdays[k] = gd; } gd[game] = ((int?)gd[game] ?? 0) + sec; }
            s = next;
        }
        if (game != "") { var g = Sub(j, "games", id); g[game] = new JsonObject { ["secs"] = ((int?)g[game]?["secs"] ?? 0) + (int)(end - start).TotalSeconds, ["last"] = end.ToString("s"), ["n"] = ((int?)g[game]?["n"] ?? 0) + 1 }; }
        SavePlayTime(j);
    }
    /// the admin let a child play `minutes` more from now (past today's time and hours)
    public static void Grant(string id, int minutes) { var j = PlayTime(); Sub(j, "extra", id)["grant"] = DateTime.Now.AddMinutes(minutes).ToString("s"); SavePlayTime(j); }
    static bool IsWeekend(DateTime d) => Weekend == "satsun" ? d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday : d.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday;
    /// today's minutes for a child (0 = no limit); Load first (the weekend days)
    public static int DayLimit(Player p, DateTime day) => Kind(p) != "child" || p.limit == null ? 0 : IsWeekend(day) ? p.limit.weekend : p.limit.school;
    /// may this player play now, and until when (null = no end); left = minutes (-1 = no limit); why = "time" / "hours"
    public static (bool ok, string why, DateTime? until, int left) Allowance(Player p, DateTime now)
    {
        if (Kind(p) != "child" || p.limit == null) return (true, "", null, -1);
        Load(); var j = PlayTime();
        if (DateTime.TryParse((string?)j["extra"]?[p.id]?["grant"], out var g) && g > now) return (true, "", g, (int)Math.Ceiling((g - now).TotalMinutes));
        DateTime? until = null; int left = -1; int lim = DayLimit(p, now);
        if (lim > 0)
        {
            int l = lim - (int)Math.Ceiling(DaySeconds(j, p.id, now) / 60.0);
            if (l <= 0) return (false, "time", null, 0);
            until = now.AddMinutes(l); left = l;
        }
        if (p.limit.from != "" && p.limit.to != "" && TimeSpan.TryParse(p.limit.from, out var f) && TimeSpan.TryParse(p.limit.to, out var t))
        {
            if (now < now.Date + f || now >= now.Date + t) return (false, "hours", null, 0);
            var end = now.Date + t; if (until == null || end < until) { until = end; left = (int)Math.Floor((end - now).TotalMinutes); }
        }
        return (true, "", until, left);
    }
    /// "1 h 20 min" / "ساعة و20 دقيقة"
    public static string Minutes(int m, bool en)
    {
        int h = m / 60, mm = m % 60;
        if (en) return string.Join(" ", new[] { h > 0 ? h + " h" : "", mm > 0 || h == 0 ? mm + " min" : "" }.Where(x => x != ""));
        string hs = h == 0 ? "" : h == 1 ? "ساعة" : h == 2 ? "ساعتين" : h + " ساعات";
        string ms = mm == 0 ? "" : mm == 1 ? "دقيقة" : mm == 2 ? "دقيقتين" : mm <= 10 ? mm + " دقايق" : mm + " دقيقة";
        return hs != "" && ms != "" ? hs + " و" + ms : hs != "" ? hs : ms != "" ? ms : "0 دقيقة";
    }
    // ---------- every player's own favorites and last played in ES-DE (like Windows players.ps1 Switch-EsdeLists): Tools/player-lists.json
    //   { "owner": "<id whose marks are in ES-DE's lists now>", "lists": { "<id>": { "<system>|<path>": { "favorite": "true", ... } } } }
    //   Only while ES-DE is closed: the marks in the lists go to their owner, and the new player's go in.
    static readonly string[] ListFields = { "favorite", "lastplayed", "playcount" };
    static string ListsFile => Path.Combine(Paths.Root, "Tools", "player-lists.json");
    public static string ListsOwner() { try { return (string?)JsonNode.Parse(File.ReadAllText(ListsFile))?["owner"] ?? "main"; } catch { return "main"; } }
    /// the player whose lists ES-DE should show now (accounts off: the first player's, as always)
    public static string ListsWanted() { var (_, cur, _) = Load(); return AccountsOn() ? cur : "main"; }
    public static bool SwapLists(string to)
    {
        JsonObject j; try { j = JsonNode.Parse(File.ReadAllText(ListsFile))!.AsObject(); } catch { j = new JsonObject(); }
        var owner = (string?)j["owner"] ?? "main"; if (owner == to) return false;
        var lists = j["lists"] as JsonObject ?? new JsonObject(); var want = lists[to] as JsonObject ?? new JsonObject(); var mine = new JsonObject();
        var dir = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "gamelists");
        foreach (var gl in Directory.Exists(dir) ? Directory.GetFiles(dir, "gamelist.xml", SearchOption.AllDirectories) : Array.Empty<string>())
        {
            var sys = Path.GetFileName(Path.GetDirectoryName(gl)!); if (sys is "players" or "settings" or "exit") continue;
            System.Xml.Linq.XDocument x; try { x = System.Xml.Linq.XDocument.Load(gl, System.Xml.Linq.LoadOptions.PreserveWhitespace); } catch { continue; }
            bool changed = false;
            foreach (var g in x.Root!.Elements().Where(e => e.Name == "game" || e.Name == "folder"))
            {
                var path = (string?)g.Element("path"); if (string.IsNullOrEmpty(path)) continue; var key = sys + "|" + path;
                var e = new JsonObject();
                foreach (var n in ListFields)
                    if (g.Element(n) is { } node) { e[n] = node.Value; if (node.PreviousNode is System.Xml.Linq.XText ws && string.IsNullOrWhiteSpace(ws.Value)) ws.Remove(); node.Remove(); changed = true; }
                if (e.Count > 0) mine[key] = e;
                if (want[key] is JsonObject w)
                {
                    var last = g.LastNode as System.Xml.Linq.XText; var pad = last != null && string.IsNullOrWhiteSpace(last.Value) ? last.Value : "\n  ";
                    foreach (var n in ListFields)
                        if ((string?)w[n] is { Length: > 0 } v) { var add = new object[] { new System.Xml.Linq.XText(pad + "  "), new System.Xml.Linq.XElement(n, v) }; if (last != null && string.IsNullOrWhiteSpace(last.Value)) last.AddBeforeSelf(add); else g.Add(add); changed = true; }
                }
            }
            if (changed) x.Save(gl, System.Xml.Linq.SaveOptions.DisableFormatting);
        }
        lists[owner] = mine; lists.Remove(to);
        Directory.CreateDirectory(Path.GetDirectoryName(ListsFile)!);
        File.WriteAllText(ListsFile, new JsonObject { ["owner"] = to, ["lists"] = lists.DeepClone() }.ToJsonString(Json));
        return true;
    }
    /// after "Switch player" (the ES-DE tile or the game menu): ES-DE closes and opens again with the new player's lists, in its own process
    /// (oasis-play esde-restart --wait <this pid>). Under Steam it stays open (Steam would count it as the game ending): the lists follow at the next start.
    public static void RestartEsDeLater()
    {
        try { if (ListsOwner() == ListsWanted() || Start.BrowserOpen()) return; System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "esde-restart", "--wait", Environment.ProcessId.ToString() } }); }   // (the game browser takes the new lists itself when the game closes: LibraryWindow.Play)
        catch (Exception e) { Ui.Log("esde restart: " + e.Message); }
    }
    public static void RestartEsDe(int waitPid)
    {
        if (waitPid > 0) try { System.Diagnostics.Process.GetProcessById(waitPid).WaitForExit(120000); } catch { }
        var to = ListsWanted(); if (ListsOwner() == to) return;
        // ES-DE: the process started with --home <root>/ES-DE (Program "play")
        var home = Path.Combine(Paths.Root, "ES-DE"); int pid = 0; string[] argv = Array.Empty<string>();
        foreach (var d in Directory.GetDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(d), out var n)) continue;
            try { var a = File.ReadAllText(Path.Combine(d, "cmdline")).Split('\0', StringSplitOptions.RemoveEmptyEntries); int h = Array.IndexOf(a, "--home"); if (h >= 0 && h + 1 < a.Length && a[h + 1].TrimEnd('/') == home && Path.GetFileName(a[0]).StartsWith("es-de", StringComparison.OrdinalIgnoreCase)) { pid = n; argv = a; break; } } catch { }
        }
        if (pid == 0) { SwapLists(to); Ui.Log("esde restart: ES-DE closed, lists -> " + to); return; }
        try { if (File.ReadAllText($"/proc/{pid}/environ").Split('\0').Any(v => v.StartsWith("SteamGameId=") || v.StartsWith("SteamAppId="))) { Ui.Log("esde restart: under Steam, the lists follow at the next start"); return; } } catch { }
        Thread.Sleep(1500);   // ES-DE back after the game
        try { System.Diagnostics.Process.Start("kill", new[] { "-TERM", pid.ToString() })!.WaitForExit(); } catch { }   // like its Quit (SDL: SIGTERM = quit; its lists were already kept)
        try { if (!System.Diagnostics.Process.GetProcessById(pid).WaitForExit(15000)) { Ui.Log("esde restart: ES-DE did not close"); return; } } catch { }
        SwapLists(to); Ui.Log("esde restart: lists -> " + to);
        var psi = new System.Diagnostics.ProcessStartInfo(Paths.EsDe) { UseShellExecute = false }; foreach (var a in argv.Skip(1)) psi.ArgumentList.Add(a);
        Paths.AppImageEnv(psi); System.Diagnostics.Process.Start(psi);
    }
    // ---------- the play time report (Settings > Players)
    /// the week starts on Sunday when the weekend is Friday and Saturday, else on Monday (Load first)
    public static DateTime WeekStart(DateTime d) { int first = Weekend == "satsun" ? 1 : 0; return d.Date.AddDays(-(((int)d.DayOfWeek - first + 7) % 7)); }
    public static string DayName(DateTime d, bool en) => en ? d.ToString("ddd", System.Globalization.CultureInfo.InvariantCulture) : new[] { "الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت" }[(int)d.DayOfWeek];
    /// "29 نوفمبر" / "Nov 29" (the Gregorian months: an Arabic culture would give the Hijri calendar)
    public static string ShortDate(DateTime d, bool en) => en ? d.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)
        : d.Day + " " + new[] { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" }[d.Month - 1];
    static readonly Dictionary<string, Dictionary<string, string>> titles = new(); static Dictionary<string, string>? sysNames;
    /// a played game's name as ES-DE shows it, and its system's name: "Games/<system>/<file>" (as the launcher keeps it) -> (name, system)
    public static (string name, string sys) GameTitle(string key)
    {
        var parts = key.Replace('\\', '/').Split('/'); var name = Path.GetFileNameWithoutExtension(parts[^1]); var sys = "";
        int ix = Array.FindIndex(parts, x => x.Equals("Games", StringComparison.OrdinalIgnoreCase)); if (ix < 0) ix = Array.FindIndex(parts, x => x.Equals("roms", StringComparison.OrdinalIgnoreCase));
        if (ix < 0 || ix + 2 >= parts.Length) return (name, sys);
        sys = parts[ix + 1]; var rel = "./" + string.Join("/", parts[(ix + 2)..]); var es = Path.Combine(Paths.Root, "ES-DE", "ES-DE");
        if (!titles.TryGetValue(sys, out var m))
        {
            m = new(); titles[sys] = m;
            try { foreach (var g in System.Xml.Linq.XDocument.Load(Path.Combine(es, "gamelists", sys, "gamelist.xml")).Root!.Elements("game")) if ((string?)g.Element("path") is { } p && (string?)g.Element("name") is { } n) m[p] = n; } catch { }
        }
        if (m.TryGetValue(rel, out var nm)) name = nm;
        if (sysNames == null) { sysNames = new(); try { foreach (var s in System.Xml.Linq.XDocument.Load(Path.Combine(es, "custom_systems", "es_systems.xml")).Root!.Elements("system")) if ((string?)s.Element("name") is { } sn) sysNames[sn] = (string?)s.Element("fullname") ?? sn; } catch { } }
        if (sysNames.TryGetValue(sys, out var fn)) sys = fn;
        return (name, sys);
    }
    public static string? Base(Player? p) => p == null || p.id == "main" ? null : Path.Combine(Paths.Root, "Players", p.id);
    public static string CodeHash(string id, IEnumerable<string> presses) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"oasis-player|{id}|{string.Join(",", presses)}"))).ToLowerInvariant();
    public static string NewId(List<Player> list) { int n = 2; while (list.Any(p => p.id == "p" + n)) n++; return "p" + n; }

    // ---------- online accounts per player (like Windows, players.ps1): RPCS3's RPCN, Lichii's Nextendo, Cemu's Pretendo
    // ShareOnline (players.json "shareOnline", on when missing): every player plays online with the first player's (main's) sign-ins.
    // Off: each player signs in with their own (Settings > Players > Online accounts); until they do, they play without online.
    //   RPCS3 has one sign-in for all its users (rpcn.yml): each player's is kept in <root>/Players/<id>/Online/rpcn.yml, put in place before their game
    //   Lichii has one per Switch user (nextendo/<user>.json): sharing puts a copy of main's in the player's user
    //   Cemu has one per user (its account.dat): sharing copies main's sign-in lines into the player's
    // <root>/Players/online-accounts.json: whose RPCN sign-in RPCS3 has now ("rpcs3"), the players whose Nextendo file is a copy of main's ("nxCopies")
    public static bool ShareOnline = true;
    /// play with a friend outside the home and the friends list (Online.cs, Friends.cs; players.json "friends", on when missing:
    /// nothing goes out before the player opens the friends list or picks «العب مع صاحبك»), and whether a child may too
    /// ("friendsKids", off when missing: only the admin turns it on, in Settings > Players)
    public static bool FriendsOn, FriendsKids;
    public static bool FriendsFor(Player? p) => FriendsOn && (Kind(p) != "child" || FriendsKids);
    static string StateFile => Path.Combine(Paths.Root, "Players", "online-accounts.json");
    static JsonObject OnlineState() { try { if (File.Exists(StateFile) && JsonNode.Parse(File.ReadAllText(StateFile)) is JsonObject o) return o; } catch { } return new JsonObject { ["rpcs3"] = "main", ["nxCopies"] = new JsonArray() }; }
    static void SaveOnlineState(JsonObject o) { Directory.CreateDirectory(Path.GetDirectoryName(StateFile)!); File.WriteAllText(StateFile, o.ToJsonString()); }
    /// whose sign-ins this player plays online with: main's (the first player, or sharing on), or their own
    public static string OnlineUser(Player? p) => p == null || p.id == "main" || ShareOnline ? "main" : p.id;

    static string RpcnKept(string id) => Path.Combine(Paths.Root, "Players", id, "Online", "rpcn.yml");
    static bool RpcnSigned(string f) => File.Exists(f) && System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f), @"(?m)^NPID:[ \t]*""?[^""\s]");
    /// RPCS3: the sign-in of this user in rpcn.yml (the one there goes back to its owner first); none yet = an empty one. RPCN stays on
    /// (the setup's choice, Tools/emu-settings.json) only with a sign-in: without one RPCS3 starts the game offline. Returns: signed in
    public static bool UseRpcs3Online(string user)
    {
        var live = Path.Combine(Setup.EmuDirs.RpCfg, "rpcn.yml");
        var st = OnlineState(); var have = (string?)st["rpcs3"] ?? "main";
        if (have != user)
        {
            if (File.Exists(live)) { var k = RpcnKept(have); Directory.CreateDirectory(Path.GetDirectoryName(k)!); File.Copy(live, k, true); }
            var mine = RpcnKept(user);
            if (File.Exists(mine)) File.Copy(mine, live, true);
            else if (File.Exists(live)) File.WriteAllText(live, System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(live), @"(?m)^(NPID|Password|Token):[^\r\n]*", "$1: \"\""));
            st["rpcs3"] = user; SaveOnlineState(st);
        }
        var signed = RpcnSigned(live);
        bool? on = null; try { on = (bool?)JsonNode.Parse(File.ReadAllText(Path.Combine(Paths.Root, "Tools", "emu-settings.json")))?["RPCS3"]?["online"]; } catch { }
        var yml = Path.Combine(Setup.EmuDirs.RpCfg, "config.yml");
        if (on != null && File.Exists(yml))
        {
            var (net, psn) = on == true && signed ? ("Connected", "RPCN") : ("Disconnected", "Disconnected");
            var t = File.ReadAllText(yml);
            var n = System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(t, @"(?m)^(\s+Internet enabled:) [^\r\n]*", "$1 " + net), @"(?m)^(\s+PSN status:) [^\r\n]*", "$1 " + psn);
            if (n != t) File.WriteAllText(yml, n);
        }
        return signed;
    }
    /// does this user have an RPCN sign-in (in RPCS3 now, or kept)
    public static bool TestRpcs3Online(string user) => RpcnSigned(((string?)OnlineState()["rpcs3"] ?? "main") == user ? Path.Combine(Setup.EmuDirs.RpCfg, "rpcn.yml") : RpcnKept(user));

    // Lichii: a Switch user's Nextendo file is named by the user's id; the ways an id can be written (as kept in profiles.dat, as Lichii writes it, ...)
    static string[] UuidForms(string hex)
    {
        var b = Enumerable.Range(0, 16).Select(i => hex.Substring(i * 2, 2)).ToArray();
        string swap = string.Concat(b[8..].Reverse()) + string.Concat(b[..8].Reverse()), rev = string.Concat(b.Reverse());
        static string Dash(string h) => $"{h[..8]}-{h[8..12]}-{h[12..16]}-{h[16..20]}-{h[20..]}";
        return new[] { hex, swap, rev, Dash(hex), Dash(swap), Dash(rev) };
    }
    static string NxDir => Path.Combine(Setup.EmuDirs.LiCfg, "nextendo");
    static (string file, int form, bool upper)? FindNextendo(string? hex)
    {
        if (string.IsNullOrEmpty(hex) || !Directory.Exists(NxDir)) return null;
        var forms = UuidForms(hex);
        foreach (var f in Directory.GetFiles(NxDir, "*.json"))
        {
            var bn = Path.GetFileNameWithoutExtension(f);
            for (int i = 0; i < forms.Length; i++) if (string.Equals(bn, forms[i], StringComparison.OrdinalIgnoreCase)) return (f, i, bn.Any(c => c is >= 'A' and <= 'F'));
        }
        return null;
    }
    static string? FirstYuzu() { try { var b = File.ReadAllBytes(YuzuFile); var s = YuzuSlots(b); return s.Count == 0 ? null : Convert.ToHexString(b, 0x10 + s[0] * 0xC8, 16).ToLowerInvariant(); } catch { return null; } }
    /// sharing on: the player's Switch user gets a copy of main's (the first user's) Nextendo sign-in; off: that copy goes (their own stays)
    public static void UseLichiiOnline(Player p, string user)
    {
        if (p.id == "main" || p.yuzu == null) return;
        var st = OnlineState(); var copies = (st["nxCopies"] as JsonArray)?.Select(x => (string?)x).Where(x => x != null).Cast<string>().ToList() ?? new();
        var mine = FindNextendo(p.yuzu);
        if (user == "main")
        {
            var theirs = FindNextendo(FirstYuzu()); if (theirs == null) return;
            if (mine != null && !copies.Contains(p.id)) return;   // they signed in with their own: it stays
            var name = UuidForms(p.yuzu)[theirs.Value.form]; if (theirs.Value.upper) name = name.ToUpperInvariant();
            File.Copy(theirs.Value.file, Path.Combine(NxDir, name + ".json"), true);
            if (!copies.Contains(p.id)) { copies.Add(p.id); st["nxCopies"] = new JsonArray(copies.Select(x => (JsonNode)x).ToArray()); SaveOnlineState(st); }
        }
        else if (copies.Contains(p.id))
        {
            if (mine != null) File.Delete(mine.Value.file);
            copies.Remove(p.id); st["nxCopies"] = new JsonArray(copies.Select(x => (JsonNode)x).ToArray()); SaveOnlineState(st);
        }
    }
    public static bool TestLichiiOnline(Player p) => FindNextendo(p.id == "main" ? FirstYuzu() : p.yuzu) != null;
    /// Lichii opens on this Switch user next time (its place among the users; 0 = the first, main's)
    public static void SetLichiiCurrentUser(int index)
    {
        var f = Path.Combine(Setup.EmuDirs.LiCfg, "qt-config.ini"); if (!File.Exists(f)) return;
        var t = File.ReadAllText(f); var n = System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(t, @"(?m)^current_user\\default=.*$", @"current_user\default=false"), @"(?m)^current_user=.*$", "current_user=" + index);
        if (n != t) File.WriteAllText(f, n);
    }

    /// Cemu: sharing copies main's sign-in lines (Pretendo) into the player's account.dat; off: a copy of main's is taken out again
    public static void UseCemuOnline(Player p, uint cid, string user)
    {
        if (p.id == "main") return;
        var act = Path.Combine(Setup.EmuDirs.Mlc, "usr/save/system/act"); if (!Directory.Exists(act)) return;
        string? Dat(uint id) => Directory.GetDirectories(act).Where(d => string.Equals(Path.GetFileName(d), id.ToString("x8"), StringComparison.OrdinalIgnoreCase)).Select(d => Path.Combine(d, "account.dat")).FirstOrDefault(File.Exists);
        var mf = Dat(0x80000001); var pf = Dat(cid); if (mf == null || pf == null) return;
        string[] keys = { "AccountId", "PrincipalId", "IsPasswordCacheEnabled", "AccountPasswordCache", "EmailAddress" };
        static Dictionary<string, string> Read(string f) => File.ReadAllLines(f).Select(l => l.Split('=', 2)).Where(a => a.Length == 2).GroupBy(a => a[0]).ToDictionary(g => g.Key, g => g.First()[1]);
        var mm = Read(mf); var pm = Read(pf);
        static bool Signed(Dictionary<string, string> m) => m.TryGetValue("PrincipalId", out var v) && v.Trim('0') != "";
        Dictionary<string, string>? want = null;
        if (user == "main") { if (Signed(mm)) want = keys.ToDictionary(k => k, k => mm.GetValueOrDefault(k, "")); }
        else if (Signed(mm) && pm.GetValueOrDefault("PrincipalId") == mm["PrincipalId"])
            want = new() { ["AccountId"] = "oasis" + p.id, ["PrincipalId"] = "0", ["IsPasswordCacheEnabled"] = "0", ["AccountPasswordCache"] = new string('0', mm.GetValueOrDefault("AccountPasswordCache", "").Length), ["EmailAddress"] = "" };
        if (want == null) return;
        File.WriteAllLines(pf, File.ReadAllLines(pf).Select(l => { var a = l.Split('=', 2); return a.Length == 2 && want.ContainsKey(a[0]) ? $"{a[0]}={want[a[0]]}" : l; }));
    }

    // ---------- Lichii / Fritchii: profiles.dat = 0x10 header + 8 users of 0xC8 (uuid 16, uuid2 16, timestamp 8, name 32 UTF-8, extra 0x80)
    static string YuzuFile => Path.Combine(Setup.EmuDirs.LiData, "nand/system/save/8000000000000010/su/avators/profiles.dat");
    static List<int> YuzuSlots(byte[] b) { var l = new List<int>(); for (int i = 0; i < 8; i++) { int o = 0x10 + i * 0xC8; if (o + 0xC8 <= b.Length && b.Skip(o).Take(16).Any(x => x != 0)) l.Add(i); } return l; }
    /// this player's Switch user (made the first time, with their name): its place among the users (Lichii's current_user); p.yuzu keeps its uuid
    public static int YuzuUser(Player p)
    {
        if (p.id == "main" || !File.Exists(YuzuFile)) return 0;
        var b = File.ReadAllBytes(YuzuFile); int slot = -1;
        void Name(int o) { var nb = new byte[32]; var nm = Encoding.UTF8.GetBytes(p.name); Array.Copy(nm, nb, Math.Min(31, nm.Length)); Array.Copy(nb, 0, b, o + 40, 32); }
        for (int i = 0; i < 8 && p.yuzu != null; i++) { int o = 0x10 + i * 0xC8; if (o + 0xC8 <= b.Length && Convert.ToHexString(b, o, 16).ToLowerInvariant() == p.yuzu) { slot = i; Name(o); break; } }
        if (slot < 0)
            for (int i = 0; i < 8; i++)
            {
                int o = 0x10 + i * 0xC8; if (o + 0xC8 > b.Length || b.Skip(o).Take(16).Any(x => x != 0)) continue;
                var g = Guid.NewGuid().ToByteArray(); Array.Copy(g, 0, b, o, 16); Array.Copy(g, 0, b, o + 16, 16);
                Array.Copy(BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds()), 0, b, o + 32, 8); Name(o);
                slot = i; p.yuzu = Convert.ToHexString(g).ToLowerInvariant(); break;
            }
        if (slot < 0) return 0;   // all 8 taken: the first user
        File.WriteAllBytes(YuzuFile, b);
        return YuzuSlots(b).IndexOf(slot);
    }
    // ---------- RPCS3: dev_hdd0/home/<8 digits> with "localusername"; main = 00000001
    public static string Rpcs3User(Player p)
    {
        if (p.id == "main") return "00000001";
        var home = Path.Combine(Setup.EmuDirs.Rp, "dev_hdd0/home"); var tag = "oasis:" + p.id;
        foreach (var d in Directory.Exists(home) ? Directory.GetDirectories(home) : Array.Empty<string>())
            if (File.Exists(Path.Combine(d, "oasis.txt")) && File.ReadAllText(Path.Combine(d, "oasis.txt")).Trim() == tag) { File.WriteAllText(Path.Combine(d, "localusername"), p.name); return Path.GetFileName(d); }
        int n = 2; while (Directory.Exists(Path.Combine(home, n.ToString("D8")))) n++; var id = n.ToString("D8"); var dir = Path.Combine(home, id);
        Directory.CreateDirectory(Path.Combine(dir, "savedata")); Directory.CreateDirectory(Path.Combine(dir, "trophy"));
        File.WriteAllText(Path.Combine(dir, "localusername"), p.name); File.WriteAllText(Path.Combine(dir, "oasis.txt"), tag);
        return id;
    }
    // ---------- Cemu: mlc01/usr/save/system/act/8000000N/account.dat (a copy of the first, its id, name and uuid changed)
    public static uint CemuUser(Player p)
    {
        if (p.id == "main") return 0x80000001;
        var act = Path.Combine(Setup.EmuDirs.Mlc, "usr/save/system/act"); var tag = "oasis:" + p.id;
        foreach (var d in Directory.Exists(act) ? Directory.GetDirectories(act) : Array.Empty<string>())
            if (File.Exists(Path.Combine(d, "oasis.txt")) && File.ReadAllText(Path.Combine(d, "oasis.txt")).Trim() == tag) return Convert.ToUInt32(Path.GetFileName(d), 16);
        var src = Path.Combine(act, "80000001/account.dat"); if (!File.Exists(src)) return 0x80000001;
        int n = 2; while (Directory.Exists(Path.Combine(act, "8" + n.ToString("X7")))) n++; var hex = "8" + n.ToString("X7");
        var mii = Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(p.name[..Math.Min(10, p.name.Length)])).ToLowerInvariant();
        var lines = File.ReadAllLines(src).Select(l => l.StartsWith("PersistentId=") ? "PersistentId=" + hex.ToLowerInvariant() : l.StartsWith("Uuid=") ? "Uuid=" + Convert.ToHexString(Guid.NewGuid().ToByteArray()).ToLowerInvariant()
            : l.StartsWith("AccountId=") ? "AccountId=oasis" + p.id : l.StartsWith("MiiName=") ? "MiiName=" + mii : l);
        var dir = Path.Combine(act, hex); Directory.CreateDirectory(dir); File.WriteAllLines(Path.Combine(dir, "account.dat"), lines); File.WriteAllText(Path.Combine(dir, "oasis.txt"), tag);
        return Convert.ToUInt32(hex, 16);
    }

    /// before a game: each emulator keeps this player's saves apart (main: back to the emulator's own places). RetroArch gets lines for its settings,
    /// RPCS3 its user, through the two outputs.
    public static void Apply(string emu, out List<string> raLines, out string? rpcs3User)
    {
        raLines = new(); rpcs3User = null;
        var p = Current(); var b = Base(p);
        string Dir(string rel) { var d = Path.Combine(b!, rel); Directory.CreateDirectory(d); return d; }
        static string SetKey(string t, string sec, string key, string val)
        {
            var m = System.Text.RegularExpressions.Regex.Match(t, $@"(?ms)^\[{System.Text.RegularExpressions.Regex.Escape(sec)}\]\r?\n(.*?)(?=^\[|\z)");
            if (!m.Success) return t.TrimEnd() + $"\n\n[{sec}]\n{key} = {val}\n";
            var body = m.Groups[1].Value; var rx = $@"(?m)^{System.Text.RegularExpressions.Regex.Escape(key)}\s*=.*$";
            body = System.Text.RegularExpressions.Regex.IsMatch(body, rx) ? System.Text.RegularExpressions.Regex.Replace(body, rx, $"{key} = {val}") : $"{key} = {val}\n" + body;
            return t[..m.Groups[1].Index] + body + t[(m.Groups[1].Index + m.Groups[1].Length)..];
        }
        void EditIni(string f, Func<string, string> fn) { if (!File.Exists(f)) return; var t = File.ReadAllText(f); var t2 = fn(t); if (t2 != t) File.WriteAllText(f, t2); }
        try
        {
            if (b != null) Ui.Log($"player: {p.name} ({p.id}), saves in {b}");
            switch (emu)
            {
                case "retroarch":
                    if (b != null) { raLines.Add($"savefile_directory = \"{Dir("RetroArch/saves")}\""); raLines.Add($"savestate_directory = \"{Dir("RetroArch/states")}\""); }
                    break;
                case "duckstation":
                    EditIni(Path.Combine(Setup.EmuDirs.Ds, "settings.ini"), t => SetKey(SetKey(t, "Folders", "MemoryCards", b != null ? Dir("DuckStation/memcards") : "memcards"), "Folders", "SaveStates", b != null ? Dir("DuckStation/savestates") : "savestates"));
                    break;
                case "pcsx2":
                    EditIni(Path.Combine(Setup.EmuDirs.Ps2, "inis/PCSX2.ini"), t => SetKey(SetKey(t, "Folders", "MemoryCards", b != null ? Dir("PCSX2/memcards") : "memcards"), "Folders", "Savestates", b != null ? Dir("PCSX2/sstates") : "sstates"));
                    break;
                case "lichii" or "fritchii":
                {
                    int ix = 0;
                    if (b != null) { ix = YuzuUser(p); KeepYuzu(p); UseLichiiOnline(p, OnlineUser(p)); }   // online: main's Nextendo sign-in (sharing on) or their own
                    EditIni(Path.Combine(Setup.EmuDirs.LiCfg, "qt-config.ini"), t => System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(t, @"(?m)^current_user\\default=.*$", @"current_user\default=false"), @"(?m)^current_user=.*$", "current_user=" + ix));
                    break;
                }
                case "cemu":
                {
                    var id = b != null ? CemuUser(p) : 0x80000001;
                    if (b != null) UseCemuOnline(p, id, OnlineUser(p));   // online: main's Pretendo sign-in (sharing on) or their own
                    EditIni(Path.Combine(Setup.EmuDirs.CemuCfg, "settings.xml"), t => System.Text.RegularExpressions.Regex.Replace(t, @"(?s)(<Account>\s*<PersistentId>)\d+(</PersistentId>)", "${1}" + id + "${2}"));
                    break;
                }
                case "rpcs3":
                    rpcs3User = Rpcs3User(b != null ? p : new Player { id = "main" });
                    Ui.Log("RPCN: " + (UseRpcs3Online(b != null ? OnlineUser(p) : "main") ? "signed in" : "none (offline)"));   // online: main's RPCN sign-in (sharing on) or their own
                    break;
            }
        }
        catch (Exception x) { Ui.Log("player saves: " + x.Message); }
    }
}
