<#
  Moving saves between players (Settings > Players > "Move saves"): a player's saves and save states, game by game, copied (both keep
  them) or moved to another player. Dot-source after players.ps1. The games come from Tools\game-files.json (game-files.ps1).
  Where each player's saves are (Launch.ps1 points every emulator there): "main" = the emulators' own folders, every other player =
  <root>\Players\<id>\..., and on Switch / Wii U / PS3 a user of their own inside the emulator.
  Anything the other player already has for that game is copied to <root>\Backups\Saves\moved-<time>\ first; a moved game's old files
  go to the Recycle Bin.
    Get-SaveItems   $root $fromId $toId     -> the games with saves or states for $fromId (and whether $toId has some)
    Move-PlayerSaves $root $fromId $toId $items -Move -Saves -States  -> @{ done; backup }
#>
$global:OasisRaCoreDir = @{ mgba = 'mGBA'; gearsystem = 'Gearsystem'; mesen = 'Mesen'; snes9x = 'Snes9x'; genesis_plus_gx = 'Genesis Plus GX'; picodrive = 'PicoDrive'; bluemsx = 'blueMSX'; mupen64plus_next = 'Mupen64Plus-Next'; mednafen_saturn = 'Beetle Saturn'; flycast = 'Flycast'; mednafen_psx_hw = 'Beetle PSX HW'; pcsx2 = 'LRPS2'; ppsspp = 'PPSSPP'; melondsds = 'melonDS DS' }

# a player's own user inside Lichii (the save folder's name), Cemu (8000000N) and RPCS3 (0000000N): found, or made when -Make
function global:Get-SaveUsers($root, $p, [switch]$Make, [string[]]$Need = @('switch', 'cemu', 'rpcs3')) {   # (-Make: only the users in $Need)
  $E = Join-Path $root 'Emulators'; $u = @{ switch = $null; cemu = $null; rpcs3 = $null }
  $hex = { param($uuid) $b = [byte[]]@(for ($i = 0; $i -lt 32; $i += 2) { [Convert]::ToByte($uuid.Substring($i, 2), 16) }); '{0:X16}{1:X16}' -f [BitConverter]::ToUInt64($b, 8), [BitConverter]::ToUInt64($b, 0) }
  $lu = Join-Path $E 'Lichii\user'
  if ($p.id -eq 'main') {
    $first = @(Get-YuzuUsers $lu | Sort-Object slot)[0]; if ($first) { $u.switch = & $hex $first.uuid }
    $u.cemu = '80000001'; $u.rpcs3 = '00000001'; return $u
  }
  $o = Get-Players $root; $pp = @($o.players | Where-Object { $_.id -eq $p.id })[0]
  $uu = [string]$pp.yuzu
  if (-not ($uu -and (Get-YuzuUsers $lu | Where-Object { $_.uuid -eq $uu })) -and $Make -and $Need -contains 'switch' -and (Test-Path -LiteralPath (Get-YuzuProfilesFile $lu))) {
    $r = Set-YuzuUser $lu $pp $uu; if ($r.uuid) { $uu = $r.uuid; $pp | Add-Member yuzu $uu -Force; Save-Players $root $o } }
  if ($uu -and (Get-YuzuUsers $lu | Where-Object { $_.uuid -eq $uu })) { $u.switch = & $hex $uu }
  $tag = "oasis:$($p.id)"
  $act = Join-Path $E 'Cemu\mlc01\usr\save\system\act'
  foreach ($d in Get-ChildItem -LiteralPath $act -Directory -ErrorAction SilentlyContinue) { $t = Join-Path $d.FullName 'oasis.txt'; if ((Test-Path -LiteralPath $t) -and ([IO.File]::ReadAllText($t).Trim() -eq $tag)) { $u.cemu = $d.Name.ToLowerInvariant() } }
  if (-not $u.cemu -and $Make -and $Need -contains 'cemu' -and (Test-Path -LiteralPath $act)) { $u.cemu = ('{0:x8}' -f (Set-CemuUser (Join-Path $E 'Cemu') $p)) }
  $home0 = Join-Path $E 'RPCS3\dev_hdd0\home'
  foreach ($d in Get-ChildItem -LiteralPath $home0 -Directory -ErrorAction SilentlyContinue) { $t = Join-Path $d.FullName 'oasis.txt'; if ((Test-Path -LiteralPath $t) -and ([IO.File]::ReadAllText($t).Trim() -eq $tag)) { $u.rpcs3 = $d.Name } }
  if (-not $u.rpcs3 -and $Make -and $Need -contains 'rpcs3' -and (Test-Path -LiteralPath $home0)) { $u.rpcs3 = Set-Rpcs3User (Join-Path $E 'RPCS3') $p }
  $u
}

# the folder of each kind of save for a player ($null: that player has none there yet)
function global:Get-SaveAreas($root, $p, [switch]$Make, [string[]]$Need = @('switch', 'cemu', 'rpcs3')) {
  $E = Join-Path $root 'Emulators'; $b = Get-PlayerBase $root $p; $u = Get-SaveUsers $root $p -Make:$Make -Need $Need
  $pick = { param($own, $mainDir) if ($b) { Join-Path $b $own } else { Join-Path $E $mainDir } }
  $a = @{
    'ra-saves' = & $pick 'RetroArch\saves' 'RetroArch\saves'; 'ra-states' = & $pick 'RetroArch\states' 'RetroArch\states'
    'duck-mc' = & $pick 'DuckStation\memcards' 'DuckStation\memcards'; 'duck-ss' = & $pick 'DuckStation\savestates' 'DuckStation\savestates'
    'ps2-mc' = & $pick 'PCSX2\memcards' 'PCSX2\memcards'; 'ps2-ss' = & $pick 'PCSX2\sstates' 'PCSX2\sstates'
    'dol-wii' = Join-Path (& $pick 'Dolphin\Wii' 'Dolphin\User\Wii') 'title\00010000'
    'switch' = $(if ($u.switch) { Join-Path $E "Lichii\user\nand\user\save\0000000000000000\$($u.switch)" })
    'cemu' = Join-Path $E 'Cemu\mlc01\usr\save\00050000'
    'rpcs3' = $(if ($u.rpcs3) { Join-Path $E "RPCS3\dev_hdd0\home\$($u.rpcs3)\savedata" })
  }
  # GameCube cards: a folder of .gci files; the first player's is Dolphin's own per region, every other player's is one folder
  foreach ($r in 'USA', 'EUR', 'JAP') { $a["dol-gc:$r"] = $(if ($b) { Join-Path $b 'Dolphin\GC\Card A' } else { Join-Path $E "Dolphin\User\GC\$r\Card A" }) }
  @{ dirs = $a; users = $u }
}

# a game's saves and states as parts: @{ area; rel; kind } (rel: under the area's folder; {U} = the player's Wii U user)
function global:Get-GameSaveParts($g, $areas) {
  $A = $areas.dirs; $parts = New-Object System.Collections.Generic.List[object]
  $add = { param($area, $rel, $kind) $parts.Add([pscustomobject]@{ area = $area; rel = $rel; kind = $kind }) }
  $files = { param($area, $sub, $filter) $d = if ($sub) { Join-Path $A[$area] $sub } else { $A[$area] }; if ($A[$area] -and (Test-Path -LiteralPath $d)) { @(Get-ChildItem -LiteralPath $d -Filter $filter -ErrorAction SilentlyContinue) } else { @() } }
  $base = [IO.Path]::GetFileNameWithoutExtension([string]$g.file)
  switch ($g.emu) {
    'retroarch' {
      $c = $global:OasisRaCoreDir[[string]$g.core]; if (-not $c) { break }
      if ($g.core -eq 'ppsspp' -and $g.id -match '^[A-Z]{4}-?\d{5}$') {   # PSP: PPSSPP's own save folders (ULUS10277...) and states
        $sid = $g.id -replace '-', ''
        foreach ($f in & $files 'ra-saves' 'PPSSPP\PSP\SAVEDATA' "$sid*") { & $add 'ra-saves' "PPSSPP\PSP\SAVEDATA\$($f.Name)" 'save' }
        foreach ($f in & $files 'ra-saves' 'PPSSPP\PSP\PPSSPP_STATE' "$sid*") { & $add 'ra-saves' "PPSSPP\PSP\PPSSPP_STATE\$($f.Name)" 'state' }
      } else { foreach ($f in & $files 'ra-saves' $c "$base.*") { & $add 'ra-saves' "$c\$($f.Name)" 'save' } }
      foreach ($f in & $files 'ra-states' $c "$base.state*") { & $add 'ra-states' "$c\$($f.Name)" 'state' }
    }
    'duckstation' {
      foreach ($f in & $files 'duck-mc' '' '*') { if ($f.BaseName -like "$($base)_*" -or ($g.id -and $f.BaseName -like "$($g.id)*")) { & $add 'duck-mc' $f.Name 'save' } }
      if ($g.id) { foreach ($f in & $files 'duck-ss' '' "$($g.id)_*") { & $add 'duck-ss' $f.Name 'state' } }
    }
    'pcsx2' { if ($g.id) { foreach ($f in & $files 'ps2-ss' '' "$($g.id) *") { & $add 'ps2-ss' $f.Name 'state' } } }   # (the card: one item for every PS2 game)
    'dolphin' {
      if (-not $g.id -or $g.id.Length -lt 4) { break }
      if ($g.system -eq 'wii') { $hex = (($g.id.Substring(0, 4).ToCharArray() | ForEach-Object { '{0:x2}' -f [int]$_ }) -join ''); if ($A['dol-wii'] -and (Test-Path -LiteralPath (Join-Path $A['dol-wii'] $hex))) { & $add 'dol-wii' $hex 'save' } }
      else { $r = switch ($g.id[3]) { 'P' { 'EUR' } 'J' { 'JAP' } default { 'USA' } }
        foreach ($f in & $files "dol-gc:$r" '' "*-$($g.id.Substring(0, 4))*.gci") { & $add "dol-gc:$r" $f.Name 'save' } }
    }
    'lichii' { if ($g.id -and $A['switch'] -and (Test-Path -LiteralPath (Join-Path $A['switch'] $g.id))) { & $add 'switch' $g.id 'save' } }
    'cemu' { if ($g.id -and $areas.users.cemu) { $low = $g.id.Substring(8).ToLowerInvariant(); if (Test-Path -LiteralPath (Join-Path $A['cemu'] "$low\user\$($areas.users.cemu)")) { & $add 'cemu' "$low\user\{U}" 'save' } } }
    'rpcs3' { if ($g.id) { foreach ($f in & $files 'rpcs3' '' "$($g.id)*") { & $add 'rpcs3' $f.Name 'save' } } }
  }
  $parts.ToArray()   # (unrolled: callers collect it with @())
}
function global:Resolve-SavePart($part, $areas) {
  $d = $areas.dirs[$part.area]; if (-not $d) { return $null }
  if ($part.rel.Contains('{U}') -and -not $areas.users.cemu) { return $null }   # (no Wii U user yet: nothing there)
  Join-Path $d ($part.rel.Replace('{U}', [string]$areas.users.cemu))
}

# the games $fromId has saves or states for: @{ key; name; system; parts; saves; states; theirs (the other player has some) }
function global:Get-SaveItems($root, $fromId, $toId) {
  $o = Get-Players $root; $from = @($o.players | Where-Object { $_.id -eq $fromId })[0]; $to = @($o.players | Where-Object { $_.id -eq $toId })[0]
  $gf = Join-Path $root 'Tools\game-files.json'
  if (-not (Test-Path -LiteralPath $gf)) { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'Tools\GameLauncher\game-files.ps1') | Out-Null }
  $games = @((Get-Content -LiteralPath $gf -Raw -Encoding UTF8 | ConvertFrom-Json).games)
  $aA = Get-SaveAreas $root $from; $aB = Get-SaveAreas $root $to
  $items = New-Object System.Collections.Generic.List[object]; $seen = @{}
  foreach ($g in $games) {
    $parts = @(Get-GameSaveParts $g $aA); if (-not $parts.Count) { continue }
    $k = ($parts | ForEach-Object { "$($_.area)|$($_.rel)" }) -join ';'; if ($seen[$k]) { continue }; $seen[$k] = 1   # (discs of one game share their saves)
    $theirs = [bool](@($parts | Where-Object { $x = Resolve-SavePart $_ $aB; $x -and (Test-Path -LiteralPath $x) }).Count)
    $items.Add([pscustomobject]@{ key = $k; name = [string]$g.name; system = [string]$g.systemName; sys = [string]$g.system; parts = $parts
      saves = @($parts | Where-Object kind -eq 'save').Count; states = @($parts | Where-Object kind -eq 'state').Count; theirs = $theirs })
  }
  # PS2: one memory card for every game
  $card = $aA.dirs['ps2-mc']
  if ($card -and (Test-Path -LiteralPath $card)) {
    $cp = @(Get-ChildItem -LiteralPath $card -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^Mcd00[12]' } | ForEach-Object { [pscustomobject]@{ area = 'ps2-mc'; rel = $_.Name; kind = 'save' } })
    if ($cp.Count) { $items.Add([pscustomobject]@{ key = 'ps2-card'; name = $(if ($global:OasisLang -eq 'en') { 'The whole PS2 memory card' } else { 'بطاقة ذاكرة PS2 كاملة' }); system = 'Sony PlayStation 2'; sys = 'ps2-card'; parts = $cp; saves = $cp.Count; states = 0
        theirs = [bool](@($cp | Where-Object { $aB.dirs['ps2-mc'] -and (Test-Path -LiteralPath (Join-Path $aB.dirs['ps2-mc'] $_.rel)) }).Count) }) }
  }
  @($items | Sort-Object system, name)   # (unrolled: callers collect it with @())
}

# a game running? (its saves are open)
function global:Test-EmulatorRunning($root) { [bool](Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path -like "$(Join-Path $root 'Emulators')\*" }) }

function global:Move-PlayerSaves($root, $fromId, $toId, $items, [switch]$Move, [switch]$Saves, [switch]$States) {
  $o = Get-Players $root; $from = @($o.players | Where-Object { $_.id -eq $fromId })[0]; $to = @($o.players | Where-Object { $_.id -eq $toId })[0]
  $need = @($items | ForEach-Object { $_.parts } | ForEach-Object { $_.area } | Select-Object -Unique)   # (an emulator user is made only for what is copied)
  $aA = Get-SaveAreas $root $from; $aB = Get-SaveAreas $root $to -Make -Need $need
  $bk = Join-Path $root ("Backups\Saves\moved-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
  $done = 0; $backed = 0
  Add-Type -AssemblyName Microsoft.VisualBasic
  foreach ($it in $items) {
    $any = $false
    foreach ($p in $it.parts) {
      if (($p.kind -eq 'save' -and -not $Saves) -or ($p.kind -eq 'state' -and -not $States)) { continue }
      $src = Resolve-SavePart $p $aA; $dst = Resolve-SavePart $p $aB
      if (-not $src -or -not $dst -or -not (Test-Path -LiteralPath $src)) { continue }
      if (Test-Path -LiteralPath $dst) {   # theirs first goes to the backup
        $b = Join-Path $bk ("$($to.id)\$($p.area -replace ':', '-')\" + $p.rel.Replace('{U}', 'user'))
        New-Item -ItemType Directory -Force (Split-Path $b) | Out-Null; Copy-Item -LiteralPath $dst $b -Recurse -Force; Remove-Item -LiteralPath $dst -Recurse -Force; $backed++ }
      New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
      Copy-Item -LiteralPath $src $dst -Recurse -Force
      if ($Move) {
        if (Test-Path -LiteralPath $src -PathType Container) { [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory($src, 'OnlyErrorDialogs', 'SendToRecycleBin') }
        else { [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteFile($src, 'OnlyErrorDialogs', 'SendToRecycleBin') } }
      $any = $true
    }
    if ($any) { $done++ }
  }
  @{ done = $done; backup = $(if ($backed) { $bk } else { $null }) }
}
