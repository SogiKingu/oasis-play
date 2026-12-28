// A 3DS game with a friend, each on their own PC (RoomPlay.cs), Windows and Linux the same: the game's own local wireless play, two 3DS beside
// each other, which Azahar carries through a room. As on Switch (SwitchPlay.cs) the room is ours, inside this program on the host's PC and for
// that PC only, and the tunnel brings it to the friend's.
//   A 3DS game played alone runs in RetroArch's Azahar core, which has no way into a room. So for a game with a friend it runs in Azahar itself:
// the official one, unchanged, fetched once (OnlineKit), with its own files beside it and its settings written new for each game by this file:
// the player's picture settings, any controller, and the core's own folders for the saves. Nothing is copied back and forth: it is one save.
//   Our Qt add-on (netplay/oasisroom.cpp, the one for Switch) joins the room for the player, and moves the pointer on the lower screen with the
// right stick as the core does.
//   Two consoles side by side: each keeps their own save, and in the game one makes a room and the other goes in.
//   Which games: every one with local wireless play, by the product code in the file (data/online/3ds-wireless.json, made by
// data/tools/3ds-wireless.py), any region.
using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

/// what Azahar is started with. Port: the room on this PC, ours or the tunnel's end; Pass: its password; Out: the file the add-on writes in
public sealed record AzaharRoom(bool Host, int Port, int Buffer, string Out, string Pass, int Seat = 2) : FriendRoom(Host, Port, Buffer, Out)
{
    public override string Emu => "azahar";
    protected override string More => $"{Pass}@{Seat}";
    static string User => Path.Combine(OnlineKit.AzaharHome, "user");
    /// the folders of RetroArch's core: this player's own
    static string Core => Path.Combine(Setup.EmuDirs.RaSavesOf("Azahar"), "Azahar");
    public override void Prepare(string rom, string pad, string res)
    {
        Back();   // (the last game's, when this program was closed before it could)
        string nand = Path.Combine(Core, "nand"), sdmc = Path.Combine(Core, "sdmc"), sys = Path.Combine(User, "sysdata"); foreach (var d in new[] { nand, sdmc, sys, Path.Combine(User, "config") }) Directory.CreateDirectory(d);
        // (the console's own few files: its address among other 3DS, and what the player put there)
        var own = Path.Combine(Core, "sysdata"); if (Directory.Exists(own)) foreach (var f in Directory.EnumerateFiles(own)) File.Copy(f, Path.Combine(sys, Path.GetFileName(f)), true);
        var list = GameSetting.For("retroarch", "azahar"); GameSetting.Load(rom, list); string? Of(string id) => list.FirstOrDefault(s => s.Id == id) is { Value: > 0 } s ? s.Values[s.Value - 1] : null;
        var (layout, bottom, _, _) = TwoScreens.Now("azahar", Of, TwoScreens.ForAll());
        File.WriteAllText(Path.Combine(User, "config", "qt-config.ini"), Config(Rom(rom), nand, sdmc, layout, bottom, Of("res") ?? "", pad != ""), new UTF8Encoding(false)); File.WriteAllText(Out + ".touch", layout);
        Log($"azahar: {layout}{(bottom ? ", the lower screen first" : "")}, {(pad == "" ? "no controller, the keyboard" : "any controller")}, saves in {Core}");
    }
    /// the game's file as Azahar gets it, the same letters in its settings and as what to start
    static string Rom(string rom) => OperatingSystem.IsWindows() ? rom.Replace('\\', '/') : rom;
    static string Config(string rom, string nand, string sdmc, string layout, bool bottom, string res, bool pad)
    {
        var o = new StringBuilder(); void Part(string n) => o.Append('[').Append(n).Append("]\n"); void Set(string k, string v) => o.Append(k).Append("\\default=false\n").Append(k).Append('=').Append(v).Append('\n');
        static string Q(string p) => "\"" + p.Replace('\\', '/').Replace("\"", "\\\"") + "\"";
        Part("UI"); foreach (var (k, v) in new[] { ("firstStart", "false"), ("confirmClose", "false"), ("fullscreen", "true"), ("showStatusBar", "false"), ("showFilterBar", "false"), ("pauseWhenInBackground", "false"), ("hideInactiveMouse", "true"), ("calloutFlags", "4294967295"), ("enable_discord_presence", "false") }) Set(k, v);
        // (the game is a card in the console, as on a 3DS. Else Azahar takes it for one kept on the SD card and can't open the part of the file for
        // the player who comes in, and the games that meet through Download Play, as Mario Kart 7 does, never see each other)
        Set("Paths\\inserted_cartridge", Q(rom));
        Part("Miscellaneous"); Set("check_for_update_on_start", "false");
        Part("Data%20Storage"); Set("use_custom_storage", "true"); Set("nand_directory", Q(nand)); Set("sdmc_directory", Q(sdmc));
        // (as the core has it: Vulkan on Windows where the PC can, else OpenGL)
        Part("Renderer"); Set("graphics_api", OperatingSystem.IsWindows() && RaVideo.Driver(Paths.Root) == "vulkan" ? "2" : "1"); Set("resolution_factor", res switch { "handheld" => "4", "desktop" => "6", "high" => "9", _ => Usual() }); Set("use_vsync", "true");
        Part("Layout"); Set("layout_option", layout switch { "stack" => "0", "single" => "1", "side" => "3", _ => "2" }); Set("swap_screen", bottom ? "true" : "false"); Set("large_screen_proportion", "4");
        Part("Controls"); Set("profile", "0"); o.Append("profiles\\size=1\n"); void B(string k, string v) => Set("profiles\\1\\" + k, "\"" + v + "\"");
        // the buttons where they are on a 3DS (A on the right), any controller; without one the keyboard as RetroArch has it
        var names = new[] { "button_a", "button_b", "button_x", "button_y", "button_up", "button_down", "button_left", "button_right", "button_l", "button_r", "button_start", "button_select" };
        if (pad)
        {
            const string any = "engine:sdl,api:controller,maptype:all,"; var no = new[] { 1, 0, 3, 2, 11, 12, 13, 14, 9, 10, 6, 4 };
            for (int i = 0; i < names.Length; i++) B(names[i], $"{any}button:{no[i]}");
            B("button_zl", any + "axis:4,direction:+,threshold:0.5"); B("button_zr", any + "axis:5,direction:+,threshold:0.5"); B("circle_pad", any + "axis_x:0,axis_y:1,deadzone:0.1"); B("c_stick", any + "axis_x:2,axis_y:3,deadzone:0.1");
        }
        else
        {
            const int Arrow = 0x01000012; var no = new[] { 'X', 'Z', 'S', 'A', Arrow + 1, Arrow + 3, Arrow, Arrow + 2, 'Q', 'W', 0x01000004, 0x01000020 };   // (Qt's numbers; Start: Enter, Select: Shift)
            for (int i = 0; i < names.Length; i++) B(names[i], $"engine:keyboard,code:{no[i]}");
        }
        return o.ToString();
    }
    /// the resolution every 3DS game has on this PC (the core's own settings, Guard.cs)
    static string Usual()
    {
        try { if (Regex.Match(File.ReadAllText(Path.Combine(Setup.EmuDirs.Ra, "config", "Azahar", "Azahar.opt")), "(?m)^citra_resolution_factor = \"(\\d+)\"") is { Success: true } m) return m.Groups[1].Value; } catch { }
        return "4";
    }
    public override List<string> Args(string rom, string nick) { Give(nick); return new() { "-f", Rom(rom) }; }
    public override Dictionary<string, string> Env(string rom)
    {
        var e = new Dictionary<string, string>
        {
            ["QT_PLUGIN_PATH"] = ThreeDsPlay.Addon, ["QT_QPA_GENERIC_PLUGINS"] = "oasisroom", ["OASIS_ROOM"] = $"{Port}", ["OASIS_ROOM_NICK"] = BesidePlay.Nick(Host ? 1 : Seat), ["OASIS_ROOM_PASS"] = Pass, ["OASIS_ROOM_OUT"] = Out, ["SDL_JOYSTICK_HIDAPI"] = Pads.Compat ? "0" : "1",
        };
        try { e["OASIS_ROOM_TOUCH"] = File.ReadAllText(Out + ".touch"); } catch (Exception x) { Log(x.Message); }
        // (our own SDL3, wherever this program has it from)
        try { using var me = Process.GetCurrentProcess(); if (me.Modules.Cast<ProcessModule>().FirstOrDefault(m => Path.GetFileName(m.FileName).TrimStart('l', 'i', 'b').StartsWith("SDL3", StringComparison.OrdinalIgnoreCase))?.FileName is { } sdl) e["OASIS_ROOM_SDL"] = sdl; } catch (Exception x) { Log("SDL3: " + x.Message); }
        if (OperatingSystem.IsLinux()) e["QT_QPA_PLATFORM"] = "xcb";   // (our menu is an X11 window: it stays over the game)
        return e;
    }
    public override void Done(string rom) { try { File.WriteAllText(Out + ".gone", ""); } catch (Exception e) { Log(e.Message); } Back(); Saved(rom, FilesIn(Path.Combine(Core, "sdmc", "Nintendo 3DS")).Where(f => f.Replace('\\', '/').Contains("/data/"))); }

    // ---------------- the console's name, which the games show to the friend: one still called as Azahar calls every console is called as the
    // player is among friends, for this game only
    static string Note => Path.Combine(RoomPlay.Folder, "3ds-back.json");
    static string Cfg => Path.Combine(Core, "nand", "data", new string('0', 32), "sysdata", "00010017", "00000000", "config");
    /// where the name is in the console's settings: a table of blocks (number, place, size), the name's is 0xA0000. -1: not there
    static int Place(byte[] b)
    {
        for (int i = 0, n = b.Length < 4 ? 0 : BinaryPrimitives.ReadUInt16LittleEndian(b); i < n && 4 + i * 12 + 12 <= b.Length; i++)
            if (BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(4 + i * 12)) == 0xA0000 && BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(8 + i * 12)) is var at && at + 0x1C <= b.Length) return (int)at;
        return -1;
    }
    static string Name(byte[] b, int at) => Encoding.Unicode.GetString(b, at, 20).TrimEnd('\0');
    static void Put(byte[] b, int at, string name) { b.AsSpan(at, 20).Clear(); Encoding.Unicode.GetBytes(name[..Math.Min(10, name.Length)]).CopyTo(b, at); }
    static void Give(string nick)
    {
        try
        {
            if (nick == "" || !File.Exists(Cfg)) return; var b = File.ReadAllBytes(Cfg); int at = Place(b); if (at < 0 || Name(b, at) is not ("AZAHAR" or "CITRA" or "LIME3DS") and var was) return;
            was = Name(b, at); Put(b, at, nick); File.WriteAllText(Note, new JsonObject { ["file"] = Cfg, ["was"] = was, ["now"] = Name(b, at) }.ToJsonString()); File.WriteAllBytes(Cfg, b);
        }
        catch (Exception e) { Log("azahar: the name: " + e.Message); }
    }
    static void Back()
    {
        if (!File.Exists(Note)) return;
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(Note))!; var f = (string)j["file"]!; if (File.Exists(f) && File.ReadAllBytes(f) is var b && Place(b) is >= 0 and var at && Name(b, at) == (string?)j["now"]) { Put(b, at, (string)j["was"]!); File.WriteAllBytes(f, b); }
            File.Delete(Note);
        }
        catch (Exception e) { Log("azahar: put back: " + e.Message); }
    }
    /// the update of a game that is installed on this player's console, 0: none
    public static int Update(string title)
    {
        try
        {
            var d = Path.Combine(Core, "sdmc", "Nintendo 3DS", new string('0', 32), new string('0', 32), "title", "0004000e", title[8..].ToLowerInvariant(), "content"); if (!Directory.Exists(d)) return 0;
            return Directory.EnumerateFiles(d, "*.tmd").Select(f => { var b = File.ReadAllBytes(f); return b.Length < 0x1DE ? 0 : BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(0x1DC)); }).DefaultIfEmpty(0).Max();
        }
        catch (Exception e) { Log("azahar: the update: " + e.Message); return 0; }
    }
}

/// one 3DS game with a friend, either side
public sealed class ThreeDsPlay : BesidePlay
{
    /// the games with local wireless play: their name (Plain) by the product code without its region, and the code by the name
    static readonly Lazy<(Dictionary<string, string> codes, HashSet<string> names)> Games = new(() =>
    {
        var codes = new Dictionary<string, string>(); var names = new HashSet<string>();
        try
        {
            using var r = new StreamReader(typeof(ThreeDsPlay).Assembly.GetManifestResourceStream("online/3ds-wireless.json")!); var j = JsonNode.Parse(r.ReadToEnd())!;
            foreach (var part in new[] { "games", "more" }) foreach (var (c, n) in j[part]!.AsObject()) { var p = Plain((string)n!); codes[c] = p; names.Add(p); }
            foreach (var n in j["names"]!.AsArray()) names.Add(Plain((string)n!));
        }
        catch (Exception e) { Ui.Log("3ds online: the list of games: " + e.Message); }
        return (codes, names);
    });
    /// letters and numbers only, no accents (as data/tools/3ds-wireless.py)
    static string Plain(string n) => new(n.Normalize(NormalizationForm.FormD).ToLowerInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());
    /// file "": is there anything to play so on this system at all
    public static bool Can(string emu, string core, string sys, string file = "") => emu == "retroarch" && core == "azahar" && sys is "n3ds" or "3ds" && RuntimeInformation.ProcessArchitecture == Architecture.X64 && (file == "" || found.GetOrAdd(file, Find));
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> found = new();   // (asked for every game of the list: the file is read once)
    static bool Find(string file)
    {
        if (Environment.GetEnvironmentVariable("OASIS_3DS_ALSO") is { Length: > 0 } t && Path.GetFileName(file).Contains(t)) return true;   // (a test: this one too)
        var full = Path.IsPathRooted(file) ? file : Path.Combine(Paths.Root, file);
        if (Code(full) is { } c) return Games.Value.codes.ContainsKey(c);
        // (a kind of file that does not say it, or one not here now: by its name, "Legend of X, The - Y" as "The Legend of X: Y")
        var n = Regex.Replace(Path.GetFileNameWithoutExtension(file), @"\[[^\]]*\]|\([^)]*\)", ""); return Games.Value.names.Contains(Plain(n)) || Games.Value.names.Contains(Plain(Regex.Replace(n, @"^(.*?), (The|A|An)\b", "$2 $1")));
    }
    /// "AMK" of "CTR-P-AMKP" in a game's file (.3ds, .cci, .cxi, .app)
    static string? Code(string file)
    {
        try
        {
            using var f = File.OpenRead(file); var h = new byte[0x4160]; if (f.ReadAtLeast(h, h.Length, false) < h.Length) return null;
            int at = Encoding.ASCII.GetString(h, 0x100, 4) switch { "NCSD" => (int)Math.Min(0x4000, BitConverter.ToUInt32(h, 0x120) * 0x200L), "NCCH" => 0, _ => -1 }; if (at < 0 || Encoding.ASCII.GetString(h, at + 0x100, 4) != "NCCH") return null;
            return Regex.Match(Encoding.ASCII.GetString(h, at + 0x150, 16), @"^(?:CTR|KTR)-[A-Z]-([A-Z0-9]{3})[A-Z0-9]") is { Success: true } m ? m.Groups[1].Value : null;
        }
        catch { return null; }
    }
    string game = ""; int update;
    public ThreeDsPlay(bool host, string rom) : base("3ds online", host, rom) { }
    /// (the friend's side gets Azahar now, the first time: the host was told yes and waits)
    protected override void Look() { game = Setup.GameScan.Id3ds(rom) ?? ""; if (game != "") update = AzaharRoom.Update(game); if (!OnlineKit.HasAzahar) OnlineKit.GetAzahar(_ => { }); }
    protected override void About(JsonObject j) { base.About(j); j["azahar"] = OnlineKit.AzaharVersion; j["title"] = game; j["update"] = update; }
    protected override string Differs(Mate m, JsonNode j)
    {
        base.Differs(m, j); Mine = OnlineKit.AzaharVersion; Theirs = (string?)j["azahar"] ?? ""; if (Theirs != Mine) return "version";
        if ((string?)j["title"] is { Length: > 0 } t && game != "" && t != game) return "game";
        if ((int?)j["update"] is { } u && u != update) { Mine = Ver(update); Theirs = Ver(u); return "update"; }
        return "";
    }
    /// 3DS: major, minor, micro in one number
    static string Ver(int v) => v == 0 ? "1.0" : $"{v >> 10}.{v >> 4 & 63}" + ((v & 15) != 0 ? $".{v & 15}" : "");
    protected override (FriendRoom, IWirelessRoom?) Make(int port, string pass) { Unpack(); return (new AzaharRoom(host, port, 0, Path.Combine(Folder, "3ds.txt"), pass, Seat), host ? new ThreeDsRoom(port, pass) : null); }

    // ---------------- the add-on, out of this program
    /// the folder Qt looks in (it has generic/ inside)
    public static string Addon => Path.Combine(Folder, "qt-azahar");
    static void Unpack() => PutAddon(Addon, OperatingSystem.IsWindows() ? "oasisroom.dll" : "liboasisroom.so");
}

/// the room two 3DS meet in: as SwitchRoom, with Azahar's messages (its src/network/room.cpp; the two come from one family)
public sealed class ThreeDsRoom : EnetHost, IWirelessRoom
{
    const byte Join = 1, Joined = 2, Info = 3, Game = 4, Wifi = 5, WrongVersion = 9, WrongPass = 10, Closed = 11, Full = 12, Status = 14;
    const uint Version = 4; const int Most = 8;
    sealed class Member { public Peer P = null!; public string Nick = "", Game = ""; public ulong GameId; public bool Plays; public byte[] Mac = Array.Empty<byte>(); }
    readonly List<Member> members = new(); readonly string pass; volatile bool stop; readonly Thread thread; long wifi;
    volatile int count; volatile (string nick, string game)[] games = Array.Empty<(string, string)>();
    public int Count => count; public (string nick, string game)[] Games => games;

    public ThreeDsRoom(int port, string pass) : base(port, Most, "3ds room") { this.pass = pass; thread = new Thread(Run) { IsBackground = true, Name = "3ds room" }; thread.Start(); Log($"open at {Port}"); }
    void Run()
    {
        try { while (!stop) Turn(4); foreach (var m in members) Send(m.P, new[] { Closed }); Bye(); }
        catch (ObjectDisposedException) { }
        catch (Exception e) { Log(e.ToString()); }
    }
    public override void Dispose() { if (stop) return; stop = true; if (!thread.Join(1500)) Log("slow to close"); base.Dispose(); Log($"closed: {wifi} letters"); }
    protected override void Got(Peer p, byte[] d)
    {
        if (d.Length == 0) return; var m = members.FirstOrDefault(x => x.P == p);
        if (d[0] == Join) { if (m == null) Enter(p, d); return; }
        if (m == null) return;   // (not let in: nothing of it goes on)
        switch (d[0])
        {
            case Game: { var r = new RoomIn(d); m.Game = r.T(); m.GameId = r.N64(); m.Plays = m.Game != "" || m.GameId != 0; Log($"{m.Nick} has {m.GameId:X16}"); Tell(); break; }
            // (kind, what, channel, from [6], to [6]: all FF for everybody)
            case Wifi:
                if (d.Length < 15) return; if (wifi++ == 0) Log($"{m.Nick}: the first letter"); var to = d.AsSpan(9, 6);
                if (to.IndexOfAnyExcept((byte)0xFF) < 0) { foreach (var x in members) if (x != m) Send(x.P, d); } else foreach (var x in members) if (x.Mac.AsSpan().SequenceEqual(to)) { Send(x.P, d); break; }
                break;
        }
    }
    void Enter(Peer p, byte[] d)
    {
        var r = new RoomIn(d); var nick = r.T(); r.T(); var mac = r.Raw(6).ToArray(); var ver = r.N32(); var word = r.T();
        if (word != pass) { Send(p, new[] { WrongPass }); Log("a wrong password"); return; }
        if (ver != Version) { Send(p, new RoomOut(WrongVersion).N32(Version).Done); Log("another kind of room asked for: " + ver); return; }
        // (the same name with the password: the same side again, its emulator closed without a word. The new one takes its place)
        if (members.FirstOrDefault(x => x.Nick == nick) is { } old) { Log($"{nick} is back"); members.Remove(old); Drop(old.P); }
        if (members.Count >= Most) { Send(p, new[] { Full }); return; }
        // (the console's own address, but never the same two: a player may have carried their files from one PC to the other)
        if (mac.All(x => x == 0xFF) || members.Any(x => x.Mac.SequenceEqual(mac))) { mac = RandomNumberGenerator.GetBytes(6); mac[0] = 0x00; mac[1] = 0x1F; mac[2] = 0x32; }
        foreach (var x in members) Send(x.P, new RoomOut(Status).B(1).T(nick).T("").Done);
        members.Add(new Member { P = p, Nick = nick, Mac = mac }); Tell(); Send(p, new RoomOut(Joined).Raw(mac).Done); Log($"{nick} is in");
    }
    void Tell()
    {
        var o = new RoomOut(Info).T("Oasis Play").T("").N32(Most).N16(Port).T("").T("").N32((uint)members.Count);
        foreach (var x in members) o.T(x.Nick).Raw(x.Mac).T(x.Game).N64(x.GameId).T("").T("").T("");
        var b = o.Done; foreach (var x in members) Send(x.P, b); count = members.Count; games = members.Where(x => x.Plays).Select(x => (x.Nick, $"{x.GameId:X16} ")).ToArray();
    }
    protected override void Left(Peer p)
    {
        if (members.FirstOrDefault(x => x.P == p) is not { } m) return; members.Remove(m); Log($"{m.Nick} left"); if (stop) return;
        foreach (var x in members) Send(x.P, new RoomOut(Status).B(2).T(m.Nick).T("").Done); Tell();
    }
}
