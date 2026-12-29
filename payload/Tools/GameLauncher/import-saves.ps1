<#
  Saves from emulators the person had before Oasis Play (installed on their own, in their usual places): found and copied into
  Oasis Play's save folders, for a player. The setup's Saves page and Settings > Saves show what is found (Linux: Setup/ImportSaves.cs).
    import-saves.ps1 -Action Scan -Root <install folder> -Out <file.json> [-Extra <folder>]
        what is there: one source per emulator folder found (emu, path, games, newest), nothing changed
    import-saves.ps1 -Action Import -Root <install folder> -Sources <file.json> [-Player <id>] [-Status <file>]
        the chosen sources (a Scan's list, or part of it) copied in; Status: "work|<n>|<all>", then "done|<copied>|<kept>|<backup folder>|<there already>"
  Copied, never moved: the old emulator keeps its saves. Where Oasis Play has the same game's save already, the newer one stays and the
  other goes to <root>\Backups\Saves\imported-<time>\ first (nothing is lost either way).
  DuckStation and PCSX2: the folders their settings name are read too (EmuDeck moves their cards and states into its saves folder).
  Found: DuckStation, PCSX2, Dolphin (GameCube cards as .gci folders or one .raw card, Wii), PPSSPP (into RetroArch's PPSSPP), RetroArch
  (saves and states in a folder per core, as RetroArch keeps them), Cemu, the Switch emulators of the yuzu family (yuzu, suyu, sudachi,
  citron, eden, torzu) and RPCS3. Their usual folders, the folders next to a portable copy, and any folder picked with -Extra.
  Ryujinx: its saves are numbered, the game of each is in its list (Read-RyuSaves; the same as Linux ImportSaves.RyuSaves).
  RetroArch saves not in one of our core folders (EmuDeck keeps them all in one folder): matched to a game by its name when copied, and put
  in that game's core folder (a save with no game of that name stays where it is). EmuDeck's own emulators (%APPDATA%\EmuDeck\Emulators) too.
#>
param([ValidateSet('Scan', 'Import')][string]$Action = 'Scan', [Parameter(Mandatory)][string]$Root, [string]$Out, [string]$Extra, [string]$Sources, [string]$Player = 'main', [string]$Status)
$ErrorActionPreference = 'Continue'
$here = $PSScriptRoot; $Root = $Root.TrimEnd('\') + '\'
$utf8 = New-Object Text.UTF8Encoding $false
function Say($t) { if ($Status) { try { [IO.File]::WriteAllText($Status, $t, $utf8) } catch {} } }
$logFile = Join-Path $Root 'Tools\import-saves-log.txt'
function Log($m) { try { New-Item -ItemType Directory -Force (Split-Path $logFile) | Out-Null; Add-Content -LiteralPath $logFile "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $m" -Encoding UTF8 } catch {} }

# ---------- where each emulator keeps its saves (a folder: its "data folder", the one with memcards, GC, nand ...)
$docs = [Environment]::GetFolderPath('MyDocuments'); $ad = $env:APPDATA; $lad = $env:LOCALAPPDATA
$known = @(
  @{ emu = 'duckstation'; dirs = @("$docs\DuckStation", "$lad\DuckStation"); mark = 'memcards|savestates' }
  @{ emu = 'pcsx2'; dirs = @("$docs\PCSX2", "$ad\PCSX2"); mark = 'memcards|sstates' }
  @{ emu = 'dolphin'; dirs = @("$docs\Dolphin Emulator", "$ad\Dolphin Emulator"); mark = 'GC|Wii' }
  @{ emu = 'ppsspp'; dirs = @("$docs\PPSSPP"); mark = 'PSP' }
  @{ emu = 'retroarch'; dirs = @("$ad\RetroArch", 'C:\RetroArch-Win64', 'C:\RetroArch', "$env:ProgramFiles\RetroArch"); mark = 'saves|states' }
  @{ emu = 'cemu'; dirs = @("$ad\Cemu"); mark = 'mlc01' }
)
foreach ($n in 'yuzu', 'suyu', 'sudachi', 'citron', 'eden', 'torzu') { $known += @{ emu = 'switch'; dirs = @("$ad\$n"); mark = 'nand'; name = $n } }
$known += @{ emu = 'ryujinx'; dirs = @("$ad\Ryujinx", "$ad\EmuDeck\Emulators\Ryujinx\portable"); mark = 'bis' }
# a portable copy (the program and its data in one folder): found by its program file, in the places people put them
$exes = [ordered]@{ 'duckstation*.exe' = 'duckstation'; 'pcsx2*.exe' = 'pcsx2'; 'Dolphin.exe' = 'dolphin'; 'PPSSPP*.exe' = 'ppsspp'; 'retroarch.exe' = 'retroarch'; 'Cemu.exe' = 'cemu'; 'rpcs3.exe' = 'rpcs3'
  'Ryujinx.exe' = 'ryujinx'; 'yuzu.exe' = 'switch'; 'suyu.exe' = 'switch'; 'sudachi.exe' = 'switch'; 'citron.exe' = 'switch'; 'eden.exe' = 'switch'; 'torzu.exe' = 'switch' }
function Find-Portable([string]$top, [int]$depth) {
  if (-not (Test-Path -LiteralPath $top)) { return }
  foreach ($f in Get-ChildItem -LiteralPath $top -Filter *.exe -File -Recurse -Depth $depth -Force -ErrorAction SilentlyContinue) {
    if ($f.FullName -match '\\(\$Recycle\.Bin|System Volume Information|node_modules|\.git)\\') { continue }
    foreach ($k in $exes.Keys) { if ($f.Name -like $k -and $f.Name -notmatch 'unins|setup|update|crash|helper') { [pscustomobject]@{ emu = $exes[$k]; dir = $f.DirectoryName; name = $f.BaseName }; break } } }
}
# Oasis Play's own folders are not "from before"
$ownDirs = @('Emulators', 'Players', 'Backups', 'Tools', 'Games', 'BIOS', 'ES-DE', 'Updates') | ForEach-Object { (Join-Path $Root $_) + '\' }
function Test-Own([string]$p) { $q = $p.TrimEnd('\') + '\'; @($ownDirs | Where-Object { $q.StartsWith($_, [StringComparison]::OrdinalIgnoreCase) }).Count -gt 0 }
# the data folder of a portable copy: next to the program (portable.txt, User\, user\, memstick\)
function Get-DataDir($emu, $dir) {
  switch ($emu) {
    'dolphin' { $u = Join-Path $dir 'User'; if (Test-Path -LiteralPath $u) { return $u }; return $null }
    'switch' { $u = Join-Path $dir 'user'; if (Test-Path -LiteralPath (Join-Path $u 'nand')) { return $u }; return $null }
    'ryujinx' { $u = Join-Path $dir 'portable'; if (Test-Path -LiteralPath (Join-Path $u 'bis')) { return $u }; return $null }
    'ppsspp' { foreach ($s in 'memstick', '') { $u = if ($s) { Join-Path $dir $s } else { $dir }; if (Test-Path -LiteralPath (Join-Path $u 'PSP')) { return $u } }; return $null }
    default { $dir }
  }
}

# one key of an emulator's .ini ([section] key = value); $null when it is not there
function Get-IniValue([string]$file, [string]$section, [string]$key) {
  if (-not (Test-Path -LiteralPath $file)) { return $null }; $sec = $null
  foreach ($l in Get-Content -LiteralPath $file -ErrorAction SilentlyContinue) {
    $t = $l.Trim(); if ($t -match '^\[(.+)\]$') { $sec = $matches[1]; continue }
    if ($sec -ne $section) { continue }; $eq = $t.IndexOf('='); if ($eq -gt 0 -and $t.Substring(0, $eq).Trim() -eq $key) { return $t.Substring($eq + 1).Trim() } }
  $null
}
# the folders an emulator keeps one kind of save in: the one its settings name (EmuDeck moves them into its own saves folder; a relative
# one is inside the data folder), its usual one, and EmuDeck's own <saves>\<emulator>\<sub> when $d is that folder (Linux: ImportSaves.SaveDirs)
function Get-SaveDirs([string]$d, [string]$ini, [string]$section, [string]$key, [string]$usual, [string]$emuDeckName, [string]$emuDeckSub) {
  $l = @(); $v = Get-IniValue (Join-Path $d $ini) $section $key
  if ($v) { $l += $(if ([IO.Path]::IsPathRooted($v)) { $v } else { Join-Path $d $v }) }
  $l += Join-Path $d $usual
  if ((Split-Path $d.TrimEnd('\') -Leaf) -eq $emuDeckName) { $l += Join-Path $d $emuDeckSub }
  $seen = @{}; foreach ($x in $l) { if (-not (Test-Path -LiteralPath $x -PathType Container)) { continue }; $k = (Get-Item -LiteralPath $x -Force).FullName.TrimEnd('\').ToLower(); if (-not $seen[$k]) { $seen[$k] = $true; $x } }
}

# ---------- what one source has: items (a game's save: a file or a folder) with the area they go to (save-transfer.ps1's areas)
$ourCores = @('mGBA', 'Gearsystem', 'Mesen', 'Snes9x', 'Genesis Plus GX', 'PicoDrive', 'blueMSX', 'Mupen64Plus-Next', 'Beetle Saturn', 'Flycast', 'Beetle PSX HW', 'LRPS2', 'PPSSPP', 'melonDS DS', 'Azahar', 'dolphin-emu')
function Get-Items($emu, $d) {
  $it = New-Object Collections.Generic.List[object]
  $add = { param($src, $area, $rel, $kind) $it.Add([pscustomobject]@{ src = $src; area = $area; rel = $rel; kind = $kind }) }
  # a RetroArch save or state with no core folder: 'ra-flat' / 'ra-flat-st', its core found by the game's name at the copy
  $flat = { param($f, $kind) if ($kind -eq 'save' -and $f.Extension -in '.srm', '.sav', '.rtc', '.ldci') { & $add $f.FullName 'ra-flat' $f.Name 'save' } elseif ($kind -eq 'state' -and $f.Name -match '\.state(\d+|\.auto)?$') { & $add $f.FullName 'ra-flat-st' $f.Name 'state' } }
  $files = { param($p, $f) if (Test-Path -LiteralPath $p) { @(Get-ChildItem -LiteralPath $p -Filter $f -File -Force -ErrorAction SilentlyContinue) } else { @() } }
  $subdirs = { param($p) if (Test-Path -LiteralPath $p) { @(Get-ChildItem -LiteralPath $p -Directory -Force -ErrorAction SilentlyContinue) } else { @() } }
  switch ($emu) {
    'duckstation' {
      foreach ($mc in Get-SaveDirs $d 'settings.ini' 'MemoryCards' 'Directory' 'memcards' 'duckstation' 'saves') { foreach ($f in & $files $mc '*.mcd') { & $add $f.FullName 'duck-mc' $f.Name 'save' } }
      foreach ($ss in Get-SaveDirs $d 'settings.ini' 'Folders' 'SaveStates' 'savestates' 'duckstation' 'states') { foreach ($f in & $files $ss '*.sav') { & $add $f.FullName 'duck-ss' $f.Name 'state' } }
    }
    'pcsx2' {
      # the card in slot 1 becomes the card Oasis Play's PCSX2 has in slot 1 (one card for every PS2 game)
      $slot1 = Get-IniValue (Join-Path $d 'inis\PCSX2.ini') 'MemoryCards' 'Slot1_Filename'; if (-not $slot1) { $slot1 = 'Mcd001.ps2' }
      foreach ($mc in Get-SaveDirs $d 'inis\PCSX2.ini' 'Folders' 'MemoryCards' 'memcards' 'pcsx2' 'saves') {
        foreach ($f in & $files $mc '*.ps2') { & $add $f.FullName 'ps2-mc' $(if ($f.Name -eq $slot1) { 'Mcd001.ps2' } else { $f.Name }) 'save' }
        foreach ($f in & $subdirs $mc) { if ($f.Name -like '*.ps2') { & $add $f.FullName 'ps2-mc' $(if ($f.Name -eq $slot1) { 'Mcd001.ps2' } else { $f.Name }) 'save' } }   # a folder card
      }
      foreach ($ss in Get-SaveDirs $d 'inis\PCSX2.ini' 'Folders' 'Savestates' 'sstates' 'pcsx2' 'states') { foreach ($f in & $files $ss '*.p2s') { & $add $f.FullName 'ps2-ss' $f.Name 'state' } }
    }
    'dolphin' {
      foreach ($r in 'USA', 'EUR', 'JAP') {
        foreach ($f in & $files (Join-Path $d "GC\$r\Card A") '*.gci') { & $add $f.FullName "dol-gc:$r" $f.Name 'save' }
        foreach ($f in & $files (Join-Path $d 'GC') "MemoryCardA.$r.raw") { foreach ($g in Read-GcRaw $f.FullName) { & $add "$($f.FullName)|$($g.Index)" "dol-gc:$r" $g.Name 'gc-raw' } }
      }
      foreach ($t in & $subdirs (Join-Path $d 'Wii\title\00010000')) { if (@(Get-ChildItem -LiteralPath (Join-Path $t.FullName 'data') -Force -ErrorAction SilentlyContinue).Count) { & $add $t.FullName 'dol-wii' $t.Name 'save' } }   # (an empty data folder: the game was opened, nothing saved)
    }
    'ppsspp' {
      foreach ($t in & $subdirs (Join-Path $d 'PSP\SAVEDATA')) { & $add $t.FullName 'ra-saves' "PPSSPP\PSP\SAVEDATA\$($t.Name)" 'save' }
      foreach ($f in & $files (Join-Path $d 'PSP\PPSSPP_STATE') '*') { & $add $f.FullName 'ra-saves' "PPSSPP\PSP\PPSSPP_STATE\$($f.Name)" 'state' }
    }
    'retroarch' {
      # its own folders if retroarch.cfg moved them (":\saves" = next to the program)
      $cfg = Join-Path $d 'retroarch.cfg'; $sv = Join-Path $d 'saves'; $st = Join-Path $d 'states'
      if (Test-Path -LiteralPath $cfg) { foreach ($l in Get-Content -LiteralPath $cfg -ErrorAction SilentlyContinue) {
          if ($l -match '^\s*(savefile|savestate)_directory\s*=\s*"(.+)"') { $v = $matches[2]; if ($v -eq 'default') { continue }; $v = $v -replace '^:\\', ($d.TrimEnd('\') + '\'); if ($matches[1] -eq 'savefile') { $sv = $v } else { $st = $v } } } }
      foreach ($c in & $subdirs $sv) { if ($c.Name -in 'dolphin-emu', 'PPSSPP') { continue }; foreach ($f in Get-ChildItem -LiteralPath $c.FullName -File -Force -ErrorAction SilentlyContinue) { if ($c.Name -in $ourCores) { & $add $f.FullName 'ra-saves' "$($c.Name)\$($f.Name)" 'save' } else { & $flat $f 'save' } } }
      foreach ($f in & $files $sv '*') { & $flat $f 'save' }
      foreach ($t in & $subdirs (Join-Path $sv 'PPSSPP\PSP\SAVEDATA')) { & $add $t.FullName 'ra-saves' "PPSSPP\PSP\SAVEDATA\$($t.Name)" 'save' }
      foreach ($t in & $subdirs (Join-Path $sv 'dolphin-emu\User\Wii\title\00010000')) { & $add $t.FullName 'dol-wii' $t.Name 'save' }
      foreach ($c in & $subdirs $st) { foreach ($f in Get-ChildItem -LiteralPath $c.FullName -File -Force -ErrorAction SilentlyContinue) { if ($c.Name -in $ourCores) { & $add $f.FullName 'ra-states' "$($c.Name)\$($f.Name)" 'state' } else { & $flat $f 'state' } } }
      foreach ($f in & $files $st '*') { & $flat $f 'state' }
    }
    'cemu' {
      $mlc = Join-Path $d 'mlc01'; $sx = Join-Path $d 'settings.xml'
      if (Test-Path -LiteralPath $sx) { try { $p = ([xml](Get-Content -LiteralPath $sx -Raw)).content.mlc_path; if ($p -and (Test-Path -LiteralPath $p)) { $mlc = $p } } catch {} }
      foreach ($t in & $subdirs (Join-Path $mlc 'usr\save\00050000')) {
        $users = @(& $subdirs (Join-Path $t.FullName 'user') | Where-Object { $_.Name -match '^8000000[0-9a-f]$' } | Sort-Object Name)
        if ($users.Count) { & $add $users[0].FullName 'cemu' "$($t.Name)\user\{U}" 'save' }   # the first account's save (80000001) becomes the player's
        $cm = Join-Path $t.FullName 'user\common'; if (Test-Path -LiteralPath $cm) { & $add $cm 'cemu' "$($t.Name)\user\common" 'save' }
      }
    }
    'switch' {
      # nand\user\save\0000000000000000\<user>\<game>: the user with the most games becomes the player's Switch user
      $base = Join-Path $d 'nand\user\save\0000000000000000'
      $u = @(& $subdirs $base | Where-Object { $_.Name -match '^[0-9A-Fa-f]{32}$' -and $_.Name -notmatch '^0+$' } | Sort-Object { @(Get-ChildItem -LiteralPath $_.FullName -Directory -ErrorAction SilentlyContinue).Count } -Descending)[0]
      if ($u) { foreach ($t in & $subdirs $u.FullName) { if ($t.Name -match '^[0-9A-Fa-f]{16}$') { & $add $t.FullName 'switch' $t.Name.ToUpper() 'save' } } }
    }
    'rpcs3' { foreach ($t in & $subdirs (Join-Path $d 'dev_hdd0\home\00000001\savedata')) { & $add $t.FullName 'rpcs3' $t.Name 'save' } }
    'ryujinx' {
      # its data folder (bis\user\save, bis\system\save), or EmuDeck's links to them (<saves>\ryujinx\saves, system_saves)
      $us = Join-Path $d 'bis\user\save'; $ss = Join-Path $d 'bis\system\save'
      if (-not (Test-Path -LiteralPath $us)) { $us = Join-Path $d 'saves'; $ss = Join-Path $d 'system_saves' }
      foreach ($r in Read-RyuSaves $us $ss) { & $add $r.dir 'switch' $r.game 'save' }
    }
  }
  $it.ToArray()
}

# ---------- Ryujinx: a save per number (<user save>\<number, 16 hex>\0, the last one kept; \1 is the one being written), which game and
# which user each is in its list of saves (<system save>\8000000000000000\0\imkvdb.arc: "IMKV", then "IMEN" entries of a 64-byte key:
# game id u64, user id 16 bytes, ..., type at 0x20 (1 = a user's save), rank at 0x21; and a 64-byte value: the save's number u64).
# The user with the most saves becomes the player's Switch user (like the yuzu family).
function Read-RyuSaves([string]$us, [string]$ss) {
  if (-not (Test-Path -LiteralPath $us)) { return @() }
  $arc = @('0', '1' | ForEach-Object { Join-Path $ss "8000000000000000\$_\imkvdb.arc" } | Where-Object { Test-Path -LiteralPath $_ })[0]; if (-not $arc) { return @() }
  try { $b = [IO.File]::ReadAllBytes($arc) } catch { return @() }
  if ($b.Length -lt 12 -or [Text.Encoding]::ASCII.GetString($b, 0, 4) -ne 'IMKV') { return @() }
  $count = [BitConverter]::ToInt32($b, 8); $at = 12; $list = @()
  for ($i = 0; $i -lt $count -and $at + 12 -le $b.Length; $i++) {
    if ([Text.Encoding]::ASCII.GetString($b, $at, 4) -ne 'IMEN') { break }
    $ks = [BitConverter]::ToInt32($b, $at + 4); $vs = [BitConverter]::ToInt32($b, $at + 8); $k = $at + 12; $v = $k + $ks; $at = $v + $vs
    if ($ks -lt 0x22 -or $vs -lt 8 -or $at -gt $b.Length) { break }
    if ($b[$k + 0x20] -ne 1 -or $b[$k + 0x21] -ne 0) { continue }   # a user's save, the main one
    $list += [pscustomobject]@{ game = [BitConverter]::ToUInt64($b, $k).ToString('X16'); user = [BitConverter]::ToString($b, $k + 8, 16); id = [BitConverter]::ToUInt64($b, $v) }
  }
  $user = @($list | Group-Object user | Sort-Object Count -Descending)[0]; if (-not $user) { return @() }
  foreach ($e in $user.Group) {
    $sd = Join-Path $us $e.id.ToString('x16'); if (-not (Test-Path -LiteralPath $sd)) { continue }
    $dir = @('0', '1' | ForEach-Object { Join-Path $sd $_ } | Where-Object { @(Get-ChildItem -LiteralPath $_ -Force -ErrorAction SilentlyContinue).Count })[0]
    if ($dir) { [pscustomobject]@{ game = $e.game; dir = $dir } }
  }
}

# ---------- GameCube: one .raw card (Dolphin's old way) -> each save as a .gci (the 64-byte entry, then its blocks in order)
function Read-GcRaw([string]$file, [int]$only = -1) {
  try { $b = [IO.File]::ReadAllBytes($file) } catch { return @() }
  if ($b.Length -lt 0xA000) { return @() }
  $u16 = { param($o) ([int]$b[$o] -shl 8) -bor $b[$o + 1] }
  $dir = if ((& $u16 (0x4000 + 0x1FFA)) -gt (& $u16 (0x2000 + 0x1FFA))) { 0x4000 } else { 0x2000 }   # the newer of the two copies
  $bat = if ((& $u16 (0x8000 + 4)) -gt (& $u16 (0x6000 + 4))) { 0x8000 } else { 0x6000 }
  $out = @()
  for ($i = 0; $i -lt 127; $i++) {
    $e = $dir + $i * 0x40; if ($b[$e] -eq 0xFF -and $b[$e + 1] -eq 0xFF) { continue }
    if ($only -ge 0 -and $i -ne $only) { continue }
    $game = [Text.Encoding]::ASCII.GetString($b, $e, 4); $maker = [Text.Encoding]::ASCII.GetString($b, $e + 4, 2)
    $fn = ([Text.Encoding]::ASCII.GetString($b, $e + 8, 32) -split "`0")[0] -replace '[\\/:*?"<>|]', '_'
    $name = "$maker-$game-$fn.gci"
    if ($only -lt 0) { $out += [pscustomobject]@{ Index = $i; Name = $name }; continue }
    $ms = New-Object IO.MemoryStream; $ms.Write($b, $e, 0x40)
    $blk = & $u16 ($e + 0x36); $cnt = & $u16 ($e + 0x38)
    for ($k = 0; $k -lt $cnt -and $blk -ge 5 -and ($blk + 1) * 0x2000 -le $b.Length; $k++) { $ms.Write($b, $blk * 0x2000, 0x2000); $blk = & $u16 ($bat + 0x0A + ($blk - 5) * 2) }
    return , $ms.ToArray()   # (the comma: one byte[], not every byte on its own)
  }
  $out
}

function Get-GciKey([byte[]]$b) { if ($b.Length -lt 0x28) { return '' }; [BitConverter]::ToString($b, 0, 6) + [BitConverter]::ToString($b, 8, 32) }   # game, maker and the save's own name

# ---------- the folders copied in before: Tools\imported-saves.json, { "<folder, lower case>": "<when, UTC>" }. A folder found again is
# shown only when a save in it is newer than that (the person kept playing on the old emulator): the same saves, already in Oasis Play,
# made the person think they had never been copied. (Before this list: the times come from the "import for" lines of the log.)
$doneFile = Join-Path $Root 'Tools\imported-saves.json'
function Get-Imported {
  $h = @{}
  if (Test-Path -LiteralPath $doneFile) { try { $o = Get-Content -LiteralPath $doneFile -Raw -Encoding UTF8 | ConvertFrom-Json; foreach ($p in $o.PSObject.Properties) { $h[$p.Name] = [datetime]::Parse($p.Value, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::RoundtripKind).ToUniversalTime() } } catch {} }
  elseif (Test-Path -LiteralPath $logFile) {
    foreach ($l in Get-Content -LiteralPath $logFile -Encoding UTF8) {
      if ($l -match '^(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)\s+import for .*?, from (.+)$') { $t = [datetime]::ParseExact($matches[1], 'yyyy-MM-dd HH:mm:ss', $null).ToUniversalTime(); foreach ($f in $matches[2] -split '; ') { $h[$f.Trim().TrimEnd('\').ToLower()] = $t } }
    }
  }
  $h
}
function Save-Imported($h) { $o = [ordered]@{}; foreach ($k in $h.Keys) { $o[$k] = $h[$k].ToString('o') }; try { [IO.File]::WriteAllText($doneFile, (ConvertTo-Json $o), $utf8) } catch {} }
# a save's newest time (a folder: its newest file), UTC
$newest = { param($path) $i = Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue; if (-not $i) { return [datetime]::MinValue }
  if ($i.PSIsContainer) { $t = @(Get-ChildItem -LiteralPath $path -Recurse -File -Force -ErrorAction SilentlyContinue | ForEach-Object LastWriteTimeUtc | Sort-Object -Descending)[0]; if ($t) { $t } else { $i.LastWriteTimeUtc } } else { $i.LastWriteTimeUtc } }

# ---------- the sources on this PC
function Get-Sources {
  $seen = @{}; $claimed = @{}; $list = New-Object Collections.Generic.List[object]; $imported = Get-Imported
  $consider = { param($emu, $d, $label)
    if (-not $d -or -not (Test-Path -LiteralPath $d)) { return }
    $full = (Get-Item -LiteralPath $d -Force).FullName.TrimEnd('\')
    $key = "$emu|$($full.ToLower())"
    if ((Test-Own $full) -or $seen[$key]) { return }   # Oasis Play's own, or seen already
    $seen[$key] = $true
    # the same save reached from two places (a portable emulator whose settings point into a folder picked by hand ...): shown once
    $items = @(Get-Items $emu $full | Where-Object { $k = $_.src.ToLower(); if ($claimed[$k]) { $false } else { $claimed[$k] = $true; $true } }); if (-not $items.Count) { return }
    $last = @($items | ForEach-Object { & $newest (($_.src -split '\|')[0]) } | Sort-Object -Descending)[0]
    # copied in before and nothing newer since: not shown again (a folder picked by hand is always shown)
    $byHand = $Extra -and $full.StartsWith($Extra.TrimEnd('\'), [StringComparison]::OrdinalIgnoreCase)
    if (-not $byHand -and $imported.ContainsKey($full.ToLower()) -and $last -le $imported[$full.ToLower()]) { return }
    $times = @($items | ForEach-Object { $p = ($_.src -split '\|')[0]; try { (Get-Item -LiteralPath $p -Force).LastWriteTime } catch {} })
    $list.Add([pscustomobject]@{ emu = $emu; name = $label; path = $full; saves = @($items | Where-Object kind -ne 'state').Count; states = @($items | Where-Object kind -eq 'state').Count
        newest = $(if ($times.Count) { ($times | Sort-Object -Descending)[0].ToString('yyyy-MM-dd') } else { '' }) }) }
  $names = @{ duckstation = 'DuckStation'; pcsx2 = 'PCSX2'; dolphin = 'Dolphin'; ppsspp = 'PPSSPP'; retroarch = 'RetroArch'; cemu = 'Cemu'; rpcs3 = 'RPCS3'; ryujinx = 'Ryujinx' }
  $label = { param($emu, $n) if ($emu -eq 'switch') { (Get-Culture).TextInfo.ToTitleCase("$n") } else { $names[$emu] } }
  foreach ($k in $known) { foreach ($d in $k.dirs) { & $consider $k.emu $d (& $label $k.emu $k.name) } }
  # portable copies: the drives' top folders and the person's usual places (two levels down), and the folder picked by hand (four)
  # (this PC's own drives only: a network drive is slow to walk, and its folders are not this PC's emulators)
  $tops = @([IO.DriveInfo]::GetDrives() | Where-Object { $_.DriveType -in 'Fixed', 'Removable' -and $_.IsReady } | ForEach-Object { Get-ChildItem $_.RootDirectory.FullName -Directory -Force -ErrorAction SilentlyContinue | Where-Object { $_.Name -match 'emu|game|retrobat|rpcs3|retroarch|pcsx2|duckstation|dolphin|cemu|ppsspp|yuzu|eden|citron|suyu|sudachi|torzu|switch|ps[123]|wii|launchbox|playnite' -and -not (Test-Own $_.FullName) } } | ForEach-Object FullName)
  $tops += "$env:USERPROFILE\Downloads", "$env:USERPROFILE\Desktop", $docs, "$env:USERPROFILE\emudeck", "$env:USERPROFILE\Games", "$env:APPDATA\EmuDeck\Emulators"
  $found = @(foreach ($t in $tops) { Find-Portable $t 2 }) + @(if ($Extra) { Find-Portable $Extra 4 })
  foreach ($p in $found) { & $consider $p.emu (Get-DataDir $p.emu $p.dir) (& $label $p.emu $p.name) }
  # a picked folder that is a data folder itself, or has them inside, three levels down (a copy of Documents\PCSX2, a backup of the
  # Documents or AppData folder with "Dolphin Emulator" and "eden" in it ...)
  if ($Extra -and (Test-Path -LiteralPath $Extra)) {
    $cands = @((Get-Item -LiteralPath $Extra -Force).FullName) + @(Get-ChildItem -LiteralPath $Extra -Directory -Recurse -Depth 2 -Force -ErrorAction SilentlyContinue | ForEach-Object FullName)
    $byName = @{ duckstation = 'DuckStation'; pcsx2 = 'PCSX2'; dolphin = 'Dolphin'; ppsspp = 'PPSSPP'; retroarch = 'RetroArch'; cemu = 'Cemu'; rpcs3 = 'RPCS3'; switch = 'Switch'; ryujinx = 'Ryujinx' }
    foreach ($c in $cands) { foreach ($e in $byName.Keys) { $nm = if ($e -eq 'switch') { (Get-Culture).TextInfo.ToTitleCase((Split-Path $c -Leaf)) } else { $byName[$e] }; & $consider $e $c $nm } }
  }
  $list.ToArray()
}

if ($Action -eq 'Scan') {
  $s = @(Get-Sources); Log "scan: $($s.Count) found$(if ($Extra) { " (also $Extra)" })"
  $json = ConvertTo-Json @($s) -Depth 4; if ($s.Count -eq 0) { $json = '[]' }
  if ($Out) { [IO.File]::WriteAllText($Out, $json, $utf8) } else { $json }
  return
}

# ---------- Import
. (Join-Path $here 'players.ps1'); . (Join-Path $here 'save-transfer.ps1')
$src = @(try { Get-Content -LiteralPath $Sources -Raw -Encoding UTF8 | ConvertFrom-Json } catch { @() }) | Where-Object { $_ -and $_.path }
$o = Get-Players $Root; $p = @($o.players | Where-Object { $_.id -eq $Player })[0]; if (-not $p) { $p = [pscustomobject]@{ id = 'main' } }
$areas = Get-SaveAreas $Root $p -Make
# the Switch: no user in Oasis Play's emulator yet (it has not been opened): the old emulator's users come with the saves
$li = Join-Path $Root 'Emulators\Lichii\user'
if (-not $areas.dirs['switch'] -and $p.id -eq 'main') {
  $sw = @($src | Where-Object emu -eq 'switch')[0]
  if ($sw) { $pf = Get-YuzuProfilesFile $sw.path; $to = Get-YuzuProfilesFile $li
    if ((Test-Path -LiteralPath $pf) -and -not (Test-Path -LiteralPath $to)) { New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null; Copy-Item -LiteralPath $pf $to; Log "Switch: the users of $($sw.path)"; $areas = Get-SaveAreas $Root $p } }
}
$bk = Join-Path $Root "Backups\Saves\imported-$(Get-Date -Format 'yyyy-MM-dd-HHmm')"; $usedBk = $false
$all = New-Object Collections.Generic.List[object]
$took = @{}; foreach ($s in $src) { foreach ($x in @(Get-Items $s.emu $s.path)) { if (-not $took[$x.src.ToLower()]) { $took[$x.src.ToLower()] = $true; $all.Add($x) } } }   # (the same save in two chosen sources: copied once)
# RetroArch saves with no core folder: the game with that name (es_systems.xml: its system's core, the system's folder in Games), its core's folder
if (@($all | Where-Object { $_.area -like 'ra-flat*' }).Count) {
  $coreDir = @{ mgba = 'mGBA'; gearsystem = 'Gearsystem'; stella = 'Stella'; prosystem = 'ProSystem'; mednafen_pce_fast = 'Beetle PCE Fast'; fbneo = 'FinalBurn Neo'; mesen = 'Mesen'; snes9x = 'Snes9x'; genesis_plus_gx = 'Genesis Plus GX'; picodrive = 'PicoDrive'; bluemsx = 'blueMSX'; mupen64plus_next = 'Mupen64Plus-Next'; mednafen_saturn = 'Beetle Saturn'; flycast = 'Flycast'; mednafen_psx_hw = 'Beetle PSX HW'; pcsx2 = 'LRPS2'; ppsspp = 'PPSSPP'; melondsds = 'melonDS DS'; azahar = 'Azahar'; dolphin = 'dolphin-emu' }
  $byName = @{}
  try { [xml]$sx = [IO.File]::ReadAllText((Join-Path $Root 'ES-DE\ES-DE\custom_systems\es_systems.xml'))
    foreach ($sy in $sx.systemList.system) { $cm = [regex]::Match([string]@($sy.command)[0].InnerText, '-Emu retroarch -Core (\S+)'); if (-not $cm.Success -or -not $coreDir[$cm.Groups[1].Value]) { continue }
      $dir = ([string]$sy.path).Replace('%ROMPATH%', (Join-Path $Root 'Games'))
      foreach ($g in Get-ChildItem -LiteralPath $dir -File -Force -ErrorAction SilentlyContinue) { if (-not $byName.ContainsKey($g.BaseName)) { $byName[$g.BaseName] = $coreDir[$cm.Groups[1].Value] } } } } catch { Log "the game list: $($_.Exception.Message)" }
  $none = 0; $keep = New-Object Collections.Generic.List[object]
  foreach ($x in $all) {
    if ($x.area -notlike 'ra-flat*') { $keep.Add($x); continue }
    $game = if ($x.area -eq 'ra-flat') { [IO.Path]::GetFileNameWithoutExtension($x.rel) } else { $x.rel -replace '\.state(\d+|\.auto)?$', '' }
    $cd = $byName[$game]; if (-not $cd) { $none++; continue }
    $keep.Add([pscustomobject]@{ src = $x.src; area = $(if ($x.area -eq 'ra-flat') { 'ra-saves' } else { 'ra-states' }); rel = "$cd\$($x.rel)"; kind = $x.kind }) }
  if ($none) { Log "$none RetroArch saves / states with no game of that name: left where they are" }
  $all = $keep
}
$done = 0; $kept = 0; $same = 0; $n = 0
foreach ($x in $all) {
  $n++; if ($n % 10 -eq 1) { Say "work|$n|$($all.Count)" }
  $dir = $areas.dirs[$x.area]; if (-not $dir) { Log "no place for $($x.area): $($x.src)"; continue }
  $rel = $x.rel.Replace('{U}', [string]$areas.users.cemu); if ($x.rel.Contains('{U}') -and -not $areas.users.cemu) { continue }
  $dest = Join-Path $dir $rel; $srcPath = ($x.src -split '\|')[0]
  # PS2: a new install has a folder card (Update-Emulators' guard): still empty (no game folder in it), the person's card takes its place;
  # with saves in it and a card file from before (another kind of card), that one goes in slot 2 (Mcd002.ps2) and both are there
  if ($x.area -eq 'ps2-mc' -and $rel -eq 'Mcd001.ps2' -and (Test-Path -LiteralPath $dest -PathType Container)) {
    if (-not @(Get-ChildItem -LiteralPath $dest -Directory -Force -ErrorAction SilentlyContinue).Count) { Remove-Item -LiteralPath $dest -Recurse -Force }
    elseif (-not (Test-Path -LiteralPath $srcPath -PathType Container)) { $rel = 'Mcd002.ps2'; $dest = Join-Path $dir $rel }
  }
  # GameCube: the same save may be there under another file name (Dolphin reads every .gci in the folder: no second copy)
  if ($x.area -like 'dol-gc*' -and -not (Test-Path -LiteralPath $dest) -and (Test-Path -LiteralPath $dir)) {
    $key = Get-GciKey $(if ($x.kind -eq 'gc-raw') { Read-GcRaw $srcPath ([int]($x.src -split '\|')[1]) } else { [IO.File]::ReadAllBytes($srcPath) })
    $twin = @(Get-ChildItem -LiteralPath $dir -Filter *.gci -File -ErrorAction SilentlyContinue | Where-Object { (Get-GciKey ([IO.File]::ReadAllBytes($_.FullName))) -eq $key })[0]
    if ($twin) { $dest = $twin.FullName; $rel = $twin.Name }
  }
  try {
    if (Test-Path -LiteralPath $dest) {
      $tD = & $newest $dest; $tS = & $newest $srcPath
      $isSame = if ($x.kind -eq 'gc-raw') { $a1 = [IO.File]::ReadAllBytes($dest); $a2 = Read-GcRaw $srcPath ([int]($x.src -split '\|')[1]); $a1.Length -eq $a2.Length -and [Linq.Enumerable]::SequenceEqual([byte[]]$a1, [byte[]]$a2) } else { [math]::Abs(($tD - $tS).TotalSeconds) -le 2 }
      if ($isSame) { $same++; continue }   # the same save (copied before): nothing to do
      if ($tD -ge $tS) {   # Oasis Play's is as new or newer: it stays, the old one is kept aside
        $b = Join-Path $bk "from-$($x.area -replace ':', '-')\$rel"; New-Item -ItemType Directory -Force (Split-Path $b) | Out-Null
        if ($x.kind -eq 'gc-raw') { [IO.File]::WriteAllBytes($b, (Read-GcRaw $srcPath ([int]($x.src -split '\|')[1]))) } else { Copy-Item -LiteralPath $srcPath $b -Recurse -Force }
        $usedBk = $true; $kept++; continue }
      $b = Join-Path $bk "oasis-$($x.area -replace ':', '-')\$rel"; New-Item -ItemType Directory -Force (Split-Path $b) | Out-Null
      Copy-Item -LiteralPath $dest $b -Recurse -Force; $usedBk = $true
      if ((Get-Item -LiteralPath $dest -Force).PSIsContainer) { Remove-Item -LiteralPath $dest -Recurse -Force }
    }
    New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
    if ($x.kind -eq 'gc-raw') { [IO.File]::WriteAllBytes($dest, (Read-GcRaw $srcPath ([int]($x.src -split '\|')[1]))) }
    elseif ((Get-Item -LiteralPath $srcPath -Force).PSIsContainer) { Copy-Item -LiteralPath $srcPath $dest -Recurse -Force }
    else { Copy-Item -LiteralPath $srcPath $dest -Force }
    $done++
  } catch { Log "copy $srcPath : $($_.Exception.Message)" }
}
Log "import for $($p.id): $done copied, $kept kept aside (Oasis Play's were newer), $same there already, from $(@($src | ForEach-Object path) -join '; ')"
# these folders are in now: not shown again until one of their saves is newer than this
$imp = Get-Imported; $now = [datetime]::UtcNow; foreach ($s in $src) { $imp[([string]$s.path).TrimEnd('\').ToLower()] = $now }; Save-Imported $imp
Say "done|$done|$kept|$(if ($usedBk) { $bk })|$same"
