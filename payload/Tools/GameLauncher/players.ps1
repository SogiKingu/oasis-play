<#
  Players (Settings > Players): who plays on this PC, each with their own saves when "every player has their own saves" is on,
  and the people on another PC to play with online. Dot-sourced by Launch.ps1, Start-Games.ps1 and the Settings window.

  Tools\players.json:
    { "own": false, "current": "main",
      "players": [ { "id": "main", "name": "...", "color": "#378ADD", "code": "<sha256>", "where": "here" },
                   { "id": "p2", "name": "...", "color": "#D4537E", "code": "", "where": "here" },
                   { "id": "p3", "name": "...", "color": "#639922", "where": "online", "host": "KIDS-PC" } ] }
  "main" plays on the saves as they always were (nothing moves); every other player's saves are in <root>\Players\<id>\:
    RetroArch\saves, RetroArch\states, DuckStation\memcards|savestates, PCSX2\memcards|sstates, Dolphin\GC|Wii|StateSaves, melonDS\saves|states;
  Lichii / Fritchii, Cemu and RPCS3 have users of their own: each player is one of them (the Switch shows their name).
  The code: button presses on the controller (cross, circle, square, triangle, up, down, left, right), kept as a SHA-256 of
  "oasis-player|<id>|<presses joined by ,>" only.
#>
function global:Get-PlayersFile($root) { Join-Path $root 'Tools\players.json' }
function global:Get-Players($root) {
  $f = Get-PlayersFile $root
  $o = $null; if (Test-Path -LiteralPath $f) { try { $o = Get-Content -LiteralPath $f -Raw -Encoding UTF8 | ConvertFrom-Json } catch {} }
  if (-not $o) { $o = [pscustomobject]@{ own = $false; current = 'main'; players = @() } }
  $list = @($o.players | Where-Object { $_ -and $_.id })
  if (-not ($list | Where-Object { $_.id -eq 'main' })) { $list = @([pscustomobject]@{ id = 'main'; name = $env:USERNAME; color = '#378ADD'; code = ''; where = 'here' }) + $list }
  [pscustomobject]@{ own = [bool]$o.own; current = $(if ($o.current -and ($list | Where-Object { $_.id -eq $o.current -and $_.where -ne 'online' })) { [string]$o.current } else { 'main' }); players = $list }
}
function global:Save-Players($root, $o) {
  $f = Get-PlayersFile $root; New-Item -ItemType Directory -Force (Split-Path $f) | Out-Null
  [IO.File]::WriteAllText($f, ($o | ConvertTo-Json -Depth 5), (New-Object Text.UTF8Encoding $false))
}
# the player whose saves this game uses ("main" when "own saves" is off)
function global:Get-CurrentPlayer($root) {
  $o = Get-Players $root
  $id = $(if ($o.own) { $o.current } else { 'main' })
  @($o.players | Where-Object { $_.id -eq $id })[0]
}
function global:Get-PlayerBase($root, $p) { if (-not $p -or $p.id -eq 'main') { $null } else { Join-Path $root "Players\$($p.id)" } }
function global:Get-CodeHash($id, [string[]]$presses) {
  $b = [Text.Encoding]::UTF8.GetBytes("oasis-player|$id|$($presses -join ',')")
  -join ([Security.Cryptography.SHA256]::Create().ComputeHash($b) | ForEach-Object { $_.ToString('x2') })
}
function global:New-PlayerId($o) { $n = 2; while ($o.players | Where-Object { $_.id -eq "p$n" }) { $n++ }; "p$n" }

# ---------- Lichii / Fritchii (yuzu): profiles.dat = 0x10 header + 8 users of 0xC8 (uuid 16, uuid2 16, timestamp 8, name 32 UTF-8, extra 0x80)
function global:Get-YuzuProfilesFile($emuUser) { Join-Path $emuUser 'nand\system\save\8000000000000010\su\avators\profiles.dat' }
function global:Get-YuzuUsers($emuUser) {
  $f = Get-YuzuProfilesFile $emuUser; if (-not (Test-Path -LiteralPath $f)) { return @() }
  $b = [IO.File]::ReadAllBytes($f); $out = @()
  for ($i = 0; $i -lt 8; $i++) {
    $o = 0x10 + $i * 0xC8; if ($o + 0xC8 -gt $b.Length) { break }
    $uuid = $b[$o..($o + 15)]; if (-not ($uuid | Where-Object { $_ })) { continue }
    $name = [Text.Encoding]::UTF8.GetString($b, $o + 40, 32).TrimEnd([char]0)
    $out += [pscustomobject]@{ slot = $i; uuid = (-join ($uuid | ForEach-Object { $_.ToString('x2') })); name = $name }
  }
  $out
}
# the user for this player (made the first time, with the player's name): @{ index = its place among the users (Lichii's current_user); uuid }
# $uuid: the one kept for this player in players.json ("yuzu"), so the same user is found again even after a rename
function global:Set-YuzuUser($emuUser, $p, $uuid) {
  if ($p.id -eq 'main') { return @{ index = 0; uuid = $null } }
  $f = Get-YuzuProfilesFile $emuUser; if (-not (Test-Path -LiteralPath $f)) { return @{ index = 0; uuid = $null } }
  $b = [IO.File]::ReadAllBytes($f)
  $setName = { param($o) $nb = New-Object byte[] 32; $nm = [Text.Encoding]::UTF8.GetBytes([string]$p.name); [Array]::Copy($nm, $nb, [math]::Min(31, $nm.Length)); [Array]::Copy($nb, 0, $b, $o + 40, 32) }
  $slot = -1
  for ($i = 0; $i -lt 8 -and $uuid; $i++) {
    $o = 0x10 + $i * 0xC8; if ($o + 0xC8 -gt $b.Length) { break }
    if ((-join ($b[$o..($o + 15)] | ForEach-Object { $_.ToString('x2') })) -eq $uuid) { $slot = $i; & $setName $o; break }
  }
  if ($slot -lt 0) {   # a new user in the first empty slot
    for ($i = 0; $i -lt 8; $i++) {
      $o = 0x10 + $i * 0xC8; if ($o + 0xC8 -gt $b.Length) { break }
      if ($b[$o..($o + 15)] | Where-Object { $_ }) { continue }
      $g = [guid]::NewGuid().ToByteArray(); [Array]::Copy($g, 0, $b, $o, 16); [Array]::Copy($g, 0, $b, $o + 16, 16)
      [Array]::Copy([BitConverter]::GetBytes([int64]([DateTimeOffset]::UtcNow.ToUnixTimeSeconds())), 0, $b, $o + 32, 8)
      & $setName $o; $slot = $i; $uuid = -join ($g | ForEach-Object { $_.ToString('x2') }); break
    }
  }
  if ($slot -lt 0) { return @{ index = 0; uuid = $null } }   # all 8 taken: the first user
  [IO.File]::WriteAllBytes($f, $b)
  @{ index = [array]::IndexOf(@(Get-YuzuUsers $emuUser | ForEach-Object { $_.slot }), $slot); uuid = $uuid }
}

# ---------- RPCS3: dev_hdd0\home\<8 digits> with "localusername"; main = 00000001
function global:Set-Rpcs3User($rpcs3Dir, $p) {
  if ($p.id -eq 'main') { return '00000001' }
  $home0 = Join-Path $rpcs3Dir 'dev_hdd0\home'; $tag = "oasis:$($p.id)"
  foreach ($d in Get-ChildItem -LiteralPath $home0 -Directory -ErrorAction SilentlyContinue) {
    if ((Test-Path -LiteralPath (Join-Path $d.FullName 'oasis.txt')) -and ([IO.File]::ReadAllText((Join-Path $d.FullName 'oasis.txt')).Trim() -eq $tag)) {
      [IO.File]::WriteAllText((Join-Path $d.FullName 'localusername'), [string]$p.name, (New-Object Text.UTF8Encoding $false)); return $d.Name }
  }
  $n = 2; while (Test-Path -LiteralPath (Join-Path $home0 ('{0:D8}' -f $n))) { $n++ }; $id = '{0:D8}' -f $n
  $d = Join-Path $home0 $id; New-Item -ItemType Directory -Force (Join-Path $d 'savedata'), (Join-Path $d 'trophy') | Out-Null
  [IO.File]::WriteAllText((Join-Path $d 'localusername'), [string]$p.name, (New-Object Text.UTF8Encoding $false))
  [IO.File]::WriteAllText((Join-Path $d 'oasis.txt'), $tag, (New-Object Text.UTF8Encoding $false))
  $id
}

# ---------- Cemu: mlc01\usr\save\system\act\8000000N\account.dat (a copy of the first, its id, name and uuid changed); settings.xml picks it
function global:Set-CemuUser($cemuDir, $p) {
  $act = Join-Path $cemuDir 'mlc01\usr\save\system\act'
  if ($p.id -eq 'main') { return 0x80000001 }
  $tag = "oasis:$($p.id)"
  foreach ($d in Get-ChildItem -LiteralPath $act -Directory -ErrorAction SilentlyContinue) {
    $t = Join-Path $d.FullName 'oasis.txt'
    if ((Test-Path -LiteralPath $t) -and ([IO.File]::ReadAllText($t).Trim() -eq $tag)) { return [Convert]::ToUInt32($d.Name, 16) }
  }
  $src = Join-Path $act '80000001\account.dat'; if (-not (Test-Path -LiteralPath $src)) { return 0x80000001 }
  $n = 2; while (Test-Path -LiteralPath (Join-Path $act ('8{0:X7}' -f $n))) { $n++ }; $hex = '8{0:X7}' -f $n
  $mii = -join ([Text.Encoding]::BigEndianUnicode.GetBytes(([string]$p.name).Substring(0, [math]::Min(10, ([string]$p.name).Length))) | ForEach-Object { $_.ToString('x2') })
  $lines = foreach ($l in [IO.File]::ReadAllLines($src)) {
    if ($l -like 'PersistentId=*') { "PersistentId=$($hex.ToLower())" }
    elseif ($l -like 'Uuid=*') { 'Uuid=' + (-join ([guid]::NewGuid().ToByteArray() | ForEach-Object { $_.ToString('x2') })) }
    elseif ($l -like 'AccountId=*') { "AccountId=oasis$($p.id)" }
    elseif ($l -like 'MiiName=*') { "MiiName=$mii" }
    else { $l }
  }
  $d = Join-Path $act $hex; New-Item -ItemType Directory -Force $d | Out-Null
  [IO.File]::WriteAllLines((Join-Path $d 'account.dat'), $lines)
  [IO.File]::WriteAllText((Join-Path $d 'oasis.txt'), $tag)
  [Convert]::ToUInt32($hex, 16)
}
