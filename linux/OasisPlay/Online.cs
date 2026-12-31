// Play with a friend outside the home (Windows and Linux, RetroArch's netplay for the systems it plays in step).
// One player opens the game "for a friend" and gets a code of 20 letters and numbers; the friend opens the same game and enters it.
// No router settings: both PCs go out to one of RetroArch's own relay servers (libretro's "tunnel" servers, free, no account), and
// neither PC sees the other's address.
//   The relay (read from RetroArch 1.22.2 and libretro/netplay-tunnel-server, checked live 2026-12-24): the host connects and sends
//   "RATS" + 12 zero bytes; the relay answers "RATS" + 12 random bytes, the session. A friend connects to the same relay and sends
//   "RATS" + the session; the host is told "RATL" + that friend's id and opens one more connection to the relay for them. A session
//   nobody holds: the relay closes the connection at once. The relay asks a quiet host "RATP" every minute.
//   Privacy: RetroArch's own way to find a relay session is its public lobby (lobby.libretro.com/list), which shows everybody the
//   host's real address, name and game. So the lobby is never used here (netplay_public_announce off), and as RetroArch tells nobody
//   else its session, RetroArch is given this program as its "custom relay" (127.0.0.1): FriendLink passes every connection on to
//   the real relay unchanged, and so knows the session. The code = which relay (2 bits) + the session (96 bits) + a check (2 bits).
//   Passing the stream on also lets us say in our own words what RetroArch only shows in passing: the friend is in, the two games or
//   versions differ, the friend left.
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Text;

namespace OasisPlay;

public static class FriendCode
{
    // (no I, L, O, U: read aloud or typed from a phone they are taken for 1, 1, 0, V)
    public const string Letters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    public const int Length = 20;
    /// RetroArch's relays, in its own order (netplay_mitm_server_list); their addresses as lobby.libretro.com/tunnel?name= gives them
    public static readonly (string name, string host)[] Relays =
    {
        ("nyc", "us-east1.relay.retroarch.com"), ("madrid", "europe-west1.relay.retroarch.com"),
        ("saopaulo", "southamerica-east1.relay.retroarch.com"), ("singapore", "asia-southeast1.relay.retroarch.com"),
    };
    public const int Port = 55435;

    static int Check(int relay, byte[] s) => (s.Sum(b => b) + relay * 7 + 1) & 3;
    public static string Make(int relay, byte[] session)
    {
        var v = new BigInteger(relay);
        foreach (var b in session) v = (v << 8) | b;
        v = (v << 2) | Check(relay, session);
        var c = new char[Length];
        for (int i = Length - 1; i >= 0; i--) { c[i] = Letters[(int)(v & 31)]; v >>= 5; }
        return new string(c);
    }
    /// what was typed or pasted, as the code's own letters (spaces and dashes out, small letters big, I L O U as they were meant)
    public static string Clean(string typed)
    {
        var sb = new StringBuilder();
        foreach (var ch0 in typed.ToUpperInvariant())
        {
            var ch = ch0 switch { 'I' or 'L' => '1', 'O' => '0', 'U' => 'V', _ => ch0 };
            if (Letters.Contains(ch)) sb.Append(ch);
        }
        return sb.ToString();
    }
    public static bool TryParse(string typed, out int relay, out byte[] session)
    {
        relay = 0; session = new byte[12];
        var s = Clean(typed); if (s.Length != Length) return false;
        var v = BigInteger.Zero; foreach (var ch in s) v = (v << 5) | Letters.IndexOf(ch);
        int check = (int)(v & 3); v >>= 2;
        for (int i = 11; i >= 0; i--) { session[i] = (byte)(v & 255); v >>= 8; }
        relay = (int)v;
        return relay is >= 0 and < 4 && check == Check(relay, session) && session.Any(b => b != 0);
    }
    /// as it is shown and sent: four groups of five
    public static string Show(string code) => string.Join("-", Enumerable.Range(0, (code.Length + 4) / 5).Select(i => code.Substring(i * 5, Math.Min(5, code.Length - i * 5))));
}

/// one side of a game with a friend: RetroArch connects to Port on this PC, everything goes on to the relay
public sealed class FriendLink : IDisposable
{
    public static FriendLink? Current;
    public int Port { get; private set; }
    public string Code { get; private set; } = "";
    public bool Host { get; private set; }
    /// what the player should be told while they play (English, Arabic, how long)
    public Action<string, string, int> Say = (_, _, _) => { };
    /// (friend-test: what the link does, printed)
    public static Action<string>? Trace;
    static void Log(string m) { Ui.Log("friend: " + m); Trace?.Invoke(m); }

    readonly TcpListener listener = new(IPAddress.Loopback, 0);
    readonly object gate = new();
    IPEndPoint relay = new(IPAddress.Loopback, 0);
    byte[] session = new byte[12];
    TcpClient? control; NetworkStream? toGame;   // host: the session's own connection to the relay, and RetroArch's end of it once it starts
    readonly List<byte[]> early = new();          // host: friends who asked before RetroArch was up
    volatile bool closed; int friends; bool differSaid; volatile bool slipSaid;
    /// friends who are in the game now
    public int Friends => friends;

    static readonly byte[] Rats = "RATS"u8.ToArray(), Ratl = "RATL"u8.ToArray(), Ratp = "RATP"u8.ToArray(), Rata = "RATA"u8.ToArray();

    static TcpClient Connect(IPEndPoint to, int ms)
    {
        var c = new TcpClient(to.AddressFamily) { NoDelay = true };
        if (!c.ConnectAsync(to.Address, to.Port).Wait(ms)) { c.Dispose(); throw new TimeoutException("the play server did not answer"); }
        return c;
    }
    static IPEndPoint Resolve(int relayNo)
    {
        if (Environment.GetEnvironmentVariable("OASIS_FRIEND_RELAY") is { Length: > 0 } test)   // (a test: a relay of our own, "address:port")
        { var p = test.Split(':'); return new IPEndPoint(Dns.GetHostAddresses(p[0]).First(a => a.AddressFamily == AddressFamily.InterNetwork), int.Parse(p[1])); }
        var a4 = Dns.GetHostAddresses(FriendCode.Relays[relayNo].host).First(a => a.AddressFamily == AddressFamily.InterNetwork);
        return new IPEndPoint(a4, FriendCode.Port);
    }
    static bool ReadAll(NetworkStream s, byte[] buf, int n)
    {
        int got = 0; while (got < n) { int r = s.Read(buf, got, n - got); if (r <= 0) return false; got += r; }
        return true;
    }

    /// the host's side: a session on the nearest relay (the first of the four to answer), its code. Throws when no relay answers.
    public static FriendLink Open()
    {
        var l = new FriendLink { Host = true };
        // the nearest: all four are asked at once (their names looked up first, so only the way there is timed), and of those that
        // answer within 1.5 s the quickest is used (the first to answer is not always it: Madrid lost to New York from Riyadh once)
        var tries = Enumerable.Range(0, 4).Select(i => Task.Run(() =>
        {
            var ep = Resolve(i); var sw = System.Diagnostics.Stopwatch.StartNew(); var c = Connect(ep, 6000);
            return (i, ep, c, ms: sw.ElapsedMilliseconds);
        })).ToList();
        try { Task.WaitAny(tries.ToArray(), 6500); Task.WaitAll(tries.ToArray(), 1500); } catch { }
        var ok = tries.Where(t => t.Status == TaskStatus.RanToCompletion).Select(t => t.Result).OrderBy(r => r.ms).ToList();
        foreach (var t in tries) t.ContinueWith(x => { if (x.Status == TaskStatus.RanToCompletion && (ok.Count == 0 || x.Result.c != ok[0].c)) x.Result.c.Dispose(); });
        if (ok.Count == 0) throw new IOException("no play server answered");
        var (no, to, con, _) = ok[0];
        Log("play servers: " + string.Join(", ", ok.Select(r => $"{FriendCode.Relays[r.i].name} {r.ms} ms")));
        l.relay = to; l.control = con; var s = con.GetStream(); s.ReadTimeout = 8000;
        s.Write(Rats.Concat(new byte[12]).ToArray());
        var got = new byte[16];
        if (!ReadAll(s, got, 16) || !got.AsSpan(0, 4).SequenceEqual(Rats)) { con.Dispose(); throw new IOException("the play server gave no session"); }
        s.ReadTimeout = Timeout.Infinite;
        l.session = got[4..]; l.Code = FriendCode.Make(no, l.session);
        Log($"session open on {FriendCode.Relays[no].name}");
        l.Start();
        new Thread(l.FromRelay) { IsBackground = true, Name = "friend-relay" }.Start();
        return l;
    }
    /// the friend's side. null (and why: "code", "nogame", "net") when there is no game to join
    public static FriendLink? Join(string code, out string why)
    {
        why = "code";
        if (!FriendCode.TryParse(code, out int no, out var ses)) return null;
        var l = new FriendLink { Code = FriendCode.Clean(code), session = ses };
        try
        {
            l.relay = Resolve(no);
            // is the game there? A session nobody holds is closed by the relay at once; a held one stays open (the host sees a friend
            // who came and went)
            using var c = Connect(l.relay, 8000); var s = c.GetStream();
            s.Write(Rats.Concat(ses).ToArray()); s.ReadTimeout = 2500;
            try { s.Read(new byte[16], 0, 16); why = "nogame"; return null; }   // (closed, or words we do not expect)
            catch (IOException e) when (e.InnerException is SocketException { SocketErrorCode: SocketError.TimedOut }) { }   // (quiet: it is there)
            catch (IOException) { why = "nogame"; return null; }
        }
        catch (Exception e) { Log("join: " + e.Message); why = "net"; return null; }
        Log($"joining on {FriendCode.Relays[no].name}");
        l.Start();
        return l;
    }
    /// what RetroArch is given with -C on the friend's side (address|port|session)
    public string ConnectTo => $"127.0.0.1|{Port}|{Convert.ToBase64String(session)}";

    void Start()
    {
        listener.Start(); Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        new Thread(Accept) { IsBackground = true, Name = "friend-accept" }.Start();
        Current = this;
    }
    void Accept()
    {
        while (!closed)
        {
            TcpClient game;
            try { game = listener.AcceptTcpClient(); } catch { return; }
            game.NoDelay = true;
            new Thread(() => { try { Serve(game); } catch (Exception e) { Log("link: " + e.Message); } finally { game.Dispose(); } }) { IsBackground = true, Name = "friend-link" }.Start();
        }
    }

    // host, before and while RetroArch runs: the relay's words on the session's connection
    void FromRelay()
    {
        var s = control!.GetStream(); var head = new byte[4]; var rest = new byte[4096]; bool raw = false;
        try
        {
            while (!closed)
            {
                if (raw) { int n = s.Read(rest, 0, rest.Length); if (n <= 0) break; lock (gate) toGame?.Write(rest, 0, n); continue; }
                if (!s.DataAvailable) { Thread.Sleep(15); if (control.Client.Poll(0, SelectMode.SelectRead) && control.Client.Available == 0) break; continue; }
                if (!ReadAll(s, head, 4)) break;
                if (head.AsSpan().SequenceEqual(Ratp))
                {
                    // (RetroArch not up yet: we answer for it)
                    lock (gate) { if (toGame != null) toGame.Write(Ratp); else lock (s) s.Write(Ratp); }
                }
                else if (head.AsSpan().SequenceEqual(Ratl))
                {
                    var id = new byte[12]; if (!ReadAll(s, id, 12)) break;
                    new Thread(() => Knock(id)) { IsBackground = true, Name = "friend-knock" }.Start();
                }
                else if (head.AsSpan().SequenceEqual(Rata))
                {
                    // the relay tells the host the friend's address (RetroArch asks for it, to show and to ban by): the host is given
                    // an empty one instead, so neither side learns the other's
                    var m = new byte[28]; if (!ReadAll(s, m, 28)) break;
                    Array.Clear(m, 12, 16);
                    lock (gate) toGame?.Write(Rata.Concat(m).ToArray());
                }
                else { Log("the relay said something unknown: passed on as it is"); raw = true; lock (gate) toGame?.Write(head); }
            }
        }
        catch (Exception e) { if (!closed) Log("session: " + e.Message); }
        if (closed) return;
        Log("session lost");
        Say("The connection to the play server dropped: a friend can't join this game now", "انقطع الاتصال بسيرفر اللعب: ما يقدر صاحبك يدخل هاللعبة الحين", 9000);
        lock (gate) { try { toGame?.Close(); } catch { } }
    }

    /// a friend at the door: RetroArch is told of them only when their RetroArch has spoken. One who only looks whether the game is there
    /// (Join does, before the emulator starts) never speaks, and the relay does not say when they are gone: each kept a place in the game
    /// for good, and with two friends the second was told "host full"
    readonly Dictionary<string, (TcpClient c, byte[] said)> door = new();
    void Knock(byte[] id)
    {
        TcpClient? c = null;
        try
        {
            c = Connect(relay, 8000); var s = c.GetStream(); s.Write(Ratl.Concat(id).ToArray()); s.ReadTimeout = 12000; var b = new byte[4096]; int n = 0;
            try { n = s.Read(b, 0, b.Length); } catch (IOException) { }
            if (n <= 0 || closed) { c.Dispose(); if (!closed) Log("someone looked at the game and left"); return; }
            s.ReadTimeout = Timeout.Infinite;
            lock (gate) { door[Convert.ToHexString(id)] = (c, b[..n]); if (toGame != null) toGame.Write(Ratl.Concat(id).ToArray()); else early.Add(id); }
        }
        catch (Exception e) { c?.Dispose(); if (!closed) Log("knock: " + e.Message); }
    }

    void Serve(TcpClient game)
    {
        var g = game.GetStream(); var first = new byte[16]; Log("the game connected");
        if (Host)
        {
            g.ReadTimeout = 10000; if (!ReadAll(g, first, 16)) return; g.ReadTimeout = Timeout.Infinite;
            if (first.AsSpan(0, 4).SequenceEqual(Rats))
            {
                // RetroArch asks its "relay" for a session: it gets the one we hold, then that connection is its own
                var s = control!.GetStream();
                lock (gate)
                {
                    g.Write(Rats.Concat(session).ToArray());
                    foreach (var id in early) g.Write(Ratl.Concat(id).ToArray());
                    early.Clear(); toGame = g;
                }
                Log("the game holds the session");
                var buf = new byte[4096];
                try { while (!closed) { int n = g.Read(buf, 0, buf.Length); if (n <= 0) break; lock (s) s.Write(buf, 0, n); } } catch { }
                lock (gate) if (toGame == g) toGame = null;   // (RetroArch closed or started again: we answer the relay until it is back)
                return;
            }
        }
        // one friend's connection: RetroArch <-> relay, read on the way
        (TcpClient c, byte[] said) at = default; if (Host) lock (gate) door.Remove(Convert.ToHexString(first, 4, 12), out at);
        using var r = at.c ?? Connect(relay, 8000); var rs = r.GetStream(); long sent = 0, came = 0;
        if (Host && at.c == null) rs.Write(first);
        var mine = new Sniff(); var theirs = new Sniff(); var slips = new Slips(); bool joined = false; var done = new ManualResetEventSlim();
        if (Host) mine.Feed(first, 16);
        void Look()
        {
            lock (mine)
            {
                var host = Host ? mine : theirs; var guest = Host ? theirs : mine;
                if (!differSaid && mine.Core != null && theirs.Core != null)
                {
                    if (!string.Equals(mine.Core, theirs.Core, StringComparison.OrdinalIgnoreCase))
                    { differSaid = true; Log($"cores differ: {mine.Core} / {theirs.Core}"); Say("You and your friend are not on the same version of Oasis Play. Update both, then try again", "أنت وصاحبك مو على نفس نسخة Oasis Play. حدّثوا الاثنين وجرّبوا مرة ثانية", 12000); }
                    else if (mine.Crc != 0 && theirs.Crc != 0 && mine.Crc != theirs.Crc)
                    { differSaid = true; Log("game files differ"); Say("Your game file is not the same as your friend's: the game may not work together", "ملف لعبتك مو نفس ملف لعبة صاحبك: ممكن ما تمشي اللعبة بينكم صح", 12000); }
                    else if (!string.Equals(mine.Version, theirs.Version, StringComparison.OrdinalIgnoreCase))
                    { differSaid = true; Log($"core versions differ: {mine.Version} / {theirs.Version}"); Say("You and your friend are not on the same version of Oasis Play: if the game goes wrong, update both", "أنت وصاحبك مو على نفس نسخة Oasis Play: لو اللعبة ما مشت صح حدّثوا الاثنين", 12000); }
                }
                if (!joined && host.Synced)
                {
                    joined = true; Interlocked.Increment(ref friends);
                    var who = (Host ? guest.Nick : host.Nick) ?? ""; Log("joined");
                    if (Host) Say($"{who} joined your game", $"{who} دخل لعبتك", 6000); else Say($"You are in {who}'s game", $"أنت في لعبة {who}", 6000);
                }
            }
        }
        void Pump(NetworkStream from, NetworkStream to, Sniff sn)
        {
            var buf = new byte[16384];
            try { while (true) { int n = from.Read(buf, 0, buf.Length); if (n <= 0) break; to.Write(buf, 0, n); if (sn == mine) sent += n; else came += n;
                    if (!slipSaid && slips.Feed(sn == mine ? 0 : 1, buf, n))
                    {
                        slipSaid = true; Log("the game does not stay in step");
                        Say("This game doesn't stay the same on both PCs, so it may stutter. It plays better on one PC's screen: close it, then choose \"On my screen\"", "هاللعبة ما تثبت على الجهازين فممكن تقطّع. الأحسن تلعبونها على شاشة واحد منكم: اقفلها واختر «على شاشتي»", 14000);
                    }
                    if (!sn.Done) { sn.Feed(buf, n); Look(); } } } catch { }
            done.Set();
        }
        if (at.said is { Length: > 0 } w0) { g.Write(w0); came += w0.Length; theirs.Feed(w0, w0.Length); Look(); }   // (what they said at the door)
        // (the other side gone: RetroArch is told at once, or a friend who left would keep their place in the game)
        var back = new Thread(() => { Pump(rs, g, theirs); try { game.Client.Shutdown(SocketShutdown.Both); } catch { } }) { IsBackground = true, Name = "friend-in" }; back.Start();
        Pump(g, rs, mine);
        try { r.Close(); game.Close(); } catch { }
        back.Join(2000);
        Log($"a link closed: {sent} bytes out, {came} in");
        Thread.Sleep(1500); if (closed) return;   // (this player closed the game themselves: the launcher closes the link, nothing to say)
        if (joined)
        {
            Interlocked.Decrement(ref friends); Log("left");
            if (Host) Say("Your friend left the game", "صاحبك طلع من اللعبة", 7000); else Say("The game with your friend ended: you play alone now", "انتهت اللعبة مع صاحبك: أنت تلعب لحالك الحين", 9000);
        }
        else if (!Host && !differSaid) { Log("never joined"); Say("Couldn't join your friend's game: ask them for a new code", "ما قدرت أدخل لعبة صاحبك: اطلب منه رمز جديد", 9000); }
    }

    public void Dispose()
    {
        if (closed) return; closed = true; if (Current == this) Current = null;
        try { listener.Stop(); } catch { }
        try { control?.Dispose(); } catch { }
        Log("closed");
    }

    /// how often one side asks the other for its whole state because the two games went apart. RetroArch compares them every second and puts them
    /// right by itself; now and then is nothing, again and again means this game cannot be kept in step (some 3D arcade games). Every game of
    /// every core alike: no list of names
    internal sealed class Slips
    {
        const uint Ask = 0x41; const int Many = 6, Within = 60_000;
        readonly long[] skip = { 0, 0 }; readonly byte[][] head = { new byte[8], new byte[8] }; readonly int[] have = { 0, 0 }; readonly bool[] begun = { false, false }; readonly uint[] mark = { 0, 0 };
        readonly Queue<long> asked = new();
        /// true: it happens too often
        public bool Feed(int side, byte[] b, int n) { lock (asked) return Feed(side, b, n, Environment.TickCount64); }
        internal bool Feed(int side, byte[] b, int n, long now)
        {
            bool much = false;
            for (int i = 0; i < n;)
            {
                if (skip[side] > 0) { int k = (int)Math.Min(skip[side], n - i); skip[side] -= k; i += k; continue; }
                if (!begun[side]) { mark[side] = mark[side] << 8 | b[i++]; if (mark[side] == 0x52414E50) { begun[side] = true; skip[side] = 20; } continue; }   // ("RANP", then the rest of its header)
                head[side][have[side]++] = b[i++]; if (have[side] < 8) continue;
                have[side] = 0; var h = head[side]; uint cmd = (uint)(h[0] << 24 | h[1] << 16 | h[2] << 8 | h[3]); skip[side] = (uint)(h[4] << 24 | h[5] << 16 | h[6] << 8 | h[7]);
                if (cmd != Ask) continue;
                asked.Enqueue(now); while (asked.Count > 0 && now - asked.Peek() > Within) asked.Dequeue();
                if (asked.Count >= Many) much = true;
            }
            return much;
        }
    }

    /// RetroArch's netplay stream, one direction, as far as its start: the name, the core and game each side says it has, and the
    /// host's "in step now" (after its header "RANP", commands of [number][size][bytes])
    sealed class Sniff
    {
        public string? Nick, Core, Version; public uint Crc; public bool Synced, Done;
        readonly MemoryStream buf = new(); int at = -1;
        static uint U32(byte[] b, int i) => (uint)(b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3]);
        static string Str(byte[] b, int i, int n) { int e = Array.IndexOf(b, (byte)0, i, n); return Encoding.UTF8.GetString(b, i, (e < 0 ? i + n : e) - i); }
        public void Feed(byte[] data, int n)
        {
            if (Done) return;
            buf.Write(data, 0, n); var b = buf.GetBuffer(); int len = (int)buf.Length;
            if (at < 0)
            {
                for (int i = 0; i + 4 <= len; i++) if (b[i] == 'R' && b[i + 1] == 'A' && b[i + 2] == 'N' && b[i + 3] == 'P') { at = i + 24; break; }
                if (at < 0) { if (len > 4096) Done = true; return; }
            }
            while (at + 8 <= len)
            {
                uint cmd = U32(b, at), size = U32(b, at + 4);
                if (size > 1 << 20) { Done = true; return; }   // (not the start any more)
                if (cmd == 0x23) { Synced = true; Done = true; return; }
                if (at + 8 + size > len) break;
                if (cmd == 0x20 && size >= 32) Nick = Str(b, at + 8, 32);
                if (cmd == 0x22 && size >= 68) { Crc = U32(b, at + 8); Core = Str(b, at + 12, 32); Version = Str(b, at + 44, 32); }
                at += 8 + (int)size;
            }
            if (len > 1 << 18) Done = true;
        }
    }
}

/// Dreamcast games' own online, from their own menus: Flycast's free network (DCNet), in the emulator itself and on by its default. Only a
/// game that dials uses it. Not for a child whose online is closed (Settings > Online), the same on Windows and Linux
public static class DcNet
{
    public const string Key = "reicast_dcnet";
    public static void Set(string core, string rom)
    {
        if (core != "flycast") return;
        try
        {
            var dir = Path.Combine(Setup.EmuDirs.Ra, "config", "Flycast"); bool on = Players.Kind(Players.Active() ?? Players.Current()) != "child" || Players.FriendsKids; var line = $"{Key} = \"{(on ? "enabled" : "disabled")}\"";
            foreach (var f in new[] { Path.Combine(dir, "Flycast.opt"), Path.Combine(dir, Path.GetFileNameWithoutExtension(rom) + ".opt") })
            {
                bool own = !f.EndsWith("Flycast.opt"); if (!File.Exists(f) && (own || on)) continue;
                var t = File.Exists(f) ? File.ReadAllText(f) : ""; var m = System.Text.RegularExpressions.Regex.Match(t, $@"(?m)^{Key}\s*=[^\r\n]*"); if (m.Success ? m.Value == line : on) continue;
                Directory.CreateDirectory(dir); File.WriteAllText(f, m.Success ? t[..m.Index] + line + t[(m.Index + m.Length)..] : t.TrimEnd() + (t.Trim() == "" ? "" : "\n") + line + "\n"); Ui.Log($"dreamcast online: {(on ? "on" : "off")}");
            }
        }
        catch (Exception e) { Ui.Log("dreamcast online: " + e.Message); }
    }
}

/// a game picked from the friends list (Library/LibraryFriends.cs), on its way to the launcher: no question before it then.
/// Kind: "host" (open it for a friend) or "join". Friend: who is invited (their name, for the words); "": the code by hand, shown or typed
public sealed class FriendWant { public string Kind = "", Friend = "", Code = "", Me = "";   // (Me: the username the friend knows, shown in the game instead of this PC's player name)
    public Action<string>? Ready;
    /// how many play at this PC; which places in the game are theirs, when the host said it ("2 3"); three or more play in all: the console's adapter for them
    public int Here = 1; public string Take = ""; public bool Many;
    /// Genesis: the adapter for more controllers, the same on every PC (GenesisPads.cs)
    public string Tap = "";
    /// a game both PCs run in step by the emulator's own way (RoomPlay.cs): what it is started with
    public FriendRoom? Room; }

/// between the games window and the launcher on Linux (another program there): a folder only this user can read, gone after the game.
/// want: what was picked; code: the host's, for the window to send; say: words of the window to show over the game, a line each
public static class FriendTalk
{
    public const string Env = "OASIS_FRIEND_TALK";
    static string? Dir => Environment.GetEnvironmentVariable(Env) is { Length: > 0 } d && Directory.Exists(d) ? d : null;
    public static string Make(FriendWant? w)
    {
        var top = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } x && Directory.Exists(x) ? x : Paths.UserState;
        var d = Path.Combine(top, "oasis-friend-" + Environment.ProcessId);
        try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch { }
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(d); else Directory.CreateDirectory(d, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        if (w != null) File.WriteAllLines(Path.Combine(d, "want"), new[] { w.Kind, w.Friend, w.Code, w.Me, w.Room?.Line ?? "", $"{w.Here}", w.Take, w.Many ? "1" : "", w.Tap });
        return d;
    }
    public static void End(string? d) { try { if (d != null && Directory.Exists(d)) Directory.Delete(d, true); } catch (Exception e) { Ui.Log("friend talk: " + e.Message); } }
    /// the launcher: what was picked (once: a game started again is not the friend's any more)
    public static FriendWant? Want()
    {
        try
        {
            if (Dir is not { } d || !File.Exists(Path.Combine(d, "want"))) return null;
            var l = File.ReadAllLines(Path.Combine(d, "want")); File.Delete(Path.Combine(d, "want")); if (l.Length < 3 || l[0] is not ("host" or "join")) return null;
            return new FriendWant { Kind = l[0], Friend = l[1], Code = l[2], Me = l.Length > 3 ? l[3] : "", Room = l.Length > 4 ? FriendRoom.From(l[4]) : null, Here = l.Length > 5 && int.TryParse(l[5], out var h) ? Math.Clamp(h, 1, 4) : 1, Take = l.Length > 6 ? l[6] : "", Many = l.Length > 7 && l[7] == "1", Tap = l.Length > 8 && l[8] is ("team" or "four") ? l[8] : "", Ready = c => { var t = Path.Combine(d, "code.new"); File.WriteAllText(t, c); File.Move(t, Path.Combine(d, "code"), true); } };
        }
        catch (Exception e) { Ui.Log("friend talk: " + e.Message); return null; }
    }
    public static string? Code(string d) { try { var f = Path.Combine(d, "code"); if (!File.Exists(f)) return null; var c = File.ReadAllText(f); File.Delete(f); return c; } catch { return null; } }
    public static void Say(string d, string en, string ar, int ms) { try { File.AppendAllText(Path.Combine(d, "say"), $"{ms}\t{en}\t{ar}\n"); } catch { } }
    /// the window: the game is to be closed (the friend is gone and the emulator did not go by itself)
    public static void Close(string d) { try { File.WriteAllText(Path.Combine(d, "close"), ""); } catch { } }
    /// the launcher: the window's words, over the game; close: the game is to be closed (false: not running yet, asked again)
    public static void Listen(Func<bool>? close = null)
    {
        if (Dir is not { } d) return; int done = 0; var f = Path.Combine(d, "say");
        var t = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        t.Tick += (_, _) =>
        {
            try { if (close != null && File.Exists(Path.Combine(d, "close")) && close()) File.Delete(Path.Combine(d, "close")); } catch { }
            try { if (!File.Exists(f)) return; var l = File.ReadAllLines(f); for (; done < l.Length; done++) { var p = l[done].Split('\t'); if (p.Length == 3 && int.TryParse(p[0], out var ms)) Pickers.Notice(p[1], p[2], Math.Clamp(ms, 1000, 30000)); } }
            catch { }
        };
        t.Start();
    }
}

/// the questions before a game with a friend, the same on Windows and Linux (the launchers call them on the UI thread)
public static class FriendPlay
{
    /// RetroArch's cores whose games two PCs can play in step (it refuses the others: Nintendo 64, MSX, PlayStation, GameCube...)
    public static readonly string[] Cores = { "mesen", "snes9x", "genesis_plus_gx", "picodrive", "gearsystem", "fbneo", "stella", "mednafen_pce_fast" };
    public static bool Can(string emu, string core) => emu == "retroarch" && Cores.Contains(core);
    /// the core a game is played with on two PCs. RetroArch refuses Genesis Plus GX between Windows and Linux ("This core does not support
    /// netplay between different platforms", seen 2026-12-26), and both sides must have the same core: PicoDrive for Genesis and Sega CD,
    /// Gearsystem for Master System and Game Gear, on both systems (the other four cores joined in the same test, their versions different).
    /// cores: RetroArch's folder of them; the one asked for when the other is not there. What the game saves then goes to that core's own
    /// folder: the player's own save (Genesis Plus GX's) is not touched
    public static string CoreFor(string core, string rom, string cores)
    {
        var want = Path.GetExtension(rom).ToLowerInvariant() is ".sms" or ".gg" && core is "genesis_plus_gx" or "picodrive" ? "gearsystem" : core == "genesis_plus_gx" ? "picodrive" : core;
        if (want == core) return core;
        if (!File.Exists(Path.Combine(cores, want + (OperatingSystem.IsWindows() ? "_libretro.dll" : "_libretro.so")))) { Ui.Log($"online: no {want} here, {core} stays"); return core; }
        Ui.Log($"online: {want} instead of {core}"); return want;
    }
    /// more than two in one game, or more than one at this PC. RetroArch gives everybody who joins the next free controller; one with two players
    /// asks for theirs. The consoles had an adapter for three and four, plugged in here only when so many play: SNES's Multitap; Genesis's
    /// is the one the game hears (GenesisPads.cs), in from the start, as a friend may turn out to be two. NES: Mesen knows by itself which game has its adapter
    static List<string> Several(FriendWant w, string core, string rom)
    {
        var l = new List<string>(); var mine = w.Take.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList(); if (mine.Count == 0 && w.Kind == "host" && w.Here > 1) mine = Enumerable.Range(1, w.Here).ToList();
        if (mine.Count > 0) for (int i = 1; i <= 4; i++) l.Add($"netplay_request_device_p{i} = \"{(mine.Contains(i) ? "true" : "false")}\"");
        if (w.Many && core == "snes9x") l.Add("input_libretro_device_p2 = \"257\"");
        if (w.Tap != "" && core == "picodrive") l.AddRange(RaRoom.Options("PicoDrive", rom, new() { ["picodrive_input1"] = GenesisPads.Word(w.Tap) }, Path.Combine(RoomPlay.Folder, "genesis.opt")));
        if (l.Count > 0) Ui.Log("online: players: " + string.Join(", ", l)); return l;
    }
    public static void Go(FriendWant w, string nick, string root, Action<Start?> done, string core, string rom)
    {
        if (w.Me != "") nick = w.Me; var end = done; done = s => { if (s != null) try { s.Lines.AddRange(Several(w, core, rom)); } catch (Exception e) { Ui.Log("online: players: " + e); } end(s); };
        if (w.Kind == "host") Host(nick, done, w); else Join(nick, root, done, null, w);
    }
    /// what RetroArch is started with: its arguments and its settings on top of ours. done(null): back, nothing starts
    public record Start(List<string> Args, List<string> Lines);
    /// a game opened for another PC in the same home (-H): RetroArch's own default lists it in its public lobby, with this PC's
    /// address, the player's name and the game, for everybody. Never from here
    public static readonly string[] NotPublic = { "netplay_public_announce = \"false\"" };
    static string Q(string v) => "\"" + v.Replace("\\", "/") + "\"";
    static void Tell(FriendLink l) => l.Say = (en, ar, ms) => Avalonia.Threading.Dispatcher.UIThread.Post(() => { try { Pickers.Notice(en, ar, ms); } catch (Exception e) { Ui.Log("friend notice: " + e.Message); } });

    /// "Open the game for a friend": a session on the play server, its code shown to send, then the game
    /// w: a friend was picked: the code goes to them by itself (Ready), nothing to show here
    public static void Host(string nick, Action<Start?> done, FriendWant? w = null)
    {
        FriendLink.Current?.Dispose();
        Task.Run(() => { try { return FriendLink.Open(); } catch (Exception e) { Ui.Log("friend: " + e.Message); return null; } }).ContinueWith(t => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            var l = t.Result;
            if (l == null)
            {
                Pickers.Ask("Play with a friend", "العب مع صاحبك", "Couldn't reach the play server. Check the internet on this PC, then try again.", "ما قدرت أوصل لسيرفر اللعب. تأكد من الإنترنت على هالجهاز وجرّب مرة ثانية.",
                    new[] { ("Try again", "جرّب مرة ثانية", "", ""), ("Back", "رجوع", "", "") }, i => { if (i == 0) Host(nick, done, w); else done(null); });
                return;
            }
            Tell(l);
            // (a test of the two sides on one PC: the code in a file, as the friend would get it in a message. The log never has it)
            if (Environment.GetEnvironmentVariable("OASIS_FRIEND_CODE_FILE") is { Length: > 0 } cf) try { File.WriteAllText(cf, l.Code); } catch { }
            bool sent = w is { Friend: not "" }; if (sent) try { w!.Ready?.Invoke(l.Code); } catch (Exception e) { Ui.Log("friend: " + e.Message); }
            void Started(bool go)
            {
                if (!go) { l.Dispose(); done(null); return; }
                // the code once more over the game, while nobody has joined
                Avalonia.Threading.DispatcherTimer.RunOnce(() => { if (!sent && FriendLink.Current == l && l.Friends == 0) l.Say($"Waiting for your friend. The code: {FriendCode.Show(l.Code)}", $"ننتظر صاحبك. الرمز: {FriendCode.Show(l.Code)}", 20000); }, TimeSpan.FromSeconds(12));
                done(new Start(new() { "-H", "--nick", nick }, new()
                {
                    NotPublic[0], "netplay_use_mitm_server = \"true\"", "netplay_mitm_server = \"custom\"", $"netplay_custom_mitm_server = \"127.0.0.1|{l.Port}\"",
                    "netplay_nat_traversal = \"false\"", "netplay_password = \"\"", "netplay_spectate_password = \"\"", "netplay_start_as_spectator = \"false\"",
                    "netplay_allow_pausing = \"true\"", "netplay_max_connections = \"3\"",
                }));
            }
            if (sent) Started(true); else Pickers.FriendCodeShow(l.Code, Started);
        }));
    }
    /// "Enter a friend's code": the code, is the game there, then the same game here joined to it.
    /// The friend's progress is the host's: what this PC saves during it goes to a folder of its own (Tools/friend-game, emptied each
    /// time), so this player's own save of the game is never written over
    public static void Join(string nick, string root, Action<Start?> done, string? wrong = null, FriendWant? w = null)
    {
        FriendLink.Current?.Dispose();
        if (w is { Code: not "" }) With(w.Code); else Pickers.FriendCodeEnter(wrong, With);
        void With(string? code)
        {
            if (code == null) { done(null); return; }
            string why = "";
            Task.Run(() => FriendLink.Join(code, out why)).ContinueWith(t => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                var l = t.Status == TaskStatus.RanToCompletion ? t.Result : null;
                if (l == null)
                {
                    Ui.Log("friend: no game to join (" + why + ")");
                    if (w is { Code: not "" })
                    {
                        // (an invite: there is no code to put right, only to try again)
                        Pickers.Ask("Play with a friend", "العب مع صاحبك", why == "net" ? "Couldn't reach the play server. Check the internet on this PC, then try again." : $"{w.Friend}'s game is not open any more. Ask them to invite you again.",
                            why == "net" ? "ما قدرت أوصل لسيرفر اللعب. تأكد من الإنترنت على هالجهاز وجرّب مرة ثانية." : $"لعبة {w.Friend} ما عادت مفتوحة. اطلب منه يدعوك مرة ثانية.",
                            new[] { ("Try again", "جرّب مرة ثانية", "", ""), ("Back", "رجوع", "", "") }, i => { if (i == 0) Join(nick, root, done, null, w); else done(null); });
                        return;
                    }
                    Join(nick, root, done, why == "net" ? "net" : "nogame"); return;
                }
                Tell(l);
                var dir = Path.Combine(root, "Tools", "friend-game");
                try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
                Directory.CreateDirectory(Path.Combine(dir, "saves")); Directory.CreateDirectory(Path.Combine(dir, "states"));
                done(new Start(new() { "-C", l.ConnectTo, "--nick", nick }, new()
                {
                    NotPublic[0], "savefile_directory = " + Q(Path.Combine(dir, "saves")), "savestate_directory = " + Q(Path.Combine(dir, "states")),
                    "savestate_auto_save = \"false\"", "savestate_auto_load = \"false\"", "netplay_allow_pausing = \"true\"",
                }));
            }));
        }
    }
    /// settings lines on top of others: a key given here replaces the same key before it
    public static string Over(string text, List<string> lines)
    {
        if (lines.Count == 0) return text;
        var keys = lines.Select(l => l.Split('=')[0].Trim()).ToHashSet();
        return string.Join("\n", text.Split('\n').Where(l => !keys.Contains(l.Split('=')[0].Trim())).Concat(lines)) + "\n";
    }
}

/// oasis-play friend-test: both sides of a game with a friend over the real relay, two made-up RetroArchs in this program (no window,
/// no game): the code, the session handed to "RetroArch", a friend linked, what each side is told. friend-test differ: other game files
public static class FriendTest
{
    static byte[] Be(uint v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };
    static byte[] Frame(uint cmd, byte[] body) => Be(cmd).Concat(Be((uint)body.Length)).Concat(body).ToArray();
    static byte[] Txt(string s) { var b = new byte[32]; Encoding.UTF8.GetBytes(s).CopyTo(b, 0); return b; }
    static byte[] Read(NetworkStream s, int n) { var b = new byte[n]; int got = 0; while (got < n) { int r = s.Read(b, got, n - got); if (r <= 0) throw new IOException($"closed after {got} of {n}"); got += r; } return b; }
    static readonly byte[] Header = "RANP"u8.ToArray().Concat(new byte[20]).ToArray();
    public static int Run(string[] args)
    {
        // friend-test open / friend-test join <code>: one real side with no window, for a RetroArch started by hand (what it is told is printed)
        if (args.Length > 1 && args[1] is "open" or "join")
        {
            FriendLink.Trace = m => Console.WriteLine("LOG " + m);
            string no = ""; var l = args[1] == "open" ? FriendLink.Open() : FriendLink.Join(args.ElementAtOrDefault(2) ?? "", out no);
            if (l == null) { Console.WriteLine("NOGAME " + no); return 2; }
            l.Say = (en, ar, _) => Console.WriteLine($"SAID {en} | {ar}");
            Console.WriteLine(l.Host ? $"CODE {FriendCode.Show(l.Code)} PORT {l.Port}" : $"CONNECT {l.ConnectTo}"); Console.Out.Flush();
            Thread.Sleep(TimeSpan.FromMinutes(int.TryParse(Environment.GetEnvironmentVariable("OASIS_FRIEND_MINUTES"), out int m) ? m : 5)); l.Dispose(); return 0;
        }
        bool differ = args.Contains("differ"); var said = new List<string>(); int fail = 0;
        void Ok(string what, bool ok) { Console.WriteLine((ok ? "OK    " : "FAIL  ") + what); if (!ok) fail++; }
        Ok("a code goes round", FriendCode.TryParse(FriendCode.Show(FriendCode.Make(2, Enumerable.Range(1, 12).Select(i => (byte)(i * 19)).ToArray())).ToLower(), out int rn, out var rs) && rn == 2 && rs[11] == 228);
        Ok("a code with one wrong letter is refused", !FriendCode.TryParse("0" + FriendCode.Make(1, new byte[12])[1..19] + "Z", out _, out _));
        var t0 = DateTime.Now; var host = FriendLink.Open(); host.Say = (en, ar, _) => { lock (said) said.Add("host: " + en); };
        Console.WriteLine($"session in {(int)(DateTime.Now - t0).TotalMilliseconds} ms, code of {host.Code.Length} letters, shown in {FriendCode.Show(host.Code).Length}");
        Ok("a wrong code finds no game", FriendLink.Join(FriendCode.Make(1, Enumerable.Range(3, 12).Select(i => (byte)(i * 37)).ToArray()), out var why) == null && why == "nogame");
        // the host's RetroArch starts late: a friend asks first
        Thread.Sleep(1500);
        var guest = FriendLink.Join(FriendCode.Show(host.Code), out why); Ok("the code finds the game", guest != null); if (guest == null) return 1;
        guest.Say = (en, ar, _) => { lock (said) said.Add("guest: " + en); };
        bool addrEmpty = false, hostDone = false;
        var hostGame = new Thread(() =>
        {
            try
            {
                using var c = new TcpClient("127.0.0.1", host.Port); var s = c.GetStream(); s.ReadTimeout = 20000;
                s.Write("RATS"u8.ToArray().Concat(new byte[12]).ToArray()); var ses = Read(s, 16);
                Ok("RetroArch is given the session", Encoding.ASCII.GetString(ses, 0, 4) == "RATS" && FriendCode.Make(0, ses[4..])[1..18] == host.Code[1..18]);
                int served = 0;   // (one friend joins in this check: the host waits for one)
                while (served < 1)
                {
                    var m = Read(s, 4); var kind = Encoding.ASCII.GetString(m);
                    if (kind == "RATP") { s.Write(m); continue; }
                    if (kind != "RATL") throw new IOException("unexpected " + kind);
                    var id = Read(s, 12); served++; int no = served;
                    var link = new TcpClient("127.0.0.1", host.Port);
                    s.Write("RATA"u8.ToArray().Concat(id).ToArray());
                    var a = Read(s, 32); if (Encoding.ASCII.GetString(a, 0, 4) != "RATA") throw new IOException("no address answer");
                    addrEmpty = a.Skip(16).All(b => b == 0);
                    new Thread(() =>
                    {
                        try
                        {
                            var ls = link.GetStream(); ls.ReadTimeout = 15000; ls.Write("RATL"u8.ToArray().Concat(id).ToArray());
                            Read(ls, 24); ls.Write(Header); Read(ls, 40); ls.Write(Frame(0x20, Txt("Faisal")));
                            ls.Write(Frame(0x22, Be(0xAABBCCDD).Concat(Txt("Snes9x")).Concat(Txt("1.63")).ToArray())); Read(ls, 76);
                            ls.Write(Frame(0x23, new byte[64])); Thread.Sleep(1500); link.Close();
                        }
                        catch (Exception e) { Console.WriteLine($"host link {no}: {e.Message}"); }
                    }) { IsBackground = true }.Start();
                }
                Thread.Sleep(4000); hostDone = true;
            }
            catch (Exception e) { Console.WriteLine("host game: " + e.Message); }
        }) { IsBackground = true };
        hostGame.Start();
        try
        {
            using var c = new TcpClient("127.0.0.1", guest.Port); var s = c.GetStream(); s.ReadTimeout = 20000;
            s.Write("RATS"u8.ToArray().Concat(Convert.FromBase64String(guest.ConnectTo.Split('|')[2])).ToArray());
            s.Write(Header); s.Write(Frame(0x20, Txt("Sara"))); Read(s, 24); Read(s, 40); Read(s, 76);
            s.Write(Frame(0x22, Be(differ ? 0x11223344u : 0xAABBCCDD).Concat(Txt("Snes9x")).Concat(Txt("1.63")).ToArray()));
            Read(s, 72); Ok("the two made-up games met through the relay", true);
            try { s.Read(new byte[1], 0, 1); } catch { }
        }
        catch (Exception e) { Ok("the two made-up games met through the relay: " + e.Message, false); }
        hostGame.Join(12000); Thread.Sleep(2500);   // (what is said at the end waits 1.5 s, to see who closed)
        Ok("the host's RetroArch got an empty address for the friend", addrEmpty);
        lock (said) { foreach (var l in said) Console.WriteLine("  said  " + l); 
            Ok("the friend is told whose game it is", said.Contains("guest: You are in Faisal's game"));
            Ok("the host is told who joined", said.Contains("host: Sara joined your game"));
            Ok("both are told when it ends", said.Any(x => x.StartsWith("host: Your friend left")) && said.Any(x => x.StartsWith("guest: The game with your friend ended")));
            Ok(differ ? "other game files are said" : "the same game files: nothing said", said.Any(x => x.Contains("game file")) == differ); }
        Ok("the host's side ran to its end", hostDone);
        guest.Dispose(); host.Dispose();
        return fail;
    }
}
