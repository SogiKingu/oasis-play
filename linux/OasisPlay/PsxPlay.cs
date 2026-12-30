// A PlayStation 1 game with a friend, each on their own PC (RoomPlay.cs), Windows and Linux the same.
//   DuckStation has no way to play with others, so such a game opens in RetroArch's Beetle PSX HW core on both PCs (every Oasis Play has it); a game
// played alone stays with DuckStation. RetroArch runs the two in step over its own netplay, through our relay on the host's PC (DsLine) and the tunnel.
//   Running frames again is too heavy for a PlayStation, so both controllers wait the same few frames instead: half the way there and back, at least one.
//   Measured 2026-12-29 (Crash Team Racing, 60 ms there and back, 2 frames): 59.7 frames a second on both, in step.
//   In step means the same everything: the core's version, the game (PsxDisc.Print), the system file (one both have, else the core's own free one)
// and every setting of the core (PsxRoom.Set, the rest as the core has it): none of the player's own are taken.
//   The processor draws, not the graphics card. RetroArch keeps the game's state at every frame here, and with the card drawing that hung on AMD's
// (a ROG Ally X, every time within 20 s, 2026-12-29; an RTX 4060 did not). Drawn by the processor the picture's settings reach into the game: its size,
// PGXP and dithering each gave another state of the same game with the same presses (Tekken 3, Crash Team Racing), so they are the same on both too.
//   The host's memory card goes in before the game and comes back after it (PsxSave); the friend's is not touched.
//   A PC that can't keep up slows both down: each looks at itself first (PsxSpeed), and then it goes over the screen.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

/// what RetroArch is started with for it. Pad: "a" the analog controller, "d" the first one without sticks (the game knows no other). Size: the picture, 1 or 2 times
public sealed record PsxRoom(bool Host, int Port, int Buffer, string Out, string Pad = "a", int Size = 1) : RaRoom(Host, Port, Buffer, Out)
{
    public const string CoreFile = "mednafen_psx_hw", Folder = "Beetle PSX HW";
    protected override string More => $"psx@{Pad}@{Size}";
    protected override string Core => Folder;
    public override string Dir => Path.Combine(RoomPlay.Folder, "psx");
    /// the emulator a game played alone goes with here: whose memory card it is (the launchers say)
    public string Was { get; set; } = "duckstation";
    /// before the start: is it one of ours, and what it opens in
    /// (the disc is part of what is kept the same: changed on the host's side it changes on the friend's within ten seconds, the other way round it is put back)
    public const string NoDisc = "The one who invited you changes the disc, for both of you|اللي دعاك هو يبدّل القرص، ويتبدّل عندكم الاثنين";
    public static bool Takes(string emu, string core) => emu == "duckstation" || emu == "retroarch" && core == CoreFile;
    protected override bool Mine => false;
    protected override Dictionary<string, string> Set => new[]
    {
        ("renderer", "software"), ("internal_resolution", Size == 2 ? "2x" : "1x(native)"), ("dither_mode", "1x(native)"), ("pgxp_mode", "disabled"), ("pgxp_vertex", "disabled"), ("pgxp_texture", "disabled"), ("line_render", "default"),
        ("skip_bios", "disabled"), ("override_bios", "disabled"), ("renderer_software_fb", "enabled"), ("cpu_dynarec", "disabled"), ("cpu_freq_scale", "100%(native)"), ("gte_overclock", "disabled"),
        ("gpu_overclock", "1x(native)"), ("cd_access_method", "sync"), ("cd_fastload", "2x(native)"), ("core_timing_fps", "auto_toggle"),
        ("pal_video_timing_override", "disabled"), ("image_offset_cycles", "0"), ("frame_duping", "disabled"), ("widescreen_hack", "disabled"), ("pgxp_nclip", "disabled"), ("mdec_yuv", "disabled"),
        ("enable_multitap_port1", "disabled"), ("enable_multitap_port2", "disabled"), ("enable_memcard1", "disabled"), ("use_mednafen_memcard0_method", "libretro"), ("shared_memory_cards", "disabled"),
        ("memcard_left_index", "0"), ("memcard_right_index", "1"), ("analog_calibration", "disabled"), ("analog_toggle", "enabled-analog"),
    }.ToDictionary(x => "beetle_psx_hw_" + x.Item1, x => x.Item2);
    public override List<string> Args(string rom, string nick) => Host ? new() { "-H" } : new() { "-C", $"127.0.0.1|{Port}" };
    static string Slash(string p) => p.Replace('\\', '/');
    protected override List<string> Own(string rom, string nick)
    {
        PsxSave.Give(rom, Was, Path.Combine(Dir, "saves"), Host); string states = Path.Combine(Dir, "states"); Directory.CreateDirectory(states); Directory.CreateDirectory(Path.Combine(Dir, "system"));
        var l = new List<string>
        {
            FriendPlay.NotPublic[0], "netplay_nat_traversal = \"false\"", "netplay_password = \"\"", "netplay_spectate_password = \"\"", "netplay_start_as_spectator = \"false\"", "netplay_max_connections = \"1\"", "netplay_max_ping = \"0\"",
            // (every 60 frames cost three frames a second; the core's page says its states can't be trusted between versions, here it is one build: PsxCore)
            "netplay_check_frames = \"600\"", $"netplay_input_latency_frames_min = \"{Buffer}\"", "netplay_input_latency_frames_range = \"0\"", "core_info_savestate_bypass = \"true\"", "autosave_interval = \"10\"", "run_ahead_enabled = \"false\"", "preemptive_frames_enable = \"false\"",
            $"system_directory = \"{Slash(Path.Combine(Dir, "system"))}\"", "systemfiles_in_content_dir = \"false\"",
            $"savefile_directory = \"{Slash(Path.Combine(Dir, "saves"))}\"", $"savestate_directory = \"{Slash(states)}\"", "savefiles_in_content_dir = \"false\"", "savestates_in_content_dir = \"false\"",
            "sort_savefiles_enable = \"false\"", "sort_savefiles_by_content_enable = \"false\"", "sort_savestates_enable = \"false\"", "sort_savestates_by_content_enable = \"false\"",
            "savestate_auto_index = \"false\"", "state_slot = \"0\"", "savestate_thumbnail_enable = \"false\"", "notification_show_save_state = \"false\"",   // (PsxPlay.Settle)
        };
        string kind = Pad == "d" ? "1" : "517", stick = Pad == "d" ? "1" : "0"; foreach (int p in new[] { 1, 2 }) { l.Add($"input_libretro_device_p{p} = \"{kind}\""); l.Add($"input_player{p}_analog_dpad_mode = \"{stick}\""); }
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
    public override void Done(string rom) { try { File.WriteAllText(Out + ".gone", ""); } catch (Exception e) { Log(e.Message); } PsxSave.Back(); }
}

/// one PlayStation game with a friend, either side
public sealed class PsxPlay : RoomPlay
{
    public const int Door = DsLine.Door + 1;
    /// (the core opens these; DuckStation a few more: those go over the screen)
    static readonly string[] Kinds = { ".chd", ".cue", ".m3u", ".pbp", ".bin", ".img", ".iso", ".ccd" };
    public static bool Can(string emu, string core, string sys, string file = "") => sys == "psx" && PsxRoom.Takes(emu, core) && (file == "" || Kinds.Contains(Path.GetExtension(file).ToLowerInvariant()));

    string ver = "", print = "", serial = "", pad = "a", bios = ""; bool weak; int size = 1; DsLine? line; volatile bool both, other, up; List<PsxBios.One> sys = new();
    public PsxPlay(bool host, string rom) : base("ps1 online", host, rom) { }
    /// (a test with both sides on one PC: the friend's side opens another port)
    internal static int Shift;
    protected override FriendTunnel Tunnel() => new(host, host ? 0 : Shift, tcp: new[] { Door });
    protected override void Said(Mate m, string w) { if (w == "both") both = true; else if (w == "here") other = true; else if (w == "up") up = true; else if (w == "cut") Ui_(() => End("quiet")); }
    protected override void Look()
    {
        ver = PsxCore.Here ? PsxCore.Build : ""; if (ver == "") { Log("no RetroArch here"); return; }
        (serial, print) = PsxDisc.Of(rom); pad = PsxData.Sticks(serial) ? "a" : "d"; sys = PsxBios.Here(); weak = !PsxSpeed.Of(rom).Result;
        Log($"{(serial == "" ? "no number" : serial)}, {(pad == "a" ? "analog controller" : "no sticks")}, {sys.Count} system files, core {ver}");
    }
    protected override void About(JsonObject j) { j["core"] = ver; j["game"] = print; j["pad"] = pad; j["weak"] = weak; j["ms"] = PsxSpeed.Ms; j["bios"] = new JsonArray(sys.Take(32).Select(b => (JsonNode?)b.Sum).ToArray()); }
    protected override string Differs(Mate m, JsonNode j)
    {
        (Mine, Theirs) = (ver, (string?)j["core"] ?? ""); if (ver == "" || Theirs != Mine) return "version";
        if ((string?)j["game"] is not { Length: > 0 } g || g != print) return "game";
        bool slow = (bool?)j["weak"] ?? false; if (weak || slow) { Mine = weak ? "weak" : ""; Theirs = slow ? "weak" : ""; return "weak"; }
        if (!host) pad = (string?)j["pad"] == "d" ? "d" : "a";   // (the host's list of games may be newer or older: theirs counts for both)
        // twice the size costs a quarter more (measured: 1.5 -> 1.9 ms a frame): only when the slower one has the room for it; four times costs up to three times as much
        size = Math.Max(PsxSpeed.Ms, (double?)j["ms"] ?? 99) <= PsxSpeed.Most / 1.3 ? 2 : 1;
        bios = PsxBios.Pick(sys, (j["bios"] as JsonArray)?.Select(x => (string?)x ?? "") ?? Array.Empty<string>(), serial); return "";
    }
    /// half the way there and back, and a little for a slow moment, in frames
    static int Frames(double there) => Math.Clamp((int)Math.Ceiling((there / 2 + 4) / 16.7), 1, 8);
    // (none is too far. This has the host wait a moment for more answers, as the first one alone can be three times too slow)
    protected override int Farthest => 5000;
    protected override FriendRoom Make()
    {
        var r = new PsxRoom(host, host ? Door : Door + Shift, Frames(Least), Path.Combine(Folder, "psx.txt"), pad, size); PsxBios.Put(sys, bios, Path.Combine(r.Dir, "system")); if (host) line = new DsLine(Door, asks: true); return r;
    }
    protected override void Watch()
    {
        var sw = Stopwatch.StartNew(); var cut = new Stopwatch(); int told = 0, ups = 0; bool settled = false;
        while (!over)
        {
            Thread.Sleep(250); if (File.Exists(Room!.Out + ".gone")) { gone = "here"; Tell("bye", true); return; }
            // the host's game runs: the friend's may start (PsxRoom.Wait)
            if (line is { Ready: true, Met: false }) { if (!settled) { settled = true; Settle(); } if (ups++ % 4 == 0) Tell("up"); } if (up && !File.Exists(Room.Out + ".go")) File.WriteAllText(Room.Out + ".go", "");
            // the two RetroArchs talked, and do not any more: each would play on alone, and nobody would know. (A game that was closed says so itself in a moment: ".gone", "bye")
            if (line is { } l) { if (l.Seconds > 0) cut.Reset(); else if (l.Met) { cut.Start(); if (cut.Elapsed.TotalSeconds > 8) { Log("the two are not in step any more"); Tell("cut", true); Ui_(() => End("quiet")); return; } } }
            // (as in DsPlay: the host's side sees that the two talk, and tells the friend's. The first thing the friend's gets is the memory card and the whole state: more than this)
            if (line is { Seconds: > 2.5, Moved: > 100 << 10 } && told++ % 8 == 0 && (told < 240 || !other)) { Tell("both"); both = true; }
            if (both && !started) { started = true; if (!host) Tell("here", true); Log($"both play, {sw.Elapsed.TotalSeconds:0} s after the way was open, {Least:0} ms, {Room.Buffer} frames, picture {size}x"); Playing(); }
            if (!started && sw.Elapsed.TotalSeconds > 180) { Log("the game did not start in three minutes"); Ui_(() => End("program")); return; }
        }
    }
    /// The core never gives some of its values a first one (the pads' "dtr"): what lay in this PC's memory is in its state, and a state taken back makes it 0 or 1. The friend's
    /// side begins with the host's state, so the two differed at every check (600 frames) until the host's took one back too, which only a late press of the friend did: the
    /// whole state sent and both stopped for 0.2-0.5 s, every ten seconds (a laptop and a ROG Ally X, 2026-12-29). So the host's takes one back before the friend's starts
    void Settle()
    {
        var w = Stopwatch.StartNew(); string dir = Path.Combine(Room!.Dir, "states"), name = Path.GetFileNameWithoutExtension(rom) + ".state", f = Path.Combine(dir, name); bool Go() => !over && !File.Exists(Room.Out + ".gone") && w.Elapsed.TotalSeconds < 8;
        try
        {
            File.Delete(f); long size = 0; for (int n = 0; Go(); n++) { if (n % 10 == 0 && size == 0) RetroArch.Send("SAVE_STATE", log: false); Thread.Sleep(150); long now = File.Exists(f) ? new FileInfo(f).Length : 0; if (now > 0 && now == size) break; size = now; }
            if (size > 0 && Go()) { RetroArch.Send("LOAD_STATE", log: false); Thread.Sleep(700); }
            Log(size > 0 ? $"settled, {w.ElapsedMilliseconds} ms" : "not settled: no state was kept"); File.Delete(f);
        }
        catch (Exception e) { Log("not settled: " + e.Message); }
    }
    protected override void Closing() { base.Closing(); if (line is { } l) { line = null; Task.Run(l.Dispose); } }
}

/// what is on a PlayStation disc, whatever kind of file it is in
public static class PsxDisc
{
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (string, string)> known = new();
    /// the game's number ("SLUS-01041", "" when it has none) and what tells its version from any other: the same for a .chd and a .cue of one disc
    public static (string serial, string print) Of(string file)
    {
        var f = new FileInfo(file); return known.GetOrAdd($"{file}|{(f.Exists ? f.Length : 0)}|{(f.Exists ? f.LastWriteTimeUtc.Ticks : 0)}", _ => Read(file));
    }
    static (string, string) Read(string file)
    {
        if (!file.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase)) return One(file);
        var l = Discs(file).Select(One).ToList(); if (l.Count == 0 || l.Any(x => x.print == "")) return (l.FirstOrDefault().serial ?? "", "");
        return (l[0].serial, l.Count == 1 ? l[0].print : Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(string.Join(' ', l.Select(x => x.print)))))[..32]);
    }
    public static List<string> Discs(string m3u) => File.ReadAllLines(m3u).Select(x => x.Trim()).Where(x => x != "" && x[0] != '#').Select(x => Path.Combine(Path.GetDirectoryName(m3u)!, OperatingSystem.IsWindows() ? x : x.Replace('\\', '/'))).ToList();
    static (string serial, string print) One(string file)
    {
        try
        {
            switch (Path.GetExtension(file).ToLowerInvariant())
            {
                case ".pbp": { var id = Setup.GameScan.PspId(file) is { Length: 9 } p ? p[..4] + "-" + p[4..] : ""; return (id, $"pbp {id} {new FileInfo(file).Length}"); }
                case ".chd": { using var c = new Setup.Chd(file); return Look(c.IsCd ? c.TrackSector : n => n >= 0 && (n + 1) * 2048 <= c.Size ? c.Sector((int)n) : null); }   // (else a PlayStation 2 game's DVD)
                case ".cso": { using var c = new CsoFile(file); return Look(c.Sector); }
                case ".cue": { var m = Regex.Match(File.ReadAllText(file), @"(?im)^\s*FILE\s+(?:""([^""\r\n]+)""|(\S+))\s+BINARY"); if (!m.Success) return ("", ""); return One(Path.Combine(Path.GetDirectoryName(file)!, m.Groups[1].Value + m.Groups[2].Value)); }
                case ".ccd": return One(Path.ChangeExtension(file, File.Exists(Path.ChangeExtension(file, ".img")) ? ".img" : ".IMG"));
            }
            using var f = File.OpenRead(file); var head = new byte[16]; if (f.ReadAtLeast(head, 16, false) < 16) return ("", "");
            int size = head[0] == 0 && head.AsSpan(1, 10).IndexOfAnyExcept((byte)0xFF) < 0 && head[11] == 0 ? 2352 : 2048;
            return Look(n => { if (n < 0 || (n + 1) * size > f.Length) return null; var b = new byte[size]; f.Position = n * size; f.ReadExactly(b); return b; });
        }
        catch (Exception e) { Ui.Log($"ps1 disc: {Path.GetFileName(file)}: {e.Message}"); return ("", ""); }
    }
    /// a sector's 2048 bytes; null: not there, or sound and film (told apart by the sector itself)
    static byte[]? Data(byte[]? s) => s == null ? null : s.Length switch { 2048 => s, 2336 => (s[2] & 0x20) != 0 ? null : s.AsSpan(8, 2048).ToArray(), 2352 => s[15] == 1 ? s.AsSpan(16, 2048).ToArray() : s[15] != 2 || (s[18] & 0x20) != 0 ? null : s.AsSpan(24, 2048).ToArray(), _ => null };
    static (string, string) Look(Func<long, byte[]?> sector)
    {
        byte[] Whole(uint at, uint len) { using var m = new MemoryStream(); for (uint i = 0; i * 2048 < Math.Min(len, 4u << 20); i++) { if (Data(sector(at + i)) is not { } b) break; m.Write(b, 0, (int)Math.Min(2048, len - i * 2048)); } return m.ToArray(); }
        if (Data(sector(16)) is not { } pvd || Encoding.ASCII.GetString(pvd, 1, 5) != "CD001") return ("", "");
        byte[]? File_(string path)
        {
            uint at = BitConverter.ToUInt32(pvd, 158), len = BitConverter.ToUInt32(pvd, 166);
            foreach (var part in path.Split('\\', '/', StringSplitOptions.RemoveEmptyEntries))
            {
                var d = Whole(at, Math.Min(len, 1 << 20)); int i = 0; bool hit = false;
                while (i < d.Length - 33)
                {
                    int rl = d[i]; if (rl == 0) { i = (i / 2048 + 1) * 2048; continue; } if (i + 33 + d[i + 32] > d.Length) break;
                    if (Encoding.ASCII.GetString(d, i + 33, d[i + 32]).Split(';')[0].Equals(part, StringComparison.OrdinalIgnoreCase)) { at = BitConverter.ToUInt32(d, i + 2); len = BitConverter.ToUInt32(d, i + 10); hit = true; break; }
                    i += rl;
                }
                if (!hit) return null;
            }
            return Whole(at, len);
        }
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); h.AppendData(pvd);
        var cnf = File_("SYSTEM.CNF"); string boot = cnf == null ? "PSX.EXE" : Regex.Match(Encoding.ASCII.GetString(cnf), @"(?im)^\s*BOOT2?\s*=\s*(?:cdrom0?:?)?[\\/]*([^;\s]+)") is { Success: true } m ? m.Groups[1].Value : "PSX.EXE";
        if (cnf != null) h.AppendData(cnf); if (File_(boot) is { } exe) h.AppendData(exe);
        // (a translated game can differ in its other files only: a look at some of the disc, the same places every time)
        long all = BitConverter.ToUInt32(pvd, 80); for (int i = 1; i < 64; i++) if (Data(sector(all * i / 64)) is { } b) h.AppendData(b);
        var no = Regex.Match(boot.Split('\\', '/')[^1].ToUpperInvariant(), @"^([A-Z]{4})[_-]?(\d{3})\.?(\d{2})"); return (no.Success ? $"{no.Groups[1].Value}-{no.Groups[2].Value}{no.Groups[3].Value}" : "", Convert.ToHexString(h.GetHashAndReset())[..32]);
    }
}

/// a packed disc (.cso): blocks, each packed or as it is, their places in a table
sealed class CsoFile : IDisposable
{
    readonly FileStream f; readonly long all; readonly int size, shift; (long no, byte[] b) last = (-1, Array.Empty<byte>());
    public CsoFile(string file)
    {
        f = File.OpenRead(file); var h = new byte[24]; f.ReadExactly(h); all = BitConverter.ToInt64(h, 8); size = BitConverter.ToInt32(h, 16); shift = h[21];
        if (Encoding.ASCII.GetString(h, 0, 4) != "CISO" || h[20] > 1 || size is < 2048 or > 1 << 20) { f.Dispose(); throw new NotSupportedException("a .cso of another kind"); }
    }
    public byte[]? Sector(long n)
    {
        long pos = n * 2048; if (n < 0 || pos + 2048 > all) return null; long no = pos / size;
        if (last.no != no)
        {
            var t = new byte[8]; f.Position = 24 + no * 4; f.ReadExactly(t); uint a = BitConverter.ToUInt32(t); var o = new byte[size]; f.Position = (long)(a & 0x7FFFFFFF) << shift;
            if (a >> 31 == 1) f.ReadAtLeast(o, size, false); else using (var d = new System.IO.Compression.DeflateStream(f, System.IO.Compression.CompressionMode.Decompress, true)) d.ReadAtLeast(o, size, false);
            last = (no, o);
        }
        return last.b.AsSpan((int)(pos % size), 2048).ToArray();
    }
    public void Dispose() => f.Dispose();
}

/// what DuckStation knows of a game by its number, from the lists it comes with: the controllers, and the name of its memory card
public static class PsxData
{
    static string? List(string name) => OperatingSystem.IsWindows() ? Path.Combine(Setup.EmuDirs.Ds, "resources", name) : Setup.EmuDirs.FromAppImage("DuckStation.AppImage", "usr/bin/resources/" + name);
    static IEnumerable<string> Rows(string name) { string? f; try { f = List(name); } catch (Exception e) { Ui.Log("ps1 lists: " + e.Message); f = null; } return f != null && File.Exists(f) ? File.ReadLines(f) : Array.Empty<string>(); }
    static string Plain(string v) { v = v.Trim(); if (v.StartsWith('"')) { var m = Regex.Match(v, @"^""((?:[^""\\]|\\.)*)"""); return m.Success ? Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1") : v; } if (v.StartsWith('\'')) { var m = Regex.Match(v, @"^'((?:[^']|'')*)'"); return m.Success ? m.Groups[1].Value.Replace("''", "'") : v; } int c = v.IndexOf(" #"); return c < 0 ? v : v[..c].TrimEnd(); }
    /// the lines of a game in the list; some games have more than one number ("codes")
    static List<string> Entry(string serial)
    {
        var l = new List<string>(); if (serial == "") return l; bool mine = false;
        foreach (var r in Rows("gamedb.yaml")) { if (r != "" && r[0] is not (' ' or '#')) { if (mine) return l; l.Clear(); mine = r.StartsWith(serial + ":"); } else { l.Add(r); if (r.StartsWith("    - ") && Plain(r[6..]) == serial) mine = true; } }
        return mine ? l : new();
    }
    static string? Value(IEnumerable<string> l, string key) => l.FirstOrDefault(x => x.StartsWith(key)) is { } r ? Plain(r[key.Length..]) : null;
    /// the game knows the controller with sticks (or is not in the list)
    public static bool Sticks(string serial)
    {
        var c = Entry(serial).SkipWhile(l => !l.StartsWith("  controllers:")).Skip(1).TakeWhile(l => l.StartsWith("    ")).Select(l => Plain(l.Trim().TrimStart('-'))).ToList(); return c.Count == 0 || c.Any(x => x.StartsWith("Analog"));
    }
    /// (its rule for a card's name, system.cpp: the name of the set of discs, unless this disc has a card of its own already)
    public static (string? set, string? disc) Names(string serial)
    {
        var e = Entry(serial); string? disc = e.Count == 0 ? null : Value(e, "  saveName:") ?? Value(e, "  name:"), set = null, name = null, save = null;
        if (disc != null) foreach (var l in Rows("discsets.yaml"))
            if (l.StartsWith("- name:")) { name = Plain(l[7..]); save = null; } else if (l.StartsWith("  saveName:")) save = Plain(l[11..]); else if (l.StartsWith("    - ") && Plain(l[6..]) == serial) { set = save ?? name; break; }
        return (set, disc);
    }
    internal static string? Ini(string file, string section, string key)
    {
        if (!File.Exists(file)) return null; bool on = false;
        foreach (var l in File.ReadLines(file)) { var t = l.Trim(); if (t.StartsWith('[')) on = t.Equals($"[{section}]", StringComparison.OrdinalIgnoreCase); else if (on && t.IndexOf('=') is > 0 and var i && t[..i].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return t[(i + 1)..].Trim(); }
        return null;
    }
    static string Safe(string n) { n = Regex.Replace(n, OperatingSystem.IsWindows() ? "[/\\\\<>:\"|?*\u0000-\u001f]" : "[/*\u0000-\u001f]", "_"); return OperatingSystem.IsWindows() && n.EndsWith('.') ? n[..^1] + "_" : n; }
    /// the memory card DuckStation plays this game with for the player who is on now; null: it is set to have none
    public static string? Card(string rom, string serial) => Card(rom, serial, Setup.EmuDirs.Ds, Players.Base(Players.Current()));
    public static string? Card(string rom, string serial, string ds, string? player)
    {
        string all = Path.Combine(ds, "settings.ini"), own = serial == "" ? "" : Path.Combine(ds, "gamesettings", serial + ".ini"); string? Get(string k) => (own == "" ? null : Ini(own, "MemoryCards", k)) ?? Ini(all, "MemoryCards", k);
        var dir = player != null ? Path.Combine(player, "DuckStation", "memcards") : Path.Combine(ds, "memcards");   // (not what settings.ini says: that is of whoever played last, and is set again before every start)
        string At(string n) => Path.Combine(dir, Safe(n) + "_1.mcd");
        var title = Path.GetFileNameWithoutExtension(rom);
        switch (Get("Card1Type") ?? "PerGameTitle")
        {
            case "None": case "NonPersistent": return null;
            case "PerGame" when serial != "": return At(serial);
            case "Shared": case "PerGame": return Path.Combine(dir, Get("Card1Path") is { Length: > 0 } p ? p : "shared_card_1.mcd");
            case "PerGameFileTitle": return At(title);
        }
        var (set, disc) = Names(serial); var one = At(disc ?? title); return set == null || Get("UsePlaylistTitle") == "false" || File.Exists(one) ? one : At(set);
    }
}

/// the PlayStation's system file: the same one on both PCs. The core opens it by the game's region and does not mind which it is
public static class PsxBios
{
    public sealed record One(string Sum, string File, char Region);
    /// the ones here that are known by what is in them, each once
    public static List<One> Here()
    {
        var l = new List<One>();
        try
        {
            var item = Setup.Bios.Items().First(i => (string?)i["id"] == "ps1bios");
            foreach (var d in Setup.Bios.Folders(item).Select(x => x.path).Append(Setup.EmuDirs.RaSystem).Distinct().Where(Directory.Exists))
                foreach (var f in new DirectoryInfo(d).EnumerateFiles().Where(f => f.Length == 512 * 1024).OrderBy(f => f.Name, StringComparer.Ordinal)) if (Setup.Bios.Known(item, f) && Setup.Bios.Sum(f) is { Length: 32 } s && !l.Any(x => x.Sum == s)) l.Add(new(s, f.FullName, Region(f.FullName)));
        }
        catch (Exception e) { Ui.Log("ps1 system files: " + e.Message); }
        return l;
    }
    /// the file says so itself: "System ROM Version 2.2 12/04/95 A" (America, Europe, else Japan: its first ones have no letter)
    static char Region(string file) { var m = Regex.Matches(Encoding.ASCII.GetString(File.ReadAllBytes(file)), @"System ROM Version \d\.\d \d\d/\d\d/\d\d ([AEJ])"); return m.Count > 0 ? m[^1].Groups[1].Value[0] : 'J'; }
    static char Of(string serial) => serial.Length > 2 ? serial[2] switch { 'U' => 'A', 'E' => 'E', _ => 'J' } : 'A';
    /// one both have, of the game's region first; both sides find the same one. "": none, the free one inside this program is used
    public static string Pick(List<One> mine, IEnumerable<string> theirs, string serial) { var t = theirs.ToHashSet(); return mine.Where(b => t.Contains(b.Sum)).OrderBy(b => b.Region == Of(serial) ? 0 : 1).ThenBy(b => b.Sum, StringComparer.Ordinal).FirstOrDefault()?.Sum ?? ""; }
    /// into the folder this start looks in, under the name of every region
    public static void Put(List<One> mine, string sum, string dir)
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir); if (sum == "") { Free(dir); Ui.Log("ps1 system file: none that both have, OpenBIOS"); return; }
        var b = mine.First(x => x.Sum == sum); foreach (var n in Names) File.Copy(b.File, Path.Combine(dir, n)); Ui.Log($"ps1 system file: {Path.GetFileName(b.File)} ({b.Region})");
    }
    static readonly string[] Names = { "scph5500.bin", "scph5501.bin", "scph5502.bin" };
    /// OpenBIOS, the free one (MIT) that newer builds of the core have inside; ours is older and starts no game without a file
    public static void Free(string dir) { foreach (var n in Names) PsxCore.Out("openbios.bin", Path.Combine(dir, n)); }
}

/// the host's memory card: DuckStation's file (.mcd) and RetroArch's (.srm) are the same 128 KB, only the place and the name differ
public static class PsxSave
{
    const int Size = 0x20000;
    static void Log(string m) => Ui.Log("ps1 save: " + m);
    static string Note => Path.Combine(RoomPlay.Folder, "psx-save.json");
    static string Hash(string f) => File.Exists(f) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))) : "";
    static bool Card(byte[] b) => b.Length == Size && b[0] == 'M' && b[1] == 'C';
    /// is there nothing saved on it: all its 15 places are free
    static bool Empty(byte[] b) => Enumerable.Range(1, 15).All(i => (b[i * 128] & 0xF0) != 0x50);
    /// the same saves on both (the list of them and what is in them, not the marks an emulator leaves between)
    static bool Same(byte[] a, byte[] b) => a.AsSpan(128, 15 * 128).SequenceEqual(b.AsSpan(128, 15 * 128)) && a.AsSpan(0x2000).SequenceEqual(b.AsSpan(0x2000));

    /// before the game: the host's card into the folder of games with a friend; the friend's side starts with none (it gets the host's)
    public static void Give(string rom, string emu, string dir, bool host)
    {
        string? own = null; if (host) own = emu == "duckstation" ? PsxData.Card(rom, PsxDisc.Of(rom).serial) : Path.Combine(Setup.EmuDirs.RaSavesOf(PsxRoom.Folder), Path.GetFileNameWithoutExtension(rom) + ".srm");
        Give(rom, own, dir);
    }
    public static void Give(string rom, string? own, string dir)
    {
        Back(); if (File.Exists(Note)) Keep("it could not be put back");   // (never lost: this folder is emptied now)
        if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir); if (own == null) return;
        var srm = Path.Combine(dir, Path.GetFileNameWithoutExtension(rom) + ".srm"); bool had = File.Exists(own);
        if (had) { var b = File.ReadAllBytes(own); if (!Card(b)) { Log($"{Path.GetFileName(own)}: {b.Length} bytes, not a memory card, left alone: what is saved now goes to psx-kept"); File.WriteAllText(Note, new JsonObject { ["own"] = own, ["srm"] = srm, ["keep"] = true }.ToJsonString()); return; } File.WriteAllBytes(srm, b); File.WriteAllBytes(Path.Combine(dir, "given.mcd"), b); }
        File.WriteAllText(Note, new JsonObject { ["own"] = own, ["srm"] = srm, ["was"] = Hash(own), ["key"] = OldSpot.Key(rom) }.ToJsonString()); Log("given: " + (had ? Path.GetFileName(own) : "none yet"));
    }
    /// a card that is not put back: into a folder of its own beside these games' files, with the time
    static void Keep(string why)
    {
        try { var srm = (string)JsonNode.Parse(File.ReadAllText(Note))!["srm"]!; if (File.Exists(srm)) { var d = Path.Combine(RoomPlay.Folder, "psx-kept", $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}"); Directory.CreateDirectory(d); File.Copy(srm, Path.Combine(d, Path.GetFileName(srm)), true); Log($"{why}: kept in {d}"); } }
        catch (System.Text.Json.JsonException e) { Log(e.Message); }
        File.Delete(Note);
    }
    /// after the game: what it saved, into the host's own card (the one before is kept). Also before every start of a PlayStation game, for one that
    /// was cut off (the PC went off): else it would be played on from the older card, and that one lost later
    public static void Back()
    {
        if (!File.Exists(Note)) return;
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(Note))!; string own = (string)j["own"]!, srm = (string)j["srm"]!, given = Path.Combine(Path.GetDirectoryName(srm)!, "given.mcd");
            var b = File.Exists(srm) ? File.ReadAllBytes(srm) : Array.Empty<byte>(); bool news = Card(b) && (File.Exists(given) ? !Same(b, File.ReadAllBytes(given)) : !Empty(b));
            if (news && (bool?)j["keep"] == true) { Keep("the player's own file is not a memory card"); return; }
            if (news)
            {
                if ((string?)j["was"] != Hash(own)) { Keep("the game was saved again since"); return; }   // (played alone since: that card is the newer one, and stays)
                if (File.Exists(own)) File.Copy(own, Path.Combine(RoomPlay.Folder, "psx-before.mcd"), true);
                Directory.CreateDirectory(Path.GetDirectoryName(own)!); File.WriteAllBytes(own + ".new", b); File.Move(own + ".new", own, true); if ((string?)j["key"] is { } key) OldSpot.Saved(key);
            }
            Log("back: " + (news ? Path.GetFileName(own) : "nothing new")); File.Delete(Note);
        }
        catch (Exception e) { Log(e.Message); }
    }
}

/// the one build of the core that is played with a friend, inside this program. RetroArch's own changes nearly every day (665 changes in December
/// 2026 alone), each PC gets another one, and Windows' and Linux' are seldom of the same day; two builds are out of step at every check. This is
/// the one of RetroArch 1.22.2's own set (buildbot.libretro.com/stable/1.22.2, RetroArch_cores.7z), the same for both systems, unchanged
public static class PsxCore
{
    public const string Build = "0.9.44.1 d6383bf";
    static readonly object gate = new(); static bool put;
    static string Name => PsxRoom.CoreFile + (OperatingSystem.IsWindows() ? "_libretro.dll" : "_libretro.so");
    static string Sum => OperatingSystem.IsWindows() ? "8F65DFEAFC0048A148486E6E6EDDA651CBB63D928134B276316B21CF555AF6CD" : "0C80E1FC48D47453FBEB2C806B616612D4250F714CDA862C5E396FCD9343AB95";
    static string File_ => Path.Combine(RoomPlay.Folder, "psx-core", Name);
    /// RetroArch itself is on this PC, and the core is in its place
    public static bool Here { get { try { return (OperatingSystem.IsWindows() ? File.Exists(Path.Combine(Setup.EmuDirs.Ra, "retroarch.exe")) : Directory.Exists(Setup.EmuDirs.Ra)) && File.Exists(Put()); } catch (Exception e) { Ui.Log("ps1 core: " + e.Message); return false; } } }
    /// out of this program (once; again if it was changed)
    public static string Put()
    {
        lock (gate)
        {
            var f = File_; if (put && File.Exists(f)) return f; Directory.CreateDirectory(Path.GetDirectoryName(f)!);
            if (!File.Exists(f) || Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))) != Sum)
            {
                Out(Name, f + ".new"); File.Move(f + ".new", f, true);
            }
            put = true; return f;
        }
    }
    public static void Out(string name, string to)
    {
        using var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("psxcore/" + name) ?? throw new FileNotFoundException(name);
        using var o = File.Create(to); using var z = new System.IO.Compression.BrotliStream(s, System.IO.Compression.CompressionMode.Decompress); z.CopyTo(o);
    }
}

/// can this PC run a PlayStation game in step with another: the core runs the game itself for a moment in a process of its own (no window, no
/// sound, drawn by the processor, which is also what the kept states need), and its time for a frame is looked at. Only a good answer is kept:
/// a handheld can be slow now for its battery, and fast later
public static unsafe class PsxSpeed
{
    /// ms for a frame, more than this is too slow (measured: 3 here; the game in step had 56 frames a second on a PC at 7, 52 at 11)
    public const double Most = 7;
    static string Core => PsxCore.Put();
    static string At => Path.Combine(RoomPlay.Folder, "psx-speed.json");
    static readonly object gate = new(); static Task<bool>? asked;
    static string Version => PsxCore.Build;
    static string Key => $"{Environment.MachineName}|{Environment.ProcessorCount}|{Version}";
    /// known already (null: not looked at yet)
    public static bool? Known { get { lock (gate) return asked is { IsCompletedSuccessfully: true } t ? t.Result : null; } }
    /// the time it took for a frame here (99: not known)
    public static double Ms { get { try { var j = JsonNode.Parse(File.ReadAllText(At)); return (string?)j?["pc"] == Key ? (double?)j["ms"] ?? 99 : 99; } catch { return 99; } } }
    /// never fails: when it can't be asked the PC is taken as good
    public static Task<bool> Of(string rom) { lock (gate) return asked is { IsCompletedSuccessfully: true, Result: false } or null ? asked = Task.Run(() => Ask(rom)) : asked; }
    static bool Ask(string rom)
    {
        try
        {
            if (Environment.GetEnvironmentVariable("OASIS_PSX_SPEED") is { Length: > 0 } t) return t != "slow";   // (a test)
            if (File.Exists(At) && (string?)JsonNode.Parse(File.ReadAllText(At))?["pc"] == Key) return true;
            if (rom.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase)) rom = PsxDisc.Discs(rom)[0]; var w = Stopwatch.StartNew(); var ms = Run(rom); if (ms <= 0) { Ui.Log("ps1 speed: not known"); return true; }
            Ui.Log($"ps1 speed: {ms:0.0} ms for a frame ({w.ElapsedMilliseconds} ms to look): {(ms <= Most ? "good" : "too slow to play in step")}");
            if (ms <= Most) File.WriteAllText(At, new JsonObject { ["pc"] = Key, ["ms"] = Math.Round(ms, 2) }.ToJsonString()); return ms <= Most;
        }
        catch (Exception e) { Ui.Log("ps1 speed: " + e.Message); return true; }
    }
    public static double Run(string rom)
    {
        var psi = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "psx-speed-run", Core, rom } }; psi.Environment.Remove("LD_PRELOAD");   // (Steam's overlay)
        using var p = Process.Start(psi)!; var o = p.StandardOutput.ReadToEndAsync(); _ = p.StandardError.ReadToEndAsync(); if (!p.WaitForExit(25000)) { try { p.Kill(true); } catch { } return 99; }
        return o.Wait(2000) && Regex.Match(o.Result, @"frame ([\d.]+)") is { Success: true } m ? double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : 0;
    }

    // ---------------- the process of its own: oasis-play psx-speed-run <core> <disc>
    [StructLayout(LayoutKind.Sequential)] struct Var { public byte* Key, Value; }
    [StructLayout(LayoutKind.Sequential)] struct Info { public byte* Path; public void* Data; public nuint Size; public byte* Meta; }
    static readonly Dictionary<string, IntPtr> opts = new(); static byte* here;
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })]
    static byte Env(uint cmd, void* data)
    {
        switch (cmd & 0xFFFF)
        {
            case 15: if (Marshal.PtrToStringUTF8((IntPtr)((Var*)data)->Key) is { } k && opts.TryGetValue(k, out var v)) { ((Var*)data)->Value = (byte*)v; return 1; } ((Var*)data)->Value = null; return 0;
            case 17: *(byte*)data = 0; return 1;
            case 3: *(byte*)data = 1; return 1;
            case 10: return 1;
            case 9 or 31: *(byte**)data = here; return 1;
            default: return 0;   // (no window of a graphics card: the core then draws by itself)
        }
    }
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })] static void Video(void* p, uint w, uint h, nuint pitch) { }
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })] static void Sound1(short l, short r) { }
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })] static nuint Sound(short* p, nuint n) => n;
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })] static void Poll() { }
    static int frame;
    /// (Start and Cross now and then, so it gets past its first screens)
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })] static short Input(uint port, uint dev, uint index, uint id) => port == 0 && (dev & 255) == 1 && frame % 60 < 6 && id == (frame / 60 % 2 == 0 ? 3u : 0u) ? (short)1 : (short)0;
    public static int Child(string[] a)
    {
        var l = NativeLibrary.Load(a[1]); IntPtr F(string n) => NativeLibrary.GetExport(l, "retro_" + n); byte* S(string s) => (byte*)Marshal.StringToCoTaskMemUTF8(s); var dir = Directory.CreateTempSubdirectory("oasis-psx"); here = S(dir.FullName); PsxBios.Free(dir.FullName);
        foreach (var (k, v) in new[] { ("renderer", "software"), ("internal_resolution", "1x(native)"), ("cpu_dynarec", "disabled"), ("cd_access_method", "sync"), ("skip_bios", "disabled"), ("override_bios", "disabled") }) opts["beetle_psx_hw_" + k] = (IntPtr)S(v);
        ((delegate* unmanaged[Cdecl]<void*, void>)F("set_environment"))((delegate* unmanaged[Cdecl]<uint, void*, byte>)&Env); ((delegate* unmanaged[Cdecl]<void*, void>)F("set_video_refresh"))((delegate* unmanaged[Cdecl]<void*, uint, uint, nuint, void>)&Video);
        ((delegate* unmanaged[Cdecl]<void*, void>)F("set_audio_sample"))((delegate* unmanaged[Cdecl]<short, short, void>)&Sound1); ((delegate* unmanaged[Cdecl]<void*, void>)F("set_audio_sample_batch"))((delegate* unmanaged[Cdecl]<short*, nuint, nuint>)&Sound);
        ((delegate* unmanaged[Cdecl]<void*, void>)F("set_input_poll"))((delegate* unmanaged[Cdecl]<void>)&Poll); ((delegate* unmanaged[Cdecl]<void*, void>)F("set_input_state"))((delegate* unmanaged[Cdecl]<uint, uint, uint, uint, short>)&Input);
        ((delegate* unmanaged[Cdecl]<void>)F("init"))(); var info = new Info { Path = S(a[2]) }; if (((delegate* unmanaged[Cdecl]<Info*, byte>)F("load_game"))(&info) == 0) return 1;
        // half a second at a time, up to 1500 frames or six seconds: the slowest fifth of them is what counts (the first screens are nearly nothing)
        var step = (delegate* unmanaged[Cdecl]<void>)F("run"); var all = new List<double>(); var w = Stopwatch.StartNew();
        while (frame < 1500 && w.Elapsed.TotalSeconds < 6) { var t = Stopwatch.GetTimestamp(); for (int i = 0; i < 30; i++, frame++) step(); all.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds / 30); }
        all.Sort(); Console.WriteLine(FormattableString.Invariant($"frame {all[(int)(all.Count * 0.8)]:0.00} middle {all[all.Count / 2]:0.00} most {all[^1]:0.00} frames {frame}")); Console.Out.Flush(); try { dir.Delete(true); } catch { } return 0;
    }
}
