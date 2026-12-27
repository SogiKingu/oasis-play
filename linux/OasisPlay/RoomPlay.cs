// A game with a friend that runs on both PCs at once by the emulator's own way of playing with others (GameCube, Wii: DolphinPlay.cs, Nintendo 64:
// N64Play.cs), Windows and Linux the same. What is the same for all of them is here:
//   The two PCs find each other as for a game over the screen (FriendTunnel): the emulator talks to this PC only (127.0.0.1), and the tunnel
//   carries it to the friend's, encrypted. No router settings, and nothing of ours in the middle.
//   Both need the same emulator and the same game: asked before anything opens, so the player reads why instead of an emulator's error.
//   The host's save is the one played on, and gets what is saved; the friend's own is not touched. (Switch, SwitchPlay.cs, 3DS, ThreeDsPlay.cs, PSP, PspPlay.cs, and DS, DsPlay.cs: two consoles side by
// side, each with its own save, and one can go on without the other.)
// LibraryScreen.cs has the invite and the words.
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using Avalonia.Threading;

namespace OasisPlay;

/// what the emulator's start needs to know: host or friend, the port on this PC, how many turns of the controllers are kept ahead (Dolphin: of
/// its buffer; N64: frames), and the file the two programs talk by (with ".stop" after its name: the game with the friend is over; ".up": the
/// emulator is being started). On Linux it goes to the launcher as one line (FriendTalk)
public abstract record FriendRoom(bool Host, int Port, int Buffer, string Out)
{
    /// the emulator that plays it, by the name the launchers know
    public abstract string Emu { get; }
    /// what more this emulator's start needs (DolphinRoom.Pads)
    protected virtual string More => "";
    public string Line => $"{Emu}:{More}|{(Host ? "host" : "join")}|{Port}|{Buffer}|{Out}";
    public static FriendRoom? From(string s)
    {
        var p = s.Split('|', 5); if (p.Length != 5 || !int.TryParse(p[2], out var port) || !int.TryParse(p[3], out var b)) return null;
        var e = p[0].Split(':', 2); return e[0] switch { "dolphin" => new DolphinRoom(p[1] == "host", port, b, p[4], e[^1] == "dolphin" ? "" : e[^1]), "gopher64" => new N64Room(p[1] == "host", port, b, p[4]), "lichii" => new LichiiRoom(p[1] == "host", port, b, p[4], e[^1]), "azahar" => new AzaharRoom(p[1] == "host", port, b, p[4], e[^1]), "retroarch" when e[^1] == "psp" => new AdhocRoom(p[1] == "host", port, b, p[4]), "retroarch" when e[^1] is "ds" or "ds2" => new DsRoom(p[1] == "host", port, b, p[4], e[^1] == "ds2"), _ => null };
    }
    protected static void Log(string m) => Ui.Log("room: " + m);
    public string Stop => Out + ".stop"; public string Up => Out + ".up";
    public bool Stopped => File.Exists(Stop);
    /// the emulator is being started now (after the questions before a game, if there were any)
    public void Going() { try { File.WriteAllText(Up, ""); } catch (Exception e) { Log(e.Message); } }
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

/// one game with a friend, each on their own PC, either side. Everything it tells comes on the UI thread
public abstract class RoomPlay : FriendWay
{
    public static RoomPlay? Now;
    /// which game goes which way; null: this one does not go like this
    public static string? Way(string emu, string core, string sys, string file = "") => DolphinPlay.Can(emu, sys) ? "dolphin" : N64Play.Can(emu, core, sys, file) ? "gopher64" : SwitchPlay.Can(emu, sys, file) ? "lichii" : PspPlay.Can(emu, core, sys, file) ? "psp" : ThreeDsPlay.Can(emu, core, sys, file) ? "azahar" : DsPlay.Can(emu, core, sys, file) ? "ds" : null;
    /// two consoles side by side, each with its own save: the players find each other inside the game
    public static bool Beside(string? way) => way is "lichii" or "psp" or "azahar" or "ds";
    /// what the games of it mostly call that in their menus
    public static (string, string) Menus(string way) => way == "psp" ? ("Ad\u00a0Hoc", "Multiplayer") : way == "azahar" ? ("Local\u00a0Play", "Local\u00a0Multiplayer") : way == "ds" ? ("Wireless\u00a0Play", "Multi-Card\u00a0Play") : ("Local\u00a0Wireless", "Wireless\u00a0Play");
    public static RoomPlay Make(string way, bool host, string id, string friend, string rom) => way == "gopher64" ? new N64Play(host, id, friend, rom) : way == "lichii" ? new SwitchPlay(host, id, friend, rom) : way == "psp" ? new PspPlay(host, id, friend, rom) : way == "azahar" ? new ThreeDsPlay(host, id, friend, rom) : way == "ds" ? new DsPlay(host, id, friend, rom) : new DolphinPlay(host, id, friend, rom);
    protected void Log(string m) => Ui.Log(tag + ": " + m);
    protected void Ui_(Action a) => Dispatcher.UIThread.Post(() => { try { a(); } catch (Exception e) { Log(e.ToString()); } });

    protected readonly bool host; protected readonly string id, friend, rom; readonly string tag; protected readonly FriendTunnel way;
    bool looked, met; protected volatile bool over; string? waiting; protected volatile bool started; protected volatile string gone = "";
    /// "look" (getting ready), "meet" (looking for the friend's PC), "open" (the way is open), "on" (start the game: Room), "game" (both play), "end"
    public override string Step { get; protected set; } = "look";
    /// also "version" and "game" (not the same here and there)
    public override string Why { get; protected set; } = "";
    public override event Action? Changed;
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

    protected RoomPlay(string tag, bool host, string id, string friend, string rom, FriendTunnel way)
    {
        Now?.Dispose(); Now = this; this.tag = tag; this.host = host; this.id = id; this.friend = friend; this.rom = rom; this.way = way;
        // (closed on this PC: what the friend's side does then is no news, the game here is on its way out by itself)
        way.Open += () => Ui_(Opened); way.Lost += w => Ui_(() => { if (gone is not ("here" or "game")) End(w); }); way.Word += w => { if (w is "bye" or "game" or "far") Ui_(() => { if (gone is not ("here" or "game")) End(w); }); };
        Task.Run(async () =>
        {
            try { Look(); } catch (Exception e) { Log(e.ToString()); Ui_(() => { No("program"); End("program"); }); return; }
            await way.Look(); if (over) return;
            Ui_(() => { looked = true; if (!host) Send(); else if (waiting is { } w) { waiting = null; Heard(w); } });
        });
    }
    /// this PC's side, off the UI thread: the emulator's version, what the game's file is
    protected abstract void Look();
    /// what the friend's side is told of it, and what is not the same there ("version", "game", "" all the same)
    protected abstract void About(JsonObject j); protected abstract string Differs(JsonNode j);
    /// the way is open: what the emulator is started with
    protected abstract FriendRoom Make();
    /// on a thread of its own from the start to the end: sets started and gone
    protected abstract void Watch();
    /// a UDP port nobody has on this PC now
    protected static int FreePort() { using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); s.Bind(new IPEndPoint(IPAddress.Loopback, 0)); return ((IPEndPoint)s.LocalEndPoint!).Port; }

    void To(string s) { if (Step == s || Step == "end") return; Step = s; Log(s + (s == "open" ? $", {way.Ping} ms" : "")); try { Changed?.Invoke(); } catch (Exception e) { Log(e.Message); } }
    void Send() { var j = new JsonObject { ["key"] = way.PublicKey, ["at"] = new JsonArray(way.Addresses.Take(10).Select(a => (JsonNode?)a).ToArray()) }; About(j); _ = Friends.Link(friend, id, j.ToJsonString()); }
    void No(string why) { var j = new JsonObject { ["no"] = why }; About(j); _ = Friends.Link(friend, id, j.ToJsonString()); }
    /// what the friend's side sent through the friends service: the friend first, then the host answers
    public override void Heard(string body)
    {
        if (over || met) return; if (!looked) { waiting = body; return; }
        try
        {
            var j = JsonNode.Parse(body)!; var bad = Differs(j);
            if ((string?)j["no"] is { } no) { End(no is "version" or "game" ? no : "program"); return; }
            if (bad != "") { Log($"not the same {bad} there: {Mine} here, {Theirs} there"); No(bad); End(bad); return; }
            met = true; To("meet"); way.Meet((string)j["key"]!, j["at"]!.AsArray().Select(a => (string)a!), id); if (host) Send();
        }
        catch (Exception e) { Log("not understood: " + e.Message); End("program"); }
    }
    void Opened()
    {
        if (over) return; To("open");
        // (a few more answers first: the first one alone can be slow)
        if (Farthest > 0) DispatcherTimer.RunOnce(() =>
        {
            if (over) return; if (way.Least <= Farthest) { Go(); return; }
            Log($"too far for this one: {way.Least:0} ms"); for (int i = 0; i < 3; i++) way.Tell("far"); End("far");
        }, TimeSpan.FromSeconds(2.5));
        else Go();
    }
    void Go()
    {
        try
        {
            Room = Make(); foreach (var x in new[] { "", ".stop", ".up", ".pause", ".gone" }) File.Delete(Room.Out + x); Log($"room: {(host ? "host" : "friend")}, {Room.Buffer} ahead");
        }
        catch (Exception e) { Log(e.ToString()); End("program"); return; }
        To("on"); new Thread(() => { try { Watch(); } catch (Exception e) { Log(e.ToString()); Ui_(() => End("program")); } }) { IsBackground = true, Name = "friend room" }.Start();
    }
    /// (from Watch) both play
    protected void Playing() { if (Step != "game") Ui_(() => To("game")); }
    /// the emulator has closed, or was never started: why ("" it was closed or called off here)
    public virtual string Ended() => gone switch { "here" => "", "" => started || over || Room == null || !File.Exists(Room.Up) ? "" : "program", _ => gone };

    public override void Finish(string why) => End(why);
    protected void End(string why) { if (over) return; Why = why; Dispose(); }
    public override void Dispose()
    {
        if (over) return; over = true; if (Now == this) Now = null; Log("end" + (Why != "" ? ": " + Why : ""));
        try { if (Room != null && !GoesOnAlone) File.WriteAllText(Room.Stop, ""); } catch (Exception e) { Log("stop: " + e.Message); }
        way.Dispose(); Step = "end"; try { Changed?.Invoke(); } catch (Exception e) { Log(e.Message); }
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
