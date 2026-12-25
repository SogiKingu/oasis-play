// Is each game's cover this game's? («دوّر وحمّل» in Settings > Check and fix, after the missing covers came: Repair.cs; Windows and Linux.)
// Until 0.32.0 only games without a cover were looked at, and a wrong one stayed for ever.
//   1. Whose picture it is, without downloading any: libretro's list has every picture's id and LaunchBox's database every picture's check
//      sum. This game's (by any of its names): right. Another game's while this one has its own: the right one is fetched first, then takes
//      its place; the old one goes to Backup/replaced-pictures (CoverFix.Swap), and its screenshot and title screen when they are that
//      other game's too. This game has none in the libraries: the wrong one goes only when the numbers say it is another part of the
//      series ("Home Alone" on "Home Alone 2"); else it stays, the two names may well be one game.
//   2. A picture neither of them knows (the person's own, an older or a changed one) is compared by eye with this game's known covers. Alike:
//      right. Not alike: never changed by itself, it is shown to the person beside the one it could have (Doubts: Repair.cs draws them),
//      who changes it or keeps it.
// Tools/covers-right.json remembers the pictures seen as right or kept, by their id: changed since, they are looked at again.
using System.Text.Json.Nodes;

namespace OasisPlay.Setup;

public static class CoverCheck
{
    static string EsData => Path.Combine(Paths.Root, "ES-DE", "ES-DE");
    static string RightFile => Path.Combine(Paths.Root, "Tools", "covers-right.json");
    const double Alike = 0.35;   // (measured on 50 covers: the same art 0.55 to 1, other games' covers 0.1 in the middle; between them it asks)

    /// a cover that may be another game's: what the person is shown
    public sealed record Doubt(string Sys, string Rel, string Name, string Now, string Id, CoverFind.Choice New);
    public static List<Doubt> Doubts { get; private set; } = new();
    /// changed: how many wrong covers were put right; gone: taken away with no right one; failed: a list could not be read
    public record Result(int Changed, int Gone, bool Failed);

    static Dictionary<string, string> Right() { try { return JsonNode.Parse(File.ReadAllText(RightFile))!.AsObject().ToDictionary(p => p.Key, p => (string)p.Value!); } catch { return new(); } }
    static void SaveRight(Dictionary<string, string> m)
    {
        var o = new JsonObject(); foreach (var (a, b) in m.OrderBy(x => x.Key, StringComparer.Ordinal)) o[a] = b;
        Directory.CreateDirectory(Path.GetDirectoryName(RightFile)!); File.WriteAllText(RightFile + ".new", o.ToJsonString()); File.Move(RightFile + ".new", RightFile, true);
    }
    /// the person said this one stays
    public static void Keep(Doubt d) { var m = Right(); m[$"{d.Sys}|{d.Rel}"] = d.Id; SaveRight(m); Doubts.Remove(d); }
    /// the person said the other one
    public static bool Change(Doubt d)
    {
        if (!CoverFind.Put(d.Sys, d.Rel, d.New, keepOthers: true)) return false;
        Doubts.Remove(d); return true;
    }

    /// the picture that says which game it is: the clean original of one with a label drawn on it, else the game's own
    static string? PictureOf(string sys, string rel)
    {
        var b = Path.GetFileNameWithoutExtension(rel); var sub = Path.GetDirectoryName(rel) ?? "";
        if (sub == "" && Path.Combine(Paths.Root, "Backup", "arabic-covers", sys, "covers", b + ".png") is var o && File.Exists(o)) return o;
        return Pics.Find(Path.Combine(EsData, "downloaded_media", sys, "covers", sub), b);
    }
    static List<(string rel, string name)> Games(string sys)
    {
        var l = new List<(string, string)>();
        try
        {
            foreach (var e in System.Xml.Linq.XDocument.Load(Path.Combine(EsData, "gamelists", sys, "gamelist.xml")).Root!.Elements("game"))
            {
                if ((string?)e.Element("hidden") == "true") continue; var n = (string?)e.Element("name") ?? ""; if (n.IndexOf(" · ", StringComparison.Ordinal) is > 0 and var dot) n = n[..dot];
                var p = ((string?)e.Element("path") ?? "").Replace('\\', '/'); l.Add((p.StartsWith("./") ? p[2..] : p, n));
            }
        }
        catch { }
        return l;
    }

    /// the check; step(system, n, of); dry: only says what it would do
    public static Result Run(Action<string> log, Action<string, int, int>? step = null, bool dry = false)
    {
        int changed = 0, gone = 0; bool failed = false; var doubts = new List<Doubt>(); var right = Right(); var own = Media.OwnNames(); var clock = System.Diagnostics.Stopwatch.StartNew();
        bool lb = LbIndex.Ready; var systems = Media.Systems().Select(s => s.name).Where(s => Media.HasLibrary(s) || GameList.Platforms.ContainsKey(s)).ToList(); int at = 0;
        foreach (var sys in systems)
        {
            step?.Invoke(sys, ++at, systems.Count);
            var games = Games(sys).Select(g => (g.rel, g.name, pic: PictureOf(sys, g.rel))).Where(g => g.pic != null).ToList(); if (games.Count == 0) continue;
            Dictionary<string, List<(string repo, string name)>>? index = null; Dictionary<string, List<string>>? ids = null;
            if (Media.HasLibrary(sys)) { (index, var no) = Media.Library(sys); if (no) { failed = true; log($"covers' check: {sys}: libretro's list could not be read"); if (!lb) continue; } ids = Media.Ids(sys); if (ids == null) failed = true; }
            var names = lb ? new LbIndex.Names(sys) : null; var sums = new Dictionary<uint, List<LbIndex.Game>>();
            if (lb) foreach (var g in LbIndex.Of(sys)) foreach (var p in g.Pics) if (p.Kind == "covers" && p.Crc != 0) { if (!sums.TryGetValue(p.Crc, out var l)) sums[p.Crc] = l = new(); if (!l.Contains(g)) l.Add(g); }
            int fine = 0, asked = 0, unknown = 0; var look = new List<(string rel, string name, string pic, string id, List<CoverFind.Choice> to)>();
            foreach (var (rel, name, pic) in games)
            {
                try
                {
                    var bytes = File.ReadAllBytes(pic!); var id = Media.PictureId(bytes); var key = $"{sys}|{rel}"; if (right.GetValueOrDefault(key) == id) { fine++; continue; }
                    var file = Path.GetFileName(rel); var mine = new[] { own.GetValueOrDefault($"{sys}|{file}"), name, Media.Base(file) }.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!).Distinct().ToList();
                    var isOf = ids?.GetValueOrDefault(id) ?? new(); var isLb = sums.GetValueOrDefault(RomPatch.Crc32(bytes, 0, bytes.Length)) ?? new();
                    var to = CoverFind.Right(mine, index, names);
                    if (isOf.Count + isLb.Count == 0) { if (to.Count > 0) look.Add((rel, name, pic!, id, to)); else unknown++; continue; }
                    // whose it is: the names it goes by in both libraries (one's name asks the other: "Nemesis 2" and "Gradius 2" are one game there)
                    var its = isOf.Concat(isLb.SelectMany(g => g.Names)).Concat(isOf.Select(n => names?.Exact(new[] { n })).Where(g => g != null).SelectMany(g => g!.Names)).Select(Media.Norm).Where(k => k != "").ToHashSet();
                    var ours = mine.Concat(names?.Find(mine)?.Names ?? new()).Concat(to.Select(c => c.Name)).Select(Media.Norm).Where(k => k != "").ToHashSet();
                    ours.UnionWith(mine.Select(n => Media.Also(Media.Norm(n))).Where(a => a != null)!);
                    if (its.Overlaps(ours)) { fine++; continue; }
                    var was = isOf.FirstOrDefault() ?? isLb[0].Name;
                    bool other = ours.Any(o => its.Any(i => OldCovers.OtherNumber(o, i) || OldCovers.OtherNumber(i, o)));
                    if (to.Count == 0 && !other) { unknown++; log($"covers' check: {sys}/{rel}: has the cover of \"{was}\", and none of its own is known: left"); continue; }
                    log($"covers' check: {sys}/{rel}: has the cover of \"{was}\"; {(to.Count > 0 ? "its own: \"" + to[0].Name + "\"" : "no other: its name instead")}");
                    if (dry) { if (to.Count > 0) changed++; else gone++; continue; }
                    if (to.Count == 0) { CoverFix.NoCover(sys, rel); gone++; continue; }
                    // its other pictures: that game's too, or what the person put there
                    bool theirs = Theirs(sys, rel, isOf, isLb);
                    bool done = false; foreach (var c in CoverFind.Cleanest(to).Take(4)) if (CoverFind.Put(sys, rel, theirs ? c : new() { Name = c.Name, Note = c.Note, Cover = c.Cover }, keepOthers: true)) { done = true; break; }
                    if (done) changed++; else failed = true;
                }
                catch (Exception x) { log($"covers' check: {sys}/{rel}: {x.Message}"); }
            }
            // the ones neither library knows, by eye (their known covers are fetched: a few at a time)
            var seen = new System.Collections.Concurrent.ConcurrentBag<(string rel, string id)>(); var odd = new System.Collections.Concurrent.ConcurrentBag<Doubt>(); int net = 0;
            Parallel.ForEach(look, new ParallelOptions { MaxDegreeOfParallelism = 4 }, g =>
            {
                try
                {
                    var me = Eye.Of(g.pic); if (me == null) return; double best = -1; CoverFind.Choice? first = null; int had = 0;
                    foreach (var c in g.to.Take(10))
                    {
                        if (had >= 6) break; if (CoverFind.Look(c.Cover) is not { } f || Eye.Of(f) is not { } it) continue;
                        had++; first ??= c; best = Math.Max(best, Eye.Alike(me, it)); if (best >= Alike) break;
                    }
                    if (had == 0) { Interlocked.Increment(ref net); return; }
                    if (best >= Alike) { seen.Add((g.rel, g.id)); return; }
                    odd.Add(new(sys, g.rel, g.name, g.pic, g.id, CoverFind.Cleanest(g.to)[0] is var clean && first == g.to[0] ? clean : first!)); log($"covers' check: {sys}/{g.rel}: not like its known covers ({best:0.00}): asked");
                }
                catch (Exception x) { log($"covers' check: {sys}/{g.rel}: {x.Message}"); }
            });
            fine += seen.Count; asked = odd.Count; doubts.AddRange(odd.OrderBy(d => d.Name)); if (net > 0) failed = true;
            if (!dry && seen.Count > 0) { foreach (var (rel, id) in seen) right[$"{sys}|{rel}"] = id; SaveRight(right); }
            log($"covers' check: {sys}: {games.Count} covers, {fine} right, {asked} to ask about, {unknown} not known");
        }
        Doubts = doubts; LbIndex.Drop(); CoverFind.Tidy(); log($"covers' check: {changed} put right, {gone} taken away, {doubts.Count} to ask about, {clock.Elapsed.TotalSeconds:0} s");
        return new(changed, gone, failed);
    }

    /// a picture from inside the game for each that has none, from both libraries (a game with none of its own under an edition's name takes the
    /// plain game's: the same game inside). Gives how many came
    public static int Shots(Action<string> log)
    {
        int got = 0; var own = Media.OwnNames(); bool lb = LbIndex.Ready;
        foreach (var sys in Media.Systems().Select(s => s.name).Where(s => Media.HasLibrary(s) || GameList.Platforms.ContainsKey(s)))
        {
            var dir = Path.Combine(EsData, "downloaded_media", sys, "screenshots");
            var none = Games(sys).Where(g => Pics.Find(Path.Combine(dir, Path.GetDirectoryName(g.rel) ?? ""), Path.GetFileNameWithoutExtension(g.rel)) == null).ToList(); if (none.Count == 0) continue;
            Dictionary<string, List<(string repo, string name)>>? index = null; if (Media.HasLibrary(sys)) (index, _) = Media.Library(sys); var names = lb ? new LbIndex.Names(sys) : null;
            foreach (var (rel, name) in none)
            {
                var tmp = Path.Combine(Path.GetTempPath(), "oasis-pictures-" + Guid.NewGuid().ToString("N")[..8]);
                try
                {
                    var file = Path.GetFileName(rel); var mine = new[] { own.GetValueOrDefault($"{sys}|{file}"), name, Media.Base(file) }.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!).Distinct().ToList();
                    var urls = CoverFind.Right(mine, index, names).SelectMany(c => c.Shots).ToList();
                    if (names?.Find(mine) is { } g) urls.AddRange(g.Of("screenshots").Take(3).Select(p => p.Url));   // (one with no cover there)
                    if (index != null) urls.AddRange(Media.PickAll(index, mine.Select(Media.Norm).Where(k => k != "").Distinct().ToList()).Select(p => Media.Url(p, "screenshots")));
                    foreach (var u in urls.Distinct().Take(8))
                    {
                        if (CoverFind.Look(u) is not { } f || !Media.IsPictureFile(f)) continue;
                        Directory.CreateDirectory(tmp); using (var s = File.OpenRead(f)) file = s.ReadByte() == 0x89 ? "screenshots.png" : "screenshots.jpg"; File.Copy(f, Path.Combine(tmp, file));
                        CoverFix.Swap(sys, rel, new[] { "screenshots" }, tmp); got++; log($"screenshots: {sys}/{rel}: {u}"); break;
                    }
                }
                catch (Exception x) { log($"screenshots: {sys}/{rel}: {x.Message}"); }
                finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
            }
        }
        LbIndex.Drop(); return got;
    }

    /// are this game's screenshot and title screen that other game's as well? (both unknown: no, they stay)
    static bool Theirs(string sys, string rel, List<string> isOf, List<LbIndex.Game> isLb)
    {
        var b = Path.GetFileNameWithoutExtension(rel); var sub = Path.GetDirectoryName(rel) ?? "";
        foreach (var kind in new[] { "screenshots", "titlescreens" })
        {
            var orig = Path.Combine(Paths.Root, "Backup", "arabic-covers", sys, kind, b + ".png");
            if ((sub == "" && File.Exists(orig) ? orig : Pics.Find(Path.Combine(EsData, "downloaded_media", sys, kind, sub), b)) is not { } f) return true;   // (none: that game's own may come)
            var bytes = File.ReadAllBytes(f); uint crc = RomPatch.Crc32(bytes, 0, bytes.Length);
            if (isLb.Any(g => g.Pics.Any(p => p.Kind == kind && p.Crc == crc))) return true;
            if (!Media.HasLibrary(sys)) continue; var id = Media.PictureId(bytes);
            foreach (var n in isOf.Take(3)) foreach (var u in Media.UrlsOf(sys, n, kind)) if (CoverFind.Look(u) is { } p && Media.PictureId(File.ReadAllBytes(p)) == id) return true;
        }
        return false;
    }

    /// how alike two pictures are to the eye: 1 the same, about 0 nothing in common. Both small (24 x 24), whole and with their edges cut (a
    /// frame, a strip at the side), each colour against its own middle
    static class Eye
    {
        const int N = 24; static readonly double[] Cuts = { 0, 0.06, 0.14 };
        public static float[][]? Of(string file)
        {
            using var bmp = SkiaSharp.SKBitmap.Decode(file); if (bmp == null) return null; using var img = SkiaSharp.SKImage.FromBitmap(bmp);
            return Cuts.Select(c =>
            {
                using var small = new SkiaSharp.SKBitmap(new SkiaSharp.SKImageInfo(N * 8, N * 8, SkiaSharp.SKColorType.Rgba8888, SkiaSharp.SKAlphaType.Opaque)); using (var cv = new SkiaSharp.SKCanvas(small))
                {
                    cv.Clear(SkiaSharp.SKColors.Black); using var p = new SkiaSharp.SKPaint { FilterQuality = SkiaSharp.SKFilterQuality.Medium };
                    cv.DrawImage(img, new SkiaSharp.SKRect((float)(bmp.Width * c), (float)(bmp.Height * c), (float)(bmp.Width * (1 - c)), (float)(bmp.Height * (1 - c))), new SkiaSharp.SKRect(0, 0, N * 8, N * 8), p);
                }
                var px = small.Bytes; int row = small.RowBytes; var a = new float[N * N * 3]; var mid = new float[3];
                for (int y = 0; y < N * 8; y++) for (int x = 0; x < N * 8; x++) for (int k = 0; k < 3; k++) a[(y / 8 * N + x / 8) * 3 + k] += px[y * row + x * 4 + k];
                for (int i = 0; i < a.Length; i++) mid[i % 3] += a[i] / (N * N);
                double len = 0; for (int i = 0; i < a.Length; i++) { a[i] -= mid[i % 3]; len += a[i] * (double)a[i]; }
                len = Math.Sqrt(len) + 1e-6; for (int i = 0; i < a.Length; i++) a[i] = (float)(a[i] / len);
                return a;
            }).ToArray();
        }
        public static double Alike(float[][] a, float[][] b) => a.Max(x => b.Max(y => { double s = 0; for (int i = 0; i < x.Length; i++) s += x[i] * y[i]; return s; }));
    }
}
