// The sound of a game's video (VideoPlayer.cs), on a thread of its own: decoded to plain samples (48 kHz, two channels, 16 bits) by what decodes
// the pictures (Windows' Media Foundation, on Linux ffmpeg) and played by the system: Windows' waveOut, Linux's PulseAudio (PipeWire answers
// it too; the library is on every desktop). It starts with the first picture and comes up softly, under the loudness of a game; when the choice
// moves on it goes down in a moment, never with a click. A video with no sound, or a device with no speaker: silent, the pictures go on.
// Settings > Look, «صوت الفيديوهات» (Videos.Sound). Never in a test (--offscreen, --shot): there OASIS_TEST_SOUND=<file.wav> takes what would be heard,
// and =mute goes to the real speaker with nothing in it.
using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OasisPlay.Library;

public sealed class VideoSound : IDisposable
{
    const int Rate = 48000, Block = Rate / 50 * 4;   // (20 ms)
    const double Loud = 0.55, Up = 0.6, Down = 0.12;
    static string? TestFile => Environment.GetEnvironmentVariable("OASIS_TEST_SOUND") is { Length: > 0 } f ? f : null;
    static bool Quiet => App.Args.Contains("--offscreen") || App.Args.Contains("--shot");
    /// may a video be heard now
    public static bool May => Videos.Sound && (!Quiet || TestFile != null);

    static int alive;
    /// one is being given out now (heard, or turned off meanwhile)
    public static bool Alive => Volatile.Read(ref alive) > 0;
    readonly string file; readonly CancellationTokenSource stop = new(); readonly ManualResetEventSlim go = new(); long begun; volatile int round; Process? proc;
    public VideoSound(string file)
    {
        this.file = file;
        Interlocked.Increment(ref alive);
        new Thread(() =>
        {
            try { using IOut o = TestFile is { } t && t != "mute" && Quiet ? new Wav(t) : OperatingSystem.IsWindows() ? new Wave() : new Pulse(); if (OperatingSystem.IsWindows()) Mf(o); else Ffmpeg(o); }
            catch (Exception e) { if (!stop.IsCancellationRequested) Ui.Log($"video {Path.GetFileName(file)}: no sound: {e.Message}"); }
            finally { Interlocked.Decrement(ref alive); }
        }) { IsBackground = true, Name = "video sound", Priority = ThreadPriority.AboveNormal }.Start();
    }
    /// the first picture is on the screen
    public void Start() { if (!go.IsSet) { begun = Stopwatch.GetTimestamp(); go.Set(); } }
    /// the pictures go round from their start again
    public void Round() { begun = Stopwatch.GetTimestamp(); round++; }
    public void Dispose() { if (!stop.IsCancellationRequested) stop.Cancel(); }
    /// how far the pictures are, in samples' bytes
    long Now => (long)(Stopwatch.GetElapsedTime(begun).TotalSeconds * Rate) * 4;

    interface IOut : IDisposable { void Write(byte[] b, int n); }
    double gain; int blocks;
    /// one block with its loudness; false: it has gone quiet, the end
    bool Out(IOut o, byte[] b, int n)
    {
        bool end = stop.IsCancellationRequested, off = end || !Videos.Sound; var s = MemoryMarshal.Cast<byte, short>(b.AsSpan(0, n)); double by = 1.0 / Rate / (off ? -Down : Up);
        for (int i = 0; i + 1 < s.Length; i += 2) { gain = Math.Clamp(gain + by, 0, 1); double k = Quiet && TestFile == "mute" ? 0 : gain * gain * Loud; s[i] = (short)(s[i] * k); s[i + 1] = (short)(s[i + 1] * k); }
        o.Write(b, n); if (TestFile == "mute" && ++blocks % 100 == 1) Ui.Log($"video sound: {blocks * 20} ms given, the pictures at {Now * 1000 / 4 / Rate} ms"); return !end || gain > 0;
    }

    // ---------------- Linux
    void Ffmpeg(IOut o)
    {
        var psi = VideoPlayer.FfmpegOf("-nostdin", "-loglevel", "error", "-stream_loop", "-1", "-i", file, "-map", "0:a:0", "-vn", "-sn", "-ac", "2", "-ar", Rate.ToString(), "-f", "s16le", "-");
        using var p = proc = Process.Start(psi)!; _ = p.StandardError.ReadToEndAsync();
        try
        {
            var s = p.StandardOutput.BaseStream; var b = new byte[Block]; if (s.ReadAtLeast(b, Block, false) < Block) return;   // (no sound in it)
            try { go.Wait(stop.Token); } catch (OperationCanceledException) { return; }
            for (long late = Now / Block; late > 0; late--) if (s.ReadAtLeast(b, Block, false) < Block) return;   // (the pictures were first: from where they are)
            do { if (!Out(o, b, Block)) return; } while (s.ReadAtLeast(b, Block, false) == Block);
        }
        finally { try { p.Kill(true); } catch { } }
    }
    sealed unsafe class Pulse : IOut
    {
        [StructLayout(LayoutKind.Sequential)] struct Spec { public int format; public uint rate; public byte channels; }
        [StructLayout(LayoutKind.Sequential)] struct Attr { public uint maxlength, tlength, prebuf, minreq, fragsize; }
        [DllImport("libpulse-simple.so.0")] static extern nint pa_simple_new(string? server, string name, int dir, string? dev, string stream, Spec* ss, nint map, Attr* attr, int* error);
        [DllImport("libpulse-simple.so.0")] static extern int pa_simple_write(nint s, byte* data, nuint bytes, int* error);
        [DllImport("libpulse-simple.so.0")] static extern int pa_simple_drain(nint s, int* error);
        [DllImport("libpulse-simple.so.0")] static extern void pa_simple_free(nint s);
        nint s;
        public void Write(byte[] b, int n)
        {
            int e;
            if (s == 0)   // (when there is something to play: a video without sound asks for no speaker)
            {
                var ss = new Spec { format = 3, rate = Rate, channels = 2 }; var at = new Attr { maxlength = uint.MaxValue, tlength = Block * 4, prebuf = Block * 2, minreq = uint.MaxValue, fragsize = uint.MaxValue };
                s = pa_simple_new(null, "Oasis Play", 1, null, "video", &ss, 0, &at, &e); if (s == 0) throw new Exception("no speaker (" + e + ")");
            }
            fixed (byte* p = b) if (pa_simple_write(s, p, (nuint)n, &e) < 0) throw new Exception("the speaker went (" + e + ")");
        }
        public void Dispose() { if (s != 0) { int e; pa_simple_drain(s, &e); pa_simple_free(s); s = 0; } }
    }

    // ---------------- Windows
    unsafe void Mf(IOut o)
    {
        nint rd = 0;
        try
        {
            rd = VideoPlayer.AudioReader(file, Rate); if (rd == 0) return;   // (no sound in it)
            var b = new byte[Block]; int have = 0, seen = round; try { go.Wait(stop.Token); } catch (OperationCanceledException) { return; }
            long at = 0, skip = Now; bool ended = false;   // (at: where the sound is, skip: up to where nothing is played, the pictures were first)
            while (true)
            {
                if (seen != round && !stop.IsCancellationRequested) { seen = round; VideoPlayer.Rewind(rd); have = 0; at = 0; skip = 0; ended = false; }
                if (ended)   // (shorter than the pictures: quiet until they go round)
                { if (stop.Token.WaitHandle.WaitOne(10)) return; continue; }
                var got = VideoPlayer.AudioRead(rd, out bool end); ended = end; if (got == null) continue;
                for (int i = 0; i < got.Length;)
                {
                    if (at < skip) { int j = (int)Math.Min(skip - at, got.Length - i); at += j; i += j; continue; }
                    int n = Math.Min(Block - have, got.Length - i); Array.Copy(got, i, b, have, n); have += n; i += n; at += n;
                    if (have == Block) { have = 0; if (!Out(o, b, Block)) return; if (seen != round) break; }
                }
            }
        }
        finally { VideoPlayer.Free(ref rd); }
    }
    sealed unsafe class Wave : IOut
    {
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Format { public ushort tag, channels; public uint rate, bytes; public ushort align, bits, extra; }
        [StructLayout(LayoutKind.Sequential)] struct Hdr { public nint data; public uint len, got; public nint user; public uint flags, loops; public nint next, reserved; }
        [DllImport("winmm.dll")] static extern uint waveOutOpen(out nint h, uint dev, Format* f, nint cb, nint inst, uint flags);
        [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(nint h, Hdr* hdr, int size);
        [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(nint h, Hdr* hdr, int size);
        [DllImport("winmm.dll")] static extern uint waveOutWrite(nint h, Hdr* hdr, int size);
        [DllImport("winmm.dll")] static extern uint waveOutReset(nint h);
        [DllImport("winmm.dll")] static extern uint waveOutClose(nint h);
        const int N = 5; nint h; Hdr* q; byte* mem; int at; readonly AutoResetEvent done = new(false);
        public void Write(byte[] b, int n)
        {
            if (h == 0)
            {
                var f = new Format { tag = 1, channels = 2, rate = Rate, bytes = Rate * 4, align = 4, bits = 16 };
                uint r = waveOutOpen(out h, uint.MaxValue, &f, done.SafeWaitHandle.DangerousGetHandle(), 0, 0x50000); if (r != 0) { h = 0; throw new Exception("no speaker (" + r + ")"); }
                q = (Hdr*)NativeMemory.AllocZeroed(N, (nuint)sizeof(Hdr)); mem = (byte*)NativeMemory.AllocZeroed(N, Block);
                for (int i = 0; i < N; i++) { q[i].data = (nint)(mem + i * Block); q[i].len = Block; waveOutPrepareHeader(h, q + i, sizeof(Hdr)); q[i].flags |= 1; }
            }
            var d = q + at; var clock = Stopwatch.StartNew(); while ((Volatile.Read(ref d->flags) & 1) == 0) { done.WaitOne(50); if (clock.ElapsedMilliseconds > 2000) throw new Exception("the speaker went"); }
            b.AsSpan(0, n).CopyTo(new Span<byte>((void*)d->data, Block)); d->len = (uint)n; d->flags &= ~1u;
            if (waveOutWrite(h, d, sizeof(Hdr)) is not 0 and var w) { d->flags |= 1; throw new Exception("the speaker went (" + w + ")"); }
            at = (at + 1) % N;
        }
        public void Dispose()
        {
            if (h == 0) return; var clock = Stopwatch.StartNew(); for (int i = 0; i < N; i++) while ((Volatile.Read(ref q[i].flags) & 1) == 0 && clock.ElapsedMilliseconds < 300) done.WaitOne(20);
            waveOutReset(h); for (int i = 0; i < N; i++) waveOutUnprepareHeader(h, q + i, sizeof(Hdr)); waveOutClose(h); h = 0; NativeMemory.Free(q); NativeMemory.Free(mem);
        }
    }
    /// a test's: into a file, as slowly as it would be heard
    sealed class Wav : IOut
    {
        readonly FileStream f; readonly Stopwatch sw = new(); long n;
        public Wav(string at)
        {
            f = File.Create(at); var h = new byte[44]; "RIFF"u8.CopyTo(h); "WAVEfmt "u8.CopyTo(h.AsSpan(8)); "data"u8.CopyTo(h.AsSpan(36)); h[16] = 16; h[20] = 1; h[22] = 2; h[32] = 4; h[34] = 16;
            BinaryPrimitives.WriteInt32LittleEndian(h.AsSpan(24), Rate); BinaryPrimitives.WriteInt32LittleEndian(h.AsSpan(28), Rate * 4); BinaryPrimitives.WriteInt32LittleEndian(h.AsSpan(4), int.MaxValue); BinaryPrimitives.WriteInt32LittleEndian(h.AsSpan(40), int.MaxValue - 36); f.Write(h);
        }
        public void Write(byte[] b, int c) { if (!sw.IsRunning) sw.Start(); f.Write(b, 0, c); f.Flush(); n += c; double wait = n / 4.0 / Rate * 1000 - 100 - sw.Elapsed.TotalMilliseconds; if (wait > 1) Thread.Sleep((int)wait); }
        public void Dispose() => f.Dispose();
    }
}
