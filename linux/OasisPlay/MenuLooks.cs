// The in-game menu's other looks (Settings > Playing > "In-game menu look"; the person picks the one they like): the same rows and
// actions as the list (MenuWindow.cs), drawn as
//   full  - a full screen: big tiles for the main four, the save slots, the rest in two columns, the shortcuts
//   side  - a panel at the side, the game's picture beside it
//   dock  - a row of cards at the bottom (like a console's quick menu), the rarer ones in a row above it
//   wheel - a wheel: push the stick toward what you want (Start: the whole list)
//   tabs  - tabs across the top (L1 / R1): playing, saves, picture and sound, extras
//   card  - a small card in the middle: six big buttons, the rest as small ones under them
// "list" is the menu as it was; "card" is the default. Game Settings, Cheats and the manual are the same pages in every look.
// Drawn on a 1920 x 1080 board scaled to the screen (sharp on 4K). Arabic runs right to left in everything (rows, tiles, key combos,
// batteries); English is its mirror image. The pictures: the game's own from ES-DE's downloaded_media (the screen behind the menu
// cannot be read on Linux: Game Mode shows only the window in front).
// Test: oasis-play --look dock [--game psx/Some Game.chd] [--press left,shot:/tmp/a.png]
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using System.Xml;

namespace OasisPlay;

public partial class MenuWindow
{
    public static readonly string[] Looks = { "desert" };   // one look since the 2026 redesign (the old seven were dropped)
    /// <config>/menu-look.txt: one word from Looks (Settings writes it; Windows: Tools\menu-look.txt)
    static string LookFile => System.IO.Path.Combine(Paths.Config, "menu-look.txt");
    public static string LookSaved
    {
        get => "desert";   // (menu-look.txt of the old looks is no longer read)
        set { try { Directory.CreateDirectory(Paths.Config); File.WriteAllText(LookFile, value); } catch (Exception e) { Ui.Log("menu look: " + e.Message); } }
    }
    /// the looks' names for Settings
    public static (string en, string ar)[] LookNames = { ("Desert", "الصحراء") };

    string look = "list"; bool lookOff;   // lookOff: the whole list for this time (the wheel's Start)
    Control? classicRoot;
    readonly List<List<int>> nav = new();   // the look's places, row by row (indexes into rows), for the pad's arrows
    bool LookOn => look != "list" && !lookOff && !onSettings && !onCheats && !onClose && manualView == null;
    static bool Rtl => !Lang.En;
    /// the Arabic screens carry the English too (beside it, like the list); the English ones English only (the owner's choice)
    static bool Both => false;   // one language on a screen since the 2026 redesign (was: the English beside the Arabic)

    void InitLook(Control root)
    {
        classicRoot = root;
        var a = App.Args.SkipWhile(x => x != "--look").Skip(1).FirstOrDefault();
        look = a != null && Looks.Contains(a) ? a : LookSaved;
        if (look != "list") Background = Ui.B("#0D0F13");
        Opened += (_, _) => { if (LookOn) Draw(); };   // the game (Game, Emu) is set after the window is made: draw again with its name and pictures
    }

    // ---------------- the game: its name, system and pictures (ES-DE's gamelist and downloaded_media) ----------------
    string gName = "", gSys = "", gSettings = "", gSettingsEn = ""; string? gCover, gShot, gRead;   // gRead: the game they were read for (Game is set after the window is made)
    Bitmap? gShotBmp; Bitmap? ShotPic() => gShotBmp ??= Pic(gShot);   // the game's screenshot, read once (the saved spots without a picture of their own)
    static readonly Dictionary<string, Bitmap?> pics = new();
    static Bitmap? Pic(string? f) { if (f == null) return null; if (pics.TryGetValue(f, out var b)) return b; try { b = new Bitmap(f); } catch { b = null; } pics[f] = b; return b; }
    void ReadGame()
    {
        if (gRead == Game) return; gRead = Game;
        var parts = Game.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        string file = parts.Length > 0 ? parts[^1] : "", sys = parts.Length > 1 ? parts[^2] : "", stem = System.IO.Path.GetFileNameWithoutExtension(file);
        gName = System.Text.RegularExpressions.Regex.Replace(stem, @"\s*[\(\[][^\)\]]*[\)\]]", "").Trim(); if (gName == "") gName = stem;
        gSys = sys;
        try
        {
            var es = System.IO.Path.Combine(Paths.Root, "ES-DE", "ES-DE");
            var cs = System.IO.Path.Combine(es, "custom_systems", "es_systems.xml");
            XmlDocument? list = null; if (File.Exists(cs)) { list = new XmlDocument(); list.Load(cs); }
            // the lists and pictures go by the system's name ("psx"), the games by their own folder ("Games/PS1"): its name from the systems
            // list, as on Windows (without it: no cover, no picture behind the menu and the folder's name for the system's)
            if (list != null && sys != "" && !Directory.Exists(System.IO.Path.Combine(es, "downloaded_media", sys)))
                foreach (XmlElement s in list.SelectNodes("/systemList/system")!)
                    if (s["name"] != null && s["path"] != null && string.Equals(System.IO.Path.GetFileName(s["path"]!.InnerText.Trim().TrimEnd('/', '\\')), sys, StringComparison.OrdinalIgnoreCase)) { sys = s["name"]!.InnerText; break; }
            var gl = System.IO.Path.Combine(es, "gamelists", sys, "gamelist.xml");
            if (File.Exists(gl))
            {
                var doc = new XmlDocument(); doc.Load(gl);
                foreach (XmlElement g in doc.SelectNodes("/gameList/game")!)
                    if ((g["path"]?.InnerText ?? "").Replace('\\', '/').EndsWith("/" + file)) { var n = g["name"]?.InnerText; if (!string.IsNullOrWhiteSpace(n)) gName = n.Trim(); break; }
            }
            if (list != null)
            {
                foreach (XmlElement s in list.SelectNodes("/systemList/system")!) if (s["name"]?.InnerText == sys) { gSys = s["fullname"]?.InnerText ?? sys; break; }
            }
            string? Find(string kind) { var p = System.IO.Path.Combine(es, "downloaded_media", sys, kind, stem); return Pics.Find(System.IO.Path.GetDirectoryName(p)!, System.IO.Path.GetFileName(p)); }
            gCover = Find("covers"); gShot = Find("screenshots") ?? Find("titlescreens") ?? Find("fanart"); gShotBmp = null;
        }
        catch (Exception e) { Ui.Log("menu look: " + e.Message); }
        try   // this game's picture settings, in short ("4K · CRT"), on the Game Settings item
        {
            var l = GameSetting.For(Emu, Core, Game); GameSetting.Load(Game, l);
            // an on / off one with its name ("Rewind: Off"); more than two: the first two and how many more
            static string One(GameSetting s, bool ar) { var v = ar ? s.OptAr[s.Value] : s.OptEn[s.Value]; return s.Values is ["on", "off"] ? (ar ? s.Ar : s.En) + ": " + v : v; }
            static string Few(List<string> x) => x.Count > 2 ? string.Join(" · ", x.Take(2)) + " +" + (x.Count - 2) : string.Join(" · ", x);
            var on = l.Where(s => s.Value > 0).Select(s => One(s, Rtl)).ToList();
            gSettings = l.Count == 0 ? "" : on.Count > 0 ? Few(on) : Rtl ? "مثل الإعدادات" : "Default";
            var onEn = l.Where(s => s.Value > 0).Select(s => One(s, false)).ToList();
            gSettingsEn = l.Count == 0 ? "" : onEn.Count > 0 ? Few(onEn) : "Default"; gChanged = onEn.Count;
        }
        catch { }
    }

    // ---------------- the items: short names, pictures, and what is under the name ----------------
    static readonly Dictionary<string, (string en, string ar, string icon)> Item = new()
    {
        ["Resume"] = ("Back to game", "ارجع للعبة", "play"), ["Save"] = ("Save your spot", "احفظ مكانك", "save"), ["Load"] = ("Load a saved spot", "رجّع مكان محفوظ", "load"),
        ["Slot"] = ("Save Slot", "خانة الحفظ", "slot"), ["Rewind"] = ("Rewind", "ترجيع", "rewind"), ["Fast"] = ("Frame Unlock", "فك الفريمات", "fast"),
        ["Disc"] = ("Swap disc", "بدّل القرص", "disc"), ["Shot"] = ("Screenshot", "لقطة شاشة", "camera"), ["Cheats"] = ("Cheats", "أكواد الغش", "cheat"), ["Settings"] = ("Game Settings", "إعدادات اللعبة", "gear"),
        ["Manual"] = ("Game Manual", "دليل اللعبة", "book"), ["Fps"] = ("Frame counter", "عدّاد الفريمات", "fps"), ["Mute"] = ("Mute", "اكتم الصوت", "mute"),
        ["Restart"] = ("Restart the game", "ابدأ اللعبة من جديد", "restart"), ["Player"] = ("Switch player", "بدّل اللاعب", "player"), ["Close"] = ("Close the game", "اقفل اللعبة", "power"),
    };
    // line pictures on a 24 x 24 grid (drawn, so they stay sharp at any size)
    static readonly Dictionary<string, string> Icons = new()
    {
        ["play"] = "M8 5 L8 19 L19 12 Z",
        ["save"] = "M12 3 L12 15 M7 10 L12 15 L17 10 M4 19 L20 19",
        ["load"] = "M12 15 L12 3 M7 8 L12 3 L17 8 M4 19 L20 19",
        ["slot"] = "M5 4 L19 4 L19 20 L5 20 Z M8 4 L8 9 L16 9 L16 4 M8 14 L16 14",
        ["rewind"] = "M11 6 L4 12 L11 18 Z M20 6 L13 12 L20 18 Z",
        ["fast"] = "M4 6 L11 12 L4 18 Z M13 6 L20 12 L13 18 Z",
        ["disc"] = "M21 12 A9 9 0 1 1 3 12 A9 9 0 1 1 21 12 Z M14.5 12 A2.5 2.5 0 1 1 9.5 12 A2.5 2.5 0 1 1 14.5 12 Z",
        ["camera"] = "M5 7 L19 7 A2 2 0 0 1 21 9 L21 18 A2 2 0 0 1 19 20 L5 20 A2 2 0 0 1 3 18 L3 9 A2 2 0 0 1 5 7 Z M8 7 L10 4 L14 4 L16 7 M15.5 13.5 A3.5 3.5 0 1 1 8.5 13.5 A3.5 3.5 0 1 1 15.5 13.5 Z",
        ["cheat"] = "M8 6 L3 12 L8 18 M16 6 L21 12 L16 18 M14 4 L10 20",
        ["gear"] = "M15.2 12 A3.2 3.2 0 1 1 8.8 12 A3.2 3.2 0 1 1 15.2 12 Z M12 2 L12 5 M12 19 L12 22 M2 12 L5 12 M19 12 L22 12 M4.9 4.9 L7 7 M17 17 L19.1 19.1 M4.9 19.1 L7 17 M17 7 L19.1 4.9",
        ["book"] = "M4 5 A2 2 0 0 1 6 3 L19 3 L19 19 L6 19 A2 2 0 0 0 4 21 Z M4 5 L4 21",
        ["fps"] = "M4 18 L4 9 M9 18 L9 5 M14 18 L14 12 M19 18 L19 8",
        ["mute"] = "M4 9 L8 9 L13 5 L13 19 L8 15 L4 15 Z M17 9 L21 15 M21 9 L17 15",
        ["restart"] = "M4 12 A8 8 0 1 0 6.4 6.3 M4 4 L4 9 L9 9",
        ["power"] = "M12 3 L12 12 M6.3 6.3 A8 8 0 1 0 17.7 6.3",
        ["player"] = "M16 8 A4 4 0 1 1 8 8 A4 4 0 1 1 16 8 Z M4 21 A8 8 0 0 1 20 21",
        ["dot"] = "M14 12 A2 2 0 1 1 10 12 A2 2 0 1 1 14 12 Z",
    };
    static Control Glyph(string id, double size, IBrush fg)
    {
        var p = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(Icons.TryGetValue(id, out var d) ? d : Icons["dot"]), Stroke = fg, StrokeThickness = 2, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, Fill = id == "play" ? fg : null };
        return new Viewbox { Width = size, Height = size, Child = new Canvas { Width = 24, Height = 24, Children = { p } } };
    }
    string ItemName(MenuRow r) => Item.TryGetValue(r.Id, out var it) ? (Rtl ? it.ar : it.en) : (Rtl ? r.Ar : r.En);
    string ItemEn(MenuRow r) => Item.TryGetValue(r.Id, out var it) ? it.en : r.En;
    string IconOf(MenuRow r) => Item.TryGetValue(r.Id, out var it) ? it.icon : "dot";
    string Sub(MenuRow r, bool en = false)
    {
        bool ar = Rtl && !en;
        if (!r.On) return ar ? "مو متوفر هنا" : "Not here";
        switch (r.Id)
        {
            case "Save": case "Load": case "Slot": return ar ? $"خانة {slot}" : $"Slot {slot}";
            case "Cheats": { var m = System.Text.RegularExpressions.Regex.Match(r.En, @"\((\d+)\)"); return m.Success ? (ar ? $"{m.Groups[1].Value} كود" : $"{m.Groups[1].Value} cheats") : ""; }
            case "Settings": return en ? gSettingsEn : gSettings;
            case "Rewind": return ar ? "اضغط ✕ مطوّل" : "Hold ✕";   // (✕ drawn as the pad's picture)
            default: return "";
        }
    }
    int Idx(string id) => rows.FindIndex(r => r.Id == id);
    List<int> Ids(params string[] ids) => ids.Select(Idx).Where(i => i >= 0).ToList();

    // ---------------- building blocks ----------------
    // (the sand as it is: Ui.B takes #FFB062 for the old look's orange and gave the coral of «اقفل اللعبة»)
    static IBrush Own(string hex) => new SolidColorBrush(Color.Parse(hex));
    static readonly IBrush White = Ui.B("#F4F1EC"), Ink = Ui.B("#1B1208"), Dim = Ui.B("#B9B2A8"), Sand = Own("#FFB062"), Red = Ui.B("#FF8A5C"), Glass = Ui.B("#17FFFFFF"), Glass2 = Ui.B("#0DFFFFFF"),
        SandFill = Own("#2AFFB062"), Panel = Ui.B("#EE15171D"), Line = Ui.B("#1FFFFFFF");
    // (Plex's own SemiBold for the strong words, as Windows' menu draws them: UiFont in Menu.cs; Ui.Font stops at Medium)
    static readonly FontFamily Strong = new("avares://oasis-play/Assets/fonts#IBM Plex Sans Arabic");
    static TextBlock T(string s, double size, IBrush fg, bool bold = false) => new()
    {
        Text = s, FontSize = size, Foreground = fg, FontFamily = bold ? Strong : Ui.Font, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, TextTrimming = TextTrimming.CharacterEllipsis,
        FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, TextAlignment = TextAlignment.Left, VerticalAlignment = VerticalAlignment.Center
    };
    static Control Rich(string s, double size, IBrush fg) => Prompts.Rich(s, size, fg, Rtl);
    /// one language's words, in its own direction; ✕ ○ … as the pad's pictures
    static Control Word(string s, double size, IBrush fg, bool bold, bool rtl)
    {
        if (s.IndexOfAny("✕○□△Ⓛ Ⓡ⇧⇩☰".Replace(" ", "").ToCharArray()) >= 0) { var r = Prompts.Rich(s, size * 0.9, fg, rtl); r.HorizontalAlignment = HorizontalAlignment.Left; return r; }
        return new TextBlock { Text = s, FontSize = size, Foreground = fg, FontFamily = bold ? Strong : Ui.Font, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, TextTrimming = rtl ? TextTrimming.CharacterEllipsis : TextTrimming.None,   // (the English is never cut: it is short)
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, TextAlignment = TextAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
    }
    /// the same brush, fainter
    static IBrush Fade(IBrush b, byte a) => b is ISolidColorBrush c ? new SolidColorBrush(Color.FromArgb(a, c.Color.R, c.Color.G, c.Color.B)) : b;
    /// the Arabic at the right, the English at the left, on one line (like the list)
    static Control Two(string ar, string en, double px, double pxEn, bool bold, IBrush c, IBrush cEn) => new TwoLine(Word(ar, px, c, bold, true), Word(en, pxEn, cEn, false, false));
    // the card's sizes: the boxes' names, what is under them, the pills and the shortcuts. One size for a whole group: each line shrank by itself
    // before, so a long name stood small beside the others (as on Windows: MenuLooks.cs GroupK, StackK)
    const double BoxAr = 24, BoxEn = 17, SubAr = 18, SubEn = 15, SmallAr = 22, SmallEn = 15; double boxK = 1; int gChanged;
    static double Wide(string s, double px, bool bold, bool ar) { if (s == "") return 0; var c = Word(s, px, White, bold, ar); c.Measure(Size.Infinity); return c.DesiredSize.Width; }
    static double GroupK(IEnumerable<(string ar, string en)> l, double px, double pxEn, bool bold, double w)
    {
        double k = 1; if (!Both) return k;
        foreach (var (ar, en) in l) k = Math.Min(k, Math.Max(0.66, (w - 2) / (Wide(ar, px, bold, true) + Wide(en, pxEn, false, false) + pxEn * 0.9)));
        return k;
    }
    static double StackK(IEnumerable<(string ar, string en)> l, double px, double pxEn, double w)
    {
        double k = 1; foreach (var (ar, en) in l) k = Math.Min(k, Math.Max(0.66, (w - 2) / Math.Max(1, Math.Max(Wide(ar, px, true, true), Wide(en, pxEn, false, false))))); return k;
    }
    string Changed(bool en) => en ? gChanged + " changed" : gChanged == 1 ? "إعداد واحد متغيّر" : gChanged == 2 ? "إعدادين متغيّرين" : gChanged + " إعدادات متغيّرة";
    /// the two meeting in the middle with a dot between (a line on its own: a hint, the wheel's middle)
    static Control Meet(string ar, string en, double px, double pxEn, IBrush c, IBrush cEn)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
        if (en != "") { sp.Children.Add(Word(en, pxEn, cEn, false, false)); if (ar != "") sp.Children.Add(Word("·", pxEn, cEn, false, false)); }
        if (ar != "") sp.Children.Add(Word(ar, px, c, false, true));
        return sp;
    }
    /// a row of controls from the start side (Arabic: from the right)
    static StackPanel Across(double gap, params Control[] c)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = gap, HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left };
        foreach (var x in Rtl ? c.Reverse() : c) sp.Children.Add(x);
        return sp;
    }
    static StackPanel Stack(double gap, params Control[] c)
    {
        var sp = new StackPanel { Spacing = gap };
        foreach (var x in c) { if (x.HorizontalAlignment == HorizontalAlignment.Stretch && x is TextBlock or StackPanel) x.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left; sp.Children.Add(x); }
        return sp;
    }
    /// the board everything is drawn on: 1920 x 1080; on a small screen (a handheld's own, 7 inches) 1480 x 832.5 for the card and the pages,
    /// so they are drawn bigger (1080 lines made the text tiny there). As on Windows (MenuLooks.cs SmallScreen)
    static double SW = 1920, SH = 1080; static double Foot => SH - 76; static bool Tight => SW < 1900;
    static bool? smallScreen;
    internal static bool SmallScreen()
    {
        if (smallScreen is { } s) return s;
        try { s = Environment.GetEnvironmentVariable("OASIS_FAKE_SMALL") == "1" || (Handheld.Find() != null && !Handheld.ExternalScreen()); } catch { s = false; }
        smallScreen = s; return s;
    }
    static void Board(bool canShrink) { bool s = canShrink && (SmallScreen() || Ds.Scale >= 1.15);   /* (the player's own bigger size, Settings > Look: the board drawn a third bigger) */ SW = s ? 1480 : 1920; SH = s ? 832.5 : 1080; }
    /// x, y from the start side's top corner (Arabic: the top right)
    static void Put(Canvas b, Control c, double x, double y, double w, double h = double.NaN)
    {
        c.Width = w; if (!double.IsNaN(h)) c.Height = h;
        Canvas.SetLeft(c, Rtl ? SW - x - w : x); Canvas.SetTop(c, y); b.Children.Add(c);
    }
    static Border Round(Control c, double r) => new() { CornerRadius = new CornerRadius(r), ClipToBounds = true, Child = c };
    static Control Photo(string? f, double w, double h, double r, bool cover = true)
    {
        var bmp = Pic(f);
        Control inner = bmp != null ? new Image { Source = bmp, Stretch = cover ? Stretch.UniformToFill : Stretch.Uniform, Width = w, Height = h } : new Border { Background = Glass, Width = w, Height = h };
        return Round(inner, r);
    }
    /// the game's picture over the whole screen, blurred and darkened (the game itself cannot be shown behind the window on Linux)
    void Backdrop(Canvas b, string a, string z)
    {
        ReadGame();
        var bmp = Pic(gShot) ?? Pic(gCover);
        if (bmp != null) b.Children.Add(new Image { Source = bmp, Stretch = Stretch.UniformToFill, Width = SW, Height = SH, Effect = new BlurEffect { Radius = 18 } });
        b.Children.Add(new Border { Width = SW, Height = SH, Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse(a), 0), new GradientStop(Color.Parse(z), 1) } } });
    }
    Control GameHead(double cover, double size)
    {
        ReadGame();
        var nm = T(gName, size, White, true); if (Rtl && !gName.Any(ch => ch >= 0x600 && ch <= 0x6FF)) { nm.FlowDirection = FlowDirection.LeftToRight; nm.TextAlignment = TextAlignment.Right; }
        var t = Stack(2, nm, T(gSys, size * 0.42, Sand, true));
        t.VerticalAlignment = VerticalAlignment.Center;
        return gCover != null ? Across(20, Photo(gCover, cover * 0.72, cover, 8, false), t) : t;
    }
    /// the batteries at the end side of a band, made smaller when they do not fit it (BattBadge.cs)
    static void Batteries(Canvas b, double x, double y, double w, double h)
    {
        var row = BattBadge.Row(h); if (row.Children.Count == 0) return; double d = h * BattBadge.Ring;
        Put(b, new Viewbox { StretchDirection = StretchDirection.DownOnly, Stretch = Stretch.Uniform, Child = row, HorizontalAlignment = Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center }, x, y - (d - h) / 2, w, d);
    }
    /// the Arabic over its English, both at the right: the pills and the shortcuts
    static StackPanel OverEnglish(string ar, string en, double px, double pxEn, IBrush c, IBrush cEn)
    {
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var x in new[] { Word(ar, px, c, true, true), Word(en, pxEn, cEn, false, false) }) sp.Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Right, Child = x });
        return sp;
    }
    /// the shortcuts while playing (the same list as the list look's side), as key pictures with the names
    Control ShortcutBox(Pad? pad, double size, double tall = 0, double tiles = 160)
    {
        bool card = tall > 0;   // beside the card: as tall as it and in its colours; the title level with the game's name, each shortcut a pill level with the tiles
        var lines = new List<Control> { Both ? Two("الاختصارات وأنت تلعب", "Shortcuts while playing", size * 1.05, size * 0.85, true, Sand, Fade(Sand, 200)) : T(Rtl ? "الاختصارات وأنت تلعب" : "Shortcuts while playing", card ? BoxAr : size * 1.05, Sand, true) };
        if (card && Both) lines[0] = OverEnglish("الاختصارات وأنت تلعب", "Shortcuts while playing", BoxAr, SmallEn, Sand, Fade(Sand, 200));
        var all = Working(pad); double sk = card && Both ? StackK(all.Select(s => (s.ar, s.en)), SmallAr, SmallEn, 190) : 1;
        lines[0].Height = card ? 56 : size * 1.6; if (card) lines[0].Margin = new Thickness(6, 0, 6, tiles - 108);
        foreach (var (icons, en, ar) in all)
        {
            var keys = new List<Control>();
            foreach (var n in icons.Split('+')) { if (keys.Count > 0) keys.Add(T("+", size, Dim)); keys.Add(new Image { Source = Prompts.Get(n), Width = size * 1.6, Height = size * 1.6 }); }
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Height = card ? 64 : size * 2.1 };
            Control name = card && Both ? OverEnglish(ar, en, SmallAr * sk, SmallEn * sk, White, Fade(White, 185)) : Both ? Two(ar, en, size, size * 0.8, false, White, Dim) : T(Rtl ? ar : en, size, White);
            var k = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight }; foreach (var x in keys) k.Children.Add(x);   // key combos run left to right in Arabic too (the owner's choice)
            Grid.SetColumn(name, Rtl ? 1 : 0); Grid.SetColumn(k, Rtl ? 0 : 1); name.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left; name.VerticalAlignment = VerticalAlignment.Center;
            if (Both) { name.HorizontalAlignment = HorizontalAlignment.Stretch; name.Margin = new Thickness(14, 0, 0, 0); }   // the names in the end side's 60%, the keys at the start side
            if (Rtl) g.ColumnDefinitions = new ColumnDefinitions("Auto,*");
            g.Children.Add(name); g.Children.Add(k);
            if (card) { g.Margin = new Thickness(22, 0); lines.Add(new Border { Background = Ui.B("#26FFFFFF"), CornerRadius = new CornerRadius(32), Margin = new Thickness(0, 0, 0, 12), Child = g }); }
            else lines.Add(g);
        }
        if (card) return new Border { Background = Ui.B("#EE15171D"), CornerRadius = new CornerRadius(30), BoxShadow = BoxShadows.Parse("0 30 80 0 #CC000000"), Height = tall, Padding = new Thickness(24, 52, 24, 24), Child = Stack(0, lines.ToArray()) };
        return new Border { Background = Glass2, CornerRadius = new CornerRadius(18), Padding = new Thickness(26, 18), Child = Stack(2, lines.ToArray()) };
    }
    // (help bars: an Arabic line is drawn from the right, so "Ⓡ Ⓛ" puts L1 on the left of R1: keys left to right)
    /// the bottom bar: the buttons, and the chosen item's hint (or what just happened) at the far side
    void HelpBar(Canvas b, string extraAr = "", string extraEn = "")
    {
        string keys = Rtl ? Keys(extraAr) : Keys(extraEn);
        var text = status != "" ? status : rows[sel].Hint; var h = text.Split('|'); var hint = Rtl ? (h.Length > 1 ? h[1] : "") : h[0];
        if (Both)   // the Arabic keys at the right, the English ones at the left, the hint in both between them
        {
            string kAr = "✕ اختر      ○ كمّل اللعب" + (extraAr != "" ? "      " + extraAr : ""), kEn = "✕ Select      ○ Resume" + (extraEn != "" ? "      " + extraEn : "");
            var hc = status != "" ? Sand : Dim;
            var gb = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Background = Ui.B("#E60D0F13") };
            var ke = Prompts.Bar(kEn, 21, Dim, false); ke.Margin = new Thickness(48, 0, 24, 0);
            var ka = Prompts.Bar(kAr, 24, White, true); ka.Margin = new Thickness(24, 0, 48, 0);
            Control mid = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = Meet(hint, h[0], 20, 17, hc, Fade(hc, 190)) };
            if (Tight && text != "") ke.IsVisible = false;   // (a small screen: the English buttons step aside for a hint, or neither could be read)
            Grid.SetColumn(ke, 0); Grid.SetColumn(mid, 1); Grid.SetColumn(ka, 2); gb.Children.Add(ke); gb.Children.Add(mid); gb.Children.Add(ka);
            Canvas.SetLeft(gb, 0); Canvas.SetTop(gb, Foot); gb.Width = SW; gb.Height = 76; b.Children.Add(gb);
            return;
        }
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), Background = Ui.B("#E60D0F13") };
        var k = Prompts.Bar(keys, 26, White, Rtl); k.Margin = new Thickness(56, 0); k.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        var t = Rich(hint, 22, status != "" ? Sand : Dim); t.Margin = new Thickness(56, 0); t.HorizontalAlignment = Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        Grid.SetColumn(k, Rtl ? 1 : 0); Grid.SetColumn(t, Rtl ? 0 : 1); g.Children.Add(k); g.Children.Add(t);
        Put(b, g, 0, Foot, SW, 76);
    }
    static string Keys(string extra = "") => (Rtl ? "✕ اختر      ○ كمّل اللعب" : "✕ Select      ○ Resume") + (extra != "" ? "      " + extra : "");

    /// an item drawn as a box: the picture, the name, and under it the slot / count / settings
    Control Box(int i, double w, double h, double iconSize, double nameSize, bool vertical, bool center = false, double radius = 22)
    {
        var r = rows[i]; bool on = i == sel; var fg = r.Id == "Close" && r.On ? Red : White; var sub = Sub(r);
        if (Both) return BoxBoth(i, w, h, iconSize, nameSize, vertical, center, radius);
        var name = T(ItemName(r), nameSize, fg, true); Control subT = sub.Contains('✕') ? Rich(sub, nameSize * 0.6, on ? Ui.B("#FFC98C") : Dim) : T(sub, nameSize * 0.68, on ? Ui.B("#FFC98C") : Dim);
        Control content;
        if (vertical)
        {
            var words = new StackPanel { Spacing = 0 }; words.Children.Add(name); if (sub != "") words.Children.Add(subT);
            foreach (var x in words.Children) { x.HorizontalAlignment = center ? HorizontalAlignment.Center : Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left; if (center && x is TextBlock tb) tb.TextAlignment = TextAlignment.Center; }
            var ic = Glyph(IconOf(r), iconSize, fg); ic.HorizontalAlignment = center ? HorizontalAlignment.Center : Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            var dp = new DockPanel(); DockPanel.SetDock(ic, Dock.Top); dp.Children.Add(ic);
            words.VerticalAlignment = center ? VerticalAlignment.Center : VerticalAlignment.Bottom; if (center) ic.Margin = new Thickness(0, 0, 0, 6);
            dp.Children.Add(words); content = dp;
            if (center) { var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Clear(); sp.Children.Add(ic); sp.Children.Add(words); content = sp; }
        }
        else
        {
            var g = new Grid { ColumnDefinitions = Rtl ? new ColumnDefinitions("Auto,*,Auto") : new ColumnDefinitions("Auto,*,Auto") };
            var ic = Glyph(IconOf(r), iconSize, fg); Control val = sub.Contains('✕') ? Rich(sub, nameSize * 0.7, on ? Ui.B("#FFC98C") : Dim) : T(sub, nameSize * 0.8, on ? Ui.B("#FFC98C") : Dim); val.VerticalAlignment = VerticalAlignment.Center;
            name.Margin = new Thickness(18, 0); name.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            Grid.SetColumn(ic, Rtl ? 2 : 0); Grid.SetColumn(name, 1); Grid.SetColumn(val, Rtl ? 0 : 2);
            g.Children.Add(ic); g.Children.Add(name); g.Children.Add(val); content = g;
        }
        return new Border
        {
            Width = w, Height = h, CornerRadius = new CornerRadius(radius), Padding = center ? new Thickness(10, 14) : vertical ? new Thickness(24, 20) : new Thickness(22, 0),
            Background = on ? SandFill : Brushes.Transparent, BorderBrush = on ? Sand : null, BorderThickness = new Thickness(on ? 2.5 : 0), Opacity = r.On ? 1 : 0.45, Child = content,
            BoxShadow = default
        };
    }

    /// the box on an Arabic screen: the English beside the Arabic (under it where the box is narrow: the dock's cards, the wheel's circles)
    Control BoxBoth(int i, double w, double h, double iconSize, double nameSize, bool vertical, bool center, double radius)
    {
        var r = rows[i]; bool on = i == sel; var fg = r.Id == "Close" && r.On ? Red : White; var sub = Sub(r); var subC = on ? Ui.B("#FFC98C") : Dim; var enC = Fade(fg, 185);
        bool narrow = w > 0 && w < 240;
        var ic = Glyph(IconOf(r), iconSize, fg);
        Control content;
        if (vertical || center)
        {
            var words = new StackPanel();
            if (narrow)
            {
                var a = Word(ItemName(r), nameSize, fg, true, true); var e = Word(ItemEn(r), nameSize * 0.68, enC, false, false);
                var al = center ? HorizontalAlignment.Center : HorizontalAlignment.Right;
                a.HorizontalAlignment = al; e.HorizontalAlignment = al; if (a is TextBlock ta) ta.TextAlignment = TextAlignment.Center; if (e is TextBlock te) te.TextAlignment = TextAlignment.Center;
                words.Children.Add(a); words.Children.Add(e);
            }
            else
            {
                bool card = look == "card";
                words.Children.Add(Two(ItemName(r), ItemEn(r), card ? BoxAr * boxK : nameSize * 0.85, card ? BoxEn * boxK : nameSize * 0.6, true, fg, enC));
                if (sub != "") words.Children.Add(Two(sub, Sub(r, true), card ? SubAr : nameSize * 0.6, card ? SubEn : nameSize * 0.55, false, subC, subC));
            }
            if (center)
            {
                ic.HorizontalAlignment = HorizontalAlignment.Center; ic.Margin = new Thickness(0, 0, 0, 6);
                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; sp.Children.Add(ic); sp.Children.Add(words); content = sp;
            }
            else
            {
                ic.HorizontalAlignment = HorizontalAlignment.Right; words.VerticalAlignment = VerticalAlignment.Bottom;
                var dp = new DockPanel(); DockPanel.SetDock(ic, Dock.Top); dp.Children.Add(ic); dp.Children.Add(words); content = dp;
            }
        }
        else   // a row: the picture at the right, the Arabic after it with the English beside it, what is under the name at the left end
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
            var name = Two(ItemName(r), ItemEn(r), nameSize, nameSize * 0.7, true, fg, enC); name.Margin = new Thickness(18, 0);
            Grid.SetColumn(ic, 2); Grid.SetColumn(name, 1); ic.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(ic); g.Children.Add(name);
            if (sub != "")
            {
                var a = Word(sub, nameSize * 0.7, subC, false, true); var e = Word(Sub(r, true), nameSize * 0.56, Fade(subC, 200), false, false);
                a.HorizontalAlignment = HorizontalAlignment.Left; e.HorizontalAlignment = HorizontalAlignment.Left;
                var v = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = w > 0 ? w * 0.34 : 300 }; v.Children.Add(a); v.Children.Add(e);
                Grid.SetColumn(v, 0); g.Children.Add(v);
            }
            content = g;
        }
        return new Border
        {
            Width = w > 0 ? w : double.NaN, Height = h, CornerRadius = new CornerRadius(radius), Padding = center ? new Thickness(10, 14) : vertical ? new Thickness(20, 18) : new Thickness(22, 0),
            Background = on ? SandFill : Brushes.Transparent, BorderBrush = on ? Sand : null, BorderThickness = new Thickness(on ? 2.5 : 0), Opacity = r.On ? 1 : 0.45, Child = content,
            BoxShadow = default
        };
    }

    // ---------------- drawing a look ----------------
    void DrawLook()
    {
        ReadGame(); nav.Clear(); Board(true);
        var b = new Canvas { Width = SW, Height = SH, ClipToBounds = true };
        LookDesert(b);
        if (!nav.Any(l => l.Contains(sel)) && nav.Count > 0 && nav.Any(l => l.Count > 0)) { sel = nav.First(l => l.Count > 0)[0]; DrawLook(); return; }
        Content = MenuFit(b);
    }

    // The one look (the 2026 redesign, "Desert", as drawn in menus-new-look; the seven old looks were dropped), as on Windows (MenuLooks.cs
    // LookDesert). One language on a screen. The game's cover and name at the top, the list in a panel at the start side (thin line pictures,
    // the chosen row in a sand ring), the save slots and the shortcuts in two panels at the other side.
    static readonly string[] Group2 = { "Cheats", "Settings", "Manual", "Fast", "Fps", "Mute", "Player", "Restart" };
    void LookDesert(Canvas b)
    {
        Backdrop(b, "#C00D0F13", "#EB0D0F13");
        const double PX = 96, PW = 560, top = 222;
        double sw = Math.Min(760, SW - PX - PW - 3 * PX), sx = SW - PX - sw;
        // the game: its cover, its name, its system and "paused"
        double cw = gCover != null ? 92 : 0, cg = gCover != null ? 24 : 0;
        if (gCover != null) Put(b, new Border { CornerRadius = new CornerRadius(10), BoxShadow = BoxShadows.Parse("0 8 24 0 #66000000"), Child = Photo(gCover, 92, 128, 10, false) }, PX, 56, 92, 128);
        var nm = T(gName, 46, White, true); nm.TextTrimming = TextTrimming.None;
        if (Rtl && !gName.Any(ch => ch >= 0x600 && ch <= 0x6FF)) nm.FlowDirection = FlowDirection.LeftToRight;
        Put(b, new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = nm, HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left }, PX + cw + cg, 66, sx - PX - cw - cg - 40, 62);
        Put(b, Mid(T(gSys + "  ·  " + (Wireless ? Emu == "xemu" ? Rtl ? "اللعبة شغّالة. تلتقون من اللعب بين الأجهزة داخلها" : "Still running. Meet in the game's play between consoles" : Rtl ? "اللعبة شغّالة. تلتقون من اللعب اللاسلكي داخلها" : "Still running. Meet in the game's local wireless play" : Emu == "pspnet" ? Rtl ? "اللعبة شغّالة وأنت أونلاين" : "Still running: you are online" : Emu is "gopher64" or "flynet" || (StepRoom.Is(Core) || Core == Ps2Room.CoreFile) && EndsForAll ? Rtl ? "اللعبة شغّالة، صاحبك يلعب" : "Still running, your friend is playing" : Rtl ? "اللعب متوقف" : "Paused"), 22, Dim)), PX + cw + cg, 132, sx - PX - cw - cg - 40, 36);
        Batteries(b, sx, 92, sw, 52);
        // the list
        var items = rows.Select((r, i) => (r, i)).Where(x => x.r.Id != "Slot").Select(x => x.i).ToList();
        int cuts = 0; bool seen2 = false;
        foreach (var i in items) { if (!seen2 && Group2.Contains(rows[i].Id)) { seen2 = true; cuts++; } else if (rows[i].Id == "Close") cuts++; }
        double rowH = Math.Min(62, (Foot - 30 - top - 28 - cuts * 21) / Math.Max(1, items.Count)), h = 28 + items.Count * rowH + cuts * 21;
        Put(b, Panel2(), PX, top, PW, h);
        double y = top + 14; seen2 = false;
        foreach (var i in items)
        {
            bool cut = false;
            if (!seen2 && Group2.Contains(rows[i].Id)) { seen2 = true; cut = true; } else if (rows[i].Id == "Close") cut = true;
            if (cut) { Put(b, new Border { Background = Line }, PX + 32, y + 10, PW - 64, 1.5); y += 21; }
            nav.Add(new List<int> { i });
            Put(b, Clickable(DesertRow(i, PW - 28, rowH - 6), i), PX + 14, y, PW - 28, rowH - 6);
            y += rowH;
        }
        // the save slots: each one's picture and when it was saved ("the saved places")
        double y2 = top; int si = rows.FindIndex(r => r.Id == "Slot");
        if (si >= 0 && rows[si].On)
        {
            double tw = (sw - 64 - 3 * 16) / 4, ph = tw * 9 / 16, SH = 22 + 44 + 18 + ph + 80 + 10; Put(b, Panel2(), sx, y2, sw, SH);
            Put(b, Mid(T(Rtl ? "الأماكن المحفوظة" : "Saved spots", 25, White, true)), sx + 32, y2 + 22, sw - 64 - 100, 44);
            var keys = KeysRow("l1+r1", 30, false); keys.HorizontalAlignment = Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            Put(b, keys, sx + sw - 32 - 100, y2 + 22, 100, 44);
            for (int n = 1; n <= 4; n++)
            {
                bool on = n == slot; double tx = sx + 32 + (n - 1) * (tw + 16), ty = y2 + 84;
                var when = SlotPics.When(Game, Emu, Core, n); var pic = when != null ? SlotPics.Picture(Game, Emu, Core, n) : null;
                Control inner;
                if (pic != null) inner = new Image { Source = pic, Stretch = Stretch.UniformToFill, Width = tw, Height = ph };
                else if (when != null && ShotPic() is { } gp)   // saved, no picture of its own (DuckStation, Dolphin; no screen grab on Wayland): the game's screenshot, dimmed, the save mark on it
                {
                    var ic = Glyph("save", 32, on ? Sand : White); ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center;
                    var gg = new Grid { Width = tw, Height = ph }; gg.Children.Add(new Image { Source = gp, Stretch = Stretch.UniformToFill, Width = tw, Height = ph }); gg.Children.Add(new Border { Background = Ui.B("#780D0F13") }); gg.Children.Add(ic); inner = gg;
                }
                else { var ic = Glyph(when != null ? "save" : "slot", 32, on ? Sand : Fade(Dim, 150)); ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center; inner = new Border { Background = Glass2, Width = tw, Height = ph, Child = ic }; }
                Put(b, new Border { CornerRadius = new CornerRadius(12), ClipToBounds = true, Child = inner }, tx, ty, tw, ph);
                Put(b, new Border { CornerRadius = new CornerRadius(on ? 14 : 12), BorderBrush = on ? Sand : Line, BorderThickness = new Thickness(on ? 3 : 1.5) }, on ? tx - 3 : tx, on ? ty - 3 : ty, on ? tw + 6 : tw, on ? ph + 6 : ph);
                var t = T(Rtl ? $"خانة {n}" : $"Slot {n}", 21, on ? White : Dim, on); t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center;
                Put(b, t, tx, ty + ph + 10, tw, 32);
                var w = T(when != null ? SlotPics.Ago(when.Value, Rtl) : !SlotPics.Knows(Emu) ? "" : (Rtl ? "فاضية" : "Empty"), 17, Fade(on ? Sand : Dim, (byte)(when != null ? 255 : 150))); w.HorizontalAlignment = HorizontalAlignment.Center; w.TextAlignment = TextAlignment.Center;
                Put(b, w, tx, ty + ph + 40, tw, 28);
                // (a click on a place chooses it: with the mouse there was no way to another one)
                int to = n; var press = new Border { Background = Brushes.Transparent, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
                press.PointerPressed += (_, e) => { e.Handled = true; for (int k = (to - slot + 4) % 4; k > 0; k--) SlotStep(1); };
                Put(b, press, tx, ty, tw, ph + 72);
            }
            y2 += SH + 24;
        }
        // the shortcuts while playing: the name at the start side, the buttons in a column of their own at the end side, centred in it
        var sc = Working(Pads.LeaderPad());
        if (sc.Count > 0)
        {
            double line = Math.Min(60, Math.Max(40, (Foot - 30 - y2 - 90) / sc.Count)), kw = 210; Put(b, Panel2(), sx, y2, sw, 22 + 44 + 10 + sc.Count * line + 14);
            Put(b, Mid(T(Rtl ? "الاختصارات وأنت تلعب" : "Shortcuts while playing", 25, White, true)), sx + 32, y2 + 22, sw - 64, 44);
            double yy = y2 + 76;
            for (int j = 0; j < sc.Count; j++)
            {
                if (j > 0) Put(b, new Border { Background = Ui.B("#12FFFFFF") }, sx + 32, yy, sw - 64, 1);
                Put(b, Mid(T(Rtl ? sc[j].ar : sc[j].en, 22, Dim)), sx + 32, yy, sw - 64 - kw - 20, line);
                Put(b, KeysRow(sc[j].icons, 34, true), sx + sw - 32 - kw, yy, kw, line);
                yy += line;
            }
        }
        DesertBar(b);
    }
    /// a panel: dark glass with a thin light edge and a soft shadow
    static Border Panel2() => new() { Background = Panel, BorderBrush = Line, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(24), BoxShadow = BoxShadows.Parse("0 16 40 0 #50000000") };
    /// a line of text in the middle of its height
    static Border Mid(Control c) { c.VerticalAlignment = VerticalAlignment.Center; c.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left; return new Border { Child = c }; }   // (at the start side: Arabic at the right)
    /// one row of the list: the picture at the start side, the name after it; the chosen one in a sand ring, Close in red
    /// the mouse on a row: a click does what ✕ / Enter does there (Press); a greyed one is only chosen, its hint says why
    Control Clickable(Control c, int i)
    {
        c.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
        c.PointerPressed += (_, e) =>
        {
            e.Handled = true; if (i >= rows.Count) return;
            sel = i; status = "";
            if (!onSettings && !onCheats && !rows[i].On) { Draw(); return; }
            // (a value's left arrow: the one before; anywhere else on the row: the next)
            bool before = (onSettings || onCheats) && rows[i].ValEn != "" && e.GetPosition(c) is var p && (Rtl ? p.X < 60 : p.X > c.Bounds.Width - 318 && p.X < c.Bounds.Width - 270);
            Press(before ? Pads.Left : Pads.South);
        };
        return c;
    }
    Control DesertRow(int i, double w, double h)
    {
        var r = rows[i]; bool on = i == sel; var fg = r.Id == "Close" ? Red : White;
        var ic = Glyph(IconOf(r), 24, on && r.On && r.Id != "Close" ? Sand : fg); ic.VerticalAlignment = VerticalAlignment.Center;
        var name = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = T(ItemName(r), 25, fg, on), Margin = new Thickness(18, 0), HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        Grid.SetColumn(ic, Rtl ? 2 : 0); Grid.SetColumn(name, 1); g.Children.Add(ic); g.Children.Add(name);
        return new Border { Width = w, Height = h, CornerRadius = new CornerRadius(14), Padding = new Thickness(22, 0), Child = g, Opacity = r.On ? 1 : 0.45,
            Background = on ? (r.On ? SandFill : Glass) : Brushes.Transparent, BorderBrush = on ? (r.On ? Sand : Dim) : null, BorderThickness = new Thickness(on ? 2.5 : 0) };
    }
    /// pad buttons ("select+r1") as pictures, left to right (Arabic too: the owner's choice); centred, or at the end side
    static Control KeysRow(string icons, double ih, bool centre)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight,
            HorizontalAlignment = centre ? HorizontalAlignment.Center : Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right };
        foreach (var n in icons.Split('+'))
        {
            if (sp.Children.Count > 0 && centre) sp.Children.Add(new TextBlock { Text = "+", FontSize = ih * 0.6, Foreground = Fade(Dim, 160), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new Image { Source = Prompts.Get(n), Width = ih, Height = ih });
        }
        return new Border { Child = sp };
    }
    /// the bottom, as on Windows (GameLauncher\src\MenuLooks.cs DesertBar) and the menu's own pages: the buttons at the start side, the
    /// chosen row's hint (or what just happened) at the end side, over a soft dark fade
    void DesertBar(Canvas b)
    {
        Put(b, new Border { Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#000D0F13"), 0), new GradientStop(Color.Parse("#E60D0F13"), 1) } } }, 0, Foot - 39, SW, 115);
        var text = status != "" ? status : rows[sel].Hint; var p = text.Split('|'); var hint = Rtl ? (p.Length > 1 ? p[1] : "") : p[0];
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(Rtl ? "*,Auto" : "Auto,*"), FlowDirection = FlowDirection.LeftToRight };
        var k = Prompts.Bar(Rtl ? "✕ اختر      ○ ارجع للعبة      Ⓡ Ⓛ الخانة" : "✕ Select      ○ Back to game      Ⓛ Ⓡ Slot", 23, White, Rtl); k.VerticalAlignment = VerticalAlignment.Center; k.Margin = Rtl ? new Thickness(60, 0, 96, 0) : new Thickness(96, 0, 60, 0);
        var t = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = Rich(hint, 21, status != "" ? Sand : Dim), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right, Margin = Rtl ? new Thickness(96, 0, 0, 0) : new Thickness(0, 0, 96, 0) };
        Grid.SetColumn(k, Rtl ? 1 : 0); Grid.SetColumn(t, Rtl ? 0 : 1); g.Children.Add(k); g.Children.Add(t);
        Put(b, g, 0, Foot, SW, 76);
    }
    List<int> ring = new();   // (the wheel's: gone with the old looks)

    /// the in-game menu opens over a running game, which is full screen: the board scaled to the screen (ten-foot). A game in a window on
    /// a PC's desktop (OASIS_GAME_WINDOWED=1 or --windowed-game, set by whoever starts it so): the board at the desktop's fixed unit, in the middle
    public static bool GameWindowed => Environment.GetEnvironmentVariable("OASIS_GAME_WINDOWED") == "1" || App.Args.Contains("--windowed-game");
    static Control MenuFit(Canvas b) => Ds.DeskStage && GameWindowed && !Tight
        ? new Viewbox { StretchDirection = StretchDirection.DownOnly, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Child = new LayoutTransformControl { LayoutTransform = new ScaleTransform(Ds.DeskNow, Ds.DeskNow), Child = b } }
        : new Viewbox { Stretch = Stretch.Uniform, Child = b };

    // ---------------- a page of the menu (Cheats, Game Settings, the wheel's whole list) ----------------
    /// the card's own style, as on Windows (MenuLooks.cs LookPage): the names at the start side, each one's choice at the end side between two
    /// arrows, the chosen row white, what the chosen row does under them. It was the old list in every look
    int pageFirst;
    void DrawPage()
    {
        ReadGame(); Board(true);
        var b = new Canvas { Width = SW, Height = SH, ClipToBounds = true }; Backdrop(b, "#B30D0F13", "#CC0D0F13");
        // DS, 3DS: a picture of the two screens beside the list, changing with "Two screens" and "Main screen" (ScreensPic.cs)
        var two = onSettings ? settings.FirstOrDefault(s => s.Id == "screens") : null;
        const double rowH = 64, gap = 10, titleH = 96, hintH = 84, picGap = 28; double W = two != null && Tight ? 900 : 1100, In = W - 68, picW = two == null ? 0 : Tight ? 460 : 620, x0 = (SW - W - (two == null ? 0 : picGap + picW)) / 2;
        int shown = Math.Min(rows.Count, Math.Max(3, (int)((Foot - 32 - titleH - hintH - 20 + gap) / (rowH + gap))));
        if (sel < pageFirst) pageFirst = sel; if (sel >= pageFirst + shown) pageFirst = sel - shown + 1; pageFirst = Math.Max(0, Math.Min(pageFirst, rows.Count - shown));
        double h = titleH + shown * (rowH + gap) - gap + 20 + hintH, top = Math.Max(12, (Foot - h) / 2);
        Put(b, new Border { Background = Ui.B("#EE15171D"), CornerRadius = new CornerRadius(30), BoxShadow = BoxShadows.Parse("0 30 80 0 #CC000000") }, x0, top, W, h);
        if (two != null)
        {
            double pad = 20, vw = picW - 2 * pad, vh = (vw * 9 / 16 + 40) * 2 + 24, bh = vh + 2 * pad;   // (both layouts, one over the other)
            var pic = new Canvas(); var view = new ScreensView { Core = Core, Now = TwoScreens.Now(Core, id => settings.FirstOrDefault(s => s.Id == id)?.Saved, TwoScreens.ForAll()), Shot = ShotPic(), TextPx = 20, Words = Dim, Width = vw, Height = vh };
            Canvas.SetLeft(view, pad); Canvas.SetTop(view, pad); pic.Children.Add(view);
            Put(b, new Border { Background = Ui.B("#EE15171D"), CornerRadius = new CornerRadius(30), BoxShadow = BoxShadows.Parse("0 30 80 0 #CC000000"), Child = pic }, x0 + W + picGap, Math.Max(12, Math.Min(top, Foot - bh - 12)), picW, bh);
        }
        var (tEn, tAr) = onSettings ? ("Game Settings", "إعدادات اللعبة") : onCheats ? ("Cheats", "أكواد الغش") : onClose ? (CloseEn, CloseAr) : ("Menu", "القائمة");
        Put(b, Both ? Two(tAr, tEn, 36, 26, true, White, Dim) : Mid(T(Rtl ? tAr : tEn, 36, White, true)), x0 + 34, top + 20, In, 60);
        bool more = rows.Count > shown; double rw = In - (more ? 22 : 0), y = top + titleH;
        for (int i = pageFirst; i < pageFirst + shown; i++, y += rowH + gap) Put(b, Clickable(PageRow(rows[i], i == sel, rw, rowH), i), x0 + 34, y, rw, rowH);
        if (more)   // where we are in a long list
        {
            double tall = shown * (rowH + gap) - gap, ph = Math.Max(40, tall * shown / rows.Count), py = (tall - ph) * pageFirst / Math.Max(1, rows.Count - shown);
            Put(b, new Border { Background = Glass, CornerRadius = new CornerRadius(3) }, x0 + W - 40, top + titleH, 6, tall);
            Put(b, new Border { Background = Sand, CornerRadius = new CornerRadius(3) }, x0 + W - 40, top + titleH + py, 6, ph);
        }
        var msg = status != "" ? status : rows[sel].Hint;
        if (msg != "")
        {
            var p = msg.Split('|'); var hc = status != "" ? Sand : Dim; var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 4 };
            if (Both && p.Length > 1) { var a = Prompts.Rich(p[1], 22, hc, true); a.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(a); }
            var e = Prompts.Rich(Rtl && p.Length > 1 ? p[1] : p[0], Both ? 17 : 22, Both ? Fade(hc, 190) : hc, Rtl); e.HorizontalAlignment = HorizontalAlignment.Center; sp.Children.Add(e);
            Put(b, new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = sp }, x0 + 34, y - gap + 8, In, hintH - 6);
        }
        bool whole = !onSettings && !onCheats && !onClose;
        string kAr = whole ? "✕ اختر      ○ كمّل اللعب" : onClose ? "✕ اختر      ○ رجوع" : "✕ غيّر أو اختر      ○ رجوع", kEn = whole ? "✕ Select      ○ Resume" : onClose ? "✕ Select      ○ Back" : "✕ Change or select      ○ Back";
        var bar = new Grid { Background = Ui.B("#E60D0F13"), FlowDirection = FlowDirection.LeftToRight };
        var ke = Prompts.Bar(Rtl ? kAr : kEn, Both ? 21 : 24, Both ? Dim : White, Rtl); ke.Margin = new Thickness(56, 0); ke.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left; bar.Children.Add(ke);
        if (Both) { var ka = Prompts.Bar(kAr, 24, White, true); ka.Margin = new Thickness(56, 0); ka.HorizontalAlignment = HorizontalAlignment.Right; bar.Children.Add(ka); }
        Put(b, bar, 0, Foot, SW, 76);
        Content = MenuFit(b);
    }
    static Control PageRow(MenuRow r, bool on, double w, double h)
    {
        bool val = r.ValEn != "", off = r.ValEn is "Off" or "Default"; var fg = White; var en = on ? Ui.B("#FFC98C") : Dim;
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(val ? Rtl ? "318,*" : "*,318" : "*"), FlowDirection = FlowDirection.LeftToRight };
        // the name: both languages side by side when they fit, else the Arabic over the English
        Control name;
        double room = w - 48 - (val ? 330 : 0);
        if (!Both) name = new TextBlock { Text = Rtl ? r.Ar : r.En, FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, FontSize = (Rtl ? r.Ar : r.En).Length > 46 ? 19 : 26, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, FontFamily = Strong, FontWeight = FontWeight.SemiBold, Foreground = fg, VerticalAlignment = VerticalAlignment.Center };
        else
        {
            var a = Word(r.Ar, 26, fg, true, true); var e = Word(r.En, 20, en, false, false); a.Measure(Size.Infinity); e.Measure(Size.Infinity);
            if (a.DesiredSize.Width + e.DesiredSize.Width + 40 <= room) name = new TwoLine(a, e);
            else
            {
                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, MaxHeight = 32, HorizontalAlignment = HorizontalAlignment.Right, Child = Word(r.Ar, 23, fg, true, true) });
                sp.Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, MaxHeight = 24, HorizontalAlignment = HorizontalAlignment.Right, Child = Word(r.En, 17, en, false, false) }); name = sp;
            }
        }
        name.Margin = new Thickness(24, 0); if (val) Grid.SetColumn(name, Rtl ? 1 : 0); g.Children.Add(name);
        if (val)
        {
            var vc = off ? Dim : Sand; var cell = new Grid { ColumnDefinitions = new ColumnDefinitions("36,*,36") };
            Control Arrow(string d) => new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(d), Stroke = on ? Sand : Fade(Dim, 120), StrokeThickness = 3, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            cell.Children.Add(Arrow("M8 0 L0 8 L8 16")); var ra = Arrow("M0 0 L8 8 L0 16"); Grid.SetColumn(ra, 2); cell.Children.Add(ra);
            Control v;
            if (!Both || r.ValAr == r.ValEn || r.ValEn.Replace("x", "×") == r.ValAr) v = Word(Rtl ? r.ValAr : r.ValEn, 23, vc, true, Rtl);
            else
            {
                var a = Word(r.ValAr, 23, vc, true, true); var e = Word(r.ValEn, 18, Fade(vc, 190), false, false); a.Measure(Size.Infinity); e.Measure(Size.Infinity);
                bool one = a.DesiredSize.Width + e.DesiredSize.Width + 20 <= 246;
                var sp = new StackPanel { Orientation = one ? Orientation.Horizontal : Orientation.Vertical, Spacing = one ? 16 : 0, HorizontalAlignment = HorizontalAlignment.Center };
                a.HorizontalAlignment = e.HorizontalAlignment = HorizontalAlignment.Center; if (one) { sp.Children.Add(e); sp.Children.Add(a); } else { sp.Children.Add(a); sp.Children.Add(e); }
                v = sp;
            }
            var fit = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = v, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(fit, 1); cell.Children.Add(fit);
            var vb = new Border { CornerRadius = new CornerRadius(14), Margin = new Thickness(Rtl ? 12 : 0, 8, Rtl ? 0 : 12, 8), Background = Own(on ? "#161B1208" : off ? "#10FFFFFF" : "#2EFFB062"), Child = cell };
            if (!Rtl) Grid.SetColumn(vb, 1); g.Children.Add(vb);
        }
        return new Border { Width = w, Height = h, CornerRadius = new CornerRadius(16), Background = on ? SandFill : val ? Glass : Ui.B("#1AFFFFFF"), BorderBrush = on ? Sand : null, BorderThickness = new Thickness(on ? 2.5 : 0), Opacity = r.On ? 1 : 0.45, Child = g, BoxShadow = on ? BoxShadows.Parse("0 10 26 0 #88000000") : default };
    }

    // ---------------- the pad in a look ----------------
    /// true when the look used the button
    bool LookPad(int btn)
    {
        if (btn is Pads.L1 or Pads.R1)
        {
            SlotStep(btn == Pads.R1 ? 1 : -1);
            return true;
        }
        if (btn is not (Pads.Up or Pads.Down or Pads.Left or Pads.Right)) return false;
        int r = nav.FindIndex(l => l.Contains(sel)); if (r < 0) return false;
        int c = nav[r].IndexOf(sel);
        if (btn is Pads.Left or Pads.Right)
        {
            int d = (btn == Pads.Right ? 1 : -1) * (Rtl ? -1 : 1), nc = c + d;
            if (nc >= 0 && nc < nav[r].Count) sel = nav[r][nc];
            else return true;   // the end of the row: nothing (it changed the save slot here before, without the person meaning it)
        }
        else
        {
            int nr = r + (btn == Pads.Down ? 1 : -1);
            nr = (nr + nav.Count) % nav.Count;
            if (nr < 0 || nr >= nav.Count || nav[nr].Count == 0) return true;
            int cc = nav[r].Count <= 1 ? 0 : (int)Math.Round(c * (nav[nr].Count - 1) / (double)(nav[r].Count - 1));
            sel = nav[nr][Math.Clamp(cc, 0, nav[nr].Count - 1)];
        }
        status = ""; Draw(); return true;
    }
    /// the wheel: the left stick points at an item (read every tick)
    int lastStick = -1;
    bool LookStick()
    {
        if (ring.Count == 0) return false;   // (the wheel look is gone: nothing reads the stick now)
        int x = Pads.AxisMax(0), xm = Pads.AxisMin(0), y = Pads.AxisMax(1), ym = Pads.AxisMin(1);
        double sx = Math.Abs(x) > Math.Abs(xm) ? x : xm, sy = Math.Abs(y) > Math.Abs(ym) ? y : ym;
        if (Math.Sqrt(sx * sx + sy * sy) < 22000) { lastStick = -1; return false; }
        double a = Math.Atan2(sx * (Rtl ? -1 : 1), -sy); if (a < 0) a += 2 * Math.PI;   // 0 = up, then the way the language reads
        int k = (int)Math.Round(a / (2 * Math.PI / ring.Count)) % ring.Count;
        if (k == lastStick) return false;
        lastStick = k; if (ring[k] != sel) { sel = ring[k]; status = ""; Draw(); }
        return false;
    }
    /// the save slot one up or down (the launcher counts round the four, down = three up; the emulator moves once, later: Launcher.SyncSlot)
    void SlotStep(int d)
    {
        int times = d > 0 ? 1 : 3;
        for (int i = 0; i < times; i++) Act?.Invoke("Slot");
        slot = d > 0 ? slot % 4 + 1 : (slot + 2) % 4 + 1;
        int s = Idx("Slot"); if (s >= 0) { rows[s].En = $"Save Slot: {slot}"; rows[s].Ar = $"خانة الحفظ: {slot}"; }
        int sv = Idx("Save"); if (sv >= 0) rows[sv].Hint = $"Saves right where you are (slot {slot})|يحفظ مكانك بالضبط (الخانة {slot})";
        status = ""; Draw();
    }
}

/// two words on one line: the Arabic at the right end, the English at the left end; both a little smaller (to 65%) when they do not fit, then the Arabic cut with "…"
sealed class TwoLine : Panel
{
    readonly Control ar, en; double k = 1;
    public TwoLine(Control ar, Control en) { this.ar = ar; this.en = en; Children.Add(en); Children.Add(ar); VerticalAlignment = VerticalAlignment.Center; FlowDirection = FlowDirection.LeftToRight; }   // (left to right itself: inside a right-to-left row it is not turned round)
    double Gap => en is TextBlock t ? t.FontSize * 0.9 : 16;
    protected override Size MeasureOverride(Size av)
    {
        en.Measure(Size.Infinity); ar.Measure(Size.Infinity);
        double need = ar.DesiredSize.Width + en.DesiredSize.Width + Gap;
        k = double.IsInfinity(av.Width) || need <= av.Width ? 1 : Math.Max(0.65, av.Width / need);
        if (need * k > av.Width + 0.5) ar.Measure(new Size(Math.Max(0, av.Width / k - en.DesiredSize.Width - Gap), double.PositiveInfinity));
        double hh = Math.Max(ar.DesiredSize.Height, en.DesiredSize.Height) * k;
        return new Size(double.IsInfinity(av.Width) ? need : Math.Min(av.Width, (ar.DesiredSize.Width + en.DesiredSize.Width + Gap) * k), hh);
    }
    protected override Size ArrangeOverride(Size fin)
    {
        void Place(Control c, double x, double ox)
        {
            var d = c.DesiredSize;
            if (!(c.RenderTransform is ScaleTransform st && st.ScaleX == k) && !(k >= 1 && c.RenderTransform == null))
            {
                c.RenderTransformOrigin = new RelativePoint(ox, 0.5, RelativeUnit.Relative);
                c.RenderTransform = k < 1 ? new ScaleTransform(k, k) : null;
            }
            c.Arrange(new Rect(x, (fin.Height - d.Height) / 2, d.Width + 1, d.Height));   // (+1: a rounded-down width would cut the last letter)
        }
        Place(en, 0, 0);
        Place(ar, fin.Width - ar.DesiredSize.Width - 1, 1);
        return fin;
    }
}
