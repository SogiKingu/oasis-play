# Builds the in-game cheat lists (cheats\menus\<emulator>.json) for the games on disk:
# one cheat per purpose, English / Arabic names. Also writes the tidied cheat files the emulators read.
# Safe to run again after adding games.
param([string[]]$Only, [string]$Root = (Split-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -Parent))
$R = $Root.TrimEnd('\'); $EM = "$R\Emulators"; $GM = "$R\Games"
. "$PSScriptRoot\CheatLib.ps1"
$ErrorActionPreference = 'Stop'
$menus = Join-Path $PSScriptRoot 'menus'; New-Item -ItemType Directory -Force $menus | Out-Null
$OFF = @{ en = 'Off'; ar = 'إيقاف'; codes = @() }
function OnOff($en, $ar, $codes) { [ordered]@{ en = $en; ar = $ar; opts = @($OFF, @{ en = 'On'; ar = 'تشغيل'; codes = @($codes) }) } }
function Multi($en, $ar, $opts) { [ordered]@{ en = $en; ar = $ar; opts = @($OFF) + @($opts | ForEach-Object { @{ en = $_[0]; ar = $_[1]; codes = @($_[2]) } }) } }
function Save-Menu($emu, $db) { $j = $db | ConvertTo-Json -Depth 8 -Compress; if ($emu -eq 'dolphin') { $j = [regex]::Replace($j, '"G:\$([^"]*?)\s*\[[^\]"]*\]"', '"G:$$$1"') }; Write-Utf8 (Join-Path $menus "$emu.json") $j; "{0}: {1} games" -f $emu, $db.Count }
# the games on disk with their numbers (game-files.ps1)
$scan = @(); $gfj = "$R\Tools\game-files.json"; if (Test-Path $gfj) { $scan = @(((Read-Utf8 $gfj) | ConvertFrom-Json).games) }
function Key($p) { [IO.Path]::GetFileNameWithoutExtension($p).ToLower() }
function Want($emu) { -not $Only -or $Only -contains $emu }

# ================= PS2 (PCSX2): the .pnach files are already tidied =================
if (Want 'pcsx2') { try {
  # a downloaded <CRC>.pnach -> cheats\<SERIAL>_<CRC>.pnach with one cheat per purpose, "English / Arabic" names (PCSX2 shows each [name], the menu turns them on)
  $ps2Mark = '// tidied from the PS2 cheats collection'
  function Tidy-Ps2($src, $dst, $gamePath) {
    $groups = [ordered]@{}; $cur = $null; $title = ''
    foreach ($l in ((Read-Utf8 $src) -split "`r?`n")) {
      if ($l -match '^gametitle=(.*)$') { $title = $matches[1].Trim(); continue }
      if ($l -match '^\[(.+)\]\s*$') { $cur = $matches[1].Trim(); continue }
      if ($cur -and $l -match '^\s*patch\s*=') { if (-not $groups.Contains($cur)) { $groups[$cur] = @() }; $groups[$cur] += $l.Trim() }
    }
    $picked = [ordered]@{}
    foreach ($k in $groups.Keys) { $c = Get-CheatCat (($k -split '\\')[-1]); if ($c -and -not $picked.Contains($c)) { $picked[$c] = $groups[$k] } }
    if (-not $picked.Count) { return $false }
    $sb = New-Object Text.StringBuilder; [void]$sb.AppendLine("$ps2Mark (github.com/xs1l3n7x/pcsx2_cheats_collection): one cheat per purpose")
    [void]$sb.AppendLine("gametitle=$(if ($title) { $title } else { [IO.Path]::GetFileNameWithoutExtension($gamePath) })")
    foreach ($k in (Sort-Cats $picked.Keys)) { [void]$sb.AppendLine(); [void]$sb.AppendLine("[$($k -replace '\|', ' / ')]"); foreach ($l in $picked[$k]) { [void]$sb.AppendLine($l) } }
    [void][IO.Directory]::CreateDirectory((Split-Path $dst)); Write-Utf8 $dst $sb.ToString(); $true
  }
  # the PS2 games with their number and CRC from the game files scan (PCSX2's own game list, plus what the launcher noted after a game was played:
  # on a new PC PCSX2 may not have listed the games yet, so a game gets its list after it is played once)
  $db = [ordered]@{}
  foreach ($x in $scan | Where-Object { $_.system -eq 'ps2' -and $_.id -match '^[A-Z]{4}-\d{3,5}$' -and $_.crc -match '^[0-9A-Fa-f]{8}$' }) {
    $path = Join-Path $R $x.file; $ser = $x.id; $crc = $x.crc.ToUpper()
    $id = "${ser}_$crc"; $pn = "$EM\PCSX2\cheats\$id.pnach"
    # no tidied file yet (or one made from the collection, refreshed): from the downloaded community collection (Update-Cheats.ps1)
    $fromDb = "$EM\PCSX2\cheats-db\$crc.pnach"
    if ((Test-Path $fromDb) -and (-not (Test-Path $pn) -or (Read-Utf8 $pn).StartsWith($ps2Mark))) { [void](Tidy-Ps2 $fromDb $pn $path) }
    if (-not (Test-Path $pn)) { continue }
    $names = @([regex]::Matches((Read-Utf8 $pn), '(?m)^\[(.+?)\]\s*$') | ForEach-Object { $_.Groups[1].Value })
    $order = @($CheatCats.Values)
    $items = @($names | Sort-Object { [array]::IndexOf($order, ($_ -replace ' / ', '|')) } | ForEach-Object { $p = $_ -split ' / ', 2; OnOff $p[0] $p[-1] $_ })
    if ($items.Count) { $db[(Key $path)] = [ordered]@{ emu = 'pcsx2'; mode = 'state'; target = @{ inis = @("$EM\PCSX2\gamesettings\$id.ini") }; items = $items } }
  }
  Save-Menu 'pcsx2' $db
} catch { "pcsx2: $($_.Exception.Message)" } }

# ================= PS1 (DuckStation): tidy the built-in list into cheats\SERIAL.cht =================
if (Want 'duckstation') { try {
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  $zip = [IO.Compression.ZipFile]::OpenRead("$EM\DuckStation\resources\cheats.zip")
  $zipIdx = @{}; foreach ($e in $zip.Entries) { $zipIdx[[IO.Path]::GetFileNameWithoutExtension($e.Name).ToUpper()] = $e }
  $dsCache = "$EM\DuckStation\cache\gamelist.cache"; $t = if (Test-Path $dsCache) { [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($dsCache)) } else { '' }   # (not there until DuckStation listed the games)
  $serialOf = @{}
  foreach ($m in [regex]::Matches($t, '([A-Z]:\\[^\x00-\x1f]+?\.(?:chd|cue|bin|iso|m3u|pbp))[\x00-\x1f]{1,8}([A-Z]{4}-\d{5})')) { $serialOf[$m.Groups[1].Value.ToLower()] = $m.Groups[2].Value }
  $userCht = "$EM\DuckStation\cheats"; $bk = "$R\Backup\mods\PS1 cheats (original)"
  $made = @{}
  function Tidy-Ps1($ser) {
    if ($made.ContainsKey($ser)) { return $made[$ser] }
    $dst = Join-Path $userCht "$ser.cht"; $src = $null
    if ((Test-Path $dst) -and -not ((Read-Utf8 $dst) -match '^// tidied')) { New-Item -ItemType Directory -Force $bk | Out-Null; Copy-Item $dst (Join-Path $bk "$ser.cht") -Force; $src = Read-Utf8 $dst }
    elseif (Test-Path (Join-Path $bk "$ser.cht")) { $src = Read-Utf8 (Join-Path $bk "$ser.cht") }
    elseif ($zipIdx.ContainsKey($ser)) { $r = New-Object IO.StreamReader($zipIdx[$ser].Open()); $src = $r.ReadToEnd(); $r.Close() }
    if (-not $src) { $made[$ser] = @(); return @() }
    $picked = [ordered]@{}; $cur = $null; $body = @()
    $flush = { if ($cur) { $c = Get-CheatCat $cur; if ($c -and -not $picked.Contains($c) -and ($body | Where-Object { $_ -match '^[0-9A-Fa-f]{8} [0-9A-Fa-f?]{4}' })) { $picked[$c] = $body } } }
    foreach ($l in ($src -split "`r?`n")) {
      if ($l -match '^\[(.+)\]\s*$') { & $flush; $cur = $matches[1]; $body = @(); continue }
      if ($cur -and $l.Trim() -and $l -notmatch '^\s*;') { $body += $l }
    }
    & $flush
    $sb = New-Object Text.StringBuilder; [void]$sb.AppendLine("// tidied: one cheat per purpose (original in $bk or DuckStation's own list)")
    $names = @()
    foreach ($k in (Sort-Cats $picked.Keys)) { $n = $k -replace '\|', ' / '; $names += $n; [void]$sb.AppendLine(); [void]$sb.AppendLine("[$n]"); foreach ($l in $picked[$k]) { [void]$sb.AppendLine($l) } }
    if ($names.Count) { Write-Utf8 $dst $sb.ToString() }
    $made[$ser] = $names; return $names
  }
  $db = [ordered]@{}
  foreach ($f in Get-ChildItem "$GM\PS1" -File | Where-Object { $_.Extension -in '.chd', '.cue', '.m3u', '.pbp', '.iso' }) {
    $discs = if ($f.Extension -eq '.m3u') { @(Get-Content -LiteralPath $f.FullName | Where-Object { $_.Trim() } | ForEach-Object { Join-Path $f.DirectoryName $_.Trim() }) } else { @($f.FullName) }
    $sers = @($discs | ForEach-Object { $serialOf[$_.ToLower()] } | Where-Object { $_ } | Select-Object -Unique)
    if (-not $sers) { $sid = @($scan | Where-Object { $_.system -eq 'psx' -and (Join-Path $R $_.file) -eq $f.FullName -and $_.id -match '^[A-Z]{4}-\d{5}$' } | ForEach-Object id); if ($sid) { $sers = @($sid[0]) } }   # the number from the game files scan (noted by the launcher)
    if (-not $sers) { continue }
    $names = @(Tidy-Ps1 $sers[0]); foreach ($s in $sers | Select-Object -Skip 1) { [void](Tidy-Ps1 $s) }
    if (-not $names.Count) { continue }
    $items = @($names | ForEach-Object { $p = $_ -split ' / ', 2; OnOff $p[0] $p[1] $_ })
    $db[(Key $f.Name)] = [ordered]@{ emu = 'duckstation'; mode = 'state'; target = @{ inis = @($sers | ForEach-Object { "$EM\DuckStation\gamesettings\$_.ini" }) }; items = $items }
  }
  $zip.Dispose()
  Save-Menu 'duckstation' $db
} catch { "duckstation: $($_.Exception.Message)" } }

# ================= RetroArch (NES, SNES, Genesis, Sega CD, 32X, N64, Saturn, Dreamcast, DS, MSX) =================
if (Want 'retroarch') { try {
  # game folder | libretro cheat database folder(s) | the core's name (RetroArch loads cheats\<core>\<content name>.cht)
  $sys = @(
    @('NES', 'Nintendo - Nintendo Entertainment System', 'Mesen'),
    @('SNES', 'Nintendo - Super Nintendo Entertainment System', 'Snes9x'),
    @('Genesis', 'Sega - Mega Drive - Genesis', 'Genesis Plus GX'),
    @('Sega CD', 'Sega - Mega-CD - Sega CD', 'Genesis Plus GX'),
    @('Sega 32X', 'Sega - 32X', 'PicoDrive'),
    @('N64', 'Nintendo - Nintendo 64', 'Mupen64Plus-Next'),
    @('Saturn', 'Sega - Saturn', 'Beetle Saturn'),
    @('Dreamcast', 'Sega - Dreamcast', 'Flycast'),
    @('DS', 'Nintendo - Nintendo DS', 'melonDS DS'),
    @('MSX', 'Microsoft - MSX|Microsoft - MSX2', 'blueMSX'),
    @('PSP', 'Sony - PlayStation Portable', 'PPSSPP'),
    @('Game Boy', 'Nintendo - Game Boy', 'mGBA'),
    @('Game Boy Color', 'Nintendo - Game Boy Color', 'mGBA'),
    @('GBA', 'Nintendo - Game Boy Advance', 'mGBA'),
    @('Master System', 'Sega - Master System - Mark III', 'Genesis Plus GX'),
    @('Game Gear', 'Sega - Game Gear', 'Gearsystem'),
    @('Atari 2600', 'Atari - 2600', 'Stella'),
    @('Atari 7800', 'Atari - 7800', 'ProSystem'),
    @('TurboGrafx-CD', 'NEC - PC Engine CD - TurboGrafx-CD', 'Beetle PCE Fast'),
    @('Arcade', 'FBNeo - Arcade Games', 'FinalBurn Neo'))
  function Norm($s) { ($s -replace '\(.*?\)|\[.*?\]', '' -replace '[^a-zA-Z0-9]', '').ToLower() }
  # the real game names (ES-DE's list, read by the game files scan): many files have short names (MSX "antadv.rom")
  $realName = @{}; $idOf = @{}
  $gf = "$R\Tools\game-files.json"
  if (Test-Path $gf) { foreach ($x in ((Read-Utf8 $gf) | ConvertFrom-Json).games) { $fp = (Join-Path $R $x.file).ToLower(); if ($x.name) { $realName[$fp] = $x.name }; if ($x.id) { $idOf[$fp] = $x.id } } }
  $db = [ordered]@{}
  foreach ($s in $sys) {
    $outDir = "$EM\RetroArch\cheats\$($s[2])"
    $dbDirs = @($s[1] -split '\|' | ForEach-Object { "$EM\RetroArch\cheats\$_" } | Where-Object { Test-Path -LiteralPath $_ })
    if (-not $dbDirs -or -not (Test-Path -LiteralPath "$GM\$($s[0])")) { continue }
    New-Item -ItemType Directory -Force $outDir | Out-Null
    # several files can share a name (regions, hacks): prefer USA, then the one with the most cheats
    $idx = @{}; $score = @{}; $bySer = @{}   # PSP lists are named with the game number: "... [US] [ULUS-10277].cht"
    foreach ($c in Get-ChildItem -LiteralPath $dbDirs -File) {
      $n = Norm $c.BaseName; $sc = $c.Length + $(if ($c.BaseName -match '\((USA|U|USA, Europe|World)\)|\[U\]') { 1e9 } else { 0 }) - $(if ($c.BaseName -match 'hack|rumble|\(Beta|\(Proto') { 2e9 } else { 0 })
      if (-not $idx.ContainsKey($n) -or $sc -gt $score[$n]) { $idx[$n] = $c.FullName; $score[$n] = $sc }
      if ($c.BaseName -match '\[([A-Z]{4}-\d{5})\]' -and -not $bySer[$matches[1]]) { $bySer[$matches[1]] = $c.FullName }
    }
    $find = { param($n) if (-not $n) { return $null }; $h = $idx[$n]; if (-not $h -and $n.Length -gt 3) { $k = $idx.Keys | Where-Object { $_.Length -gt 3 -and ($_.StartsWith($n) -or $n.StartsWith($_)) -and [Math]::Abs($_.Length - $n.Length) -le 12 } | Sort-Object { [Math]::Abs($_.Length - $n.Length) } | Select-Object -First 1; if ($k) { $h = $idx[$k] } }; $h }
    $games = @(Get-ChildItem -LiteralPath "$GM\$($s[0])" | Where-Object { $_.PSIsContainer -or $_.Extension -notin '.sav', '.txt', '.xml', '.srm', '.bin', '.cht' })
    foreach ($g in $games) {
      $hit = $null; $ser = $idOf[$g.FullName.ToLower()]; if ($ser -match '^[A-Z]{4}-\d{5}$') { $hit = $bySer[$ser] }
      if (-not $hit) { $hit = & $find (Norm $g.BaseName) }
      if (-not $hit) { $hit = & $find (Norm $realName[$g.FullName.ToLower()]) }
      if (-not $hit) { continue }
      # every cheat with all its fields: a code ("cheatN_code") or an address and value for RetroArch to write itself (Dreamcast, MSX...)
      $fields = @{}
      foreach ($m in [regex]::Matches((Read-Utf8 $hit), '(?m)^cheat(\d+)_(\w+)\s*=\s*"?(.*?)"?\s*$')) { $i = [int]$m.Groups[1].Value; if (-not $fields[$i]) { $fields[$i] = [ordered]@{} }; $fields[$i][$m.Groups[2].Value] = $m.Groups[3].Value }
      $picked = [ordered]@{}
      foreach ($i in ($fields.Keys | Sort-Object)) {
        $f = $fields[$i]; if (-not $f.desc) { continue }
        $usable = $f.code -or ($f.handler -eq '1' -and $f.address -and $f.address -ne '0')
        $c = Get-CheatCat $f.desc
        if ($c -and $usable -and -not $picked.Contains($c)) { $picked[$c] = $f }
      }
      if (-not $picked.Count) { continue }
      $contents = if ($g.PSIsContainer) { @(Get-ChildItem -LiteralPath $g.FullName -Recurse -File | Where-Object { $_.Extension -in '.cue', '.iso', '.chd', '.cdi', '.gdi' }) } else { @($g) }
      $items = @(); $j = 0
      $sb = New-Object Text.StringBuilder; [void]$sb.AppendLine("cheats = $($picked.Count)")
      foreach ($k in (Sort-Cats $picked.Keys)) {
        $p = $k -split '\|'; $f = $picked[$k]; [void]$sb.AppendLine()
        [void]$sb.AppendLine("cheat${j}_desc = `"$($p[0])`"")
        foreach ($key in $f.Keys) { if ($key -notin 'desc', 'enable') { [void]$sb.AppendLine("cheat${j}_$key = `"$($f[$key])`"") } }
        [void]$sb.AppendLine("cheat${j}_enable = `"false`"")
        $items += OnOff $p[0] $p[1] "$j"; $j++
      }
      foreach ($c in $contents) {
        $cht = Join-Path $outDir "$($c.BaseName).cht"
        $old = if (Test-Path -LiteralPath $cht) { Read-Utf8 $cht } else { '' }
        $new = $sb.ToString()
        # keep what was on
        if ($old) { foreach ($m in [regex]::Matches($old, '(?m)^cheat(\d+)_desc\s*=\s*"(.*)"')) { if ($old -match "(?m)^cheat$($m.Groups[1].Value)_enable\s*=\s*`"?true") { $new = [regex]::Replace($new, "(?s)(cheat(\d+)_desc = `"$([regex]::Escape($m.Groups[2].Value))`".*?cheat\2_enable = )`"false`"", '$1"true"') } } }
        Write-Utf8 $cht $new
        $db[(Key $c.Name)] = [ordered]@{ emu = 'retroarch'; mode = 'live'; target = @{ cht = $cht }; items = $items }
      }
      if ($g.PSIsContainer -and $contents) { $db[$g.Name.ToLower()] = $db[(Key $contents[0].Name)] }
    }
  }
  Save-Menu 'retroarch' $db
} catch { "retroarch: $($_.Exception.Message)" } }

# ================= GameCube / Wii (Dolphin): hand-picked =================
if (Want 'dolphin') { try {
  $ud = "$EM\Dolphin\User\GameSettings"
  $db = [ordered]@{}
  $db['mario party 5 (usa)'] = [ordered]@{ emu = 'dolphin'; mode = 'state'; target = @{ ini = "$ud\GP5E01.ini" }; items = @(
      (OnOff 'Unlock Everything' 'فتح كل شي' @('G:$QOL - Unlock Everything', 'A:$All Mini-Games Unlocked [Datel]')),
      (OnOff 'Infinite Coins (P1)' 'فلوس لا نهائية (اللاعب 1)' 'A:$P1 Max/ Infinite Coins [Datel]'),
      (OnOff 'Infinite Stars (P1)' 'نجوم لا نهائية (اللاعب 1)' 'A:$P1 Max/Infinite Stars [Datel]'),
      (OnOff 'Free Stars' 'النجوم ببلاش' 'G:$Mechanics - Free Stars [gamemasterplc]'),
      (OnOff 'Double the Turns' 'ضعف عدد الأدوار' 'G:$Mechanics - Double the Amount of Turns [Airsola]'),
      (OnOff 'Faster Board' 'تسريع اللوح' 'G:$QOL - Increased Board Speed [gamemasterplc]'),
      (OnOff 'Fast Text' 'الكلام يطلع بسرعة' @('G:$QOL - Instant Text Display [gamemasterplc]', 'G:$QOL - Automatically Advance Text Boxes [gamemasterplc]'))) }
  $db['mario party 7 (usa) (rev 1)'] = [ordered]@{ emu = 'dolphin'; mode = 'state'; target = @{ ini = "$ud\GP7E01.ini" }; items = @(
      (OnOff 'Unlock Everything' 'فتح كل شي' @('G:$QOL - Unlock Everything [gamemasterplc]')),
      (OnOff 'Infinite Coins (all)' 'فلوس لا نهائية (الكل)' 'G:$All Players Infinite Coins [Macopride64]'),
      (OnOff 'Infinite Stars (all)' 'نجوم لا نهائية (الكل)' 'G:$All Players Infinite Stars [Macopride64]'),
      (OnOff 'Free Stars' 'النجوم ببلاش' 'G:$Mechanics - Free Stars [gamemasterplc]'),
      (OnOff 'Double the Turns' 'ضعف عدد الأدوار' 'G:$Mechanics - Double the Amount of Turns [Airsola]'),
      (OnOff 'Faster Board' 'تسريع اللوح' 'G:$QOL - Increased Board Speed [gamemasterplc]'),
      (OnOff 'Fast Text' 'الكلام يطلع بسرعة' @('G:$QOL - Instant Text Display [gamemasterplc]', 'G:$QOL - Auto Advance Text Boxes [gamemasterplc]'))) }
  $mgs = [ordered]@{ emu = 'dolphin'; mode = 'state'; target = @{ ini = "$ud\GGSEA4.ini" }; items = @(
      (OnOff 'Infinite Rations' 'علاج لا نهائي' @('A:$Have Infinite Rations', 'A:$Have Infinite Medicine', 'A:$Have Infinite Bandages')),
      (OnOff 'No Reload' 'بدون تعبئة' 'A:$No Reload'),
      (OnOff 'Infinite Oxygen' 'أكسجين لا نهائي' 'A:$Infinite Oxygen'),
      (OnOff 'Infinite Grip' 'تمسّك لا نهائي' @('A:$Infinite Grip', 'A:$Max Grip Level')),
      (OnOff 'Stealth Suit' 'بدلة التخفي' 'A:$Have Stealth Suit'),
      (OnOff 'Body Armor' 'درع' 'A:$Have Body Armor'),
      (OnOff 'Best End Rank' 'أفضل تقييم بالنهاية' @('A:$Low Total Game Time', 'A:$Saved 0 Times', 'A:$Continued 0 Times', 'A:$0 Rations Used'))) }
  $db['metal gear solid - the twin snakes'] = $mgs; $db['metal gear solid - the twin snakes (usa) (disc 1)'] = $mgs; $db['metal gear solid - the twin snakes (usa) (disc 2)'] = $mgs
  $mel = [ordered]@{ emu = 'dolphin'; mode = 'state'; target = @{ ini = "$ud\GALE01.ini" }; items = @(
      (OnOff 'Unlock All Characters & Stages' 'فتح كل الشخصيات والمراحل' 'G:$Unlock All Characters and Stages [Datel]'),
      (OnOff 'All Trophies' 'كل الجوائز' 'G:$Unlock All 293 Trophies [Datel]'),
      (OnOff 'Invincible (P1)' 'ما تموت (اللاعب 1)' 'A:$P1 - Invincible'),
      (OnOff 'Infinite Shield (P1)' 'درع لا نهائي (اللاعب 1)' 'A:$P1 - Infinite Shields'),
      (OnOff 'One Hit Kill' 'ضربة وحدة تقتل' 'A:$One Hit Kills'),
      (OnOff 'Super Jump' 'نطّة عالية' 'A:$Mega Jumps'),
      (OnOff 'Infinite Time' 'وقت لا نهائي' 'A:$Infinite Time')) }
  $db['super smash bros melee [gale01] [5365c84b][b].nkit'] = $mel; $db['super smash bros melee [gale01] [5365c84b][b].nkit.gcz'] = $mel
  # every other GameCube / Wii game: its codes (Dolphin's own list in Sys, and the downloaded ones in User), one per purpose
  foreach ($x in $scan | Where-Object { $_.system -in 'gc', 'wii' -and $_.id -match '^[A-Z0-9]{6}$' }) {
    $k = Key $x.file; if ($db.Contains($k)) { continue }
    $found = [ordered]@{}
    foreach ($f in @("$EM\Dolphin\Sys\GameSettings\$($x.id).ini", "$EM\Dolphin\Sys\GameSettings\$($x.id.Substring(0, 3)).ini", "$ud\$($x.id).ini")) {
      if (-not (Test-Path -LiteralPath $f)) { continue }
      $txt = Read-Utf8 $f
      foreach ($sec in @(@('Gecko', 'G'), @('ActionReplay', 'A'))) {
        foreach ($l in Get-IniSectionLines $txt $sec[0]) {
          if ($l -notmatch '^\$(.+)$') { continue }
          $full = $matches[1].Trim(); $name = if ($sec[1] -eq 'G') { ($full -split '\[', 2)[0].Trim() } else { $full }
          $c = Get-CheatCat $name; if ($c -and -not $found.Contains($c)) { $found[$c] = "$($sec[1]):`$$name" }
        }
      }
    }
    if (-not $found.Count) { continue }
    $items = @(foreach ($c in (Sort-Cats $found.Keys)) { $p = $c -split '\|'; OnOff $p[0] $p[1] $found[$c] })
    $db[$k] = [ordered]@{ emu = 'dolphin'; mode = 'state'; target = @{ ini = "$ud\$($x.id).ini" }; items = $items }
  }
  Save-Menu 'dolphin' $db
} catch { "dolphin: $($_.Exception.Message)" } }

# ================= Wii U (Cemu): BOTW graphic-pack cheats =================
if (Want 'cemu') { try {
  $g = 'graphicPacks/downloadedGraphicPacks/BreathOfTheWild/Cheats'
  $set = "$EM\Cemu\settings.xml"
  function P($n) { "$g/$n/rules.txt" }
  $botw = [ordered]@{ emu = 'cemu'; mode = 'restart'; target = @{ settings = $set }; items = @(
      (OnOff 'Infinite Hearts' 'قلوب لا نهائية' (P 'InfiniteHearts')),
      (OnOff 'Infinite Stamina' 'طاقة لا نهائية' (P 'InfiniteStamina')),
      (OnOff 'Infinite Arrows' 'أسهم لا نهائية' (P 'InfiniteArrows')),
      (Multi 'Weapon Durability' 'قوة الأسلحة' @(@('x2', '×2', @((P 'Durability'), "$(P 'Durability')|Durability Modifier|x2")), @('x5', '×5', @((P 'Durability'), "$(P 'Durability')|Durability Modifier|x5")), @('Unbreakable', 'ما تنكسر', @((P 'Durability'), "$(P 'Durability')|Durability Modifier|Unbreakable")))),
      (Multi 'Bow Draw Speed' 'سرعة سحب القوس' @(@('x2', '×2', @((P 'ArrowDrawSpeed'), "$(P 'ArrowDrawSpeed')|Draw Speed|2x")), @('x3', '×3', @((P 'ArrowDrawSpeed'), "$(P 'ArrowDrawSpeed')|Draw Speed|3x")))),
      (OnOff 'Champion Powers Never Run Out' 'قوى الأبطال ما تخلص' @((P 'InfiniteDaruk'), (P 'InfiniteMipha'), (P 'InfiniteRevali'), (P 'InfiniteUrbosa'))),
      (OnOff 'Infinite Motorcycle Energy' 'طاقة الدباب لا نهائية' (P 'InfiniteMotorcycleEnergy')),
      (OnOff 'Motorcycle Everywhere' 'الدباب في كل مكان' (P 'MotorcycleAllRegions')),
      (OnOff 'Infinite Amiibo' 'أميبو بلا حد' (P 'InfiniteAmiibo')),
      (OnOff '9999 Map Stamps' '9999 علامة بالخريطة' (P '9999StampsLimit'))) }
  $db = [ordered]@{ 'the legend of zelda breath of the wild' = $botw }
  # (whatever the player named it, any region: the .game file's name and the game's own folder, which is what the launcher and the game's page know it by)
  foreach ($x in $scan | Where-Object { $_.system -eq 'wiiu' -and ($_.id -in '00050000101C9300', '00050000101C9400', '00050000101C9500' -or $_.name -like '*Breath of the Wild*') }) {
    $db[(Key $x.file)] = $botw; $gf = Join-Path $R $x.file
    if ($gf -like '*.game' -and (Test-Path -LiteralPath $gf)) { $to = "$(@(Get-Content -LiteralPath $gf -Encoding UTF8)[0])".Trim(); if ($to -match '([^\\/]+)[\\/]code[\\/][^\\/]+$') { $db[$Matches[1].ToLower()] = $botw } }
  }
  Save-Menu 'cemu' $db
} catch { "cemu: $($_.Exception.Message)" } }

# ================= Switch (Lichii): TOTK and Ocarina of Time add-ons =================
if (Want 'lichii') { try {
  $cfg = "$EM\Lichii\user\config\qt-config.ini"
  function C($n) { "[Cheat] $n" }
  $tl = "$EM\Lichii\user\load\0100F2C0115B6000"
  $show = @(Get-ChildItem $tl -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -like '`[Cheat`] Show*' } | ForEach-Object { $_.Name })
  $totk = [ordered]@{ emu = 'lichii'; mode = 'restart'; target = @{ config = $cfg; titleId = '72324500776771584'; load = $tl }; items = @(
      (OnOff 'Infinite Health' 'صحة لا نهائية' (C 'Inf Health')),
      (OnOff 'Infinite Stamina' 'طاقة لا نهائية' (C 'Inf Stamina')),
      (OnOff 'Unbreakable Weapons' 'الأسلحة ما تنكسر' (C 'Inf Equipment Durability')),
      (OnOff 'Infinite Arrows' 'أسهم لا نهائية' (C 'Inf Arrow(s)')),
      (OnOff 'Infinite Materials & Zonai' 'مواد وأجهزة زوناي لا نهائية' @((C 'Inf Materials & Zonai Devices'), (C 'Inf Zonai Devices'))),
      (OnOff 'Infinite Battery' 'بطارية لا نهائية' (C 'Inf Battery')),
      (OnOff 'Zonai Devices Never Expire' 'أجهزة زوناي ما تختفي' (C 'Inf Zonai Device Duration')),
      (OnOff 'No Zonai Device Limit' 'بدون حد لأجهزة زوناي' (C 'Remove 21 Zonai Device Spawn Limit')),
      (OnOff 'Infinite Food' 'أكل لا نهائي' (C 'Inf Food Items')),
      (OnOff 'Endless Food Effects' 'مفعول الأكل ما يخلص' (C 'Inf Food Buff Timer')),
      (OnOff 'Items x999' 'الأغراض ×999' (C 'Items x999')),
      (OnOff 'Free Shopping' 'الشراء ببلاش' (C 'Free Shopping')),
      (Multi 'Damage' 'قوة الضرب' @(@('x2', '×2', (C 'Damage Multiplier (2x)')), @('x4', '×4', (C 'Damage Multiplier (4x)')), @('x10', '×10', (C 'Damage Multiplier (10x)')), @('x30', '×30', (C 'Damage Multiplier (30x)')))),
      (Multi 'Movement Speed' 'سرعة الحركة' @(@('x2', '×2', (C 'Movement Speed (2x)')), @('x3', '×3', (C 'Movement Speed (3x)')), @('x10', '×10', (C 'Movement Speed (10x)')))),
      (Multi 'Glider Speed' 'سرعة المظلة' @(@('x1.5', '×1.5', (C 'Glider Speed (1.5x)')), @('x2', '×2', (C 'Glider Speed (2.0x)')), @('x3', '×3', (C 'Glider Speed (3.0x)')), @('x3.8 (hold A)', '×3.8 (اضغط A)', (C 'Glider Speed (3.8x) (Hold A)')))),
      (Multi 'Jump' 'النطّة' @(@('Higher', 'أعلى', (C 'Jump Higher')), @('Moon Jump (hold X)', 'طيران (اضغط X)', (C 'Moon Jump (Hold X)')))),
      (Multi 'Bow' 'القوس' @(@('Fast Charge', 'شحن سريع', (C 'Faster Bow Charge')), @('Quickfire', 'رمي متتالي', (C 'Quickfire Bow')))),
      (OnOff 'Fast Weapon Charge' 'شحن السلاح أسرع' (C 'Faster Weapon Charge')),
      (OnOff 'Infinite Horse Stamina' 'طاقة الخيل لا نهائية' (C 'Inf Horse Stamina')),
      (OnOff 'Stealth Mode' 'وضع التخفي' (C 'Stealth Mode')),
      (OnOff 'Ignore Gloom' 'الغلوم ما يأثر فيك' (C 'Ignore Gloom Effects')),
      (OnOff 'Perfect Temperature' 'الحر والبرد ما يأثرون' (C 'Perfect Thermometer')),
      (OnOff 'Always Run' 'الجري دايم' (C 'Default Movement is Running')),
      (Multi 'Longer Days' 'نهار أطول' @(@('x2', '×2', (C '2x Longer Days')), @('x3', '×3', (C '3x Longer Days')), @('x4', '×4', (C '4x Longer Days')))),
      (OnOff 'Fast Travel Everywhere' 'تنقّل سريع لكل الأماكن' @((C 'Fast Travel All Shrines'), (C 'Fast Travel All Roots'))),
      (OnOff 'Show Everything on Map' 'إظهار كل شي بالخريطة' $show),
      (OnOff 'Instant Companion Skills' 'مهارات الرفاق فورية' (C 'Instant Companion Skills')),
      (OnOff 'Dive Boost' 'غطس أسرع' (C 'Dive Boost')),
      (OnOff 'Walk Through Gates (ZL+A)' 'المشي خلال البوابات (ZL+A)' (C 'walk through gate ZL+A')),
      (OnOff 'Infinite Amiibo' 'أميبو بلا حد' (C 'Inf Amiibo Usage')),
      (OnOff 'No Fog' 'بدون ضباب' (C 'Disable Fog'))) }
  $ol = "$EM\Lichii\user\load\0400486024DEC000"
  function M($n) { "[Mod] $n" }
  $oot = [ordered]@{ emu = 'lichii'; mode = 'restart'; target = @{ config = $cfg; titleId = '288309953924349952'; load = $ol }; items = @(
      (OnOff 'Max Hearts' 'قلوب كاملة' (M 'Max Hearts')),
      (OnOff 'Infinite Rupees' 'روبيز لا نهائية' (M 'Infinite Rupees')),
      (OnOff 'Infinite Arrows' 'أسهم لا نهائية' (M 'Infinite Arrows')),
      (OnOff 'Infinite Bombs' 'قنابل لا نهائية' @((M 'Infinite Bombs'), (M 'Infinite Bombchus'))),
      (OnOff 'Infinite Deku Nuts & Sticks' 'مكسرات وعصي ديكو لا نهائية' @((M 'Infinite Deku Nuts'), (M 'Infinite Deku Sticks'))),
      (OnOff 'Infinite Seeds' 'بذور لا نهائية' (M 'Infinite Seeds')),
      (OnOff 'Infinite Magic Beans' 'فول سحري لا نهائي' (M 'Infinite Magic Beans'))) }
  # these two lists switch add-on folders on and off: only on a PC that has the folders (a new PC has none until its add-ons are put in)
  $db = [ordered]@{}
  if (Test-Path $tl) { $db['the legend of zelda tears of the kingdom'] = $totk }
  if (Test-Path $ol) { $db['the legend of zelda ocarina of time [0400486024dec000][v131072]'] = $oot }
  # (the same two lists for a file of any other name: by the game's number, else its name)
  foreach ($x in $scan | Where-Object { $_.system -in 'switch', 'switch2' }) {
    if (($x.id -eq '0100F2C0115B6000' -or (-not $x.id -and $x.name -like '*Tears of the Kingdom*')) -and (Test-Path $tl)) { $db[(Key $x.file)] = $totk }
    elseif ($x.id -eq '0400486024DEC000' -and (Test-Path $ol)) { $db[(Key $x.file)] = $oot }
  }
  foreach ($x in $scan | Where-Object { $_.system -in 'switch', 'switch2' -and $_.id -match '^[0-9A-Fa-f]{16}$' }) {
    $k = Key $x.file; if ($db.Contains($k)) { continue }
    $ld = "$EM\Lichii\user\load\$($x.id.ToUpper())"; if (-not (Test-Path $ld)) { continue }
    $found = [ordered]@{}
    foreach ($d in Get-ChildItem $ld -Directory) {
      if ($d.Name -notmatch '^\[(Cheat|Mod)\]' -and -not (Test-Path (Join-Path $d.FullName 'cheats'))) { continue }
      $c = Get-CheatCat ($d.Name -replace '^\[(Cheat|Mod)\]\s*', ''); if ($c -and -not $found.Contains($c)) { $found[$c] = $d.Name }
    }
    if (-not $found.Count) { continue }
    $items = @(foreach ($c in (Sort-Cats $found.Keys)) { $p = $c -split '\|'; OnOff $p[0] $p[1] $found[$c] })
    $db[$k] = [ordered]@{ emu = 'lichii'; mode = 'restart'; target = @{ config = $cfg; titleId = "$([Convert]::ToUInt64($x.id, 16))"; load = $ld }; items = $items }
  }
  Save-Menu 'lichii' $db
} catch { "lichii: $($_.Exception.Message)" } }
