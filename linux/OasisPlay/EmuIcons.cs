// The emulators' own icons (Settings > Systems and emulators shows each beside its system's logo), taken from what this PC installed,
// never shipped in the repo (we have no rights to their logos):
//   Windows: the biggest icon inside the emulator's program (its RT_GROUP_ICON resource; the 256 px one is a PNG, else a bitmap read
//            through an .ico made in memory), read as data (LoadLibraryEx as a data file: nothing of it runs)
//   Linux:   a picture in its folder, else the icon its desktop entry put in the icon folders (an AppImage integrated by AppImageLauncher,
//            a Flatpak's exported icons, the system's); an AppImage itself is never opened (that would run it)
// Kept as PNG in the user's state folder (emu-icons/<name>.png), made again when the program is newer. None found: null (a plain mark).
using System.Runtime.InteropServices;
using Avalonia.Media.Imaging;

namespace OasisPlay;

public static class EmuIcons
{
    /// (OASIS_EMU_ICONS: another folder for them, a test that must not write into the PC's own state)
    static string Cache => Environment.GetEnvironmentVariable("OASIS_EMU_ICONS") is { Length: > 0 } t ? t : Path.Combine(Paths.UserState, "emu-icons");
    static readonly Dictionary<string, Bitmap?> kept = new();
    /// the programs' names in their folders (as Update-Emulators.ps1 / EmuStage.cs)
    static readonly Dictionary<string, string> Exes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DuckStation"] = "duckstation-qt-x64-ReleaseLTCG.exe", ["PCSX2"] = "pcsx2-qt.exe", ["RPCS3"] = "rpcs3.exe", ["Cemu"] = "Cemu.exe", ["Lichii"] = "lichii.exe",
        ["Fritchii"] = "fritchii.exe", ["PPSSPP"] = "PPSSPPWindows64.exe", ["melonDS"] = "melonDS.exe", ["Flycast"] = "flycast.exe", ["Dolphin"] = "Dolphin.exe", ["xemu"] = "xemu.exe", ["Xenia"] = "xenia_canary.exe", ["Vita3K"] = "Vita3K.exe", ["RetroArch"] = "retroarch.exe",
    };
    /// a catalog id (DuckStation, RA-snes ...) to the emulator's name
    public static string NameOf(string id) => id.StartsWith("RA-") ? "RetroArch" : id;
    /// what runs a catalog entry's systems: RetroArch for its own entries (RA-...) and for one whose systems play through a RetroArch core
    /// ("cores": PSP runs on PPSSPP's core on both systems; the PPSSPP program itself is only a game's own pick in Game files), else the
    /// emulator itself (Lichii, PCSX2 ...)
    public static string Runner(System.Text.Json.Nodes.JsonNode e)
    {
        var id = (string?)e["id"] ?? "";
        return id.StartsWith("RA-") || e["cores"] is System.Text.Json.Nodes.JsonArray { Count: > 0 } ? "RetroArch" : id;
    }
    /// the line under a system in Settings: the catalog's name, and "RetroArch (PPSSPP)" for an entry run through a core (as the NES / SNES
    /// rows read, and as Game files names it)
    public static string RunnerName(System.Text.Json.Nodes.JsonNode e, string name)
    {
        var id = (string?)e["id"] ?? "";
        return Runner(e) == "RetroArch" && !id.StartsWith("RA-") && !name.StartsWith("RetroArch") ? $"RetroArch ({name})" : name;
    }
    /// the icon of what runs a catalog entry's systems (Runner); the emulator's own program when that one has none (RetroArch missing
    /// but the program there); null: neither is on this PC
    public static Bitmap? For(System.Text.Json.Nodes.JsonNode e)
    {
        var run = Runner(e); var id = (string?)e["id"] ?? "";
        return Get(run) ?? (NameOf(id) != run ? Get(id) : null);
    }

    /// the icon of an emulator (its name or catalog id), or null
    public static Bitmap? Get(string id)
    {
        var name = NameOf(id);
        if (kept.TryGetValue(name, out var b)) return b;
        try { b = Load(name); } catch (Exception e) { Ui.Log($"emulator icon {name}: {e.Message}"); b = null; }
        return kept[name] = b;
    }

    static Bitmap? Load(string name)
    {
        var src = OperatingSystem.IsWindows() ? WinExe(name) : LinuxPicture(name);
        if (src == null) return null;
        var png = Path.Combine(Cache, name + ".png");
        if (File.Exists(png) && File.GetLastWriteTimeUtc(png) >= File.GetLastWriteTimeUtc(src)) return new Bitmap(png);
        Bitmap? bmp = OperatingSystem.IsWindows() ? FromExe(src) : new Bitmap(src);
        if (bmp == null) return null;
        try { Directory.CreateDirectory(Cache); bmp.Save(png); } catch (Exception e) { Ui.Log("emulator icon cache: " + e.Message); }
        return bmp;
    }

    // ---------------- Windows
    static string? WinExe(string name)
    {
        var dir = Path.Combine(Paths.Root, "Emulators", name); if (!Directory.Exists(dir)) return null;
        if (Exes.TryGetValue(name, out var exe) && File.Exists(Path.Combine(dir, exe))) return Path.Combine(dir, exe);
        // (another build's name: the biggest program in its folder whose name has the emulator's)
        return Directory.EnumerateFiles(dir, "*.exe").Where(f => Path.GetFileNameWithoutExtension(f).Contains(name, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault();
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryExW(string file, IntPtr h, uint flags);
    [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr h);
    [DllImport("kernel32.dll")] static extern IntPtr FindResourceW(IntPtr h, IntPtr name, IntPtr type);
    [DllImport("kernel32.dll")] static extern IntPtr LoadResource(IntPtr h, IntPtr res);
    [DllImport("kernel32.dll")] static extern IntPtr LockResource(IntPtr data);
    [DllImport("kernel32.dll")] static extern uint SizeofResource(IntPtr h, IntPtr res);
    delegate bool EnumResNameProc(IntPtr h, IntPtr type, IntPtr name, IntPtr param);
    [DllImport("kernel32.dll")] static extern bool EnumResourceNamesW(IntPtr h, IntPtr type, EnumResNameProc cb, IntPtr param);
    const uint AsData = 0x2 | 0x20;   // LOAD_LIBRARY_AS_DATAFILE | LOAD_LIBRARY_AS_IMAGE_RESOURCE
    static readonly IntPtr RtIcon = 3, RtGroup = 14;

    static byte[]? Res(IntPtr mod, IntPtr name, IntPtr type)
    {
        var r = FindResourceW(mod, name, type); if (r == IntPtr.Zero) return null;
        var h = LoadResource(mod, r); var p = LockResource(h); int n = (int)SizeofResource(mod, r); if (p == IntPtr.Zero || n <= 0) return null;
        var a = new byte[n]; Marshal.Copy(p, a, 0, n); return a;
    }
    /// the program's first icon group, its biggest picture (256 px PNG when there is one)
    static Bitmap? FromExe(string exe)
    {
        var mod = LoadLibraryExW(exe, IntPtr.Zero, AsData); if (mod == IntPtr.Zero) return null;
        try
        {
            IntPtr first = IntPtr.Zero; bool any = false;
            EnumResourceNamesW(mod, RtGroup, (_, _, name, _) => { first = name; any = true; return false; }, IntPtr.Zero);
            if (!any) return null;
            var grp = Res(mod, first, RtGroup); if (grp == null || grp.Length < 6) return null;
            int count = BitConverter.ToUInt16(grp, 4), best = -1, bestW = 0, bestBits = 0;
            for (int i = 0; i < count && 6 + i * 14 + 14 <= grp.Length; i++)
            {
                int o = 6 + i * 14, w = grp[o] == 0 ? 256 : grp[o], bits = BitConverter.ToUInt16(grp, o + 6);
                if (w > bestW || (w == bestW && bits > bestBits)) { best = i; bestW = w; bestBits = bits; }
            }
            if (best < 0) return null;
            int bo = 6 + best * 14; ushort id = BitConverter.ToUInt16(grp, bo + 12);
            var data = Res(mod, (IntPtr)id, RtIcon); if (data == null) return null;
            if (data.Length > 8 && data[0] == 0x89 && data[1] == (byte)'P') return new Bitmap(new MemoryStream(data));
            // a bitmap: one picture in an .ico of its own, read by the picture reader
            var ico = new MemoryStream(); var wr = new BinaryWriter(ico);
            wr.Write((ushort)0); wr.Write((ushort)1); wr.Write((ushort)1);
            wr.Write(grp, bo, 8); wr.Write((uint)data.Length); wr.Write((uint)22); wr.Write(data); wr.Flush(); ico.Position = 0;
            return new Bitmap(ico);
        }
        finally { FreeLibrary(mod); }
    }

    // ---------------- Linux
    static string? LinuxPicture(string name)
    {
        // a picture in the emulator's own folder (some come unpacked)
        var dir = Path.Combine(Paths.Root, "Emulators", name);
        if (Directory.Exists(dir))
            if (Directory.EnumerateFiles(dir, "*.png", SearchOption.TopDirectoryOnly).Where(f => Path.GetFileName(f).Contains(name, StringComparison.OrdinalIgnoreCase) || Path.GetFileName(f).Contains("icon", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault() is { } own) return own;
        // the icon folders: the biggest size first
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var roots = new[] { Path.Combine(home, ".local/share/icons/hicolor"), Path.Combine(home, ".local/share/flatpak/exports/share/icons/hicolor"), "/var/lib/flatpak/exports/share/icons/hicolor", "/usr/share/icons/hicolor" };
        var key = name.ToLowerInvariant();
        foreach (var size in new[] { "512x512", "256x256", "128x128", "96x96", "64x64", "48x48" })
            foreach (var r in roots)
            {
                var d = Path.Combine(r, size, "apps"); if (!Directory.Exists(d)) continue;
                try { if (Directory.EnumerateFiles(d, "*.png").FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).ToLowerInvariant().Contains(key)) is { } f) return f; } catch { }
            }
        try { if (Directory.Exists("/usr/share/pixmaps") && Directory.EnumerateFiles("/usr/share/pixmaps", "*.png").FirstOrDefault(f => Path.GetFileName(f).ToLowerInvariant().Contains(key)) is { } p) return p; } catch { }
        return null;
    }
}
