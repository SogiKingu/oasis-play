// Two consoles beside each other, each on its own PC (Switch: SwitchPlay.cs; 3DS: ThreeDsPlay.cs): the emulator of each joins a room that is
// inside this program on the host's PC, the friend's through the tunnel. What the two have the same is here.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace OasisPlay;

/// the room as this program sees it. Count: how many are in it; Games: which games they have running ("<number> <version>")
public interface IWirelessRoom : IDisposable { int Count { get; } string[] Games { get; } }

public abstract class BesidePlay : RoomPlay
{
    readonly int port; readonly string pass; IWirelessRoom? room; volatile bool both; volatile string other = "";
    protected BesidePlay(string tag, bool host, string id, string friend, string rom) : this(tag, host, id, friend, rom, FreePort()) { }
    BesidePlay(string tag, bool host, string id, string friend, string rom, int port) : base(tag, host, id, friend, rom, new FriendTunnel(host, 0, port))
    {
        this.port = port; pass = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("room " + id)))[..16];   // (both know the invite's number, nobody else on this PC does)
        way.Word += w => { if (w == "both") both = true; else if (w.StartsWith("update ")) other = w[7..]; };
    }
    public override bool GoesOnAlone => true;
    /// what the emulator is started with, and on the host's PC the room
    protected abstract (FriendRoom, IWirelessRoom?) Make(int port, string pass);
    protected override FriendRoom Make() { var (r, own) = Make(port, pass); room = own; return r; }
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
}
