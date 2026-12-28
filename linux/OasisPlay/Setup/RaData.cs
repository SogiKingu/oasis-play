// What a RetroAchievements account has done, read with the sign-in the emulators use (the user and the token; no other key, nothing sent but
// the questions): the points, every game with something unlocked, and one game's achievements. For Settings > Playing > Achievements (RaSignIn.cs).
// Kept in memory for five minutes; the small pictures in Tools/cache/ra. OASIS_FAKE_RA: a test's answers (a folder: <r>[-<c or g>].json).
using System.Text.Json.Nodes;

namespace OasisPlay.Setup;

public static class RaData
{
    public sealed record Game(int Id, string Title, string System, int Got, int Of, string Icon);
    public sealed record Ach(string Title, string Text, int Points, string Badge, bool Got);
    public sealed record All(string User, string Avatar, int Hard, int Soft, List<Game> Games, int Missed);
    /// the site said no to the kept sign-in (a year unused, or the password changed)
    public sealed class SignInOver : Exception { public SignInOver() : base("the sign-in is over") { } }

    // the site's numbers of the consoles played here
    static readonly (int id, string name)[] Consoles =
    {
        (7, "NES"), (3, "SNES"), (2, "Nintendo 64"), (16, "GameCube"), (19, "Wii"), (4, "Game Boy"), (6, "Game Boy Color"), (5, "Game Boy Advance"), (18, "Nintendo DS"), (78, "Nintendo DSi"),
        (11, "Master System"), (1, "Mega Drive"), (9, "Sega CD"), (10, "32X"), (15, "Game Gear"), (33, "SG-1000"), (39, "Saturn"), (40, "Dreamcast"),
        (12, "PlayStation"), (21, "PlayStation 2"), (41, "PSP"), (29, "MSX"), (25, "Atari 2600"), (51, "Atari 7800"), (27, "Arcade"),
    };
    const int OldClientNote = 101000001;   // (the site's own "unknown emulator" line in every list: not an achievement)
    static All? kept; static string keptFor = ""; static DateTime keptAt;

    public static string Ask(params (string k, string v)[] form)
    {
        if (Environment.GetEnvironmentVariable("OASIS_FAKE_RA") is { Length: > 0 } fake)
        {
            if (!Directory.Exists(fake)) return fake;
            string V(string k) => form.FirstOrDefault(f => f.k == k).v ?? ""; var n = V("r") + (V("c") + (V("r") == "gameinfolist" ? "" : V("g")) is { Length: > 0 } x ? "-" + x : "") + ".json";
            return File.Exists(Path.Combine(fake, n)) ? File.ReadAllText(Path.Combine(fake, n)) : "{\"Success\":true,\"Response\":{}}";
        }
        return Net.PostForm("https://retroachievements.org/dorequest.php", form.ToDictionary(f => f.k, f => f.v));
    }
    static JsonNode Get(params (string, string)[] form)
    {
        // (many questions one after another: the site sometimes answers with a page instead, 3 of 22 on his account; asked again after a moment)
        JsonNode? j = null;
        for (int i = 0; j == null; i++)
        {
            var t = Ask(form);
            if (t.TrimStart().StartsWith('{')) { j = JsonNode.Parse(t); break; }
            var title = System.Text.RegularExpressions.Regex.Match(t, "<title>([^<]{0,60})").Groups[1].Value.Trim();
            if (i == 3) throw new IOException("not an answer: " + (title != "" ? title : $"{t.Length} letters"));
            Ui.Log($"achievements: asked again ({title})"); Thread.Sleep(1500 * (i + 1));
        }
        if (j == null) throw new IOException("empty answer");
        if ((bool?)j["Success"] == true) return j;
        if ((string?)j["Code"] is "invalid_credentials" or "expired_token") throw new SignInOver();
        throw new IOException((string?)j["Error"] ?? "refused");
    }

    public static void Forget() { kept = null; }
    /// what is on the page is over five minutes old (or was not all read)
    public static bool Old => kept == null || (DateTime.Now - keptAt).TotalMinutes >= 5;
    /// read again when it is older than five minutes; runs in the background (throws: no internet, SignInOver)
    public static All Read(string user, string token)
    {
        if (kept is { } k && keptFor == user && (DateTime.Now - keptAt).TotalMinutes < 5) return k;
        var me = Get(("r", "login2"), ("u", user), ("t", token));
        var got = new List<(int id, string sys, int got, int of)>(); int missed = 0; Exception? last = null;
        Parallel.For(0, Consoles.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
        {
            var (id, name) = Consoles[i];
            try
            {
                if (Get(("r", "allprogress"), ("u", user), ("t", token), ("c", id.ToString()))["Response"] is not JsonObject o) return;   // (nothing there: an empty list, not an object)
                foreach (var (g, v) in o) if ((int?)v?["Unlocked"] is > 0 and var n) lock (got) got.Add((int.Parse(g), name, n, (int?)v!["Achievements"] ?? n));
            }
            catch (Exception x) { lock (got) { missed++; last = x; } }
        });
        if (missed == Consoles.Length) throw last!;
        if (missed > 0) Ui.Log($"achievements: {missed} consoles not read: {last!.Message}");
        var names = new Dictionary<int, (string title, string icon)>();
        foreach (var part in got.Select(g => g.id).Distinct().Chunk(90))
            foreach (var g in Get(("r", "gameinfolist"), ("g", string.Join(",", part)))["Response"] as JsonArray ?? new())
                names[(int)g!["ID"]!] = ((string?)g["Title"] ?? "", (string?)g["ImageUrl"] ?? "");
        // the furthest first; the same: more achievements first
        var games = got.Where(g => names.ContainsKey(g.id)).Select(g => new Game(g.id, names[g.id].title, g.sys, Math.Min(g.got, g.of), g.of, names[g.id].icon))
            .OrderByDescending(g => (double)g.Got / Math.Max(1, g.Of)).ThenByDescending(g => g.Got).ThenBy(g => g.Title, StringComparer.OrdinalIgnoreCase).ToList();
        Ui.Log($"achievements: {games.Count} games with something unlocked");
        var all = new All((string?)me["User"] ?? user, (string?)me["AvatarUrl"] ?? "", (int?)me["Score"] ?? 0, (int?)me["SoftcoreScore"] ?? 0, games, missed);
        if (missed == 0) { kept = all; keptFor = user; keptAt = DateTime.Now; }
        return all;
    }
    /// one game's achievements, the unlocked first
    public static List<Ach> Of(string user, string token, int game)
    {
        var g = game.ToString(); JsonNode? list = null, mine = null;
        Parallel.Invoke(() => list = Get(("r", "patch"), ("u", user), ("t", token), ("g", g)), () => mine = Get(("r", "unlocks"), ("u", user), ("t", token), ("g", g), ("h", "0")));
        var have = (mine!["UserUnlocks"] as JsonArray ?? new()).Select(x => (int)x!).ToHashSet();
        return (list!["PatchData"]?["Achievements"] as JsonArray ?? new()).Where(a => (int?)a!["ID"] is var id && id != OldClientNote && (int?)a["Flags"] is null or 3)
            .Select(a => { bool h = have.Contains((int)a!["ID"]!); return new Ach((string?)a["Title"] ?? "", (string?)a["Description"] ?? "", (int?)a["Points"] ?? 0, (string?)a[h ? "BadgeURL" : "BadgeLockedURL"] ?? "", h); })
            .OrderByDescending(a => a.Got).ToList();
    }

    /// a small picture of the site's, kept on the disk; null: not there
    public static string? Picture(string url)
    {
        if (!url.StartsWith("https://media.retroachievements.org/") && !url.StartsWith("https://retroachievements.org/")) return null;
        try
        {
            var dir = Path.Combine(GameSetting.TestStore ?? Path.Combine(Paths.Root, "Tools", "cache"), "ra"); Directory.CreateDirectory(dir);
            var f = Path.Combine(dir, string.Concat(new Uri(url).AbsolutePath.Trim('/').Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_')));
            if (File.Exists(f) && new FileInfo(f).Length > 0) return f;
            var t = f + "." + Guid.NewGuid().ToString("N")[..6]; try { Net.Download(url, t); File.Move(t, f, true); } finally { try { File.Delete(t); } catch { } }
            return f;
        }
        catch (Exception x) { Ui.Log("achievements: picture: " + x.Message); return null; }
    }
}
