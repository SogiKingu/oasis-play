<#
  Where a player's saves are (Launch.ps1 points every emulator there): "main" = the emulators' own folders, every other player =
  <root>\Players\<id>\..., and on Switch / Wii U / PS3 a user of their own inside the emulator. Dot-source after players.ps1.
    Get-SaveUsers   $root $player [-Make]   -> the player's own user in Lichii, Cemu and RPCS3
    Get-SaveAreas   $root $player [-Make]   -> @{ dirs (each kind of save's folder); users }
  Used by import-saves.ps1. Moving saves between players (Settings > Players > "Move saves") is Setup/SaveTransfer.cs, on both systems.
#>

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

