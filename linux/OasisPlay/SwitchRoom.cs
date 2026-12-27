// The room two Switch emulators meet in (SwitchPlay.cs), Windows and Linux the same. (Two 3DS meet in one like it: ThreeDsPlay.cs.) A Switch game with local wireless looks for other
// consoles beside it; Lichii (as Eden, Citron and yuzu before it) sends that through a "room". Lichii's releases can join one but have no
// room program, so the room is here, inside this program, on the host's PC and for this PC only (127.0.0.1): the friend's comes through the
// tunnel. It passes on what one console says to the other and reads nothing of the game in it.
//   Two layers: EnetHost is ENet (enet.bespin.org), the "arrives, and in order" that the room's messages go over, as much of it as a room
//   needs; SwitchRoom is the room's own messages (src/network/room.cpp of Lichii: numbers big end first, a text with its length before it).
using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace OasisPlay;

/// the listening side of ENet 1.3, reliable packets only (all a room sends), on one thread: Turn() again and again
public class EnetHost : IDisposable
{
    const int Ack = 1, Connect = 2, Verify = 3, Disconnect = 4, PingC = 5, Reliable = 6, Unreliable = 7, Fragment = 8, Unsequenced = 9, Bandwidth = 10, Throttle = 11, UnreliableFragment = 12;
    static readonly int[] Size = { 0, 8, 48, 44, 8, 4, 6, 8, 24, 8, 12, 16, 24 };
    const int WantsAck = 0x80, NoPeer = 0xFFF, Most = 1 << 20;

    /// a command on its way out: again and again until the other side has it
    internal sealed class Item { public byte[] Bytes = Array.Empty<byte>(); public int Channel, Seq, Sent, Tries; public long At, First; public double Wait; }
    public sealed class Peer
    {
        internal IPEndPoint At = null!; internal int Here, There, SessionIn = 0xFF, SessionOut = 0xFF, Mtu = 1200; internal uint Id;
        internal int OutSeq, OutSeqTop, InSeq; internal double Rtt = 200, Var = 100; internal long Heard, Said; internal bool Up, Gone;
        internal readonly Queue<Item> Waiting = new(); internal readonly List<Item> Flying = new(); internal readonly List<byte[]> Acks = new();
        internal readonly Dictionary<int, (byte[] data, int first, int count, int total)> Early = new();   // what came before its turn, by its number
        /// the way there and back, ms
        public int Ping => (int)Rtt;
    }
    readonly Socket sock; readonly List<Peer> peers = new(); readonly Stopwatch clock = Stopwatch.StartNew(); readonly byte[] buf = new byte[4096]; readonly int most; readonly string tag;
    public int Port { get; }
    /// so many ms without an answer and a side is gone
    public int Patience = 12000;
    protected void Log(string m) => Ui.Log(tag + ": " + m);

    protected EnetHost(int port, int most, string tag)
    {
        this.most = most; this.tag = tag; sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveBufferSize = 1 << 20, SendBufferSize = 1 << 20 };
        if (OperatingSystem.IsWindows()) try { sock.IOControl(-1744830452, new byte[4], null); } catch { }   // ("nobody there" is not an error of ours)
        sock.Bind(new IPEndPoint(IPAddress.Loopback, port)); Port = ((IPEndPoint)sock.LocalEndPoint!).Port;
    }
    protected virtual void Came(Peer p) { }
    protected virtual void Got(Peer p, byte[] data) { }
    protected virtual void Left(Peer p) { }
    long Now => clock.ElapsedMilliseconds;

    /// waits up to so many ms for something to come, reads all that did, and sends what is due
    protected void Turn(int ms)
    {
        try
        {
            if (sock.Poll(ms * 1000, SelectMode.SelectRead))
                for (int i = 0; i < 256 && sock.Available > 0; i++)
                {
                    EndPoint from = new IPEndPoint(IPAddress.Any, 0); int n = sock.ReceiveFrom(buf, ref from);
                    try { Read(buf.AsSpan(0, n), (IPEndPoint)from); } catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException) { Log("not understood: " + e.Message); }
                }
        }
        catch (SocketException e) { Log(e.Message); Thread.Sleep(5); }
        foreach (var p in peers.ToArray()) Due(p);
        peers.RemoveAll(p => p.Gone);
    }

    void Read(ReadOnlySpan<byte> b, IPEndPoint from)
    {
        if (b.Length < 2) return; int head = BinaryPrimitives.ReadUInt16BigEndian(b), id = head & 0xFFF, session = head >> 12 & 3; bool timed = (head & 0x8000) != 0;
        if ((head & 0x4000) != 0) return;   // (packed: a room never asks for it)
        int at = timed ? 4 : 2; if (b.Length < at) return; int sent = timed ? BinaryPrimitives.ReadUInt16BigEndian(b[2..]) : 0;
        var p = id == NoPeer ? null : peers.FirstOrDefault(x => x.Here == id && !x.Gone); if (id != NoPeer && (p == null || !p.At.Equals(from) || session != p.SessionIn)) return;
        if (p != null) p.Heard = Now;
        while (at + 4 <= b.Length)
        {
            int c = b[at] & 15, channel = b[at + 1], seq = BinaryPrimitives.ReadUInt16BigEndian(b[(at + 2)..]); bool wants = (b[at] & WantsAck) != 0;
            if (c == 0 || c >= Size.Length || at + Size[c] > b.Length) return; var cmd = b.Slice(at, Size[c]); at += Size[c];
            if (p == null && c != Connect) return; int U16(int i, ReadOnlySpan<byte> s) => BinaryPrimitives.ReadUInt16BigEndian(s[i..]); int len = 0;
            if (c is Reliable or Unreliable or Fragment or Unsequenced or UnreliableFragment) { len = U16(c is Reliable ? 4 : 6, cmd); if (at + len > b.Length) return; }
            switch (c)
            {
                case Connect: p = New(cmd, from); if (p == null) return; break;
                case Ack: Acked(p!, channel, U16(4, cmd), U16(6, cmd)); break;
                case Disconnect: if (wants) { Answer(p!, channel, seq, sent); Flush(p!); } End(p!); return;
                case Reliable: Put(p!, seq, b.Slice(at, len).ToArray(), seq, 1, len); break;
                case Fragment:
                    {
                        int first = U16(4, cmd), count = (int)BinaryPrimitives.ReadUInt32BigEndian(cmd[8..]), total = (int)BinaryPrimitives.ReadUInt32BigEndian(cmd[16..]);
                        if (count is < 1 or > 4096 || total is < 1 or > Most) return; Put(p!, seq, b.Slice(at, len).ToArray(), first, count, total); break;
                    }
            }
            at += len; if (wants) Answer(p!, channel, seq, sent);
            if (p!.Gone) return;
        }
        if (p != null) Flush(p);
    }
    Peer? New(ReadOnlySpan<byte> c, IPEndPoint from)
    {
        uint U32(int i, ReadOnlySpan<byte> s) => BinaryPrimitives.ReadUInt32BigEndian(s[i..]); uint id = U32(40, c);
        if (peers.FirstOrDefault(x => x.At.Equals(from) && !x.Gone) is { } old) { if (old.Id == id) return null; End(old); }   // (asked twice: the answer goes out again by itself)
        if (peers.Count(x => !x.Gone) >= most) return null;
        var p = new Peer { At = from, Id = id, Here = Enumerable.Range(0, NoPeer).First(i => peers.All(x => x.Here != i)), There = BinaryPrimitives.ReadUInt16BigEndian(c[4..]), Mtu = (int)Math.Clamp(U32(8, c), 576, 1200), Heard = Now, Said = Now };
        // (each side counts its calls to the other in two bits, so a packet of an old call is not taken for one of this)
        int a = c[6] == 0xFF ? p.SessionOut : c[6]; a = a + 1 & 3; if (a == p.SessionOut) a = a + 1 & 3; p.SessionOut = a;
        int z = c[7] == 0xFF ? p.SessionIn : c[7]; z = z + 1 & 3; if (z == p.SessionIn) z = z + 1 & 3; p.SessionIn = z;
        var v = new byte[44]; c.Slice(0, 44).CopyTo(v); v[0] = Verify | WantsAck; v[1] = 0xFF; BinaryPrimitives.WriteUInt16BigEndian(v.AsSpan(4), (ushort)p.Here); v[6] = (byte)a; v[7] = (byte)z;
        BinaryPrimitives.WriteUInt32BigEndian(v.AsSpan(8), (uint)p.Mtu); BinaryPrimitives.WriteUInt32BigEndian(v.AsSpan(12), 65536); BinaryPrimitives.WriteUInt32BigEndian(v.AsSpan(16), 1); BinaryPrimitives.WriteUInt32BigEndian(v.AsSpan(20), 0); BinaryPrimitives.WriteUInt32BigEndian(v.AsSpan(24), 0);
        peers.Add(p); Queue(p, v, 0xFF); return p;
    }
    void Queue(Peer p, byte[] cmd, int channel)
    {
        int seq = channel == 0xFF ? p.OutSeqTop = p.OutSeqTop + 1 & 0xFFFF : p.OutSeq = p.OutSeq + 1 & 0xFFFF; cmd[0] |= WantsAck; cmd[1] = (byte)channel; BinaryPrimitives.WriteUInt16BigEndian(cmd.AsSpan(2), (ushort)seq);
        p.Waiting.Enqueue(new Item { Bytes = cmd, Channel = channel, Seq = seq });
    }
    static void Answer(Peer p, int channel, int seq, int sent)
    {
        var a = new byte[8]; a[0] = Ack; a[1] = (byte)channel; BinaryPrimitives.WriteUInt16BigEndian(a.AsSpan(2), (ushort)seq); BinaryPrimitives.WriteUInt16BigEndian(a.AsSpan(4), (ushort)seq); BinaryPrimitives.WriteUInt16BigEndian(a.AsSpan(6), (ushort)sent); p.Acks.Add(a);
    }
    void Acked(Peer p, int channel, int seq, int sent)
    {
        int i = p.Flying.FindIndex(x => x.Channel == channel && x.Seq == seq); if (i < 0) return; var it = p.Flying[i]; p.Flying.RemoveAt(i);
        int took = (int)(Now & 0xFFFF) - sent & 0xFFFF; if (took < 30000) { p.Var += (Math.Abs(took - p.Rtt) - p.Var) / 4; p.Rtt += (took - p.Rtt) / 8; }
        if (!p.Up) { p.Up = true; p.Rtt = Math.Min(took, 1000); p.Var = p.Rtt / 2; Came(p); }
    }
    /// what came, in its turn: kept until everything before it is here too
    void Put(Peer p, int seq, byte[] data, int first, int count, int total)
    {
        int ahead = seq - p.InSeq & 0xFFFF; if (ahead == 0 || ahead > 0x7000) return; p.Early.TryAdd(seq, (data, first, count, total));
        while (p.Early.TryGetValue(p.InSeq + 1 & 0xFFFF, out var e))
        {
            int f = p.InSeq + 1 & 0xFFFF; if (e.count == 1) { p.Early.Remove(f); p.InSeq = f; Got(p, e.data); if (p.Gone) return; continue; }
            for (int i = 0; i < e.count; i++) if (!p.Early.ContainsKey(f + i & 0xFFFF)) return;
            using var all = new MemoryStream(); for (int i = 0; i < e.count; i++) { p.Early.Remove(f + i & 0xFFFF, out var part); all.Write(part.data); }
            p.InSeq = f + e.count - 1 & 0xFFFF; Got(p, all.ToArray()); if (p.Gone) return;
        }
    }

    /// one message to one side: arrives, and in order
    protected void Send(Peer p, byte[] data)
    {
        if (p.Gone) return; int room = p.Mtu - 4 - 24;
        if (data.Length <= room) { var c = new byte[6 + data.Length]; c[0] = Reliable; BinaryPrimitives.WriteUInt16BigEndian(c.AsSpan(4), (ushort)data.Length); data.CopyTo(c, 6); Queue(p, c, 0); }
        else
        {
            int count = (data.Length + room - 1) / room, first = p.OutSeq + 1 & 0xFFFF;
            for (int i = 0; i < count; i++)
            {
                int n = Math.Min(room, data.Length - i * room); var c = new byte[24 + n]; c[0] = Fragment; BinaryPrimitives.WriteUInt16BigEndian(c.AsSpan(4), (ushort)first); BinaryPrimitives.WriteUInt16BigEndian(c.AsSpan(6), (ushort)n);
                BinaryPrimitives.WriteUInt32BigEndian(c.AsSpan(8), (uint)count); BinaryPrimitives.WriteUInt32BigEndian(c.AsSpan(12), (uint)i); BinaryPrimitives.WriteUInt32BigEndian(c.AsSpan(16), (uint)data.Length); BinaryPrimitives.WriteUInt32BigEndian(c.AsSpan(20), (uint)(i * room));
                data.AsSpan(i * room, n).CopyTo(c.AsSpan(24)); Queue(p, c, 0);
            }
        }
        Flush(p);
    }
    void Due(Peer p)
    {
        if (p.Gone) return; long now = Now;
        if (p.Flying.Any(x => now - x.First > Patience) || now - p.Heard > Patience) { Log($"a side has not answered for {Patience / 1000} s"); End(p); return; }
        if (p.Up && p.Flying.Count == 0 && p.Waiting.Count == 0 && now - p.Said >= 500) Queue(p, new byte[4] { PingC, 0, 0, 0 }, 0xFF);
        Flush(p);
    }
    void Flush(Peer p)
    {
        long now = Now; var out_ = new List<byte[]>(p.Acks); p.Acks.Clear();
        foreach (var x in p.Flying) if (now - x.At >= x.Wait) { x.At = now; x.Wait = Math.Min(x.Wait * 2, 2000); x.Tries++; out_.Add(x.Bytes); }
        // (what the other side has room for: 64 KB on the way at most; nothing before it knows it is let in)
        int fly = p.Flying.Sum(x => x.Bytes.Length);
        while (p.Waiting.Count > 0 && fly < 48 << 10 && (p.Up || p.Waiting.Peek().Channel == 0xFF)) { var x = p.Waiting.Dequeue(); x.At = x.First = now; x.Wait = Math.Max(30, p.Rtt + 4 * p.Var); p.Flying.Add(x); fly += x.Bytes.Length; out_.Add(x.Bytes); }
        if (out_.Count == 0) return; p.Said = now; var b = new byte[p.Mtu]; int n = 4;
        void Go()
        {
            if (n == 4) return; BinaryPrimitives.WriteUInt16BigEndian(b, (ushort)(p.There | p.SessionOut << 12 | 0x8000)); BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(2), (ushort)now);
            try { sock.SendTo(b, 0, n, SocketFlags.None, p.At); } catch (SocketException e) { Log(e.Message); } n = 4;
        }
        foreach (var c in out_) { if (n + c.Length > b.Length) Go(); c.CopyTo(b, n); n += c.Length; }
        Go();
    }
    void End(Peer p) { if (p.Gone) return; p.Gone = true; if (p.Up) Left(p); }
    /// one side out, without a word
    protected static void Drop(Peer p) => p.Gone = true;
    /// every side is told, twice (nobody waits for their answer)
    protected void Bye()
    {
        foreach (var p in peers.Where(x => !x.Gone)) for (int i = 0; i < 2; i++) { Flush(p); Queue(p, new byte[8] { Disconnect, 0, 0, 0, 0, 0, 0, 0 }, 0xFF); Flush(p); }
    }
    public virtual void Dispose() => sock.Dispose();
}

/// a room's message on its way out, and one that came: its kind, then numbers big end first, a text with its length before it
sealed class RoomOut
{
    readonly MemoryStream s = new(); public RoomOut(byte kind) => s.WriteByte(kind);
    public RoomOut B(byte v) { s.WriteByte(v); return this; }
    public RoomOut N16(int v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16BigEndian(b, (ushort)v); s.Write(b); return this; }
    public RoomOut N32(uint v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32BigEndian(b, v); s.Write(b); return this; }
    public RoomOut N64(ulong v) { Span<byte> b = stackalloc byte[8]; BinaryPrimitives.WriteUInt64BigEndian(b, v); s.Write(b); return this; }
    public RoomOut Raw(byte[] v) { s.Write(v); return this; }
    public RoomOut T(string v) { var b = Encoding.UTF8.GetBytes(v); N32((uint)b.Length); s.Write(b); return this; }
    public byte[] Done => s.ToArray();
}
ref struct RoomIn
{
    readonly ReadOnlySpan<byte> b; int at; public RoomIn(byte[] d) { b = d; at = 1; }
    public ReadOnlySpan<byte> Raw(int n) { var r = b.Slice(at, n); at += n; return r; }
    public uint N32() => BinaryPrimitives.ReadUInt32BigEndian(Raw(4)); public ulong N64() => BinaryPrimitives.ReadUInt64BigEndian(Raw(8));
    public string T() { var n = N32(); if (n > 4096) throw new ArgumentException("a text of " + n); return Encoding.UTF8.GetString(Raw((int)n)); }
}

/// the room: who is in it, and what they say to each other
public sealed class SwitchRoom : EnetHost, IWirelessRoom
{
    const byte Join = 1, Joined = 2, Info = 3, Game = 4, Proxy = 5, Ldn = 6, Chat = 7, WrongVersion = 10, WrongPass = 11, Closed = 12, Full = 13, Status = 14;
    const uint Version = 1; const int Players = 8;   // (as many as Mario Kart takes; a game with a friend is two)
    sealed class Member { public Peer P = null!; public string Nick = "", Game = "", GameVer = ""; public ulong GameId; public byte[] Ip = Array.Empty<byte>(); }
    readonly List<Member> members = new(); readonly string pass; volatile bool stop; readonly Thread thread;
    /// how many are in it; how much one told another (a game that found the other: Ldn; that plays with it: Proxy)
    public int Count => count; public long LdnNo, ProxyNo; volatile int count;
    /// which games they have running, as Lichii says them ("0100152000022000 3.0.1")
    public (string nick, string game)[] Games => games; volatile (string nick, string game)[] games = Array.Empty<(string, string)>();

    public SwitchRoom(int port, string pass) : base(port, Players, "switch room") { this.pass = pass; thread = new Thread(Run) { IsBackground = true, Name = "switch room" }; thread.Start(); Log($"open at {Port}"); }
    void Run()
    {
        try { while (!stop) Turn(4); foreach (var m in members) Send(m.P, new[] { Closed }); Bye(); }
        catch (ObjectDisposedException) { }
        catch (Exception e) { Log(e.ToString()); }
    }
    public override void Dispose() { if (stop) return; stop = true; if (!thread.Join(1500)) Log("slow to close"); base.Dispose(); Log($"closed: {LdnNo} meeting, {ProxyNo} playing"); }

    protected override void Got(Peer p, byte[] d)
    {
        if (d.Length == 0) return; var m = members.FirstOrDefault(x => x.P == p);
        if (d[0] == Join) { if (m == null) Enter(p, d); return; }
        if (m == null) return;   // (not let in: nothing of it goes on)
        switch (d[0])
        {
            case Game: { var r = new RoomIn(d); m.Game = r.T(); m.GameId = r.N64(); m.GameVer = r.T(); Log($"{m.Nick} has {m.GameId:X16} {m.GameVer}"); Tell(); break; }
            // (kind, from [kind of address, address, port], to [the same], protocol, to all) and (kind, what, from, to, to all)
            case Proxy: ProxyNo++; Pass(m, d, 9, 16); break;
            case Ldn: LdnNo++; Pass(m, d, 6, 10); break;
        }
    }
    void Enter(Peer p, byte[] d)
    {
        var r = new RoomIn(d); var nick = r.T(); var ip = r.Raw(4).ToArray(); var ver = r.N32(); var word = r.T(); r.T();
        if (word != pass) { Send(p, new[] { WrongPass }); Log("a wrong password"); return; }
        if (ver != Version) { Send(p, new RoomOut(WrongVersion).N32(Version).Done); Log("another kind of room asked for: " + ver); return; }
        // (the same name with the password: the same side again, its emulator closed without a word. The new one takes its place)
        if (members.FirstOrDefault(x => x.Nick == nick) is { } old) { Log($"{nick} is back"); members.Remove(old); Drop(old.P); }
        if (members.Count >= Players) { Send(p, new[] { Full }); return; }
        if (ip.All(x => x == 0xFF) || ip[0] != 192 || ip[1] != 168 || members.Any(x => x.Ip.SequenceEqual(ip))) ip = Enumerable.Range(1, 200).Select(i => new byte[] { 192, 168, 1, (byte)i }).First(a => members.All(x => !x.Ip.SequenceEqual(a)));
        foreach (var x in members) Send(x.P, new RoomOut(Status).B(1).T(nick).T("").Done);
        members.Add(new Member { P = p, Nick = nick, Ip = ip }); Tell(); Send(p, new RoomOut(Joined).Raw(ip).Done); Log($"{nick} is in, {string.Join('.', ip)}");
    }
    void Tell()
    {
        var o = new RoomOut(Info).T("Oasis Play").T("").N32(Players).N16(Port).T("").T("").N32((uint)members.Count);
        foreach (var x in members) o.T(x.Nick).Raw(x.Ip).T(x.Game).N64(x.GameId).T(x.GameVer).T("").T("").T("");
        var b = o.Done; foreach (var x in members) Send(x.P, b); count = members.Count; games = members.Where(x => x.GameId != 0).Select(x => (x.Nick, $"{x.GameId:X16} {x.GameVer}")).ToArray();
    }
    /// on to the one it is for, or to all the others, as it came
    void Pass(Member from, byte[] d, int to, int all)
    {
        if (d.Length <= all) return; if (d[all] != 0) { foreach (var x in members) if (x != from) Send(x.P, d); return; }
        var ip = d.AsSpan(to, 4); foreach (var x in members) if (x.Ip.AsSpan().SequenceEqual(ip)) { Send(x.P, d); return; }
    }
    protected override void Left(Peer p)
    {
        if (members.FirstOrDefault(x => x.P == p) is not { } m) return; members.Remove(m); Log($"{m.Nick} left"); if (stop) return;
        foreach (var x in members) Send(x.P, new RoomOut(Status).B(2).T(m.Nick).T("").Done); Tell();
    }
}
