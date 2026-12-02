<#
  Makes the preview pictures the setup window shows next to its picture choices (installer\pics\*.png),
  from our own example scenes (dev\scenes, drawn by code: dev\scenes\make-scenes.ps1), never from real games:
    -Shot2d  a 2D game (SNES / Mega Drive size, e.g. 256x224): shown in 4:3 / square pixel / 16:9, clean / scanlines / CRT
    (resolution has no pictures: the setup shows how sharp it is and the load on the graphics card)
  Default: the scenes in dev\scenes.
  Run: powershell -File installer\make-pics.ps1 [-Shot2d <png>] [-Shot3d <png>]
#>
param(
  [string]$Shot2d = (Join-Path $PSScriptRoot '..\dev\scenes\2d.png'),
  [string]$Shot3d = (Join-Path $PSScriptRoot '..\dev\scenes\ps2-wide.png'),
  [string]$ShotOld3d = (Join-Path $PSScriptRoot '..\dev\scenes\n64-43.png'),
  [string]$ShotWide = (Join-Path $PSScriptRoot '..\dev\scenes\wide.png')
)
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot 'pics'; New-Item -ItemType Directory -Force $out | Out-Null
$TW = 480; $TH = 270   # every picture: a 16:9 "TV"

function New-Tv { $b = New-Object Drawing.Bitmap $TW, $TH; $g = [Drawing.Graphics]::FromImage($b); $g.Clear([Drawing.Color]::Black); $g.InterpolationMode = 'NearestNeighbor'; $g.PixelOffsetMode = 'Half'; @($b, $g) }
function Save($b, $name) { $b.Save((Join-Path $out "$name.png"), [Drawing.Imaging.ImageFormat]::Png); $b.Dispose() }
$raw = [Drawing.Bitmap]::FromFile($Shot2d)
# cut black rows at the top and bottom of the screenshot (the game's own border), so 16:9 really fills the screen
function Dark($y) { for ($x = 0; $x -lt $raw.Width; $x += 4) { if ($raw.GetPixel($x, $y).GetBrightness() -gt 0.06) { return $false } }; $true }
$top = 0; while ($top -lt $raw.Height / 4 -and (Dark $top)) { $top++ }; $bot = $raw.Height - 1; while ($bot -gt $raw.Height * 3 / 4 -and (Dark $bot)) { $bot-- }
$scene = $raw.Clone((New-Object Drawing.Rectangle 0, $top, $raw.Width, ($bot - $top + 1)), $raw.PixelFormat); $raw.Dispose()
$game3d = [Drawing.Image]::FromFile($Shot3d)

# aspect ratio: 4:3, square pixel (the game's own pixels), 16:9 stretched
foreach ($a in @(@('aspect-43', (4 / 3)), @('aspect-pixel', ($scene.Width / $scene.Height)), @('aspect-169', (16 / 9)))) {
  $tv, $g = New-Tv; $pw = [int]($TH * $a[1]); $g.DrawImage($scene, [int](($TW - $pw) / 2), 0, $pw, $TH); $g.Dispose(); Save $tv $a[0]
}

# shaders (on a 4:3 picture): one set for the 2D classics (shader-*), one for the 3D classics (shader3d-*)
function Make-Shaders($img, $prefix) {
  $base = { $tv, $g = New-Tv; $g.InterpolationMode = 'Bilinear'; $pw = [int]($TH * 4 / 3); $g.DrawImage($img, [int](($TW - $pw) / 2), 0, $pw, $TH); $g.Dispose(); $tv }
  Save (& $base) "$prefix-off"
  $tv = & $base; $g = [Drawing.Graphics]::FromImage($tv); $dark = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(120, 0, 0, 0))
  for ($y = 0; $y -lt $TH; $y += 3) { $g.FillRectangle($dark, 0, $y + 2, $TW, 1) }; $g.Dispose(); Save $tv "$prefix-scanlines"
  # CRT: scanlines + RGB mask + darker edges + rounded corners
  $src = & $base; $tv = New-Object Drawing.Bitmap $TW, $TH
  for ($y = 0; $y -lt $TH; $y++) {
    for ($x = 0; $x -lt $TW; $x++) {
      $c = $src.GetPixel($x, $y); $nx = ($x / $TW - 0.5) * 2; $ny = ($y / $TH - 0.5) * 2
      $v = 1.1 - 0.35 * ($nx * $nx * $ny * $ny) - 0.12 * ($nx * $nx + $ny * $ny); if ($y % 3 -eq 2) { $v *= 0.45 }
      $m = $x % 3; $r = $c.R * $v * $(if ($m -eq 0) { 1.15 } else { 0.85 }); $gg = $c.G * $v * $(if ($m -eq 1) { 1.15 } else { 0.85 }); $bb = $c.B * $v * $(if ($m -eq 2) { 1.15 } else { 0.85 })
      $tv.SetPixel($x, $y, [Drawing.Color]::FromArgb([math]::Min(255, [int]$r), [math]::Min(255, [int]$gg), [math]::Min(255, [int]$bb)))
    }
  }
  $g = [Drawing.Graphics]::FromImage($tv); $g.SmoothingMode = 'AntiAlias'
  $frame = New-Object Drawing.Drawing2D.GraphicsPath; $frame.AddRectangle((New-Object Drawing.Rectangle 0, 0, $TW, $TH))
  $rr = New-Object Drawing.Drawing2D.GraphicsPath; $rad = 40; $x0 = [int](($TW - $TH * 4 / 3) / 2); $w0 = [int]($TH * 4 / 3)
  $rr.AddArc($x0, 0, $rad, $rad, 180, 90); $rr.AddArc($x0 + $w0 - $rad, 0, $rad, $rad, 270, 90); $rr.AddArc($x0 + $w0 - $rad, $TH - $rad, $rad, $rad, 0, 90); $rr.AddArc($x0, $TH - $rad, $rad, $rad, 90, 90); $rr.CloseFigure()
  $frame.AddPath($rr, $false); $frame.FillMode = 'Alternate'; $g.FillPath([Drawing.Brushes]::Black, $frame); $g.Dispose(); $src.Dispose(); Save $tv "$prefix-crt"
}
Make-Shaders $scene 'shader'
$old3d = [Drawing.Image]::FromFile($ShotOld3d); Make-Shaders $old3d 'shader3d'; $old3d.Dispose()

# widescreen for old 3D games: a 16:9 scene, all of it (16:9) vs the middle only with black sides (4:3)
$wideImg = [Drawing.Image]::FromFile($ShotWide)
$tv, $g = New-Tv; $g.InterpolationMode = 'HighQualityBicubic'; $g.DrawImage($wideImg, 0, 0, $TW, $TH); $g.Dispose(); Save $tv 'wide-on'
$tv, $g = New-Tv; $g.InterpolationMode = 'HighQualityBicubic'; $pw = [int]($TH * 4 / 3); $sw = [int]($wideImg.Height * 4 / 3)
$g.DrawImage($wideImg, (New-Object Drawing.Rectangle ([int](($TW - $pw) / 2)), 0, $pw, $TH), (New-Object Drawing.Rectangle ([int](($wideImg.Width - $sw) / 2)), 0, $sw, $wideImg.Height), 'Pixel'); $g.Dispose(); Save $tv 'wide-off'
$wideImg.Dispose()

# each emulator page gets a scene in its console's style (a PlayStation 1 page shows the dithered PS1-style scene)
#   (no resolution pictures: a made-up blur does not show what really changes; the setup shows sharpness / load meters instead)
#   wide-<emulator>-on/off: a 16:9 game as it is vs its middle; a 4:3 game in 4:3 vs filling the screen
function Make-Wide($img, $prefix) {
  $wide = $img.Width / $img.Height -gt 1.6
  $tv, $g = New-Tv; $g.InterpolationMode = 'HighQualityBicubic'
  if ($wide) { $g.DrawImage($img, 0, 0, $TW, $TH) } else { $sh = [int]($img.Width * 9 / 16); $g.DrawImage($img, (New-Object Drawing.Rectangle 0, 0, $TW, $TH), (New-Object Drawing.Rectangle 0, ([int](($img.Height - $sh) / 2)), $img.Width, $sh), 'Pixel') }
  $g.Dispose(); Save $tv "$prefix-on"
  $tv, $g = New-Tv; $g.InterpolationMode = 'HighQualityBicubic'; $pw = [int]($TH * 4 / 3)
  if ($wide) { $sw = [int]($img.Height * 4 / 3); $g.DrawImage($img, (New-Object Drawing.Rectangle ([int](($TW - $pw) / 2)), 0, $pw, $TH), (New-Object Drawing.Rectangle ([int](($img.Width - $sw) / 2)), 0, $sw, $img.Height), 'Pixel') }
  else { $g.DrawImage($img, ([int](($TW - $pw) / 2)), 0, $pw, $TH) }
  $g.Dispose(); Save $tv "$prefix-off"
}
$media = Join-Path $PSScriptRoot '..\dev\scenes'
$perEmu = [ordered]@{   # the emulators with a 16:9 choice
  'DuckStation' = 'ps1-wide.png'
  'PCSX2'       = 'ps2-wide.png'
  'Dolphin'     = 'gc-wide.png'
}
foreach ($k in $perEmu.Keys) {
  $i = [Drawing.Image]::FromFile((Join-Path $media $perEmu[$k])); Make-Wide $i "wide-$k"; $i.Dispose()
}
# the look page's "force 16:9" for Nintendo 64 / Dreamcast: the N64-style scene
$i = [Drawing.Image]::FromFile((Join-Path $media 'n64-wide.png')); Make-Wide $i 'wide3d'; $i.Dispose()
$scene.Dispose(); $game3d.Dispose()
"pictures: $((Get-ChildItem $out -Filter *.png).Count) in $out"