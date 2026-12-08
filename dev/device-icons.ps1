param([string]$Svg, [string]$Png, [string]$Preview)
# the handheld's picture for the battery badge (icons\pads\device.png on Windows, linux/OasisPlay/Assets/pads/device.png on Linux):
# an SVG (one white path, holes by fill-rule evenodd, viewBox 0 0 256 256: the outline traced from the maker's front picture, then dev/smooth-icon.py) turned into the 256x256 PNG
# the launchers read. -Preview <png>: the same on the badge colour, to look at.
#   dev\device-icons.ps1 -Svg payload\Tools\GameLauncher\icons\pads\device.svg -Png payload\Tools\GameLauncher\icons\pads\device.png
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$x = [IO.File]::ReadAllText((Resolve-Path $Svg))
$d = [regex]::Match($x, '\sd="([^"]+)"').Groups[1].Value; if (-not $d) { throw "no path in $Svg" }
$geo = [Windows.Media.Geometry]::Parse("F0 $d")   # F0: even-odd, the holes stay holes
$white = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(250, 250, 250))
function Save-Png($path, $bg) {
  $dv = New-Object Windows.Media.DrawingVisual; $dc = $dv.RenderOpen()
  if ($bg) { $dc.DrawRectangle($bg, $null, (New-Object Windows.Rect 0, 0, 256, 256)) }
  $dc.DrawGeometry($white, $null, $geo); $dc.Close()
  $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap 256, 256, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($dv)
  $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
  $fs = [IO.File]::Create($path); $enc.Save($fs); $fs.Close(); "saved $path"
}
if ($Png) { Save-Png ([IO.Path]::GetFullPath($Png)) $null }
if ($Preview) { Save-Png ([IO.Path]::GetFullPath($Preview)) (New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(32, 78, 96))) }
