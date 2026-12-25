// How much memory the games window holds, for the log ("a problem" from a player says it too), and giving back what the start's work took:
// a job behind the games (the covers' check, the saves, the first reading of the lists) makes a lot for a moment, and .NET keeps all of it for
// the next time. In a window that then stands still nothing asks for it back, so it stayed taken for hours (3 GB on a PC with 64, 0.32.0).
// Test: OASIS_MEM=<file> writes a line every second, and at the end what took the most.
using System.Diagnostics;
using System.Diagnostics.Tracing;

namespace OasisPlay;

public static class Mem
{
    static string Mb(long b) => $"{b / 1048576.0:0}";
    public static string Say()
    {
        using var p = Process.GetCurrentProcess(); var i = GC.GetGCMemoryInfo(GCKind.Any);
        return $"program {Mb(p.PrivateMemorySize64)} MB (shown {Mb(p.WorkingSet64)}), .NET {Mb(GC.GetTotalMemory(false))} of {Mb(i.TotalCommittedBytes)} held, pictures {Mb(Library.Images.Bytes)}";
    }

    /// 16 GB or under (most handhelds; what the graphics part takes is not counted): the browser keeps less. OASIS_FAKE_RAM: a test's, in GB
    public static readonly bool Small = (double.TryParse(Environment.GetEnvironmentVariable("OASIS_FAKE_RAM"), out var f) ? f : GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (double)(1L << 30)) < 17;

    /// what nothing uses any more goes back to the system. quiet: in the background, nothing stops for it (the browser is on the screen);
    /// else everything at once (a game is over it: LibraryWindow.Rest)
    public static void Tidy(bool quiet) => Task.Run(() =>
    {
        try
        {
            if (quiet) { GC.Collect(2, GCCollectionMode.Forced, blocking: false); return; }
            var was = Say();
            for (int i = 0; i < 2; i++) { GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true); GC.WaitForPendingFinalizers(); }   // (pictures are let go by their finalizers: the second round)
            if (OperatingSystem.IsWindows()) { using var me = Process.GetCurrentProcess(); EmptyWorkingSet(me.Handle); }   // (only the game needs it now; what is used again comes back by itself)
            else if (OperatingSystem.IsLinux()) { try { malloc_trim(0); } catch { } PageOut(); }
            Thread.Sleep(1500); Ui.Log($"memory: a game is running: {was} -> {Say()}");
        }
        catch (Exception e) { Ui.Log("memory: " + e.Message); }
    });
    [System.Runtime.InteropServices.DllImport("psapi.dll")] static extern bool EmptyWorkingSet(nint process);
    [System.Runtime.InteropServices.DllImport("libc")] static extern int malloc_trim(nint pad);
    [System.Runtime.InteropServices.DllImport("libc")] static extern int madvise(nint at, nuint length, int advice);
    /// Linux's EmptyWorkingSet: every part of our own memory may leave the RAM now (MADV_PAGEOUT, Linux 5.4 on): what came from a file is
    /// dropped, the rest goes to the swap (zram on Bazzite and SteamOS: packed); with no swap it stays. What is used again comes back by itself
    static void PageOut()
    {
        try
        {
            foreach (var l in System.IO.File.ReadAllLines("/proc/self/maps"))
            {
                var p = l.Split(' ', 6, StringSplitOptions.RemoveEmptyEntries); var name = p.Length > 5 ? p[5] : "";
                if (name.StartsWith("[v") || name.StartsWith("/dev/")) continue;   // (the system's own pages, the graphics card's)
                var a = p[0].Split('-'); ulong from = Convert.ToUInt64(a[0], 16), to = Convert.ToUInt64(a[1], 16);
                madvise((nint)from, (nuint)(to - from), 21);   // (a part gone since the list was read, or one that can't: an error, nothing else)
            }
        }
        catch (Exception e) { Ui.Log("memory: " + e.Message); }
    }

    /// the graphics card's copies of pictures not on the screen: let go with the next frame (asked for by LibraryView.Render)
    public sealed class CardTidy : Avalonia.Rendering.SceneGraph.ICustomDrawOperation
    {
        public Avalonia.Rect Bounds => new(0, 0, 1, 1);
        public bool HitTest(Avalonia.Point p) => false;
        public bool Equals(Avalonia.Rendering.SceneGraph.ICustomDrawOperation? other) => false;
        public void Dispose() { }
        public void Render(Avalonia.Media.ImmediateDrawingContext dc)
        {
            if (dc.TryGetFeature(typeof(Avalonia.Skia.ISkiaSharpApiLeaseFeature)) is not Avalonia.Skia.ISkiaSharpApiLeaseFeature f) return;
            using var l = f.Lease(); if (l.GrContext is not { } g) return;
            g.GetResourceCacheUsage(out _, out var was); g.PurgeUnlockedResources(false); g.GetResourceCacheUsage(out _, out var now); Ui.Log($"memory: the graphics card's pictures {Mb(was)} -> {Mb(now)} MB");
        }
    }

    // ---------------- the test's own log
    sealed class Ear : EventListener
    {
        public readonly Dictionary<string, long> By = new();
        protected override void OnEventSourceCreated(EventSource s) { if (s.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(s, EventLevel.Verbose, (EventKeywords)1); }
        protected override void OnEventWritten(EventWrittenEventArgs e)
        {
            if (e.EventName?.StartsWith("GCAllocationTick") != true || e.Payload is not { } p || e.PayloadNames is not { } n) return;
            string t = p[n.IndexOf("TypeName")] as string ?? "?"; bool big = Convert.ToInt32(p[n.IndexOf("AllocationKind")]) == 1; long b = Convert.ToInt64(p[n.IndexOf("AllocationAmount64")]);
            lock (By) By[(big ? "big " : "") + t] = By.GetValueOrDefault((big ? "big " : "") + t) + b;
        }
    }
    static Ear? ear;
    public static void Watch()
    {
        if (Environment.GetEnvironmentVariable("OASIS_MEM") is not { Length: > 0 } f) return;
        ear = new Ear(); var sw = Stopwatch.StartNew(); long was = 0;
        new Thread(() =>
        {
            for (int s = 0; ; s++)
            {
                long all = GC.GetTotalAllocatedBytes(); var g = GC.GetGCMemoryInfo(GCKind.Any);
                var l = $"{sw.Elapsed.TotalSeconds,6:0.0}  {Say()}, made {Mb(all - was)} MB, gen0/1/2 {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}, big {Mb(g.GenerationInfo[3].SizeAfterBytes)}\n"; was = all;
                if (s % 10 == 9) lock (ear.By) l += "        " + string.Join(", ", ear.By.OrderByDescending(x => x.Value).Take(12).Select(x => $"{x.Key} {Mb(x.Value)}")) + "\n";
                try { File.AppendAllText(f, l); } catch { }
                Thread.Sleep(1000);
            }
        }) { IsBackground = true, Name = "memory" }.Start();
    }
}
