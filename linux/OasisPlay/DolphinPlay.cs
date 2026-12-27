// A GameCube or Wii game with a friend, each on their own PC (RoomPlay.cs), Windows and Linux the same: Dolphin's own NetPlay, opened and joined without a
// window or a press. Dolphin itself is the official one, unchanged; a small Qt add-on of ours (netplay/oasisnetplay.cpp, inside this
// program) is loaded into it for this one start, by its environment only, and presses for the player what its NetPlay window has.
//   Dolphin's room is one UDP port on this PC, and the tunnel carries it to the friend's. Dolphin itself plays on the host's save.
//   A Wii game that knows the Wii Remote only (WiiPads.cs): the add-on gives each side one in Dolphin's room, which gives out GameCube controllers
// only by itself. The host's side says which of the two it is; the friend's keeps its own choice of what is on the remote.
// LibraryScreen.cs has the invite and the words. What Dolphin tells comes in a file (room.txt), read here twice a second.
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

/// what Dolphin is started with. Out: the file its add-on writes in. Pads: a Wii game's controller on this side (WiiPads.Kinds; "" a GameCube game)
public sealed record DolphinRoom(bool Host, int Port, int Buffer, string Out, string Pads = "") : FriendRoom(Host, Port, Buffer, Out)
{
    public override string Emu => "dolphin";
    protected override string More => Pads;
    /// our menu is open: Dolphin's own pause (the add-on), it goes on talking to the friend's. 30 seconds without a word and the friend's side gives it up
    public override void Hold(bool on) { try { if (on) File.WriteAllText(Out + ".pause", ""); else File.Delete(Out + ".pause"); } catch (Exception e) { Log(e.Message); } }

    /// Dolphin's arguments for this game (settings for this start only: the player's own are not changed)
    public override List<string> Args(string rom, string nick)
    {
        rom = DolphinPlay.Disc(rom); var l = new List<string>(); void C(string k, string v) { l.Add("-C"); l.Add("Dolphin." + k + "=" + v); }
        C("General.ISOPaths", "1"); C("General.ISOPath0", Path.GetDirectoryName(rom)!); C("Display.RenderToMain", "False"); C("Display.Fullscreen", "True"); C("Interface.ConfirmStop", "False"); C("Interface.PauseOnFocusLost", "False"); C("Core.EnableCheats", "False");   // (Dolphin gives the host's cheats to the friend too, who never asked for them)
        // (Dolphin's exclusive full screen fights our menu for the front: with a friend Dolphin is not frozen under it)
        l.Add("-C"); l.Add("Graphics.Settings.BorderlessFullscreen=True"); C("Interface.SkipNKitWarning", "True");   // (a question of Dolphin's before a game packed that way: nobody would answer it)
        C("NetPlay.TraversalChoice", "direct"); C("NetPlay.UseUPNP", "False"); C("NetPlay.UseIndex", "False"); C("NetPlay.Nickname", nick == "" ? "Player" : nick); C("NetPlay.Address", "127.0.0.1"); C("NetPlay.ConnectPort", $"{Port}"); C("NetPlay.HostPort", $"{Port}"); C("NetPlay.BufferSize", $"{Buffer}");
        return l;
    }
    /// the add-on, and what it is to do
    public override Dictionary<string, string> Env(string rom) => new()
    {
        ["QT_PLUGIN_PATH"] = OperatingSystem.IsWindows() ? DolphinPlay.Addon : DolphinPlay.Addon + ":/app/lib/plugins:/usr/share/runtime/lib/plugins",
        ["QT_QPA_GENERIC_PLUGINS"] = "oasisnetplay", ["OASIS_NETPLAY"] = Host ? "host" : "join", ["OASIS_NETPLAY_GAME"] = Path.GetFileName(DolphinPlay.Disc(rom)), ["OASIS_NETPLAY_PLAYERS"] = "2", ["OASIS_NETPLAY_OUT"] = Out, ["OASIS_NETPLAY_HERE"] = "1", ["OASIS_NETPLAY_PADS"] = Pads is "" or "gc" ? Pads : "wii",
    };
}

/// one GameCube or Wii game with a friend, either side
public sealed class DolphinPlay : RoomPlay
{
    public static bool Can(string emu, string sys) => emu == "dolphin" && (sys == "gc" || sys == "wii") && RuntimeInformation.ProcessArchitecture == Architecture.X64;
    readonly int port; string disc = "", pads = "";
    public DolphinPlay(bool host, string id, string friend, string rom) : this(host, id, friend, rom, FreePort()) { }
    DolphinPlay(bool host, string id, string friend, string rom, int port) : base("dolphin online", host, id, friend, rom, new FriendTunnel(host, 0, port)) => this.port = port;
    public override bool ClosesItself => true;
    protected override void Look() { Mine = Version(); disc = Setup.GameScan.DiscId(Disc(rom)) ?? ""; if (WiiPads.IsWii(rom)) pads = WiiPads.Of(rom, GameSetting.Own(rom, "wiipad")); }
    protected override void About(JsonObject j) { j["dolphin"] = Mine; j["disc"] = disc; if (pads != "") j["pads"] = pads; }
    protected override string Differs(JsonNode j)
    {
        Theirs = (string?)j["dolphin"] ?? ""; string d = (string?)j["disc"] ?? "";
        // (GameCube controllers or Wii Remotes: both sides the host's way)
        if (!host && pads != "" && (string?)j["pads"] is { } p && WiiPads.Kinds.Contains(p) && (p == "gc") != (pads == "gc")) pads = p;
        return Theirs != "" && Mine != "" && Theirs != Mine ? "version" : d != "" && disc != "" && d != disc ? "game" : "";
    }
    // the way there and back in 15 ms steps, two more for a slow moment, and never under Dolphin's own 5
    protected override FriendRoom Make() { Unpack(); return new DolphinRoom(host, port, Math.Clamp((int)Math.Ceiling(way.Ping / 15.0) + 2, 5, 30), Path.Combine(Folder, "room.txt"), pads); }
    /// the disc of a game of several discs (a .m3u): Dolphin's own list has the discs only
    public static string Disc(string rom) => rom.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase) ? Setup.GameScan.FirstOfM3u(rom) ?? rom : rom;
    /// Dolphin's version on this PC ("2612"; "" not known: Dolphin itself says it then)
    string Version()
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

    // ---------------- what Dolphin tells
    int read;
    protected override void Watch()
    {
        var sw = Stopwatch.StartNew(); bool told = false;
        while (!over)
        {
            Thread.Sleep(started ? 300 : 150); Read(); if (over) return;
            // the friend hears it now, not when Dolphin is gone at last (it takes seconds, and waits for the other side when that one is paused)
            // (and that the two games are not the same: only the host's Dolphin says it)
            if (gone is "here" or "game" && !told) { told = true; for (int i = 0; i < 3; i++) way.Tell(gone == "here" ? "bye" : "game"); }
            if (started) Playing();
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
    public override string Ended() { Read(); return base.Ended(); }

    // ---------------- the add-on, out of this program (Linux: in the home folder, where the flatpak can read it)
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
