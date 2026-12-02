# NVIDIA only: Cemu's Vulkan fullscreen hides our in-game menu and FPS counter unless the driver presents it
# "layered on DXGI swapchain" (NVIDIA Control Panel > Manage 3D settings > Cemu.exe > Vulkan/OpenGL present method).
# Sets that through the driver's own API (nvapi64.dll). Run once per PC; no NVIDIA driver = nothing to do.
if (-not (Test-Path "$env:WINDIR\System32\nvapi64.dll")) { 'no NVIDIA driver'; return }
$src=@'
using System; using System.Runtime.InteropServices; using System.Text;
public static class NvDrs {
  [DllImport("nvapi64.dll", EntryPoint="nvapi_QueryInterface", CallingConvention=CallingConvention.Cdecl)] static extern IntPtr QI(uint id);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F0();
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F1(out IntPtr s);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F2(IntPtr s);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FFindApp(IntPtr s, byte[] name, out IntPtr prof, byte[] app);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FFindProf(IntPtr s, byte[] name, out IntPtr prof);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FCreateProf(IntPtr s, byte[] p, out IntPtr prof);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FCreateApp(IntPtr s, IntPtr prof, byte[] app);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FSet(IntPtr s, IntPtr prof, byte[] st);
  static T D<T>(uint id) { var p = QI(id); if (p == IntPtr.Zero) throw new Exception("nvapi fn " + id.ToString("X")); return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T)); }
  static byte[] U(string s) { var b = new byte[4096]; var e = Encoding.Unicode.GetBytes(s); Array.Copy(e, b, Math.Min(e.Length, 4094)); return b; }
  static void W(byte[] b, int o, uint v) { BitConverter.GetBytes(v).CopyTo(b, o); }
  public static string Run(string exe, string profName, uint settingId, uint value) {
    var log = new StringBuilder(); int r;
    D<F0>(0x0150E828)(); IntPtr s; D<F1>(0x0694D52E)(out s); D<F2>(0x375DBD6B)(s);
    var app = new byte[12296]; W(app, 0, (uint)(12296 | (1 << 16)));
    IntPtr prof; r = D<FFindApp>(0xEEE566B2)(s, U(exe), out prof, app);
    if (r != 0) {
      r = D<FFindProf>(0x7E4A9A0B)(s, U(profName), out prof);
      if (r != 0) { var p = new byte[4116]; W(p, 0, (uint)(4116 | (1 << 16))); Array.Copy(U(profName), 0, p, 4, 4096); D<FCreateProf>(0xCC176068)(s, p, out prof); }
      var a = new byte[12296]; W(a, 0, (uint)(12296 | (1 << 16))); Array.Copy(U(exe), 0, a, 8, 4096); D<FCreateApp>(0x4347A9DE)(s, prof, a);
    }
    var st = new byte[12320]; W(st, 0, (uint)(12320 | (1 << 16))); W(st, 4100, settingId); W(st, 4104, 0); W(st, 4096 + 24 + 4100, value);
    r = D<FSet>(0x577DD202)(s, prof, st); log.Append("set " + r + "; ");
    r = D<F2>(0xFCBC7E14)(s); log.Append("save " + r);
    D<F2>(0xDAD9CFF8)(s); return log.ToString();
  }
}
'@
Add-Type -TypeDefinition $src
# 0x20D690F8 = Vulkan/OpenGL present method; 1 = Prefer layered on DXGI Swapchain
[NvDrs]::Run('cemu.exe', 'Cemu (EmuLauncher)', 0x20D690F8, 1)
