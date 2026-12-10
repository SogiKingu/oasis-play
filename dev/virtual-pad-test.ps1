# Tests how the in-game menu opens, with a virtual controller made inside SDL (no real pad needed).
# -Kind xboxseries | thirdparty (a GameSir pad with Share) | generic (no Share: L3+R3) | nosticks (no Share, sticks that do not click: not supported) | ps5
#       | noguide (a pad with no Home button: L3+R3 even when Home is the choice)
#       | ally (the pad in a ROG Ally: Windows says it has a Home button; OASIS_FAKE_MODEL='ASUS | RC72L' makes this PC one: L3+R3 held opens)
#       | slots (the save slot in the menu: the stand-in game writes down the keys it gets; expected F7 F7 F2, then F6 F6, and nothing while the person picks)
# -Button home (the default: the Home button opens the menu) | sticks (L3+R3 held), as Tools\menu-button.json
# Each run: a dummy "game" process, a virtual pad, buttons pressed by a timer thread. -Here: the launcher folder (its src and SDL3.dll)
param([string]$Kind = 'xboxseries', [string]$Here = 'E:\Tools\GameLauncher', [string]$Button = 'home')
$here = $Here
$tmp = Join-Path $env:TEMP "claude\vpad$(Get-Random).dll"; New-Item -ItemType Directory -Force (Split-Path $tmp) | Out-Null
Add-Type -Path "$here\src\Pads.cs", "$here\src\Menu.cs", "$here\src\MenuLooks.cs", "$here\src\Fps.cs" -OutputAssembly $tmp -OutputType Library -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml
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
  public static uint Attach(ushort vendor, ushort product, string name, bool touchpad, bool share, bool sticks, bool guide) {
    IntPtr d = Marshal.AllocHGlobal(136); for (int i = 0; i < 136; i++) Marshal.WriteByte(d, i, 0);
    Marshal.WriteInt32(d, 0, 136);                 // version = sizeof
    Marshal.WriteInt16(d, 4, 1);                   // SDL_JOYSTICK_TYPE_GAMEPAD
    Marshal.WriteInt16(d, 8, (short)vendor); Marshal.WriteInt16(d, 10, (short)product);
    Marshal.WriteInt16(d, 12, 6);                  // axes
    Marshal.WriteInt16(d, 14, (short)(touchpad ? 21 : 16));   // buttons 0..15 (15 = Misc1 / Share), PS5 also 20 = touchpad
    if (touchpad) { Marshal.WriteInt16(d, 20, 1); IntPtr tp = Marshal.AllocHGlobal(8); Marshal.WriteInt64(tp, 0); Marshal.WriteInt16(tp, 0, 2); Marshal.WriteIntPtr(d, 48, tp); }
    int mask = touchpad ? 0x1FFFFF : share ? 0xFFFF : 0x7FFF; if (!sticks) mask &= ~0x180; if (!guide) mask &= ~0x20;   // (bits 7, 8: L3 / R3; bit 5: Home)
    Marshal.WriteInt32(d, 28, mask);   // button_mask: gamepad buttons, in order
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
[GameLauncher.InGameMenu]::LogFile = $log; [GameLauncher.Prompts]::Dir = Join-Path $here 'icons\prompts'   # the button pictures (the test DLL is not in the launcher's bin folder)
[GameLauncher.Pads]::MenuButton = $Button
$err = [GameLauncher.Pads]::Init($here); if ($err) { "SDL: $err"; return }
$real = [GameLauncher.Pads]::List.Count
$def = @{ slots = @(0x045E, 0x0B12, 'Xbox Series X Controller', $false, $true, $true); ally = @(0x045E, 0x028E, 'Xbox 360 Controller', $false, $false, $true); xboxseries = @(0x045E, 0x0B12, 'Xbox Series X Controller', $false, $true, $true); thirdparty = @(0x3537, 0x1010, 'GameSir G7', $false, $true, $true); generic = @(0x2DC8, 0x3106, '8BitDo Pro 2', $false, $false, $true); nosticks = @(0x2DC8, 0x6101, '8BitDo SN30', $false, $false, $false); noguide = @(0x2DC8, 0x3107, '8BitDo Pro 2 (no Home)', $false, $false, $true); ps5 = @(0x054C, 0x0CE6, 'DualSense Wireless Controller', $true, $true, $true) }[$Kind]
$id = [VJ]::Attach([uint16]$def[0], [uint16]$def[1], $def[2], $def[3], $def[4], $def[5], ($Kind -ne 'noguide')); if ($id -eq 0) { "attach failed: $([VJ]::Err())"; return }
[GameLauncher.Pads]::List.Clear(); [void][GameLauncher.Pads]::Init($here)
$pad = [GameLauncher.Pads]::List | Where-Object { $_.Vendor -eq $def[0] -and $_.Product -eq $def[1] } | Select-Object -Last 1
if (-not $pad) { 'virtual pad not seen'; return }
# only the virtual pad is player 1
[GameLauncher.Pads]::SetLeader($pad.Id)
"pads: real $real, virtual '$($pad.Name)' kind=$([GameLauncher.Pads]::PadKind($pad)) touchpad=$($pad.HasTouchpad) sticks=$($pad.HasStickClicks) home=$($pad.HasGuide) choice=$Button mode=$([GameLauncher.Pads]::MenuMode($pad)) buttons=$([GameLauncher.Pads]::PromptSet($pad))"
$joy = [VJ]::SDL_GetGamepadJoystick($pad.Handle)
# a stand-in game: a hidden process that just waits
$keys = Join-Path $env:TEMP 'claude\vpad-keys.txt'; Remove-Item $keys -ErrorAction SilentlyContinue
$game = if ($Kind -eq 'slots') {
  $code = "Add-Type -AssemblyName System.Windows.Forms; `$f = New-Object Windows.Forms.Form; `$f.Text = 'Stand-in game'; `$f.WindowState = 'Maximized'; `$f.KeyPreview = `$true; `$f.Add_KeyDown({ [IO.File]::AppendAllText('$keys', (Get-Date -Format 'HH:mm:ss.fff') + ' ' + `$_.KeyCode + [char]10) }); `$f.Add_Shown({ `$f.Activate() }); [void]`$f.ShowDialog()"
  Start-Process powershell -ArgumentList '-NoProfile', '-STA', '-WindowStyle', 'Hidden', '-EncodedCommand', ([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($code))) -PassThru; Start-Sleep 5
} else { Start-Process cmd -ArgumentList '/c', 'ping -n 60 127.0.0.1 >nul' -WindowStyle Hidden -PassThru }
$S = 1 -shl 15; $T = 1 -shl 20; $E = 1 -shl 1; $SS = (1 -shl 4) -bor (1 -shl 6); $LR = (1 -shl 7) -bor (1 -shl 8); $G = 1 -shl 5
# expected "menu opened" count and watch result after each list
$A = 1; $RB = 1 -shl 10; $dl = 1 -shl 13; $dr = 1 -shl 14
$steps = if ($Button -eq 'home') { switch ($Kind) {
  # R1 twice fast (slot 3), left to Save, Load and once more at the end of the row (nothing), back to Save, save; again: R1 twice (4, then 1), back to the game
  'slots'      { @(2000, $G, 200,   2000, $RB, 60,   120, $RB, 60,   400, $dl, 60,   200, $dl, 60,   200, $dl, 60,   200, $dr, 60,   1500, $A, 100,
                   3000, $G, 200,   2000, $RB, 60,   120, $RB, 60,   1500, $E, 100) }
  'xboxseries' { @(2000, $G, 200,   2500, $E, 200,   1500, $LR, 700,   1500, $SS, 200,   1500, $S, 200,   2500, $E, 200,   1500, $G, 200,   2500, $G, 200) }   # Home opens, B closes; L3+R3 held and Select+Start are the game's; Share opens; Home opens, Home closes -> 3 menus, result 0
  'thirdparty' { @(2000, $G, 200,   2500, $E, 200,   1500, $LR, 700,   1500, $S, 200,   2500, $E, 200) }   # Home opens; L3+R3 held is the game's; Share opens -> 2 menus
  'generic'    { @(2000, $G, 200,   2500, $G, 200,   1500, $LR, 700,   1500, $SS, 200) }   # Home opens, Home closes; L3+R3 held and Select+Start are the game's -> 1 menu
  'ps5'        { @(2000, $G, 200,   2500, $E, 200,   1500, $LR, 700,   1500, $T, 200,   2500, $E, 200) }   # Home opens; L3+R3 held is the game's; the touchpad opens too -> 2 menus
  'noguide'    { @(2000, $G, 200,   1500, ((1 -shl 6) -bor (1 -shl 7)), 700,   2500, $E, 200) }   # no Home button: L3+R3 held opens -> 1 menu (a missing button moves the ones after it down one: L3/R3 are 6/7 here)
  'ally'       { @(2000, $LR, 150,   1500, $LR, 700,   2500, $E, 200,   1500, $LR, 700,   2500, $E, 200) }   # a quick L3+R3 is the game's; held opens, twice -> 2 menus
  'nosticks'   { @(2000, $G, 200,   2500, $E, 200,   1500, $LR, 700) }   # Home opens (sticks that do not click are fine now) -> 1 menu
} } else { switch ($Kind) {
  'thirdparty' { @(2000, $S, 200,   2500, $E, 200,   1500, $SS, 200,   1500, $LR, 700,   2500, $E, 200) }   # a licensed Xbox pad with Share: same as Xbox Series
  'xboxseries' { @(2000, $S, 200,   2500, $E, 200,   1500, $SS, 200,   1500, $LR, 700,   2500, $E, 200) }   # Share opens, B closes it; Select+Start must NOT open; L3+R3 held opens -> 2 menus, result 0
  'generic'    { @(2000, $S, 200,   1500, $SS, 200,   1500, $LR, 150,   1500, $LR, 700,   2500, $E, 200,   1500, $SS, 2200) } # Share, Select+Start and a quick L3+R3 do nothing; L3+R3 held opens; Select+Start held does NOT close -> 1 menu, result 0
  'nosticks'   { @(2000, $S, 200,   1500, $SS, 200,   1500, $LR, 700,   1500, $SS, 2200) } # not supported (sticks that do not click): nothing opens the menu, Select+Start held does not close -> 0 menus, result 0
  'ps5'        { @(2000, $S, 200,   1500, $SS, 200,   1500, $T, 200,   2500, $E, 200,   1500, $LR, 700,   2500, $E, 200,   1500, $G, 200) }   # mic (Misc1), Select+Start and Home (not the choice) must NOT open; touchpad opens; L3+R3 held opens -> 2 menus, result 0
} }
$spec = New-Object GameLauncher.MenuSpec
if ($Kind -eq 'slots') { [GameLauncher.UiLang]::En = $false; $spec.Save = 'f2'; $spec.Load = 'f4'; $spec.SlotNext = 'f7'; $spec.SlotPrev = 'f6'; $spec.Pause = 'space' }
$spec.Rom = 'C:\Games\NES\Test Game (USA).nes'; $spec.Root = Split-Path (Split-Path $here); [GameLauncher.UiFont]::FontDir = Join-Path $here 'fonts'
[VJ]::Run($joy, [int[]]$steps, $game)
$r = [GameLauncher.Pads]::WatchWithMenu($game, 1500, $spec, 0, 0, 0)
"watch result: $r (0 = game ended, 1 = closed by the player)"
Get-Content $log | ForEach-Object { '  ' + ($_ -replace '^\S+ \S+\s+', '') } | Where-Object { $_ -match 'menu opened|menu closed|save slot' }
if ($Kind -eq 'slots') { "keys the game got: $(Get-Content $keys -Raw)"; "slot in the menu: $([GameLauncher.InGameMenu]::Slot), in the game: $([GameLauncher.InGameMenu]::SlotAt)" }
[GameLauncher.Pads]::Shutdown()
