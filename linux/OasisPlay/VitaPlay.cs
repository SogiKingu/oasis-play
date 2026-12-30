// A PS Vita game with friends, each on their own PC (RoomPlay.cs), Windows and Linux the same: the game's own Ad Hoc play, as with consoles beside each other.
//   Vita3K plays that over the home network itself: it calls all PCs of the network at once, and the others answer. So nothing of ours carries it, and it goes
// no further than one home. The two PCs find each other as for every other game (FriendTunnel), and that says too whether they are on one network (Near);
// when not, the player reads so before anything opens.
//   What has to be right for it, and is done here for this one start:
//   - which network card Vita3K uses ("adhoc-addr", a number in its own list of them): the one the friend was met on (Card);
//   - the player's name on the console: the one the friend knows, not "Player" on both;
//   - Windows: its firewall has to let the other PCs of the home reach Vita3K (VitaDoor), one question the first time.
//   Each plays on their own saves, and one can go on alone.
//   Which games: the ones Vita3K's makers have tried (data/online/vita-adhoc.json). What a game can do is locked in its file, so it can't be read there.
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

/// what Vita3K is started with. Net: this PC's address on the network the friend is on
public sealed record VitaRoom(bool Host, int Port, int Buffer, string Out, string Net = "", int Seat = 2) : FriendRoom(Host, Port, Buffer, Out)
{
    public override string Emu => "vita3k";
    protected override string More => $"{Net}@{Seat}";
    /// the name the friend knows (the launchers say)
    public string Nick { get; set; } = "";
    static string Cfg => Path.Combine(Setup.EmuDirs.VitaCfg, "config.yml");
    static string Key(string t, string k) => Regex.Match(t, $@"(?m)^{k}:[ \t]*([^\r\n]*)") is { Success: true } m ? m.Groups[1].Value.Trim() : "";
    /// what was the player's own in Vita3K's settings, from before the first change until it is put back
    static string Note => Path.Combine(RoomPlay.Folder, "vita-own.json");
    /// (after NewConsoles.Prepare: the player's own settings are written)
    public override void Prepare(string rom, string pad, string res)
    {
        try
        {
            Back(); var t = File.ReadAllText(Cfg); int card = Card(Net); Log($"Vita3K: network card {card} of {string.Join(" ", Cards().Select((_, i) => i))}");
            var user = Path.Combine(Setup.EmuDirs.VitaFs, "ux0", "user", Key(t, "user-id").Trim('"', '\''), "user.xml"); var name = Regex.Replace(Nick, "[^A-Za-z0-9_-]", ""); if (name.Length > 16) name = name[..16]; if (name == "") name = $"Player{Seat}";
            var x = File.Exists(user) ? File.ReadAllText(user) : ""; var was = NameOf(x); if (was == null) Log("Vita3K: no name to change");
            Directory.CreateDirectory(RoomPlay.Folder); File.WriteAllText(Note, new JsonObject { ["card"] = Key(t, "adhoc-addr"), ["our card"] = $"{card}", ["user"] = user, ["name"] = was, ["our name"] = name }.ToJsonString());
            File.WriteAllText(Cfg, NewConsoles.Yml(t, "adhoc-addr", $"{card}"), new UTF8Encoding(false)); if (was != null) File.WriteAllText(user, Named(x, name), new UTF8Encoding(false));
        }
        catch (Exception e) { Log("Vita3K: " + e.Message); }
    }
    static string? NameOf(string x) => Regex.Match(x, "<user [^>]*name=\"([^\"]*)\"") is { Success: true } m ? m.Groups[1].Value : null;
    /// after the game, and before the next start for one that was cut off (the PC went off): what is still ours goes back to what it was
    public static void Back()
    {
        if (!File.Exists(Note)) return;
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(Note))!; if (File.Exists(Cfg) && File.ReadAllText(Cfg) is var t && Key(t, "adhoc-addr") == (string)j["our card"]!) File.WriteAllText(Cfg, NewConsoles.Yml(t, "adhoc-addr", (string)j["card"]! is { Length: > 0 } c ? c : "0"), new UTF8Encoding(false));
            var user = (string)j["user"]!; if ((string?)j["name"] is { } n && File.Exists(user) && File.ReadAllText(user) is var x && NameOf(x) == (string)j["our name"]!) File.WriteAllText(user, Named(x, n), new UTF8Encoding(false));
            File.Delete(Note);
        }
        catch (Exception e) { Ui.Log("vita online: put back: " + e.Message); if (e is System.Text.Json.JsonException or NullReferenceException) File.Delete(Note); }
    }
    static string Named(string x, string name) => new Regex("(<user [^>]*name=\")[^\"]*").Replace(x, m => m.Groups[1].Value + name, 1);
    public override List<string> Args(string rom, string nick) => new();   // (as for every game: NewConsoles.Ready)
    public override Dictionary<string, string> Env(string rom) => new();
    public override void Done(string rom) { Back(); try { File.WriteAllText(Out + ".gone", ""); } catch (Exception e) { Log(e.Message); } }
    internal static int Card(string net) => Math.Max(0, Cards().IndexOf(net));
    /// this PC's addresses in the order Vita3K counts them (its net_utils.cpp: Windows GetAdaptersInfo, Linux getifaddrs without the PC's own)
    internal static List<string> Cards() { try { return OperatingSystem.IsWindows() ? Win() : Lin(); } catch (Exception e) { Ui.Log("network cards: " + e.Message); return new(); } }
    [DllImport("iphlpapi.dll")] static extern int GetAdaptersInfo(IntPtr b, ref int size);
    static List<string> Win()
    {
        // (IP_ADAPTER_INFO: [8 the next][...] and at 440 its addresses, each [8 the next][16 the address in letters][16 its mask])
        var l = new List<string>(); int size = 0; GetAdaptersInfo(IntPtr.Zero, ref size); if (size == 0) return l; var b = Marshal.AllocHGlobal(size += 4096);
        try { if (GetAdaptersInfo(b, ref size) == 0) for (var a = b; a != IntPtr.Zero; a = Marshal.ReadIntPtr(a)) for (var i = a + 440; i != IntPtr.Zero; i = Marshal.ReadIntPtr(i)) if (Marshal.PtrToStringAnsi(i + 8) is { } s && s != "0.0.0.0") l.Add(s); } finally { Marshal.FreeHGlobal(b); }
        return l;
    }
    [DllImport("libc")] static extern int getifaddrs(out IntPtr l); [DllImport("libc")] static extern void freeifaddrs(IntPtr l);
    static List<string> Lin()
    {
        // (ifaddrs: [8 the next][8 its name][4 flags, 8: the PC's own][at 24 the address: 2 its kind, 2: IPv4, 2, 4])
        var l = new List<string>(); if (getifaddrs(out var all) != 0) return l;
        try { for (var a = all; a != IntPtr.Zero; a = Marshal.ReadIntPtr(a)) if (Marshal.ReadIntPtr(a + 24) is var s && s != IntPtr.Zero && Marshal.ReadInt16(s) == 2 && (Marshal.ReadInt32(a + 16) & 8) == 0) { var b = new byte[4]; Marshal.Copy(s + 4, b, 0, 4); l.Add(new IPAddress(b).ToString()); } } finally { freeifaddrs(all); }
        return l;
    }
}

/// one PS Vita game with friends, any side
public sealed class VitaPlay : RoomPlay
{
    static readonly Lazy<(Dictionary<string, string> ids, HashSet<string> names)> Games = new(() =>
    {
        var ids = new Dictionary<string, string>(); var names = new HashSet<string>();
        try
        {
            using var r = new StreamReader(typeof(VitaPlay).Assembly.GetManifestResourceStream("online/vita-adhoc.json")!); var j = JsonNode.Parse(r.ReadToEnd())!;
            foreach (var (n, l) in j["more"]!.AsObject()) foreach (var x in l!.AsArray()) ids.TryAdd((string)x!, n); foreach (var n in j["names"]!.AsArray()) names.Add(Plain((string)n!));
        }
        catch (Exception e) { Ui.Log("vita online: the list of games: " + e.Message); }
        return (ids, names);
    });
    /// letters and numbers only, no accents, the article gone wherever it stands
    static string Plain(string n) => Regex.Replace(Regex.Replace(new string(n.Normalize(NormalizationForm.FormD).Where(char.IsAscii).ToArray()).ToLowerInvariant().Replace("'", "").Replace("&", " and "), @"\b(the|a|an|ps vita|psvita)\b", " "), "[^a-z0-9]", "");
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> found = new();   // (asked for every game of the list: the file is read once)
    /// the game's number, else "" (its own name says nothing then)
    static string IdOf(string file) => found.GetOrAdd(file, f => { try { f = Path.IsPathRooted(f) ? f : Path.Combine(Paths.Root, f); return File.Exists(f) ? NewConsoles.VitaId(f) ?? "" : ""; } catch { return ""; } });
    static bool Named(string file) { var n = Path.GetFileNameWithoutExtension(file); return Games.Value.names.Contains(Plain(Regex.Replace(n, @"\[[^\]]*\]|\([^)]*\)", ""))) || Games.Value.names.Contains(Plain(Regex.Replace(n, @"\[[A-Z]{4}\d{5}\]|\([^)]*\)", ""))); }
    /// file "": is there anything to play so on this system at all
    public static bool Can(string emu, string sys, string file = "") => emu == "vita3k" && sys == "psvita" && (file == "" || Named(file) || Games.Value.ids.ContainsKey(IdOf(file)));

    string id = "", ver = "", net = ""; volatile bool other;
    public VitaPlay(bool host, string rom) : base("vita online", host, rom) { }
    protected override FriendTunnel Tunnel() => new(host, tcp: Array.Empty<int>());
    public override bool GoesOnAlone => true;
    protected override void Said(Mate m, string w) { if (w == "here") other = true; }
    protected override void Look() { id = IdOf(rom); ver = id == "" ? "" : Version(id); Log($"{(id == "" ? "no number" : id)} {ver}"); }
    /// the version of the game as it is installed ("": not yet, it is at the first start)
    static string Version(string id)
    {
        foreach (var d in new[] { "patch", "app" }) { var f = Path.Combine(Setup.EmuDirs.VitaFs, "ux0", d, id, "sce_sys", "param.sfo"); if (File.Exists(f) && Setup.GameScan.Sfo(f).TryGetValue("APP_VER", out var v)) return v.TrimStart('0'); }
        return "";
    }
    protected override void About(JsonObject j) { j["id"] = id; j["ver"] = ver; }
    protected override string Differs(Mate m, JsonNode j)
    {
        if ((string?)j["id"] is { Length: > 0 } t && id != "" && t != id) return "game";
        if ((string?)j["ver"] is { Length: > 0 and < 12 } v && ver != "" && v != ver) { Mine = ver; Theirs = v; return "update"; } return "";
    }
    /// everybody is in: are they all on this PC's own network? A few seconds, for the way over it is not always the first that is found
    protected override void AllIn() => Task.Run(() =>
    {
        var sw = Stopwatch.StartNew(); while (!over && sw.Elapsed.TotalSeconds < 6) { net = ""; if (In.All(m => m.Way.Near() is { } a && (net = a) != "")) break; net = ""; Thread.Sleep(250); }
        Ui_(() => { if (over) return; if (net != "") { base.AllIn(); return; } Log("not on one network"); if (host) Tell("home", true); End("home"); });
    });
    protected override FriendRoom Make() => new VitaRoom(host, 0, 0, Path.Combine(Folder, "vita.txt"), net, Seat);
    protected override void Watch()
    {
        var sw = Stopwatch.StartNew(); DateTime up = default; int told = 0;
        while (!over)
        {
            Thread.Sleep(250); if (File.Exists(Room!.Out + ".gone")) { gone = "here"; Tell("bye", true); return; }
            // the game is up here when the emulator has stayed a while. Told again and again: one word can be lost on the way, or come before the other side listens
            if (up == default) { if (File.Exists(Room.Up)) up = DateTime.Now; }
            else if ((DateTime.Now - up).TotalSeconds > 4) { if (told++ % 8 == 0 && (told < 240 || !other)) Tell("here"); if (!started && other) { started = true; Log($"both play, {sw.Elapsed.TotalSeconds:0} s after the way was open"); Playing(); } }
            // (longer than the others: the first time a game is installed, which takes minutes, on one side or both)
            if (!started && sw.Elapsed.TotalSeconds > 900) { Log("the game did not start in 15 minutes"); Ui_(() => End("program")); return; }
        }
    }
}

/// Windows: its firewall in front of Vita3K. Other PCs of the home network must reach it, so one rule lets them (only them, only Vita3K). When Windows once asked
/// about Vita3K by itself and got no answer or a no, it wrote rules that keep everybody out, and those win over ours: they go. With the administrator's yes, once
public static class VitaDoor
{
    const string Rules = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules";
    static string Exe => Path.GetFullPath(NewConsoles.VitaExe);
    static string Rule => "Oasis Play Vita3K home network " + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Exe.ToLowerInvariant())))[..8];
    /// is our rule there, and which rules keep it out (their own names)
    static (bool ours, List<string> no) Look()
    {
        var no = new List<string>(); bool ours = false; if (!OperatingSystem.IsWindows()) return (true, no);
        using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(Rules); if (k == null) return (true, no);
        foreach (var n in k.GetValueNames())
        {
            if (k.GetValue(n) is not string s || !s.Contains("|Dir=In|", StringComparison.OrdinalIgnoreCase) || !s.Contains("|Active=TRUE|", StringComparison.OrdinalIgnoreCase)) continue;
            var app = Regex.Match(s, @"\|App=([^|]*)", RegexOptions.IgnoreCase).Groups[1].Value; if (app == "" || !Environment.ExpandEnvironmentVariables(app).Equals(Exe, StringComparison.OrdinalIgnoreCase)) continue;
            if (s.Contains("|Action=Block|", StringComparison.OrdinalIgnoreCase)) no.Add(n); else if (s.Contains($"|Name={Rule}|", StringComparison.OrdinalIgnoreCase)) ours = true;
        }
        return (ours, no);
    }
    /// nothing is in the way (also where Windows' firewall can't be read: then it is tried)
    public static bool Open { get { if (!OperatingSystem.IsWindows() || !File.Exists(Exe)) return true; try { var (ours, no) = Look(); return ours && no.Count == 0; } catch (Exception e) { Ui.Log("vita online: firewall: " + e.Message); return true; } } }
    public static bool Ask()
    {
        if (Open) return true;
        try
        {
            var (ours, no) = Look(); static string Q(string s) => "'" + Regex.Replace(s, "['\u2018-\u201B]", "$0$0") + "'";   // (PowerShell ends a text at the curly ones too)
             var ps = string.Concat(no.Select(n => $"Remove-NetFirewallRule -Name {Q(n)}; "));
            if (!ours) ps += $"New-NetFirewallRule -DisplayName {Q(Rule)} -Direction Inbound -Action Allow -Protocol UDP -Program {Q(Exe)} -RemoteAddress LocalSubnet -Profile Any | Out-Null";
            using var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(ps))) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })!; p.WaitForExit(120000); Ui.Log($"vita online: firewall: {no.Count} rules away, {(p.HasExited ? p.ExitCode.ToString() : "still going")}");
        }
        catch (Exception e) { Ui.Log("vita online: firewall: " + e.Message); }   // (Windows' question answered with no comes here)
        return Open;
    }
}
