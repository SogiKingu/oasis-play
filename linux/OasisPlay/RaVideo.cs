// RetroArch's video driver on Windows: Vulkan where this PC has it (OpenGL full screen hides the in-game menu on NVIDIA), else Direct3D 11.
// A PC without Vulkan (a virtual machine, an old card, remote desktop) got a game that quit at once, with no word. Now:
//   - every RetroArch game gets "video_driver" in its own appended settings when Vulkan is not there (WinLaunch.cs Adapter)
//   - a game that quits in under 3 s on Vulkan is started once more on d3d11, and this PC keeps d3d11 for good (Tools\retroarch-video.txt
//     and retroarch.cfg), so the settings guard, update and repair never put Vulkan back (updater\gpu-tiers.ps1 Get-RaVideoDriver reads it)
// The same facts as gpu-tiers.ps1 Test-Vulkan: the loader (System32\vulkan-1.dll) and a display driver that registers Vulkan.
// Linux: RetroArch runs on glcore there (Emulators.cs), nothing to choose.
using System.Text;
using System.Text.RegularExpressions;

namespace OasisPlay;

public static class RaVideo
{
    static bool? vulkan;
    /// this PC can draw with Vulkan (checked once per program)
    public static bool Vulkan()
    {
        if (vulkan != null) return vulkan.Value;
        vulkan = Check(); Ui.Log("RetroArch: Vulkan " + (vulkan.Value ? "here" : "not here"));
        return vulkan.Value;
    }
    static bool Check()
    {
        if (!OperatingSystem.IsWindows()) return true;
        if (Environment.GetEnvironmentVariable("OASIS_FAKE_NOVULKAN") == "1") return false;   // (a test)
        try
        {
            if (!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "vulkan-1.dll"))) return false;
            using (var cls = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                if (cls != null)
                    foreach (var sub in cls.GetSubKeyNames())
                        try { using var k = cls.OpenSubKey(sub); if (k?.GetValue("VulkanDriverName") != null || k?.GetValue("VulkanDriverNameWow") != null) return true; } catch { }
            using (var kh = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Khronos\Vulkan\Drivers"))
                if (kh != null && kh.ValueCount > 0) return true;
        }
        catch (Exception e) { Ui.Log("RetroArch: Vulkan check: " + e.Message); return true; }   // (can't tell: as before)
        return false;
    }
    static string File_(string root) => Path.Combine(root, "Tools", "retroarch-video.txt");
    /// the driver for this PC: the one kept after a failure, else Vulkan when it is here, else d3d11
    public static string Driver(string root)
    {
        try { var v = File.ReadAllText(File_(root)).Trim(); if (v is "d3d11" or "vulkan" or "glcore" or "gl" or "d3d12") return v; } catch { }
        return Vulkan() ? "vulkan" : "d3d11";
    }
    /// Vulkan failed in a game: d3d11 from now on (the mark the guard reads, and RetroArch's own settings for its window opened by hand)
    public static void KeepD3d11(string root)
    {
        try { Directory.CreateDirectory(Path.Combine(root, "Tools")); File.WriteAllText(File_(root), "d3d11"); } catch (Exception e) { Ui.Log("RetroArch: video mark: " + e.Message); }
        try
        {
            var cfg = Path.Combine(root, "Emulators", "RetroArch", "retroarch.cfg");
            if (File.Exists(cfg))
            {
                var t = File.ReadAllText(cfg);
                var n = Regex.IsMatch(t, @"(?m)^video_driver\s*=") ? Regex.Replace(t, @"(?m)^video_driver\s*=[^\r\n]*", "video_driver = \"d3d11\"") : t.TrimEnd() + "\r\nvideo_driver = \"d3d11\"\r\n";
                if (n != t) File.WriteAllText(cfg, n, new UTF8Encoding(false));
            }
        }
        catch (Exception e) { Ui.Log("RetroArch: retroarch.cfg: " + e.Message); }
    }
}
