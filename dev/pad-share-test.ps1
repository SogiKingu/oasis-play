<#
  What our controller code sees: each pad's name, maker/model numbers, the kind and menu button we give it,
  and whether it reports a Share/Capture button (SDL "Misc1"). Then for 20 seconds every button press is written,
  so pressing Share shows whether Windows passes it on.
  Run: powershell -NoProfile -STA -File pad-share-test.ps1 [-Seconds 20]
#>
param([int]$Seconds = 20)
$gl = 'E:\Tools\GameLauncher'
$src = [IO.File]::ReadAllText((Join-Path $gl 'src\Pads.cs')).Replace('internal static class Sdl3', 'public static class Sdl3')   # (the test reads SDL directly)
$tmp = Join-Path $env:TEMP 'pad-share-test-Pads.cs'; [IO.File]::WriteAllText($tmp, $src)
Add-Type -Path $tmp, (Join-Path $gl 'src\Menu.cs'), (Join-Path $gl 'src\MenuLooks.cs'), (Join-Path $gl 'src\Fps.cs') -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml -ErrorAction Stop
$err = [GameLauncher.Pads]::Init($gl); if ($err) { "SDL: $err" }
$pads = @([GameLauncher.Pads]::List)
if (-not $pads -or $pads.Count -eq 0) { 'no controllers'; return }
foreach ($p in $pads) {
  $misc = $p.Handle -ne [IntPtr]::Zero -and [GameLauncher.Sdl3]::SDL_GamepadHasButton($p.Handle, 15)
  "{0}  vendor {1:X4} product {2:X4}  kind={3}  menu={4}  touchpad={5}  share/capture button={6}" -f $p.Name, $p.Vendor, $p.Product, [GameLauncher.Pads]::PadKind($p), [GameLauncher.Pads]::MenuMode($p), $p.HasTouchpad, $misc
}
"press buttons for $Seconds seconds (Share especially)..."
$names = @{ 0 = 'A/Cross'; 1 = 'B/Circle'; 2 = 'X/Square'; 3 = 'Y/Triangle'; 4 = 'Back/Select/View'; 5 = 'Guide'; 6 = 'Start/Menu'; 7 = 'L3'; 8 = 'R3'; 9 = 'LB'; 10 = 'RB'; 11 = 'Up'; 12 = 'Down'; 13 = 'Left'; 14 = 'Right'; 15 = 'Misc1 = SHARE/CAPTURE'; 16 = 'Paddle R1'; 17 = 'Paddle L1'; 18 = 'Paddle R2'; 19 = 'Paddle L2'; 20 = 'Touchpad' }
$end = (Get-Date).AddSeconds($Seconds); $prev = @{}
while ((Get-Date) -lt $end) {
  [GameLauncher.Sdl3]::SDL_PumpEvents(); [GameLauncher.Sdl3]::SDL_UpdateGamepads()
  foreach ($p in $pads) { for ($b = 0; $b -le 25; $b++) { $d = [GameLauncher.Sdl3]::SDL_GetGamepadButton($p.Handle, $b); $k = "$($p.Name)/$b"; if ($d -and -not $prev[$k]) { "  $($p.Name): button $b $($names[$b])" }; $prev[$k] = $d } }
  Start-Sleep -Milliseconds 30
}
[GameLauncher.Pads]::Shutdown()
