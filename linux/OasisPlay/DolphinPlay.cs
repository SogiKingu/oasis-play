// A GameCube game with a friend, each on their own PC, Windows and Linux the same: Dolphin's own NetPlay, opened and joined without a
// window or a press. Dolphin itself is the official one, unchanged; a small Qt add-on of ours (netplay/oasisnetplay.cpp, inside this
// program) is loaded into it for this one start, by its environment only, and presses for the player what its NetPlay window has.
//   The two PCs find each other as for a game over the screen (FriendTunnel): Dolphin's room is one UDP port on this PC, and the tunnel
//   carries it, encrypted. No router settings, and nothing of ours in the middle.
//   Both need the same version of Dolphin and the same game: asked before anything opens, so the player reads why instead of Dolphin's error.
//   The host's save is the one played on, and gets what is saved; the friend's own is not touched (Dolphin does both).
// LibraryScreen.cs has the invite and the words. What Dolphin tells comes in a file (room.txt), read here twice a second.
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia.Threading;

namespace OasisPlay;

/// what the emulator's start needs to know: host or friend, the room's port on this PC, how many turns of the controllers are kept ahead, and
/// the file Dolphin's add-on writes in (with ".stop" after its name: written by us, the room is left and Dolphin closes)
public sealed record DolphinRoom(bool Host, int Port, int Buffer, string Out)
{
    public override string ToString() => $"{(Host ? "host" : "join")}|{Port}|{Buffer}|{Out}";
    public static DolphinRoom? From(string s) { var p = s.Split('|', 4); return p.Length == 4 && int.TryParse(p[1], out var port) && int.TryParse(p[2], out var b) ? new(p[0] == "host", port, b, p[3]) : null; }
    public string Stop => Out + ".stop";
    public bool Stopped => File.Exists(Stop);
    /// our menu is open: Dolphin's own pause (the add-on), it goes on talking to the friend's. Never frozen: 30 seconds without a word and the friend's side gives it up
    public void Hold(bool on) { try { if (on) File.WriteAllText(Out + ".pause", ""); else File.Delete(Out + ".pause"); } catch (Exception e) { Ui.Log("dolphin online: " + e.Message); } }
    /// Dolphin is being started now (after the questions before a game, if there were any)
    public string Up => Out + ".up";
    public void Going() { try { File.WriteAllText(Up, ""); } catch (Exception e) { Ui.Log("dolphin online: " + e.Message); } }

    /// Dolphin's arguments for this game (settings for this start only: the player's own are not changed)
    public List<string> Args(string rom, string nick)
    {
        rom = DolphinPlay.Disc(rom); var l = new List<string>(); void C(string k, string v) { l.Add("-C"); l.Add("Dolphin." + k + "=" + v); }
        C("General.ISOPaths", "1"); C("General.ISOPath0", Path.GetDirectoryName(rom)!); C("Display.RenderToMain", "False"); C("Display.Fullscreen", "True"); C("Interface.ConfirmStop", "False"); C("Interface.PauseOnFocusLost", "False"); C("Core.EnableCheats", "False");   // (Dolphin gives the host's cheats to the friend too, who never asked for them)
        // (Dolphin's exclusive full screen fights our menu for the front: with a friend Dolphin is not frozen under it)
        l.Add("-C"); l.Add("Graphics.Settings.BorderlessFullscreen=True"); C("Interface.SkipNKitWarning", "True");   // (a question of Dolphin's before a game packed that way: nobody would answer it)
        C("NetPlay.TraversalChoice", "direct"); C("NetPlay.UseUPNP", "False"); C("NetPlay.UseIndex", "False"); C("NetPlay.Nickname", nick == "" ? "Player" : nick); C("NetPlay.Address", "127.0.0.1"); C("NetPlay.ConnectPort", $"{Port}"); C("NetPlay.HostPort", $"{Port}"); C("NetPlay.BufferSize", $"{Buffer}");
        return l;
    }
    /// the add-on, and what it is to do
    public Dictionary<string, string> Env(string rom) => new()
    {
        ["QT_PLUGIN_PATH"] = OperatingSystem.IsWindows() ? DolphinPlay.Addon : DolphinPlay.Addon + ":/app/lib/plugins:/usr/share/runtime/lib/plugins",
        ["QT_QPA_GENERIC_PLUGINS"] = "oasisnetplay", ["OASIS_NETPLAY"] = Host ? "host" : "join", ["OASIS_NETPLAY_GAME"] = Path.GetFileName(DolphinPlay.Disc(rom)), ["OASIS_NETPLAY_PLAYERS"] = "2", ["OASIS_NETPLAY_OUT"] = Out, ["OASIS_NETPLAY_HERE"] = "1",
    };
}

/// one GameCube game with a friend, either side. Everything it tells comes on the UI thread
public sealed class DolphinPlay : FriendWay
{
    public static DolphinPlay? Now;
    public static bool Can(string emu, string sys) => emu == "dolphin" && sys == "gc" && RuntimeInformation.ProcessArchitecture == Architecture.X64;
    static void Log(string m) => Ui.Log("dolphin online: " + m);
    static void Ui_(Action a) => Dispatcher.UIThread.Post(() => { try { a(); } catch (Exception e) { Ui.Log("dolphin online: " + e); } });

    readonly bool host; readonly string id, friend, rom; readonly FriendTunnel way; readonly int port; bool looked, met; volatile bool over; string? waiting;
    /// "look" (getting ready), "meet" (looking for the friend's PC), "open" (the way is open), "on" (start the game: Room), "game" (both play), "end"
    public override string Step { get; protected set; } = "look";
    /// also "version" and "game" (not the same here and there)
    public override string Why { get; protected set; } = "";
    public override event Action? Changed;
    public DolphinRoom? Room { get; private set; }
    /// for the words: Dolphin here and there
    public string Mine = "", Theirs = "";

    public DolphinPlay(bool host, string id, string friend, string rom)
    {
        Now?.Dispose(); Now = this; this.host = host; this.id = id; this.friend = friend; this.rom = rom; port = FreePort(); way = new FriendTunnel(host, 0, port);
        // (closed on this PC: what the friend's side does then is no news, the game here is on its way out by itself)
        way.Open += () => Ui_(Opened); way.Lost += w => Ui_(() => { if (gone is not ("here" or "game")) End(w); }); way.Word += w => { if (w is "bye" or "game") Ui_(() => { if (gone is not ("here" or "game")) End(w); }); };
        Task.Run(async () =>
        {
            var v = Version(); await way.Look(); if (over) return;
            Ui_(() => { Mine = v; looked = true; if (!host) Send(); else if (waiting is { } w) { waiting = null; Heard(w); } });
        });
    }
    /// a UDP port nobody has on this PC now
    static int FreePort() { using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); s.Bind(new IPEndPoint(IPAddress.Loopback, 0)); return ((IPEndPoint)s.LocalEndPoint!).Port; }
    /// the disc of a game of several discs (a .m3u): Dolphin's own list has the discs only
    public static string Disc(string rom) => rom.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase) ? Setup.GameScan.FirstOfM3u(rom) ?? rom : rom;
    /// Dolphin's version on this PC ("2612"; "" not known: Dolphin itself says it then)
    static string Version()
    {
        try
        {
            if (OperatingSystem.IsWindows()) return (string?)JsonNode.Parse(File.ReadAllText(Path.Combine(Paths.Root, @"Tools\GameLauncher\updater\state.json")))?["Dolphin"] ?? "";
            var psi = new ProcessStartInfo("flatpak") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "info", "org.DolphinEmu.dolphin-emu" } }; psi.Environment["LC_ALL"] = "C";
            using var p = Process.Start(psi)!; var t = p.StandardOutput.ReadToEndAsync(); if (!p.WaitForExit(6000)) { p.Kill(); return ""; }
            return Regex.Match(t.Result, @"(?m)^\s*Version:\s*(\S+)") is { Success: true } m ? m.Groups[1].Value : "";
        }
        catch (Exception e) { Log("version: " + e.Message); return ""; }
    }

    void To(string s) { if (Step == s || Step == "end") return; Step = s; Log(s + (s == "open" ? $", {way.Ping} ms" : "")); try { Changed?.Invoke(); } catch (Exception e) { Log(e.Message); } }
    void Send() => _ = Friends.Link(friend, id, new JsonObject { ["key"] = way.PublicKey, ["at"] = new JsonArray(way.Addresses.Take(10).Select(a => (JsonNode?)a).ToArray()), ["dolphin"] = Mine, ["disc"] = Setup.GameScan.DiscId(Disc(rom)) ?? "" }.ToJsonString());
    /// what the friend's side sent through the friends service: the friend first, then the host answers
    public override void Heard(string body)
    {
        if (over || met) return; if (!looked) { waiting = body; return; }
        try
        {
            var j = JsonNode.Parse(body)!; Theirs = (string?)j["dolphin"] ?? "";
            if ((string?)j["no"] is { } no) { End(no is "version" or "game" ? no : "program"); return; }
            string disc = (string?)j["disc"] ?? "", mine = Setup.GameScan.DiscId(Disc(rom)) ?? "";
            var bad = Theirs != "" && Mine != "" && Theirs != Mine ? "version" : disc != "" && mine != "" && disc != mine ? "game" : "";
            if (bad != "") { Log($"not the same {bad}: {Mine} {mine} here, {Theirs} {disc} there"); _ = Friends.Link(friend, id, new JsonObject { ["no"] = bad, ["dolphin"] = Mine }.ToJsonString()); End(bad); return; }
            met = true; To("meet"); way.Meet((string)j["key"]!, j["at"]!.AsArray().Select(a => (string)a!), id); if (host) Send();
        }
        catch (Exception e) { Log("not understood: " + e.Message); End("program"); }
    }

    void Opened()
    {
        if (over) return; To("open");
        try
        {
            Unpack(); var f = Path.Combine(Folder, "room.txt"); File.Delete(f); File.Delete(f + ".stop"); File.Delete(f + ".up"); File.Delete(f + ".pause");
            // the way there and back in 15 ms steps, two more for a slow moment, and never under Dolphin's own 5
            Room = new DolphinRoom(host, port, Math.Clamp((int)Math.Ceiling(way.Ping / 15.0) + 2, 5, 30), f); Log($"room: {(host ? "host" : "friend")}, {Room.Buffer} ahead");
        }
        catch (Exception e) { Log(e.ToString()); End("program"); return; }
        To("on"); new Thread(Watch) { IsBackground = true, Name = "dolphin room" }.Start();
    }

    // ---------------- what Dolphin tells
    int read; volatile bool started; volatile string gone = "";
    /// the game was really up on both
    public bool Began => started;
    void Watch()
    {
        var sw = Stopwatch.StartNew(); bool told = false;
        while (!over)
        {
            Thread.Sleep(started ? 300 : 150); Read(); if (over) return;
            // the friend hears it now, not when Dolphin is gone at last (it takes seconds, and waits for the other side when that one is paused)
            // (and that the two games are not the same: only the host's Dolphin says it)
            if (gone is "here" or "game" && !told) { told = true; for (int i = 0; i < 3; i++) way.Tell(gone == "here" ? "bye" : "game"); }
            if (started && Step != "game") Ui_(() => To("game"));
            if (started || gone != "") continue;
            // two minutes in all (a new version of Dolphin going in first, a question before the game); the add-on speaks as soon as Dolphin is up
            if (sw.Elapsed.TotalSeconds > 120) { Log("the game did not start in two minutes"); Ui_(() => End("program")); return; }
            if (read == 0 && Room is { } r && File.Exists(r.Up) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(r.Up)).TotalSeconds > 40) { Log("nothing from the add-on"); Ui_(() => End("program")); return; }
        }
    }
    readonly object gate = new();
    void Read()
    {
        lock (gate)
            try
            {
                if (Room is not { } r || !File.Exists(r.Out)) return; string[] l; using (var fs = new FileStream(r.Out, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) l = new StreamReader(fs).ReadToEnd().Split('\n');
                for (; read < l.Length - 1; read++)
                {
                    var s = l[read].Trim(); int k = s.IndexOf(' '); var w = k < 0 ? s : s[(k + 1)..]; Log("  " + s);
                    if (w == "started") started = true; else if (gone != "") continue;
                    else if (w == "closed here") gone = "here"; else if (w == "stopped") gone = "bye"; else if (w == "lost") gone = "quiet"; else if (w.StartsWith("other-game")) gone = "game"; else if (w.StartsWith("failed")) gone = "program";
                }
            }
            catch (Exception e) { Log("room: " + e.Message); }
    }
    /// Dolphin has closed, or was never started: why ("" it was closed or called off here)
    public string Ended() { Read(); return gone switch { "here" => "", "" => started || over || Room == null || !File.Exists(Room.Up) ? "" : "program", _ => gone }; }

    public override void Finish(string why) => End(why);
    void End(string why) { if (over) return; Why = why; Dispose(); }
    public override void Dispose()
    {
        if (over) return; over = true; if (Now == this) Now = null; Log("end" + (Why != "" ? ": " + Why : ""));
        try { if (Room != null) File.WriteAllText(Room.Stop, ""); } catch (Exception e) { Log("stop: " + e.Message); }
        way.Dispose(); Step = "end"; try { Changed?.Invoke(); } catch (Exception e) { Log(e.Message); }
    }

    // ---------------- the add-on, out of this program (Linux: in the home folder, where the flatpak can read it)
    static string Folder => Path.Combine(GameSetting.TestStore ?? (OperatingSystem.IsWindows() ? Paths.UserState : Path.Combine(Paths.DataHome, "oasis-play")), "netplay");
    /// the folder Qt looks in (it has generic/ inside)
    public static string Addon => Path.Combine(Folder, "qt");
    /// Linux: the folder Dolphin's flatpak may write in
    public static string Shared => Folder;
    static void Unpack()
    {
        var name = OperatingSystem.IsWindows() ? "oasisnetplay.dll" : "liboasisnetplay.so"; var dir = Path.Combine(Addon, "generic"); Directory.CreateDirectory(dir);
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("netplay/" + name) ?? throw new FileNotFoundException(name); var b = new byte[s.Length]; s.ReadExactly(b);
        var f = Path.Combine(dir, name); if (File.Exists(f) && File.ReadAllBytes(f).AsSpan().SequenceEqual(b)) return;
        File.WriteAllBytes(f + ".new", b); File.Move(f + ".new", f, true);
    }
}
