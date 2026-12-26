// A QR code for a short address (signing in from the phone: Library/LibraryFriends.cs), made here: no library, nothing asked of the
// internet. Bytes, correction level M, versions 1 to 6 (up to 106 letters); the mask with the lowest penalty, as the standard says.
namespace OasisPlay;

public static class Qr
{
    // per version: data codewords, error correction codewords per block, blocks (level M)
    static readonly (int data, int ec, int blocks)[] V = { (16, 10, 1), (28, 16, 1), (44, 26, 1), (64, 18, 2), (86, 24, 2), (108, 16, 4) };
    /// the squares, dark = true, [row, column]; no quiet zone (four squares of light all round are the caller's)
    public static bool[,] Make(string text)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(text); int ver = 1;
        while (ver <= V.Length && bytes.Length + 2 > V[ver - 1].data) ver++;
        if (ver > V.Length) throw new ArgumentException("too long for this QR code");
        var (data, ec, blocks) = V[ver - 1]; int n = 17 + 4 * ver;
        // the data: mode 4 (bytes), the count, the bytes, the end, filled up with EC 11
        var bits = new List<bool>(); void Put(int v, int len) { for (int i = len - 1; i >= 0; i--) bits.Add((v >> i & 1) != 0); }
        Put(4, 4); Put(bytes.Length, 8); foreach (var b in bytes) Put(b, 8);
        Put(0, Math.Min(4, data * 8 - bits.Count)); while (bits.Count % 8 != 0) bits.Add(false);
        for (int pad = 0xEC; bits.Count < data * 8; pad ^= 0xEC ^ 0x11) Put(pad, 8);
        var cw = Enumerable.Range(0, data).Select(i => (byte)Enumerable.Range(0, 8).Sum(k => bits[i * 8 + k] ? 128 >> k : 0)).ToArray();
        // the blocks (all of one length in these versions but 5... which at level M are too), each with its correction, dealt out in turn
        int per = data / blocks; var gen = Generator(ec); var ds = new List<byte[]>(); var es = new List<byte[]>();
        for (int b = 0; b < blocks; b++) { var d = cw[(b * per)..((b + 1) * per)]; ds.Add(d); es.Add(Rest(d, gen)); }
        var all = new List<byte>(); for (int i = 0; i < per; i++) foreach (var d in ds) all.Add(d[i]); for (int i = 0; i < ec; i++) foreach (var e in es) all.Add(e[i]);
        // the fixed parts
        var m = new bool[n, n]; var set = new bool[n, n];
        void Set(int r, int c, bool on) { if (r >= 0 && c >= 0 && r < n && c < n) { m[r, c] = on; set[r, c] = true; } }
        foreach (var (r0, c0) in new[] { (0, 0), (0, n - 7), (n - 7, 0) })
            for (int r = -1; r <= 7; r++) for (int c = -1; c <= 7; c++) { int d = Math.Max(Math.Abs(r - 3), Math.Abs(c - 3)); Set(r0 + r, c0 + c, d is <= 1 or 3); }
        if (ver > 1) for (int r = -2; r <= 2; r++) for (int c = -2; c <= 2; c++) Set(n - 7 + r, n - 7 + c, Math.Max(Math.Abs(r), Math.Abs(c)) != 1);
        for (int i = 8; i < n - 8; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); }
        void Format(int mask)
        {
            int f = mask, rem = f; for (int i = 0; i < 10; i++) rem = rem << 1 ^ (rem >> 9) * 0x537;   // (level M = 00)
            int w = (f << 10 | rem) ^ 0x5412; bool B(int i) => (w >> i & 1) != 0;
            for (int i = 0; i <= 5; i++) Set(i, 8, B(i)); Set(7, 8, B(6)); Set(8, 8, B(7)); Set(8, 7, B(8)); for (int i = 9; i < 15; i++) Set(8, 14 - i, B(i));
            for (int i = 0; i < 8; i++) Set(8, n - 1 - i, B(i)); for (int i = 8; i < 15; i++) Set(n - 15 + i, 8, B(i)); Set(n - 8, 8, true);
        }
        Format(0);
        // the codewords, two columns at a time from the right, up and down
        int at = 0; bool up = true;
        for (int right = n - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int k = 0; k < n; k++) for (int j = 0; j < 2; j++)
            {
                int r = up ? n - 1 - k : k, c = right - j; if (set[r, c]) continue;
                m[r, c] = at < all.Count * 8 && (all[at / 8] >> (7 - at % 8) & 1) != 0; at++;
            }
            up = !up;
        }
        bool[,]? best = null; int low = int.MaxValue;
        for (int mask = 0; mask < 8; mask++)
        {
            Format(mask); var t = (bool[,])m.Clone();
            for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) if (!set[r, c] && Flip(mask, r, c)) t[r, c] = !t[r, c];
            int p = Penalty(t, n); if (p < low) { low = p; best = t; }
        }
        return best!;
    }
    static bool Flip(int k, int r, int c) => k switch
    {
        0 => (r + c) % 2 == 0, 1 => r % 2 == 0, 2 => c % 3 == 0, 3 => (r + c) % 3 == 0, 4 => (r / 2 + c / 3) % 2 == 0,
        5 => r * c % 2 + r * c % 3 == 0, 6 => (r * c % 2 + r * c % 3) % 2 == 0, _ => ((r + c) % 2 + r * c % 3) % 2 == 0,
    };
    static int Penalty(bool[,] m, int n)
    {
        int p = 0, dark = 0;
        for (int way = 0; way < 2; way++) for (int a = 0; a < n; a++)
        {
            bool At(int i) => way == 0 ? m[a, i] : m[i, a]; int run = 1;
            for (int i = 1; i <= n; i++) if (i < n && At(i) == At(i - 1)) run++; else { if (run >= 5) p += run - 2; run = 1; }
            for (int i = 0; i + 11 <= n; i++)
            {
                bool Is(string s) { for (int k = 0; k < 11; k++) if (At(i + k) != (s[k] == '1')) return false; return true; }
                if (Is("10111010000") || Is("00001011101")) p += 40;
            }
        }
        for (int r = 0; r < n; r++) for (int c = 0; c < n; c++)
        {
            if (m[r, c]) dark++;
            if (r + 1 < n && c + 1 < n && m[r, c] == m[r + 1, c] && m[r, c] == m[r, c + 1] && m[r, c] == m[r + 1, c + 1]) p += 3;
        }
        return p + Math.Abs(dark * 20 - n * n * 10) / (n * n) * 10;
    }
    // GF(256), 0x11D
    static byte Mul(byte a, byte b) { int r = 0, x = a; for (int i = 0; i < 8; i++) { if ((b >> i & 1) != 0) r ^= x; x = x << 1 ^ (x >> 7) * 0x11D; } return (byte)r; }
    static byte[] Generator(int n)
    {
        var g = new byte[n]; g[n - 1] = 1; byte root = 1;
        for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) { g[j] = Mul(g[j], root); if (j + 1 < n) g[j] ^= g[j + 1]; } root = Mul(root, 2); }
        return g;
    }
    static byte[] Rest(byte[] d, byte[] g)
    {
        var r = new byte[g.Length];
        foreach (var b in d) { byte f = (byte)(b ^ r[0]); Array.Copy(r, 1, r, 0, r.Length - 1); r[^1] = 0; for (int i = 0; i < r.Length; i++) r[i] ^= Mul(g[i], f); }
        return r;
    }
}
