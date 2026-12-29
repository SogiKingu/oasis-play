// Every game in Games/ with its number in its emulator and where that emulator keeps its files (game-files.ps1 on Windows):
// saves, save states, texture packs / mods, cheats, per-game settings, shader cache, play time, size, patches, mods, updates.
// The number comes from: PS1 / PS2 the emulator's own game list, GC / Wii the disc header, PS3 PARAM.SFO, Wii U meta.xml,
// Switch the NSP header or [ID] in the name, RetroArch systems the file name; plus Tools/game-ids-played.json (the launcher notes it after a game).
// Output: Tools/game-files.json (the same fields as Windows).
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace OasisPlay.Setup;

/// where each emulator keeps its files on Linux
public static class EmuDirs
{
    static string H => Paths.Home;
    // Windows: every emulator is a portable copy in <root>\Emulators (the folders of save-folders.ps1, backup.ps1 and GameFiles.ps1)
    static bool W => OperatingSystem.IsWindows();
    static string E(string rel) => Path.Combine(Paths.Root, "Emulators", rel);
    public static string Ds => W ? E("DuckStation") : Path.Combine(H, ".local/share/duckstation");
    public static string Ps2 => W ? E("PCSX2") : Path.Combine(H, ".config/PCSX2");
    public static string DolData => W ? E(@"Dolphin\User") : Path.Combine(H, ".var/app/org.DolphinEmu.dolphin-emu/data/dolphin-emu");
    public static string DolCfg => W ? E(@"Dolphin\User\Config") : Path.Combine(H, ".var/app/org.DolphinEmu.dolphin-emu/config/dolphin-emu");
    public static string DolCache => W ? E(@"Dolphin\User\Cache") : Path.Combine(H, ".var/app/org.DolphinEmu.dolphin-emu/cache/dolphin-emu");
    /// RPCS3's own folder (dev_hdd0, GuiConfigs, patches); its settings files are in RpCfg
    public static string Rp => W ? E("RPCS3") : Path.Combine(H, ".config/rpcs3");
    /// RPCS3's settings files (config.yml, rpcn.yml, patch_config.yml, custom_configs): Windows keeps them in its config folder
    public static string RpCfg => W ? E(@"RPCS3\config") : Rp;
    public static string RpCache => W ? E(@"RPCS3\cache") : Path.Combine(H, ".cache/rpcs3");
    public static string CemuCfg => W ? E("Cemu") : Path.Combine(H, ".config/Cemu");
    public static string CemuData => W ? E("Cemu") : Path.Combine(H, ".local/share/Cemu");
    public static string CemuCache => W ? E(@"Cemu\shaderCache") : Path.Combine(H, ".cache/Cemu");
    public static string Mlc => Path.Combine(Paths.Root, "Emulators/Cemu/mlc01");
    public static string LiData => W ? E(@"Lichii\user") : Path.Combine(H, ".local/share/lichii");
    public static string LiCfg => W ? E(@"Lichii\user\config") : Path.Combine(H, ".config/lichii");
    public static string LiCache => W ? E(@"Lichii\user\cache") : Path.Combine(H, ".cache/lichii");
    // Xbox, Xbox 360, PS Vita (NewConsoles.cs): their saves and installed games are in the install folder on both systems, as Cemu's (big,
    // and on the games' drive); the emulators' own settings where each looks for them
    public static string Xemu => W ? E("xemu") : Path.Combine(H, ".local/share/xemu/xemu");
    public static string XboxDisks => Path.Combine(Paths.Root, "Emulators", "xemu", "hdd");
    public static string Xenia => W ? E("Xenia") : Path.Combine(H, ".local/share/Xenia");
    public static string XeniaContent => Path.Combine(Paths.Root, "Emulators", "Xenia", "content");
    public static string VitaCfg => W ? E(@"Vita3K\portable") : Path.Combine(H, ".config/Vita3K");
    public static string VitaFs => W ? E(@"Vita3K\portable\fs") : Path.Combine(Paths.Root, "Emulators", "Vita3K", "fs");
    public static string Ra => W ? E("RetroArch") : Paths.RetroArchDir;
    public static string RaSaves => Path.Combine(Ra, "saves");
    /// where a core's saves are for this player, as RetroArch itself decides it: in a folder of the core's name or not, and in a folder of the
    /// person's choice or not (a retroarch.cfg they had before, EmuDeck's for one, says both otherwise than ours)
    public static string RaSavesOf(string core)
    {
        string t = ""; try { t = File.ReadAllText(Path.Combine(Ra, "retroarch.cfg")); } catch { }
        string Of(string k) => Regex.Match(t, $"(?m)^{k} *= *\"([^\"\r\n]*)\"") is { Success: true } m ? m.Groups[1].Value : "";
        var dir = Players.Base(Players.Current()) is { } b ? Path.Combine(b, "RetroArch", "saves") : Of("savefile_directory") is { Length: > 0 } own && Path.IsPathRooted(own) && Directory.Exists(own) ? own : RaSaves;
        return Of("sort_savefiles_enable") == "false" ? dir : Path.Combine(dir, core);
    }
    /// RetroArch's BIOS folder (its retroarch.cfg; the setup points it into <root>/BIOS/RetroArch)
    public static string RaSystem
    {
        get
        {
            try { var m = Regex.Match(File.ReadAllText(Path.Combine(Ra, "retroarch.cfg")), "(?m)^system_directory = \"([^\"]+)\""); if (m.Success && m.Groups[1].Value != "default") return m.Groups[1].Value; } catch { }
            return Path.Combine(Ra, "system");
        }
    }
    /// DS: RetroArch's core keeps <game>.srm and melonDS <game>.sav in the same folder (the same save inside): the newer goes over the one
    /// the emulator about to start reads, so a game switched between them in Game files finds its last save (like Windows Launch.ps1)
    public static void SyncDsSave(string rom, bool standalone)
    {
        try
        {
            var d = Path.Combine(RaSaves, "melonDS DS"); var b = Path.GetFileNameWithoutExtension(rom);
            string mine = Path.Combine(d, b + (standalone ? ".sav" : ".srm")), other = Path.Combine(d, b + (standalone ? ".srm" : ".sav"));
            if (File.Exists(other) && (!File.Exists(mine) || File.GetLastWriteTime(other) > File.GetLastWriteTime(mine).AddSeconds(2))) { File.Copy(other, mine, true); File.SetLastWriteTime(mine, File.GetLastWriteTime(other)); Ui.Log($"DS save: {Path.GetFileName(other)} -> {Path.GetExtension(mine)}"); }
        }
        catch (Exception x) { Ui.Log("DS save: " + x.Message); }
    }
    [System.Runtime.InteropServices.DllImport("libc")] static extern IntPtr gnu_get_libc_version();
    /// Fritchii's Linux build needs glibc 2.43 or newer (its own libraries ask for it): a system with an older one cannot run it
    public static bool FritchiiRuns
    {
        get { try { return Version.TryParse(System.Runtime.InteropServices.Marshal.PtrToStringAnsi(gnu_get_libc_version()), out var v) && v >= new Version(2, 43); } catch { return false; } }
    }
    /// Dolphin's own files inside its flatpak (its built-in code lists: Sys/GameSettings)
    public static string? DolSys
    {
        get
        {
            foreach (var top in new[] { Path.Combine(H, ".local/share/flatpak/app/org.DolphinEmu.dolphin-emu"), "/var/lib/flatpak/app/org.DolphinEmu.dolphin-emu" })
                if (Directory.Exists(top))
                    foreach (var d in Directory.EnumerateDirectories(top, "*", SearchOption.AllDirectories).Where(d => d.EndsWith("/active/files/share/dolphin-emu/Sys")))
                        return d;
            return null;
        }
    }
    /// a file inside an emulator's AppImage (its resources: cheats.zip, patches.zip), unpacked once per AppImage version into ~/.cache
    public static string? FromAppImage(string appImage, string inner)
    {
        var exe = Paths.Emu(appImage); if (!File.Exists(exe)) return null;
        var dir = Path.Combine(H, ".cache/oasis-play/appimage", Path.GetFileNameWithoutExtension(appImage) + "-" + File.GetLastWriteTimeUtc(exe).Ticks);
        var f = Path.Combine(dir, "squashfs-root", inner); if (File.Exists(f)) return f;
        try
        {
            Directory.CreateDirectory(dir);
            var psi = new System.Diagnostics.ProcessStartInfo(exe) { WorkingDirectory = dir, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "--appimage-extract", inner } };
            using var p = System.Diagnostics.Process.Start(psi)!; p.StandardOutput.ReadToEndAsync(); p.StandardError.ReadToEndAsync(); p.WaitForExit(120000);
            foreach (var old in Directory.GetDirectories(Path.GetDirectoryName(dir)!, Path.GetFileNameWithoutExtension(appImage) + "-*").Where(o => o != dir)) try { Directory.Delete(old, true); } catch { }
        }
        catch (Exception x) { Ui.Log($"appimage {appImage}: {x.Message}"); }
        return File.Exists(f) ? f : null;
    }
}

public class GameInfo
{
    public string system = "", systemName = "", emu = "", core = "", file = "", name = "";
    public string? id, crc, textures, cheats, settings, playKey, note, screenshots, compat, update, cover, variant;
    public List<string> saves = new(), states = new(), cache = new();
    public long? playSeconds; public long size;
    public List<Toggle> patches = new(), mods = new();
    [System.Text.Json.Serialization.JsonIgnore] public string Full => Path.Combine(Paths.Root, file);
}
/// a patch or a mod that is on or off (RPCS3 patches also carry the places RPCS3 keeps them under)
public class Toggle { public string name = ""; public bool on; public List<Rpcs3Patch>? rpcs3; }
public class Rpcs3Patch { public string hash = "", title = "", serial = "", ver = ""; }

public static class GameScan
{
    public static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never };
    static string R => Paths.Root;
    public static string OutFile => Path.Combine(R, "Tools", "game-files.json");
    static readonly Encoding Latin = Encoding.Latin1;

    public static List<GameInfo> Load()
    {
        try
        {
            var games = JsonNode.Parse(File.ReadAllText(OutFile))!["games"]!.AsArray();
            // Windows' scan (game-files.ps1) writes an empty list as null and a list of one as the one alone: a game's page stopped
            // halfway there (no cheats, no patches)
            foreach (var g in games.OfType<JsonObject>())
                foreach (var k in new[] { "saves", "states", "cache", "patches", "mods" })
                    if (g[k] is not JsonArray) { var one = g[k]; g[k] = null; g[k] = one == null ? new JsonArray() : new JsonArray(one); }
            return games.Deserialize<List<GameInfo>>(Json) ?? new();
        }
        catch (Exception x) { Ui.Log("game files: " + x.Message); return new(); }
    }
    public static DateTime? Scanned() { try { return DateTime.Parse((string)JsonNode.Parse(File.ReadAllText(OutFile))!["scanned"]!); } catch { return null; } }

    // ---------- reading helpers
    static string ReadStr(byte[] b, ref int i) { int n = BitConverter.ToInt32(b, i); i += 4; if (n < 0 || n > 4096 || i + n > b.Length) throw new Exception("bad string"); var s = Encoding.UTF8.GetString(b, i, n); i += n; return s; }
    /// DuckStation's / PCSX2's game lists: entries start with a path (u32 length + UTF-8); then the serial; PCSX2 has the CRC 5 bytes before the next entry
    internal static Dictionary<string, (string serial, string? crc)> GameListCache(string file, bool pcsx2)
    {
        var map = new Dictionary<string, (string, string?)>(); if (!File.Exists(file)) return map;
        var b = File.ReadAllBytes(file); var s = Latin.GetString(b);
        var starts = Regex.Matches(s, @"(?<=[\s\S]{4})/[^\x00-\x1f]{2,}?\.[A-Za-z0-9]{2,4}(?=[\x00-\x1f])").Select(m => m.Index - 4)
            .Where(i => { int n = BitConverter.ToInt32(b, i); return n > 3 && n < 1024 && i + 4 + n <= b.Length && b[i + 4] == (byte)'/'; }).Distinct().ToList();
        for (int k = 0; k < starts.Count; k++)
            try
            {
                int i = starts[k]; var path = ReadStr(b, ref i); var serial = ReadStr(b, ref i);
                if (!Regex.IsMatch(serial, @"^[A-Z]{4}-\d{3,5}$|^HASH-")) continue;
                string? crc = null;
                if (pcsx2) { int end = k + 1 < starts.Count ? starts[k + 1] : b.Length; crc = BitConverter.ToUInt32(b, end - 5).ToString("X8"); }
                map[Path.GetFileName(path).ToLowerInvariant()] = (serial, crc);
            }
            catch { }
        return map;
    }
    public static Dictionary<string, string> Sfo(string? file)
    {
        var o = new Dictionary<string, string>(); if (file == null || !File.Exists(file)) return o;
        try { return SfoBytes(File.ReadAllBytes(file)); } catch { return o; }
    }
    static Dictionary<string, string> SfoBytes(byte[] b)
    {
        var o = new Dictionary<string, string>(); if (b.Length < 20 || Encoding.ASCII.GetString(b, 1, 3) != "PSF") return o;
        int kt = BitConverter.ToInt32(b, 8), dt = BitConverter.ToInt32(b, 12), n = BitConverter.ToInt32(b, 16);
        for (int e = 0; e < n; e++)
        {
            int p = 20 + 16 * e, ko = BitConverter.ToUInt16(b, p), len = BitConverter.ToInt32(b, p + 4), off = BitConverter.ToInt32(b, p + 12), z = Array.IndexOf(b, (byte)0, kt + ko);
            var key = Encoding.ASCII.GetString(b, kt + ko, z - kt - ko);
            if (key is "TITLE_ID" or "TITLE" or "APP_VER" or "CATEGORY") o[key] = Encoding.UTF8.GetString(b, dt + off, len).TrimEnd('\0');
        }
        return o;
    }
    internal static string? NspTitleId(string file)
    {
        try
        {
            var h = new byte[8192]; using (var fs = File.OpenRead(file)) fs.Read(h, 0, h.Length);
            if (Encoding.ASCII.GetString(h, 0, 4) != "PFS0") return null;
            int n = BitConverter.ToInt32(h, 4), ss = BitConverter.ToInt32(h, 8), st = 16 + 24 * n;
            var names = Encoding.ASCII.GetString(h, st, Math.Min(ss, 8192 - st)).Split('\0');
            var t = names.FirstOrDefault(x => Regex.IsMatch(x, @"^([0-9a-fA-F]{16})[0-9a-fA-F]{16}\.tik$"));
            if (t != null) return t[..16].ToUpperInvariant();
            for (int e = 0; e < n; e++)
            {
                int p = 16 + 24 * e, no = BitConverter.ToInt32(h, p + 16); int z = Array.IndexOf(h, (byte)0, st + no); if (z < 0) continue;
                var nm = Encoding.ASCII.GetString(h, st + no, z - st - no); if (!nm.EndsWith(".cnmt.xml")) continue;
                long off = BitConverter.ToInt64(h, p) + st + ss, len = BitConverter.ToInt64(h, p + 8); if (len > 65536) continue;
                var x = new byte[len]; using (var fs = File.OpenRead(file)) { fs.Seek(off, SeekOrigin.Begin); fs.Read(x, 0, (int)len); }
                var m = Regex.Match(Encoding.UTF8.GetString(x), "<Id>0x([0-9a-fA-F]{16})</Id>"); if (m.Success) return m.Groups[1].Value.ToUpperInvariant();
            }
        }
        catch { }
        return null;
    }
    /// one file out of an ISO 9660 image (a PS3 ISO's PS3_GAME/PARAM.SFO, a PSP's UMD_DATA.BIN)
    static byte[]? IsoFile(string file, params string[] parts)
    {
        try
        {
            using var fs = File.OpenRead(file); var b = new byte[2048]; fs.Seek(16 * 2048, SeekOrigin.Begin); fs.Read(b, 0, 2048);
            if (Encoding.ASCII.GetString(b, 1, 5) != "CD001") return null;
            int lba = BitConverter.ToInt32(b, 158), len = BitConverter.ToInt32(b, 166);
            foreach (var part in parts)
            {
                var d = new byte[Math.Min(len, 1 << 20)]; fs.Seek((long)lba * 2048, SeekOrigin.Begin); fs.Read(d, 0, d.Length); int i = 0; bool hit = false;
                while (i < d.Length - 33)
                {
                    int rl = d[i]; if (rl == 0) { i = (i / 2048 + 1) * 2048; continue; }
                    var nm = Encoding.ASCII.GetString(d, i + 33, d[i + 32]).Split(';')[0];
                    if (string.Equals(nm, part, StringComparison.OrdinalIgnoreCase)) { lba = BitConverter.ToInt32(d, i + 2); len = BitConverter.ToInt32(d, i + 10); hit = true; break; }
                    i += rl;
                }
                if (!hit) return null;
            }
            var o = new byte[Math.Min(len, 4 << 20)]; fs.Seek((long)lba * 2048, SeekOrigin.Begin); fs.Read(o, 0, o.Length); return o;
        }
        catch { return null; }
    }
    /// a 3DS game's title ID, from its own header (.3ds / .cci: NCSD, .cxi / .app: NCCH); null for the other kinds
    internal static string? Id3ds(string file)
    {
        try
        {
            var h = new byte[0x200]; using (var fs = File.OpenRead(file)) if (fs.Read(h, 0, h.Length) < h.Length) return null;
            int at = Encoding.ASCII.GetString(h, 0x100, 4) switch { "NCSD" => 0x108, "NCCH" => 0x118, _ => -1 };
            return at < 0 ? null : BitConverter.ToUInt64(h, at).ToString("X16");
        }
        catch { return null; }
    }
    /// one game's number, as the scan knows it (PS1, PS2, PSP: its serial; GameCube, Wii: its ID), else from the last time it was played or
    /// from the file itself
    internal static string? IdOf(string emu, string core, string rom)
    {
        static string Full(string p) { try { return Path.GetFullPath(Path.IsPathRooted(p) ? p : Path.Combine(R, OperatingSystem.IsWindows() ? p : p.Replace('\\', '/'))); } catch { return p; } }
        var how = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal; var f = Full(rom);
        if (Load().FirstOrDefault(g => g.emu == emu && g.id != null && g.file != null && Full(g.file).Equals(f, how)) is { } hit && !(emu == "retroarch" && hit.id == Path.GetFileNameWithoutExtension(rom))) return hit.id;
        try { if (File.Exists(PlayedFile)) foreach (var (k, x) in JsonNode.Parse(File.ReadAllText(PlayedFile))!.AsObject()) if ((string?)x?["emu"] == emu && (string?)x["id"] is { Length: > 0 } id && Full(k).Equals(f, how)) return id; } catch { }
        if (emu == "dolphin") return DiscId(rom.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase) ? FirstOfM3u(rom) ?? rom : rom);
        if (emu == "ppsspp" || emu == "retroarch" && core == "ppsspp")
            return IsoFile(rom, "UMD_DATA.BIN") is { } u && Regex.Match(Encoding.ASCII.GetString(u, 0, Math.Min(32, u.Length)), @"^([A-Z]{4}-\d{5})") is { Success: true } m ? m.Groups[1].Value : null;
        return null;
    }
    /// a PSP game's number from the file itself ("ULUS10509"): a disc (.iso), a packed one (.cso), a download (.pbp)
    internal static string? PspId(string file)
    {
        static string? No(string? s) => s != null && Regex.Match(s, @"^([A-Z]{4})-?(\d{5})") is { Success: true } m ? m.Groups[1].Value + m.Groups[2].Value : null;
        try
        {
            switch (Path.GetExtension(file).ToLowerInvariant())
            {
                case ".iso": return No(IsoFile(file, "UMD_DATA.BIN") is { } u ? Encoding.ASCII.GetString(u, 0, Math.Min(32, u.Length)) : null);
                case ".pbp":
                {
                    using var f = File.OpenRead(file); var h = new byte[40]; f.ReadExactly(h); if (Encoding.ASCII.GetString(h, 1, 3) != "PBP") return null;
                    int at = BitConverter.ToInt32(h, 8), n = BitConverter.ToInt32(h, 12) - at; if (n is <= 0 or > 1 << 16) return null; var b = new byte[n]; f.Position = at; f.ReadExactly(b); return No(SfoBytes(b).GetValueOrDefault("DISC_ID"));
                }
                case ".cso":   // blocks of the disc, each packed or as it is, their places in a table. UMD_DATA.BIN is found through the root folder, as in IsoFile
                {
                    using var f = File.OpenRead(file); var h = new byte[24]; f.ReadExactly(h); if (Encoding.ASCII.GetString(h, 0, 4) != "CISO") return null;
                    int size = BitConverter.ToInt32(h, 16), shift = h[21]; if (size is < 2048 or > 1 << 20) return null;
                    byte[] Sector(int no)
                    {
                        long pos = no * 2048L; var t = new byte[8]; f.Position = 24 + pos / size * 4; f.ReadExactly(t); uint a = BitConverter.ToUInt32(t), z = BitConverter.ToUInt32(t, 4);
                        var o = new byte[size]; f.Position = (long)(a & 0x7FFFFFFF) << shift; if (a >> 31 == 1) f.ReadExactly(o); else using (var d = new System.IO.Compression.DeflateStream(f, System.IO.Compression.CompressionMode.Decompress, true)) d.ReadAtLeast(o, size, false);
                        return o.AsSpan((int)(pos % size), 2048).ToArray();
                    }
                    var v = Sector(16); int lba = BitConverter.ToInt32(v, 158); var r = Sector(lba);
                    for (int i = 0; i < 2048 - 33 && r[i] != 0; i += r[i]) if (Encoding.ASCII.GetString(r, i + 33, Math.Min(r[i + 32], 2048 - i - 33)).Split(';')[0].Equals("UMD_DATA.BIN", StringComparison.OrdinalIgnoreCase)) return No(Encoding.ASCII.GetString(Sector(BitConverter.ToInt32(r, i + 2)), 0, 32));
                    return null;
                }
            }
        }
        catch (Exception e) { Ui.Log("psp number: " + e.Message); }
        return null;
    }
    /// the start of the disc in this file, however it is packed (.rvz has it as it is near its own start)
    static byte[] DiscHead(string file)
    {
        using var fs = File.OpenRead(file); var h = new byte[256]; fs.ReadAtLeast(h, 256, false); var kind = Encoding.ASCII.GetString(h, 0, 4);
        if (kind == "WBFS") { fs.Position = 1L << h[8]; fs.ReadAtLeast(h, 256, false); }   // (its list of discs is one sector, the first disc's start comes after it)
        else if (kind == "CISO") { fs.Position = 0x8000; fs.ReadAtLeast(h, 256, false); }
        else if (BitConverter.ToUInt32(h) == 0xB10BC001)   // .gcz: blocks, each packed or (its place has the top bit) as it is
        {
            long at = 32 + 12L * BitConverter.ToUInt32(h, 28); bool plain = BitConverter.ToUInt64(h, 32) >> 63 == 1; fs.Position = at + (long)(BitConverter.ToUInt64(h, 32) & long.MaxValue);
            if (plain) fs.ReadAtLeast(h, 256, false); else using (var z = new System.IO.Compression.ZLibStream(fs, System.IO.Compression.CompressionMode.Decompress)) z.ReadAtLeast(h, 256, false);
        }
        return h;
    }
    internal static string? DiscId(string file)
    {
        try { var h = DiscHead(file); var m = Regex.Match(Latin.GetString(h), @"(?<![A-Za-z0-9])([GRSDHW][A-Z0-9]{3}[A-Z0-9]{2})(?=[\x00\x01])"); return m.Success ? m.Groups[1].Value : null; }
        catch { return null; }
    }
    internal static string? FirstOfM3u(string m3u) { try { var l = File.ReadLines(m3u).Select(x => x.Trim()).FirstOrDefault(x => x != "" && x[0] != '#'); return l == null ? null : Path.Combine(Path.GetDirectoryName(m3u)!, OperatingSystem.IsWindows() ? l : l.Replace('\\', '/')); } catch { return null; } }
    static IEnumerable<string> Files(string dir, string pattern = "*") => Directory.Exists(dir) ? Directory.EnumerateFiles(dir, pattern) : Enumerable.Empty<string>();
    static IEnumerable<string> Dirs(string dir, string pattern = "*") => Directory.Exists(dir) ? Directory.EnumerateDirectories(dir, pattern) : Enumerable.Empty<string>();

    public static readonly Dictionary<string, string> RaCoreDir = new() { ["mgba"] = "mGBA", ["gearsystem"] = "Gearsystem", ["stella"] = "Stella", ["prosystem"] = "ProSystem", ["mednafen_pce_fast"] = "Beetle PCE Fast", ["fbneo"] = "FinalBurn Neo", ["mesen"] = "Mesen", ["snes9x"] = "Snes9x", ["genesis_plus_gx"] = "Genesis Plus GX", ["picodrive"] = "PicoDrive", ["bluemsx"] = "blueMSX", ["mupen64plus_next"] = "Mupen64Plus-Next", ["mednafen_saturn"] = "Beetle Saturn", ["flycast"] = "Flycast", ["mednafen_psx_hw"] = "Beetle PSX HW", ["pcsx2"] = "LRPS2", ["ppsspp"] = "PPSSPP", ["melondsds"] = "melonDS DS", ["azahar"] = "Azahar", ["dolphin"] = "dolphin-emu" };

    /// the games the launcher started, with the number it learned (Tools/game-ids-played.json: "Games/PS2/x.chd" -> { id, crc, emu })
    public static string PlayedFile => Path.Combine(R, "Tools", "game-ids-played.json");
    public static void NotePlayed(string rom, string emu, string id, string? crc)
    {
        try
        {
            var all = File.Exists(PlayedFile) ? JsonNode.Parse(File.ReadAllText(PlayedFile))!.AsObject() : new JsonObject();
            all[Path.GetRelativePath(R, rom)] = new JsonObject { ["id"] = id, ["crc"] = crc, ["emu"] = emu };
            File.WriteAllText(PlayedFile, all.ToJsonString(Json));
        }
        catch (Exception x) { Ui.Log("game id: " + x.Message); }
    }

    public static List<GameInfo> Scan(Action<string>? log = null)
    {
        var games = new List<GameInfo>();
        var ps1 = GameListCache(Path.Combine(EmuDirs.Ds, "cache/gamelist.cache"), false);
        var ps2 = GameListCache(Path.Combine(EmuDirs.Ps2, "cache/gamelist.cache"), true);
        var ps2States = new Dictionary<string, string>();
        foreach (var f in Files(Path.Combine(EmuDirs.Ps2, "sstates"))) { var m = Regex.Match(Path.GetFileName(f), @"^([A-Z]{4}-\d{5}) \(([0-9A-F]{8})\)"); if (m.Success) ps2States[m.Groups[1].Value] = m.Groups[2].Value; }
        var played = new Dictionary<string, (string id, string? crc)>();
        try { if (File.Exists(PlayedFile)) foreach (var p in JsonNode.Parse(File.ReadAllText(PlayedFile))!.AsObject()) played[p.Key.Replace('\\', '/')] = ((string)p.Value!["id"]!, (string?)p.Value["crc"]); } catch { }
        var ps3Ver = new Dictionary<string, string?>();

        var sysFile = Path.Combine(R, "ES-DE/ES-DE/custom_systems/es_systems.xml"); if (!File.Exists(sysFile)) return games;
        var inM3u = new HashSet<string>();
        foreach (var m3 in Directory.Exists(Paths.Games) ? Directory.EnumerateFiles(Paths.Games, "*.m3u", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive }) : Enumerable.Empty<string>())
            foreach (var l in File.ReadLines(m3).Select(x => x.Trim()).Where(x => x != "")) inM3u.Add(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(m3)!, l)).ToLowerInvariant());

        foreach (var s in XDocument.Load(sysFile).Root!.Elements("system").Where(s => (string?)s.Element("name") is not ("players" or "multiplayer" or "settings" or "exit")))   // (the "Switch player" tile and the multiplayer list, not games)
        {
            var cmd =(string?)s.Elements("command").FirstOrDefault() ?? "";
            var m = Regex.Match(cmd, @"--emu (\S+)(?: --core (\S+))?");
            string sys = (string)s.Element("name")!, full = (string?)s.Element("fullname") ?? sys, emu = m.Groups[1].Value, core = m.Groups[2].Value;
            var dir = Path.Combine(Paths.Games, ((string?)s.Element("path") ?? "").Replace("%ROMPATH%", "").Trim('/', '\\'));
            var ext = ((string?)s.Element("extension") ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (!Directory.Exists(dir)) continue;
            foreach (var f in Directory.GetFiles(dir).Where(f => ext.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f))
            {
                if (inM3u.Contains(f.ToLowerInvariant())) continue;
                var fx = Path.GetExtension(f).ToLowerInvariant(); var b = Path.GetFileNameWithoutExtension(f);
                if (sys == "ps3" && fx == ".iso" && Directory.Exists(Path.Combine(dir, b))) continue;
                var key = Path.GetRelativePath(R, f);
                var g = new GameInfo { system = sys, systemName = full, emu = emu, core = core, file = key, name = b };
                played.TryGetValue(key, out var pl);
                try { Fill(g, f, fx, b, pl, ps1, ps2, ps2States, ps3Ver); } catch (Exception x) { log?.Invoke($"{b}: {x.Message}"); }
                games.Add(g);
            }
        }
        Extras(games, ps3Ver);
        Names(games);
        Directory.CreateDirectory(Path.GetDirectoryName(OutFile)!);
        File.WriteAllText(OutFile, new JsonObject { ["scanned"] = DateTime.Now.ToString("s"), ["root"] = R, ["games"] = JsonSerializer.SerializeToNode(games, Json) }.ToJsonString(Json));
        log?.Invoke($"game files: {games.Count} games, {games.Count(g => g.id != null)} with their number");
        return games;
    }

    static void Fill(GameInfo g, string f, string fx, string b, (string id, string? crc) pl, Dictionary<string, (string serial, string? crc)> ps1, Dictionary<string, (string serial, string? crc)> ps2, Dictionary<string, string> ps2States, Dictionary<string, string?> ps3Ver)
    {
        switch (g.emu)
        {
            case "duckstation":
            {
                var first = fx == ".m3u" ? FirstOfM3u(f) ?? f : f;
                if (ps1.TryGetValue(Path.GetFileName(first).ToLowerInvariant(), out var e) || ps1.TryGetValue(Path.GetFileName(f).ToLowerInvariant(), out e)) g.id = e.serial; else g.id = pl.id;
                var d = EmuDirs.Ds;
                g.saves = Files(Path.Combine(d, "memcards")).Where(x => Path.GetFileNameWithoutExtension(x).StartsWith(b + "_") || (g.id != null && Path.GetFileName(x).StartsWith(g.id))).ToList();
                if (g.id != null)
                {
                    g.states = Files(Path.Combine(d, "savestates"), g.id + "_*").ToList();
                    g.textures = Path.Combine(d, "textures", g.id, "replacements"); g.cheats = Path.Combine(d, "cheats", g.id + ".cht"); g.settings = Path.Combine(d, "gamesettings", g.id + ".ini"); g.playKey = g.id;
                }
                break;
            }
            case "pcsx2":
            {
                if (ps2.TryGetValue(Path.GetFileName(f).ToLowerInvariant(), out var e)) { g.id = e.serial; g.crc = e.crc; } else { g.id = pl.id; g.crc = pl.crc; }
                if (g.id != null && ps2States.TryGetValue(g.id, out var c)) g.crc = c;
                var d = EmuDirs.Ps2; var card = Path.Combine(d, "memcards/Mcd001.ps2"); bool folderCard = Directory.Exists(card);
                if (folderCard) { if (g.id != null) g.saves = Dirs(card).Where(x => Path.GetFileName(x).Contains(g.id) || Path.GetFileName(x).Contains(g.id.Replace("-", ""))).ToList(); }
                else g.saves = Directory.Exists(Path.Combine(d, "memcards")) ? Directory.EnumerateFileSystemEntries(Path.Combine(d, "memcards")).Where(x => Regex.IsMatch(Path.GetFileName(x), "^Mcd00[12]")).ToList() : new();
                if (g.id != null)
                {
                    g.states = Files(Path.Combine(d, "sstates"), g.id + " *").ToList();
                    g.textures = Path.Combine(d, "textures", g.id, "replacements"); g.playKey = g.id;
                    if (g.crc != null) { g.cheats = Path.Combine(d, "cheats", $"{g.id}_{g.crc}.pnach"); g.settings = Path.Combine(d, "gamesettings", $"{g.id}_{g.crc}.ini"); }
                }
                if (!folderCard) g.note = "PCSX2 keeps every game's saves on one memory card|PCSX2 يخلي ملفات حفظ كل الألعاب في بطاقة ذاكرة وحدة";
                break;
            }
            case "dolphin":
            {
                var mm = Regex.Match(Path.GetFileName(f), @"\[([GRSDHW][A-Z0-9]{5})\]"); g.id = mm.Success ? mm.Groups[1].Value : DiscId(fx == ".m3u" ? FirstOfM3u(f) ?? f : f);
                var d = EmuDirs.DolData;
                if (g.id != null)
                {
                    g.states = Files(Path.Combine(d, "StateSaves"), g.id + ".s*").ToList();
                    g.textures = Path.Combine(d, "Load/Textures", g.id); g.cheats = Path.Combine(d, "GameSettings", g.id + ".ini"); g.settings = g.cheats; g.playKey = g.id;
                    if (g.system == "wii") { var hex = string.Concat(g.id[..4].Select(ch => ((int)ch).ToString("x2"))); var sv = Path.Combine(d, "Wii/title/00010000", hex); if (Directory.Exists(sv)) g.saves.Add(sv); }
                    else if (Directory.Exists(Path.Combine(d, "GC"))) g.saves = Directory.EnumerateFiles(Path.Combine(d, "GC"), "*", SearchOption.AllDirectories).Where(x => Path.GetFileName(x).StartsWith("MemoryCard") || Path.GetFileName(x).Contains(g.id[..4])).ToList();
                    g.cache = Files(Path.Combine(EmuDirs.DolCache, "Shaders"), "*" + g.id + "*").ToList();
                }
                break;
            }
            case "rpcs3":
            {
                if (fx == ".iso" && IsoFile(f, "PS3_GAME", "PARAM.SFO") is { } sb) { var sfo = SfoBytes(sb); if (sfo.TryGetValue("TITLE_ID", out var tid)) { g.id = tid; if (sfo.TryGetValue("TITLE", out var t)) g.name = t; ps3Ver[f] = sfo.GetValueOrDefault("APP_VER"); } }
                if (fx == ".game")
                {
                    var p = Emulator.GameFile(f);
                    if (File.Exists(p)) { var top = Path.GetDirectoryName(Path.GetDirectoryName(p)!)!; var sfo = Sfo(Path.Combine(top, "PARAM.SFO")); if (sfo.TryGetValue("TITLE_ID", out var tid)) { g.id = tid; if (sfo.TryGetValue("TITLE", out var t)) g.name = t; } ps3Ver[f] = sfo.GetValueOrDefault("APP_VER"); }
                }
                if (g.id == null && Regex.Match(b, "[A-Z]{4}\\d{5}") is { Success: true } mid) g.id = mid.Value;
                var d = EmuDirs.Rp;
                if (g.id != null)
                {
                    g.saves = Dirs(Path.Combine(d, "dev_hdd0/home/00000001/savedata"), g.id + "*").ToList();
                    g.states = Files(Path.Combine(d, "savestates", g.id)).ToList();
                    g.settings = Path.Combine(d, "custom_configs", $"config_{g.id}.yml"); var ch = Path.Combine(EmuDirs.RpCache, "cache", g.id); if (Directory.Exists(ch)) g.cache.Add(ch); g.playKey = g.id;
                }
                break;
            }
            case "cemu":
            {
                var p = Emulator.GameFile(f);
                if (File.Exists(p))
                {
                    var meta = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(p)!)!, "meta", "meta.xml");
                    if (File.Exists(meta)) { var x = File.ReadAllText(meta); var t = Regex.Match(x, "<title_id[^>]*>([0-9A-Fa-f]{16})<"); if (t.Success) g.id = t.Groups[1].Value.ToUpperInvariant(); var n = Regex.Match(x, "<longname_en[^>]*>([^<]+)<"); if (n.Success) g.name = Regex.Replace(n.Groups[1].Value, @"\s+", " ").Trim(); }
                }
                if (g.id != null)
                {
                    var low = g.id[8..].ToLowerInvariant(); var sv = Path.Combine(EmuDirs.Mlc, "usr/save/00050000", low); if (Directory.Exists(sv)) g.saves.Add(sv);
                    g.textures = Path.Combine(EmuDirs.CemuData, "graphicPacks"); g.settings = Path.Combine(EmuDirs.CemuData, "gameProfiles", g.id.ToLowerInvariant() + ".ini");
                    var sc = Path.Combine(EmuDirs.CemuCache, "shaderCache"); if (Directory.Exists(sc)) g.cache = Directory.EnumerateFiles(sc, g.id.ToLowerInvariant() + "*", SearchOption.AllDirectories).ToList(); g.playKey = g.id;
                }
                g.note = "Wii U has no save states: save inside the game|وي يو ما فيه حفظ مكان: احفظ من داخل اللعبة";
                break;
            }
            case "xemu": g.note = "The Xbox keeps the saves of all its games on one hard disk. The cloud does not copy it, a full backup does|جهاز Xbox يخلي ملفات حفظ كل ألعابه في قرص صلب واحد. ما ينرفع للسحابة، وينحفظ في النسخة الاحتياطية الكاملة"; if (Directory.Exists(EmuDirs.XboxDisks)) g.saves = Files(EmuDirs.XboxDisks).ToList(); break;
            case "xenia": g.note = "The Xbox 360 has no save states: save inside the game|إكس بوكس 360 ما فيه حفظ مكان: احفظ من داخل اللعبة"; break;
            case "vita3k":
            {
                g.id = NewConsoles.VitaId(f); g.note = "The PS Vita has no save states: save inside the game|PS Vita ما فيه حفظ مكان: احفظ من داخل اللعبة"; if (g.id == null) break;
                g.saves = Dirs(Path.Combine(EmuDirs.VitaFs, "ux0/user")).SelectMany(u => Dirs(Path.Combine(u, "savedata"), g.id)).ToList(); g.playKey = g.id;
                break;
            }
            case "lichii":
            {
                var mm = Regex.Match(Path.GetFileName(f), @"\[([0-9A-Fa-f]{16})\]");
                if (mm.Success) g.id = mm.Groups[1].Value.ToUpperInvariant(); else if (fx is ".nsp" or ".nsz") g.id = NspTitleId(f);
                g.id ??= pl.id;
                var d = EmuDirs.LiData;
                if (g.id != null)
                {
                    g.saves = Dirs(Path.Combine(d, "nand/user/save/0000000000000000")).SelectMany(u => Dirs(u, g.id)).ToList();
                    g.textures = Path.Combine(d, "load", g.id); g.cheats = g.textures; g.settings = Path.Combine(EmuDirs.LiCfg, "custom", g.id + ".ini");
                    var ch = Path.Combine(EmuDirs.LiCache, "shader", g.id); if (Directory.Exists(ch)) g.cache.Add(ch); g.playKey = g.id;
                }
                else if (fx == ".xci") g.note = "Its number shows after you play it once through Oasis Play|رقمها يطلع بعد ما تلعبها مرة عن طريق Oasis Play";
                break;
            }
            case "retroarch":
            {
                GameScan.RaCoreDir.TryGetValue(g.core, out var c); g.id = b; var d = EmuDirs.Ra;
                if (g.core == "ppsspp" && fx == ".iso" && IsoFile(f, "UMD_DATA.BIN") is { } u) { var mm = Regex.Match(Encoding.ASCII.GetString(u, 0, Math.Min(32, u.Length)), @"^([A-Z]{4}-\d{5})"); if (mm.Success) g.id = mm.Groups[1].Value; }
                if (c != null)
                {
                    g.saves = Files(Path.Combine(d, "saves", c), b + ".*").ToList();
                    g.states = Files(Path.Combine(d, "states", c), b + ".state*").ToList();
                    g.cheats = Path.Combine(d, "cheats", c, b + ".cht"); g.settings = Path.Combine(d, "config", c, b + ".opt");
                }
                var bios = Path.Combine(R, "BIOS/RetroArch");
                g.textures = g.core switch { "mupen64plus_next" => Path.Combine(bios, "Mupen64plus/hires_texture"), "ppsspp" or "azahar" => TexPacks.RaDir(g.core), "flycast" => Path.Combine(bios, "dc/textures"), "dolphin" => Path.Combine(bios, "dolphin-emu/Load/Textures"), _ => null };
                break;
            }
        }
    }

    // ---------- play time, size, patches, mods, updates, screenshots, PS3 compatibility
    static void Extras(List<GameInfo> games, Dictionary<string, string?> ps3Ver)
    {
        var play = new Dictionary<string, long>();
        foreach (var pf in new[] { Path.Combine(EmuDirs.Ds, "playtime.dat"), Path.Combine(EmuDirs.Ps2, "inis/playtime.dat") })
            if (File.Exists(pf)) foreach (var l in File.ReadLines(pf)) { var p = Regex.Split(l.Trim(), @"\s+"); if (p.Length >= 2 && long.TryParse(p[1], out var v)) play[p[0]] = v; }
        var tp = Path.Combine(EmuDirs.DolCfg, "TimePlayed.ini");
        if (File.Exists(tp)) foreach (var l in File.ReadLines(tp)) { var m = Regex.Match(l, @"^(\w{6})\s*=\s*0x([0-9A-Fa-f]+)"); if (m.Success) play[m.Groups[1].Value] = (long)(Convert.ToUInt64(m.Groups[2].Value, 16) / 1000); }
        var lb = Path.Combine(EmuDirs.LiData, "play_time/playtime.bin");
        if (File.Exists(lb)) { var bb = File.ReadAllBytes(lb); for (int i = 0; i + 16 <= bb.Length; i += 16) play[BitConverter.ToUInt64(bb, i).ToString("X16")] = (long)BitConverter.ToUInt64(bb, i + 8); }
        var rp = Path.Combine(EmuDirs.Rp, "GuiConfigs/persistent_settings.dat");
        if (File.Exists(rp)) { bool sec = false; foreach (var l in File.ReadLines(rp)) { var h = Regex.Match(l, @"^\[(.+)\]"); if (h.Success) sec = h.Groups[1].Value == "Playtime"; else if (sec && Regex.Match(l, @"^(\w{9})=(\d+)") is { Success: true } m) play[m.Groups[1].Value] = long.Parse(m.Groups[2].Value) / 1000; } }
        var cx = Path.Combine(EmuDirs.CemuCfg, "settings.xml");
        if (File.Exists(cx)) foreach (Match m in Regex.Matches(File.ReadAllText(cx), @"(?s)<title_id>(\d+)</title_id>.*?<time_played>(\d+)</time_played>")) play[ulong.Parse(m.Groups[1].Value).ToString("X16")] = long.Parse(m.Groups[2].Value) * 60;

        var serials = games.Where(g => g.emu == "rpcs3" && g.id != null).Select(g => g.id!).ToHashSet();
        var (ps3Patch, ps3On) = Rpcs3Patches(serials);
        var compat = new Dictionary<string, string>();
        try { var cdb = Path.Combine(EmuDirs.Rp, "GuiConfigs/compat_database.dat"); if (File.Exists(cdb)) foreach (var p in JsonNode.Parse(File.ReadAllText(cdb))!["results"]!.AsObject()) compat[p.Key] = (string)p.Value!["status"]!; } catch { }
        var shots = new Dictionary<string, string> { ["duckstation"] = Path.Combine(EmuDirs.Ds, "screenshots"), ["pcsx2"] = Path.Combine(EmuDirs.Ps2, "snaps"), ["dolphin"] = Path.Combine(EmuDirs.DolData, "ScreenShots"), ["rpcs3"] = Path.Combine(EmuDirs.Rp, "screenshots"), ["cemu"] = Path.Combine(EmuDirs.CemuData, "screenshots"), ["lichii"] = Path.Combine(EmuDirs.LiData, "screenshots"), ["xemu"] = Path.Combine(EmuDirs.Xemu, "screenshots"), ["xenia"] = Path.Combine(EmuDirs.Xenia, "screenshots"), ["vita3k"] = Path.Combine(EmuDirs.VitaCfg, "screenshots"), ["retroarch"] = Path.Combine(EmuDirs.Ra, "screenshots") };
        var disabled = Cheats.LichiiDisabledAll();
        var upd = Directory.Exists(Path.Combine(Paths.Games, "Switch Updates & DLC")) ? Directory.EnumerateFiles(Path.Combine(Paths.Games, "Switch Updates & DLC"), "*", SearchOption.AllDirectories).Select(Path.GetFileName).ToList() : new();
        string? dsPatches = null, ps2Patches = null;
        foreach (var g in games)
        {
            if (g.playKey != null && play.TryGetValue(g.playKey, out var s)) g.playSeconds = s;
            g.screenshots = shots.GetValueOrDefault(g.emu);
            var tex = g.textures != null && g.emu is not ("cemu" or "retroarch") ? g.textures : null;
            g.size = SizeOf(g.saves.Concat(g.states).Concat(g.cache).Append(tex));
            if (g.emu == "rpcs3" && g.id != null) g.compat = compat.GetValueOrDefault(g.id);
            switch (g.emu)
            {
                case "pcsx2" when g.id != null && g.crc != null:
                    ps2Patches ??= EmuDirs.FromAppImage("PCSX2.AppImage", "usr/bin/resources/patches.zip") ?? "";
                    g.patches = PatchList(ZipText(ps2Patches, $"{g.id}_{g.crc}.pnach") ?? ZipText(ps2Patches, $"{g.crc}.pnach"), g.settings); break;
                case "duckstation" when g.id != null:
                    dsPatches ??= EmuDirs.FromAppImage("DuckStation.AppImage", "usr/bin/resources/patches.zip") ?? "";
                    g.patches = PatchList(ZipText(dsPatches, g.id + ".cht"), g.settings); break;
                case "lichii" when g.id != null:
                    g.mods = Dirs(Path.Combine(EmuDirs.LiData, "load", g.id)).Select(d => new Toggle { name = Path.GetFileName(d), on = !(disabled.GetValueOrDefault(g.id)?.Contains(Path.GetFileName(d)) ?? false) }).ToList();
                    var n = upd.Count(u => u!.Contains("[" + g.id[..12], StringComparison.OrdinalIgnoreCase));
                    if (n > 0) g.update = $"{n} file(s) in Switch Updates & DLC|{n} ملف في مجلد التحديثات والإضافات"; break;
                case "cemu" when g.id != null:
                {
                    var low = g.id[8..].ToLowerInvariant(); var parts = new List<string>();
                    var um = Path.Combine(EmuDirs.Mlc, "usr/title/0005000e", low, "meta/meta.xml"); if (File.Exists(um)) parts.Add("update v" + Regex.Match(File.ReadAllText(um), @"<title_version[^>]*>(\d+)<").Groups[1].Value);
                    if (Directory.Exists(Path.Combine(EmuDirs.Mlc, "usr/title/0005000c", low))) parts.Add("DLC");
                    g.update = parts.Count > 0 ? string.Join(" + ", parts) + "|" + string.Join(" + ", parts.Select(p => p.Replace("update", "تحديث").Replace("DLC", "إضافات"))) : "No update or DLC installed|ما فيه تحديث ولا إضافات مركّبة";
                    break;
                }
                case "rpcs3" when g.id != null:
                {
                    var av = Sfo(Path.Combine(EmuDirs.Rp, "dev_hdd0/game", g.id, "PARAM.SFO")).GetValueOrDefault("APP_VER");
                    var ver = av ?? ps3Ver.GetValueOrDefault(g.Full);
                    if (ps3Patch.TryGetValue(g.id, out var byName))
                        foreach (var (pn, ents) in byName)
                        {
                            var list = new List<Rpcs3Patch>();
                            foreach (var e in ents)
                            {
                                var use = e.vers.Contains("All") ? new List<string> { "All" } : ver != null && e.vers.Contains(ver) ? new List<string> { ver } : ver != null ? new List<string>() : e.vers;
                                list.AddRange(use.Select(v => new Rpcs3Patch { hash = e.hash, title = e.title, serial = g.id, ver = v }));
                            }
                            if (list.Count > 0) g.patches.Add(new Toggle { name = pn, on = list.Any(x => ps3On.Contains($"{x.hash}|{pn}|{x.serial}|{x.ver}")), rpcs3 = list });
                        }
                    if (av != null) g.update = $"Installed version {av}|النسخة المركّبة {av}";
                    break;
                }
            }
        }
    }
    static long SizeOf(IEnumerable<string?> paths)
    {
        long s = 0;
        foreach (var p in paths.Where(p => p != null))
            try { if (File.Exists(p)) s += new FileInfo(p!).Length; else if (Directory.Exists(p)) s += Directory.EnumerateFiles(p!, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Sum(f => new FileInfo(f).Length); } catch { }
        return s;
    }
    static string? ZipText(string zip, string name)
    {
        if (zip == "" || !File.Exists(zip)) return null;
        using var a = System.IO.Compression.ZipFile.OpenRead(zip);
        var e = a.Entries.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)); if (e == null) return null;
        using var r = new StreamReader(e.Open()); return r.ReadToEnd();
    }
    /// [Name] sections of a patch file, and which the game's settings switch on ("Enable = Name")
    static List<Toggle> PatchList(string? text, string? settingsFile)
    {
        if (text == null) return new();
        var on = settingsFile != null && File.Exists(settingsFile) ? File.ReadLines(settingsFile).Select(l => Regex.Match(l, @"^Enable = (.+)$")).Where(m => m.Success).Select(m => m.Groups[1].Value.Trim()).ToHashSet() : new HashSet<string>();
        return Regex.Matches(text, @"(?m)^\[([^\]]+)\]").Select(m => m.Groups[1].Value).Distinct().Select(n => new Toggle { name = n, on = on.Contains(n) }).ToList();
    }

    /// RPCS3's patch_config.yml (a test's copy beside its other files: the real one is never touched by a test)
    internal static string Rpcs3PatchCfg
    {
        get
        {
            var real = Path.Combine(EmuDirs.RpCfg, "patch_config.yml"); if (global::OasisPlay.GameSetting.TestStore is not { } t) return real;
            var f = Path.Combine(t, "rpcs3-patch_config.yml"); if (!File.Exists(f) && File.Exists(real)) File.Copy(real, f); return f;
        }
    }
    /// a patch's author and notes (patch.yml's "Author" / "Notes"), by its name, from the last read
    public static Dictionary<string, (string? author, string? notes)> PatchAbout = new();
    /// a PS3 game's serial and version (the game page's «المودات»: its RPCS3 patches), as the scan finds them
    public static (string? id, string? ver) Ps3Of(string f)
    {
        try
        {
            var p = f.EndsWith(".game", StringComparison.OrdinalIgnoreCase) ? Emulator.GameFile(f) : f; Dictionary<string, string>? sfo = null;
            if (p.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) && IsoFile(p, "PS3_GAME", "PARAM.SFO") is { } sb) sfo = SfoBytes(sb);
            else if (File.Exists(p)) sfo = Sfo(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(p)!)!, "PARAM.SFO"));
            string? id = sfo?.GetValueOrDefault("TITLE_ID"), ver = sfo?.GetValueOrDefault("APP_VER");
            id ??= Regex.Match(Path.GetFileName(f), "[A-Z]{4}-?\\d{5}") is { Success: true } m ? m.Value.Replace("-", "") : null;
            if (id != null && Sfo(Path.Combine(EmuDirs.Rp, "dev_hdd0/game", id, "PARAM.SFO")).GetValueOrDefault("APP_VER") is { } av) ver = av;
            return (id, ver);
        }
        catch { return (null, null); }
    }
    /// the game's RPCS3 patches as switches (the same list as Game files)
    public static List<Toggle> Ps3Patches(string id, string? ver)
    {
        var (byGame, on) = Rpcs3Patches(new HashSet<string> { id }); var l = new List<Toggle>();
        if (byGame.TryGetValue(id, out var byName))
            foreach (var (pn, ents) in byName)
            {
                var list = new List<Rpcs3Patch>();
                foreach (var e in ents) { var use = e.vers.Contains("All") ? new List<string> { "All" } : ver != null && e.vers.Contains(ver) ? new List<string> { ver } : ver != null ? new List<string>() : e.vers; list.AddRange(use.Select(v => new Rpcs3Patch { hash = e.hash, title = e.title, serial = id, ver = v })); }
                if (list.Count > 0) l.Add(new Toggle { name = pn, on = list.Any(x => on.Contains($"{x.hash}|{pn}|{x.serial}|{x.ver}")), rpcs3 = list });
            }
        return l;
    }

    // RPCS3 patches (patches/patch.yml: hash > patch name > Games > title > serial: [ versions ]) for the PS3 games here, and which are on (patch_config.yml)
    static string Unq(string s) { s = s.Trim(); if (s.Length >= 2 && ((s[0] == '"' && s[^1] == '"') || (s[0] == '\'' && s[^1] == '\''))) s = s[1..^1].Replace("\\\"", "\""); return s; }
    record PatchEnt(string hash, string title, List<string> vers);
    static (Dictionary<string, Dictionary<string, List<PatchEnt>>>, HashSet<string>) Rpcs3Patches(HashSet<string> serials)
    {
        var byGame = new Dictionary<string, Dictionary<string, List<PatchEnt>>>(); var on = new HashSet<string>();
        var py = Path.Combine(EmuDirs.Rp, "patches/patch.yml"); if (serials.Count == 0 || !File.Exists(py)) return (byGame, on);
        string? hash = null, desc = null, title = null, anc = null; bool inGames = false, inAnchors = false; var ancGames = new Dictionary<string, List<(string ser, string title, List<string> vers)>>();
        void Add(string ser, string ttl, List<string> vers)
        {
            if (!serials.Contains(ser) || hash == null || desc == null) return;
            if (!byGame.TryGetValue(ser, out var d)) byGame[ser] = d = new();
            if (!d.TryGetValue(desc, out var l)) d[desc] = l = new();
            l.Add(new PatchEnt(hash, ttl, vers));
        }
        static List<string> Vers(string s) => s.Split(',').Select(Unq).Where(x => x != "").ToList();
        foreach (var l in File.ReadLines(py))
        {
            if (Regex.IsMatch(l, @"^\s*(#|$)")) continue;
            if (l.StartsWith("Anchors:")) { inAnchors = true; hash = null; continue; }
            if (inAnchors && Regex.IsMatch(l, @"^\S")) inAnchors = false;
            if (inAnchors)
            {
                Match m;
                if ((m = Regex.Match(l, @"^  (\S+?):\s*&")).Success) { anc = m.Groups[1].Value; ancGames[anc] = new(); continue; }
                if (anc != null && (m = Regex.Match(l, @"^    (\S.*?):\s*$")).Success) { title = Unq(m.Groups[1].Value); continue; }
                if (anc != null && (m = Regex.Match(l, @"^      (\S+?):\s*\[(.*)\]")).Success) ancGames[anc].Add((Unq(m.Groups[1].Value), title ?? "", Vers(m.Groups[2].Value)));
                continue;
            }
            Match h;
            if ((h = Regex.Match(l, @"^((?:PPU|SPU|PRX|OVL)-[^\s:]+):")).Success) { hash = h.Groups[1].Value; desc = null; inGames = false; continue; }
            if (Regex.IsMatch(l, @"^\S")) { hash = null; continue; }
            if (hash == null) continue;
            if ((h = Regex.Match(l, @"^  (\S.*?):\s*$")).Success) { desc = Unq(h.Groups[1].Value); inGames = false; continue; }
            if ((h = Regex.Match(l, @"^    Games:\s*\*(\S+)")).Success) { foreach (var x in ancGames.GetValueOrDefault(h.Groups[1].Value) ?? new()) Add(x.ser, x.title, x.vers); inGames = false; continue; }
            if (Regex.IsMatch(l, @"^    Games:\s*$")) { inGames = true; continue; }
            if ((h = Regex.Match(l, @"^    (Author|Notes):\s*(.*?)\s*$")).Success && desc != null)
            {
                var a = PatchAbout.GetValueOrDefault(desc); var val = Unq(h.Groups[2].Value); if (val is "|" or ">" or "|-" or ">-") val = "";
                PatchAbout[desc] = h.Groups[1].Value == "Author" ? (val, a.notes) : (a.author, val); inGames = false; continue;
            }
            if (Regex.IsMatch(l, @"^    \S")) { inGames = false; continue; }
            if (!inGames) continue;
            if ((h = Regex.Match(l, @"^      (\S.*?):\s*$")).Success) { title = Unq(h.Groups[1].Value); continue; }
            if ((h = Regex.Match(l, @"^        (\S+?):\s*\[(.*)\]")).Success) Add(Unq(h.Groups[1].Value), title ?? "", Vers(h.Groups[2].Value));
        }
        var pc = Rpcs3PatchCfg;
        if (File.Exists(pc))
        {
            var k = new string[5];
            foreach (var l in File.ReadLines(pc))
            {
                var m = Regex.Match(l, @"^( *)(\S.*?):\s*(.*)$"); if (!m.Success) continue; int lv = m.Groups[1].Length / 2;
                if (lv <= 4) k[lv] = Unq(m.Groups[2].Value); else if (lv == 5 && m.Groups[2].Value == "Enabled" && m.Groups[3].Value.Trim() == "true") on.Add($"{k[0]}|{k[1]}|{k[3]}|{k[4]}");
            }
        }
        return (byGame, on);
    }

    // ---------- the game's real name and cover (ES-DE's list and downloaded covers); translated / modded copies take the original's
    static bool IsPicture(string p) { try { var h = new byte[4]; using (var fs = File.OpenRead(p)) fs.Read(h, 0, 4); return (h[0] == 0x89 && h[1] == 0x50) || (h[0] == 0xFF && h[1] == 0xD8); } catch { return false; } }
    static string CleanName(string n) { var c = Regex.Replace(Regex.Replace(Regex.Replace(n, @"\s*[\(\[][^\)\]]*[\)\]]", ""), @"\.nkit$", ""), @"\s{2,}", " ").Trim(); return c != "" ? c : n; }
    static void Names(List<GameInfo> games)
    {
        var es = Path.Combine(R, "ES-DE/ES-DE"); var names = new Dictionary<string, string>();
        foreach (var gl in Directory.Exists(Path.Combine(es, "gamelists")) ? Directory.EnumerateFiles(Path.Combine(es, "gamelists"), "gamelist.xml", SearchOption.AllDirectories) : Enumerable.Empty<string>())
            try { foreach (var e in XDocument.Load(gl).Root!.Elements("game")) { var p = (string?)e.Element("path"); var n = (string?)e.Element("name"); if (p != null && n != null) names[$"{Path.GetFileName(Path.GetDirectoryName(gl))}|{p.TrimStart('.', '/').ToLowerInvariant()}"] = n; } } catch { }
        string? Cover(string sys, string b, bool clean)
        {
            foreach (var top in clean ? new[] { Path.Combine(R, "Backup/arabic-covers"), Path.Combine(es, "downloaded_media") } : new[] { Path.Combine(es, "downloaded_media") })
                if (Pics.Find(Path.Combine(top, sys, "covers"), b) is { } c && IsPicture(c)) return c;
            return null;
        }
        foreach (var g in games)
        {
            var leaf = Path.GetFileName(g.file); var b = Path.GetFileNameWithoutExtension(g.file);
            var en = names.GetValueOrDefault($"{g.system}|{leaf.ToLowerInvariant()}");
            g.name = CleanName(en ?? (g.emu is "rpcs3" or "cemu" && g.name != b ? g.name : b));
            g.cover = Cover(g.system, b, false);
        }
        var byBase = games.GroupBy(g => $"{g.system}|{Path.GetFileNameWithoutExtension(g.file).ToLowerInvariant()}").ToDictionary(x => x.Key, x => x.First());
        foreach (var g in games)
        {
            var m = Regex.Match(Path.GetFileNameWithoutExtension(g.file), "^(.+) - (AR|Mod)$"); if (!m.Success) continue;
            if (!byBase.TryGetValue($"{g.system}|{m.Groups[1].Value.ToLowerInvariant()}", out var orig)) continue;   // a copy with no original stays a normal game
            var clean = Cover(g.system, Path.GetFileNameWithoutExtension(orig.file), true);
            if (clean != null) orig.cover = clean;
            bool own = g.cover != null && clean != null && !File.ReadAllBytes(g.cover).AsSpan().SequenceEqual(File.ReadAllBytes(clean));
            if (!own) g.cover = clean;
            g.name = orig.name; g.variant = m.Groups[2].Value == "AR" ? "مترجمة" : "معدّلة";
        }
        // a game's other discs (hidden in ES-DE, so no cover of their own): the cover of a disc of the same game that has one
        var byName = games.Where(g => g.cover != null).GroupBy(g => $"{g.system}|{g.name}|{g.variant}").ToDictionary(x => x.Key, x => x.First().cover);
        foreach (var g in games.Where(g => g.cover == null)) g.cover = byName.GetValueOrDefault($"{g.system}|{g.name}|{g.variant}");
    }
}
