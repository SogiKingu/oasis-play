// The ROG Ally's own buttons on Windows, for the controller check (PadCheck.cs): Armoury Crate (under Start) and Command Center
// (under Select) are not gamepad buttons. ASUS's own HID device (vendor 0B05, page FF31, usage 0076) sends 5A 38 for a short press of
// Armoury Crate and 5A A6 for Command Center; any program may read it (no admin). Armoury Crate SE reads it too and opens itself,
// so after a press it is closed again (its services stay: performance modes, fans, lights). The same reading is in the game launcher
// (payload/Tools/GameLauncher/src/Pads.cs, AllyButton), which opens our menu with the one the player picks here.
// Measured on a ROG Ally X (RC72LA, 0B05:1B4C, Armoury Crate SE 3.1.7). Test without one: OASIS_FAKE_ALLY=1 shows the two rows.
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace OasisPlay.Setup;

public static class AllyHid
{
    public static bool Present { get; private set; }
    /// a press: "armoury" or "command" (on the reading thread)
    public static event Action<string>? Pressed;
    static bool started;

    [StructLayout(LayoutKind.Sequential)] struct Iface { public int cbSize; public Guid g; public int flags; public IntPtr r; }
    [StructLayout(LayoutKind.Sequential)] struct Caps { public ushort Usage, UsagePage, InLen, OutLen, FeatLen; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)] public ushort[] rest; }
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out Caps c);
    [DllImport("setupapi.dll")] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr h, int f);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref Iface data);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref Iface data, IntPtr detail, int size, out int req, IntPtr di);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string n, uint a, uint s, IntPtr sa, uint c, uint f, IntPtr t);

    /// looks for the buttons once (Windows only; cheap where there are none) and reads them on a background thread from then on
    public static void Start()
    {
        if (started) return; started = true;
        if (Environment.GetEnvironmentVariable("OASIS_FAKE_ALLY") == "1") { Present = true; return; }
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            HidD_GetHidGuid(out var g);
            IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);   // present | device interfaces
            try
            {
                for (int i = 0; ; i++)
                {
                    var d = new Iface { cbSize = Marshal.SizeOf<Iface>() };
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                    SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out int req, IntPtr.Zero);
                    IntPtr buf = Marshal.AllocHGlobal(req); Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                    string? path = SetupDiGetDeviceInterfaceDetail(set, ref d, buf, req, out req, IntPtr.Zero) ? Marshal.PtrToStringUni(buf + 4) : null;
                    Marshal.FreeHGlobal(buf);
                    if (path == null || !path.Contains("vid_0b05", StringComparison.OrdinalIgnoreCase)) continue;
                    var h = CreateFile(path, 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);   // read, shared with Armoury Crate
                    if (h.IsInvalid) continue;
                    var c = new Caps();
                    if (HidD_GetPreparsedData(h, out var pp)) { HidP_GetCaps(pp, out c); HidD_FreePreparsedData(pp); }
                    if (c.UsagePage != 0xFF31 || c.Usage != 0x0076 || c.InLen == 0) { h.Dispose(); continue; }
                    Present = true; Ui.Log("ally buttons: found");
                    int len = c.InLen;
                    new Thread(() => Read(h, len)) { IsBackground = true, Name = "ally buttons" }.Start();
                    break;
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }
        catch (Exception e) { Ui.Log("ally buttons: " + e.Message); }
    }

    static void Read(SafeFileHandle h, int len)
    {
        try
        {
            using var fs = new FileStream(h, FileAccess.Read, len, false); var b = new byte[len];
            while (fs.Read(b, 0, len) > 0)
                if (b[0] == 0x5A && (b[1] == 0x38 || b[1] == 0xA6)) Press(b[1] == 0x38 ? "armoury" : "command");
        }
        catch (Exception e) { Ui.Log("ally buttons: reading stopped: " + e.Message); }
    }

    /// a press (from the device, or a test): Armoury Crate SE, opening now, is closed again for three seconds
    public static void Press(string which)
    {
        Pressed?.Invoke(which);
        closeUntil = DateTime.UtcNow.AddSeconds(3).Ticks;
        if (Interlocked.Exchange(ref closing, 1) == 0) ThreadPool.QueueUserWorkItem(_ => CloseArmouryCrate());
    }
    static long closeUntil; static int closing;
    static void CloseArmouryCrate()
    {
        try
        {
            while (DateTime.UtcNow.Ticks < Interlocked.Read(ref closeUntil))
            {
                foreach (var p in Process.GetProcessesByName("ArmouryCrateSE"))
                    using (p) try { p.Kill(); Ui.Log("ally buttons: Armoury Crate SE closed"); } catch { }
                Thread.Sleep(50);
            }
        }
        finally { Interlocked.Exchange(ref closing, 0); }
    }
}
