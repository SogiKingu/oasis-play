// A DS game with a friend, each on their own PC (RoomPlay.cs), Windows and Linux the same: the game's own local wireless, two DS beside each other.
//   The emulator is RetroArch's melonDS core as for every DS game. The core carries its wireless over RetroArch's netplay itself (since 1.2.0): the two
// are not run in step, each keeps their own save, and in the game one makes a room and the other goes in.
//   RetroArch's host would open a port to the whole network, and the firewall would ask. So it is told to use a relay, as for a game by a code
// (Online.cs), and the relay is ours, inside this program (DsLine). The friend's RetroArch calls its own PC, and the tunnel brings it to that relay.
//   A DS waits for every answer from the other one, so the way between the two PCs has to be quick. Measured 2026-12-27 (Castlevania): there and back in
// 10 ms, full speed; 16 ms, 48 frames a second; up to 20 ms the two found each other every time (12 of 12), from 26 ms never (0 of 6). In one home it is a
// few ms. Farther than the last that works, nothing opens and the player reads why.
//   Both going into the game's wireless at the same moment often misses, near or far (1 of 3; 2.5 s apart: every time), so each is told who goes first.
//   Which games: every one with local wireless between two cartridges, by the code in the file (data/online/ds-wireless.json, made by
// data/tools/ds-wireless.py). Different regions of one game are one line there.
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

/// what RetroArch is started with for it. Other: this DS is told apart from the friend's by one letter more in its name (DsPlay.Mark)
public sealed record DsRoom(bool Host, int Port, int Buffer, string Out, bool Other = false) : RaRoom(Host, Port, Buffer, Out)
{
    protected override string More => Other ? "ds2" : "ds";
    protected override string Core => "melonDS DS";
    public override string Dir => Path.Combine(RoomPlay.Folder, "ds");
    protected override string Named(string nick) => Other ? nick + "." : nick;
    // (the DS's name in the game is the username, and its address is made from it by the core: every DS is made with the same one, and two of those never meet)
    protected override Dictionary<string, string> Set => new() { ["melonds_mac_address_mode"] = "from-username", ["melonds_firmware_username"] = "guess_username" };
    public override List<string> Args(string rom, string nick) => Host ? new() { "-H" } : new() { "-C", $"127.0.0.1|{Port}" };
    protected override List<string> Own(string rom, string nick)
    {
        var l = new List<string>
        {
            FriendPlay.NotPublic[0], "netplay_nat_traversal = \"false\"", "netplay_password = \"\"", "netplay_spectate_password = \"\"", "netplay_start_as_spectator = \"false\"", "netplay_max_connections = \"1\"", "netplay_max_ping = \"0\"",
            "video_font_enable = \"false\"",   // (the core says at every start that this can't work through a tunnel)
        };
        if (Host) l.AddRange(new[] { "netplay_use_mitm_server = \"true\"", "netplay_mitm_server = \"custom\"", $"netplay_custom_mitm_server = \"127.0.0.1|{Port}\"" });
        return l;
    }
}

/// RetroArch's relay (as Online.cs has it at the top), for two and on this PC only (PsxPlay.cs has one too, at a port of its own). The host's RetroArch asks for a session and stays on that line;
/// the friend's comes through the tunnel and is kept until then; the host's is told, and opens one more line for them
public sealed class DsLine : IDisposable
{
    public const int Door = 50970;
    readonly TcpListener door; readonly List<TcpClient> all = new(); readonly object gate = new(); readonly byte[] id = RandomNumberGenerator.GetBytes(12);
    NetworkStream? host; (NetworkStream s, byte[] first)? friend; bool told; volatile bool closed; long since, moved;
    /// both RetroArchs talk to each other, and have for this long
    public double Seconds => Interlocked.Read(ref since) is > 0 and var t ? Stopwatch.GetElapsedTime(t).TotalSeconds : 0;
    /// the host's RetroArch runs its game and waits for the friend's (only with asks: it answers the relay's ping from the game's own loop, so the third answer, a second in, says
    /// that it is past its start, which took 20 s once, the first time after the PC was turned on); the two have met; how much has gone through, bytes
    public bool Ready => Volatile.Read(ref answers) >= 3;
    public bool Met { get; private set; }
    readonly bool asks; int answers;
    public long Moved => Interlocked.Read(ref moved);
    static void Log(string m) => Ui.Log("ds line: " + m);
    public DsLine(int port = Door, bool asks = false) { this.asks = asks; door = new(IPAddress.Loopback, port); door.Start(); new Thread(Doors) { IsBackground = true, Name = "ds line" }.Start(); }
    void Doors()
    {
        while (!closed)
        {
            TcpClient c; try { c = door.AcceptTcpClient(); } catch { return; }
            c.NoDelay = true; lock (gate) { if (closed || all.Count > 20) { c.Dispose(); continue; } all.Add(c); }
            new Thread(() => { try { One(c.GetStream()); } catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { } finally { c.Dispose(); } }) { IsBackground = true, Name = "ds line" }.Start();
        }
    }
    static byte[] Take(Stream s, int n) { var b = new byte[n]; s.ReadExactly(b); return b; }
    static byte[] Word(string w, byte[] rest) => Encoding.ASCII.GetBytes(w).Concat(rest).ToArray();
    void One(NetworkStream s)
    {
        var first = Take(s, 4); switch (Encoding.ASCII.GetString(first))
        {
            case "RATS":
                Take(s, 12); s.Write(Word("RATS", id)); answers = 0; if (asks) s.Write(Word("RATP", Array.Empty<byte>())); lock (gate) { host = s; told = false; Bring(); }
                try { while (true) { var w = Encoding.ASCII.GetString(Take(s, 4)); if (w == "RATP" && Interlocked.Increment(ref answers) < 3) { Thread.Sleep(500); s.Write(Word("RATP", Array.Empty<byte>())); } if (w != "RATA") continue; var who = Take(s, 12); var at = new byte[16]; at[10] = at[11] = 255; at[12] = 127; at[15] = 1; s.Write(Word("RATA", who.Concat(at).ToArray())); } }
                finally { answers = 0; lock (gate) if (host == s) host = null; }
            case "RATL":
                Take(s, 12); (NetworkStream s, byte[] first)? f; lock (gate) { f = friend; friend = null; } if (f is not { } g) return;
                Log("both are in"); Met = true; s.Write(g.first); Interlocked.Exchange(ref since, Stopwatch.GetTimestamp());
                var back = new Thread(() => Pass(s, g.s)) { IsBackground = true, Name = "ds line" }; back.Start(); Pass(g.s, s); back.Join(); Interlocked.Exchange(ref since, 0); Log("over"); return;
            default:   // (the friend's: RetroArch's own first word)
                lock (gate) { friend = (s, first); told = false; Bring(); }
                while (!closed) { Thread.Sleep(500); if (Seconds > 0) { while (Seconds > 0) Thread.Sleep(200); return; } lock (gate) if (friend is not { } h || h.s != s) { if (Seconds == 0 && !told) return; } }
                return;
        }
    }
    /// (gate held)
    void Bring() { if (told || host == null || friend == null) return; told = true; try { host.Write(Word("RATL", id)); } catch (IOException) { } }
    void Pass(NetworkStream from, NetworkStream to)
    {
        var b = new byte[16384]; try { for (int n; (n = from.Read(b, 0, b.Length)) > 0;) { to.Write(b, 0, n); Interlocked.Add(ref moved, n); } } catch (Exception e) when (e is IOException or ObjectDisposedException) { }
        try { from.Close(); } catch { } try { to.Close(); } catch { }
    }
    public void Dispose() { closed = true; try { door.Stop(); } catch { } lock (gate) foreach (var c in all) try { c.Dispose(); } catch { } }
}

/// one DS game with a friend, either side
public sealed class DsPlay : RoomPlay
{
    /// the games with wireless between two cartridges: their name (Plain) by the code without its region
    static readonly Lazy<(HashSet<string> codes, HashSet<string> names)> Games = new(() =>
    {
        var codes = new HashSet<string>(); var names = new HashSet<string>();
        try
        {
            using var r = new StreamReader(typeof(DsPlay).Assembly.GetManifestResourceStream("online/ds-wireless.json")!); var j = JsonNode.Parse(r.ReadToEnd())!;
            foreach (var part in new[] { "games", "more" }) foreach (var (c, n) in j[part]!.AsObject()) { codes.Add(c); names.Add(Plain((string)n!)); }
        }
        catch (Exception e) { Ui.Log("ds online: the list of games: " + e.Message); }
        return (codes, names);
    });
    /// letters and numbers only, no accents (as data/tools/ds-wireless.py)
    static string Plain(string n) => new(n.Normalize(NormalizationForm.FormD).ToLowerInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());
    /// file "": is there anything to play so on this system at all
    public static bool Can(string emu, string core, string sys, string file = "") => emu == "retroarch" && core == "melondsds" && sys is "nds" or "ds" && (file == "" || found.GetOrAdd(file, Find));
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> found = new();   // (asked for every game of the list: the file is read once)
    static bool Find(string file)
    {
        if (Environment.GetEnvironmentVariable("OASIS_DS_ALSO") is { Length: > 0 } t && Path.GetFileName(file).Contains(t)) return true;   // (a test: this one too)
        if (Code(file) is { } c) return Games.Value.codes.Contains(c);
        // (packed, or not here now: by its name, "Legend of X, The - Y" as "The Legend of X: Y")
        var n = Regex.Replace(Path.GetFileNameWithoutExtension(file), @"\[[^\]]*\]|\([^)]*\)", ""); return Games.Value.names.Contains(Plain(n)) || Games.Value.names.Contains(Plain(Regex.Replace(n, @"^(.*?), (The|A|An)\b", "$2 $1")));
    }
    /// "A2D" of "A2DE" in a game's file
    static string? Code(string file)
    {
        try
        {
            var full = Path.IsPathRooted(file) ? file : Path.Combine(Paths.Root, file); if (Path.GetExtension(full).ToLowerInvariant() is not (".nds" or ".dsi" or ".srl")) return null;
            using var f = File.OpenRead(full); var h = new byte[16]; f.ReadExactly(h); var c = Encoding.ASCII.GetString(h, 12, 4); return Regex.IsMatch(c, "^[A-Z0-9]{4}$") ? c[..3] : null;
        }
        catch { return null; }
    }
    /// what the core makes a DS's address from: two names with the same letters in another order give the same one
    static int Mark(string name) => name.Aggregate(0, (a, c) => a ^ c);

    string code = ""; bool can; DsLine? line; volatile bool both, other;
    public DsPlay(bool host, string rom) : base("ds online", host, rom) { }
    protected override FriendTunnel Tunnel() => new(host, tcp: new[] { DsLine.Door });
    protected override void Said(Mate m, string w) { if (w == "both") both = true; else if (w == "here") other = true; }
    public override bool GoesOnAlone => true;
    protected override int Farthest => 20;
    public override bool Slow => Least > 12;
    protected override void Look() { code = Code(rom) ?? ""; can = RaRoom.Has("melondsds", "from-username"u8); if (!can) Log("this melonDS core is too old"); }
    protected override void About(JsonObject j) { j["title"] = code; j["new"] = can; }
    protected override string Differs(Mate m, JsonNode j)
    {
        bool there = (bool?)j["new"] ?? true; Mine = can ? "" : "old"; Theirs = there ? "" : "old"; if (!can || !there) return "version";
        return (string?)j["title"] is { Length: > 0 } t && code != "" && t != code ? "game" : "";
    }
    protected override FriendRoom Make() { if (host) line = new DsLine(); return new DsRoom(host, DsLine.Door, 0, Path.Combine(Folder, "ds.txt"), !host && Mark(Friends.Name) == Mark(mates[0].Who.Name)); }
    protected override void Watch()
    {
        var sw = Stopwatch.StartNew(); int told = 0;
        while (!over)
        {
            Thread.Sleep(250); if (File.Exists(Room!.Out + ".gone")) { gone = "here"; Tell("bye", true); return; }
            // both are in when the two RetroArchs have talked for a while: the host's side sees it, and tells the friend's (again and again: one word can be lost)
            if (line is { Seconds: > 2.5 } && told++ % 8 == 0 && (told < 240 || !other)) { Tell("both"); both = true; }
            if (both && !started) { started = true; if (!host) Tell("here", true); Log($"both play, {sw.Elapsed.TotalSeconds:0} s after the way was open, {Least:0.0} ms"); Playing(); }
            if (!started && sw.Elapsed.TotalSeconds > 180) { Log("the game did not start in three minutes"); Ui_(() => End("program")); return; }
        }
    }
    protected override void Closing() { base.Closing(); if (line is { } l) { line = null; Task.Run(l.Dispose); } }
}
