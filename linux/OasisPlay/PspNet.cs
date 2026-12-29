// A PSP game's own online ("Infrastructure" in its menu), with people anywhere, Windows and Linux the same. Sony's servers are gone; free ones run
// by fans answer for some games, and PPSSPP knows them (it reads their list itself when a game goes online). They take a name, no password.
//   RetroArch's PPSSPP core can go there but has no place for that name, so for a game picked to be played online it runs in PPSSPP itself: the
// official one, unchanged, fetched once (OnlineKit) and only when the player sets this up (Settings > Online, Setup/PspAccount.cs). Its settings are
// written new for each game by this file, and its memory stick is the core's own folder: one save, nothing copied. Played the usual way, the
// game stays in RetroArch and nothing goes out.
//   Which games: the ones those servers are said to play well, by the disc's number (data/online/psp-infra.json, made by data/tools/psp-infra.py).
//   Playing with one friend, each on their own PC, is another thing: PspPlay.cs (Ad Hoc).
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

public static class PspNet
{
    static readonly Lazy<HashSet<string>> Ids = new(() =>
    {
        var l = new HashSet<string>();
        try
        {
            using var r = new StreamReader(typeof(PspNet).Assembly.GetManifestResourceStream("online/psp-infra.json")!);
            foreach (var (_, g) in JsonNode.Parse(r.ReadToEnd())!["games"]!.AsObject()) foreach (var x in g!.AsArray()) l.Add((string)x!);
        }
        catch (Exception e) { Ui.Log("psp online: the list of games: " + e.Message); }
        return l;
    });
    static bool Listed(string rom) => Setup.GameScan.PspId(rom) is { } id && Ids.Value.Contains(id);

    /// the name this player plays online with ("" = none yet); kept beside their other sign-ins
    static string File_(string id) => Path.Combine(GameSetting.TestStore ?? Path.Combine(Paths.Root, "Tools"), "sign-in", id, "psp-name.txt");
    public static string Name(string id) { try { return File.ReadAllText(File_(id)).Trim() is var n && NameOk(n) ? n : ""; } catch { return ""; } }
    public static void SetName(string id, string name)
    {
        var f = File_(id); if (name == "") { if (File.Exists(f)) File.Delete(f); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, name);
    }
    /// what the servers take
    public static bool NameOk(string n) => Regex.IsMatch(n, "^[A-Za-z][A-Za-z0-9_-]{2,15}$");

    /// is this game asked about before it starts: one of the listed ones, with a name set up, for a player who may play with people outside the home
    public static bool Offers(string emu, string core, string rom)
    {
        try
        {
            if (!(emu == "ppsspp" || emu == "retroarch" && core == "ppsspp") || !Allowed || Mine == "" || !File.Exists(rom) || !Listed(rom)) return false;
            Ui.Log("psp online: this game can"); return true;
        }
        catch (Exception e) { Ui.Log("psp online: " + e.Message); return false; }
    }
    static bool Allowed => Players.Kind(Players.Active() ?? Players.Current()) != "child" || Players.FriendsKids;
    static string Mine => Name(Players.OnlineUser(Players.Active() ?? Players.Current()));
    public const string AskEn = "How do you want to play?", AskAr = "كيف تبغى تلعب؟";
    public static List<(string file, string en, string ar)> Ways => new() { ("", "Play normally", "العب عادي"), ("", "Play online with people", "العب أونلاين مع الناس") };
    /// what the game is started with then
    public static FriendWant Want()
    {
        var r = new PspNetRoom(Path.Combine(RoomPlay.Folder, "psp-net.txt")); foreach (var x in new[] { "", ".stop", ".up" }) File.Delete(r.Out + x);
        return new FriendWant { Kind = "online", Me = Mine, Room = r };
    }
    /// PPSSPP removed since («احذف برامج الأونلاين»): fetched again under a card that says so. false: it did not come, or was called off
    public static bool Fetch(Action<string, string> tell)
    {
        if (OnlineKit.HasPpsspp) return true;
        NewConsoles.Stop = false; NewConsoles.Percent = 0; tell("Getting the program that plays PSP games online. Only this once.", "ننزّل برنامج أونلاين PSP. مرة وحدة بس.");
        try { OnlineKit.GetPpsspp(p => { if (NewConsoles.Stop) throw new OperationCanceledException(); NewConsoles.Percent = p; }); return true; }
        catch (Exception e) { Ui.Log("psp online: " + e.Message); return false; }
        finally { NewConsoles.Percent = -1; tell("", ""); }
    }

    /// PPSSPP's own buttons, with the menu's keys (Guard.cs and Update-Emulators.ps1 write the same for the PPSSPP a game can be set to)
    public const string Buttons = "[ControlMapping]\nUp = 1-19,20-19,10-19\nDown = 1-20,20-20,10-20\nLeft = 1-21,20-21,10-21\nRight = 1-22,20-22,10-22\nCircle = 1-52,20-97,10-190\nCross = 1-54,20-96,10-189\nSquare = 1-29,20-99,10-191\nTriangle = 1-47,20-100,10-188\nStart = 1-62,20-108,10-197\nSelect = 1-50,20-109,10-196\nL = 1-45,20-102,10-194\nR = 1-51,20-103,10-195\nAn.Up = 1-37,20-4002,10-4003\nAn.Down = 1-39,20-4003,10-4002\nAn.Left = 1-38,20-4001,10-4001\nAn.Right = 1-40,20-4000,10-4000\n";
    /// and its other keys (not online: no pause, no speed)
    public const string More = "Analog limiter = 1-60\nRapidFire = 1-59\nFast-forward = 1-61,20-4036,20-4044\nPause = 1-111,20-4034,20-3,20-4046,10-109,10-104,10-4034\nPause (no menu) = 1-138\nSpeedToggle = 1-68,20-107\nAnalog speed = 10-4036\nRewind = 1-67\nToggle Debugger = 1-142\n";
}

/// PPSSPP itself, online. (A FriendRoom without a friend: the launchers start and end it, and keep the menu from stopping the game, the same way)
public sealed record PspNetRoom(string Out) : FriendRoom(false, 0, 0, Out)
{
    public override string Emu => "pspnet";
    static string Conf => Path.Combine(OnlineKit.PpssppDir, "oasis.ini"); static string Keys => Path.Combine(OnlineKit.PpssppDir, "oasis-buttons.ini");
    /// RetroArch's PPSSPP folder, this player's: PSP/SAVEDATA is in it
    static string Stick => Setup.EmuDirs.RaSavesOf("PPSSPP");
    string nick = "";
    public override void Prepare(string rom, string pad, string res)
    {
        Directory.CreateDirectory(Path.Combine(Stick, "PSP", "SAVEDATA")); Directory.CreateDirectory(Path.Combine(Stick, "PSP", "SYSTEM")); File.Delete(Path.Combine(Stick, "PSP", "SYSTEM", "FailedGraphicsBackends.txt"));   // (a start cut short asks about the graphics next time)
        var size = res switch { "handheld" => "3", "desktop" => "6", "high" => "8", _ => Usual() };
        nick = PspNet.Name(Players.OnlineUser(Players.Active() ?? Players.Current()));
        var o = new StringBuilder("[General]\nFirstRun = False\nCheckForNewVersion = False\nPauseOnLostFocus = False\nAskForExitConfirmationAfterSeconds = 0\nShowMenuBar = False\n[Graphics]\nFullScreen = True\nReplaceTextures = True\n");
        if (OperatingSystem.IsWindows()) o.Append("GraphicsBackend = ").Append(RaVideo.Driver(Paths.Root) == "vulkan" ? "3 (VULKAN)" : "2 (DIRECT3D11)").Append('\n');
        o.Append("InternalResolution = ").Append(size).Append("\niShowStatusFlags = ").Append(Paths.FpsOn ? "2" : "0").Append('\n');
        if (Environment.GetEnvironmentVariable("OASIS_TEST_SOUND") == "mute") o.Append("[Sound]\nEnable = False\n");
        // (the servers' list and address come by themselves)
        o.Append("[Network]\nEnableWlan = True\nInfrastructureAutoDNS = True\nInfrastructureUsername = ").Append(nick).Append("\n[SystemParam]\nNickName = ").Append(nick).Append('\n');
        File.WriteAllText(Conf, o.ToString(), new UTF8Encoding(false));
        File.WriteAllText(Keys, PspNet.Buttons + "Screenshot = 1-138\nMute toggle = 1-139\n", new UTF8Encoding(false));
        Log($"psp online: PPSSPP, {size}x, saves in {Stick}");
    }
    static string Usual()
    {
        try { if (Regex.Match(File.ReadAllText(Path.Combine(Setup.EmuDirs.Ra, "config", "PPSSPP", "PPSSPP.opt")), "(?m)^ppsspp_internal_resolution = \"(\\d+)x") is { Success: true } m) return Math.Clamp(int.Parse(m.Groups[1].Value) / 480, 1, 10).ToString(); } catch { }
        return "4";
    }
    public override List<string> Args(string rom, string _) => new() { "--fullscreen", "--memstick=" + Stick, "--config=" + Conf, "--controlconfig=" + Keys, rom };
    public override Dictionary<string, string> Env(string rom) => new();
    public override void Done(string rom) => Saved(rom, FilesIn(Path.Combine(Stick, "PSP", "SAVEDATA")));
}
