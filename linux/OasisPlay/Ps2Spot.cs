// "Continue where you left off?" on PlayStation 2: every spot (.p2s) says which version of PCSX2's save states it is, and PCSX2 opens only
// its own (the upper half the same, the lower not newer: its SaveState.cpp). When an update of PCSX2 moves to another one, a start from an
// older spot shows nothing and quits after about 3 s with code 0: the game "didn't start" (kids' PC, 2026-12-29, 9A5D -> 9A5F).
//   Old:   this spot is not for the PCSX2 here: the game starts from the beginning and the player is told (WinLaunch.cs, Launcher.cs).
//          The spot stays beside it as <its name>.old: PCSX2 writes the next one under the same name
//   Holds: a new PCSX2 that would close the door on spots of the last two weeks waits up to two weeks for them (EmuStage.cs, EmuUpdate.cs);
//          meanwhile "Continue" says so, and to save inside the game. "Update" on PCSX2's page in Settings takes it at once
// What a build takes is read from the program itself (the number it compares with; the same in 2.9.200, 240, 263, 271, Windows and Linux),
// once for each build: <root>/Tools/pcsx2-spots.json. Not found there (null): the spot is offered as before, and a start that fails gets its
// own card (LibraryStates.GameFailed). DuckStation opens its older spots, and RetroArch starts the game when a core refuses one.
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace OasisPlay;

public static class Ps2Spot
{
    const int Days = 14;
    static readonly bool W = OperatingSystem.IsWindows();
    static string Exe => W ? Path.Combine(Paths.Root, "Emulators", "PCSX2", "pcsx2-qt.exe") : Paths.Emu("PCSX2.AppImage");
    static string Notes => Path.Combine(Paths.Root, "Tools", "pcsx2-spots.json");
    static readonly object gate = new();
    static JsonObject Read() { try { return JsonNode.Parse(File.ReadAllText(Notes)) as JsonObject ?? new(); } catch { return new(); } }
    static void Change(Action<JsonObject> a) { lock (gate) try { var j = Read(); a(j); File.WriteAllText(Notes, j.ToJsonString()); } catch (Exception e) { Ui.Log("PCSX2 spots: " + e.Message); } }

    /// the version a spot was written with: the first file inside it, 4 bytes (kept plain, or packed by some older versions); null: not known
    public static uint? Of(string p2s)
    {
        try
        {
            using var f = new FileStream(p2s, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var h = new byte[30]; f.ReadExactly(h); if (BitConverter.ToUInt32(h, 0) != 0x04034B50) return null;
            var name = new byte[BitConverter.ToUInt16(h, 26)]; f.ReadExactly(name); f.Seek(BitConverter.ToUInt16(h, 28), SeekOrigin.Current);
            if (Encoding.ASCII.GetString(name) != "PCSX2 Savestate Version.id") return null;
            var d = new byte[4]; int how = BitConverter.ToUInt16(h, 8);
            if (how == 0) f.ReadExactly(d);
            else if (how == 8) { using var z = new System.IO.Compression.DeflateStream(f, System.IO.Compression.CompressionMode.Decompress); z.ReadExactly(d); }
            else if (how == 93) { using var z = new ZstdSharp.DecompressionStream(f); z.ReadExactly(d); }
            else return null;
            return BitConverter.ToUInt32(d, 0);
        }
        catch (Exception e) { Ui.Log($"PCSX2 spots: {Path.GetFileName(p2s)}: {e.Message}"); return null; }
    }

    /// the version a PCSX2 takes (the installed one, or this file); null: not found
    public static uint? Takes(string? exe = null)
    {
        exe ??= Exe; var i = new FileInfo(exe); if (!i.Exists) return null;
        var key = $"{i.Length}|{i.LastWriteTimeUtc.Ticks}";
        if ((string?)Read()["builds"]?[key] is { } s) return s == "" ? null : Convert.ToUInt32(s, 16);
        uint? v = null; var t = Stopwatch.StartNew();
        try { v = W ? Scan(File.ReadAllBytes(exe)) : Unpacked(exe); } catch (Exception e) { Ui.Log("PCSX2 spots: " + e.Message); return null; }
        Ui.Log($"PCSX2 spots: this build takes {(v is { } x ? x.ToString("X8") : "?")} ({t.ElapsedMilliseconds} ms)");
        Change(j => { var b = j["builds"] as JsonObject ?? new(); if (b.Count > 8) b = new(); else j.Remove("builds"); b[key] = v is { } y ? y.ToString("X8") : ""; j["builds"] = b; });
        return v;
    }
    /// Linux: the program inside the AppImage, taken out for a moment (it opens no window for that)
    static uint? Unpacked(string app)
    {
        var d = Directory.CreateTempSubdirectory("oasis-pcsx2-").FullName;
        try
        {
#pragma warning disable CA1416
            File.SetUnixFileMode(app, File.GetUnixFileMode(app) | UnixFileMode.UserExecute);
#pragma warning restore CA1416
            var p = new ProcessStartInfo(app) { WorkingDirectory = d, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "--appimage-extract", "usr/bin/pcsx2-qt" } };
            using var x = Process.Start(p)!; _ = x.StandardOutput.ReadToEndAsync(); _ = x.StandardError.ReadToEndAsync();
            if (!x.WaitForExit(20000)) { try { x.Kill(true); } catch { } throw new Exception("the AppImage took too long to open"); }
            var f = Path.Combine(d, "squashfs-root", "usr", "bin", "pcsx2-qt"); return File.Exists(f) ? Scan(File.ReadAllBytes(f)) : null;
        }
        finally { try { Directory.Delete(d, true); } catch { } }
    }
    /// 0x9Axx00yy in a comparison with a jump after it (cmp eax / a register / the stack): one such number in the whole program, or null
    static uint? Scan(byte[] b)
    {
        uint? v = null;
        for (int i = 8; i < b.Length - 6; i++)
        {
            int n = b.AsSpan(i, b.Length - 6 - i).IndexOf((byte)0x9A); if (n < 0) break; i += n;
            int s = i - 3; if (s < 4 || b[s + 1] != 0) continue;
            if (!(b[i + 1] == 0x0F && b[i + 2] is >= 0x80 and <= 0x8F || b[i + 1] is >= 0x70 and <= 0x7F)) continue;
            if (!(b[s - 1] == 0x3D || b[s - 2] == 0x81 && b[s - 1] >= 0xF8 || b[s - 3] == 0x81 && b[s - 2] is >= 0x78 and <= 0x7F || b[s - 4] == 0x81 && b[s - 3] == 0x7C)) continue;
            var x = BitConverter.ToUInt32(b, s); if (v != null && v != x) return null; v = x;
        }
        return v;
    }

    static bool Fits(uint spot, uint takes) => spot >> 16 == takes >> 16 && spot <= takes;
    /// PCSX2 as it is now does not open this spot (not known: false, it is tried)
    public static bool Old(string p2s)
    {
        if (Of(p2s) is not { } a || Takes() is not { } t || Fits(a, t)) return false;
        Ui.Log($"resume: {Path.GetFileName(p2s)} is {a:X8}, PCSX2 takes {t:X8}: from the beginning"); return true;
    }
    /// out of the way of the next one, which gets the same name; one kept before stays too (.old, .old2, …)
    public static void Keep(string spot) { try { var to = spot + ".old"; for (int n = 2; File.Exists(to); n++) to = $"{spot}.old{n}"; File.Move(spot, to); Ui.Log("resume: the spot is kept as " + Path.GetFileName(to)); } catch (Exception e) { Ui.Log("resume: keeping the spot: " + e.Message); } }
    public static readonly (string ar, string en) Words = ("المكان اللي وقفت فيه ما يشتغل بعد تحديث PCSX2، فاللعبة تبدأ من أولها. اللي حفظته داخل اللعبة موجود.", "The spot you left at does not work after the PCSX2 update, so the game starts from the beginning. What you saved inside the game is still there.");

    // ---------------- a new version that does not take the spots of the last two weeks
    static IEnumerable<string> Spots()
    {
        var l = new List<string> { Path.Combine(W ? Path.Combine(Paths.Root, "Emulators", "PCSX2") : Setup.EmuDirs.Ps2, "sstates") };
        try { l.AddRange(Directory.EnumerateDirectories(Path.Combine(Paths.Root, "Players")).Select(d => Path.Combine(d, "PCSX2", "sstates"))); } catch { }
        return l.Where(Directory.Exists).SelectMany(d => Directory.EnumerateFiles(d, "*.resume.p2s"));
    }
    /// until when the downloaded PCSX2 (newExe) waits; null: it can go in
    public static DateTime? Holds(string newExe)
    {
        try
        {
            if (Takes() is not { } now || Takes(newExe) is not { } then || Fits(now, then) || !Spots().Any(f => File.GetLastWriteTime(f) > DateTime.Now.AddDays(-Days) && Of(f) is { } v && Fits(v, now))) { if (Read()["hold"] != null) Change(j => j.Remove("hold")); return null; }
            var h = Read()["hold"]; DateTime until;
            if ((string?)h?["takes"] == then.ToString("X8") && DateTime.TryParse((string?)h?["until"], null, System.Globalization.DateTimeStyles.RoundtripKind, out var u)) until = u;
            else { until = DateTime.Now.AddDays(Days); Change(j => j["hold"] = new JsonObject { ["takes"] = then.ToString("X8"), ["until"] = until.ToString("o") }); Ui.Log($"PCSX2 spots: the new version takes {then:X8}, the spots here are for {now:X8}: it waits until {until:yyyy-MM-dd}"); }
            return until > DateTime.Now ? until : null;
        }
        catch (Exception e) { Ui.Log("PCSX2 spots: " + e.Message); return null; }
    }
    /// under "Continue where you left off?" while a new PCSX2 waits; empty: none does
    public static (string ar, string en) Note()
    {
        try
        {
            var h = Read()["hold"]; if (h == null || !DateTime.TryParse((string?)h["until"], null, System.Globalization.DateTimeStyles.RoundtripKind, out var u) || u < DateTime.Now || Takes() is not { } t || Fits(t, Convert.ToUInt32((string)h["takes"]!, 16))) return ("", "");
            int d = Math.Max(1, (u.Date - DateTime.Today).Days);
            return ($"بعد {Lang.Num(d, "يوم", "يومين", "أيام", "يوم", "day", "days")} يتحدّث PCSX2، وما يشتغل المكان هذا بعدها. احفظ داخل اللعبة قبلها.", $"PCSX2 is updated in {Lang.Num(d, "يوم", "يومين", "أيام", "يوم", "day", "days")}, and this spot will not work after that. Save inside the game before then.");
        }
        catch { return ("", ""); }
    }
}
