<#
  The "Switch player" tile's picture for the ES-DE system carousel (system "players"), in the layout of the theme's system pictures:
  800x800, transparent, the art in the upper part and the name in white under it. Two files: players.webp (Arabic), players-en.webp (English).
  -Art: a picture to put in the art box (the user's own, e.g. from Gemini); without it, two players drawn here (the theme's icon-players shape).
  The pictures in the theme (2026-12-03): -Art E:\Build\art-from-gemini\switch-3.png: the user's Gemini edited the multiplayer picture
  (the controllers replaced by a swap sign, everything else kept), cut out of its white background with cut-white.ps1.
  PNG data in a .webp file: ES-DE reads it whatever the file is called.
  Run: powershell -STA -File make-players-tile.ps1 [-Art <png>]
#>
param(
  [string]$Art = '',
  [string]$OutDir = 'E:\ES-DE\ES-DE\themes\linear-plus-es-de\system\systemart',
  [string]$Fonts = 'E:\Tools\GameLauncher\fonts',
  [int]$Scale = 2
)
Add-Type -AssemblyName PresentationCore, WindowsBase
$S = 800
function Hex($h) { [Windows.Media.ColorConverter]::ConvertFromString($h) }
function Make($name, $sub, $rtl, $out) {
  $dv = New-Object Windows.Media.DrawingVisual; $dc = $dv.RenderOpen(); $dc.PushTransform((New-Object Windows.Media.ScaleTransform $Scale, $Scale))
  if ($Art) {
    # the art inside a 600x340 box centred at (400, 310), like the consoles in the other pictures
    $img = New-Object Windows.Media.Imaging.BitmapImage ([Uri]$Art)
    $k = [math]::Min(600 / $img.PixelWidth, 340 / $img.PixelHeight); $w = $img.PixelWidth * $k; $h = $img.PixelHeight * $k
    $dc.DrawImage($img, (New-Object Windows.Rect ((400 - $w / 2), (310 - $h / 2), $w, $h)))
  } else {
    # sand under two players (the colours of the multiplayer picture)
    $sand = New-Object Windows.Media.LinearGradientBrush ((Hex '#E2BC7E'), (Hex '#C99A5B'), 90)
    $dc.DrawEllipse($sand, $null, (New-Object Windows.Point 400, 440), 250, 42)
    $g = [Windows.Media.Geometry]::Parse('M 7 10 C 9.21 10 11 8.21 11 6 C 11 3.79 9.21 2 7 2 C 4.79 2 3 3.79 3 6 C 3 8.21 4.79 10 7 10 Z M 8.584 11.5 L 5.416 11.5 C 2.424 11.5 0 13.926 0 16.916 C 0 17.516 0.486 18 1.084 18 L 12.916 18 C 13.516 18 14 17.516 14 16.916 C 14 13.926 11.576 11.5 8.584 11.5 Z M 14.972 12 L 12.664 12 C 14.1 13.178 15 14.94 15 16.916 C 15 17.316 14.882 17.684 14.688 18 L 19 18 C 19.554 18 20 17.55 20 16.972 C 20 14.236 17.764 12 14.972 12 Z M 13.5 10 C 15.436 10 17 8.436 17 6.5 C 17 4.566 15.436 3 13.5 3 C 12.716 3 11.998 3.268 11.416 3.704 C 11.776 4.396 12 5.17 12 6 C 12 7.11 11.626 8.13 11.014 8.96 C 11.646 9.6 12.526 10 13.5 10 Z')
    $tg = New-Object Windows.Media.TransformGroup
    $tg.Children.Add((New-Object Windows.Media.ScaleTransform 17, 17)); $tg.Children.Add((New-Object Windows.Media.TranslateTransform 230, 140))
    $g = $g.Clone(); $g.Transform = $tg
    $fill = New-Object Windows.Media.LinearGradientBrush ((Hex '#3CC4B4'), (Hex '#137A73'), 90)
    $pen = New-Object Windows.Media.Pen ((New-Object Windows.Media.SolidColorBrush (Hex '#0D4F4C'))), 9; $pen.LineJoin = 'Round'
    $dc.DrawGeometry($fill, $pen, $g)
    # two arrows going round (switch): under the players, on the sand
    $arc = [Windows.Media.Geometry]::Parse('M 330 470 A 90 26 0 0 0 470 470 M 455 456 L 472 471 L 452 482')
    $ap = New-Object Windows.Media.Pen ((New-Object Windows.Media.SolidColorBrush (Hex '#0D4F4C'))), 8; $ap.StartLineCap = 'Round'; $ap.EndLineCap = 'Round'; $ap.LineJoin = 'Round'
    $dc.DrawGeometry($null, $ap, $arc)
  }
  $ff = New-Object Windows.Media.FontFamily ([Uri]("file:///$($Fonts.Replace('\', '/'))/")), './#IBM Plex Sans Arabic'
  function Line($text, $size, $y, $weight) {
    $tf = New-Object Windows.Media.Typeface ($ff, 'Normal', $weight, 'Normal')
    $dir = $(if ($rtl) { 'RightToLeft' } else { 'LeftToRight' })
    $ft = New-Object Windows.Media.FormattedText ($text, [Globalization.CultureInfo]::GetCultureInfo($(if ($rtl) { 'ar' } else { 'en' })), $dir, $tf, $size, [Windows.Media.Brushes]::White, 1.0)
    $x = $(if ($rtl) { 400 + $ft.Width / 2 } else { 400 - $ft.Width / 2 })   # right-to-left text is drawn from its right edge
    $dc.DrawText($ft, (New-Object Windows.Point $x, $y))
  }
  Line $name 78 535 ([Windows.FontWeights]::Bold)
  Line $sub 30 640 ([Windows.FontWeights]::SemiBold)
  $dc.Pop(); $dc.Close()
  $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap ($S * $Scale), ($S * $Scale), 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($dv)
  $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
  $fs = [IO.File]::Create($out); $enc.Save($fs); $fs.Close(); "saved $out"
}
Make 'غيّر اللاعب' 'مين يلعب الحين؟' $true (Join-Path $OutDir 'players.webp')
Make 'Switch Player' 'Who plays now?' $false (Join-Path $OutDir 'players-en.webp')
