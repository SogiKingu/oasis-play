// A wireless controller nobody used for a while turns off by itself (its battery), as Steam does: Settings > Controller, 10 minutes unless
// the player picked another time or never (<root>/Tools/pad-idle.txt, the same file and rules as in a game on Windows: GameLauncher\src\Pads.cs
// IdlePads). Half a minute before, a notice: any button, stick or the touchpad keeps it on.
// Bluetooth only: a pad on a cable or charging stays on, and a USB receiver (dongle) has nothing to end the connection with.
// Windows: the Bluetooth driver ends the connection (no admin rights); only the older kind of Bluetooth (PlayStation, Switch, most others):
// an Xbox pad's is the low energy kind, which that call does not end, and it turns off by itself anyway. Linux: BlueZ, both kinds.
// Not in Steam's Game Mode or on a Steam Deck: Steam does it there.
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace OasisPlay;

static class IdlePads
{
    public const int Default = 10;
    public static readonly int[] Choices = { 0, 10, 15, 30, 60 };
    const int WarnSecs = 30;
    static string File_ => Path.Combine(Paths.Root, "Tools", "pad-idle.txt");
    public static int Saved { get { try { return int.TryParse(File.ReadAllText(File_).Trim(), out var m) && Choices.Contains(m) ? m : Default; } catch { return Default; } } }
    public static void Save(int minutes) { Directory.CreateDirectory(Path.GetDirectoryName(File_)!); File.WriteAllText(File_, minutes + "\n"); limitAt = DateTime.MinValue; }
    /// left to Steam here (its Game Mode, a Steam Deck)
    public static bool SteamsOwn => OperatingSystem.IsLinux() && (Pads.SteamGameMode || Pads.SteamDeck);

    // tests without a Bluetooth pad: OASIS_IDLE_TEST=<seconds>: that long instead of the minutes, every pad counts as Bluetooth, nothing is turned off (the log says so)
    static readonly int Test = int.TryParse(Environment.GetEnvironmentVariable("OASIS_IDLE_TEST"), out var t) ? t : 0;

    sealed class Seen { public DateTime Used, Last, Off = DateTime.MinValue; public uint Id; public bool Warned, Leave; public int Back; public bool[] Btn = new bool[26]; public int[] Ax = new int[6]; public bool Finger; public float X, Y; }
    static readonly Dictionary<string, Seen> seen = new();         // by address: a pad opened again has a new SDL id
    static readonly Dictionary<uint, string> addrOf = new();       // SDL id -> address, "" = not a pad we can turn off
    static DateTime tickAt, limitAt; static double limit; static Avalonia.Controls.Window? note; static string noteFor = "";

    static double Limit(DateTime now)
    {
        if (now >= limitAt) { limitAt = now.AddSeconds(10); limit = SteamsOwn ? 0 : Test > 0 ? Test : Saved * 60; }
        return limit;
    }

    /// from Pads.Poll, on every read of the controllers
    public static void Tick()
    {
        var now = DateTime.UtcNow; bool slept = (now - tickAt).TotalSeconds > 5; tickAt = now;   // (nobody read the pads for a while: a game was on, the PC slept)
        double lim = Limit(now); if (lim <= 0) { if (seen.Count > 0) { seen.Clear(); Unnote(); } return; }
        double warn = Math.Min(WarnSecs, lim / 2); int n = 0;
        foreach (var p in Pads.List)
        {
            n++; if (p.Handle == IntPtr.Zero) continue;
            if (!addrOf.TryGetValue(p.Id, out var a)) { try { a = Address(p.Id) ?? ""; } catch (Exception x) { a = ""; Ui.Log("idle pad: " + x.Message); } addrOf[p.Id] = a; Ui.Log($"idle pad: {p.Name}: {(a != "" ? "Bluetooth, turns off when not used" : "not over Bluetooth, left on")}"); }
            if (a == "") continue;
            bool isNew = !seen.TryGetValue(a, out var s); if (isNew) seen[a] = s = new Seen { Used = now, Id = p.Id };
            if (s!.Id != p.Id)
            {
                s.Id = p.Id;
                if ((now - s.Off).TotalSeconds < 8 && ++s.Back >= 2) { s.Leave = true; Ui.Log($"idle pad: {p.Name} connects again by itself: left on"); }   // (twice: not a hand that pressed it as it went)
            }
            bool used = Moved(p, s) || isNew || slept || (now - s.Last).TotalSeconds > 3;   // (away for a while: turned on again)
            s.Last = now;
            if (used) { s.Used = now; if (s.Warned) { s.Warned = false; if (noteFor == a) Unnote(); Ui.Log($"idle pad: {p.Name} used, stays on"); } continue; }
            if (s.Leave) continue;
            double idle = (now - s.Used).TotalSeconds; if (idle < lim - warn) continue;
            if (!s.Warned)
            {
                if (Test == 0 && Sdl.SDL_GetGamepadPowerInfo(p.Handle, out _) is 2 or 3 or 4) { s.Used = now; continue; }   // (on its charger)
                s.Warned = true; int no = Pads.Order is { Length: > 0 } ? Array.IndexOf(Pads.Order, p.Id) + 1 : n;
                Ui.Log($"idle pad: {p.Name} (P{no}) not used for {(int)idle} s: notice");
                var (en, ar) = Words(no, Pads.List.Count, (int)warn); Unnote(); note = Pickers.Notice(en, ar, 10000); noteFor = a;
            }
            else if (idle >= lim)
            {
                s.Used = s.Off = now; s.Warned = false; if (noteFor == a) Unnote(); var name = p.Name; Ui.Log($"idle pad: turning off {name}");
                if (Test == 0) Task.Run(() => { bool ok = false; try { ok = Disconnect(a); } catch (Exception x) { Ui.Log("idle pad: " + x.Message); } Ui.Log($"idle pad: {name}: {(ok ? "off" : "could not be turned off, left on")}"); if (!ok) s.Leave = true; });
            }
        }
    }
    static void Unnote() { try { note?.Close(); } catch { } note = null; noteFor = ""; }
    public static (string en, string ar) Words(int no, int pads, int secs) =>
        pads < 2 ? ($"The controller turns off in {secs} seconds. Press any button to keep it on", $"يد التحكم بتنطفي بعد {secs} ثانية. اضغط أي زر وتبقى شغّالة")
        : no > 0 ? ($"Controller {no} turns off in {secs} seconds. Press any button on it", $"يد التحكم {no} بتنطفي بعد {secs} ثانية. اضغط أي زر فيها وتبقى شغّالة")
        : ($"The controller nobody plays with turns off in {secs} seconds", $"يد التحكم اللي ما أحد يلعب فيها بتنطفي بعد {secs} ثانية");

    /// a button, a stick or trigger moved from where it rested, or a finger on the touchpad. What changes counts, not what is held: a
    /// stick resting off its middle or a stuck button is not somebody playing
    static bool Moved(Pad p, Seen s)
    {
        bool m = false;
        for (int b = 0; b < s.Btn.Length; b++) { bool d = Sdl.SDL_GetGamepadButton(p.Handle, b); if (d != s.Btn[b]) { s.Btn[b] = d; m = true; } }
        for (int x = 0; x < s.Ax.Length; x++) { int v = Sdl.SDL_GetGamepadAxis(p.Handle, x); if (Math.Abs(v - s.Ax[x]) > 6000) { s.Ax[x] = v; m = true; } }
        if (p.HasTouchpad && Sdl.SDL_GetGamepadTouchpadFinger(p.Handle, 0, 0, out bool f, out float fx, out float fy, out _) && (f != s.Finger || f && Math.Abs(fx - s.X) + Math.Abs(fy - s.Y) > 0.05f)) { s.Finger = f; s.X = fx; s.Y = fy; m = true; }
        return m;
    }

    // ---- the pad's Bluetooth address (12 hex digits), null: not over Bluetooth, or a kind we cannot turn off
    static string? Address(uint id)
    {
        if (Test > 0) return "test" + id;
        var ptr = Sdl.SDL_GetGamepadPathForID(id); var path = ptr == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(ptr) ?? "";
        return OperatingSystem.IsWindows() ? WinAddress(path) : LinuxAddress(path);
    }
    static string? Hex(string s) { s = Regex.Replace(s, "[^0-9A-Fa-f]", "").ToUpperInvariant(); return s.Length == 12 ? s : null; }
    static string? LinuxAddress(string path)
    {
        string R(string f) { try { return File.ReadAllText(f).Trim(); } catch { return ""; } }
        var node = Path.GetFileName(path);
        if (node.StartsWith("hidraw"))
        {
            var u = R($"/sys/class/hidraw/{node}/device/uevent"); if (!Regex.IsMatch(u, @"(?m)^HID_ID=0005:")) return null;   // 5: Bluetooth
            return Hex(Regex.Match(u, @"(?m)^HID_UNIQ=(.*)$").Groups[1].Value);
        }
        return node.StartsWith("event") && R($"/sys/class/input/{node}/device/id/bustype") == "0005" ? Hex(R($"/sys/class/input/{node}/device/uniq")) : null;
    }
    /// \\?\HID#{00001124-...}_VID&...#b&1f...&0000#{...}: the device above it is BTHENUM\{00001124-...}_VID&...\a&...&0&<address>_C00000000
    static string? WinAddress(string path)
    {
        if (!path.Contains("{00001124-", StringComparison.OrdinalIgnoreCase)) return null;
        var parts = path.Replace(@"\\?\", "").Split('#'); if (parts.Length < 3) return null;
        if (CM_Locate_DevNodeW(out uint dev, string.Join("\\", parts.Take(3)), 0) != 0 || CM_Get_Parent(out uint up, dev, 0) != 0) return null;
        var sb = new System.Text.StringBuilder(400); if (CM_Get_Device_IDW(up, sb, 400, 0) != 0) return null;
        var m = Regex.Match(sb.ToString(), @"&([0-9A-Fa-f]{12})_C"); return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
    }

    static bool Disconnect(string a)
    {
        if (OperatingSystem.IsWindows())
        {
            bool ok = false; var size = new FindRadio { Size = Marshal.SizeOf<FindRadio>() };
            IntPtr find = BluetoothFindFirstRadio(ref size, out IntPtr radio); if (find == IntPtr.Zero) return false;
            do { long addr = Convert.ToInt64(a, 16); ok |= DeviceIoControl(radio, 0x41000C /* IOCTL_BTH_DISCONNECT_DEVICE */, ref addr, 8, IntPtr.Zero, 0, out _, IntPtr.Zero); CloseHandle(radio); }
            while (!ok && BluetoothFindNextRadio(find, out radio));
            BluetoothFindRadioClose(find); return ok;
        }
        var mac = string.Join(":", Enumerable.Range(0, 6).Select(i => a.Substring(i * 2, 2)));
        var psi = new System.Diagnostics.ProcessStartInfo("bluetoothctl") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, ArgumentList = { "disconnect", mac } };
        using var q = System.Diagnostics.Process.Start(psi); if (q == null) return false; q.StandardInput.Close();
        if (!q.WaitForExit(10000)) { q.Kill(); return false; }
        return q.ExitCode == 0;
    }
    struct FindRadio { public int Size; }
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint dev, string id, int flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Get_Parent(out uint parent, uint dev, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_IDW(uint dev, System.Text.StringBuilder buffer, int length, int flags);
    [DllImport("bthprops.cpl")] static extern IntPtr BluetoothFindFirstRadio(ref FindRadio p, out IntPtr radio);
    [DllImport("bthprops.cpl")] [return: MarshalAs(UnmanagedType.Bool)] static extern bool BluetoothFindNextRadio(IntPtr find, out IntPtr radio);
    [DllImport("bthprops.cpl")] [return: MarshalAs(UnmanagedType.Bool)] static extern bool BluetoothFindRadioClose(IntPtr find);
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool DeviceIoControl(IntPtr h, uint code, ref long input, int inSize, IntPtr output, int outSize, out int got, IntPtr overlapped);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
}
