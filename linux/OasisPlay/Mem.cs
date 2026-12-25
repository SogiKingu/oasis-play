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
