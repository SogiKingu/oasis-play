// A Dreamcast game with a friend, each on their own PC (RoomPlay.cs), Windows and Linux the same: Flycast's own way of playing with another (GGPO).
// Flycast is an open emulator (GPL-2.0) that keeps two PCs in step by going back a few frames when the friend's buttons come late. It is the
// official one, unchanged, fetched once (OnlineKit) and used for these games only: a game played alone stays with RetroArch, whose core is made from it.
//   Flycast listens at one fixed UDP port and sends to one address: here that is the tunnel's own port on this same PC (FriendTunnel.Peer), so it
//   talks to this PC only: the friend's address does not go to it, and nothing has to get through a router.
//   It plays only when the two sides start the same: game, system file, clock memory and memory cards. So both start with Flycast's built-in system
//   (as in RetroArch here: no file is needed), the same new settings memory (Flash), and the host's memory cards (DcCard), which go to the friend's side first, through
//   the tunnel. What is saved goes back to the host's; the friend's side throws its copy away.
//   Only .chd: Flycast 2.7 compares the other kinds wrongly and turns two same games away (put right by its makers after it). Those go over the screen.
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

/// what Flycast is started with. Peer: the tunnel's address on this PC that stands for the friend; Out: ".go" says the cards are in their place (RoomPlay)
public sealed record FlycastRoom(bool Host, int Port, int Buffer, string Out, string Peer) : FriendRoom(Host, Port, Buffer, Out)
{
    public override string Emu => "flynet";
    protected override string More => Peer.Replace(':', '@');
    /// where this Flycast keeps its settings, and its cards (Windows: beside itself; Linux: where the two XDG folders of Env say)
    static string Own(string kind) => Path.Combine(OnlineKit.FlycastDir, "home", kind, "flycast");
    public static string Conf => OperatingSystem.IsWindows() ? OnlineKit.FlycastDir : Own("config");
    public static string Data => OperatingSystem.IsWindows() ? Path.Combine(OnlineKit.FlycastDir, "data") : Own("data");
    /// until the cards are in their place: at once for the host, the friend's side waits for the host's
    public override void Wait()
    {
        var sw = Stopwatch.StartNew(); while (!Stopped && !File.Exists(Out + ".go") && sw.Elapsed.TotalSeconds < 60) Thread.Sleep(50);
        if (sw.Elapsed.TotalSeconds > 1) Log($"the memory cards {(File.Exists(Out + ".go") ? "are here" : "never came")}, {sw.Elapsed.TotalSeconds:0.0} s");
    }
    public override void Prepare(string rom, string pad, string res)
    {
        Wait(); Directory.CreateDirectory(Path.Combine(Conf, "mappings")); Directory.CreateDirectory(Data); var utf = new UTF8Encoding(false);
        // the size and 16:9 as RetroArch has them for this system, unless this game has its own
        string opt = ""; try { opt = File.ReadAllText(Path.Combine(Setup.EmuDirs.Ra, "config", "Flycast", "Flycast.opt")); } catch { }
        string Of(string k) => Regex.Match(opt, $"(?m)^{k} = \"([^\"]*)\"") is { Success: true } m ? m.Groups[1].Value : "";
        string size = res switch { "handheld" => "1080", "desktop" => "1440", "high" => "2160", _ => Regex.Match(Of("reicast_internal_resolution"), @"x(\d+)$") is { Success: true } r ? r.Groups[1].Value : "1440" };
        bool wide = Wide != "" ? Wide == "on" : Of("reicast_widescreen_hack") == "enabled";
        File.WriteAllText(Path.Combine(Conf, "emu.cfg"), Config(size, wide), utf);
        // (F8 is the screenshot as in the other Flycast; its menu and its fast forward have no key: with a friend the menu's opens a chat box)
        File.WriteAllText(Path.Combine(Conf, "mappings", "SDL_Keyboard.cfg"), "[digital]\n" + string.Join('\n', Keys.Select((k, i) => $"bind{i} = {k}")) + "\n\n[emulator]\ndead_zone = 10\nmapping_name = Keyboard\nrumble_power = 100\nsaturation = 100\nversion = 3\n", utf);
        File.WriteAllBytes(Path.Combine(Data, "dc_nvmem.bin"), Flash());
        var maps = NoSelect(OperatingSystem.IsWindows() ? WinPad.Sdl2Maps() : Pads.List.Select(p => p.Mapping)); File.WriteAllLines(Path.Combine(Data, "gamecontrollerdb.txt"), maps, utf);
        Log($"Flycast: {(Host ? "host" : "friend")}, {size}p{(wide ? ", 16:9" : "")}, {maps.Count} controllers");
    }
    /// the console's settings memory, new and empty, which Flycast fills in. Only the console's own number is given: Flycast makes one up otherwise, a
    /// different one on Windows than on Linux, and the two sides would not be the same
    internal static byte[] Flash()
    {
        var b = new byte[0x20000]; Array.Fill(b, (byte)0xFF);
        // (the maker's part is there twice; without its name Flycast takes the whole for broken and starts over, with a number of its own)
        foreach (int at in new[] { 0x1A000, 0x1A0A0 }) { Encoding.ASCII.GetBytes("00000Dreamcast  ").CopyTo(b, at); Encoding.ASCII.GetBytes("OASIS1").CopyTo(b, at + 0x58); }
        return b;
    }
    static readonly string[] Keys = { "27:btn_a", "6:btn_b", "22:btn_x", "7:btn_y", "82:btn_dpad1_up", "81:btn_dpad1_down", "80:btn_dpad1_left", "79:btn_dpad1_right", "40:btn_start", "9:btn_trigger_left", "25:btn_trigger_right", "12:btn_analog_up", "14:btn_analog_down", "13:btn_analog_left", "15:btn_analog_right", "65:btn_screenshot" };
    /// The controllers as SDL has them, without Select: Flycast puts its menu there, which is a chat box over the game with a friend (the Dreamcast has no such button). Nor Home, which is this program's menu
    internal static List<string> NoSelect(IEnumerable<string> maps) => maps.Where(m => m.Contains(",back:")).Select(m => Regex.Replace(Regex.Replace(m, ",(back|guide|platform):[^,]*", ""), ",+$", "") + ",platform:" + (OperatingSystem.IsWindows() ? "Windows" : "Linux") + ",").Distinct().ToList();
    /// all of Flycast's settings that are not its own first ones. What the game itself can feel is the same on every PC; the picture is each one's own
    internal string Config(string size, bool wide)
    {
        var b = new StringBuilder("[config]\n");
        void L(string k, object v) => b.Append(k).Append(" = ").Append(v is bool y ? y ? "yes" : "no" : v).Append('\n');
        L("UseReios", true); L("PerGameVmu", false); L("Dreamcast.AutoLoadState", false); L("Dreamcast.AutoSaveState", false); L("UILanguage", "en"); L("UploadCrashLogs", false); L("DiscordPresence", false); L("FetchBoxart", false);
        L("rend.Resolution", size); L("rend.WideScreen", wide); L("rend.WidescreenGameHacks", false); L("rend.vsync", true); L("rend.ShowFPS", !OperatingSystem.IsWindows() && Paths.FpsOn && !FpsCounter.Ready);
        // (0 or 1 only: with more, Flycast 2.7 stops at the start)
        b.Append("\n[network]\n"); L("GGPO", true); L("ActAsServer", Host); L("server", Peer); L("GGPODelay", Buffer); L("GGPOAnalogAxes", 2); L("GGPOChat", false); L("Stats", false); L("EnableUPnP", false); L("DCNet", false); L("EmulateBBA", false); L("BattleCable", false); L("NetworkOutput", false);
        // each side's own player is read from the first place, whoever it is in the game; every controller of this PC is that player's
        b.Append("\n[input]\n"); for (int p = 1; p < 5; p++) { L($"device{p}", p < 3 ? 0 : 10); L($"device{p}.1", p < 3 ? 1 : 10); L($"device{p}.2", 10); }
        for (int i = 0; i < 16; i++) L($"maple_sdl_joystick_{i}", 0); L("maple_sdl_keyboard", 0); L("maple_sdl_mouse", -1);
        b.Append("\n[achievements]\n"); L("Enabled", false); b.Append("\n[window]\n"); L("fullscreen", Environment.GetEnvironmentVariable("OASIS_TEST_WINDOW") != "1");
        if (Environment.GetEnvironmentVariable("OASIS_TEST_SOUND") == "mute") { b.Append("\n[audio]\n"); L("backend", "null"); }
        return b.ToString();
    }
    public override List<string> Args(string rom, string nick) => new() { rom };
    public override Dictionary<string, string> Env(string rom)
    {
        // our menu is open over the running game: the buttons pressed in it are not the game's (Flycast would take them in the background too)
        var e = new Dictionary<string, string> { ["SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS"] = "0", ["SDL_VIDEO_MINIMIZE_ON_FOCUS_LOSS"] = "0" };
        if (OperatingSystem.IsWindows()) return e;
        e["XDG_CONFIG_HOME"] = Path.GetDirectoryName(Conf)!; e["XDG_DATA_HOME"] = Path.GetDirectoryName(Data)!; e["SDL_JOYSTICK_HIDAPI"] = Pads.Compat ? "0" : "1";
        if (Environment.GetEnvironmentVariable("DISPLAY") is { Length: > 0 }) e["SDL_VIDEODRIVER"] = "x11";   // (our menu is an X11 window: it stays over the game)
        return e;
    }
    public override void Done(string rom) { try { File.WriteAllText(Out + ".gone", ""); } catch (Exception e) { Log(e.Message); } DcCard.Back(); }
}

/// one Dreamcast game with a friend, either side
public sealed class DreamcastPlay : RoomPlay
{
    public static bool Can(string emu, string core, string sys, string file = "") => sys == "dreamcast" && (emu == "retroarch" && core == "flycast" || emu == "flycast") && (file == "" || file.EndsWith(".chd", StringComparison.OrdinalIgnoreCase)) && RuntimeInformation.ProcessArchitecture == Architecture.X64;
    readonly CardDesk? desk; readonly int web; string game = "";
    public DreamcastPlay(bool host, string rom) : base("dreamcast online", host, rom)
    {
        // the host's cards are handed out at a port of this PC only, which the tunnel opens on the friend's: a line that loses nothing
        var l = new CardDesk(0, Log); web = l.Port; if (host) desk = l; else l.Dispose();
    }
    // (Flycast gives the friend up after three seconds of silence)
    protected override FriendTunnel Tunnel() => new(host, web: web) { Patience = 4 };
    /// (the friend's side gets Flycast now, the first time: the host was told yes and waits)
    protected override void Look() { Mine = OnlineKit.FlycastVersion; game = Print(rom); if (!OnlineKit.HasFlycast) OnlineKit.GetFlycast(_ => { }); }
    /// what tells this game from any other version, as Flycast compares it: the number a .chd has of all that is in it. "": not a .chd
    public static string Print(string file)
    {
        var h = new byte[124]; using var f = File.OpenRead(file); if (f.ReadAtLeast(h, h.Length, false) < h.Length || Encoding.ASCII.GetString(h, 0, 8) != "MComprHD") return "";
        int at = BinaryPrimitives.ReadUInt32BigEndian(h.AsSpan(12)) switch { 5 => 84, 4 => 48, 3 => 80, _ => 0 }; return at == 0 ? "" : Convert.ToHexString(h, at, 20);
    }
    protected override void About(JsonObject j) { j["flycast"] = Mine; j["game"] = game; }
    protected override string Differs(Mate m, JsonNode j)
    {
        Theirs = (string?)j["flycast"] ?? ""; string g = (string?)j["game"] ?? "";
        return Theirs != Mine ? "version" : game == "" || g != game ? "game" : "";
    }
    /// Flycast goes back at most eight frames for the friend's buttons (and one is kept ahead): farther than that the game waits for them
    public override bool Slow => Least > 270;
    protected override FriendRoom Make()
    {
        var r = new FlycastRoom(host, web, 1, Path.Combine(Folder, "dreamcast.txt"), $"{mates[0].Way.Peer}"); DcCard.Give(rom, host); return r;
    }
    protected override void Watch()
    {
        var sw = Stopwatch.StartNew();
        if (host) desk!.HandOut(DcCard.Pack()); else if (!CardDesk.Fetch(web, 1 << 20, DcCard.Take, () => over, Log)) { if (over) return; Tell("bye", true); Ui_(() => End("program")); return; }
        File.WriteAllText(Room!.Out + ".go", "");
        // both Flycasts talk all the time from the moment they have found each other, and hardly at all before
        int good = 0, here = 0, there = 0; var way = mates[0].Way;
        while (!over && !started)
        {
            Thread.Sleep(500); if (Closed()) return; int h = way.FromHereNo, t = way.FromThereNo; good = h - here > 12 && t - there > 12 ? good + 1 : 0; here = h; there = t;
            if (good >= 3) { started = true; Log($"both play, {sw.Elapsed.TotalSeconds:0} s after the way was open, {Least:0} ms"); Playing(); break; }
            if (sw.Elapsed.TotalSeconds > 150) { Log("the game did not start in two and a half minutes"); Tell("bye", true); Ui_(() => End("program")); return; }
        }
        while (!over) { Thread.Sleep(200); if (Closed()) return; }
    }
    /// (closed here: the friend's side is told at once, not after this game's saves are put away)
    bool Closed() { if (!File.Exists(Room!.Out + ".gone")) return false; gone = "here"; Tell("bye", true); return true; }
    protected override void Closing() { base.Closing(); desk?.Dispose(); }
}

/// the host's memory cards: the first player's and the second's, as RetroArch keeps them for every Dreamcast game (vmu_save_A1.bin, vmu_save_B1.bin beside
/// the system files; Flycast's files are the same). Both sides play on a copy; what is saved comes back into the host's own
public static class DcCard
{
    public const int Size = 0x20000;
    static readonly string[] Names = { "vmu_save_A1.bin", "vmu_save_B1.bin" };
    // (made ready for use: its last block begins so. Saved on: the list of files, 13 blocks before the last two, has one)
    static readonly FriendCards All = new("dreamcast", Names, new[] { Size }, b => b.AsSpan(255 * 512, 16).IndexOfAnyExcept((byte)0x55) < 0, b => { for (int at = 241 * 512; at < 254 * 512; at += 32) if (b[at] != 0) return false; return true; }, () => OldSpot.Saved(OldSpot.Dreamcast));
    static string Home => Path.Combine(Setup.EmuDirs.RaSystem, "dc");
    public static void Give(string rom, bool host) => Give(rom, host, Home, FlycastRoom.Data);
    public static void Give(string rom, bool host, string home, string data) => All.Give(rom, host, Names.Select(n => Path.Combine(home, n)).ToArray(), data);
    public static byte[] Pack() => Pack(FlycastRoom.Data);
    public static byte[] Pack(string data) => All.Pack(data);
    public static void Take(byte[] all) => Take(all, FlycastRoom.Data);
    public static void Take(byte[] all, string data) => All.Take(all, data);
    public static void Back() => All.Back();
    public static bool Waiting => All.Waiting;
}
