// The way between two friends' PCs for a game shown from one to the other (ScreenPlay.cs), Windows and Linux the same: one UDP socket on
// each side, straight from PC to PC, everything in it encrypted. No router settings and no server of ours in the middle.
//   Meeting: each side asks a STUN server what its own address looks like from outside, the friends service passes the addresses and a
//   one-time public key to the friend (Friends.Link), then both send to every address of the other until one answers. The quickest
//   address that answers is used, and another when it goes quiet. A key pair for one game only (ECDH P-256, HKDF, AES-GCM both ways):
//   a packet that is not the friend's is dropped before anything reads it.
//   Not everybody can meet: behind two strict routers (some 5G and some companies) nothing gets through. Then Lost says so.
//   Inside: Sunshine's and Moonlight's own ports, on this PC only (127.0.0.1): the picture, the sound and the controller as they are
//   (UDP), and the few web requests before them (TCP) on a small "sent again until it arrives" of ours.
//   Several friends: the host has a tunnel to each (FriendWay.cs).
//   A game both PCs run in step (RoomPlay.cs): Dolphin, one UDP port of its own and nothing else; Nintendo 64, one port the emulator talks to
//   on each side, and one web port on the host's; PSP, the two ports of its room, and DS, the one of its relay, as they are lines that lose nothing; Xbox, no port at all: the packets of the consoles' network.
using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace OasisPlay;

public sealed class FriendTunnel : IDisposable
{
    /// Sunshine's port here (not its own 47989: a player may have a Sunshine of their own), and the ones it makes from it
    public const int Base = 50989;
    readonly int[] Tcp = { Base, Base - 5, Base + 21 }, Udp = { Base + 9, Base + 10, Base + 11 };   // web, secure web, RTSP; picture, controller, sound

    readonly bool host; readonly int shift; readonly Socket sock; readonly ECDiffieHellman mine = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
    public string PublicKey { get; }
    public List<string> Addresses { get; } = new();
    /// the friend's side answers: the way is open (once). Nothing got through, or it was open and went quiet (once)
    public event Action? Open; public event Action<string>? Lost;
    /// the friend's side: where Moonlight finds the host's doors, this PC only (a test: another of its own addresses, for two friends on one PC)
    public static readonly IPAddress Door = IPAddress.TryParse(Environment.GetEnvironmentVariable("OASIS_TEST_NEAR"), out var near) && IPAddress.IsLoopback(near) ? near : IPAddress.Loopback;
    /// a word from the friend's side ("ready", "bye")
    public event Action<string>? Word;
    public bool IsOpen => best != null;
    /// the way there and back, ms
    public int Ping => best is { } b && paths.TryGetValue(b, out var p) ? (int)p.Rtt : 0;
    /// the quickest it has been so far, ms (Ping also has this PC's own hiccups in it)
    public double Least => best is { } b && paths.TryGetValue(b, out var p) ? p.Least : 0;
    public long In, Out;
    /// the friend's picture is asked for (host: Moonlight on the other side is up)
    public DateTime Streaming = DateTime.MinValue;
    static void Log(string m) => Ui.Log("friend way: " + m);

    sealed class Path_ { public double Rtt = 9999, Least = 9999; public DateTime Heard = DateTime.MinValue; }
    readonly Dictionary<IPEndPoint, Path_> paths = new(); readonly object gate = new(); volatile IPEndPoint? best;
    AesGcm? seal, open; readonly object sealGate = new(); long sent; long seenTop = -1; readonly ulong[] seenBits = new ulong[32];
    volatile bool closed; bool told, lost; DateTime started;

    /// shift: other ports on the friend's side (a test with both sides on one PC)
    /// udp: this one port and no other. host: the one the emulator listens on here; friend: the one their emulator calls, on their own PC
    /// web: a web port of this PC's (host: something listens on it; friend: it is opened for theirs), and one UDP port on each side that both
    /// emulators talk to (Peer, made here): what is sent to it on one PC comes out of it on the other
    /// tcp: these ports and nothing else, all of them lines that lose nothing (PSP, PspPlay.cs; DS, DsPlay.cs)
    /// packed: of those, the ones whose words are packed on the way (PlayStation 2: 148 MB at every start, 12 packed), with more of them on the way at once
    public FriendTunnel(bool host, int shift = 0, int udp = 0, int web = 0, int[]? tcp = null, int[]? packed = null)
    {
        Packed = packed ?? Array.Empty<int>();
        if (tcp != null) { Udp = Array.Empty<int>(); Tcp = tcp; }
        if (udp > 0) { Udp = new[] { udp }; Tcp = Array.Empty<int>(); }
        if (web > 0)
        {
            Udp = new[] { 0 }; Tcp = new[] { web }; var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveBufferSize = 4 << 20, SendBufferSize = 4 << 20 }; Quiet(s);
            // (at this PC's own address in its network: the emulator's doors are there, and from there Windows does not reach 127.0.0.1. Only
            // what comes from this PC itself is taken: Here)
            s.Bind(new IPEndPoint(Own(false).FirstOrDefault() ?? throw new Exception("no address on this PC"), 0)); Peer = (IPEndPoint)s.LocalEndPoint!; local.Add(s);
        }
        this.host = host; this.shift = shift; PublicKey = Convert.ToBase64String(mine.PublicKey.ExportSubjectPublicKeyInfo());
        try { sock = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp) { DualMode = true }; sock.Bind(new IPEndPoint(IPAddress.IPv6Any, 0)); }
        catch { sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); sock.Bind(new IPEndPoint(IPAddress.Any, 0)); }   // (a PC with IPv6 turned off)
        sock.ReceiveBufferSize = sock.SendBufferSize = 4 << 20; Quiet(sock);
    }
    /// (Windows tells a UDP socket "nobody there" as an error on its next read: not wanted here)
    /// where the emulator on this PC talks to the friend's (null: not this kind)
    public readonly IPEndPoint? Peer; long localAt;
    /// how many packets came from the emulator here, and from the friend's
    public int FromHereNo, FromThereNo;
    /// so many seconds without a word from the friend's PC and the way is lost
    public double Patience = 12;
    internal static void Quiet(Socket s) { if (OperatingSystem.IsWindows()) try { s.IOControl(-1744830452, new byte[4], null); } catch { } }

    // ---------------- where this PC is
    /// asks for this PC's own addresses (up to 2.5 s). strict: the router gives every place another door, so a friend may not find it
    public async Task<bool> Look()
    {
        int port = ((IPEndPoint)sock.LocalEndPoint!).Port; bool strict = false;
        foreach (var a in Own(sock.AddressFamily == AddressFamily.InterNetworkV6)) Addresses.Add(new IPEndPoint(a, port).ToString());
        try
        {
            var stun = (await Dns.GetHostAddressesAsync("stun.cloudflare.com").WaitAsync(TimeSpan.FromSeconds(3))).First(a => a.AddressFamily == AddressFamily.InterNetwork);
            var a1 = await Stun(new IPEndPoint(stun, 3478)); var a2 = await Stun(new IPEndPoint(stun, 53));   // (the same server through another door)
            foreach (var x in new[] { a1, a2 }) if (x != null && !Addresses.Contains(x.ToString())) Addresses.Add(x.ToString());
            strict = a1 != null && a2 != null && a1.Port != a2.Port; Seen = a1 != null;
            Log($"addresses: {Addresses.Count}, from outside: {(a1 == null ? "no answer" : strict ? "another door for every place" : "one door")}");
        }
        catch (Exception e) { Log("stun: " + e.Message); }
        return strict;
    }
    /// a STUN server answered: this PC reaches the internet with UDP
    public bool Seen;
    static HashSet<IPAddress> here = new(); static long hereAt = -10000;
    static bool Here(IPAddress a) { if (here.Contains(a)) return true; if (Environment.TickCount64 - hereAt < 1000) return false; here = Own(false).ToHashSet(); hereAt = Environment.TickCount64; return here.Contains(a); }
    /// (the network with a way out first)
    static IEnumerable<IPAddress> Own(bool six)
    {
        static bool Out(NetworkInterface n) { try { return n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)); } catch { return false; } }
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces().OrderByDescending(Out))
        {
            if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            foreach (var u in n.GetIPProperties().UnicastAddresses)
            {
                var a = u.Address; if (a.AddressFamily == AddressFamily.InterNetwork) { var b = a.GetAddressBytes(); if (b[0] == 169 && b[1] == 254) continue; yield return a; }
                else if (six && !a.IsIPv6LinkLocal && !a.IsIPv6SiteLocal && !a.IsIPv6Multicast && !IPAddress.IsLoopback(a)) yield return a;
            }
        }
    }
    /// this PC's address on the network the friend's PC is on too: one that answered there itself. null: none did (another home, or it is not found yet)
    public string? Near()
    {
        List<IPAddress> l; lock (gate) l = paths.Where(p => (DateTime.UtcNow - p.Value.Heard).TotalSeconds < 5).Select(p => p.Key.Address.IsIPv4MappedToIPv6 ? p.Key.Address.MapToIPv4() : p.Key.Address).Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToList();
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            foreach (var u in n.GetIPProperties().UnicastAddresses)
            {
                if (u.Address.AddressFamily != AddressFamily.InterNetwork || u.PrefixLength is < 8 or > 30) continue; uint mask = uint.MaxValue << (32 - u.PrefixLength); uint At(IPAddress a) => BinaryPrimitives.ReadUInt32BigEndian(a.GetAddressBytes()) & mask;
                if (l.Any(a => At(a) == At(u.Address))) return u.Address.ToString();
            }
        }
        return null;
    }
    async Task<IPEndPoint?> Stun(IPEndPoint to)
    {
        var q = new byte[20]; q[1] = 1; BinaryPrimitives.WriteUInt32BigEndian(q.AsSpan(4), 0x2112A442); RandomNumberGenerator.Fill(q.AsSpan(8)); var buf = new byte[600];
        for (int t = 0; t < 4; t++)
        {
            try { await sock.SendToAsync(q, SocketFlags.None, For(to)); } catch { return null; }
            using var stop = new CancellationTokenSource(400);
            try
            {
                while (true)
                {
                    var r = await sock.ReceiveFromAsync(buf, SocketFlags.None, new IPEndPoint(sock.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0), stop.Token);
                    if (r.ReceivedBytes < 20 || buf[0] != 1 || buf[1] != 1 || !buf.AsSpan(8, 12).SequenceEqual(q.AsSpan(8))) continue;
                    for (int i = 20; i + 4 <= r.ReceivedBytes;)
                    {
                        int kind = buf[i] << 8 | buf[i + 1], len = buf[i + 2] << 8 | buf[i + 3];
                        if (kind == 0x20 && len >= 8 && buf[i + 5] == 1) { var a = new byte[4]; for (int k = 0; k < 4; k++) a[k] = (byte)(buf[i + 8 + k] ^ q[4 + k]); return new IPEndPoint(new IPAddress(a), (buf[i + 6] << 8 | buf[i + 7]) ^ 0x2112); }
                        i += 4 + (len + 3 & ~3);
                    }
                }
            }
            catch (OperationCanceledException) { } catch { }
        }
        return null;
    }
    IPEndPoint For(IPEndPoint e) => sock.AddressFamily == AddressFamily.InterNetworkV6 && e.AddressFamily == AddressFamily.InterNetwork ? new IPEndPoint(e.Address.MapToIPv6(), e.Port) : e;

    // ---------------- meeting
    /// the friend's key and addresses (from the friends service): both sides start sending. secret: the invite's own number, mixed into the keys
    public void Meet(string key, IEnumerable<string> addresses, string secret)
    {
        using var other = ECDiffieHellman.Create(); other.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _);
        var k = mine.DeriveKeyFromHash(other.PublicKey, HashAlgorithmName.SHA256);
        byte[] Part(string what) => HKDF.DeriveKey(HashAlgorithmName.SHA256, k, 32, Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes("oasis-play " + what));
        var (h, f) = (Part("host"), Part("friend")); seal = new AesGcm(host ? h : f, 16); open = new AesGcm(host ? f : h, 16);
        foreach (var a in addresses.Take(12)) if (IPEndPoint.TryParse(a, out var e) && e.Port > 0 && !IPAddress.IsLoopback(e.Address) && (sock.AddressFamily == AddressFamily.InterNetworkV6 || e.AddressFamily == AddressFamily.InterNetwork)) lock (gate) paths[For(e)] = new Path_();
        started = DateTime.UtcNow; Log($"meeting, {paths.Count} addresses");
        Thread T(Action a, string n) { var t = new Thread(() => { try { a(); } catch (Exception e) { if (!closed) Log(n + ": " + e.Message); } }) { IsBackground = true, Name = "friend-" + n, Priority = ThreadPriority.AboveNormal }; t.Start(); return t; }
        if (Peer != null) { }
        else if (host) foreach (var p in Udp) { var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveBufferSize = 4 << 20, SendBufferSize = 4 << 20 }; Quiet(s); s.Bind(new IPEndPoint(IPAddress.Loopback, 0)); s.Connect(IPAddress.Loopback, p); local.Add(s); }
        else
        {
            foreach (var p in Udp) { var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveBufferSize = 4 << 20, SendBufferSize = 4 << 20 }; Quiet(s); s.Bind(new IPEndPoint(Door, p + shift)); local.Add(s); }
        }
        if (!host)
        {
            foreach (var p in Tcp) { var l = new TcpListener(Door, p + shift); l.Start(); listeners.Add(l); int no = Array.IndexOf(Tcp, p); T(() => Accept(l, no), "tcp"); }
        }
        for (int i = 0; i < local.Count; i++) { int no = i; T(() => FromHere(no), "udp" + no); }
        T(FromFriend, "in"); T(Beat, "beat");
    }
    void Beat()
    {
        var lastPing = DateTime.MinValue;
        while (!closed)
        {
            var now = DateTime.UtcNow; bool up = best != null;
            // every address ten times a second until one answers, then once a second the ones that did
            if ((now - lastPing).TotalMilliseconds >= (up ? 1000 : 100))
            {
                lastPing = now; List<IPEndPoint> to; lock (gate) to = paths.Where(p => !up || (now - started).TotalSeconds < 6 || p.Value.Heard != DateTime.MinValue).Select(p => p.Key).ToList();
                var m = new byte[9]; m[0] = 1; BinaryPrimitives.WriteInt64LittleEndian(m.AsSpan(1), System.Diagnostics.Stopwatch.GetTimestamp()); foreach (var e in to) Send(m, m.Length, e);
            }
            if (up)
            {
                IPEndPoint? next; double quiet; lock (gate)
                {
                    var live = paths.Where(p => (now - p.Value.Heard).TotalSeconds < 3.5).OrderBy(p => p.Value.Rtt).ToList();
                    next = live.Count == 0 ? null : live.Any(p => p.Key.Equals(best)) && live[0].Value.Rtt > paths[best!].Rtt - 8 ? best : live[0].Key;   // (another way only when it is clearly quicker)
                    quiet = (now - paths.Values.Max(p => p.Heard)).TotalSeconds;
                }
                if (next != null && !next.Equals(best)) { best = next; Log("another way is quicker"); }
                if (quiet > Patience) Gone("quiet");
            }
            else if ((now - started).TotalSeconds > 20) Gone("nopath");
            Again(); Thread.Sleep(20);
        }
    }
    void Gone(string why) { if (lost || closed) return; lost = true; Log("lost: " + why); Lost?.Invoke(why); }

    // ---------------- packets: [8 the number][sealed: 1 kind, the rest][16 the seal]
    /// (a test: a friend this many ms away)
    static readonly int Lag = int.TryParse(Environment.GetEnvironmentVariable("OASIS_FRIEND_LAG"), out var l) ? l : 0;
    System.Collections.Concurrent.BlockingCollection<(long at, byte[] pk, IPEndPoint to)>? later;
    void Later(byte[] pk, IPEndPoint to)
    {
        lock (sealGate) if (later == null)
        {
            var q = later = new(); new Thread(() =>
            {
                foreach (var x in q.GetConsumingEnumerable())
                {
                    while (System.Diagnostics.Stopwatch.GetTimestamp() < x.at) { if (x.at - System.Diagnostics.Stopwatch.GetTimestamp() > System.Diagnostics.Stopwatch.Frequency / 400) Thread.Sleep(1); else Thread.Yield(); }
                    try { sock.SendTo(x.pk, SocketFlags.None, x.to); } catch { }
                }
            }) { IsBackground = true }.Start();
        }
        later.Add((System.Diagnostics.Stopwatch.GetTimestamp() + Lag * System.Diagnostics.Stopwatch.Frequency / 1000, pk, to));
    }
    /// (a test: this part of the packets does not arrive)
    internal double Lose;
    void Send(byte[] m, int n, IPEndPoint? to = null)
    {
        to ??= best; if (to == null || seal == null || closed) return;
        Span<byte> pk = stackalloc byte[n + 24]; Span<byte> no = stackalloc byte[12]; no.Clear();
        lock (sealGate)
        {
            if (closed) return; BinaryPrimitives.WriteInt64LittleEndian(no[4..], ++sent); no[4..].CopyTo(pk);
            seal.Encrypt(no, m.AsSpan(0, n), pk.Slice(8, n), pk.Slice(8 + n, 16));
        }
        if (Lose > 0 && Random.Shared.NextDouble() < Lose) return;
        if (Lag > 0) { Later(pk.ToArray(), to); return; }
        try { sock.SendTo(pk, SocketFlags.None, to); Out += pk.Length; } catch (SocketException) { } catch (ObjectDisposedException) { }
    }
    bool Fresh(long no)
    {
        // (the last 2048 numbers are remembered: a packet copied by somebody on the way and sent again counts for nothing)
        if (no <= seenTop - 2048 || no < 0) return false;
        if (no > seenTop) { for (long i = Math.Max(seenTop + 1, no - 2047); i <= no; i++) seenBits[i / 64 % 32] &= ~(1UL << (int)(i % 64)); seenTop = no; }
        ref var w = ref seenBits[no / 64 % 32]; ulong b = 1UL << (int)(no % 64); if ((w & b) != 0) return false; w |= b; return true;
    }
    void FromFriend()
    {
        var buf = new byte[4096]; var m = new byte[4096]; var no = new byte[12]; EndPoint any = new IPEndPoint(sock.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
        while (!closed)
        {
            int n; EndPoint from = any; try { n = sock.ReceiveFrom(buf, ref from); } catch (SocketException) { if (closed) return; continue; } catch (ObjectDisposedException) { return; }
            if (n < 25) continue; int len = n - 24; Buffer.BlockCopy(buf, 0, no, 4, 8);
            try { open!.Decrypt(no, buf.AsSpan(8, len), buf.AsSpan(8 + len, 16), m.AsSpan(0, len)); } catch (CryptographicException) { continue; }
            if (!Fresh(BinaryPrimitives.ReadInt64LittleEndian(no.AsSpan(4)))) continue;
            In += n; var e = (IPEndPoint)from; Path_ p; lock (gate) { if (!paths.TryGetValue(e, out p!)) { if (paths.Count > 40) continue; paths[e] = p = new Path_(); } p.Heard = DateTime.UtcNow; }
            switch (m[0])
            {
                case 1: { var a = new byte[len]; Buffer.BlockCopy(m, 0, a, 0, len); a[0] = 2; Send(a, len, e); break; }
                case 2 when len == 9:
                {
                    double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - BinaryPrimitives.ReadInt64LittleEndian(m.AsSpan(1))) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    if (ms is < 0 or > 5000) break; lock (gate) p.Rtt = p.Rtt > 5000 ? ms : p.Rtt * 0.8 + ms * 0.2; p.Least = Math.Min(p.Least, ms);
                    if (!told) { told = true; best = e; Log($"open, {ms:0} ms, {(Near(e.Address) ? "the same network" : "over the internet")}"); Open?.Invoke(); }
                    break;
                }
                case 3 when len > 2 && m[1] < local.Count:
                    FromThereNo++;
                    if (host && Peer == null) { if (m[1] == 0 && Streaming == DateTime.MinValue) Streaming = DateTime.UtcNow; try { local[m[1]].Send(m, 2, len - 2, SocketFlags.None); } catch (SocketException) { } }
                    else if (localTo[m[1]] is { } back) try { local[m[1]].SendTo(m, 2, len - 2, SocketFlags.None, back); } catch (SocketException) { }
                    break;
                // [9][a friend's place][...]: between two friends, through the host: here it goes on to the other one (To), or comes out at the port that stands for them
                case 9 when len > 2: if (host) Across?.Invoke(m[1], m, len); else if (sides.TryGetValue(m[1], out var sd) && sd.To is { } st) try { sd.S.SendTo(m, 2, len - 2, SocketFlags.None, st); } catch (SocketException) { } break;
                case 5 when len >= 10: Data(m, len); break;
                case 6 when len == 9: Acked(BinaryPrimitives.ReadInt32LittleEndian(m.AsSpan(1)), BinaryPrimitives.ReadInt32LittleEndian(m.AsSpan(5))); break;
                // [10][a packet of a console's network]
                case 10 when len > 1: Frame?.Invoke(m, 1, len - 1); break;
                case 8: { var w = Encoding.UTF8.GetString(m, 1, len - 1); Word?.Invoke(w); break; }
            }
        }
    }
    /// Xbox (XboxPlay.cs): whole packets of the consoles' network, in no port: (bytes, from where, how many)
    public Action<byte[], int, int>? Frame;
    public void SendFrame(byte[] b, int at, int n) { var m = new byte[n + 1]; m[0] = 10; Buffer.BlockCopy(b, at, m, 1, n); Send(m, m.Length); }
    /// Nintendo 64 with three or four: the emulators all talk to each other, friends too. host: a packet of this friend's for the one in that place
    public Action<int, byte[], int>? Across;
    /// host: what the friend in place "from" said to this one (m: as it came, with its two first bytes)
    public void Pass(int from, byte[] m, int n) { var b = new byte[n]; Buffer.BlockCopy(m, 0, b, 0, n); b[0] = 9; b[1] = (byte)from; Send(b, n); }
    sealed class SideOf { public Socket S = null!; public volatile EndPoint? To; public long At; }
    readonly System.Collections.Concurrent.ConcurrentDictionary<int, SideOf> sides = new();
    /// a friend: the port on this PC that stands for the friend in that place (as Peer does for the host)
    public IPEndPoint Side(int seat)
    {
        var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveBufferSize = 4 << 20, SendBufferSize = 4 << 20 }; Quiet(s); s.Bind(new IPEndPoint(Peer!.Address, 0)); var d = sides[seat] = new SideOf { S = s };
        new Thread(() =>
        {
            var buf = new byte[4096]; buf[0] = 9; buf[1] = (byte)seat; EndPoint any = new IPEndPoint(IPAddress.Loopback, 0);
            while (!closed)
                try
                {
                    var from = any; int n = s.ReceiveFrom(buf, 2, buf.Length - 2, SocketFlags.None, ref from); if (!Here(((IPEndPoint)from).Address)) continue;
                    if (d.To is { } had && !had.Equals(from) && Environment.TickCount64 - d.At < 2500) continue; d.To = from; d.At = Environment.TickCount64; if (n > 0) Send(buf, n + 2);
                }
                catch (SocketException) { if (closed) return; } catch (ObjectDisposedException) { return; }
        }) { IsBackground = true, Name = "friend-side", Priority = ThreadPriority.AboveNormal }.Start();
        return (IPEndPoint)s.LocalEndPoint!;
    }
    static bool Near(IPAddress a) { if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); var b = a.GetAddressBytes(); return b.Length == 4 && (b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and < 32); }
    /// a word to the friend's side (it may be lost: say it more than once)
    public void Tell(string w) { var b = Encoding.UTF8.GetBytes(w); var m = new byte[b.Length + 1]; m[0] = 8; b.CopyTo(m, 1); Send(m, m.Length); }

    // ---------------- the picture, the sound and the controller (UDP)
    readonly List<Socket> local = new(); readonly EndPoint?[] localTo = new EndPoint?[3]; readonly List<TcpListener> listeners = new();
    void FromHere(int no)
    {
        var s = local[no]; var buf = new byte[4096]; buf[0] = 3; buf[1] = (byte)no; EndPoint any = new IPEndPoint(IPAddress.Loopback, 0);
        while (!closed)
        {
            try
            {
                int n;
                if (host && Peer == null) n = s.Receive(buf, 2, buf.Length - 2, SocketFlags.None);
                else
                {
                    var from = any; n = s.ReceiveFrom(buf, 2, buf.Length - 2, SocketFlags.None, ref from);
                    // (Peer: the emulator may try from several doors of its own; the first one is answered, and another only when that one is silent)
                    if (Peer != null && !Here(((IPEndPoint)from).Address)) continue;
                    if (Peer != null && localTo[no] is { } had && !had.Equals(from) && Environment.TickCount64 - localAt < 2500) continue;
                    localTo[no] = from; localAt = Environment.TickCount64; FromHereNo++;
                }
                if (n > 0) Send(buf, n + 2);
            }
            catch (SocketException) { if (closed) return; } catch (ObjectDisposedException) { return; }
        }
    }

    // ---------------- the web requests (TCP): pieces with a number, sent again until the other side has them. [5][4 which][1 port][4 number][data; none: the end]
    const int Piece = 1000, Ahead = 64, Far = 512; readonly int[] Packed;
    sealed class Flow
    {
        /// how many pieces may be on the way: always Ahead, or (packed) more while all goes well and half as many when one was lost
        public double Room = Ahead; public bool Packed; public long Less;
        public int Id, Next, Want; public byte Port; public TcpClient? Client; public NetworkStream? To; public bool Ended, Done; public DateTime Touched = DateTime.UtcNow;
        public readonly SortedDictionary<int, (byte[] m, long at, int tries)> Out = new(); public readonly SortedDictionary<int, byte[]> Early = new();
        public readonly System.Collections.Concurrent.BlockingCollection<byte[]> Write = new();
    }
    readonly Dictionary<int, Flow> flows = new(); int flowNo;
    void Accept(TcpListener l, int port)
    {
        while (!closed)
        {
            TcpClient c; try { c = l.AcceptTcpClient(); } catch { return; }
            c.NoDelay = true; var f = new Flow { Id = Interlocked.Increment(ref flowNo), Port = (byte)port, Client = c, To = c.GetStream(), Packed = Packed.Contains(Tcp[port]) }; lock (flows) flows[f.Id] = f; Run(f);
        }
    }
    void Run(Flow f)
    {
        void Go(Action a) => new Thread(() => { try { a(); } catch { } }) { IsBackground = true, Name = "friend-web" }.Start();
        if (f.Packed) { Go(() => PackIn(f)); Go(() => PackOut(f)); return; }
        Go(() =>
        {
            var b = new byte[Piece];
            while (!closed) { int n; try { n = f.To!.Read(b, 0, b.Length); } catch { n = 0; } Put(f, b.AsSpan(0, Math.Max(0, n))); if (n <= 0) { lock (f) { f.Ended = true; Finish(f); } return; } }
        });
        Go(() => { foreach (var d in f.Write.GetConsumingEnumerable()) { if (d.Length == 0) { try { f.Client!.Client.Shutdown(SocketShutdown.Send); } catch { } return; } try { f.To!.Write(d); } catch { } } });
    }
    // ---- packed: one stream each way for the whole line, and what was read here is all there at once on the other side (a flush after every read)
    void PackIn(Flow f)
    {
        var b = new byte[64 << 10]; using var o = new Pieces(this, f);
        using (var z = new System.IO.Compression.DeflateStream(o, System.IO.Compression.CompressionLevel.Fastest, true)) while (!closed && !f.Done) { int n; try { n = f.To!.Read(b, 0, b.Length); } catch { n = 0; } if (n <= 0) break; z.Write(b, 0, n); z.Flush(); o.Flush(); }
        o.Flush(); Put(f, default); lock (f) { f.Ended = true; Finish(f); }
    }
    void PackOut(Flow f)
    {
        var b = new byte[64 << 10]; using var z = new System.IO.Compression.DeflateStream(new Queue(f.Write), System.IO.Compression.CompressionMode.Decompress); bool gone = false;
        try { for (int n; (n = z.Read(b, 0, b.Length)) > 0;) f.To!.Write(b, 0, n); } catch (Exception e) { gone = true; if (e is InvalidDataException) Log("packed: " + e.Message); }
        try { f.Client!.Client.Shutdown(SocketShutdown.Send); } catch { }
        if (gone) foreach (var _ in f.Write.GetConsumingEnumerable()) { }   // (the program here is gone: what still comes is thrown away)
    }
    /// what the packer writes, in pieces for the way
    sealed class Pieces(FriendTunnel t, Flow f) : Stream
    {
        readonly byte[] b = new byte[Piece]; int n;
        public override void Write(ReadOnlySpan<byte> d) { while (d.Length > 0) { int k = Math.Min(d.Length, Piece - n); d[..k].CopyTo(b.AsSpan(n)); n += k; d = d[k..]; if (n == Piece) Flush(); } }
        public override void Write(byte[] d, int at, int c) => Write(d.AsSpan(at, c));
        public override void Flush() { if (n == 0) return; int k = n; n = 0; t.Put(f, b.AsSpan(0, k)); }
        public override bool CanRead => false; public override bool CanSeek => false; public override bool CanWrite => true; public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] d, int at, int c) => throw new NotSupportedException(); public override long Seek(long o, SeekOrigin w) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException();
    }
    /// the pieces that came, for the unpacker; an empty one, or no more: the end
    sealed class Queue(System.Collections.Concurrent.BlockingCollection<byte[]> q) : Stream
    {
        byte[] now = Array.Empty<byte>(); int at; bool end;
        public override int Read(Span<byte> d)
        {
            if (at == now.Length) { if (end || !q.TryTake(out var x, Timeout.Infinite) || x.Length == 0) { end = true; return 0; } now = x; at = 0; }
            int k = Math.Min(d.Length, now.Length - at); now.AsSpan(at, k).CopyTo(d); at += k; return k;
        }
        public override int Read(byte[] d, int o, int c) => Read(d.AsSpan(o, c));
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false; public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { } public override void Write(byte[] d, int o, int c) => throw new NotSupportedException(); public override long Seek(long o, SeekOrigin w) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException();
    }
    void Put(Flow f, ReadOnlySpan<byte> d)
    {
        var m = new byte[10 + d.Length]; m[0] = 5; BinaryPrimitives.WriteInt32LittleEndian(m.AsSpan(1), f.Id); m[5] = f.Port; d.CopyTo(m.AsSpan(10));
        lock (f)
        {
            while (f.Out.Count >= f.Room && !closed && !f.Done) Monitor.Wait(f, 200);
            if (closed || f.Done) return; BinaryPrimitives.WriteInt32LittleEndian(m.AsSpan(6), f.Next); f.Out[f.Next++] = (m, Environment.TickCount64, 1);
        }
        Send(m, m.Length);
    }
    void Data(byte[] m, int len)
    {
        int id = BinaryPrimitives.ReadInt32LittleEndian(m.AsSpan(1)), no = BinaryPrimitives.ReadInt32LittleEndian(m.AsSpan(6)); Flow? f; bool fresh = false;
        lock (flows)
            if (!flows.TryGetValue(id, out f))
            {
                if (!host || m[5] >= Tcp.Length || flows.Count > 400) return;   // (only the friend's side opens one)
                f = flows[id] = new Flow { Id = id, Port = m[5], Packed = Packed.Contains(Tcp[m[5]]) }; fresh = true;
            }
        if (fresh) new Thread(() =>
        {
            try { var c = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true }; c.Connect(IPAddress.Loopback, Tcp[f.Port]); f.Client = c; f.To = c.GetStream(); Run(f); }
            catch (Exception e) { Log("web: " + e.Message); Put(f, default); lock (f) { f.Ended = true; f.Want = int.MaxValue; Finish(f); } }
        }) { IsBackground = true, Name = "friend-web" }.Start();
        int want;
        lock (f)
        {
            f.Touched = DateTime.UtcNow;
            if (no >= f.Want && no < f.Want + (f.Packed ? 2 * Far : 4 * Ahead) && !f.Done && f.Want != int.MaxValue)
            {
                f.Early[no] = m.AsSpan(10, len - 10).ToArray();
                while (f.Early.Remove(f.Want, out var d)) { f.Write.Add(d); if (d.Length == 0) { f.Want = int.MaxValue; f.Early.Clear(); Finish(f); break; } f.Want++; }
            }
            want = f.Want;
        }
        var a = new byte[9]; a[0] = 6; BinaryPrimitives.WriteInt32LittleEndian(a.AsSpan(1), id); BinaryPrimitives.WriteInt32LittleEndian(a.AsSpan(5), want); Send(a, 9);
    }
    void Acked(int id, int want)
    {
        Flow? f; lock (flows) flows.TryGetValue(id, out f); if (f == null) return;
        lock (f) { int got = 0; foreach (var k in f.Out.Keys.TakeWhile(k => k < want).ToList()) { f.Out.Remove(k); got++; } if (f.Packed && got > 0) f.Room = Math.Min(Far, f.Room + (f.Less == 0 ? got : (double)got * 4 / f.Room)); f.Touched = DateTime.UtcNow; Monitor.PulseAll(f); Finish(f); }
    }
    /// both ends said the end and everything arrived: closed (kept a while, to answer a piece that comes again)
    static void Finish(Flow f)
    {
        if (f.Done || !f.Ended || f.Want != int.MaxValue || f.Out.Count > 0) return; f.Done = true; f.Write.CompleteAdding(); var c = f.Client; _ = Task.Delay(1500).ContinueWith(_ => { try { c?.Dispose(); } catch { } });
    }
    void Again()
    {
        if (best == null) return; List<Flow> l; var now = DateTime.UtcNow;
        lock (flows) { foreach (var k in flows.Where(x => x.Value.Done && (now - x.Value.Touched).TotalSeconds > 20).Select(x => x.Key).ToList()) flows.Remove(k); l = flows.Values.Where(f => !f.Done).ToList(); }
        long t = Environment.TickCount64; int wait = Math.Clamp(Ping * 2 + 40, 80, 1000); var send = new List<byte[]>();
        foreach (var f in l) lock (f)
            foreach (var (k, o) in f.Out.Take(16).ToList())
                if (t - o.at > wait * Math.Min(o.tries, 5)) { if (o.tries > 60) { f.Done = true; try { f.Write.CompleteAdding(); f.Client?.Dispose(); } catch { } break; } f.Out[k] = (o.m, t, o.tries + 1); send.Add(o.m); if (f.Packed && t - f.Less > wait) { f.Less = t; f.Room = Math.Max(Ahead, f.Room / 2); } }
        foreach (var m in send) Send(m, m.Length);
    }

    public void Dispose()
    {
        if (closed) return; for (int i = 0; i < 3 && best != null; i++) Tell("bye");
        closed = true; foreach (var l in listeners) try { l.Stop(); } catch { } foreach (var s in local.Concat(sides.Values.Select(x => x.S)).ToList()) try { s.Dispose(); } catch { }
        List<Flow> all; lock (flows) all = flows.Values.ToList(); foreach (var f in all) { try { f.Client?.Dispose(); } catch { } try { f.Write.CompleteAdding(); } catch { } }
        try { sock.Dispose(); } catch { } if (told) Log($"closed: {Out >> 10} KB out, {In >> 10} KB in");
    }

    /// oasis-play tunnel-test [loss %]: both sides in this program: they meet through the real STUN answers and this PC's own addresses, 3 MB
    /// of web go each way and come back the same, and the picture's packets arrive
    public static int Test(string[] a)
    {
        int bad = 0; void Ok(string w, bool ok, string more = "") { Console.WriteLine((ok ? "OK    " : "BAD   ") + w + (more != "" ? "  " + more : "")); if (!ok) bad++; }
        using var h = new FriendTunnel(true); using var f = new FriendTunnel(false, 200); var sw = System.Diagnostics.Stopwatch.StartNew();
        var strict = Task.WhenAll(h.Look(), f.Look()).Result; Console.WriteLine($"looked in {sw.ElapsedMilliseconds} ms; outside seen: {h.Seen}; strict: {strict[0]}");
        var up = new CountdownEvent(2); h.Open += () => up.Signal(); f.Open += () => up.Signal();
        // Sunshine's part made up: the web port answers with what it was sent, backwards; the picture's port sends 2000 packets once asked
        var web = new TcpListener(IPAddress.Loopback, Base - 5); web.Start(); _ = Task.Run(() => { while (true) { var c = web.AcceptTcpClient(); new Thread(() => { using (c) { var s = c.GetStream(); var all = new MemoryStream(); s.CopyTo(all); var b = all.ToArray(); Array.Reverse(b); s.Write(b); c.Client.Shutdown(SocketShutdown.Send); Thread.Sleep(300); } }).Start(); } });
        var pic = new UdpClient(new IPEndPoint(IPAddress.Loopback, Base + 9)); _ = Task.Run(() => { IPEndPoint? to = null; pic.Receive(ref to); for (int i = 0; i < 2000; i++) { var p = new byte[1100]; BitConverter.GetBytes(i).CopyTo(p, 0); pic.Send(p, p.Length, to); if (i % 10 == 0) Thread.Sleep(1); } });
        sw.Restart(); h.Meet(f.PublicKey, f.Addresses, "t1"); f.Meet(h.PublicKey, h.Addresses, "t1"); Ok("the two sides met", up.Wait(8000), $"{sw.ElapsedMilliseconds} ms, there and back {h.Ping} ms"); if (bad > 0) return bad;
        var rnd = new byte[3 << 20]; new Random(5).NextBytes(rnd); int port = Base - 5 + 200;
        sw.Restart(); var ok3 = Task.WhenAll(Enumerable.Range(0, 3).Select(i => Task.Run(() => { using var c = new TcpClient(); c.Connect(IPAddress.Loopback, port); var s = c.GetStream(); s.ReadTimeout = 20000; new Thread(() => { s.Write(rnd); c.Client.Shutdown(SocketShutdown.Send); }).Start(); var got = new MemoryStream(); s.CopyTo(got); var b = got.ToArray(); Array.Reverse(b); return b.AsSpan().SequenceEqual(rnd); }))).Result;
        Ok("three web requests of 3 MB came back the same", ok3.All(x => x), $"{sw.ElapsedMilliseconds} ms");
        var got2 = new HashSet<int>(); using var me = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)); me.Client.ReceiveTimeout = 1500; IPEndPoint? fr = null; me.Send(new byte[] { 1 }, 1, new IPEndPoint(IPAddress.Loopback, Base + 9 + 200)); try { while (got2.Count < 2000) got2.Add(BitConverter.ToInt32(me.Receive(ref fr))); } catch { }
        Ok("the picture's packets arrive", got2.Count > 1960, $"{got2.Count} of 2000");
        string word = ""; f.Word += w => word = w; h.Tell("ready"); Thread.Sleep(200); Ok("a word arrives", word == "ready");
        // somebody else on the way: not the friend's key, and an old packet once more
        using (var x = new UdpClient()) { x.Send(new byte[60], 60, new IPEndPoint(IPAddress.Loopback, ((IPEndPoint)h.sock.LocalEndPoint!).Port)); }
        Ok("a number seen before counts for nothing", h.Fresh(h.seenTop + 5) && !h.Fresh(h.seenTop) && !h.Fresh(h.seenTop - 4000));
        bool gone = false; h.Word += w => gone |= w == "bye"; f.Dispose(); Thread.Sleep(300); Ok("the other side leaving is told", gone); web.Stop();
        // a line whose words are packed: much that packs well one way (a state) and small words the other, at once, some packets lost
        {
            var pd = new TcpListener(IPAddress.Loopback, 0); pd.Start(); int pp = ((IPEndPoint)pd.LocalEndpoint).Port; using var ph = new FriendTunnel(true, tcp: new[] { pp }, packed: new[] { pp }); using var pf = new FriendTunnel(false, 300, tcp: new[] { pp }, packed: new[] { pp }); Task.WaitAll(ph.Look(), pf.Look());
            var both = new CountdownEvent(2); ph.Open += () => both.Signal(); pf.Open += () => both.Signal(); ph.Meet(pf.PublicKey, pf.Addresses, "p"); pf.Meet(ph.PublicKey, ph.Addresses, "p"); Ok("the two sides met, packed", both.Wait(8000)); if (bad > 0) return bad; ph.Lose = pf.Lose = 0.02;
            var big = new byte[40 << 20]; var rn = new Random(8); for (int i = 0; i < big.Length; i += 16) if (rn.Next(12) == 0) rn.NextBytes(big.AsSpan(i, 16)); using var c = new TcpClient { NoDelay = true }; c.Connect(IPAddress.Loopback, pp + 300); var cs = c.GetStream(); cs.WriteByte(9); using var hc = pd.AcceptTcpClient(); hc.NoDelay = true; var hs = hc.GetStream(); hs.ReadTimeout = cs.ReadTimeout = 20000; hs.ReadByte();
            sw.Restart(); new Thread(() => { hs.Write(big); }).Start(); int small = 0; var talk = new Thread(() => { try { var w8 = new byte[8]; for (int i = 0; i < 300; i++) { cs.Write(BitConverter.GetBytes((long)i)); hs.ReadExactly(w8); if (BitConverter.ToInt64(w8) == i) small++; } } catch (IOException) { } }); talk.Start();
            var came = new byte[big.Length]; bool whole = true; try { cs.ReadExactly(came); } catch (IOException) { whole = false; } double took = sw.Elapsed.TotalSeconds; talk.Join(20000); Ok("a packed line: 40 MB the same", whole && came.AsSpan().SequenceEqual(big), $"{took:0.0} s, {ph.Out >> 20} MB on the way"); Ok("and 300 small words the other way, each at once", small == 300, $"{small}"); pd.Stop();
        }
        // Nintendo 64 with three: what one friend's emulator says to the other's goes through the host's PC
        {
            using var ha = new FriendTunnel(true, web: 50001); using var hb = new FriendTunnel(true, web: 50001); using var fa = new FriendTunnel(false, 7, web: 50001); using var fb = new FriendTunnel(false, 9, web: 50001); Task.WaitAll(ha.Look(), hb.Look(), fa.Look(), fb.Look());
            var all = new CountdownEvent(4); foreach (var x in new[] { ha, hb, fa, fb }) x.Open += () => all.Signal(); ha.Across = (to, b, n) => { if (to == 3) hb.Pass(2, b, n); }; hb.Across = (to, b, n) => { if (to == 2) ha.Pass(3, b, n); };
            ha.Meet(fa.PublicKey, fa.Addresses, "a"); fa.Meet(ha.PublicKey, ha.Addresses, "a"); hb.Meet(fb.PublicKey, fb.Addresses, "b"); fb.Meet(hb.PublicKey, hb.Addresses, "b"); Ok("the host met two friends", all.Wait(8000)); if (bad > 0) return bad;
            var a3 = fa.Side(3); var b2 = fb.Side(2); using var ea = new UdpClient(new IPEndPoint(a3.Address, 0)); using var eb = new UdpClient(new IPEndPoint(b2.Address, 0)); ea.Client.ReceiveTimeout = eb.Client.ReceiveTimeout = 2000; IPEndPoint? w0 = null;
            eb.Send(new byte[] { 1 }, 1, b2); Thread.Sleep(100); int n1 = 0; for (int i = 0; i < 200; i++) { ea.Send(BitConverter.GetBytes(i), 4, a3); try { if (BitConverter.ToInt32(eb.Receive(ref w0)) == i && w0!.Equals(b2)) n1++; } catch (SocketException) { } }
            Ok("one friend's packets reach the other's emulator", n1 == 200, $"{n1} of 200"); ea.Send(new byte[] { 1 }, 1, a3); eb.Send(new byte[] { 42 }, 1, b2); try { byte[] g; do g = ea.Receive(ref w0); while (g[0] == 1); Ok("and back", g[0] == 42 && w0!.Equals(a3)); } catch (SocketException) { Ok("and back", false); }
        }
        Console.WriteLine(bad == 0 ? "all right" : bad + " BAD"); return bad;
    }
}
