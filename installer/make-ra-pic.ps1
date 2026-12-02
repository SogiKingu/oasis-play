# The RetroAchievements preview for the setup (pics\ra.png): a game picture with an achievement pop-up like the one the emulators show.
Add-Type -AssemblyName System.Drawing
$here = $PSScriptRoot
$fonts = New-Object Drawing.Text.PrivateFontCollection
$fonts.AddFontFile('E:\Tools\GameLauncher\fonts\IBMPlexSansArabic-Bold.ttf'); $fonts.AddFontFile('E:\Tools\GameLauncher\fonts\IBMPlexSansArabic-Regular.ttf')
$fam = $fonts.Families[0]
$src = [Drawing.Image]::FromFile((Join-Path $here 'pics\shader-off.png'))
$bmp = New-Object Drawing.Bitmap 480, 270; $g = [Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.InterpolationMode = 'HighQualityBicubic'
$g.DrawImage($src, 0, 0, 480, 270); $src.Dispose()
function Round($x, $y, $w, $h, $r) { $p = New-Object Drawing.Drawing2D.GraphicsPath; $p.AddArc($x, $y, $r, $r, 180, 90); $p.AddArc($x + $w - $r, $y, $r, $r, 270, 90); $p.AddArc($x + $w - $r, $y + $h - $r, $r, $r, 0, 90); $p.AddArc($x, $y + $h - $r, $r, $r, 90, 90); $p.CloseFigure(); $p }
# the pop-up, bottom left like RetroArch
$x = 14; $y = 190; $w = 300; $h = 66
$g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(235, 15, 42, 51))), (Round $x $y $w $h 14))
$g.DrawPath((New-Object Drawing.Pen ([Drawing.Color]::FromArgb(255, 243, 201, 139)), 2), (Round $x $y $w $h 14))
# the badge: a gold trophy on a teal square
$bx = $x + 9; $by = $y + 9
$g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 36, 88, 106))), (Round $bx $by 48 48 10))
$gold = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 255, 196, 80))
$cx = $bx + 24
$g.FillPie($gold, $cx - 13, $by + 2, 26, 30, 0, 180)          # the cup
$g.FillRectangle($gold, $cx - 13, $by + 12, 26, 6)
$pen = New-Object Drawing.Pen $gold, 3
$g.DrawArc($pen, $cx - 20, $by + 13, 12, 12, 90, 180); $g.DrawArc($pen, $cx + 8, $by + 13, 12, 12, 270, 180)   # the handles
$g.FillRectangle($gold, $cx - 3, $by + 30, 6, 7); $g.FillRectangle($gold, $cx - 10, $by + 37, 20, 5)            # the stand
$tx = $bx + 58
$g.DrawString('Achievement Unlocked', (New-Object Drawing.Font $fam, 13, ([Drawing.FontStyle]::Bold), ([Drawing.GraphicsUnit]::Pixel)), (New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 255, 176, 98))), $tx, $y + 10)
$g.DrawString('First Treasure', (New-Object Drawing.Font $fam, 16, ([Drawing.FontStyle]::Bold), ([Drawing.GraphicsUnit]::Pixel)), (New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 255, 244, 226))), $tx, $y + 26)
$g.DrawString('10 points', (New-Object Drawing.Font $fam, 12, ([Drawing.FontStyle]::Regular), ([Drawing.GraphicsUnit]::Pixel)), (New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 157, 196, 198))), $tx, $y + 46)
$g.Dispose(); $bmp.Save((Join-Path $here 'pics\ra.png'), [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
