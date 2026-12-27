// Consoles beside each other, each on its own PC (Switch: SwitchPlay.cs; 3DS: ThreeDsPlay.cs): the emulator of each joins a room that is
// inside this program on the host's PC, the friend's through the tunnel. What the two have the same is here.
// Up to four: the room has a place for each, and one who leaves, or has another game, leaves the others playing.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace OasisPlay;

/// the room as this program sees it. Count: how many are in it; Games: which game each has running, by their name in the room ("<number> <version>")
public interface IWirelessRoom : IDisposable { int Count { get; } (string nick, string game)[] Games { get; } }

public abstract class BesidePlay : RoomPlay
{
    readonly int port = FreePort(); string pass; IWirelessRoom? room; volatile bool both; volatile string other = "";
    /// (the room's password: the host makes it up, and the friends hear it with the host's answer)
    protected BesidePlay(string tag, bool host, string rom) : base(tag, host, rom) => pass = host ? Convert.ToHexString(RandomNumberGenerator.GetBytes(8)) : "";
    protected override FriendTunnel Tunnel() => new(host, 0, port);
    protected override void About(JsonObject j) { if (host) j["pass"] = pass; }
    protected override string Differs(Mate m, JsonNode j) { if (!host && (string?)j["pass"] is { Length: > 0 and < 40 } p) pass = p; return ""; }
    protected override void Said(Mate m, string w) { if (w == "both") both = true; else if (w.StartsWith("update ")) other = w[7..]; }
    /// a player's name in the room, by their place (no game shows it)
    public static string Nick(int seat) => seat == 1 ? "oasis-host" : "oasis-friend" + seat;
    public override bool GoesOnAlone => true;
    /// what the emulator is started with, and on the host's PC the room
    protected abstract (FriendRoom, IWirelessRoom?) Make(int port, string pass);
    protected override FriendRoom Make() { var (r, own) = Make(port, pass); room = own; return r; }
    protected override void Watch()
    {
        var sw = Stopwatch.StartNew(); bool said = false; int read = 0, told = 0;
        while (!over)
        {
            Thread.Sleep(250); if (File.Exists(Room!.Out + ".gone")) { gone = "here"; Tell("bye", true); return; }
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
            // a friend's game and this one are both up when both have told the room which one they run, with its update
            if (room is { } r && r.Games is var games && games.FirstOrDefault(x => x.nick == Nick(1)).game is { } g)
                foreach (var m in In)
                {
                    if (m.Odd || games.FirstOrDefault(x => x.nick == Nick(m.Seat)).game is not { } t) continue;
                    if (g.Split(' ')[0] != t.Split(' ')[0])   // (the same name, another region's)
                    {
                        Log($"another game there: {g}, {t}"); m.Odd = true; for (int i = 0; i < 3; i++) m.Way.Tell("game"); if (In.Length == 1) { Ui_(() => { if (!over) { gone = "game"; End("game"); } }); return; } Ui_(() => Gone(m, "game")); continue;
                    }
                    if (g != t) { m.Odd = true; for (int i = 0; i < 3; i++) m.Way.Tell($"update {Ver(t)} {Ver(g)}"); started = true; Ui_(() => { Mine = Ver(g); Theirs = Ver(t); Gone(m, "update"); }); continue; }
                    if (m.Told < 160 && m.Told++ % 8 == 0) m.Way.Tell("both"); both = true;   // (again and again for a while: one word can be lost on the way)
                }
            if (other != "") { var p = other.Split(' '); Mine = p[0]; Theirs = p[^1]; started = true; Ui_(() => End("update")); return; }
            if (!said && both) { said = started = true; Log($"both play, {sw.Elapsed.TotalSeconds:0} s after the way was open"); Playing(); }
            if (!started && sw.Elapsed.TotalSeconds > 180) { Log("the game did not start in three minutes"); Ui_(() => End("program")); return; }
        }
    }
    static string Ver(string g) => g[(g.IndexOf(' ') + 1)..];
    protected override void Closing() { base.Closing(); if (room is { } r) { room = null; Task.Run(r.Dispose); } }
}
