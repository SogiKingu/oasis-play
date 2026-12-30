// A game with a friend that runs on both PCs at once by the emulator's own way of playing with others (GameCube, Wii: DolphinPlay.cs, Nintendo 64:
// N64Play.cs, PlayStation 1 and others in step: PsxPlay.cs, StepPlay.cs, PlayStation 2: Ps2Play.cs, Dreamcast: DreamcastPlay.cs), Windows and Linux the same. What is the same for all of them is here:
//   The two PCs find each other as for a game over the screen (FriendTunnel): the emulator talks to this PC only (127.0.0.1), and the tunnel
//   carries it to the friend's, encrypted. No router settings, and nothing of ours in the middle.
//   Both need the same emulator and the same game: asked before anything opens, so the player reads why instead of an emulator's error.
//   The host's save is the one played on, and gets what is saved; the friend's own is not touched. (Switch, SwitchPlay.cs, 3DS, ThreeDsPlay.cs, PSP, PspPlay.cs, DS, DsPlay.cs, Xbox, XboxPlay.cs, and PS Vita, VitaPlay.cs: consoles side by
// side, each with its own save, and one can go on without the other.)
// LibraryScreen.cs has the invite and the words.
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;

namespace OasisPlay;

/// what the emulator's start needs to know: host or friend, the port on this PC, how many turns of the controllers are kept ahead (Dolphin: of
/// its buffer; N64: frames), and the file the two programs talk by (with ".stop" after its name: the game with the friend is over; ".up": the
/// emulator is being started). On Linux it goes to the launcher as one line (FriendTalk)
public abstract record FriendRoom(bool Host, int Port, int Buffer, string Out)
{
    /// the emulator that plays it, by the name the launchers know
    public abstract string Emu { get; }
    /// what more this emulator's start needs (DolphinRoom.Pads), with @ between
    protected virtual string More => "";
    /// how many play at this PC, each with a controller (Dolphin, Switch: the only ones that take more than one)
    public int Here { get; init; } = 1;
    public string Line => $"{Emu}:{More}|{(Host ? "host" : "join")}:{Here}|{Port}|{Buffer}|{Out}";
    public static FriendRoom? From(string s)
    {
        var p = s.Split('|', 5); if (p.Length != 5 || !int.TryParse(p[2], out var port) || !int.TryParse(p[3], out var b)) return null;
        var w = p[1].Split(':'); p[1] = w[0]; int here = w.Length > 1 && int.TryParse(w[1], out var hn) ? Math.Clamp(hn, 1, 4) : 1;
        var e = p[0].Split(':', 2); var m = e[^1].Split('@'); string M(int i) => i < m.Length ? m[i] : ""; int N(int i) => int.TryParse(M(i), out var n) ? n : 2; FriendRoom? r = e[0] switch { "dolphin" => new DolphinRoom(p[1] == "host", port, b, p[4], M(0), N(1), N(2)), "gopher64" => new N64Room(p[1] == "host", port, b, p[4], N(0), N(1)), "flynet" => new FlycastRoom(p[1] == "host", port, b, p[4], $"{M(0)}:{M(1)}"), "lichii" => new LichiiRoom(p[1] == "host", port, b, p[4], M(0), N(1)), "azahar" => new AzaharRoom(p[1] == "host", port, b, p[4], M(0), N(1)), "xemu" => new XboxRoom(p[1] == "host", port, b, p[4], N(0)), "retroarch" when e[^1] == "ps2" => new Ps2Room(p[1] == "host", port, b, p[4]), "vita3k" => new VitaRoom(p[1] == "host", port, b, p[4], M(0), N(1)), "retroarch" when e[^1] == "psp" => new AdhocRoom(p[1] == "host", port, b, p[4]), "retroarch" when e[^1] is "ds" or "ds2" => new DsRoom(p[1] == "host", port, b, p[4], e[^1] == "ds2"), "retroarch" when M(0) == "psx" => new PsxRoom(p[1] == "host", port, b, p[4], M(1) == "d" ? "d" : "a", M(2) == "2" ? 2 : 1), "retroarch" when M(0) == "step" && StepKind.Of(M(1)) is { } sk => new KindRoom(p[1] == "host", port, b, p[4], sk), _ => null }; return r == null ? null : r with { Here = here };
    }
    /// the game's own 16:9, "on" or "off" ("": as in Settings), for Prepare (Dreamcast)
    public string Wide { get; set; } = "";
    protected static void Log(string m) => Ui.Log("room: " + m);
    public string Stop => Out + ".stop"; public string Up => Out + ".up";
    public bool Stopped => File.Exists(Stop);
    /// the last thing before the emulator is started, on a thread of its own: until it may be (StepRoom)
    public virtual void Wait() { }
    /// the emulator is being started now (after the questions before a game, if there were any)
    public void Going() { began = DateTime.UtcNow; try { File.WriteAllText(Up, ""); } catch (Exception e) { Log(e.Message); } }
    DateTime began = DateTime.MaxValue;
    /// after the game, when one of these saves was written in it: see OldSpot
    protected void Saved(string rom, IEnumerable<string> files) { try { if (files.Any(f => File.GetLastWriteTimeUtc(f) >= began)) OldSpot.Saved(OldSpot.Key(rom)); } catch (Exception e) { Log(e.Message); } }
    protected static IEnumerable<string> FilesIn(string dir) => Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }) : Array.Empty<string>();
    /// our menu is open over the game. Never frozen: the friend's side would give it up
    public virtual void Hold(bool on) { }
    /// before the start, after the players and the game's settings: pad: the controller's path as SDL says it; res: the game's own resolution
    public virtual void Prepare(string rom, string pad, string res) { }
    /// the emulator's arguments and environment, for this start only
    public abstract List<string> Args(string rom, string nick);
    public abstract Dictionary<string, string> Env(string rom);
    /// RetroArch (RaRoom.cs): started with its own arguments as for every game after Args, with this as the folder of our files, and with these lines after all the others
    public virtual string Dir => "";
    public virtual List<string> Lines(string rom, string nick) => new();
    /// the emulator is gone
    public virtual void Done(string rom) { }
}

/// "Continue where you left off?" goes back to the last game played alone. When the game was saved with a friend after that, going back would
/// undo it (and the next save go over it), so that older spot is not offered. It is not deleted: only the time is written down here
public static class OldSpot
{
    static string At => Path.Combine(RoomPlay.Folder, "old-spots.json");
    static JsonObject All() { try { if (File.Exists(At)) return JsonNode.Parse(File.ReadAllText(At)) as JsonObject ?? new(); } catch (Exception e) { Ui.Log("old spots: " + e.Message); } return new(); }
    /// this player's game
    public static string Key(string rom) => Players.Current().id + "|" + Path.GetFileNameWithoutExtension(rom);
    public static void Saved(string key)
    {
        try { var j = All(); j[key] = DateTime.UtcNow.ToString("o"); File.WriteAllText(At, j.ToJsonString()); Ui.Log("saved with a friend: the older spot is not offered"); } catch (Exception e) { Ui.Log("old spots: " + e.Message); }
    }
    /// the same for a spot known by its time only (DuckStation on Windows: resume.json)
    public static bool Since(string rom, string time) => (string?)All()[Key(rom)] is { } s && DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) && DateTime.TryParse(time, null, System.Globalization.DateTimeStyles.RoundtripKind, out var at) && at.ToUniversalTime() < t;
    /// Dreamcast: one memory card for all its games and players, and a spot has the whole card in it: going back in any of them would undo the save
    public const string Dreamcast = "dreamcast";
    public static bool Is(string rom, string state, string core) => Is(rom, state) || core == "flycast" && Older(Dreamcast, state);
    public static bool Is(string rom, string state) => Older(Key(rom), state);
    static bool Older(string key, string state) => (string?)All()[key] is { } s && DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) && File.GetLastWriteTimeUtc(state) < t;
}

/// one game with friends, each on their own PC, either side. Everything it tells comes on the UI thread
public abstract class RoomPlay : FriendWay
{
    public static RoomPlay? Now;
    /// which game goes which way; null: this one does not go like this
    public static string? Way(string emu, string core, string sys, string file = "") => DolphinPlay.Can(emu, sys) ? "dolphin" : N64Play.Can(emu, core, sys, file) ? "gopher64" : SwitchPlay.Can(emu, sys, file) ? "lichii" : PspPlay.Can(emu, core, sys, file) ? "psp" : ThreeDsPlay.Can(emu, core, sys, file) ? "azahar" : DsPlay.Can(emu, core, sys, file) ? "ds" : XboxPlay.Can(emu, sys, file) ? "xemu" : PsxPlay.Can(emu, core, sys, file) ? "psx" : DreamcastPlay.Can(emu, core, sys, file) ? "flycast" : Ps2Play.Can(emu, sys, file) ? "ps2" : VitaPlay.Can(emu, sys, file) ? "vita3k" : StepKind.With(emu, core, sys, file)?.Way;
    /// both PCs run the same game in step, in RetroArch (StepPlay.cs)
    public static bool Same(string? way) => way == "psx" || StepKind.Of(way) != null;
    /// two consoles side by side, each with its own save: the players find each other inside the game
    public static bool Beside(string? way) => way is "lichii" or "psp" or "azahar" or "ds" or "xemu" or "vita3k";
    /// each plays on a save of their own (Game Boy and Game Gear with the cable: both consoles run on both PCs, so leaving ends it, but each has its own)
    public static bool OwnSave(string? way) => Beside(way) || way is "gb" or "gg";
    /// the way knows by itself which games have something to play between two consoles, however many players the lists give them
    public static bool Knows(string? way) => OwnSave(way);
    /// one who leaves ends it for everybody (the same as GoesOnAlone false, for the words before there is a game)
    public static bool EndsForAll(string? way) => way is "dolphin" or "gopher64" or "flycast" or "ps2" || Same(way);
    /// how many friends at once (DS: what two of them say to each other must be back within a few ms, more than two never is; in step and PlayStation 2: the console's two controllers; Dreamcast: Flycast takes two)
    public static int Most(string way) => way is "ds" or "flycast" or "ps2" || Same(way) ? 1 : 3;
    /// two beside each other at one PC can play it so (N64: gopher64 takes one at a PC; PSP, 3DS, DS: one console, one player)
    public static bool Several(string way) => way is "dolphin" or "lichii" or "xemu";
    /// what the games of it mostly call that in their menus
    public static (string, string) Menus(string way) => way == "xemu" ? ("System\u00a0Link", "Multiplayer") : way is "psp" or "vita3k" ? ("Ad\u00a0Hoc", "Multiplayer") : way == "azahar" ? ("Local\u00a0Play", "Local\u00a0Multiplayer") : way == "ds" ? ("Wireless\u00a0Play", "Multi-Card\u00a0Play") : ("Local\u00a0Wireless", "Wireless\u00a0Play");
    /// what that play is called on this console, in a sentence
    public static (string ar, string en) Local(string way) => way == "xemu" ? ("اللعب بين الأجهزة", "play between consoles") : ("اللعب المحلي اللاسلكي", "local wireless play");
    /// (the friends are added after it: FriendWay.Add)
    public static RoomPlay Make(string way, bool host, string rom) => way == "gopher64" ? new N64Play(host, rom) : way == "lichii" ? new SwitchPlay(host, rom) : way == "psp" ? new PspPlay(host, rom) : way == "azahar" ? new ThreeDsPlay(host, rom) : way == "ds" ? new DsPlay(host, rom) : way == "xemu" ? new XboxPlay(host, rom) : way == "psx" ? new PsxPlay(host, rom) : way == "flycast" ? new DreamcastPlay(host, rom) : way == "ps2" ? new Ps2Play(host, rom) : way == "vita3k" ? new VitaPlay(host, rom) : StepKind.Of(way) is { } k ? new StepKindPlay(k, host, rom) : new DolphinPlay(host, rom);

    protected readonly string rom; protected volatile bool started; protected volatile string gone = "";
    public FriendRoom? Room { get; private set; }
    /// for the words: the emulator's version here and there
    public string Mine = "", Theirs = "";
    /// the emulator closes by itself when the friend is gone (Dolphin's add-on); else this program closes it at once
    public virtual bool ClosesItself => false;
    /// the friend gone: the game here is not closed, it goes on for one (Switch)
    public virtual bool GoesOnAlone => false;
    /// the way there and back is longer than this, ms: it is not opened ("far"). 0: any
    protected virtual int Farthest => 0;
    /// so far from each other that the game is slower than alone
    public virtual bool Slow => false;
    /// the game was really up on both
    public bool Began => started;
    protected override bool GoesOnWithout => GoesOnAlone;
    // (closed on this PC: what the friend's side does then is no news, the game here is on its way out by itself)
    protected override bool Deaf => gone is "here" or "game";

    protected RoomPlay(string tag, bool host, string rom) : base(tag, host) { Now?.Dispose(); Now = this; this.rom = rom; }
    /// everybody is there: what the emulator is started with (Seat, Count: whose place this is, and how many play)
    protected abstract FriendRoom Make();
    /// on a thread of its own from the start to the end: sets started and gone
    protected abstract void Watch();
    /// a UDP port nobody has on this PC now
    protected static int FreePort() { using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); s.Bind(new IPEndPoint(IPAddress.Loopback, 0)); return ((IPEndPoint)s.LocalEndPoint!).Port; }

    protected override void AllIn()
    {
        // (a few more answers first: the first one alone can be slow. The host looks for all)
        if (Farthest > 0 && host) Task.Delay(2500).ContinueWith(_ => Ui_(() =>
        {
            if (over) return; if (Least <= Farthest) { Go(); return; }
            Log($"too far for this one: {Least:0} ms"); Tell("far", true); End("far");
        }));
        else Go();
    }
    void Go()
    {
        try
        {
            Room = Make() with { Here = Here }; foreach (var x in new[] { "", ".stop", ".up", ".pause", ".gone", ".go" }) File.Delete(Room.Out + x); Log($"room: {(host ? "host" : "friend")}, PC {Seat} of {Count}, {Here} here, {Room.Buffer} ahead");
        }
        catch (Exception e) { Log(e.ToString()); End("program"); return; }
        if (host) SayGo(); To("on"); new Thread(() => { try { Watch(); } catch (Exception e) { Log(e.ToString()); Ui_(() => End("program")); } }) { IsBackground = true, Name = "friend room" }.Start();
    }
    /// (from Watch) both play
    protected void Playing() { if (Step != "game") Ui_(() => To("game")); }
    /// the emulator has closed, or was never started: why ("" it was closed or called off here)
    public virtual string Ended() => gone switch { "here" => "", "" => started || over || Room == null || !File.Exists(Room.Up) ? "" : "program", _ => gone };
    protected override void Closing()
    {
        if (Now == this) Now = null; try { if (Room != null && !GoesOnAlone) File.WriteAllText(Room.Stop, ""); } catch (Exception e) { Log("stop: " + e.Message); }
    }

    /// an add-on of ours for an emulator made with Qt, out of this program, where Qt looks for it (folder/generic)
    protected static void PutAddon(string folder, string name)
    {
        var dir = Path.Combine(folder, "generic"); Directory.CreateDirectory(dir);
        using var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("netplay/" + name) ?? throw new FileNotFoundException(name); var b = new byte[s.Length]; s.ReadExactly(b);
        var f = Path.Combine(dir, name); if (File.Exists(f) && File.ReadAllBytes(f).AsSpan().SequenceEqual(b)) return;
        File.WriteAllBytes(f + ".new", b); File.Move(f + ".new", f, true);
    }

    /// where these games' small files are (Linux: in the home folder, where Dolphin's flatpak can read it)
    public static string Folder { get { var d = Path.Combine(GameSetting.TestStore ?? (OperatingSystem.IsWindows() ? Paths.UserState : Path.Combine(Paths.DataHome, "oasis-play")), "netplay"); Directory.CreateDirectory(d); return d; } }
}
