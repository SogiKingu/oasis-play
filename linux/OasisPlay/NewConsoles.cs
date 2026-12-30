// Xbox (xemu), Xbox 360 (Xenia Canary) and PS Vita (Vita3K), Windows and Linux: what each needs right before a game starts, and how it is
// started. Their other parts are where every emulator's are (WinLaunch.cs, Emulators.cs, catalog.json, Watch.ps1).
//   xemu     the console's own files (BIOS\Xbox: the boot ROM, 512 bytes, and the BIOS) and a hard disk image: the empty one xemu's makers
//            give away, one for each player, for the games save on it. Reads a disc made for it (XISO), not a whole one with the film part
//   Xenia    needs no files. A game asks for a profile and stops without one: ours is made the way Xenia makes its own, one for each
//            player (saves are under it), and "Player 2..4" when more play
//   Vita3K   the console's software (BIOS\PS Vita\PSVUPDAT.PUP, put in the first time a game starts) and the game installed on its memory
//            card: done here the first time. A .pkg needs its licence (zRIF): a text file with it beside the game
// Home: these read it themselves (xemu's and Vita3K's own menus); when Home opens our menu they get a controller without one (NoHome).
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

public static class NewConsoles
{
    public const string Xbox = "xemu", X360 = "xenia", Vita = "vita3k";
    public static bool Is(string emu) => emu is Xbox or X360 or Vita;
    /// how to start it; WhyEn / WhyAr: why it cannot be started (nothing runs)
    public sealed class Ready { public List<string> Args = new(); public Dictionary<string, string> Env = new(); public string WhyEn = "", WhyAr = ""; public string Junk = ""; public bool Stopped; }
    /// the player pressed "Stop" while a game was being got ready (WinLaunch.cs, Launcher.cs)
    public static volatile bool Stop;
    public static volatile int Percent = -1;   // how much of the game is unpacked (shown on Pickers.Busy), -1: not known
    static bool Win => OperatingSystem.IsWindows();
    static string Bios(string sys) => Path.Combine(Paths.Root, "BIOS", sys);
    static readonly UTF8Encoding Utf = new(false);

    /// say(en, ar): something that takes a while begins ("" = it is over). Not on the screen's thread
    public static Ready Prepare(string emu, string rom, Player? who, List<string> guids, List<string> maps, string res, bool homeMenu, Action<string, string> say, Action<string> log)
    {
        var r = new Ready(); Stop = false;
        if (homeMenu && NoHome(maps) is { Length: > 0 } m) { r.Env["SDL_GAMECONTROLLERCONFIG"] = m; log("Home is Oasis Play's: not the emulator's"); }
        if (res == "") res = Level(emu switch { Xbox => "xemu", X360 => "Xenia", _ => "Vita3K" });
        log($"{emu}: resolution {res}");
        switch (emu) { case Xbox: Xemu(r, rom, who, guids, res, log); break; case X360: Xenia(r, rom, who, guids.Count, res, homeMenu, log); break; case Vita: VitaGo(r, rom, who, res, say, log); break; }
        return r;
    }
    /// the picture level when the game has none of its own: the emulator's page in Settings, else this PC's
    static string Level(string id)
    {
        string? q = null; try { q = (string?)JsonNode.Parse(File.ReadAllText(Path.Combine(Paths.Root, "Tools", "emu-settings.json")))?[id]?["quality"]; } catch { }
        if (q is "handheld" or "desktop" or "high") return q;
        string l = ""; try { l = File.ReadAllText(Path.Combine(Paths.Root, "Tools", "choices-applied.txt")).Split('|')[0].Trim(); } catch { }
        l = Setup.Hardware.Resolve(l == "" ? "mid" : l, id); return l is "desktop" or "high" ? l : "handheld";
    }
    /// SDL's own list of the controllers' buttons without the Home button
    static string NoHome(List<string> maps) => string.Join("\n", maps.Where(m => m.Contains("guide:")).Select(m =>
    {
        var id = m.Split(',')[0]; if (id.Length == 32) m = id[..4] + "0000" + id[8..] + m[32..];   // (each program works out the pad's own check number: none here)
        return Regex.Replace(m, @"(?<=,)guide:[^,]*,?", "");
    }).Distinct());

    // ---------------- Xbox
    /// the boot ROM and the BIOS, whatever their names: by size (the boot ROM is 512 bytes, a BIOS 256 KB, 512 KB or 1 MB)
    static FileInfo? XboxFile(bool boot)
    {
        try
        {
            var d = new DirectoryInfo(Bios("Xbox")); if (!d.Exists) return null;
            return d.EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Where(f => !Regex.IsMatch(f.Name, @"\.(txt|md|zip|7z|rar|toml)$|eeprom", RegexOptions.IgnoreCase) && (boot ? f.Length == 512 : f.Length is 262144 or 524288 or 1048576))
                .OrderBy(f => boot ? Setup.Bios.Sum(f) == "d49c52a4102f6df7bcf8d0617ac475ed" ? 0 : 1 : f.Name.Contains("4627") ? 0 : 1).ThenBy(f => f.Name).FirstOrDefault();
        }
        catch { return null; }
    }
    /// a file of the catalog that is there although not by its name: Xbox's by size, the Vita's once it is installed. null: not one of these
    public static bool? Have(string item) => item switch
    {
        "xboxmcpx" => XboxFile(true) != null, "xboxbios" => XboxFile(false) != null,
        "vitafw" => Filled(Path.Combine(Setup.EmuDirs.VitaFs, "vs0")) || VitaOld() is { } o && Filled(Path.Combine(o, "vs0")) || Pup("PSVUPDAT.PUP") != null, "vitafont" => Filled(Path.Combine(Setup.EmuDirs.VitaFs, "sa0")) || VitaOld() is { } o && Filled(Path.Combine(o, "sa0")) || Pup("PSP2UPDAT.PUP") != null, _ => null
    };
    const string DiskUrl = "https://github.com/xemu-project/xemu-hdd-image/releases/latest/download/xbox_hdd.qcow2.zip";
    static string EmptyDisk => Path.Combine(Paths.Root, "Emulators", "xemu", "empty", "xbox_hdd.qcow2");
    public static bool HasXemu => File.Exists(Win ? Path.Combine(Setup.EmuDirs.Xemu, "xemu.exe") : Paths.Emu("xemu.AppImage"));
    /// the empty hard disk xemu's makers give away (68 KB): got with the emulator, or at the first start
    public static void GetDisk(Action<string> log)
    {
        if (File.Exists(EmptyDisk)) return; var d = Path.GetDirectoryName(EmptyDisk)!; Directory.CreateDirectory(d); var z = Path.Combine(d, "disk.zip");
        try
        {
            Net.Download(DiskUrl, z); using var a = System.IO.Compression.ZipFile.OpenRead(z);
            var e = a.Entries.First(x => x.Name.EndsWith(".qcow2", StringComparison.OrdinalIgnoreCase)); System.IO.Compression.ZipFileExtensions.ExtractToFile(e, EmptyDisk + ".part", true);
            File.Move(EmptyDisk + ".part", EmptyDisk, true); log("Xbox hard disk: the empty one is here");
        }
        finally { try { File.Delete(z); } catch { } }
    }
    static readonly byte[] XMark = Encoding.ASCII.GetBytes("MICROSOFT*XBOX*MEDIA");
    /// where an Xbox or Xbox 360 disc's games part starts: 0 (made for the emulators), 0x18300000 (a whole Xbox disc), 0xFD90000 / 0x2080000 / 0x2080000... (Xbox 360); -1 none
    internal static long XboxStart(string iso)
    {
        try
        {
            using var f = File.OpenRead(iso); var b = new byte[XMark.Length];
            foreach (var o in new[] { 0L, 0x18300000, 0xFD90000, 0x2080000, 0x89D80000 })
            { if (f.Length < o + 0x10000 + b.Length) continue; f.Position = o + 0x10000; f.ReadExactly(b); if (b.AsSpan().SequenceEqual(XMark)) return o; }
        }
        catch { }
        return -1;
    }
    /// "xbox" / "xbox360" by the disc's first program (default.xbe / default.xex); null: not a disc of theirs
    public static string? XboxDisc(string iso)
    {
        long o = XboxStart(iso); if (o < 0) return null;
        try
        {
            using var f = File.OpenRead(iso); var h = new byte[8]; f.Position = o + 0x10000 + 20; f.ReadExactly(h);
            long root = o + BitConverter.ToUInt32(h, 0) * 2048L; int len = (int)Math.Min(BitConverter.ToUInt32(h, 4), 1 << 20); if (len <= 0 || root + len > f.Length) return null;
            var d = new byte[len]; f.Position = root; f.ReadExactly(d); var t = Encoding.ASCII.GetString(d).ToLowerInvariant();
            return t.Contains("default.xbe") ? "xbox" : t.Contains("default.xex") ? "xbox360" : null;
        }
        catch { return null; }
    }
    internal static string Str(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    /// one setting of xemu.toml, in its [section]
    internal static string Set(string t, string sec, string key, string val)
    {
        var m = Regex.Match(t, $@"(?ms)^\[{Regex.Escape(sec)}\]\r?\n(.*?)(?=^\[|\z)");
        if (!m.Success) return (t.Trim() == "" ? "" : t.TrimEnd() + "\n\n") + $"[{sec}]\n{key} = {val}\n";
        var g = m.Groups[1]; var rx = new Regex($@"(?m)^{Regex.Escape(key)}[ \t]*=[^\r\n]*"); var body = rx.IsMatch(g.Value) ? rx.Replace(g.Value, _ => $"{key} = {val}", 1) : $"{key} = {val}\n" + g.Value;
        return t[..g.Index] + body + t[(g.Index + g.Length)..];
    }
    static void Xemu(Ready r, string rom, Player? who, List<string> guids, string res, Action<string> log)
    {
        var at = XboxStart(rom);
        if (at == 0x18300000)
        {
            r.WhyEn = "This is a copy of the whole Xbox disc, and the emulator reads only the games part. Turn it into an XISO file first (the extract-xiso tool does it)";
            r.WhyAr = "هذي نسخة كاملة من قرص Xbox، والمحاكي يقرأ جزء اللعبة بس. حوّلها لملف XISO أول، وأداة extract-xiso تسويها"; log("xemu: a whole disc (the games part at 0x18300000), not started"); return;
        }
        var d = Setup.EmuDirs.Xemu; Directory.CreateDirectory(d);
        var disk = Path.Combine(Setup.EmuDirs.XboxDisks, (Players.Base(who) != null ? who!.id : "main") + ".qcow2");
        var cfg = Path.Combine(d, "xemu.toml"); var t = ""; try { t = File.ReadAllText(cfg); } catch { }
        if (!Win && !File.Exists(disk) && disk.EndsWith("main.qcow2")) Before(cfg, log, () =>   // (xemu used before Oasis Play, in its own folder: its hard disk comes along, with its saves)
        {
            var m = Regex.Match(t, "(?m)^hdd_path[ \\t]*=[ \\t]*['\"]([^'\"\r\n]+)['\"]"); if (!m.Success || !File.Exists(m.Groups[1].Value)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(disk)!); File.Copy(m.Groups[1].Value, disk + ".part", true); File.Move(disk + ".part", disk); log("Xbox hard disk: a copy of the one used before: " + m.Groups[1].Value);
        });
        if (!File.Exists(disk))
        {
            try { GetDisk(log); Directory.CreateDirectory(Path.GetDirectoryName(disk)!); File.Copy(EmptyDisk, disk); log("Xbox hard disk: " + disk); }
            catch (Exception e)
            {
                log("Xbox hard disk: " + e.Message); r.WhyEn = "The Xbox needs a small file from the internet the first time. Connect, then start the game again";
                r.WhyAr = "أول مرة تلعب Xbox يحتاج ملف صغير من الإنترنت. اشبك الإنترنت وشغّل اللعبة مرة ثانية"; return;
            }
        }
        t = Set(t, "general", "show_welcome", "false"); t = Set(t, "general.updates", "check", "false");
        var shots = Path.Combine(d, "screenshots"); Directory.CreateDirectory(shots); t = Set(t, "general", "screenshot_dir", Str(shots));
        if (XboxFile(true) is { } boot) t = Set(t, "sys.files", "bootrom_path", Str(boot.FullName));
        if (XboxFile(false) is { } flash) t = Set(t, "sys.files", "flashrom_path", Str(flash.FullName));
        t = Set(t, "sys.files", "hdd_path", Str(disk));
        t = Set(t, "display.quality", "surface_scale", res switch { "high" => "4", "desktop" => "3", _ => "2" });
        t = Set(t, "display.window", "fullscreen_on_startup", "true"); t = Set(t, "display.ui", "show_menubar", "false"); t = Set(t, "display.ui", "show_notifications", "false");
        for (int i = 0; i < 4; i++) t = Set(t, "input.bindings", $"port{i + 1}", Str(i < guids.Count ? guids[i] : i == 0 ? "keyboard" : ""));   // (each player's controller in their port; nobody has one: the keyboard, else no key would do anything)
        File.WriteAllText(cfg, t, Utf);
        r.Args.AddRange(XboxArgs(rom));
    }
    internal static string[] XboxArgs(string rom) => new[] { "-full-screen", "-dvd_path", rom };

    /// Linux: an emulator's own settings from before Oasis Play, kept once beside them (<name>.before-oasis); then what comes along from there
    static void Before(string cfg, Action<string> log, Action bring)
    {
        try { var b = cfg + ".before-oasis"; if (!File.Exists(cfg) || File.Exists(b)) return; File.Copy(cfg, b); log("settings from before kept: " + b); bring(); } catch (Exception e) { log("from before: " + e.Message); }
    }

    // ---------------- Xbox 360
    /// a player's number on the console: the same every time (E0 03 and the rest from the player's id), or the one a Xenia used before has
    public static string Xuid(string id) => "E030000" + (Fnv(id) & 0x7FFFFFFF).ToString("X9");
    static uint Fnv(string s) { uint h = 2166136261; foreach (var c in Encoding.UTF8.GetBytes(s)) h = (h ^ c) * 16777619; return h; }
    static string Content => Setup.EmuDirs.XeniaContent;
    static string Account(string xuid) => Path.Combine(Content, xuid, "FFFE07D1", "00010000", xuid, "Account");
    static string Profile(string id, string name, Action<string> log)
    {
        if (id == "main" && Directory.Exists(Content))   // (Xenia used before Oasis Play: its own profile, with its saves)
            foreach (var p in Directory.GetDirectories(Content).Select(x => Path.GetFileName(x)).Where(x => Regex.IsMatch(x, "^E0[0-9A-F]{14}$") && File.Exists(Account(x))).OrderBy(x => x))
                if (!File.Exists(Path.Combine(Path.GetDirectoryName(Account(p))!, "oasis.txt"))) return p;
        var xuid = Xuid(id); var f = Account(xuid);
        if (!File.Exists(f)) { Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllBytes(f, AccountFile(name)); File.WriteAllText(Path.Combine(Path.GetDirectoryName(f)!, "oasis.txt"), id); log($"Xbox 360 profile: {xuid} ({id})"); }
        return xuid;
    }
    /// the console's "Account" file: a name only (no online), as xenia/kernel/xam/profile_manager.cc writes it
    internal static byte[] AccountFile(string name)
    {
        var key = new byte[] { 0xE1, 0xBC, 0x15, 0x9C, 0x73, 0xB1, 0xEA, 0xE9, 0xAB, 0x31, 0x70, 0xF3, 0xAD, 0x47, 0xEB, 0xF3 };
        name = Regex.Replace(name, "[^A-Za-z0-9 ]", "").Trim(); if (name == "") name = "Player"; if (name.Length > 15) name = name[..15];
        var data = new byte[8 + 0x17C]; Array.Fill(data, (byte)0xFD, 0, 8); Encoding.BigEndianUnicode.GetBytes(name).CopyTo(data, 8 + 8);   // (after the two 4-byte flags)
        var hash = HMACSHA1.HashData(key, data)[..16]; var rc = HMACSHA1.HashData(key, hash)[..16];
        var s = Enumerable.Range(0, 256).Select(x => (byte)x).ToArray(); int j = 0; for (int i = 0; i < 256; i++) { j = (j + s[i] + rc[i % 16]) & 255; (s[i], s[j]) = (s[j], s[i]); }
        int a = 0, b = 0; for (int i = 0; i < data.Length; i++) { a = (a + 1) & 255; b = (b + s[a]) & 255; (s[a], s[b]) = (s[b], s[a]); data[i] ^= s[(s[a] + s[b]) & 255]; }
        return hash.Concat(data).ToArray();
    }
    /// Windows: Xenia's own first message (a Windows message no controller can answer) is never shown: marked as read, the way Xenia marks it
    /// itself (emulator.cc: XEFLAGS, bit 1; the owner, 2026-12-29: for every user). The same in Update-Emulators.ps1 (Smoke)
    public static void XeniaQuiet()
    {
        if (!OperatingSystem.IsWindows()) return;
        try { using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Xenia"); var v = k.GetValue("XEFLAGS") is long o ? o : 0; if ((v & 1) == 0) k.SetValue("XEFLAGS", v | 1, Microsoft.Win32.RegistryValueKind.QWord); } catch (Exception e) { Ui.Log("xenia: " + e.Message); }
    }
    static void Xenia(Ready r, string rom, Player? who, int players, string res, bool home, Action<string> log)
    {
        Directory.CreateDirectory(Setup.EmuDirs.Xenia); Directory.CreateDirectory(Content); if (Win) { var p = Path.Combine(Setup.EmuDirs.Xenia, "portable.txt"); if (!File.Exists(p)) File.WriteAllText(p, ""); }
        var own = Players.Base(who) != null ? who! : null; var x = res switch { "high" => "3", "desktop" => "2", _ => "1" };
        r.Args.AddRange(new[] { "--fullscreen=true", "--discord=false", "--content_root=" + Content, $"--guide_button={(home ? "false" : "true")}", $"--draw_resolution_scale_x={x}", $"--draw_resolution_scale_y={x}", "--logged_profile_slot_0_xuid=" + Profile(own?.id ?? "main", own?.name ?? "Player", log) });
        for (int i = 1; i < Math.Min(players, 4); i++) r.Args.Add($"--logged_profile_slot_{i}_xuid=" + Profile("guest" + (i + 1), "Player " + (i + 1), log));
        r.Args.Add(rom);
    }

    // ---------------- PS Vita
    internal static string VitaExe => Win ? Path.Combine(Paths.Root, "Emulators", "Vita3K", "Vita3K.exe") : Paths.Emu("Vita3K.AppImage");
    static bool Filled(string dir) { try { return Directory.Exists(dir) && Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Any(); } catch { return false; } }
    static string? Pup(string name) { try { return Directory.Exists(Bios("PS Vita")) ? Directory.EnumerateFiles(Bios("PS Vita"), name, new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive, RecurseSubdirectories = true }).FirstOrDefault() : null; } catch { return null; } }
    static readonly Regex IdRx = new(@"PCS[A-Z]\d{5}");
    /// a Vita game's number (PCSE00023): in its name, else inside the file
    public static string? VitaId(string rom)
    {
        try
        {
            var x = Path.GetExtension(rom).ToLowerInvariant();
            if (x == ".psvita" && IdRx.Match(File.ReadAllText(rom)) is { Success: true } t) return t.Value;   // (ES-DE's own kind: a text file with the number of an installed game)
            if (IdRx.Match(Path.GetFileName(rom)) is { Success: true } n) return n.Value;
            if (x == ".pkg") { using var f = File.OpenRead(rom); var b = new byte[36]; f.Position = 0x30; f.ReadExactly(b); return IdRx.Match(Encoding.ASCII.GetString(b)) is { Success: true } p ? p.Value : null; }
            if (x is ".vpk" or ".zip" or ".7z")
            {
                using var a = SharpCompress.Archives.ArchiveFactory.Open(rom);
                foreach (var e in a.Entries) if (IdRx.Match(e.Key ?? "") is { Success: true } k) return k.Value;
                if (x != ".7z" && a.Entries.FirstOrDefault(e => (e.Key ?? "").EndsWith("sce_sys/param.sfo", StringComparison.OrdinalIgnoreCase)) is { } sfo)
                { using var s = sfo.OpenEntryStream(); using var ms = new MemoryStream(); s.CopyTo(ms); return Regex.Match(Encoding.ASCII.GetString(ms.ToArray()), @"[A-Z]{4}\d{5}") is { Success: true } q ? q.Value : null; }
            }
        }
        catch (Exception e) { Ui.Log("vita id: " + e.Message); }
        return null;
    }
    /// is this archive or .pkg a PS Vita game? (its number in it: a name alone says it only for these kinds)
    public static bool IsVita(string f)
    {
        if (f.EndsWith(".pkg", StringComparison.OrdinalIgnoreCase)) try { using var s = File.OpenRead(f); var b = new byte[36]; s.Position = 0x30; s.ReadExactly(b); return IdRx.IsMatch(Encoding.ASCII.GetString(b)); } catch { return false; }
        try { using var a = SharpCompress.Archives.ArchiveFactory.Open(f); return a.Entries.Take(5000).Any(e => (e.Key ?? "").Replace('\\', '/') is var k && (IdRx.IsMatch(k) || k.EndsWith("sce_sys/param.sfo", StringComparison.OrdinalIgnoreCase))); } catch { return false; }
    }
    /// a .pkg's licence: the zRIF text, in a file beside it (the same name with .txt or .zrif, or any text file that names it)
    static string? Zrif(string rom, string id)
    {
        var dir = Path.GetDirectoryName(rom)!; var b = Path.GetFileNameWithoutExtension(rom);
        foreach (var f in new[] { Path.Combine(dir, b + ".zrif"), Path.Combine(dir, b + ".txt"), rom + ".txt", Path.Combine(dir, id + ".txt"), Path.Combine(dir, id + ".zrif"), Path.Combine(dir, "zrif.txt") })
            try { if (File.Exists(f) && Regex.Match(File.ReadAllText(f), @"KO5ifR[A-Za-z0-9+/=]+") is { Success: true } m) return m.Value; } catch { }
        return null;
    }
    static int Run(List<string> args, Dictionary<string, string> env, int minutes, Action<string> log)
    {
        var psi = new ProcessStartInfo(VitaExe) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(VitaExe)! }; foreach (var a in args) psi.ArgumentList.Add(a);
        foreach (var (k, v) in env) psi.Environment[k] = v; Paths.AppImageEnv(psi);
        using var p = Process.Start(psi)!; var end = DateTime.Now.AddMinutes(minutes);
        while (!p.WaitForExit(200)) if (Stop || DateTime.Now > end) { try { p.Kill(true); p.WaitForExit(5000); } catch { } log(Stop ? "Vita3K: stopped by the player" : "Vita3K: took too long, stopped"); return -1; }
        log($"Vita3K {args[0]}: done ({p.ExitCode})"); return p.ExitCode;
    }
    internal static string Yml(string t, string key, string val) { var rx = new Regex($@"(?m)^{Regex.Escape(key)}:[^\r\n]*"); return rx.IsMatch(t) ? rx.Replace(t, _ => $"{key}: {val}", 1) : (t == "" || t.EndsWith('\n') ? t : t + "\n") + $"{key}: {val}\n"; }
    /// this player's user on the console (its own saves): ux0/user/NN, known by oasis.txt in it; main: 00
    static string VitaUser(Player? who)
    {
        var own = Players.Base(who) != null ? who! : null; var dir = Path.Combine(Setup.EmuDirs.VitaFs, "ux0", "user"); Directory.CreateDirectory(dir);
        string Make(string n, string id, string name)
        {
            var d = Path.Combine(dir, n); var f = Path.Combine(d, "user.xml"); if (File.Exists(f)) return n; Directory.CreateDirectory(d);
            File.WriteAllText(f, $"<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<user id=\"{n}\" name=\"{System.Security.SecurityElement.Escape(name)}\">\n\t<theme use-background=\"true\">\n\t\t<content-id>default</content-id>\n\t</theme>\n\t<start-screen type=\"default\">\n\t\t<path></path>\n\t</start-screen>\n\t<backgrounds />\n</user>\n", Utf);
            File.WriteAllText(Path.Combine(d, "oasis.txt"), id); return n;
        }
        var main = Make("00", "main", "Player"); if (own == null) return main;
        foreach (var d in Directory.GetDirectories(dir)) try { if (File.ReadAllText(Path.Combine(d, "oasis.txt")).Trim() == own.id) return Path.GetFileName(d); } catch { }
        // (p2 is 02 on every PC when it can be: the saves of two players never meet under one number in the cloud)
        if (Regex.Match(own.id, @"^p(\d{1,2})$") is { Success: true } pn && int.Parse(pn.Groups[1].Value) is > 0 and var mine && !Directory.Exists(Path.Combine(dir, mine.ToString("00")))) return Make(mine.ToString("00"), own.id, own.name);
        for (int i = 1; i < 100; i++) if (!Directory.Exists(Path.Combine(dir, i.ToString("00")))) return Make(i.ToString("00"), own.id, own.name);
        return main;
    }
    /// Linux: the folder of a Vita3K used before Oasis Play, until its things were brought along (VitaGo); null: none
    static string? VitaOld()
    {
        try
        {
            var cfg = Path.Combine(Setup.EmuDirs.VitaCfg, "config.yml"); if (Win || !File.Exists(cfg) || File.Exists(cfg + ".before-oasis")) return null;
            var m = Regex.Match(File.ReadAllText(cfg), "(?m)^pref-path:[ \\t]*[\"']?([^\"'\r\n]*)"); var old = m.Success && m.Groups[1].Value.Trim() != "" ? m.Groups[1].Value.Trim() : Path.Combine(Paths.DataHome, "Vita3K", "Vita3K");
            return Directory.Exists(old) && Path.GetFullPath(old).TrimEnd('/') != Path.GetFullPath(Setup.EmuDirs.VitaFs).TrimEnd('/') ? old : null;
        }
        catch { return null; }
    }
    static void VitaGo(Ready r, string rom, Player? who, string res, Action<string, string> say, Action<string> log)
    {
        void No(string en, string ar) { r.WhyEn = en; r.WhyAr = ar; say("", ""); log("Vita3K: not started: " + en); }
        string fs = Setup.EmuDirs.VitaFs, cfgDir = Setup.EmuDirs.VitaCfg; Directory.CreateDirectory(cfgDir); Directory.CreateDirectory(fs);
        var cfg = Path.Combine(cfgDir, "config.yml"); var t = ""; try { t = File.ReadAllText(cfg); } catch { }
        var from = VitaOld();
        if (!Win) Before(cfg, log, () =>   // (Vita3K used before Oasis Play: its saves and the console's software come along; the games are installed again from their files)
        {
            if (from is not { } old) return;
            foreach (var p in new[] { "vs0", "sa0", "os0", "ux0/user" }) if (Directory.Exists(Path.Combine(old, p)) && !Filled(Path.Combine(fs, p))) { CopyDir(Path.Combine(old, p), Path.Combine(fs, p)); log($"Vita3K from before: {p} copied"); }
        });
        var user = VitaUser(who);
        foreach (var (k, v) in new[] { ("initial-setup", "true"), ("discord-rich-presence", "false"), ("user-id", user), ("user-auto-connect", "true"), ("check-for-updates", "false"), ("boot-apps-full-screen", "true"), ("pause-on-focus-loss", "false"),
            ("show-welcome", "false"), ("warn-missing-firmware", "false"), ("keyboard-take-screenshot", "F12"), ("resolution-multiplier", res switch { "high" => "4", "desktop" => "3", _ => "2" }) }) t = Yml(t, k, v);
        if (!Win) t = Yml(t, "pref-path", Str(fs));   // (its memory card on the games' drive)
        File.WriteAllText(cfg, t, Utf);
        var id = VitaId(rom); if (id == null) { No("Couldn't tell which PS Vita game this is", "ما قدرنا نعرف وش لعبة PS Vita هذي"); return; }
        string app = Path.Combine(fs, "ux0", "app", id), tmp = Path.Combine(Paths.Root, "Updates", "vita-" + id), mark = Path.Combine(fs, "installing-" + id + ".txt");
        bool There() => File.Exists(Path.Combine(app, "eboot.bin"));
        // an installation that was cut (the game closed, the PC off) leaves a part of the game: found by its mark, taken out and done again
        var left = "";
        if (There() && File.Exists(mark))
        {
            try { left = File.ReadAllText(mark).Trim(); } catch { }
            if (left.Length >= 3 || Whole(rom, app, log)) File.Delete(mark); else { log($"Vita3K: {id}: its installation was cut, done again"); Directory.Delete(app, true); }
        }
        bool first = !There();
        // the console's software, once
        foreach (var (part, pup) in new[] { ("vs0", "PSVUPDAT.PUP"), ("sa0", "PSP2UPDAT.PUP") })
            if (!Filled(Path.Combine(fs, part)) && Pup(pup) is { } f) { say("Getting the PS Vita ready, the first time only…", "نجهّز PS Vita، هذي أول مرة بس…"); Run(new() { "--firmware", f }, r.Env, 15, log); if (Stop) { r.Stopped = true; say("", ""); return; } }
        if (Pup("PSVUPDAT.PUP") is { } fw && !Filled(Path.Combine(fs, "vs0"))) { No($"The PS Vita system file is not right or is damaged. Get it again and put it in: {Path.GetDirectoryName(fw)}", $"ملف نظام PS Vita خربان أو مو هو. جيبه من جديد وحطه في: \u2066{Path.GetDirectoryName(fw)}\u2069"); return; }
        r.Args.AddRange(new[] { "--frontend", "sdl", "-F" });
        if (first)
        {
            var x = Path.GetExtension(rom).ToLowerInvariant();
            File.WriteAllText(mark, left + "1");   // (one for each time it was cut: after three it is taken as it is)
            say("Installing the game, the first time only. It can take a few minutes…", "نثبّت اللعبة، هذي أول مرة بس. تاخذ كم دقيقة…");
            if (x == ".pkg")
            {
                if (Zrif(rom, id) is not { } z)
                {
                    No($"This game needs its licence (zRIF). Put it in a text file beside the game: {Path.GetFileNameWithoutExtension(rom)}.txt", $"هاللعبة تحتاج رخصتها zRIF. حطها في ملف نصي جنب اللعبة: \u2066{Path.GetFileNameWithoutExtension(rom)}.txt\u2069"); return;
                }
                bool cut = Run(new() { "--pkg", rom, "--zrif", z }, r.Env, 60, log) == -1;
                if (cut && Directory.Exists(app)) Directory.Delete(app, true);
                File.Delete(mark); if (Stop) { r.Stopped = true; say("", ""); return; }
                if (cut) { No("The installation took too long and was stopped. Start the game again to try once more", "التثبيت طوّل ووقفناه. شغّل اللعبة مرة ثانية عشان نجرّب من جديد"); return; }
                if (!There()) { No("The game was not installed: its licence is not the right one, or the file is damaged", "اللعبة ما تثبتت: يا الرخصة مو حقتها، يا الملف خربان"); return; }
            }
            else if (x is ".7z" or ".zip" or ".vpk")
            {
                var what = rom;
                if (x == ".7z")   // (Vita3K opens .zip and .vpk, not .7z)
                {
                    try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); try { Unpack(rom, tmp); } finally { Percent = -1; } what = tmp; r.Junk = tmp; }
                    catch (Exception e) { log("Vita3K: unpack: " + e.Message); try { Directory.Delete(tmp, true); } catch { } try { File.Delete(mark); } catch { } if (Stop) { r.Stopped = true; say("", ""); return; } No("The game's file could not be opened: it is damaged, or the drive is full", "ما قدرنا نفتح ملف اللعبة: يا خربان، يا القرص مليان"); return; }
                }
                r.Args.Add(what); say("", ""); return;   // (it installs the game and goes on into it)
            }
            else { No("This PS Vita game is not installed", "لعبة PS Vita هذي مو مثبتة"); return; }
        }
        say("", ""); r.Args.AddRange(new[] { "-r", id });
    }
    static void Unpack(string arc, string to)
    {
        Directory.CreateDirectory(to); var top = Path.GetFullPath(to) + Path.DirectorySeparatorChar; long total = 0, done = 0; int count = 0;
        using var a = SharpCompress.Archives.ArchiveFactory.Open(arc); long all = Math.Max(1, a.Entries.Where(x => !x.IsDirectory).Sum(x => x.Size)); Percent = 0; using var rd = a.ExtractAllEntries();   // (in the file's order: a solid .7z any other way starts over for each file)
        while (rd.MoveToNextEntry())
        {
            if (Stop) throw new OperationCanceledException("stopped by the player");
            var e = rd.Entry; if (++count > 100000) throw new Exception("too many files"); if (e.IsDirectory || e.Key == null) continue;
            var key = e.Key.Replace('\\', '/').TrimStart('/'); var dst = Path.GetFullPath(Path.Combine(to, key.Replace('/', Path.DirectorySeparatorChar)));
            if (!dst.StartsWith(top, StringComparison.Ordinal) || key.Split('/').Any(p => p is ".." or "")) throw new Exception("a bad name in the archive: " + key);
            total += e.Size; if (total > 64L << 30) throw new Exception("too big unpacked");
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!); using var s = rd.OpenEntryStream(); using var f = File.Create(dst);
            var buf = new byte[1 << 20]; int n; while ((n = s.Read(buf, 0, buf.Length)) > 0) { if (Stop) { rd.Cancel(); throw new OperationCanceledException("stopped by the player"); } f.Write(buf, 0, n); done += n; Percent = (int)Math.Min(100, done * 100 / all); }   // (Cancel: closing the entry reads the rest of it otherwise)
        }
    }
    /// is all of the archive's game in its folder? (Vita3K writes it there straight from the archive, then decrypts it in place, which takes sce_sys/package away)
    static bool Whole(string rom, string app, Action<string> log)
    {
        try
        {
            using var a = SharpCompress.Archives.ArchiveFactory.Open(rom); var all = a.Entries.Where(e => !e.IsDirectory && e.Key != null).Select(e => (key: e.Key!.Replace('\\', '/'), size: e.Size)).ToList();
            var boot = all.Where(e => e.key.EndsWith("eboot.bin", StringComparison.OrdinalIgnoreCase)).OrderBy(e => e.key.Length).Select(e => e.key).FirstOrDefault(); if (boot == null) return true;
            var top = boot[..^"eboot.bin".Length]; var mine = all.Where(e => e.key.StartsWith(top, StringComparison.Ordinal)).Select(e => (key: e.key[top.Length..], e.size)).ToList();
            bool locked = mine.Any(e => e.key.StartsWith("sce_sys/package/", StringComparison.OrdinalIgnoreCase)); if (locked && Directory.Exists(Path.Combine(app, "sce_sys", "package"))) return false;
            foreach (var (k, size) in mine.Where(e => !e.key.StartsWith("sce_sys/package/", StringComparison.OrdinalIgnoreCase) && !e.key.StartsWith("sce_pfs/", StringComparison.OrdinalIgnoreCase)))
            { var f = new FileInfo(Path.Combine(app, k)); if (!f.Exists || !locked && f.Length != size) { log("Vita3K: not whole: " + k); return false; } }
            return true;
        }
        catch (Exception e) { log("Vita3K: whole? " + e.Message); return true; }
    }
    static void CopyDir(string from, string to)
    {
        foreach (var f in Directory.EnumerateFiles(from, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }))
        { var d = Path.Combine(to, Path.GetRelativePath(from, f)); Directory.CreateDirectory(Path.GetDirectoryName(d)!); File.Copy(f, d, false); }
    }
    /// after the game: what was unpacked for its installation goes
    public static void Done(Ready? r, Action<string> log) { if (r is { Junk: not "" }) try { Directory.Delete(r.Junk, true); log("unpacked game removed (it is installed)"); } catch (Exception e) { log("unpacked game: " + e.Message); } }
}
