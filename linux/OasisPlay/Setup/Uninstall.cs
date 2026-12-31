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
        if (OperatingSystem.IsWindows()) throw new Exception("Windows: Oasis Play is removed by Tools\\uninstall.ps1");   // (this is the Linux removal: never on Windows)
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
        var savesOnDrive = SaveDrive.Base();   // (the saves beside the games on another drive; asked now, while Tools says what is installed)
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
            foreach (var n in new[] { "oasis-play.desktop", "oasis-play-settings.desktop", "oasis-play-screen.desktop" })
            {
                if (dir == null) continue; var f = Path.Combine(dir, n);
                try { if (File.Exists(f) && (File.ReadAllText(f).Contains(Exe) || n == "oasis-play-screen.desktop" && File.ReadAllText(f).Contains(Tools))) { File.Delete(f); Note("icon: " + f); } } catch (Exception e) { Note("icon: " + e.Message); }
            }
        // RetroArch and Dolphin from Flathub (the setup put them in for this account; their saves and settings in ~/.var/app stay with "keep")
        var emus = new List<string>(); try { emus = (JsonNode.Parse(File.ReadAllText(Path.Combine(Tools, "installed.json")))!["emulators"] as JsonArray)!.Select(e => (string)e!).ToList(); } catch { }
        foreach (var (emu, id) in new[] { ("RetroArch", "org.libretro.RetroArch"), ("Dolphin", "org.DolphinEmu.dolphin-emu") })
        {
            if (!emus.Contains(emu) || !Paths.HasFlatpak || !Hardware.Run("flatpak", "list --user --app --columns=application").Split('\n').Any(l => l.Trim() == id)) continue;
            say(Tr($"أشيل {emu}…", $"Removing {emu}…"));
            Note($"flatpak {id}: " + Code("flatpak", $"uninstall --user -y --noninteractive {id}", 300000));
        }
        // the person's own things inside the emulators' folders, as uninstall.ps1: installed games, and the saves kept there (Wii U, Xbox, Xbox 360, PS Vita)
        var own = new[] { EmuDirs.Mlc, EmuDirs.XboxDisks, EmuDirs.XeniaContent, EmuDirs.VitaFs }.Where(Directory.Exists).ToArray(); keepHere = Array.Empty<string>();
        if (how == "keep") { keepHere = own; foreach (var p in own) Note("kept " + p); }
        else foreach (var p in own) { say(Tr("أودّي ملفات الحفظ والألعاب المثبتة لسلة المحذوفات…", "Moving the saves and installed games to the trash…")); Trash(p); if (Directory.Exists(p)) keepHere = keepHere.Append(p).ToArray(); }   // (what could not go to the trash stays: never deleted for good)
        // the program itself
        foreach (var d in new[] { "Emulators", "ES-DE", "Tools" })
        {
            var p = Path.Combine(Root, d); if (!Exists(p)) continue;
            say(Tr($"أحذف {d}…", $"Removing {d}…")); RemoveTree(p); Note("removed " + p);
        }
        if (how == "all")
        {
            foreach (var d in new[] { "Games", "BIOS", "Players", "Updates", "Backup", "Backups", "Saves" })
            {
                var p = Path.Combine(Root, d); if (!Exists(p)) continue;
                say(Tr($"أودّي {d} لسلة المحذوفات…", $"Moving {d} to the trash…")); Trash(p);
            }
            if (savesOnDrive != null && Exists(savesOnDrive)) Trash(savesOnDrive);
            foreach (var z in Directory.GetFiles(Root, "Oasis Play - saves *.zip")) Trash(z);
            // the emulators' own saves and settings in the home folder
            say(Tr("أودّي ملفات حفظ المحاكيات وإعداداتها لسلة المحذوفات…", "Moving the emulators' saves and settings to the trash…"));
            var h = Paths.Home;
            foreach (var p in new[] { EmuDirs.Ds, EmuDirs.Ps2, EmuDirs.Rp, EmuDirs.RpCache, EmuDirs.CemuCfg, EmuDirs.CemuData, EmuDirs.CemuCache, EmuDirs.LiData, EmuDirs.LiCfg, EmuDirs.LiCache, EmuDirs.Xemu, EmuDirs.Xenia, EmuDirs.VitaCfg,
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
    static string[] keepHere = Array.Empty<string>();   // folders left where they are, and their parents
    static void RemoveTree(string p)
    {
        try
        {
            if (keepHere.Contains(p)) return;
            if (IsLink(p) || File.Exists(p)) { File.Delete(p); return; }   // (File.Delete removes a link to a folder too, not what it points to)
            if (!Directory.Exists(p)) return;
            foreach (var c in Directory.EnumerateFileSystemEntries(p).ToList()) RemoveTree(c);
            if (keepHere.Any(k => k.StartsWith(p + "/", StringComparison.Ordinal))) return;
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

    // ---------- the window (the redesign's n4 picture: the icon and the title, the two ways as cards, what else goes in a box, the pills in a strip)
    public static Window Window()
    {
        var folder = Root; bool rtl = !Lang.En; string L = rtl ? "‏" : "‎";   // (the full stop after an English word stays at an Arabic line's end)
        var w = new Window { Title = Tr("احذف Oasis Play", "Remove Oasis Play"), Width = 860 * Dlg.K, SizeToContent = SizeToContent.Height, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = Dlg.WinBg, FontFamily = Ui.Font, FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var outer = new DockPanel(); w.Content = Dlg.Small(outer);
        var sp = new StackPanel { Margin = new Thickness(40, 34, 40, 24) };
        sp.Children.Add(Dlg.Head("trash", Tr("احذف Oasis Play", "Remove Oasis Play"), true));
        sp.Children.Add(new TextBlock { Text = Tr($"من: ‎{folder}", $"From: {folder}"), FontSize = 19, Foreground = Dlg.Text2, Margin = new Thickness(0, 0, 0, 16) });   // (the path left to right inside the Arabic line)
        var rKeep = Dlg.Choice(Tr("احذف البرنامج، وخلّ ألعابي وملفات النظام (BIOS) وملفات الحفظ (موصى به)", "Remove the program, keep my games, BIOS and saves (recommended)") + L,
            Tr("تنحفظ نسخة من ملفات الحفظ أول، وتقدر ترجع تثبّته بعدين وتلقى كل شي مكانه.", "A backup of the saves is made first; install it again later and everything is where it was."));
        var rAll = Dlg.Choice(Tr("احذف كل شي", "Remove everything"),
            Tr("الألعاب وملفات النظام وملفات الحفظ اللي داخل مجلد Oasis Play، وملفات حفظ المحاكيات في مجلدك الشخصي، تروح لسلة المحذوفات وتقدر ترجّعها منها. مجلد ألعاب اخترته برّا مجلد Oasis Play ما ينلمس.", "The games, BIOS and saves inside the Oasis Play folder and the emulators' saves in your home folder go to the trash, so you can bring them back. A games folder of your own outside it is not touched."));
        sp.Children.Add(rKeep); sp.Children.Add(rAll);
        sp.Children.Add(Dlg.Note("shield", Tr("في الحالتين تنشال الأيقونات وإعدادات البرنامج، ويطلع Oasis Play من مكتبة Steam، وتنشال برامج Flathub اللي نزّلها. ملفات الحفظ اللي في السحابة تبقى هناك.", "Either way the icons and the program's settings go, Oasis Play leaves your Steam library, and the Flathub apps it got are removed. Saves in your cloud stay there.") + L));
        var msg = new TextBlock { FontSize = 18, FontWeight = FontWeight.Medium, Foreground = Dlg.Warn, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0), IsVisible = false };
        sp.Children.Add(msg);
        void Say(string s, IBrush? c = null) { msg.Text = s + L; msg.Foreground = c ?? Dlg.Warn; msg.IsVisible = s != ""; }
        bool all = false, done = false, sure = false, busy = false;
        Border? go = null, no = null;
        void Pick(bool a) { if (busy || done) return; all = a; Dlg.Mark(rKeep, !a); Dlg.Mark(rAll, a); sure = false; Dlg.PillText(go!, Tr("احذف", "Remove")); Say(""); }
        // the strip at the bottom: remove at the start side (red), cancel at the other end (the redesign's picture)
        go = Dlg.Pill(Tr("احذف", "Remove"), "trash", Dlg.Red, Brushes.White, async () =>
        {
            if (done) { w.Close(); return; }
            if (all && !sure)   // asked once more, in the window
            {
                sure = true; Dlg.PillText(go!, Tr("أكيد، احذف", "Yes, remove"));
                Say(Tr("متأكد؟ بتروح الألعاب وملفات النظام (BIOS) وملفات الحفظ اللي داخل مجلد Oasis Play، وملفات حفظ المحاكيات في مجلدك الشخصي، لسلة المحذوفات. اضغط \"أكيد، احذف\".", "Sure? The games, BIOS and saves inside the Oasis Play folder and the emulators' saves in your home folder go to the trash. Press \"Yes, remove\"."));
                return;
            }
            busy = true; go!.IsEnabled = no!.IsEnabled = rKeep.IsEnabled = rAll.IsEnabled = false;
            try
            {
                var kept = await Task.Run(() => Run(all ? "all" : "keep", s => Dispatcher.UIThread.Post(() => Say(s, Dlg.Text2))));
                Say(kept != "" ? Tr($"انحذف Oasis Play. نسخة ملفات حفظك هنا:\n{kept}", $"Oasis Play is removed. Your saves' backup is here:\n{kept}") : Tr("انحذف Oasis Play.", "Oasis Play is removed."), Dlg.Teal);
                if (failed.Count > 0) Say(msg.Text + Tr($"\nبعض الملفات ما انحذفت (احذفها بنفسك): {failed[0]}", $"\nSome files stayed (delete them by hand): {failed[0]}"));
                done = true; Dlg.PillText(go, Tr("تم", "Done")); go.Background = Dlg.Acc; go.IsEnabled = true; no.IsVisible = false;
            }
            catch (Exception e) { Say(e.Message); go.IsEnabled = no.IsEnabled = rKeep.IsEnabled = rAll.IsEnabled = true; }
            busy = false;
        });
        no = Dlg.Pill(Tr("إلغاء", "Cancel"), "", Dlg.Acc, Ui.B("#1B1208"), () => w.Close());
        var strip = new DockPanel { Margin = new Thickness(40, 18) }; DockPanel.SetDock(go, Dock.Left); strip.Children.Add(go); no.HorizontalAlignment = HorizontalAlignment.Right; strip.Children.Add(no);
        var foot = new Border { Background = Dlg.FootBg, Child = strip }; DockPanel.SetDock(foot, Dock.Bottom); outer.Children.Add(foot);
        SettingsView.SoftBar(w);
        var scroll = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto }; outer.Children.Add(scroll);
        Dlg.OnScreen(w); w.SizeChanged += (_, _) => { if (msg.IsVisible) scroll.ScrollToEnd(); };   // (the message at the end makes the window taller; as uninstall.ps1)
        rKeep.PointerPressed += (_, _) => Pick(false); rAll.PointerPressed += (_, _) => Pick(true);
        w.KeyDown += (_, e) => { if (e.Key is Avalonia.Input.Key.Up or Avalonia.Input.Key.Down) Pick(!all); else if (e.Key == Avalonia.Input.Key.Escape && !busy) w.Close(); };
        Pick(false);
        if (!Offered) { Say(Tr("هذا الجهاز ما تثبّت عليه Oasis Play من نسخة رسمية، فما فيه شي يتحذف من هنا.", "Oasis Play was not installed here from a release: there is nothing to remove from here.")); go.IsEnabled = false; }
        w.Opened += (_, _) => { Shot.Activate(w); Shot.After(w); };   // (a window of its own: in front with the keys, Windows too)
        return w;
    }
}
