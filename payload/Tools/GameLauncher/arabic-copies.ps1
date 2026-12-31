# Other versions next to a game: "<game> - AR.<ext>" (translated) and "<game> - Mod.<ext>" (modded).
# They are hidden in the game lists (the launcher asks which version). When the AR copy has its own cover (a different picture), that cover,
# screenshot and title screen are shown for the game; its originals are kept in Backup\arabic-covers (once). The words on the covers
# (the language, modded) are drawn by the games window, never into the pictures (Library/CoverMark.cs).
# Runs in the install (Install-Steps.ps1). At each start, and on Linux: GameList.Labels (the same pictures and notes; change both). That one
# also takes the green band of the versions before 0.34.0 out of the pictures (notes that start with v2): those are left to it.
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$es = Join-Path $root 'ES-DE\ES-DE'
$bkRoot = Join-Path $root 'Backup\arabic-covers'
[xml]$sys = [IO.File]::ReadAllText((Join-Path $es 'custom_systems\es_systems.xml'))
$utf8 = New-Object Text.UTF8Encoding $false

foreach ($s in $sys.systemList.system) {
  $dir = $s.path.Replace('%ROMPATH%', (Join-Path $root 'Games'))
  if (-not (Test-Path -LiteralPath $dir)) { continue }
  $gl = Join-Path $es "gamelists\$($s.name)\gamelist.xml"
  $all = @(Get-ChildItem -LiteralPath $dir -File); $names = @{}; foreach ($f in $all) { $names[$f.BaseName] = $true }
  # a copy counts when the game itself is there in any format (the copy may be .cue/.bin while the game is .chd)
  $copies = @($all | Where-Object { $_.BaseName -match ' - (AR|Mod)$' -and $names.ContainsKey(($_.BaseName -replace ' - (AR|Mod)$', '')) })
  if (-not $copies) { continue }   # a copy with no original stays a normal game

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
  foreach ($ar in @($copies | Where-Object { $_.BaseName -match ' - AR$' } | ForEach-Object { $_.BaseName } | Select-Object -Unique)) {
    $base = $ar -replace ' - AR$', ''
    $media = Join-Path $es "downloaded_media\$($s.name)"; $cover = Join-Path $media "covers\$base.png"
    $bk = Join-Path $bkRoot $s.name; $orig = Join-Path $bk "covers\$base.png"; $arCover = Join-Path $media "covers\$base - AR.png"
    if (-not (Test-Path -LiteralPath $arCover)) { continue }
    if (-not (Test-Path -LiteralPath $orig)) {   # first time: keep the original media
      # (the cover may be a .jpg: kept as it is under the one name all look for, .png; every reader goes by what is in the file)
      $first = @('png', 'jpg' | ForEach-Object { Join-Path $media "covers\$base.$_" } | Where-Object { Test-Path -LiteralPath $_ })[0]
      if (-not $first) { continue }
      foreach ($k in 'covers', 'screenshots', 'titlescreens') {
        $f = if ($k -eq 'covers') { $first } else { Join-Path $media "$k\$base.png" }; if (-not (Test-Path -LiteralPath $f)) { continue }
        New-Item -ItemType Directory -Force (Join-Path $bk $k) | Out-Null; [IO.File]::Copy($f, (Join-Path $bk "$k\$base.png"), $true)
      }
    }
    $own = (Get-FileHash -LiteralPath $arCover).Hash -ne (Get-FileHash -LiteralPath $orig).Hash
    $stamp = "v3|$own"; $stampFile = Join-Path $bk "state\$base.txt"; $was = $(if (Test-Path -LiteralPath $stampFile) { [IO.File]::ReadAllText($stampFile) } else { '' })
    if ($was -eq $stamp -or $was -like 'v2*' -or (-not $was -and -not $own)) { continue }   # as it should be, or the band is still in it

    foreach ($k in 'covers', 'screenshots', 'titlescreens') {
      $f = Join-Path $media "$k\$base.png"; $o = Join-Path $bk "$k\$base.png"; if (-not (Test-Path -LiteralPath $o)) { continue }
      $a = Join-Path $media "$k\$base - AR.png"
      if ($own -and (Test-Path -LiteralPath $a)) { [IO.File]::Copy($a, $f, $true) } else { [IO.File]::Copy($o, $f, $true) }
    }
    # the same cover beside it as .jpg: the .png is the one shown
    $jpg = Join-Path $media "covers\$base.jpg"
    if ((Test-Path -LiteralPath $jpg) -and (Get-FileHash -LiteralPath $jpg).Hash -eq (Get-FileHash -LiteralPath $orig).Hash) { Remove-Item -LiteralPath $jpg }
    New-Item -ItemType Directory -Force (Join-Path $bk 'state') | Out-Null; [IO.File]::WriteAllText($stampFile, $stamp, $utf8)
    "cover: $base ($(if ($own) { 'own Arabic cover' } else { 'original' }))"
  }
}
