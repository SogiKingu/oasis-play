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
    public static readonly string[] Looks = { "list", "full", "side", "dock", "wheel", "tabs", "card" };
    /// <config>/menu-look.txt: one word from Looks (Settings writes it; Windows: Tools\menu-look.txt)
    static string LookFile => System.IO.Path.Combine(Paths.Config, "menu-look.txt");
    public static string LookSaved
    {
        get { try { var s = File.ReadAllText(LookFile).Trim(); if (Looks.Contains(s)) return s; } catch { } return "card"; }   // the card is the default (the owner's choice, 2026-12-09)
        set { try { Directory.CreateDirectory(Paths.Config); File.WriteAllText(LookFile, value); } catch (Exception e) { Ui.Log("menu look: " + e.Message); } }
    }
    /// the looks' names for Settings
    public static (string en, string ar)[] LookNames = { ("List (as before)", "قائمة (زي قبل)"), ("Full screen", "شاشة كاملة"), ("Side panel", "لوحة جانبية"),
        ("Bar at the bottom", "شريط تحت"), ("Wheel", "عجلة"), ("Tabs", "تبويبات"), ("Card in the middle (the default)", "بطاقة في النص (الأساسي)") };

    string look = "list"; bool lookOff;   // lookOff: the whole list for this time (the wheel's Start)
    Control? classicRoot; int tab;
    readonly List<List<int>> nav = new();   // the look's places, row by row (indexes into rows), for the pad's arrows
    bool LookOn => look != "list" && !lookOff && !onSettings && !onCheats && manualView == null;
    static bool Rtl => !Lang.En;
    /// the Arabic screens carry the English too (beside it, like the list); the English ones English only (the owner's choice)
    static bool Both => !Lang.En;

    void InitLook(Control root)
    {
        classicRoot = root;
        var a = App.Args.SkipWhile(x => x != "--look").Skip(1).FirstOrDefault();
        look = a != null && Looks.Contains(a) ? a : LookSaved;
        if (look != "list") Background = Ui.B("#071013");
        Opened += (_, _) => { if (LookOn) Draw(); };   // the game (Game, Emu) is set after the window is made: draw again with its name and pictures
    }

    // ---------------- the game: its name, system and pictures (ES-DE's gamelist and downloaded_media) ----------------
    string gName = "", gSys = "", gSettings = "", gSettingsEn = ""; string? gCover, gShot, gRead;   // gRead: the game they were read for (Game is set after the window is made)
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
            var gl = System.IO.Path.Combine(es, "gamelists", sys, "gamelist.xml");
            if (File.Exists(gl))
            {
                var doc = new XmlDocument(); doc.Load(gl);
                foreach (XmlElement g in doc.SelectNodes("/gameList/game")!)
                    if ((g["path"]?.InnerText ?? "").Replace('\\', '/').EndsWith("/" + file)) { var n = g["name"]?.InnerText; if (!string.IsNullOrWhiteSpace(n)) gName = n.Trim(); break; }
            }
            var cs = System.IO.Path.Combine(es, "custom_systems", "es_systems.xml");
            if (File.Exists(cs))
            {
                var doc = new XmlDocument(); doc.Load(cs);
                foreach (XmlElement s in doc.SelectNodes("/systemList/system")!) if (s["name"]?.InnerText == sys) { gSys = s["fullname"]?.InnerText ?? sys; break; }
            }
            string? Find(string kind) { foreach (var e in new[] { ".png", ".jpg", ".webp" }) { var p = System.IO.Path.Combine(es, "downloaded_media", sys, kind, stem + e); if (File.Exists(p)) return p; } return null; }
            gCover = Find("covers"); gShot = Find("screenshots") ?? Find("titlescreens") ?? Find("fanart");
        }
        catch (Exception e) { Ui.Log("menu look: " + e.Message); }
        try   // this game's picture settings, in short ("4K · CRT"), on the Game Settings item
        {
            var l = GameSetting.For(Emu, Core); GameSetting.Load(Game, l);
            var on = l.Where(s => s.Value > 0).Select(s => Rtl ? s.OptAr[s.Value] : s.OptEn[s.Value]).ToList();
            gSettings = l.Count == 0 ? "" : on.Count > 0 ? string.Join(" · ", on) : Rtl ? "الأساسي" : "Setup";
            var onEn = l.Where(s => s.Value > 0).Select(s => s.OptEn[s.Value]).ToList();
            gSettingsEn = l.Count == 0 ? "" : onEn.Count > 0 ? string.Join(" · ", onEn) : "Setup";
        }
        catch { }
    }

    // ---------------- the items: short names, pictures, and what is under the name ----------------
    static readonly Dictionary<string, (string en, string ar, string icon)> Item = new()
    {
        ["Resume"] = ("Resume", "كمّل اللعب", "play"), ["Save"] = ("Save State", "حفظ الحالة", "save"), ["Load"] = ("Load State", "تحميل الحالة", "load"),
        ["Slot"] = ("Save Slot", "خانة الحفظ", "slot"), ["Rewind"] = ("Rewind", "ترجيع", "rewind"), ["Fast"] = ("Frame Unlock", "فك الفريمات", "fast"),
        ["Shot"] = ("Screenshot", "صورة الشاشة", "camera"), ["Cheats"] = ("Cheats", "أكواد الغش", "cheat"), ["Settings"] = ("Game Settings", "إعدادات اللعبة", "gear"),
        ["Manual"] = ("Game Manual", "دليل اللعبة", "book"), ["Fps"] = ("Show FPS", "إظهار الفريمات", "fps"), ["Mute"] = ("Mute", "كتم الصوت", "mute"),
        ["Restart"] = ("Restart Game", "إعادة اللعبة", "restart"), ["Player"] = ("Switch Player", "غيّر اللاعب", "player"), ["Close"] = ("Close Game", "إغلاق اللعبة", "power"),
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
    static readonly IBrush White = Brushes.White, Ink = Ui.B("#0B1418"), Dim = Ui.B("#BFD3D6"), Teal = Ui.B("#5FE0D2"), Red = Ui.B("#FF8A80"), Glass = Ui.B("#17FFFFFF"), Glass2 = Ui.B("#0DFFFFFF");
    static TextBlock T(string s, double size, IBrush fg, bool bold = false) => new()
    {
        Text = s, FontSize = size, Foreground = fg, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, TextTrimming = TextTrimming.CharacterEllipsis,
        FlowDirection = Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, TextAlignment = TextAlignment.Left, VerticalAlignment = VerticalAlignment.Center
    };
    static Control Rich(string s, double size, IBrush fg) => Prompts.Rich(s, size, fg, Rtl);
    /// one language's words, in its own direction; ✕ ○ … as the pad's pictures
    static Control Word(string s, double size, IBrush fg, bool bold, bool rtl)
    {
        if (s.IndexOfAny("✕○□△Ⓛ Ⓡ⇧⇩☰".Replace(" ", "").ToCharArray()) >= 0) { var r = Prompts.Rich(s, size * 0.9, fg, rtl); r.HorizontalAlignment = HorizontalAlignment.Left; return r; }
        return new TextBlock { Text = s, FontSize = size, Foreground = fg, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, TextTrimming = rtl ? TextTrimming.CharacterEllipsis : TextTrimming.None,   // (the English is never cut: it is short)
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, TextAlignment = TextAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
    }
    /// the same brush, fainter
    static IBrush Fade(IBrush b, byte a) => b is ISolidColorBrush c ? new SolidColorBrush(Color.FromArgb(a, c.Color.R, c.Color.G, c.Color.B)) : b;
    /// the Arabic at the right, the English at the left, on one line (like the list)
    static Control Two(string ar, string en, double px, double pxEn, bool bold, IBrush c, IBrush cEn) => new TwoLine(Word(ar, px, c, bold, true), Word(en, pxEn, cEn, false, false));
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
    /// x, y from the start side's top corner (Arabic: the top right)
    static void Put(Canvas b, Control c, double x, double y, double w, double h = double.NaN)
    {
        c.Width = w; if (!double.IsNaN(h)) c.Height = h;
        Canvas.SetLeft(c, Rtl ? 1920 - x - w : x); Canvas.SetTop(c, y); b.Children.Add(c);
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
        if (bmp != null) b.Children.Add(new Image { Source = bmp, Stretch = Stretch.UniformToFill, Width = 1920, Height = 1080, Effect = new BlurEffect { Radius = 18 } });
        b.Children.Add(new Border { Width = 1920, Height = 1080, Background = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse(a), 0), new GradientStop(Color.Parse(z), 1) } } });
    }
    Control GameHead(double cover, double size)
    {
        ReadGame();
        var nm = T(gName, size, White, true); if (Rtl && !gName.Any(ch => ch >= 0x600 && ch <= 0x6FF)) { nm.FlowDirection = FlowDirection.LeftToRight; nm.TextAlignment = TextAlignment.Right; }
        var t = Stack(2, nm, T(gSys, size * 0.42, Teal, true));
        t.VerticalAlignment = VerticalAlignment.Center;
        return gCover != null ? Across(20, Photo(gCover, cover * 0.72, cover, 8, false), t) : t;
    }
    /// the batteries: the handheld's own first (its picture), then each controller's; Arabic: from the right, the fill from the right
    static Control Batteries()
    {
        var list = new List<Battery>();
        try { if (Handheld.HasBattery() && Handheld.ReadBattery(out int dp, out bool ac)) list.Add(new Battery("device", 0, dp, ac ? (dp >= 100 ? 4 : 3) : 1)); } catch { }
        try { list.AddRange(Pads.Batteries()); } catch { }
        return Across(10, list.Select(Pill).ToArray());
    }
    static Control Pill(Battery b)
    {
        bool known = b.Pct >= 0;
        var col = b.State == 3 ? "#5FE0D2" : !known ? "#F3F7F7" : b.Pct <= 10 ? "#E6463C" : b.Pct <= 25 ? "#FFB062" : "#5FE0D2";
        Control who;
        var u = new Uri($"avares://oasis-play/Assets/pads/{b.Kind}.png");
        if (b.Kind == "device" && Avalonia.Platform.AssetLoader.Exists(u))
            who = new Border { Width = 52, Height = 52, Margin = new Thickness(0, -12), Background = White, OpacityMask = new ImageBrush(new Bitmap(Avalonia.Platform.AssetLoader.Open(u))) { Stretch = Stretch.Uniform } };
        else who = T("P" + b.Player, 22, White);
        var fill = new Border { Width = known ? 26 * Math.Clamp(b.Pct / 100.0, 0.08, 1) : 0, Background = Ui.B(col), CornerRadius = new CornerRadius(1), HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left };
        var cell = new Border { Width = 34, Height = 16, BorderBrush = White, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(4), Padding = new Thickness(2), Child = fill };
        var pct = T(known ? b.Pct + "%" : b.State == 2 ? "USB" : "?", 22, White); pct.FlowDirection = FlowDirection.LeftToRight;
        var row = Across(10, who, cell, pct); row.VerticalAlignment = VerticalAlignment.Center;
        return new Border { Background = Ui.B("#1AFFFFFF"), CornerRadius = new CornerRadius(22), Padding = new Thickness(16, 7), Child = row };
    }
    /// the shortcuts while playing (the same list as the list look's side), as key pictures with the names
    Control ShortcutBox(Pad? pad, double size, double tall = 0)
    {
        bool card = tall > 0;   // beside the card: as tall as it and in its colours; the title level with the game's name, each shortcut a pill level with the tiles
        var lines = new List<Control> { Both ? Two("الاختصارات وأنت تلعب", "Shortcuts while playing", card ? 25 : size * 1.05, card ? 16 : size * 0.85, true, Teal, Fade(Teal, 200)) : T(Rtl ? "الاختصارات وأنت تلعب" : "Shortcuts while playing", card ? 25 : size * 1.05, Teal, true) };
        lines[0].Height = card ? 48 : size * 1.6; if (card) lines[0].Margin = new Thickness(6, 0, 6, 60);
        foreach (var (icons, en, ar) in ShortcutList(pad))
        {
            var keys = new List<Control>();
            foreach (var n in icons.Split('+')) { if (keys.Count > 0) keys.Add(T("+", size, Dim)); keys.Add(new Image { Source = Prompts.Get(n), Width = size * 1.6, Height = size * 1.6 }); }
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Height = card ? 64 : size * 2.1 };
            Control name = Both ? Two(ar, en, size, size * 0.8, false, White, Dim) : T(Rtl ? ar : en, size, White);
            var k = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight }; foreach (var x in keys) k.Children.Add(x);   // key combos run left to right in Arabic too (the owner's choice)
            Grid.SetColumn(name, Rtl ? 1 : 0); Grid.SetColumn(k, Rtl ? 0 : 1); name.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left; name.VerticalAlignment = VerticalAlignment.Center;
            if (Both) { name.HorizontalAlignment = HorizontalAlignment.Stretch; name.Margin = new Thickness(14, 0, 0, 0); }   // the names in the end side's 60%, the keys at the start side
            if (Rtl) g.ColumnDefinitions = new ColumnDefinitions("Auto,*");
            g.Children.Add(name); g.Children.Add(k);
            if (card) { g.Margin = new Thickness(22, 0); lines.Add(new Border { Background = Ui.B("#26FFFFFF"), CornerRadius = new CornerRadius(32), Margin = new Thickness(0, 0, 0, 12), Child = g }); }
            else lines.Add(g);
        }
        if (card) return new Border { Background = Ui.B("#F20B1418"), CornerRadius = new CornerRadius(30), BoxShadow = BoxShadows.Parse("0 30 80 0 #CC000000"), Height = tall, Padding = new Thickness(24, 52, 24, 24), Child = Stack(0, lines.ToArray()) };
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
            var hc = status != "" ? Teal : Dim;
            var gb = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Background = Ui.B("#E6071013") };
            var ke = Prompts.Rich(kEn, 21, Dim, false); ke.Margin = new Thickness(48, 0, 24, 0);
            var ka = Prompts.Rich(kAr, 24, White, true); ka.Margin = new Thickness(24, 0, 48, 0);
            var mid = Meet(hint, h[0], 20, 17, hc, Fade(hc, 190));
            Grid.SetColumn(ke, 0); Grid.SetColumn(mid, 1); Grid.SetColumn(ka, 2); gb.Children.Add(ke); gb.Children.Add(mid); gb.Children.Add(ka);
            Canvas.SetLeft(gb, 0); Canvas.SetTop(gb, 1004); gb.Width = 1920; gb.Height = 76; b.Children.Add(gb);
            return;
        }
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), Background = Ui.B("#E6071013") };
        var k = Rich(keys, 26, White); k.Margin = new Thickness(56, 0); k.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        var t = Rich(hint, 22, status != "" ? Teal : Dim); t.Margin = new Thickness(56, 0); t.HorizontalAlignment = Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        Grid.SetColumn(k, Rtl ? 1 : 0); Grid.SetColumn(t, Rtl ? 0 : 1); g.Children.Add(k); g.Children.Add(t);
        Put(b, g, 0, 1004, 1920, 76);
    }
    static string Keys(string extra = "") => (Rtl ? "✕ اختر      ○ كمّل اللعب" : "✕ Select      ○ Resume") + (extra != "" ? "      " + extra : "");

    /// an item drawn as a box: the picture, the name, and under it the slot / count / settings
    Control Box(int i, double w, double h, double iconSize, double nameSize, bool vertical, bool center = false, double radius = 22)
    {
        var r = rows[i]; bool on = i == sel; var fg = on ? Ink : r.Id == "Close" && r.On ? Red : White; var sub = Sub(r);
        if (Both) return BoxBoth(i, w, h, iconSize, nameSize, vertical, center, radius);
        var name = T(ItemName(r), nameSize, fg, true); Control subT = sub.Contains('✕') ? Rich(sub, nameSize * 0.6, on ? Ui.B("#3A5257") : Dim) : T(sub, nameSize * 0.68, on ? Ui.B("#3A5257") : Dim);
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
            var ic = Glyph(IconOf(r), iconSize, fg); Control val = sub.Contains('✕') ? Rich(sub, nameSize * 0.7, on ? Ui.B("#3A5257") : Dim) : T(sub, nameSize * 0.8, on ? Ui.B("#3A5257") : Dim); val.VerticalAlignment = VerticalAlignment.Center;
            name.Margin = new Thickness(18, 0); name.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            Grid.SetColumn(ic, Rtl ? 2 : 0); Grid.SetColumn(name, 1); Grid.SetColumn(val, Rtl ? 0 : 2);
            g.Children.Add(ic); g.Children.Add(name); g.Children.Add(val); content = g;
        }
        return new Border
        {
            Width = w, Height = h, CornerRadius = new CornerRadius(radius), Padding = center ? new Thickness(10, 14) : vertical ? new Thickness(24, 20) : new Thickness(22, 0),
            Background = on ? White : Glass, Opacity = r.On ? 1 : 0.45, Child = content,
            BoxShadow = on ? BoxShadows.Parse("0 12 30 0 #99000000") : default
        };
    }

    /// the box on an Arabic screen: the English beside the Arabic (under it where the box is narrow: the dock's cards, the wheel's circles)
    Control BoxBoth(int i, double w, double h, double iconSize, double nameSize, bool vertical, bool center, double radius)
    {
        var r = rows[i]; bool on = i == sel; var fg = on ? Ink : r.Id == "Close" && r.On ? Red : White; var sub = Sub(r); var subC = on ? Ui.B("#3A5257") : Dim; var enC = Fade(fg, 185);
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
                words.Children.Add(Two(ItemName(r), ItemEn(r), nameSize * 0.85, nameSize * 0.6, true, fg, enC));
                if (sub != "") words.Children.Add(Two(sub, Sub(r, true), nameSize * 0.6, nameSize * 0.55, false, subC, subC));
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
            Background = on ? White : Glass, Opacity = r.On ? 1 : 0.45, Child = content,
            BoxShadow = on ? BoxShadows.Parse("0 12 30 0 #99000000") : default
        };
    }

    // ---------------- drawing a look ----------------
    void DrawLook()
    {
        ReadGame(); nav.Clear();
        var b = new Canvas { Width = 1920, Height = 1080, ClipToBounds = true };
        switch (look)
        {
            case "full": LookFull(b); break;
            case "side": LookSide(b); break;
            case "dock": LookDock(b); break;
            case "wheel": LookWheel(b); break;
            case "tabs": LookTabs(b); break;
            default: LookCard(b); break;
        }
        if (!nav.Any(l => l.Contains(sel)) && nav.Count > 0 && nav.Any(l => l.Count > 0)) { sel = nav.First(l => l.Count > 0)[0]; DrawLook(); return; }
        Content = new Viewbox { Stretch = Stretch.Uniform, Child = b };
    }

    // A: a full screen of tiles
    void LookFull(Canvas b)
    {
        Backdrop(b, "#F0071013", "#F7071013");
        Put(b, GameHead(120, 50), 64, 40, 1200, 130);
        var bat = Batteries(); bat.HorizontalAlignment = Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right; Put(b, bat, 1100, 70, 756);
        var top = Ids("Resume", "Save", "Load", "Rewind"); nav.Add(top);
        for (int i = 0; i < top.Count; i++) Put(b, Box(top[i], (1792 + 20) / top.Count - 20, 168, 46, 32, true), 64 + i * (1792 + 20) / top.Count, 200, (1792 + 20) / top.Count - 20, 168);
        // the save slots (L1 / R1): the chosen one marked
        Put(b, Both ? Two("خانات الحفظ (L1 / R1)", "Save slots (L1 / R1)", 24, 19, true, Teal, Fade(Teal, 200)) : T(Rtl ? "خانات الحفظ (L1 / R1)" : "Save slots (L1 / R1)", 24, Teal, true), 64, 392, 600, 36);
        for (int s = 1; s <= 4; s++)
        {
            bool on = s == slot;
            var cell = new Border { Height = 64, CornerRadius = new CornerRadius(14), Background = on ? Ui.B("#335FE0D2") : Glass2, BorderBrush = on ? Teal : Brushes.Transparent, BorderThickness = new Thickness(3),
                Child = Both ? Meet("خانة " + s, "Slot " + s, 26, 20, on ? White : Dim, Fade(on ? White : Dim, 190)) : T((Rtl ? "خانة " : "Slot ") + s, 26, on ? White : Dim, on) };
            cell.Child!.HorizontalAlignment = HorizontalAlignment.Center;
            Put(b, cell, 64 + (s - 1) * 455, 432, 435, 64);
        }
        var rest = rows.Select((r, i) => (r, i)).Where(x => x.r.Id is not ("Resume" or "Save" or "Load" or "Rewind" or "Slot")).Select(x => x.i).ToList();
        for (int k = 0; k < rest.Count; k += 2)
        {
            var pair = rest.Skip(k).Take(2).ToList(); nav.Add(pair);
            for (int c = 0; c < pair.Count; c++) Put(b, Box(pair[c], 550, 62, 30, 27, false, radius: 14), 64 + c * 570, 528 + k / 2 * 74, 550, 62);
        }
        Put(b, ShortcutBox(Pads.LeaderPad(), 22), 1276, 528, 580);
        HelpBar(b, "Ⓡ Ⓛ الخانة", "Ⓛ Ⓡ Slot");
    }

    // B: a panel at the side, the game's picture beside it
    void LookSide(Canvas b)
    {
        Backdrop(b, "#80071013", "#B3071013");
        var panel = new Border { Background = Ui.B("#F00B1418") }; Put(b, panel, 0, 0, 720, 1004);
        Put(b, GameHead(96, 38), 34, 36, 650, 100);
        var bat = Batteries(); Put(b, bat, 34, 150, 650);
        var items = rows.Select((r, i) => (r, i)).Where(x => x.r.Id != "Slot").Select(x => x.i).ToList();
        double y = 214, gap = items.Count > 12 ? 52 : 58;
        foreach (var i in items)
        {
            nav.Add(new List<int> { i });
            if (rows[i].Id is "Cheats" or "Fast" or "Fps") { Put(b, new Border { Height = 1, Background = Ui.B("#22FFFFFF") }, 58, y + 4, 604, 1); y += 10; }
            Put(b, Box(i, 672, gap - 6, 28, 26, false, radius: 14), 24, y, 672, gap - 6); y += gap;
        }
        var pic = Photo(gShot ?? gCover, 460, 345, 16); Put(b, pic, 1400, 60, 460, 345);
        var cap = new Border { Background = Ui.B("#B3000000"), Padding = new Thickness(14, 6), CornerRadius = new CornerRadius(0, 0, 16, 16), Child = Both ? Two($"خانة الحفظ: {slot} (L1 / R1)", $"Save slot: {slot}", 20, 16, false, White, Dim) : T(Rtl ? $"خانة الحفظ: {slot} (L1 / R1)" : $"Save slot: {slot} (L1 / R1)", 20, White) };
        Put(b, cap, 1400, 365, 460, 40);
        Put(b, ShortcutBox(Pads.LeaderPad(), 20), 1400, 640, 460);
        HelpBar(b);
    }

    // C: cards in a bar at the bottom; the rarer ones above them (↑)
    void LookDock(Canvas b)
    {
        Backdrop(b, "#33071013", "#F2071013");
        var head = new Border { Background = Ui.B("#CC071013"), CornerRadius = new CornerRadius(20), Padding = new Thickness(16, 12), Child = GameHead(70, 30) };
        head.HorizontalAlignment = Rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        Put(b, new Panel { Children = { head } }, 56, 40, 1000);
        var bat = Batteries(); bat.HorizontalAlignment = Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right; Put(b, bat, 1100, 48, 764);
        var more = Ids("Fast", "Fps", "Mute", "Restart", "Player");
        var main = rows.Select((r, i) => (r, i)).Where(x => x.r.Id is not ("Slot" or "Fast" or "Fps" or "Mute" or "Restart" or "Player")).Select(x => x.i).ToList();
        nav.Add(more); nav.Add(main);
        double x = 56;
        foreach (var i in more) { var p = Small(i); Put(b, p, x, 640, 250, 64); x += 266; }
        Put(b, Both ? Two($"الحفظ في خانة {slot} · L1 / R1 تغيّر الخانة", $"Saving to slot {slot} · L1 / R1 changes it", 24, 19, false, Dim, Fade(Dim, 190)) : T(Rtl ? $"الحفظ في خانة {slot} · L1 / R1 تغيّر الخانة" : $"Saving to slot {slot} · L1 / R1 changes it", 24, Dim), 56, 728, 1300, 40);
        double w = Math.Min(200, (1808 - (main.Count - 1) * 16) / (double)Math.Max(1, main.Count));
        for (int k = 0; k < main.Count; k++) Put(b, Box(main[k], w, w, 44, 24, true, radius: 24), 56 + k * (w + 16), main[k] == sel ? 776 : 790, w, w);
        HelpBar(b, "⇧ المزيد", "⇧ More");
    }
    /// a small item (the dock's upper row, the card's lower row)
    Control Small(int i)
    {
        var r = rows[i]; bool on = i == sel; var fg = on ? Ink : White;
        if (Both)   // the picture at the right, the Arabic beside it, the English at the left
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(18, 0) };
            var ic = Glyph(IconOf(r), 24, fg); ic.VerticalAlignment = VerticalAlignment.Center; ic.Margin = new Thickness(10, 0, 0, 0);
            var t = Two(ItemName(r), ItemEn(r), 19, 14, on, fg, Fade(fg, 185)); t.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(ic, 1); g.Children.Add(t); g.Children.Add(ic);
            return new Border { CornerRadius = new CornerRadius(32), Background = on ? White : Ui.B("#26FFFFFF"), Opacity = r.On ? 1 : 0.45, Child = g };
        }
        var row = Across(10, Glyph(IconOf(r), 26, fg), T(ItemName(r), 22, fg, on)); row.HorizontalAlignment = HorizontalAlignment.Center; row.VerticalAlignment = VerticalAlignment.Center;
        return new Border { CornerRadius = new CornerRadius(32), Background = on ? White : Ui.B("#26FFFFFF"), Opacity = r.On ? 1 : 0.45, Child = row };
    }

    // D: a wheel in the middle; the stick points at what you want (Start: the whole list)
    List<int> ring = new();
    void LookWheel(Canvas b)
    {
        Backdrop(b, "#D9071013", "#E6071013");
        ring = Ids("Resume", "Save", "Load", "Rewind", "Cheats", "Settings", "Shot", "Close");
        if (ring.Count < 8 && Idx("Manual") >= 0) ring.Insert(ring.Count - 1, Idx("Manual"));
        nav.Add(ring);
        double cx = 960, cy = 520, R = 300;
        b.Children.Add(new Ellipse { Width = R * 2, Height = R * 2, Stroke = Ui.B("#22FFFFFF"), StrokeThickness = 3, [Canvas.LeftProperty] = cx - R, [Canvas.TopProperty] = cy - R });
        for (int k = 0; k < ring.Count; k++)
        {
            double a = k * 2 * Math.PI / ring.Count, x = cx + (Rtl ? -1 : 1) * R * Math.Sin(a), y = cy - R * Math.Cos(a);   // from the top, the way the language reads
            bool on = ring[k] == sel; double s = on ? 200 : 176;
            var bub = Box(ring[k], s, s, 42, 21, true, center: true, radius: s / 2);
            Canvas.SetLeft(bub, x - s / 2); Canvas.SetTop(bub, y - s / 2); b.Children.Add(bub);
            if (on) b.Children.Add(new Line { StartPoint = new Point(cx + (x - cx) * 0.5, cy + (y - cy) * 0.5), EndPoint = new Point(cx + (x - cx) * 0.62, cy + (y - cy) * 0.62), Stroke = Teal, StrokeThickness = 8, StrokeLineCap = PenLineCap.Round });
        }
        var mid = Both ? Stack(4, Photo(gCover, 96, 128, 8, false), Meet(ItemName(rows[sel]), ItemEn(rows[sel]), 24, 18, White, Fade(White, 190)), Meet(Sub(rows[sel]), Sub(rows[sel], true), 18, 15, Dim, Fade(Dim, 190)))
            : Stack(4, Photo(gCover, 96, 128, 8, false), T(ItemName(rows[sel]), 26, White, true), T(Sub(rows[sel]), 20, Dim));
        foreach (var c in mid.Children) c.HorizontalAlignment = HorizontalAlignment.Center;
        Canvas.SetLeft(mid, cx - 190); Canvas.SetTop(mid, cy - 110); mid.Width = 380; b.Children.Add(mid);
        Put(b, Stack(0, T(gName, 36, White, true), T(gSys, 20, Teal, true)), 56, 40, 900);
        var bat = Batteries(); bat.HorizontalAlignment = Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right; Put(b, bat, 1100, 48, 764);
        HelpBar(b, "☰ القائمة كاملة", "☰ Whole list");
    }

    // E: tabs across the top (L1 / R1)
    List<(string en, string ar, List<int> items)> TabList() => new List<(string, string, List<int>)>
    {
        ("Playing", "اللعب", Ids("Resume", "Rewind", "Fast", "Shot", "Restart", "Player", "Close")),
        ("Saves", "الحفظ", Ids("Save", "Load", "Slot")),
        ("Picture & sound", "الشاشة والصوت", Ids("Settings", "Fps", "Mute")),
        ("Extras", "الإضافات", Ids("Cheats", "Manual")),
    }.Where(t => t.Item3.Count > 0).ToList();
    void LookTabs(Canvas b)
    {
        Backdrop(b, "#F2071013", "#F7071013");
        var tabs = TabList(); tab = Math.Clamp(tab, 0, tabs.Count - 1);
        var chips = new List<Control> { new Image { Source = Prompts.Get("l1"), Width = 40, Height = 40 } };
        for (int t = 0; t < tabs.Count; t++)
        {
            bool on = t == tab;
            Control word = Both ? new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, FlowDirection = FlowDirection.LeftToRight, Children = { Word(tabs[t].en, 19, on ? Ui.B("#3A5257") : Fade(Dim, 190), false, false), Word(tabs[t].ar, 26, on ? Ink : Dim, on, true) } }
                : T(Rtl ? tabs[t].ar : tabs[t].en, 28, on ? Ink : Dim, on);
            chips.Add(new Border { CornerRadius = new CornerRadius(30), Padding = new Thickness(30, 10), Background = on ? White : Brushes.Transparent, Child = word });
        }
        chips.Add(new Image { Source = Prompts.Get("r1"), Width = 40, Height = 40 });
        var strip = Across(8, chips.ToArray()); strip.VerticalAlignment = VerticalAlignment.Center;
        Put(b, strip, 56, 36, 1200, 64);
        var bat = Batteries(); bat.HorizontalAlignment = Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right; Put(b, bat, 1260, 44, 604);
        var items = tabs[tab].items; foreach (var i in items) nav.Add(new List<int> { i });
        for (int k = 0; k < items.Count; k++) Put(b, Box(items[k], 1150, 96, 40, 32, false, radius: 18), 56, 150 + k * 112, 1150, 96);
        Put(b, Photo(gShot ?? gCover, 560, 315, 16), 1304, 150, 560, 315);
        Put(b, Stack(2, T(gName, 34, White, true), T(gSys, 20, Teal, true)), 1304, 480, 560);
        Put(b, ShortcutBox(Pads.LeaderPad(), 20), 1304, 600, 560);
        HelpBar(b, "Ⓡ Ⓛ القسم", "Ⓛ Ⓡ Tab");
    }

    // F: a small card in the middle
    void LookCard(Canvas b)
    {
        Backdrop(b, "#B3071013", "#CC071013");
        var big = Ids("Resume", "Save", "Load", "Cheats", "Settings", "Close");
        var small = rows.Select((r, i) => (r, i)).Where(x => !big.Contains(x.i) && x.r.Id != "Slot").Select(x => x.i).ToList();
        int rowsBig = (big.Count + 2) / 3;
        double h = 34 + 100 + 26 + rowsBig * 166 + (small.Count > 0 ? 18 + 64 + (int)(Math.Ceiling(small.Count / 5.0) - 1) * 76 : 0) + 34, top = Math.Max(40, (1004 - h) / 2);
        double cx = 286;   // the card and the shortcuts beside it (as tall as the card), the two in the middle
        Put(b, new Border { Background = Ui.B("#F20B1418"), CornerRadius = new CornerRadius(30), BoxShadow = BoxShadows.Parse("0 30 80 0 #CC000000") }, cx, top, 900, h);
        Put(b, ShortcutBox(Pads.LeaderPad(), 21, h), cx + 928, top, 420, h);
        Put(b, GameHead(84, 32), cx + 34, top + 34, 520, 100);
        var bat = Batteries(); bat.HorizontalAlignment = Rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right; Put(b, bat, cx + 550, top + 52, 316);
        for (int k = 0; k < big.Count; k += 3) nav.Add(big.Skip(k).Take(3).ToList());
        for (int k = 0; k < big.Count; k++) Put(b, Box(big[k], 268, 150, 46, 26, true, center: true), cx + 34 + k % 3 * 284, top + 160 + k / 3 * 166, 268, 150);
        double y = top + 160 + rowsBig * 166 + 18;
        int per = small.Count == 0 ? 1 : (int)Math.Ceiling(small.Count / Math.Ceiling(small.Count / 5.0));   // even rows: 6 = 3 + 3
        for (int k = 0; k < small.Count; k += per)
        {
            var part = small.Skip(k).Take(per).ToList(); nav.Add(part);
            double w = (832 - (part.Count - 1) * 12) / part.Count;
            for (int c = 0; c < part.Count; c++) Put(b, Small(part[c]), cx + 34 + c * (w + 12), y, w, 64);
            y += 76;
        }
        HelpBar(b, "Ⓡ Ⓛ الخانة", "Ⓛ Ⓡ Slot");
    }

    // ---------------- the pad in a look ----------------
    /// true when the look used the button
    bool LookPad(int btn)
    {
        if (look == "wheel")
        {
            if (btn == Pads.Start) { lookOff = true; Content = classicRoot; Draw(); return true; }
            int k = ring.IndexOf(sel); if (k < 0 || ring.Count == 0) return false;
            int n = ring.Count;
            if (btn == Pads.Up) k = 0; else if (btn == Pads.Down) k = n / 2;
            else if (btn == Pads.Right) k = (k + (Rtl ? n - 1 : 1)) % n; else if (btn == Pads.Left) k = (k + (Rtl ? 1 : n - 1)) % n;
            else if (btn is Pads.L1 or Pads.R1) { SlotStep(btn == Pads.R1 ? 1 : -1); return true; }
            else return false;
            sel = ring[k]; status = ""; Draw(); return true;
        }
        if (btn is Pads.L1 or Pads.R1)
        {
            if (look == "tabs") { var n = TabList().Count; tab = (tab + (btn == Pads.R1 ? 1 : n - 1)) % n; sel = TabList()[tab].items[0]; status = ""; Draw(); }
            else SlotStep(btn == Pads.R1 ? 1 : -1);
            return true;
        }
        if (btn is not (Pads.Up or Pads.Down or Pads.Left or Pads.Right)) return false;
        int r = nav.FindIndex(l => l.Contains(sel)); if (r < 0) return false;
        int c = nav[r].IndexOf(sel);
        if (btn is Pads.Left or Pads.Right)
        {
            int d = (btn == Pads.Right ? 1 : -1) * (Rtl ? -1 : 1), nc = c + d;
            if (nc >= 0 && nc < nav[r].Count) sel = nav[r][nc];
            else if (rows[sel].Id is "Save" or "Load") { SlotStep(d * (Rtl ? -1 : 1)); return true; }
            else return true;
        }
        else
        {
            int nr = r + (btn == Pads.Down ? 1 : -1);
            if (look == "tabs" || nav.Count == 1 || look == "side") nr = (nr + nav.Count) % nav.Count;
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
        if (look != "wheel" || !LookOn || ring.Count == 0) return false;
        int x = Pads.AxisMax(0), xm = Pads.AxisMin(0), y = Pads.AxisMax(1), ym = Pads.AxisMin(1);
        double sx = Math.Abs(x) > Math.Abs(xm) ? x : xm, sy = Math.Abs(y) > Math.Abs(ym) ? y : ym;
        if (Math.Sqrt(sx * sx + sy * sy) < 22000) { lastStick = -1; return false; }
        double a = Math.Atan2(sx * (Rtl ? -1 : 1), -sy); if (a < 0) a += 2 * Math.PI;   // 0 = up, then the way the language reads
        int k = (int)Math.Round(a / (2 * Math.PI / ring.Count)) % ring.Count;
        if (k == lastStick) return false;
        lastStick = k; if (ring[k] != sel) { sel = ring[k]; status = ""; Draw(); }
        return false;
    }
    /// the save slot one up or down (the emulator's "next slot" key: down = three times round the four)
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
