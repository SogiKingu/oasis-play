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
    pass = [string]$o.pass; weekend = $(if ($o.weekend -eq 'satsun') { 'satsun' } else { 'frisat' }); shareOnline = $(if ($null -eq $o.shareOnline) { $true } else { [bool]$o.shareOnline }) }
}
function global:Save-Players($root, $o) {
  $f = Get-PlayersFile $root; New-Item -ItemType Directory -Force (Split-Path $f) | Out-Null
  [IO.File]::WriteAllText($f, ($o | ConvertTo-Json -Depth 5), (New-Object Text.UTF8Encoding $false))
  try { Sync-PlayersTile $root } catch {}
}
# ---------- the "Settings" tile in ES-DE: build-esde.ps1 adds the system "settings" (Tools\GameLauncher\settings-tile), always; picking it
# runs Launch.ps1 -Emu settings: the games close, Settings open (with the admin's code when there is one), and the games open again after.
# Its folder, its one entry and its line are made here (Sync-PlayersTile calls it: at every save of players.json and each Oasis Play start).
function global:Sync-SettingsTile($root) {
  if (-not (Test-Path -LiteralPath (Join-Path $root 'ES-DE\ES-DE.exe'))) { return }
  $en = ($global:OasisLang -eq 'en'); $es = Join-Path $root 'ES-DE\ES-DE'
  # the "Settings" tile and, after it, the "Exit" tile (Launch.ps1 -Emu exit: the games screen closes, like ES-DE's own Quit): one entry each.
  # Our ES-DE starts a tile's one entry straight from the tile, and asks first when its description is a question (ends with ? or ؟)
  foreach ($t in @(
      @{ Sys = 'settings'; Name = $(if ($en) { 'Open Settings' } else { 'افتح الإعدادات' }); Desc = $(if ($en) { 'Are you sure you want to go to Settings?' } else { 'متأكد تبغى تروح للإعدادات؟' }) },
      @{ Sys = 'exit'; Name = $(if ($en) { 'Close the games screen' } else { 'اقفل شاشة الألعاب' }); Desc = $(if ($en) { 'Are you sure you want to close the games screen?' } else { 'متأكد تبغى تقفل شاشة الألعاب؟' }) })) {
    $name = $t.Name; $ext = ".$($t.Sys)"
    $dir = Join-Path $root "Tools\GameLauncher\$($t.Sys)-tile"; New-Item -ItemType Directory -Force $dir | Out-Null
    Get-ChildItem -LiteralPath $dir -File | Where-Object { $_.Name -ne "$name$ext" } | Remove-Item   # (the other language's)
    $f = Join-Path $dir "$name$ext"; if (-not (Test-Path -LiteralPath $f)) { [IO.File]::WriteAllText($f, '') }
    $gl = Join-Path $es "gamelists\$($t.Sys)\gamelist.xml"; New-Item -ItemType Directory -Force (Split-Path $gl) | Out-Null
    $x = "<?xml version=`"1.0`"?>`n<gameList>`n  <game>`n    <path>./$name$ext</path>`n    <name>$name</name>`n    <desc>$($t.Desc)</desc>`n  </game>`n</gameList>`n"
    [IO.File]::WriteAllText($gl, $x, (New-Object Text.UTF8Encoding $false))
  }
  # ES-DE's systems made before these tiles, or in the other language: made again (only with ES-DE closed)
  $sys = Join-Path $es 'custom_systems\es_systems.xml'; $sfx = $(if ($en) { '-en' } else { '' })
  if ((Test-Path -LiteralPath $sys) -and -not (Get-Process ES-DE -ErrorAction SilentlyContinue)) {
    $have = [IO.File]::ReadAllText($sys)
    if ($have -notmatch "<theme>settings$sfx</theme>" -or $have -notmatch "<theme>exit$sfx</theme>") { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'Tools\GameLauncher\build-esde.ps1') | Out-Null } }
}
# ---------- the "Switch player" tile in ES-DE: build-esde.ps1 adds the system "players" (Tools\GameLauncher\players-tile); its folder is there
# only while accounts are on, so ES-DE shows the tile only then. Picking it runs Launch.ps1 -Emu players ("Who are you?", then back to the games).
# Made again at every save of players.json and at each Oasis Play start (Start-Games.ps1); ES-DE shows a change at its next start.
function global:Sync-PlayersTile($root) {
  if (-not (Test-Path -LiteralPath (Join-Path $root 'ES-DE\ES-DE.exe'))) { return }   # (the setup's own files, not an installed PC)
  try { Sync-SettingsTile $root } catch {}   # (the "Settings" tile: always there, made at the same times)
  $dir = Join-Path $root 'Tools\GameLauncher\players-tile'
  if (-not (Test-AccountsOn (Get-Players $root))) { if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }; return }
  $en = ($global:OasisLang -eq 'en')
  $name = $(if ($en) { 'Switch Player' } else { 'غيّر اللاعب' })
  $desc = $(if ($en) { 'Pick who plays now. Their saves and play time go with them.' } else { 'اختار مين يلعب الحين، وملفات حفظه ووقت لعبه يمشون معه.' })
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
#            "games": { "<id>": { "<game file>": { "secs": n, "last": "yyyy-MM-ddTHH:mm:ss", "n": times played } } },
#            "gdays": { "<id>": { "yyyy-MM-dd": { "<game file>": seconds } } } }   (gdays: the play time report, game by game for each day)
function global:Get-PlayTimeFile($root) { Join-Path $root 'Tools\playtime.json' }
function global:Get-PlayTime($root) {
  $t = $null; $f = Get-PlayTimeFile $root
  if (Test-Path -LiteralPath $f) { try { $t = Get-Content -LiteralPath $f -Raw -Encoding UTF8 | ConvertFrom-Json } catch {} }
  $h = @{ days = @{}; extra = @{}; games = @{}; gdays = @{} }
  foreach ($k in 'days', 'extra', 'games') { if ($t -and $t.$k) { foreach ($pp in $t.$k.PSObject.Properties) { $m = @{}; foreach ($q in $pp.Value.PSObject.Properties) { $m[$q.Name] = $q.Value }; $h[$k][$pp.Name] = $m } } }
  if ($t -and $t.gdays) { foreach ($pp in $t.gdays.PSObject.Properties) { $m = @{}; foreach ($q in $pp.Value.PSObject.Properties) { $g = @{}; foreach ($r in $q.Value.PSObject.Properties) { $g[$r.Name] = [int]$r.Value }; $m[$q.Name] = $g }; $h.gdays[$pp.Name] = $m } }
  $h
}
function global:Save-PlayTime($root, $h) {
  # days older than 60 days go (the totals per game stay)
  $old = (Get-Date).AddDays(-60).ToString('yyyy-MM-dd')
  foreach ($k in 'days', 'extra', 'gdays') { if (-not $h[$k]) { continue }; foreach ($id in @($h[$k].Keys)) { foreach ($d in @($h[$k][$id].Keys)) { if ($d -match '^\d{4}-' -and $d -lt $old) { $h[$k][$id].Remove($d) } } } }
  $f = Get-PlayTimeFile $root; New-Item -ItemType Directory -Force (Split-Path $f) | Out-Null
  [IO.File]::WriteAllText($f, ($h | ConvertTo-Json -Depth 6), (New-Object Text.UTF8Encoding $false))
}
function global:Get-DaySeconds($h, $id, [datetime]$day) { $m = $h.days[$id]; $v = $(if ($m) { $m[$day.ToString('yyyy-MM-dd')] }); [int]$(if ($v) { $v } else { 0 }) }
# a game was played from $start to $end: the seconds go to each day they fell on, and to the game's total
function global:Add-PlayTime($root, $id, $game, [datetime]$start, [datetime]$end) {
  if (-not $id -or $end -le $start) { return }
  $h = Get-PlayTime $root; if (-not $h.days[$id]) { $h.days[$id] = @{} }; if ($game -and -not $h.gdays[$id]) { $h.gdays[$id] = @{} }
  $s = $start
  while ($s -lt $end) {
    $next = $s.Date.AddDays(1); if ($end -lt $next) { $next = $end }; $k = $s.ToString('yyyy-MM-dd'); $sec = [int]($next - $s).TotalSeconds
    $h.days[$id][$k] = [int]$(if ($h.days[$id][$k]) { $h.days[$id][$k] } else { 0 }) + $sec
    if ($game) { if (-not $h.gdays[$id][$k]) { $h.gdays[$id][$k] = @{} }; $h.gdays[$id][$k][$game] = [int]$(if ($h.gdays[$id][$k][$game]) { $h.gdays[$id][$k][$game] } else { 0 }) + $sec }
    $s = $next
  }
  if ($game) {
    if (-not $h.games[$id]) { $h.games[$id] = @{} }
    $g = $h.games[$id][$game]; $secs = [int]$(if ($g) { $g.secs } else { 0 }) + [int]($end - $start).TotalSeconds
    $h.games[$id][$game] = [ordered]@{ secs = $secs; last = $end.ToString('s'); n = [int]$(if ($g -and $g.n) { $g.n } else { 0 }) + 1 }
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

# ---------- every player's own favorites and last played in ES-DE: Tools\player-lists.json
#   { "owner": "<id whose marks are in ES-DE's lists now>", "lists": { "<id>": { "<system>|<path>": { "favorite": "true", "lastplayed": "...", "playcount": "n" } } } }
#   Only while ES-DE is closed: the marks in the lists go to their owner, and the new player's go in. With accounts off nothing changes.
$global:OasisListFields = @('favorite', 'lastplayed', 'playcount')
function global:Switch-EsdeLists($root, [string]$to) {
  if (-not $to) { return $false }
  $f = Join-Path $root 'Tools\player-lists.json'; $j = $null
  try { if (Test-Path -LiteralPath $f) { $j = Get-Content -LiteralPath $f -Raw -Encoding UTF8 | ConvertFrom-Json } } catch {}
  $owner = $(if ($j -and $j.owner) { [string]$j.owner } else { 'main' }); if ($owner -eq $to) { return $false }
  $lists = @{}; if ($j -and $j.lists) { foreach ($pp in $j.lists.PSObject.Properties) { $m = @{}; foreach ($q in $pp.Value.PSObject.Properties) { $e = @{}; foreach ($r in $q.Value.PSObject.Properties) { $e[$r.Name] = [string]$r.Value }; $m[$q.Name] = $e }; $lists[$pp.Name] = $m } }
  $mine = @{}; $want = $(if ($lists[$to]) { $lists[$to] } else { @{} })
  $enc = New-Object Text.UTF8Encoding $false
  foreach ($gl in Get-ChildItem (Join-Path $root 'ES-DE\ES-DE\gamelists') -Filter gamelist.xml -Recurse -ErrorAction SilentlyContinue) {
    $sys = $gl.Directory.Name; if ($sys -in 'players', 'settings', 'exit') { continue }
    $x = New-Object Xml.XmlDocument; $x.PreserveWhitespace = $true
    try { $x.LoadXml([IO.File]::ReadAllText($gl.FullName, [Text.Encoding]::UTF8)) } catch { continue }
    $changed = $false
    foreach ($g in @($x.SelectNodes('/gameList/game | /gameList/folder'))) {
      $path = [string]$g.SelectSingleNode('path').InnerText; if (-not $path) { continue }; $key = "$sys|$path"
      # the owner's marks out (kept for them)
      $e = @{}
      foreach ($n in $global:OasisListFields) { $node = $g.SelectSingleNode($n); if ($node) { $e[$n] = $node.InnerText; $ws = $node.PreviousSibling; if ($ws -and $ws.NodeType -eq 'Whitespace') { [void]$g.RemoveChild($ws) }; [void]$g.RemoveChild($node); $changed = $true } }
      if ($e.Count) { $mine[$key] = $e }
      # the new player's in, before the game's closing line
      $w = $want[$key]
      if ($w) {
        $last = $g.LastChild; $pad = $(if ($last -and $last.NodeType -eq 'Whitespace') { $last.Value } else { "`n  " })
        foreach ($n in $global:OasisListFields) { if ($w[$n]) { $el = $x.CreateElement($n); $el.InnerText = $w[$n]; $wsn = $x.CreateWhitespace("$pad  "); if ($last -and $last.NodeType -eq 'Whitespace') { [void]$g.InsertBefore($wsn, $last); [void]$g.InsertBefore($el, $last) } else { [void]$g.AppendChild($wsn); [void]$g.AppendChild($el) }; $changed = $true } }
      }
    }
    if ($changed) { $sw = New-Object IO.StreamWriter($gl.FullName, $false, $enc); $x.Save($sw); $sw.Close() }
  }
  $lists[$owner] = $mine; $lists.Remove($to) | Out-Null
  [IO.File]::WriteAllText($f, ([ordered]@{ owner = $to; lists = $lists } | ConvertTo-Json -Depth 6), $enc)
  $true
}
# ES-DE open now? (its lists can only change while it is closed)
function global:Test-EsdeOpen($root) { $exe = Join-Path $root 'ES-DE\ES-DE.exe'; [bool](Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }) }

# ---------- the play time report (Settings > Players): weeks, day names, the games' names as ES-DE shows them ----------
# the week starts on Sunday when the weekend is Friday and Saturday, else on Monday
function global:Get-WeekStart($o, [datetime]$day) { $first = $(if ($o.weekend -eq 'satsun') { 1 } else { 0 }); $day.Date.AddDays(-((([int]$day.DayOfWeek) - $first + 7) % 7)) }
function global:Get-DayName([datetime]$d, $lang) { if ($lang -eq 'en') { $d.ToString('ddd', [Globalization.CultureInfo]::InvariantCulture) } else { @('الأحد', 'الاثنين', 'الثلاثاء', 'الأربعاء', 'الخميس', 'الجمعة', 'السبت')[[int]$d.DayOfWeek] } }
# "29 نوفمبر" / "Nov 29" (the Gregorian months: Arabic culture would give the Hijri calendar)
function global:Get-ShortDate([datetime]$d, $lang) {
  if ($lang -eq 'en') { return $d.ToString('MMM d', [Globalization.CultureInfo]::InvariantCulture) }
  "$($d.Day) $(@('يناير', 'فبراير', 'مارس', 'أبريل', 'مايو', 'يونيو', 'يوليو', 'أغسطس', 'سبتمبر', 'أكتوبر', 'نوفمبر', 'ديسمبر')[$d.Month - 1])"
}
# a played game's name as ES-DE shows it, and its system's name: "<root-relative file>" -> @(name, system)
function global:Get-GameTitle($root, $key) {
  if (-not $global:OasisTitles) { $global:OasisTitles = @{}; $global:OasisSysNames = @{} }
  $parts = @($key -split '[\\/]'); $low = @($parts | ForEach-Object { $_.ToLowerInvariant() }); $ix = [array]::IndexOf($low, 'games'); if ($ix -lt 0) { $ix = [array]::IndexOf($low, 'roms') }   # Games\<system>\<file>: ES-DE's ROMDirectory
  $name = [IO.Path]::GetFileNameWithoutExtension($parts[-1]); $sys = ''
  if ($ix -ge 0 -and $ix + 2 -lt $parts.Count) {
    $sys = $parts[$ix + 1]; $rel = './' + (($parts[($ix + 2)..($parts.Count - 1)]) -join '/')
    $es = Join-Path $root 'ES-DE\ES-DE'
    if (-not $global:OasisTitles.ContainsKey($sys)) {
      $m = @{}; try { [xml]$x = Get-Content (Join-Path $es "gamelists\$sys\gamelist.xml") -Raw -Encoding UTF8; foreach ($g in $x.gameList.game) { if ($g.path -and $g.name) { $m[[string]$g.path] = [string]$g.name } } } catch {}
      $global:OasisTitles[$sys] = $m
    }
    if ($global:OasisTitles[$sys][$rel]) { $name = $global:OasisTitles[$sys][$rel] }
    if (-not $global:OasisSysNames.Count) { try { [xml]$sx = Get-Content (Join-Path $es 'custom_systems\es_systems.xml') -Raw -Encoding UTF8; foreach ($s in $sx.systemList.system) { $global:OasisSysNames[[string]$s.name] = [string]$s.fullname } } catch {} }
    if ($global:OasisSysNames[$sys]) { $sys = $global:OasisSysNames[$sys] }
  }
  @($name, $sys)
}

# ---------- "Who are you?" on the controller (Oasis Play's start, and "Switch player" in the game menu); Pads must be open ----------
# returns the chosen player's id, or $null for back
function global:Show-WhoPicker($root) {
  $po = Get-Players $root; $local = @($po.players | Where-Object { $_.where -ne 'online' }); $now = Get-Date
  # one line under each circle (the redesign's "Who are you?"): admin, a child's time today, or own saves; a child out of time is faded
  $tEn = @(); $tAr = @(); $fade = @(); $warn = @(); $lock = @()
  foreach ($p in $local) {
    $kind = Get-PlayerKind $p; $e = ''; $a = ''; $f = $false
    if ($kind -eq 'admin') { $e = 'Admin'; $a = 'مسؤول' }
    elseif ($kind -eq 'child') {
      $al = Get-PlayAllowance $root $p $now
      if (-not $al.ok -and $al.why -eq 'hours') { $e = 'Not play time now'; $a = 'مو وقت لعبه الحين'; $f = $true }
      elseif (-not $al.ok) { $e = 'No time left today'; $a = 'خلص وقته'; $f = $true }
      elseif ($al.left -ge 0) { $e = "$(Format-Minutes $al.left 'en') left"; $a = "باقي $(Format-Minutes $al.left 'ar')" }
    }
    elseif ($po.own) { $e = 'Own saves'; $a = 'ملفات حفظه لحاله' }
    $tEn += $e; $tAr += $a; $fade += $f; $warn += $f; $lock += [bool]$p.code
  }
  $names = [string[]]@($local | ForEach-Object { [string]$_.name })
  $sel = [Math]::Max(0, [array]::IndexOf(@($local | ForEach-Object { $_.id }), $po.current))
  $poll = [Func[int]] { [GameLauncher.Pads]::Poll() }
  while ($true) {
    $k = [GameLauncher.InGameMenu]::PickWho($names, [string[]]@($local | ForEach-Object { [string]$_.color }), [string[]]$tEn, [string[]]$tAr, [bool[]]$fade, [bool[]]$lock, [bool[]]$warn, $sel, $poll)
    if ($k -lt 0) { return $null }
    $pk = $local[$k]; $sel = $k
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

# ---------- online accounts per player: RPCS3's RPCN, Lichii's Nextendo, Cemu's Pretendo
# "shareOnline" in players.json (Settings > Players; on when missing): every player plays online with the first player's (main's) sign-ins.
# Off: each player signs in with their own (Settings > Players > Online accounts); until they do, they play without online.
#   RPCS3 has one sign-in for all its users (config\rpcn.yml): each player's is kept in Players\<id>\Online\rpcn.yml, put in place before their game
#   Lichii has one per Switch user (user\config\nextendo\<user>.json): sharing puts a copy of main's in the player's user
#   Cemu has one per user (its account.dat): sharing copies main's sign-in lines into the player's
# Players\online-accounts.json: whose RPCN sign-in RPCS3 has now ("rpcs3"), the players whose Nextendo file is a copy of main's ("nxCopies")
function global:Get-OnlineState($root) {
  $f = Join-Path $root 'Players\online-accounts.json'
  try { if (Test-Path -LiteralPath $f) { $s = Get-Content -LiteralPath $f -Raw -Encoding UTF8 | ConvertFrom-Json; if ($s) { return $s } } } catch {}
  [pscustomobject]@{ rpcs3 = 'main'; nxCopies = @() }
}
function global:Save-OnlineState($root, $s) {
  $f = Join-Path $root 'Players\online-accounts.json'; New-Item -ItemType Directory -Force (Split-Path $f) | Out-Null
  [IO.File]::WriteAllText($f, ($s | ConvertTo-Json -Depth 3), (New-Object Text.UTF8Encoding $false))
}
# whose sign-ins this player plays online with: main's (the first player, or sharing on), or their own
function global:Get-OnlineUser($o, $p) { if (-not $p -or $p.id -eq 'main' -or $o.shareOnline) { 'main' } else { [string]$p.id } }

# RPCS3: the sign-in of $user in config\rpcn.yml (the one there goes back to its owner first); none yet = an empty one. RPCN stays on
# (the setup's choice, Tools\emu-settings.json) only with a sign-in: without one RPCS3 starts the game offline. Returns: signed in
function global:Use-Rpcs3Online($root, $user) {
  $cfg = Join-Path $root 'Emulators\RPCS3\config'; $live = Join-Path $cfg 'rpcn.yml'
  $keep = { param($id) Join-Path $root "Players\$id\Online\rpcn.yml" }
  $st = Get-OnlineState $root; $have = $(if ($st.rpcs3) { [string]$st.rpcs3 } else { 'main' })
  if ($have -ne $user) {
    if (Test-Path -LiteralPath $live) { $k = & $keep $have; New-Item -ItemType Directory -Force (Split-Path $k) | Out-Null; Copy-Item -LiteralPath $live $k -Force }
    $mine = & $keep $user
    if (Test-Path -LiteralPath $mine) { Copy-Item -LiteralPath $mine $live -Force }
    elseif (Test-Path -LiteralPath $live) { [IO.File]::WriteAllText($live, [regex]::Replace([IO.File]::ReadAllText($live), '(?m)^(NPID|Password|Token):[^\r\n]*', '${1}: ""'), (New-Object Text.UTF8Encoding $false)) }
    $st | Add-Member rpcs3 $user -Force; Save-OnlineState $root $st
  }
  $in = (Test-Path -LiteralPath $live) -and ([IO.File]::ReadAllText($live) -match '(?m)^NPID:[ \t]*"?[^"\s]')
  $on = $null; try { $on = (Get-Content (Join-Path $root 'Tools\emu-settings.json') -Raw -Encoding UTF8 | ConvertFrom-Json).RPCS3.online } catch {}
  $yml = Join-Path $cfg 'config.yml'
  if ($null -ne $on -and (Test-Path -LiteralPath $yml)) {
    $net = $(if ($on -and $in) { @('Connected', 'RPCN') } else { @('Disconnected', 'Disconnected') })
    $t = [IO.File]::ReadAllText($yml); $n = $t
    foreach ($kv in @(@('Internet enabled', $net[0]), @('PSN status', $net[1]))) { $n = [regex]::Replace($n, "(?m)^(\s+$($kv[0]):) [^\r\n]*", "`${1} $($kv[1])") }
    if ($n -ne $t) { [IO.File]::WriteAllText($yml, $n, (New-Object Text.UTF8Encoding $false)) }
  }
  $in
}
function global:Test-Rpcs3Online($root, $user) {   # does $user have an RPCN sign-in (in RPCS3 now, or kept)
  $st = Get-OnlineState $root; $have = $(if ($st.rpcs3) { [string]$st.rpcs3 } else { 'main' })
  $f = $(if ($have -eq $user) { Join-Path $root 'Emulators\RPCS3\config\rpcn.yml' } else { Join-Path $root "Players\$user\Online\rpcn.yml" })
  (Test-Path -LiteralPath $f) -and ([IO.File]::ReadAllText($f) -match '(?m)^NPID:[ \t]*"?[^"\s]')
}

# Lichii: a Switch user's Nextendo file is named by the user's id; the ways an id can be written (as kept in profiles.dat, as Lichii writes it, ...)
function global:Get-UuidForms($hex) {
  $b = for ($i = 0; $i -lt 32; $i += 2) { $hex.Substring($i, 2) }
  $swap = (-join $b[15..8]) + (-join $b[7..0]); $rev = -join $b[15..0]
  $dash = { param($h) '{0}-{1}-{2}-{3}-{4}' -f $h.Substring(0, 8), $h.Substring(8, 4), $h.Substring(12, 4), $h.Substring(16, 4), $h.Substring(20) }
  @($hex, $swap, $rev, (& $dash $hex), (& $dash $swap), (& $dash $rev))
}
function global:Find-NextendoFile($dir, $hex) {   # @(file, which form, upper case) or $null
  if (-not $hex -or -not (Test-Path -LiteralPath $dir)) { return $null }
  $forms = Get-UuidForms $hex
  foreach ($f in Get-ChildItem -LiteralPath $dir -Filter *.json -File -ErrorAction SilentlyContinue) {
    for ($i = 0; $i -lt $forms.Count; $i++) { if ($f.BaseName -ieq $forms[$i]) { return , @($f, $i, ($f.BaseName -cmatch '[A-F]')) } } }
  $null
}
# sharing on: the player's Switch user gets a copy of main's (the first user's) Nextendo sign-in; off: that copy goes (their own stays)
function global:Use-LichiiOnline($root, $p, $user) {
  if (-not $p -or $p.id -eq 'main' -or -not $p.yuzu) { return }
  $li = Join-Path $root 'Emulators\Lichii\user'; $nx = Join-Path $li 'config\nextendo'
  $first = @(Get-YuzuUsers $li)[0]; if (-not $first) { return }
  $st = Get-OnlineState $root; $copies = @($st.nxCopies | Where-Object { $_ }); $mine = Find-NextendoFile $nx ([string]$p.yuzu)
  if ($user -eq 'main') {
    $theirs = Find-NextendoFile $nx $first.uuid; if (-not $theirs) { return }
    if ($mine -and $p.id -notin $copies) { return }   # they signed in with their own: it stays
    $name = (Get-UuidForms ([string]$p.yuzu))[$theirs[1]]; if ($theirs[2]) { $name = $name.ToUpper() }
    Copy-Item -LiteralPath $theirs[0].FullName (Join-Path $nx "$name.json") -Force
    if ($p.id -notin $copies) { $st | Add-Member nxCopies (@($copies) + $p.id) -Force; Save-OnlineState $root $st }
  } elseif ($p.id -in $copies) {
    if ($mine) { Remove-Item -LiteralPath $mine[0].FullName -Force }
    $st | Add-Member nxCopies @($copies | Where-Object { $_ -ne $p.id }) -Force; Save-OnlineState $root $st
  }
}
# Lichii opens on this Switch user next time (its place among the users; 0 = the first, main's)
function global:Set-LichiiCurrentUser($root, $index) {
  $f = Join-Path $root 'Emulators\Lichii\user\config\qt-config.ini'; if (-not (Test-Path -LiteralPath $f)) { return }
  $t = [IO.File]::ReadAllText($f); $n = [regex]::Replace([regex]::Replace($t, '(?m)^current_user\\default=.*$', 'current_user\default=false'), '(?m)^current_user=.*$', "current_user=$index")
  if ($n -ne $t) { [IO.File]::WriteAllText($f, $n, (New-Object Text.UTF8Encoding $false)) }
}
function global:Test-LichiiOnline($root, $p) {
  $li = Join-Path $root 'Emulators\Lichii\user'
  $hex = $(if ($p.id -eq 'main') { (@(Get-YuzuUsers $li)[0]).uuid } else { [string]$p.yuzu })
  [bool](Find-NextendoFile (Join-Path $li 'config\nextendo') $hex)
}

# Cemu: sharing copies main's sign-in lines (Pretendo) into the player's account.dat; off: a copy of main's is taken out again
function global:Use-CemuOnline($root, $p, $cid, $user) {
  if (-not $p -or $p.id -eq 'main') { return }
  $act = Join-Path $root 'Emulators\Cemu\mlc01\usr\save\system\act'
  $mf = Join-Path $act '80000001\account.dat'; $pf = Join-Path $act ('{0:x8}\account.dat' -f $cid)
  if (-not ((Test-Path -LiteralPath $mf) -and (Test-Path -LiteralPath $pf))) { return }
  $keys = 'AccountId', 'PrincipalId', 'IsPasswordCacheEnabled', 'AccountPasswordCache', 'EmailAddress'
  $read = { param($f) $m = @{}; foreach ($l in [IO.File]::ReadAllLines($f)) { if ($l -match '^([^=]+)=(.*)$') { $m[$matches[1]] = $matches[2] } }; $m }
  $mm = & $read $mf; $pm = & $read $pf
  $signed = { param($m) $m['PrincipalId'] -and $m['PrincipalId'] -notmatch '^0*$' }
  $want = $null
  if ($user -eq 'main') { if (& $signed $mm) { $want = @{}; foreach ($k in $keys) { $want[$k] = [string]$mm[$k] } } }
  elseif ((& $signed $mm) -and $pm['PrincipalId'] -eq $mm['PrincipalId']) {
    $want = @{ AccountId = "oasis$($p.id)"; PrincipalId = '0'; IsPasswordCacheEnabled = '0'; AccountPasswordCache = ('0' * ([string]$mm['AccountPasswordCache']).Length); EmailAddress = '' } }
  if (-not $want) { return }
  $lines = foreach ($l in [IO.File]::ReadAllLines($pf)) { if ($l -match '^([^=]+)=' -and $want.ContainsKey($matches[1])) { "$($matches[1])=$($want[$matches[1]])" } else { $l } }
  [IO.File]::WriteAllLines($pf, [string[]]$lines)
}
