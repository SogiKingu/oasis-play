// Settings > a system's games > a game > "Check the game copy", like Windows (Tools/GameLauncher/check-game.ps1):
// the game file's SHA-1 against the No-Intro (cartridges) and Redump (discs) lists libretro keeps (github.com/libretro/libretro-database, CC BY-SA 4.0),
// downloaded the first time a system is checked into Tools/dats (again after 30 days). Nothing is changed in the game.
//   cartridges: the file, or each file in a .zip; NES / SNES also without the copier header; N64 .v64 / .n64 swapped to .z64
//   discs: .iso; .cue (its first track: the lists have track 1); .chd unpacked to a temporary folder first with chdman
//          (Tools/chdman/chdman, or chdman on the PATH, e.g. the mame-tools package; else MAME's own chdman from Flathub, org.mamedev.MAME,
//          installed once for this user the first time a .chd is checked: Chdman()); .m3u: its first disc
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class GameCheck
{
    static readonly Dictionary<string, string[]> Lists = new()
    {
        ["nes"] = new[] { "no-intro/Nintendo - Nintendo Entertainment System" }, ["snes"] = new[] { "no-intro/Nintendo - Super Nintendo Entertainment System" }, ["n64"] = new[] { "no-intro/Nintendo - Nintendo 64" },
        ["nds"] = new[] { "no-intro/Nintendo - Nintendo DS" }, ["n3ds"] = new[] { "no-intro/Nintendo - Nintendo 3DS" }, ["gb"] = new[] { "no-intro/Nintendo - Game Boy" }, ["gbc"] = new[] { "no-intro/Nintendo - Game Boy Color" },
        ["gba"] = new[] { "no-intro/Nintendo - Game Boy Advance" }, ["genesis"] = new[] { "no-intro/Sega - Mega Drive - Genesis" }, ["megadrive"] = new[] { "no-intro/Sega - Mega Drive - Genesis" }, ["sega32x"] = new[] { "no-intro/Sega - 32X" },
        ["mastersystem"] = new[] { "no-intro/Sega - Master System - Mark III" }, ["gamegear"] = new[] { "no-intro/Sega - Game Gear" }, ["msx"] = new[] { "no-intro/Microsoft - MSX", "no-intro/Microsoft - MSX2" },
        ["psx"] = new[] { "redump/Sony - PlayStation" }, ["ps2"] = new[] { "redump/Sony - PlayStation 2" }, ["psp"] = new[] { "redump/Sony - PlayStation Portable", "no-intro/Sony - PlayStation Portable" },
        ["gc"] = new[] { "redump/Nintendo - GameCube" }, ["wii"] = new[] { "redump/Nintendo - Wii" }, ["saturn"] = new[] { "redump/Sega - Saturn" }, ["segacd"] = new[] { "redump/Sega - Mega-CD - Sega CD" }, ["dreamcast"] = new[] { "redump/Sega - Dreamcast" },
    };
    static readonly HashSet<string> Discs = new() { "psx", "ps2", "psp", "gc", "wii", "saturn", "segacd", "dreamcast" };
    public static bool Can(string system) => Lists.ContainsKey(system);
    public static bool IsDisc(string system) => Discs.Contains(system);

    /// kind: good (detail: the name in the list), unknown, format (detail: the extension), nolist, nochdman, space (detail: GB needed), error (detail: why)
    public record Result(string kind, string detail = "");

    /// chdman to run: (program, the arguments before chdman's own). Tools/chdman/chdman or one on the PATH; else MAME from Flathub
    /// (org.mamedev.MAME, ~165 MB, for this user, once), run as "flatpak run --command=chdman" with only the game's folder (read) and tmp open to it.
    /// null: not here and could not be got (no flatpak, no internet).
    const string MameId = "org.mamedev.MAME";
    static (string exe, string[] pre)? Chdman(string file, string tmp, Action<string, string> say, CancellationToken stop)
    {
        var own = new[] { Path.Combine(Paths.Root, "Tools", "chdman", "chdman") }.Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(':').Select(d => Path.Combine(d, "chdman"))).FirstOrDefault(File.Exists);
        if (own != null) return (own, Array.Empty<string>());
        int Fp(string args, int ms)
        {
            try
            {
                var si = new ProcessStartInfo("flatpak", args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                using var p = Process.Start(si)!; p.OutputDataReceived += (_, _) => { }; p.ErrorDataReceived += (_, _) => { }; p.BeginOutputReadLine(); p.BeginErrorReadLine();
                var until = DateTime.Now.AddMilliseconds(ms);
                while (!p.WaitForExit(500)) { if (stop.IsCancellationRequested || DateTime.Now > until) { try { p.Kill(true); } catch { } return -1; } }
                return p.ExitCode;
            }
            catch { return -1; }
        }
        if (Fp($"info {MameId}", 20000) != 0)
        {
            say("Getting the tool that opens .chd games (MAME from Flathub, once, about 165 MB: a few minutes) …", "جاري تنزيل أداة تفتح ألعاب ‎.chd (MAME من Flathub، مرة وحدة بس، حوالي 165 ميجا: كم دقيقة) …");
            Fp("remote-add --user --if-not-exists flathub https://dl.flathub.org/repo/flathub.flatpakrepo", 60000);
            var c = Fp($"install --user -y --noninteractive flathub {MameId}", 30 * 60000);
            Ui.Log($"chdman: {MameId} install {(c == 0 ? "ok" : "failed (" + c + ")")}");
            if (c != 0) return null;
        }
        return ("flatpak", new[] { "run", "--command=chdman", $"--filesystem={Path.GetDirectoryName(Path.GetFullPath(file))}:ro", $"--filesystem={tmp}", MameId });
    }

    public static Result Check(string system, string file, Action<string, string> say, CancellationToken stop = default)
    {
        if (!Lists.TryGetValue(system, out var lists)) return new("nolist");
        if (!File.Exists(file)) return new("error", "the game file is not there");
        var ext = Path.GetExtension(file).ToLowerInvariant();
        if (ext == ".m3u")
        {
            var d1 = File.ReadAllLines(file).Select(l => l.Trim()).FirstOrDefault(l => l != "" && !l.StartsWith('#')); if (d1 == null) return new("error", "the .m3u names no disc");
            file = Path.Combine(Path.GetDirectoryName(file)!, d1); if (!File.Exists(file)) return new("error", "the .m3u names a disc that is not there"); ext = Path.GetExtension(file).ToLowerInvariant();
        }
        if (Discs.Contains(system) && ext is not (".chd" or ".cue" or ".iso" or ".gcm" or ".bin")) return new("format", ext);
        if (ext is ".7z" or ".rar" or ".rvz" or ".wbfs" or ".gcz" or ".cso" or ".zso" or ".cdi" or ".gdi" or ".pbp" or ".nsp" or ".xci" or ".wua" or ".wux" or ".cia") return new("format", ext);

        // the lists: sha1 -> the game's name (and the sizes in them: a file of another size is not in the list, no need to read it)
        say("Getting the list of good copies …", "جاري جلب قائمة النسخ السليمة …");
        var dd = Path.Combine(Paths.Root, "Tools", "dats"); Directory.CreateDirectory(dd);
        var known = new Dictionary<string, string>(); var sizes = new HashSet<long>(); int got = 0;
        foreach (var l in lists)
        {
            var f = Path.Combine(dd, l.Replace("/", " - ") + ".dat");
            if (!File.Exists(f) || File.GetLastWriteTime(f) < DateTime.Now.AddDays(-30))
                try
                {
                    var u = "https://raw.githubusercontent.com/libretro/libretro-database/master/metadat/" + string.Join("/", l.Split('/').Select(Uri.EscapeDataString)) + ".dat";
                    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(120) }; http.DefaultRequestHeaders.UserAgent.ParseAdd("OasisPlay");
                    File.WriteAllBytes(f + ".part", http.GetByteArrayAsync(u, stop).Result); File.Move(f + ".part", f, true);
                }
                catch { try { File.Delete(f + ".part"); } catch { } }   // (no internet: the old list, if there is one)
            if (!File.Exists(f)) continue; got++;
            var name = "";
            foreach (var line in File.ReadLines(f))
            {
                var m = Regex.Match(line, "^\\s*name \"(.*)\"\\s*$"); if (m.Success) { name = m.Groups[1].Value; continue; }
                m = Regex.Match(line, @"^\s*rom \(.* size (\d+) .*sha1 ([0-9A-Fa-f]{40})"); if (m.Success) { known[m.Groups[2].Value.ToUpperInvariant()] = name; sizes.Add(long.Parse(m.Groups[1].Value)); }
            }
        }
        if (got == 0) return new("nolist");

        string Hash(Stream s, long len)
        {
            using var sha = SHA1.Create(); var buf = new byte[4 << 20]; long done = 0; var last = Stopwatch.StartNew(); int n;
            while ((n = s.Read(buf, 0, buf.Length)) > 0)
            {
                stop.ThrowIfCancellationRequested(); sha.TransformBlock(buf, 0, n, null, 0); done += n;
                if (len > 64 << 20 && last.ElapsedMilliseconds > 700) { last.Restart(); var p = (int)(100 * done / len); say($"Checking the game … {p}%", $"جاري فحص اللعبة … {p}%"); }
            }
            sha.TransformFinalBlock(buf, 0, 0); return Convert.ToHexString(sha.Hash!);
        }
        string? CheckFile(string p) { var len = new FileInfo(p).Length; if (!sizes.Contains(len)) return null; using var s = File.OpenRead(p); return known.GetValueOrDefault(Hash(s, len)); }
        string? CheckCart(byte[] b)
        {
            if (known.GetValueOrDefault(Convert.ToHexString(SHA1.HashData(b))) is { } r) return r;
            byte[]? alt = null;
            if (b.Length > 16 && b[0] == 0x4E && b[1] == 0x45 && b[2] == 0x53 && b[3] == 0x1A) alt = b[16..];   // NES: iNES header
            else if (system == "snes" && b.Length % 1024 == 512) alt = b[512..];   // SNES: copier header
            else if (system == "n64" && b.Length >= 4 && b[0] == 0x37 && b[1] == 0x80) { alt = new byte[b.Length]; for (int i = 0; i + 1 < b.Length; i += 2) { alt[i] = b[i + 1]; alt[i + 1] = b[i]; } }   // .v64
            else if (system == "n64" && b.Length >= 4 && b[0] == 0x40 && b[1] == 0x12) { alt = new byte[b.Length]; for (int i = 0; i + 3 < b.Length; i += 4) { alt[i] = b[i + 3]; alt[i + 1] = b[i + 2]; alt[i + 2] = b[i + 1]; alt[i + 3] = b[i]; } }   // .n64
            return alt != null ? known.GetValueOrDefault(Convert.ToHexString(SHA1.HashData(alt))) : null;
        }
        static string? FirstTrack(string cue)
        {
            foreach (var line in File.ReadLines(cue)) { var m = Regex.Match(line, "^\\s*FILE\\s+\"(.+)\"|^\\s*FILE\\s+(\\S+)"); if (m.Success) return Path.Combine(Path.GetDirectoryName(cue)!, m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value); }
            return null;
        }
        Result Of(string? name) => name != null ? new("good", name) : new("unknown");

        try
        {
            say("Checking the game …", "جاري فحص اللعبة …");
            if (ext == ".zip")
            {
                using var z = ZipFile.OpenRead(file);
                foreach (var e in z.Entries.Where(e => e.Name != "")) { using var s = e.Open(); using var ms = new MemoryStream(); s.CopyTo(ms); if (CheckCart(ms.ToArray()) is { } r) return new("good", r); }
                return new("unknown");
            }
            if (ext == ".cue") { var t = FirstTrack(file); if (t == null || !File.Exists(t)) return new("error", "the .cue names a track that is not there"); return Of(CheckFile(t)); }
            if (ext == ".chd")
            {
                // (not /tmp: often in memory, and a Flatpak program has its own)
                var tmp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "oasis-check-" + Guid.NewGuid().ToString("N")[..8]);
                var cm = Chdman(file, tmp, say, stop);
                if (cm == null) return new("nochdman");
                ProcessStartInfo Psi(string[] a) { var si = new ProcessStartInfo(cm.Value.exe) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false }; foreach (var x in cm.Value.pre.Concat(a)) si.ArgumentList.Add(x); return si; }
                string Run(params string[] a) { using var p = Process.Start(Psi(a))!; var o = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return o; }
                Directory.CreateDirectory(tmp);
                var info = Run("info", "-i", file); var lm = Regex.Match(info, @"Logical size:\s+([\d,]+)"); long logical = lm.Success ? long.Parse(lm.Groups[1].Value.Replace(",", "")) : 0;
                try
                {
                    if (logical > 0 && new DriveInfo(tmp).AvailableFreeSpace < logical * 1.1) return new("space", Math.Ceiling(logical * 1.1 / (1L << 30)).ToString());
                    say("Unpacking the game to check it (a minute or two) …", "جاري فك ضغط اللعبة عشان تتفحص (دقيقة أو ثنتين) …");
                    bool dvd = info.Contains("Tag='DVD ");
                    int Unpack(params string[] a)
                    {
                        using var p = Process.Start(Psi(a))!; p.OutputDataReceived += (_, _) => { }; p.ErrorDataReceived += (_, _) => { }; p.BeginOutputReadLine(); p.BeginErrorReadLine();
                        while (!p.WaitForExit(700))
                        {
                            if (stop.IsCancellationRequested) { try { p.Kill(true); } catch { } stop.ThrowIfCancellationRequested(); }
                            if (logical > 0) { var now = new DirectoryInfo(tmp).GetFiles().Sum(f => f.Length); var pc = (int)Math.Min(99, 100 * now / logical); say($"Unpacking the game to check it … {pc}%", $"جاري فك ضغط اللعبة عشان تتفحص … {pc}%"); }
                        }
                        return p.ExitCode;
                    }
                    // a CD: one .bin per track, as the lists have them (an older chdman without --splitbin: one .bin, right for a game of one track)
                    int code;
                    if (dvd) code = Unpack("extractdvd", "-i", file, "-o", Path.Combine(tmp, "game.iso"), "-f");
                    else
                    {
                        code = Unpack("extractcd", "-i", file, "-o", Path.Combine(tmp, "game.cue"), "-ob", Path.Combine(tmp, "game (Track %t).bin"), "-sb", "-f");
                        if (code != 0) { foreach (var f in Directory.GetFiles(tmp)) File.Delete(f); code = Unpack("extractcd", "-i", file, "-o", Path.Combine(tmp, "game.cue"), "-ob", Path.Combine(tmp, "game.bin"), "-f"); }
                    }
                    if (code != 0) return new("error", $"chdman {code}");
                    // (a CD CHD made from an .iso unpacks to a track of 2048-byte sectors: the same bytes as the .iso, which is what the lists have for PS2 / PSP / GameCube)
                    var first = dvd ? Path.Combine(tmp, "game.iso") : FirstTrack(Path.Combine(tmp, "game.cue"));
                    return first != null && File.Exists(first) ? Of(CheckFile(first)) : new("error", "chdman gave no track");
                }
                finally { try { Directory.Delete(tmp, true); } catch { } }
            }
            if (Discs.Contains(system)) return Of(CheckFile(file));
            if (new FileInfo(file).Length > 512L << 20) return new("unknown");
            return Of(CheckCart(File.ReadAllBytes(file)));
        }
        catch (OperationCanceledException) { return new("error", "stopped"); }
        catch (Exception x) { return new("error", x.Message); }
    }
}
