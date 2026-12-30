// A handheld's game with a friend in RetroArch, each on their own PC (PSP: PspPlay.cs; DS: DsPlay.cs), Windows and Linux the same: RetroArch as for
// every game of that system, started this one time with a few lines and files of ours after the player's own, which are copied and not touched.
using System.Text.RegularExpressions;

namespace OasisPlay;

public abstract record RaRoom(bool Host, int Port, int Buffer, string Out) : FriendRoom(Host, Port, Buffer, Out)
{
    public override string Emu => "retroarch";
    /// the core's folder of settings in RetroArch, and what is set in them for this start
    protected abstract string Core { get; }
    protected abstract Dictionary<string, string> Set { get; }
    /// the player's own settings of the core under them; else only Set, and all the rest as the core has it
    protected virtual bool Mine => true;
    /// more lines of RetroArch's own settings, and the files they need
    protected abstract List<string> Own(string rom, string nick);
    protected virtual string Named(string nick) => nick;
    /// the core's file when it is one of ours (null: the player's own), and the game, as the last of RetroArch's arguments
    public virtual string? CorePath() => null;
    public virtual List<string> Content(string rom) => new() { rom };
    /// it runs in the RetroArch that was fetched for playing together (OnlineKit.Ps2Exe), not in the player's own; then all its arguments (cfg: more lines)
    public virtual bool Kit => false;
    public virtual string[] Start(string cfg) => Array.Empty<string>();
    /// before RetroArch's other arguments
    public override List<string> Args(string rom, string nick) => new();
    public override Dictionary<string, string> Env(string rom) => new();
    public override void Done(string rom) { try { File.WriteAllText(Out + ".gone", ""); } catch (Exception e) { Log(e.Message); } Saved(rom, Saves(rom)); }
    /// the files this game saves in
    protected virtual IEnumerable<string> Saves(string rom) => FilesIn(Setup.EmuDirs.RaSavesOf(Core)).Where(f => Path.GetFileNameWithoutExtension(f) == Path.GetFileNameWithoutExtension(rom));
    /// the files for this start, and RetroArch's lines after all the others
    public override List<string> Lines(string rom, string nick)
    {
        var l = Own(rom, nick); Directory.CreateDirectory(Dir);
        l.InsertRange(0, Options(Core, rom, Set, Path.Combine(Dir, "options.opt"), Mine).Concat(new[]
        {
            "config_save_on_exit = \"false\"", "savestate_auto_save = \"false\"", "savestate_auto_load = \"false\"",
            "apply_cheats_after_load = \"false\"", "rewind_enable = \"false\"", "pause_nonactive = \"false\"", $"netplay_nickname = \"{Named(nick).Replace("\"", "").Replace("\\", "")}\"",
        }));
        return l;
    }
    /// the player's settings of a core (its folder's name in RetroArch) with these on top, in a file for this start only, and RetroArch's lines for it
    public static string[] Options(string core, string rom, Dictionary<string, string> set, string file, bool mine = true)
    {
        var own = Path.Combine(Setup.EmuDirs.Ra, "config", core); var opt = new SortedDictionary<string, string>(StringComparer.Ordinal);
        // (as RetroArch chooses: the game's own options, else the core's)
        if (mine) foreach (var f in new[] { Path.GetFileNameWithoutExtension(rom), core }.Select(n => Path.Combine(own, n + ".opt")))
            if (File.Exists(f)) { foreach (Match m in Regex.Matches(File.ReadAllText(f), @"(?m)^\s*(\w+)\s*=\s*""([^""\r\n]*)""")) opt[m.Groups[1].Value] = m.Groups[2].Value; break; }
        foreach (var (k, x) in set) opt[k] = x;
        File.WriteAllText(file, string.Concat(opt.Select(x => $"{x.Key} = \"{x.Value}\"\n")));
        return new[] { "global_core_options = \"true\"", "game_specific_options = \"false\"", $"core_options_path = \"{file.Replace("\\", "/")}\"" };
    }
    /// is this in the core's file (a core too old for it)
    public static bool Has(string core, ReadOnlySpan<byte> want)
    {
        using var f = File.OpenRead(Path.Combine(Setup.EmuDirs.Ra, "cores", core + "_libretro" + (OperatingSystem.IsWindows() ? ".dll" : ".so"))); var b = new byte[1 << 20]; int keep = 0;
        for (int n; (n = f.Read(b, keep, b.Length - keep)) > 0;) { var s = b.AsSpan(0, keep + n); if (s.IndexOf(want) >= 0) return true; keep = Math.Min(want.Length, s.Length); s[^keep..].CopyTo(b); }
        return false;
    }
}
