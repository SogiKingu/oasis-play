// This PC on Linux: processor, graphics card, RAM, model, and the settings level they give.
// The graphics card list is the Windows one (payload Tools/GameLauncher/updater/gpu-tiers.ps1, inside the program): one list for both.
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class Hardware
{
    public static string Cpu = "", Gpu = "", Model = "";
    public static int RamGb, Cores, GpuScore = 50;
    public static bool CpuWeak;
    public static string Auto = "desktop";   // high / desktop / mid / handheld / small
    // a handheld (handhelds.json, or the firmware's "hand held" case with a battery): its name and screen; the level is the lower of
    // what its screen needs and what its chip can do (the same rule as Windows' gpu-tiers.ps1 Get-HandheldInfo):
    //   screen up to 900 lines (Steam Deck 1280x800) "small", up to 1300 "handheld" (1080p / 1200p), up to 1700 "mid", else "desktop";
    //   chip: below 35 "small" (Steam Deck, Z2 A, Z2 Go, Z1), below 55 "handheld", then the graphics card levels
    public static bool Handheld;
    public static string HandheldName = "";
    public static int ScreenW, ScreenH;
    static readonly string[] Levels = { "small", "handheld", "mid", "desktop", "high" };
    public static string ScoreLevel(int s) => s >= 180 ? "high" : s >= 110 ? "desktop" : s >= 55 ? "mid" : s >= 35 ? "handheld" : "small";
    public static string ScreenLevel(int h) => h <= 900 ? "small" : h <= 1300 ? "handheld" : h <= 1700 ? "mid" : "desktop";

    static bool scanned;
    public static void Scan()
    {
        if (scanned) return; scanned = true;   // (once per program: a view made again for a new look does not scan again)
        if (OperatingSystem.IsWindows()) ScanWindows();
        else
        {
        try { Model = (Read("/sys/class/dmi/id/product_name") + " " + Read("/sys/class/dmi/id/product_family")).Trim(); } catch { }
        // processor: /proc/cpuinfo, same clean-up as Windows ("AMD Ryzen 7 9800X3D 8-Core Processor" -> "AMD Ryzen 7 9800X3D")
        try
        {
            var info = File.ReadAllLines("/proc/cpuinfo");
            var name = info.FirstOrDefault(l => l.StartsWith("model name"))?.Split(':', 2)[1] ?? "";
            Cpu = Regex.Replace(Regex.Replace(Regex.Replace(name, @"\s+", " "), @"\((R|TM)\)", ""), @"\s*\d+-Core Processor|\s*Processor", "").Trim();
            Cores = int.TryParse(info.FirstOrDefault(l => l.StartsWith("cpu cores"))?.Split(':', 2)[1].Trim(), out var c) ? c : Environment.ProcessorCount;
        }
        catch { Cores = Environment.ProcessorCount; }
        // RAM: what the system sees is a little under the sticks (64 GB shows ~62.7): round up to an even number like the sticks
        try
        {
            var kb = long.Parse(Regex.Match(File.ReadAllText("/proc/meminfo"), @"MemTotal:\s+(\d+)").Groups[1].Value);
            var gb = kb / 1024.0 / 1024.0; RamGb = gb > 3 ? (int)Math.Ceiling(gb / 2) * 2 : (int)Math.Round(gb);
        }
        catch { }
        }
        var gpus = OperatingSystem.IsWindows() ? WinGpuNames() : GpuNames();
        // a separate card hides the one built into the processor (same as Windows)
        var sep = gpus.Where(g => !Regex.IsMatch(g, @"^AMD Radeon Graphics$|^AMD Radeon\s*\d*M?\s*Graphics$|Intel.*(UHD|Iris|HD Graphics|Arc Graphics)", RegexOptions.IgnoreCase)).ToList();
        Gpu = string.Join(" + ", sep.Count > 0 ? sep : gpus);
        GpuScore = gpus.Count == 0 ? 50 : gpus.Max(Score);
        Auto = GpuScore >= 180 ? "high" : GpuScore >= 110 ? "desktop" : GpuScore >= 55 ? "mid" : "handheld";
        // no real graphics card known (a virtual machine's display, remote desktop, a driver missing): not a sign of a weak handheld.
        // A PC like that gets the middle level; "handheld" / "small" only for a real handheld (below) or a card known to be weak
        // (the same rule as gpu-tiers.ps1 Get-ScannedProfile on Windows)
        if (gpus.Count == 0) Auto = "mid";
        var dev = OasisPlay.Handheld.Find();
        Handheld = dev != null || (!OperatingSystem.IsWindows() && Read("/sys/class/dmi/id/chassis_type") == "11" && OasisPlay.Handheld.HasBattery());   // (Windows: a known handheld by its firmware's name)
        if (Handheld)
        {
            var fakeCpu = Environment.GetEnvironmentVariable("OASIS_FAKE_CPU");
            var chip = OasisPlay.Handheld.ChipScore(fakeCpu is { Length: > 0 } ? fakeCpu : Cpu) ?? dev?.Score ?? 0;
            var score = Math.Max(Environment.GetEnvironmentVariable("OASIS_FAKE_MODEL") is { Length: > 0 } ? 0 : GpuScore, chip);   // (a test: only the fake device counts)
            (ScreenW, ScreenH) = OasisPlay.Handheld.Screen(dev); HandheldName = dev?.Name ?? "";
            Auto = Levels[Math.Min(Array.IndexOf(Levels, ScoreLevel(score)), Array.IndexOf(Levels, ScreenLevel(ScreenH)))];
            Ui.Log($"handheld: {HandheldName} {ScreenW}x{ScreenH} chip score {score} -> {Auto}");
        }
        // PS3 and Switch lean on the processor (same rule as gpu-tiers.ps1 Get-CpuInfo)
        var cm = Regex.Match(Cpu, @"Core i\d-(\d{4,5})"); var rm = Regex.Match(Cpu, @"Ryzen \d (\d)\d{3}");
        if (Cores > 0 && Cores < 6) CpuWeak = true;
        else if (Regex.IsMatch(Cpu, @"Pentium|Celeron|Atom|Core 2|\bFX-|Athlon|\bA\d+-\d")) CpuWeak = true;
        else if (cm.Success) { var n = cm.Groups[1].Value; CpuWeak = int.Parse(n.Length == 5 ? n[..2] : n[..1]) < 8; }
        else if (rm.Success) CpuWeak = int.Parse(rm.Groups[1].Value) <= 2;
        Ui.Log($"hardware: cpu={Cpu} ({Cores} cores, weak={CpuWeak}) gpu={Gpu} score={GpuScore} ram={RamGb} model={Model} -> {Auto}");
    }

    /// the level one emulator gets: "mid" is 1440p for the light ones and 1080p for the heavy ones (PS3, Switch, Wii U)
    public static string Resolve(string profile, string emuId) => profile != "mid" ? profile : emuId is "RPCS3" or "Lichii" or "Cemu" or "Xenia" ? "handheld" : "desktop";

    static string Read(string f) => File.Exists(f) ? File.ReadAllText(f).Trim() : "";

    // ---- Windows, with no CIM (it takes seconds): the registry and two system calls, the same names gpu-tiers.ps1 gets
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    static string Reg(string key, string name) { try { using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(key); return (k?.GetValue(name) as string ?? "").Trim(); } catch { return ""; } }
    static void ScanWindows()
    {
        if (!OperatingSystem.IsWindows()) return;
        Model = (Reg(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemProductName") + " " + Reg(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemFamily")).Trim();
        var name = Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString");
        Cpu = Regex.Replace(Regex.Replace(Regex.Replace(name, @"\s+", " "), @"\((R|TM)\)", ""), @"\s*\d+-Core Processor|\s*Processor|\s*CPU @.*$", "").Trim();
        Cores = PhysicalCores(); if (Cores <= 0) Cores = Environment.ProcessorCount;
        // memory: what is put in the PC (GetPhysicallyInstalledSystemMemory, 64 GB), not what Windows has left of it (about 62)
        try { RamGb = GetPhysicallyInstalledSystemMemory(out var kb) ? (int)Math.Round(kb / 1024.0 / 1024) : 0; } catch { }
        if (RamGb <= 0) try { var gb = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024.0 / 1024 / 1024; RamGb = gb > 3 ? (int)Math.Ceiling(gb / 2) * 2 : (int)Math.Round(gb); } catch { }
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetPhysicallyInstalledSystemMemory(out ulong totalKb);
    // the processor's real cores (not its threads): GetLogicalProcessorInformation, one entry per core (RelationProcessorCore = 0)
    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)] static extern bool GetLogicalProcessorInformation(IntPtr buffer, ref uint length);
    static int PhysicalCores()
    {
        try
        {
            uint len = 0; GetLogicalProcessorInformation(IntPtr.Zero, ref len); if (len == 0) return 0;
            var buf = System.Runtime.InteropServices.Marshal.AllocHGlobal((int)len);
            try
            {
                if (!GetLogicalProcessorInformation(buf, ref len)) return 0;
                int size = IntPtr.Size == 8 ? 32 : 24, n = 0;   // (ProcessorMask, Relationship, a 16-byte union)
                for (int off = 0; off + size <= len; off += size) if (System.Runtime.InteropServices.Marshal.ReadInt32(buf, off + IntPtr.Size) == 0) n++;
                return n;
            }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(buf); }
        }
        catch { return 0; }
    }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    struct DisplayDevice
    {
        public int cb;
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern bool EnumDisplayDevices(string? device, uint i, ref DisplayDevice dd, uint flags);
    /// the graphics cards in this PC (each display adapter Windows shows; its names as the driver gives them), else the display class in
    /// the registry (that one also keeps a card taken out)
    static List<string> WinGpuNames()
    {
        var l = new List<string>();
        if (!OperatingSystem.IsWindows()) return l;
        try
        {
            var dd = new DisplayDevice { cb = System.Runtime.InteropServices.Marshal.SizeOf<DisplayDevice>() };
            for (uint i = 0; i < 32 && EnumDisplayDevices(null, i, ref dd, 0); i++) { if (dd.DeviceString?.Trim() is { Length: > 0 } n) l.Add(n); dd.cb = System.Runtime.InteropServices.Marshal.SizeOf<DisplayDevice>(); }
        }
        catch { }
        if (l.Count == 0) try
        {
            using var cls = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            foreach (var sub in cls?.GetSubKeyNames().Where(n => Regex.IsMatch(n, @"^\d{4}$")) ?? Enumerable.Empty<string>())
            {
                using var k = cls!.OpenSubKey(sub); if (k?.GetValue("DriverDesc") is string d && d.Trim() != "") l.Add(d.Trim());
            }
        }
        catch { }
        return l.Select(Clean).Where(n => n != "" && !Regex.IsMatch(n, "llvmpipe|SVGA|VMware|VirtualBox|virgl|QXL|Basic|Virtual|Microsoft|Parsec|Remote|Indirect|Meta", RegexOptions.IgnoreCase)).Distinct().ToList();
    }

    // the graphics cards' names: Vulkan first (the real product name), then OpenGL, then the PCI list
    static List<string> GpuNames()
    {
        var l = new List<string>();
        var vk = Run("vulkaninfo", "--summary");
        foreach (Match m in Regex.Matches(vk, @"deviceType\s*=\s*(\S+)\s*\r?\n.*?deviceName\s*=\s*(.+)", RegexOptions.Singleline | RegexOptions.IgnoreCase))
            if (!m.Groups[1].Value.Contains("CPU")) l.Add(m.Groups[2].Value.Split('\n')[0]);
        if (l.Count == 0) { var gl = Regex.Match(Run("glxinfo", "-B"), @"OpenGL renderer string:\s*(.+)"); if (gl.Success) l.Add(gl.Groups[1].Value); }
        if (l.Count == 0)
            foreach (var line in Run("lspci", "-mm").Split('\n'))
                if (Regex.IsMatch(line, "VGA compatible|3D controller|Display controller"))
                {   // 01:00.0 "VGA compatible controller" "NVIDIA Corporation" "AD103 [GeForce RTX 4080]" ...: the name in brackets
                    var p = line.Split('"'); if (p.Length < 6) continue;
                    var br = Regex.Match(p[5], @"\[([^\]]+)\]"); l.Add(p[3].Split(' ')[0] + " " + (br.Success ? br.Groups[1].Value : p[5]));
                }
        return l.Select(Clean).Where(n => n != "" && !Regex.IsMatch(n, "llvmpipe|SVGA|VMware|VirtualBox|virgl|QXL|Basic|Virtual|Microsoft", RegexOptions.IgnoreCase)).Distinct().ToList();
    }
    static string Clean(string n) => Regex.Replace(Regex.Replace(Regex.Replace(n, @"\((R|TM)\)", ""), @"\s*\((RADV|LLVM|NAVI|radeonsi|DRM)[^)]*\)|/PCIe/SSE2", "", RegexOptions.IgnoreCase), @"\s+", " ").Trim();

    static int Score(string n)
    {
        int? s = null;
        foreach (var (rx, v) in Table) if (Regex.IsMatch(n, rx, RegexOptions.IgnoreCase)) { s = v; break; }
        s ??= Regex.IsMatch(n, "NVIDIA|RTX|GTX") ? 100 : Regex.IsMatch(n, "Radeon RX|Arc A|Arc B") ? 90 : 20;   // a card the list does not know yet
        if (Regex.IsMatch(n, "Laptop|Mobile|Max-Q")) s = (int)(s * 0.7);
        return s.Value;
    }
    static List<(string, int)>? table;
    static List<(string, int)> Table => table ??= LoadTable();
    static List<(string, int)> LoadTable()
    {
        try
        {
            using var r = new StreamReader(Avalonia.Platform.AssetLoader.Open(new Uri("avares://oasis-play/Setup/gpu-tiers.ps1")));
            var t = r.ReadToEnd(); t = t[t.IndexOf("$script:GpuTable", StringComparison.Ordinal)..t.IndexOf("function Get-GpuInfo", StringComparison.Ordinal)];
            return Regex.Matches(t, @"@\('([^']*)',\s*(\d+)\)").Select(m => (m.Groups[1].Value, int.Parse(m.Groups[2].Value))).ToList();
        }
        catch (Exception e) { Ui.Log("gpu table: " + e.Message); return new(); }
    }

    public static string Run(string exe, string args, int ms = 8000)
    {
        try
        {
            var p = Process.Start(new ProcessStartInfo(exe, args) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false });
            if (p == null) return "";
            var o = p.StandardOutput.ReadToEndAsync(); if (!p.WaitForExit(ms)) { try { p.Kill(); } catch { } }
            return o.Wait(1000) ? o.Result : "";
        }
        catch { return ""; }
    }
}
