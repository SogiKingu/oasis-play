// Test only: oasis-play vpad <seconds> [wait:button,wait:button...]  a virtual Xbox 360 pad (Linux uinput) for a machine without one,
// e.g. "vpad 60 15:start,18:south" presses Start 15 s after it appears and ✕/A at 18 s, so a game can be checked to take the pad.
using System.Runtime.InteropServices;
using System.Text;

namespace OasisPlay;

public static class VPad
{
    [DllImport("libc", SetLastError = true)] static extern int open(string path, int flags);
    [DllImport("libc", SetLastError = true)] static extern int ioctl(int fd, ulong req, int arg);
    [DllImport("libc", SetLastError = true)] static extern int ioctl(int fd, ulong req, byte[] arg);
    [DllImport("libc", SetLastError = true)] static extern nint write(int fd, byte[] buf, nint n);
    [DllImport("libc")] static extern int close(int fd);
    static readonly Dictionary<string, int> Btn = new() { ["south"] = 0x130, ["east"] = 0x131, ["north"] = 0x133, ["west"] = 0x134, ["l1"] = 0x136, ["r1"] = 0x137, ["select"] = 0x13a, ["start"] = 0x13b, ["guide"] = 0x13c, ["l3"] = 0x13d, ["r3"] = 0x13e };

    static int Hold = 150;   // how long each press is held (ms): OASIS_VPAD_HOLD
    public static int Run(string[] a)
    {
        if (int.TryParse(Environment.GetEnvironmentVariable("OASIS_VPAD_HOLD"), out var h)) Hold = h;
        int secs = a.Length > 1 && int.TryParse(a[1], out var s) ? s : 60;
        int fd = open("/dev/uinput", 1 | 0x800); if (fd < 0) { Console.WriteLine("no /dev/uinput"); return 1; }
        ioctl(fd, 0x40045564, 1); foreach (var k in Btn.Values) ioctl(fd, 0x40045565, k);   // EV_KEY and its buttons
        ioctl(fd, 0x40045564, 3);                                                             // EV_ABS: sticks, triggers, d-pad
        foreach (var (code, min, max) in new[] { (0, -32768, 32767), (1, -32768, 32767), (3, -32768, 32767), (4, -32768, 32767), (2, 0, 255), (5, 0, 255), (0x10, -1, 1), (0x11, -1, 1) })
        {
            ioctl(fd, 0x40045567, code);
            var abs = new byte[28]; BitConverter.GetBytes((ushort)code).CopyTo(abs, 0); BitConverter.GetBytes(min).CopyTo(abs, 8); BitConverter.GetBytes(max).CopyTo(abs, 12);
            ioctl(fd, 0x401c5504 /*UI_ABS_SETUP*/, abs);
        }
        var setup = new byte[92]; BitConverter.GetBytes((ushort)3).CopyTo(setup, 0); BitConverter.GetBytes((ushort)0x045E).CopyTo(setup, 2); BitConverter.GetBytes((ushort)0x028E).CopyTo(setup, 4); BitConverter.GetBytes((ushort)0x110).CopyTo(setup, 6);
        Encoding.ASCII.GetBytes("Microsoft X-Box 360 pad").CopyTo(setup, 8);
        if (ioctl(fd, 0x405c5503, setup) < 0 || ioctl(fd, 0x5501, 0) < 0) { Console.WriteLine("uinput setup failed"); return 1; }
        Console.WriteLine("virtual pad ready");
        var plan = (a.Length > 2 ? a[2] : "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split(':')).Where(x => x.Length == 2 && (x[1].Split('+').All(Btn.ContainsKey) || x[1] is "up" or "down")).Select(x => (t: double.Parse(x[0]), b: x[1] == "up" ? -1 : x[1] == "down" ? -2 : Btn[x[1].Split('+')[0]], more: x[1].Split('+').Skip(1).Where(Btn.ContainsKey).Select(k => Btn[k]).ToArray())).OrderBy(x => x.t).ToList();   // (a+b: held together)
        var t0 = DateTime.Now;
        foreach (var (t, b, more) in plan)
        {
            var wait = t0.AddSeconds(t) - DateTime.Now; if (wait > TimeSpan.Zero) Thread.Sleep(wait);
            if (b < 0) { Ev(fd, 3, 0x11, b == -1 ? -1 : 1); Ev(fd, 0, 0, 0); Thread.Sleep(Hold); Ev(fd, 3, 0x11, 0); Ev(fd, 0, 0, 0); }   // the d-pad (hat)
            else { foreach (var k in more.Prepend(b)) Ev(fd, 1, k, 1); Ev(fd, 0, 0, 0); Thread.Sleep(Hold); foreach (var k in more.Prepend(b)) Ev(fd, 1, k, 0); Ev(fd, 0, 0, 0); }
            Console.WriteLine($"{(DateTime.Now - t0).TotalSeconds:0.0}s pressed {b:X}");
        }
        var rest = t0.AddSeconds(secs) - DateTime.Now; if (rest > TimeSpan.Zero) Thread.Sleep(rest);
        ioctl(fd, 0x5502, 0); close(fd); return 0;
    }
    static void Ev(int fd, int type, int code, int value)
    {
        var e = new byte[24]; BitConverter.GetBytes((ushort)type).CopyTo(e, 16); BitConverter.GetBytes((ushort)code).CopyTo(e, 18); BitConverter.GetBytes(value).CopyTo(e, 20); write(fd, e, e.Length);
    }
}
