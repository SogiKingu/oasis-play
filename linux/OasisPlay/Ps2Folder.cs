// A PlayStation 2 memory card that is a folder (PCSX2's own way, which Oasis Play sets on a new PC: a folder for each save) as the one 8 MB file every other
// program knows, and back. For a game with a friend (FriendCards.cs): both PCs need the very same card, and the core they play with knows only files.
//   The file: pages of 512 bytes, each with 16 more (sums), two are a cluster. Cluster 0 says what is where; 8: where the table is; 9 to 40 the table (the next
// cluster of each); from 41 the folders and files, the main folder first. A folder is a list of 512-byte lines, its first two "." and "..".
//   The folder: as PCSX2 keeps it (its MemoryCardFolder.cpp). _pcsx2_superblock: the card was made ready for use; _pcsx2_index in a save: the order and the
// times of its files; _pcsx2_meta..: the whole line of one that is not as usual.
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace OasisPlay;

public static class Ps2Folder
{
    const int Page = 512, Cluster = 1024, Clusters = 8192, First = 41, End = 8135; const uint Last = 0xFFFFFFFF, Free = 0x7FFFFFFF, DirMode = 0x8427, FileMode = 0x8497;
    static readonly byte[] Magic = Encoding.ASCII.GetBytes("Sony PS2 Memory Card Format ");
    /// a save, or a file or folder in one. Line: its whole line on the card; Kids: null for a file
    internal sealed class Item
    {
        public byte[] Line = new byte[Page]; public byte[] Data = Array.Empty<byte>(); public List<Item>? Kids;
        public uint Mode { get => BitConverter.ToUInt32(Line, 0); set => BitConverter.GetBytes(value).CopyTo(Line, 0); }
        public string Name { get { int n = Array.IndexOf(Line, (byte)0, 64, 32); return Encoding.Latin1.GetString(Line, 64, (n < 0 ? 96 : n) - 64); } set { Array.Clear(Line, 64, 32); var b = Encoding.Latin1.GetBytes(value); b.AsSpan(0, Math.Min(31, b.Length)).CopyTo(Line.AsSpan(64)); } }
        public long Made { get => Time(8); set => Time(8, value); }
        public long Changed { get => Time(24); set => Time(24, value); }
        public bool Usual => Mode == (Kids != null ? DirMode : FileMode) && BitConverter.ToUInt32(Line, 32) == 0 && Clean(Name) == Name;
        long Time(int at) { try { return new DateTimeOffset(BitConverter.ToUInt16(Line, at + 6), Line[at + 5], Line[at + 4], Line[at + 3], Line[at + 2], Line[at + 1], TimeSpan.Zero).ToUnixTimeSeconds(); } catch { return 0; } }
        void Time(int at, long s) { var t = DateTimeOffset.FromUnixTimeSeconds(Math.Clamp(s, 0, 4102444800)); Line[at] = 0; Line[at + 1] = (byte)t.Second; Line[at + 2] = (byte)t.Minute; Line[at + 3] = (byte)t.Hour; Line[at + 4] = (byte)t.Day; Line[at + 5] = (byte)t.Month; BitConverter.GetBytes((ushort)t.Year).CopyTo(Line, at + 6); }
        /// the clusters it takes: the lines two by two with "." and "..", and the files
        public int Size => Kids == null ? (Data.Length + Cluster - 1) / Cluster : (Kids.Count + 3) / 2 + Kids.Sum(k => k.Size);
        public bool Same(Item o) => Name == o.Name && Mode == o.Mode && (Kids == null) == (o.Kids == null) && Data.AsSpan().SequenceEqual(o.Data) && (Kids == null || Kids.Count == o.Kids!.Count && Kids.All(k => o.Kids.Any(k.Same)));
    }

    // ---- the file
    static byte[] Sum(ReadOnlySpan<byte> d)
    {
        var e = new byte[3]; for (int i = 0; i < 128; i++) { byte x = d[i]; int c = Bits(x); e[0] ^= (byte)c; if ((c & 0x80) != 0) { e[1] ^= (byte)~i; e[2] ^= (byte)i; } }
        e[0] = (byte)(~e[0] & 0x77); e[1] = (byte)(~e[1] & 0x7F); e[2] = (byte)(~e[2] & 0x7F); return e;
        // (one byte: which of its bits, by their places, are an odd number)
        static int Bits(byte x) { int Odd(int m) => System.Numerics.BitOperations.PopCount((uint)(x & m)) & 1; return Odd(0x55) | Odd(0x33) << 1 | Odd(0x0F) << 2 | Odd(0xAA) << 4 | Odd(0xCC) << 5 | Odd(0xF0) << 6 | Odd(0xFF) << 7; }
    }
    internal static byte[] Make(List<Item> saves)
    {
        var card = new byte[Clusters * 2 * (Page + 16)]; Array.Fill(card, (byte)0xFF); var next = new uint[Clusters]; for (int i = 0; i < Clusters; i++) next[i] = i < End ? Free : Last; int used = 0;
        void Put(int c, ReadOnlySpan<byte> d)
        {
            for (int p = 0; p < 2; p++) { int at = (c * 2 + p) * (Page + 16); d.Slice(p * Page, Page).CopyTo(card.AsSpan(at)); for (int i = 0; i < 4; i++) Sum(d.Slice(p * Page + i * 128, 128)).CopyTo(card, at + Page + i * 3); card.AsSpan(at + Page + 12, 4).Clear(); }
        }
        int[] Take(int n) { if (used + n > End) throw new InvalidDataException("the memory card is full"); var c = Enumerable.Range(used, n).ToArray(); used += n; for (int i = 0; i < n; i++) next[c[i]] = i + 1 < n ? 0x80000000 | (uint)c[i + 1] : Last; return c; }
        void Fill(int[] c, byte[] d) { for (int i = 0; i < c.Length; i++) { var x = new byte[Cluster]; d.AsSpan(i * Cluster, Math.Min(Cluster, d.Length - i * Cluster)).CopyTo(x); Put(First + c[i], x); } }
        int Folder(List<Item> kids, int up, int place)
        {
            var c = Take((kids.Count + 3) / 2); var lines = new byte[(kids.Count + 2) * Page]; var dot = new Item { Mode = DirMode, Name = "." }; var dots = new Item { Mode = up < 0 ? 0xA426 : DirMode, Name = ".." };
            if (up < 0) BitConverter.GetBytes(kids.Count + 2).CopyTo(dot.Line, 4); else { BitConverter.GetBytes(up).CopyTo(dot.Line, 16); BitConverter.GetBytes(place).CopyTo(dot.Line, 20); }
            dot.Line.CopyTo(lines, 0); dots.Line.CopyTo(lines, Page);
            for (int i = 0; i < kids.Count; i++)
            {
                var k = kids[i]; int at = (i + 2) * Page; k.Line.CopyTo(lines, at); BitConverter.GetBytes(k.Kids != null ? k.Kids.Count + 2 : k.Data.Length).CopyTo(lines, at + 4); uint where = Last;
                if (k.Kids != null) where = (uint)Folder(k.Kids, c[0], i + 2); else if (k.Data.Length > 0) { var f = Take(k.Size); Fill(f, k.Data); where = (uint)f[0]; }
                BitConverter.GetBytes(where).CopyTo(lines, at + 16);
            }
            Fill(c, lines); return c[0];
        }
        Folder(saves, -1, 0); var t = new byte[Clusters * 4]; Buffer.BlockCopy(next, 0, t, 0, t.Length); for (int i = 0; i < 32; i++) Put(9 + i, t.AsSpan(i * Cluster, Cluster));
        var w = new byte[Cluster]; Array.Fill(w, (byte)0xFF); for (int i = 0; i < 32; i++) BitConverter.GetBytes(9 + i).CopyTo(w, i * 4); Put(8, w); Put(0, Head()); return card;
    }
    /// cluster 0 of an 8 MB card
    static byte[] Head()
    {
        var h = new byte[Cluster]; Magic.CopyTo(h, 0); Encoding.ASCII.GetBytes("1.2.0.0").CopyTo(h, 28); foreach (var (at, v) in new[] { (0x28, 512), (0x2A, 2), (0x2C, 16), (0x2E, 0xFF00) }) BinaryPrimitives.WriteUInt16LittleEndian(h.AsSpan(at), (ushort)v);
        foreach (var (at, v) in new[] { (0x30, Clusters), (0x34, First), (0x38, End), (0x3C, 0), (0x40, 1023), (0x44, 1022), (0x50, 8) }) BitConverter.GetBytes(v).CopyTo(h, at); h.AsSpan(0xD0, 128).Fill(0xFF); h[0x150] = 2; h[0x151] = 0x2B; return h;
    }
    static byte[] At(byte[] card, long c) { if (c < 0 || (c + 1) * 2 * (Page + 16) > card.Length) throw new InvalidDataException("a place outside the memory card"); var d = new byte[Cluster]; for (int p = 0; p < 2; p++) card.AsSpan((int)(c * 2 + p) * (Page + 16), Page).CopyTo(d.AsSpan(p * Page)); return d; }
    /// what is on a card; null: it was never made ready for use
    internal static List<Item>? Read(byte[] card)
    {
        var h = At(card, 0); if (!h.AsSpan(0, Magic.Length).SequenceEqual(Magic)) return null; if (BitConverter.ToUInt16(h, 0x28) != Page || BitConverter.ToUInt16(h, 0x2A) != 2) throw new InvalidDataException("not a memory card as the console makes it");
        uint first = BitConverter.ToUInt32(h, 0x34), root = BitConverter.ToUInt32(h, 0x3C); int lines = 0; var known = new Dictionary<uint, byte[]>(); byte[] Get(uint c) => known.TryGetValue(c, out var d) ? d : known[c] = At(card, c);
        uint Next(uint c) { uint a = c / 256, i = a / 256; if (i > 31) throw new InvalidDataException("a place outside the memory card"); return BitConverter.ToUInt32(Get(BitConverter.ToUInt32(Get(BitConverter.ToUInt32(h, 0x50 + (int)i * 4)), (int)(a % 256) * 4)), (int)(c % 256) * 4); }
        byte[] Whole(uint c, int size) { if (size < 0 || size > card.Length) throw new InvalidDataException("too long for a memory card"); var d = new byte[size]; for (int at = 0; at < size; at += Cluster) { if (c == Last) throw new InvalidDataException("cut short"); At(card, (long)first + c).AsSpan(0, Math.Min(Cluster, size - at)).CopyTo(d.AsSpan(at)); if (at + Cluster < size) { uint n = Next(c); if (n < 0x80000000 || n == Last) throw new InvalidDataException("cut short"); c = n & 0x7FFFFFFF; } } return d; }
        List<Item> Folder(uint c, int count, int deep)
        {
            var l = new List<Item>(); if (deep > 6 || (lines += count) > 16000 || count < 0) throw new InvalidDataException("too many files for a memory card"); var d = Whole(c, count * Page);
            for (int i = 2; i < count; i++)
            {
                var k = new Item { Line = d.AsSpan(i * Page, Page).ToArray() }; if (k.Mode == Last) throw new InvalidDataException("a list half written"); if ((k.Mode & 0x8000) == 0) continue; int size = BitConverter.ToInt32(k.Line, 4); uint at = BitConverter.ToUInt32(k.Line, 16);   // (0x8000: there, else deleted)
                if ((k.Mode & 0x20) != 0) k.Kids = Folder(at, size, deep + 1); else if (size > 0) k.Data = Whole(at, size); l.Add(k);
            }
            return l;
        }
        return Folder(root, BitConverter.ToInt32(At(card, (long)first + root), 4), 0);
    }

    // ---- the folder
    static string Clean(string n) { n = Regex.Replace(n, "[\\\\%:|\"<>/?*\u0000-\u001f]", "_"); int e = n.Length; while (e > 0 && n[e - 1] is ' ' or '.') e--; return n[..e] + new string('_', n.Length - e); }
    static bool Ours(string n) => n.StartsWith("_pcsx2_");
    static bool Ready(string dir) { var f = Path.Combine(dir, "_pcsx2_superblock"); if (!File.Exists(f)) return false; using var s = File.OpenRead(f); var b = new byte[Magic.Length]; return s.ReadAtLeast(b, b.Length, false) == b.Length && b.AsSpan().SequenceEqual(Magic); }
    static Item Load(string path)
    {
        bool dir = Directory.Exists(path); string name = Path.GetFileName(path), up = Path.GetDirectoryName(path)!, meta = dir ? Path.Combine(path, "_pcsx2_meta_directory") : Path.Combine(up, "_pcsx2_meta", name), index = Path.Combine(dir ? path : up, "_pcsx2_index");
        var k = new Item { Kids = dir ? new() : null }; if (File.Exists(meta) && File.ReadAllBytes(meta) is { Length: Page } raw) { k.Line = raw; if (Clean(k.Name) != name) k.Name = name; }   // (a copy made by hand has the first one's line)
        else { var (_, made, changed) = Of(index, dir ? "$ROOT" : name); long now = new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeSeconds(); k.Mode = dir ? DirMode : FileMode; k.Name = name; k.Made = made ?? now; k.Changed = changed ?? now; }
        if (!dir) k.Data = File.ReadAllBytes(path);
        else k.Kids!.AddRange(Directory.EnumerateFileSystemEntries(path).Where(f => !Ours(Path.GetFileName(f))).OrderBy(f => !Directory.Exists(f)).ThenBy(f => Of(index, Path.GetFileName(f)).order ?? -1).ThenBy(f => Path.GetFileName(f), StringComparer.Ordinal).Select(Load));
        return k;
    }
    /// a file's place and times in the save's own list ("$ROOT", before that "%ROOT": the save itself)
    static (long? order, long? made, long? changed) Of(string index, string name)
    {
        string t; try { t = File.ReadAllText(index); } catch { return default; } string key = name == "$ROOT" ? "[$%]ROOT" : Regex.Escape(name);
        var m = Regex.Match(t, $@"(?:^|[{{,\n])[ \t]*[""']?{key}[""']?[ \t]*:\s*\{{?((?:[\s,]*(?:order|timeCreated|timeModified)[ \t]*:[ \t]*-?\d+)+)"); long? G(string k) => m.Success && Regex.Match(m.Groups[1].Value, k + @"[ \t]*:[ \t]*(-?\d+)") is { Success: true } v && long.TryParse(v.Groups[1].Value, out var n) ? n : null;
        return (G("order"), G("timeCreated"), G("timeModified"));
    }
    static void Store(Item k, string path)
    {
        if (k.Kids == null) { File.WriteAllBytes(path, k.Data); return; } Directory.CreateDirectory(path); if (!k.Usual) File.WriteAllBytes(Path.Combine(path, "_pcsx2_meta_directory"), k.Line);
        var t = new StringBuilder($"$ROOT:\n  timeCreated: {k.Made}\n  timeModified: {k.Changed}\n"); int n = 0;
        foreach (var f in k.Kids)
        {
            var name = Clean(f.Name); if (name.Trim('_') == "" || Ours(name)) continue; Store(f, Path.Combine(path, name)); if (f.Kids != null) continue; string q = Regex.IsMatch(name, "^[A-Za-z][A-Za-z0-9._-]*$") ? name : $"\"{name}\""; t.Append($"{q}:\n  order: {++n}\n  timeCreated: {f.Made}\n  timeModified: {f.Changed}\n");
            if (!f.Usual) { var m = Path.Combine(path, "_pcsx2_meta"); Directory.CreateDirectory(m); File.WriteAllBytes(Path.Combine(m, name), f.Line); }
        }
        File.WriteAllText(Path.Combine(path, "_pcsx2_index"), t.ToString(), new UTF8Encoding(false));
    }
    static IEnumerable<string> Saves(string dir) => Directory.EnumerateDirectories(dir).Where(d => !Ours(Path.GetFileName(d))).OrderBy(d => Path.GetFileName(d), StringComparer.Ordinal);
    /// what each save has in it, in one number: to know later which were not touched
    public static Dictionary<string, string> Each(string dir) => !Directory.Exists(dir) ? new() : Saves(dir).ToDictionary(s => Path.GetFileName(s), Sum1);
    static string Sum1(string s)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var f in Directory.EnumerateFiles(s, "*", SearchOption.AllDirectories).Where(f => !Path.GetRelativePath(s, f).Split('/', '\\').Any(Ours)).OrderBy(f => f, StringComparer.Ordinal)) { h.AppendData(Encoding.UTF8.GetBytes(Path.GetRelativePath(s, f).Replace('\\', '/') + "\n")); h.AppendData(SHA256.HashData(File.ReadAllBytes(f))); }
        return Convert.ToHexString(h.GetHashAndReset());
    }
    const string New = "_pcsx2_new_", Old = "_pcsx2_old_", Gone = "_pcsx2_gone_";
    /// a change that was cut off (the PC went off): a save that was moved away and has nothing in its place yet goes back, the rest is only left over
    static void Mend(string dir)
    {
        if (!Directory.Exists(dir)) return;
        foreach (var d in Directory.GetDirectories(dir, "_pcsx2_*")) { var n = Path.GetFileName(d); if (n.StartsWith(Old) && !Directory.Exists(Path.Combine(dir, n[Old.Length..]))) Move(d, Path.Combine(dir, n[Old.Length..])); else if (n.StartsWith(Old) || n.StartsWith(New) || n.StartsWith(Gone)) Delete(d); }
    }
    // (a program that looks at new files, as an antivirus, holds them for a moment)
    static void Again(Action a) { for (int i = 0; ; i++) try { a(); return; } catch (Exception e) when (i < 8 && e is IOException or UnauthorizedAccessException) { Thread.Sleep(150); } }
    static void Move(string from, string to) => Again(() => Directory.Move(from, to));
    static void Delete(string d) => Again(() => { if (Directory.Exists(d)) Directory.Delete(d, true); });
    /// everything saved in the folder, in one number
    public static string Hash(string dir)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); void Say(string s) => h.AppendData(Encoding.UTF8.GetBytes(s + "\n")); Say(Ready(dir) ? "ready" : "new");
        foreach (var s in Saves(dir)) foreach (var f in Directory.EnumerateFiles(s, "*", SearchOption.AllDirectories).Where(f => !Path.GetRelativePath(s, f).Split('/', '\\').Any(Ours)).OrderBy(f => f, StringComparer.Ordinal)) { Say(Path.GetRelativePath(dir, f).Replace('\\', '/')); h.AppendData(SHA256.HashData(File.ReadAllBytes(f))); }
        return Convert.ToHexString(h.GetHashAndReset());
    }
    /// the folder as a card, and the saves that went on it: this game's own first (game: its number), then the others, the newest first, while 3 MB stay free.
    /// null: nothing was ever saved, or the console has not made it ready for use
    public static (byte[]? card, List<string> saves) Pack(string dir, string game)
    {
        var no = new List<string>(); Mend(dir); if (!Ready(dir)) return (null, no); bool Its(Item k) => game != "" && k.Name.Contains(game) || k.Name.Contains("DATA-SYSTEM") || k.Name.Contains("BWNETCNF");
        var all = Saves(dir).Select(d => (d, k: Load(d))).Where(x => Clean(x.k.Name) == Path.GetFileName(x.d)).Select(x => x.k).OrderBy(k => !Its(k)).ThenByDescending(k => k.Changed).ToList(); var on = new List<Item>(); int room = End - 2;
        foreach (var k in all) if (k.Size + 1 is var n && n <= room - (Its(k) ? 0 : 3072)) { on.Add(k); room -= n; }
        return (Make(on), on.Select(k => Clean(k.Name)).ToList());
    }
    /// what is new on the card goes into the folder; were: the saves that were on it at the start (one that is gone now was deleted in the game); before: where
    /// a save that is replaced or deleted is kept; was: each save as it was then (Each): one that is another now was saved alone since, and stays. news: something was new; left: these stay on the card
    /// only. Cut off half-way, it can be done again with the same words. InvalidDataException: the card cannot be read, nothing was touched
    public static (bool news, List<string> left) Unpack(byte[] card, string dir, List<string> were, Dictionary<string, string> was, string before)
    {
        var left = new List<string>(); var now = Read(card); if (now == null) return (false, left); Mend(dir); bool news = false; string At(string n) => Path.Combine(dir, n); var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool Mine(string n) => was.TryGetValue(n, out var h) && h == Sum1(At(n));
        if (!Ready(dir)) { var h = new byte[8192]; Array.Fill(h, (byte)0xFF); Head().CopyTo(h, 0); Directory.CreateDirectory(dir); File.WriteAllBytes(At("_pcsx2_superblock"), h); }
        void Keep(string n) { var to = Path.Combine(before, n); Delete(to); Copy(At(n), to); }
        foreach (var k in now.Where(k => k.Kids != null))
        {
            var n = Clean(k.Name); if (n.Trim('_') == "" || Ours(n)) continue; if (!done.Add(n)) { left.Add(n); continue; } bool there = Directory.Exists(At(n)); if (there && Load(At(n)).Same(k)) continue;
            if (there && !(were.Contains(n) && Mine(n))) { left.Add(n); continue; }   // (it had not fitted on the card, and the game made another; or saved alone since)
            if (there) Keep(n); string fresh = At(New + n), old = At(Old + n); Store(k, fresh); if (there) Move(At(n), old);
            try { Move(fresh, At(n)); } catch when (there) { Move(old, At(n)); throw; } if (there) Delete(old); news = true;
        }
        foreach (var n in were.Where(n => Directory.Exists(At(n)) && !done.Contains(n) && Mine(n))) { Keep(n); Move(At(n), At(Gone + n)); Delete(At(Gone + n)); news = true; }
        return (news, left);
    }
    static void Copy(string from, string to) { Directory.CreateDirectory(to); foreach (var f in Directory.EnumerateFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true); foreach (var d in Directory.EnumerateDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d))); }
}
