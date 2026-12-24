<#
  Kenney Input Prompts (CC0) vector files -> sharp PNGs at any size, drawn with WPF (no extra program).
  The SVGs are plain filled paths (M / L / Q), which WPF's path language reads as they are.
  Run: powershell -STA -File dev\kenney-svg-to-png.ps1 -Kenney <folder of the unzipped pack>
  Makes: installer\pics\pads (setup), and the launcher's icons\prompts (menus) and icons\pads (battery badges)
#>
param(
  [string]$Kenney = "$env:TEMP\claude\kenney\x",
  [string]$Launcher = 'E:\Tools\GameLauncher'
)
Add-Type -AssemblyName PresentationCore, WindowsBase
$setup = Join-Path (Split-Path $PSScriptRoot -Parent) 'installer\pics\pads'

function Convert-Svg($svg, $png, $size) {
  $x = [xml](Get-Content -LiteralPath $svg -Raw)
  $w = [double]$x.svg.width; $h = [double]$x.svg.height
  $dv = New-Object Windows.Media.DrawingVisual; $dc = $dv.RenderOpen()
  $dc.PushTransform((New-Object Windows.Media.ScaleTransform ($size / $w), ($size / $h)))
  foreach ($p in $x.SelectNodes('//*[local-name()="path"]')) {
    $d = $p.GetAttribute('d'); if (-not $d) { continue }
    $fill = $p.GetAttribute('fill'); if (-not $fill -or $fill -eq 'none') { continue }
    $b = New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString($fill))
    $op = $p.GetAttribute('fill-opacity'); if ($op) { $b.Opacity = [double]$op }
    $dc.DrawGeometry($b, $null, [Windows.Media.Geometry]::Parse("F1 $d"))   # F1 = nonzero, like SVG
  }
  $dc.Pop(); $dc.Close()
  $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($dv)
  $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
  New-Item -ItemType Directory -Force (Split-Path $png) | Out-Null
  $fs = [IO.File]::Create($png); $enc.Save($fs); $fs.Close()
}
$ps = "$Kenney\PlayStation Series\Vector"; $xb = "$Kenney\Xbox Series\Vector"; $fl = "$Kenney\Flairs\Vector"
# button pictures: our name -> Kenney file, per set
$sets = @{
  ps5  = @{ cross = "$ps\playstation_button_cross"; circle = "$ps\playstation_button_circle"; square = "$ps\playstation_button_square"; triangle = "$ps\playstation_button_triangle"
            touchpad = "$ps\playstation5_touchpad"; select = "$ps\playstation5_button_create"; options = "$ps\playstation5_button_options"
            l1 = "$ps\playstation_trigger_l1"; r1 = "$ps\playstation_trigger_r1"; l2 = "$ps\playstation_trigger_l2"; r2 = "$ps\playstation_trigger_r2"; l3 = "$ps\playstation_button_l3"; r3 = "$ps\playstation_button_r3"
            up = "$ps\playstation_dpad_up"; down = "$ps\playstation_dpad_down"; left = "$ps\playstation_dpad_left"; right = "$ps\playstation_dpad_right" }   # (the D-pad: the code pad in Settings)
  ps4  = @{ cross = "$ps\playstation_button_cross"; circle = "$ps\playstation_button_circle"; square = "$ps\playstation_button_square"; triangle = "$ps\playstation_button_triangle"
            touchpad = "$ps\playstation4_touchpad"; select = "$ps\playstation4_button_share"; options = "$ps\playstation4_button_options"
            l1 = "$ps\playstation_trigger_l1"; r1 = "$ps\playstation_trigger_r1"; l2 = "$ps\playstation_trigger_l2"; r2 = "$ps\playstation_trigger_r2"; l3 = "$ps\playstation_button_l3"; r3 = "$ps\playstation_button_r3"
            up = "$ps\playstation_dpad_up"; down = "$ps\playstation_dpad_down"; left = "$ps\playstation_dpad_left"; right = "$ps\playstation_dpad_right" }   # (the D-pad: the code pad in Settings)
  xbox = @{ cross = "$xb\xbox_button_a"; circle = "$xb\xbox_button_b"; square = "$xb\xbox_button_x"; triangle = "$xb\xbox_button_y"
            share = "$xb\xbox_button_share"; select = "$xb\xbox_button_view"; options = "$xb\xbox_button_menu"
            l1 = "$xb\xbox_lb"; r1 = "$xb\xbox_rb"; l2 = "$xb\xbox_lt"; r2 = "$xb\xbox_rt"; l3 = "$xb\xbox_ls"; r3 = "$xb\xbox_rs"
            up = "$xb\xbox_dpad_up"; down = "$xb\xbox_dpad_down"; left = "$xb\xbox_dpad_left"; right = "$xb\xbox_dpad_right" }
}
$pads = @{ ps4 = "$ps\controller_playstation4"; ps5 = "$ps\controller_playstation5"; xbox360 = "$xb\controller_xbox360"; xboxone = "$xb\controller_xboxone"; xboxseries = "$xb\controller_xboxseries"; generic = "$fl\controller_generic" }
$n = 0
foreach ($s in $sets.Keys) { foreach ($k in $sets[$s].Keys) {
  Convert-Svg "$($sets[$s][$k]).svg" (Join-Path $Launcher "icons\prompts\$s\$k.png") 256; $n++   # menus on a 4K TV
  if ($s -ne 'ps4') { Convert-Svg "$($sets[$s][$k]).svg" (Join-Path $setup "$s\$k.png") 128; $n++ } } }
foreach ($k in $pads.Keys) {
  Convert-Svg "$($pads[$k]).svg" (Join-Path $Launcher "icons\pads\$k.png") 256; $n++
  if ($k -in 'ps5', 'xboxseries', 'generic') { Convert-Svg "$($pads[$k]).svg" (Join-Path $setup "$k.png") 256; $n++ } }
"pictures: $n"
