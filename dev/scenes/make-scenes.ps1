<#
  Oasis Play's own example scenes (dev\scenes\*.png) for installer\make-pics.ps1: a 2D pixel-art oasis and a low-poly 3D
  oasis drawn in the style of each console (PS1 dithered, N64 soft and foggy, PS2 / GameCube sharper; day, sunset, night).
  The 3D ones are drawn 16:9 with the same height of view as 4:3, so the middle 4:3 of each is what a 4:3 game would show.
  Made only from code (Scenes.cs), so they belong to Oasis Play. Run: powershell -File dev\scenes\make-scenes.ps1
#>
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition ([IO.File]::ReadAllText((Join-Path $here 'Scenes.cs'))) -ReferencedAssemblies System.Drawing
function Save-Pic($bmp, $name) { $bmp.Save((Join-Path $here "$name.png"), [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); "  $name.png" }
function V($x, $y, $z) { New-Object OasisScenes.V3 ([float]$x), ([float]$y), ([float]$z) }

# one view: the hero at (hx, hz), the camera behind and above him, looking at the pond
function Shot($time, $hx, $hz, $back, $up, $W, $H, $ss, $fog = 1.0, $vfov = 50, $side = 0.8, $pitch = -0.24) {
  $scene = [OasisScenes.Build]::Oasis($time, $hx, $hz, $fog)
  $dx = [OasisScenes.Build]::OX - $hx; $dz = [OasisScenes.Build]::OZ - $hz; $len = [math]::Sqrt($dx * $dx + $dz * $dz); $dx /= $len; $dz /= $len
  $cx = $hx - $dx * $back + $dz * $side; $cz = $hz - $dz * $back - $dx * $side
  $cy = [math]::Max(0, [OasisScenes.Build]::Height($cx, $cz)) + $up
  $yaw = [math]::Atan2([OasisScenes.Build]::OX - $cx, [OasisScenes.Build]::OZ - $cz)
  [OasisScenes.Render]::Draw($scene, $W, $H, $ss, (V $cx $cy $cz), $yaw, $pitch, $vfov)
}

"scenes:"
Save-Pic ([OasisScenes.Pixel]::Make()) '2d'
# Nintendo 64: low resolution, thick fog (the look page's 3D classics, 4:3, and its "force 16:9")
$b = Shot 0 1.5 13 7 5.5 320 240 1 0.5; [OasisScenes.Render]::Hud($b, '12'); Save-Pic $b 'n64-43'
$b = Shot 0 1.5 13 7 5.5 427 240 1 0.5; [OasisScenes.Render]::Hud($b, '12'); Save-Pic $b 'n64-wide'
# PlayStation 1: sunset, 15-bit colour with dither, no smoothing
$b = Shot 1 -3 12 7 5.0 384 216 1 1.0 50 0.8 -0.2; [OasisScenes.Render]::Dither15($b); [OasisScenes.Render]::Hud($b, '07'); Save-Pic $b 'ps1-wide'
# PlayStation 2: day, sharper
$b = Shot 0 4 13 7 5.5 854 480 2 1.0 48 -0.6; [OasisScenes.Render]::Hud($b, '24'); Save-Pic $b 'ps2-wide'
# GameCube: night with the camp fire
$b = Shot 2 2 13 7 5.0 854 480 2 1.0 48 0.9 -0.2; [OasisScenes.Render]::Hud($b, '31'); Save-Pic $b 'gc-wide'
# the look page's general widescreen example: day from the other side
$b = Shot 0 -5 13 7 5.5 854 480 2 1.0 50 -1.0; [OasisScenes.Render]::Hud($b, '18'); Save-Pic $b 'wide'
