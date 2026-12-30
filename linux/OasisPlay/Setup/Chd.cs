// Reading .chd games (compressed discs, version 5: what chdman makes since 2012) without chdman, on Windows and Linux: for GameCheck.
// The format is MAME's (chd.cpp, chdcodec.cpp, chdcd.cpp; BSD-3-Clause): a map says where each piece ("hunk") is and how it is packed.
// Each piece has its own CRC-16, checked here, so what comes out is what went in or an error
// (NotSupportedException: a kind of .chd not read here; InvalidDataException / EndOfStreamException: the file is damaged or cut short).
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public sealed class Chd : IDisposable
{
    const int FrameData = 2352, FrameSub = 96, Frame = FrameData + FrameSub;
    readonly Microsoft.Win32.SafeHandles.SafeFileHandle f;
    readonly string[] codecs = new string[4];
    readonly long mapAt, metaAt;
    readonly (byte type, int len, long at, ushort crc)[] map;
    public readonly long Size; public readonly int HunkBytes; public readonly int Hunks;
    /// the first track of a CD: its bytes for each sector (as in a .bin / .iso), how many sectors, sound (its samples are the other way round here)
    readonly int trackSector; readonly long trackFrames; readonly bool trackSound; readonly bool cd;
    readonly List<(string type, long frames, long pad)> tracks = new();
    static int SectorOf(string type) => type switch { "MODE1" or "MODE1/2048" or "MODE2_FORM1" or "MODE2/2048" => 2048, "MODE2" or "MODE2/2336" or "MODE2_FORM_MIX" => 2336, "MODE2_FORM2" or "MODE2/2324" => 2324, _ => 2352 };
    /// what the game's own file was: a DVD's .iso, or the first track of a CD
    public long FirstTrackSize => cd ? trackFrames * trackSector : Size;

    public Chd(string file)
    {
        f = File.OpenHandle(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        var h = Read(0, 124);
        if (Encoding.ASCII.GetString(h, 0, 8) != "MComprHD") throw new NotSupportedException("not a .chd file");
        int ver = (int)U32(h, 12); if (ver != 5) throw new NotSupportedException($"an old .chd (version {ver})");
        for (int i = 0; i < 4; i++) codecs[i] = U32(h, 16 + i * 4) == 0 ? "" : Encoding.ASCII.GetString(h, 16 + i * 4, 4);
        Size = (long)BinaryPrimitives.ReadUInt64BigEndian(h.AsSpan(32)); mapAt = (long)BinaryPrimitives.ReadUInt64BigEndian(h.AsSpan(40)); metaAt = (long)BinaryPrimitives.ReadUInt64BigEndian(h.AsSpan(48));
        HunkBytes = (int)U32(h, 56); if (HunkBytes <= 0 || HunkBytes > 64 << 20 || Size <= 0) throw new InvalidDataException("a broken .chd header");
        if (h.AsSpan(104, 20).IndexOfAnyExcept((byte)0) >= 0) throw new NotSupportedException("this .chd needs another one (its parent)");
        Hunks = checked((int)((Size + HunkBytes - 1) / HunkBytes));
        map = codecs[0] == "" ? PlainMap() : PackedMap();
        // the CD's tracks are in the metadata: "TRACK:1 TYPE:MODE2_RAW SUBTYPE:NONE FRAMES:229201 ..." (a DVD has none)
        for (long at = metaAt; at != 0;)
        {
            var m = Read(at, 16); var tag = Encoding.ASCII.GetString(m, 0, 4); int len = (int)(U32(m, 4) & 0xFFFFFF);
            if (tag is "CHTR" or "CHT2" or "CHGT" or "CHGD")
            {
                var s = Encoding.ASCII.GetString(Read(at + 16, len)); var t = Regex.Match(s, @"TRACK:(\d+) TYPE:(\S+) .*?FRAMES:(\d+)"); var pad = Regex.Match(s, @"PAD:(\d+)");
                if (t.Success) tracks.Add((t.Groups[2].Value, long.Parse(t.Groups[3].Value), pad.Success ? long.Parse(pad.Groups[1].Value) : 0));
                if (t.Success && t.Groups[1].Value == "1")
                {
                    cd = true; trackFrames = long.Parse(t.Groups[3].Value) - (pad.Success ? long.Parse(pad.Groups[1].Value) : 0); trackSound = t.Groups[2].Value == "AUDIO";
                    trackSector = SectorOf(t.Groups[2].Value);
                }
            }
            at = (long)BinaryPrimitives.ReadUInt64BigEndian(m.AsSpan(8));
        }
        if (cd && HunkBytes % Frame != 0) throw new NotSupportedException("a CD .chd of an unknown shape");
    }
    public void Dispose() => f.Dispose();
    public bool IsCd => cd;

    /// the first track (or the whole DVD) in order, piece by piece; the pieces are unpacked side by side
    public void FirstTrack(Action<byte[], int> take, CancellationToken stop = default)
    {
        long left = FirstTrackSize; int per = Math.Clamp(Environment.ProcessorCount, 1, 16) * Math.Max(1, (256 << 10) / HunkBytes);
        for (int start = 0; left > 0 && start < Hunks; start += per)
        {
            int n = Math.Min(per, Hunks - start); var got = new byte[n][];
            try { Parallel.For(0, n, new ParallelOptions { CancellationToken = stop }, i => got[i] = Hunk(start + i)); }
            catch (AggregateException x) { throw x.InnerExceptions[0]; }
            foreach (var b in got)
            {
                if (left <= 0) break;
                if (!cd) { int k = (int)Math.Min(left, b.Length); take(b, k); left -= k; continue; }
                var o = new byte[b.Length / Frame * trackSector]; for (int i = 0; i < b.Length / Frame; i++) Buffer.BlockCopy(b, i * Frame, o, i * trackSector, trackSector);
                if (trackSound) for (int i = 0; i + 1 < o.Length; i += 2) (o[i], o[i + 1]) = (o[i + 1], o[i]);
                int c = (int)Math.Min(left, o.Length); take(o, c); left -= c;
            }
        }
        if (left > 0) throw new InvalidDataException("the .chd ends too early");
    }

    /// everything in it, in order, as it was in the game's own files: every track's sectors one after another (sound the way a .bin has it),
    /// or the whole DVD. (Shrink.cs: compared with the game's own files before those go.)
    public void Everything(Action<byte[], int> take, CancellationToken stop = default)
    {
        if (!cd) { FirstTrack(take, stop); return; }
        int per = HunkBytes / Frame, batch = Math.Clamp(Environment.ProcessorCount, 1, 16) * 8, first = -1; var got = Array.Empty<byte[]>(); long at = 0;
        foreach (var (type, frames, pad) in tracks)
        {
            int size = SectorOf(type); bool sound = type == "AUDIO"; var o = new byte[size * 64]; int n = 0;
            for (long i = 0; i < frames - pad; i++)
            {
                int hunk = (int)((at + i) / per);
                if (first < 0 || hunk < first || hunk >= first + got.Length)
                {
                    first = hunk; got = new byte[Math.Min(batch, Hunks - hunk)][]; if (got.Length <= 0) throw new InvalidDataException("the .chd ends too early");
                    try { Parallel.For(0, got.Length, new ParallelOptions { CancellationToken = stop }, k => got[k] = Hunk(first + k)); } catch (AggregateException x) { throw x.InnerExceptions[0]; }
                }
                Buffer.BlockCopy(got[hunk - first], (int)((at + i) % per) * Frame, o, n, size); n += size;
                if (n == o.Length || i == frames - pad - 1) { if (sound) for (int k = 0; k + 1 < n; k += 2) (o[k], o[k + 1]) = (o[k + 1], o[k]); take(o, n); n = 0; }
            }
            at += (frames + 3) / 4 * 4;   // (each track fills up to four sectors)
        }
    }

    /// one sector of a disc of 2048-byte sectors (a DVD's or a PSP's)
    public byte[] Sector(int no)
    {
        if (!cd) return Hunk((int)(no * 2048L / HunkBytes)).AsSpan((int)(no * 2048L % HunkBytes), 2048).ToArray();
        int per = HunkBytes / Frame; return Hunk(no / per).AsSpan(no % per * Frame + (trackSector == FrameData ? 16 : 0), 2048).ToArray();
    }
    (int no, byte[] b) last = (-1, Array.Empty<byte>());
    /// one sector of a CD's first track, as in its own file; null: past its end, or not a CD
    public byte[]? TrackSector(long n)
    {
        if (!cd || n < 0 || n >= trackFrames) return null; int per = HunkBytes / Frame, no = (int)(n / per); if (last.no != no) last = (no, Hunk(no));
        return last.b.AsSpan((int)(n % per) * Frame, trackSector).ToArray();
    }

    /// one piece, unpacked and checked against its CRC
    public byte[] Hunk(int i)
    {
        var (type, len, at, crc) = map[i];
        for (int hop = 0; type == 5; hop++) { if (hop > 64 || at < 0 || at >= Hunks) throw new InvalidDataException("a broken .chd map"); (type, len, at, crc) = map[at]; }
        if (type == 6) throw new NotSupportedException("this .chd needs another one (its parent)");
        if (codecs[0] == "" && at == 0) return new byte[HunkBytes];   // (not packed: a piece never written)
        var src = Read(at, len); var d = type == 4 ? src : Safe(codecs[type], src);
        if (codecs[0] != "" && Crc16(d) != crc) throw new InvalidDataException("a damaged piece in the .chd");
        return d;
    }

    byte[] Safe(string codec, byte[] s) { try { return Unpack(codec, s); } catch (Exception x) when (x is not NotSupportedException) { throw new InvalidDataException("a damaged piece in the .chd", x); } }
    byte[] Unpack(string codec, byte[] s)
    {
        var d = new byte[HunkBytes];
        switch (codec)
        {
            case "zlib": Inflate(s, 0, s.Length, d, 0, d.Length); return d;
            case "zstd": Zstd(s, 0, s.Length, d, 0, d.Length); return d;
            case "lzma": Lzma(s, 0, s.Length, d, d.Length); return d;
            case "huff": new Bits(s, 0).Huffman8(d); return d;
            case "flac": Flac.Decode(s, 1, d, 0, d.Length, s[0] == (byte)'B'); return d;
            case "cdzl": case "cdlz": case "cdzs": case "cdfl": break;
            default: throw new NotSupportedException($"a .chd packed in an unknown way ({codec})");
        }
        // a CD piece: the sectors and their subcode are packed apart; a sector whose sync and error bytes follow from its data comes without them
        int frames = HunkBytes / Frame; var data = new byte[frames * FrameData]; var sub = new byte[frames * FrameSub];
        if (codec == "cdfl") { int used = Flac.Decode(s, 0, data, 0, data.Length, true); Inflate(s, used, s.Length - used, sub, 0, sub.Length); }
        else
        {
            int ecc = (frames + 7) / 8, lb = HunkBytes < 65536 ? 2 : 3, head = ecc + lb, n = s[ecc] << 8 | s[ecc + 1]; if (lb == 3) n = n << 8 | s[ecc + 2];
            if (codec == "cdzl") Inflate(s, head, n, data, 0, data.Length); else if (codec == "cdlz") Lzma(s, head, n, data, data.Length); else Zstd(s, head, n, data, 0, data.Length);
            if (codec == "cdzs") Zstd(s, head + n, s.Length - head - n, sub, 0, sub.Length); else Inflate(s, head + n, s.Length - head - n, sub, 0, sub.Length);
            for (int i = 0; i < frames; i++) if ((s[i / 8] & 1 << i % 8) != 0) Ecc(data.AsSpan(i * FrameData, FrameData));
        }
        for (int i = 0; i < frames; i++) { Buffer.BlockCopy(data, i * FrameData, d, i * Frame, FrameData); Buffer.BlockCopy(sub, i * FrameSub, d, i * Frame + FrameData, FrameSub); }
        return d;
    }
    static void Fill(Stream s, byte[] d, int at, int len) { using (s) s.ReadExactly(d, at, len); }
    static void Inflate(byte[] s, int at, int n, byte[] d, int to, int len) => Fill(new DeflateStream(new MemoryStream(s, at, n), CompressionMode.Decompress), d, to, len);
    static void Zstd(byte[] s, int at, int n, byte[] d, int to, int len) => Fill(new ZstdSharp.DecompressionStream(new MemoryStream(s, at, n)), d, to, len);
    static void Lzma(byte[] s, int at, int n, byte[] d, int len)
    {
        var p = new byte[5]; p[0] = 0x5D; BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(1), Math.Max(4096, len));   // (lc 3, lp 0, pb 2, as MAME packs; no header in the file)
        Fill(new SharpCompress.Compressors.LZMA.LzmaStream(p, new MemoryStream(s, at, n), n, len), d, 0, len);
    }

    byte[] Read(long at, int n)
    {
        var b = new byte[n]; int got = 0;
        while (got < n) { int k = RandomAccess.Read(f, b.AsSpan(got), at + got); if (k <= 0) throw new EndOfStreamException("the .chd file is cut short"); got += k; }
        return b;
    }
    static uint U32(byte[] b, int at) => BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(at));
    static readonly ushort[] CrcT = Enumerable.Range(0, 256).Select(i => { int c = i << 8; for (int k = 0; k < 8; k++) c = (c & 0x8000) != 0 ? c << 1 ^ 0x1021 : c << 1; return (ushort)c; }).ToArray();
    static ushort Crc16(byte[] b) { ushort c = 0xFFFF; foreach (var x in b) c = (ushort)(c << 8 ^ CrcT[c >> 8 ^ x]); return c; }

    // ---- where each piece is
    (byte, int, long, ushort)[] PlainMap()
    {
        var b = Read(mapAt, Hunks * 4); var m = new (byte, int, long, ushort)[Hunks];
        for (int i = 0; i < Hunks; i++) m[i] = (4, HunkBytes, (long)U32(b, i * 4) * HunkBytes, 0);
        return m;
    }
    (byte, int, long, ushort)[] PackedMap()
    {
        var h = Read(mapAt, 16); int n = (int)U32(h, 0); long at = (long)U32(h, 4) << 16 | (uint)(h[8] << 8 | h[9]); int lenBits = h[12], selfBits = h[13], parentBits = h[14];
        var b = new Bits(Read(mapAt + 16, n), 0); var code = b.TreeRle(16, 8); var m = new (byte type, int len, long at, ushort crc)[Hunks];
        byte last = 0; int rep = 0;
        for (int i = 0; i < Hunks; i++)
        {
            if (rep > 0) { m[i].type = last; rep--; continue; }
            int v = code.One(b);
            if (v == 7) { m[i].type = last; rep = 2 + code.One(b); }
            else if (v == 8) { m[i].type = last; rep = 2 + 16 + (code.One(b) << 4); rep += code.One(b); }
            else m[i].type = last = (byte)v;
        }
        long self = 0;
        for (int i = 0; i < Hunks; i++)
            switch (m[i].type)
            {
                case <= 3: { int len = (int)b.Take(lenBits); m[i] = (m[i].type, len, at, (ushort)b.Take(16)); at += len; break; }
                case 4: m[i] = (4, HunkBytes, at, (ushort)b.Take(16)); at += HunkBytes; break;
                case 5: self = b.Take(selfBits); m[i] = (5, 0, self, 0); break;
                case 9: m[i] = (5, 0, self, 0); break;
                case 10: self++; m[i] = (5, 0, self, 0); break;
                case 6: b.Take(parentBits); m[i] = (6, 0, 0, 0); break;
                default: m[i] = (6, 0, 0, 0); break;
            }
        return m;
    }

    // ---- a CD sector's sync and error correction bytes (ECMA-130), worked out from its data
    static readonly byte[] EccLow = Enumerable.Range(0, 256).Select(i => (byte)(i << 1 ^ ((i & 0x80) != 0 ? 0x11D : 0))).ToArray();
    static readonly byte[] EccHigh = MakeHigh();
    static byte[] MakeHigh() { var t = new byte[256]; for (int i = 0; i < 256; i++) t[i ^ EccLow[i]] = (byte)i; return t; }
    static void Ecc(Span<byte> s)
    {
        s[..12].Fill(0xFF); s[0] = s[11] = 0;
        Half(s, 86, 24, 2, 86, 0x81C); Half(s, 52, 43, 86, 88, 0x81C + 172);
        static void Half(Span<byte> s, int major, int minor, int mul, int inc, int to)
        {
            int size = major * minor;
            for (int a = 0; a < major; a++)
            {
                int ix = (a >> 1) * mul + (a & 1); byte x = 0, y = 0;
                for (int c = 0; c < minor; c++)
                {
                    byte v = ix < 4 && s[15] == 2 ? (byte)0 : s[12 + ix]; ix += inc; if (ix >= size) ix -= size;
                    x ^= v; y ^= v; x = EccLow[x];
                }
                x = EccHigh[EccLow[x] ^ y]; s[to + a] = x; s[to + a + major] = (byte)(x ^ y);
            }
        }
    }

    // ---- bits, highest first, and MAME's Huffman trees
    internal sealed class Bits
    {
        readonly byte[] b; long pos; readonly long end;
        public Bits(byte[] data, int at) { b = data; pos = at * 8L; end = data.Length * 8L; }
        public int Peek(int n) { long v = 0; int first = (int)(pos >> 3), need = (int)(pos & 7) + n, bytes = (need + 7) / 8; for (int i = 0; i < bytes; i++) v = v << 8 | (first + i < b.Length ? b[first + i] : (byte)0); return (int)(v >> bytes * 8 - need & (1L << n) - 1); }
        public void Skip(int n) { pos += n; if (pos > end + 64) throw new InvalidDataException("a damaged piece in the .chd"); }
        public long Take(int n) { long v = 0; while (n > 24) { v = v << 24 | (uint)Peek(24); Skip(24); n -= 24; } if (n > 0) { v = v << n | (uint)Peek(n); Skip(n); } return v; }
        public int Signed(int n) { if (n == 0) return 0; long v = Take(n); return (int)(v << 64 - n >> 64 - n); }
        public int Zeros() { int z = 0; while (true) { int p = Peek(24); if (p != 0) { int k = System.Numerics.BitOperations.LeadingZeroCount((uint)p) - 8; Skip(k + 1); return z + k; } Skip(24); z += 24; } }
        public void Align() => pos = pos + 7 & ~7L;
        public int Byte => (int)(pos >> 3);

        public Tree TreeRle(int codes, int max)
        {
            int nb = max >= 16 ? 5 : max >= 8 ? 4 : 3; var len = new byte[codes];
            for (int i = 0; i < codes;)
            {
                int v = (int)Take(nb); if (v != 1) { len[i++] = (byte)v; continue; }
                v = (int)Take(nb); if (v == 1) { len[i++] = 1; continue; }
                for (int r = (int)Take(nb) + 3; r > 0 && i < codes; r--) len[i++] = (byte)v;
            }
            return new Tree(len, max);
        }
        public void Huffman8(byte[] d)
        {
            var small = new byte[24]; small[0] = (byte)Take(3); int start = (int)Take(3) + 1, c = 0;
            for (int i = 1; i < 24; i++) if (i >= start && c != 7) { c = (int)Take(3); small[i] = (byte)(c == 7 ? 0 : c); }
            var st = new Tree(small, 6); var len = new byte[256]; int last = 0;
            for (int i = 0; i < 256;)
            {
                int v = st.One(this); if (v != 0) { len[i++] = (byte)(last = v - 1); continue; }
                int r = (int)Take(3) + 2; if (r == 9) r += (int)Take(8);
                for (; r > 0 && i < 256; r--) len[i++] = (byte)last;
            }
            var t = new Tree(len, 16); for (int i = 0; i < d.Length; i++) d[i] = (byte)t.One(this);
        }
    }
    internal sealed class Tree
    {
        readonly int max; readonly ushort[] sym; readonly byte[] len;
        public Tree(byte[] bits, int max)
        {
            this.max = max; sym = new ushort[1 << max]; len = new byte[1 << max]; var at = new uint[33]; foreach (var b in bits) { if (b > max) throw new InvalidDataException("a damaged piece in the .chd"); at[b]++; }
            uint cur = 0; for (int l = 32; l > 0; l--) { uint next = cur + at[l] >> 1; at[l] = cur; cur = next; }
            for (int i = 0; i < bits.Length; i++) if (bits[i] > 0) { int l = bits[i]; uint code = at[l]++, a = code << max - l; for (uint k = 0; k < 1u << max - l && a + k < sym.Length; k++) { sym[a + k] = (ushort)i; len[a + k] = (byte)l; } }
        }
        public int One(Bits b) { int p = b.Peek(max); if (len[p] == 0) throw new InvalidDataException("a damaged piece in the .chd"); b.Skip(len[p]); return sym[p]; }
    }

    // ---- FLAC (RFC 9639), as much as .chd files use: 16-bit stereo frames one after the other
    static class Flac
    {
        /// the sound at s[at..] into d (big: the samples' high byte first). Returns where the FLAC ends in s
        public static int Decode(byte[] s, int at, byte[] d, int to, int len, bool big)
        {
            int end = to + len;
            while (to < end)
            {
                var b = new Bits(s, at); if (b.Take(14) != 0x3FFE) throw new InvalidDataException("a damaged piece in the .chd"); b.Take(2);
                int bs = (int)b.Take(4), sr = (int)b.Take(4), ch = (int)b.Take(4), ss = (int)b.Take(3); b.Take(1);
                int first = (int)b.Take(8); for (int m = 0x80, k = 0; (first & m) != 0; m >>= 1, k++) if (k > 0) b.Take(8);   // (the frame's number: skipped)
                int n = bs switch { 1 => 192, <= 5 => 576 << bs - 2, 6 => (int)b.Take(8) + 1, 7 => (int)b.Take(16) + 1, _ => 256 << bs - 8 };
                if (sr == 12) b.Take(8); else if (sr is 13 or 14) b.Take(16); b.Take(8);
                if (ch is not (1 or 8 or 9 or 10) || ss is not (0 or 4)) throw new NotSupportedException("a .chd with an unknown kind of sound");
                var l = Sub(b, n, ch == 9 ? 17 : 16); var r = Sub(b, n, ch is 8 or 10 ? 17 : 16); b.Align(); b.Take(16); at = b.Byte;
                for (int i = 0; i < n && to < end; i++)
                {
                    int x = l[i], y = r[i];
                    if (ch == 8) y = x - y; else if (ch == 9) x += y; else if (ch == 10) { int m = x << 1 | y & 1; x = m + y >> 1; y = m - y >> 1; }
                    if (big) { d[to] = (byte)(x >> 8); d[to + 1] = (byte)x; d[to + 2] = (byte)(y >> 8); d[to + 3] = (byte)y; } else { d[to] = (byte)x; d[to + 1] = (byte)(x >> 8); d[to + 2] = (byte)y; d[to + 3] = (byte)(y >> 8); }
                    to += 4;
                }
            }
            return at;
        }
        static readonly int[][] Fixed = { Array.Empty<int>(), new[] { 1 }, new[] { 2, -1 }, new[] { 3, -3, 1 }, new[] { 4, -6, 4, -1 } };
        static int[] Sub(Bits b, int n, int bits)
        {
            b.Take(1); int type = (int)b.Take(6), waste = b.Take(1) == 1 ? b.Zeros() + 1 : 0; bits -= waste; var o = new int[n];
            if (type == 0) Array.Fill(o, b.Signed(bits));
            else if (type == 1) for (int i = 0; i < n; i++) o[i] = b.Signed(bits);
            else
            {
                int order; int[] c; int shift = 0;
                if (type is >= 8 and <= 12) { order = type - 8; c = Fixed[order]; for (int i = 0; i < order; i++) o[i] = b.Signed(bits); }
                else if (type >= 32)
                {
                    order = type - 31; for (int i = 0; i < order; i++) o[i] = b.Signed(bits);
                    int p = (int)b.Take(4) + 1; shift = b.Signed(5); c = new int[order]; for (int i = 0; i < order; i++) c[i] = b.Signed(p);
                }
                else throw new InvalidDataException("a damaged piece in the .chd");
                // what is left after the guess: Rice codes, in parts with their own parameter
                int pb = b.Take(2) == 0 ? 4 : 5, po = (int)b.Take(4), at = order;
                for (int q = 0; q < 1 << po; q++)
                {
                    int k = (int)b.Take(pb), stop = (n >> po) * (q + 1);
                    if (k == (1 << pb) - 1) { int raw = (int)b.Take(5); for (; at < stop; at++) o[at] = b.Signed(raw); }
                    else for (; at < stop; at++) { uint u = (uint)b.Zeros() << k | (uint)b.Take(k); o[at] = (int)(u >> 1) ^ -(int)(u & 1); }
                }
                for (int i = order; i < n; i++) { long sum = 0; for (int j = 0; j < order; j++) sum += (long)c[j] * o[i - 1 - j]; o[i] += (int)(sum >> shift); }
            }
            if (waste > 0) for (int i = 0; i < n; i++) o[i] <<= waste;
            return o;
        }
    }
}
