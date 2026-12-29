<#
  What is in a person's games folder, however they keep it (the setup's first step; Linux: linux/OasisPlay/Setup/GameDetect.cs, the same rules):
    GD-Scan <folder>   each folder inside -> which system, from
                         1. its name (ours, ES-DE's, Redump / No-Intro's long names, common short ones; "Nintendo\SNES" containers are looked into)
                         2. the kinds of game files in it (.sfc = SNES, .gba = GBA, .nsp = Switch...)
                         3. inside the files that several systems share: an ISO / BIN disc says its console (Sega's discs their name, GameCube / Wii
                            their magic number, PlayStation discs SYSTEM.CNF: BOOT2 = PS2, BOOT = PS1), a CHD its tracks (MODE2 = PS1, a DVD = PS2, GD-ROM = Dreamcast)
                       and the games lying loose (in the folder itself, in a folder of mixed systems, or a folder that is one game), each with its system
  Nothing is changed by GD-Scan.
#>
$global:GDAlias = [ordered]@{
  psx = 'ps1 psx playstation playstation1 sonyplaystation psone sonypsx'; ps2 = 'ps2 playstation2 sonyplaystation2'; ps3 = 'ps3 playstation3 sonyplaystation3'
  psp = 'psp playstationportable sonyplaystationportable'; switch = 'switch nintendoswitch nsw'; switch2 = 'switch2 nintendoswitch2 ns2'; wiiu = 'wiiu nintendowiiu'
  gc = 'gc gamecube ngc nintendogamecube gcn'; wii = 'wii nintendowii'; nes = 'nes famicom nintendoentertainmentsystem fc'
  snes = 'snes superfamicom supernintendo sfc supernintendoentertainmentsystem'; n64 = 'n64 nintendo64'; nds = 'nds ds nintendods'; n3ds = '3ds n3ds nintendo3ds'
  gb = 'gb gameboy nintendogameboy'; gbc = 'gbc gameboycolor nintendogameboycolor'; gba = 'gba gameboyadvance nintendogameboyadvance'
  genesis = 'genesis megadrive md segagenesis segamegadrive genesismegadrive'; sega32x = '32x sega32x'; segacd = 'segacd megacd segamegacd'
  saturn = 'saturn segasaturn'; dreamcast = 'dreamcast dc segadreamcast'; mastersystem = 'mastersystem sms segamastersystem markiii'
  gamegear = 'gamegear gg segagamegear'; msx = 'msx msx1 msx2 microsoftmsx'
  atari2600 = 'atari2600 2600 vcs atarivcs a2600'; atari7800 = 'atari7800 7800 a7800'; pcenginecd = 'pcenginecd tgcd tg16cd turbografxcd turbografx16cd pcecd pcengine turbografx16cdrom necpcenginecd necpcenginecdturbografxcd necturbografxcd'
  xbox360 = 'xbox360 x360 microsoftxbox360'; xbox = 'xbox microsoftxbox xboxoriginal ogxbox'; psvita = 'psvita vita playstationvita sonyplaystationvita sonypsvita'
  arcade = 'arcade fbneo finalburnneo fba finalburnalpha mame'
}
$global:GDName = @{}; foreach ($k in $global:GDAlias.Keys) { foreach ($a in $global:GDAlias[$k] -split ' ') { $global:GDName[$a] = $k } }
# extensions that belong to one system only
$global:GDExt = @{ '.nes' = 'nes'; '.fds' = 'nes'; '.unf' = 'nes'; '.unif' = 'nes'; '.sfc' = 'snes'; '.smc' = 'snes'; '.n64' = 'n64'; '.z64' = 'n64'; '.v64' = 'n64'; '.gb' = 'gb'; '.gbc' = 'gbc'; '.gba' = 'gba'; '.nds' = 'nds'
  '.3ds' = 'n3ds'; '.cci' = 'n3ds'; '.cia' = 'n3ds'; '.md' = 'genesis'; '.gen' = 'genesis'; '.smd' = 'genesis'; '.32x' = 'sega32x'; '.sms' = 'mastersystem'; '.gg' = 'gamegear'
  '.gdi' = 'dreamcast'; '.cdi' = 'dreamcast'; '.rvz' = 'gc'; '.gcz' = 'gc'; '.wia' = 'gc'; '.tgc' = 'gc'; '.zso' = 'ps2'; '.wbfs' = 'wii'; '.nsp' = 'switch'; '.xci' = 'switch'; '.nsz' = 'switch'; '.xcz' = 'switch'
  '.wua' = 'wiiu'; '.wux' = 'wiiu'; '.cso' = 'psp'; '.pbp' = 'psx'; '.mx1' = 'msx'; '.mx2' = 'msx'; '.a26' = 'atari2600'; '.a78' = 'atari7800'
  '.xex' = 'xbox360'; '.zar' = 'xbox360'; '.vpk' = 'psvita'; '.psvita' = 'psvita' }
# a game's main file (what counts as one game); .bin counts only without a .cue beside it
$global:GDMain = @($global:GDExt.Keys) + '.iso', '.chd', '.cue', '.m3u', '.bin', '.img', '.mdf', '.ecm', '.zip', '.7z', '.rom', '.dsk', '.cas', '.pkg'
# folders that are not games (a person's own extras, ours)
$global:GDSkip = 'updat|dlc|bios|firmware|^saves?$|states|screenshot|media|images|covers|boxart|manual|video|gamelist|^backups?$|amiibo'

function global:GD-Read($path, [long]$off, [int]$len) { try { $fs = [IO.File]::OpenRead($path); try { if ($fs.Length -lt $off + $len) { return $null }; $fs.Position = $off; $b = New-Object byte[] $len; [void]$fs.Read($b, 0, $len); , $b } finally { $fs.Close() } } catch { $null } }
function global:GD-Text($b) { if ($b) { [Text.Encoding]::ASCII.GetString([byte[]]@($b)) } else { "" } }
# an Xbox or Xbox 360 disc: the games part's mark, then its first program (default.xbe / default.xex); the same as NewConsoles.cs
function global:GD-Xbox($path) {
  foreach ($o in [long]0, 0x18300000L, 0xFD90000L, 0x2080000L, 2312634368L) {
    $b = GD-Read $path ($o + 0x10000) 28; if (-not $b -or (GD-Text $b[0..19]) -ne 'MICROSOFT*XBOX*MEDIA') { continue }
    $d = GD-Text (GD-Read $path ($o + [long][BitConverter]::ToUInt32($b, 20) * 2048) ([int][math]::Min([long][BitConverter]::ToUInt32($b, 24), 1MB)))
    if ($d -match 'default\.xbe') { return 'xbox' }; if ($d -match 'default\.xex') { return 'xbox360' }; return $null
  }
  $null
}
# a disc image (.iso 2048-byte sectors, .bin / .img 2352): its console, 'a/b' when it cannot tell between two, or $null
function global:GD-Disc($path) {
  $xb = GD-Xbox $path; if ($xb) { return $xb }
  foreach ($o in 0, 16) { $h = GD-Text (GD-Read $path $o 256); if ($h -match 'SEGA SEGASATURN') { return 'saturn' }; if ($h -match 'SEGADISCSYSTEM|SEGA SEGASCD|SEGA MEGA-CD') { return 'segacd' }; if ($h -match 'SEGA SEGAKATANA') { return 'dreamcast' } }
  $m = GD-Read $path 0x1C 4; if ($m -and $m[0] -eq 0xC2 -and $m[1] -eq 0x33 -and $m[2] -eq 0x9F -and $m[3] -eq 0x3D) { return 'gc' }
  $m = GD-Read $path 0x18 4; if ($m -and $m[0] -eq 0x5D -and $m[1] -eq 0x1C -and $m[2] -eq 0x9E -and $m[3] -eq 0xA3) { return 'wii' }
  # ISO 9660: the volume descriptor at sector 16, its root folder, and SYSTEM.CNF (PlayStation) / PSP_GAME / PS3_GAME in it
  foreach ($sz in 2048, 2352) {
    $pre = if ($sz -eq 2352) { 24 } else { 0 }   # (a raw sector: its data after a 24-byte header, PlayStation's mode 2)
    $pvd = GD-Read $path (16L * $sz + $pre) 2048; if (-not $pvd -or (GD-Text $pvd[1..5]) -ne 'CD001') { if ($sz -eq 2352) { $pre = 16; $pvd = GD-Read $path (16L * $sz + $pre) 2048 }; if (-not $pvd -or (GD-Text $pvd[1..5]) -ne 'CD001') { continue } }
    $sysId = (GD-Text $pvd[8..39]).Trim()
    $rootLba = [BitConverter]::ToUInt32($pvd, 156 + 2); $rootLen = [BitConverter]::ToUInt32($pvd, 156 + 10)
    $names = @{}; $dirSectors = [math]::Min(4, [math]::Ceiling($rootLen / 2048))
    for ($s = 0; $s -lt $dirSectors; $s++) {
      $d = GD-Read $path (([long]$rootLba + $s) * $sz + $pre) 2048; if (-not $d) { break }
      $i = 0; while ($i -lt 2048 -and $d[$i] -gt 0) { $l = $d[$i]; $nl = $d[$i + 32]; $n = GD-Text $d[($i + 33)..($i + 32 + $nl)]; $names[($n -replace ';1$', '').ToUpper()] = @([BitConverter]::ToUInt32($d, $i + 2), [BitConverter]::ToUInt32($d, $i + 10)); $i += $l }
    }
    if ($names.ContainsKey('PSP_GAME') -or $names.ContainsKey('UMD_DATA.BIN')) { return 'psp' }
    if ($names.ContainsKey('PS3_GAME') -or $names.ContainsKey('PS3_DISC.SFB')) { return 'ps3' }
    if ($names.ContainsKey('SYSTEM.CNF')) { $c = GD-Text (GD-Read $path ([long]$names['SYSTEM.CNF'][0] * $sz + $pre) ([math]::Min(512, [int]$names['SYSTEM.CNF'][1]))); if ($c -match 'BOOT2') { return 'ps2' }; if ($c -match 'BOOT') { return 'psx' } }
    if ($sysId -match 'PLAYSTATION') { return 'psx/ps2' }
    return $null
  }
  $null
}
# a CHD: its tracks (in the file's first bytes): one MODE2 data track = PS1, a DVD (or a big MODE1 track) = PS2, GD-ROM = Dreamcast, data + audio = Saturn or Sega CD
function global:GD-Chd($path) {
  $b = GD-Read $path 0 124; if (-not $b -or (GD-Text $b[0..7]) -ne 'MComprHD') { return $null }
  $meta = [UInt64]0; for ($k = 0x30; $k -lt 0x38; $k++) { $meta = ($meta -shl 8) + $b[$k] }
  $tracks = @(); $tags = @()
  for ($i = 0; $i -lt 100 -and $meta -gt 0; $i++) {
    $h = GD-Read $path ([long]$meta) 16; if (-not $h) { break }
    $tags += GD-Text $h[0..3]; $len = ([int]$h[5] -shl 16) + ([int]$h[6] -shl 8) + [int]$h[7]
    $next = [UInt64]0; for ($k = 8; $k -lt 16; $k++) { $next = ($next -shl 8) + $h[$k] }
    if ($tags[-1] -match '^CHT|^CHCD|^CHGT') { $tracks += GD-Text (GD-Read $path ([long]$meta + 16) ([math]::Min($len, 200))) }
    $meta = $next
  }
  if ($tags -match '^CHGD|^CHGT') { return 'dreamcast' }
  if ($tags -contains 'DVD ') { return 'ps2' }
  if (-not $tracks.Count) { return $null }
  if ($tracks[0] -match 'TYPE:MODE2') { return 'psx' }
  if ($tracks.Count -eq 1 -and $tracks[0] -match 'TYPE:MODE1 ' -and $tracks[0] -match 'FRAMES:(\d+)' -and [long]$matches[1] -gt 360000) { return 'ps2' }
  if ($tracks[0] -match 'TYPE:AUDIO' -and @($tracks | Where-Object { $_ -match 'TYPE:MODE1' }).Count) { return 'pcenginecd' }   # (the warning to stop, then the data)
  if (@($tracks | Where-Object { $_ -match 'TYPE:AUDIO' }).Count) { return 'saturn/segacd' }
  $null
}
# an arcade game: its short name is in the arcade list (arcade.txt) and no console's game is inside it (Setup\Arcade.cs)
$global:GDArcade = $null
$global:GDArcadeFile = @("$PSScriptRoot\..\GameLauncher\arcade.txt", "$PSScriptRoot\..\payload\Tools\GameLauncher\arcade.txt", "$PSScriptRoot\payload\Tools\GameLauncher\arcade.txt") | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
function global:GD-Arcade($f) {
  if ($null -eq $global:GDArcade) { $global:GDArcade = @{}; if ($global:GDArcadeFile) { foreach ($l in [IO.File]::ReadAllLines($global:GDArcadeFile)) { $p = $l.Split('|'); if ($p[1] -ne '*') { $global:GDArcade[$p[0]] = 1 } } } }
  if (-not $global:GDArcade[[IO.Path]::GetFileNameWithoutExtension($f.Name)]) { return $null }
  if ($f.Extension -eq '.zip') {
    try { Add-Type -AssemblyName System.IO.Compression.FileSystem; $z = [IO.Compression.ZipFile]::OpenRead($f.FullName)
      try { if (@($z.Entries | Where-Object { $_.Name -and $global:GDExt[[IO.Path]::GetExtension($_.Name).ToLower()] }).Count) { return $null } } finally { $z.Dispose() } } catch { return $null }
  }
  'arcade'
}
# one game file: its system ('a/b' when two are possible), from its extension, then its inside; the name can settle a/b ("(Saturn)" in it)
function global:GD-File($f) {
  $x = $f.Extension.ToLower()
  $s = $global:GDExt[$x]
  if (-not $s) {
    switch ($x) {
      '.chd' { $s = GD-Chd $f.FullName }
      { $_ -in '.zip', '.7z' } { $s = GD-Arcade $f; if (-not $s -and $f.Name -match 'PCS[A-Z]\d{5}') { $s = 'psvita' } }
      '.pkg' { if ((GD-Text (GD-Read $f.FullName 0x30 36)) -match 'PCS[A-Z]\d{5}') { $s = 'psvita' } }
      { $_ -in '.iso', '.bin', '.img', '.mdf' } { $s = GD-Disc $f.FullName }
      '.cue' { $r = [regex]::Match((Get-Content -LiteralPath $f.FullName -TotalCount 20 -ErrorAction SilentlyContinue) -join "`n", 'FILE\s+"([^"]+)"'); if ($r.Success) { $p = Join-Path $f.DirectoryName $r.Groups[1].Value; if (Test-Path -LiteralPath $p) { $s = GD-File (Get-Item -LiteralPath $p) } } }
      '.m3u' { $l = @(Get-Content -LiteralPath $f.FullName -TotalCount 5 -ErrorAction SilentlyContinue | Where-Object { $_ -and $_ -notmatch '^#' })[0]; if ($l) { $p = Join-Path $f.DirectoryName $l.Trim(); if (Test-Path -LiteralPath $p) { $s = GD-File (Get-Item -LiteralPath $p) } } }
    }
  }
  if ($s -match '/') { foreach ($k in $s -split '/') { if ($f.Name -match "\(($(@($global:GDAlias[$k] -split ' ') -join '|'))\)") { return $k } } }
  $s
}
function global:GD-Key($name) { ($name.ToLower() -replace '[^a-z0-9]', '') }
function global:GD-ByName($name) {
  $k = GD-Key $name; if ($global:GDName[$k]) { return $global:GDName[$k] }
  foreach ($a in $global:GDName.Keys | Sort-Object Length -Descending) { if ($a.Length -ge 5 -and $k.Contains($a)) { return $global:GDName[$a] } }   # "Sony - PlayStation 2 (Redump)"
  $null
}
# the main files of a folder's games (a .cue's .bin, a .gdi's tracks, a .m3u's discs are part of it, not games of their own)
function global:GD-Games($files) {
  $inside = @{}
  foreach ($f in $files | Where-Object { $_.Extension -in '.cue', '.gdi', '.m3u' }) {
    $t = try { [IO.File]::ReadAllText($f.FullName) } catch { '' }
    foreach ($m in [regex]::Matches($t, '(?m)(?:FILE\s+"([^"]+)"|^\s*\d+\s+\d+\s+\d+\s+\d+\s+"?([^"\r\n]+?)"?\s+\d+\s*$|^([^#\r\n][^\r\n]*\.(?:chd|cue|iso|bin|gdi|cdi))\s*$)')) {
      $n = @(@($m.Groups[1].Value, $m.Groups[2].Value, $m.Groups[3].Value) | Where-Object { $_ })[0]; if ($n) { $inside[(Join-Path $f.DirectoryName $n.Trim()).ToLower()] = 1 } }
  }
  @($files | Where-Object { $_.Extension.ToLower() -in $global:GDMain -and -not $inside[$_.FullName.ToLower()] -and -not ($_.Extension -eq '.bin' -and (Test-Path -LiteralPath ([IO.Path]::ChangeExtension($_.FullName, '.cue')))) })
}
# a folder that is one PS3 / Wii U game (PS3_GAME, or code\*.rpx)
function global:GD-GameDir($d) {
  if (Test-Path -LiteralPath (Join-Path $d.FullName 'PS3_GAME')) { return 'ps3' }
  if (Test-Path -LiteralPath (Join-Path $d.FullName 'USRDIR\EBOOT.BIN')) { return 'ps3' }
  if (@(Get-ChildItem -LiteralPath (Join-Path $d.FullName 'code') -Filter *.rpx -ErrorAction SilentlyContinue).Count) { return 'wiiu' }
  $null
}

function global:GD-Scan($dir, [int]$maxFiles = 20000) {
  $folders = New-Object Collections.Generic.List[object]; $loose = New-Object Collections.Generic.List[object]
  if (-not (Test-Path -LiteralPath $dir)) { return [pscustomobject]@{ Folders = $folders; Loose = $loose } }
  $dir = (Get-Item -LiteralPath $dir).FullName   # (its full name: a short 8.3 path would cut the folder names wrong)
  $sniffed = 0
  $addLoose = { param($paths, $main, $sys, $from) $loose.Add([pscustomobject]@{ Name = [IO.Path]::GetFileNameWithoutExtension($main); Paths = @($paths); System = $sys; From = $from }) }
  # files directly in the games folder: loose games
  $top = @(Get-ChildItem -LiteralPath $dir -File -ErrorAction SilentlyContinue)
  foreach ($g in GD-Games $top) { $s = if ($sniffed++ -lt 400) { GD-File $g } else { $global:GDExt[$g.Extension.ToLower()] }; & $addLoose (GD-Companions $g $top) $g.FullName $s $dir }
  $queue = New-Object Collections.Generic.Queue[object]; foreach ($d in Get-ChildItem -LiteralPath $dir -Directory -ErrorAction SilentlyContinue) { $queue.Enqueue(@($d, 0)) }
  while ($queue.Count) {
    $d, $depth = $queue.Dequeue()
    $rel = $d.FullName.Substring($dir.TrimEnd('\', '/').Length + 1)
    if ($d.Name -match $global:GDSkip) { $folders.Add([pscustomobject]@{ Path = $d.FullName; Name = $rel; System = $null; How = 'skip'; Games = 0 }); continue }
    $gd = GD-GameDir $d; if ($gd) { & $addLoose @($d.FullName) $d.FullName $gd $dir; continue }   # one PS3 / Wii U game lying loose
    $byName = GD-ByName $d.Name
    $files = @(Get-ChildItem -LiteralPath $d.FullName -Recurse -File -Depth 3 -ErrorAction SilentlyContinue | Select-Object -First $maxFiles)
    $games = GD-Games $files
    $subGames = @(Get-ChildItem -LiteralPath $d.FullName -Directory -ErrorAction SilentlyContinue | Where-Object { GD-GameDir $_ })   # PS3 / Wii U games are folders
    # a container ("Nintendo" with SNES, N64... in it): look inside instead
    if (-not $byName -and $depth -lt 2 -and @(Get-ChildItem -LiteralPath $d.FullName -Directory -ErrorAction SilentlyContinue | Where-Object { GD-ByName $_.Name }).Count -ge 1) {
      foreach ($c in Get-ChildItem -LiteralPath $d.FullName -Directory -ErrorAction SilentlyContinue) { $queue.Enqueue(@($c, ($depth + 1))) }
      $direct = @(GD-Games @(Get-ChildItem -LiteralPath $d.FullName -File -ErrorAction SilentlyContinue))
      foreach ($g in $direct) { & $addLoose (GD-Companions $g @(Get-ChildItem -LiteralPath $d.FullName -File)) $g.FullName (GD-File $g) $d.FullName }
      continue
    }
    # what its games are: unique extensions first, then the inside of up to 12 discs
    $vote = @{}; $n = 0
    foreach ($g in $games) { $s = $global:GDExt[$g.Extension.ToLower()]; if (-not $s -and $n -lt 12 -and $sniffed -lt 400) { $s = GD-File $g; $n++; $sniffed++ }; if ($s) { $vote[$s] = 1 + [int]$vote[$s] } }
    foreach ($sg in $subGames) { $s = GD-GameDir $sg; $vote[$s] = 1 + [int]$vote[$s] }
    $count = $games.Count + $subGames.Count
    # a disc that could be one of two ("saturn/segacd") counts for both
    $score = @{}; foreach ($k in $vote.Keys) { foreach ($s1 in $k -split '/') { $score[$s1] = $vote[$k] + [int]$score[$s1] } }
    $best = @($score.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 1)[0]
    $sure = [int]($vote.Values | Measure-Object -Sum).Sum
    if ($byName) { $folders.Add([pscustomobject]@{ Path = $d.FullName; Name = $rel; System = $byName; How = 'name'; Games = $count }); continue }
    if ($count -eq 0) { $folders.Add([pscustomobject]@{ Path = $d.FullName; Name = $rel; System = $null; How = 'empty'; Games = 0 }); continue }
    # one game in a folder of its own (a .cue with its .bin, a .m3u with its discs): a loose game
    if ($count -eq 1 -and -not $subGames.Count) { & $addLoose @($d.FullName) $games[0].FullName (GD-File $games[0]) $dir; continue }
    if ($best -and $best.Value -ge [math]::Ceiling($sure * 0.8) -and $best.Value -ge [math]::Ceiling($count * 0.6)) { $folders.Add([pscustomobject]@{ Path = $d.FullName; Name = $rel; System = $best.Name; How = 'files'; Games = $count }); continue }
    # many systems mixed in one folder: its games are loose (each sorted by itself)
    $folders.Add([pscustomobject]@{ Path = $d.FullName; Name = $rel; System = $null; How = 'mixed'; Games = $count })
    foreach ($g in $games) { & $addLoose (GD-Companions $g $files) $g.FullName (GD-File $g) $d.FullName }
  }
  [pscustomobject]@{ Folders = $folders; Loose = $loose }
}
# a loose game's own files: the main one, what a .cue / .gdi / .m3u names, and files with the same name (.sbi, .sub, .ccd...)
function global:GD-Companions($g, $all) {
  $set = @($g.FullName)
  if ($g.Extension -in '.cue', '.gdi', '.m3u') {
    $t = try { [IO.File]::ReadAllText($g.FullName) } catch { '' }
    foreach ($m in [regex]::Matches($t, '(?m)(?:FILE\s+"([^"]+)"|^\s*\d+\s+\d+\s+\d+\s+\d+\s+"?([^"\r\n]+?)"?\s+\d+\s*$|^([^#\r\n][^\r\n]*\.(?:chd|cue|iso|bin|gdi|cdi))\s*$)')) {
      $n = @(@($m.Groups[1].Value, $m.Groups[2].Value, $m.Groups[3].Value) | Where-Object { $_ })[0]; if ($n) { $p = Join-Path $g.DirectoryName $n.Trim(); if (Test-Path -LiteralPath $p) { $set += (Get-Item -LiteralPath $p).FullName } } }
  }
  $stem = [IO.Path]::GetFileNameWithoutExtension($g.Name)
  $set += @($all | Where-Object { $_.DirectoryName -eq $g.DirectoryName -and [IO.Path]::GetFileNameWithoutExtension($_.Name) -eq $stem } | ForEach-Object FullName)
  @($set | Select-Object -Unique)
}
