# Other versions next to a game: "<game> - AR.<ext>" (translated) and "<game> - Mod.<ext>" (modded).
# They are hidden in the game lists (the launcher asks which version), and the visible game's cover says so:
#   - a label at the bottom: "مترجمة" for "- AR", "معدّلة" for "- Mod" (one word only); "مترجمة" too for a game that is a translated
#     copy by its own name, "Game (Japan) (T-En by ...)" (regions.ps1): that one stays in the list
#   - if the AR copy has its own cover (different picture): that cover, screenshot and title screen are shown, with the label
# Originals are kept in Backup\arabic-covers (once); the cover is made again when the versions change.
# Runs in the install (Install-Steps.ps1). At each start, and on Linux: GameList.Labels (the same pictures and notes; change both).
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$es = Join-Path $root 'ES-DE\ES-DE'
$bkRoot = Join-Path $root 'Backup\arabic-covers'
Add-Type -AssemblyName System.Drawing
[xml]$sys = [IO.File]::ReadAllText((Join-Path $es 'custom_systems\es_systems.xml'))
$utf8 = New-Object Text.UTF8Encoding $false
. (Join-Path $PSScriptRoot 'regions.ps1'); . (Join-Path $PSScriptRoot 'language.ps1')   # the label in this PC's language (a new language makes the covers again: the label is in the stamp)
$txtAR = L (-join [char[]](0x0645, 0x062A, 0x0631, 0x062C, 0x0645, 0x0629)) 'Translated'   # مترجمة
$txtMod = L (-join [char[]](0x0645, 0x0639, 0x062F, 0x0651, 0x0644, 0x0629)) 'Modded'    # معدّلة

function Add-Label($src, $dst, $text) {
  $img = [Drawing.Image]::FromFile($src); $bmp = New-Object Drawing.Bitmap $img; $img.Dispose()
  $g = [Drawing.Graphics]::FromImage($bmp); $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAlias'
  $h = [int]($bmp.Height * 0.10)
  $pfc = New-Object Drawing.Text.PrivateFontCollection; $pfc.AddFontFile((Join-Path $PSScriptRoot 'fonts\IBMPlexSansArabic-SemiBold.ttf'))
  $font = New-Object Drawing.Font $pfc.Families[0], ([single]($h * 0.55)), ([Drawing.FontStyle]::Regular), ([Drawing.GraphicsUnit]::Pixel)
  $fmt = $(if ($global:OasisLang -eq 'en') { New-Object Drawing.StringFormat } else { New-Object Drawing.StringFormat ([Drawing.StringFormatFlags]::DirectionRightToLeft) }); $fmt.Alignment = 'Center'; $fmt.LineAlignment = 'Center'
  $box = New-Object Drawing.RectangleF 0, ([single]($bmp.Height - $h)), ([single]$bmp.Width), ([single]$h)
  $brush = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(235, 0, 98, 60)); $g.FillRectangle($brush, $box)
  $g.DrawString($text, $font, [Drawing.Brushes]::White, $box, $fmt)
  $g.Dispose(); $bmp.Save($dst, [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}

foreach ($s in $sys.systemList.system) {
  $dir = $s.path.Replace('%ROMPATH%', (Join-Path $root 'Games'))
  if (-not (Test-Path -LiteralPath $dir)) { continue }
  $gl = Join-Path $es "gamelists\$($s.name)\gamelist.xml"
  $all = @(Get-ChildItem -LiteralPath $dir -File); $names = @{}; foreach ($f in $all) { $names[$f.BaseName] = $true }
  # a copy counts when the game itself is there in any format (the copy may be .cue/.bin while the game is .chd)
  $copies = @($all | Where-Object { $_.BaseName -match ' - (AR|Mod)$' -and $names.ContainsKey(($_.BaseName -replace ' - (AR|Mod)$', '')) })
  $trans = @($all | Where-Object { $_.BaseName -notmatch ' - (AR|Mod)$' -and (Get-Translated $_.BaseName) } | ForEach-Object { $_.BaseName } | Select-Object -Unique)
  if (-not $copies -and -not $trans) { continue }   # a copy with no original stays a normal game

  # hide the copies in the game list
  if (Test-Path $gl) {
    $doc = New-Object Xml.XmlDocument; $doc.PreserveWhitespace = $true; $doc.LoadXml([IO.File]::ReadAllText($gl)); $changed = $false
    foreach ($c in $copies) {
      $rel = "./$($c.Name)"
      $node = $doc.SelectNodes('/gameList/game') | Where-Object { $_.path -eq $rel } | Select-Object -First 1
      if (-not $node) {
        $node = $doc.CreateElement('game'); $p = $doc.CreateElement('path'); $p.InnerText = $rel; [void]$node.AppendChild($p)
        $nm = $doc.CreateElement('name'); $nm.InnerText = $c.BaseName; [void]$node.AppendChild($nm); [void]$doc.DocumentElement.AppendChild($node)
      }
      if ($node.hidden -ne 'true') {
        $hd = $node.SelectSingleNode('hidden'); if (-not $hd) { $hd = $doc.CreateElement('hidden'); [void]$node.AppendChild($hd) }
        $hd.InnerText = 'true'; $changed = $true; "hidden: $($c.Name)"
      }
    }
    if ($changed) { [IO.File]::WriteAllText($gl, $doc.OuterXml, $utf8) }
  }

  # the cover of each visible game
  $groups = @($copies | Group-Object { $_.BaseName -replace ' - (AR|Mod)$', '' }); $has = @($groups | ForEach-Object { $_.Name })
  $groups += @($trans | Where-Object { $has -notcontains $_ } | ForEach-Object { [pscustomobject]@{ Name = $_; Group = @() } })
  foreach ($grp in $groups) {
    $base = $grp.Name
    $hasAR = [bool]($grp.Group | Where-Object { $_.BaseName -match ' - AR$' }) -or [bool](Get-Translated $base); $hasMod = [bool]($grp.Group | Where-Object { $_.BaseName -match ' - Mod$' })
    $media = Join-Path $es "downloaded_media\$($s.name)"; $cover = Join-Path $media "covers\$base.png"
    $bk = Join-Path $bkRoot $s.name; $orig = Join-Path $bk "covers\$base.png"
    if (-not (Test-Path -LiteralPath $orig)) {   # first time: keep the original media
      # (the cover may be a .jpg: kept as it is under the one name all look for, .png; every reader goes by what is in the file)
      $first = @('png', 'jpg' | ForEach-Object { Join-Path $media "covers\$base.$_" } | Where-Object { Test-Path -LiteralPath $_ })[0]
      if (-not $first) { continue }
      foreach ($k in 'covers', 'screenshots', 'titlescreens') {
        $f = if ($k -eq 'covers') { $first } else { Join-Path $media "$k\$base.png" }; if (-not (Test-Path -LiteralPath $f)) { continue }
        New-Item -ItemType Directory -Force (Join-Path $bk $k) | Out-Null; [IO.File]::Copy($f, (Join-Path $bk "$k\$base.png"), $true)
      }
    }
    $arCover = Join-Path $media "covers\$base - AR.png"
    $own = $hasAR -and (Test-Path -LiteralPath $arCover) -and ((Get-FileHash -LiteralPath $arCover).Hash -ne (Get-FileHash -LiteralPath $orig).Hash)
    # one word, never both: "- AR" -> "مترجمة", "- Mod" -> "معدّلة" (AR first when a game has both)
    $label = if ($hasAR) { $txtAR } elseif ($hasMod) { $txtMod } else { '' }
    $stamp = "v2|$own|$label"; $stampFile = Join-Path $bk "state\$base.txt"
    if ((Test-Path -LiteralPath $stampFile) -and [IO.File]::ReadAllText($stampFile) -eq $stamp) { continue }   # already made

    foreach ($k in 'covers', 'screenshots', 'titlescreens') {
      $f = Join-Path $media "$k\$base.png"; $o = Join-Path $bk "$k\$base.png"; if (-not (Test-Path -LiteralPath $o)) { continue }
      $a = Join-Path $media "$k\$base - AR.png"
      if ($own -and (Test-Path -LiteralPath $a)) { [IO.File]::Copy($a, $f, $true) } else { [IO.File]::Copy($o, $f, $true) }
    }
    if ($label) { $src = Join-Path $env:TEMP "cover-$([guid]::NewGuid()).png"; [IO.File]::Copy($cover, $src, $true); Add-Label $src $cover $label; Remove-Item -LiteralPath $src }
    # the same cover beside it as .jpg: it is the clean original now, and the one with the word is the .png
    $jpg = Join-Path $media "covers\$base.jpg"
    if ((Test-Path -LiteralPath $jpg) -and (Get-FileHash -LiteralPath $jpg).Hash -eq (Get-FileHash -LiteralPath $orig).Hash) { Remove-Item -LiteralPath $jpg }
    New-Item -ItemType Directory -Force (Join-Path $bk 'state') | Out-Null; [IO.File]::WriteAllText($stampFile, $stamp, $utf8)
    "cover: $base ($(if ($own) { 'own Arabic cover' } else { 'original' }) + label '$label')"
  }
}
