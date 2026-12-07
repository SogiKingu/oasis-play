// Arabic fan translations (data/patches/ar.json): the translator's patch put on the player's own game file, written next to it as "<game> - AR".
// One copy for both: Windows compiles it in arabic-patch.ps1 (Add-Type, so C# 5: Windows PowerShell 5.1), Linux links it into OasisPlay.
// IPS, BPS and UPS (the cartridge games' patches); BPS and UPS say which file they are for (CRC32), IPS does not (the catalog's SHA-1 does).
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace OasisPlay
{
    public class RomPatchException : Exception
    {
        // wrong-game: the patch is for another version of the game; bad-patch: broken or not a patch; no-patch: none in the file; many-patches: more than one to choose from
        public string Code;
        public RomPatchException(string code) : base(code) { Code = code; }
    }

    public static class RomPatch
    {
        public static readonly string[] Kinds = { ".ips", ".bps", ".ups" };

        // the copier header in front of some games' files: NES (16 bytes, "NES" 1A) and SNES (512 bytes); No-Intro's lists are without it
        public static int HeaderSize(byte[] b, string system)
        {
            if (system == "nes" && b.Length > 16 && b[0] == 0x4E && b[1] == 0x45 && b[2] == 0x53 && b[3] == 0x1A) return 16;
            if (system == "snes" && b.Length > 512 && b.Length % 1024 == 512) return 512;
            return 0;
        }

        // the file's SHA-1 (lower case), and without its header when it has one
        public static string[] Sha1s(byte[] b, string system)
        {
            var list = new List<string>();
            using (var sha = SHA1.Create())
            {
                list.Add(Hex(sha.ComputeHash(b)));
                int h = HeaderSize(b, system);
                if (h > 0) list.Add(Hex(sha.ComputeHash(b, h, b.Length - h)));
            }
            return list.ToArray();
        }

        static string Hex(byte[] h) { return BitConverter.ToString(h).Replace("-", "").ToLowerInvariant(); }

        // the patches in what the player chose: a patch, a .zip, or a folder (a .rar / .7z the caller unpacked)
        public static List<KeyValuePair<string, byte[]>> Find(string path)
        {
            var found = new List<KeyValuePair<string, byte[]>>();
            if (Directory.Exists(path))
            {
                foreach (var f in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
                    if (IsKind(f)) found.Add(new KeyValuePair<string, byte[]>(Path.GetFileName(f), File.ReadAllBytes(f)));
            }
            else if (path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using (var z = ZipFile.OpenRead(path))
                    foreach (var e in z.Entries)
                        if (IsKind(e.Name))
                            using (var s = e.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); found.Add(new KeyValuePair<string, byte[]>(e.Name, m.ToArray())); }
            }
            else found.Add(new KeyValuePair<string, byte[]>(Path.GetFileName(path), File.ReadAllBytes(path)));
            return found;
        }

        static bool IsKind(string f) { foreach (var k in Kinds) if (f.EndsWith(k, StringComparison.OrdinalIgnoreCase)) return true; return false; }

        // the translated game. withHeader: what the catalog says the patch was made on (1 with the header, 0 without, -1 not known; for IPS)
        public static byte[] ApplyAny(byte[] game, List<KeyValuePair<string, byte[]>> patches, string system, int withHeader)
        {
            if (patches.Count == 0) throw new RomPatchException("no-patch");
            // BPS / UPS: the one made for this file (its CRC32 says so)
            bool checkable = false;
            foreach (var p in patches)
            {
                if (!Is(p.Value, "BPS1") && !Is(p.Value, "UPS1")) continue;
                checkable = true;
                byte[] r = TryCrcPatch(game, p.Value, system);
                if (r != null) return r;
            }
            var ips = patches.FindAll(p => Is(p.Value, "PATCH"));
            if (ips.Count == 1) return Ips(game, ips[0].Value, system, withHeader);
            if (ips.Count > 1) throw new RomPatchException("many-patches");
            throw new RomPatchException(checkable ? "wrong-game" : "bad-patch");
        }

        static bool Is(byte[] p, string magic)
        {
            if (p.Length < magic.Length) return false;
            for (int i = 0; i < magic.Length; i++) if (p[i] != (byte)magic[i]) return false;
            return true;
        }

        // a BPS / UPS patch on the file as it is, or on it without its header (and the header put back in front)
        static byte[] TryCrcPatch(byte[] game, byte[] p, string system)
        {
            if (p.Length < 16) throw new RomPatchException("bad-patch");
            uint want = BitConverter.ToUInt32(p, p.Length - 12);
            if (Crc32(game, 0, game.Length) == want) return Run(game, p);
            int h = HeaderSize(game, system);
            if (h > 0 && Crc32(game, h, game.Length - h) == want)
            {
                var body = new byte[game.Length - h]; Buffer.BlockCopy(game, h, body, 0, body.Length);
                var outB = Run(body, p); var all = new byte[h + outB.Length];
                Buffer.BlockCopy(game, 0, all, 0, h); Buffer.BlockCopy(outB, 0, all, h, outB.Length);
                return all;
            }
            return null;
        }

        static byte[] Run(byte[] src, byte[] p)
        {
            var r = Is(p, "BPS1") ? Bps(src, p) : Ups(src, p);
            if (Crc32(r, 0, r.Length) != BitConverter.ToUInt32(p, p.Length - 8)) throw new RomPatchException("bad-patch");
            return r;
        }

        static byte[] Ips(byte[] game, byte[] p, string system, int withHeader)
        {
            int h = HeaderSize(game, system);
            if (h > 0 && withHeader == 0)
            {
                var body = new byte[game.Length - h]; Buffer.BlockCopy(game, h, body, 0, body.Length);
                var outB = IpsRun(body, p); var all = new byte[h + outB.Length];
                Buffer.BlockCopy(game, 0, all, 0, h); Buffer.BlockCopy(outB, 0, all, h, outB.Length);
                return all;
            }
            if (h == 0 && withHeader == 1) throw new RomPatchException("wrong-game");
            return IpsRun(game, p);
        }

        static byte[] IpsRun(byte[] src, byte[] p)
        {
            var o = new List<byte>(src); int i = 5;
            try
            {
                while (true)
                {
                    if (p[i] == 'E' && p[i + 1] == 'O' && p[i + 2] == 'F' && (i + 3 == p.Length || i + 6 == p.Length))
                    {
                        if (i + 6 == p.Length) { int cut = (p[i + 3] << 16) | (p[i + 4] << 8) | p[i + 5]; if (cut < o.Count) o.RemoveRange(cut, o.Count - cut); }
                        break;
                    }
                    int off = (p[i] << 16) | (p[i + 1] << 8) | p[i + 2]; int size = (p[i + 3] << 8) | p[i + 4]; i += 5;
                    if (size > 0)
                    {
                        while (o.Count < off + size) o.Add(0);
                        for (int k = 0; k < size; k++) o[off + k] = p[i + k];
                        i += size;
                    }
                    else
                    {   // the same byte many times
                        int n = (p[i] << 8) | p[i + 1]; byte v = p[i + 2]; i += 3;
                        while (o.Count < off + n) o.Add(0);
                        for (int k = 0; k < n; k++) o[off + k] = v;
                    }
                }
            }
            catch (IndexOutOfRangeException) { throw new RomPatchException("bad-patch"); }
            return o.ToArray();
        }

        static long Num(byte[] p, ref int i)
        {
            long data = 0, shift = 1;
            while (true)
            {
                byte x = p[i++];
                data += (x & 0x7f) * shift;
                if ((x & 0x80) != 0) break;
                shift <<= 7; data += shift;
            }
            return data;
        }

        static byte[] Bps(byte[] src, byte[] p)
        {
            try
            {
                int i = 4; long srcSize = Num(p, ref i), dstSize = Num(p, ref i), meta = Num(p, ref i); i += (int)meta;
                if (srcSize != src.Length) throw new RomPatchException("wrong-game");
                var dst = new byte[dstSize]; int o = 0; long srcRel = 0, dstRel = 0; int end = p.Length - 12;
                while (i < end)
                {
                    long d = Num(p, ref i); int cmd = (int)(d & 3); long len = (d >> 2) + 1;
                    switch (cmd)
                    {
                        case 0: for (long k = 0; k < len; k++, o++) dst[o] = src[o]; break;
                        case 1: for (long k = 0; k < len; k++) dst[o++] = p[i++]; break;
                        case 2: { long x = Num(p, ref i); srcRel += ((x & 1) != 0 ? -1 : 1) * (x >> 1); for (long k = 0; k < len; k++) dst[o++] = src[srcRel++]; break; }
                        default: { long x = Num(p, ref i); dstRel += ((x & 1) != 0 ? -1 : 1) * (x >> 1); for (long k = 0; k < len; k++) dst[o++] = dst[dstRel++]; break; }
                    }
                }
                return dst;
            }
            catch (IndexOutOfRangeException) { throw new RomPatchException("bad-patch"); }
        }

        static byte[] Ups(byte[] src, byte[] p)
        {
            try
            {
                int i = 4; long inSize = Num(p, ref i), outSize = Num(p, ref i);
                if (inSize != src.Length) throw new RomPatchException("wrong-game");
                var dst = new byte[outSize]; Buffer.BlockCopy(src, 0, dst, 0, (int)Math.Min(src.Length, outSize));
                long o = 0; int end = p.Length - 12;
                while (i < end)
                {
                    o += Num(p, ref i);
                    while (true) { byte x = p[i++]; if (x == 0) break; if (o < outSize) dst[o] ^= x; o++; }
                    o++;
                }
                return dst;
            }
            catch (IndexOutOfRangeException) { throw new RomPatchException("bad-patch"); }
        }

        static uint[] crcTable;
        public static uint Crc32(byte[] b, int start, int count)
        {
            if (crcTable == null)
            {
                var t = new uint[256];
                for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; t[n] = c; }
                crcTable = t;
            }
            uint crc = 0xFFFFFFFF;
            for (int i = start; i < start + count; i++) crc = crcTable[(crc ^ b[i]) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFF;
        }
    }
}
