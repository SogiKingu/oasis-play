// An Xbox game with friends, each on their own PC (RoomPlay.cs), Windows and Linux the same: the game's own System Link play, Xbox consoles on
// one network cable. The cable is this program.
//   xemu gives every packet of the console's network to an address and takes them from there (its "UDP tunnel": https://xemu.app/docs/networking/).
// Here that address is this program on the same PC (127.0.0.1), and the tunnel brings the packets to the friends' PCs. xemu's own way joins two
// consoles and no more; on the host's PC this program is a switch between all of them, so up to four play.
//   xemu is the official one, started for this one time with a copy of the player's settings (-config_path) that has the network on. The player's own
// settings are not touched, and each console keeps its own hard disk, with its own saves. In the game one makes a System Link game and the others go in.
//   Two consoles with the same network address never see each other, and two PCs have the same one when an xemu folder was copied from one to the
// other. So each starts with a copy of its own eeprom.bin (all else in it stays: saves are signed with it) that has an address by the player's place.
//   Which games: every one with System Link, by the number in the disc (data/online/xbox-syslink.json, made by data/tools/xbox-syslink.py).
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

/// what xemu is started with. Port: where it listens on this PC; Buffer: this program's port, where it sends
public sealed record XboxRoom(bool Host, int Port, int Buffer, string Out, int Seat = 2) : FriendRoom(Host, Port, Buffer, Out)
{
    public override string Emu => "xemu";
    protected override string More => $"{Seat}";
    static string Dir_ { get { var d = Path.Combine(RoomPlay.Folder, "xbox"); Directory.CreateDirectory(d); return d; } }
    static string Cfg => Path.Combine(Dir_, "xemu.toml");
    /// (after NewConsoles.Prepare: the player's own settings are written, and copied here)
    public override void Prepare(string rom, string pad, string res)
    {
        var own = Setup.EmuDirs.Xemu; var t = File.ReadAllText(Path.Combine(own, "xemu.toml"));
        t = NewConsoles.Set(t, "net", "enable", "true"); t = NewConsoles.Set(t, "net", "backend", "\"udp\""); t = NewConsoles.Set(t, "net.udp", "bind_addr", $"\"127.0.0.1:{Port}\""); t = NewConsoles.Set(t, "net.udp", "remote_addr", $"\"127.0.0.1:{Buffer}\"");
        // (none yet: xemu makes one at its usual place, with an address nobody else has)
        var m = Regex.Match(t, "(?m)^eeprom_path[ \\t]*=[ \\t]*(?:'([^'\r\n]+)'|\"([^\"\r\n]+)\")"); var rom256 = m.Success ? m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value.Replace("\\\\", "\\") : Path.Combine(own, "eeprom.bin");
        if (File.Exists(rom256) && File.ReadAllBytes(rom256) is { Length: 256 } b) { var to = Path.Combine(Dir_, "eeprom.bin"); File.WriteAllBytes(to, Address(b, Seat)); t = NewConsoles.Set(t, "sys.files", "eeprom_path", NewConsoles.Str(to)); }
        File.WriteAllText(Cfg, t, new UTF8Encoding(false));
    }
    /// another network address in it: Microsoft's first three bytes, then the place in the game and two and a half by chance. With the sum over that part put right
    internal static byte[] Address(byte[] b, int seat)
    {
        b = (byte[])b.Clone(); RandomNumberGenerator.Fill(b.AsSpan(0x43, 3)); b[0x40] = 0; b[0x41] = 0x50; b[0x42] = 0xF2; b[0x43] = (byte)(b[0x43] & 0xF0 | seat & 15);
        BitConverter.GetBytes(Sum(b)).CopyTo(b, 0x30); return b;
    }
    /// the console's own sum over the serial number, the address, the online key and the video standard
    internal static uint Sum(byte[] b) { ulong s = 0; for (int i = 0x34; i < 0x60; i += 4) s += BitConverter.ToUInt32(b, i); return ~((uint)(s >> 32) + (uint)s); }
    // "-net nic": the console's network card, as always (any word about the network leaves it out). "-netdev hubport": one more socket on xemu's own
    // hub with nothing in it. Without it the console goes deaf for good the first time a packet comes while its card is not ready, at the start or
    // in the middle of a game (xemu issue 2350, seen in 0.8.141): with it there is always somebody to take a packet, so xemu goes on reading
    public override List<string> Args(string rom, string nick) => NewConsoles.XboxArgs(rom).Concat(new[] { "-config_path", Cfg, "-net", "nic", "-netdev", "hubport,id=oasis,hubid=0" }).ToList();
    public override Dictionary<string, string> Env(string rom) => new();
    public override void Done(string rom) { try { File.WriteAllText(Out + ".gone", ""); } catch (Exception e) { Log(e.Message); } }
}

/// the cable: one end is the xemu on this PC, the others are friends' PCs. A packet for all goes to all, one for a single console only where
/// that console is (its address is known since it spoke). T: what stands for a friend; default: this PC
public sealed class XboxLine<T> : IDisposable where T : class
{
    readonly Socket s; readonly IPEndPoint box; readonly Func<T[]> friends; readonly Action<T, byte[], int, int> send; volatile bool closed;
    readonly System.Collections.Concurrent.ConcurrentDictionary<ulong, object> at = new(); static readonly object Me = new();
    /// packets from here, and from the friends; how many consoles have spoken
    public int FromHere, FromThere; public int Consoles => at.Count;
    public int Port => ((IPEndPoint)s.LocalEndPoint!).Port;
    /// port: where xemu listens. send(friend, bytes, from where, how many)
    public XboxLine(int port, Func<T[]> friends, Action<T, byte[], int, int> send)
    {
        box = new(IPAddress.Loopback, port); this.friends = friends; this.send = send;
        s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveBufferSize = 1 << 20, SendBufferSize = 1 << 20 }; FriendTunnel.Quiet(s); s.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        new Thread(() =>
        {
            var b = new byte[4096]; EndPoint any = new IPEndPoint(IPAddress.Loopback, 0);
            while (!closed)
                try { var from = any; int n = s.ReceiveFrom(b, ref from); if (!from.Equals(box)) continue; FromHere++; Go(null, b, 0, n); }
                catch (SocketException) { if (closed) return; } catch (ObjectDisposedException) { return; }
        }) { IsBackground = true, Name = "xbox line", Priority = ThreadPriority.AboveNormal }.Start();
    }
    static ulong Mac(byte[] b, int i) => (ulong)BitConverter.ToUInt32(b, i) | (ulong)BitConverter.ToUInt16(b, i + 4) << 32;
    /// a packet of a friend's console came
    public void Take(T from, byte[] b, int i, int n) { FromThere++; Go(from, b, i, n); }
    void Go(T? from, byte[] b, int i, int n)
    {
        if (closed || n is < 14 or > 1600) return; if ((b[i + 6] & 1) == 0 && (at.Count < 64 || at.ContainsKey(Mac(b, i + 6)))) at[Mac(b, i + 6)] = from ?? Me;
        var to = (b[i] & 1) == 0 && at.TryGetValue(Mac(b, i), out var x) ? x : null;
        if (from != null && (to == null || to == Me)) try { s.SendTo(b, i, n, SocketFlags.None, box); } catch (SocketException) { } catch (ObjectDisposedException) { return; }
        foreach (var f in friends()) if (f != from && (to == null || to == f)) send(f, b, i, n);
    }
    public void Dispose() { closed = true; try { s.Dispose(); } catch { } }
}

/// one Xbox game with friends, any side
public sealed class XboxPlay : RoomPlay
{
    /// the games with System Link: their name (Plain) by the disc's number, and the names no number is known for
    static readonly Lazy<(Dictionary<string, string> ids, HashSet<string> names)> Games = new(() =>
    {
        var ids = new Dictionary<string, string>(); var names = new HashSet<string>();
        try
        {
            using var r = new StreamReader(typeof(XboxPlay).Assembly.GetManifestResourceStream("online/xbox-syslink.json")!); var j = JsonNode.Parse(r.ReadToEnd())!;
            foreach (var part in new[] { "games", "more" }) foreach (var (n, l) in j[part]!.AsObject()) foreach (var x in l!.AsArray()) ids.TryAdd((string)x!, Plain(n));
            foreach (var n in j["names"]!.AsArray()) names.Add(Plain((string)n!));
        }
        catch (Exception e) { Ui.Log("xbox online: the list of games: " + e.Message); }
        return (ids, names);
    });
    /// letters and numbers only, no accents
    static string Plain(string n) => new(n.Normalize(NormalizationForm.FormD).ToLowerInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());
    /// what a disc says of its game. Lan: consoles find each other in it only when both have the same one (made from the game's own System Link key, which stays here)
    public sealed record Disc(string Title, uint Version, string Lan);
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Disc?> found = new();   // (asked for every game of the list: the file is read once)
    public static Disc? Read(string file) => found.GetOrAdd(file, f =>
    {
        try
        {
            f = Path.IsPathRooted(f) ? f : Path.Combine(Paths.Root, f); if (!File.Exists(f) || NewConsoles.XboxStart(f) != 0) return null;   // (a whole disc is not one xemu plays)
            using var s = File.OpenRead(f); byte[] At(long o, int n) { var b = new byte[n]; s.Position = o; s.ReadExactly(b); return b; } uint U(byte[] b, int o) => BitConverter.ToUInt32(b, o);
            var h = At(0x10000 + 20, 8); int len = (int)Math.Min(U(h, 4), 1 << 20); var d = At(U(h, 0) * 2048L, len); var name = "default.xbe"u8; long xbe = 0;
            // (a folder on the disc: [2 left][2 right][4 sector][4 size][1 kind][1 how long the name is][name])
            for (int i = 0; i + 14 + name.Length <= len && xbe == 0; i += 4) if (d[i + 13] == name.Length && Encoding.ASCII.GetString(d, i + 14, name.Length).Equals("default.xbe", StringComparison.OrdinalIgnoreCase)) xbe = U(d, i + 4) * 2048L;
            if (xbe == 0) return null; var x = At(xbe, 0x180); if (U(x, 0) != 0x48454258) return null;   // "XBEH"
            var c = At(xbe + U(x, 0x118) - U(x, 0x104), 0xD0); return new Disc(U(c, 8).ToString("X8"), U(c, 0xAC), Convert.ToHexString(SHA256.HashData(c.AsSpan(0xB0, 16).ToArray().Concat("oasis-play"u8.ToArray()).ToArray()))[..12]);
        }
        catch (Exception e) { Ui.Log("xbox online: " + Path.GetFileName(f) + ": " + e.Message); return null; }
    });
    /// file "": is there anything to play so on this system at all
    public static bool Can(string emu, string sys, string file = "") => emu == "xemu" && sys == "xbox" && (file == "" || Read(file) is { } d && (Games.Value.ids.ContainsKey(d.Title) || Games.Value.names.Contains(Plain(Regex.Replace(Path.GetFileNameWithoutExtension(file), @"\[[^\]]*\]|\([^)]*\)", "")))));

    readonly Disc? game; readonly int port = FreePort(); XboxLine<Mate>? line; volatile bool other;
    public XboxPlay(bool host, string rom) : base("xbox online", host, rom) { game = Read(rom); line = new XboxLine<Mate>(port, () => In, (m, b, i, n) => m.Way.SendFrame(b, i, n)); }
    protected override FriendTunnel Tunnel() => new(host, tcp: Array.Empty<int>());
    protected override void MateOpen(Mate m) => m.Way.Frame = (b, i, n) => { if (!m.Out) line?.Take(m, b, i, n); };
    protected override void Said(Mate m, string w) { if (w == "here") other = true; }
    public override bool GoesOnAlone => true;
    protected override void About(JsonObject j) { j["title"] = game?.Title ?? ""; j["lan"] = game?.Lan ?? ""; j["ver"] = game?.Version ?? 0; }
    protected override string Differs(Mate m, JsonNode j)
    {
        string t = (string?)j["title"] ?? ""; if (game == null || t == "") return game == null && t == "" ? "" : "game"; string Name(string id) => Games.Value.ids.GetValueOrDefault(id, id);
        if (t != game.Title && Name(t) != Name(game.Title) || (string?)j["lan"] != game.Lan) return "game";
        uint v = (uint?)j["ver"] ?? 0; if (v == game.Version) return ""; Mine = $"{game.Version}"; Theirs = $"{v}"; return "update";
    }
    protected override FriendRoom Make() => new XboxRoom(host, port, line!.Port, Path.Combine(Folder, "xbox.txt"), Seat);
    protected override void Watch()
    {
        var sw = Stopwatch.StartNew(); DateTime up = default; bool met = false; int told = 0;
        while (!over)
        {
            Thread.Sleep(250); if (File.Exists(Room!.Out + ".gone")) { gone = "here"; Tell("bye", true); return; }
            if (up == default) { if (File.Exists(Room.Up)) up = DateTime.Now; }
            // the game is up here when the emulator has stayed a while. Told again and again: one word can be lost on the way, or come before the other side listens
            else if ((DateTime.Now - up).TotalSeconds > 4) { if (told++ % 8 == 0 && (told < 240 || !other)) Tell("here"); if (!started && other) { started = true; Log($"both play, {sw.Elapsed.TotalSeconds:0} s after the way was open"); Playing(); } }
            if (!met && line is { Consoles: >= 2, FromHere: > 0, FromThere: > 0 } l) { met = true; Log($"{l.Consoles} consoles speak on the line, {sw.Elapsed.TotalSeconds:0} s after the way was open"); }
            if (!started && sw.Elapsed.TotalSeconds > 180) { Log("the game did not start in three minutes"); Ui_(() => End("program")); return; }
        }
    }
    protected override void Closing() { base.Closing(); if (line is { } l) { line = null; Log($"packets: {l.FromHere} from here, {l.FromThere} from there"); l.Dispose(); } }

    /// oasis-play xbox-line-test [disc...]: four made-up consoles, the friends' through real tunnels; the address in an eeprom; what discs say
    public static int Test(string[] a)
    {
        int bad = 0; void Ok(string w, bool ok, string more = "") { Console.WriteLine((ok ? "OK    " : "BAD   ") + w + (more != "" ? "  " + more : "")); if (!ok) bad++; }
        foreach (var f in a.Skip(1)) { if (f.EndsWith(".bin")) { var b = File.ReadAllBytes(f); var c = XboxRoom.Address(b, 3); Ok("the eeprom's own sum is the one worked out here", BitConverter.ToUInt32(b, 0x30) == XboxRoom.Sum(b)); Ok("only the address and the sum are changed", Enumerable.Range(0, 256).All(i => b[i] == c[i] || i is >= 0x30 and < 0x34 or >= 0x43 and < 0x46) && BitConverter.ToUInt32(c, 0x30) == XboxRoom.Sum(c), Convert.ToHexString(c, 0x40, 6)); } else Console.WriteLine($"{Path.GetFileName(f)}: {Read(f)}, System Link: {Can("xemu", "xbox", f)}"); }
        // the host's line has a tunnel to each of three friends; each friend's has one, to the host
        var h = new FriendTunnel[3]; var t = new FriendTunnel[3]; for (int i = 0; i < 3; i++) { h[i] = new(true, tcp: Array.Empty<int>()); t[i] = new(false, tcp: Array.Empty<int>()); }
        Task.WaitAll(h.Concat(t).Select(x => (Task)x.Look()).ToArray()); var up = new CountdownEvent(6); foreach (var x in h.Concat(t)) x.Open += () => up.Signal();
        var box = Enumerable.Range(0, 4).Select(_ => new UdpClient(new IPEndPoint(IPAddress.Loopback, 0))).ToArray(); int P(int i) => ((IPEndPoint)box[i].Client.LocalEndPoint!).Port;
        var line = new XboxLine<FriendTunnel>[4]; line[0] = new(P(0), () => h, (w, b, i, n) => w.SendFrame(b, i, n));
        for (int k = 0; k < 3; k++) { int i = k; line[i + 1] = new(P(i + 1), () => new[] { t[i] }, (w, b, o, n) => w.SendFrame(b, o, n)); h[i].Frame = (b, o, n) => line[0].Take(h[i], b, o, n); t[i].Frame = (b, o, n) => line[i + 1].Take(t[i], b, o, n); h[i].Meet(t[i].PublicKey, t[i].Addresses, "x" + i); t[i].Meet(h[i].PublicKey, h[i].Addresses, "x" + i); }
        Ok("the host met three friends", up.Wait(12000)); if (bad > 0) return bad;
        byte[] F(int from, int to, int n) { var b = new byte[n]; RandomNumberGenerator.Fill(b.AsSpan(14)); (to < 0 ? new byte[] { 255, 255, 255, 255, 255, 255 } : new byte[] { 0, 0x50, 0xF2, 0, 0, (byte)to }).CopyTo(b, 0); new byte[] { 0, 0x50, 0xF2, 0, 0, (byte)from, 8, 0 }.CopyTo(b, 6); return b; }
        // (what each console has got by now)
        byte[]?[] Got() { Thread.Sleep(250); return box.Select(x => { byte[]? l = null; IPEndPoint? e = null; int n = 0; while (x.Available > 0) { l = x.Receive(ref e); n++; } return n > 1 ? Array.Empty<byte>() : l; }).ToArray(); }
        for (int i = 0; i < 4; i++) { var f = F(i, -1, 366); box[i].Send(f, f.Length, new IPEndPoint(IPAddress.Loopback, line[i].Port)); var g = Got(); Ok($"console {i + 1} calls: the three others hear it, once", Enumerable.Range(0, 4).All(k => k == i ? g[k] == null : g[k] != null && g[k]!.AsSpan().SequenceEqual(f))); }
        foreach (var (x, y, n) in new[] { (0, 2, 1174), (1, 3, 1514), (3, 0, 60) }) { var f = F(x, y, n); box[x].Send(f, n, new IPEndPoint(IPAddress.Loopback, line[x].Port)); var g = Got(); Ok($"console {x + 1} to console {y + 1}, {n} bytes: only there", Enumerable.Range(0, 4).All(k => k == y ? g[k] != null && g[k]!.AsSpan().SequenceEqual(f) : g[k] == null)); }
        using (var x = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0))) { var f = F(9, -1, 100); x.Send(f, f.Length, new IPEndPoint(IPAddress.Loopback, line[0].Port)); Ok("another program on this PC is not let on the line", Got().All(g => g == null)); }
        foreach (var l in line) l.Dispose(); foreach (var x in h.Concat(t)) x.Dispose(); foreach (var x in box) x.Dispose(); Console.WriteLine(bad == 0 ? "all right" : bad + " BAD"); return bad;
    }
}
