// Where Oasis Play is on this PC: the folder picked in the setup (~/.config/oasis-play/root.txt), with Emulators, Games, BIOS, ES-DE, Tools inside,
// the same layout as Windows. A PC set up by hand before the setup existed keeps ~/Emulators and ~/ROMs.
namespace OasisPlay;

public static class Paths
{
    public static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    /// the covers' lists and the game database, downloaded and made again when they are gone (a test: OASIS_TEST_CACHE, a folder of its own)
    public static string Cache => Environment.GetEnvironmentVariable("OASIS_TEST_CACHE") is { Length: > 0 } t ? t : Path.Combine(Home, ".cache", "oasis-play");
    // the XDG folders, also when they do not exist yet (a new account: .NET then gives an empty path)
    public static string ConfigHome => Xdg("XDG_CONFIG_HOME", ".config");
    public static string DataHome => Xdg("XDG_DATA_HOME", ".local/share");
    static string Xdg(string env, string def) { var v = Environment.GetEnvironmentVariable(env); return !string.IsNullOrEmpty(v) && Path.IsPathRooted(v) ? v : Path.Combine(Home, def); }
    public static string Config => Path.Combine(ConfigHome, "oasis-play");
    /// this user's own choices that the PowerShell side keeps outside the install (profile.txt, fps-off.txt, setup-look.txt, steam-look.txt):
    /// Windows %LOCALAPPDATA%\EmuLauncher (Install-Steps.ps1, Install.ps1, make-shortcuts.ps1), Linux the config folder
    public static string UserState => OperatingSystem.IsWindows() ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EmuLauncher") : Config;
    /// Settings > "Frame counter": on unless fps-off.txt is there
    public static bool FpsOn => !File.Exists(Path.Combine(UserState, "fps-off.txt"));
    /// an emulator's program on Windows (Install.ps1 $global:OasisEmuExe): RetroArch for its cores' pages and PPSSPP; null when there is none
    public static string? EmuExe(string id)
    {
        var k = id.StartsWith("RA-") || id == "PPSSPP" ? "RetroArch" : id;
        var rel = k switch
        {
            "DuckStation" => @"Emulators\DuckStation\duckstation-qt-x64-ReleaseLTCG.exe", "PCSX2" => @"Emulators\PCSX2\pcsx2-qt.exe", "RPCS3" => @"Emulators\RPCS3\rpcs3.exe",
            "Cemu" => @"Emulators\Cemu\Cemu.exe", "Dolphin" => @"Emulators\Dolphin\Dolphin.exe", "Lichii" => @"Emulators\Lichii\lichii.exe", "xemu" => @"Emulators\xemu\xemu.exe", "Xenia" => @"Emulators\Xenia\xenia_canary.exe", "Vita3K" => @"Emulators\Vita3K\Vita3K.exe", "RetroArch" => @"Emulators\RetroArch\retroarch.exe",
            _ => null
        };
        return rel == null ? null : Path.Combine(Root, rel);
    }
    /// a folder given on the command line (library --root <dir>: the game browser on a Windows test PC, where root.txt is not used)
    public static string? RootOverride;
    public static string Root
    {
        get { if (RootOverride != null) return RootOverride; try { var r = File.ReadAllText(Path.Combine(Config, "root.txt")).Trim(); if (Directory.Exists(r)) return r; } catch { } return Own ?? Home; }
    }
    /// Linux: the Oasis Play folder this program is in (<root>/Tools/oasis-play, installed.json beside it), or null. A system with no
    /// root.txt (reset or new, the SD card or drive with Oasis Play kept) still finds its folder when the program is run from there.
    /// (Windows keeps everything in its folder, and its setup looks for <drive>\Emulation itself: Found.ps1)
    public static string? Own
    {
        get
        {
            if (!OperatingSystem.IsLinux()) return null;
            try { var d = Path.GetDirectoryName(Environment.ProcessPath); if (d != null && Path.GetFileName(d) == "Tools" && File.Exists(Path.Combine(d, "installed.json"))) return Path.GetDirectoryName(d); } catch { }
            return null;
        }
    }
    /// an emulator's AppImage: <root>/Emulators, else ~/Emulators
    public static string Emu(string file) { var a = Path.Combine(Root, "Emulators", file); return File.Exists(a) ? a : Path.Combine(Home, "Emulators", file); }
    /// Settings > Playing (emu-settings.json "_play": resume, rewind, runahead, integer, hardcore), the default when it was never set
    public static bool Play(string key, bool def, string? root = null)
    {
        try { return System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(root ?? Root, "Tools", "emu-settings.json")))?["_play"]?[key] is { } n ? (bool)n : def; }
        catch { return def; }
    }
    public static string Games => Directory.Exists(Path.Combine(Root, "Games")) ? Path.Combine(Root, "Games") : Path.Combine(Home, "ROMs");
    public static string EsDe => Path.Combine(Root, "ES-DE", "ES-DE.AppImage");
    [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "realpath", SetLastError = true)] static extern IntPtr realpath(string path, IntPtr resolved);
    [System.Runtime.InteropServices.DllImport("libc")] static extern void free(IntPtr p);
    /// the real path of a file (links followed): two paths are the same file when these match
    public static string Real(string p)
    {
        if (OperatingSystem.IsWindows())   // (no libc: a junction or link followed by .NET, the rest as it is)
            try { var fi = Directory.Exists(p) ? (FileSystemInfo)new DirectoryInfo(p) : new FileInfo(p); var t = fi.ResolveLinkTarget(true); return Path.GetFullPath(t?.FullName ?? p); } catch { return Path.GetFullPath(p); }
        try { var r = realpath(p, IntPtr.Zero); if (r == IntPtr.Zero) return Path.GetFullPath(p); var s = System.Runtime.InteropServices.Marshal.PtrToStringUTF8(r)!; free(r); return s; }
        catch { return Path.GetFullPath(p); }
    }
    /// the disk (mount) a folder is on: links followed, the deepest mount that holds it (Bazzite and Fedora Atomic: /home is /var/home,
    /// and / is a small read-only image); a folder not made yet: the nearest one above it that is there
    public static DriveInfo? Disk(string path)
    {
        try
        {
            string p = path; while (p != "" && !Directory.Exists(p)) p = Path.GetDirectoryName(p) ?? ""; if (p == "") return null;
            if (OperatingSystem.IsWindows()) { var root = Path.GetPathRoot(Real(p)); if (string.IsNullOrEmpty(root)) return null; var d = new DriveInfo(root); return d.IsReady ? d : null; }   // (a drive letter; a network share: its \\server\share)
            var real = Real(p).TrimEnd('/') + "/";
            return DriveInfo.GetDrives().Where(d => { try { return d.IsReady && d.TotalSize > 0 && real.StartsWith(d.RootDirectory.FullName.TrimEnd('/') + "/"); } catch { return false; } })
                .OrderByDescending(d => d.RootDirectory.FullName.Length).FirstOrDefault();
        }
        catch { return null; }
    }
    /// AppImages mount themselves with FUSE 2 (libfuse.so.2); a system without it (Ubuntu, some Mint and Arch installs) can still run them unpacked
    public static void AppImageEnv(System.Diagnostics.ProcessStartInfo psi)
    {
        if (!psi.FileName.EndsWith(".AppImage", StringComparison.OrdinalIgnoreCase) || HasFuse2) return;
        psi.Environment["APPIMAGE_EXTRACT_AND_RUN"] = "1";
    }
    static bool? fuse2;
    public static bool HasFuse2 => fuse2 ??= new[] { "/usr/lib", "/usr/lib64", "/usr/lib/x86_64-linux-gnu", "/lib/x86_64-linux-gnu", "/lib64" }.Any(d => File.Exists(Path.Combine(d, "libfuse.so.2"))) && File.Exists("/dev/fuse");
    public static bool HasFlatpak => new[] { "/usr/bin/flatpak", "/bin/flatpak" }.Any(File.Exists);
    /// RetroArch (flatpak): its cores and settings
    public static string RetroArchDir => Path.Combine(Home, ".var/app/org.libretro.RetroArch/config/retroarch");
}
