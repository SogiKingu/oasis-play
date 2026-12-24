// Moving over from EmuDeck and programs like it (RetroDECK, ES-DE, RetroBat, LaunchBox): what the setup takes besides the games
// (GamesFrom.cs), the BIOS (the BIOS folder scan) and the saves (ImportSaves.cs, Ryujinx's too). The same on Windows: Install-Steps.ps1
// runs "oasis-play migrate --root <root> --from <their games folder> --how keep|copy|move".
//   marks   favorites, play count and last played from their game lists (ES-DE's gamelist.xml, LaunchBox's Data/Platforms/*.xml) ->
//           Tools/marks-from-before.json; the game lists (GameList.Build, build-esde.ps1) put them once on the games with the same file
//           name, then the file is renamed .done (a favorite taken away later stays away)
//   Wii U   Cemu's updates and DLC (mlc01/usr/title/0005000e and 0005000c) -> our mlc01
//   Switch  mods: Ryujinx's mods/contents/<id>/<mod>, the yuzu family's load/<id>/<mod> -> Lichii's load/<ID>/<mod>
// how = the person's choice for the games: keep (a link to theirs, nothing copied, their program still has them), copy, move (cut: theirs
// moved over). Nothing of ours is overwritten: a title or mod we have already stays as it is.
//   videos  ES-DE's: noted here, taken in on the first start when our game lists are there (VideoImport.cs)
// Not taken (on purpose): pictures (ours are downloaded, with the Arabic names and descriptions), shader caches (made again),
// their emulators' own settings, RetroArch's per-game overrides.
using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace OasisPlay.Setup;

public static class Migrate
{
    static string H => Paths.Home;
    static bool Win => OperatingSystem.IsWindows();
    static string AppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    public static string MarksFile => Path.Combine(Paths.Root, "Tools", "marks-from-before.json");

    static string OurMlc => Win ? Path.Combine(Paths.Root, "Emulators", "Cemu", "mlc01") : EmuDirs.Mlc;
    static string OurLoad => Win ? Path.Combine(Paths.Root, "Emulators", "Lichii", "user", "load") : Path.Combine(EmuDirs.LiData, "load");
    static bool HaveCemu => Win ? Directory.Exists(Path.Combine(Paths.Root, "Emulators", "Cemu")) : File.Exists(Paths.Emu("Cemu.AppImage")) || Directory.Exists(OurMlc);
    static bool HaveLichii => Win ? Directory.Exists(Path.Combine(Paths.Root, "Emulators", "Lichii")) : Directory.Exists(EmuDirs.LiData) || File.Exists(Paths.Emu("Lichii.AppImage"));

    /// their program's folder from its games folder: EmuDeck's Emulation (roms), RetroBat (roms), LaunchBox (Games)
    static string HomeOf(string roms) => Path.GetDirectoryName(roms.TrimEnd('/', '\\')) ?? roms;

    public static void Run(string from, string how, Action<string> log)
    {
        if (how is not ("keep" or "copy" or "move")) how = "keep";
        log($"Moving over from {from} ({how})"); VideoImport.Later(from);
        try { Marks(from, log); } catch (Exception x) { log("   favorites: " + x.Message); }
        try { if (HaveCemu) WiiU(from, how, log); } catch (Exception x) { log("   Wii U updates and DLC: " + x.Message); }
        try { if (HaveLichii) SwitchMods(from, how, log); } catch (Exception x) { log("   Switch mods: " + x.Message); }
    }

    // ---------- favorites, play count, last played
    static IEnumerable<string> GamelistDirs(string from)
    {
        var home = HomeOf(from);
        var l = new List<string>();
        if (Win)
        {
            l.Add(Path.Combine(AppData, "EmuDeck", "EmulationStation-DE", "ES-DE", "gamelists"));
            l.Add(Path.Combine(H, "ES-DE", "gamelists"));
            l.Add(Path.Combine(home, "emulationstation", ".emulationstation", "gamelists"));   // RetroBat
            l.Add(Path.Combine(home, "tools", "EmulationStation-DE", "ES-DE", "gamelists"));
        }
        else
        {
            l.Add(Path.Combine(H, "ES-DE", "gamelists"));   // ES-DE and EmuDeck (its storage/es-de/gamelists links here)
            l.Add(Path.Combine(H, ".emulationstation", "gamelists"));   // older EmuDeck
            l.Add(Path.Combine(H, ".var/app/net.retrodeck.retrodeck/config/ES-DE/gamelists"));   // RetroDECK
            l.Add(Path.Combine(home, "storage", "es-de", "gamelists"));
        }
        return l.Where(Directory.Exists).DistinctBy(Paths.Real);
    }
    static void Marks(string from, Action<string> log)
    {
        var m = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        void Put(string path, bool fav, int count, string last)
        {
            var name = Path.GetFileName(path.Replace('\\', '/').TrimEnd('/')); if (name == "" || (!fav && count <= 0 && last == "")) return;
            if (!m.TryGetValue(name, out var o)) m[name] = o = new JsonObject();
            if (fav) o["favorite"] = "true";
            if (count > (int.TryParse((string?)o["playcount"], out var c) ? c : 0)) o["playcount"] = count.ToString();
            if (last != "" && string.CompareOrdinal(last, (string?)o["lastplayed"] ?? "") > 0) o["lastplayed"] = last;
        }
        int files = 0;
        void EsList(string f)
        {
            try
            {
                // ES-DE writes <alternativeEmulator> before <gameList>: two top elements, so the file is read inside one of ours
                var x = System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(f), @"^\s*<\?xml[^>]*\?>", "");
                foreach (var g in XDocument.Parse("<all>" + x + "</all>").Descendants("game"))
                    Put((string?)g.Element("path") ?? "", (string?)g.Element("favorite") == "true", int.TryParse((string?)g.Element("playcount"), out var n) ? n : 0, (string?)g.Element("lastplayed") ?? "");
                files++;
            }
            catch (Exception x) { log($"   {f}: {x.Message}"); }
        }
        foreach (var d in GamelistDirs(from)) foreach (var f in Directory.EnumerateFiles(d, "gamelist.xml", SearchOption.AllDirectories)) EsList(f);
        // a list next to the games (RetroBat, ES-DE's old way)
        if (Directory.Exists(from)) foreach (var sd in Directory.EnumerateDirectories(from)) { var f = Path.Combine(sd, "gamelist.xml"); if (File.Exists(f)) EsList(f); }
        // LaunchBox: Data/Platforms/<platform>.xml next to its Games folder
        var lb = Path.Combine(HomeOf(from), "Data", "Platforms");
        if (Directory.Exists(lb)) foreach (var f in Directory.EnumerateFiles(lb, "*.xml"))
            {
                try
                {
                    foreach (var g in XDocument.Load(f).Root?.Elements("Game") ?? Enumerable.Empty<XElement>())
                    {
                        var last = DateTime.TryParse((string?)g.Element("LastPlayedDate"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var t) ? t.ToString("yyyyMMdd'T'HHmmss") : "";
                        Put((string?)g.Element("ApplicationPath") ?? "", (string?)g.Element("Favorite") == "true", int.TryParse((string?)g.Element("PlayCount"), out var n) ? n : 0, last);
                    }
                    files++;
                }
                catch (Exception x) { log($"   {f}: {x.Message}"); }
            }
        if (m.Count == 0) { log($"   favorites: none ({files} game lists read)"); return; }
        var o = new JsonObject(); foreach (var (k, v) in m) o[k] = v;
        Directory.CreateDirectory(Path.GetDirectoryName(MarksFile)!);
        File.WriteAllText(MarksFile, o.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        log($"   favorites: {m.Values.Count(x => x["favorite"] != null)} favorites, {m.Values.Count(x => x["playcount"] != null)} play counts ({files} game lists read)");
    }
    /// for the game lists: the marks from before (file name -> favorite / playcount / lastplayed), null when there are none
    public static Dictionary<string, Dictionary<string, string>>? LoadMarks()
    {
        try
        {
            if (!File.Exists(MarksFile)) return null;
            var d = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var (k, v) in JsonNode.Parse(File.ReadAllText(MarksFile))!.AsObject())
                d[k] = v!.AsObject().ToDictionary(p => p.Key, p => (string?)p.Value ?? "");
            return d;
        }
        catch { return null; }
    }
    /// the game lists are made with them: not again (a favorite the player takes away later stays away)
    public static void MarksDone() { try { if (File.Exists(MarksFile)) File.Move(MarksFile, MarksFile + ".done", true); } catch { } }

    // ---------- keep / copy / move one folder (a title, a mod)
    static void Bring(string src, string dest, string how)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        if (how == "keep") { Link(dest, src); return; }
        if (how == "move")
        {
            try { Directory.Move(src, dest); return; } catch (IOException) { }   // (another drive: copied, then theirs deleted)
            CopyDir(src, dest); Directory.Delete(src, true); return;
        }
        CopyDir(src, dest);
    }
    static void Link(string link, string target)
    {
        if (!Win) { Directory.CreateSymbolicLink(link, target); return; }
        // Windows: a junction (a symbolic link needs the person's permission or developer mode)
        var p = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true });
        p!.WaitForExit(); if (!Directory.Exists(link)) throw new IOException("could not link " + link);
    }
    static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories)) { var t = Path.Combine(to, Path.GetRelativePath(from, f)); Directory.CreateDirectory(Path.GetDirectoryName(t)!); File.Copy(f, t, false); }
    }
    static bool SameDir(string a, string b) { try { return Paths.Real(a).TrimEnd('/', '\\').Equals(Paths.Real(b).TrimEnd('/', '\\'), Win ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal); } catch { return false; } }
    static bool InOurs(string p) { var r = Paths.Real(Paths.Root).TrimEnd('/', '\\') + Path.DirectorySeparatorChar; return (Paths.Real(p).TrimEnd('/', '\\') + Path.DirectorySeparatorChar).StartsWith(r, Win ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal); }

    // ---------- Wii U: Cemu's updates and DLC
    static IEnumerable<string> Mlcs(string from)
    {
        var home = HomeOf(from); var l = new List<string> { Path.Combine(from, "wiiu", "mlc01") };   // EmuDeck on Linux keeps it with the games
        if (Win) { l.Add(Path.Combine(AppData, "EmuDeck", "Emulators", "cemu", "mlc01")); l.Add(Path.Combine(AppData, "Cemu", "mlc01")); l.Add(Path.Combine(home, "emulators", "cemu", "mlc01")); }
        else
        {
            l.Add(Path.Combine(H, ".local/share/Cemu/mlc01")); l.Add(Path.Combine(H, ".var/app/info.cemu.Cemu/data/Cemu/mlc01"));
            foreach (var sx in new[] { Path.Combine(H, ".config/Cemu/settings.xml"), Path.Combine(H, ".var/app/info.cemu.Cemu/config/Cemu/settings.xml") })
                try { var p = XDocument.Load(sx).Root?.Element("mlc_path")?.Value; if (!string.IsNullOrEmpty(p)) l.Add(p); } catch { }
        }
        var found = l.Where(d => Directory.Exists(Path.Combine(d, "usr", "title")) && !SameDir(d, OurMlc) && !InOurs(d)).ToList();
        // EmuDeck's mlc01 sits in its Wii U games folder: a copy or a move of the games took it along into ours. That one goes first
        // and is moved (it is ours already), so a copy does not keep the updates twice
        var g = GamesMlc; if (Directory.Exists(Path.Combine(g, "usr", "title")) && !SameDir(g, OurMlc)) found.Insert(0, g);
        return found.DistinctBy(Paths.Real);
    }
    static string GamesMlc => Path.Combine(Paths.Root, "Games", "Wii U", "mlc01");
    static void WiiU(string from, string how, Action<string> log)
    {
        int n = 0, had = 0;
        foreach (var mlc in Mlcs(from))
            foreach (var kind in new[] { "0005000e", "0005000c" })   // updates, DLC
            {
                var dir = Path.Combine(mlc, "usr", "title", kind); if (!Directory.Exists(dir)) continue;
                foreach (var t in Directory.EnumerateDirectories(dir))
                {
                    var dest = Path.Combine(OurMlc, "usr", "title", kind, Path.GetFileName(t));
                    if (Directory.Exists(dest) || File.Exists(dest)) { had++; continue; }
                    try { Bring(t, dest, how != "keep" && SameDir(mlc, GamesMlc) ? "move" : how); n++; } catch (Exception x) { log($"   Wii U {Path.GetFileName(t)}: {x.Message}"); }
                }
            }
        if (n + had > 0) log($"   Wii U updates and DLC: {n} {(how == "keep" ? "linked" : how == "move" ? "moved" : "copied")}{(had > 0 ? $", {had} there already" : "")}");
    }

    // ---------- Switch: mods
    static IEnumerable<(string dir, bool ryu)> ModDirs(string from)
    {
        var home = HomeOf(from); var l = new List<(string, bool)>();
        var family = new[] { "eden", "yuzu", "citron", "suyu", "sudachi", "torzu" };
        if (Win)
        {
            l.Add((Path.Combine(AppData, "Ryujinx", "mods", "contents"), true));
            l.Add((Path.Combine(AppData, "EmuDeck", "Emulators", "Ryujinx", "portable", "mods", "contents"), true));
            foreach (var f in family) l.Add((Path.Combine(AppData, f, "load"), false));
            var emus = Path.Combine(AppData, "EmuDeck", "Emulators");
            if (Directory.Exists(emus)) foreach (var e in Directory.EnumerateDirectories(emus)) if (family.Any(f => Path.GetFileName(e).StartsWith(f, StringComparison.OrdinalIgnoreCase))) l.Add((Path.Combine(e, "user", "load"), false));
        }
        else
        {
            l.Add((Path.Combine(H, ".config/Ryujinx/mods/contents"), true)); l.Add((Path.Combine(H, ".var/app/org.ryujinx.Ryujinx/config/Ryujinx/mods/contents"), true));
            foreach (var f in family) { l.Add((Path.Combine(H, ".local/share", f, "load"), false)); l.Add((Path.Combine(home, "storage", f, "load"), false)); }
        }
        return l.Where(x => Directory.Exists(x.Item1) && !SameDir(x.Item1, OurLoad) && !InOurs(x.Item1)).DistinctBy(x => Paths.Real(x.Item1));
    }
    static void SwitchMods(string from, string how, Action<string> log)
    {
        int n = 0, had = 0;
        foreach (var (dir, _) in ModDirs(from))
            foreach (var t in Directory.EnumerateDirectories(dir))
            {
                var id = Path.GetFileName(t); if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[0-9A-Fa-f]{16}$")) continue;
                foreach (var mod in Directory.EnumerateDirectories(t))
                {
                    // a mod is a folder with romfs / exefs / cheats in it
                    if (!new[] { "romfs", "exefs", "cheats", "romfs_ext" }.Any(s => Directory.Exists(Path.Combine(mod, s)))) continue;
                    var dest = Path.Combine(OurLoad, id.ToUpperInvariant(), Path.GetFileName(mod));
                    if (Directory.Exists(dest)) { had++; continue; }
                    try { Bring(mod, dest, how); n++; } catch (Exception x) { log($"   Switch mod {id}/{Path.GetFileName(mod)}: {x.Message}"); }
                }
            }
        if (n + had > 0) log($"   Switch mods: {n} {(how == "keep" ? "linked" : how == "move" ? "moved" : "copied")}{(had > 0 ? $", {had} there already" : "")}");
    }

    // ---------- Switch system (firmware) the person had in Ryujinx: bis/system/Contents/registered/<name>.nca, a folder with the file in it
    // ("00") or the file itself. The setup counts it as there (not missing) and the install puts it in Lichii when Lichii has none.
    public static List<(string name, string file)> RyuFirmware()
    {
        var tops = Win ? new[] { Path.Combine(AppData, "Ryujinx"), Path.Combine(AppData, "EmuDeck", "Emulators", "Ryujinx", "portable") }
                       : new[] { Path.Combine(H, ".config/Ryujinx"), Path.Combine(H, ".var/app/org.ryujinx.Ryujinx/config/Ryujinx") };
        foreach (var t in tops)
        {
            var reg = Path.Combine(t, "bis", "system", "Contents", "registered"); if (!Directory.Exists(reg)) continue;
            var l = new List<(string, string)>();
            try
            {
                foreach (var e in Directory.EnumerateFileSystemEntries(reg, "*.nca"))
                {
                    var f = Directory.Exists(e) ? Path.Combine(e, "00") : e;
                    if (File.Exists(f)) l.Add((Path.GetFileName(e), f));
                }
            }
            catch { }
            if (l.Count > 0) return l;
        }
        return new();
    }
    public static void RyuFirmwareInto(string reg, Action<string> log)
    {
        try
        {
            if (Directory.Exists(reg) && Directory.EnumerateFiles(reg, "*.nca").Any()) return;
            var fw = RyuFirmware(); if (fw.Count == 0) return;
            Directory.CreateDirectory(reg); foreach (var (name, file) in fw) File.Copy(file, Path.Combine(reg, name), true);
            log($"   Switch firmware: {fw.Count} files from Ryujinx");
        }
        catch (Exception x) { log("   Switch firmware from Ryujinx: " + x.Message); }
    }

    // ---------- the games the program put in Steam one by one (EmuDeck's Steam ROM Manager): they start that program, not Oasis Play,
    // so the setup says they will not work with Oasis Play (they are not changed). Counted in every Steam user's shortcuts.vdf: an entry
    // that names the program or its folder.
    public static int SteamGames(string home, string name)
    {
        var steam = SteamHome.Dir(); if (steam == null) return 0;
        var marks = new[] { home, home.Replace('\\', '/'), home.Replace('/', '\\'), name, "Emulation/tools/launchers", "Emulation\\tools\\launchers" }.Where(m => m.Length > 3).Distinct().ToList();
        int n = 0;
        try
        {
            foreach (var u in Directory.GetDirectories(Path.Combine(steam, "userdata")))
            {
                var f = Path.Combine(u, "config", "shortcuts.vdf"); if (!File.Exists(f)) continue;
                var t = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(f));
                n += System.Text.RegularExpressions.Regex.Split(t, "\u0001appname\u0000", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Skip(1)
                    .Count(e => marks.Any(m => e.Contains(m, StringComparison.OrdinalIgnoreCase)));
            }
        }
        catch { }
        return n;
    }

    // ---------- RetroAchievements: the sign-in the person had in RetroArch before (user + token, never a password), for the setup's box:
    // kept instead of asking again (on Linux the RetroArch settings are the same file: an empty box would sign them out everywhere)
    public static (string user, string token, string from)? RaLogin()
    {
        var cfgs = new List<(string, string)>();
        if (Win)
        {
            cfgs.Add((Path.Combine(AppData, "EmuDeck", "Emulators", "RetroArch", "retroarch.cfg"), "EmuDeck"));
            cfgs.Add((Path.Combine(AppData, "RetroArch", "retroarch.cfg"), "RetroArch"));
            foreach (var d in DriveInfo.GetDrives().Where(d => { try { return d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable; } catch { return false; } }))
                cfgs.Add((Path.Combine(d.RootDirectory.FullName, "RetroBat", "emulators", "retroarch", "retroarch.cfg"), "RetroBat"));
        }
        else
        {
            cfgs.Add((Path.Combine(Paths.RetroArchDir, "retroarch.cfg"), "RetroArch"));
            cfgs.Add((Path.Combine(H, ".config/retroarch/retroarch.cfg"), "RetroArch"));
            cfgs.Add((Path.Combine(H, ".var/app/net.retrodeck.retrodeck/config/retroarch/retroarch.cfg"), "RetroDECK"));
        }
        foreach (var (f, name) in cfgs)
        {
            try
            {
                if (!File.Exists(f)) continue; string u = "", t = "";
                foreach (var line in File.ReadLines(f))
                {
                    var mm = System.Text.RegularExpressions.Regex.Match(line, "^\\s*cheevos_(username|token)\\s*=\\s*\"(.*)\"\\s*$"); if (!mm.Success) continue;
                    if (mm.Groups[1].Value == "username") u = mm.Groups[2].Value; else t = mm.Groups[2].Value;
                }
                if (u != "" && t != "") return (u, t, name);
            }
            catch { }
        }
        return null;
    }

    public static int Cli(string[] args)
    {
        string A(string k) => args.SkipWhile(a => a != k).Skip(1).FirstOrDefault() ?? "";
        if (A("--root") != "") Paths.RootOverride = A("--root");
        var logFile = Path.Combine(Paths.Root, "Tools", "migrate-log.txt");
        void Log(string m) { Console.WriteLine(m); try { File.AppendAllText(logFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss  ") + m + Environment.NewLine); } catch { } }
        if (A("--firmware") != "") { RyuFirmwareInto(A("--firmware"), Log); return 0; }   // (Windows Install-Steps.ps1: into Lichii's registered folder)
        if (args.Contains("--ra")) { var r = RaLogin(); Console.WriteLine(r is { } x ? $"{x.user}|{x.token}|{x.from}" : ""); return 0; }
        var from = A("--from"); if (from == "" || !Directory.Exists(from)) { Log("migrate: no folder " + from); return 1; }
        Run(from, A("--how"), Log); return 0;
    }
}
