// The packed formats the emulators read themselves and that need no tool of their own (Shrink.cs uses them), Windows and Linux the same:
//   ZArchive  .wua (Cemu, a Wii U game's folder) and .zar (Xenia, an Xbox 360 disc's files): github.com/Exzap/ZArchive (MIT No Attribution)
//   Z3DS      .zcci / .zcxi (Azahar, a 3DS game): Azahar's own "Compress ROM" (src/common/file_derived.h), zstd in pieces of 256 KB with their table at the end
//   XDisc     an Xbox / Xbox 360 disc's files, read out of its .iso
//   CdiDisc   the tracks of a DiscJuggler .cdi (Dreamcast), as Flycast reads them; chdman does not know .cdi
// Everything written here is read back and compared before the game's own file is let go (Shrink.cs).
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace OasisPlay.Setup;

/// pieces packed side by side and written in order; Done(bytes in) as they go
static class Pieces
{
    public static int Threads => Math.Max(1, Environment.ProcessorCount - 2);
    public static void Run(Func<byte[]?> next, Func<byte[], byte[]> pack, Action<byte[], byte[]> write, CancellationToken stop)
    {
        int n = Threads * 4;
        while (true)
        {
            var l = new List<byte[]>(n); while (l.Count < n && next() is { } b) l.Add(b); if (l.Count == 0) return;
            var o = new byte[l.Count][];
            try { Parallel.For(0, l.Count, new ParallelOptions { MaxDegreeOfParallelism = Threads, CancellationToken = stop }, i => o[i] = pack(l[i])); } catch (AggregateException x) { throw x.InnerExceptions[0]; }
            for (int i = 0; i < l.Count; i++) write(l[i], o[i]);
        }
    }
    public static byte[] Zstd(byte[] b, int level) { using var c = new ZstdSharp.Compressor(level); return c.Wrap(b).ToArray(); }
    public static byte[] Unzstd(byte[] b, int size) { using var d = new ZstdSharp.Decompressor(); var o = new byte[size]; if (d.Unwrap(b, o, 0) != size) throw new InvalidDataException("a damaged piece"); return o; }
    public static int Fill(Stream s, byte[] b) { int n = 0; while (n < b.Length) { int k = s.Read(b, n, b.Length - n); if (k == 0) break; n += k; } return n; }
}

/// one file going into an archive: its path in there ("code/x.rpx"), its size, and how it is read
sealed record PackFile(string Path, long Size, Func<Stream> Open);

static class ZArchive
{
    const int Block = 64 << 10; const uint Magic = 0x169f52d6, Version = 0x61bf3a01;
    sealed class Node { public string Name = ""; public byte[] Raw = Array.Empty<byte>(); public bool File; public long At, Size; public readonly List<Node> Subs = new(); public uint First, NameAt; }

    static byte Low(byte c) => c is >= (byte)'A' and <= (byte)'Z' ? (byte)(c + 32) : c;
    static int Order(Node a, Node b)
    {
        for (int i = 0; i < Math.Min(a.Raw.Length, b.Raw.Length); i++) { int d = Low(a.Raw[i]) - Low(b.Raw[i]); if (d != 0) return d; }
        return a.Raw.Length - b.Raw.Length;
    }

    public static void Write(string to, IReadOnlyList<PackFile> files, Action<long> done, CancellationToken stop)
    {
        var root = new Node(); long at = 0;
        foreach (var f in files)
        {
            var d = root; var parts = f.Path.Split('/');
            foreach (var p in parts[..^1]) { var s = d.Subs.FirstOrDefault(x => !x.File && x.Name.Equals(p, StringComparison.OrdinalIgnoreCase)); if (s == null) d.Subs.Add(s = new Node { Name = p, Raw = Encoding.UTF8.GetBytes(p) }); d = s; }
            if (d.Subs.Any(x => x.Name.Equals(parts[^1], StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException("two files of the same name: " + f.Path);
            d.Subs.Add(new Node { Name = parts[^1], Raw = Encoding.UTF8.GetBytes(parts[^1]), File = true, At = at, Size = f.Size }); at += f.Size;
        }
        using var o = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20); using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); long pos = 0, fed = 0;
        void Out(ReadOnlySpan<byte> b) { o.Write(b); sha.AppendData(b); pos += b.Length; }
        void U32(uint v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32BigEndian(b, v); Out(b); }

        // the files one after another, cut in blocks of 64 KB, each packed on its own (or as it is, when packing does not help)
        var recs = new List<(long at, ushort[] size)>(); int fi = 0; Stream? cur = null; long left = 0;
        byte[]? Next()
        {
            var b = new byte[Block]; int n = 0;
            while (n < Block)
            {
                if (cur == null) { if (fi >= files.Count) break; cur = files[fi].Open(); left = files[fi].Size; fi++; }
                if (left == 0) { cur.Dispose(); cur = null; continue; }
                int k = cur.Read(b, n, (int)Math.Min(left, Block - n)); if (k <= 0) throw new EndOfStreamException("the game's file ended too early: " + files[fi - 1].Path); n += k; left -= k;
            }
            fed += n; return n == 0 ? null : b;   // (the last block: zeros after its end)
        }
        int no = 0;
        try
        {
            Pieces.Run(Next, b => { var z = Pieces.Zstd(b, 6); return z.Length >= Block ? b : z; }, (_, z) =>
            {
                if (no % 16 == 0) recs.Add((pos, new ushort[16])); recs[^1].size[no % 16] = (ushort)(z.Length - 1); no++; Out(z); done(Math.Min(fed, (long)no * Block));
            }, stop);
        }
        finally { cur?.Dispose(); }
        long dataEnd = pos; while (pos % 8 != 0) Out(new byte[1]);
        long recAt = pos; var rb = new byte[40];
        foreach (var (a, sz) in recs) { BinaryPrimitives.WriteInt64BigEndian(rb, a); for (int i = 0; i < 16; i++) BinaryPrimitives.WriteUInt16BigEndian(rb.AsSpan(8 + i * 2), sz[i]); Out(rb); }
        long nameAt = pos; var names = new Dictionary<string, uint>(StringComparer.Ordinal); var ordered = new List<Node>(); var q = new Queue<Node>(); q.Enqueue(root); uint idx = 1;
        while (q.Count > 0) { var d = q.Dequeue(); ordered.Add(d); if (d.File) continue; d.Subs.Sort(Order); d.First = idx; idx += (uint)d.Subs.Count; foreach (var s in d.Subs) q.Enqueue(s); }
        foreach (var d in ordered.Skip(1))
        {
            if (names.TryGetValue(d.Name, out d.NameAt)) continue;
            d.NameAt = names[d.Name] = (uint)(pos - nameAt); int l = d.Raw.Length; if (l > 0x7FFF) throw new InvalidDataException("a file name too long");
            if (l >= 0x80) Out(new[] { (byte)(l & 0x7F | 0x80), (byte)(l >> 7) }); else Out(new[] { (byte)l }); Out(d.Raw);
        }
        long treeAt = pos;
        foreach (var d in ordered)
        {
            U32((d.File ? 0x80000000u : 0) | (d == root ? 0x7FFFFFFF : d.NameAt));
            if (d.File) { U32((uint)d.At); U32((uint)d.Size); U32((uint)(d.Size >> 32) << 16 | (uint)(d.At >> 32) & 0xFFFF); }
            else { U32(d.First); U32((uint)d.Subs.Count); U32(0); }
        }
        long end = pos; var ft = new byte[144]; int w = 0;
        foreach (var v in new[] { 0, dataEnd, recAt, nameAt - recAt, nameAt, treeAt - nameAt, treeAt, end - treeAt, end, 0, end, 0 }) { BinaryPrimitives.WriteInt64BigEndian(ft.AsSpan(w), v); w += 8; }
        BinaryPrimitives.WriteInt64BigEndian(ft.AsSpan(128), end + 144); BinaryPrimitives.WriteUInt32BigEndian(ft.AsSpan(136), Version); BinaryPrimitives.WriteUInt32BigEndian(ft.AsSpan(140), Magic);
        sha.AppendData(ft); sha.GetHashAndReset().CopyTo(ft, 96); o.Write(ft); o.Flush(true);
    }

    /// reading one: its files, any part of them
    public sealed class Reader : IDisposable
    {
        readonly FileStream f; readonly long[] at; readonly int[] len; public readonly Dictionary<string, (long at, long size)> Files = new(StringComparer.OrdinalIgnoreCase);
        public Reader(string file)
        {
            f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
            if (f.Length < 144) throw new InvalidDataException("not a ZArchive"); var ft = Part(f.Length - 144, 144);
            if (BinaryPrimitives.ReadUInt32BigEndian(ft.AsSpan(140)) != Magic || BinaryPrimitives.ReadInt64BigEndian(ft.AsSpan(128)) != f.Length) throw new InvalidDataException("not a ZArchive");
            long V(int i) => BinaryPrimitives.ReadInt64BigEndian(ft.AsSpan(i * 8));
            byte[] Sec(int i) { long n = V(i * 2 + 1); if (n < 0 || n > 1 << 30 || V(i * 2) < 0 || V(i * 2) + n > f.Length) throw new InvalidDataException("a broken ZArchive"); return Part(V(i * 2), (int)n); }
            var r = Sec(1); int c = r.Length / 40 * 16; at = new long[c]; len = new int[c];
            for (int i = 0; i < c; i++) { if (i % 16 == 0) at[i] = BinaryPrimitives.ReadInt64BigEndian(r.AsSpan(i / 16 * 40)); else at[i] = at[i - 1] + len[i - 1]; len[i] = BinaryPrimitives.ReadUInt16BigEndian(r.AsSpan(i / 16 * 40 + 8 + i % 16 * 2)) + 1; }
            var nm = Sec(2); var tr = Sec(3); uint T(int n, int k) => BinaryPrimitives.ReadUInt32BigEndian(tr.AsSpan(n * 16 + k * 4));
            string Name(int n) { int p = (int)(T(n, 0) & 0x7FFFFFFF), l = nm[p++]; if (l >= 0x80) l = l & 0x7F | nm[p++] << 7; return Encoding.UTF8.GetString(nm, p, l); }
            void Walk(int n, string pre, int deep)
            {
                if (deep > 64) throw new InvalidDataException("a broken ZArchive");
                for (int i = (int)T(n, 1), e = i + (int)T(n, 2); i < e; i++)
                {
                    if ((T(i, 0) & 0x80000000) == 0) { Walk(i, pre + Name(i) + "/", deep + 1); continue; }
                    uint hi = T(i, 3); Files[pre + Name(i)] = (T(i, 1) | (long)(hi & 0xFFFF) << 32, T(i, 2) | (long)(hi & 0xFFFF0000) << 16);
                }
            }
            Walk(0, "", 0);
        }
        byte[] Part(long p, int n) { var b = new byte[n]; lock (f) { f.Position = p; f.ReadExactly(b); } return b; }
        byte[] BlockOf(long i) { var b = Part(at[i], len[i]); return b.Length == Block ? b : Pieces.Unzstd(b, Block); }
        /// a file's bytes in order
        public void Read(string name, Action<byte[], int, int> take, CancellationToken stop = default)
        {
            var (p, size) = Files[name]; long end = p + size, b0 = p / Block; if (size == 0) return;
            for (long b = b0; b * Block < end;)
            {
                int n = (int)Math.Min(Pieces.Threads * 4, (end - b * Block + Block - 1) / Block); var got = new byte[n][]; long s = b;
                try { Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Pieces.Threads, CancellationToken = stop }, i => got[i] = BlockOf(s + i)); } catch (AggregateException x) { throw x.InnerExceptions[0]; }
                foreach (var g in got) { long g0 = b * Block; int from = (int)Math.Max(0, p - g0), to = (int)Math.Min(Block, end - g0); take(g, from, to - from); b++; }
            }
        }
        /// a Wii U game's meta.xml (a .wua has each title in a folder of its own: the game's is 00050000…)
        public static string? WiiUMeta(string file)
        {
            try { using var z = new Reader(file); return z.Files.Keys.Where(k => k.EndsWith("/meta/meta.xml", StringComparison.OrdinalIgnoreCase)).OrderBy(k => !k.StartsWith("00050000")).FirstOrDefault() is { } k ? Encoding.UTF8.GetString(z.All(k)) : null; }
            catch (Exception e) { Ui.Log("wua: " + e.Message); return null; }
        }
        public byte[] All(string name) { var ms = new MemoryStream(); Read(name, (b, i, n) => ms.Write(b, i, n)); return ms.ToArray(); }
        public void Dispose() => f.Dispose();
    }
}

static class Z3ds
{
    const int Frame = 256 << 10;
    /// a 3DS game not packed yet and not locked by its console's keys (those do not get smaller, and the emulator does not open them): "NCSD" / "NCCH", or null
    public static string? Kind(string file)
    {
        try
        {
            using var f = File.OpenRead(file); var h = new byte[0x200]; f.ReadExactly(h); var m = Encoding.ASCII.GetString(h, 0x100, 4); if (m == "NCCH") return (h[0x18F] & 4) != 0 ? m : null;
            if (m != "NCSD") return null; f.Position = BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(0x120)) * 0x200L; f.ReadExactly(h); return Encoding.ASCII.GetString(h, 0x100, 4) == "NCCH" && (h[0x18F] & 4) != 0 ? m : null;
        }
        catch { return null; }
    }
    public static void Write(string from, string to, string kind, Action<long> done, CancellationToken stop)
    {
        using var s = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20); using var o = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
        // what Azahar writes about it: a list of names and values, padded to 16
        var meta = new MemoryStream(); meta.WriteByte(1);
        foreach (var (k, v) in new[] { ("compressor", "Oasis Play"), ("maxframesize", Frame.ToString()) }) { meta.Write(new byte[] { 1, (byte)k.Length, (byte)v.Length, 0 }); meta.Write(Encoding.ASCII.GetBytes(k + v)); }
        meta.Write(new byte[4]); while (meta.Length % 16 != 0) meta.WriteByte(0);
        o.Write(new byte[0x20]); o.Write(meta.ToArray()); long start = o.Position, read = 0; var table = new List<(int z, int n)>();
        Pieces.Run(() => { var b = new byte[(int)Math.Min(Frame, s.Length - s.Position)]; if (b.Length == 0) return null; s.ReadExactly(b); return b; }, b => Pieces.Zstd(b, 3),
            (b, z) => { o.Write(z); table.Add((z.Length, b.Length)); done(read += b.Length); }, stop);
        // zstd's seekable format: the pieces' sizes in a frame that a plain zstd skips
        var t = new byte[8 + table.Count * 8 + 9]; BinaryPrimitives.WriteUInt32LittleEndian(t, 0x184D2A5E); BinaryPrimitives.WriteInt32LittleEndian(t.AsSpan(4), t.Length - 8);
        for (int i = 0; i < table.Count; i++) { BinaryPrimitives.WriteInt32LittleEndian(t.AsSpan(8 + i * 8), table[i].z); BinaryPrimitives.WriteInt32LittleEndian(t.AsSpan(12 + i * 8), table[i].n); }
        BinaryPrimitives.WriteInt32LittleEndian(t.AsSpan(t.Length - 9), table.Count); BinaryPrimitives.WriteUInt32LittleEndian(t.AsSpan(t.Length - 4), 0x8F92EAB1); o.Write(t);
        var h = new byte[0x20]; Encoding.ASCII.GetBytes("Z3DS" + kind).CopyTo(h, 0); h[8] = 1; h[10] = 0x20; BinaryPrimitives.WriteInt32LittleEndian(h.AsSpan(12), (int)meta.Length);
        BinaryPrimitives.WriteInt64LittleEndian(h.AsSpan(16), o.Position - start); BinaryPrimitives.WriteInt64LittleEndian(h.AsSpan(24), s.Length); o.Position = 0; o.Write(h); o.Flush(true);
    }
    /// the first n bytes of a 3DS game's file as they are unpacked, whichever of the two kinds it is
    public static byte[] Head(string file, int n)
    {
        using var f = File.OpenRead(file); var h = new byte[0x20]; f.ReadExactly(h);
        if (Encoding.ASCII.GetString(h, 0, 4) == "Z3DS") { f.Position = 0x20 + BinaryPrimitives.ReadInt32LittleEndian(h.AsSpan(12)); using var z = new ZstdSharp.DecompressionStream(f); var o = new byte[n]; z.ReadExactly(o); return o; }
        f.Position = 0; var b = new byte[n]; f.ReadExactly(b); return b;
    }
    public static void Read(string file, Action<byte[], int, int> take, CancellationToken stop)
    {
        using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20); var h = new byte[0x20]; f.ReadExactly(h); if (Encoding.ASCII.GetString(h, 0, 4) != "Z3DS") throw new InvalidDataException("not a packed 3DS game");
        long at = 0x20 + BinaryPrimitives.ReadInt32LittleEndian(h.AsSpan(12)); var e = new byte[9]; f.Position = f.Length - 9; f.ReadExactly(e); int n = BinaryPrimitives.ReadInt32LittleEndian(e); var t = new byte[n * 8]; f.Position = f.Length - 9 - t.Length; f.ReadExactly(t);
        f.Position = at; int i = 0; var sizes = new Queue<int>();
        Pieces.Run(() => { stop.ThrowIfCancellationRequested(); if (i >= n) return null; var b = new byte[BinaryPrimitives.ReadInt32LittleEndian(t.AsSpan(i * 8)) + 4]; f.ReadExactly(b, 4, b.Length - 4); t.AsSpan(i * 8 + 4, 4).CopyTo(b); i++; return b; },
            b => Pieces.Unzstd(b[4..], BinaryPrimitives.ReadInt32LittleEndian(b)), (_, d) => take(d, 0, d.Length), stop);
    }
}

/// a part of a file as a stream of its own
sealed class PartStream : Stream
{
    readonly FileStream f; readonly long at, len; long pos;
    public PartStream(string file, long at, long len) { f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20); this.at = at; this.len = len; f.Position = at; }
    public override int Read(byte[] b, int o, int n) { n = (int)Math.Min(n, len - pos); if (n <= 0) return 0; n = f.Read(b, o, n); pos += n; return n; }
    public override bool CanRead => true; public override bool CanSeek => true; public override bool CanWrite => false; public override long Length => len;
    public override long Position { get => pos; set { pos = value; f.Position = at + value; } }
    public override long Seek(long o, SeekOrigin w) => Position = w == SeekOrigin.Begin ? o : w == SeekOrigin.Current ? pos + o : len + o;
    public override void Flush() { } public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int n) => throw new NotSupportedException();
    protected override void Dispose(bool d) { if (d) f.Dispose(); base.Dispose(d); }
}

static class XDisc
{
    static readonly byte[] Mark = Encoding.ASCII.GetBytes("MICROSOFT*XBOX*MEDIA");
    /// where the game's part starts: at once (a disc already cut), or after the film part of a whole disc (Xbox, then the kinds of Xbox 360 discs)
    static readonly long[] Starts = { 0, 0x18300000, 0x0FD90000, 0x02080000, 0x89D80000 };
    /// the disc's files, in the order they lie on it; null: not such a disc
    public static List<PackFile>? Files(string iso)
    {
        using var f = new FileStream(iso, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16); byte[] Get(long p, int n) { var b = new byte[n]; f.Position = p; f.ReadExactly(b); return b; }
        foreach (var s in Starts)
        {
            if (s + 0x10800 > f.Length) continue; var v = Get(s + 0x10000, 0x20); if (!v.AsSpan(0, 20).SequenceEqual(Mark)) continue;
            var l = new List<(long at, PackFile f)>(); int seen = 0;
            void Dir(long sector, int size, string pre, int deep)
            {
                if (size == 0) return; if (deep > 40 || size > 16 << 20) throw new InvalidDataException("a broken disc"); var d = Get(s + sector * 2048, size); var todo = new Stack<int>(); todo.Push(0); var been = new HashSet<int>();
                while (todo.Count > 0)
                {
                    int o = todo.Pop(); if (!been.Add(o) || o + 14 > d.Length) continue; if (++seen > 200000) throw new InvalidDataException("a broken disc");
                    ushort left = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(o)), right = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(o + 2)); if (left == 0xFFFF && right == 0xFFFF) continue;   // (filled up)
                    long sec = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(o + 4)), len = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(o + 8)); int nl = d[o + 13]; if (o + 14 + nl > d.Length) throw new InvalidDataException("a broken disc");
                    var name = Encoding.Latin1.GetString(d, o + 14, nl); if (name.Contains('/') || name.Contains('\\')) throw new InvalidDataException("a broken disc");
                    if ((d[o + 12] & 0x10) != 0) Dir(sec, (int)len, pre + name + "/", deep + 1);
                    else { long at = s + sec * 2048; if (at + len > f.Length) throw new InvalidDataException("the disc is cut short"); l.Add((at, new(pre + name, len, () => new PartStream(iso, at, len)))); }
                    if (left != 0) todo.Push(left * 4); if (right != 0) todo.Push(right * 4);
                }
            }
            Dir(BinaryPrimitives.ReadUInt32LittleEndian(v.AsSpan(20)), BinaryPrimitives.ReadInt32LittleEndian(v.AsSpan(24)), "", 0);
            return l.OrderBy(x => x.at).Select(x => x.f).ToList();
        }
        return null;
    }
}

static class CdiDisc
{
    public sealed record Track(int Session, int Mode, int Sector, long At, long Frames, long Fad);
    /// the disc's tracks; null: a kind of .cdi not known here
    public static List<Track>? Tracks(string cdi)
    {
        try
        {
            using var f = File.OpenRead(cdi); using var r = new BinaryReader(f); f.Position = f.Length - 8; uint ver = r.ReadUInt32(), off = r.ReadUInt32(); if (ver is not (0x80000004 or 0x80000005 or 0x80000006)) return null;
            f.Position = ver == 0x80000006 ? f.Length - off : off; var l = new List<Track>(); long pos = 0; int ns = r.ReadUInt16();
            var mark = new byte[] { 0, 0, 1, 0, 0, 0, 255, 255, 255, 255 };
            for (int s = 1; s <= ns; s++)
            {
                for (int n = r.ReadUInt16(); n > 0; n--)
                {
                    if (r.ReadUInt32() != 0) f.Position += 8; for (int k = 0; k < 2; k++) if (!r.ReadBytes(10).AsSpan().SequenceEqual(mark)) return null;
                    f.Position += 4; int nl = r.ReadByte(); f.Position += nl + 19; if (r.ReadUInt32() == 0x80000000) f.Position += 8; f.Position += 2;
                    long pre = r.ReadUInt32(), len = r.ReadUInt32(); f.Position += 6; int mode = r.ReadInt32(); f.Position += 12; long lba = r.ReadUInt32(), total = r.ReadUInt32(); f.Position += 16;
                    int size = r.ReadInt32() switch { 0 => 2048, 1 => 2336, 2 => 2352, _ => 0 }; if (size == 0 || total < pre + len || mode is < 0 or > 2) return null;
                    l.Add(new(s, mode, size, pos + pre * size, len, lba + pre)); pos += total * size; f.Position += 29;
                    if (ver != 0x80000004) { f.Position += 5; if (r.ReadUInt32() == 0xFFFFFFFF) f.Position += 78; }
                }
                f.Position += 12; if (ver != 0x80000004) f.Position++;
            }
            // Flycast puts the tracks of a .chd one after another, the last one alone after the gap between two sessions: only a disc that is so on its own
            if (l.Count < 2 || l[^1].Session < 2 || l.Take(l.Count - 1).Any(t => t.Session != 1)) return null; long fad = 150;
            for (int i = 0; i < l.Count; i++) { if (i == l.Count - 1) fad += 11400; if (l[i].Fad != fad) return null; fad += l[i].Frames; }
            return l;
        }
        catch (Exception e) { Ui.Log("cdi: " + e.Message); return null; }
    }
}
