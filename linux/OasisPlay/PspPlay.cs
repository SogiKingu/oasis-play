// A PSP game with a friend, each on their own PC (RoomPlay.cs), Windows and Linux the same: the game's own ad hoc play, two PSPs beside each
// other. The room is ours, inside this program on the host's PC (PspRoom.cs), and the tunnel brings it to the friend's.
//   The emulator is RetroArch's PPSSPP core as for every PSP game, started for this one time with a few lines and files of ours after the player's
// own: ad hoc on, its server this PC, everything through the server (so it opens nothing to the network and the firewall has nothing to ask). The
// last one is not among the core's options: it goes by PPSSPP's list of known servers, adhoc-servers.json among its system files. So it gets a
// copy of those files with a list of ours, for this one time. The player's own settings and files are copied, not touched.
//   Two consoles side by side, as on Switch: each keeps their own save, and in the game one makes a room and the other goes in.
//   Which games: every one with ad hoc play, by the disc's number or the file's name (data/online/psp-adhoc.json, made by data/tools/psp-adhoc.py).
// Different regions of one game are one line there, and play together.
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

/// what RetroArch is started with for it; the room's two ports are always the same (PspRoom)
public sealed record AdhocRoom(bool Host, int Port, int Buffer, string Out) : RaRoom(Host, Port, Buffer, Out)
{
    protected override string More => "psp";
    protected override string Core => "PPSSPP";
    protected override IEnumerable<string> Saves(string rom) => FilesIn(Path.Combine(Setup.EmuDirs.RaSavesOf(Core), "PSP", "SAVEDATA"));
    public override string Dir => Path.Combine(RoomPlay.Folder, "psp");
    string Sys => Path.Combine(Dir, "system");
    void Clear() { try { if (Directory.Exists(Sys)) Directory.Delete(Sys, true); } catch (Exception e) { Log(e.Message); } }
    static void Copy(string from, string to)   // (17 MB: fonts and pictures)
    {
        if (!Directory.Exists(from)) return; Directory.CreateDirectory(to);
        foreach (var f in Directory.EnumerateFiles(from)) if (Path.GetFileName(f) != "adhoc-servers.json") { var t = Path.Combine(to, Path.GetFileName(f)); File.Copy(f, t, true); File.SetAttributes(t, FileAttributes.Normal); }
        foreach (var d in Directory.EnumerateDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d)));
    }
    public override void Done(string rom) { Clear(); base.Done(rom); }
    protected override Dictionary<string, string> Set
    {
        get
        {
            var o = new Dictionary<string, string>
            {
                ["ppsspp_enable_wlan"] = "enabled", ["ppsspp_change_pro_ad_hoc_server_address"] = "localhost", ["ppsspp_enable_builtin_pro_ad_hoc_server"] = "disabled", ["ppsspp_enable_upnp"] = "disabled", ["ppsspp_port_offset"] = "0",
                ["ppsspp_wlan_channel"] = "Auto", ["ppsspp_cheats"] = "disabled",
            };
            for (int i = 1; i <= 12; i++) o[$"ppsspp_change_mac_address{i:00}"] = "0";   // (none: the core makes one up at each start, so two PCs never have the same)
            return o;
        }
    }
    protected override List<string> Own(string rom, string nick)
    {
        Clear(); var files = Path.Combine(Sys, "PPSSPP"); Directory.CreateDirectory(files);
        try { Copy(Path.Combine(Setup.EmuDirs.RaSystem, "PPSSPP"), files); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log("PPSSPP's system files: " + e.Message); }
        File.WriteAllText(Path.Combine(files, "adhoc-servers.json"), "{ \"servers\": [ { \"name\": \"Oasis Play\", \"host\": \"localhost\", \"data_mode\": \"AemuPostoffice\" } ] }\n");
        return new() { $"system_directory = \"{Sys}\"", "systemfiles_in_content_dir = \"false\"" };
    }
}

/// one PSP game with a friend, either side
public sealed class PspPlay : RoomPlay
{
    /// the games with ad hoc play: their name by a disc's number, and by the name written plainly
    static readonly Lazy<(Dictionary<string, string> ids, Dictionary<string, string> names)> Games = new(() =>
    {
        var ids = new Dictionary<string, string>(); var names = new Dictionary<string, string>();
        try
        {
            using var r = new StreamReader(typeof(PspPlay).Assembly.GetManifestResourceStream("online/psp-adhoc.json")!); var j = JsonNode.Parse(r.ReadToEnd())!;
            foreach (var part in new[] { "games", "more" }) foreach (var (n, l) in j[part]!.AsObject()) { names.TryAdd(Plain(n), n); foreach (var x in l!.AsArray()) ids.TryAdd((string)x!, n); }
            foreach (var n in j["names"]!.AsArray()) names.TryAdd(Plain((string)n!), (string)n!);
        }
        catch (Exception e) { Ui.Log("psp online: the list of games: " + e.Message); }
        return (ids, names);
    });
    /// as plain() of data/tools/psp-adhoc.py
    static string Plain(string n)
    {
        n = new string(n.Normalize(NormalizationForm.FormD).Where(char.IsAscii).ToArray()).ToLowerInvariant().Replace("'", "").Replace("&", " and ");
        return Regex.Replace(Regex.Replace(n, @"\b(the|a|an|psp|portable edition)\b", " "), "[^a-z0-9]", "");
    }
    /// file "": is there anything to play so on this system at all
    public static bool Can(string emu, string core, string sys, string file = "") => emu == "retroarch" && core == "ppsspp" && sys == "psp" && (file == "" || Game(file) != "");
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> found = new();   // (asked for every game of the list: the file is read once)
    /// the game's name in the list, "" when it is not there. By a number in the file's name, the name, then the disc's number inside (names of files are not always the game's)
    static string Game(string file) => found.GetOrAdd(file, f =>
    {
        var name = Path.GetFileNameWithoutExtension(f); if (Regex.Match(name, @"\b([A-Z]{4})[-_ ]?(\d{5})\b") is { Success: true } m) return Games.Value.ids.GetValueOrDefault(m.Groups[1].Value + m.Groups[2].Value, "");
        if (Games.Value.names.TryGetValue(Plain(Regex.Replace(name, @"\[[^\]]*\]|\([^)]*\)", "")), out var n)) return n;
        return Setup.GameScan.PspId(f) is { } id ? Games.Value.ids.GetValueOrDefault(id, "") : "";
    });
    readonly string game; PspRoom? room; bool can; volatile bool other;
    public PspPlay(bool host, string rom) : base("psp online", host, rom) => game = Game(rom);
    protected override FriendTunnel Tunnel() => new(host, tcp: new[] { PspRoom.Door, PspRoom.Post });
    protected override void Said(Mate m, string w) { if (w == "here") other = true; }
    public override bool GoesOnAlone => true;
    /// this core can play through a server alone (PPSSPP since 1.20)
    protected override void Look() { can = RaRoom.Has("ppsspp", "AdhocDataMode::AemuPostoffice"u8); if (!can) Log("this PPSSPP is too old"); }
    protected override void About(JsonObject j) { j["title"] = game; j["new"] = can; }
    protected override string Differs(Mate m, JsonNode j)
    {
        bool there = (bool?)j["new"] ?? true; Mine = can ? "" : "old"; Theirs = there ? "" : "old"; if (!can || !there) return "version";
        return (string?)j["title"] is { Length: > 0 } t && t != game ? "game" : "";
    }
    protected override FriendRoom Make() { if (host) room = new PspRoom(); return new AdhocRoom(host, PspRoom.Door, 0, Path.Combine(Folder, "psp.txt")); }
    protected override void Watch()
    {
        var sw = Stopwatch.StartNew(); DateTime up = default; bool met = false; int told = 0;
        while (!over)
        {
            Thread.Sleep(250); if (File.Exists(Room!.Out + ".gone")) { gone = "here"; Tell("bye", true); return; }
            if (up == default) { if (File.Exists(Room.Up)) up = DateTime.Now; }
            // the game is up here when the emulator has stayed a while. Told again and again: one word can be lost on the way, or come before the other side listens
            else if ((DateTime.Now - up).TotalSeconds > 4) { if (told++ % 8 == 0 && (told < 240 || !other)) Tell("here"); if (!started && other) { started = true; Log($"both play, {sw.Elapsed.TotalSeconds:0} s after the way was open"); Playing(); } }
            if (!met && room is { Together: >= 2 }) { met = true; Log($"two PSPs see each other, {sw.Elapsed.TotalSeconds:0} s after the way was open"); }
            if (!started && sw.Elapsed.TotalSeconds > 180) { Log("the game did not start in three minutes"); Ui_(() => End("program")); return; }
        }
    }
    protected override void Closing() { base.Closing(); if (room is { } r) { room = null; Log($"went through the room: {r.Letters} letters, {r.Calls} calls"); Task.Run(r.Dispose); } }
}
