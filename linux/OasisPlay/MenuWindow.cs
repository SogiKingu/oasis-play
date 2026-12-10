// The in-game menu (same look as the Windows one: English on the left, Arabic on the right, shortcuts at the side).
// On Linux it is a full-screen window: the game pauses behind it (Game Mode on SteamOS / Bazzite shows only the window in front).
// Pages: the menu, and Game Settings (picture settings for this game only, same as the Windows launcher's).
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace OasisPlay;

public class MenuRow
{
    public string Id = "", En = "", Ar = "", Hint = "", ValEn = "", ValAr = "";   // Hint: "English|Arabic"; Val: the current choice of a setting
    public bool On = true;
}

/// one setting of this game: option 0 = "Setup" (the setup's choice for every game), then its own values
public class GameSetting
{
    public string Id = "", En = "", Ar = "";
    public string[] Values = Array.Empty<string>(), OptEn = Array.Empty<string>(), OptAr = Array.Empty<string>();   // Opt*: names, with "Setup" first
    public int Value;
    public string Saved => Value == 0 ? "" : Values[Value - 1];

    static readonly string[] ResV = { "handheld", "desktop", "high" }, ResN = { "1080p", "1440p", "4K" };
    public static GameSetting Make(string id, string en, string ar, string[] values, string[] namesEn, string[] namesAr) =>
        new() { Id = id, En = en, Ar = ar, Values = values, OptEn = namesEn.Prepend("Setup").ToArray(), OptAr = namesAr.Prepend("الأساسي").ToArray() };

    /// the settings an emulator has (same list as Launch.ps1 on Windows)
    public static List<GameSetting> For(string emu, string core = "")
    {
        var l = new List<GameSetting>();
        var res = Make("res", "Resolution", "الدقة", ResV, ResN, ResN);
        var wide = Make("wide", "Widescreen 16:9", "شاشة عريضة 16:9", new[] { "on", "off" }, new[] { "On", "Off" }, new[] { "تشغيل", "إطفاء" });
        if (emu is "duckstation" or "pcsx2" or "dolphin") { l.Add(res); l.Add(wide); }
        // the old TV look (PS1: DuckStation's CRT shader; PS2: PCSX2's TV shaders), like the RetroArch systems below (as on Windows)
        if (emu == "duckstation") l.Add(Make("shader", "Screen look", "شكل الشاشة", new[] { "off", "crt" }, new[] { "Off", "CRT" }, new[] { "بدون", "شاشة CRT" }));
        if (emu == "pcsx2") l.Add(Make("shader", "Screen look", "شكل الشاشة", new[] { "off", "scanlines", "crt" }, new[] { "Off", "Scanlines", "CRT" }, new[] { "بدون", "سكان لاين", "شاشة CRT" }));
        else if (emu is "ppsspp" or "rpcs3" or "lichii" or "fritchii") l.Add(res);
        else if (emu == "retroarch")
        {
            if (core is "mesen" or "snes9x" or "genesis_plus_gx" or "picodrive" or "bluemsx") l.Add(Make("aspect", "Aspect ratio", "نسبة العرض", new[] { "4:3", "pixel", "16:9" }, new[] { "4:3", "Square pixel", "16:9" }, new[] { "4:3", "بكسل مربع", "16:9" }));
            if (core is "mesen" or "snes9x" or "genesis_plus_gx" or "picodrive" or "bluemsx" or "mupen64plus_next" or "mednafen_saturn" or "flycast")
                l.Add(Make("shader", "Screen look", "شكل الشاشة", new[] { "off", "scanlines", "crt" }, new[] { "Off", "Scanlines", "CRT" }, new[] { "بدون", "سكان لاين", "شاشة CRT" }));
        }
        return l;
    }

    // ~/.config/oasis-play/game-settings.json: { "<game>": { "res": "high", "wide": "on" } }; on Windows Tools\game-settings.json
    // (the game browser runs there too, and Launch.ps1 reads the same file)
    static string FilePath => OperatingSystem.IsWindows() ? Path.Combine(Paths.Root, "Tools", "game-settings.json") : Path.Combine(Paths.Config, "game-settings.json");
    /// two ways to write one game's path are the same game: files from before 0.23 have "ES-DE\..\Games\PS2\x.chd" for "Games\PS2\x.chd"
    /// (and "ES-DE\..\..\Games\x.chd" for a game outside Oasis Play's folder, now its whole path)
    static string Norm(string key)
    {
        bool win = OperatingSystem.IsWindows();
        try { key = Path.GetFullPath(Path.Combine(win ? Paths.Root : Paths.Home, key)); } catch { }   // (a name no path can have: as it is)
        return win ? key.ToLowerInvariant() : key;
    }
    static Dictionary<string, Dictionary<string, string>> ReadAll()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception e) { Ui.Log("game settings: " + e.Message); }
        return new();
    }
    public static void Load(string game, List<GameSetting> list)
    {
        var all = ReadAll(); var key = Norm(game);
        if (!all.TryGetValue(game, out var mine)) mine = all.FirstOrDefault(e => Norm(e.Key) == key).Value;
        if (mine == null) return;
        foreach (var s in list) if (mine.TryGetValue(s.Id, out var v)) s.Value = Math.Max(0, Array.IndexOf(s.Values, v) + 1);
    }
    /// until 0.24 a game's translated or modded version had settings of its own: they become the game's, if it has none
    public static void Adopt(string game, Func<string, bool> version)
    {
        try
        {
            var all = ReadAll(); var old = all.Keys.Where(k => k != game && version(k)).ToList(); if (old.Count == 0) return;
            var key = Norm(game); if (!all.Keys.Any(k => Norm(k) == key)) all[game] = all[old[0]];
            foreach (var k in old) all.Remove(k);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true })); Ui.Log($"game settings: {string.Join(", ", old)} -> {game}");
        }
        catch (Exception e) { Ui.Log("game settings: " + e.Message); }
    }
    /// is this saved name the translated or modded version of that game?
    public static bool IsVersion(string saved, string game)
    {
        static string Bare(string p) { p = Norm(p); return p[..^Path.GetExtension(p).Length]; }
        var s = Bare(saved); var g = Bare(game); return s.Equals(g + " - AR", StringComparison.OrdinalIgnoreCase) || s.Equals(g + " - Mod", StringComparison.OrdinalIgnoreCase);
    }
    public static void Save(string game, List<GameSetting> list)
    {
        var all = ReadAll(); var mine = list.Where(s => s.Value > 0).ToDictionary(s => s.Id, s => s.Saved);
        var key = Norm(game); foreach (var k in all.Keys.Where(k => Norm(k) == key).ToList()) all.Remove(k);   // (an old way to write the same path goes too)
        if (mine.Count > 0) all[game] = mine;   // all on "Setup" = nothing of its own
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true }));
        Ui.Log($"game settings saved for {game}: " + string.Join(", ", mine.Select(k => k.Key + "=" + k.Value)));
    }
}

public partial class MenuWindow : Window
{
    readonly List<MenuRow> menuRows; List<MenuRow> rows; int sel, menuSel;
    readonly StackPanel list = new(); readonly Border hintBox = new(); readonly ContentControl hintEn = new(), hintAr = new();
    readonly ContentControl titleHost = new(), footHost = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
    public string? Chosen;   // the row picked with ✕ (null = closed with ○); "Settings:apply" = the game restarts with its new settings

    // Game Settings: this game's settings, what they were when the page opened, and the extra rows' actions
    public string Game = "", Emu = "", Core = ""; public bool HasStates = true;
    List<GameSetting> settings = new(); int[] old = Array.Empty<int>(); readonly List<string> acts = new();
    bool onSettings, onCheats; string status = "";
    // Cheats: this game's list (Setup/Cheats.cs), each item's option now, what they were when the page opened; Changed = to be written
    public Setup.CheatList? CheatList; public int[] CheatVals = Array.Empty<int>(); int[] cheatOld = Array.Empty<int>();
    public bool CheatsChanged; public HashSet<int> RaFlips = new();

    static readonly IBrush Bg = Ui.B("#10121A"), Side = Ui.B("#1A1D26"), SelOn = Ui.B("#0070CC"), SelOff = Ui.B("#464A56"), HintBg = Ui.B("#282C38"), Key = Ui.B("#00528F"), Val = Ui.B("#9FD3FF");

    public static MenuWindow Demo()
    {
        var err = Pads.Init();
        var w = new MenuWindow(GameRows(1, true, ""))
        { Game = "ROMs/psx/Test Game.chd", Emu = "duckstation" };   // for now: a PlayStation game, to try the pages
        var game = App.Args.SkipWhile(a => a != "--game").Skip(1).FirstOrDefault(); if (game != null) w.Game = game; var root = App.Args.SkipWhile(a => a != "--root").Skip(1).FirstOrDefault(); if (root != null) Paths.RootOverride = root;   // e.g. --root ~/test --game ps2/God of War II.chd: a game with pictures, for the looks
        if (err != null) w.Title += " (SDL: " + err + ")";
        Ui.Log("SDL: " + (err ?? "ok") + ", pads: " + string.Join(", ", Pads.List.Select(p => $"{p.Name} {p.Vendor:X4}:{p.Product:X4}")));
        if (App.Args.Contains("--settings")) w.Opened += (_, _) => w.OpenSettings();   // straight to Game Settings (for checking the look)
        var press = App.Args.SkipWhile(a => a != "--press").Skip(1).FirstOrDefault();   // e.g. --press down,south,right: test without a controller
        if (press != null) w.Opened += (_, _) => w.Script(press.Split(','));
        return w;
    }

    // same rows, names and hints as the Windows menu (GameLauncher\src\Menu.cs Show)
    static List<MenuRow> GameRows(int slot, bool settingsOn, string settingsHint) => new() {
        new() { Id = "Resume", En = "Resume", Ar = "كمّل اللعب" },
        new() { Id = "Save", En = "Save State", Ar = "حفظ الحالة", Hint = $"Saves right where you are (slot {slot})|يحفظ مكانك بالضبط (الخانة {slot})" },
        new() { Id = "Load", En = "Load State", Ar = "تحميل الحالة", Hint = "Goes back to your last Save State|يرجعك لآخر حفظ حالة" },
        new() { Id = "Slot", En = $"Save Slot: {slot}", Ar = $"خانة الحفظ: {slot}", Hint = "4 separate saves: pick one before Save / Load|4 حفظات منفصلة: اختار الخانة قبل الحفظ أو التحميل" },
        new() { Id = "Rewind", En = "Rewind: hold ✕", Ar = "ترجيع: اضغط مطوّل ✕", Hint = "Hold ✕ to go back in time, let go to play|اضغط ✕ مطوّل ترجع اللعبة لورا، وفكّه تكمل" },
        new() { Id = "Fast", En = "Frame Unlock on/off", Ar = "فك الفريمات (تسريع)", Hint = "Speeds the game up; choose again to stop|يسرّع اللعبة، واختاره مرة ثانية يوقف" },
        new() { Id = "Shot", En = "Screenshot", Ar = "صورة الشاشة" },
        new() { Id = "Cheats", En = "Cheats (0)", Ar = "أكواد الغش (0)", On = false, Hint = NotHere },
        new() { Id = "Settings", En = "Game Settings", Ar = "إعدادات اللعبة", On = settingsOn, Hint = settingsOn ? "Picture settings for this game only (resolution, 16:9...)|إعدادات الصورة لهاللعبة بس (الدقة، 16:9...)" : settingsHint != "" ? settingsHint : NotHere },
        new() { Id = "Fps", En = "Show FPS on/off", Ar = "إظهار الفريمات" },
        new() { Id = "Mute", En = "Mute on/off", Ar = "كتم الصوت" },
        new() { Id = "Restart", En = "Restart Game", Ar = "إعادة اللعبة", Hint = "Starts the game from the beginning (unsaved progress is lost)|يبدأ اللعبة من أولها (اللي ما حفظته يروح)" },
        new() { Id = "Close", En = "Close Game", Ar = "إغلاق اللعبة", Hint = "Back to the game list|ترجع لقائمة الألعاب" } };
    const string NotHere = "Not available in this emulator|غير متوفر في هالمحاكي";

    /// the menu over a running game; act: things done while it stays open (Save, Slot)
    public static MenuWindow ForGame(string emu, string core, string game, int slot, Action<string> act, Func<string, string?> notHere, Setup.CheatList? cheats = null, int[]? cheatVals = null, string cheatHint = "", bool switchPlayer = false, DateTime? deadline = null, string manual = "")
    {
        bool has = GameSetting.For(emu, core).Count > 0;
        var rows = GameRows(slot, has, "No picture settings for this system|ما فيه إعدادات صورة لهالجهاز");
        // accounts (Settings > Players): "Switch Player" before "Close Game", and a child's time left on "Resume" (like Windows)
        if (switchPlayer) rows.Insert(rows.Count - 1, new() { Id = "Player", En = "Switch Player", Ar = "غيّر اللاعب", Hint = "Closes the game and asks who plays|يقفل اللعبة ويسألك مين يلعب" });
        if (deadline != null) { int m = (int)Math.Max(0, Math.Ceiling((deadline.Value - DateTime.Now).TotalMinutes)); rows[0].Hint = $"{Players.Minutes(m, true)} of play time left|باقي لك {Players.Minutes(m, false)} من وقت اللعب"; }
        // the game's manual (Manual.cs): "Game Manual" after Game Settings, only when there is one (like Windows)
        if (manual != "") rows.Insert(rows.FindIndex(r => r.Id == "Settings") + 1, new() { Id = "Manual", En = "Game Manual", Ar = "دليل اللعبة", Hint = "The game's booklet, page by page|كتيّب اللعبة، صفحة صفحة" });
        var cr = rows.First(r => r.Id == "Cheats");
        if (cheats != null && cheats.items.Count > 0)
        {
            cr.On = true; cr.En = $"Cheats ({cheats.items.Count})"; cr.Ar = $"أكواد الغش ({cheats.items.Count})";
            cr.Hint = cheats.mode == "live" ? "Turn cheats on/off, works straight away|شغّل وطفّ أكواد الغش، تشتغل على طول"
                    : cheats.mode == "state" ? "Choose cheats, the game reloads at the same spot|اختار أكواد الغش، واللعبة تعيد التحميل من نفس مكانك"
                    : "Choose cheats, they work after the game restarts|اختار أكواد الغش، تشتغل بعد ما تعيد تشغيل اللعبة";
        }
        else if (cheatHint != "") cr.Hint = cheatHint;
        foreach (var r in rows) { var why = notHere(r.Id); if (why != null) { r.On = false; r.Hint = why; } }   // greyed out, the hint says why (like Windows)
        return new MenuWindow(rows) { Game = game, Emu = emu, Core = core, Act = act, slot = slot, CheatList = cheats, CheatVals = cheatVals ?? Array.Empty<int>(), ManualDir = manual };
    }
    public Action<string>? Act; int slot = 1;

    public MenuWindow(List<MenuRow> rows)
    {
        this.rows = menuRows = rows;
        Title = "Oasis Play"; Background = Bg; FontFamily = Ui.Font; SystemDecorations = SystemDecorations.None;
        WindowState = WindowState.FullScreen; Topmost = true; CanResize = false;
        var pad = Pads.LeaderPad(); Prompts.Set = Pads.PromptSet(pad);

        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("0.42*,*") };
        root.Children.Add(Shortcuts(pad));
        var main = new DockPanel { Margin = new Thickness(40, 30, 40, 30) }; Grid.SetColumn(main, 1); root.Children.Add(main);

        DockPanel.SetDock(titleHost, Dock.Top); main.Children.Add(titleHost);
        var line = new Border { Height = 2, Background = Ui.B("#46FFFFFF"), Margin = new Thickness(0, 8, 0, 14) }; DockPanel.SetDock(line, Dock.Top); main.Children.Add(line);
        footHost.Margin = new Thickness(0, 14, 0, 0); DockPanel.SetDock(footHost, Dock.Bottom); main.Children.Add(footHost);
        hintBox.Background = HintBg; hintBox.CornerRadius = new CornerRadius(14); hintBox.Padding = new Thickness(16, 10); hintBox.Margin = new Thickness(0, 10, 0, 0);
        var hs = new StackPanel(); hintAr.HorizontalAlignment = HorizontalAlignment.Right;
        hs.Children.Add(hintEn); hs.Children.Add(hintAr); hintBox.Child = hs; DockPanel.SetDock(hintBox, Dock.Bottom); main.Children.Add(hintBox);
        // small screens: the rows scroll (the selected one stays in view) instead of running under the bottom line
        main.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden });
        Content = root; InitLook(root);   // the look the person picked (MenuLooks.cs)
        Header("Menu", "القائمة", "✕ Select      ○ Back", "✕ اختيار      ○ رجوع");
        Draw();

        timer.Tick += (_, _) => Tick(); Opened += (_, _) => { Pads.Poll(); timer.Start(); Shot.After(this); };
        Closed += (_, _) => { timer.Stop(); Ui.Log("closed, chosen=" + (Chosen ?? "none")); };
        KeyDown += (_, e) =>
        {
            var k = e.Key;
            if (LookOn && k is Avalonia.Input.Key.Up or Avalonia.Input.Key.Down or Avalonia.Input.Key.Left or Avalonia.Input.Key.Right && LookPad(k switch { Avalonia.Input.Key.Up => Pads.Up, Avalonia.Input.Key.Down => Pads.Down, Avalonia.Input.Key.Left => Pads.Left, _ => Pads.Right })) return;
            if (manualView != null) { ManualPress(k switch { Avalonia.Input.Key.Escape => Pads.East, Avalonia.Input.Key.Left => Pads.Left, Avalonia.Input.Key.Right => Pads.Right, Avalonia.Input.Key.Up => Pads.Up, Avalonia.Input.Key.Down => Pads.Down, Avalonia.Input.Key.Enter => Pads.South, _ => -1 }); return; }
            if (k == Avalonia.Input.Key.Escape) Back(); else if (k == Avalonia.Input.Key.Down) Move(1); else if (k == Avalonia.Input.Key.Up) Move(-1);
            else if (k == Avalonia.Input.Key.Left) Press(Pads.Left); else if (k == Avalonia.Input.Key.Right) Press(Pads.Right); else if (k == Avalonia.Input.Key.Enter) Press(Pads.South);
        };
    }

    // the batteries in the middle of the title row, as on Windows (Menu.cs BattBadge): the device's own (a handheld or laptop) first, then each controller's
    static Control Badges()
    {
        var list = new List<Battery>();
        try { if (Handheld.HasBattery() && Handheld.ReadBattery(out int dp, out bool ac)) list.Add(new Battery("device", 0, dp, ac ? (dp >= 100 ? 4 : 3) : 1)); } catch { }
        try { list.AddRange(Pads.Batteries()); } catch { }
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = BH * 0.5, FlowDirection = FlowDirection.LeftToRight };
        foreach (var b in list) row.Children.Add(Badge(b));
        return row;
    }
    /// one badge, as on Windows (Menu.cs BattBadge.Draw, chosen 2026-12-04): a pill that fills from the left up to the level in its colour
    /// (green, orange at 25% or less, red at 10% or less, turquoise while charging), its edge in that colour; the picture (warm, like
    /// Windows), P1 (the device has none: its picture takes that place), a bolt while charging, the percent. Every badge as wide as
    /// the others; a pad on a cable says USB (no fill), one that gives no level "?".
    const double BH = 58;   // the badge's height; the widths below follow from it
    static Control Badge(Battery b)
    {
        bool known = b.Pct >= 0, dev = b.Kind == "device";
        var colHex = b.State == 3 ? "#5FE0D2" : !known ? "#F3F7F7" : b.Pct <= 10 ? "#E6463C" : b.Pct <= 25 ? "#FFB062" : "#78DC8C";
        double padL = BH * 0.28, box = BH * 1.15, gap = BH * 0.12, lab = BH * 0.52, bolt = BH * 0.36, pct = BH * 1.12, padR = BH * 0.32;
        double w = padL + box + gap + lab + gap + bolt + gap + pct + padR;
        var cream = Ui.B("#F3F7F7");
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions($"{padL},{box},{gap},{lab},{gap},{bolt},{gap},{pct},{padR}") };
        try
        {
            var u = new Uri($"avares://oasis-play/Assets/pads/{b.Kind}.png");
            if (Avalonia.Platform.AssetLoader.Exists(u))
            {
                double size = dev ? box + gap + lab : box * 1.08;   // the device's wide shape takes P1's place too
                var pic = new Border { Width = size, Height = size, Background = Ui.B("#5FE0D2"), OpacityMask = new ImageBrush(new Bitmap(Avalonia.Platform.AssetLoader.Open(u))) { Stretch = Stretch.Uniform }, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ClipToBounds = false };
                Grid.SetColumn(pic, 1); if (dev) Grid.SetColumnSpan(pic, 3); g.Children.Add(pic);
            }
        }
        catch { }
        if (b.Player > 0) { var p = new TextBlock { Text = "P" + b.Player, FontSize = BH * 0.27, FontWeight = FontWeight.Bold, Foreground = cream, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(p, 3); g.Children.Add(p); }
        if (b.State == 3) { var z = new TextBlock { Text = "⚡", FontSize = BH * 0.34, Foreground = cream, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(z, 5); g.Children.Add(z); }
        var t = new TextBlock { Text = known ? b.Pct + "%" : b.State == 2 ? "USB" : "?", FontSize = BH * 0.38, FontWeight = FontWeight.Bold, Foreground = cream, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(t, 7); g.Children.Add(t);
        var fill = new Border { Width = known ? w * Math.Max(0.05, b.Pct / 100.0) : 0, HorizontalAlignment = HorizontalAlignment.Left, Background = Ui.B(colHex.Replace("#", "#6E")) };
        return new Border
        {
            Width = w, Height = BH, CornerRadius = new CornerRadius(BH / 2), ClipToBounds = true, Background = Ui.B("#EB16284A"),
            BorderBrush = Ui.B(colHex), BorderThickness = new Thickness(BH * 0.05), Child = new Panel { Children = { fill, g } }
        };
    }

    void Header(string en, string ar, string footEn, string footAr)
    {
        var badges = Badges(); var title = Bi(en, ar, 34, true); title.VerticalAlignment = VerticalAlignment.Center;   // with batteries the title band is taller: the badges big, clear of the line under them (as on Windows)
        titleHost.Content = new Grid { MinHeight = badges is Panel { Children.Count: > 0 } ? BH + 30 : 0, Children = { title, badges } };
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        foot.Children.Add(Prompts.Rich(footEn, 20, Ui.B("#C8FFFFFF"), false));
        if (!Lang.En) { var fa = Prompts.Rich(footAr, 20, Ui.B("#C8FFFFFF"), true); fa.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(fa, 1); foot.Children.Add(fa); }   // English: the English half only
        footHost.Content = foot;
    }

    void Tick()
    {
        int b = Pads.Poll(); LookStick(); if (b < 0) return; int btn = b % 100; Ui.Log($"pad {b / 100} button {btn}");
        if (manualView != null) { ManualPress(btn); return; }
        if (LookOn && LookPad(btn)) return;
        if (btn == Pads.Up) Move(-1); else if (btn == Pads.Down) Move(1);
        else if (btn is Pads.East or Pads.Touchpad or Pads.Back or Pads.Misc1 or Pads.Guide) Back();
        else Press(btn);
    }
    public void Script(string[] steps)
    {
        var names = new Dictionary<string, int> { ["up"] = Pads.Up, ["down"] = Pads.Down, ["left"] = Pads.Left, ["right"] = Pads.Right, ["south"] = Pads.South, ["east"] = Pads.East, ["l1"] = Pads.L1, ["r1"] = Pads.R1, ["start"] = Pads.Start };
        int i = 0; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        t.Tick += (_, _) =>
        {
            if (i >= steps.Length || !IsVisible) { t.Stop(); return; }
            var s = steps[i++]; Ui.Log($"press {s}");
            if (s.StartsWith("shot:")) { Shot.Save(this, s[5..]); return; }
            int b = names[s]; if (manualView != null) ManualPress(b); else if (LookOn && LookPad(b)) { } else if (b == Pads.Up) Move(-1); else if (b == Pads.Down) Move(1); else if (b == Pads.East) Back(); else Press(b);
            Ui.Log($"  page={(manualView != null ? $"manual {pageAt + 1}/{pages.Count}{(zoomed ? " zoomed" : "")}" : onSettings ? "settings" : "menu")} row={rows[sel].En} {rows[sel].ValEn} status={status}");
        };
        t.Start();
    }
    void Move(int d) { sel = (sel + rows.Count + d) % rows.Count; status = ""; Draw(); }
    void Back()
    {
        if (onSettings) { Undo(); ShowMenu(); }
        else if (onCheats)
        {
            if (CheatList!.mode == "live") { CommitLive(); if (CheatsChanged) { Chosen = "Cheats:live"; Close(); return; } }
            else Array.Copy(cheatOld, CheatVals, CheatVals.Length);
            ShowMenu();
        }
        else Close();
    }

    // ✕ (South), or ◀ ▶ on a setting
    void Press(int btn)
    {
        bool left = btn == Pads.Left, right = btn == Pads.Right;
        if (onCheats) { CheatPress(btn); return; }
        if (!onSettings)
        {
            if (btn != Pads.South || !rows[sel].On) return;
            if (rows[sel].Id == "Settings") { OpenSettings(); return; }
            if (rows[sel].Id == "Cheats") { OpenCheats(); return; }
            if (rows[sel].Id == "Manual") { OpenManual(); return; }
            if (rows[sel].Id == "Slot")   // cycle 1..4, the menu stays
            {
                Act?.Invoke("Slot"); slot = slot % 4 + 1;
                rows[sel].En = $"Save Slot: {slot}"; rows[sel].Ar = $"خانة الحفظ: {slot}";
                rows[1].Hint = $"Saves right where you are (slot {slot})|يحفظ مكانك بالضبط (الخانة {slot})"; Draw(); return;
            }
            if (rows[sel].Id == "Save")   // saved, the message for a moment, then back to the game
            {
                Act?.Invoke("Save"); status = $"Saved to slot {slot}|انحفظت في الخانة {slot}"; Draw();
                Chosen = "Save"; DispatcherTimer.RunOnce(Close, TimeSpan.FromMilliseconds(700)); return;
            }
            Chosen = rows[sel].Id; Close(); return;
        }
        if (btn != Pads.South && !left && !right) return;
        int first = settings.Count;
        if (sel < first)
        {
            var s = settings[sel]; int n = s.OptEn.Length;
            s.Value = left ? (s.Value + n - 1) % n : (s.Value + 1) % n;
            status = ""; Vals(); Draw(); return;
        }
        if (left || right) return;
        switch (acts[sel - first])
        {
            case "back": Undo(); ShowMenu(); return;
            case "setup": foreach (var s in settings) s.Value = 0; Vals(); status = "Now choose Save to keep it|الحين اختار احفظ عشان يثبت"; Draw(); return;
        }
        if (!Changed()) { status = "Nothing changed|ما غيّرت شي"; Draw(); return; }
        GameSetting.Save(Game, settings);
        if (acts[sel - first] == "later") { status = "Saved: works next time you start the game|انحفظت: تشتغل المرة الجاية"; old = settings.Select(s => s.Value).ToArray(); Draw(); DispatcherTimer.RunOnce(ShowMenu, TimeSpan.FromMilliseconds(1200)); return; }
        Chosen = "Settings:" + acts[sel - first]; Close();   // apply / restart: the launcher restarts the game with them
    }

    // ---------- Game Settings page ----------
    public void OpenSettings()
    {
        settings = GameSetting.For(Emu, Core); GameSetting.Load(Game, settings); old = settings.Select(s => s.Value).ToArray();
        if (settings.Count == 0) { status = "No picture settings for this system|ما فيه إعدادات صورة لهالجهاز"; Draw(); return; }
        menuSel = Math.Max(0, menuRows.FindIndex(r => r.Id == "Settings")); onSettings = true;   // back from it = the "Game Settings" row, like Windows acts.Clear();
        var r = settings.Select(s => new MenuRow { Id = s.Id, En = s.En, Ar = s.Ar, Hint = "✕ changes it: " + string.Join(" / ", s.OptEn) + "|✕ يغيّره: " + string.Join(" / ", s.OptAr) }).ToList();
        r.Add(new MenuRow { En = "Use setup settings", Ar = "استخدم الإعدادات الأساسية", Hint = "Everything back to what you picked in the setup|كل شي يرجع لاختيارك في برنامج التثبيت" }); acts.Add("setup");
        if (HasStates) { r.Add(new MenuRow { En = "Save for this game & apply", Ar = "احفظ لهاللعبة وطبّق", Hint = "The game restarts with them and puts you back at the same spot|اللعبة تعيد التشغيل فيها وترجعك لنفس مكانك" }); acts.Add("apply"); }
        else
        {
            r.Add(new MenuRow { En = "Save & restart now", Ar = "احفظ وأعد التشغيل الحين", Hint = "Save inside the game first! Unsaved progress is lost|احفظ من داخل اللعبة أول! اللي ما حفظته يروح" }); acts.Add("restart");
            r.Add(new MenuRow { En = "Save for next time", Ar = "احفظ للمرة الجاية", Hint = "Keeps playing now; they work next time you start the game|تكمل لعبك الحين، وتشتغل المرة الجاية" }); acts.Add("later");
        }
        r.Add(new MenuRow { En = "Back (no changes)", Ar = "رجوع (بدون تغيير)" }); acts.Add("back");
        rows = r; sel = 0; status = ""; Vals();
        Header("Game Settings", "إعدادات اللعبة", "✕ Change      ○ Back", "✕ تغيير      ○ رجوع");
        Draw();
    }
    void Vals() { for (int i = 0; i < settings.Count; i++) { rows[i].ValEn = settings[i].OptEn[settings[i].Value]; rows[i].ValAr = settings[i].OptAr[settings[i].Value]; } }
    bool Changed() => settings.Where((s, i) => s.Value != old[i]).Any();
    void Undo() { for (int i = 0; i < settings.Count; i++) settings[i].Value = old[i]; }
    // ---------- Cheats page (same rows and words as the Windows menu's) ----------
    public void OpenCheats()
    {
        if (CheatList == null) return;
        menuSel = Math.Max(0, menuRows.FindIndex(r => r.Id == "Cheats")); onCheats = true; acts.Clear(); cheatOld = (int[])CheatVals.Clone();
        var r = CheatList.items.Select(c => new MenuRow { En = c.en, Ar = c.ar }).ToList();
        switch (CheatList.mode)
        {
            case "live": r.Add(new MenuRow { En = "Done", Ar = "تم", Hint = "Back to the game with these cheats|رجوع للعبة بأكواد الغش هذي" }); acts.Add("done"); break;
            case "state": r.Add(new MenuRow { En = "Apply (keeps your spot)", Ar = "طبّق (يرجعك لنفس مكانك)", Hint = "Saves your spot, restarts the game with the cheats, and puts you back|يحفظ مكانك، يعيد تشغيل اللعبة بأكواد الغش، ويرجعك لنفس المكان" }); acts.Add("apply"); break;
            default:
                r.Add(new MenuRow { En = "Apply & restart now", Ar = "طبّق وأعد التشغيل الحين", Hint = "Save inside the game first! Unsaved progress is lost|احفظ من داخل اللعبة أول! اللي ما حفظته يروح" }); acts.Add("restart");
                r.Add(new MenuRow { En = "Apply next time I play", Ar = "طبّق المرة الجاية", Hint = "Keeps playing now; the cheats work next time you start the game|تكمل لعبك الحين، وأكواد الغش تشتغل المرة الجاية" }); acts.Add("later"); break;
        }
        r.Add(new MenuRow { En = "Back (no changes)", Ar = "رجوع (بدون تغيير)" }); acts.Add("back");
        rows = r; sel = 0; status = ""; CheatRowVals();
        Header("Cheats", "أكواد الغش", "✕ Change      ○ Back", "✕ تغيير      ○ رجوع");
        Draw();
    }
    void CheatRowVals()
    {
        for (int i = 0; i < CheatList!.items.Count; i++)
        {
            var c = CheatList.items[i]; rows[i].ValEn = c.opts[CheatVals[i]].en; rows[i].ValAr = c.opts[CheatVals[i]].ar;
            rows[i].Hint = c.opts.Count > 2 ? "✕ changes the level: " + string.Join(" / ", c.opts.Select(o => o.en)) + "|✕ يغيّر المستوى: " + string.Join(" / ", c.opts.Select(o => o.ar)) : "";
        }
    }
    bool CheatChanged() => CheatVals.Where((v, i) => v != cheatOld[i]).Any();
    /// RetroArch: which cheats to flip while the game runs (its cheat numbers)
    void CommitLive()
    {
        for (int i = 0; i < CheatVals.Length; i++)
        {
            if (cheatOld[i] == CheatVals[i]) continue;
            foreach (var s in CheatList!.items[i].opts[cheatOld[i]].codes.Concat(CheatList.items[i].opts[CheatVals[i]].codes)) if (int.TryParse(s, out var k) && !RaFlips.Remove(k)) RaFlips.Add(k);
            CheatsChanged = true;
        }
        cheatOld = (int[])CheatVals.Clone();
    }
    void CheatPress(int btn)
    {
        bool left = btn == Pads.Left, right = btn == Pads.Right; if (btn != Pads.South && !left && !right) return;
        int first = CheatList!.items.Count;
        if (sel < first) { int n = CheatList.items[sel].opts.Count; CheatVals[sel] = left ? (CheatVals[sel] + n - 1) % n : (CheatVals[sel] + 1) % n; status = ""; CheatRowVals(); Draw(); return; }
        if (left || right) return;
        var a = acts[sel - first];
        if (a == "back") { Array.Copy(cheatOld, CheatVals, CheatVals.Length); ShowMenu(); return; }
        if (CheatList.mode == "live") { CommitLive(); if (CheatsChanged) { Chosen = "Cheats:live"; Close(); } else ShowMenu(); return; }
        if (!CheatChanged()) { status = "Nothing changed|ما غيّرت شي"; Draw(); return; }
        CheatsChanged = true;
        if (a == "later") { status = "Saved: works next time you start the game|انحفظت: تشتغل المرة الجاية"; cheatOld = (int[])CheatVals.Clone(); Draw(); DispatcherTimer.RunOnce(ShowMenu, TimeSpan.FromMilliseconds(1200)); return; }
        Chosen = "Cheats:" + a; Close();   // apply / restart: the launcher writes them and starts the game again
    }

    // ---------- the game's manual: its pages over the whole screen (like Windows Menu.cs ManualPage) ----------
    public string ManualDir = "";
    Grid? manualView; object? menuContent; Image? page; ScrollViewer? pageScroll; Panel? manualFoot; TextBlock? pageNum;
    List<string> pages = new(); int pageAt; bool zoomed; Bitmap? pageBmp;
    void OpenManual()
    {
        var why = Manual.Why(ManualDir); if (why != "") { status = why; Draw(); return; }
        pages = Manual.List(ManualDir); pageAt = 0; zoomed = false; Ui.Log($"menu: manual ({pages.Count} pages)");
        page = new Image { Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
        pageScroll = new ScrollViewer { Content = page, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        manualFoot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), Background = Ui.B("#121216"), Height = 60 };
        pageNum = new TextBlock { FontSize = 26, Foreground = Ui.B("#DCFFFFFF"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; Grid.SetColumn(pageNum, 1);
        manualView = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Background = Ui.B("#121216") };
        manualView.Children.Add(pageScroll); Grid.SetRow(manualFoot, 1); manualView.Children.Add(manualFoot);
        menuContent = Content; Content = manualView; ShowPage();
    }
    void ShowPage()
    {
        if (manualView == null || page == null || pageScroll == null || manualFoot == null || pageNum == null) return;
        try { var old = pageBmp; pageBmp = new Bitmap(pages[pageAt]); page.Source = pageBmp; old?.Dispose(); } catch { }
        double vw = Bounds.Width > 0 ? Bounds.Width : 1920, vh = (Bounds.Height > 0 ? Bounds.Height : 1080) - 60;
        if (zoomed) { page.Width = vw * 0.96; page.Height = double.NaN; } else { page.Width = double.NaN; page.Height = vh; }
        pageScroll.Offset = new Vector(0, 0);
        pageNum.Text = $"{pageAt + 1} / {pages.Count}";
        manualFoot.Children.Clear(); manualFoot.Children.Add(pageNum);
        var f = Prompts.Rich(Lang.En ? "◀ ▶ Page     ✕ " + (zoomed ? "Whole page" : "Zoom in") + "     ○ Back" : "◀ ▶ صفحة     ✕ " + (zoomed ? "الصفحة كاملة" : "تكبير") + "     ○ رجوع", 24, Ui.B("#DCFFFFFF"), !Lang.En);
        f.Margin = new Thickness(30, 0); if (!Lang.En) { Grid.SetColumn(f, 2); f.HorizontalAlignment = HorizontalAlignment.Right; }
        manualFoot.Children.Add(f);
    }
    void ManualPress(int btn)
    {
        if (btn is Pads.East or Pads.Back or Pads.Touchpad or Pads.Misc1 or Pads.Guide) { Content = menuContent; manualView = null; page = null; pageBmp?.Dispose(); pageBmp = null; Draw(); return; }
        if (btn is Pads.Left or Pads.L1) { if (pageAt > 0) { pageAt--; ShowPage(); } }
        else if (btn is Pads.Right or Pads.R1)
        {
            if (pageAt >= pages.Count - 1) { var more = Manual.List(ManualDir); if (more.Count > pages.Count) pages = more; }   // (still being made when it opened)
            if (pageAt < pages.Count - 1) { pageAt++; ShowPage(); }
        }
        else if (btn == Pads.South) { zoomed = !zoomed; ShowPage(); }
        else if (btn is Pads.Up or Pads.Down && pageScroll != null)
        {
            if (!zoomed) { ManualPress(btn == Pads.Up ? Pads.Left : Pads.Right); return; }
            double step = pageScroll.Viewport.Height * 0.3, max = Math.Max(0, pageScroll.Extent.Height - pageScroll.Viewport.Height);
            pageScroll.Offset = new Vector(0, Math.Clamp(pageScroll.Offset.Y + (btn == Pads.Up ? -step : step), 0, max));
        }
    }

    void ShowMenu()
    {
        onSettings = false; onCheats = false; rows = menuRows; sel = menuSel; status = "";
        Header("Menu", "القائمة", "✕ Select      ○ Back", "✕ اختيار      ○ رجوع");
        Draw();
    }

    void Draw()
    {
        if (LookOn) { DrawLook(); return; }
        if (look != "list" && manualView == null) { DrawPage(); return; }   // Cheats, Game Settings, the wheel's whole list: in the look's style
        if (classicRoot != null && manualView == null && Content != classicRoot) Content = classicRoot;   // back from a look to Game Settings / Cheats
        list.Children.Clear();
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i]; var fg = r.On ? Brushes.White : Ui.B("#6EFFFFFF");
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
            var en = Half(r.En, r.ValEn, fg, false); g.Children.Add(en);
            if (Lang.En) Grid.SetColumnSpan(en, 2);   // English only: the whole row
            else { var ar = Half(r.Ar, r.ValAr, fg, true); Grid.SetColumn(ar, 1); g.Children.Add(ar); }
            list.Children.Add(new Border { Child = g, Padding = new Thickness(18, 8), Margin = new Thickness(0, 2), CornerRadius = new CornerRadius(14), Background = i == sel ? (r.On ? SelOn : SelOff) : Brushes.Transparent });
        }
        var cur = list.Children[sel]; Dispatcher.UIThread.Post(() => cur.BringIntoView());
        var text = status != "" ? status : rows[sel].Hint;
        var h = text.Split('|'); hintBox.IsVisible = text != "";
        hintEn.Content = Prompts.Rich(h[0], 19, Brushes.LightSkyBlue, false); hintAr.Content = Prompts.Rich(h.Length > 1 && !Lang.En ? h[1] : "", 19, Brushes.LightSkyBlue, true);   // ✕ ○ as button pictures here too
    }
    // one language's half of a row: the name, and a setting's choice as ◀ value ▶ at the inner side
    static Control Half(string label, string val, IBrush fg, bool rtl)
    {
        var d = new DockPanel { FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Margin = rtl ? new Thickness(12, 0, 0, 0) : new Thickness(0, 0, 12, 0) };
        if (val != "")
        {
            var v = new TextBlock { Text = "◀ " + val + " ▶", FontSize = 22, Foreground = Val, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };   // ◀ ▶ = the pad's left / right, on both sides
            DockPanel.SetDock(v, Dock.Right); d.Children.Add(v);
        }
        d.Children.Add(Prompts.Rich(label, 26, fg, rtl));
        return d;
    }

    static Grid Bi(string en, string ar, double size, bool bold)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        g.Children.Add(new TextBlock { Text = en, FontSize = size, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, Foreground = Brushes.White });
        if (Lang.En) return g;   // English only
        var a = new TextBlock { Text = ar, FontSize = size, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right, FlowDirection = FlowDirection.RightToLeft };
        Grid.SetColumn(a, 1); g.Children.Add(a); return g;
    }

    // the controller shortcuts for player 1's pad: how it opens this menu, then Select combos
    static List<(string icons, string en, string ar)> ShortcutList(Pad? pad)
    {
        string mode = Pads.MenuMode(pad);
        return new List<(string icons, string en, string ar)> {
            mode == "home" ? ("home", "Menu", "القائمة") : mode == "share" ? ("share", "Menu", "القائمة") : mode == "sticks" ? ("l3+r3", "Menu", "القائمة") : ("touchpad", "Menu", "القائمة"),
            ("select+r1", "Save", "حفظ الحالة"), ("select+l1", "Load", "تحميل الحالة"), ("select+r2", "Unlock (hold)", "فك الفريمات") };
    }
    Control Shortcuts(Pad? pad)
    {
        var items = ShortcutList(pad);
        var sp = new StackPanel { Margin = new Thickness(22, 30, 22, 30) };
        sp.Children.Add(Bi("Shortcuts", "الاختصارات", 24, true));
        sp.Children.Add(new Border { Height = 2, Background = Ui.B("#46FFFFFF"), Margin = new Thickness(0, 8, 0, 16) });
        foreach (var it in items)
        {
            var icons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            int k = 0;
            foreach (var n in it.icons.Split('+'))
            {
                if (k++ > 0) icons.Children.Add(new TextBlock { Text = "+", Foreground = Brushes.White, FontSize = 20, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0) });
                icons.Children.Add(new Image { Source = Prompts.Get(n), Width = 38, Height = 38 });
            }
            sp.Children.Add(new Border { Background = Key, CornerRadius = new CornerRadius(12), Padding = new Thickness(6, 4), Child = icons });
            var under = Bi(it.en, it.ar, 17, false); under.Margin = new Thickness(0, 4, 0, 18); sp.Children.Add(under);
        }
        return new Border { Background = Side, Child = sp };
    }
}

/// Button pictures (Kenney Input Prompts, CC0) in sets: ps5 / ps4 / xbox, and text with ✕ ○ □ △ drawn as pictures
public static class Prompts
{
    public static string Set = "ps5";
    static readonly Dictionary<string, Bitmap?> cache = new();
    static readonly Dictionary<char, string> Map = new() { ['✕'] = "cross", ['○'] = "circle", ['□'] = "square", ['△'] = "triangle", ['▣'] = "select", ['☰'] = "options", ['⊡'] = "touchpad", ['⎙'] = "share", ['◐'] = "l3", ['◑'] = "r3", ['⌂'] = "home", ['◀'] = "left", ['▶'] = "right", ['Ⓛ'] = "l1", ['Ⓡ'] = "r1", ['⇧'] = "up", ['⇩'] = "down" };   // Ⓛ Ⓡ ⇧: L1, R1 and up (the menu's looks, MenuLooks.cs)   // ▣ ☰: Select and Options/Start pictures; ⊡ ⎙ the touchpad and Share (the first-game hint)
    public static Bitmap? Get(string name)
    {
        string key = Set + "/" + name;
        if (cache.TryGetValue(key, out var b)) return b;
        var u = new Uri($"avares://oasis-play/Assets/prompts/{Set}/{name}.png");
        b = Avalonia.Platform.AssetLoader.Exists(u) ? new Bitmap(Avalonia.Platform.AssetLoader.Open(u)) : null; cache[key] = b; return b;
    }
    public static StackPanel Rich(string text, double size, IBrush fg, bool rtl)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
        int st = 0;
        void Txt(string s) { if (s.Length > 0) sp.Children.Add(new TextBlock { Text = s, FontSize = size, Foreground = fg, VerticalAlignment = VerticalAlignment.Center }); }
        for (int i = 0; i < text.Length; i++)
        {
            if (!Map.TryGetValue(text[i], out var n)) continue;
            Txt(text.Substring(st, i - st)); st = i + 1;
            var img = Get(n); if (img != null) sp.Children.Add(new Image { Source = img, Width = size * 1.2, Height = size * 1.2, Margin = new Thickness(size * 0.15, 0) }); else Txt(text[i].ToString());
        }
        Txt(text.Substring(st));
        return sp;
    }
}
