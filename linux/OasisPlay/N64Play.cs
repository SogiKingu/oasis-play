// A Nintendo 64 game with a friend, each on their own PC (RoomPlay.cs), Windows and Linux the same: gopher64's own way of playing with others.
// gopher64 is an open emulator (GPL-3.0) that keeps two PCs in step by going back a few frames when the friend's buttons come late. It is the
// official one, unchanged, fetched once (OnlineKit) and used for these games only: a game played alone stays with RetroArch.
//   gopher64's two sides introduce themselves to each other through a small meeting point (matchbox's protocol: a web socket that passes
//   notes). Ours is N64Meet, inside this program on the host's PC, and the friend's gopher64 reaches it through the tunnel. In the notes each
//   side says at which addresses it is; here they are replaced by the tunnel's own port on that same PC (FriendTunnel.Peer). So gopher64
//   talks to this PC only: the friend's address does not go to it, no STUN server is asked, and nothing else has to get through a router.
//   The host's save (RetroArch's .srm) is made into gopher64's files before the game and back after it (N64Save). gopher64 itself sends it to
//   the friend's side, which writes nothing.
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

/// what gopher64 is started with. Port: the meeting point's web port on this PC; Out: only its ".stop" and ".up" are used, and ".peer" (the tunnel's addresses here, one for each place in the game, its own empty)
public sealed record N64Room(bool Host, int Port, int Buffer, string Out, int Seat = 2, int Players = 2) : FriendRoom(Host, Port, Buffer, Out)
{
    public override string Emu => "gopher64";
    protected override string More => $"{Seat}@{Players}";
    public string PeerFile => Out + ".peer";
    public override void Prepare(string rom, string pad, string res)
    {
        N64Save.Back();   // (the last game's, when this program was closed before it could)
        var dir = OnlineKit.N64Dir; File.WriteAllText(Path.Combine(dir, "portable.txt"), "");   // (gopher64 keeps everything beside itself)
        var data = Path.Combine(dir, "portable_data"); foreach (var d in new[] { "config", "cache" }) Directory.CreateDirectory(Path.Combine(data, d));
        File.WriteAllText(Path.Combine(data, "config", "config.json"), Config(pad, res).ToJsonString());
        File.WriteAllText(Path.Combine(data, "cache", "ice_config.json"), "{\"urls\":[],\"username\":null,\"credential\":null}");   // (no STUN server; gopher64 takes this file away when it closes)
        N64Save.Give(rom, Path.Combine(data, "data", "saves"), Host);
        Log($"gopher64: {(pad == "" ? "no controller, the keyboard" : "controller set")}, {(res == "" ? "2x" : res)}");
    }
    /// the buttons as RetroArch has them for this system: A and B on the two lower buttons, Z on L2, the C buttons on the right stick
    static JsonObject Config(string pad, string res)
    {
        static JsonObject Key(int id) => new() { ["Key"] = new JsonObject { ["id"] = id } };
        static JsonObject B(int id) => new() { ["ControllerButton"] = new JsonObject { ["id"] = id } };
        static JsonObject A(int id, int to) => new() { ["ControllerAxis"] = new JsonObject { ["id"] = id, ["axis"] = to, ["initial_state"] = 0 } };
        var inputs = new JsonArray(); void I(JsonNode? key, JsonNode? on) => inputs.Add(new JsonArray(key, on));
        I(Key(7), B(14)); I(Key(4), B(13)); I(Key(22), B(12)); I(Key(26), B(11));   // the cross: right, left, down, up (D A S W)
        I(Key(40), B(6)); I(Key(29), A(4, 1)); I(Key(224), B(2)); I(Key(225), B(0));   // Start, Z, B, A (Enter, Z, Ctrl, Shift)
        I(Key(15), A(2, 1)); I(Key(13), A(2, -1)); I(Key(14), A(3, 1)); I(Key(12), A(3, -1));   // C: right, left, down, up (L J K I)
        I(Key(6), B(10)); I(Key(27), B(9));   // R, L (C X)
        I(Key(79), A(0, 1)); I(Key(80), A(0, -1)); I(Key(81), A(1, 1)); I(Key(82), A(1, -1));   // the stick (the arrows)
        I(null, null);   // (gopher64's own shortcuts are off: Select with Start would close the game, and Select opens our menu)
        static JsonArray Four(JsonNode? first, Func<JsonNode?> rest) => new(first, rest(), rest(), rest());
        return new JsonObject
        {
            ["input"] = new JsonObject
            {
                ["input_profiles"] = new JsonObject { ["oasis"] = new JsonObject { ["inputs"] = inputs, ["dinput"] = false, ["deadzone"] = 5 } },
                ["input_profile_binding"] = Four("oasis", () => "oasis"), ["controller_assignment"] = Four(pad == "" ? null : pad, () => null), ["controller_enabled"] = Four(true, () => true), ["transfer_pak"] = Four(false, () => false),
                ["gb_rom_path"] = Four("", () => ""), ["gb_ram_path"] = Four("", () => ""), ["emulate_vru"] = false,
            },
            ["video"] = new JsonObject { ["upscale"] = res switch { "4x" => 4, "8x" => 8, _ => 2 }, ["ssaa"] = false, ["integer_scaling"] = false, ["fullscreen"] = false, ["widescreen"] = false, ["vsync"] = true, ["crt"] = false },
            ["emulation"] = new JsonObject { ["overclock"] = false, ["disable_expansion_pak"] = false, ["usb"] = false, ["rewind"] = false },
            ["ui"] = new JsonObject { ["theme"] = 0, ["rom_dir"] = "", ["recent_roms"] = new JsonArray() },
        };
    }
    public override List<string> Args(string rom, string nick)
    {
        string peer = ""; try { peer = File.ReadAllText(PeerFile).Trim(); } catch (Exception e) { Log(e.Message); }
        var l = new List<string> { rom, "--overclock", "false", "--disable-expansion-pak", "false", "--netplay-server-addr", $"ws://127.0.0.1:{Port}/{Seat}?{peer}", "--netplay-player-number", $"{Seat - 1}", "--netplay-number-of-players", $"{Players}", "--netplay-input-delay", $"{Buffer}" };
        if (!OperatingSystem.IsWindows()) l.Add("--fullscreen");   // (Windows: its window is made to cover the screen, as Cemu's: our menu and the frame counter show over it)
        return l;
    }
    public override Dictionary<string, string> Env(string rom)
    {
        // our menu is open over the running game: the buttons pressed in it are not the game's (gopher64 would take them in the background too)
        var e = new Dictionary<string, string> { ["SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS"] = "0", ["SDL_VIDEO_MINIMIZE_ON_FOCUS_LOSS"] = "0", ["SDL_JOYSTICK_HIDAPI"] = Pads.Compat ? "0" : "1" };
        if (OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("DISPLAY") is { Length: > 0 }) e["SDL_VIDEODRIVER"] = "x11";   // (our menu is an X11 window: it stays over the game)
        return e;
    }
    public override void Done(string rom) { try { File.WriteAllText(Out + ".gone", ""); } catch (Exception e) { Log(e.Message); } N64Save.Back(); }
}

/// one Nintendo 64 game with a friend, either side
public sealed class N64Play : RoomPlay
{
    /// (a .7z is not opened here: such a game goes over the screen)
    public static bool Can(string emu, string core, string sys, string file = "") => !file.EndsWith(".7z", StringComparison.OrdinalIgnoreCase) && emu == "retroarch" && core == "mupen64plus_next" && sys == "n64" && RuntimeInformation.ProcessArchitecture == Architecture.X64;
    readonly N64Meet? meet; readonly int web; string game = "";
    public N64Play(bool host, string rom) : base("n64 online", host, rom) { meet = host ? new N64Meet() : null; web = meet?.Port ?? FreeWeb(); }
    // (gopher64 gives the friend up after five seconds of silence and plays on alone: known here soon after)
    protected override FriendTunnel Tunnel() => new(host, web: web) { Patience = 6 };
    // (friends' emulators talk to each other too: through here)
    protected override void MateOpen(Mate m) { if (host) m.Way.Across = (to, b, n) => { if (In.FirstOrDefault(x => x.Seat == to && x != m) is { } t) t.Way.Pass(m.Seat, b, n); }; }
    static int FreeWeb() { using var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp); s.Bind(new IPEndPoint(IPAddress.Loopback, 0)); return ((IPEndPoint)s.LocalEndPoint!).Port; }

    /// (the friend's side gets gopher64 now, the first time: the host was told yes and waits)
    protected override void Look() { Mine = OnlineKit.N64Version; game = Convert.ToHexString(SHA256.HashData(N64Save.Rom(rom))); if (!OnlineKit.HasN64) OnlineKit.GetN64(_ => { }); }
    protected override void About(JsonObject j) { j["gopher64"] = Mine; j["rom"] = game; }
    protected override string Differs(Mate m, JsonNode j)
    {
        Theirs = (string?)j["gopher64"] ?? ""; string g = (string?)j["rom"] ?? "";
        return Theirs != Mine ? "version" : g != "" && g != game ? "game" : "";
    }
    protected override FriendRoom Make()
    {
        // the friend's buttons are on the way for half of the way there and back: as many frames, one for a slow moment, and gopher64 goes back for the rest
        // (three or four: from one friend to another it is both their ways to the host)
        int far = host ? Ping : mates[0].Way.Ping + (Count > 2 ? Beyond : 0);
        var r = new N64Room(host, web, Math.Clamp((int)Math.Ceiling(far / 2 / 16.7) + 1, 2, 5), Path.Combine(Folder, "n64.txt"), Seat, Count);
        File.WriteAllText(r.PeerFile, string.Join(',', Enumerable.Range(1, Count).Select(s => s == Seat ? "" : host ? $"{In.First(m => m.Seat == s).Way.Peer}" : s == 1 ? $"{mates[0].Way.Peer}" : $"{mates[0].Way.Side(s)}"))); if (meet != null) meet.Way = Log; return r;
    }
    protected override void Watch()
    {
        // both emulators talk all the time from the moment they have found each other (every frame's buttons), and hardly at all before
        var sw = Stopwatch.StartNew(); int good = 0; var last = new Dictionary<Mate, (int here, int there)>();
        while (!over && !started)
        {
            Thread.Sleep(500); bool all = true; foreach (var m in In) { var n = (m.Way.FromHereNo, m.Way.FromThereNo); var o = last.GetValueOrDefault(m); last[m] = n; all &= n.FromHereNo - o.here > 12 && n.FromThereNo - o.there > 12; }
            good = all ? good + 1 : 0;
            if (good >= 3) { started = true; Log($"both play, {sw.Elapsed.TotalSeconds:0} s after the way was open"); Playing(); break; }
            if (sw.Elapsed.TotalSeconds > 120) { Log("the game did not start in two minutes"); Ui_(() => End("program")); return; }
        }
        // (closed here: the friend's side is told at once, not after this game's saves are put away)
        while (!over) { Thread.Sleep(200); if (File.Exists(Room!.Out + ".gone")) { gone = "here"; Tell("bye"); return; } }
    }
    protected override void Closing() { base.Closing(); meet?.Dispose(); }
}

/// matchbox's meeting point for up to four: who is there, and the notes from one to another. Only on this PC; the friends' come through the tunnels.
/// The address is /1 (host) or /2 to /4 (friends), then ? and for each place the tunnel's address on that PC that stands for it, its own empty
public sealed class N64Meet : IDisposable
{
    sealed class Seat { public string Id = Guid.NewGuid().ToString(); public WebSocket Web = null!; public string[] Peers = Array.Empty<string>(); public readonly HashSet<string> Told = new(); public readonly SemaphoreSlim One = new(1); }
    readonly TcpListener l = new(IPAddress.Loopback, 0); readonly Seat?[] seats = new Seat?[4]; readonly object gate = new(); volatile bool closed;
    public int Port { get; } public Action<string> Way = _ => { };
    public N64Meet() { l.Start(); Port = ((IPEndPoint)l.LocalEndpoint).Port; _ = Task.Run(async () => { while (!closed) { try { var c = await l.AcceptTcpClientAsync(); _ = Task.Run(() => One(c)); } catch { if (closed) return; } } }); }
    async Task One(TcpClient c)
    {
        int no = -1; Seat? me = null;
        try
        {
            c.NoDelay = true; var s = c.GetStream(); s.ReadTimeout = 5000; var head = new StringBuilder(); var b = new byte[1];
            while (head.Length < 4096 && !head.ToString().EndsWith("\r\n\r\n")) { if (s.Read(b, 0, 1) != 1) return; head.Append((char)b[0]); }
            var at = Regex.Match(head.ToString(), @"^GET /([1-4])\?([\d.:,]{9,90}) "); var key = Regex.Match(head.ToString(), @"(?im)^Sec-WebSocket-Key:\s*(\S+)"); if (!at.Success || !key.Success) return;
            var ok = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key.Groups[1].Value + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {ok}\r\n\r\n")); s.ReadTimeout = Timeout.Infinite;
            no = at.Groups[1].Value[0] - '1'; me = new Seat { Web = WebSocket.CreateFromStream(s, new WebSocketCreationOptions { IsServer = true, KeepAliveInterval = TimeSpan.Zero }), Peers = at.Groups[2].Value.Split(',') };
            await Say(me, new JsonObject { ["IdAssigned"] = me.Id });
            Seat? had; (Seat s, int no)[] others; lock (gate) { had = seats[no]; seats[no] = me; others = Others(no); }
            Way($"meeting: {(no == 0 ? "host" : "player " + (no + 1))} is here{(had != null ? " again" : "")}");
            foreach (var (other, at2) in others)
            {
                if (had != null) await Say(other, new JsonObject { ["PeerLeft"] = had.Id });
                // (the one told of the other makes the offer: always the one in the place before, so the two never do it at once)
                var (first, second) = no < at2 ? (me, other) : (other, me); await Say(first, new JsonObject { ["NewPeer"] = second.Id });
            }
            var buf = new byte[16384]; var m = new MemoryStream();
            while (me.Web.State == WebSocketState.Open)
            {
                var r = await me.Web.ReceiveAsync(buf.AsMemory(), CancellationToken.None); if (r.MessageType == WebSocketMessageType.Close) break;
                m.Write(buf, 0, r.Count); if (m.Length > 1 << 18) break; if (!r.EndOfMessage) continue;
                var t = Encoding.UTF8.GetString(m.GetBuffer(), 0, (int)m.Length); m.SetLength(0);
                if (JsonNode.Parse(t) is not JsonObject j || j["Signal"] is not JsonObject g) continue;
                Seat? to; lock (gate) to = Others(no).FirstOrDefault(x => x.s.Id == (string?)g["receiver"]).s; if (to == null || Note(g["data"], to, no, me.Id) is not { } d) continue;
                await Say(to, new JsonObject { ["Signal"] = new JsonObject { ["sender"] = me.Id, ["data"] = d } });
            }
        }
        catch (Exception e) when (e is WebSocketException or IOException or ObjectDisposedException or OperationCanceledException or SocketException) { }
        catch (Exception e) { Way("meeting: " + e); }
        finally
        {
            c.Dispose();
            if (me != null) { var left = Array.Empty<(Seat s, int no)>(); lock (gate) if (seats[no] == me) { seats[no] = null; left = Others(no); } if (!closed) foreach (var (o, _) in left) try { await Say(o, new JsonObject { ["PeerLeft"] = me.Id }); } catch { } }
        }
    }
    (Seat s, int no)[] Others(int no) => seats.Select((s, i) => (s!, i)).Where(x => x.Item1 != null && x.i != no).ToArray();
    static async Task Say(Seat to, JsonObject j) { await to.One.WaitAsync(); try { await to.Web.SendAsync(Encoding.UTF8.GetBytes(j.ToJsonString()).AsMemory(), WebSocketMessageType.Text, true, CancellationToken.None); } finally { to.One.Release(); } }
    /// a note as the other side gets it: every address in it is the tunnel's port on their own PC that stands for the sender (from: their place, id: their number), said once
    static JsonNode? Note(JsonNode? d, Seat to, int from, string id)
    {
        if (d is not JsonObject o) return null;
        foreach (var k in new[] { "Offer", "Answer" }) if ((string?)o[k] is { } sdp) return new JsonObject { [k] = Regex.Replace(sdp, @"(?m)^a=candidate:.*\r?\n", "") };
        if ((string?)o["IceCandidate"] is not { } c) return null;
        JsonNode? at; try { at = JsonNode.Parse(c); } catch { return null; }
        if (at is not JsonObject a || Regex.Match((string?)a["candidate"] ?? "", @"^(candidate:\S+ \d+ )(\S+)( \d+ )\S+ \d+ typ ") is not { Success: true } m || !m.Groups[2].Value.Equals("udp", StringComparison.OrdinalIgnoreCase) || from >= to.Peers.Length || !IPEndPoint.TryParse(to.Peers[from], out var at2) || !to.Told.Add(id)) return null;
        a["candidate"] = $"{m.Groups[1].Value}udp{m.Groups[3].Value}{at2.Address} {at2.Port} typ host"; return new JsonObject { ["IceCandidate"] = a.ToJsonString() };
    }
    public void Dispose() { if (closed) return; closed = true; try { l.Stop(); } catch { } lock (gate) foreach (var s in seats) try { s?.Web.Abort(); } catch { } }
}

/// the host's save: RetroArch's one file (.srm: EEPROM 2 KB, four Controller Paks of 32 KB, SRAM 32 KB, FlashRAM 128 KB; the last two with
/// every four bytes turned round) and gopher64's file for each kind, as the cartridge had it
public static class N64Save
{
    const int Eep = 0x800, Pak = 0x8000, Sra = 0x8000, Fla = 0x20000, PakAt = Eep, SraAt = PakAt + 4 * Pak, FlaAt = SraAt + Sra, All = FlaAt + Fla;
    static void Log(string m) => Ui.Log("n64 save: " + m);
    static string Note => Path.Combine(RoomPlay.Folder, "n64-save.json");
    /// the game as the cartridge had it (.z64), whichever way round its file is
    public static byte[] Rom(string file)
    {
        byte[] b;
        if (file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))   // (gopher64 opens these too, and takes the first game inside)
        {
            using var z = System.IO.Compression.ZipFile.OpenRead(file); var e = z.Entries.FirstOrDefault(x => Path.GetExtension(x.Name) is ".z64" or ".n64" or ".v64" or ".Z64" or ".N64" or ".V64") ?? throw new InvalidDataException("no Nintendo 64 game inside");
            using var s = e.Open(); using var m = new MemoryStream(); s.CopyTo(m); b = m.ToArray();
        }
        else b = File.ReadAllBytes(file);
        if (b.Length < 0x1000) throw new InvalidDataException("not a Nintendo 64 game");
        if (b[0] == 0x37) for (int i = 0; i + 1 < b.Length; i += 2) (b[i], b[i + 1]) = (b[i + 1], b[i]);
        else if (b[0] == 0x40) Turn(b);
        if (b[0] != 0x80) throw new InvalidDataException("not a Nintendo 64 game");
        return b;
    }
    static void Turn(byte[] b) { for (int i = 0; i + 3 < b.Length; i += 4) { (b[i], b[i + 3]) = (b[i + 3], b[i]); (b[i + 1], b[i + 2]) = (b[i + 2], b[i + 1]); } }
    static bool Blank(ReadOnlySpan<byte> b) => b.IndexOfAnyExcept((byte)0) < 0 || b.IndexOfAnyExcept((byte)0xFF) < 0;
    /// the names gopher64 gives this game's files
    static string Name(byte[] rom)
    {
        string n; try { n = Regex.Replace(new UTF8Encoding(false, true).GetString(rom, 0x20, 0x14), "[^a-zA-Z0-9_ -]", "").Trim(); } catch (ArgumentException) { n = ""; }
        if (n == "") { n = Encoding.Latin1.GetString(rom, 0x3B, 3); if (n.Contains('\0')) n = "UNK"; }
        return n + "-" + Convert.ToHexString(SHA256.HashData(rom));
    }
    /// this player's own save of the game, where RetroArch keeps it
    static string Srm(string rom) => Path.Combine(Setup.EmuDirs.RaSavesOf("Mupen64Plus-Next"), Path.GetFileNameWithoutExtension(rom) + ".srm");

    /// before the game: the host's save into gopher64's folder; the friend's side starts with none (it gets the host's)
    public static void Give(string rom, string dir, bool host) => Give(Rom(rom), Srm(rom), dir, host);
    public static void Give(byte[] rom, string srm, string dir, bool host)
    {
        if (File.Exists(Note)) Keep("it could not be put back");   // (never lost: this folder is emptied now)
        if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir); if (!host) return;
        var name = Path.Combine(dir, Name(rom));
        if (File.Exists(srm))
        {
            var b = File.ReadAllBytes(srm); if (b.Length < All) { Log($"{b.Length} bytes: not RetroArch's own, left alone"); return; }
            void Part(string ext, int at, int len, bool turn) { var p = b.AsSpan(at, len).ToArray(); if (Blank(p)) return; if (turn) Turn(p); File.WriteAllBytes(name + ext, p); }
            Part(".eep", 0, Eep, false); Part(".sra", SraAt, Sra, true); Part(".fla", FlaAt, Fla, true);
            // (two players, two paks. An empty one is left out at the end: gopher64 makes the missing ones ready, an empty one it would not)
            int n = !Blank(b.AsSpan(PakAt + Pak, Pak)) ? 2 : !Blank(b.AsSpan(PakAt, Pak)) ? 1 : 0; if (n > 0) File.WriteAllBytes(name + ".mpk", b.AsSpan(PakAt, n * Pak).ToArray());
        }
        // (what is there now is remembered: only what the game writes goes back)
        File.WriteAllText(Note, new JsonObject { ["srm"] = srm, ["was"] = File.Exists(srm) ? Hash(srm) : "", ["key"] = OldSpot.Key(srm), ["name"] = name, ["had"] = new JsonObject(new[] { ".eep", ".sra", ".fla", ".mpk" }.Where(x => File.Exists(name + x)).Select(x => KeyValuePair.Create(x, (JsonNode?)Hash(name + x)))) }.ToJsonString());
        Log($"given: {(File.Exists(srm) ? string.Join(" ", Directory.GetFiles(dir).Select(Path.GetExtension)) : "none yet")}");
    }
    static string Hash(string f) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)));
    /// a save of a game with a friend that is not put back: into a folder of its own beside these games' files, with the time
    static void Keep(string why)
    {
        var j = JsonNode.Parse(File.ReadAllText(Note))!; string name = (string)j["name"]!, d = Path.Combine(RoomPlay.Folder, "n64-kept", $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}");
        var l = Directory.Exists(Path.GetDirectoryName(name)) ? Directory.GetFiles(Path.GetDirectoryName(name)!) : Array.Empty<string>();
        if (l.Length > 0) { Directory.CreateDirectory(d); foreach (var f in l) File.Copy(f, Path.Combine(d, Path.GetFileName(f)), true); Log($"{why}: kept in {d}"); }
        File.Delete(Note);
    }
    /// is there a save that did not come back yet
    public static bool Waiting => File.Exists(Note);
    /// after the game: what it saved into the host's own file (the one before is kept beside these games' files). Also before every start of a
    /// Nintendo 64 game, for one that was cut off (the PC went off): else it would be played on from the older save, and that one lost later
    public static void Back()
    {
        if (!File.Exists(Note)) return;
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(Note))!; string srm = (string)j["srm"]!, name = (string)j["name"]!;
            var got = new[] { ".eep", ".sra", ".fla", ".mpk" }.Where(x => File.Exists(name + x) && new FileInfo(name + x).Length > 0 && Hash(name + x) != (string?)j["had"]?[x]).ToList();
            if (got.Count > 0)
            {
                byte[] b;
                // (played alone since: that save is the newer one, and stays)
                if ((string?)j["was"] is { } was && was != (File.Exists(srm) ? Hash(srm) : "")) { Keep("the game was saved again since"); return; }
                if (File.Exists(srm)) { b = File.ReadAllBytes(srm); if (b.Length < All) { Keep("RetroArch's file is another kind"); return; } File.Copy(srm, Path.Combine(RoomPlay.Folder, "n64-before.srm"), true); }
                else { b = new byte[All]; Array.Fill(b, (byte)0xFF); b.AsSpan(PakAt, 4 * Pak).Clear(); }
                void Part(string ext, int at, int len, bool turn) { if (!got.Contains(ext)) return; var p = File.ReadAllBytes(name + ext); if (p.Length < len && ext != ".mpk") { Log($"{ext}: {p.Length} bytes, left alone"); return; } if (p.Length > len && !Blank(p.AsSpan(len)) && ext != ".mpk") { Log($"{ext}: {p.Length} bytes, more than RetroArch keeps, left alone"); return; } p = p.AsSpan(0, Math.Min(len, p.Length)).ToArray(); if (turn) Turn(p); p.CopyTo(b, at); }
                Part(".eep", 0, Eep, false); Part(".mpk", PakAt, 4 * Pak, false); Part(".sra", SraAt, Sra, true); Part(".fla", FlaAt, Fla, true);
                Directory.CreateDirectory(Path.GetDirectoryName(srm)!); File.WriteAllBytes(srm + ".new", b); File.Move(srm + ".new", srm, true); if ((string?)j["key"] is { } key) OldSpot.Saved(key);
            }
            Log($"back: {(got.Count > 0 ? string.Join(" ", got) : "nothing new")}"); File.Delete(Note);
        }
        catch (Exception e) { Log(e.Message); }
    }

    /// oasis-play n64-test (with OASIS_TEST_STORE): the save there and back with a made-up game, and the meeting point between two made-up sides
    public static int Test()
    {
        int bad = 0; void Ok(string w, bool ok, string more = "") { Console.WriteLine((ok ? "OK    " : "BAD   ") + w + (more != "" ? "  " + more : "")); if (!ok) bad++; }
        if (GameSetting.TestStore == null) { Console.WriteLine("OASIS_TEST_STORE first"); return 1; }
        var d = Path.Combine(GameSetting.TestStore, "n64"); if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d); var rnd = new Random(7);
        var rom = new byte[0x2000]; rnd.NextBytes(rom); rom[0] = 0x80; rom[1] = 0x37; rom[2] = 0x12; rom[3] = 0x40; Encoding.ASCII.GetBytes("TEST GAME: ONE'S    ").CopyTo(rom, 0x20);
        string z = Path.Combine(d, "a.z64"), v = Path.Combine(d, "a.v64"), n = Path.Combine(d, "a.n64"), srm = Path.Combine(d, "a.srm"), dir = Path.Combine(d, "saves"), zip = Path.Combine(d, "a.zip");
        File.WriteAllBytes(z, rom); var x = (byte[])rom.Clone(); for (int i = 0; i < x.Length; i += 2) (x[i], x[i + 1]) = (x[i + 1], x[i]); File.WriteAllBytes(v, x); x = (byte[])rom.Clone(); Turn(x); File.WriteAllBytes(n, x);
        using (var a = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create)) System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(a, v, "a.v64");
        Ok("the game is the same whichever way its file is", Rom(z).SequenceEqual(rom) && Rom(v).SequenceEqual(rom) && Rom(n).SequenceEqual(rom) && Rom(zip).SequenceEqual(rom));
        var name = Path.Combine(dir, Name(rom)); Ok("its name", Path.GetFileName(name).StartsWith("TEST GAME ONES-") && Name(rom).Length == 15 + 64, Name(rom)[..18]);
        // a save with EEPROM, one pak and SRAM; no FlashRAM
        var b = new byte[All]; Array.Fill(b, (byte)0xFF); rnd.NextBytes(b.AsSpan(0, Eep)); rnd.NextBytes(b.AsSpan(PakAt, Pak)); b.AsSpan(PakAt + Pak, 3 * Pak).Clear(); rnd.NextBytes(b.AsSpan(SraAt, Sra)); File.WriteAllBytes(srm, b);
        Give(rom, srm, dir, true); var had = string.Join(" ", Directory.GetFiles(dir).Select(Path.GetExtension).Order());
        Ok("given", had == ".eep .mpk .sra", had); var sra = File.ReadAllBytes(name + ".sra"); Ok("SRAM as the cartridge had it", sra[0] == b[SraAt + 3] && sra[3] == b[SraAt] && File.ReadAllBytes(name + ".eep").AsSpan().SequenceEqual(b.AsSpan(0, Eep)));
        var was = File.GetLastWriteTimeUtc(srm); Back(); Ok("nothing saved: the file is not touched", File.GetLastWriteTimeUtc(srm) == was && !File.Exists(Note));
        Give(rom, srm, dir, true); sra[5] ^= 0x55; File.WriteAllBytes(name + ".sra", sra); var fla = new byte[Fla]; rnd.NextBytes(fla); File.WriteAllBytes(name + ".fla", fla); Back(); var c = File.ReadAllBytes(srm);
        var w = (byte[])b.Clone(); w[SraAt + 6] ^= 0x55; Turn(fla); fla.CopyTo(w, FlaAt); Ok("only what was saved comes back", c.SequenceEqual(w)); Ok("the one before is kept", File.ReadAllBytes(Path.Combine(RoomPlay.Folder, "n64-before.srm")).SequenceEqual(b));
        // cut off, then played alone before it could come back: the newer one stays, the other is kept. And one that never came back is not emptied away
        var kept = Path.Combine(RoomPlay.Folder, "n64-kept"); if (Directory.Exists(kept)) Directory.Delete(kept, true); File.WriteAllBytes(srm, b); Give(rom, srm, dir, true); File.WriteAllBytes(name + ".sra", sra); var alone = (byte[])b.Clone(); alone[3] ^= 1; File.WriteAllBytes(srm, alone); Back();
        Ok("a newer save stays, the friend game's is kept", File.ReadAllBytes(srm).SequenceEqual(alone) && Directory.GetFiles(kept, "*.sra", SearchOption.AllDirectories) is { Length: 1 } k1 && File.ReadAllBytes(k1[0]).SequenceEqual(sra) && !Waiting);
        Directory.Delete(kept, true); Give(rom, srm, dir, true); File.WriteAllBytes(name + ".sra", sra); Give(rom, srm, dir, true); Ok("one that could not come back is kept before the next game", Directory.GetFiles(kept, "*.sra", SearchOption.AllDirectories).Length == 1); Back();
        string st = Path.Combine(d, "a.state.auto"); File.WriteAllText(st, ""); OldSpot.Saved(OldSpot.Key(srm)); bool older = OldSpot.Is(z, st); File.SetLastWriteTimeUtc(st, DateTime.UtcNow.AddSeconds(5)); Ok("a spot from before the friend's game is not offered, a newer one is", older && !OldSpot.Is(z, st));
        File.Delete(srm); Give(rom, srm, dir, true); File.WriteAllBytes(name + ".eep", b[..Eep]); Back(); Ok("the first save of a game", File.Exists(srm) && File.ReadAllBytes(srm) is { Length: All } s1 && s1.AsSpan(0, Eep).SequenceEqual(b.AsSpan(0, Eep)));
        Give(rom, srm, dir, false); Ok("the friend's side starts with none, and nothing of it is kept", Directory.GetFiles(dir).Length == 0 && !File.Exists(Note));
        // the meeting point
        using var m = new N64Meet(); var host = new List<JsonNode>(); var fr = new List<JsonNode>();
        ClientWebSocket Side(int no, string peers, List<JsonNode> got)
        {
            var s = new ClientWebSocket(); s.ConnectAsync(new Uri($"ws://127.0.0.1:{m.Port}/{no}?{peers}"), default).Wait(3000);
            _ = Task.Run(async () => { var buf = new byte[65536]; try { while (true) { var r = await s.ReceiveAsync(buf.AsMemory(), default); if (r.MessageType == WebSocketMessageType.Close) return; lock (got) got.Add(JsonNode.Parse(Encoding.UTF8.GetString(buf, 0, r.Count))!); } } catch { } }); return s;
        }
        JsonNode? Last(List<JsonNode> l, string k) { for (int i = 0; i < 40; i++) { lock (l) if (l.LastOrDefault(j => j[k] != null) is { } j) return j[k]; Thread.Sleep(25); } return null; }
        void Send(ClientWebSocket s, string to, JsonObject data) => s.SendAsync(Encoding.UTF8.GetBytes(new JsonObject { ["Signal"] = new JsonObject { ["receiver"] = to, ["data"] = data } }.ToJsonString()).AsMemory(), WebSocketMessageType.Text, true, default).AsTask().Wait(2000);
        using var f1 = Side(2, "10.9.8.7:4002,,10.9.8.7:4023", fr); string fid = (string)Last(fr, "IdAssigned")!; using var h1 = Side(1, ",10.9.8.7:4001,10.9.8.7:4013", host); string hid = (string)Last(host, "IdAssigned")!;
        Ok("only the host is told of the other", (string?)Last(host, "NewPeer") == fid && fr.Count == 1);
        Send(h1, fid, new JsonObject { ["Offer"] = "v=0\r\na=candidate:1 1 udp 5 192.168.1.9 5000 typ host\r\na=mid:0\r\n" }); var of = Last(fr, "Signal"); Ok("a note without its addresses", (string?)of?["data"]?["Offer"] == "v=0\r\na=mid:0\r\n" && (string?)of?["sender"] == hid);
        foreach (var ip in new[] { "192.168.1.9 5000", "10.0.0.2 5001" }) Send(h1, fid, new JsonObject { ["IceCandidate"] = new JsonObject { ["candidate"] = $"candidate:1 1 udp 2130706431 {ip} typ host", ["sdpMid"] = "" }.ToJsonString() }); Thread.Sleep(200);
        lock (fr) { var ice = fr.Where(j => j["Signal"]?["data"]?["IceCandidate"] != null).ToList(); Ok("one address, the tunnel's on their own PC", ice.Count == 1 && ((string)ice[0]["Signal"]!["data"]!["IceCandidate"]!).Contains("10.9.8.7 4002 typ host") && !ice[0].ToJsonString().Contains("192.168")); }
        // a third: both others are told of it, and it sees each at the port that stands for them on its own PC
        var th = new List<JsonNode>(); using var t1 = Side(3, "10.9.8.7:4031,10.9.8.7:4032", th); string tid = (string)Last(th, "IdAssigned")!; Thread.Sleep(200);
        Ok("a third: the two before are told of it", (string?)Last(host, "NewPeer") == tid && (string?)Last(fr, "NewPeer") == tid && !th.Any(j => j["NewPeer"] != null));
        foreach (var s in new[] { h1, f1 }) Send(s, tid, new JsonObject { ["IceCandidate"] = new JsonObject { ["candidate"] = "candidate:1 1 udp 2130706431 192.168.1.9 5000 typ host", ["sdpMid"] = "" }.ToJsonString() }); Thread.Sleep(200);
        lock (th) { string At(string from) => (string?)th.FirstOrDefault(j => (string?)j["Signal"]?["sender"] == from)?["Signal"]!["data"]!["IceCandidate"] ?? ""; Ok("each at its own port", At(hid).Contains("10.9.8.7 4031 typ") && At(fid).Contains("10.9.8.7 4032 typ")); }
        lock (host) host.RemoveAll(j => (string?)j["NewPeer"] == tid);
        using var f2 = Side(2, "10.9.8.7:4002", fr); Thread.Sleep(200); lock (host) Ok("a side that comes again", host.Count(j => j["NewPeer"] != null) == 2 && host.Any(j => (string?)j["PeerLeft"] == fid));
        Directory.Delete(d, true); Console.WriteLine(bad == 0 ? "all right" : bad + " BAD"); return bad;
    }
}
