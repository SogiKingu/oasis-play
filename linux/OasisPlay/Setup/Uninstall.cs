// Removes Oasis Play from this PC: Settings' "Remove Oasis Play" button (oasis-play uninstall), the same as Tools/uninstall.ps1 on Windows.
// The window asks first:
//   - Remove the program only (recommended): a backup of every player's saves goes into the install folder first
//     (Settings > Saves and backup > Backup can bring it back); the games, BIOS, players' saves, updates and the emulators' own
//     saves and settings in the home folder stay.
//   - Remove everything: also the games, BIOS and saves inside the install folder, and the emulators' saves and settings in the
//     home folder (~/.config/PCSX2, ~/.var/app/org.libretro.RetroArch...). These go to the trash; a games folder of the person's own
//     outside the install folder is never touched (the links to it are only unlinked).
// The program's own files (Emulators, ES-DE, Tools) are deleted, not trashed: they come back with the setup.
// Also removed: the menu and desktop icons, the Steam library entry, RetroArch and Dolphin from Flathub (their data is not touched
// by that), and ~/.config/oasis-play.
//   oasis-play uninstall                                        the window
//   oasis-play uninstall --choice keep|all --yes [--log <file>]  no window (tests)
using System.Diagnostics;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public static class Uninstall
{
    // read once: Paths.Root falls back to the home folder when the install folder is gone (it goes during the removal)
    static string? root;
    static string Root => root ??= Paths.Root;
    static string Tools => Path.Combine(Root, "Tools");
    static string Exe => Path.Combine(Tools, "oasis-play");
    static string? log;
    static void Note(string s) { Ui.Log("uninstall: " + s); if (log != null) try { File.AppendAllText(log, s + "\n"); } catch { } }
    static readonly List<string> failed = new();

    /// only a PC installed from a release (Tools/oasis-version.txt): a program built by hand never removes its own PC
    public static bool Offered => File.Exists(Path.Combine(Tools, "oasis-version.txt"));

    // ---------- no window (tests): oasis-play uninstall --choice keep|all --yes [--log <file>]
    public static int Cli(string[] a)
    {
        string Arg(string n) => a.SkipWhile(x => x != n).Skip(1).FirstOrDefault() ?? "";
        log = Arg("--log") is { Length: > 0 } l ? l : null;
        var how = Arg("--choice"); if (how is not ("keep" or "all")) { Console.WriteLine("--choice keep|all"); return 2; }
        try { var kept = Run(how, s => Note("step: " + s)); Note("done: " + kept); if (failed.Count > 0) Note("left: " + failed.Count); return 0; }
        catch (Exception e) { Note("error: " + e.Message); return 1; }
    }

    // ---------- the work (both choices); returns the saves' backup ("" when none)
    public static string Run(string how, Action<string> say)
    {
        if (!Offered) throw new Exception(Tr("هذا الجهاز ما تثبّت عليه Oasis Play من نسخة رسمية، فما حذفت شي.", "Oasis Play was not installed here from a release, so nothing was removed."));
        if (Root == Paths.Home || Root == "/") throw new Exception(Tr("مكان Oasis Play هو مجلدك الشخصي، فما حذفت شي.", "Oasis Play's folder is your home folder, so nothing was removed."));
        failed.Clear();
        // ES-DE or a game still open: nothing is removed
        var open = OpenHere();
        if (open.Count > 0) throw new Exception(Tr($"اقفل Oasis Play والألعاب أول ({string.Join("، ", open)})، وبعدها جرّب مرة ثانية.", $"Close Oasis Play and the games first ({string.Join(", ", open)}), then try again."));
        var kept = "";
        if (how == "keep")
        {
            say(Tr("نسخة احتياطية من ملفات الحفظ…", "A backup of the saves…"));
            var zip = Path.Combine(Root, $"Oasis Play - saves {DateTime.Now:yyyy-MM-dd HH-mm}.zip");
            try { Backup.Make(zip); } catch (Exception e) { Note("backup: " + e.Message); }
            if (!File.Exists(zip)) throw new Exception(Tr("ما قدرت أسوي النسخة الاحتياطية لملفات الحفظ، فما حذفت شي.", "The backup of the saves could not be made, so nothing was removed."));
            kept = zip; Note("backup: " + zip);
        }
        // Steam: the library entry (only when there is one: removing it closes Steam for a moment)
        var steam = SteamShortcut.SteamDir();
        if (steam != null && Directory.GetDirectories(Path.Combine(steam, "userdata")).Any(u => { try { var f = Path.Combine(u, "config", "shortcuts.vdf"); return File.Exists(f) && File.ReadAllText(f).Contains(Exe); } catch { return false; } }))
        {
            say(Tr("أشيله من Steam…", "Removing it from Steam…"));
            try { var icons = Path.Combine(Tools, "icons"); Note(SteamShortcut.Add(Exe, Path.Combine(icons, "oasis-play.png"), Path.Combine(icons, "steam"), remove: true)); } catch (Exception e) { Note("steam: " + e.Message); }
        }
        // the icons in the app menu and on the desktop this install made (they start this folder's program)
        say(Tr("الأيقونات…", "The icons…"));
        foreach (var dir in new[] { Path.Combine(Paths.DataHome, "applications"), DesktopDir() })
            foreach (var n in new[] { "oasis-play.desktop", "oasis-play-settings.desktop" })
            {
                if (dir == null) continue; var f = Path.Combine(dir, n);
                try { if (File.Exists(f) && File.ReadAllText(f).Contains(Exe)) { File.Delete(f); Note("icon: " + f); } } catch (Exception e) { Note("icon: " + e.Message); }
            }
        // RetroArch and Dolphin from Flathub (the setup put them in for this account; their saves and settings in ~/.var/app stay with "keep")
        var emus = new List<string>(); try { emus = (JsonNode.Parse(File.ReadAllText(Path.Combine(Tools, "installed.json")))!["emulators"] as JsonArray)!.Select(e => (string)e!).ToList(); } catch { }
        foreach (var (emu, id) in new[] { ("RetroArch", "org.libretro.RetroArch"), ("Dolphin", "org.DolphinEmu.dolphin-emu") })
        {
            if (!emus.Contains(emu) || !Paths.HasFlatpak || !Hardware.Run("flatpak", "list --user --app --columns=application").Split('\n').Any(l => l.Trim() == id)) continue;
            say(Tr($"أشيل {emu}…", $"Removing {emu}…"));
            Note($"flatpak {id}: " + Code("flatpak", $"uninstall --user -y --noninteractive {id}", 300000));
        }
        // the program itself
        foreach (var d in new[] { "Emulators", "ES-DE", "Tools" })
        {
            var p = Path.Combine(Root, d); if (!Exists(p)) continue;
            say(Tr($"أحذف {d}…", $"Removing {d}…")); RemoveTree(p); Note("removed " + p);
        }
        if (how == "all")
        {
            foreach (var d in new[] { "Games", "BIOS", "Players", "Updates", "Backup", "Backups" })
            {
                var p = Path.Combine(Root, d); if (!Exists(p)) continue;
                say(Tr($"أودّي {d} لسلة المحذوفات…", $"Moving {d} to the trash…")); Trash(p);
            }
            foreach (var z in Directory.GetFiles(Root, "Oasis Play - saves *.zip")) Trash(z);
            // the emulators' own saves and settings in the home folder
            say(Tr("أودّي ملفات حفظ المحاكيات وإعداداتها لسلة المحذوفات…", "Moving the emulators' saves and settings to the trash…"));
            var h = Paths.Home;
            foreach (var p in new[] { EmuDirs.Ds, EmuDirs.Ps2, EmuDirs.Rp, EmuDirs.RpCache, EmuDirs.CemuCfg, EmuDirs.CemuData, EmuDirs.CemuCache, EmuDirs.LiData, EmuDirs.LiCfg, EmuDirs.LiCache,
                         Path.Combine(h, ".var/app/org.libretro.RetroArch"), Path.Combine(h, ".var/app/org.DolphinEmu.dolphin-emu") })
                if (Exists(p)) Trash(p);
            // the install folder itself when nothing else is in it
            try { if (Directory.Exists(Root) && !Directory.EnumerateFileSystemEntries(Root).Any()) { Directory.Delete(Root); Note("removed " + Root); } } catch (Exception e) { Note("root: " + e.Message); }
        }
        // this PC's own choices (where Oasis Play is, the level, the frame counter): last, Paths.Root reads it
        var cfg = Paths.Config; if (Directory.Exists(cfg)) { RemoveTree(cfg); Note("removed " + cfg); }
        return kept;
    }

    /// programs started from this folder (ES-DE, an emulator, Oasis Play) that are still running
    /// (the program itself, not a word in its command line: Steam's "reaper" that started Settings, or a shell, only names our folder
    /// in its arguments and stays open as long as this runs; this program's own parents never count)
    static List<string> OpenHere()
    {
        var list = new List<string>();
        var marks = new[] { "ES-DE", "Emulators", "Tools" }.Select(d => Path.Combine(Root, d) + "/").ToArray();
        var mine = new HashSet<int>();   // this program and the ones that started it
        for (int p = Environment.ProcessId, i = 0; p > 1 && i < 64 && mine.Add(p); i++)
            try { var st = File.ReadAllText($"/proc/{p}/stat"); p = int.Parse(st[(st.LastIndexOf(')') + 2)..].Split(' ')[1]); } catch { break; }
        foreach (var d in Directory.GetDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(d), out var pid) || mine.Contains(pid)) continue;
            try
            {
                var argv0 = File.ReadAllText(Path.Combine(d, "cmdline")).Split('\0')[0];
                string exe = ""; try { exe = new FileInfo(Path.Combine(d, "exe")).LinkTarget ?? ""; } catch { }
                if (marks.Any(m => argv0.StartsWith(m) || exe.StartsWith(m))) { var n = File.ReadAllText(Path.Combine(d, "comm")).Trim(); if (!list.Contains(n)) list.Add(n); }
            }
            catch { }
        }
        return list;
    }

    static bool Exists(string p) => File.Exists(p) || Directory.Exists(p) || new FileInfo(p).LinkTarget != null;
    static bool IsLink(string p) { try { return new FileInfo(p).LinkTarget != null; } catch { return false; } }

    /// a folder removed for good; links (Games, a BIOS folder of the person's own) only unlinked: what they point to is never touched
    /// (a file that cannot go is named at the end: the rest still goes)
    static void RemoveTree(string p)
    {
        try
        {
            if (IsLink(p) || File.Exists(p)) { File.Delete(p); return; }   // (File.Delete removes a link to a folder too, not what it points to)
            if (!Directory.Exists(p)) return;
            foreach (var c in Directory.EnumerateFileSystemEntries(p).ToList()) RemoveTree(c);
            Directory.Delete(p, false);
        }
        catch (Exception e) { if (failed.Count < 50) failed.Add(p); Note($"could not remove: {p} ({e.Message})"); }
    }
    /// links inside a folder going to the trash: unlinked first (the trash must not take, or later empty, what they point to)
    static void UnlinkInside(string p)
    {
        foreach (var c in Directory.EnumerateFileSystemEntries(p).ToList())
        {
            if (IsLink(c)) { try { File.Delete(c); } catch (Exception e) { Note("unlink: " + e.Message); } }
            else if (Directory.Exists(c)) UnlinkInside(c);
        }
    }
    /// the person's own files to the trash (gio, else KDE's kioclient); a link is only unlinked
    static void Trash(string p)
    {
        try
        {
            if (IsLink(p)) { File.Delete(p); Note("unlinked " + p); return; }
            if (Directory.Exists(p)) UnlinkInside(p);
            foreach (var (exe, args) in new[] { ("gio", $"trash \"{p}\""), ("kioclient6", $"move \"{p}\" trash:/"), ("kioclient5", $"move \"{p}\" trash:/"), ("kioclient", $"move \"{p}\" trash:/") })
                if (Code(exe, args, 600000) == 0 && !Exists(p)) { Note($"trashed {p} ({exe})"); return; }
            if (failed.Count < 50) failed.Add(p); Note("could not trash: " + p);
        }
        catch (Exception e) { if (failed.Count < 50) failed.Add(p); Note($"could not trash: {p} ({e.Message})"); }
    }
    static int Code(string exe, string args, int ms)
    {
        try { using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })!; p.StandardOutput.ReadToEndAsync(); p.StandardError.ReadToEndAsync(); if (!p.WaitForExit(ms)) { p.Kill(true); return -1; } return p.ExitCode; }
        catch { return -2; }
    }
    static string? DesktopDir()
    {
        var d = Hardware.Run("xdg-user-dir", "DESKTOP").Trim();
        if (d == "" || d == Paths.Home) d = Path.Combine(Paths.Home, "Desktop");
        return Directory.Exists(d) ? d : null;
    }

    // ---------- the window
    public static Window Window()
    {
        IBrush White = SetupWindow.White, Gray = SetupWindow.Gray, Amber = SetupWindow.Amber;
        var folder = Root;
        var w = new Window { Title = Tr("احذف Oasis Play", "Remove Oasis Play"), Width = 640, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = Ui.B("#062024"), FontFamily = Ui.Font, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft };
        var sp = new StackPanel { Margin = new Thickness(28, 22, 28, 22) }; w.Content = sp;
        TextBlock T(string s, double size = 15, IBrush? b = null, bool bold = false, string m = "0,0,0,8") => SetupWindow.Text(sp, s, size, b ?? White, bold, m);
        T(Tr("احذف Oasis Play", "Remove Oasis Play"), 24, White, true, "0,0,0,6");
        T(Tr($"من: ‎{folder}", $"From: {folder}"), 14, Gray);   // (the path as left-to-right inside the Arabic line: its first / stays first)
        RadioButton R(string text, string what, bool on)
        {
            var r = new RadioButton { GroupName = "how", Foreground = White, FontSize = 16, Margin = new Thickness(0, 10, 0, 2), IsChecked = on, Content = new TextBlock { Text = text + "‎", TextWrapping = TextWrapping.Wrap } };
            sp.Children.Add(r); T(what, 14, Gray, false, "26,0,0,4"); return r;
        }
        var rKeep = R(Tr("احذف البرنامج، وخلّ ألعابي وملفات النظام (BIOS) وملفات الحفظ (موصى به)", "Remove the program, keep my games, BIOS and saves (recommended)"),
            Tr("قبل الحذف تنحفظ نسخة احتياطية من ملفات حفظ كل اللاعبين في نفس المجلد، وترجّعها بعدين من الإعدادات، قسم \"ملفات الحفظ والنسخ الاحتياطية\". وتبقى مجلدات الألعاب وملفات النظام (BIOS) والتحديثات زي ما هي، وملفات حفظ المحاكيات وإعداداتها اللي في مجلدك الشخصي.",
               "First a backup of every player's saves goes into the same folder (Settings › Saves and backup can bring it back). The games, BIOS and updates folders stay as they are, and so do the emulators' saves and settings in your home folder."), true);
        var rAll = R(Tr("احذف كل شي", "Remove everything"),
            Tr("البرنامج، والألعاب وملفات النظام (BIOS) وملفات الحفظ اللي داخل مجلد Oasis Play، وملفات حفظ المحاكيات وإعداداتها اللي في مجلدك الشخصي. هذي تروح لسلة المحذوفات وتقدر ترجعها منها. مجلد ألعابك اللي اخترته بنفسك برا مجلد البرنامج ما ينحذف.",
               "The program, the games, BIOS and saves inside the Oasis Play folder, and the emulators' saves and settings in your home folder. These go to the trash, so you can bring them back. A games folder of your own outside it is not removed."), false);
        T(Tr("وتنشال أيقونات قائمة البرامج وسطح المكتب وإعدادات البرنامج، ويطلع Oasis Play من مكتبة Steam، وتنشال برامج Flathub اللي نزّلها (RetroArch و Dolphin). وملفات الحفظ اللي في السحابة (OneDrive أو Google Drive أو Dropbox) تبقى هناك.",
             "The icons in the app menu and on the desktop, Oasis Play in your Steam library, RetroArch and Dolphin from Flathub and the program's settings go too. Saves in your cloud (OneDrive, Google Drive or Dropbox) stay there."), 14, Gray, false, "0,12,0,6");
        var msg = T("", 15, Amber, true, "0,8,0,8");
        // the main button where Settings has it: on the left in Arabic (it reads right to left), on the right in English
        var bar = new DockPanel { Margin = new Thickness(0, 12, 0, 0), FlowDirection = FlowDirection.LeftToRight }; sp.Children.Add(bar);
        var go = new Button { Content = Tr("احذف", "Remove"), Width = 150, Height = 40, FontSize = 17, FontWeight = FontWeight.SemiBold, Background = Ui.B("#D9534F"), Foreground = Brushes.White, BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(8),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
        var no = new Button { Content = Tr("إلغاء", "Cancel"), Width = 120, Height = 40, FontSize = 16, Background = Ui.B("#1C3256"), Foreground = White, BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(8),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
        DockPanel.SetDock(go, Lang.En ? Dock.Right : Dock.Left); bar.Children.Add(go); no.HorizontalAlignment = Lang.En ? HorizontalAlignment.Left : HorizontalAlignment.Right; bar.Children.Add(no);
        if (!Offered) { msg.Text = Tr("هذا الجهاز ما تثبّت عليه Oasis Play من نسخة رسمية، فما فيه شي يتحذف من هنا.", "Oasis Play was not installed here from a release: there is nothing to remove from here.") + "‎"; go.IsEnabled = false; }
        bool done = false, sure = false;
        rAll.IsCheckedChanged += (_, _) => { sure = false; go.Content = Tr("احذف", "Remove"); if (!done) msg.Text = ""; };
        no.Click += (_, _) => w.Close();
        go.Click += async (_, _) =>
        {
            if (done) { w.Close(); return; }
            var how = rAll.IsChecked == true ? "all" : "keep";
            if (how == "all" && !sure)   // asked once more, in the window
            {
                sure = true; go.Content = Tr("أكيد، احذف", "Yes, remove");
                msg.Foreground = Amber; msg.Text = Tr("متأكد؟ بتنحذف الألعاب وملفات النظام (BIOS) وملفات الحفظ اللي داخل مجلد Oasis Play، وملفات حفظ المحاكيات في مجلدك الشخصي (تروح لسلة المحذوفات). اضغط \"أكيد، احذف\".", "Sure? The games, BIOS and saves inside the Oasis Play folder and the emulators' saves in your home folder will be removed (to the trash). Press \"Yes, remove\".") + "‎";
                return;
            }
            go.IsEnabled = no.IsEnabled = rKeep.IsEnabled = rAll.IsEnabled = false;
            void Say(string s) => Dispatcher.UIThread.Post(() => msg.Text = s + "‎");
            try
            {
                var kept = await Task.Run(() => Run(how, Say));
                msg.Foreground = SetupWindow.Green;
                msg.Text = (kept != "" ? Tr($"انحذف Oasis Play. نسخة ملفات حفظك هنا:\n{kept}", $"Oasis Play is removed. Your saves' backup is here:\n{kept}") : Tr("انحذف Oasis Play.", "Oasis Play is removed.")) + "‎";
                if (failed.Count > 0) { msg.Foreground = Amber; msg.Text += Tr($"\nبعض الملفات ما انحذفت (احذفها بنفسك): {failed[0]}", $"\nSome files stayed (delete them by hand): {failed[0]}"); }
                done = true; go.Content = Tr("تم", "Done"); go.Background = Ui.B("#5FE0D2"); go.Foreground = Ui.B("#062024"); go.IsEnabled = true;
            }
            catch (Exception e)
            {
                msg.Text = e.Message + "‎"; go.IsEnabled = no.IsEnabled = rKeep.IsEnabled = rAll.IsEnabled = true;
            }
        };
        w.Opened += (_, _) => Shot.After(w);
        return w;
    }
}
