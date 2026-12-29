using System.Runtime.InteropServices;
// Settings > Games and library > "Make games smaller": a game's file packed in the smaller form its own emulator reads (nothing is unpacked
// to play it), the same game bit for bit:
//   .chd   PS1, PS2, PSP, Dreamcast, Saturn, Sega CD, TurboGrafx-CD   chdman (MAME), which the person downloads if they want it (Tool)
//   .rvz   GameCube, Wii                                              DolphinTool, which comes with Dolphin
//   .iso   Xbox: without the film part and the filling                extract-xiso, downloaded with chdman
//   .wua / .zar / .zcci   Wii U / Xbox 360 / 3DS                      ShrinkPack.cs, nothing to download
// Left out, because they do not get smaller in a form their emulator reads: Switch, PS3 and PS Vita (locked files), cartridges and arcade
// (small, or packed already), NKit discs (already cut).
// One game at a time: packed into a hidden folder beside it, read back and compared with the game's own file from start to end, everything
// that remembers the game by its file name moved to the new name, and only then the old file goes. Whatever goes wrong before that leaves
// the game as it was.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public static class Shrink
{
    public enum How { Cd, Dvd, Rvz, Xiso, Wua, Zar, Z3ds }
    /// a game that can be packed. File: as the lists have it; Sources: its files (they go at the end); Est: its size after (-1: only known then)
    public sealed class Item
    {
        public string Sys = "", SysName = "", Folder = "", Dir = "", File = "", Name = "", To = ""; public How How; public List<string> Sources = new(); public long Size, Est = -1;
        internal List<(string file, long at, long len)> Parts = new(); internal string? Cue; internal List<CdiDisc.Track>? Cdi; internal string Kind3ds = "";
        public string State = "", Error = ""; public long After;   // "" waiting, "done", "same" (it does not get smaller), "failed", "stopped"
        public bool NeedsTool => How is How.Cd or How.Dvd or How.Xiso;
    }
    const string Temp = ".oasis-smaller"; const RegexOptions I = RegexOptions.IgnoreCase;
    static bool W => OperatingSystem.IsWindows();
    static string Tools => Path.Combine(Paths.Root, "Tools");

    // ================= the tool the person downloads
    public static class Tool
    {
        const string WinUrl = "https://github.com/mamedev/mame/releases/download/mame0289/mame0289b_x64.exe", WinSha = "a1aa7912168c9d1b05e611906bc21b8b9be3935822aead36d12a1da363150b7d"; const long WinSize = 87626249;
        const string XUrl = "https://github.com/XboxDev/extract-xiso/releases/download/build-202609111233/", XWin = "extract-xiso-Win64_Release.zip", XLin = "extract-xiso_Linux.zip";
        const string XWinSha = "fc891dfa72f08e3838a2f8b7ec34a8e4d61678da1cc8fee879677f00bf114ce3", XLinSha = "c4b9fbf86b57c74d07fb643522740ae82034d8280ccde24528752cd1cb0b798d", Mame = "org.mamedev.MAME";
        static string Home => Path.Combine(Tools, "smaller"); static string OwnChd => Path.Combine(Home, W ? "chdman.exe" : "chdman"); internal static string Xiso => Path.Combine(Home, W ? "extract-xiso.exe" : "extract-xiso");
        /// megabytes to download, and what stays on the disk
        public static (int get, int keep) Megabytes => W ? (84, 3) : pak == true ? (1, System.IO.File.Exists(Path.Combine(Home, "mame-is-ours")) ? 620 : 1) : (165, 620);   // (Linux: chdman comes in MAME's Flatpak; one that was there before stays when the tool is removed)
        static bool? pak;
        public static bool Ready => System.IO.File.Exists(Xiso) && (System.IO.File.Exists(OwnChd) || !W && (pak ??= InFlatpak()));
        public static bool Ours => Directory.Exists(Home);
        static bool InFlatpak() { try { return Proc("flatpak", new[] { "info", Mame }, null, default).code == 0; } catch { return false; } }
        internal static ProcessStartInfo Chdman(params string[] dirs)
        {
            if (System.IO.File.Exists(OwnChd)) return new(OwnChd);
            var p = new ProcessStartInfo("flatpak"); foreach (var a in new[] { "run", "--command=chdman" }.Concat(dirs.Distinct().Select(d => "--filesystem=" + d)).Append(Mame)) p.ArgumentList.Add(a); return p;
        }
        static void Get(string url, string to, string sha, Action<long, long, int>? on)
        {
            Net.Download(url, to, on, log: Ui.Log); using var f = System.IO.File.OpenRead(to);
            if (!Convert.ToHexString(SHA256.HashData(f)).Equals(sha, StringComparison.OrdinalIgnoreCase)) { f.Dispose(); System.IO.File.Delete(to); throw new InvalidDataException("the download is not the file expected: " + url); }
        }
        /// it comes from the makers' own releases, checked against the known fingerprint; of MAME only chdman is kept. on: 0..1
        public static void Install(Action<double> on)
        {
            Directory.CreateDirectory(Home); var tmp = Path.Combine(Home, "download.tmp");
            try
            {
                Get(XUrl + (W ? XWin : XLin), tmp, W ? XWinSha : XLinSha, null);
                using (var z = System.IO.Compression.ZipFile.OpenRead(tmp)) { var e = z.Entries.First(x => x.FullName.Split('/', '\\')[^1] == Path.GetFileName(Xiso)); using var s = e.Open(); using var o = System.IO.File.Create(Xiso); s.CopyTo(o); }
                System.IO.File.Delete(tmp); if (!W) System.IO.File.SetUnixFileMode(Xiso, (UnixFileMode)0b111_101_101);
                if (W)
                {
                    Get(WinUrl, tmp, WinSha, (n, _, _) => on(Math.Min(0.95, n * 0.95 / WinSize)));
                    // (a self-extractor, never started: Windows' own tar takes the one file out of it)
                    var (code, said) = Proc(Path.Combine(Environment.SystemDirectory, "tar.exe"), new[] { "-xf", tmp, "-C", Home, "chdman.exe" }, null, default); if (!System.IO.File.Exists(OwnChd)) throw new Exception($"tar {code}: {said}");
                }
                else if (!(pak = InFlatpak()).Value)
                {
                    Proc("flatpak", new[] { "remote-add", "--user", "--if-not-exists", "flathub", "https://dl.flathub.org/repo/flathub.flatpakrepo" }, null, default);
                    var (code, said) = Proc("flatpak", new[] { "install", "--user", "-y", "--noninteractive", "flathub", Mame }, l => { if (Regex.Match(l, @"(\d+)%") is { Success: true } m) on(int.Parse(m.Groups[1].Value) / 100.0); }, default);
                    pak = null; if (!Ready) throw new Exception($"flatpak {code}: {said}"); System.IO.File.WriteAllText(Path.Combine(Home, "mame-is-ours"), "");
                }
                on(1);
            }
            catch { if (!Ready) Remove(); throw; }
            finally { try { System.IO.File.Delete(tmp); } catch { } }
        }
        public static void Remove()
        {
            if (!W && System.IO.File.Exists(Path.Combine(Home, "mame-is-ours"))) Proc("flatpak", new[] { "uninstall", "--user", "-y", "--noninteractive", Mame }, null, default);
            pak = null; if (Directory.Exists(Home)) Directory.Delete(Home, true);
        }
    }

    // ================= programs run hidden, behind everything else
    static Process? now;
    static Shrink() => AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { now?.Kill(true); } catch { } };
    // Windows: the tool ends with this program, however this program ends (a job that closes with us)
    static IntPtr job;
    static void Tie(Process p)
    {
        try
        {
            if (job == IntPtr.Zero)
            {
                job = CreateJobObjectW(IntPtr.Zero, null); int n = IntPtr.Size == 8 ? 144 : 112; var b = Marshal.AllocHGlobal(n);
                try { for (int k = 0; k < n; k++) Marshal.WriteByte(b, k, 0); Marshal.WriteInt32(b, 16, 0x2000); SetInformationJobObject(job, 9, b, n); } finally { Marshal.FreeHGlobal(b); }   // LimitFlags = KILL_ON_JOB_CLOSE
            }
            AssignProcessToJobObject(job, p.Handle);
        }
        catch { }
    }
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObjectW(IntPtr a, string? name);
    [DllImport("kernel32")] static extern bool SetInformationJobObject(IntPtr job, int kind, IntPtr info, int size);
    [DllImport("kernel32")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr p);
    static (int code, string said) Proc(string exe, IEnumerable<string> args, Action<string>? line, CancellationToken stop) { var p = new ProcessStartInfo(exe); foreach (var a in args) p.ArgumentList.Add(a); return Proc(p, line, stop); }
    static (int code, string said) Proc(ProcessStartInfo i, Action<string>? line, CancellationToken stop)
    {
        i.UseShellExecute = false; i.CreateNoWindow = true; i.RedirectStandardOutput = i.RedirectStandardError = true; if (i.FileName == "flatpak") i.Environment["LC_ALL"] = "C.UTF-8";
        using var p = Process.Start(i)!; now = p; if (W) Tie(p); try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        var said = new StringBuilder();
        void Read(StreamReader r)   // (a progress line ends with \r)
        {
            var b = new char[512]; var l = new StringBuilder(); int n; void End() { var s = l.ToString().Trim(); l.Clear(); if (s == "") return; if (line != null) line(s); lock (said) if (said.Length < 4000 && !s.Contains("% complete")) said.Append(s).Append('\n'); }
            while ((n = r.Read(b, 0, b.Length)) > 0) for (int k = 0; k < n; k++) if (b[k] is '\r' or '\n') End(); else l.Append(b[k]); End();
        }
        var t = new[] { Task.Run(() => Read(p.StandardOutput)), Task.Run(() => Read(p.StandardError)) };
        using (stop.Register(() => { try { p.Kill(true); } catch { } })) {
            // (a tool that does nothing at all for a minute waits on a window nobody asked for: ended, and the game stays as it was)
            var cpu = TimeSpan.Zero; int idle = 0;
            while (!p.WaitForExit(5000)) if (W) try { p.Refresh(); var c = p.TotalProcessorTime; idle = c - cpu < TimeSpan.FromMilliseconds(20) ? idle + 1 : 0; cpu = c; if (idle >= 12) { p.Kill(true); throw new TimeoutException(Path.GetFileName(i.FileName) + " does nothing"); } } catch (InvalidOperationException) { }
            p.WaitForExit(); Task.WaitAll(t);
        }
        now = null; stop.ThrowIfCancellationRequested(); return (p.ExitCode, said.ToString().Trim());
    }
    static ProcessStartInfo Dolphin(string user, params string[] dirs)
    {
        ProcessStartInfo p;
        if (W) p = new(Path.Combine(Paths.Root, "Emulators", "Dolphin", "DolphinTool.exe"));
        else { p = new("flatpak"); foreach (var a in new[] { "run", "--command=dolphin-tool" }.Concat(dirs.Distinct().Select(d => "--filesystem=" + d)).Append("org.DolphinEmu.dolphin-emu")) p.ArgumentList.Add(a); }
        return p;
    }
    static bool HasDolphin => W ? System.IO.File.Exists(Path.Combine(Paths.Root, "Emulators", "Dolphin", "DolphinTool.exe")) : Emu("flatpak-dolphin");
    static bool? dol; static bool Emu(string _) { try { return dol ??= Proc("flatpak", new[] { "info", "org.DolphinEmu.dolphin-emu" }, null, default).code == 0; } catch { return false; } }

    // ================= which games
    static readonly HashSet<string> Discs = new() { "psx", "ps2", "dreamcast", "saturn", "segacd", "pcenginecd" };
    /// every game here that has a smaller form, its size now and about how much after; rest: how many have none (or are packed already)
    public static (List<Item> items, int rest) Find(CancellationToken stop = default)
    {
        var l = new List<Item>(); int rest = 0;
        foreach (var s in GameList.Systems())
        {
            if (!Directory.Exists(s.Dir)) continue; if (!Running) Clean(s.Dir);
            var files = GameList.Files(s); var parts = GameList.DiscParts(files); if (s.Name is "gc" or "wii" && !HasDolphin) continue;
            foreach (var f in files)
            {
                stop.ThrowIfCancellationRequested(); if (parts.Contains(f) || f.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase)) continue;
                Item? it = null; try { it = Of(s, f, files); if (it != null) { it.Size = it.Sources.Sum(Length); it.Est = Estimate(it, stop); } } catch (OperationCanceledException) { throw; } catch (Exception e) { Ui.Log($"smaller: {f}: {e.Message}"); }
                // (worth it: 3 % or more, and 10 MB)
                if (it == null || it.Est >= 0 && (it.Est > it.Size * 0.97 || it.Size - it.Est < 10 << 20)) { if (it != null) Ui.Log($"smaller: {it.Name} ({it.Sys}): no gain, {it.Size >> 20} -> {it.Est >> 20} MB"); rest++; continue; }
                l.Add(it);
            }
        }
        return (l, rest);
    }
    /// the program was closed in the middle of a game: its half-made copy goes
    public static void Leftovers() { try { if (!Running) foreach (var s in GameList.Systems()) if (!Running) Clean(s.Dir); } catch (Exception e) { Ui.Log("smaller: leftovers: " + e.Message); } }
    static long Length(string p) => Directory.Exists(p) ? new DirectoryInfo(p).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : new FileInfo(p).Length;
    static Item? Of(GameList.Sys s, string f, List<string> files)
    {
        var ext = Path.GetExtension(f).ToLowerInvariant(); var stem = f[..^ext.Length];
        Item New(How h, string to, params string[] src) => new() { Sys = s.Name, SysName = s.FullName, Folder = s.Folder, Dir = s.Dir, File = f, Name = GameList.Clean(Path.GetFileName(stem)) + (Regex.Match(stem, @"\(?\bdis[ck]\s*(\d+)", I) is { Success: true } dn ? Tr($" (القرص {dn.Groups[1].Value})", $" (disc {dn.Groups[1].Value})") : ""), How = h, To = to, Sources = src.ToList() };
        if (Discs.Contains(s.Name))
        {
            if (ext == ".cue") return Cue(New(How.Cd, stem + ".chd", f), files); if (ext == ".gdi") return Gdi(New(How.Cd, stem + ".chd", f));
            if (ext == ".cdi") { if (CdiDisc.Tracks(f) is not { } t) return null; var c = New(How.Cd, stem + ".chd", f); c.Cdi = t; c.Parts = t.Select(x => (f, x.At, x.Frames * x.Sector)).ToList(); return c; }
            if (ext is not (".iso" or ".bin" or ".img")) return null; long len = new FileInfo(f).Length; if (len < 1 << 20) return null;
            // (a CD's file: whole sectors with their marks, or their 2048 bytes; the sound of a disc is in other files beside it, or lost)
            if (s.Name == "segacd" && files.Any(x => x != f && Path.GetDirectoryName(x) == Path.GetDirectoryName(f)) | Directory.EnumerateFiles(Path.GetDirectoryName(f)!).Any(x => Path.GetExtension(x).ToLowerInvariant() is ".wav" or ".mp3" or ".ogg" or ".flac")) return null;
            var h = new byte[16]; using (var r = System.IO.File.OpenRead(f)) r.ReadExactly(h); bool raw = h[0] == 0 && h[11] == 0 && h.AsSpan(1, 10).IndexOfAnyExcept((byte)0xFF) < 0;
            if (len % (raw ? 2352 : 2048) != 0 || !raw && ext != ".iso") return null;
            if (!raw && s.Name == "ps2" && len > 720L << 20) { var d = New(How.Dvd, stem + ".chd", f); d.Parts.Add((f, 0, len)); return d; }
            var i = New(How.Cd, stem + ".chd", f); i.Parts.Add((f, 0, len)); i.Cue = $"FILE \"{Path.GetFileName(f)}\" BINARY\n  TRACK 01 {(raw ? $"MODE{(h[15] == 2 ? 2 : 1)}/2352" : "MODE1/2048")}\n    INDEX 01 00:00:00\n"; return i;
        }
        switch (s.Name)
        {
            case "psp" when ext == ".iso": { var d = New(How.Dvd, stem + ".chd", f); long n = new FileInfo(f).Length; if (n % 2048 != 0) return null; d.Parts.Add((f, 0, n)); return d; }
            // (.wbfs and .ciso already leave out what the game does not use, and Dolphin does not convert them: its tool stops with a question)
            case "gc" or "wii" when ext is ".iso" or ".gcm" or ".gcz": return Regex.IsMatch(Path.GetFileName(f), @"\.nkit\.", I) || Nkit(f) ? null : New(How.Rvz, stem + ".rvz", f);
            case "xbox" when ext == ".iso": return XDisc.Files(f) == null ? null : New(How.Xiso, f, f);
            case "xbox360" when ext == ".iso": return XDisc.Files(f) is { Count: > 0 } x && x.Any(y => y.Path.Equals("default.xex", StringComparison.OrdinalIgnoreCase)) ? New(How.Zar, stem + ".zar", f) : null;
            case "n3ds" when ext is ".3ds" or ".cci" or ".cxi": { if (Z3ds.Kind(f) is not { } k) return null; var z = New(How.Z3ds, stem + (k == "NCSD" ? ".zcci" : ".zcxi"), f); z.Kind3ds = k; return z; }
            case "wiiu" when ext == ".game":
            {
                var rpx = Emulator.GameFile(f); if (!System.IO.File.Exists(rpx)) return null; var d = Path.GetDirectoryName(Path.GetDirectoryName(rpx)!)!;
                if (Path.GetFullPath(Path.GetDirectoryName(d)!) != Path.GetFullPath(s.Dir) || new DirectoryInfo(d).LinkTarget != null || WiiUTitle(d) == null) return null;
                return New(How.Wua, stem + ".wua", new[] { "code", "content", "meta" }.Select(n => Path.Combine(d, n)).ToArray());
            }
        }
        return null;
    }
    static bool Nkit(string f) { using var r = System.IO.File.OpenRead(f); var b = new byte[4]; r.Position = 0x200; return r.Read(b, 0, 4) == 4 && Encoding.ASCII.GetString(b) == "NKIT"; }
    /// a .cue whose files are all here and belong to it alone
    static Item? Cue(Item it, List<string> files)
    {
        var dir = Path.GetDirectoryName(it.File)!; var text = System.IO.File.ReadAllText(it.File); var ms = Regex.Matches(text, @"^\s*FILE\s+(?:""([^""]+)""|(\S+))\s+(\S+)", RegexOptions.Multiline | I); if (ms.Count == 0) return null;
        // (each file cut to whole sectors, as the tool takes it)
        for (int i = 0; i < ms.Count; i++)
        {
            if (!ms[i].Groups[3].Value.Equals("BINARY", StringComparison.OrdinalIgnoreCase)) return null; var name = (ms[i].Groups[1].Value + ms[i].Groups[2].Value).Replace('\\', '/'); if (name.Contains('/')) return null;
            var p = Directory.EnumerateFiles(dir).FirstOrDefault(x => Path.GetFileName(x).Equals(name, StringComparison.OrdinalIgnoreCase)); if (p == null) return null; if (!W && Path.GetFileName(p) != name) return null;   // (the tool looks for the exact name)
            var part = text[ms[i].Index..(i + 1 < ms.Count ? ms[i + 1].Index : text.Length)]; var kinds = Regex.Matches(part, @"^\s*TRACK\s+\d+\s+(\S+)", RegexOptions.Multiline | I).Select(m => m.Groups[1].Value.ToUpperInvariant()).ToList(); if (kinds.Count == 0) return null;
            int size = kinds[0] == "AUDIO" ? 2352 : kinds[0].Split('/') is { Length: 2 } k && int.TryParse(k[1], out var n) ? n : 0; if (size is not (2048 or 2336 or 2352) || kinds.Any(x => (x == "AUDIO" ? "2352" : x.Split('/')[^1]) != size.ToString())) return null;
            long len = new FileInfo(p).Length; it.Sources.Add(p); it.Parts.Add((p, 0, len / size * size));
        }
        if (files.Any(o => o != it.File && o.EndsWith(".cue", StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(o) == dir && it.Sources.Skip(1).Any(x => System.IO.File.ReadAllText(o).Contains(Path.GetFileName(x), StringComparison.OrdinalIgnoreCase)))) return null;
        return it;
    }
    static Item? Gdi(Item it)
    {
        var dir = Path.GetDirectoryName(it.File)!;
        foreach (var l in System.IO.File.ReadAllLines(it.File).Skip(1).Where(x => x.Trim() != ""))
        {
            if (Regex.Match(l, @"^\s*(\d+)\s+\d+\s+\d+\s+(\d+)\s+(?:""([^""]+)""|(\S+))\s+(\d+)") is not { Success: true } m) return null;
            var p = Path.Combine(dir, m.Groups[3].Value + m.Groups[4].Value); int size = int.Parse(m.Groups[2].Value); if (!System.IO.File.Exists(p) || m.Groups[5].Value != "0" || size is not (2048 or 2352)) return null;
            it.Sources.Add(p); it.Parts.Add((p, 0, new FileInfo(p).Length / size * size));
        }
        return it.Parts.Count >= 3 ? it : null;
    }
    static (string id, string version)? WiiUTitle(string dir)
    {
        try { var x = System.IO.File.ReadAllText(Path.Combine(dir, "meta", "meta.xml")); var id = Regex.Match(x, "<title_id[^>]*>([0-9A-Fa-f]{16})<"); var v = Regex.Match(x, "<title_version[^>]*>(\\d+)<"); return id.Success && v.Success ? (id.Groups[1].Value.ToLowerInvariant(), v.Groups[1].Value) : null; } catch { return null; }
    }
    static List<PackFile> WiiUFiles(Item it)
    {
        var d = Path.GetDirectoryName(it.Sources[0])!; var (id, v) = WiiUTitle(d)!.Value;
        return it.Sources.Where(Directory.Exists).SelectMany(s => new DirectoryInfo(s).EnumerateFiles("*", SearchOption.AllDirectories)).OrderBy(f => f.FullName, StringComparer.Ordinal)
            .Select(f => new PackFile($"{id}_v{v}/{Path.GetRelativePath(d, f.FullName).Replace('\\', '/')}", f.Length, () => new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))).ToList();
    }

    // ================= about how big it will be: a few dozen places of the game, packed the same way
    static long Estimate(Item it, CancellationToken stop)
    {
        // (length, places read of `take` bytes, packed size of one)
        long Sample(long len, int count, int take, Func<long, byte[]> read, Func<byte[], double> pack)
        {
            if (len <= 0) return 0; var at = Enumerable.Range(0, count).Select(i => (long)((i + 0.5) / count * Math.Max(0, len - take)) / take * take).Distinct().ToList(); double z = 0, n = 0;
            foreach (var a in at) { stop.ThrowIfCancellationRequested(); var b = read(a); if (b.Length == 0) continue; z += Math.Min(b.Length, pack(b)); n += b.Length; } return n == 0 ? len : (long)(len * z / n);
        }
        static byte[] At(FileStream f, long p, int n) { f.Position = p; var b = new byte[n]; int k = Pieces.Fill(f, b); return k == n ? b : b[..k]; }
        switch (it.How)
        {
            case How.Cd or How.Dvd:
            {
                long sum = 0; long all = it.Parts.Sum(p => p.len);
                foreach (var (file, start, len) in it.Parts)
                {
                    using var f = System.IO.File.OpenRead(file); int n = Math.Max(3, (int)(48 * len / Math.Max(1, all)));
                    if (it.How == How.Dvd) { int hunk = it.Sys == "psp" ? 2048 : 4096; sum += Sample(len, n, 1 << 18, p => At(f, p, 1 << 18), b => b.Chunk(hunk).Sum(c => (double)Math.Min(hunk, Pieces.Zstd(c, 19).Length))); continue; }
                    // (a whole sector's marks and error bytes follow from its data; sound is packed by how much it moves)
                    var h = At(f, start, 16); bool mark = h.Length == 16 && h[0] == 0 && h[1] == 0xFF && h[10] == 0xFF && h[11] == 0; int sector = mark ? 2352 : len % 2352 == 0 ? 2352 : len % 2336 == 0 && it.Cdi != null ? 2336 : 2048;
                    sum += Sample(len, n, sector * 16, p => At(f, start + p, sector * 16), b => sector == 2352 && !mark ? Sound(b) : b.Chunk(sector * 8).Sum(c => (double)Pieces.Zstd(mark ? c.Chunk(2352).SelectMany(x => x.Skip(16).Take(2064)).ToArray() : c, 19).Length));
                }
                return sum;
            }
            case How.Z3ds: { using var f = System.IO.File.OpenRead(it.File); return Sample(f.Length, 24, 256 << 10, p => At(f, p, 256 << 10), b => Pieces.Zstd(b, 3).Length); }
            case How.Wua or How.Zar:
            {
                var files = it.How == How.Wua ? WiiUFiles(it) : XDisc.Files(it.File)!; long all = files.Sum(f => f.Size), at = 0; var starts = files.Select(f => { var a = at; at += f.Size; return a; }).ToList();
                return Sample(all, 64, 64 << 10, p =>
                {
                    int i = starts.BinarySearch(p); if (i < 0) i = ~i - 1; while (i + 1 < files.Count && starts[i + 1] <= p) i++; using var s = files[i].Open(); s.Position = p - starts[i]; var b = new byte[64 << 10]; int n = Pieces.Fill(s, b); return b[..n];
                }, b => Pieces.Zstd(b, 6).Length);
            }
            case How.Xiso: { var x = XDisc.Files(it.File)!; return x.Sum(f => (f.Size + 2047) / 2048 * 2048) + 0x10000 + 64L * x.Count; }
            case How.Rvz when it.Sys == "gc" && Path.GetExtension(it.File).ToLowerInvariant() is ".iso" or ".gcm":
            {
                // what is between a disc's files is filling, and that packs to nothing: only the files count
                using var f = System.IO.File.OpenRead(it.File); uint U(byte[] b, int o) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(o)); var h = At(f, 0x420, 16); if (h.Length < 16) return -1; long fst = U(h, 4), size = U(h, 8); if (size is < 12 or > 16 << 20 || fst + size > f.Length) return -1;
                var t = At(f, fst, (int)size); int n = (int)U(t, 8); if (n * 12L > size) return -1; var used = Enumerable.Range(1, Math.Max(0, n - 1)).Where(i => t[i * 12] == 0).Select(i => (at: (long)U(t, i * 12 + 4), len: (long)U(t, i * 12 + 8))).Where(x => x.len > 0 && x.at + x.len <= f.Length).ToList(); if (used.Count == 0) return -1;
                long all = used.Sum(x => x.len), at = 0; var starts = used.Select(x => { var a = at; at += x.len; return a; }).ToList(); if (all > f.Length) return -1;
                return fst + size + Sample(all, 48, 128 << 10, p => { int i = starts.BinarySearch(p); if (i < 0) i = ~i - 1; long o = p - starts[i]; return At(f, used[i].at + o, (int)Math.Min(128 << 10, used[i].len - o)); }, b => Pieces.Zstd(b, 5).Length);
            }
        }
        return -1;   // (a Wii disc is locked: how much of it is filling shows only when it is packed)
    }
    /// about what FLAC makes of a piece of a disc's sound (16 bits, two channels): the bits of what a straight line does not foresee
    static double Sound(byte[] b)
    {
        double bits = 0; int n = b.Length / 4; if (n < 4) return b.Length;
        for (int c = 0; c < 2; c++) { double s = 0; int a1 = 0, a2 = 0; for (int i = 0; i < n; i++) { int v = (short)(b[i * 4 + c * 2] | b[i * 4 + c * 2 + 1] << 8); s += Math.Abs(v - 2 * a1 + a2); a2 = a1; a1 = v; } double m = s / n; bits += n * Math.Min(16, m < 0.5 ? 0.6 : Math.Log2(m) + 1.9); }
        return bits / 8;
    }

    // ================= packing
    /// a game is on (the games window sets it): the next one waits until it is closed
    public static Func<bool>? Playing;
    public static volatile bool Running; public static List<Item> Jobs = new(); public static int At; public static double Part; public static string Step = ""; public static DateTime Since; public static long DoneBytes; public static Action? Changed;
    static CancellationTokenSource? cancel; public static void Stop() => cancel?.Cancel();
    public static void Start(List<Item> items)
    {
        if (Running) return; Running = true; Jobs = items; At = 0; Part = 0; DoneBytes = 0; Since = DateTime.Now; foreach (var i in items) (i.State, i.Error, i.After) = ("", "", 0); cancel = new();
        new Thread(() => { try { Run(cancel.Token); } catch (Exception e) { Ui.Log("smaller: " + e); } finally { Running = false; Changed?.Invoke(); Repair.ListsChanged?.Invoke(); } }) { IsBackground = true, Name = "smaller games", Priority = ThreadPriority.BelowNormal }.Start();
        Changed?.Invoke();
    }
    static void Run(CancellationToken stop)
    {
        for (; At < Jobs.Count; At++)
        {
            var it = Jobs[At]; Part = 0;
            if (stop.IsCancellationRequested) { it.State = "stopped"; continue; }
            var sw = Stopwatch.StartNew();
            try { Wait(stop); One(it, stop); }
            catch (OperationCanceledException) { it.State = "stopped"; }
            catch (Exception e) { it.State = "failed"; if (it.Error == "") it.Error = Tr("ما ضبط التصغير، واللعبة باقية مثل ما كانت", "It did not work; the game stays as it was"); Ui.Log($"smaller: {it.File}: {e}"); }
            finally { Clean(it.Dir); }
            DoneBytes += it.Size; Ui.Log($"smaller: {it.Name} ({it.Sys}): {it.State}, {it.Size >> 20} -> {it.After >> 20} MB (about {it.Est >> 20} said), {sw.Elapsed.TotalSeconds:0} s"); Changed?.Invoke();
        }
        if (Jobs.Any(j => j.State == "done")) try { Step = Tr("نجهّز قائمة الألعاب", "Putting the games list in order"); Changed?.Invoke(); if (W) GameList.WinBuild(true); else GameList.Build(Ui.Log, true); } catch (Exception e) { Ui.Log("smaller: lists: " + e.Message); }
    }
    static void Wait(CancellationToken stop)
    {
        if (Playing?.Invoke() != true) return; Step = Tr("ننتظر تخلص لعبتك", "Waiting until your game is closed"); Changed?.Invoke(); while (Playing?.Invoke() == true) { stop.ThrowIfCancellationRequested(); Thread.Sleep(1000); }
    }
    static void Clean(string dir) { try { var t = Path.Combine(dir, Temp); if (Directory.Exists(t)) Directory.Delete(t, true); } catch (Exception e) { Ui.Log("smaller: clean: " + e.Message); } }
    static void Say(string step, double part) { bool n = step != Step || Math.Abs(part - Part) >= 0.004; Step = step; Part = part; if (n) Changed?.Invoke(); }

    internal static void One(Item it, CancellationToken stop)
    {
        var tmp = Path.Combine(it.Dir, Temp); Clean(it.Dir); var td = Directory.CreateDirectory(tmp); if (W) td.Attributes |= FileAttributes.Hidden;
        // (the new file beside the old one; a .cdi is taken apart first)
        long need = (it.Est < 0 ? it.Size : it.Est) + (it.Cdi != null ? it.Size : 0) + (100 << 20); long free = new DriveInfo(W ? Path.GetPathRoot(Path.GetFullPath(it.Dir))! : it.Dir).AvailableFreeSpace;
        if (free < need) { it.Error = Tr($"تحتاج {Big(need - free)} فاضية زيادة على القرص", $"Needs {Big(need - free)} more free space on the disk"); throw new IOException("no room"); }
        bool same = Path.GetFullPath(it.To) == Path.GetFullPath(it.File), there = !same && System.IO.File.Exists(it.To); var made = there ? it.To : Path.Combine(tmp, "new" + Path.GetExtension(it.To));
        var pack = Tr("نصغّرها", "Making it smaller"); var check = Tr("نقارنها بالأصل", "Comparing it with the original");
        if (!there) Pack(it, tmp, made, p => Say(pack, p * 0.75), stop);   // (there: a copy made before, when something stopped it at the end)
        it.After = new FileInfo(made).Length;
        if (!there && it.After > it.Size * 0.97) { it.State = "same"; return; }
        Say(check, 0.75);
        try { Compare(it, tmp, made, p => Say(check, 0.75 + p * 0.25), stop); }
        catch (Exception e) when (there && e is not OperationCanceledException) { it.Error = Tr($"جنبها ملف ثاني بنفس الاسم وهو غيرها: {Path.GetFileName(made)}", $"Another file with the same name is beside it, and it is not this game: {Path.GetFileName(made)}"); throw; }
        stop.ThrowIfCancellationRequested(); Wait(stop);
        // from here to the end: quick, and nothing is lost wherever it is cut
        if (same) { var old = it.File + ".old"; System.IO.File.Move(it.File, old); try { System.IO.File.Move(made, it.To); } catch { System.IO.File.Move(old, it.File); throw; } System.IO.File.Delete(old); it.State = "done"; return; }
        if (!there) { System.IO.File.SetLastWriteTimeUtc(made, System.IO.File.GetLastWriteTimeUtc(it.Sources[0])); System.IO.File.Move(made, it.To); }
        try { foreach (var s in it.Sources) if (System.IO.File.Exists(s)) using (new FileStream(s, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (!there) System.IO.File.Delete(it.To); it.Error = Tr("ملف اللعبة مفتوح في برنامج ثاني أو مقفل ضد التغيير", "The game's file is open in another program, or read-only"); throw; }
        Moved(it);
        foreach (var s in it.Sources) if (Directory.Exists(s)) Directory.Delete(s, true); else System.IO.File.Delete(s);
        if (it.How == How.Wua) { var d = Path.GetDirectoryName(it.Sources[0])!; if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); System.IO.File.Delete(it.File); }
        it.State = "done";
    }

    static void Pack(Item it, string tmp, string to, Action<double> on, CancellationToken stop)
    {
        void Must((int code, string said) r) { if (r.code != 0 || !System.IO.File.Exists(to)) throw new Exception($"{it.How} ended with {r.code}: {r.said}"); }
        void Percent(string l) { if (Regex.Match(l, @"(\d+(?:\.\d+)?)% complete") is { Success: true } m) on(double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) / 100); }
        switch (it.How)
        {
            case How.Cd or How.Dvd:
            {
                var src = it.File; var dirs = new[] { tmp, Path.GetDirectoryName(it.File)! };
                if (it.Cdi is { } tr)
                {
                    // each track in a file of its own, and a .cue that says where the second session starts
                    var c = new StringBuilder(); int s = 0; long read = 0; using var f = System.IO.File.OpenRead(it.File); var b = new byte[4 << 20];
                    for (int i = 0; i < tr.Count; i++)
                    {
                        var t = tr[i]; if (t.Session != s) c.Append($"REM SESSION {s = t.Session:00}\n"); c.Append($"FILE \"t{i + 1:00}.bin\" BINARY\n  TRACK {i + 1:00} {(t.Mode == 0 ? "AUDIO" : $"MODE{t.Mode}/{t.Sector}")}\n    INDEX 01 00:00:00\n");
                        using var o = System.IO.File.Create(Path.Combine(tmp, $"t{i + 1:00}.bin")); f.Position = t.At; long left = t.Frames * t.Sector;
                        while (left > 0) { stop.ThrowIfCancellationRequested(); int n = f.Read(b, 0, (int)Math.Min(left, b.Length)); if (n <= 0) throw new EndOfStreamException(); o.Write(b, 0, n); left -= n; on(0.1 * (read += n) / it.Size); }
                    }
                    System.IO.File.WriteAllText(src = Path.Combine(tmp, "disc.cue"), c.ToString()); var was = on; on = p => was(0.1 + 0.9 * p);
                }
                else if (it.Cue != null)   // (one file with no .cue of its own; the tool looks from the .cue's folder)
                    System.IO.File.WriteAllText(src = Path.Combine(tmp, "disc.cue"), it.Cue.Replace($"\"{Path.GetFileName(it.File)}\"", $"\"{Path.GetRelativePath(tmp, it.File)}\""));
                var p = Tool.Chdman(dirs); foreach (var a in new[] { it.How == How.Cd ? "createcd" : "createdvd", "-i", src, "-o", to, "-f", "-np", Pieces.Threads.ToString() }.Concat(it.Sys == "psp" ? new[] { "-hs", "2048" } : Array.Empty<string>())) p.ArgumentList.Add(a);
                Must(Proc(p, Percent, stop)); break;
            }
            case How.Rvz:
            {
                var p = Dolphin(tmp, tmp, Path.GetDirectoryName(it.File)!); foreach (var a in new[] { "convert", "-u", Path.Combine(tmp, "user"), "-i", it.File, "-o", to, "-f", "rvz", "-b", "131072", "-c", "zstd", "-l", "5" }) p.ArgumentList.Add(a);
                // (it says nothing on its way: how far, from the new file's size)
                long about = it.Est > 0 ? it.Est : it.Size * 2 / 3; using var t = new Timer(_ => { try { on(Math.Min(0.97, new FileInfo(to).Length / (double)about)); } catch { } }, null, 500, 500); Must(Proc(p, null, stop)); break;
            }
            case How.Xiso:
            {
                // (-m: the game's program is not touched; -r writes the new one in the folder given)
                var o = Path.Combine(tmp, "x"); Directory.CreateDirectory(o); long about = it.Est; using var t = new Timer(_ => { try { on(Math.Min(0.97, Directory.EnumerateFiles(o).Sum(Length) / (double)about)); } catch { } }, null, 500, 500);
                var r = Proc(Tool.Xiso, new[] { "-q", "-m", "-d", o, "-r", it.File }, null, stop); if (!System.IO.File.Exists(it.File)) { var old = it.File + ".old"; if (System.IO.File.Exists(old)) System.IO.File.Move(old, it.File); }
                if (Directory.EnumerateFiles(o).FirstOrDefault() is { } n) System.IO.File.Move(n, to); Must(r); break;
            }
            case How.Wua or How.Zar: { var l = it.How == How.Wua ? WiiUFiles(it) : XDisc.Files(it.File)!; double all = Math.Max(1, l.Sum(f => f.Size)); ZArchive.Write(to, l, n => on(n / all), stop); break; }
            case How.Z3ds: Z3ds.Write(it.File, to, it.Kind3ds, n => on(n / (double)it.Size), stop); break;
        }
    }

    /// the new file, unpacked, is the old one: every byte
    static void Compare(Item it, string tmp, string made, Action<double> on, CancellationToken stop)
    {
        static void Differ(string what) => throw new InvalidDataException("the packed game is not the same: " + what);
        double all = Math.Max(1, it.Size); long seen = 0; var mine = new byte[1 << 20];
        void Same(Stream s, byte[] b, int o, int n) { if (mine.Length < n) mine = new byte[n]; s.ReadExactly(mine, 0, n); if (!mine.AsSpan(0, n).SequenceEqual(b.AsSpan(o, n))) Differ($"at {seen}"); on(Math.Min(1, (seen += n) / all)); }
        switch (it.How)
        {
            case How.Cd or How.Dvd:
            {
                using var c = new Chd(made); int i = 0; Stream? s = null; long left = 0;
                try
                {
                    c.Everything((b, n) =>
                    {
                        stop.ThrowIfCancellationRequested(); int o = 0;
                        while (o < n) { while (left == 0) { s?.Dispose(); if (i >= it.Parts.Count) Differ("too long"); var (f, at, len) = it.Parts[i++]; s = new PartStream(f, at, len); left = len; } int k = (int)Math.Min(left, n - o); Same(s!, b, o, k); o += k; left -= k; }
                    }, stop);
                }
                finally { s?.Dispose(); }
                if (left != 0 || i != it.Parts.Count) Differ("too short"); break;
            }
            case How.Rvz:
            {
                string Hash(string f)
                {
                    var p = Dolphin(tmp, tmp, Path.GetDirectoryName(f)!); foreach (var a in new[] { "verify", "-u", Path.Combine(tmp, "user"), "-i", f, "-a", "sha1" }) p.ArgumentList.Add(a);
                    return Regex.Match(Proc(p, null, stop).said, @"\b[0-9a-fA-F]{40}\b").Value.ToLowerInvariant();
                }
                var a = Hash(made); on(0.4); string b;
                if (Path.GetExtension(it.File).ToLowerInvariant() is ".iso" or ".gcm") { using var f = System.IO.File.OpenRead(it.File); using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA1); int n; while ((n = f.Read(mine)) > 0) { stop.ThrowIfCancellationRequested(); h.AppendData(mine, 0, n); on(0.4 + 0.6 * f.Position / all); } b = Convert.ToHexString(h.GetHashAndReset()).ToLowerInvariant(); }
                else b = Hash(it.File);
                if (a == "" || a != b) Differ($"{a} / {b}"); break;
            }
            case How.Xiso:
            {
                var x = XDisc.Files(it.File)!.ToDictionary(f => f.Path); var y = XDisc.Files(made) ?? new(); if (x.Count != y.Count) Differ($"{x.Count} / {y.Count} files");
                foreach (var f in y) { if (!x.TryGetValue(f.Path, out var g) || g.Size != f.Size) Differ(f.Path); using var a = f.Open(); using var b = x[f.Path].Open(); var c = new byte[1 << 20]; int n; while ((n = Pieces.Fill(a, c)) > 0) { stop.ThrowIfCancellationRequested(); Same(b, c, 0, n); } }
                break;
            }
            case How.Wua or How.Zar:
            {
                var l = it.How == How.Wua ? WiiUFiles(it) : XDisc.Files(it.File)!; using var z = new ZArchive.Reader(made); if (z.Files.Count != l.Count) Differ($"{l.Count} / {z.Files.Count} files");
                foreach (var f in l) { if (!z.Files.TryGetValue(f.Path, out var g) || g.size != f.Size) Differ(f.Path); using var s = f.Open(); z.Read(f.Path, (b, o, n) => Same(s, b, o, n), stop); }
                break;
            }
            case How.Z3ds: { using var s = System.IO.File.OpenRead(it.File); Z3ds.Read(made, (b, o, n) => Same(s, b, o, n), stop); if (s.Position != s.Length) Differ("too short"); break; }
        }
    }

    // ================= what remembers the game by its file: favourites, play time, its settings, the players' lists, its discs' list
    static void Moved(Item it)
    {
        string Rel(string f) => Path.GetRelativePath(it.Dir, f).Replace('\\', '/');
        string old = Rel(it.File), neu = Rel(it.To), oldName = Path.GetFileName(it.File), newName = Path.GetFileName(it.To); var folder = "/" + it.Folder + "/";
        // (Windows knows a Wii U game's settings by its program inside the folder)
        string? inside = it.How == How.Wua ? Rel(Path.GetDirectoryName(it.Sources[0])!) + "/code/" : null;
        string? Change(string s)
        {
            var n = s.Replace('\\', '/'); bool back = s.Contains('\\');
            foreach (var (o, w) in new[] { (folder + old, folder + neu), (it.Sys + "|./" + old, it.Sys + "|./" + neu), (it.Sys + "|" + old, it.Sys + "|" + neu), (it.Sys + "|" + oldName, it.Sys + "|" + newName) })
                if (("/" + n).EndsWith("/" + o.TrimStart('/'), StringComparison.OrdinalIgnoreCase)) return s[..^o.TrimStart('/').Length] + (back ? w.TrimStart('/').Replace('/', '\\') : w.TrimStart('/'));
            if (inside != null && n.EndsWith(".rpx", StringComparison.OrdinalIgnoreCase) && n.LastIndexOf(folder.TrimStart('/') + inside, StringComparison.OrdinalIgnoreCase) is >= 0 and var at) return s[..at] + (back ? (folder.TrimStart('/') + neu).Replace('/', '\\') : folder.TrimStart('/') + neu);
            return null;
        }
        bool Walk(JsonNode? n)
        {
            bool any = false;
            if (n is JsonObject o)
            {
                // (the games' information: "system" and "file")
                if ((o["system"] as JsonValue)?.ToString() == it.Sys && (o["file"] as JsonValue)?.ToString() is { } fn && fn.Equals(oldName, StringComparison.OrdinalIgnoreCase)) { o["file"] = newName; any = true; }
                foreach (var (k, v) in o.ToList()) { any |= Text(v, x => o[k] = x) || Walk(o[k]); if (Change(k) is { } nk && nk != k) { var keep = o[k]; o.Remove(k); if (!o.ContainsKey(nk)) o[nk] = keep; any = true; } }
            }
            else if (n is JsonArray a) for (int i = 0; i < a.Count; i++) { int at = i; any |= Text(a[i], x => a[at] = x) || Walk(a[i]); }
            return any;
        }
        bool Text(JsonNode? v, Action<string> set) { if (v is JsonValue j && j.TryGetValue<string>(out var s) && Change(s) is { } n && n != s) { set(n); return true; } return false; }
        // (as each file is written now: its mark at the start, and letters outside English as they are or as numbers; PowerShell reads some of them)
        void Json(string f, string was, JsonNode j) => Write(f, (was.StartsWith('\uFEFF') ? "\uFEFF" : "") + j.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = was.Any(c => c > 127 && c != '\uFEFF') ? JavaScriptEncoder.UnsafeRelaxedJsonEscaping : JavaScriptEncoder.Default }));
        void Write(string f, string text) { var t = f + ".new"; System.IO.File.WriteAllText(t, text); System.IO.File.Move(t, f, true); }
        lock (GameList.Gate)
        {
            foreach (var f in Directory.EnumerateFiles(Tools, "*.json").Concat(new[] { "metadata-auto.json", "metadata.json" }.Select(n => Path.Combine(Tools, "GameLauncher", n))).Where(f => System.IO.File.Exists(f) && new FileInfo(f).Length < 64 << 20))
                try { var was = Encoding.UTF8.GetString(System.IO.File.ReadAllBytes(f)); var j = JsonNode.Parse(was.TrimStart('\uFEFF')); if (Walk(j)) Json(f, was, j!); }
                catch (JsonException) { } catch (Exception e) { Ui.Log($"smaller: {f}: {e.Message}"); }
            // the lists: the game's own (favourite, times played), and the players' together list, which has whole paths
            var gl = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "gamelists", it.Sys, "gamelist.xml");
            if (System.IO.File.Exists(gl)) try { string E(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;"); var t = System.IO.File.ReadAllText(gl); var n = t; foreach (var (a, b) in new[] { (E(old), E(neu)), (E(old).Replace("'", "&apos;"), E(neu).Replace("'", "&apos;")), (E(old).Replace("'", "&#39;"), E(neu).Replace("'", "&#39;")) }.Distinct()) n = n.Replace($"<path>./{a}</path>", $"<path>./{b}</path>", StringComparison.OrdinalIgnoreCase); if (n != t) Write(gl, n); } catch (Exception e) { Ui.Log("smaller: list: " + e.Message); }
        }
        foreach (var m in Directory.EnumerateFiles(it.Dir, "*.m3u", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
        {
            var l = System.IO.File.ReadAllLines(m); bool any = false;
            for (int i = 0; i < l.Length; i++) try { var p = l[i].Trim().Replace('\\', '/'); if (p != "" && Path.GetFullPath(Path.Combine(Path.GetDirectoryName(m)!, p)).Equals(Path.GetFullPath(it.File), W ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) { l[i] = p[..^Path.GetExtension(p).Length] + Path.GetExtension(it.To); any = true; } } catch { }
            if (any) System.IO.File.WriteAllText(m, string.Join("\n", l) + "\n");
        }
    }

    public static string Big(long n) => n >= 1L << 30 ? Tr($"{n / (double)(1L << 30):0.0} جيجا", $"{n / (double)(1L << 30):0.0} GB") : Tr($"{Math.Max(1, n >> 20)} ميجا", $"{Math.Max(1, n >> 20)} MB");

    /// test: oasis-play shrink --root <folder> [list | go] [words in the name]   (get: the tool; the page does the same)
    public static int Cli(string[] a)
    {
        if (a.Contains("get")) { Tool.Install(p => Console.Write($"\r{p:0%} ")); Console.WriteLine(Tool.Ready); return Tool.Ready ? 0 : 1; }
        if (a.Contains("remove")) { Tool.Remove(); Console.WriteLine(!Tool.Ready); return 0; }
        var sw = Stopwatch.StartNew(); var (l, rest) = Find(); Console.WriteLine($"{l.Count} games, {rest} not, {sw.Elapsed.TotalSeconds:0.0} s, tool: {Tool.Ready}");
        foreach (var i in l) Console.WriteLine($"  {i.Sys,-10} {i.How,-5} {i.Size >> 20,6} MB -> {(i.Est < 0 ? "?" : (i.Est >> 20).ToString()),6} MB  {Path.GetRelativePath(i.Dir, i.File)}");
        if (!a.Contains("go")) return 0; var w = a.SkipWhile(x => x != "go").Skip(1).ToList(); Start(l.Where(i => (Tool.Ready || !i.NeedsTool) && (w.Count == 0 || w.Any(x => i.File.Contains(x, StringComparison.OrdinalIgnoreCase)))).ToList());
        while (Running) Thread.Sleep(100); foreach (var i in Jobs) Console.WriteLine($"{i.State,-8} {i.Size >> 20,6} -> {i.After >> 20,6} MB (said {i.Est >> 20})  {i.Name} {i.Error}"); return Jobs.All(j => j.State is "done" or "same") ? 0 : 1;
    }
}
