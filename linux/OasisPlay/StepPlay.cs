// A console's game with a friend, each on their own PC, both running the same game in step (RoomPlay.cs), Windows and Linux the same: PlayStation 1
// (PsxPlay.cs) and the ones in StepKind.All here. RetroArch runs the two over its own netplay, through our relay on the host's PC (DsLine) and the tunnel.
//   Both controllers wait the same few frames, half the way there and back, so nothing has to be run again: these consoles are too heavy for that, or
// RetroArch does not trust their states to it ("serialized"). Every now and then the two compare, and the host's state goes over when they differ.
//   In step means the same everything: the core's version (one build of each inside this program: libretro's changes nearly every day, and Windows' and
// Linux' are seldom of the same day), the game, the console's system files and every setting that changes what it does. Picture settings stay each player's own.
//   Measured 2026-12-29 (Windows and Linux, the same presses): picture and memory the same after 1200 to 1500 frames, for each of these cores.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace OasisPlay;

/// one console: way: its name in RoomPlay; core: the file, its folder in RetroArch, the build and what the two files (Windows, Linux) add up to; most: ms for a frame a PC may
/// take, 0: never too slow; check: frames between two looks at each other
public sealed record StepKind(string Way, string Core, string Folder, string Build, string Win, string Linux, string[] Files, double Most, int Check, Dictionary<string, string> Set)
{
    /// what the console is played alone with, when that is another core; the systems of ours it is for ("": any)
    public string Alone { get; init; } = "";
    public string[] Systems { get; init; } = Array.Empty<string>();
    string By => Alone == "" ? Core : Alone;
    /// two consoles with a cable between them, both in each PC's core (GbCable.cs)
    public GbCable? Cable => Way == "gb" ? GbCable.Boy : Way == "gg" ? GbCable.Gear : null;
    static readonly string Off = "disabled";
    public static readonly StepKind[] All =
    {
        // (measured: 6 ms here; the two had 58 frames a second at 6, 55 at 8.4, 51 at 11)
        new("saturn", "mednafen_saturn", "Beetle Saturn", "ccba526", "7C97688D1C7C09E66BA7CFD894DC2B69F19489246E41704260115C80693634C3", "A741A3185085352F3873AE73BF2541014550F44ECC2FE53D270BC29C386541C7",
            new[] { ".chd", ".cue", ".ccd", ".m3u" }, 9, 600, new() { ["beetle_saturn_region"] = "Auto Detect", ["beetle_saturn_cart"] = "Auto Detect", ["beetle_saturn_shared_int"] = Off, ["beetle_saturn_shared_ext"] = Off, ["beetle_saturn_multitap_port1"] = Off, ["beetle_saturn_multitap_port2"] = Off, ["beetle_saturn_midsync"] = Off, ["beetle_saturn_opposite_directions"] = Off }),
        // (its states have a few bytes of whatever was in the memory before, so they never look the same, and each look is a stop of a frame)
        new("msx", "bluemsx", "blueMSX", "036376d", "C908598A6942178568CA6C3C91C03C4C0CFB24B437567E7E699403AFBDE898D5", "914FB94AA54E24278A7DBA02C2E1B5E106E1ED5B3B8D11187932B60DA9CAD008",
            new[] { ".rom", ".mx1", ".mx2" }, 0, 1800, new() { ["bluemsx_msxtype"] = "Auto", ["bluemsx_vdp_synctype"] = "Auto", ["bluemsx_nospritelimits"] = "OFF", ["bluemsx_ym2413_enable"] = "enabled", ["bluemsx_cartmapper"] = "Auto", ["bluemsx_additional_cart"] = "None", ["bluemsx_sound_io_enable"] = Off }),
        // (32 KB of its state are never written, so it never looks the same: 2 KB go over at each look, not to be seen)
        new("a78", "prosystem", "ProSystem", "acae250", "B6778DA132B91B88E9094D91C83F4E459EB3694D53B799E4802D5BAA6D1F6DA5", "C3D9436FEE552E03308529CE157231E01CF801E7B32110ECD4BD5E4CCE121ABA",
            new[] { ".a78", ".bin" }, 0, 600, new() { ["prosystem_gamepad_dual_stick_hack"] = Off }),
        // (its states have a few unused bytes that never look the same: a state goes over at each look, 4 KB, not to be seen)
        new("gb", "sameboy", "SameBoy", "be2c352", "4041CC477D901FB387727824D83F25BDFDD4AA52F1336B2144F439B8D410611D", "2DE48824E35A276695CD5D7C7293926E4E0920A09C3F4C0BD6C53EBA350799FC",
            new[] { ".gb", ".gbc" }, 0, 600, new() { ["sameboy_link"] = "enabled", ["sameboy_model_1"] = "Auto", ["sameboy_model_2"] = "Auto", ["sameboy_rtc"] = "accurate", ["sameboy_screen_layout"] = "top-down" }) { Alone = "mgba", Systems = new[] { "gb", "gbc" } },
        // (its states are the same on both, looked at every second: nothing goes over after the start, and that is 5 KB)
        new("gg", "gearsystem", "Gearsystem", "5df4bb3", "7F6570CA486A21F519F8384E9FC3878CDD27601AD051DF596C49A80711524806", "3B1EE1D467B40A24743A70C9901F2E846D33D91BC3F709DF7EBE46DC2459FFB8",
            new[] { ".gg" }, 0, 600, GbCable.GearSet) { Systems = new[] { "gamegear" } },
    };
    public static StepKind? Of(string? way) => All.FirstOrDefault(k => k.Way == way);
    /// the console's games are played alone with this
    public static StepKind? With(string emu, string core, string sys, string file) => emu != "retroarch" ? null : All.FirstOrDefault(k => k.By == core && (k.Systems.Length == 0 || k.Systems.Contains(sys)) && (file == "" || k.Files.Contains(Path.GetExtension(file).ToLowerInvariant()) && (k.Cable?.Has(file) ?? true)));
    public bool Plays(string emu, string core) => emu == "retroarch" && core == By;
    public StepCore File_ => new(Core, Win, Linux);
    /// a system file has to be there, the same on both
    public bool Bios => Way == "saturn";
}

/// one build of a core, inside this program
public sealed record StepCore(string Name, string Win, string Linux, string Folder = "stepcore")
{
    static readonly object gate = new(); static readonly HashSet<string> put = new();
    string FileName => Name + (OperatingSystem.IsWindows() ? "_libretro.dll" : "_libretro.so");
    /// RetroArch itself is on this PC, and the core is in its place
    public bool Here { get { try { return (OperatingSystem.IsWindows() ? File.Exists(Path.Combine(Setup.EmuDirs.Ra, "retroarch.exe")) : Directory.Exists(Setup.EmuDirs.Ra)) && File.Exists(Put()); } catch (Exception e) { Ui.Log($"{Name}: {e.Message}"); return false; } } }
    /// out of this program (once; again if it was changed)
    public string Put()
    {
        lock (gate)
        {
            var f = Path.Combine(RoomPlay.Folder, Folder == "psxcore" ? "psx-core" : "cores", FileName); if (put.Contains(f) && File.Exists(f)) return f; Directory.CreateDirectory(Path.GetDirectoryName(f)!);
            if (!File.Exists(f) || Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))) != (OperatingSystem.IsWindows() ? Win : Linux)) { Out($"{Folder}/{FileName}", f + ".new"); File.Move(f + ".new", f, true); }
            put.Add(f); return f;
        }
    }
    public static void Out(string name, string to)
    {
        using var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
        using var o = File.Create(to); using var z = new System.IO.Compression.BrotliStream(s, System.IO.Compression.CompressionMode.Decompress); z.CopyTo(o);
    }
}

/// what RetroArch is started with for such a game
public abstract record StepRoom(bool Host, int Port, int Buffer, string Out) : RaRoom(Host, Port, Buffer, Out)
{
    /// the core by the name RetroArch knows, and the file of ours; the emulator a game played alone goes with here: whose save it is (the launchers say)
    public abstract string CoreFile { get; }
    public abstract override string CorePath();
    public virtual string Was { get; set; } = "retroarch";
    public abstract bool Fits(string emu, string core);
    public static bool Is(string core) => core == PsxRoom.CoreName || StepKind.All.Any(k => k.Core == core);
    /// (the disc is part of what is kept the same: changed on the host's side it changes on the friend's within ten seconds, the other way round it is put back)
    public const string NoDisc = "The one who invited you changes the disc, for both of you|اللي دعاك هو يبدّل القرص، ويتبدّل عندكم الاثنين";
    protected virtual int Check => 600;
    protected abstract void Give(string rom);
    protected abstract void Back();
    /// the system files are the ones of this start (else: the player's own folder)
    protected virtual bool OwnSystem => true;
    protected virtual List<string> Extra() => new();
    public override List<string> Args(string rom, string nick) => Host ? new() { "-H" } : new() { "-C", $"127.0.0.1|{Port}" };
    static string Slash(string p) => p.Replace('\\', '/');
    protected override List<string> Own(string rom, string nick)
    {
        Give(rom); string states = Path.Combine(Dir, "states"); Directory.CreateDirectory(states); Directory.CreateDirectory(Path.Combine(Dir, "system"));
        var l = new List<string>
        {
            FriendPlay.NotPublic[0], "netplay_nat_traversal = \"false\"", "netplay_password = \"\"", "netplay_spectate_password = \"\"", "netplay_start_as_spectator = \"false\"", "netplay_max_connections = \"1\"", "netplay_max_ping = \"0\"",
            // (PlayStation: every 60 frames cost three frames a second; the cores' pages say their states can't be trusted between versions, here it is one build)
            $"netplay_check_frames = \"{Check}\"", $"netplay_input_latency_frames_min = \"{Buffer}\"", "netplay_input_latency_frames_range = \"0\"", "core_info_savestate_bypass = \"true\"", "run_ahead_enabled = \"false\"", "preemptive_frames_enable = \"false\"",
            $"savefile_directory = \"{Slash(Path.Combine(Dir, "saves"))}\"", $"savestate_directory = \"{Slash(states)}\"", "savefiles_in_content_dir = \"false\"", "savestates_in_content_dir = \"false\"",
            "sort_savefiles_enable = \"false\"", "sort_savefiles_by_content_enable = \"false\"", "sort_savestates_enable = \"false\"", "sort_savestates_by_content_enable = \"false\"", "autosave_interval = \"10\"",
        };
        if (OwnSystem) { l.Add($"system_directory = \"{Slash(Path.Combine(Dir, "system"))}\""); l.Add("systemfiles_in_content_dir = \"false\""); }
        if (this is KindRoom { Kind.Cable: not null }) l.AddRange(new[] { "history_list_enable = \"false\"", "content_runtime_log = \"false\"" });   // (the game's name there is p1: nothing for the player's own lists)
        l.AddRange(Extra());
        if (Host) l.AddRange(new[] { "netplay_use_mitm_server = \"true\"", "netplay_mitm_server = \"custom\"", $"netplay_custom_mitm_server = \"127.0.0.1|{Port}\"" });
        return l;
    }
    /// the friend's RetroArch gives up when the two are not in step about eleven seconds after its own start, and then plays on alone. So it starts when the host's is up,
    /// which can take longer (a slower PC, no controller yet). Seen 2026-12-29: Linux as the host, the other side gone 11.6 s after its start
    public override void Wait()
    {
        if (Host) return; var sw = Stopwatch.StartNew(); while (!Stopped && !File.Exists(Out + ".go") && sw.Elapsed.TotalSeconds < 175) Thread.Sleep(100);
        Log($"the host's side {(File.Exists(Out + ".go") ? "is up" : "never came up")}, {sw.Elapsed.TotalSeconds:0.0} s");
    }
    public override void Prepare(string rom, string pad, string res) => Wait();   // (Windows; Linux: Launcher.cs)
    public override void Done(string rom) { try { File.WriteAllText(Out + ".gone", ""); } catch (Exception e) { Log(e.Message); } Back(); }
    /// before a game played alone: one that was cut off (the PC went off) is put back first, else it would be played on from the older save, and that one lost later
    public static void AllBack() { PsxSave.Back(); StepSave.Back(); LinkSave.Back(); }
}

/// one of StepKind.All
public sealed record KindRoom(bool Host, int Port, int Buffer, string Out, StepKind Kind) : StepRoom(Host, Port, Buffer, Out)
{
    protected override string More => "step@" + Kind.Way;
    protected override string Core => Kind.Folder;
    public override string CoreFile => Kind.Core;
    public override string CorePath() => Kind.File_.Put();
    public override bool Fits(string emu, string core) => Kind.Plays(emu, core);
    public override string Dir => Path.Combine(RoomPlay.Folder, Kind.Way);
    protected override Dictionary<string, string> Set => Kind.Cable is { } c ? new(Kind.Set.Concat(c.Mine(Host))) : Kind.Set;
    protected override int Check => Kind.Check;
    protected override bool OwnSystem => Kind.Way != "msx";   // (blueMSX: its machines are in the player's folder, the same ones on both: StepKindPlay)
    protected override List<string> Extra() => new[] { 1, 2 }.SelectMany(p => new[] { $"input_libretro_device_p{p} = \"1\"", $"input_player{p}_analog_dpad_mode = \"1\"" }).Concat(Kind.Cable?.Picture(Dir) ?? Array.Empty<string>()).ToList();
    protected override void Give(string rom) { if (Kind.Cable is { } c) { c.Give(rom, Dir, Host); c.Theirs(Dir, Out); } else StepSave.Give(rom, Host ? Setup.EmuDirs.RaSavesOf(Kind.Folder) : null, Path.Combine(Dir, "saves")); }
    public override List<string> Args(string rom, string nick) => Kind.Cable is { } c ? base.Args(rom, nick).Concat(c.Args(Dir, Host)).ToList() : base.Args(rom, nick);
    public override List<string> Content(string rom) => Kind.Cable != null ? GbCable.Games(rom, Dir) : base.Content(rom);
    public override void Wait() { base.Wait(); if (Host) Kind.Cable?.Wait(this); }
    protected override void Back() => StepSave.Back();
}

/// one such game, either side
public abstract class StepPlay : RoomPlay
{
    public const int Door = DsLine.Door + 1;
    protected DsLine? line; volatile bool both, other, up;
    protected StepPlay(string tag, bool host, string rom) : base(tag, host, rom) { }
    /// (a test with both sides on one PC: the friend's side opens another port)
    internal static int Shift;
    protected int Port => host ? Door : Door + Shift;
    protected virtual int[] Doors => new[] { Door };
    protected override FriendTunnel Tunnel() => new(host, host ? 0 : Shift, tcp: Doors);
    protected override void Said(Mate m, string w) { if (w == "both") both = true; else if (w == "here") other = true; else if (w == "up") up = true; else if (w == "cut") Ui_(() => End("quiet")); }
    /// half the way there and back, and a little for a slow moment, in frames
    protected int Frames => Math.Clamp((int)Math.Ceiling((Least / 2 + 4) / 16.7), 1, 8);
    // (none is too far. This has the host wait a moment for more answers, as the first one alone can be three times too slow)
    protected override int Farthest => 5000;
    /// both play when more than this has gone through: the first thing the friend's gets is the save and the whole state
    protected virtual int First => 100 << 10;
    protected bool Slow_(bool weak, JsonNode j) { bool slow = (bool?)j["weak"] ?? false; if (!weak && !slow) return false; Mine = weak ? "weak" : ""; Theirs = slow ? "weak" : ""; return true; }
    protected override void Watch()
    {
        var sw = Stopwatch.StartNew(); var cut = new Stopwatch(); int told = 0, ups = 0; bool settled = false;
        while (!over)
        {
            Thread.Sleep(250); if (File.Exists(Room!.Out + ".gone")) { gone = "here"; Tell("bye", true); return; }
            // the host's game runs: the friend's may start (StepRoom.Wait)
            if (line is { Ready: true, Met: false }) { if (!settled) { settled = true; Settle(); } if (ups++ % 4 == 0) Tell("up"); } if (up && !File.Exists(Room.Out + ".go")) File.WriteAllText(Room.Out + ".go", "");
            // the two RetroArchs talked, and do not any more: each would play on alone, and nobody would know. (A game that was closed says so itself in a moment: ".gone", "bye")
            if (line is { } l) { if (l.Seconds > 0) cut.Reset(); else if (l.Met) { cut.Start(); if (cut.Elapsed.TotalSeconds > 8) { Log("the two are not in step any more"); Tell("cut", true); Ui_(() => End("quiet")); return; } } }
            // (as in DsPlay: the host's side sees that the two talk, and tells the friend's)
            if (line is { Seconds: > 2.5 } on && on.Moved > First && told++ % 8 == 0 && (told < 240 || !other)) { Tell("both"); both = true; }
            if (both && !started) { started = true; StepSave.InStep(); if (!host) Tell("here", true); Log($"both play, {sw.Elapsed.TotalSeconds:0} s after the way was open, {Least:0} ms, {Room.Buffer} frames"); Playing(); }
            if (!started && sw.Elapsed.TotalSeconds > 180) { Log("the game did not start in three minutes"); Ui_(() => End("program")); return; }
        }
    }
    /// the host's game runs, the friend's has not started: PlayStation needs a state taken back here (PsxPlay.cs). The others do not: their states are the same whatever lay in the
    /// memory before (Saturn, two games, leftovers put there on purpose, no press of the friend's: the same at every check, 2026-12-29), or never the same anyway (All, above)
    protected virtual void Settle() { }
    protected override void Closing() { base.Closing(); if (line is { } l) { line = null; Task.Run(l.Dispose); } }
}

public sealed class StepKindPlay : StepPlay
{
    readonly StepKind kind; string ver = "", print = "", world = "", bios = ""; bool weak; List<(string sum, string file)> sys = new();
    public StepKindPlay(StepKind kind, bool host, string rom) : base(kind.Way + " online", host, rom) => this.kind = kind;
    protected override int First => kind.Way == "saturn" ? 100 << 10 : 1 << 10;   // (a cartridge console's whole state is 1 KB)
    static Task<bool> Fast(string rom, StepKind k, string? bios) => k.Most > 0 ? PsxSpeed.Of(rom, k, bios) : Task.FromResult(true);
    /// can this PC play it in step at full speed? (before a friend is called)
    public static Task<bool> Quick(string way, string rom) => StepKind.Of(way) is { } k ? Task.Run(() => Fast(rom, k, k.Bios ? Files().FirstOrDefault().file : null)) : PsxSpeed.Of(rom);
    GbCable.Door? door;
    protected override int[] Doors => kind.Cable != null ? new[] { Door, GbCable.Port } : base.Doors;
    protected override void Closing() { base.Closing(); if (door is { } d) { door = null; d.Dispose(); } }
    protected override void Look()
    {
        ver = kind.File_.Here ? kind.Build : ""; if (ver == "") { Log("no RetroArch here"); return; }
        print = kind.Way == "saturn" ? PsxDisc.Of(rom).print : Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(rom)))[..32];
        if (kind.Bios) sys = Files(); if (kind.Way == "msx") world = Machines(); weak = !Fast(rom, kind, sys.FirstOrDefault().file).Result;
        Log($"core {ver}, {sys.Count} system files{(world != "" ? ", machines " + world : "")}{(weak ? ", too slow" : "")}");
    }
    protected override void About(JsonObject j) { j["core"] = ver; j["game"] = print; j["weak"] = weak; j["world"] = world; j["bios"] = new JsonArray(sys.Take(8).Select(b => (JsonNode?)b.sum).ToArray()); }
    protected override string Differs(Mate m, JsonNode j)
    {
        (Mine, Theirs) = (ver, (string?)j["core"] ?? ""); if (ver == "" || Theirs != Mine || (string?)j["world"] != world) return "version";
        if ((string?)j["game"] is not { Length: > 0 } g || g != print) return "game";
        if (Slow_(weak, j)) return "weak"; if (!kind.Bios) return "";
        var t = (j["bios"] as JsonArray)?.Select(x => (string?)x ?? "").ToHashSet() ?? new(); (Mine, Theirs) = (sys.Count > 0 ? "yes" : "", t.Count > 0 ? "yes" : "");
        bios = sys.Select(x => x.sum).Where(t.Contains).Order(StringComparer.Ordinal).FirstOrDefault() ?? ""; return bios == "" ? "bios" : "";
    }
    protected override FriendRoom Make()
    {
        var r = new KindRoom(host, Port, Frames, Path.Combine(Folder, "step.txt"), kind); var d = Path.Combine(r.Dir, "system"); if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d);
        if (bios != "") foreach (var n in Names) File.Copy(sys.First(x => x.sum == bios).file, Path.Combine(d, n));
        if (host) line = new DsLine(Door, asks: true); if (kind.Cable is { } c) door = new(host, host ? GbCable.Port : GbCable.Port + Shift, c.SaveOf(rom), r.Out, () => Ui_(() => { if (!over) End("program"); })); return r;
    }
    /// Saturn: the core opens one by the game's region, and any of them runs every game
    internal static readonly string[] Names = { "sega_101.bin", "mpr-17933.bin" };
    static List<(string sum, string file)> Files()
    {
        var l = new List<(string sum, string file)>(); var item = Setup.Bios.Items().First(i => (string?)i["id"] == "saturnbios");
        foreach (var d in Setup.Bios.Folders(item).Select(x => x.path).Append(Setup.EmuDirs.RaSystem).Distinct().Where(Directory.Exists))
            foreach (var f in new DirectoryInfo(d).EnumerateFiles().Where(f => f.Length == 512 * 1024).OrderBy(f => f.Name, StringComparer.Ordinal)) if (Setup.Bios.Known(item, f) && Setup.Bios.Sum(f) is { Length: 32 } s && !l.Any(x => x.sum == s)) l.Add((s, f.FullName));
        return l;
    }
    /// MSX: the machine the game runs on is made of files that come with RetroArch: the same ones on both?
    static string Machines()
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); int n = 0;
        foreach (var d in new[] { "Databases", "Machines/MSX", "Machines/MSX2", "Machines/MSX2+", "Machines/MSXturboR" }.Select(x => Path.Combine(Setup.EmuDirs.RaSystem, x)).Where(Directory.Exists))
            foreach (var f in Directory.GetFiles(d).OrderBy(x => Path.GetFileName(x), StringComparer.Ordinal)) { h.AppendData(System.Text.Encoding.UTF8.GetBytes(Path.GetFileName(f))); h.AppendData(File.ReadAllBytes(f)); n++; }
        return n == 0 ? "none" : Convert.ToHexString(h.GetHashAndReset())[..12];
    }
}

/// the host's own save of a console RetroArch also plays alone: its files go in before the game and come back after it, when the game saved. The friend's are not touched
public static class StepSave
{
    static void Log(string m) => Ui.Log("step save: " + m);
    static string Note => Path.Combine(RoomPlay.Folder, "step-save.json");
    /// the two were in step in this game (StepPlay.Watch). The friend's console starts empty and is only then the one with the friend's own save in it:
    /// a RetroArch that never met the host's plays on alone from nothing, and what it leaves is not to go over the real save
    static string Met => Path.Combine(RoomPlay.Folder, "step-save.met");
    public static void InStep() { try { File.WriteAllText(Met, ""); } catch (Exception e) { Log(e.Message); } }
    static bool Alone(JsonNode j) => ((string?)j["take"])?.StartsWith(".netplay") == true && !File.Exists(Met);
    static string Hash(string f) => File.Exists(f) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))) : "";
    /// (.smpc: the Saturn's clock and language: another one after every game. States and pictures are not saves of the game)
    static bool Counts(string f) => Path.GetExtension(f).ToLowerInvariant() is not (".smpc" or ".png" or ".auto") && !Path.GetExtension(f).StartsWith(".state", StringComparison.OrdinalIgnoreCase);
    static IEnumerable<string> Of(string dir, string name) => Directory.Exists(dir) ? Directory.GetFiles(dir).Where(f => Path.GetFileNameWithoutExtension(f) == name) : Array.Empty<string>();
    /// from: the folder of the host's own saves of this core; null: the friend's side
    /// take: where in dir the game leaves this player's save (two consoles at once: GbCable.cs), which is <game>.srm in from. put: where it finds it first
    public static void Give(string rom, string? from, string dir, string? take = null, string? put = null)
    {
        Back(); if (File.Exists(Note)) Keep("it could not be put back");   // (never lost: this folder is emptied now)
        File.Delete(Met); if (Directory.Exists(dir)) Directory.Delete(dir, true); string given = Path.Combine(dir, "given"); Directory.CreateDirectory(given); if (from == null) return;
        var name = Path.GetFileNameWithoutExtension(rom); var was = new JsonObject();
        foreach (var f in take != null ? Of(from, name).Where(f => Path.GetExtension(f) == ".srm") : Of(from, name)) { var n = Path.GetFileName(f); if (take == null || put != null) File.Copy(f, Path.Combine(dir, put ?? n)); File.Copy(f, Path.Combine(given, n)); was[n] = Hash(f); }
        File.WriteAllText(Note, new JsonObject { ["from"] = from, ["dir"] = dir, ["name"] = name, ["take"] = take, ["was"] = was, ["key"] = OldSpot.Key(rom) }.ToJsonString()); Log($"given: {was.Count} files");
    }
    /// what the game saved: the file, and its name in the player's own folder
    static List<(string f, string n)> News(JsonNode j)
    {
        string dir = (string)j["dir"]!, name = (string)j["name"]!; var all = (string?)j["take"] is { } take ? new[] { (f: Path.Combine(dir, take), n: name + ".srm") }.Where(x => File.Exists(x.f)) : Of(dir, name).Where(Counts).Select(f => (f, n: Path.GetFileName(f)));
        return all.Where(x => { var g = Path.Combine(dir, "given", x.n); return !Blank(x.f) && (!File.Exists(g) || !Same(x.f, g)); }).ToList();
    }
    /// (another core can have written more after the save itself: it stays)
    static bool Same(string f, string was) { byte[] b = File.ReadAllBytes(was), a = Cut(File.ReadAllBytes(f), b.Length); return b.Length >= a.Length && b.AsSpan(0, a.Length).SequenceEqual(a); }
    /// a core that always writes the largest size there is (gpSP: 128 KB): what is empty after the save's own length is not part of it
    static byte[] Cut(byte[] a, int len) => a.Length > len && len > 0 && a.AsSpan(len).IndexOfAnyExcept(a[len]) < 0 && a[len] is 0 or 0xFF ? a[..len] : a;
    /// a console makes an empty one at its first start
    internal static bool Blank(string f) { var b = File.ReadAllBytes(f); if (b.All(x => x == b[0])) return true; int head = 0; while (head + 16 <= b.Length && System.Text.Encoding.ASCII.GetString(b, head, 16) == "BackUpRam Format") head += 16; return head > 0 && b.AsSpan(head).IndexOfAnyExcept((byte)0) < 0; }
    static void Keep(string why)
    {
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(Note))!; var l = News(j);
            if (l.Count > 0) { var d = Path.Combine(RoomPlay.Folder, "step-kept", $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}"); Directory.CreateDirectory(d); foreach (var x in l) File.Copy(x.f, Path.Combine(d, x.n), true); Log($"{why}: kept in {d}"); }
        }
        catch (System.Text.Json.JsonException e) { Log(e.Message); }
        File.Delete(Note);
    }
    public static void Back()
    {
        if (!File.Exists(Note)) return;
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(Note))!; string from = (string)j["from"]!, given = Path.Combine((string)j["dir"]!, "given"); var l = News(j);
            if (Alone(j)) { Keep("the two were never in step"); return; }
            // (played alone since: that save is the newer one, and stays)
            if (l.Any(x => ((string?)j["was"]![x.n] ?? "") != Hash(Path.Combine(from, x.n)))) { Keep("the game was saved again since"); return; }
            Directory.CreateDirectory(from); var before = Path.Combine(RoomPlay.Folder, "step-before");
            foreach (var x in l)
            {
                var to = Path.Combine(from, x.n); var b = File.ReadAllBytes(x.f); var g = Path.Combine(given, x.n); if (File.Exists(g) && File.ReadAllBytes(g) is var o) { b = Cut(b, o.Length); if (o.Length > b.Length) b = b.Concat(o.Skip(b.Length)).ToArray(); }
                if (File.Exists(to)) { Directory.CreateDirectory(before); File.Copy(to, Path.Combine(before, x.n), true); } File.WriteAllBytes(to + ".new", b); File.Move(to + ".new", to, true);
            }
            if (l.Count > 0 && (string?)j["key"] is { } key) OldSpot.Saved(key); Log("back: " + (l.Count > 0 ? string.Join(", ", l.Select(x => x.n)) : "nothing new")); File.Delete(Note);
        }
        catch (Exception e) { Log(e.Message); }
    }
}
