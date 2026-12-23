// The texture packs the player put in an emulator's folder for one game (sharper pictures, PlayStation button pictures): PS1, PS2,
// GameCube / Wii, 3DS and PSP. The game's page shows them in «المودات» as one switch, the way a Switch game's own mods are shown.
// The emulators load a game's packs all together or not at all, so there is one switch a game, not one a pack. It is kept with the game's
// own settings (game-settings.json: "textures": "off"), and the launcher turns the emulator's texture packs off for that game only
// (WinLaunch.cs, Emulators.cs, Launch.ps1). The packs' files are never moved or deleted. Windows and Linux alike.
using OasisPlay.Setup;

namespace OasisPlay;

public static class TexPacks
{
    public const string Key = "textures";
    public static bool Has(string emu, string core) => emu is "duckstation" or "pcsx2" or "dolphin" or "ppsspp" || emu == "retroarch" && core is "azahar" or "ppsspp";

    static readonly string[] Pics = { ".png", ".dds", ".jpg", ".jpeg", ".ktx", ".ktx2", ".webp", ".zim", ".bmp", ".tga" };
    static int Count(string dir)
    {
        try { return Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Count(f => Pics.Contains(Path.GetExtension(f).ToLowerInvariant())) : 0; } catch { return 0; }
    }

    /// where RetroArch's 3DS and PSP systems look for texture packs (the cores' own folders, inside RetroArch's saves)
    public static string RaDir(string core) => core == "azahar" ? Path.Combine(EmuDirs.RaSaves, "Azahar", "Azahar", "load", "textures") : Path.Combine(EmuDirs.RaSaves, "PPSSPP", "PSP", "TEXTURES");
    /// the PPSSPP program's own (picked for a game in Game files)
    static string PspDir()
    {
        if (!OperatingSystem.IsWindows()) return Path.Combine(Paths.Home, ".config", "ppsspp", "PSP", "TEXTURES");
        var e = Path.Combine(Paths.Root, "Emulators", "PPSSPP"); string ms;
        try { ms = File.ReadAllText(Path.Combine(e, "installed.txt")).Trim(); } catch { ms = Path.Combine(e, "memstick"); }
        return Path.Combine(ms, "PSP", "TEXTURES");
    }

    /// the game's packs: each folder with pictures in it, and how many
    static List<(string dir, int n)> Folders(string emu, string core, string rom)
    {
        var l = new List<(string dir, int n)>(); void Add(string d) { if (Count(d) is > 0 and var n) l.Add((d, n)); }
        if (emu == "retroarch" && core == "azahar") { if (GameScan.Id3ds(rom) is { } t) Add(Path.Combine(RaDir(core), t)); return l; }
        if (GameScan.IdOf(emu, core, rom) is not { Length: > 0 } id) return l;
        switch (emu)
        {
            case "duckstation": Add(Path.Combine(EmuDirs.Ds, "textures", id, "replacements")); break;
            case "pcsx2": Add(Path.Combine(EmuDirs.Ps2, "textures", id, "replacements")); break;
            case "ppsspp": Add(Path.Combine(PspDir(), id.Replace("-", ""))); break;
            case "retroarch": Add(Path.Combine(RaDir(core), id.Replace("-", ""))); break;
            case "dolphin":
                // as Dolphin finds them: a folder named by the game's ID (or its first three letters: every region), and every folder with
                // the ID in its gameids folder
                var top = Path.Combine(EmuDirs.DolData, "Load", "Textures"); if (!Directory.Exists(top) || id.Length < 3) break;
                foreach (var d in Directory.GetDirectories(top).Order(StringComparer.OrdinalIgnoreCase))
                {
                    var n = Path.GetFileName(d); var ids = Path.Combine(d, "gameids");
                    if (n.Equals(id, StringComparison.OrdinalIgnoreCase) || n.Equals(id[..3], StringComparison.OrdinalIgnoreCase)
                        || new[] { id, id[..3], "all" }.Any(x => File.Exists(Path.Combine(ids, x + ".txt")))) Add(d);
                }
                break;
        }
        return l;
    }

    /// the game's packs as one row of «موداتك» (nothing: the game has none)
    public static List<StoreMod> List(string emu, string core, string rom, string key)
    {
        var l = Has(emu, core) ? Folders(emu, core, rom) : new(); if (l.Count == 0) return new();
        // (Dolphin's "#Generated_…": the button pictures it makes for the player's own controller)
        static string Line(string dir, int n)
        {
            var d = Path.GetFileName(dir); if (d == "replacements") d = Path.GetFileName(Path.GetDirectoryName(dir)!);
            return d.StartsWith("#Generated_") ? Lang.Tr($"صور أزرار يدك لـ \u200E{d[11..].Replace('_', ' ')}\u200E: {n}", $"Your controller's button pictures for {d[11..].Replace('_', ' ')}: {n}")
                : Lang.Tr($"صور الحزمة: {n} (مجلد \u200E{d}\u200E)", $"The pack's pictures: {n} (folder {d})");
        }
        bool pads = l.All(x => Path.GetFileName(x.dir).StartsWith("#Generated_"));
        return new() { new StoreMod { Id = "+tex", Source = "tex", Type = "own", Pack = pads ? "pads" : "", Name = pads ? Lang.Tr("صور أزرار يدك", "Your controller's buttons") : Lang.Tr("حزمة صور", "Texture pack"),
            Summary = string.Join("\n", l.Select(x => Line(x.dir, x.n))), Installed = !GameSetting.TexturesOff(key) } };
    }
}
