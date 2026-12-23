// "Oasis Play" in the Steam library as a non-Steam game, with its pictures, so it starts from Steam, Big Picture and Game Mode
// (SteamOS, Bazzite). The same as Tools/add-to-steam.ps1 on Windows:
//   every Steam user here (userdata/<id>/config/shortcuts.vdf, binary VDF); an old "Oasis Play" entry is replaced, the others are kept
//   Steam must be closed while the file is written: a running Steam is asked to close (steam -shutdown) and started again after
using System.Diagnostics;
using System.Text;

namespace OasisPlay.Setup;

public static class SteamShortcut
{
    const string Name = "Oasis Play";
    public static string? SteamDir(string? test = null) =>
        test ?? new[] { ".local/share/Steam", ".steam/steam", ".var/app/com.valvesoftware.Steam/.local/share/Steam" }.Select(d => Path.Combine(Paths.Home, d)).FirstOrDefault(d => Directory.Exists(Path.Combine(d, "userdata")));

    /// the Steam pictures' look, picked on the Steam card (dark: the night desert, light: the day one): steam-look.txt "day" / "night"
    /// beside setup-look.txt (%LOCALAPPDATA%\EmuLauncher on Windows, ~/.config/oasis-play on Linux); nothing picked = the app's own look
    public static string LookFile => OperatingSystem.IsWindows() ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EmuLauncher", "steam-look.txt") : Path.Combine(Path.GetDirectoryName(Ui.LookFile)!, "steam-look.txt");
    public static bool DayArt()
    {
        try { var s = File.ReadAllText(LookFile).Trim(); if (s == "day" || s == "night") return s == "day"; } catch { }
        return Library.Theme.DayLook();
    }
    public static void SetDayArt(bool day) { try { Directory.CreateDirectory(Path.GetDirectoryName(LookFile)!); File.WriteAllText(LookFile, day ? "day" : "night"); } catch (Exception e) { Ui.Log("steam look: " + e.Message); } }
    /// the folder of the picked look: art (night) or art/day
    static string Art(string art) => DayArt() && File.Exists(Path.Combine(art, "day", "wide.jpg")) ? Path.Combine(art, "day") : art;

    /// the pictures, as they come (Tools/icons/steam, built into the program too): Steam gets them all as png (Put)
    public static readonly string[] ArtFiles = { "capsule.jpg", "wide.jpg", "hero.jpg", "logo.png" };
    static (string from, string to)[] ArtNames(uint appid) => new[] { (ArtFiles[0], $"{appid}p.png"), (ArtFiles[1], $"{appid}.png"), (ArtFiles[2], $"{appid}_hero.png"), (ArtFiles[3], $"{appid}_logo.png") };
    /// a picture built into the program (the Steam card in Settings): "wide.jpg", "day/wide.jpg"
    public static Stream? ArtStream(string name) => AppIcons.Open("steam/" + name);
    /// one picture into Steam's grid folder: png there whatever it is here, so it goes over the one an older version put (Steam would keep both)
    static void Put(string src, string dst)
    {
        if (src.EndsWith(".png")) { File.Copy(src, dst, true); return; }
        using var b = SkiaSharp.SKBitmap.Decode(src) ?? throw new Exception("not a picture: " + src);
        using var im = SkiaSharp.SKImage.FromBitmap(b); using var d = im.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100); using var f = File.Create(dst); d.SaveTo(f);
    }

    /// what happened (English, for the log); exe: our program, art: the folder with capsule/wide/hero.jpg and logo.png (and day/ the same, light)
    public static string Add(string exe, string icon, string art, bool remove = false, string? testSteam = null)
    {
        art = Art(art);
        var steam = SteamDir(testSteam); if (steam == null) return "Steam: not installed or never signed in here";
        var exeQ = $"\"{exe}\"";
        uint appid = Crc32(Encoding.UTF8.GetBytes(exeQ + Name)) | 0x80000000;   // Steam's id for a non-Steam game: its pictures in config/grid use it
        bool flatpak = steam.Contains("com.valvesoftware.Steam");
        bool running = testSteam == null && Running();
        if (running)
        {
            Start(flatpak, "-shutdown");
            for (int i = 0; i < 60 && Running(); i++) Thread.Sleep(1000);
            if (Running()) return "Steam did not close: nothing changed";
        }
        int done = 0;
        foreach (var u in Directory.GetDirectories(Path.Combine(steam, "userdata")))
        {
            if (Path.GetFileName(u) == "0") continue;
            var cfg = Path.Combine(u, "config"); Directory.CreateDirectory(cfg);
            var file = Path.Combine(cfg, "shortcuts.vdf");
            Dictionary<string, object>? root;
            try { root = File.Exists(file) ? Vdf.Read(File.ReadAllBytes(file)) : new() { ["shortcuts"] = new Dictionary<string, object>() }; } catch { root = null; }
            if (root == null || root.GetValueOrDefault("shortcuts") is not Dictionary<string, object> old) continue;   // not readable: left alone
            if (File.Exists(file)) File.Copy(file, file + ".before-oasis-play", true);
            // keep every other shortcut, renumbered; drop an old Oasis Play
            var list = old.Values.OfType<Dictionary<string, object>>().Where(s => (s.GetValueOrDefault("AppName") ?? s.GetValueOrDefault("appname")) as string != Name).ToList();
            if (!remove)
                list.Add(new()
                {
                    ["appid"] = unchecked((int)appid), ["AppName"] = Name, ["Exe"] = exeQ, ["StartDir"] = $"\"{Path.GetDirectoryName(exe)}\"", ["icon"] = icon, ["ShortcutPath"] = "",
                    ["LaunchOptions"] = "play", ["IsHidden"] = 0, ["AllowDesktopConfig"] = 1, ["AllowOverlay"] = 1, ["OpenVR"] = 0, ["Devkit"] = 0, ["DevkitGameID"] = "", ["DevkitOverrideAppID"] = 0,
                    ["LastPlayTime"] = 0, ["FlatpakAppID"] = "", ["tags"] = new Dictionary<string, object>()
                });
            var sc = new Dictionary<string, object>(); for (int i = 0; i < list.Count; i++) sc[i.ToString()] = list[i];
            File.WriteAllBytes(file, Vdf.Write(new() { ["shortcuts"] = sc }));
            // Steam Input off for Oasis Play only: the controller as it is from the desktop, not Steam's copy of it (not on a handheld)
            var lc = Path.Combine(cfg, "localconfig.vdf");
            if (!remove && File.Exists(lc) && InputAllowed(testSteam))
                try { var (t, _) = InputOff(File.ReadAllText(lc), appid); if (t != null) { if (!File.Exists(lc + ".before-oasis-play")) File.Copy(lc, lc + ".before-oasis-play"); File.WriteAllText(lc, t); } }
                catch (Exception e) { Ui.Log("steam input " + Path.GetFileName(u) + ": " + e.Message); }
            // pictures: <appid>p.png cover, <appid>.png wide cover, <appid>_hero.png, <appid>_logo.png
            var grid = Path.Combine(cfg, "grid"); Directory.CreateDirectory(grid);
            foreach (var (from, to) in ArtNames(appid))
            {
                var dst = Path.Combine(grid, to);
                if (remove) File.Delete(dst); else if (File.Exists(Path.Combine(art, from))) Put(Path.Combine(art, from), dst);
            }
            done++;
        }
        if (running) Start(flatpak, "");
        return $"{(remove ? "removed from" : "added to")} Steam for {done} user(s) (id {appid})";
    }

    /// after an update: the new pictures over the ones Add() put there before (Steam stays open); how many
    public static int Pictures(string exe, string art)
    {
        art = Art(art);
        var steam = SteamDir(); if (steam == null) return 0; int n = 0;
        uint appid = Crc32(Encoding.UTF8.GetBytes($"\"{exe}\"" + Name)) | 0x80000000;
        foreach (var u in Directory.GetDirectories(Path.Combine(steam, "userdata")))
            foreach (var (from, to) in ArtNames(appid))
            { var dst = Path.Combine(u, "config", "grid", to); var src = Path.Combine(art, from); if (File.Exists(dst) && File.Exists(src)) { Put(src, dst); n++; } }
        return n;
    }
    /// Steam's "Guide button focuses Steam" off, once for each Steam user here: the PlayStation / Xbox button no longer opens Steam over a game
    /// (the same as Tools/steam-guide.ps1 on Windows; localconfig.vdf "Controller_CheckGuideButton" "0"). Turned back on in Steam, it stays on
    /// (the users done are listed in ~/.config/oasis-play/steam-guide-off.txt). Never in Game Mode (SteamOS, Bazzite: there the button is how
    /// you get around), and only while Steam is closed: Steam writes that file itself, and Oasis Play may have been started from it (then next time).
    public static string GuideOff(string? testSteam = null, string? doneFile = null)
    {
        if (testSteam == null && (Environment.GetEnvironmentVariable("GAMESCOPE_WAYLAND_DISPLAY") != null || (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("gamescope", StringComparison.OrdinalIgnoreCase))) return "Steam guide button: Game Mode, left alone";
        var steam = SteamDir(testSteam); if (steam == null) return "Steam guide button: Steam not here";
        doneFile ??= Path.Combine(Paths.Config, "steam-guide-off.txt");
        var had = File.Exists(doneFile) ? File.ReadAllLines(doneFile).Where(l => l.All(char.IsDigit) && l != "").ToList() : new List<string>();
        const string Key = "Controller_CheckGuideButton";
        // and Steam Input off for Oasis Play's own shortcut, once per user (Add() does it when it adds the shortcut; this is for one added
        // before 0.26). ~/.config/oasis-play/steam-input-off.txt: <user>:<appid>
        var inDone = Path.Combine(Path.GetDirectoryName(doneFile)!, "steam-input-off.txt");
        var inHad = File.Exists(inDone) ? File.ReadAllLines(inDone).Where(l => l.Contains(':')).ToList() : new List<string>();
        bool inOk = InputAllowed(testSteam);
        var todo = new List<(string id, string file, bool guide, uint input)>();
        foreach (var u in Directory.GetDirectories(Path.Combine(steam, "userdata")))
        {
            var id = Path.GetFileName(u); if (id == "0" || !id.All(char.IsDigit)) continue;
            var f = Path.Combine(u, "config", "localconfig.vdf"); if (!File.Exists(f)) continue;
            var text = File.ReadAllText(f);
            bool g = !had.Contains(id);
            if (g && System.Text.RegularExpressions.Regex.IsMatch(text, $"(?m)^\\s*\"{Key}\"\\s+\"0\"")) { had.Add(id); g = false; }   // already off
            uint inp = 0;
            if (inOk && OasisAppId(Path.Combine(u, "config", "shortcuts.vdf")) is uint aid && !inHad.Contains($"{id}:{aid}"))
            { if (InputOff(text, aid).text != null) inp = aid; else inHad.Add($"{id}:{aid}"); }   // (already off, or on by the player)
            if (g || inp != 0) todo.Add((id, f, g, inp));
        }
        string Save(string r) { try { Directory.CreateDirectory(Path.GetDirectoryName(doneFile)!); File.WriteAllLines(doneFile, had); File.WriteAllLines(inDone, inHad); } catch { } return r; }
        if (todo.Count == 0) return Save("Steam guide button: nothing to change");
        if (testSteam == null && Running()) return Save("Steam guide button: Steam is open, next time");
        int n = 0, ni = 0;
        foreach (var (id, f, guide, input) in todo)
        {
            try
            {
                var t = File.ReadAllText(f); string nl2 = t.Contains("\r\n") ? "\r\n" : "\n"; string o = t; bool gOk = false, iOk = false;
                if (guide)
                {
                    var line = new System.Text.RegularExpressions.Regex($"(?m)^(\\s*\"{Key}\"\\s+)\"[^\"]*\"");
                    if (line.IsMatch(t)) { o = line.Replace(t, "${1}\"0\"", 1); gOk = true; }
                    else
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(t, "^\\s*\"UserLocalConfigStore\"\\s*\\r?\\n\\s*\\{\\r?\\n");
                        if (m.Success) { o = t[..m.Length] + $"\t\"{Key}\"\t\t\"0\"" + nl2 + t[m.Length..]; gOk = true; }   // (not as expected: left alone)
                    }
                }
                if (input != 0 && InputOff(o, input).text is string o2) { o = o2; iOk = true; }
                if (o == t) continue;
                if (!File.Exists(f + ".before-oasis-play")) File.Copy(f, f + ".before-oasis-play");   // (the file as it was before Oasis Play first changed it)
                File.WriteAllText(f, o);
                if (gOk) { had.Add(id); n++; }
                if (iOk) { inHad.Add($"{id}:{input}"); ni++; }
            }
            catch (Exception e) { Ui.Log("steam guide " + id + ": " + e.Message); }
        }
        return Save($"Steam guide button: off for {n} user(s); Steam Input off for Oasis Play: {ni} user(s)");
    }

    /// Steam Input off for Oasis Play is not for a handheld (the Steam Deck's own controls work only through Steam Input; the others'
    /// Game Mode buttons too). OASIS_FAKE_HANDHELD makes a test PC one
    static bool InputAllowed(string? testSteam) => Environment.GetEnvironmentVariable("OASIS_STEAM_INPUT_TEST") == "1" || Handheld.Find() == null;

    /// Oasis Play in Steam for this program (every Steam user here has its entry, pointing to exe): false after a reset system's new
    /// Steam, or when the entry is for a program somewhere else (Repair.cs "steam")
    public static bool Has(string exe)
    {
        var steam = SteamDir(); if (steam == null) return false;
        uint appid = Crc32(Encoding.UTF8.GetBytes($"\"{exe}\"" + Name)) | 0x80000000; int users = 0;
        foreach (var u in Directory.GetDirectories(Path.Combine(steam, "userdata")))
        {
            if (Path.GetFileName(u) == "0") continue; users++;
            if (OasisAppId(Path.Combine(u, "config", "shortcuts.vdf")) != appid) return false;
        }
        return users > 0;
    }
    /// SteamOS (the Steam Deck): Oasis Play goes in Steam there, its Game Mode is where the games are played
    public static bool SteamOs { get { try { return File.ReadAllLines("/etc/os-release").Any(l => l.Trim() == "ID=steamos"); } catch { return false; } } }

    /// Oasis Play's appid in a user's shortcuts.vdf (the entry named "Oasis Play"), or null
    static uint? OasisAppId(string shortcuts)
    {
        try
        {
            if (!File.Exists(shortcuts) || Vdf.Read(File.ReadAllBytes(shortcuts)).GetValueOrDefault("shortcuts") is not Dictionary<string, object> sc) return null;
            foreach (var s in sc.Values.OfType<Dictionary<string, object>>())
                if ((s.GetValueOrDefault("AppName") ?? s.GetValueOrDefault("appname")) as string == Name && s.GetValueOrDefault("appid") is int a) return unchecked((uint)a);
        }
        catch { }
        return null;
    }

    /// localconfig.vdf with Steam Input off for that appid only (the same as Tools/steam-input.ps1 on Windows): "UserLocalConfigStore" >
    /// "apps" (the top one, not Software's) > the appid (unsigned) > "UseSteamControllerConfig": "0" off, "1" Steam's default, "2" on.
    /// (null, "off" | "player" | "bad") when nothing is to change; a "2" (the player turned it on for Oasis Play) is left as it is.
    public static (string? text, string state) InputOff(string t, uint appid)
    {
        const string K = "UseSteamControllerConfig";
        string nl = t.Contains("\r\n") ? "\r\n" : "\n"; var lines = t.Split('\n').Select(l => l.TrimEnd('\r')).ToList(); var id = $"\"{appid}\"";
        int CloseOf(int open) { int d = 0; for (int i = open; i < lines.Count; i++) { var x = lines[i].Trim(); if (x == "{") d++; else if (x == "}" && --d == 0) return i; } return -1; }
        int depth = 0, rootOpen = -1, appsOpen = -1;
        for (int i = 0; i < lines.Count; i++)
        {
            var x = lines[i].Trim();
            if (x == "{") { if (++depth == 1 && rootOpen < 0) rootOpen = i; }
            else if (x == "}") depth--;
            else if (depth == 1 && x == "\"apps\"" && i + 1 < lines.Count && lines[i + 1].Trim() == "{") { appsOpen = i + 1; break; }
        }
        if (rootOpen < 0) return (null, "bad");
        var block = new[] { "\t\t" + id, "\t\t{", $"\t\t\t\"{K}\"\t\t\"0\"", "\t\t}" };
        if (appsOpen < 0) { lines.InsertRange(rootOpen + 1, new[] { "\t\"apps\"", "\t{" }.Concat(block).Append("\t}")); return (string.Join(nl, lines), "set"); }
        int appsClose = CloseOf(appsOpen); if (appsClose < 0) return (null, "bad");
        for (int i = appsOpen, d = 0; i < appsClose; i++)
        {
            var x = lines[i].Trim();
            if (x == "{") { d++; continue; } if (x == "}") { d--; continue; }
            if (d != 1 || x != id || lines[i + 1].Trim() != "{") continue;
            int open = i + 1, close = CloseOf(open);
            for (int j = open, dd = 0; j < close; j++)
            {
                var y = lines[j].Trim(); if (y == "{") { dd++; continue; } if (y == "}") { dd--; continue; }
                var m = System.Text.RegularExpressions.Regex.Match(y, $"^\"{K}\"\\s+\"([^\"]*)\"$");
                if (dd != 1 || !m.Success) continue;
                if (m.Groups[1].Value == "0") return (null, "off");
                if (m.Groups[1].Value == "2") return (null, "player");
                lines[j] = System.Text.RegularExpressions.Regex.Replace(lines[j], $"\"{K}\"(\\s+)\"[^\"]*\"", $"\"{K}\"$1\"0\""); return (string.Join(nl, lines), "set");
            }
            lines.Insert(open + 1, $"\t\t\t\"{K}\"\t\t\"0\""); return (string.Join(nl, lines), "set");
        }
        lines.InsertRange(appsOpen + 1, block); return (string.Join(nl, lines), "set");
    }

    static bool Running() => Directory.GetDirectories("/proc").Any(d => { try { return File.ReadAllText(Path.Combine(d, "comm")).Trim() is "steam" or "steamwebhelper"; } catch { return false; } });
    static void Start(bool flatpak, string arg)
    {
        try
        {
            var psi = flatpak ? new ProcessStartInfo("flatpak") { ArgumentList = { "run", "com.valvesoftware.Steam" } } : new ProcessStartInfo("steam");
            if (arg != "") psi.ArgumentList.Add(arg);
            psi.UseShellExecute = false; Process.Start(psi);
        }
        catch (Exception e) { Ui.Log("steam: " + e.Message); }
    }
    static uint Crc32(byte[] d) { uint c = 0xFFFFFFFF; foreach (var x in d) { c ^= x; for (int i = 0; i < 8; i++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320u : c >> 1; } return c ^ 0xFFFFFFFF; }
}

/// Steam's binary VDF: 0x00 map, 0x01 string, 0x02 int32, 0x08 end of map
public static class Vdf
{
    public static Dictionary<string, object> Read(byte[] b) { int p = 0; return Map(b, ref p); }
    static string Str(byte[] b, ref int p) { int s = p; while (b[p] != 0) p++; var t = Encoding.UTF8.GetString(b, s, p - s); p++; return t; }
    static Dictionary<string, object> Map(byte[] b, ref int p)
    {
        var m = new Dictionary<string, object>();
        while (p < b.Length)
        {
            byte ty = b[p++]; if (ty == 8) return m;
            var k = Str(b, ref p);
            m[k] = ty switch { 0 => Map(b, ref p), 1 => Str(b, ref p), 2 => ReadInt(b, ref p), _ => throw new Exception("unknown VDF type " + ty) };
        }
        return m;
    }
    static object ReadInt(byte[] b, ref int p) { var v = BitConverter.ToInt32(b, p); p += 4; return v; }
    public static byte[] Write(Dictionary<string, object> m)
    {
        var ms = new MemoryStream();
        void PutStr(string s) { var x = Encoding.UTF8.GetBytes(s); ms.Write(x); ms.WriteByte(0); }
        void PutMap(Dictionary<string, object> mm)
        {
            foreach (var (k, v) in mm)
                switch (v)
                {
                    case Dictionary<string, object> d: ms.WriteByte(0); PutStr(k); PutMap(d); ms.WriteByte(8); break;
                    case int i: ms.WriteByte(2); PutStr(k); ms.Write(BitConverter.GetBytes(i)); break;
                    default: ms.WriteByte(1); PutStr(k); PutStr(v?.ToString() ?? ""); break;
                }
        }
        PutMap(m); ms.WriteByte(8); return ms.ToArray();
    }
}
