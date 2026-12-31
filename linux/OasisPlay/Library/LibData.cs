// What the game browser shows: the files ES-DE read (Oasis Play used ES-DE until 0.23), still made in the same place, so a player keeps everything
//   systems:  <root>/ES-DE/ES-DE/custom_systems/es_systems.xml (written by the setup: build-esde.ps1 / GameList.cs)
//   games:    <root>/ES-DE/ES-DE/gamelists/<system>/gamelist.xml (names, Arabic descriptions, favourites, last played...)
//   pictures: <root>/ES-DE/ES-DE/downloaded_media/<system>/<covers|screenshots|titlescreens>/<game>.png
//   systems' maker, year and kind: Oasis Play's system pictures and facts (Tools/GameLauncher/esde-theme/system/metadata/<theme>.xml; Theme.SharedDir)
// The "multiplayer" list is a system too (the setup makes it), and so is "favorites": every game marked △, from every system (made here). The "settings", "exit" and "players" tiles ES-DE had are left out:
// the browser has them in its menu (☰).
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml;

namespace OasisPlay.Library;

public sealed class LibGame
{
    public string File = "", Rel = "", Name = "", Desc = "", Genre = "", Developer = "", Publisher = "", Players = "", Year = "", LastPlayed = "";
    public double Rating = -1; public bool Favorite, Kid; public int PlayCount;
    public string? Cover, Shot, Title;   // pictures found (null: none)
    public CoverWord[]? Words; public bool Banded;   // the words on its cover ("Arabic", "Disc 2": CoverMark.cs), and whether an old green band is still in the picture
    public LibSystem? From;              // the system it is in (a game in the favourites list starts, and is saved, there)
    public LibSystem? Group;             // a list with games of every device (favourites, multiplayer): the device it is shown under
}

public sealed class LibSystem
{
    public string Name = "", FullName = "", Theme = "", Dir = "", Command = "", Maker = "", Year = "", Kind = "", Desc = "", Color = "";
    public List<LibGame> Games = new();
    public bool Tile => Name is "settings" or "exit" or "players";   // a tile that does something, not a list of games
}

public static class LibData
{
    static string EsData => Path.Combine(Paths.Root, "ES-DE", "ES-DE");

    /// a child's account is playing ("Who are you?" picked one): only the games marked for children, and no Settings in the menu,
    /// like ES-DE's kid mode before. (The game lists mark every game for children, kidgame; one taken off them stays off here.)
    public static bool KidsOnly { get; private set; }
    static bool ChildPlaying()
    {
        try { if (!Players.AccountsOn()) return false; var (_, cur, players) = Players.Load(); return Players.Kind(players.FirstOrDefault(p => p.id == cur)) == "child"; }
        catch (Exception e) { Ui.Log("library: child: " + e.Message); return false; }
    }

    /// every system's name, the ones without games too (a friend's invite to a game that is not here)
    public static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Names = new();

    /// every system with games, in ES-DE's order (game systems by name, then the multiplayer list), and how long it took
    public static (List<LibSystem> list, long ms) Load()
    {
        var sw = Stopwatch.StartNew(); var list = new List<LibSystem>();
        KidsOnly = ChildPlaying();
        var f = Path.Combine(EsData, "custom_systems", "es_systems.xml");
        if (!System.IO.File.Exists(f)) { Ui.Log("library: no " + f); return (list, sw.ElapsedMilliseconds); }
        var doc = new XmlDocument(); doc.Load(f);
        var tasks = new List<Task<LibSystem?>>();
        foreach (XmlElement s in doc.SelectNodes("/systemList/system")!)
        {
            var sys = new LibSystem
            {
                Name = s["name"]?.InnerText ?? "", FullName = s["fullname"]?.InnerText ?? "", Theme = s["theme"]?.InnerText ?? "",
                Command = s.SelectSingleNode("command")?.InnerText ?? "",
                Dir = (s["path"]?.InnerText ?? "").Replace("%ROMPATH%", Paths.Games).Replace('\\', Path.DirectorySeparatorChar)
            };
            if (sys.FullName != "") Names[sys.Name] = sys.FullName;
            if (sys.Name is "" or "settings" or "exit" or "players") continue;   // (ES-DE's tiles: in the menu here)
            tasks.Add(Task.Run(() => { try { Games(sys); Info(sys); return sys.Games.Count > 0 ? sys : null; } catch (Exception e) { Ui.Log($"library {sys.Name}: {e.Message}"); return null; } }));
        }
        foreach (var t in tasks) if (t.Result is { } s) list.Add(s);
        int Order(LibSystem s) => s.Name == "multiplayer" ? 2 : 1;
        list = list.OrderBy(Order).ThenBy(s => s.FullName, StringComparer.OrdinalIgnoreCase).ToList();
        Multiplayer(list);
        Collections(list);
        return (list, sw.ElapsedMilliseconds);
    }

    public const string Fav = "favorites", All = "all", Recent = "recent", Search = "search";
    /// a system with its own games (not a list made from the others, not a tile)
    public static bool Real(LibSystem s) => !s.Tile && s.Name is not (Fav or "multiplayer" or "bench" or All or Recent or Search);

    /// the lists first in the row: All (every game, by device), Favourites, Last played (the last 20)
    public static void Collections(List<LibSystem> list)
    {
        var games = list.Where(Real).SelectMany(s => s.Games).ToList();
        foreach (var g in games) g.Group = g.From;
        var all = list.FirstOrDefault(s => s.Name == All);
        if (games.Count == 0) { if (all != null) list.Remove(all); }
        else
        {
            if (all == null) { all = new LibSystem { Name = All, Theme = All, FullName = Lang.Tr("الكل", "All") }; list.Insert(0, all); }
            Divide(list, games); all.Games = games;
        }
        Favorites(list); Recents(list);
        // the multiplayer list right after them (the chips: All, Favourites, Last played, Multiplayer, then the systems)
        if (list.FirstOrDefault(s => s.Name == "multiplayer") is { } mp)
        {
            list.Remove(mp); int at = 0;
            for (int i = 0; i < list.Count; i++) if (list[i].Name is All or Fav or Recent) at = i + 1;
            list.Insert(at, mp);
        }
    }
    /// what was played last, first (20 at most); there while one was played at least
    public static void Recents(List<LibSystem> list)
    {
        var games = list.Where(Real).SelectMany(s => s.Games).Where(g => g.LastPlayed != "")
            .OrderByDescending(g => g.LastPlayed, StringComparer.Ordinal).Take(20).ToList();
        foreach (var g in games) g.Group = g.From;
        var rec = list.FirstOrDefault(s => s.Name == Recent);
        if (games.Count == 0) { if (rec != null) list.Remove(rec); return; }
        if (rec == null)
        {
            rec = new LibSystem { Name = Recent, Theme = Recent, FullName = Lang.Tr("آخر ما لعبت", "Last played") };
            int at = list.FindIndex(s => s.Name == Fav); if (at < 0) at = list.FindIndex(s => s.Name == All);   // (after them, before Multiplayer)
            list.Insert(at + 1, rec);
        }
        rec.Games = games;
    }
    /// the search: every game whose name (or its device's name) has the words, by name
    public static LibSystem Find(List<LibSystem> list, string q)
    {
        var s = new LibSystem { Name = Search, Theme = Search, FullName = Lang.Tr("البحث", "Search") };
        q = q.Trim(); if (q == "") return s; s.FullName += ": \u2068" + q + "\u2069";   // (the words too: a big size has no room for the box they are written in)
        s.Games = list.Where(Real).SelectMany(x => x.Games)
            .Where(g => g.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || (g.From?.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                || (q.Length > 2 && g.From?.Name == "pcenginecd" && "pc engine cd".Contains(q, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();
        return s;
    }
    /// the favourites list kept up to date: every favourite of every system by name, just before the multiplayer list;
    /// there only while there is one at least
    public static void Favorites(List<LibSystem> list)
    {
        var games = list.Where(Real).SelectMany(s => s.Games).Where(g => g.Favorite)
            .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var g in games) g.Group = g.From;
        Divide(list, games);
        var fav = list.FirstOrDefault(s => s.Name == Fav);
        if (games.Count == 0) { if (fav != null) list.Remove(fav); return; }
        if (fav == null)
        {
            fav = new LibSystem { Name = Fav, Theme = Fav, FullName = Lang.Tr("المفضلة", "Favourites") }; Info(fav);
            list.Insert(list.FindIndex(s => s.Name == All) + 1, fav);   // (after All, or first)
        }
        fav.Games = games;
    }

    /// a list with every device's games: one device after the other, in the order the systems row shows them (each by name),
    /// a game of a device not there any more at the end
    public static void Divide(List<LibSystem> list, List<LibGame> games)
    {
        var at = new Dictionary<LibSystem, int>(); for (int i = 0; i < list.Count; i++) at[list[i]] = i;
        var sorted = games.OrderBy(g => g.Group != null && at.TryGetValue(g.Group, out var i) ? i : int.MaxValue).ToList();   // (stable: by name inside)
        games.Clear(); games.AddRange(sorted);
    }

    /// the multiplayer list (made by the setup for ES-DE): a game's device is the start of its file name ("psx - Crash Bash (USA).mp").
    /// ES-DE showed every device's games under a title row ("━━  Sony PlayStation  ━━", kept apart by sortname); this browser sorted
    /// them by name, so every device was mixed and the title rows were at the end. Now: the title rows left out, the games divided by
    /// device, and the screen shows the chosen game's device (LibraryView.Place) with a line where the next device starts.
    static void Multiplayer(List<LibSystem> list)
    {
        if (list.FirstOrDefault(s => s.Name == "multiplayer") is not { } mp) return;
        var byName = list.ToDictionary(s => s.Name);
        mp.Games.RemoveAll(g => g.Name.StartsWith("━━")); var own = new Dictionary<LibSystem, Dictionary<string, LibGame>>();
        foreach (var g in mp.Games)
        {
            var f = Path.GetFileName(g.Rel); int dash = f.IndexOf(" - ", StringComparison.Ordinal);
            g.Group = dash > 0 && byName.TryGetValue(f[..dash], out var s) ? s : null;
            // (the game itself: its words and pictures as in its own list, the copies this list keeps may be older)
            if (g.Group is not { } dev) continue; if (!own.TryGetValue(dev, out var l)) own[dev] = l = dev.Games.GroupBy(x => Path.ChangeExtension(x.Rel.StartsWith("./") ? x.Rel[2..] : x.Rel, null)!, StringComparer.OrdinalIgnoreCase).ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);
            if (l.TryGetValue(Path.ChangeExtension(f[(dash + 3)..], null)!.Replace(" ~ ", "/"), out var me)) { g.Words = me.Words; g.Banded = me.Banded; g.Cover = me.Cover ?? g.Cover; g.Shot = me.Shot ?? g.Shot; g.Title = me.Title ?? g.Title; }
        }
        Divide(list, mp.Games);
    }

    /// a game's pictures found again (they changed on the disk: «الغلاف غلط؟», LibraryCover.cs); sys: the list it is in
    public static void Repic(LibSystem sys, LibGame g)
    {
        var media = Path.Combine(EsData, "downloaded_media", sys.Name); var rel = g.Rel.StartsWith("./") ? g.Rel[2..] : g.Rel;
        var key = Path.ChangeExtension(rel, null)!.Replace('/', Path.DirectorySeparatorChar);
        string? Pic(string kind) { var p = Path.Combine(media, kind, key); return Pics.Find(Path.GetDirectoryName(p)!, Path.GetFileName(p)); }
        g.Cover = Pic("covers"); g.Shot = Pic("screenshots"); g.Title = Pic("titlescreens");
    }
    /// the system's games from its gamelist.xml (hidden ones left out), sorted by name like ES-DE, with their pictures
    static void Games(LibSystem sys)
    {
        var gl = Path.Combine(EsData, "gamelists", sys.Name, "gamelist.xml");
        if (!System.IO.File.Exists(gl)) return;
        var media = Path.Combine(EsData, "downloaded_media", sys.Name);
        // kind -> the files there (one folder read, not a check per game): by the very same name, and by it in other letters (Pics.cs)
        var pics = new Dictionary<string, (HashSet<string> same, Dictionary<string, string> any)>();
        foreach (var k in new[] { "covers", "screenshots", "titlescreens" })
        {
            var set = new HashSet<string>(StringComparer.Ordinal); var any = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); pics[k] = (set, any);
            var d = Path.Combine(media, k);
            if (Directory.Exists(d)) foreach (var p in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories)) { set.Add(p); any.TryAdd(p, p); }
        }
        string? Pic(string kind, string rel)
        {
            var (same, any) = pics[kind]; var at = Path.Combine(media, kind, rel);
            foreach (var e in Pics.Types) if (same.Contains(at + e)) return at + e;
            foreach (var e in Pics.Types) if (any.TryGetValue(at + e, out var p)) return p;
            return null;
        }
        var copies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // (the hidden "<game> - AR" / "- Mod" beside a game)
        using var r = XmlReader.Create(gl, new XmlReaderSettings { IgnoreComments = true, IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Ignore });
        while (r.ReadToFollowing("game"))
        {
            var g = new LibGame(); bool hidden = false;
            using var sub = r.ReadSubtree(); sub.Read(); sub.Read();   // <game>, then its first field
            while (!sub.EOF)
            {
                if (sub.NodeType != XmlNodeType.Element) { sub.Read(); continue; }
                var name = sub.Name; var v = sub.ReadElementContentAsString();   // (moves on to the next field by itself)
                switch (name)
                {
                    case "path": g.Rel = v; break;
                    case "name": g.Name = v; break;
                    case "desc": g.Desc = v; break;
                    case "genre": g.Genre = v; break;
                    case "developer": g.Developer = v; break;
                    case "publisher": g.Publisher = v; break;
                    case "players": g.Players = v; break;
                    case "releasedate": g.Year = v.Length >= 4 ? v[..4] : ""; break;
                    case "lastplayed": g.LastPlayed = v; break;
                    case "rating": if (double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var rt)) g.Rating = rt; break;
                    case "favorite": g.Favorite = v == "true"; break;
                    case "kidgame": g.Kid = v == "true"; break;
                    case "hidden": hidden = v == "true"; break;
                    case "playcount": int.TryParse(v, out g.PlayCount); break;
                }
            }
            if (hidden && Path.ChangeExtension(g.Rel, null) is { } hid && (hid.EndsWith(" - AR") || hid.EndsWith(" - Mod"))) copies.Add(hid.StartsWith("./") ? hid[2..] : hid);
            if (hidden || g.Rel == "" || (KidsOnly && !g.Kid)) continue;
            var rel = g.Rel.StartsWith("./") ? g.Rel[2..] : g.Rel;
            g.File = Path.IsPathRooted(rel) ? rel : Path.Combine(sys.Dir, rel.Replace('/', Path.DirectorySeparatorChar));
            if (g.Name == "") g.Name = Path.GetFileNameWithoutExtension(rel);
            var key = Path.ChangeExtension(rel, null)!.Replace('/', Path.DirectorySeparatorChar);
            g.Cover = Pic("covers", key); g.Shot = Pic("screenshots", key); g.Title = Pic("titlescreens", key);
            // (English: not the Arabic name the Arabic lists add after it, "Captain Tsubasa · الكابتن ماجد")
            if (Lang.En && g.Name.LastIndexOf(" · ", StringComparison.Ordinal) is > 0 and var dot && HasArabic(g.Name[dot..])) g.Name = g.Name[..dot];
            g.Desc = DescIn(sys.Name, rel, g.Name, g.Desc);   // (the story in the language shown: the list keeps one language only)
            g.From = sys; sys.Games.Add(g);
        }
        sys.Games.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        try { CoverMarks.Set(sys, copies); } catch (Exception x) { Ui.Log($"library: marks {sys.Name}: {x.Message}"); }
    }

    // ---------------- a game's story in the language shown. The lists (gamelist.xml) are written in one language when they are made
    // (Arabic on an Arabic setup), so English showed the Arabic story. English: our own texts' "en" (data/descriptions, the same story as the
    // Arabic one), else the game's info (metadata.json, then LaunchBox's in metadata-auto.json, by system and file), else none. Arabic: a list made in English
    // gets our Arabic texts by name (the same as the lists use). Never the other language.
    static bool HasArabic(string s) { foreach (var c in s) if (c is >= '\u0600' and <= '\u06FF') return true; return false; }
    static Dictionary<string, string>? enByFile, enByName; static readonly object enLock = new();
    /// (the systems are read side by side: read once, behind a lock, and only then shared)
    static void ReadEnglish()
    {
        lock (enLock) { if (enByName == null) ReadEnglishNow(); }
    }
    static void ReadEnglishNow()
    {
        var enByFile = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var enByName = new Dictionary<string, string>();
        // (Windows keeps them beside the scripts, Tools\GameLauncher; Linux in Tools; the person's own metadata.json first)
        foreach (var dir in new[] { Path.Combine(Paths.Root, "Tools", "GameLauncher"), Path.Combine(Paths.Root, "Tools") })
            foreach (var f in new[] { "metadata.json", "metadata-auto.json" })
                try
                {
                    var p = Path.Combine(dir, f); if (!System.IO.File.Exists(p)) continue;
                    if (System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(p)) is not System.Text.Json.Nodes.JsonArray arr) continue;
                    foreach (var e in arr)
                    {
                        var sy = (string?)e?["system"]; var fi = (string?)e?["file"]; var d = (string?)e?["desc"];
                        if (string.IsNullOrEmpty(sy) || string.IsNullOrEmpty(fi) || string.IsNullOrWhiteSpace(d) || HasArabic(d)) continue;
                        enByFile.TryAdd(sy + "|" + Path.GetFileName(fi), d.Trim());
                    }
                }
                catch (Exception x) { Ui.Log("library: english info: " + x.Message); }
        foreach (var text in Setup.GameList.DescTexts())
            try
            {
                var d = System.Text.Json.Nodes.JsonNode.Parse(text)!; var sy = (string?)d["system"];
                foreach (var g in d["games"]!.AsArray())
                {
                    var en = (string?)g?["en"]; if (string.IsNullOrEmpty(en)) continue;
                    foreach (var n in new[] { (string?)g!["title"] }.Concat(g["also"]?.AsArray().Select(a => (string?)a) ?? Enumerable.Empty<string?>()))
                        if (!string.IsNullOrEmpty(n)) enByName.TryAdd($"{sy}|{Setup.GameList.Norm(n)}", en);
                }
            }
            catch { }
        LibData.enByFile = enByFile; LibData.enByName = enByName;
    }
    static string DescIn(string sys, string rel, string name, string desc)
    {
        try
        {
            if (Lang.En)
            {
                if (desc != "" && !HasArabic(desc)) return desc;
                if (enByName == null) ReadEnglish();
                // (ours first: the same story the Arabic one tells; then the game's info from LaunchBox)
                foreach (var k in new[] { Setup.GameList.Norm(name), Setup.GameList.Norm(Path.GetFileNameWithoutExtension(rel)) })
                    if (k != "" && enByName!.TryGetValue(sys + "|" + k, out var d)) return d;
                return enByFile!.TryGetValue(sys + "|" + Path.GetFileName(rel), out var f) ? f : "";
            }
            if (desc == "" || HasArabic(desc)) return desc;
            var map = Setup.GameList.ArDesc().map;
            foreach (var k in new[] { Setup.GameList.Norm(name), Setup.GameList.Norm(Path.GetFileNameWithoutExtension(rel)) })
                if (k != "" && map.TryGetValue(sys + "|" + k, out var a)) return a;
            return desc;   // (no Arabic text for it: the English story stays, as the lists have it)
        }
        catch { return desc; }
    }

    /// the system's maker, year and kind (portable / home console), from today's theme (the Arabic kind when it has one)
    static void Info(LibSystem sys)
    {
        // (the language here decides, not the name ES-DE's list file has: "multiplayer-en" in an English setup)
        var th = sys.Theme.EndsWith("-en") ? sys.Theme[..^3] : sys.Theme;
        var f = (Lang.En ? new[] { th + "-en", th } : new[] { th }).Select(n => Path.Combine(Theme.MetadataDir, n + ".xml")).FirstOrDefault(System.IO.File.Exists);
        if (f == null) return;
        var x = System.IO.File.ReadAllText(f);
        string V(string tag, string text) { var m = Regex.Match(text, $"<{tag}>([^<]*)</{tag}>"); return m.Success ? m.Groups[1].Value.Trim() : ""; }
        sys.Maker = V("systemManufacturer", x); sys.Year = V("systemReleaseYear", x); sys.Kind = V("systemHardwareType", x);
        sys.Desc = Clean(V("systemDescription", x)); sys.Color = V("systemColor", x);
        if (!Lang.En)
        {
            var ar = Regex.Match(x, "<language name=\"ar_SA\">(.*?)</language>", RegexOptions.Singleline);
            if (ar.Success && V("systemHardwareType", ar.Groups[1].Value) is { Length: > 0 } k) sys.Kind = k;
            if (ar.Success && V("systemDescription", ar.Groups[1].Value) is { Length: > 0 } d) sys.Desc = Clean(d);
        }
    }

    /// a description from the theme's files: its paragraphs joined, the XML marks read (&amp; and the like)
    static string Clean(string v) => System.Net.WebUtility.HtmlDecode(Regex.Replace(v, @"\s*\n\s*", " ")).Trim();

    /// a game marked (or no longer marked) a favourite: kept in its gamelist.xml, the same place ES-DE keeps it
    public static bool SetFavorite(LibSystem sys, LibGame g, bool fav)
    {
        g.Favorite = fav;
        return Edit(sys, g, "favourite", (doc, e) =>
        {
            var f = e["favorite"];
            if (fav) { if (f == null) { f = doc.CreateElement("favorite"); e.AppendChild(f); } f.InnerText = "true"; }
            else if (f != null) e.RemoveChild(f);
        });
    }

    /// a game hidden from the children's accounts (Start menu > "Hide from children"), or shown to them again: kidgame in its
    /// gamelist.xml, "false" kept written so the lists made again leave it off (KidsOnly reads it)
    public static bool SetKid(LibSystem sys, LibGame g, bool kid)
    {
        g.Kid = kid;
        return Edit(sys, g, "for children", (doc, e) => { var k = e["kidgame"]; if (k == null) { k = doc.CreateElement("kidgame"); e.AppendChild(k); } k.InnerText = kid ? "true" : "false"; });
    }

    /// a game was played: its last time and how many times, in its gamelist.xml like ES-DE wrote them
    /// (the order "Last played" and each player's own lists come from these)
    public static bool Played(LibSystem sys, LibGame g, DateTime when)
    {
        g.LastPlayed = when.ToString("yyyyMMdd'T'HHmmss"); g.PlayCount++;
        return Edit(sys, g, "last played", (doc, e) =>
        {
            void Set(string tag, string v) { var x = e[tag]; if (x == null) { x = doc.CreateElement(tag); e.AppendChild(x); } x.InnerText = v; }
            Set("playcount", g.PlayCount.ToString()); Set("lastplayed", g.LastPlayed);
        });
    }

    /// Settings open as a program of their own made it smaller while this window has its old name: the new one. True: it was so
    public static bool Smaller(LibGame g)
    {
        try
        {
            if (g.File == "" || System.IO.File.Exists(g.File) || Directory.Exists(g.File) || Path.GetExtension(g.File) is not { Length: > 0 } ext) return false;
            foreach (var x in new[] { ".chd", ".rvz", ".wua", ".zar", ".zcci", ".zcxi" }) if (System.IO.File.Exists(g.File[..^ext.Length] + x)) { g.File = g.File[..^ext.Length] + x; g.Rel = g.Rel[..^ext.Length] + x; return true; }
        }
        catch (Exception e) { Ui.Log("library: smaller: " + e.Message); }
        return false;
    }
    /// one game's entry in its system's gamelist.xml changed and saved (a new file put in place, never half a file)
    static bool Edit(LibSystem sys, LibGame g, string what, Action<XmlDocument, XmlElement> change)
    {
        sys = g.From ?? sys;   // (a game of the favourites list: its own system's file)
        var gl = Path.Combine(EsData, "gamelists", sys.Name, "gamelist.xml");
        try
        {
            lock (Setup.GameList.Gate)   // (the start's jobs may be making the lists again)
            {
            var doc = new XmlDocument { PreserveWhitespace = true }; doc.Load(gl);
            foreach (XmlElement e in doc.SelectNodes("/gameList/game")!)
            {
                if (e["path"]?.InnerText != g.Rel) continue;
                change(doc, e);
                var tmp = gl + ".tmp"; doc.Save(tmp); System.IO.File.Move(tmp, gl, true);
                return true;
            }
            }
            if (Smaller(g)) return Edit(sys, g, what, change);
            Ui.Log($"library: {g.Rel} not in {gl}");
        }
        catch (Exception x) { Ui.Log($"library: {what} not saved: " + x.Message); }
        return false;
    }

    /// a game for two or more on one screen (its "players": "2", "1-4", "1 - 2")
    public static bool Multi(LibGame g) => System.Text.RegularExpressions.Regex.Matches(g.Players, @"\d+").Any(m => int.TryParse(m.Value, out var n) && n >= 2);

    /// "لعبتين", "5 ألعاب", "120 لعبة" (Arabic counts), "12 games"
    public static string Count(int n)
    {
        return n == 0 && !Lang.En ? "ما فيه ألعاب" : Lang.Games(n);   // (Lang.Num: the one count helper)
    }

    // ---------------- speed test: a made-up system with many games and covers (library --bench N)
    /// N games with made-up names and descriptions, and a cover each (drawn once into the cache folder, kept for the next test)
    public static LibSystem Bench(int n, Action<string> say)
    {
        var dir = Path.Combine(Path.GetTempPath(), "oasis-bench-covers"); Directory.CreateDirectory(dir);
        var sys = new LibSystem { Name = "bench", FullName = "Speed test", Theme = "snes", Maker = "Oasis Play", Year = "2026", Kind = Lang.Tr("تجربة", "Test") };
        var rnd = new Random(7); string[] w = { "Dragon", "Quest", "Star", "Legend", "Night", "Castle", "Sky", "Racer", "Ninja", "Island", "Hero", "Shadow", "Tale", "Kingdom", "Storm" };
        var sw = Stopwatch.StartNew(); int made = 0;
        Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount - 1) }, i =>
        {
            var f = Path.Combine(dir, $"cover-{i:00000}.png"); if (System.IO.File.Exists(f)) return;
            MakeCover(f, i); Interlocked.Increment(ref made);
        });
        for (int i = 0; i < n; i++)
        {
            var name = $"{w[rnd.Next(w.Length)]} {w[rnd.Next(w.Length)]} {i + 1}";
            sys.Games.Add(new LibGame
            {
                Name = name, Rel = name, File = name, Year = (1985 + i % 30).ToString(), Genre = "Action", Developer = "Studio " + (i % 40), Publisher = "Publisher " + (i % 25), Players = (1 + i % 4).ToString(), Rating = (i % 10) / 10.0,
                Desc = "لعبة تجربة رقم " + (i + 1) + ": وصف عربي طويل شوي عشان نشوف كيف ينكتب النص ويلتف على أكثر من سطر، مع كلمات English في النص مثل Super Mario: بدون ما تخترب الجملة.",
                Cover = Path.Combine(dir, $"cover-{i:00000}.png"), Shot = Path.Combine(dir, $"cover-{i:00000}.png")
            });
        }
        say($"bench: {n} games, {made} covers drawn in {sw.ElapsedMilliseconds} ms ({dir})");
        return sys;
    }
    static void MakeCover(string file, int i)
    {
        // 512 x 720 like a real box cover (libretro-thumbnails' are about this size), a colour and the number
        using var bmp = new SkiaSharp.SKBitmap(512, 720);
        using var c = new SkiaSharp.SKCanvas(bmp);
        var hue = i * 37 % 360;
        c.Clear(SkiaSharp.SKColor.FromHsl(hue, 55, 38));
        using var p = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColor.FromHsl((hue + 180) % 360, 60, 70), IsAntialias = true };
        c.DrawCircle(256, 300, 150 + i % 60, p);
        using var tp = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.White, IsAntialias = true, TextSize = 90, TextAlign = SkiaSharp.SKTextAlign.Center };
        c.DrawText((i + 1).ToString(), 256, 640, tp);
        using var img = SkiaSharp.SKImage.FromBitmap(bmp); using var data = img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 90);
        using var fs = System.IO.File.Create(file); data.SaveTo(fs);
    }
}
