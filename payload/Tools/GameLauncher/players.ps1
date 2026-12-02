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
  [pscustomobject]@{ own = [bool]$o.own; current = $(if ($o.current -and ($list | Where-Object { $_.id -eq $o.current -and $_.where -ne 'online' })) { [string]$o.current } else { 'main' }); players = $list
    pass = [string]$o.pass; weekend = $(if ($o.weekend -eq 'satsun') { 'satsun' } else { 'frisat' }) }
}
function global:Save-Players($root, $o) {
  $f = Get-PlayersFile $root; New-Item -ItemType Directory -Force (Split-Path $f) | Out-Null
  [IO.File]::WriteAllText($f, ($o | ConvertTo-Json -Depth 5), (New-Object Text.UTF8Encoding $false))
  try { Sync-PlayersTile $root } catch {}
}
# ---------- the "Switch player" tile in ES-DE: build-esde.ps1 adds the system "players" (Tools\GameLauncher\players-tile); its folder is there
# only while accounts are on, so ES-DE shows the tile only then. Picking it runs Launch.ps1 -Emu players ("Who are you?", then back to the games).
# Made again at every save of players.json and at each Oasis Play start (Start-Games.ps1); ES-DE shows a change at its next start.
function global:Sync-PlayersTile($root) {
  if (-not (Test-Path -LiteralPath (Join-Path $root 'ES-DE\ES-DE.exe'))) { return }   # (the setup's own files, not an installed PC)
  $dir = Join-Path $root 'Tools\GameLauncher\players-tile'
  if (-not (Test-AccountsOn (Get-Players $root))) { if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }; return }
  $en = ($global:OasisLang -eq 'en')
  $name = $(if ($en) { 'Switch Player' } else { 'غيّر اللاعب' })
  $desc = $(if ($en) { 'Pick who plays now. Their saves and play time go with them.' } else { 'اختار مين يلعب الحين، وسيفاته ووقت لعبه يمشون معه.' })
  New-Item -ItemType Directory -Force $dir | Out-Null
  Get-ChildItem -LiteralPath $dir -File | Where-Object { $_.Name -ne "$name.player" } | Remove-Item   # (the other language's)
  $f = Join-Path $dir "$name.player"; if (-not (Test-Path -LiteralPath $f)) { [IO.File]::WriteAllText($f, '') }
  # its line in ES-DE (not marked "not a game": ES-DE greys those out, and the automatic collections are off; the theme hides its "1 game")
  $es = Join-Path $root 'ES-DE\ES-DE'; $gl = Join-Path $es 'gamelists\players\gamelist.xml'; New-Item -ItemType Directory -Force (Split-Path $gl) | Out-Null
  $x = "<?xml version=`"1.0`"?>`n<gameList>`n  <game>`n    <path>./$name.player</path>`n    <name>$name</name>`n    <desc>$desc</desc>`n  </game>`n</gameList>`n"
  [IO.File]::WriteAllText($gl, $x, (New-Object Text.UTF8Encoding $false))
  # ES-DE's systems made before this tile, or in the other language: made again (only with ES-DE closed)
  $sys = Join-Path $es 'custom_systems\es_systems.xml'; $th = $(if ($en) { 'players-en' } else { 'players' })
  if ((Test-Path -LiteralPath $sys) -and [IO.File]::ReadAllText($sys) -notmatch "<theme>$th</theme>" -and -not (Get-Process ES-DE -ErrorAction SilentlyContinue)) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'Tools\GameLauncher\build-esde.ps1') | Out-Null }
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

# ---------- accounts: "admin" (the first player always; opens Settings, adds time), "player", "child" (play time limits) ----------
# a child's "limit": { school = minutes on a school day, weekend = minutes on the weekend (0 = no limit), from = "16:00", to = "21:00" ("" = any time) }
# players.json "weekend": "frisat" (Friday and Saturday) or "satsun"; "pass": Settings' password ("<salt>:<sha256>", "" = none)
function global:Get-PlayerKind($p) { if (-not $p) { 'player' } elseif ($p.id -eq 'main') { 'admin' } elseif ($p.kind -in 'admin', 'child') { [string]$p.kind } else { 'player' } }
function global:Test-HasChild($o) { [bool]@($o.players | Where-Object { $_.where -ne 'online' -and (Get-PlayerKind $_) -eq 'child' }).Count }
# "Who are you?" shows (and play time is counted per player) when every player has their own saves, or when there is a child
function global:Test-AccountsOn($o) { ($o.own -or (Test-HasChild $o)) -and @($o.players | Where-Object { $_.where -ne 'online' }).Count -gt 1 }
# who is playing now (for play time; the saves follow Get-CurrentPlayer)
function global:Get-ActivePlayer($root) {
  $o = Get-Players $root; $id = $(if (Test-AccountsOn $o) { $o.current } else { 'main' })
  @($o.players | Where-Object { $_.id -eq $id })[0]
}
function global:Get-PassHash($salt, $pass) {
  $b = [Text.Encoding]::UTF8.GetBytes("oasis-settings|$salt|$pass")
  -join ([Security.Cryptography.SHA256]::Create().ComputeHash($b) | ForEach-Object { $_.ToString('x2') })
}
function global:New-PassValue($pass) { $salt = -join ((1..8) | ForEach-Object { '{0:x2}' -f (Get-Random -Maximum 256) }); "${salt}:$(Get-PassHash $salt $pass)" }
function global:Test-Pass($value, $pass) { if (-not $value) { return $true }; $s, $h = ([string]$value).Split(':', 2); (Get-PassHash $s $pass) -eq $h }

# ---------- play time: Tools\playtime.json { "days": { "<id>": { "yyyy-MM-dd": seconds } }, "extra": { "<id>": { "grant": "<until>" } },
#            "games": { "<id>": { "<game file>": { "secs": n, "last": "yyyy-MM-ddTHH:mm:ss" } } } }
function global:Get-PlayTimeFile($root) { Join-Path $root 'Tools\playtime.json' }
function global:Get-PlayTime($root) {
  $t = $null; $f = Get-PlayTimeFile $root
  if (Test-Path -LiteralPath $f) { try { $t = Get-Content -LiteralPath $f -Raw -Encoding UTF8 | ConvertFrom-Json } catch {} }
  $h = @{ days = @{}; extra = @{}; games = @{} }
  foreach ($k in 'days', 'extra', 'games') { if ($t -and $t.$k) { foreach ($pp in $t.$k.PSObject.Properties) { $m = @{}; foreach ($q in $pp.Value.PSObject.Properties) { $m[$q.Name] = $q.Value }; $h[$k][$pp.Name] = $m } } }
  $h
}
function global:Save-PlayTime($root, $h) {
  # days older than 60 days go (the totals per game stay)
  $old = (Get-Date).AddDays(-60).ToString('yyyy-MM-dd')
  foreach ($k in 'days', 'extra') { foreach ($id in @($h[$k].Keys)) { foreach ($d in @($h[$k][$id].Keys)) { if ($d -lt $old) { $h[$k][$id].Remove($d) } } } }
  $f = Get-PlayTimeFile $root; New-Item -ItemType Directory -Force (Split-Path $f) | Out-Null
  [IO.File]::WriteAllText($f, ($h | ConvertTo-Json -Depth 6), (New-Object Text.UTF8Encoding $false))
}
function global:Get-DaySeconds($h, $id, [datetime]$day) { $m = $h.days[$id]; $v = $(if ($m) { $m[$day.ToString('yyyy-MM-dd')] }); [int]$(if ($v) { $v } else { 0 }) }
# a game was played from $start to $end: the seconds go to each day they fell on, and to the game's total
function global:Add-PlayTime($root, $id, $game, [datetime]$start, [datetime]$end) {
  if (-not $id -or $end -le $start) { return }
  $h = Get-PlayTime $root; if (-not $h.days[$id]) { $h.days[$id] = @{} }
  $s = $start
  while ($s -lt $end) {
    $next = $s.Date.AddDays(1); if ($end -lt $next) { $next = $end }; $k = $s.ToString('yyyy-MM-dd')
    $h.days[$id][$k] = [int]$(if ($h.days[$id][$k]) { $h.days[$id][$k] } else { 0 }) + [int]($next - $s).TotalSeconds; $s = $next
  }
  if ($game) {
    if (-not $h.games[$id]) { $h.games[$id] = @{} }
    $g = $h.games[$id][$game]; $secs = [int]$(if ($g) { $g.secs } else { 0 }) + [int]($end - $start).TotalSeconds
    $h.games[$id][$game] = [ordered]@{ secs = $secs; last = $end.ToString('s') }
  }
  Save-PlayTime $root $h
}
# the admin let a child play $minutes more from now (past today's time and hours): "extra": { "<id>": { "grant": "<until>" } }
function global:Grant-PlayTime($root, $id, $minutes) {
  $h = Get-PlayTime $root; if (-not $h.extra[$id]) { $h.extra[$id] = @{} }
  $h.extra[$id]['grant'] = (Get-Date).AddMinutes($minutes).ToString('s'); Save-PlayTime $root $h
}
function global:Test-Weekend($o, [datetime]$day) { if ($o.weekend -eq 'satsun') { $day.DayOfWeek -in 'Saturday', 'Sunday' } else { $day.DayOfWeek -in 'Friday', 'Saturday' } }
# today's minutes for a child (0 = no limit)
function global:Get-DayLimit($o, $p, [datetime]$day) { if ((Get-PlayerKind $p) -ne 'child' -or -not $p.limit) { return 0 }; [int]$(if (Test-Weekend $o $day) { $p.limit.weekend } else { $p.limit.school }) }
# may this player play now, and until when: @{ ok; why = 'time' | 'hours' | ''; until = [datetime] or $null (no end); left = minutes or -1 (no limit) }
function global:Get-PlayAllowance($root, $p, [datetime]$now) {
  $r = @{ ok = $true; why = ''; until = $null; left = -1 }
  if ((Get-PlayerKind $p) -ne 'child' -or -not $p.limit) { return $r }
  $o = Get-Players $root; $h = Get-PlayTime $root
  $g = $(if ($h.extra[$p.id]) { $h.extra[$p.id]['grant'] }); if ($g -and [datetime]$g -gt $now) { $r.until = [datetime]$g; $r.left = [int][math]::Ceiling(($r.until - $now).TotalMinutes); return $r }
  $lim = Get-DayLimit $o $p $now
  if ($lim -gt 0) {
    $left = $lim - [math]::Ceiling((Get-DaySeconds $h $p.id $now) / 60)
    $r.left = [math]::Max(0, [int]$left); if ($left -le 0) { $r.ok = $false; $r.why = 'time'; return $r }
    $r.until = $now.AddMinutes($left)
  }
  $from = [string]$p.limit.from; $to = [string]$p.limit.to
  if ($from -and $to) {
    $f = $now.Date.Add([TimeSpan]::Parse($from)); $t = $now.Date.Add([TimeSpan]::Parse($to))
    if ($now -lt $f -or $now -ge $t) { $r.ok = $false; $r.why = 'hours'; return $r }
    if (-not $r.until -or $t -lt $r.until) { $r.until = $t; $r.left = [int][math]::Floor(($t - $now).TotalMinutes) }
  }
  $r
}
# "1 h 20 min" / "ساعة و20 دقيقة"
function global:Format-Minutes($m, $lang) {
  $m = [int]$m; $hh = [math]::Floor($m / 60); $mm = $m % 60
  if ($lang -eq 'en') { (@($(if ($hh) { "$hh h" }), $(if ($mm -or -not $hh) { "$mm min" })) | Where-Object { $_ }) -join ' ' }
  else {
    $hs = switch ($hh) { 0 { '' } 1 { 'ساعة' } 2 { 'ساعتين' } default { "$hh ساعات" } }
    $ms = $(if ($mm -eq 0) { '' } elseif ($mm -le 10 -and $mm -ge 3) { "$mm دقايق" } elseif ($mm -le 2) { $(if ($mm -eq 1) { 'دقيقة' } else { 'دقيقتين' }) } else { "$mm دقيقة" })
    if ($hs -and $ms) { "$hs و$ms" } elseif ($hs) { $hs } elseif ($ms) { $ms } else { '0 دقيقة' }
  }
}

# ---------- "Who are you?" on the controller (Oasis Play's start, and "Switch player" in the game menu); Pads must be open ----------
# returns the chosen player's id, or $null for back
function global:Show-WhoPicker($root) {
  $po = Get-Players $root; $local = @($po.players | Where-Object { $_.where -ne 'online' }); $now = Get-Date
  $tag = {
    param($p, $lang)
    $s = $(if ($p.id -eq $po.current) { $(if ($lang -eq 'en') { '   (now)' } else { '   (الحين)' }) } else { '' })
    if ((Get-PlayerKind $p) -eq 'child') {
      $a = Get-PlayAllowance $root $p $now
      if (-not $a.ok -and $a.why -eq 'hours') { $s += $(if ($lang -eq 'en') { '   · not play time now' } else { '   · مو وقت لعبه الحين' }) }
      elseif (-not $a.ok) { $s += $(if ($lang -eq 'en') { '   · no time left today' } else { '   · خلص وقته' }) }
      elseif ($a.left -ge 0) { $s += $(if ($lang -eq 'en') { "   · $(Format-Minutes $a.left 'en') left" } else { "   · باقي $(Format-Minutes $a.left 'ar')" }) }
    }
    $s
  }
  $en = [string[]]@($local | ForEach-Object { "$($_.name)$(& $tag $_ 'en')" })
  $ar = [string[]]@($local | ForEach-Object { "$($_.name)$(& $tag $_ 'ar')" })
  $poll = [Func[int]] { [GameLauncher.Pads]::Poll() }
  while ($true) {
    $k = [GameLauncher.InGameMenu]::Pick('Who are you?', 'مين أنت؟', $en, $ar, $poll)
    if ($k -lt 0) { return $null }
    $pk = $local[$k]
    if ($pk.code) {
      $ok = [GameLauncher.InGameMenu]::EnterCode("$($pk.name)'s code", "رمز $($pk.name)", 4, [Func[string[], bool]] { param($x) (Get-CodeHash $pk.id $x) -eq $pk.code }.GetNewClosure(), $poll)
      if (-not $ok) { continue }
    }
    $po = Get-Players $root; $po.current = $pk.id; Save-Players $root $po
    return $pk.id
  }
}
# an admin's code on the controller (to add time): true when an admin with a code typed it
function global:Test-AdminCode($root) {
  $admins = @((Get-Players $root).players | Where-Object { (Get-PlayerKind $_) -eq 'admin' -and $_.code })
  if (-not $admins.Count) { return $false }
  [GameLauncher.InGameMenu]::EnterCode("Admin's code", 'رمز المسؤول', 4, [Func[string[], bool]] { param($x) [bool]($admins | Where-Object { (Get-CodeHash $_.id $x) -eq $_.code }) }.GetNewClosure(), [Func[int]] { [GameLauncher.Pads]::Poll() })
}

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
