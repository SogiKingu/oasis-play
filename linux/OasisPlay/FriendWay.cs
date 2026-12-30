// A game with friends whose PCs talk to each other straight (FriendTunnel.cs), over the screen (ScreenPlay.cs) or each running it (RoomPlay.cs):
// what the two have the same. The one with the game (the host) has a way of their own to every friend, a friend has one, to the host. Friends
// never learn each other's address: what they have to say to each other goes through the host's PC.
//   The game begins when everybody who said yes is there and nobody is still being asked (Hold), or when the host does not want to wait (StartNow).
//   More than one can play at a PC (Here): two beside each other with a friend, or with two beside each other there.
//   One who leaves: the rest go on where the game allows it (GoesOnWithout, Left), else it is over for all.
using System.Text.Json.Nodes;
using Avalonia.Threading;

namespace OasisPlay;

/// a friend of a game: their invite's number (both sides have it) and their username
public sealed record Who(string Id, string Name);

public abstract class FriendWay : IDisposable
{
    protected sealed class Mate
    {
        public Who Who = null!; public FriendTunnel Way = null!; public volatile string Step = "look"; public bool Looked, Met; public volatile bool Out; public string? Waiting;
        /// their place in the game: the host is 1
        public int Seat = 2;
        public string Cert = "", Uuid = "";   // (ScreenPlay)
        public int Told; public bool Odd;     // (BesidePlay)
        /// how many play at their PC, each with a controller
        public int Here = 1;
    }
    readonly string tag; protected readonly bool host; protected volatile bool over, begun; bool hold, looked; volatile string step = "look"; Task? ready;
    protected volatile Mate[] mates = Array.Empty<Mate>();
    /// the friends who are not gone
    protected Mate[] In => Array.FindAll(mates, m => !m.Out);
    /// "look" (getting ready), "meet" (looking for the friend's PC), "open" (the way is open), "on" (ScreenPlay: the friend sees the screen; RoomPlay: start
    /// the game), "game" (RoomPlay: both play), "end"
    public string Step => step;
    /// why it ended: "" (it was closed here), "bye" (the friend left), "nopath", "quiet", "program", "silent" (the host never answered); RoomPlay also "version", "game", "far", "update", "weak", "home" (they are not in one home), "bios" (no system file both have, or none)
    public string Why { get; private set; } = "";
    public event Action? Changed;
    /// one of several is out (their username, why), the others go on
    public event Action<string, string>? Left;
    /// this PC's place (the host 1) and how many PCs play, known when the game begins
    public int Seat { get; private set; } = 1; public int Count { get; private set; } = 2;
    /// how many play at this PC (before Add), and the most the game takes in all: with fewer places than players a PC gets fewer, never none
    public int Here { get; set; } = 1; public int Cap { get; set; } = 4;
    /// how many play at that friend's PC; at all the friends'
    public int HereOf(string id) => mates.FirstOrDefault(m => m.Who.Id == id)?.Here ?? 1;
    public int FarPlayers => In.Sum(m => m.Here);
    /// a friend's side: the host still waits for others
    public bool Waits { get; private set; }

    protected FriendWay(string tag, bool host) { this.tag = tag; this.host = host; }
    protected void Log(string m) => Ui.Log(tag + ": " + m);
    protected void Ui_(Action a) => OnUi(() => { try { a(); } catch (Exception e) { Log(e.ToString()); } });
    /// (a test has its own of the two)
    static Action<Action> OnUi = a => Dispatcher.UIThread.Post(a); static Func<string, string, string, Task<bool>> Post = Friends.Link;
    internal static void ForTest(Action<Action> ui, Func<string, string, string, Task<bool>> post) { OnUi = ui; Post = post; }

    // ---------------- what each kind of game does its own way
    protected abstract FriendTunnel Tunnel();
    /// this PC's side, off the UI thread, once
    protected virtual void Look() { }
    /// what the other side is told of this one, and what of theirs does not go with it ("version", "game", "weak": it can't keep up, "bios": no system file that both have, "" all well)
    protected abstract void About(JsonObject j); protected abstract string Differs(Mate m, JsonNode j);
    /// everybody is there (host); the host says go (a friend, RoomPlay)
    protected abstract void AllIn();
    /// a word of a friend's that is not for this class
    protected virtual void Said(Mate m, string word) { }
    /// a friend's way is open (a friend's side: the host's)
    protected virtual void MateOpen(Mate m) { }
    /// the others go on when one leaves after the game began
    protected virtual bool GoesOnWithout => true;
    /// what a friend's side does is no news any more
    protected virtual bool Deaf => false;
    protected virtual void Closing() { }

    // ---------------- who is in it
    /// host: one who said yes; a friend: the host. After the constructor
    public void Add(Who who)
    {
        if (over || begun) return; var m = new Mate { Who = who, Way = Tunnel(), Seat = host ? mates.Length + 2 : 1 }; bool first = mates.Length == 0; mates = mates.Append(m).ToArray();
        m.Way.Open += () => Ui_(() => Opened(m)); m.Way.Lost += w => Ui_(() => Gone(m, w));
        m.Way.Word += w =>
        {
            if (w is "bye" or "game" or "far" or "home") Ui_(() => Gone(m, w)); else if (w == "wait" && !host) Ui_(() => { if (!Waits && !begun) { Waits = true; Raise(); } }); else if (w == "start" && !host) Ui_(() => { if (Waits) { Waits = false; Raise(); } }); else if (w.StartsWith("go ") && !host) Ui_(() => GoWord(w)); else Said(m, w);
        };
        ready ??= Task.Run(() => { try { Look(); looked = true; } catch (Exception e) { Log(e.ToString()); } });
        if (first && host) _ = Task.Run(async () => { while (!over && !begun) { await Task.Delay(700); if (begun || over) return; var i = In; if (hold || i.Any(x => x.Step != "open")) foreach (var x in i) if (x.Step == "open") x.Way.Tell("wait"); } });
        Task.Run(async () =>
        {
            await ready; if (!looked) { Ui_(() => { No(m, "program"); End("program"); }); return; }
            await m.Way.Look(); if (over || m.Out) return;
            Ui_(() => { m.Looked = true; if (!host) Send(m); else if (m.Waiting is { } w) { m.Waiting = null; Heard(m.Who.Id, w); } });
        });
        MateStep();
    }
    /// host: somebody is still being asked: the game waits for their answer
    public bool Hold { get => hold; set { if (hold == value) return; hold = value; if (!hold && In.Length == 0 && mates.Length > 0) End(Why); else Check(); } }
    /// host: the ones who are here are enough
    public void StartNow()
    {
        if (!host || over || begun || !In.Any(m => m.Step == "open")) return;
        foreach (var m in In.Where(m => m.Step != "open")) { _ = Post(m.Who.Name, m.Who.Id, "bye"); m.Out = true; m.Way.Dispose(); } hold = false; Check();
    }
    /// how far this friend is: "look", "meet", "open", "out"; "": not in it
    public string StepOf(string id) => mates.FirstOrDefault(m => m.Who.Id == id) is { } m ? m.Out ? "out" : m.Step : "";
    protected int Ping => In is { Length: > 0 } i ? i.Max(m => m.Way.Ping) : 0;
    protected double Least => In is { Length: > 0 } i ? i.Max(m => m.Way.Least) : 0;
    /// to every friend; again: said three times, as one can be lost on the way
    protected void Tell(string w, bool again = false) { for (int n = again ? 3 : 1; n > 0; n--) foreach (var m in In) m.Way.Tell(w); }

    // ---------------- finding each other
    void Send(Mate m) { var j = new JsonObject { ["key"] = m.Way.PublicKey, ["at"] = new JsonArray(m.Way.Addresses.Take(10).Select(a => (JsonNode?)a).ToArray()) }; About(j); j["here"] = Here; if (host) _ = Post(m.Who.Name, m.Who.Id, j.ToJsonString()); else _ = Reach(m, j.ToJsonString()); }
    /// the friend's side: the host's program was closed after the invite went out (an invite lives on for 5 minutes): nobody is waiting there, so it ends now. (One that is on and never answers: LibraryScreen.ScreenTick)
    async Task Reach(Mate m, string body)
    {
        for (int n = 0; n < 3; n++) { if (over || m.Out || m.Met || await Post(m.Who.Name, m.Who.Id, body)) return; await Task.Delay(2500); }
        Ui_(() => { if (!over && !m.Met) Gone(m, "silent"); });
    }
    void No(Mate m, string why) { var j = new JsonObject { ["no"] = why }; About(j); _ = Post(m.Who.Name, m.Who.Id, j.ToJsonString()); }
    /// what the other side sent through the friends service: the friend first, then the host answers
    public void Heard(string id, string body)
    {
        var m = mates.FirstOrDefault(x => x.Who.Id == id); if (over || m == null || m.Out || m.Met) return; if (!m.Looked) { m.Waiting = body; return; }
        try
        {
            var j = JsonNode.Parse(body)!; if ((string?)j["no"] is { } no) { Differs(m, j); Gone(m, no is "version" or "game" or "update" or "weak" or "bios" ? no : "program"); return; }
            if (Differs(m, j) is { Length: > 0 } bad) { Log("not the same " + bad + " there"); No(m, bad); Gone(m, bad); return; }
            m.Here = Math.Clamp((int?)j["here"] ?? 1, 1, 3); m.Met = true; m.Step = "meet"; MateStep(); m.Way.Meet((string)j["key"]!, j["at"]!.AsArray().Select(a => (string)a!), id); if (host) Send(m);
        }
        catch (Exception e) { Log("not understood: " + e.Message); Gone(m, "program"); }
    }
    void Opened(Mate m) { if (over || m.Out) return; m.Step = "open"; Log($"open, {m.Way.Ping} ms" + (mates.Length > 1 ? $", {In.Count(x => x.Step == "open")} of {In.Length}" : "")); MateStep(); MateOpen(m); Check(); }
    void Check()
    {
        if (!host || over || begun || hold) return; var i = In; if (i.Length == 0 || i.Any(m => m.Step != "open")) return;
        begun = true; Here = Math.Clamp(Here, 1, Math.Max(1, Cap - i.Length)); int left = Cap - Here;
        for (int k = 0; k < i.Length; k++) { i[k].Seat = k + 2; i[k].Here = Math.Clamp(i[k].Here, 1, Math.Max(1, left - (i.Length - k - 1))); left -= i[k].Here; }
        Count = i.Length + 1; AllIn();
    }
    /// host: everybody is told to begin, each with their place: "go", how many PCs play, which one they are, how far the farthest other is, how many players there
    protected void SayGo()
    {
        var i = In; Task.Run(async () => { for (int n = 0; n < 12 && !over; n++) { foreach (var m in i) m.Way.Tell($"go {Count} {m.Seat} {i.Where(x => x != m).Select(x => x.Way.Ping).DefaultIfEmpty(0).Max()} {m.Here}"); await Task.Delay(300); } });
    }
    /// the screen way needs no places: only that the wait is over (their picture comes when the host's part is up, some seconds)
    protected void SayStart() { var i = In; Task.Run(async () => { for (int n = 0; n < 8 && !over; n++) { foreach (var m in i) m.Way.Tell("start"); await Task.Delay(400); } }); }
    /// a friend's side: the way to the farthest other friend, from the host on, ms
    protected int Beyond { get; private set; }
    void GoWord(string w) { if (over || begun || step != "open") return; var p = w.Split(' '); if (p.Length < 4 || !int.TryParse(p[1], out int n) || !int.TryParse(p[2], out int s) || !int.TryParse(p[3], out int f)) return; begun = true; (Count, Seat, Beyond) = (n, s, f); if (p.Length > 4 && int.TryParse(p[4], out int h)) Here = Math.Clamp(h, 1, Here); AllIn(); }

    // ---------------- one is out, or it is over
    protected void Gone(Mate m, string why)
    {
        if (over || m.Out || Deaf) return; bool rest = In.Length > 1 || hold && !begun;
        if (!rest || begun && !GoesOnWithout) { if (rest) { m.Out = true; Tell("bye", true); } End(why); return; }
        m.Out = true; Why = why; Log($"one is out: {why}, {In.Length} left"); m.Way.Dispose(); try { Left?.Invoke(m.Who.Name, why); } catch (Exception e) { Log(e.Message); } MateStep(); Check();
    }
    /// the friend's side, or the friends service, says it is over with this one
    public void Finish(string id, string why) { if (mates.FirstOrDefault(x => x.Who.Id == id) is { } m) Gone(m, why); }
    protected void End(string why)
    {
        if (over) return; if (why == "program" && !begun) foreach (var m in mates.Where(m => !m.Out && m.Step != "open")) _ = Post(m.Who.Name, m.Who.Id, "bye");   // (it cannot be done here: the other side is told now, not when it gives up on us)
        Why = why; Dispose();
    }
    public void Dispose() { if (over) return; over = true; Log("end" + (Why != "" ? ": " + Why : "")); Closing(); foreach (var m in mates) if (!m.Out) m.Way.Dispose(); step = "end"; Raise(); }

    void Raise() { try { Changed?.Invoke(); } catch (Exception e) { Log(e.ToString()); } }
    protected void To(string s) { if (step == s || step == "end") return; step = s; Log(s); Raise(); }
    void MateStep() { if (begun || over) return; var i = In; var s = i.Length > 0 && i.All(m => m.Step == "open") ? "open" : i.Any(m => m.Met) ? "meet" : "look"; if (s == step) Raise(); else To(s); }

    // ---------------- oasis-play friends-way-test: a host and three friends in this program, over real tunnels on this PC, no window and no service
    sealed class TestWay : FriendWay
    {
        public bool Go, Alone; public string Kind = "", Last = "";
        public TestWay(bool host) : base("test", host) { }
        protected override FriendTunnel Tunnel() => new(host, 0, 50100 + Random.Shared.Next(2000)) { Patience = 3 };
        protected override void About(JsonObject j) => j["kind"] = Kind;
        protected override string Differs(Mate m, JsonNode j) => (string?)j["kind"] != Kind ? "game" : "";
        protected override void AllIn() { Go = true; if (host) SayGo(); To("on"); }
        protected override bool GoesOnWithout => Alone;
        protected override void Said(Mate m, string w) => Last = w;
        public void Shout(string w) => Tell(w, true);
    }
    public static int Test()
    {
        int bad = 0; void Ok(string w, bool ok, string more = "") { Console.WriteLine((ok ? "OK    " : "BAD   ") + w + (more != "" ? "  " + more : "")); if (!ok) bad++; }
        var todo = new System.Collections.Concurrent.BlockingCollection<Action>(); OnUi = a => todo.Add(a); TestWay? host = null; var fr = new Dictionary<string, TestWay>();
        Post = (name, id, body) => { if (name == "nobody") return Task.FromResult(false); todo.Add(() => { if (name == "host") { if (body == "bye") host!.Finish(id, "bye"); else host!.Heard(id, body); } else if (fr.TryGetValue(id, out var f)) { if (body == "bye") f.Finish(id, "bye"); else f.Heard(id, body); } }); return Task.FromResult(true); };
        bool Until(Func<bool> done, double s = 12) { var sw = System.Diagnostics.Stopwatch.StartNew(); while (!done() && sw.Elapsed.TotalSeconds < s) if (todo.TryTake(out var a, 20)) a(); return done(); }
        void Clean() { host?.Dispose(); foreach (var f in fr.Values) f.Dispose(); Until(() => false, 0.4); fr.Clear(); }
        TestWay Friend(string id, int here = 1, string kind = "a") { var f = fr[id] = new TestWay(false) { Kind = kind, Here = here }; f.Add(new(id, "host")); host!.Add(new(id, "name " + id)); return f; }
        List<string> left = new(); void Host(int here = 1, bool alone = true) { left = new(); host = new TestWay(true) { Kind = "a", Here = here, Alone = alone }; host.Left += (n, w) => left.Add(n + " " + w); }

        Host(); Friend("1"); Ok("one friend: both begin", Until(() => host!.Go && fr["1"].Go), $"seat {fr["1"].Seat} of {fr["1"].Count}"); fr["1"].Dispose(); Ok("the friend leaves: over for the host", Until(() => host!.Step == "end") && host!.Why == "bye"); Clean();

        Host(); host!.Hold = true; Friend("1"); Friend("2"); Ok("nobody begins while one is still asked", Until(() => host.StepOf("1") == "open" && host.StepOf("2") == "open") && !Until(() => host.Go, 1.5)); Ok("and the ones ready know it", Until(() => fr["1"].Waits && fr["2"].Waits, 3));
        Friend("3"); host.Hold = false; Ok("the last answer: all begin", Until(() => host.Go && fr.Values.All(f => f.Go)), string.Join(", ", fr.Values.Select(f => $"seat {f.Seat} of {f.Count}")));
        Ok("each has a place of its own", fr.Values.Select(f => f.Seat).Order().SequenceEqual(new[] { 2, 3, 4 }) && fr.Values.All(f => f.Count == 4));
        host.Shout("hello"); Ok("a word reaches all", Until(() => fr.Values.All(f => f.Last == "hello"), 3));
        fr["2"].Dispose(); Ok("one leaves: the others go on", Until(() => left.Count == 1) && left[0] == "name 2 bye" && !Until(() => host.Step == "end" || fr["1"].Step == "end" || fr["3"].Step == "end", 1.5));
        host.Dispose(); Ok("the host leaves: over for all", Until(() => fr["1"].Step == "end" && fr["3"].Step == "end") && fr["1"].Why == "bye"); Clean();

        Host(alone: false); host!.Hold = true; Friend("1"); Friend("2"); host.Hold = false; Until(() => host.Go && fr.Values.All(f => f.Go)); fr["1"].Dispose(); Ok("one leaves a game that needs all: over for all", Until(() => host.Step == "end" && fr["2"].Step == "end")); Clean();

        Host(); host!.Hold = true; Friend("1"); Friend("2", kind: "b"); Ok("another game at one: out, and told", Until(() => left.Count == 1 && fr["2"].Step == "end") && fr["2"].Why == "game" && host.Step != "end", string.Join(", ", left)); host.Hold = false; Ok("the other one plays", Until(() => host.Go && fr["1"].Go) && fr["1"].Count == 2); Clean();

        var lone = fr["9"] = new TestWay(false) { Kind = "a" }; lone.Add(new("9", "nobody")); Ok("the host's program is closed: over, not waiting for ever", Until(() => lone.Step == "end", 15) && lone.Why == "silent"); Clean();

        Host(); host!.Hold = true; Friend("1"); Until(() => host.StepOf("1") == "open"); host.StartNow(); Ok("started without waiting", Until(() => host.Go && fr["1"].Go, 4)); Clean();

        // beside each other: two here and two there, and a friend with two more than there is room for
        Host(2); host!.Hold = true; Friend("1", 2); host.Hold = false; Until(() => host.Go && fr["1"].Go); Ok("two here and two there", host.Here == 2 && fr["1"].Here == 2 && host.FarPlayers == 2); Clean();
        Host(2); host!.Hold = true; Friend("1", 2); Friend("2", 1); host.Hold = false; Until(() => host.Go && fr.Values.All(f => f.Go)); Ok("no more than the game takes", host.Here == 2 && fr["1"].Here == 1 && fr["2"].Here == 1); Clean();
        Host(1); host!.Hold = true; Friend("1", 2); Friend("2", 1); host.Hold = false; Until(() => host.Go && fr.Values.All(f => f.Go)); Ok("two beside each other and one alone", host.Here == 1 && fr["1"].Here == 2 && fr["2"].Here == 1); Clean();
        Console.WriteLine(bad == 0 ? "all right" : bad + " BAD"); return bad;
    }
}
