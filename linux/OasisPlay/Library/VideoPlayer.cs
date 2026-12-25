// A game's short video going round (its sound: VideoSound.cs), as pictures for the games' screen (LibraryVideo.cs) and the video card. No player of our
// own in the package: Windows' own decoder (Media Foundation, there since Windows 7; an "N" edition without it: no video, the picture
// stays), on Linux the system's ffmpeg, or the one in RetroArch's Flatpak. Each frame is made on a thread of its own, at most 1280 wide and 30
// a second, and handed to the screen's thread (Frame, Ready). A file it can't read: Failed, and the picture stays.
using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed class VideoPlayer : IDisposable
{
    public const int MaxW = 1280;
    public Bitmap? Frame { get; private set; }   // the one to draw now (the screen's thread)
    public double Shape { get; private set; }    // width / height as it is meant to be seen
    public DateTime First { get; private set; }  // when the first one came (it fades in)
    public volatile bool Failed;
    public Action? Ready;                        // a new frame, or it failed (the screen's thread)
    readonly string file; readonly CancellationTokenSource stop = new(); readonly WriteableBitmap?[] pics = new WriteableBitmap?[3]; int at; Process? proc;

    readonly VideoSound? sound;

    /// heard: with its sound, when videos are heard on this device
    public VideoPlayer(string file, bool heard = false)
    {
        this.file = file; if (heard && VideoSound.May) sound = new(file);
        new Thread(() =>
        {
            try { if (OperatingSystem.IsWindows()) Mf(); else Ffmpeg(); }
            catch (Exception e) { if (!stop.IsCancellationRequested) { Failed = true; Ui.Log($"video {Path.GetFileName(file)}: {e.Message}"); Dispatcher.UIThread.Post(() => Ready?.Invoke()); } }
        }) { IsBackground = true, Name = "video", Priority = ThreadPriority.BelowNormal }.Start();
    }
    public void Dispose()
    {
        if (stop.IsCancellationRequested) return;
        stop.Cancel(); sound?.Dispose(); Ready = null; Frame = null; try { proc?.Kill(true); } catch { }
        DispatcherTimer.RunOnce(() => { foreach (var p in pics) p?.Dispose(); }, TimeSpan.FromSeconds(3));   // (a frame being drawn may still hold one)
    }

    /// one frame (32 bits a pixel, blue first) to the screen. three pictures in turn: never the one shown, nor the one before it
    unsafe void Show(ReadOnlySpan<byte> px, int w, int h, int stride, bool fromBottom, double shape)
    {
        var b = pics[at] is { } old && old.PixelSize == new PixelSize(w, h) ? old : pics[at] = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        using (var l = b.Lock())
            for (int y = 0; y < h; y++)
            {
                // (every pixel solid: the decoder leaves the fourth byte empty, and the picture under it showed through)
                var from = MemoryMarshal.Cast<byte, uint>(px.Slice((fromBottom ? h - 1 - y : y) * stride, w * 4)); var to = new Span<uint>((byte*)l.Address + y * l.RowBytes, w);
                int x = 0; var solid = new System.Numerics.Vector<uint>(0xFF000000);
                for (; x <= w - System.Numerics.Vector<uint>.Count; x += System.Numerics.Vector<uint>.Count) (new System.Numerics.Vector<uint>(from[x..]) | solid).CopyTo(to[x..]);
                for (; x < w; x++) to[x] = from[x] | 0xFF000000;
            }
        at = (at + 1) % pics.Length;
        Dispatcher.UIThread.Post(() => { if (stop.IsCancellationRequested) return; if (Frame == null) { First = DateTime.Now; sound?.Start(); } Shape = shape; Frame = b; Ready?.Invoke(); }, DispatcherPriority.Render);
    }

    // ---------------- Linux: ffmpeg writes the frames one after another as BMP pictures, 30 a second, round and round
    static readonly Lazy<string[]?> tool = new(Look);   // (looked for once: the picture's and the sound's threads ask at the same moment)
    /// ffmpeg and what comes before its own arguments; null: none on this system
    static string[]? Tool() => tool.Value;
    static string[]? Look()
    {
        var on = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':').Append("/usr/bin").Select(d => Path.Combine(d, "ffmpeg")).FirstOrDefault(File.Exists);
        if (on != null) return new[] { on };
        foreach (var d in new[] { "/var/lib/flatpak", Path.Combine(Paths.Home, ".local/share/flatpak") })
            if (Directory.Exists(Path.Combine(d, "app/org.libretro.RetroArch"))) return new[] { "flatpak", "run", "--command=ffmpeg", "org.libretro.RetroArch" };
        return null;
    }
    internal static ProcessStartInfo FfmpegOf(params string[] args)
    {
        var t = Tool() ?? throw new Exception("no ffmpeg on this system");
        var psi = new ProcessStartInfo(t[0]) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in t.Skip(1).Concat(args)) psi.ArgumentList.Add(a);
        psi.Environment.Remove("LD_PRELOAD"); psi.Environment.Remove("LD_LIBRARY_PATH");   // (Steam's overlay and its old libraries are for the game, not for the system's ffmpeg)
        return psi;
    }
    void Ffmpeg()
    {
        var psi = FfmpegOf("-nostdin", "-loglevel", "error", "-threads", "2", "-stream_loop", "-1", "-i", file, "-map", "0:v:0", "-an", "-sn",
            "-vf", $"scale=w='max(2,trunc(iw*sar/2)*2)':h=ih,setsar=1,scale=w='min({MaxW},iw)':h=-2,fps=30", "-pix_fmt", "bgra", "-c:v", "bmp", "-f", "image2pipe", "-");
        using var p = proc = Process.Start(psi)!; var err = p.StandardError.ReadToEndAsync();
        if (stop.IsCancellationRequested) { try { p.Kill(true); } catch { } return; }
        // (always closed from here too: when this thread ended first, Dispose had nothing to close any more and ffmpeg stayed, asleep on a full pipe, under the game)
        try { Frames(p, err); } finally { try { p.Kill(true); } catch { } }
    }
    void Frames(Process p, System.Threading.Tasks.Task<string> err)
    {
        var o = p.StandardOutput.BaseStream; var head = new byte[14]; byte[] buf = Array.Empty<byte>(); var sw = new Stopwatch(); long n = 0;
        while (!stop.IsCancellationRequested)
        {
            if (o.ReadAtLeast(head, 14, false) < 14) { p.WaitForExit(2000); throw new Exception(n > 0 ? "it ended" : "ffmpeg: " + err.Result.Trim()); }
            if (head[0] != 'B' || head[1] != 'M') throw new Exception("not a picture");
            int size = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(2)) - 14, off = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(10)) - 14;
            if (size is < 40 or > 64 << 20) throw new Exception("a strange picture"); if (buf.Length < size) buf = new byte[size];
            o.ReadExactly(buf, 0, size);
            int w = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(4)), h = BinaryPrimitives.ReadInt32LittleEndian(buf.AsSpan(8));
            if (!sw.IsRunning) sw.Start();
            double wait = n++ * 1000.0 / 30 - sw.Elapsed.TotalMilliseconds;
            if (wait > 1) { if (stop.Token.WaitHandle.WaitOne((int)wait)) return; } else if (wait < -500) { sw.Restart(); n = 1; }   // (far behind: from here on)
            Show(buf.AsSpan(off, size - off), w, Math.Abs(h), w * 4, h > 0, (double)w / Math.Abs(h));
        }
    }

    // ---------------- Windows: Media Foundation's source reader, called by its place in the interface (no package for it)
    [DllImport("mfplat.dll")] static extern int MFStartup(uint version, uint flags);
    [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out nint attributes, uint size);
    [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out nint type);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string url, nint attributes, out nint reader);
    [DllImport("mfplat.dll")] static extern int MFCreateDXGIDeviceManager(out uint token, out nint manager);
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(nint adapter, int type, nint software, uint flags, nint levels, uint n, uint sdk, out nint device, nint level, nint context);
    [DllImport("ole32.dll")] static extern int CoInitializeEx(nint a, uint how);
    static readonly Guid Advanced = new("0f81da2c-b537-4672-a8b2-a681b17307a3"), Major = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Sub = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
        Video = new("73646976-0000-0010-8000-00aa00389b71"), Rgb32 = new("00000016-0000-0010-8000-00aa00389b71"), Size = new("1652c33d-d6b2-4012-b834-72030849a37d"),
        Stride = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"), Pixel = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"),
        Manager = new("ec822da2-e1e9-4b29-a0d8-563c719f5269"), Hardware = new("a634a91c-822b-41b9-a494-4de4643612b0"), Locked = new("9b7e4e00-342c-4106-a19f-4f2704f689f0");
    const uint FirstVideo = 0xFFFFFFFC, AllStreams = 0xFFFFFFFE;
    static void Ok(int hr, string what) { if (hr < 0) throw new Exception($"{what}: 0x{hr:X8}"); }
    static unsafe nint Fn(nint o, int i) => (*(nint**)o)[i];
    internal static unsafe void Free(ref nint o) { if (o != 0) { ((delegate* unmanaged<nint, uint>)Fn(o, 2))(o); o = 0; } }
    static unsafe ulong U64(nint a, Guid k, ulong none) { ulong v; return ((delegate* unmanaged<nint, Guid*, ulong*, int>)Fn(a, 8))(a, &k, &v) >= 0 ? v : none; }
    static unsafe void SetGuid(nint a, Guid k, Guid v) => Ok(((delegate* unmanaged<nint, Guid*, Guid*, int>)Fn(a, 24))(a, &k, &v), "type");

    // ---- the sound of a file, for VideoSound.cs
    static readonly Guid Audio = new("73647561-0000-0010-8000-00aa00389b71"), Pcm = new("00000001-0000-0010-8000-00aa00389b71"), Channels = new("37e48bf5-645e-4c5b-89de-ada9e29b696a"), PerSecond = new("5faeeae7-0290-4c31-9e8a-c534f68d9dba"), Bits = new("f2deb57f-40fa-4764-aa33-ed4f2d1ff669"),
        Align = new("322de230-9eeb-43bd-ab7a-ff412251541d"), BytesPerSecond = new("1aab75c8-cfef-451c-ab95-ac034b8e1731"), Solid = new("c9173739-5e56-461c-b713-46fb995cb95f");
    const uint FirstAudio = 0xFFFFFFFD;
    /// its sound as plain samples of two channels; 0: it has none
    internal static unsafe nint AudioReader(string file, int rate)
    {
        CoInitializeEx(0, 0); Ok(MFStartup(0x20070, 1), "Media Foundation"); nint rd = 0, want = 0; bool ok = false;
        try
        {
            Ok(MFCreateSourceReaderFromURL(file, 0, out rd), "open"); var select = (delegate* unmanaged<nint, uint, int, int>)Fn(rd, 4); select(rd, AllStreams, 0); if (select(rd, FirstAudio, 1) < 0) return 0;
            Ok(MFCreateMediaType(out want), "type"); SetGuid(want, Major, Audio); SetGuid(want, Sub, Pcm);
            void N(Guid k, int n) => Ok(((delegate* unmanaged<nint, Guid*, uint, int>)Fn(want, 21))(want, &k, (uint)n), "type"); N(Channels, 2); N(PerSecond, rate); N(Bits, 16); N(Align, 4); N(BytesPerSecond, rate * 4); N(Solid, 1);
            Ok(((delegate* unmanaged<nint, uint, uint*, nint, int>)Fn(rd, 7))(rd, FirstAudio, null, want), "no decoder for it"); ok = true; return rd;
        }
        finally { Free(ref want); if (!ok) Free(ref rd); }
    }
    internal static unsafe byte[]? AudioRead(nint rd, out bool end)
    {
        uint idx, flags; long ts; nint sample = 0, buf = 0;
        try
        {
            Ok(((delegate* unmanaged<nint, uint, uint, uint*, uint*, long*, nint*, int>)Fn(rd, 9))(rd, FirstAudio, 0, &idx, &flags, &ts, &sample), "read"); end = (flags & 2) != 0; if (sample == 0) return null;
            Ok(((delegate* unmanaged<nint, nint*, int>)Fn(sample, 41))(sample, &buf), "sound"); byte* p; uint max, len; Ok(((delegate* unmanaged<nint, byte**, uint*, uint*, int>)Fn(buf, 3))(buf, &p, &max, &len), "sound");
            try { return new ReadOnlySpan<byte>(p, (int)len).ToArray(); } finally { ((delegate* unmanaged<nint, int>)Fn(buf, 4))(buf); }
        }
        finally { Free(ref buf); Free(ref sample); }
    }
    internal static unsafe void Rewind(nint rd)
    {
        var zero = Guid.Empty; var pv = stackalloc byte[24]; new Span<byte>(pv, 24).Clear(); pv[0] = 20; Ok(((delegate* unmanaged<nint, Guid*, void*, int>)Fn(rd, 8))(rd, &zero, pv), "start again");
    }

    static bool noCard;   // no use of the graphics card here: the processor from then on (a file it can't do is only that file's trouble)
    void Mf()
    {
        if (!noCard) try { Mf(true); return; } catch (Exception e) { if (stop.IsCancellationRequested) return; noCard = e.Message.StartsWith("graphics card"); Ui.Log("video: not by the graphics card: " + e.Message); }
        Mf(false);
    }
    /// the graphics card's decoder for the reader (a 1080p clip took more than a whole processor core without it)
    static unsafe void Card(nint at, out nint device, out nint manager)
    {
        manager = 0; Ok(D3D11CreateDevice(0, 1, 0, 0x820, 0, 0, 7, out device, 0, 0), "graphics card");   // (video and BGRA)
        var lk = Locked; nint m; if (((delegate* unmanaged<nint, Guid*, nint*, int>)Fn(device, 0))(device, &lk, &m) >= 0) { ((delegate* unmanaged<nint, int, int>)Fn(m, 5))(m, 1); Free(ref m); }   // (used from its threads)
        Ok(MFCreateDXGIDeviceManager(out uint token, out manager), "graphics card"); Ok(((delegate* unmanaged<nint, nint, uint, int>)Fn(manager, 7))(manager, device, token), "graphics card");
        var k = Manager; Ok(((delegate* unmanaged<nint, Guid*, nint, int>)Fn(at, 27))(at, &k, manager), "graphics card");
        k = Hardware; Ok(((delegate* unmanaged<nint, Guid*, uint, int>)Fn(at, 21))(at, &k, 1), "graphics card");
    }
    unsafe void Mf(bool card)
    {
        CoInitializeEx(0, 0); Ok(MFStartup(0x20070, 1), "Media Foundation");
        nint at = 0, rd = 0, native = 0, want = 0, cur = 0, dev = 0, man = 0;
        try
        {
            Ok(MFCreateAttributes(out at, 3), "attributes"); var adv = Advanced; Ok(((delegate* unmanaged<nint, Guid*, uint, int>)Fn(at, 21))(at, &adv, 1), "attributes");
            if (card) Card(at, out dev, out man);
            Ok(MFCreateSourceReaderFromURL(file, at, out rd), "open");
            var select = (delegate* unmanaged<nint, uint, int, int>)Fn(rd, 4); select(rd, AllStreams, 0); Ok(select(rd, FirstVideo, 1), "no picture in it");
            Ok(((delegate* unmanaged<nint, uint, uint, nint*, int>)Fn(rd, 5))(rd, FirstVideo, 0, &native), "type");
            ulong sz = U64(native, Size, 0), par = U64(native, Pixel, 1UL << 32 | 1); int w = (int)(sz >> 32), h = (int)(sz & 0xFFFFFFFF); if (w < 2 || h < 2) throw new Exception("no size");
            // (pixels that are not square: asked for as square ones. Left as it is, the decoder keeps the size and puts black at the sides)
            double shape = (double)w / h * Math.Max(1, (int)(par >> 32)) / Math.Max(1, (int)(par & 0xFFFFFFFF)); int ow = Math.Min(MaxW, (int)Math.Round(h * shape / 2) * 2), oh = ow < MaxW ? h : (int)Math.Round(ow / shape / 2) * 2;
            Ok(MFCreateMediaType(out want), "type"); SetGuid(want, Major, Video); SetGuid(want, Sub, Rgb32);
            if (ow != w || oh != h) { w = ow; h = oh; var k = Size; Ok(((delegate* unmanaged<nint, Guid*, ulong, int>)Fn(want, 22))(want, &k, (ulong)w << 32 | (uint)h), "size"); }
            Ok(((delegate* unmanaged<nint, uint, uint*, nint, int>)Fn(rd, 7))(rd, FirstVideo, null, want), "no decoder for it");
            var read = (delegate* unmanaged<nint, uint, uint, uint*, uint*, long*, nint*, int>)Fn(rd, 9);
            var sw = new Stopwatch(); long start = 0, shown = long.MinValue; int stride = 0; bool any = false;
            void Shape()   // (the size as decoded: a video's own can be another one than its file says)
            {
                Free(ref cur); nint c; Ok(((delegate* unmanaged<nint, uint, nint*, int>)Fn(rd, 6))(rd, FirstVideo, &c), "type"); cur = c;
                ulong s = U64(cur, Size, 0); w = (int)(s >> 32); h = (int)(s & 0xFFFFFFFF); var k = VideoPlayer.Stride; uint v;
                stride = ((delegate* unmanaged<nint, Guid*, uint*, int>)Fn(cur, 7))(cur, &k, &v) >= 0 ? (int)v : w * 4;
            }
            Shape();
            while (!stop.IsCancellationRequested)
            {
                uint idx, flags; long ts; nint sample = 0, buf = 0;
                try
                {
                    Ok(read(rd, FirstVideo, 0, &idx, &flags, &ts, &sample), "read");
                    if ((flags & 0x20) != 0) Shape();   // (current media type changed)
                    if ((flags & 2) != 0)   // the end: from the start again
                    {
                        if (!any) throw new Exception("no picture in it");
                        if (stop.Token.WaitHandle.WaitOne(33)) return;   // (the last picture's own time; a file of one picture does not go round without a rest)
                        var zero = Guid.Empty; var pv = stackalloc byte[24]; new Span<byte>(pv, 24).Clear(); pv[0] = 20;   // (VT_I8, 0)
                        Ok(((delegate* unmanaged<nint, Guid*, void*, int>)Fn(rd, 8))(rd, &zero, pv), "start again"); sound?.Round(); sw.Reset(); shown = long.MinValue; continue;
                    }
                    if (sample == 0) continue;
                    if (!sw.IsRunning) { sw.Restart(); start = ts; }
                    double due = (ts - start) / 10000.0, wait = due - sw.Elapsed.TotalMilliseconds;
                    if (shown != long.MinValue && (ts - shown < 280000 || wait < -120)) { if (wait < -1000) { sw.Reset(); } continue; }   // (over 30 a second, or late: not drawn)
                    if (wait > 1 && stop.Token.WaitHandle.WaitOne((int)Math.Min(wait, 2000))) return;
                    Ok(((delegate* unmanaged<nint, nint*, int>)Fn(sample, 41))(sample, &buf), "picture"); byte* px; uint max, len;
                    Ok(((delegate* unmanaged<nint, byte**, uint*, uint*, int>)Fn(buf, 3))(buf, &px, &max, &len), "picture");
                    try { int st = Math.Abs(stride); if (len < (uint)(st * (h - 1) + w * 4)) throw new Exception("a short picture"); Show(new ReadOnlySpan<byte>(px, (int)len), w, h, st, stride < 0, shape); }
                    finally { ((delegate* unmanaged<nint, int>)Fn(buf, 4))(buf); }
                    shown = ts; any = true;
                }
                finally { Free(ref buf); Free(ref sample); }
            }
        }
        finally { Free(ref cur); Free(ref want); Free(ref native); Free(ref rd); Free(ref at); Free(ref man); Free(ref dev); }
    }
}
