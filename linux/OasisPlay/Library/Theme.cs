// The game browser's themes (phase 0 of Oasis Play's own browser, in place of ES-DE one day).
// A theme is a folder with a theme.json and its pictures; anyone can make one (docs/themes.md says how):
//   <root>/Tools/Themes/<id>/   the ones that come with Oasis Play (payload/Tools/Themes in the repo)
//   <root>/Themes/<id>/         the player's own (copied there by hand, kept by updates)
// The themes that come with Oasis Play are also built into the program (payload/Tools/Themes/*/theme.json), so the browser always has them.
// A picture a theme names is looked for in its own folder first, then in the shared pictures of today's ES-DE theme
// (linear-plus-es-de: the oasis at night, the system pictures), so a theme can be only colours.
using System.Reflection;
using System.Text.Json.Nodes;
using Avalonia.Media;

namespace OasisPlay.Library;

public sealed class Theme
{
    // (the values here are what a theme.json leaves out: the look of the first browser, the old Oasis theme, no longer shipped)
    public string Id = "default", NameAr = "Oasis Play", NameEn = "Oasis Play", Author = "Oasis Play", Dir = "";
    // colours (the names in theme.json)
    public Color Background = Color.Parse("#0B1428"), HelpBar = Color.Parse("#081022"), Text = Color.Parse("#F3F7F7"), Text2 = Color.Parse("#B9B2A8"),
        ListText = Color.Parse("#A9C0D8"), Selected = Color.Parse("#FFB062"), Panel = Color.Parse("#12203A"), Label = Color.Parse("#FFB062"), Line = Color.Parse("#F3F7F7"),
        SelectedText = Color.Parse("#1B1208");   // words on a chosen button (its background is "selected")
    public string? SystemsBackground = "oasis-bg.jpg", RamadanBackground = "ramadan.jpg", GamesBackground;
    public double VisibleSystems = 9.2, SelectedScale = 3, BandOpacity = 0.55;
    public double SystemsDim, GamesDim;   // how much darker the background picture is drawn (0..0.95), so the words on it read
    public bool Band = true;   // the two lines and the darker band behind the systems
    public string GameImage = "screenshots";   // the big picture: screenshots, titlescreens or covers
    public double Corner;
    /// soft lights drifting and glittering behind everything (Desert): drawn on every frame while the screen shows, off when
    /// the player turned motion off (Tools/motion.txt "off") or on battery
    public bool Glitter;
    /// the theme's text size, and larger on a handheld's own small screen when "big text" is chosen (Settings > Playing > Handheld device:
    /// the start writes Tools/text-size.txt, Handheld.TextSize / handheld.ps1 Set-TextSize, as ES-DE's ThemeFontSize was before)
    public double TextScale { get => textScale * DeviceText.Value; set => textScale = value; }
    double textScale = 1;
    /// that handheld factor alone (1 or 1.25): for the text of the menu, the button bar and the layouts sized in screen units
    public static double DeviceScale => DeviceText.Value;
    static readonly Lazy<double> DeviceText = new(() => { try { return File.ReadAllText(Path.Combine(Paths.Root, "Tools", "text-size.txt")).Trim() == "large" ? 1.25 : 1; } catch { return 1; } });

    public string Name => Lang.Tr(NameAr, NameEn);
    // the shared pictures and the systems' facts (maker, year, kind, story): Oasis Play's own copy, Tools\GameLauncher\esde-theme on Windows
    // (an update brings it), Tools/esde-theme on Linux (SelfUpdate.Theme, the setup). ES-DE's theme folder only until those are there:
    // the start removes it once they are (Start-Games.ps1, Start.cs RemoveEsdeThemes), so an update that could not get them yet still has pictures
    public static string SharedDir => shared ?? FindShared();
    static string? shared;   // (found once and kept: it is asked for on every frame)
    static string FindShared()
    {
        var d = new[] { Path.Combine(Paths.Root, "Tools", "GameLauncher", "esde-theme"), Path.Combine(Paths.Root, "Tools", "esde-theme"), Path.Combine(Paths.Root, "ES-DE", "ES-DE", "themes", "linear-plus-es-de") }
        .FirstOrDefault(d => Directory.Exists(Path.Combine(d, "system", "metadata")));
        if (d != null) shared = d;
        return d ?? Path.Combine(Paths.Root, "Tools", OperatingSystem.IsWindows() ? Path.Combine("GameLauncher", "esde-theme") : "esde-theme");
    }
    // where each picture is, once found (one that is not there is looked for again: an update may still be bringing it)
    readonly Dictionary<string, string> found = new();
    string? Kept(string key, Func<string?> look) { if (found.TryGetValue(key, out var f)) return f; f = look(); if (f != null) found[key] = f; return f; }

    /// a picture of the theme (its folder first, then the shared ones of today's theme), or null
    public string? Picture(string? file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        return Kept(file, () => new[] { Dir, Path.Combine(SharedDir, "assets", "images") }.Where(d => d != "").Select(d => Path.Combine(d, file)).FirstOrDefault(File.Exists));
    }
    /// a system's picture in the systems screen: the theme's own systems/<theme>.*, else the shared one (English one first in English)
    public string? SystemArt(string theme) => Kept((Lang.En ? "en|" : "ar|") + theme, () => FindArt(theme));
    string? FindArt(string theme)
    {
        if (theme.EndsWith("-en")) theme = theme[..^3];   // (ES-DE's list file names the English picture after an English setup; the language here decides)
        var names = Lang.En ? new[] { theme + "-en", theme } : new[] { theme };
        foreach (var d in new[] { Dir == "" ? "" : Path.Combine(Dir, "systems"), Path.Combine(SharedDir, "system", "systemart") })
            if (d != "") foreach (var n in names) foreach (var e in new[] { ".webp", ".png", ".jpg" })
                    if (File.Exists(Path.Combine(d, n + e))) return Path.Combine(d, n + e);
        return null;
    }
    public static string MetadataDir => Path.Combine(SharedDir, "system", "metadata");

    // ---------------- loading
    static IEnumerable<string> Folders() => new[] { Path.Combine(Paths.Root, "Tools", "Themes"), Path.Combine(Paths.Root, "Themes") };
    /// the theme a PC has when it has picked none, or picked one that is not there any more
    public const string Default = "desert";
    /// themes that came with Oasis Play once and are gone: an update leaves their folders in Tools/Themes, so they are skipped there
    /// (a player's own copy in <root>/Themes still shows)
    static readonly string[] Retired = { "oasis", "hero", "shelves", "wheel" };   // (the old looks, still in <root>/Tools/Themes of older installs: the redesign has one look)
    /// every theme: the built-in ones (the default first), then the folders (a folder with the same id wins over the built-in one)
    public static List<Theme> All()
    {
        var l = new List<Theme>();
        var asm = Assembly.GetExecutingAssembly();
        foreach (var r in asm.GetManifestResourceNames().Where(n => n.StartsWith("themes/")).OrderBy(n => n == $"themes/{Default}.json" ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal))
            try { using var s = asm.GetManifestResourceStream(r)!; l.Add(Parse(new StreamReader(s).ReadToEnd(), "")); } catch (Exception e) { Ui.Log($"theme {r}: {e.Message}"); }
        foreach (var f in Folders())
        {
            if (!Directory.Exists(f)) continue;
            foreach (var d in Directory.GetDirectories(f).OrderBy(x => x, StringComparer.Ordinal))
            {
                var j = Path.Combine(d, "theme.json"); if (!File.Exists(j) || f == Folders().First() && Retired.Contains(Path.GetFileName(d))) continue;
                try { var t = Parse(File.ReadAllText(j), d); l.RemoveAll(x => x.Id == t.Id); l.Add(t); }
                catch (Exception e) { Ui.Log($"theme {d}: {e.Message}"); }   // a broken theme is left out, never stops the browser
            }
        }
        if (l.Count == 0) l.Add(new Theme());
        return l;
    }
    public static Theme Load(string? id)
    {
        var all = All();
        if (id == null && DayLook()) id = Default + "-light";   // (no theme picked: Desert in the look chosen in the setup, dark or light)
        return all.FirstOrDefault(t => t.Id == id) ?? all.FirstOrDefault(t => t.Id == Default) ?? all[0];
    }
    /// the light look was picked in the setup (setup-look.txt "day": %LOCALAPPDATA%\EmuLauncher on Windows, ~/.config/oasis-play on Linux)
    public static bool DayLook()
    {
        try { return File.ReadAllText(LookFile).Trim() == "day"; } catch { return false; }
    }
    /// where the look is kept (Settings in the games window writes it here too)
    public static string LookFile => OperatingSystem.IsWindows() ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EmuLauncher", "setup-look.txt") : Ui.LookFile;

    static double Lum(Color c)
    {
        static double L(byte v) { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
    }
    public static double Contrast(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
    /// c, moved toward "to" in small steps until it reaches the contrast "min" on bg
    public static Color Readable(Color c, Color bg, Color to, double min)
    {
        for (int i = 0; i < 20 && Contrast(c, bg) < min; i++)
            c = Color.FromArgb(c.A, (byte)(c.R + (to.R - c.R) * 0.15), (byte)(c.G + (to.G - c.G) * 0.15), (byte)(c.B + (to.B - c.B) * 0.15));
        return c;
    }

    public static Theme Parse(string json, string dir)
    {
        var j = JsonNode.Parse(json, documentOptions: new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true })!.AsObject();
        var t = new Theme { Dir = dir };
        string? S(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
        double D(JsonNode? n, double def) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : def;
        t.Id = S(j["id"]) ?? (dir != "" ? Path.GetFileName(dir) : "default");
        if (j["name"] is JsonObject nm) { t.NameAr = S(nm["ar"]) ?? S(nm["en"]) ?? t.Id; t.NameEn = S(nm["en"]) ?? t.NameAr; }
        else if (S(j["name"]) is { } one) t.NameAr = t.NameEn = one;
        t.Author = S(j["author"]) ?? "";
        if (j["colors"] is JsonObject c)
        {
            Color C(string k, Color def) { var s = S(c[k]); return s != null && Color.TryParse(s, out var col) ? col : def; }
            t.Background = C("background", t.Background); t.HelpBar = C("helpBar", t.HelpBar); t.Text = C("text", t.Text); t.Text2 = C("text2", t.Text2);
            t.ListText = C("listText", t.ListText); t.Selected = C("selected", t.Selected); t.Panel = C("panel", t.Panel); t.Label = C("label", t.Label); t.Line = C("line", t.Line);
            t.SelectedText = C("selectedText", t.SelectedText);
        }
        if (j["systems"] is JsonObject s)
        {
            t.SystemsDim = Math.Clamp(D(s["dim"], 0), 0, 0.95);
            if (s.ContainsKey("background")) t.SystemsBackground = S(s["background"]);
            if (s.ContainsKey("ramadanBackground")) t.RamadanBackground = S(s["ramadanBackground"]);
            t.VisibleSystems = Math.Clamp(D(s["visible"], t.VisibleSystems), 3, 15); t.SelectedScale = Math.Clamp(D(s["selectedScale"], t.SelectedScale), 1, 4);
            t.Band = s["band"] is JsonValue b && b.TryGetValue<bool>(out var bv) ? bv : t.Band; t.BandOpacity = Math.Clamp(D(s["bandOpacity"], t.BandOpacity), 0, 1);
        }
        if (j["games"] is JsonObject g)
        {
            t.GamesDim = Math.Clamp(D(g["dim"], 0), 0, 0.95);
            t.GamesBackground = S(g["background"]);
            t.GameImage = S(g["image"]) is "titlescreens" or "covers" ? S(g["image"])! : "screenshots";
        }
        t.Glitter = j["glitter"] is JsonValue gl && gl.TryGetValue<bool>(out var glv) && glv;
        t.Corner = Math.Clamp(D(j["corner"], 0), 0, 40); t.TextScale = Math.Clamp(D(j["textScale"], 1), 0.7, 1.6);
        // small text must be readable on any theme (WCAG AA 4.5:1 on its background, with a margin for the glass and the pictures under it):
        // a theme's second and list colours are moved toward its main text colour until they are
        t.Text2 = Readable(t.Text2, t.Background, t.Text, 5.0); t.ListText = Readable(t.ListText, t.Background, t.Text, 5.0);
        return t;
    }
}
