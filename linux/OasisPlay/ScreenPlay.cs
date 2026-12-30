// A game with a friend for the systems whose games two PCs can't run in step (PlayStation, GameCube, Dreamcast, PS3...): it runs on one PC,
// the friend sees that PC's screen and plays with their own controller as the next player. They don't need the game. Windows and Linux.
//   Two known programs do the picture, both free and open (GPL-3.0): Sunshine on the PC with the game, Moonlight on the friend's. They are
//   fetched once from their own releases (OnlineKit, checked by SHA-256) and run only while a game with a friend is on:
//   - Sunshine listens on this PC only (bind_address 127.0.0.1): nobody on the network or outside reaches it, only the friend's end of
//     our own way (FriendTunnel). Keyboard and mouse from outside are off: a friend has a controller and nothing else.
//   - no PIN and no pairing windows: each game has new keys on both sides (certificates made here, passed through the friends service),
//     and they are gone after it. Neither program is left with a friend it knows.
//   - it stops when the game closes, when the friend leaves, or with Oasis Play.
//   Up to three friends at once: every one has their own way here and their own picture, and all play on the one screen.
//   The controller the friend holds appears on the game's PC as an Xbox 360 one: Windows needs a small driver for that (ViGEmBus, once,
//   with the administrator's yes), Linux has it already (/dev/uinput).
using System.Diagnostics;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json.Nodes;

namespace OasisPlay;

/// the parts, once: where they are, what is missing, fetching them
public static class OnlineKit
{
    sealed record Part(string Name, string Dir, string Url, string Sha, long Size, string Exe);
    const string Sun = "https://github.com/SunshineStream/Sunshine/releases/download/v2026.914.233613/", Moon = "https://github.com/moonlight-stream/moonlight-qt/releases/download/v6.2.0/";
    static readonly Part[] Parts = OperatingSystem.IsWindows()
        ? new[] { new Part("Sunshine", "sunshine", Sun + "Sunshine-Windows-AMD64-lite.zip", "233008e46f4c0e501a586cbfd6c4fd4a4c0d414a0b5fc7f13c070eb92ec3824b", 38060196, @"Sunshine\sunshine.exe"),
                  new Part("Moonlight", "moonlight", Moon + "MoonlightPortable-x64-6.2.0.zip", "6f91d268b41ed5ca8066d9d7578dc403b8db190991ff48f00b1700465f8f7ebf", 37242232, "Moonlight.exe") }
        : new[] { new Part("Sunshine", "sunshine", Sun + "Sunshine_2026.914.233613_x86_64.AppImage", "6f80297a853bcf8cda114ff131b5c0a8c9a4d96a2a9c3dee1f04c39c54206846", 43883000, "squashfs-root/usr/bin/sunshine"),
                  new Part("Moonlight", "moonlight", Moon + "Moonlight-6.2.0-x86_64.AppImage", "787b0dcbd42ae90620e76fb8d77d7c441ba6473a91c2d7fc3a0fc2466f992437", 54032888, "squashfs-root/AppRun") };
    const string VigemUrl = "https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/ViGEmBus_1.22.0_x64_x86_arm64.exe", VigemSha = "89220a7865076b342892f98865f3499fb7c4cfd673159e89d352c360fd014c6a"; const long VigemSize = 6278576;

    public static string Dir => Path.Combine(Paths.Root, "Tools", "online");
    static string Of(Part p) => Path.Combine(Dir, p.Dir);
    static bool Has(Part p) { try { return File.Exists(Path.Combine(Of(p), p.Exe)) && File.ReadAllText(Path.Combine(Of(p), "version.txt")).Trim() == p.Sha; } catch { return false; } }
    public static string Sunshine => Path.Combine(Of(Parts[0]), Parts[0].Exe); public static string Moonlight => Path.Combine(Of(Parts[1]), Parts[1].Exe);
    /// the friend's side needs only the one that shows the picture
    public static bool CanJoin => Has(Parts[1]);
    /// the two programs are here
    public static bool Programs => Parts.All(Has);
    /// a friend's controller can appear on this PC
    public static bool PadDriver
    {
        get
        {
            if (Environment.GetEnvironmentVariable("OASIS_PADDRIVER") is { Length: > 0 } t) return t == "1";   // (a test: 1 = said to be there, 0 = not)
            if (OperatingSystem.IsWindows()) return File.Exists(Path.Combine(Environment.SystemDirectory, "drivers", "ViGEmBus.sys"));
            try { using var f = new FileStream("/dev/uinput", FileMode.Open, FileAccess.Write); return true; } catch { return false; }
        }
    }
    public static bool Ready => Programs && PadDriver;
    /// how the screen is taken on Linux; "" = this session can't (Steam's Game Mode)
    public static string Capture => OperatingSystem.IsWindows() ? "auto" : Pads.SteamGameMode ? "" : Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is not { Length: > 0 } ? "x11"
        : (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("KDE", StringComparison.OrdinalIgnoreCase) ? "kwin" : "portal";
    public static bool CanHost => Capture != "";
    /// what is still to fetch, bytes
    public static long Missing => Parts.Where(p => !Has(p)).Sum(p => p.Size) + (OperatingSystem.IsWindows() && !PadDriver ? VigemSize : 0);
    /// the same for what this PC can do here: only joining, or both
    public static long Need(bool joinOnly) => joinOnly ? CanJoin ? 0 : Parts[1].Size : Missing;
    static void Log(string m) => Ui.Log("online parts: " + m);

    static void Check(string f, string sha) { using var s = File.OpenRead(f); if (!Convert.ToHexString(SHA256.HashData(s)).Equals(sha, StringComparison.OrdinalIgnoreCase)) { s.Dispose(); File.Delete(f); throw new Exception("not the file its makers released"); } }
    /// fetches what is missing (on a thread of its own); say: percent. Throws with the reason when something fails
    public static void Get(Action<int> say, bool joinOnly = false)
    {
        // (Settings and a game's card can both ask: the second waits for the first and shows how far it is)
        while (!one.Wait(200)) say(at);
        try { at = 0; Fetch(x => { at = x; say(x); }, joinOnly); } finally { one.Release(); }
    }
    static readonly SemaphoreSlim one = new(1); static volatile int at;
    static void Fetch(Action<int> say, bool joinOnly)
    {
        var parts = joinOnly ? new[] { Parts[1] } : Parts; Directory.CreateDirectory(Dir); long all = Math.Max(1, parts.Where(p => !Has(p)).Sum(p => p.Size)), before = 0;
        foreach (var p in parts)
        {
            if (Has(p)) continue; var d = Of(p); var file = Path.Combine(Dir, p.Url[(p.Url.LastIndexOf('/') + 1)..]);
            Net.Download(p.Url, file, (done, _, _) => say((int)((before + done) * 100 / all)), p.Size, Log); Check(file, p.Sha);
            if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d);
            if (OperatingSystem.IsWindows()) System.IO.Compression.ZipFile.ExtractToDirectory(file, d, true);
            else
            {
                File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                var psi = new ProcessStartInfo(file, "--appimage-extract") { WorkingDirectory = d, UseShellExecute = false, RedirectStandardOutput = true }; using var x = Process.Start(psi)!; x.StandardOutput.ReadToEnd(); x.WaitForExit(120000);
            }
            File.Delete(file); if (!File.Exists(Path.Combine(d, p.Exe))) throw new Exception(p.Name + " did not unpack");
            File.WriteAllText(Path.Combine(d, "version.txt"), p.Sha); before += p.Size; Log(p.Name + " is here");
        }
        say(100);
    }
    /// the controller's part, with the administrator's yes (Windows: its maker's own signed setup; Linux: a rule for /dev/uinput). false: they said no, or it failed
    public static bool GetPadDriver() { one.Wait(); try { return AskPadDriver(); } finally { one.Release(); } }
    static bool AskPadDriver()
    {
        if (PadDriver) return true;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                Directory.CreateDirectory(Dir); var f = Path.Combine(Dir, "ViGEmBus.exe"); Net.Download(VigemUrl, f, null, VigemSize, Log); Check(f, VigemSha);
                using (var p = Process.Start(new ProcessStartInfo(f, "/exenoui /qn /norestart") { UseShellExecute = true, Verb = "runas" })!) { p.WaitForExit(180000); Log("controller driver: " + (p.HasExited ? p.ExitCode.ToString() : "still going")); }
                try { File.Delete(f); } catch { }
            }
            else
            {
                const string rule = "KERNEL==\\\"uinput\\\", SUBSYSTEM==\\\"misc\\\", OPTIONS+=\\\"static_node=uinput\\\", TAG+=\\\"uaccess\\\"";
                using var p = Process.Start(new ProcessStartInfo("pkexec") { UseShellExecute = false, ArgumentList = { "sh", "-c", $"echo \"{rule}\" > /etc/udev/rules.d/60-oasis-uinput.rules && modprobe uinput; udevadm control --reload-rules; udevadm trigger --property-match=DEVNAME=/dev/uinput; udevadm settle" } })!; p.WaitForExit(180000); Log("uinput rule: " + p.ExitCode);
            }
        }
        catch (Exception e) { Log("controller driver: " + e.Message); }   // (Windows' question answered with no comes here)
        for (int i = 0; i < 10 && !PadDriver; i++) Thread.Sleep(300);
        return PadDriver;
    }
    // ---- Nintendo 64, each on their own PC (N64Play.cs): gopher64, one file; fetched the first time such a game is played, not with the two above
    // (both sides must have the same one, so it is always this version: a newer one comes with a newer Oasis Play)
    static readonly Part N64 = OperatingSystem.IsWindows()
        ? new("gopher64", "gopher64", "https://github.com/gopher64/gopher64/releases/download/v1.2.8/gopher64-windows-x86_64.exe", "3c77ae6e1296118332de941ed7ac3b9742db77c5d2af8333e531730b9a299eda", 64151872, "gopher64.exe")
        : new("gopher64", "gopher64", "https://github.com/gopher64/gopher64/releases/download/v1.2.8/gopher64-linux-x86_64", "a9cc640edad804a361df519b2a95fdfd4ac47d0486ab4a49759d6c93b91f8551", 68733880, "gopher64");
    public const string N64Version = "1.2.8";
    public static string N64Dir => Of(N64); public static string N64Exe => Path.Combine(N64Dir, N64.Exe); public static bool HasN64 => Has(N64);
    public static void GetN64(Action<int> say)
    {
        while (!one.Wait(200)) say(at);
        try
        {
            if (HasN64) { say(100); return; }
            at = 0; Directory.CreateDirectory(N64Dir); var file = Path.Combine(Dir, N64.Exe + ".new");
            Net.Download(N64.Url, file, (done, _, _) => say(at = (int)Math.Min(100, done * 100 / N64.Size)), N64.Size, Log); Check(file, N64.Sha);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            File.Move(file, N64Exe, true); File.WriteAllText(Path.Combine(N64Dir, "version.txt"), N64.Sha); Log("gopher64 is here"); say(100);
        }
        finally { one.Release(); }
    }
    // ---- 3DS, each on their own PC (ThreeDsPlay.cs): Azahar itself, as its makers released it; the first time such a game is played, always this version (as above)
    static readonly Part Azahar = OperatingSystem.IsWindows()
        ? new("Azahar", "azahar", "https://github.com/azahar-emu/azahar/releases/download/2127.1.1/azahar-windows-msvc-2127.1.1.zip", "8112649fa70d582d3df3659991b369b50278c37782cd2881d52cc462fbad22d1", 53744422, @"azahar-windows-msvc-2127.1.1\azahar.exe")
        : new("Azahar", "azahar", "https://github.com/azahar-emu/azahar/releases/download/2127.1.1/azahar.AppImage", "0338235f2391744ec4ce11b624e5d4b1ff59b344175f91d5e7d7c2c65fd59641", 135600632, "azahar.AppImage");
    public const string AzaharVersion = "2127.1.1";
    public static string AzaharExe => Path.Combine(Of(Azahar), Azahar.Exe); public static bool HasAzahar => Has(Azahar);
    /// the folder it is started in: it keeps its files in "user" there
    public static string AzaharHome => Path.GetDirectoryName(AzaharExe)!;
    public static void GetAzahar(Action<int> say) => GetOne(Azahar, say);
    static void GetOne(Part p, Action<int> say)
    {
        while (!one.Wait(200)) say(at);
        try
        {
            if (Has(p)) { say(100); return; }
            at = 0; var d = Of(p); Directory.CreateDirectory(d); var file = Path.Combine(Dir, p.Dir + ".new"); var exe = Path.Combine(d, p.Exe);
            // (a test: the files of a folder instead, checked the same)
            if (Environment.GetEnvironmentVariable("OASIS_KIT_FROM") is { Length: > 0 } t && Path.Combine(t, p.Url[(p.Url.LastIndexOf('/') + 1)..]) is var own && File.Exists(own)) File.Copy(own, file, true);
            else Net.Download(p.Url, file, (done, _, _) => say(at = (int)Math.Min(100, done * 100 / p.Size)), p.Size, Log);
            Check(file, p.Sha);
            if (p.Url.EndsWith(".7z")) { Unpack(file, d); File.Delete(file); if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(exe, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute); }
            else if (OperatingSystem.IsWindows()) { System.IO.Compression.ZipFile.ExtractToDirectory(file, d, true); File.Delete(file); }
            else
            {
                File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute); File.Move(file, exe, true);
            }
            if (!File.Exists(exe)) throw new Exception(p.Name + " did not unpack"); File.WriteAllText(Path.Combine(d, "version.txt"), p.Sha); Log(p.Name + " is here"); say(100);
        }
        finally { one.Release(); }
    }
    static void Unpack(string arc, string to)
    {
        var top = Path.GetFullPath(to) + Path.DirectorySeparatorChar; using var a = SharpCompress.Archives.ArchiveFactory.Open(arc); using var rd = a.ExtractAllEntries();   // (in the file's order: a solid .7z any other way starts over for each file)
        while (rd.MoveToNextEntry())
        {
            if (rd.Entry.IsDirectory || rd.Entry.Key == null) continue; var dst = Path.GetFullPath(Path.Combine(to, rd.Entry.Key.Replace('/', Path.DirectorySeparatorChar))); if (!dst.StartsWith(top, StringComparison.Ordinal)) throw new InvalidDataException("a bad name in the archive");
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!); using var s = rd.OpenEntryStream(); using var f = File.Create(dst); s.CopyTo(f);
        }
    }
    // ---- the PSP games' own online (PspNet.cs): PPSSPP itself, as its makers released it; when the player sets that up in Settings > Online
    static readonly Part Ppsspp = OperatingSystem.IsWindows()
        ? new("PPSSPP", "ppsspp", "https://github.com/hrydgard/ppsspp/releases/download/v2.0.2/PPSSPP-v2.0.2-Windows-x64.zip", "2daea2ef643667d199978168d4a45d15dea50a37d0136a6f5283a68855250b0c", 20742586, "PPSSPPWindows64.exe")
        : new("PPSSPP", "ppsspp", "https://github.com/hrydgard/ppsspp/releases/download/v2.0.2/PPSSPP-v2.0.2-anylinux-x86_64.AppImage", "39c8fbfa9f36794d92f674213e02c5c5ba3a3accab1cb72c6c7c1eb4f2887298", 61331557, "PPSSPP.AppImage");
    public static string PpssppDir => Of(Ppsspp); public static string PpssppExe => Path.Combine(PpssppDir, Ppsspp.Exe); public static bool HasPpsspp => Has(Ppsspp); public static long PpssppSize => Ppsspp.Size;
    public static void GetPpsspp(Action<int> say) => GetOne(Ppsspp, say);
    // ---- Dreamcast, each on their own PC (DreamcastPlay.cs): Flycast itself, as its makers released it; the first time such a game is played, always this version
    static readonly Part Flycast = OperatingSystem.IsWindows()
        ? new("Flycast", "flycast", "https://github.com/flyinghead/flycast/releases/download/v2.7/flycast-win64-2.7.zip", "7edf489ba6b3053703a18ce8233767eb71a2d89e4bda0421b312c2167a739161", 9885102, "flycast.exe")
        : new("Flycast", "flycast", "https://github.com/flyinghead/flycast/releases/download/v2.7/flycast-x86_64-2.7.AppImage", "5b9f8a636a6acb8446bc78fe96650d8cb8233ac9f8ce69665dab3f39a1cbaae1", 20396536, "flycast.AppImage");
    public const string FlycastVersion = "2.7";
    public static string FlycastDir => Of(Flycast); public static string FlycastExe => Path.Combine(FlycastDir, Flycast.Exe); public static bool HasFlycast => Has(Flycast);
    public static void GetFlycast(Action<int> say) => GetOne(Flycast, say);
    // ---- PlayStation 2, each on their own PC (Ps2Play.cs): RetroArch's newest and libretro's own core made from PCSX2, unchanged, in one file for each system.
    // One build for everybody, else the two are not in step; the first time such a game is played. The same RetroArch joins Game Boy Advances ("gba", LinkPlay.cs)
    static readonly Part Ps2 = OperatingSystem.IsWindows()
        ? new("PlayStation 2 online", "ps2", Kits + "ps2-win-x64.7z", "a8fe5c468912dcf19120820cc29da8b668ff7a2a7dcbe95d61a1f823ebbdefdb", 63051917, "retroarch.exe")
        : new("PlayStation 2 online", "ps2", Kits + "ps2-linux-x64.7z", "aba72430c7a1359f52ddb3cc4c5ada7919d7bae7f01201438725496b864d9901", 18519815, "RetroArch.AppImage");
    const string Kits = "https://github.com/SogiKingu/oasis-play/releases/download/online-kit-1/";
    public const string Ps2Version = "2026-12-29";
    public static string Ps2Dir => Of(Ps2); public static string Ps2Exe => Path.Combine(Ps2Dir, Ps2.Exe); public static bool HasPs2 => Has(Ps2);
    public static string Ps2Core => Path.Combine(Ps2Dir, OperatingSystem.IsWindows() ? "pcsx2_libretro.dll" : "pcsx2_libretro.so");
    public static void GetPs2(Action<int> say) => GetOne(Ps2, say);
    /// what a way of playing (RoomPlay.Way) needs first and is not here: "" nothing, else what to get
    public static string Lacks(string way) => way == "gopher64" && !HasN64 || way == "azahar" && !HasAzahar || way == "flycast" && !HasFlycast || way is "ps2" or "gba" && !HasPs2 || way == "vita3k" && !VitaDoor.Open ? way : "";
    public static long SizeOf(string way) => way == "azahar" ? Azahar.Size : way == "flycast" ? Flycast.Size : way is "ps2" or "gba" ? Ps2.Size : way == "vita3k" ? 0 : N64.Size;
    public static void Get(string way, Action<int> say) { if (way == "vita3k") VitaDoor.Ask(); else if (way == "azahar") GetAzahar(say); else if (way == "flycast") { GetFlycast(say); Quiet(Flycast); } else if (way is "ps2" or "gba") { GetPs2(say); Quiet(Ps2); } else { GetN64(say); Quiet(N64); } }
    /// Windows: gopher64 listens for other PCs' names (mDNS, a part of its network library, and it cannot be turned off) and Flycast at its own port,
    /// so Windows' firewall would ask about them over the first game. They need nothing from outside: a rule that keeps everything out answers that
    /// before, with the administrator's yes. No, or it failed: Windows asks by itself then, and whatever is answered the game goes on
    static bool IsQuiet(Part p)
    {
        if (!OperatingSystem.IsWindows()) return true;
        try { using var x = Process.Start(new ProcessStartInfo("netsh.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, ArgumentList = { "advfirewall", "firewall", "show", "rule", "name=" + RuleOf(p) } })!; x.StandardOutput.ReadToEnd(); x.WaitForExit(5000); return x.ExitCode == 0; } catch { return true; }
    }
    static string RuleOf(Part p) => $"Oasis Play {p.Name} {Path.Combine(Of(p), p.Exe)}";
    static void Quiet(Part p)
    {
        if (IsQuiet(p)) return;
        try
        {
            using var x = Process.Start(new ProcessStartInfo("netsh.exe", $"advfirewall firewall add rule name=\"{RuleOf(p)}\" dir=in action=block program=\"{Path.Combine(Of(p), p.Exe)}\" profile=any enable=yes") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })!; x.WaitForExit(120000); Log(p.Name + ": firewall rule: " + (x.HasExited ? x.ExitCode.ToString() : "still going"));
        }
        catch (Exception e) { Log(p.Name + ": firewall rule: " + e.Message); }
    }
    /// takes the programs away again (the driver stays: other programs may use it; Windows' own Apps list removes it)
    public static void Remove()
    {
        if (!one.Wait(0)) return;
        try { N64Save.Back(); DcCard.Back(); Ps2Card.Back(); foreach (var p in Parts.Append(N64).Append(Azahar).Append(Ppsspp).Append(Flycast).Append(Ps2)) try { if (p == N64 && N64Save.Waiting || p == Flycast && DcCard.Waiting) { Log(p.Name + " stays: a save in it is not back yet"); continue; } if (Directory.Exists(Of(p))) Directory.Delete(Of(p), true); } catch (Exception e) { Log(e.Message); } if (OperatingSystem.IsLinux()) try { File.Delete(KdeFile); } catch { } }
        finally { one.Release(); }
    }
    /// Linux, KDE: the file that lets Sunshine take the screen (ScreenPlay.Sunshine)
    public static string KdeFile => Path.Combine(Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } x ? x : Path.Combine(Paths.Home, ".local/share"), "applications", "oasis-play-screen.desktop");
    public static long OnDisk { get { try { return Directory.Exists(Dir) ? new DirectoryInfo(Dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0; } catch { return 0; } } }

    // ---- the picture's size, chosen in Settings > Online: light 720p 5 Mbit, normal 1080p 10, high 1080p 20
    /// a game that can go both ways: on this screen, as picked last (false: each on their own PC)
    static string WayFile => Path.Combine(GameSetting.TestStore ?? Paths.UserState, "online-way.txt");
    public static bool ScreenWay
    {
        get { try { return File.ReadAllText(WayFile).Trim() == "screen"; } catch { return false; } }
        set { try { if (value) File.WriteAllText(WayFile, "screen"); else File.Delete(WayFile); } catch (Exception e) { Ui.Log("online: way: " + e.Message); } }
    }
    /// how playing with a friend looks (Settings > Online): "room" one screen for all of it (as it comes), "side" a panel beside the games, "page" the friends' page (LibraryOnline.cs)
    static string LookFile => Path.Combine(GameSetting.TestStore ?? Paths.UserState, "online-look.txt"); static string? look;
    public static string Look
    {
        get { if (look != null) return look; string l; try { l = App.Args.SkipWhile(a => a != "--online-look").Skip(1).FirstOrDefault() ?? File.ReadAllText(LookFile).Trim(); } catch { l = ""; } return look = l is "side" or "page" ? l : "room"; }
        set { look = value; try { Directory.CreateDirectory(Path.GetDirectoryName(LookFile)!); File.WriteAllText(LookFile, value); } catch (Exception e) { Ui.Log("online: look: " + e.Message); } }
    }
    static string QualityFile => Path.Combine(GameSetting.TestStore ?? Paths.UserState, "online-picture.txt");
    public static string Quality { get { try { return File.ReadAllText(QualityFile).Trim() is var q && q is "light" or "high" ? q : "normal"; } catch { return "normal"; } } set { try { Directory.CreateDirectory(Path.GetDirectoryName(QualityFile)!); File.WriteAllText(QualityFile, value); } catch (Exception e) { Log(e.Message); } } }
    public static (int w, int h, int kbps) Picture => Quality switch { "light" => (1280, 720, 5000), "high" => (1920, 1080, 20000), _ => (1920, 1080, 10000) };
}

/// Windows, while a friend plays on this screen: Windows 11 itself takes a controller (Start, the taskbar, Search with its keyboard, Settings), and
/// it does not know whose controller it is. So the friend's could open them the moment the game is not in front, as while it starts: whenever
/// one of these comes to the front the game is put back at once, and if it can't be, the screen is closed to the friend
static class FriendGuard
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindow(nint h);
    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)] static extern uint GetWindowThreadProcessId(nint h, out uint p);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, nuint extra);
    static void Key(byte vk) { keybd_event(vk, 0, 0, 0); keybd_event(vk, 0, 2, 0); }
    static readonly HashSet<string> Shell = new(StringComparer.OrdinalIgnoreCase) { "explorer", "SearchHost", "SearchApp", "StartMenuExperienceHost", "ShellExperienceHost", "ShellHost", "TextInputHost", "ApplicationFrameHost", "SystemSettings", "LockApp", "GameBar", "Widgets", "WidgetBoard", "PhoneExperienceHost" };
    /// game: its window now (0: not there yet), read off the window's thread; ours: Oasis Play's own; put: it was put back for the first time; lost: it could not be
    public static void Watch(ScreenPlay p, Func<nint> game, nint ours, Action put, Action lost)
    {
        if (!OperatingSystem.IsWindows()) return;
        new Thread(() =>
        {
            nint last = ours, seen = 0; string name = ""; DateTime since = DateTime.MaxValue; bool told = false; int times = 0;
            while (p.Step == "on")
            {
                Thread.Sleep(60);
                try
                {
                    nint f = GetForegroundWindow(); if (f == 0) continue;
                    if (f != seen) { GetWindowThreadProcessId(f, out uint id); using var pr = Process.GetProcessById((int)id); seen = f; name = pr.ProcessName; }
                    if (!Shell.Contains(name)) { last = f; since = DateTime.MaxValue; continue; }
                    if (since == DateTime.MaxValue) { since = DateTime.Now; if (times++ < 20) Ui.Log("screen: " + name + " came to the front: the game is put back"); }
                    nint g = game(); if (g == 0) g = IsWindow(last) ? last : ours;
                    // (Start and Search give the front to nobody while they are open: Esc closes them, sent only while they are the ones in front)
                    if (name != "explorer" && (DateTime.Now - since).TotalSeconds < 2 && GetForegroundWindow() == f) { Key(0x1B); Thread.Sleep(60); }
                    bool ok = WinFront.Take(g, times < 5); if (ok && !told && g != ours) { told = true; put(); }
                    if (!ok && (DateTime.Now - since).TotalSeconds > 3) { Ui.Log("screen: " + name + " stays in front: closed to the friend"); lost(); return; }
                }
                catch { seen = 0; }
            }
        }) { IsBackground = true, Name = "friend guard" }.Start();
    }
}

/// one game with friends over the screen, either side (FriendWay.cs has the way between the PCs). Everything it tells comes on the UI thread
public sealed class ScreenPlay : FriendWay
{
    public static ScreenPlay? Now;
    Process? prog; string dir = ""; readonly RSA key = RSA.Create(2048); readonly string cert; readonly string uuid = Guid.NewGuid().ToString().ToUpperInvariant(); readonly Displays.One? screen; bool watching;

    /// host: after a friend said yes; friend: after their own yes. Then Add
    /// screen: the one the games are on, when this PC has more than one (null: only one)
    public ScreenPlay(bool host, Displays.One? screen = null) : base("screen", host)
    {
        Now?.Dispose(); Now = this; this.screen = screen;
        var q = new CertificateRequest("CN=Oasis Play", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1); using var c = q.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddYears(5)); cert = c.ExportCertificatePem().Replace("\r", "") + "\n";
    }
    protected override FriendTunnel Tunnel() => new(host);
    protected override void About(JsonObject j) { j["cert"] = cert; j["id"] = uuid; }
    protected override string Differs(Mate m, JsonNode j)
    {
        if (j["cert"] == null) return ""; var pem = (string)j["cert"]!; m.Uuid = (string)j["id"]!; using (X509Certificate2.CreateFromPem(pem)) { } m.Cert = pem; if (!Guid.TryParse(m.Uuid, out _)) throw new Exception("no id"); return "";
    }
    protected override void Said(Mate m, string w) { if (w == "ready" && !host) Ui_(Watch); }
    protected override void MateOpen(Mate m) { if (!host) Task.Run(Begin); }
    protected override void AllIn() { if (host) { SayStart(); Task.Run(Begin); } }

    // ---------------- the two programs
    void Begin()
    {
        try
        {
            dir = Folder; if (Directory.Exists(dir)) Directory.Delete(dir, true);
            if (OperatingSystem.IsWindows()) Directory.CreateDirectory(dir); else Directory.CreateDirectory(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            if (host) Sunshine();
        }
        catch (Exception e) { Log(e.ToString()); Ui_(() => End("program")); }
    }
    string KeyPem => key.ExportPkcs8PrivateKeyPem().Replace("\r", "") + "\n";
    void Sunshine()
    {
        string P(string n) => Path.Combine(dir, n); var utf = new UTF8Encoding(false); var all = In;
        File.WriteAllText(P("host.crt"), cert); File.WriteAllText(P("host.key"), KeyPem);
        File.WriteAllText(P("state.json"), new JsonObject { ["root"] = new JsonObject { ["uniqueid"] = uuid, ["named_devices"] = new JsonArray(all.Select(m => (JsonNode?)new JsonObject { ["name"] = "friend" + m.Seat, ["cert"] = m.Cert, ["uuid"] = m.Uuid, ["enabled"] = "true" }).ToArray()) } }.ToJsonString(), utf);
        File.WriteAllText(P("apps.json"), "{\"env\":{},\"apps\":[{\"name\":\"Oasis\",\"image-path\":\"\"}]}", utf);
        // (its own web page on this PC wants a name and password: made up here and kept by nobody)
        var pass = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)); var salt = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        File.WriteAllText(P("login.json"), new JsonObject { ["username"] = "oasis", ["salt"] = salt, ["password"] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pass + salt))) }.ToJsonString(), utf);
        var l = new List<string>
        {
            "sunshine_name = Oasis", $"port = {FriendTunnel.Base}", "bind_address = 127.0.0.1", "address_family = ipv4", "origin_web_ui_allowed = pc", "upnp = disabled", "system_tray = disabled", "notify_pre_releases = disabled",
            $"file_state = {P("state.json")}", $"credentials_file = {P("login.json")}", $"file_apps = {P("apps.json")}", $"cert = {P("host.crt")}", $"pkey = {P("host.key")}", $"log_path = {P("sunshine.log")}",
            "keyboard = disabled", "mouse = disabled", "controller = enabled", "gamepad = x360", "native_pen_touch = disabled", "lan_encryption_mode = 0", "dd_configuration_option = disabled", $"max_bitrate = {OnlineKit.Picture.kbps * 2 / all.Length}",   // (every friend is sent a picture of their own: the same line out for all)
           
        };
        if (OperatingSystem.IsWindows()) l.AddRange(new[] { "gamepad_driver = all", "install_steam_audio_drivers = disabled" }); else { l.Add("capture = " + OnlineKit.Capture); if (screen != null) l.Add("output_name = " + screen.Id); }
        File.WriteAllLines(P("sunshine.conf"), l, utf);
        var exe = OnlineKit.Sunshine; var psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, CreateNoWindow = true, ArgumentList = { P("sunshine.conf") }, RedirectStandardOutput = true, RedirectStandardError = true };
        if (OperatingSystem.IsLinux())
        {
            var top = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(exe)!, "..", "..")); psi.WorkingDirectory = top; psi.Environment["LD_LIBRARY_PATH"] = Path.Combine(top, "usr", "lib"); psi.Environment.Remove("LD_PRELOAD");
            if (OnlineKit.Capture == "kwin")
            {
                // KDE lets a program take the screen when a .desktop file of the player's names it; and without X there it does not ask to hold the keyboard and mouse
                psi.Environment.Remove("DISPLAY"); var f = OnlineKit.KdeFile; Directory.CreateDirectory(Path.GetDirectoryName(f)!); var t = $"[Desktop Entry]\nType=Application\nName=Oasis Play screen\nNoDisplay=true\nExec={exe}\nX-KDE-Wayland-Interfaces=zkde_screencast_unstable_v1\n";
                if (!File.Exists(f) || File.ReadAllText(f) != t) { File.WriteAllText(f, t); try { using var k = Process.Start(new ProcessStartInfo("kbuildsycoca6") { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true }); k?.WaitForExit(8000); } catch { } }
            }
        }
        if (!Start(psi)) return; var sw = Stopwatch.StartNew(); bool up = false;
        void Answers()
        {
            up = false; while (!over && sw.Elapsed.TotalSeconds < 60)
            {
                if (prog is not { } p) return; if (p.HasExited) throw new Exception("Sunshine closed: " + p.ExitCode + LastWords());
                try { using var c = new TcpClient(); c.Connect("127.0.0.1", FriendTunnel.Base); up = true; break; } catch { Thread.Sleep(200); }
            }
        }
        Answers();
        // Windows, the games on another screen than the main one: Sunshine names the screens its own way, and says the names when it starts
        if (up && !over && OperatingSystem.IsWindows() && screen is { Main: false } && ScreenId(P("sunshine.log")) is { } sid) { Log("the games are on another screen: once more, on that one"); l.Add("output_name = " + sid); Stop(); File.WriteAllLines(P("sunshine.conf"), l, utf); if (!Start(psi)) return; Answers(); }
        if (over) return; if (!up) throw new Exception("Sunshine does not answer" + LastWords());
        Log($"sunshine is up, {sw.ElapsedMilliseconds} ms");
        // "ready" until the friend's program asks for the picture; the next one after it (Sunshine opens its screen for the first one)
        foreach (var m in all)
        {
            for (int i = 0; i < 150 && !over && !m.Out && m.Way.Streaming == DateTime.MinValue; i++) { m.Way.Tell("ready"); Thread.Sleep(400); }
            if (over) return; if (!m.Out && m.Way.Streaming == DateTime.MinValue) Ui_(() => Gone(m, "program")); else Thread.Sleep(700);
        }
        Ui_(() => { if (!over) To("on"); }); Guard();
    }
    /// the games' screen by Sunshine's name for it: the one at the same place
    string? ScreenId(string log)
    {
        try
        {
            using var f = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); var t = new StreamReader(f).ReadToEnd().Replace("\r", ""); int a = t.IndexOf("Currently available display devices"); if (a < 0) return null;
            a = t.IndexOf("\n[", a) + 1; int z = t.IndexOf("\n]", a); if (a <= 0 || z < 0) return null;
            foreach (var d in JsonNode.Parse(t[a..(z + 2)])!.AsArray()) if (d?["info"]?["origin_point"] is { } o && (int?)o["x"] == screen!.Area.X && (int?)o["y"] == screen.Area.Y) return (string?)d["device_id"];
        }
        catch (Exception e) { Log("screens: " + e.Message); }
        return null;
    }
    string LastWords() { try { return "; " + string.Join(" | ", File.ReadLines(Path.Combine(dir, "sunshine.log")).Where(x => x.Contains("Error") || x.Contains("Fatal")).TakeLast(3)); } catch { return ""; } }
    void Watch()
    {
        if (watching || over || dir == "") { if (dir == "" && !watching && !over) Avalonia.Threading.DispatcherTimer.RunOnce(Watch, TimeSpan.FromMilliseconds(150)); return; }
        watching = true; var h = mates[0]; Task.Run(() =>
        {
            try
            {
                // Moonlight in a folder of its own for this game (portable.dat: its settings are the ones beside it, never the player's own Moonlight)
                static string Q(string s) => "\"@ByteArray(" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + ")\"";
                var set = Path.Combine(dir, "Moonlight Game Streaming Project"); Directory.CreateDirectory(set); File.WriteAllText(Path.Combine(dir, "portable.dat"), "");
                File.WriteAllText(Path.Combine(set, "Moonlight.ini"), string.Join("\n", "[General]", "certificate=" + Q(cert), "key=" + Q(KeyPem), "uniqueid=0123456789abcdef", "mdns=false", "richpresence=false", "gamepadmouse=false", "connwarnings=false", "confwarnings=false", "detectnetblocking=false", "defaultver=2", "",
                    "[hosts]", "1\\hostname=Oasis", "1\\uuid=" + h.Uuid, "1\\manualaddress=" + FriendTunnel.Door, $"1\\manualport={FriendTunnel.Base}", "1\\srvcert=" + Q(h.Cert), "size=1", ""), new UTF8Encoding(false));
                var (w, hi, kbps) = OnlineKit.Picture; var exe = OnlineKit.Moonlight;
                var psi = new ProcessStartInfo(exe) { WorkingDirectory = dir, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                foreach (var a in new[] { "stream", h.Uuid, "Oasis",   /* (the PC by its number: a name it does not know is asked for on the network) */
                    "--resolution", $"{w}x{hi}", "--fps", "60", "--bitrate", $"{kbps}", "--packet-size", "1024", "--display-mode", "borderless", "--audio-on-host", "--no-game-optimization", "--no-quit-after", "--keep-awake", "--background-gamepad", Here > 1 ? "--multi-controller" : "--no-multi-controller",   /* (one player: any controller of theirs is that player) */
                    "--capture-system-keys", "never" }) psi.ArgumentList.Add(a);
                if (Environment.GetEnvironmentVariable("OASIS_MOON_ARGS") is { Length: > 0 } more) foreach (var a in more.Split(' ')) psi.ArgumentList.Add(a);   // (a test machine with no graphics card)
                if (OperatingSystem.IsLinux()) { psi.Environment.Remove("LD_PRELOAD"); psi.Environment.Remove("LD_LIBRARY_PATH"); }
                if (!Start(psi) || prog is not { } p) return; var sw = Stopwatch.StartNew(); while (!over && !p.HasExited && h.Way.In < 200_000 && sw.Elapsed.TotalSeconds < 60) Thread.Sleep(100);
                if (over) return; if (p.HasExited) throw new Exception("Moonlight closed: " + p.ExitCode); Log($"the picture is here, {sw.ElapsedMilliseconds} ms"); Ui_(() => To("on"));
                // Windows: the picture over this window, and with the keys: Moonlight reads the controller only while it is the one in front
                if (OperatingSystem.IsWindows()) for (int i = 0; i < 8 && !over; i++) { Thread.Sleep(250); p.Refresh(); if (!p.HasExited && p.MainWindowHandle is var pic && pic != 0 && WinFront.Take(pic)) break; }
                Guard();
            }
            catch (Exception e) { Log(e.Message); Ui_(() => End("program")); }
        });
    }
    readonly object gate = new();
    /// false: it was called off meanwhile, and nothing is running
    bool Start(ProcessStartInfo psi)
    {
        Stop(); Process p; lock (gate) { if (over) return false; p = prog = Process.Start(psi)!; } Log($"{Path.GetFileName(psi.FileName)} started ({p.Id})"); try { File.WriteAllText(PidFile, $"{p.Id} {p.ProcessName}"); } catch { }
        foreach (var s in new[] { p.StandardOutput, p.StandardError }) new Thread(() => { try { while (s.ReadLine() is { } line) if (!line.Contains("RegQuery") && (Step == "on" ? line.Contains("Error") : line.Contains("Fatal"))) Log("  " + (line.Length > 200 ? line[..200] : line)); } catch { } }) { IsBackground = true }.Start();
        return true;
    }
    /// waits for the program to close (the friend pressed its own way out, or it stopped)
    void Guard() { var p = prog; try { p?.WaitForExit(); } catch { } if (!over && p == prog) Ui_(() => End(host ? "program" : "")); }
    static string PidFile => Path.Combine(GameSetting.TestStore ?? Paths.UserState, "online-now.pid");
    /// one left from an Oasis Play that was stopped in the middle of a game: only that one, known by its number and its name
    public static void Leftover()
    {
        try { Old(); } catch { } Clean(Folder);
        static void Old()
        {
            if (!File.Exists(PidFile)) return; var t = File.ReadAllText(PidFile).Split(' ', 2); File.Delete(PidFile); using var p = Process.GetProcessById(int.Parse(t[0])); if (p.ProcessName == t[1]) { p.Kill(true); Ui.Log("screen: one left from before, stopped"); } }
    }
    void Stop()
    {
        Process? p; lock (gate) { p = prog; prog = null; } if (p == null) return;
        try { if (!p.HasExited) { p.Kill(true); p.WaitForExit(3000); } } catch (Exception e) { Log("stop: " + e.Message); }
        try { File.Delete(PidFile); } catch { }
    }
    protected override void Closing() { if (Now == this) Now = null; Task.Run(() => { Stop(); key.Dispose(); if (Now == null) Clean(dir); }); }
    /// Oasis Play closes: nothing is left running
    public static void Close() { if (Now is { } n) { n.Dispose(); n.Stop(); Clean(n.dir); } }
    /// this game's one-time keys and settings
    static void Clean(string d) { if (d == "" || Environment.GetEnvironmentVariable("OASIS_ONLINE_KEEP") == "1") return; for (int i = 0; i < 10; i++) try { if (Directory.Exists(d)) Directory.Delete(d, true); return; } catch { Thread.Sleep(200); } }
    static string Folder => Path.Combine(GameSetting.TestStore ?? Paths.UserState, "online-now");
}
