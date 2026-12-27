// A Switch game with a friend, each on their own PC (RoomPlay.cs), Windows and Linux the same: the game's own local wireless play, which Lichii
// carries through a room. The room is ours, inside this program on the host's PC (SwitchRoom.cs), and the tunnel brings it to the friend's.
//   Lichii itself is the official one, unchanged, started with the game as always (its updates, its settings, the player's own controller). A small
// Qt add-on of ours (netplay/oasisroom.cpp, inside this program) is loaded into it for this one start, by its environment only, and joins the
// room for the player before the game opens.
//   Unlike the other consoles, these are two consoles side by side: each keeps their own save, and in the game one makes a room and the other
// chooses it. So the friend leaving does not close the game here.
//   Which games: every one of Switch and Switch 2 with local wireless play, by Nintendo's own game pages (data/online/switch-wireless.json,
// made by data/tools/switch-wireless.py): no list of ours of single games. The others go over the screen as before.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

/// what Lichii is started with. Port: the room on this PC, ours or the tunnel's end; Pass: its password; Out: the file the add-on writes in
public sealed record LichiiRoom(bool Host, int Port, int Buffer, string Out, string Pass) : FriendRoom(Host, Port, Buffer, Out)
{
    public override string Emu => "lichii";
    protected override string More => Pass;
    public override List<string> Args(string rom, string nick) { Give(nick); return new() { "-f", "-g", rom }; }
    public override Dictionary<string, string> Env(string rom) => new()
    {
        ["QT_PLUGIN_PATH"] = SwitchPlay.Addon, ["QT_QPA_GENERIC_PLUGINS"] = "oasisroom", ["OASIS_ROOM"] = $"{Port}", ["OASIS_ROOM_NICK"] = Host ? "oasis-host" : "oasis-friend", ["OASIS_ROOM_PASS"] = Pass, ["OASIS_ROOM_OUT"] = Out,
    };
    public override void Done(string rom) { try { File.WriteAllText(Out + ".gone", ""); } catch (Exception e) { Log(e.Message); } Back(); }

    // ---------------- what is put back after the game
    static string Note => Path.Combine(RoomPlay.Folder, "switch-back.json");
    static string Users => Path.Combine(Setup.EmuDirs.LiData, "nand/system/save/8000000000000010/su/avators/profiles.dat");
    static string Ini => Path.Combine(Setup.EmuDirs.LiCfg, "qt-config.ini");
    static readonly Regex Part = new(@"(?m)^Multiplayer\\(?:nickname|ip|port)(?:\\default)?=[^\r\n]*"), User = new(@"(?m)^current_user=(\d+)");
    /// the games show the Switch user's name to the friend: one still called as Lichii calls its first user is called as the player is among
    /// friends, for this game only. And what Lichii remembers of the room it was last in stays as it was
    static void Give(string nick)
    {
        Back();   // (the last game's, when this program was closed before it could)
        try
        {
            var note = new JsonObject(); var t = File.Exists(Ini) ? File.ReadAllText(Ini) : ""; note["part"] = new JsonArray(Part.Matches(t).Select(m => (JsonNode)m.Value).ToArray());
            int at = 0x10 + (User.Match(t) is { Success: true } u ? Place(int.Parse(u.Groups[1].Value)) : Place(0)) * 0xC8 + 40;
            if (nick != "" && File.Exists(Users) && File.ReadAllBytes(Users) is { Length: >= 0x650 } b && at + 32 <= b.Length && Name(b, at) is "Eden" or "Lichii" or "yuzu")
            {
                note["at"] = at; note["was"] = Name(b, at); var n = new byte[32]; var w = Encoding.UTF8.GetBytes(nick.Length > 10 ? nick[..10] : nick); w.CopyTo(n, 0); n.CopyTo(b, at); note["now"] = Name(b, at); File.WriteAllBytes(Users, b);
            }
            File.WriteAllText(Note, note.ToJsonString());
        }
        catch (Exception e) { Log("lichii: " + e.Message); }
        // the place in the file of the n-th user there is
        int Place(int n) { try { var b = File.ReadAllBytes(Users); for (int i = 0; i < 8 && 0x10 + (i + 1) * 0xC8 <= b.Length; i++) if (b.AsSpan(0x10 + i * 0xC8, 16).IndexOfAnyExcept((byte)0) >= 0 && n-- == 0) return i; } catch (IOException) { } return 0; }
    }
    static string Name(byte[] b, int at) => Encoding.UTF8.GetString(b, at, 32).TrimEnd('\0');
    public static void Back()
    {
        if (!File.Exists(Note)) return;
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(Note))!;
            var was = (j["part"] as JsonArray)?.Select(x => (string)x!).ToDictionary(x => x[..x.IndexOf('=')]) ?? new();
            if (was.Count > 0 && File.Exists(Ini) && File.ReadAllText(Ini) is var t && Part.Replace(t, m => was.GetValueOrDefault(m.Value[..m.Value.IndexOf('=')], m.Value)) is var back && back != t) File.WriteAllText(Ini, back);
            if ((int?)j["at"] is { } at && File.Exists(Users) && File.ReadAllBytes(Users) is var b && at + 32 <= b.Length && Name(b, at) == (string?)j["now"]) { var n = new byte[32]; Encoding.UTF8.GetBytes((string)j["was"]!).CopyTo(n, 0); n.CopyTo(b, at); File.WriteAllBytes(Users, b); }
            File.Delete(Note);
        }
        catch (Exception e) { Log("lichii: put back: " + e.Message); }
    }
}

/// one Switch game with a friend, either side
public sealed class SwitchPlay : RoomPlay
{
    /// the games with local wireless play: their name (Plain) by their title ID, and the ID by the name for a file that does not say it (.xci)
    /// or says another region's
    static readonly Lazy<(Dictionary<string, string> ids, Dictionary<string, string> names)> Games = new(() =>
    {
        var ids = new Dictionary<string, string>(); var names = new Dictionary<string, string>();
        try
        {
            using var r = new StreamReader(typeof(SwitchPlay).Assembly.GetManifestResourceStream("online/switch-wireless.json")!); var j = JsonNode.Parse(r.ReadToEnd())!;
            foreach (var part in new[] { "games", "more" }) foreach (var (id, n) in j[part]!.AsObject()) { var p = Plain((string)n!); ids[id] = p; names.TryAdd(p, id); }
        }
        catch (Exception e) { Ui.Log("switch online: the list of games: " + e.Message); }
        return (ids, names);
    });
    /// letters and numbers only, no accents, no "for Nintendo Switch" (as data/tools/switch-wireless.py)
    static string Plain(string n) => Regex.Replace(new string(n.Normalize(NormalizationForm.FormD).ToLowerInvariant().Where(char.IsAsciiLetterOrDigit).ToArray()), "(for)?nintendoswitch2?(edition)?$", "");
    /// file "": is there anything to play so on this system at all
    public static bool Can(string emu, string sys, string file = "") => emu == "lichii" && sys is "switch" or "switch2" && RuntimeInformation.ProcessArchitecture == Architecture.X64 && (file == "" || Id(file) != "");
    /// the game's title ID when it is one of them, else ""
    static string Id(string file) => found.GetOrAdd(file, Find);
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> found = new();   // (asked for every game of the list: the file is read once)
    static string Find(string file)
    {
        var name = Path.GetFileName(file); var id = Regex.Match(name, @"\[([0-9A-Fa-f]{16})\]") is { Success: true } m ? m.Groups[1].Value.ToUpperInvariant() : Path.GetExtension(file).ToLowerInvariant() is ".nsp" or ".nsz" && File.Exists(file) ? Setup.GameScan.NspTitleId(file) ?? "" : "";
        if (Games.Value.ids.ContainsKey(id)) return id; if (id != "" && !id.EndsWith("000")) return "";   // (an update or an add-on, not a game)
        return Games.Value.names.GetValueOrDefault(Plain(Regex.Replace(Path.GetFileNameWithoutExtension(file), @"\[[^\]]*\]|\([^)]*\)", "")), "");
    }
    readonly int port; readonly string pass; string game = ""; SwitchRoom? room; volatile bool both; volatile string other = "";
    public SwitchPlay(bool host, string id, string friend, string rom) : this(host, id, friend, rom, FreePort()) { }
    SwitchPlay(bool host, string id, string friend, string rom, int port) : base("switch online", host, id, friend, rom, new FriendTunnel(host, 0, port))
    {
        this.port = port; pass = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("room " + id)))[..16];   // (both know the invite's number, nobody else on this PC does)
        way.Word += w => { if (w == "both") both = true; else if (w.StartsWith("update ")) other = w[7..]; };
    }
    public override bool GoesOnAlone => true;
    protected override void Look() => game = Id(rom);
    protected override void About(JsonObject j) => j["title"] = game;
    protected override string Differs(JsonNode j) => (string?)j["title"] is { Length: > 0 } t && t != game && Games.Value.ids.GetValueOrDefault(t) != Games.Value.ids.GetValueOrDefault(game) ? "game" : "";
    protected override FriendRoom Make() { Unpack(); if (host) room = new SwitchRoom(port, pass); return new LichiiRoom(host, port, 0, Path.Combine(Folder, "switch.txt"), pass); }
    protected override void Watch()
    {
        var sw = Stopwatch.StartNew(); bool said = false; int read = 0, told = 0;
        while (!over)
        {
            Thread.Sleep(250); if (File.Exists(Room!.Out + ".gone")) { gone = "here"; for (int i = 0; i < 3; i++) way.Tell("bye"); return; }
            // what the add-on tells
            try
            {
                if (File.Exists(Room.Out))
                {
                    string[] l; using (var fs = new FileStream(Room.Out, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) l = new StreamReader(fs).ReadToEnd().Split('\n');
                    for (; read < l.Length - 1; read++) { var w = l[read].Trim(); Log("  " + w); w = w[(w.IndexOf(' ') + 1)..]; if (w.StartsWith("failed")) { Ui_(() => End("program")); return; } }
                }
            }
            catch (IOException) { }
            // both games are up when both have told the room which one they run, with its update
            if (room is { Count: >= 2 } r && r.Games is { Length: >= 2 } g)
            {
                if (g[0].Split(' ')[0] != g[1].Split(' ')[0]) { Log("another game there: " + string.Join(", ", g)); for (int i = 0; i < 3; i++) way.Tell("game"); gone = "game"; Ui_(() => End("game")); return; }   // (the same name, another region's)
                if (g[0] != g[1]) { Mine = Ver(g[0]); Theirs = Ver(g[1]); for (int i = 0; i < 3; i++) way.Tell($"update {Theirs} {Mine}"); started = true; Ui_(() => End("update")); return; }
                if (told < 160 && told++ % 8 == 0) way.Tell("both"); both = true;   // (again and again for a while: one word can be lost on the way)
            }
            if (other != "") { var p = other.Split(' '); Mine = p[0]; Theirs = p[^1]; started = true; Ui_(() => End("update")); return; }
            if (!said && both) { said = started = true; Log($"both play, {sw.Elapsed.TotalSeconds:0} s after the way was open"); Playing(); }
            if (!started && sw.Elapsed.TotalSeconds > 180) { Log("the game did not start in three minutes"); Ui_(() => End("program")); return; }
        }
    }
    static string Ver(string g) => g[(g.IndexOf(' ') + 1)..];
    public override void Dispose() { base.Dispose(); if (room is { } r) { room = null; Task.Run(r.Dispose); } }

    // ---------------- the add-on, out of this program
    /// the folder Qt looks in (it has generic/ inside); not Dolphin's, so neither emulator loads the other's
    public static string Addon => Path.Combine(Folder, "qt-lichii");
    static void Unpack() => PutAddon(Addon, OperatingSystem.IsWindows() ? "oasisroom.dll" : "liboasisroom.so");
}
