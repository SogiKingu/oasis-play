# Tests how the in-game menu opens, with a virtual controller made inside SDL (no real pad needed).
# -Kind xboxseries | thirdparty (a GameSir pad with Share) | generic (no Share) | ps5    Each run: a dummy "game" process, a virtual pad, buttons pressed by a timer thread.
param([string]$Kind = 'xboxseries')
$here = 'E:\Tools\GameLauncher'
$tmp = Join-Path $env:TEMP "claude\vpad$(Get-Random).dll"
Add-Type -Path "$here\src\Pads.cs", "$here\src\Menu.cs", "$here\src\Fps.cs" -OutputAssembly $tmp -OutputType Library -ReferencedAssemblies System, System.Windows.Forms, System.Drawing
Add-Type -Path $tmp; Add-Type -AssemblyName System.Windows.Forms
Add-Type -ReferencedAssemblies System -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Threading; using System.Diagnostics;
public static class VJ {
  [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)] public static extern uint SDL_AttachVirtualJoystick(IntPtr desc);
  [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr SDL_GetGamepadJoystick(IntPtr g);
  [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool SDL_SetJoystickVirtualButton(IntPtr j, int button, [MarshalAs(UnmanagedType.I1)] bool down);
  [DllImport("SDL3.dll", CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr SDL_GetError();
  public static string Err() { return Marshal.PtrToStringAnsi(SDL_GetError()); }
  // SDL_VirtualJoystickDesc (SDL 3.2, 64-bit): 136 bytes
  public static uint Attach(ushort vendor, ushort product, string name, bool touchpad, bool share) {
    IntPtr d = Marshal.AllocHGlobal(136); for (int i = 0; i < 136; i++) Marshal.WriteByte(d, i, 0);
    Marshal.WriteInt32(d, 0, 136);                 // version = sizeof
    Marshal.WriteInt16(d, 4, 1);                   // SDL_JOYSTICK_TYPE_GAMEPAD
    Marshal.WriteInt16(d, 8, (short)vendor); Marshal.WriteInt16(d, 10, (short)product);
    Marshal.WriteInt16(d, 12, 6);                  // axes
    Marshal.WriteInt16(d, 14, (short)(touchpad ? 21 : 16));   // buttons 0..15 (15 = Misc1 / Share), PS5 also 20 = touchpad
    if (touchpad) { Marshal.WriteInt16(d, 20, 1); IntPtr tp = Marshal.AllocHGlobal(8); Marshal.WriteInt64(tp, 0); Marshal.WriteInt16(tp, 0, 2); Marshal.WriteIntPtr(d, 48, tp); }
    Marshal.WriteInt32(d, 28, touchpad ? 0x1FFFFF : share ? 0xFFFF : 0x7FFF);   // button_mask: gamepad buttons, in order
    Marshal.WriteInt32(d, 32, 0x3F);               // axis_mask
    Marshal.WriteIntPtr(d, 40, Marshal.StringToHGlobalAnsi(name));
    return SDL_AttachVirtualJoystick(d);
  }
  // presses: {delay ms, button mask (bit = gamepad button), hold ms}; at the end the "game" is closed
  public static void Run(IntPtr joy, int[] steps, Process game) {
    new Thread(() => {
      for (int i = 0; i + 2 < steps.Length; i += 3) {
        Thread.Sleep(steps[i]);
        for (int b = 0; b < 21; b++) if ((steps[i + 1] & (1 << b)) != 0) SDL_SetJoystickVirtualButton(joy, b, true);
        Thread.Sleep(steps[i + 2]);
        for (int b = 0; b < 21; b++) if ((steps[i + 1] & (1 << b)) != 0) SDL_SetJoystickVirtualButton(joy, b, false);
      }
      Thread.Sleep(1500); try { if (!game.HasExited) game.Kill(); } catch { }
    }) { IsBackground = true }.Start();
  }
}
'@
$log = Join-Path $env:TEMP "claude\vpad-$Kind.log"; if (Test-Path $log) { Remove-Item $log }
[GameLauncher.InGameMenu]::LogFile = $log
$err = [GameLauncher.Pads]::Init($here); if ($err) { "SDL: $err"; return }
$real = [GameLauncher.Pads]::List.Count
$def = @{ xboxseries = @(0x045E, 0x0B12, 'Xbox Series X Controller', $false, $true); thirdparty = @(0x3537, 0x1010, 'GameSir G7', $false, $true); generic = @(0x2DC8, 0x3106, '8BitDo Pro 2', $false, $false); ps5 = @(0x054C, 0x0CE6, 'DualSense Wireless Controller', $true, $true) }[$Kind]
$id = [VJ]::Attach([uint16]$def[0], [uint16]$def[1], $def[2], $def[3], $def[4]); if ($id -eq 0) { "attach failed: $([VJ]::Err())"; return }
[GameLauncher.Pads]::List.Clear(); [void][GameLauncher.Pads]::Init($here)
$pad = [GameLauncher.Pads]::List | Where-Object { $_.Vendor -eq $def[0] -and $_.Product -eq $def[1] } | Select-Object -Last 1
if (-not $pad) { 'virtual pad not seen'; return }
# only the virtual pad is player 1
[GameLauncher.Pads]::SetLeader($pad.Id)
"pads: real $real, virtual '$($pad.Name)' kind=$([GameLauncher.Pads]::PadKind($pad)) touchpad=$($pad.HasTouchpad) mode=$([GameLauncher.Pads]::MenuMode($pad)) buttons=$([GameLauncher.Pads]::PromptSet($pad))"
$joy = [VJ]::SDL_GetGamepadJoystick($pad.Handle)
# a stand-in game: a hidden process that just waits
$game = Start-Process cmd -ArgumentList '/c', 'ping -n 60 127.0.0.1 >nul' -WindowStyle Hidden -PassThru
$S = 1 -shl 15; $T = 1 -shl 20; $E = 1 -shl 1; $SS = (1 -shl 4) -bor (1 -shl 6)
$steps = switch ($Kind) {
  'thirdparty' { @(2000, $S, 200,   2500, $E, 200,   1500, $SS, 200,   2500, $E, 200) }   # a licensed Xbox pad with Share: same as Xbox Series
  'xboxseries' { @(2000, $S, 200,   2500, $E, 200,   1500, $SS, 200,   2500, $E, 200) }   # Share -> menu, Circle/B closes; Select+Start tap also opens
  'generic'    { @(2000, $S, 200,   1500, $SS, 200,   2500, $E, 200,   1500, $SS, 2200) } # no Share here (Misc1 does nothing); Select+Start tap opens; held 2.2 s closes the game
  'ps5'        { @(2000, $S, 200,   1500, $SS, 200,   1500, $T, 200,   2500, $E, 200) }   # mic (Misc1) and Select+Start tap must NOT open; touchpad opens
}
$spec = New-Object GameLauncher.MenuSpec
[VJ]::Run($joy, [int[]]$steps, $game)
$r = [GameLauncher.Pads]::WatchWithMenu($game, 1500, $spec, 0, 0, 0)
"watch result: $r (0 = game ended, 1 = closed by the player)"
Get-Content $log | ForEach-Object { '  ' + ($_ -replace '^\S+ \S+\s+', '') } | Where-Object { $_ -match 'menu opened|menu closed' }
[GameLauncher.Pads]::Shutdown()
