// Two to four Game Boy Advances, or two Game Gears, with the link cable between them, on this PC's one screen: each player their own picture, their own
// controller and their own save. For two beside each other, and for a friend who joins over the screen (ScreenPlay.cs): nothing goes over the network
// here, so none of it depends on how far anybody is. Windows and Linux the same.
//   Game Boy Advance: RetroArch's newest runs several consoles in one start ("--session"), and gpSP joins them itself when there is more than one. That
// RetroArch is the one already fetched for PlayStation 2 with a friend (OnlineKit.Ps2Exe), and gpSP is in this program. It does not go over
// RetroArch's netplay ("a session"), so each on their own PC is not possible this way.
//   Game Gear: Gearsystem has the two consoles and the cable in it, and runs in the player's own RetroArch (each on their own PC: GbCable.cs).
//   Alone these games run in mGBA and Gearsystem. The first player plays on that save and it comes back after the game (StepSave). The others have one
// each of their own, kept for the next time beside the games' other saves, and the first time it is a copy of the first player's.
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OasisPlay;

public static class LinkPlay
{
    static readonly Lazy<(HashSet<string> two, HashSet<string> four, HashSet<string> none)> Boy = new(() => (GbCable.Names("online/gba-link.json", "two", "also"), GbCable.Names("online/gba-link.json", "four"), GbCable.Names("online/gba-link.json", "one", "not")));
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> found = new();   // (asked for every game of the list)
    /// games of this system can be played so
    public static bool Sys(string emu, string core, string sys) => emu == "retroarch" && (core == "mgba" && sys == "gba" && RuntimeInformation.ProcessArchitecture == Architecture.X64 || core == "gearsystem" && sys == "gamegear");
    /// how many consoles this game joins; 0: it has nothing to play over the cable (or is not known to)
    /// wait: false: a game that must be read first (not in the list) is read in the background, and is 0 until then (the games window asks while it draws)
    public static int Most(string emu, string core, string file, bool wait = true)
    {
        if (emu != "retroarch") return 0; var ext = Path.GetExtension(file).ToLowerInvariant();
        if (core == "gearsystem" && ext == ".gg") return GbCable.Gear.Has(file) ? 2 : 0;
        if (core != "mgba" || ext != ".gba" || RuntimeInformation.ProcessArchitecture != Architecture.X64) return 0;
        if (found.TryGetValue(file, out var c)) return c;
        var n = GbCable.Plain(Path.GetFileNameWithoutExtension(file)); var (two, four, none) = Boy.Value; if (none.Contains(n)) return found[file] = 0; if (four.Contains(n)) return found[file] = 4; if (two.Contains(n)) return found[file] = 2;
        // (not in the list: a translated or homemade one. Does it know where the cable is?)
        if (wait) return found[file] = Read(file);
        lock (toRead) { if (queued.Add(file)) { toRead.Enqueue(file); if (!reading) { reading = true; System.Threading.Tasks.Task.Run(ReadAll); } } }
        return 0;
    }
    static int Read(string f) { try { return Asks(File.ReadAllBytes(Path.IsPathRooted(f) ? f : Path.Combine(Paths.Root, f))) ? 2 : 0; } catch { return 0; } }
    static readonly Queue<string> toRead = new(); static readonly HashSet<string> queued = new(); static bool reading;
    /// some of the games asked about were read, and one of them at least has the cable (from a thread of its own)
    public static event Action? Found;
    static void ReadAll()
    {
        bool any = false;
        while (true)
        {
            string f; lock (toRead) { if (toRead.Count == 0) { reading = false; break; } f = toRead.Dequeue(); }
            if ((found[f] = Read(f)) > 0) any = true;
        }
        if (any) Found?.Invoke();
    }
    /// the address of the cable's control (SIOCNT), as a number in the game's own list of them
    internal static bool Asks(byte[] b) { for (int i = 0; i + 4 <= b.Length; i += 4) if (BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i)) == 0x04000128) return true; return false; }

    // ---------------- the question before such a game (both launchers), when there are two controllers or more
    public const string AskEn = "How do you want to play?", AskAr = "كيف تبغى تلعب؟";
    public static List<(string file, string en, string ar)> Ways => new() { ("", "Play alone", "العب لحالك"), ("", "Together: a console for each, with the cable", "العبوا سوا: جهاز لكل واحد، بالكيبل") };
    /// what the game is started with then: pads: the controllers there are
    public static FriendWant Want(string core, int most, int pads)
    {
        var r = new LinkRoom(core == "mgba", Path.Combine(RoomPlay.Folder, "link.txt")) { Here = Math.Clamp(pads, 2, most) }; foreach (var x in new[] { "", ".stop", ".up", ".gone" }) File.Delete(r.Out + x);
        return new FriendWant { Kind = "online", Room = r };
    }
    /// Game Boy Advance: the RetroArch for it, the first time, under a card that says so. false: it did not come, or was called off
    public static bool Fetch(LinkRoom r, Action<string, string> tell)
    {
        if (OnlineKit.Lacks(r.Way) == "") return true; NewConsoles.Stop = false; NewConsoles.Percent = 0; bool win = OperatingSystem.IsWindows();
        tell("Getting the program that joins the two consoles. Only this once." + (win ? " Windows asks you one question at the end: answer Yes." : ""), "ننزّل البرنامج اللي يوصل الجهازين ببعض. مرة وحدة بس." + (win ? " ويندوز بيسألك سؤال واحد في الأخير، اختر نعم." : ""));
        try { OnlineKit.Get(r.Way, p => { if (NewConsoles.Stop) throw new OperationCanceledException(); NewConsoles.Percent = p; }); return true; }
        catch (Exception e) { Ui.Log("link: " + e.Message); return false; }
        finally { NewConsoles.Percent = -1; tell("", ""); }
    }
    /// what our menu says beside the rows that are off
    public const string NotNow = "Not while the consoles are joined|مو متوفر وأنتم تلعبون بالكيبل";
}

/// what RetroArch is started with. (A FriendRoom without a friend, as PspNetRoom: the launchers start and end it the same way)
/// Boy: Game Boy Advance, else Game Gear
public sealed record LinkRoom(bool Boy, string Out) : RaRoom(true, 0, 0, Out)
{
    static readonly StepCore Gpsp = new("gpsp", "14D2286A3465AF5B51B48C0AC8327552E5F3976F564C80F9003ECCD6CF4C0690", "92AEF77AD8E5A8D1A069D3831C782E1705D297B7C3663EDA14D5C79031A16648");
    public string Way => Boy ? "gba" : "gg";
    public string CoreFile => Boy ? Gpsp.Name : "gearsystem";
    protected override string Core => Boy ? "gpSP" : "Gearsystem";
    public override string? CorePath() => Boy ? Gpsp.Put() : StepKind.Of("gg")!.File_.Put();
    public override string Dir => Path.Combine(RoomPlay.Folder, "link");
    /// how many consoles: one for each who plays, two at least
    public int Consoles { get => Math.Max(2, consoles); set => consoles = value; } int consoles;
    protected override Dictionary<string, string> Set => Boy ? new() { ["gpsp_serial"] = "auto", ["gpsp_frameskip"] = "disabled" }
        : new(GbCable.GearSet) { ["gearsystem_link_placement"] = "Horizontal", ["gearsystem_link_screen"] = "Both Screens", ["gearsystem_link_audio"] = "Mix" };
    string Saves_ => Path.Combine(Dir, "saves"); static string Slash(string p) => p.Replace('\\', '/');
    protected override List<string> Own(string rom, string nick)
    {
        LinkSave.Give(rom, Setup.EmuDirs.RaSavesOf(Boy ? "mGBA" : "Gearsystem"), Saves_, Consoles, Boy ? null : GbCable.Gear.Second); string states = Path.Combine(Dir, "states"); Directory.CreateDirectory(states);
        var l = new List<string>
        {
            $"savefile_directory = \"{Slash(Saves_)}\"", $"savestate_directory = \"{Slash(states)}\"", "savefiles_in_content_dir = \"false\"", "savestates_in_content_dir = \"false\"",
            "sort_savefiles_enable = \"false\"", "sort_savefiles_by_content_enable = \"false\"", "sort_savestates_enable = \"false\"", "sort_savestates_by_content_enable = \"false\"", "autosave_interval = \"10\"",
            "run_ahead_enabled = \"false\"", "preemptive_frames_enable = \"false\"", "cheevos_enable = \"false\"",
            // (the shape of the picture is the consoles' own, side by side: 22 is "as the core says")
            "aspect_ratio_index = \"22\"", "video_scale_integer = \"false\"", "video_shader_enable = \"false\"", "input_overlay_enable = \"false\"",
            // (the player's own lines for the core alone, "less input delay" for one, would come after these)
            "auto_overrides_enable = \"false\"",
            // (the copies' names, p1 and p2, are nothing for the player's own lists)
            "history_list_enable = \"false\"", "content_runtime_log = \"false\"",
        };
        for (int p = 1; p <= Consoles; p++) { l.Add($"input_libretro_device_p{p} = \"1\""); l.Add($"input_player{p}_analog_dpad_mode = \"1\""); }
        if (!Boy) return l;
        Directory.CreateDirectory(Path.Combine(Dir, "cfg")); File.WriteAllText(Path.Combine(Dir, "retroarch.cfg"), Ps2Room.Base(), new UTF8Encoding(false));
        l.AddRange(new[]
        {
            "content_history_size = \"0\"", "discord_allow = \"false\"", "check_firmware_before_loading = \"false\"", "network_cmd_enable = \"true\"", "network_cmd_port = \"55355\"", "quit_press_twice = \"false\"",
            $"video_fullscreen = \"{(Environment.GetEnvironmentVariable("OASIS_TEST_WINDOW") == "1" ? "false" : "true")}\"", "auto_remaps_enable = \"false\"", "auto_shaders_enable = \"false\"",
            $"libretro_info_path = \"{Slash(Path.Combine(OnlineKit.Ps2Dir, "info"))}\"", $"rgui_config_directory = \"{Slash(Path.Combine(Dir, "cfg"))}\"",
        });
        if (Environment.GetEnvironmentVariable("OASIS_TEST_SOUND") == "mute") l.Add("audio_driver = \"null\"");
        return l;
    }
    public override List<string> Args(string rom, string nick) => Boy ? new() : new() { "--subsystem", "gg_link_2p" };
    /// the game once for each console, under a name of its own: the saves' names come from them
    public override List<string> Content(string rom) => GbCable.Games(rom, Dir, Consoles);
    public override bool Kit => Boy;
    public override string[] Start(string cfg) => new[] { "-c", Path.Combine(Dir, "retroarch.cfg"), "--appendconfig", cfg, "-L", CorePath()!, "--session" }.Concat(Content(Rom)).ToArray();
    /// (the launchers say it: the start itself has no other place for it)
    public string Rom { get; set; } = "";
    public override void Done(string rom)
    {
        StepSave.Back(); LinkSave.Back();
        try { if (Path.Combine(Dir, "games") is var g && Directory.Exists(g)) Directory.Delete(g, true); } catch (Exception e) { Ui.Log("link: " + e.Message); }   // (a copy of the game for each console: big ones for Game Boy Advance)
    }
}

/// the saves of the players after the first
public static class LinkSave
{
    static void Log(string m) => Ui.Log("link save: " + m);
    static string Note => Path.Combine(RoomPlay.Folder, "link-save.json");
    /// beside the games' other saves, so whatever takes care of those has these too
    static string Mine(string rom, int p) => Path.Combine(Setup.EmuDirs.RaSavesOf("Link cable"), $"{Path.GetFileNameWithoutExtension(rom)} P{p}{(Path.GetExtension(rom).Equals(".gg", StringComparison.OrdinalIgnoreCase) ? " (Game Gear)" : "")}.srm");
    /// second: how the core names the second console's
    public static void Give(string rom, string from, string dir, int consoles, string? second = null)
    {
        Back(); if (File.Exists(Note)) Keep(); StepSave.Give(rom, from, dir, "p1.srm", "p1.srm"); var to = new JsonObject();
        for (int p = 2; p <= consoles; p++)
        {
            string own = Mine(rom, p), first = Path.Combine(dir, "p1.srm"), f = Path.Combine(dir, second ?? $"p{p}.srm"); if (File.Exists(own)) File.Copy(own, f); else if (File.Exists(first)) File.Copy(first, f); to[Path.GetFileName(f)] = own;
        }
        File.WriteAllText(Note, new JsonObject { ["dir"] = dir, ["to"] = to }.ToJsonString());
    }
    /// they could not be put back, and the folder is emptied now: a copy of them, as StepSave keeps the first player's
    static void Keep()
    {
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(Note))!; var d = Path.Combine(RoomPlay.Folder, "step-kept", $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}");
            foreach (var (n, t) in j["to"]!.AsObject()) if (Path.Combine((string)j["dir"]!, n) is var f && File.Exists(f) && !StepSave.Blank(f)) { Directory.CreateDirectory(d); File.Copy(f, Path.Combine(d, Path.GetFileName((string)t!)), true); Log("could not be put back: kept in " + d); }
        }
        catch (JsonException e) { Log(e.Message); }
        File.Delete(Note);
    }
    /// after the game, or before the next when it was cut off
    public static void Back()
    {
        if (!File.Exists(Note)) return;
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(Note))!; var dir = (string)j["dir"]!;
            foreach (var (n, t) in j["to"]!.AsObject())
            {
                string f = Path.Combine(dir, n), own = (string)t!; if (!File.Exists(f) || StepSave.Blank(f)) continue; var b = File.ReadAllBytes(f); if (File.Exists(own) && File.ReadAllBytes(own).AsSpan().SequenceEqual(b)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(own)!); if (File.Exists(own)) { var before = Path.Combine(RoomPlay.Folder, "step-before"); Directory.CreateDirectory(before); File.Copy(own, Path.Combine(before, Path.GetFileName(own)), true); }
                File.WriteAllBytes(own + ".new", b); File.Move(own + ".new", own, true); Log("kept: " + Path.GetFileName(own));
            }
            File.Delete(Note);
        }
        catch (Exception e) { Log(e.Message); }
    }
}
