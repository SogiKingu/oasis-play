// What an emulator needs installed (install-content.ps1 on Windows):
//   PS3    packages (.pkg: PSN games, updates, DLC) through RPCS3's own installer (RPCS3 opens, Install is pressed, RPCS3 closes),
//          licenses (.rap, and .edat next to the packages) into RPCS3's exdata folder. From Games/PS3 Updates & DLC and Games/PS3.
//   Wii U  updates and DLC (folders with meta/meta.xml, title 0005000E... / 0005000C...) from Games/Wii U Updates & DLC into Cemu's storage.
//   Switch needs no install: Lichii reads them from Games/Switch Updates & DLC (the settings guard points it there).
// Done packages: Tools/installed-content.json (the same file as Windows: path from the install folder | size).
using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class Content
{
    static string R => Paths.Root;
    static string DoneFile => Path.Combine(R, "Tools", "installed-content.json");
    static string Rpcs3 => Path.Combine(Paths.Home, ".config/rpcs3");
    static string Exdata => Path.Combine(Rpcs3, "dev_hdd0/home/00000001/exdata");
    static string Mlc => Path.Combine(R, "Emulators/Cemu/mlc01");

    public record Found(List<string> Pkgs, List<string> Licenses, List<(string src, string dst, string kind, int ver, string name)> WiiU)
    {
        public int Ps3 => Pkgs.Count + Licenses.Count;
        public int Count => Ps3 + WiiU.Count;
    }

    static JsonObject Done() { try { return JsonNode.Parse(File.ReadAllText(DoneFile))!.AsObject(); } catch { return new(); } }
    static string Key(string f) => Path.GetRelativePath(R, f).Replace('/', '\\').ToLowerInvariant() + "|" + new FileInfo(f).Length;
    static IEnumerable<string> All(string dir) => Directory.EnumerateFiles(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true });
    static bool IsPkg(string f) { try { using var s = File.OpenRead(f); var b = new byte[4]; return s.Read(b, 0, 4) == 4 && b[0] == 0x7F && b[1] == 'P' && b[2] == 'K' && b[3] == 'G'; } catch { return false; } }

    /// what is new (only: "ps3", "wiiu"; from: another folder too, the one picked in the setup)
    public static Found List(string[] only, string? ps3From = null, string? wiiuFrom = null)
    {
        var f = new Found(new(), new(), new()); var done = Done();
        if (only.Contains("ps3") && File.Exists(Paths.Emu("RPCS3.AppImage")))
        {
            var dirs = new[] { Path.Combine(Paths.Games, "PS3 Updates & DLC"), Path.Combine(Paths.Games, "PS3"), ps3From }.Where(d => d != null && Directory.Exists(d)).Select(d => d!).ToList();
            var files = dirs.SelectMany(All).Distinct().ToList();
            // real packages only (they start with 7F "PKG"), not inside a game folder (a disc's PS3_GAME/.../*.pkg is the game's own data)
            f.Pkgs.AddRange(files.Where(x => x.EndsWith(".pkg", StringComparison.OrdinalIgnoreCase) && !Regex.IsMatch(x, @"/(PS3_GAME|USRDIR)/", RegexOptions.IgnoreCase) && !done.ContainsKey(Key(x)) && IsPkg(x)).OrderBy(x => x));
            // licenses: every .rap; an .edat only beside packages (game folders carry their own .edat files)
            f.Licenses.AddRange(files.Where(x => (x.EndsWith(".rap", StringComparison.OrdinalIgnoreCase) || (x.EndsWith(".edat", StringComparison.OrdinalIgnoreCase) && Directory.EnumerateFiles(Path.GetDirectoryName(x)!, "*.pkg", new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive }).Any()))
                && !File.Exists(Path.Combine(Exdata, Path.GetFileName(x)))));
        }
        if (only.Contains("wiiu") && File.Exists(Paths.Emu("Cemu.AppImage")))
            foreach (var top in new[] { Path.Combine(Paths.Games, "Wii U Updates & DLC"), wiiuFrom }.Where(d => d != null && Directory.Exists(d)))
                foreach (var d in Directory.GetDirectories(top!).SelectMany(d => Directory.GetDirectories(d).Prepend(d)))
                {
                    var m = WiiuMeta(d); if (m == null || m.Value.id[..8] is not ("0005000e" or "0005000c")) continue;   // updates and DLC only (a game goes in Games/Wii U)
                    var dst = Path.Combine(Mlc, "usr/title", m.Value.id[..8], m.Value.id[8..]); var have = WiiuMeta(dst);
                    if (have != null && have.Value.ver >= m.Value.ver) continue;
                    f.WiiU.Add((d, dst, m.Value.id.StartsWith("0005000e") ? "update" : "dlc", m.Value.ver, m.Value.name));
                }
        return f;
    }
    static (string id, int ver, string name)? WiiuMeta(string dir)
    {
        var m = Path.Combine(dir, "meta", "meta.xml"); if (!File.Exists(m)) return null; var x = File.ReadAllText(m);
        var id = Regex.Match(x, "<title_id[^>]*>([0-9A-Fa-f]{16})<").Groups[1].Value; if (id == "") return null;
        int.TryParse(Regex.Match(x, @"<title_version[^>]*>(\d+)<").Groups[1].Value, out var v);
        return (id.ToLowerInvariant(), v, Regex.Replace(Regex.Match(x, "<longname_en[^>]*>([^<]*)<").Groups[1].Value, @"\s+", " "));
    }

    /// installs what List found; say(English, Arabic) for the window; returns how many went in
    public static (int ok, int failed) Install(Found f, Action<string, string> say)
    {
        int ok = 0, failed = 0; bool newGames = false; var done = Done();
        foreach (var l in f.Licenses) try { Directory.CreateDirectory(Exdata); File.Copy(l, Path.Combine(Exdata, Path.GetFileName(l)), true); ok++; } catch { failed++; }
        int i = 0;
        foreach (var p in f.Pkgs)
        {
            i++; say($"PS3 package {i} of {f.Pkgs.Count}: {Path.GetFileName(p)}", $"حزمة PS3 رقم {i} من {f.Pkgs.Count}: {Path.GetFileNameWithoutExtension(p)}");
            if (Pkg(p)) { ok++; newGames = true; done[Key(p)] = DateTime.Now.ToString("o"); Directory.CreateDirectory(Path.GetDirectoryName(DoneFile)!); File.WriteAllText(DoneFile, done.ToJsonString(new() { WriteIndented = true })); }
            else failed++;
        }
        int j = 0;
        foreach (var w in f.WiiU)
        {
            j++; say($"Wii U {w.kind} {j} of {f.WiiU.Count}: {w.name}", $"Wii U ({(w.kind == "update" ? "تحديث" : "إضافات")}) {j} من {f.WiiU.Count}: {w.name}");
            try { foreach (var x in All(w.src)) { var t = Path.Combine(w.dst, Path.GetRelativePath(w.src, x)); Directory.CreateDirectory(Path.GetDirectoryName(t)!); File.Copy(x, t, true); } ok++; Ui.Log($"content: Wii U {w.kind} v{w.ver} {w.name}"); }
            catch (Exception x) { failed++; Ui.Log("content: Wii U " + x.Message); }
        }
        if (newGames) { say("Updating the game lists", "تحديث قوائم الألعاب"); try { GameList.Build(Ui.Log, force: true); } catch (Exception x) { Ui.Log("lists: " + x.Message); } }   // new PSN games in the list
        say($"Done: {ok} installed" + (failed > 0 ? $", {failed} failed" : ""), $"خلص: انثبت {ok}" + (failed > 0 ? $"، وما انثبت {failed}" : ""));
        return (ok, failed);
    }

    /// one package through RPCS3: it asks first ("Do you want to install this package?"), Enter presses Install, its log says when it is done
    static bool Pkg(string pkg)
    {
        var log = Path.Combine(Paths.Home, ".cache/rpcs3/RPCS3.log"); var name = Path.GetFileName(pkg);
        static string Read(string f) { try { using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); return new StreamReader(s).ReadToEnd(); } catch { return ""; } }
        var shortcuts = Shortcuts();   // RPCS3 may make menu / desktop shortcuts for a new game: Oasis Play is the one way in, so new ones go
        Keyboard.Open();
        var psi = new ProcessStartInfo(Paths.Emu("RPCS3.AppImage")) { UseShellExecute = false, ArgumentList = { "--installpkg", pkg } }; Paths.AppImageEnv(psi);
        using var p = Process.Start(psi)!; var t0 = DateTime.Now; bool okay = false; string? line = null; int asked = -1, presses = 0;
        for (int t = 0; t < 1800 && !p.HasExited; t++)
        {
            Thread.Sleep(2000);
            var text = File.Exists(log) && File.GetLastWriteTime(log) > t0 ? Read(log) : "";
            var lines = text.Split('\n');
            line = lines.LastOrDefault(l => l.Contains("Successfully installed") && l.Contains(name)) ?? lines.LastOrDefault(l => l.Contains("Successfully installed"));
            if (line != null) { okay = true; Thread.Sleep(3000); break; }
            if (lines.Any(l => Regex.IsMatch(l, @"·[EF] .*PKG"))) break;   // an error from the installer
            // the question shows once the package was read (its "PKG: Metadata" lines): Install is the window's main button, Enter presses it.
            // after a press RPCS3 writes more (the install): no more presses then (Enter in its game list would start a game)
            if (asked < 0 && text.Contains("PKG: Metadata")) asked = lines.Length;
            if (asked >= 0 && presses < 4 && lines.Length <= asked + 2) { Desktop.Focus(Installer.Tree(p.Id)); Thread.Sleep(400); Keyboard.Tap("enter"); presses++; Ui.Log($"content: Install pressed ({presses})"); }
        }
        try { if (!p.HasExited) { p.Kill(true); p.WaitForExit(10000); } } catch { }
        foreach (var s in Shortcuts().Except(shortcuts)) try { if (File.ReadAllText(s).Contains("rpcs3", StringComparison.OrdinalIgnoreCase)) File.Delete(s); } catch { }
        Ui.Log($"content: {name}: " + (okay ? line?.Trim() : "FAILED"));
        return okay;
    }
    static HashSet<string> Shortcuts()
    {
        var l = new HashSet<string>();
        foreach (var d in new[] { Path.Combine(Paths.DataHome, "applications"), Path.Combine(Paths.Home, "Desktop") })
            if (Directory.Exists(d)) foreach (var f in Directory.EnumerateFiles(d, "*.desktop", SearchOption.AllDirectories)) l.Add(f);
        return l;
    }
}
