// The room two PSPs meet in (PspPlay.cs), Windows and Linux the same: inside this program on the host's PC, reached by both PPSSPPs at
// 127.0.0.1 (the friend's through the tunnel). It opens nothing to the network, so Windows' firewall has nothing to ask.
//   A PSP game with ad hoc play looks for other PSPs around it. PPSSPP asks a server for them instead, in two parts, both as its own server
// speaks them (Core/HLE/proAdhocServer.cpp, and aemu_postoffice's packets, github.com/Kethen/aemu_postoffice):
//   the door (TCP 27312): who is there, in which group. Asking for the groups, joining one, leaving it; the others in it are told.
//   the post (TCP 27313): what the games send to each other. A letter box (PDP) by the PSP's address and a number, a letter goes to one box;
//   and a line between two (PTP): one listens, the other calls, the first takes the call, then what one says the other hears, in order.
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace OasisPlay;

public sealed class PspRoom : IDisposable
{
    public const int Door = 27312, Post = 27313;
    readonly TcpListener door = new(IPAddress.Loopback, Door), post = new(IPAddress.Loopback, Post); volatile bool stop; readonly object gate = new();
    static void Log(string m) => Ui.Log("psp room: " + m);
    public PspRoom()
    {
        door.Start(); try { post.Start(); } catch { door.Stop(); throw; }
        Take(door, AtDoor); Take(post, AtPost);
    }
    void Take(TcpListener l, Action<TcpClient> with) => Run("psp-room", () =>
    {
        while (!stop) { TcpClient c; try { c = l.AcceptTcpClient(); } catch { return; } c.NoDelay = true; lock (gate) open.Add(c); Run("psp-room", () => { try { with(c); } catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException or EndOfStreamException) { } catch (Exception e) { Log(e.ToString()); } finally { lock (gate) open.Remove(c); c.Dispose(); } }); }
    });
    static void Run(string name, Action a) => new Thread(() => a()) { IsBackground = true, Name = name }.Start();
    readonly HashSet<TcpClient> open = new();
    public void Dispose() { if (stop) return; stop = true; door.Stop(); post.Stop(); List<TcpClient> l; lock (gate) l = open.ToList(); foreach (var c in l) try { c.Dispose(); } catch { } }
    static byte[] Read(NetworkStream s, int n) { var b = new byte[n]; s.ReadExactly(b); return b; }
    static string Hex(ReadOnlySpan<byte> b) => Convert.ToHexString(b);

    // ---------------- the door
    sealed class Psp { public TcpClient C = null!; public byte[] Mac = null!, Name = null!, Ip = null!; public string Shown = ""; public Group? In; }
    sealed class Group { public byte[] Name = null!, Id = null!; public readonly List<Psp> All = new(); }
    readonly List<Psp> psps = new(); readonly List<Group> groups = new();
    /// how many PSPs are in a group together now, the most of any (their games see each other)
    public int Together { get { lock (gate) return groups.Count == 0 ? 0 : groups.Max(g => g.All.Count); } }
    static void Say(Psp p, params byte[][] parts) { try { p.C.GetStream().Write(parts.SelectMany(x => x).ToArray()); } catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { } }
    void AtDoor(TcpClient c)
    {
        var s = c.GetStream(); s.WriteTimeout = 5000; Psp? me = null;
        try
        {
            while (!stop)
            {
                int what = s.ReadByte(); if (what < 0) return; if (what == 0) continue;   // (0: still here)
                if (me == null)
                {
                    if (what != 1) { Log($"no login ({what})"); return; }
                    var b = Read(s, 6 + 128 + 9); me = new Psp { C = c, Mac = b[..6], Name = b[6..134] }; me.Shown = $"{Encoding.UTF8.GetString(me.Name).Split('\0')[0]} [{Encoding.ASCII.GetString(b, 134, 9)}]";
                    lock (gate)
                    {
                        // (the same PSP again before its last line was found dead: the old one goes)
                        foreach (var o in psps.Where(x => x.Mac.AsSpan().SequenceEqual(me.Mac)).ToList()) { Leave(o); psps.Remove(o); try { o.C.Dispose(); } catch { } }
                        int no = 2; while (psps.Any(x => x.Ip[3] == no)) no++; me.Ip = new byte[] { 10, 0, 0, (byte)no }; psps.Add(me);   // (PPSSPP tells them apart by it when one leaves)
                    }
                    Log(me.Shown + " is here"); continue;
                }
                switch (what)
                {
                    case 2: { var name = Read(s, 8); lock (gate) { Leave(me); Join(me, name); } break; }
                    case 3: lock (gate) Leave(me); break;
                    case 4: lock (gate) { foreach (var g in groups) Say(me, new byte[] { 4 }, g.Name, g.Id); Say(me, new byte[] { 5 }); } break;
                    case 7: { var w = Read(s, 64); lock (gate) if (me.In is { } g) foreach (var o in g.All) if (o != me) Say(o, new byte[] { 7 }, w, me.Name); break; }
                    default: Log($"{me.Shown}: not understood ({what})"); return;
                }
            }
        }
        finally { if (me != null) { lock (gate) { Leave(me); psps.Remove(me); } if (!stop) Log(me.Shown + " is gone"); } }
    }
    void Join(Psp me, byte[] name)
    {
        var g = groups.Find(x => x.Name.AsSpan().SequenceEqual(name));
        if (g == null) { g = new Group { Name = name, Id = RandomNumberGenerator.GetBytes(6) }; g.Id[0] = (byte)(g.Id[0] & 0xFC | 2); groups.Add(g); }
        foreach (var o in g.All) { Say(o, new byte[] { 2 }, me.Name, me.Mac, me.Ip); Say(me, new byte[] { 2 }, o.Name, o.Mac, o.Ip); }
        g.All.Add(me); me.In = g; Say(me, new byte[] { 6 }, g.Id); Log($"{me.Shown} in group \"{Encoding.ASCII.GetString(name).TrimEnd('\0')}\", {g.All.Count} there");
    }
    void Leave(Psp me)
    {
        if (me.In is not { } g) return; me.In = null; g.All.Remove(me); foreach (var o in g.All) Say(o, new byte[] { 3 }, me.Ip); if (g.All.Count == 0) groups.Remove(g);
    }

    // ---------------- the post
    /// one line of an emulator: what is written to it goes out on a thread of its own, so a slow one holds nobody else up
    sealed class Line : IDisposable
    {
        readonly TcpClient c; readonly BlockingCollection<byte[]> to = new(512); volatile bool gone; public Line? Other; public readonly ManualResetEventSlim Taken = new();
        public Line(TcpClient c) { this.c = c; Run("psp-post", () => { try { var s = c.GetStream(); foreach (var b in to.GetConsumingEnumerable()) s.Write(b); } catch { } Dispose(); }); }
        /// must: it may not be lost (a call's words); a letter that does not fit is dropped, as in the air
        public void Send(byte[] b, bool must) { try { if (!must) { to.TryAdd(b); return; } while (!gone && !to.TryAdd(b, 200)) { } } catch (InvalidOperationException) { } }
        public void Dispose() { if (gone) return; gone = true; try { to.CompleteAdding(); } catch { } try { c.Dispose(); } catch { } }
    }
    readonly Dictionary<string, Line> boxes = new(), listens = new(), calls = new();
    /// a call waits so long for somebody to listen, and as long to be taken
    const int Wait = 5000;
    static byte[] Who(ReadOnlySpan<byte> mac, ReadOnlySpan<byte> port) { var b = new byte[10]; mac[..6].CopyTo(b); port[..2].CopyTo(b.AsSpan(8)); return b; }
    void Put(Dictionary<string, Line> d, string key, Line l) { Line? old; lock (gate) { d.TryGetValue(key, out old); d[key] = l; } old?.Dispose(); }
    void Drop(Dictionary<string, Line> d, string key, Line l) { lock (gate) if (d.TryGetValue(key, out var x) && x == l) d.Remove(key); l.Dispose(); }
    Line? Of(Dictionary<string, Line> d, string key) { lock (gate) return d.GetValueOrDefault(key); }
    void AtPost(TcpClient c)
    {
        var s = c.GetStream(); s.ReadTimeout = Wait; var h = Read(s, 24); s.ReadTimeout = Timeout.Infinite;   // what, who (6 of 8), its number, to whom, their number
        int what = BinaryPrimitives.ReadInt32LittleEndian(h); string me = Hex(h.AsSpan(4, 6)) + Hex(h.AsSpan(12, 2)), they = Hex(h.AsSpan(14, 6)) + Hex(h.AsSpan(22, 2)); var line = new Line(c);
        switch (what)
        {
            case 0 or 4:   // a letter box
                Put(boxes, me, line);
                try
                {
                    while (!stop)
                    {
                        var to = Read(s, 14); int n = BinaryPrimitives.ReadInt32LittleEndian(to.AsSpan(10)); if (n is < 0 or > 20480) { Log("a letter too big: " + n); return; }
                        var m = new byte[14 + n]; Who(h.AsSpan(4), h.AsSpan(12)).CopyTo(m, 0); BinaryPrimitives.WriteInt32LittleEndian(m.AsSpan(10), n); s.ReadExactly(m, 14, n);
                        Of(boxes, Hex(to.AsSpan(0, 6)) + Hex(to.AsSpan(8, 2)))?.Send(m, false); Letters++;
                    }
                }
                finally { Drop(boxes, me, line); }
                break;
            case 1:   // listening for calls: only told of them here
                Put(listens, me, line); try { while (s.ReadByte() >= 0) { } } finally { Drop(listens, me, line); }
                break;
            case 2:   // a call
            {
                Line? l = null; for (long t = Environment.TickCount64; Environment.TickCount64 - t < Wait && !stop && (l = Of(listens, they)) == null;) Thread.Sleep(20);   // (by the clock: a sleep of 20 is 31 on Windows)
                if (l == null) { line.Dispose(); return; }
                var key = me + they; Put(calls, key, line);
                try { l.Send(Who(h.AsSpan(4), h.AsSpan(12)), true); if (line.Taken.Wait(Wait)) Talk(s, line); }
                finally { Drop(calls, key, line); line.Other?.Dispose(); }
                break;
            }
            case 3:   // the call taken
            {
                if (Of(calls, they + me) is not { } l || l.Taken.IsSet) { line.Dispose(); return; }
                line.Other = l; l.Other = line; l.Send(Who(h.AsSpan(4), h.AsSpan(12)), true); line.Send(Who(h.AsSpan(14), h.AsSpan(22)), true); l.Taken.Set(); Calls++;
                try { Talk(s, line); } finally { line.Dispose(); l.Dispose(); }
                break;
            }
            default: Log("not understood: " + what); line.Dispose(); break;
        }
    }
    void Talk(NetworkStream s, Line me)
    {
        while (!stop) { var h = Read(s, 4); int n = BinaryPrimitives.ReadInt32LittleEndian(h); if (n is < 0 or > 102400) { Log("a word too long: " + n); return; } var m = new byte[4 + n]; h.CopyTo(m, 0); s.ReadExactly(m, 4, n); me.Other!.Send(m, true); }
    }
    /// what went through (for the log)
    public int Letters, Calls;

    /// oasis-play psp-room-test: two made-up PSPs in the room, one of them through a real tunnel: they find each other, letters, a call both ways
    public static int Test()
    {
        int bad = 0; void Ok(string w, bool ok, string more = "") { Console.WriteLine((ok ? "OK    " : "BAD   ") + w + (more != "" ? "  " + more : "")); if (!ok) bad++; }
        using var room = new PspRoom(); const int far = 300; int[] ports = { Door, Post };
        using var h = new FriendTunnel(true, tcp: ports); using var f = new FriendTunnel(false, far, tcp: ports); Task.WaitAll(h.Look(), f.Look()); var up = new CountdownEvent(2); h.Open += () => up.Signal(); f.Open += () => up.Signal();
        h.Meet(f.PublicKey, f.Addresses, "t"); f.Meet(h.PublicKey, h.Addresses, "t"); Ok("the two sides met", up.Wait(8000), h.Ping + " ms"); if (bad > 0) return bad;
        NetworkStream To(int port, bool there) { var c = new TcpClient { NoDelay = true }; c.Connect(IPAddress.Loopback, port + (there ? far : 0)); c.ReceiveTimeout = 4000; return c.GetStream(); }
        byte[] ma = { 2, 1, 1, 1, 1, 1 }, mb = { 2, 2, 2, 2, 2, 2 }, grp = "OASIS1\0\0"u8.ToArray();
        byte[] Name(string n) { var b = new byte[128]; Encoding.ASCII.GetBytes(n).CopyTo(b, 0); return b; }
        byte[] Init(int what, byte[] m, ushort p, byte[]? m2 = null, ushort p2 = 0) { var b = new byte[24]; b[0] = (byte)what; m.CopyTo(b, 4); BitConverter.GetBytes(p).CopyTo(b, 12); m2?.CopyTo(b, 14); BitConverter.GetBytes(p2).CopyTo(b, 22); return b; }
        var a = To(Door, false); var z = To(Door, true); a.Write(new byte[] { 1 }.Concat(ma).Concat(Name("one")).Concat("ULUS10509"u8.ToArray()).ToArray()); z.Write(new byte[] { 1 }.Concat(mb).Concat(Name("two")).Concat("ULES01372"u8.ToArray()).ToArray());
        a.Write(new byte[] { 2 }.Concat(grp).ToArray()); var id = Read(a, 7); Ok("a group is made", id[0] == 6 && (id[1] & 3) == 2);
        z.Write(new byte[] { 0, 4 }); var sc = Read(z, 16); Ok("the friend's PSP finds it", sc[0] == 4 && sc.AsSpan(1, 8).SequenceEqual(grp) && sc.AsSpan(9, 6).SequenceEqual(id.AsSpan(1)) && sc[15] == 5);
        z.Write(new byte[] { 2 }.Concat(grp).ToArray()); var za = Read(a, 139); var zz = Read(z, 146); Ok("each is told of the other", za[0] == 2 && za.AsSpan(129, 6).SequenceEqual(mb) && zz.AsSpan(129, 6).SequenceEqual(ma) && zz[139] == 6 && room.Together == 2);
        var pa = To(Post, false); var pz = To(Post, true); pa.Write(Init(0, ma, 700)); pz.Write(Init(4, mb, 701)); Thread.Sleep(200);
        var sw = System.Diagnostics.Stopwatch.StartNew(); bool all = true; for (int i = 0; i < 100; i++) { var body = RandomNumberGenerator.GetBytes(20 + i * 13); pa.Write(Init(0, ma, 0)[..0].Concat(Who(mb, BitConverter.GetBytes((ushort)701))).Concat(BitConverter.GetBytes(body.Length)).Concat(body).ToArray()); var g = Read(pz, 14 + body.Length); all &= g.AsSpan(0, 10).SequenceEqual(Who(ma, BitConverter.GetBytes((ushort)700))) && g.AsSpan(14).SequenceEqual(body); }
        Ok("100 letters arrive, each as it was", all, $"{sw.ElapsedMilliseconds / 100.0:0.0} ms each");
        var li = To(Post, false); li.Write(Init(1, ma, 800)); var ca = To(Post, true); ca.Write(Init(2, mb, 801, ma, 800)); var ring = Read(li, 10); Ok("a call rings", ring.AsSpan().SequenceEqual(Who(mb, BitConverter.GetBytes((ushort)801))));
        var ac = To(Post, false); ac.Write(Init(3, ma, 800, mb, 801)); Ok("and is taken", Read(ac, 10).AsSpan().SequenceEqual(Who(mb, BitConverter.GetBytes((ushort)801))) && Read(ca, 10).AsSpan().SequenceEqual(Who(ma, BitConverter.GetBytes((ushort)800))));
        var big = RandomNumberGenerator.GetBytes(50000); Task.Run(() => ca.Write(BitConverter.GetBytes(big.Length).Concat(big).ToArray())); var got = Read(ac, 4 + big.Length); ac.Write(new byte[] { 3, 0, 0, 0, 7, 8, 9 }); var back = Read(ca, 7); Ok("50 KB one way and a word back", got.AsSpan(4).SequenceEqual(big) && back[6] == 9);
        ac.Close(); int end; try { end = ca.ReadByte(); } catch (IOException e) { end = e.InnerException is SocketException { SocketErrorCode: SocketError.TimedOut } ? 1 : -1; } Ok("one hangs up, the other is told", end < 0);
        var no = To(Post, true); no.ReadTimeout = Wait + 3000; no.Write(Init(2, mb, 900, ma, 999)); try { end = no.ReadByte(); } catch (IOException e) { end = e.InnerException is SocketException { SocketErrorCode: SocketError.TimedOut } ? 1 : -1; } Ok("a call to nobody ends", end < 0);
        z.Close(); var left = Read(a, 5); Ok("the friend's leaving is told", left[0] == 3 && left[1] == 10);
        Console.WriteLine(bad == 0 ? "all right" : bad + " BAD"); return bad;
    }
}
