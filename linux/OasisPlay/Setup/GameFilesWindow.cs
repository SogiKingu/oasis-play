// Oasis Play - Settings > an emulator's page > "<emulator> games and their files" (Windows and Linux):
// every game with its number in its emulator and buttons for its files (saves, save states, texture packs / mods, cheats, its settings in the
// emulator, shader cache, screenshots), its patches and Switch mods on / off, its cheats, play time, size, update / DLC and PS3 status.
// Data: Tools/game-files.json (GameScan); the cheats are the in-game menu's lists (Cheats).
using System.Diagnostics;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using static OasisPlay.Setup.SettingsView;

namespace OasisPlay.Setup;

public class GameFilesWindow : Window
{
    readonly string[] systems; readonly ListBox list = new(); readonly StackPanel det = new(); readonly TextBlock stat = new() { Foreground = Gray, FontSize = 13, Margin = new Thickness(0, 0, 0, 6) };
    readonly TextBox search = new() { FontSize = 15, Margin = new Thickness(0, 0, 12, 0), Padding = new Thickness(6, 4) };
    readonly Button rescan = Btn(Tr("امسح الألعاب من جديد", "Scan the games again"), pad: "12,5,12,5"), upd = Btn(Tr("حدّث أكواد الغش والباتشات", "Update cheats and patches"), pad: "12,5,12,5");
    List<GameInfo> games = new();
    const string LRM = "‎";

    public GameFilesWindow(string[] systems, string title)
    {
        this.systems = systems;
        Title = Tr($"\u202Bألعاب {title} وملفاتها\u202C", $"{title} games and their files"); Width = 1000; Height = 720; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft; FontFamily = Ui.Font; Background = SettingsView.ShPanel;
        var dock = new DockPanel { Margin = new Thickness(20, 16, 20, 16) }; Content = dock;
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; DockPanel.SetDock(top, Dock.Top); dock.Children.Add(top);
        DockPanel.SetDock(rescan, Dock.Left); top.Children.Add(rescan);
        upd.Margin = new Thickness(8, 0, 0, 0); ToolTip.SetTip(upd, Tr("آخر أكواد الغش والباتشات من مصدر كل محاكي: أكواد غش RetroArch، أكواد Dolphin، باتشات RPCS3، حزم Cemu", "The newest cheats and patches from each emulator's source: RetroArch cheats, Dolphin codes, RPCS3 patches, Cemu packs")); DockPanel.SetDock(upd, Dock.Left); top.Children.Add(upd);
        top.Children.Add(search);
        DockPanel.SetDock(stat, Dock.Top); dock.Children.Add(stat);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("360,*") }; dock.Children.Add(grid);
        list.Background = Box; list.Foreground = White; list.FontSize = 14; ScrollViewer.SetHorizontalScrollBarVisibility(list, Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled); grid.Children.Add(list);
        var sv = new ScrollViewer { Content = det, Margin = new Thickness(16, 0, 0, 0), VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto }; Grid.SetColumn(sv, 1); grid.Children.Add(sv);
        InAppDialog.Card(this, Title, closeChip: true, cover: true);   // (in the games window: a card of it, no title bar; InAppDialog.cs)
        list.SelectionChanged += (_, _) => ShowGame();
        search.TextChanged += (_, _) => Load();
        rescan.Click += async (_, _) => { rescan.IsEnabled = false; stat.Text = Tr("جاري مسح الألعاب…", "Scanning the games…"); await Task.Run(() => GameScan.Scan()); rescan.IsEnabled = true; Load(); };
        upd.Click += async (_, _) =>
        {
            if (await Busy()) return;
            upd.IsEnabled = rescan.IsEnabled = false; stat.Text = Tr("جاري تحديث أكواد الغش والباتشات…", "Updating cheats and patches…");
            await Task.Run(() => CheatUpdate.Run(true, false, (en, ar) => Dispatcher.UIThread.Post(() => stat.Text = Tr("جاري تحديث أكواد الغش والباتشات: ", "Updating cheats and patches: ") + Tr(ar, en))));
            upd.IsEnabled = rescan.IsEnabled = true; Load(); stat.Text += Tr("   ·   تحدّثت أكواد الغش والباتشات.", "   ·   Cheats and patches are updated.");
        };
        Opened += async (_, _) =>
        {
            if (Owner is Window o) Look(o, this);
            if (!File.Exists(GameScan.OutFile)) { stat.Text = Tr("جاري مسح الألعاب…", "Scanning the games…"); await Task.Run(() => GameScan.Scan()); }
            Load(); if (list.ItemCount > 0) list.SelectedIndex = 0;
        };
    }

    public void Select(int i) { if (i >= 0 && i < list.ItemCount) list.SelectedIndex = i; }
    // test switch --pick-emu: the shown game to its other emulator, every message answered "yes" by itself (its text in the log); EmuDone once the last one closed
    public static bool AutoAnswer; public bool EmuDone; ComboBox? emuBox; static int msgN;
    public void PickOtherEmu() { if (emuBox != null) emuBox.SelectedIndex = 1 - emuBox.SelectedIndex; else EmuDone = true; }

    // ---------- the list
    void Load()
    {
        var keep = (list.SelectedItem as ListBoxItem)?.Tag as GameInfo;
        list.Items.Clear();
        if (!File.Exists(GameScan.OutFile)) { stat.Text = Tr("ما انمسحت الألعاب للحين: اضغط \"امسح الألعاب من جديد\".", "The games are not scanned yet: press \"Scan the games again\"."); return; }
        games = GameScan.Load().Where(g => systems.Length == 0 || systems.Contains(g.system)).OrderBy(g => g.systemName).ThenBy(g => g.name).ThenBy(g => g.variant ?? "").ToList();
        stat.Text = Tr($"{Lang.Games(games.Count)}. آخر مسح: {GameScan.Scanned():d/M/yyyy h:mm}", $"{Lang.Games(games.Count)}. Last scan: {GameScan.Scanned():d/M/yyyy h:mm}");
        var q = search.Text?.Trim() ?? "";
        foreach (var g in games)
        {
            if (q != "" && !g.name.Contains(q, StringComparison.OrdinalIgnoreCase) && !(g.id ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) && !g.systemName.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
            var row = new DockPanel(); var c = Img(g.cover, 56, 56); c.VerticalAlignment = VerticalAlignment.Center; c.Margin = new Thickness(0, 2, 10, 2); DockPanel.SetDock(c, Dock.Left); row.Children.Add(c);
            var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var n = new TextBlock { Text = g.name + LRM, FontSize = 15, TextTrimming = TextTrimming.CharacterEllipsis };
            if (!Regex.IsMatch(g.name, "[؀-ۿ]")) { n.FlowDirection = FlowDirection.LeftToRight; n.TextAlignment = TextAlignment.Right; }
            st.Children.Add(n);
            var sub = new[] { systems.Length > 1 ? g.systemName : null, g.id, g.variant == null ? null : Variant(g.variant) }.Where(x => !string.IsNullOrEmpty(x)).ToList();
            if (sub.Count > 0) st.Children.Add(new TextBlock { Text = string.Join(" · ", sub) + LRM, FontSize = 13, Foreground = Gray, TextTrimming = TextTrimming.CharacterEllipsis });   // (a long file name ends in "…", like the name above it: it was cut at the edge)
            row.Children.Add(st);
            var it = new ListBoxItem { Tag = g, Content = row }; list.Items.Add(it);
            if (keep != null && keep.file == g.file) list.SelectedItem = it;
        }
    }
    static Control Img(string? p, double w, double h)
    {
        if (p != null && File.Exists(p)) try { using var s = File.OpenRead(p); return new Image { Source = Bitmap.DecodeToWidth(s, (int)(w * 1.5)), Width = w, Height = h, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Bottom }; } catch { }
        return new Border { Width = w, Height = h, Background = Dim, CornerRadius = new CornerRadius(4) };
    }
    static string Time(long? s) => s == null ? Tr("ما يتسجّل في هالمحاكي", "Not counted in this emulator") : s < 60 ? Tr("أقل من دقيقة", "Under a minute") : s / 3600 > 0 ? Tr($"{s / 3600} ساعة و {s % 3600 / 60} دقيقة", $"{s / 3600} h {s % 3600 / 60} min") : Tr($"{s / 60} دقيقة", $"{s / 60} min");
    /// «Select على لوحة اللمس» on for this game: its own choice in Game settings, else on by itself for TOTK, Super Mario Odyssey, Breath of the Wild
    static bool TouchSelOn(string emu, string file, string names)
    {
        try
        {
            bool win = OperatingSystem.IsWindows(); var full = Path.IsPathRooted(file) ? file : Path.Combine(Paths.Root, file);
            var key = Path.GetRelativePath(win ? Paths.Root : Paths.Home, full); if (win && (key == ".." || key.StartsWith("..\\"))) key = full;   // (as GameInfo names it)
            var list = GameSetting.For(emu, ""); GameSetting.Load(key, list); var s = list.FirstOrDefault(x => x.Id == "touchsel");
            return GameSetting.TouchSel(emu, "", names, s is { Value: > 0 } ? s.Saved : null);
        }
        catch { return GameSetting.TouchSelDefault(emu, names); }
    }
    static string Size(long b) => b >= 1L << 30 ? Tr($"{b / (double)(1L << 30):0.0} جيجا", $"{b / (double)(1L << 30):0.0} GB") : b >= 1 << 20 ? Tr($"{b / (1 << 20)} ميجا", $"{b / (1 << 20)} MB") : b > 0 ? Tr("أقل من ميجا", "Under 1 MB") : Tr("ما فيه ملفات للحين", "No files yet");

    // ---------- one game's details
    StackPanel into = null!;
    TextBlock T(string s, double size = 14, IBrush? c = null, bool bold = false, string m = "0,0,0,4")
    {
        var x = new TextBlock { Text = s, FontSize = size, Foreground = c ?? White, TextWrapping = TextWrapping.Wrap, Margin = Thickness.Parse(m), FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal }; into.Children.Add(x); return x;
    }
    void ShowGame()
    {
        det.Children.Clear(); if ((list.SelectedItem as ListBoxItem)?.Tag is not GameInfo g) return;
        var hd = new DockPanel(); det.Children.Add(hd);
        var cv = Img(g.cover, 150, 210); cv.Margin = new Thickness(0, 0, 16, 0); cv.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(cv, Dock.Left); hd.Children.Add(cv);
        var info0 = new StackPanel(); hd.Children.Add(info0); into = info0;
        T(g.name + LRM, 22, White, true, "0,0,0,2");
        if (g.variant != null) T(Tr("النسخة ", "Version ") + Variant(g.variant), 14, Amber, true, "0,0,0,2");
        T($"{g.systemName} — {g.emu}{(g.core != "" ? $" ({g.core})" : "")}{LRM}", 13, Gray);
        var idRow = new WrapPanel { Margin = new Thickness(0, 6) }; into.Children.Add(idRow);   // (it wraps: a long file name pushed the Copy button out of the window)
        idRow.Children.Add(new TextBlock { FontSize = 16, Foreground = White, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Text = g.id != null && g.id == Path.GetFileNameWithoutExtension(g.file) ? Tr($"اسم الملف: {g.id}{LRM}", $"File name: {g.id}{LRM}")   // (a cartridge game has no ID: its files go by the file's name, so the line says that)
                : g.id != null ? Tr($"رقم اللعبة: {g.id}{(g.crc != null ? $" ({g.crc})" : "")}{LRM}", $"Game ID: {g.id}{(g.crc != null ? $" ({g.crc})" : "")}{LRM}") : Tr("رقم اللعبة: ما انعرف للحين", "Game ID: not known yet") });
        if (g.id != null) { var cp = Btn(Tr("نسخ", "Copy"), pad: "10,2,10,2"); cp.Margin = new Thickness(10, 0, 0, 0); var v = g.crc != null ? $"{g.id} {g.crc}" : g.id; cp.Click += async (_, _) => { if (Clipboard != null) await Clipboard.SetTextAsync(v); }; idRow.Children.Add(cp); }
        T(Tr("وقت اللعب: ", "Play time: ") + Time(g.playSeconds)); T(Tr("المساحة (ملفات حفظ وحالات وكاش وحزم صور): ", "Space (saves, states, cache and texture packs): ") + Size(g.size));
        if (g.compat != null) T(Tr("حالة التشغيل في RPCS3: ", "Status in RPCS3: ") + (g.compat switch { "Playable" => Tr("تشتغل كامل", "Plays fully"), "Ingame" => Tr("تشتغل بس فيها مشاكل", "Plays, with problems"), "Intro" => Tr("توقف عند البداية", "Stops at the start"), "Loadable" => Tr("تفتح بس ما تشتغل", "Opens but doesn't play"), "Nothing" => Tr("ما تشتغل", "Doesn't work"), _ => g.compat }));
        if (g.update != null) T(Tr("التحديثات والإضافات: ", "Updates and add-ons: ") + Pick(g.update));
        if (g.note != null) T(Pick(g.note), 13, Gray);
        // games with «Select على لوحة اللمس» on (Game settings; on by itself in TOTK, Super Mario Odyssey, Breath of the Wild): our menu is a quick press of Create there
        if (g.emu is "lichii" or "fritchii" or "cemu" or "duckstation" or "pcsx2" && TouchSelOn(g.emu, g.file, $"{g.name} {g.file}"))
            T(Tr("زر القائمة في هاللعبة: لوحة اللمس صارت زر Select (−) حق اللعبة، وقائمة Oasis Play تنفتح بضغطة سريعة على Create (أو Share في بلايستيشن 4). هذا بس في الأيادي اللي فيها لوحة لمس، وتقدر تغيّره من «إعدادات اللعبة».", "The menu button in this game: the touchpad is the game's Select (−), and the Oasis Play menu opens with a quick press of Create (or Share on PlayStation 4). Only on controllers with a touchpad; you can change it in Game settings."), 13, Amber, false, "0,6,0,4");
        into = det;
        EmuChoice(g);

        var wrap = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; det.Children.Add(wrap);
        void B(string label, Func<Task> act, bool on = true) { var b = Btn(label, pad: "12,6,12,6"); b.Margin = new Thickness(0, 0, 8, 8); b.IsEnabled = on; b.Click += async (_, _) => await act(); wrap.Children.Add(b); }
        B(Tr("ملف الحفظ", "Save"), () => { if (g.saves.Count == 1) OpenSelect(g.saves[0]); else if (g.saves.Count > 1) Open(Path.GetDirectoryName(g.saves[0])!); return Task.CompletedTask; }, g.saves.Count > 0);
        B(Tr("حفظ الحالة", "Save state"), () => { OpenSelect(g.states.OrderByDescending(File.GetLastWriteTime).First()); return Task.CompletedTask; }, g.states.Count > 0);
        B(g.emu == "lichii" ? Tr("المودات وحزم الصور", "Mods and texture packs") : g.emu == "cemu" ? Tr("حزم الرسوميات", "Graphic packs") : Tr("حزم الصور", "Texture packs"), () => { Open(g.textures!); return Task.CompletedTask; }, g.textures != null);
        B(Tr("ملف الغش", "Cheat file"), () =>
        {
            var c = g.cheats!;
            if (g.emu == "lichii") { Open(c); return Task.CompletedTask; }   // Lichii: load/<ID>/<name>/cheats/<build id>.txt
            if (!File.Exists(c)) { Directory.CreateDirectory(Path.GetDirectoryName(c)!); File.WriteAllText(c, g.emu switch { "pcsx2" => $"gametitle={g.name} [{g.id}] [{g.crc}]\n", "dolphin" => "[Gecko]\n", _ => "" }); }
            OpenSelect(c); return Task.CompletedTask;
        }, g.cheats != null);
        B(Tr("إعدادات اللعبة في المحاكي", "The game's settings in the emulator"), async () => { if (File.Exists(g.settings)) WinJobs.Open(g.settings!); else await Msg(Tr("ما فيه إعدادات خاصة لهاللعبة، هي على الإعدادات العامة للمحاكي.", "No settings of its own for this game; it uses the emulator's general settings.")); }, g.settings != null);
        B(Tr("رجّع إعداداتها للأساسي", "Reset its settings"), async () => { if (await Busy()) return; if (!await Msg(Tr($"ترجّع إعدادات {g.name} داخل المحاكي لإعداداته العامة؟ الباتشات حقتها تبقى.", $"Reset {g.name}'s settings in the emulator to its general settings? Its patches stay."), yesNo: true)) return; await Msg(ResetSettings(g)); }, g.settings != null && File.Exists(g.settings));
        B(Tr("امسح الكاش", "Delete the cache"), async () => { if (await Busy()) return; if (!await Msg(Tr($"تمسح كاش الرسوميات حق {g.name}؟ يتسوى من جديد أول ما تلعب (أول دقايق ممكن تقطّع شوي).", $"Delete {g.name}'s graphics cache? It is made again as soon as you play (the first minutes may stutter a little)."), yesNo: true)) return; foreach (var c in g.cache) Trash(c); await Msg(Tr("انمسح الكاش (في سلة المحذوفات).", "The cache is deleted (in the Recycle Bin).")); }, g.cache.Count > 0);
        B(Tr("استرجاع ملف حفظ", "Restore a save"), () => SaveBackup.ShowRestore(this, Path.GetFileNameWithoutExtension(g.file)));
        B(Tr("الصور", "Screenshots"), () => { Open(g.screenshots!); return Task.CompletedTask; }, g.screenshots != null);
        B(Tr("الغلاف والمعلومات…", "Cover and info…"), () => CoverInfo(g), g.file.Split(new[] { '/', '\\' }, 3).Length == 3);
        // an Arabic fan translation of this game (ArabicPatch): its page, and the downloaded patch put on the game as "<game> - AR"
        var ap = ArabicPatch.For(g); if (ap.Count > 0) B(Tr("ترجمة عربية…", "Arabic translation…"), () => ArabicPatch.Show(this, g, ap));
        if (GameCheck.Can(g.system) && g.file != "") B(Tr("افحص نسخة اللعبة…", "Check the game copy…"), () => CheckCopy(g));

        // three kinds, each in its own part: patches (the same game, better), cheats (the play changes), mods (content added or changed)
        CheatList? cl = null; int[] vals = Array.Empty<int>();
        try { cl = Cheats.For(g.emu, g.Full); if (cl != null) vals = Cheats.Values(cl); } catch { }
        var managed = cl?.items.SelectMany(i => i.opts).SelectMany(o => o.codes).ToHashSet() ?? new();
        var patches = g.patches.Where(p => p.name != "").ToList();
        var modsLeft = g.mods.Where(m => m.name != "" && !managed.Contains(m.name)).ToList();
        var patchMods = modsLeft.Where(m => m.name.StartsWith("[Community]")).ToList();
        var cheatMods = modsLeft.Where(m => !m.name.StartsWith("[Community]") && (Regex.IsMatch(m.name, @"^\[Cheats?\]") || (g.emu == "lichii" && g.cheats != null && Directory.Exists(Path.Combine(g.cheats, m.name, "cheats"))))).ToList();
        var otherMods = modsLeft.Except(patchMods).Except(cheatMods).ToList();
        void ModCb(Toggle m)
        {
            var cb = new CheckBox { Foreground = White, IsChecked = m.on, Margin = new Thickness(0, 2), Content = m.name.StartsWith("[Community]") ? LRM + Regex.Replace(m.name, @"^\[Community\]\s*", "") + LRM + Tr("   · من المجتمع", "   · from the community") : LRM + m.name + LRM };
            cb.Click += async (_, _) => { if (await Busy()) { cb.IsChecked = !cb.IsChecked; return; } SetMod(g, m.name, cb.IsChecked == true); m.on = cb.IsChecked == true; };
            det.Children.Add(cb);
        }
        if (patches.Count > 0 || patchMods.Count > 0)
        {
            T(Tr("الباتشات (تحسينات)", "Patches (improvements)"), 17, White, true, "0,14,0,2");
            T(Tr("تحسّن اللعبة بدون ما تغيّر اللعب: شاشة عريضة، 60 فريم، دقة أعلى، إصلاحات. تتغيّر من المرة الجاية اللي تشغّل فيها اللعبة.", "They improve the game without changing how it plays: widescreen, 60 fps, higher resolution, fixes. They change from the next time you start the game."), 12, Gray);
            foreach (var p in patches)
            {
                var cb = new CheckBox { Content = LRM + p.name + LRM, Foreground = White, IsChecked = p.on, Margin = new Thickness(0, 2) };
                cb.Click += async (_, _) => { if (await Busy()) { cb.IsChecked = !cb.IsChecked; return; } SetPatch(g, p, cb.IsChecked == true); p.on = cb.IsChecked == true; };
                det.Children.Add(cb);
            }
            if (patchMods.Count > 0) { T(Tr("اللي \"من المجتمع\" مسوّاة لجهاز السويتش نفسه، وبعضها ممكن ما يشتغل على المحاكي. كلها تبدأ مطفّية.", "The ones \"from the community\" are made for the Switch itself, and some may not work on the emulator. They all start off."), 12, Gray, false, "0,4,0,2"); foreach (var m in patchMods) ModCb(m); }
        }
        if (cl != null || cheatMods.Count > 0 || g.emu == "pcsx2")
        {
            T(Tr("الغش", "Cheats"), 17, White, true, "0,14,0,2");
            T(Tr("يغيّر اللعب نفسه: صحة لا نهائية، فلوس، فتح كل شي... يشتغل من المرة الجاية اللي تشغّل فيها اللعبة، وتقدر تغيّره كمان من قائمة اللعبة وأنت تلعب.", "They change the game itself: infinite health, money, unlock everything... They work from the next time you start the game, and you can also change them from the in-game menu while you play."), 12, Gray);
            if (cl != null)
                for (int i = 0; i < cl.items.Count; i++)
                {
                    var it = cl.items[i]; int ix = i;
                    async Task Apply(int v, Action undo) { if (await Busy()) { undo(); return; } vals[ix] = v; Cheats.Set(cl, vals); }
                    if (it.opts.Count <= 2)
                    {
                        var cb = new CheckBox { Content = Tr(it.ar, it.en ?? it.ar), Foreground = White, Margin = new Thickness(0, 2), IsChecked = vals[ix] > 0 };
                        cb.Click += async (_, _) => await Apply(cb.IsChecked == true ? 1 : 0, () => cb.IsChecked = !cb.IsChecked);
                        det.Children.Add(cb);
                    }
                    else
                    {
                        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2) };
                        row.Children.Add(new TextBlock { Text = Tr(it.ar, it.en ?? it.ar), Foreground = White, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
                        var co = new ComboBox { MinWidth = 110, ItemsSource = it.opts.Select(o => Tr(o.ar, o.en ?? o.ar)).ToList(), SelectedIndex = vals[ix] }; row.Children.Add(co);
                        co.SelectionChanged += async (_, _) => { if (co.SelectedIndex == vals[ix] || co.SelectedIndex < 0) return; var was = vals[ix]; await Apply(co.SelectedIndex, () => co.SelectedIndex = was); };
                        det.Children.Add(row);
                    }
                }
            else if (cheatMods.Count == 0) T(Tr("ما فيه غش لهاللعبة للحين.", "No cheats for this game yet."));
            foreach (var m in cheatMods) ModCb(m);
            if (g.emu == "pcsx2")   // PS2: GameHacking.org has many more (a person downloads a game's codes for PCSX2 there; programs may not fetch them)
            {
                var gh = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) }; det.Children.Add(gh);
                var b1 = Btn(Tr("دوّر على غش في GameHacking.org", "Look for cheats on GameHacking.org"), pad: "12,6,12,6"); b1.Margin = new Thickness(0, 0, 8, 8); gh.Children.Add(b1);
                b1.Click += async (_, _) =>
                {
                    try { if (Clipboard != null) await Clipboard.SetTextAsync(g.name); } catch { }
                    WinJobs.Open("https://gamehacking.org/");
                    await Msg(Tr($"انفتح موقع GameHacking.org، واسم اللعبة منسوخ: الصقه في البحث فوق.\n\n1. اختار نسخة اللعبة اللي رقمها {g.id}\n2. افتح تبويب Download\n3. الصيغة: PCSX2 (.pnach)، واضغط Download\n\nبعدها ارجع هنا واضغط \"أضف ملف غش\".", $"GameHacking.org opened, and the game's name is copied: paste it in the search at the top.\n\n1. Choose the version of the game with the ID {g.id}\n2. Open the Download tab\n3. Format: PCSX2 (.pnach), and press Download\n\nThen come back here and press \"Add a cheat file\"."), "GameHacking.org");
                };
                var b2 = Btn(Tr("أضف ملف غش (.pnach)…", "Add a cheat file (.pnach)…"), pad: "12,6,12,6"); b2.Margin = new Thickness(0, 0, 8, 8); gh.Children.Add(b2);
                b2.Click += async (_, _) =>
                {
                    if (await Busy() || await PadNav.NoPicker(this)) return;
                    IStorageFolder? dl = null; try { dl = await StorageProvider.TryGetFolderFromPathAsync(Path.Combine(Paths.Home, "Downloads")); } catch { }
                    var f = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = false, SuggestedStartLocation = dl, FileTypeFilter = new[] { new FilePickerFileType("PCSX2 (*.pnach)") { Patterns = new[] { "*.pnach" } }, FilePickerFileTypes.All } });
                    var path = f.Count > 0 ? f[0].TryGetLocalPath() : null; if (path == null) return;
                    await Msg(Cheats.AddPs2(g, path), Tr("الغش", "Cheats")); ShowGame();   // the game again with its new list
                };
            }
        }
        if (otherMods.Count > 0)
        {
            T(Tr("المودات", "Mods"), 17, White, true, "0,14,0,2");
            T(Tr("تضيف أو تغيّر شي في اللعبة: صور أزرار بلايستيشن، واجهات، شخصيات... تتغيّر من المرة الجاية اللي تشغّل فيها اللعبة.", "They add or change something in the game: PlayStation button pictures, menus, characters... They change from the next time you start the game."), 12, Gray);
            foreach (var m in otherMods) ModCb(m);
        }

        // mods and the game's pages on the web: each site searched for this game (its name without "(USA)", "[!]"...), in the browser
        var q = Uri.EscapeDataString(Regex.Replace(g.name, @"\s*[\(\[][^\)\]]*[\)\]]", "").Trim()); var id = Uri.EscapeDataString(g.id ?? "");
        var texLabel = g.emu == "lichii" ? Tr("المودات وحزم الصور", "Mods and texture packs") : g.emu == "cemu" ? Tr("حزم الرسوميات", "Graphic packs") : Tr("حزم الصور", "Texture packs");
        T(Tr("مودات وصفحات اللعبة", "Mods and the game's pages"), 17, White, true, "0,14,0,2");
        T(Tr("تنفتح في المتصفح وتدوّر على اللعبة باسمها. كل موقع يشرح كيف تركّب المود", "They open in the browser and search for the game by its name. Each site explains how to install the mod") + (g.emu == "lichii" ? Tr("، وملفاته تحطها في \"المودات وحزم الصور\" فوق", ", and its files go in \"Mods and texture packs\" above") : g.textures != null ? Tr($"، وحزم الصور تحطها في \"{texLabel}\" فوق", $", and texture packs go in \"{texLabel}\" above") : "") + ".", 12, Gray);
        var web = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) }; det.Children.Add(web);
        var links = new List<(string, string)> { ("GameBanana", $"https://gamebanana.com/search?_sSearchString={q}"), ("Nexus Mods", $"https://www.nexusmods.com/search?keyword={q}"), ("PCGamingWiki", $"https://www.pcgamingwiki.com/w/index.php?search={q}") };
        switch (g.emu)   // the emulator's own page for the game: how well it runs, known fixes
        {
            case "rpcs3" when g.id != null: links.Add((Tr("صفحتها في موقع RPCS3", "Its page on the RPCS3 site"), $"https://rpcs3.net/compatibility?g={id}")); break;
            case "dolphin": links.Add((Tr("صفحتها في ويكي Dolphin", "Its page on the Dolphin wiki"), $"https://wiki.dolphin-emu.org/index.php?search={(g.id != null ? id : q)}")); break;
            case "cemu": links.Add((Tr("صفحتها في ويكي Cemu", "Its page on the Cemu wiki"), $"https://wiki.cemu.info/index.php?search={q}")); break;
            case "pcsx2": links.Add((Tr("حالتها في موقع PCSX2", "Its status on the PCSX2 site"), $"https://pcsx2.net/compat?search={q}")); break;
        }
        foreach (var (label, url) in links) { var b = Btn(label, pad: "12,6,12,6"); b.Margin = new Thickness(0, 0, 8, 8); ToolTip.SetTip(b, url); b.Click += (_, _) => WinJobs.Open(url); web.Children.Add(b); }
    }

    // ---------- helpers
    static void Run(string exe, params string[] args) { try { var p = new ProcessStartInfo(exe) { UseShellExecute = false }; foreach (var a in args) p.ArgumentList.Add(a); Process.Start(p); } catch (Exception x) { Ui.Log($"{exe}: {x.Message}"); } }
    static void Open(string dir) { Directory.CreateDirectory(dir); WinJobs.Open(dir); }
    /// the file manager at the file, picked (the desktop's own FileManager1), else its folder
    static void OpenSelect(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) { Open(Path.GetDirectoryName(path)!); return; }
        if (OperatingSystem.IsWindows())   // (Explorer at the file, picked)
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = false, Arguments = $"/select,\"{path}\"" }); return; } catch (Exception x) { Ui.Log("explorer: " + x.Message); }
            Open(Directory.Exists(path) ? path : Path.GetDirectoryName(path)!); return;
        }
        try
        {
            var p = Process.Start(new ProcessStartInfo("gdbus") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "call", "--session", "--dest", "org.freedesktop.FileManager1", "--object-path", "/org/freedesktop/FileManager1", "--method", "org.freedesktop.FileManager1.ShowItems", $"['{new Uri(path).AbsoluteUri}']", "" } })!;
            p.WaitForExit(3000); if (p.ExitCode == 0) return;
        }
        catch { }
        Open(Directory.Exists(path) ? path : Path.GetDirectoryName(path)!);
    }
    /// to the desktop's Trash (the person can bring it back), like the Recycle Bin on Windows
    public static void Trash(string p)
    {
        if (!File.Exists(p) && !Directory.Exists(p)) return;
        if (OperatingSystem.IsWindows())   // (the Recycle Bin, as SaveTransfer.cs does)
        {
            if (Directory.Exists(p)) Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(p, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            else Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(p, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            return;
        }
        try { var x = Process.Start(new ProcessStartInfo("gio") { UseShellExecute = false, RedirectStandardError = true, ArgumentList = { "trash", p } })!; x.WaitForExit(10000); if (x.ExitCode == 0) return; } catch { }
        // no gio: the freedesktop Trash by hand
        var t = Path.Combine(Paths.DataHome, "Trash"); Directory.CreateDirectory(Path.Combine(t, "files")); Directory.CreateDirectory(Path.Combine(t, "info"));
        var n = Path.GetFileName(p); var to = Path.Combine(t, "files", n); int k = 1; while (File.Exists(to) || Directory.Exists(to)) to = Path.Combine(t, "files", $"{n}.{k++}");
        File.WriteAllText(Path.Combine(t, "info", Path.GetFileName(to) + ".trashinfo"), $"[Trash Info]\nPath={Uri.EscapeDataString(p).Replace("%2F", "/")}\nDeletionDate={DateTime.Now:yyyy-MM-ddTHH:mm:ss}\n");
        if (Directory.Exists(p)) Directory.Move(p, to); else File.Move(p, to);
    }
    /// an emulator open: its files are in use
    // a program's name starts with one of these (an AppImage runs as "PCSX2.AppImage", its emulator inside as "pcsx2-qt")
    static readonly string[] EmuNames = { "duckstation", "pcsx2", "dolphin-emu", "rpcs3", "cemu", "lichii", "retroarch", "eden" };
    public static bool EmulatorOpen()
    {
        if (OperatingSystem.IsWindows())   // (no /proc: the running programs' names; Dolphin is Dolphin.exe there)
            return System.Diagnostics.Process.GetProcesses().Any(p => { try { var n = p.ProcessName.ToLowerInvariant(); return EmuNames.Append("dolphin").Any(n.StartsWith); } catch { return false; } });
        foreach (var d in Directory.GetDirectories("/proc"))
            try { if (int.TryParse(Path.GetFileName(d), out _)) { var c = File.ReadAllText(Path.Combine(d, "comm")).Trim().ToLowerInvariant(); if (EmuNames.Any(c.StartsWith)) return true; } } catch { }
        return false;
    }
    // ---------- this game's emulator: the main one, or another for a game with a problem in it (Tools/game-emulators.json, read by the launcher);
    // installed the first time it is picked; each keeps its saves where the main one does (Guard), so the saves are there either way
    record Alt(string id, string name, string up, string note, string moves, string stays);
    static (string main, Alt alt)? Choices(GameInfo g) => g.emu == "lichii" ? ("Lichii", new Alt("fritchii", "Fritchii", "Fritchii",
            Tr("نسخة من Lichii متخصصة في زيلدا أوكارينا (سويتش 2): أسرع فيها وفيها إصلاحات لها.", "A Lichii made for Zelda: Ocarina of Time (Switch 2): faster in it, with fixes for it."),
            Tr("كل شي: ملفات الحفظ والمودات والتحديثات والإعدادات، لأن Fritchii يستخدم نفس مجلدات Lichii في لينكس.", "Everything: saves, mods, updates and settings, as Fritchii uses Lichii's own folders on Linux."),
            Tr("الكاش (يتسوى من جديد أول مرة، وFritchii يجهّز الشيدرات مرة وحدة).", "The cache (made again the first time; Fritchii prepares its shaders once).")))
        : g.emu != "retroarch" ? null : g.core switch
        {
            "ppsspp" => ("RetroArch (PPSSPP)", new Alt("ppsspp", "PPSSPP", "PPSSPP", Tr("برنامج PPSSPP نفسه بدل نسخته داخل RetroArch، لو اللعبة فيها مشكلة هناك.", "The PPSSPP program itself instead of its copy inside RetroArch, if the game has a problem there."),
                Tr("ملفات الحفظ، والغش، وحزم الصور: نفس مجلد PSP.", "Saves, cheats and texture packs: the same PSP folder."), Tr("حفظ الحالة (كل محاكي له حفظ حالته)، وقائمة الغش داخل اللعبة.", "Save states (each emulator has its own), and the in-game cheat list."))),
            "melondsds" => ("RetroArch (melonDS DS)", new Alt("melonds", "melonDS", "melonDS", Tr("برنامج melonDS نفسه بدل نسخته داخل RetroArch، لو اللعبة فيها مشكلة هناك.", "The melonDS program itself instead of its copy inside RetroArch, if the game has a problem there."),
                Tr("ملف الحفظ: ينتسخ الأحدث للمحاكي اللي تشغّل فيه، كل مرة تشغّل اللعبة.", "The save: the newest is copied for the emulator you play with, each time the game starts."), Tr("حفظ الحالة (كل محاكي له حفظ حالته)، وقائمة الغش داخل اللعبة.", "Save states (each emulator has its own), and the in-game cheat list."))),
            "flycast" => ("RetroArch (Flycast)", new Alt("flycast", "Flycast", "Flycast", Tr("برنامج Flycast نفسه بدل نسخته داخل RetroArch، لو اللعبة فيها مشكلة هناك.", "The Flycast program itself instead of its copy inside RetroArch, if the game has a problem there."),
                Tr("بطاقة الذاكرة (VMU) وملفات النظام (BIOS): نفس الملفات.", "The memory card (VMU) and the BIOS: the same files."), Tr("حفظ الحالة (كل محاكي له حفظ حالته)، وقائمة الغش داخل اللعبة، وإعدادات الصورة الخاصة باللعبة.", "Save states (each emulator has its own), the in-game cheat list, and the game's own picture settings."))),
            _ => null
        };
    static string ChoiceFile => Path.Combine(Paths.Root, "Tools", "game-emulators.json");
    static string GameEmu(GameInfo g) { try { return (string?)System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(ChoiceFile))?[g.file] ?? ""; } catch { return ""; } }
    void SetGameEmu(GameInfo g, string id)
    {
        System.Text.Json.Nodes.JsonObject m; try { m = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(ChoiceFile))!.AsObject(); } catch { m = new(); }
        // every disc of the game (the same system, name and version) goes with it
        foreach (var f in games.Where(x => x.system == g.system && x.name == g.name && x.variant == g.variant).Select(x => x.file).Append(g.file).Distinct())
            if (id != "") m[f] = id; else m.Remove(f);
        Directory.CreateDirectory(Path.GetDirectoryName(ChoiceFile)!); File.WriteAllText(ChoiceFile, m.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }
    void EmuChoice(GameInfo g)
    {
        if (Choices(g) is not { } ch) return;
        var a = ch.alt; bool runs = a.id != "fritchii" || EmuDirs.FritchiiRuns;
        T(Tr("المحاكي", "Emulator"), 17, White, true, "0,12,0,2");
        T(Tr("لو اللعبة فيها مشكلة في المحاكي الأساسي، جرّب محاكي ثاني لها بس. ملفات الحفظ تبقى نفسها.", "If the game has a problem in the main emulator, try another one for it alone. The saves stay the same."), 12, Gray);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 2) }; det.Children.Add(row);
        int ix = GameEmu(g) == a.id ? 1 : 0;
        var co = new ComboBox { MinWidth = 260, ItemsSource = new[] { ch.main + Tr(" (الأساسي)", " (main)"), a.name }, SelectedIndex = ix, IsEnabled = runs || ix == 1 }; row.Children.Add(co); emuBox = co;
        var st = new TextBlock { FontSize = 14, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 300 }; row.Children.Add(st);
        var note = T(runs ? a.note : Tr("Fritchii في لينكس يحتاج نظام أحدث (glibc 2.43 أو أحدث)، فما يشتغل على هالجهاز للحين.", "Fritchii on Linux needs a newer system (glibc 2.43 or newer), so it doesn't run on this PC yet."), 12, runs ? Gray : Amber);
        note.IsVisible = ix == 1 || !runs;
        bool skip = false;
        co.SelectionChanged += async (_, _) =>
        {
            if (skip || co.SelectedIndex == ix) return;
            var to = co.SelectedIndex == 1; void Back() { skip = true; co.SelectedIndex = ix; skip = false; }
            if (await Busy()) { Back(); return; }
            string tname = to ? a.name : ch.main, fname = to ? ch.main : a.name;
            if (to && !File.Exists(Paths.Emu(a.up + ".AppImage")))
            {
                if (!await Msg(Tr($"{a.name} مو موجود على هالجهاز. ينزل الحين ويتركّب، وبعدها يتحدّث لحاله مع الباقي. تكمّل؟", $"{a.name} is not on this PC. It downloads now and installs, then it updates by itself with the rest. Go on?"), Tr("المحاكي", "Emulator"), yesNo: true)) { Back(); return; }
                co.IsEnabled = false; st.Foreground = Gray; st.Text = Tr($"جاري تنزيل {a.name} وتركيبه…", $"Downloading and installing {a.name}…");
                var (ok, _) = await Task.Run(() => EmuUpdate.UpdateNow(a.up, a.name));
                if (ok) { st.Text = Tr($"جاري ضبط {a.name}…", $"Setting up {a.name}…"); await Task.Run(() => Guard.Run(Ui.Log)); }   // its settings: saves where the main one keeps them...
                co.IsEnabled = true;
                if (!ok || !File.Exists(Paths.Emu(a.up + ".AppImage"))) { Back(); st.Text = Tr($"✗ ما قدرت أنزّل {a.name}. تأكد من الإنترنت وجرّب مرة ثانية.", $"✗ Couldn't download {a.name}. Check the internet and try again."); st.Foreground = Amber; Ui.Log("game files: " + st.Text); EmuDone = true; return; }
            }
            SetGameEmu(g, to ? a.id : ""); ix = co.SelectedIndex; note.IsVisible = to;
            st.Text = Tr($"✓ تشتغل الحين بـ {tname}", $"✓ It now starts with {tname}"); st.Foreground = Green;
            await Msg(Tr($"{g.name} تشتغل الحين بـ {tname} بدل {fname}.\n\nينتقل: {a.moves}\n\nما ينتقل: {a.stays}" + (to ? "" : $"\nحفظ الحالة اللي سويته في {fname} يبقى عنده، ويرجع لك لو رجّعتها له."),
                $"{g.name} now starts with {tname} instead of {fname}.\n\nMoves over: {a.moves}\n\nDoes not move: {a.stays}" + (to ? "" : $"\nSave states you made in {fname} stay with it, and come back if you switch to it again.")), Tr("المحاكي", "Emulator"));
            EmuDone = true;
        };
    }
    // ---------- the game's cover, pictures and info again (GameList.GameInfo), with a name the person writes when the game's own is not found
    // test switch --cover-info [name]: opens it for the selected game, looks by itself (with that name), a picture of it (--shot f: f-dialog.png), and closes
    public static string? AutoCoverName; public static bool AutoCover;
    async Task CoverInfo(GameInfo g)
    {
        var rel = g.file.Split('/', 3)[2]; var saved = Media.OwnNames().GetValueOrDefault($"{g.system}|{Path.GetFileName(rel)}");
        var d = new Window { Title = Tr("الغلاف والمعلومات", "Cover and info"), Width = 540, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, FontSize = 16, Background = SettingsView.ShPanel };
        var sp = new StackPanel { Margin = new Thickness(22, 18) }; d.Content = sp;
        sp.Children.Add(new TextBlock { Text = Tr($"ينزّل غلاف {g.name}‏ وصورها ومعلوماتها من جديد.", $"Downloads {g.name}'s cover, pictures and info again."), FontSize = 15, Foreground = White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        sp.Children.Add(new TextBlock { Text = Tr("لو ما لقاها، أو طلع غلاف لعبة ثانية: اكتب اسمها بالإنجليزي مثل ما ينكتب في المتجر، وجرّب مرة ثانية. الاسم ينحفظ لهاللعبة.", "If it is not found, or another game's cover comes: write its name in English as the store writes it, and try again. The name is kept for this game."), FontSize = 13, Foreground = Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        var tb = new TextBox { Text = saved ?? g.name, FontSize = 15, Padding = new Thickness(6, 4), FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 10) }; sp.Children.Add(tb);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 }; sp.Children.Add(row);
        var go = Btn(Tr("دوّر ونزّل", "Look and download"), main: true); row.Children.Add(go);
        var cl = Btn(Tr("اقفل", "Close")); cl.Click += (_, _) => d.Close(); row.Children.Add(cl);
        var st = new TextBlock { FontSize = 14, Foreground = Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) }; sp.Children.Add(st);
        async Task DoLook()
        {
            var n = tb.Text?.Trim() ?? ""; string? lookFor = n != "" && n != g.name ? n : saved != null ? "" : null;   // a new name / back to the game's own / as it was
            go.IsEnabled = tb.IsEnabled = false; st.Foreground = Gray; st.Text = Tr("جاري البحث…", "Looking…");
            var (got, found) = await Task.Run(() => { try { return GameList.GameInfo(g.system, rel, lookFor, (en, ar) => Dispatcher.UIThread.Post(() => st.Text = Tr(ar, en) + "…")); } catch (Exception x) { Ui.Log("cover and info: " + x.Message); return (new List<string>(), (string?)"!"); } });
            go.IsEnabled = tb.IsEnabled = true;
            if (found == "!") { st.Foreground = Amber; st.Text = Tr("ما قدرت أكمّل. تأكد إن الإنترنت شغّال وجرّب مرة ثانية.", "Couldn't finish. Check that the internet works and try again."); return; }
            var parts = new (string k, string ar, string en)[] { ("covers", "الغلاف", "the cover"), ("screenshots", "صورة اللعب", "a screenshot"), ("titlescreens", "شاشة العنوان", "the title screen"), ("info", "المعلومات", "the info") };
            var yes = parts.Where(p => got.Contains(p.k)).ToList(); var no = parts.Where(p => !got.Contains(p.k)).ToList();
            if (yes.Count == 0) { st.Foreground = Amber; st.Text = Tr($"ما لقيت شي باسم \"{(n != "" ? n : g.name)}\". اكتب اسمها بشكل ثاني وجرّب.", $"Nothing found as \"{(n != "" ? n : g.name)}\". Write its name another way and try again."); }
            else
            {
                st.Foreground = Green;
                st.Text = Tr("✓ نزل: " + string.Join("، ", yes.Select(p => p.ar)) + ".", "✓ Downloaded: " + string.Join(", ", yes.Select(p => p.en)) + ".")
                    + (no.Count > 0 ? Tr("\nما لقيت: " + string.Join("، ", no.Select(p => p.ar)) + ".", "\nNot found: " + string.Join(", ", no.Select(p => p.en)) + ".") : "")
                    + (found != null ? Tr($"\nلقيتها باسم: {found}{LRM}", $"\nFound as: {found}") : "")
                    + (GameList.EsDeOpen() ? Tr("\nتبين في قائمة الألعاب بعد ما تقفل ES-DE وتفتحه.", "\nIt shows in the game list after ES-DE is closed and opened again.") : "");
            }
            Ui.Log("cover and info: " + st.Text.Replace("\n", " / "));
            var file = g.file; Load(); foreach (var it in list.Items.OfType<ListBoxItem>()) if ((it.Tag as GameInfo)?.file == file) { list.SelectedItem = it; break; }   // the game again, with its new cover
        }
        go.Click += async (_, _) => await DoLook();
        InAppDialog.Card(d, d.Title);
        if (AutoCover) d.Opened += async (_, _) => { if (AutoCoverName != null) tb.Text = AutoCoverName; await DoLook(); await Task.Delay(500); if (Shot.File is { } f) Shot.Save(d, Path.ChangeExtension(f, null) + "-dialog.png"); d.Close(); EmuDone = true; };
        Look(this, d);
        await d.ShowDialog(this);
    }
    // "Check the game copy": the game's file against the official lists of good copies (GameCheck), in the background
    async Task CheckCopy(GameInfo g)
    {
        var d = new Window { Title = Tr("فحص نسخة اللعبة", "Check the game copy"), Width = 560, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, FontSize = 16, Background = SettingsView.ShPanel };
        var sp = new StackPanel { Margin = new Thickness(22, 18) }; d.Content = sp;
        TextBlock T(string s, double size, IBrush c) { var x = new TextBlock { Text = s, FontSize = size, Foreground = c, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) }; sp.Children.Add(x); return x; }
        T(g.name + LRM, 18, White);
        T(Tr("يقارن ملف اللعبة بالقائمة الرسمية للنسخ السليمة (No-Intro للكارتريج، Redump للأقراص). ما يتغيّر شي في اللعبة.", "Compares the game's file with the official list of good copies (No-Intro for cartridges, Redump for discs). Nothing in the game changes."), 14, White);
        T(GameCheck.IsDisc(g.system) ? Tr("الأقراص تاخذ من ثواني لدقيقتين (المضغوطة تنفك أول في مجلد مؤقت وتنمسح بعدها). أول مرة لكل جهاز تنزل قائمته من الإنترنت.", "Discs take from seconds to two minutes (a compressed one is unpacked to a temporary folder first, then deleted). The first time for each system, its list downloads from the internet.")
            : Tr("تاخذ ثواني. أول مرة لكل جهاز تنزل قائمته من الإنترنت.", "It takes seconds. The first time for each system, its list downloads from the internet."), 12, Gray);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 }; sp.Children.Add(row);
        var go = Btn(Tr("افحص", "Check"), main: true); row.Children.Add(go);
        var cl = Btn(Tr("اقفل", "Close")); cl.Click += (_, _) => d.Close(); row.Children.Add(cl);
        var st = T("", 15, Gray); st.Margin = new Thickness(0, 14, 0, 0); var st2 = T("", 13, Gray);
        var stop = new CancellationTokenSource(); d.Closed += (_, _) => stop.Cancel();   // (closed while it unpacks: stopped, its temporary folder deleted)
        go.Click += async (_, _) =>
        {
            go.IsEnabled = false; st.Foreground = Gray; st.Text = Tr("جاري الفحص…", "Checking…"); st2.Text = "";
            var r = await Task.Run(() => GameCheck.Check(g.system, Path.Combine(Paths.Root, g.file), (en, ar) => Dispatcher.UIThread.Post(() => st.Text = Tr(ar, en)), stop.Token));
            go.IsEnabled = true; bool? ok = null; string main, more;
            switch (r.kind)
            {
                case "good": ok = true; main = Tr("✓ نسخة سليمة: تطابق القائمة الرسمية.", "✓ A good copy: it matches the official list."); more = Tr($"اسمها في القائمة: {r.detail}{LRM}", $"Its name in the list: {r.detail}"); break;
                case "unknown": ok = false; main = Tr("✗ ما تطابق القائمة الرسمية.", "✗ It doesn't match the official list.");
                    more = g.variant != null ? Tr("هالنسخة مترجمة أو معدّلة، فطبيعي ما تطابق.", "This copy is translated or modded, so it's normal that it doesn't match.")
                        : Tr("عادي لو النسخة مترجمة أو معدّلة أو فيها باتش. لو اللعبة تشتغل زين فما عليك؛ لو فيها مشاكل (تعلق، تطفي، صوت خربان) جرّب نسخة ثانية منها.", "That's normal for a translated, modded or patched copy. If the game plays well, it's fine; if it has problems (freezes, closes, broken sound), try another copy of it."); break;
                case "format": main = Tr($"ما أقدر أفحص ملفات {r.detail}{LRM}.", $"Files of type {r.detail} can't be checked."); more = Tr("القائمة الرسمية فيها اللعبة قبل الضغط أو التحويل لهالصيغة.", "The official list has the game before it was compressed or converted to this type."); break;
                case "nochdman": main = Tr("اللعبة مضغوطة (CHD) وما أقدر أفكها على هالجهاز.", "The game is compressed (CHD) and can't be unpacked on this PC."); more = OperatingSystem.IsWindows() ? Tr("فحص ملفات CHD مو متوفر على ويندوز.", "Checking CHD files isn't available on Windows.") : Tr("ما قدرت أنزّل الأداة اللي تفكها (MAME من Flathub). تأكد إن الإنترنت شغّال وجرّب مرة ثانية.", "The tool that unpacks it (MAME from Flathub) couldn't be downloaded. Check the internet connection and try again."); break;
                case "space": main = Tr($"تحتاج {r.detail} جيجا فاضية عشان تنفك اللعبة وتتفحص.", $"It needs {r.detail} GB free to unpack the game and check it."); more = ""; break;
                case "nolist": main = Tr("ما قدرت أجيب القائمة الرسمية لهالجهاز.", "Couldn't get the official list for this system."); more = Tr("تأكد إن الإنترنت شغّال وجرّب مرة ثانية.", "Check that the internet works and try again."); break;
                default: main = Tr("ما قدرت أكمّل الفحص.", "Couldn't finish the check."); more = r.detail; break;
            }
            st.Text = main; st.Foreground = ok == true ? Green : ok == false ? Amber : White; st2.Text = more;
            Ui.Log($"check copy {g.file}: {r.kind} {r.detail}");
        };
        Look(this, d); InAppDialog.Card(d, d.Title);
        await d.ShowDialog(this);
    }
    public void CoverInfoSelected() { if ((list.SelectedItem as ListBoxItem)?.Tag is GameInfo g) _ = CoverInfo(g); else EmuDone = true; }

    async Task<bool> Busy() { if (!EmulatorOpen()) return false; await Msg(Tr("اقفل اللعبة والمحاكي أول.", "Close the game and the emulator first.")); return true; }
    public async Task<bool> Msg(string text, string? title = null, bool yesNo = false)
    {
        title ??= Tr("ملفات الألعاب", "Game files");
        var d = new Window { Title = title, Width = 480, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, FontSize = 16, Background = SettingsView.ShPanel };
        var sp = new StackPanel { Margin = new Thickness(22, 18) }; d.Content = sp;
        sp.Children.Add(new TextBlock { Text = text, FontSize = 16, Foreground = White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; sp.Children.Add(row);
        bool ok = false;
        var yes = Btn(yesNo ? Tr("نعم", "Yes") : Tr("تمام", "OK"), main: true); yes.Width = 110; yes.Click += (_, _) => { ok = true; d.Close(); }; row.Children.Add(yes);
        if (yesNo) { var no = Btn(Tr("لا", "No")); no.Width = 110; no.Click += (_, _) => d.Close(); row.Children.Add(no); }
        Look(this, d); InAppDialog.Card(d, title);
        if (AutoAnswer) { Ui.Log("game files message: " + text.Replace("\n", " / ")); d.Opened += (_, _) => DispatcherTimer.RunOnce(() => { if (Shot.File is { } f) Shot.Save(d, Path.ChangeExtension(f, null) + $"-msg{msgN++}.png"); ok = true; d.Close(); }, TimeSpan.FromSeconds(1.5)); }
        await d.ShowDialog(this); return ok;
    }

    // the emulator's settings for this game back to its own (our 16:9 patches and cheat lists stay; RPCS3, Lichii, Cemu, RetroArch files go to the Trash)
    static string ResetSettings(GameInfo g)
    {
        var f = g.settings; if (f == null || !File.Exists(f)) return Tr("ما فيه إعدادات خاصة لهاللعبة، هي على الإعدادات العامة.", "No settings of its own for this game; it uses the general settings.");
        switch (g.emu)
        {
            case "duckstation" or "pcsx2":
            {
                var keep = File.ReadAllLines(f).Where(l => l.StartsWith("Enable = ")).ToList();
                Trash(f); var n = keep.Count > 0 ? "[Patches]\n" + string.Join("\n", keep) + "\n" : "";
                if (g.emu == "pcsx2") n += "\n[EmuCore]\nEnableCheats = true\n";
                if (n != "") File.WriteAllText(f, n);
                break;
            }
            case "dolphin":
            {
                var t = File.ReadAllText(f); var o = new System.Text.StringBuilder();
                foreach (Match p in Regex.Matches(t, @"(?ms)^\[([^\]]+)\]\r?\n(.*?)(?=^\[|\z)")) if (p.Groups[1].Value is "Gecko" or "ActionReplay" or "Gecko_Enabled" or "ActionReplay_Enabled") o.Append($"[{p.Groups[1].Value}]\n{p.Groups[2].Value.TrimEnd()}\n\n");
                if (Regex.IsMatch(t, @"(?m)^\$+16:9")) o.Append("[Video_Settings]\nAspectRatio = 1\n");
                Trash(f); if (o.Length > 0) File.WriteAllText(f, o.ToString());
                break;
            }
            default: Trash(f); break;
        }
        return Tr("رجعت إعدادات اللعبة لإعدادات المحاكي العامة. النسخة القديمة في سلة المحذوفات.", "The game's settings are back to the emulator's general settings. The old copy is in the Recycle Bin.");
    }
    // patches on / off: "Enable = <name>" in the game's [Patches] (PCSX2, DuckStation), RPCS3's patch_config.yml
    static void SetPatch(GameInfo g, Toggle p, bool on)
    {
        if (g.emu == "rpcs3") { Rpcs3Patch(p, on); return; }
        var f = g.settings; if (f == null) return;
        var lines = File.Exists(f) ? File.ReadAllLines(f).ToList() : new List<string>(); var line = "Enable = " + p.name;
        lines.RemoveAll(l => l.Trim() == line);
        if (on) { int sec = lines.FindIndex(l => l.Trim() == "[Patches]"); if (sec < 0) { if (lines.Count > 0) lines.Add(""); lines.Add("[Patches]"); lines.Add(line); } else lines.Insert(sec + 1, line); }
        Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, string.Join("\n", lines).Trim() + "\n");
    }
    static void SetMod(GameInfo g, string name, bool on)
    {
        var cfg = Path.Combine(EmuDirs.LiCfg, "qt-config.ini"); if (!File.Exists(cfg) || g.id == null) return;
        var dec = Convert.ToUInt64(g.id, 16).ToString(); var dis = Cheats.LichiiDisabled(cfg, dec);
        if (on) dis.Remove(name); else if (!dis.Contains(name)) dis.Add(name);
        Cheats.SetLichiiDisabled(cfg, dec, dis);
    }
    // RPCS3 patches: patch_config.yml, the file its own Patch Manager writes (<hash>: <patch name>: <title>: <serial>: <version>: Enabled: true),
    // read as an indented tree, the patch's branches set, written back (other patches stay as they are)
    class Node { public string? Key; public int Lv; public string Line = ""; public List<Node> Kids = new(); }
    static string Unq(string s)
    {
        s = s.Trim();
        if (s.Length >= 2 && s[0] == '"' && s[^1] == '"') return s[1..^1].Replace("\\\"", "\"").Replace("\\\\", "\\");
        if (s.Length >= 2 && s[0] == '\'' && s[^1] == '\'') return s[1..^1].Replace("''", "'");
        return s;
    }
    static string Qk(string k) => Regex.IsMatch(k, @"^[A-Za-z0-9_.()\- ]+$") && k == k.Trim() ? k : "\"" + k.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    internal static void Rpcs3Patch(Toggle p, bool on)
    {
        var f = GameScan.Rpcs3PatchCfg;
        var root = new Node { Lv = -1 }; var stack = new List<Node> { root };
        if (File.Exists(f))
            foreach (var l in File.ReadAllLines(f))
            {
                if (l.Trim() == "") continue;
                int lv = (l.Length - l.TrimStart().Length) / 2; var s = l.Trim(); Match m;
                string? key = (m = Regex.Match(s, "^\"((?:[^\"\\\\]|\\\\.)*)\"\\s*:")).Success ? Unq("\"" + m.Groups[1].Value + "\"") : (m = Regex.Match(s, "^'((?:[^']|'')*)'\\s*:")).Success ? Unq("'" + m.Groups[1].Value + "'") : (m = Regex.Match(s, "^([^:]+):")).Success ? m.Groups[1].Value.Trim() : null;
                while (stack[^1].Lv >= lv) stack.RemoveAt(stack.Count - 1);
                var n = new Node { Key = key, Lv = lv, Line = l }; stack[^1].Kids.Add(n); stack.Add(n);
            }
        Node? Child(Node node, string key, bool make)
        {
            var c = node.Kids.FirstOrDefault(k => k.Key == key); if (c != null || !make) return c;
            int lv = node.Lv + 1; c = new Node { Key = key, Lv = lv, Line = new string(' ', 2 * lv) + Qk(key) + ":" }; node.Kids.Add(c); return c;
        }
        foreach (var e in p.rpcs3 ?? new())
        {
            var path = new[] { e.hash, p.name, e.title, e.serial, e.ver };
            if (on)
            {
                var n = root; foreach (var k in path) n = Child(n, k, true)!;
                var en = Child(n, "Enabled", false); if (en != null) en.Line = new string(' ', 10) + "Enabled: true"; else n.Kids.Add(new Node { Key = "Enabled", Lv = 5, Line = new string(' ', 10) + "Enabled: true" });
            }
            else
            {
                var chain = new List<Node> { root }; Node? n = root;
                foreach (var k in path) { n = Child(n!, k, false); if (n == null) break; chain.Add(n); }
                if (n == null) continue;
                var en = Child(n, "Enabled", false); if (en != null) en.Line = new string(' ', 10) + "Enabled: false";
                if (n.Kids.Count <= 1) for (int i = chain.Count - 1; i >= 1; i--) { chain[i - 1].Kids.Remove(chain[i]); if (chain[i - 1].Kids.Count > 0) break; }   // nothing else there: the branch goes
            }
        }
        var outL = new List<string>(); void Emit(Node n) { foreach (var k in n.Kids) { outL.Add(k.Line); Emit(k); } } Emit(root);
        Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, string.Join("\n", outL));   // (as RPCS3 writes it: no line break at the end)
    }
}
