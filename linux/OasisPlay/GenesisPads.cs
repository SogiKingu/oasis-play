// Which adapter for three and four controllers a Genesis game listens to: Sega's Team Player, Electronic Arts' 4 Way Play, or none.
// It must be plugged in before the game starts, and the same on every PC. The wrong one is worse than none: the game then hears nobody,
// not even player 1 (all seen on 146 games, 2026-12-27). The game's data only says how many play, so the game itself is asked: RetroArch's own core
// runs it for a second in a process of its own, no window and no sound, some controllers press, and the game's memory shows whom it hears.
using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace OasisPlay;

public static unsafe class GenesisPads
{
    static readonly Dictionary<string, Task<string>> asked = new();
    static readonly string[] Kinds = { ".md", ".gen", ".smd", ".bin", ".32x", ".68k", ".zip" };
    /// the core's own word for it
    public static string Word(string kind) => kind == "four" ? "4way play" : "team player";
    /// known already: "team", "four", "none" (four play without one: the game's own cartridge has the plugs), "" (two and no more); null: not asked yet
    public static string? Known(string rom) { lock (asked) return asked.TryGetValue(rom, out var t) && t.IsCompleted ? t.Result : null; }
    /// never fails: "" when it could not be asked
    public static Task<string> Of(string rom) { if (!File.Exists(Core)) return Task.FromResult(""); lock (asked) return asked.TryGetValue(rom, out var t) ? t : asked[rom] = Task.Run(() => Ask(rom)); }
    static string Core => Path.Combine(Setup.EmuDirs.Ra, "cores", "picodrive_libretro" + (OperatingSystem.IsWindows() ? ".dll" : ".so"));
    static string Ask(string rom)
    {
        try
        {
            if (!Kinds.Contains(Path.GetExtension(rom).ToLowerInvariant()) || !File.Exists(rom)) return "";
            var w = Stopwatch.StartNew(); var all = new[] { "none", "team", "four" }.Select(k => Task.Run(() => Run(Core, rom, k))).ToArray().Select(x => x.Result).ToArray();
            int two = all[0].Length == 4 ? all[0].Max() : 0; bool Hears(int[] a) => a.Length == 4 && two > 1 && a.Min() > 2 && a.Min() * 10 >= two * 4;   // (not every time: a game has scenes where nobody is heard)
            bool t = Hears(all[1]), f = Hears(all[2]); var r = Hears(all[0]) ? "none" : t && f ? Ea(rom) ? "four" : "team" : t ? "team" : f ? "four" : "";
            Ui.Log($"online: controllers of {Path.GetFileName(rom)}: {(r == "" ? "two" : r)} ({string.Join(" / ", all.Select(a => string.Join(" ", a)))}), {w.ElapsedMilliseconds} ms"); return r;
        }
        catch (Exception e) { Ui.Log("online: the game's controllers: " + e.Message); return ""; }
    }
    static int[] Run(string core, string rom, string kind)
    {
        var psi = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "genesis-pads-run", core, rom, kind } };
        psi.Environment.Remove("LD_PRELOAD");   // (Steam's overlay)
        using var p = Process.Start(psi)!; var o = p.StandardOutput.ReadToEndAsync(); _ = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(12000)) { try { p.Kill(true); } catch { } return Array.Empty<int>(); }
        return o.Wait(2000) && Regex.Match(o.Result, @"hears (\d+) (\d+) (\d+) (\d+)") is { Success: true } m ? Enumerable.Range(1, 4).Select(i => int.Parse(m.Groups[i].Value)).ToArray() : Array.Empty<int>();
    }
    static byte[] Read(string rom)
    {
        if (Path.GetExtension(rom).ToLowerInvariant() != ".zip") return File.ReadAllBytes(rom);
        using var z = ZipFile.OpenRead(rom); var e = z.Entries.OrderByDescending(x => x.Length).First(); if (e.Length > 32 << 20) return Array.Empty<byte>(); using var s = e.Open(); var m = new MemoryStream(); s.CopyTo(m); return m.ToArray();
    }
    /// a game by Electronic Arts (its maker's number is in the game's first bytes): their own adapter, where a game hears both
    static bool Ea(string rom) { var b = Read(rom); return b.Length > 0x200 && Regex.IsMatch(Encoding.ASCII.GetString(b, 0x110, 16), @"\(C\)T-0?50\b"); }

    // ---------------- the process of its own: oasis-play genesis-pads-run <core> <game> <none|team|four>
    [StructLayout(LayoutKind.Sequential)] struct Var { public byte* Key, Value; }
    [StructLayout(LayoutKind.Sequential)] struct Info { public byte* Path; public void* Data; public nuint Size; public byte* Meta; }
    static readonly int[] pads = new int[4]; static readonly Dictionary<string, IntPtr> opts = new(); static byte* here;
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })]
    static byte Env(uint cmd, void* data)
    {
        switch (cmd & 0xFFFF)
        {
            case 15: if (Marshal.PtrToStringUTF8((IntPtr)((Var*)data)->Key) is { } k && opts.TryGetValue(k, out var v)) { ((Var*)data)->Value = (byte*)v; return 1; } return 0;
            case 17: *(byte*)data = 0; return 1;
            case 10: return 1;
            case 9 or 31: *(byte**)data = here; return 1;
            default: return 0;
        }
    }
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })] static void Video(void* p, uint w, uint h, nuint pitch) { }
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })] static void Sound1(short l, short r) { }
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })] static nuint Sound(short* p, nuint n) => n;
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })] static void Poll() { }
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })]
    static short Input(uint port, uint dev, uint index, uint id) => port > 3 || (dev & 255) != 1 ? (short)0 : id == 256 ? (short)pads[port] : (short)(pads[port] >> (int)id & 1);
    public static int Child(string[] a)
    {
        var l = NativeLibrary.Load(a[1]); IntPtr F(string n) => NativeLibrary.GetExport(l, "retro_" + n); byte* S(string s) => (byte*)Marshal.StringToCoTaskMemUTF8(s);
        here = S(Path.GetTempPath()); opts["picodrive_input1"] = (IntPtr)S(a[3] == "none" ? "3 button pad" : Word(a[3])); opts["picodrive_input2"] = (IntPtr)S("3 button pad"); opts["picodrive_drc"] = (IntPtr)S("disabled"); opts["picodrive_sound_rate"] = (IntPtr)S("16000");
        ((delegate* unmanaged[Cdecl]<void*, void>)F("set_environment"))((delegate* unmanaged[Cdecl]<uint, void*, byte>)&Env); ((delegate* unmanaged[Cdecl]<void*, void>)F("set_video_refresh"))((delegate* unmanaged[Cdecl]<void*, uint, uint, nuint, void>)&Video);
        ((delegate* unmanaged[Cdecl]<void*, void>)F("set_audio_sample"))((delegate* unmanaged[Cdecl]<short, short, void>)&Sound1); ((delegate* unmanaged[Cdecl]<void*, void>)F("set_audio_sample_batch"))((delegate* unmanaged[Cdecl]<short*, nuint, nuint>)&Sound);
        ((delegate* unmanaged[Cdecl]<void*, void>)F("set_input_poll"))((delegate* unmanaged[Cdecl]<void>)&Poll); ((delegate* unmanaged[Cdecl]<void*, void>)F("set_input_state"))((delegate* unmanaged[Cdecl]<uint, uint, uint, uint, short>)&Input);
        ((delegate* unmanaged[Cdecl]<void>)F("init"))(); var rom = Read(a[2]); if (rom.Length == 0) return 1; var mem = (byte*)NativeMemory.Alloc((nuint)rom.Length); rom.CopyTo(new Span<byte>(mem, rom.Length));
        var name = a[2].EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? a[2] + ".md" : a[2]; var info = new Info { Path = S(name), Data = mem, Size = (nuint)rom.Length };
        if (((delegate* unmanaged[Cdecl]<Info*, byte>)F("load_game"))(&info) == 0) return 1;
        var step = (delegate* unmanaged[Cdecl]<void>)F("run"); var keep = (delegate* unmanaged[Cdecl]<void*, nuint, byte>)F("serialize"); var back = (delegate* unmanaged[Cdecl]<void*, nuint, byte>)F("unserialize");
        nuint size = ((delegate* unmanaged[Cdecl]<nuint>)F("serialize_size"))(); var spot = NativeMemory.Alloc(size); var ram = (byte*)((delegate* unmanaged[Cdecl]<uint, void*>)F("get_memory_data"))(2); int rn = (int)((delegate* unmanaged[Cdecl]<uint, nuint>)F("get_memory_size"))(2); if (ram == null || rn == 0) return 1;
        void Go(int n) { for (int i = 0; i < n; i++) step(); }
        byte[] Look(int who, int button) { back(spot, size); Array.Clear(pads); if (who >= 0) pads[who] = 1 << button; Go(14); Array.Clear(pads); return new ReadOnlySpan<byte>(ram, rn).ToArray(); }
        // everybody presses something now and then, so it gets past its first screens; every 4 s: does one press of each change what the game remembers?
        int[] all = { 3, 0, 1, 8, 4, 5, 6, 7 }, hears = new int[4]; var rnd = new Random(5);
        for (int t = 0; t < 12; t++)
        {
            for (int k = 0; k < 12; k++)
            {
                for (int q = 0; q < 4; q++) pads[q] = q == 0 || rnd.Next(3) > 0 ? 1 << (rnd.Next(3) == 0 ? 3 : all[rnd.Next(8)]) : 0;
                Go(6); Array.Clear(pads); Go(14);
            }
            keep(spot, size); Look(-1, 0); var none = Look(-1, 0);   // (twice: the first time after the spot was kept can differ a little)
            for (int q = 0; q < 4; q++) if (new[] { 3, 7, 0 }.Any(b => !Look(q, b).AsSpan().SequenceEqual(none))) hears[q]++;
            back(spot, size);
        }
        Console.WriteLine("hears " + string.Join(" ", hears)); Console.Out.Flush(); return 0;
    }
}
