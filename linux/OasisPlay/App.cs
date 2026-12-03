using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Themes.Fluent;

namespace OasisPlay;

public class App : Application
{
    public static string[] Args = Array.Empty<string>();
    public override void Initialize() { Styles.Add(new FluentTheme()); RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark; }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
        {
            var mode = Args.FirstOrDefault() ?? "menu-demo";
            bool tile = mode == "launch" && Args.SkipWhile(a => a != "--emu").Skip(1).FirstOrDefault() == "players";
            if (tile) mode = "who";   // the "Switch player" tile in ES-DE (Players.SyncTile)
            if (mode == "launch")
            {
                // a game: no window of our own until the menu opens; ends when the game closes
                string Arg(string n) => Args.SkipWhile(a => a != n).Skip(1).FirstOrDefault() ?? "";
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                string emu = Arg("--emu"), core = Arg("--core"), rom = Arg("--rom");
                // a row of ES-DE's "ألعاب جماعية" list (GameList.MultiplayerList): a game's .mp file says its emulator, core and file; a title row starts nothing
                bool title = false;
                if (emu == "mp")
                {
                    var row = ""; try { row = File.ReadAllText(rom).Trim(); } catch { }
                    var m = System.Text.RegularExpressions.Regex.Match(row, @"^([^|]+)\|([^|]*)\|(.+)$");
                    if (!m.Success) { title = true; Ui.Log("multiplayer list: title row " + Path.GetFileName(rom)); }
                    else { emu = m.Groups[1].Value; core = m.Groups[2].Value; rom = m.Groups[3].Value; Ui.Log("multiplayer list: " + rom); }
                }
                if (title) Avalonia.Threading.Dispatcher.UIThread.Post(() => d.Shutdown());   // (once the app runs: a shutdown before that throws)
                else new GameSession(d, emu, core, rom).Start();
            }
            else if (mode == "who")   // "Who are you?" (Settings > Players, every player with their own saves): before ES-DE opens
            {
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var err = Pads.Init(); Ui.Log("who: SDL " + (err ?? "ok")); Prompts.Set = Pads.PromptSet(Pads.List.FirstOrDefault());
                Pickers.PickWho(_ => { Pads.Shutdown(); if (tile) Players.RestartEsDeLater(); d.Shutdown(); });   // (the tile: ES-DE again with the new player's lists)
            }
            else if (mode == "settings" && !Args.Contains("--shot") && !Args.Contains("--walk") && !Setup.SetupWindow.TakeUnlock() && Players.Load().list.Where(p => p.where != "online" && Players.Kind(p) == "admin" && p.code != "").ToList() is { Count: > 0 } admins)
            {
                // Settings open with an admin's code (Settings > Players; with a child's account every grown-up has one): asked first; Cancel closes
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var pw = Setup.PlayersPage.AskCode(admins, () => { var sw = new Setup.SetupWindow(); d.MainWindow = sw; d.ShutdownMode = ShutdownMode.OnMainWindowClose; sw.Show(); }, () => d.Shutdown());
                pw.Show();
            }
            else if (mode is "setup" or "settings") d.MainWindow = new Setup.SetupWindow();   // the setup window (same pages as Windows)
            else if (mode == "whatsnew")   // after an update (whatsnew --from 0.8 --to 0.9: to check the look)
            {
                string Arg(string n) => Args.SkipWhile(a => a != n).Skip(1).FirstOrDefault() ?? "";
                string from = Arg("--from"), to = Arg("--to");
                if (from == "") { try { var f = File.ReadAllText(Setup.SelfUpdate.FlagFile).Trim().Split('|'); from = f[0]; to = f.Length > 1 ? f[1] : ""; File.Delete(Setup.SelfUpdate.FlagFile); } catch { } }
                var news = Setup.SelfUpdate.News(from, to);
                if (news.Count > 0) d.MainWindow = new Setup.WhatsNewWindow(news); else d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                if (news.Count == 0) Avalonia.Threading.Dispatcher.UIThread.Post(() => d.Shutdown());
            }
            else d.MainWindow = MenuWindow.Demo();   // the in-game menu with this PC's controllers, to try it
        }
        base.OnFrameworkInitializationCompleted();
    }
}

public static class Ui
{
    // the one font of Oasis Play (IBM Plex Sans Arabic), inside the program
    public static readonly FontFamily Font = new("avares://oasis-play/Assets/fonts#IBM Plex Sans Arabic");
    public static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    public static string AssetDir => Path.Combine(AppContext.BaseDirectory, "Assets");
    // oasis-log.txt next to the program: what happened (buttons, keys, why a window closed, errors)
    public static void Log(string s) { try { File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "oasis-log.txt"), $"{DateTime.Now:HH:mm:ss.fff}  {s}\n"); } catch { } }
}

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        App.Args = args;
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Ui.Log("CRASH " + e.ExceptionObject);
        Ui.Log("start " + string.Join(' ', args));
        if (args.FirstOrDefault() == "play")
        {
            // the "Oasis Play" icon: our settings back in every emulator, then ES-DE with its data in <root>/ES-DE/ES-DE (like Windows), locked (kiosk: just play)
            // a new Oasis Play (downloaded in the background last time) goes in first, and starts again as itself
            if (Setup.SelfUpdate.Install())
            {
                var again = new System.Diagnostics.ProcessStartInfo(Path.Combine(Paths.Root, "Tools", "oasis-play")) { UseShellExecute = false };
                foreach (var a in args) again.ArgumentList.Add(a);
                System.Diagnostics.Process.Start(again); return 0;
            }
            // after an update: what is new, once (any button closes it)
            try { Setup.EmuUpdate.Install(); } catch (Exception e) { Ui.Log("emulators: " + e.Message); }   // new emulator versions downloaded last time
            // the newer saves from the backup folder or the cloud (another PC played), before the games open (at most a minute: no internet, it goes on)
            try { System.Threading.Tasks.Task.Run(Setup.SaveBackup.Start).Wait(TimeSpan.FromSeconds(60)); } catch (Exception e) { Ui.Log("saves: " + e.Message); }
            if (File.Exists(Setup.SelfUpdate.FlagFile)) try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "whatsnew" } })!.WaitForExit(); } catch (Exception e) { Ui.Log("what's new: " + e.Message); }
            Handheld.BeforeEsDe();   // a handheld with a screen or TV plugged in: the picture there (before "Who are you?" and ES-DE); ES-DE's text larger on the device's own screen (Settings > Playing)
            Guard.Run();
            try { Setup.GameList.Build(Ui.Log); } catch (Exception e) { Ui.Log("game lists: " + e.Message); }   // new games: in the list with clean names
            try { Setup.Media.Copies(); } catch (Exception e) { Ui.Log("copies: " + e.Message); }   // new translated / modded copies: hidden (the launcher asks which version)
            try { Setup.GameList.Labels(Ui.Log); } catch (Exception e) { Ui.Log("labels: " + e.Message); }
            try { Setup.GameList.EsLanguage(); } catch (Exception e) { Ui.Log("language: " + e.Message); }   // ES-DE in this PC's language (changed in Settings)   // and the game's cover says "مترجمة" / "معدّلة"
            // cheats: a new game gets its cheat list, and once a week the newest lists from each emulator's source (in the background, like Windows)
            try { var bg = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "cheats", "--auto" } }; System.Diagnostics.Process.Start(bg); } catch (Exception e) { Ui.Log("cheats: " + e.Message); }
            // who plays (Settings > Players, "every player has their own saves" on): their saves in every game until Oasis Play opens again
            Players.SyncTile();   // and the "Switch player" tile in ES-DE while accounts are on
            try { if (Players.AccountsOn()) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { "who" } })!.WaitForExit(); } catch (Exception e) { Ui.Log("who: " + e.Message); }
            try { Players.SwapLists(Players.ListsWanted()); } catch (Exception e) { Ui.Log("lists: " + e.Message); }   // their own favorites and last played in ES-DE
            var psi = new System.Diagnostics.ProcessStartInfo(Paths.EsDe) { UseShellExecute = false };
            foreach (var a in new[] { "--home", Path.Combine(Paths.Root, "ES-DE"), "--force-kiosk" }.Concat(args.Skip(1))) psi.ArgumentList.Add(a);
            Paths.AppImageEnv(psi); System.Diagnostics.Process.Start(psi); return 0;
        }
        if (args.FirstOrDefault() == "esde-restart")   // oasis-play esde-restart --wait <pid>: after "Switch player", ES-DE again with the new player's lists (Players.RestartEsDe)
        {
            int.TryParse(args.SkipWhile(a => a != "--wait").Skip(1).FirstOrDefault(), out var wp); Players.RestartEsDe(wp); return 0;
        }
        if (args.FirstOrDefault() == "saves")   // oasis-play saves --upload [since] | --start: the saves to / from the backup folder or the cloud
        {
            if (args.Contains("--start")) Setup.SaveBackup.Start();
            else { DateTime? since = args.Length > 2 && DateTime.TryParse(args[2], null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t : null; Setup.SaveBackup.Backup(since); }
            return 0;
        }
        if (args.FirstOrDefault() == "cheats")   // oasis-play cheats [--online]: the games scanned and their cheat lists made (--online: the newest lists first)
        {
            if (args.Contains("--auto"))   // when Oasis Play opens, in the background: cheat lists for new games (weekly: newest lists), saves to the backup folder
            {
                try { Setup.CheatUpdate.Run(false, true); } catch (Exception e) { Ui.Log("cheats: " + e.Message); }
                try { Setup.SaveBackup.Backup(); } catch (Exception e) { Ui.Log("saves: " + e.Message); }
                try { Setup.SelfUpdate.Check(); } catch (Exception e) { Ui.Log("update: " + e.Message); }   // a new Oasis Play: downloaded now, in next time
                try { Setup.EmuUpdate.Check(); } catch (Exception e) { Ui.Log("emulators: " + e.Message); }   // new emulator versions: the same
                return 0;
            }
            Setup.CheatUpdate.Run(args.Contains("--online"), false, (en, ar) => Console.WriteLine(en));
            foreach (var e in new[] { "pcsx2", "duckstation", "retroarch", "dolphin", "cemu", "lichii" }) { var f = Path.Combine(Setup.Cheats.MenuDir, e + ".json"); if (File.Exists(f)) Console.WriteLine($"{e}: {System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(f))!.AsObject().Count} games"); }
            return 0;
        }
        if (args.FirstOrDefault() == "content")   // oasis-play content [ps3] [wiiu] [--list]: PS3 packages and Wii U updates / DLC from the Games folders
        {
            var only = args.Skip(1).Where(a => a is "ps3" or "wiiu").DefaultIfEmpty("ps3").ToArray(); if (only.Length == 1 && args.Length == 1) only = new[] { "ps3", "wiiu" };
            var f = Setup.Content.List(only);
            Console.WriteLine($"ps3: {f.Pkgs.Count} packages, {f.Licenses.Count} licenses; wiiu: {f.WiiU.Count}");
            if (!args.Contains("--list")) Setup.Content.Install(f, (en, ar) => { Console.WriteLine(en); Ui.Log("content: " + en); });
            return 0;
        }
        if (args.FirstOrDefault() == "backup") return Setup.Backup.Cli(args);   // oasis-play backup --make <zip> | --read <zip> | --restore <zip> (Settings > Backup; ES-DE closed to restore)
        if (args.FirstOrDefault() == "lists")   // oasis-play lists [--info]: the game lists again (new games), --info also the game info and pictures (ES-DE closed)
        {
            void Say(string m) { Console.WriteLine(m); Ui.Log(m); }
            Setup.GameList.Build(Say, force: true);
            if (args.Contains("--info")) { Setup.GameList.Info(Say); Setup.GameList.Build(Say, force: true); Setup.Media.Covers(Say); }
            Setup.Media.Copies(Say); Setup.GameList.Labels(Say); return 0;
        }
        if (args.FirstOrDefault() == "update-emu" && args.Length > 1)   // oasis-play update-emu <DuckStation|PCSX2|RPCS3|Cemu|Lichii|Dolphin|RetroArch>: the Settings "update" button
        {
            var (ok, msg) = Setup.EmuUpdate.UpdateNow(args[1], args[1]); Console.WriteLine((ok ? "ok: " : "failed: ") + msg); return ok ? 0 : 1;
        }
        if (args.FirstOrDefault() == "gamescan" && args.Length > 1)   // oasis-play gamescan <folder>: what the setup reads in a games folder (Setup/GameDetect.cs)
        {
            var r = Setup.GameDetect.Scan(args[1]);
            foreach (var f in r.Folders) Console.WriteLine($"{f.Name,-40} {f.System ?? "",-10} {f.How,-6} {f.Games}");
            foreach (var l in r.Loose) Console.WriteLine($"  loose: {l.Name,-36} {l.System ?? "?",-14} ({l.Paths.Count}) from {Path.GetFileName(l.From)}");
            return 0;
        }
        if (args.FirstOrDefault() == "vpad") return VPad.Run(args);   // test: a virtual pad
        if (args.FirstOrDefault() == "steam")   // oasis-play steam [--remove] [--test <steam folder>]: Oasis Play in (or out of) the Steam library
        {
            var me = Environment.ProcessPath!; var ic = Path.Combine(Path.GetDirectoryName(me)!, "icons");
            Console.WriteLine(Setup.SteamShortcut.Add(me, Path.Combine(ic, "oasis-play.png"), Path.Combine(ic, "steam"), args.Contains("--remove"), args.SkipWhile(a => a != "--test").Skip(1).FirstOrDefault()));
            return 0;
        }
        if (args.FirstOrDefault() == "pads")
        {
            // text check of the controllers (works without a screen)
            var err = Pads.Init(); if (err != null) { Console.WriteLine("SDL: " + err); return 1; }
            foreach (var p in Pads.List) Console.WriteLine($"{p.Name}  {p.Vendor:X4}:{p.Product:X4}  kind={Pads.Kind(p)} menu={Pads.MenuMode(p)} buttons={Pads.PromptSet(p)} slot=SDL-{p.SdlSlot} guid={p.Guid}");
            if (Pads.List.Count == 0) Console.WriteLine("no controllers");
            Pads.Shutdown(); return 0;
        }
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace()
            .With(new FontManagerOptions { DefaultFamilyName = "avares://oasis-play/Assets/fonts#IBM Plex Sans Arabic" })   // our own font, also on a system with no fonts of its own
            .StartWithClassicDesktopLifetime(args);
        return 0;
    }
}
