// Settings > "Check and fix", like Windows (installer/Repair.ps1 + Tools/GameLauncher/repair.ps1): everything Oasis Play needs on this PC, checked,
// and what is missing or broken put back with one press, without installing again. Saves and every choice made in Settings stay as they are.
//   program   : this program again from its own release (SelfUpdate.Repair)
//   emulators : an emulator (AppImage or Flathub app) or a RetroArch core missing: it comes back
//   esde      : ES-DE's AppImage missing: downloaded again (EmuUpdate.Restore)
//   lists     : a game list ES-DE cannot read: kept in Backup, made again (GameList.Build)
//   shortcuts : the menu and desktop icons
// BIOS and free space are only shown: the person adds those.
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public static class Repair
{
    /// (test: settings --page repair --fix presses "Fix" once the checks show)
    public static Action? TestFix;
    public record Check(string id, bool ok, string ar, string en, string dAr, string dEn, string? fix);
    static string Tools => Path.Combine(Paths.Root, "Tools");
    static readonly Dictionary<string, string> Flatpaks = new() { ["Dolphin"] = "org.DolphinEmu.dolphin-emu", ["RetroArch"] = "org.libretro.RetroArch" };
    static JsonObject Installed() { try { return JsonNode.Parse(File.ReadAllText(Path.Combine(Tools, "installed.json")))!.AsObject(); } catch { return new(); } }
    static List<string> Arr(JsonObject j, string k) => (j[k] as JsonArray)?.Select(x => (string)x!).ToList() ?? new();
    static bool FlatpakHas(string id) { try { using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("flatpak") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, ArgumentList = { "info", id } })!; p.StandardOutput.ReadToEnd(); p.WaitForExit(20000); return p.ExitCode == 0; } catch { return false; } }
    static string EsData => Path.Combine(Paths.Root, "ES-DE", "ES-DE");
    static IEnumerable<string> Lists() => new[] { Path.Combine(EsData, "custom_systems", "es_systems.xml") }.Where(File.Exists)
        .Concat(Directory.Exists(Path.Combine(EsData, "gamelists")) ? Directory.GetFiles(Path.Combine(EsData, "gamelists"), "gamelist.xml", SearchOption.AllDirectories) : Array.Empty<string>());
    static bool Readable(string f) { try { System.Xml.Linq.XDocument.Load(f); return true; } catch { return false; } }
    static (string file, string name, string arg, string icon)[] Icons => new[] { ("oasis-play.desktop", "Oasis Play", "play", "oasis-play.png"), ("oasis-play-settings.desktop", "Oasis Play - Settings", "settings", "oasis-play-admin.png") };
    static string Apps => Path.Combine(Paths.DataHome, "applications");

    public static List<Check> Checks(JsonArray catalog)
    {
        var r = new List<Check>(); var inst = Installed();
        // 1. the program
        var bad = new[] { "oasis-play", "libSDL3.so.0" }.Where(f => !File.Exists(Path.Combine(Tools, f))).ToList();
        bool canGet = File.Exists(Path.Combine(Tools, "oasis-version.txt"));
        r.Add(new("program", bad.Count == 0, "ملفات Oasis Play", "Oasis Play's files", bad.Count == 0 ? "كلها موجودة وسليمة." : "ناقص: " + string.Join("، ", bad), bad.Count == 0 ? "All there." : "Missing: " + string.Join(", ", bad), bad.Count > 0 && canGet ? "program" : null));
        // 2. the emulators and RetroArch's cores this PC chose
        var emus = Arr(inst, "emulators"); var miss = new List<string>();
        foreach (var e in emus)
            if (Flatpaks.TryGetValue(e, out var id)) { if (!FlatpakHas(id)) miss.Add(e); }
            else if (EmuUpdate.Has(e) && !File.Exists(Path.Combine(Paths.Root, "Emulators", e + ".AppImage"))) miss.Add(e);
        if (emus.Contains("RetroArch")) miss.AddRange(Arr(inst, "cores").Where(c => !File.Exists(Path.Combine(Paths.RetroArchDir, "cores", c + "_libretro.so"))).Select(c => "RetroArch: " + c));
        r.Add(new("emulators", miss.Count == 0, "المحاكيات", "The emulators", miss.Count == 0 ? $"كلها موجودة ({emus.Count})، وإعدادات Oasis Play ترجع فيها كل ما تفتح الألعاب." : "ناقص: " + string.Join("، ", miss),
            miss.Count == 0 ? $"All there ({emus.Count}); Oasis Play's settings go back into them every time the games open." : "Missing: " + string.Join(", ", miss), miss.Count > 0 ? "emulators" : null));
        // 3. ES-DE and its lists
        bool es = File.Exists(Paths.EsDe);
        r.Add(new("esde", es, "برنامج ES-DE", "The ES-DE program", es ? "موجود." : "مو موجود: الألعاب ما تنفتح بدونه.", es ? "There." : "Missing: the games cannot open without it.", es ? null : "esde"));
        var broken = Lists().Where(f => !Readable(f)).ToList(); bool sysBad = broken.Any(f => f.EndsWith("es_systems.xml")) || !File.Exists(Path.Combine(EsData, "custom_systems", "es_systems.xml"));
        var full = new Dictionary<string, string>(); try { foreach (var s in System.Xml.Linq.XDocument.Load(Path.Combine(EsData, "custom_systems", "es_systems.xml")).Root!.Elements("system")) if ((string?)s.Element("name") is { } sn) full[sn] = (string?)s.Element("fullname") ?? sn; } catch { }
        var names = broken.Select(f => Path.GetFileName(f) == "gamelist.xml" ? Path.GetFileName(Path.GetDirectoryName(f)!) : "es_systems.xml").Select(n => full.GetValueOrDefault(n, n)).ToList();   // the systems' names, as ES-DE shows them if (sysBad && names.Count == 0) names.Add("es_systems.xml");
        r.Add(new("lists", names.Count == 0, "قوائم الألعاب", "The game lists", names.Count == 0 ? "كلها تنقرا." : "ES-DE ما يقدر يقرا: " + string.Join("، ", names) + (sysBad ? " (قائمة الأجهزة ترجع من التثبيت)" : ""),
            names.Count == 0 ? "All readable." : "ES-DE cannot read: " + string.Join(", ", names) + (sysBad ? " (the systems list comes back from the setup)" : ""), names.Count > 0 && !sysBad ? "lists" : null));
        // 4. BIOS and firmware the chosen systems need (only shown)
        var sys = Arr(inst, "systems"); var nb = new List<string>();
        foreach (var e in catalog.Select(x => x!).Where(e => e["systems"]!.AsArray().Any(s => sys.Contains((string)s!["id"]!))))
            foreach (var it in e["files"]!.AsArray().Select(x => x!))
            {
                if ((bool?)it["required"] != true || ((string?)it["system"] is { } s0 && !sys.Contains(s0))) continue;
                var dests = it["dest"] is JsonArray da ? da.Select(x => (string)x!) : new[] { (string?)it["dest"] ?? "" };
                if (!dests.Any(d => d != "" && Directory.Exists(Path.Combine(Paths.Root, d.Replace('\\', '/'))) && SetupWindow.FindFiles(it, Path.Combine(Paths.Root, d.Replace('\\', '/'))).Count > 0)) nb.Add((string?)it["label"] ?? (string)it["id"]!);
            }
        nb = nb.Distinct().ToList();
        r.Add(new("bios", nb.Count == 0, "ملفات النظام (BIOS) ونظام الجهاز", "BIOS and firmware", nb.Count == 0 ? "كل اللي تحتاجه الأجهزة اللي اخترتها موجود." : "ناقص (حطه في مجلد BIOS، وكل مجلد فيه ملف يقول وش يحتاج): " + string.Join("، ", nb),
            nb.Count == 0 ? "Everything the systems you chose need is here." : "Missing (put it in the BIOS folder; each folder has a file that says what it needs): " + string.Join(", ", nb), null));
        // 5. the menu icons
        var ic = Icons.Where(i => !File.Exists(Path.Combine(Apps, i.file))).Select(i => i.name).ToList();
        r.Add(new("shortcuts", ic.Count == 0, "أيقونات القائمة وسطح المكتب", "The menu and desktop icons", ic.Count == 0 ? "موجودة." : "ناقص: " + string.Join("، ", ic), ic.Count == 0 ? "There." : "Missing: " + string.Join(", ", ic), ic.Count > 0 ? "shortcuts" : null));
        // 6. free space (only shown)
        long free = 0; try { free = new DriveInfo(Paths.Root).AvailableFreeSpace / (1L << 30); } catch { }
        r.Add(new("space", free >= 10, "المساحة الفاضية", "Free space", $"{free} جيجا فاضية في القرص" + (free < 10 ? ": قليلة، التحديثات وملفات الحفظ تحتاج مساحة." : "."), $"{free} GB free on the drive" + (free < 10 ? ": low, updates and saves need room." : "."), null));
        return r;
    }

    /// the fixes, one after the other (in the background); say(en, ar) = what it is doing
    public static void Fix(IEnumerable<string> what, Action<string, string> say)
    {
        foreach (var f in what)
            try
            {
                switch (f)
                {
                    case "program": say("Downloading Oasis Play's files again", "جاري تنزيل ملفات Oasis Play من جديد"); SelfUpdate.Repair(); break;
                    case "emulators":
                    {
                        say("Bringing the emulators back", "جاري إرجاع المحاكيات"); var inst = Installed(); var emus = Arr(inst, "emulators");
                        foreach (var e in emus)
                            if (Flatpaks.TryGetValue(e, out var id)) { if (!FlatpakHas(id)) Run("flatpak", "install", "--user", "-y", "--noninteractive", "flathub", id); }
                            else if (EmuUpdate.Has(e) && !File.Exists(Path.Combine(Paths.Root, "Emulators", e + ".AppImage"))) EmuUpdate.Restore(e);
                        if (emus.Contains("RetroArch"))
                        {
                            var cd = Path.Combine(Paths.RetroArchDir, "cores"); Directory.CreateDirectory(cd);
                            foreach (var c in Arr(inst, "cores").Where(c => !File.Exists(Path.Combine(cd, c + "_libretro.so"))))
                            {
                                var z = Path.Combine(Path.GetTempPath(), $"oasis-{c}.zip");
                                try { Net.Download($"https://buildbot.libretro.com/nightly/linux/x86_64/latest/{c}_libretro.so.zip", z); System.IO.Compression.ZipFile.ExtractToDirectory(z, cd, true); } finally { try { File.Delete(z); } catch { } }
                            }
                        }
                        Guard.Run(Ui.Log);   // Oasis Play's settings in every emulator
                        break;
                    }
                    case "esde": say("Downloading ES-DE", "جاري تنزيل ES-DE"); EmuUpdate.Restore("ES-DE"); break;
                    case "lists":
                    {
                        say("Making the game lists again", "جاري تجهيز قوائم الألعاب من جديد");
                        var bk = Path.Combine(Paths.Root, "Backup", "broken-lists-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                        foreach (var l in Lists().Where(x => !Readable(x) && Path.GetFileName(x) == "gamelist.xml"))
                        { var to = Path.Combine(bk, Path.GetRelativePath(EsData, l)); Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Move(l, to, true); }
                        GameList.Build(Ui.Log, force: true); Players.SyncTile();
                        break;
                    }
                    case "shortcuts":
                    {
                        say("Making the icons", "جاري تجهيز الأيقونات");
                        var mine = Path.Combine(Tools, "oasis-play"); var icons = Path.Combine(Tools, "icons");
                        var desk = Hardware.Run("xdg-user-dir", "DESKTOP").Trim(); if (desk == "" || desk == Paths.Home) desk = Path.Combine(Paths.Home, "Desktop");
                        foreach (var (file, name, arg, icon) in Icons)
                        {
                            var text = $"[Desktop Entry]\nType=Application\nName={name}\nExec=\"{mine}\" {arg}\nIcon={Path.Combine(icons, icon)}\nTerminal=false\nCategories=Game;\n";
                            Directory.CreateDirectory(Apps); File.WriteAllText(Path.Combine(Apps, file), text);
                            if (Directory.Exists(desk)) { var d = Path.Combine(desk, file); File.WriteAllText(d, text); try { File.SetUnixFileMode(d, File.GetUnixFileMode(d) | UnixFileMode.UserExecute); } catch { } Hardware.Run("gio", $"set \"{d}\" metadata::trusted true"); }
                        }
                        break;
                    }
                }
            }
            catch (Exception x) { Ui.Log($"repair {f}: {x.Message}"); }
    }
    static void Run(string exe, params string[] a) { try { var psi = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false }; foreach (var x in a) psi.ArgumentList.Add(x); System.Diagnostics.Process.Start(psi)!.WaitForExit(30 * 60000); } catch (Exception e) { Ui.Log($"repair: {exe}: {e.Message}"); } }

    /// the Settings page
    public static StackPanel Page(Dictionary<Control, string> titles, JsonArray catalog)
    {
        var p = new StackPanel { Margin = new Thickness(28, 20, 28, 20) }; titles[p] = Tr("افحص وصلّح", "Check and fix");
        SetupWindow.Text(p, Tr("افحص وصلّح", "Check and fix"), 26, SetupWindow.White, true, "0,0,0,4");
        SetupWindow.Text(p, Tr("يتأكد إن كل شي يحتاجه Oasis Play موجود وسليم، والناقص أو الخربان يرجّعه بضغطة، بدون ما تثبّت من جديد. ملفات الحفظ واختياراتك في الإعدادات ما تتغير.", "Makes sure everything Oasis Play needs is here and working, and puts back what is missing or broken with one press, without installing again. Saves and your choices in Settings stay as they are."), 15, SetupWindow.Gray, false, "0,0,0,14");
        var list = new StackPanel(); p.Children.Add(list);
        var msg = new TextBlock { FontSize = 14, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap, Foreground = SetupWindow.Gray }; p.Children.Add(msg);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 8, 0, 0) }; p.Children.Add(row);
        var again = SetupWindow.Btn(Tr("افحص من جديد", "Check again")); row.Children.Add(again);
        var fix = SetupWindow.Btn(""); fix.IsVisible = false; row.Children.Add(fix);
        List<string> todo = new(); bool shown = false; int left = 0;
        void Show()
        {
            list.Children.Clear(); var checks = Checks(catalog);
            foreach (var c in checks)
            {
                var dp = new DockPanel();
                var ic = new TextBlock { Text = c.ok ? "✓" : "!", FontSize = 20, FontWeight = FontWeight.Bold, Width = 30, TextAlignment = TextAlignment.Center, Foreground = c.ok ? SetupWindow.Green : SetupWindow.Amber }; DockPanel.SetDock(ic, Dock.Left); dp.Children.Add(ic);
                var tx = new StackPanel { Margin = new Thickness(8, 0, 0, 0) }; dp.Children.Add(tx);
                SetupWindow.Text(tx, En ? c.en : c.ar, 16, SetupWindow.White, true, "0,0,0,0");
                SetupWindow.Text(tx, (En ? c.dEn : c.dAr) + (!c.ok && c.fix != null ? Tr("  ينصلح من هنا.", "  It can be fixed here.") : ""), 13, c.ok ? SetupWindow.Gray : SetupWindow.White, false, "0,2,0,0");
                list.Children.Add(new Border { Background = SetupWindow.Box, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8), Margin = new Thickness(0, 0, 0, 6), Child = dp });
            }
            todo = checks.Where(c => !c.ok && c.fix != null).Select(c => c.fix!).ToList();
            fix.Content = Tr($"صلّح الناقص ({todo.Count})", $"Fix what is missing ({todo.Count})"); fix.IsVisible = todo.Count > 0;
            left = checks.Count(c => !c.ok);
            msg.Text = left == 0 ? Tr("✓ كل شي تمام.", "✓ Everything is fine.") : todo.Count == 0 ? Tr("اللي باقي ما ينصلح من هنا: شوف المكتوب تحته.", "What is left cannot be fixed from here: see what it says.") : Tr("بعض الإصلاحات تنزّل من الإنترنت (ملفات البرنامج، المحاكيات، ES-DE).", "Some fixes download from the internet (the program files, emulators, ES-DE).");
            msg.Foreground = SetupWindow.Gray;
        }
        again.Click += (_, _) => Show();
        TestFix = () => { if (!shown) { shown = true; Show(); } if (todo.Count > 0) fix.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); };
        fix.Click += async (_, _) =>
        {
            fix.IsEnabled = again.IsEnabled = false; msg.Text = Tr("جاري الإصلاح …", "Fixing …"); msg.Foreground = SetupWindow.White; var what = todo.ToList();
            await Task.Run(() => Fix(what, (en, ar) => Avalonia.Threading.Dispatcher.UIThread.Post(() => msg.Text = (En ? en : ar) + " …")));
            fix.IsEnabled = again.IsEnabled = true; Show();
            msg.Text = todo.Count == 0 ? (left > 0 ? Tr("✓ خلص الإصلاح. الباقي تكمّله أنت: شوف المكتوب فوق.", "✓ Fixed. What is left is yours to add: see what it says above.") : Tr("✓ خلص الإصلاح، وكل شي تمام.", "✓ Fixed: everything is fine.")) : Tr("خلص، بس فيه شي ما انصلح (يمكن الإنترنت). جرّب مرة ثانية.", "Done, but something was not fixed (maybe the internet). Try again.");
            msg.Foreground = todo.Count == 0 ? SetupWindow.Green : SetupWindow.Amber;
        };
        // checked the first time the page shows (not when Settings opens)
        p.PropertyChanged += (_, e) => { if (e.Property == Visual.IsVisibleProperty && p.IsVisible && !shown) { shown = true; Show(); } };
        p.AttachedToVisualTree += (_, _) => { if (p.IsVisible && !shown) { shown = true; Show(); } };
        return p;
    }
}
