<#
  Oasis Play - Settings > "Game files": every game with its number in its emulator and buttons for its files
  (saves, save states, texture packs / mods, cheats, the emulator's own settings for this game, shader cache, screenshots),
  its patches and Switch mods on/off, play time, size, update / DLC and PS3 status. Data: Tools\game-files.json (game-files.ps1).
  Dot-sourced by Install.ps1 (settings mode); everything the window's buttons call is global (button handlers cannot see script functions).
#>
# the Arabic fan translations ("Arabic translation…" on a game's page)
. (Join-Path $PSScriptRoot 'ArabicPatch.ps1')
function global:GF-Open($path, [switch]$Select) {
  if (-not $path) { return }
  if ($Select -and (Test-Path -LiteralPath $path)) { Start-Process explorer.exe "/select,`"$path`""; return }
  if (-not (Test-Path -LiteralPath $path)) { New-Item -ItemType Directory -Force $path | Out-Null }
  Start-Process explorer.exe "`"$path`""
}
function global:GF-Busy {   # an emulator open: its files are in use
  $root = $global:OasisPayload
  if (@(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -like (Join-Path $root 'Emulators\*') }).Count) { [Windows.MessageBox]::Show((L 'اقفل اللعبة والمحاكي أول.' 'Close the game and the emulator first.'), (L 'ملفات الألعاب' 'Game files')) | Out-Null; return $true }
  $false
}
function global:GF-Recycle($p) {
  if (-not $p -or -not (Test-Path -LiteralPath $p)) { return }
  Add-Type -AssemblyName Microsoft.VisualBasic
  if ((Get-Item -LiteralPath $p).PSIsContainer) { [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory($p, 'OnlyErrorDialogs', 'SendToRecycleBin') } else { [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteFile($p, 'OnlyErrorDialogs', 'SendToRecycleBin') }
}
# a cover in its own shape (PS1 square, PS2 tall, SNES wide) inside a w x h space
function global:GF-Img($p, $w, $h) {
  if ($p -and (Test-Path -LiteralPath $p)) { try { $b = New-Object Windows.Media.Imaging.BitmapImage; $b.BeginInit(); $b.UriSource = [Uri]$p; $b.DecodePixelWidth = [int]($w * 1.5); $b.CacheOption = 'OnLoad'; $b.EndInit(); $i = New-Object Windows.Controls.Image; $i.Source = $b; $i.Width = $w; $i.Height = $h; $i.Stretch = 'Uniform'; $i.VerticalAlignment = 'Bottom'; return $i } catch {} }
  $x = New-Object Windows.Controls.Border; $x.Width = $w; $x.Height = $h; $x.Background = $global:OasisDim; $x.CornerRadius = 4; $x
}
function global:GF-Time($s) { if ($null -eq $s) { return (L 'ما يتسجّل في هالمحاكي' 'Not counted in this emulator') }; if ($s -lt 60) { return (L 'أقل من دقيقة' 'Under a minute') }; $h = [math]::Floor($s / 3600); $m = [math]::Floor(($s % 3600) / 60); if ($h) { (L "$h ساعة و $m دقيقة" "$h h $m min") } else { (L "$m دقيقة" "$m min") } }
function global:GF-Size($b) { if ($b -ge 1GB) { (L '{0:N1} جيجا' '{0:N1} GB') -f ($b / 1GB) } elseif ($b -ge 1MB) { (L '{0:N0} ميجا' '{0:N0} MB') -f ($b / 1MB) } elseif ($b -gt 0) { (L 'أقل من ميجا' 'Under 1 MB') } else { (L 'ما فيه ملفات للحين' 'No files yet') } }

# the emulator's per-game settings back to its own (our 16:9 patches and cheat lists stay; RPCS3, Lichii, Cemu, RetroArch per-game files go to the Recycle Bin)
function global:GF-ResetSettings($g) {
  $f = $g.settings; if (-not $f -or -not (Test-Path -LiteralPath $f)) { return (L 'ما فيه إعدادات خاصة لهاللعبة، هي على الإعدادات العامة.' 'No settings of its own for this game; it uses the general settings.') }
  switch ($g.emu) {
    { $_ -in 'duckstation', 'pcsx2' } {
      $keep = @(Get-Content -LiteralPath $f | Where-Object { $_ -match '^Enable = ' }); $new = if ($keep.Count) { "[Patches]`r`n" + ($keep -join "`r`n") + "`r`n" } else { '' }
      GF-Recycle $f; if ($new) { [IO.File]::WriteAllText($f, $new) }
      if ($g.emu -eq 'pcsx2') { Add-Content -LiteralPath $f "`r`n[EmuCore]`r`nEnableCheats = true" }
    }
    'dolphin' {
      $t = [IO.File]::ReadAllText($f); $o = New-Object Text.StringBuilder
      foreach ($p in [regex]::Matches($t, '(?ms)^\[([^\]]+)\]\r?\n(.*?)(?=^\[|\z)')) { if ($p.Groups[1].Value -in 'Gecko', 'ActionReplay', 'Gecko_Enabled', 'ActionReplay_Enabled') { [void]$o.Append("[$($p.Groups[1].Value)]`r`n$($p.Groups[2].Value.TrimEnd())`r`n`r`n") } }
      if ($t -match '(?m)^\$+16:9') { [void]$o.Append("[Video_Settings]`r`nAspectRatio = 1`r`n") }
      GF-Recycle $f; if ($o.Length) { [IO.File]::WriteAllText($f, $o.ToString()) }
    }
    default { GF-Recycle $f }
  }
  (L 'رجعت إعدادات اللعبة لإعدادات المحاكي العامة. النسخة القديمة في سلة المحذوفات.' "The game's settings are back to the emulator's general settings. The old copy is in the Recycle Bin.")
}
# patches on/off: "Enable = <name>" lines in the game's [Patches] (PCSX2, DuckStation)
function global:GF-SetPatch($g, $name, [bool]$on) {
  if ($g.emu -eq 'rpcs3') { $p = @($g.patches | Where-Object { $_.name -eq $name })[0]; if ($p) { GF-Rpcs3Patch $p $on }; return }
  $f = $g.settings; if (-not $f) { return }
  $lines = New-Object Collections.Generic.List[string]; if (Test-Path -LiteralPath $f) { foreach ($l in [IO.File]::ReadAllLines($f)) { $lines.Add($l) } }
  $line = "Enable = $name"
  for ($i = $lines.Count - 1; $i -ge 0; $i--) { if ($lines[$i].Trim() -eq $line) { $lines.RemoveAt($i) } }
  if ($on) {
    $sec = -1; for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i].Trim() -eq '[Patches]') { $sec = $i; break } }
    if ($sec -lt 0) { if ($lines.Count) { $lines.Add('') }; $lines.Add('[Patches]'); $lines.Add($line) } else { $lines.Insert($sec + 1, $line) }
  }
  New-Item -ItemType Directory -Force (Split-Path $f) | Out-Null; [IO.File]::WriteAllText($f, (($lines -join "`r`n").Trim() + "`r`n"))
}# Switch mods on/off: Lichii's [DisabledAddOns] in qt-config.ini (title IDs in decimal, disabled names per game)
function global:GF-SetMod($g, $name, [bool]$on) {
  # Lichii's list, and Fritchii's when it is here (a game switched to it reads the same mods: on or off in both)
  foreach ($q in @(@('Lichii', 'Fritchii') | ForEach-Object { Join-Path $global:OasisPayload "Emulators\$_\user\config\qt-config.ini" } | Where-Object { Test-Path $_ })) {
  $t = [IO.File]::ReadAllText($q); $m = [regex]::Match($t, '(?ms)^\[DisabledAddOns\]\r?\n(.*?)(?=^\[|\z)')
  $games = [ordered]@{}; $cur = @{}
  if ($m.Success) { foreach ($l in $m.Groups[1].Value -split '\r?\n') {
      if ($l -match '^(\d+)\\title_id=(\d+)') { $cur[$Matches[1]] = [uint64]$Matches[2]; if (-not $games.Contains([uint64]$Matches[2])) { $games[[uint64]$Matches[2]] = New-Object Collections.Generic.List[string] } }
      elseif ($l -match '^(\d+)\\disabled\\\d+\\d=(.+)$') { $tid = $cur[$Matches[1]]; if ($null -ne $tid) { $games[$tid].Add($Matches[2]) } } } }
  $tid = [Convert]::ToUInt64($g.id, 16); if (-not $games.Contains($tid)) { $games[$tid] = New-Object Collections.Generic.List[string] }
  if ($on) { [void]$games[$tid].Remove($name) } elseif (-not $games[$tid].Contains($name)) { $games[$tid].Add($name) }
  $o = New-Object Text.StringBuilder; [void]$o.Append("[DisabledAddOns]`r`n"); $n = 0
  foreach ($k in $games.Keys) { $n++; [void]$o.Append("$n\title_id\default=false`r`n$n\title_id=$k`r`n$n\disabled\size=$($games[$k].Count)`r`n"); $j = 0; foreach ($d in $games[$k]) { $j++; [void]$o.Append("$n\disabled\$j\d\default=false`r`n$n\disabled\$j\d=$d`r`n") } }
  [void]$o.Append("size=$n`r`n`r`n")
  $t = if ($m.Success) { $t.Substring(0, $m.Index) + $o.ToString() + $t.Substring($m.Index + $m.Length) } else { $t.TrimEnd() + "`r`n`r`n" + $o.ToString() }
  [IO.File]::WriteAllText($q, $t)
  }
}

# the game's cheat list (the same one as the in-game menu, cheats\menus\<emulator>.json) and which cheats are on; with $Set, turns them on/off
function global:GF-Cheats($g, [int[]]$Set) {
  $lib = Join-Path $global:OasisPayload 'Tools\GameLauncher\cheats\CheatLib.ps1'; if (-not (Test-Path $lib)) { return $null }
  . $lib
  $e = $null; try { $e = Get-CheatMenu $g.emu (Join-Path $global:OasisPayload $g.file) } catch {}
  if (-not $e) { return $null }
  if ($null -ne $Set) { Set-CheatValues $e $Set }
  $v = Get-CheatValues $e; @{ entry = $e; values = [int[]]$v }
}

# RPCS3 patches on/off: config\patch_config.yml, the file RPCS3's own Patch Manager writes:
#   <hash>: / <patch name>: / <game title>: / <serial>: / <version>: / Enabled: true      ($p.rpcs3 lists each hash, title, serial, version of the patch)
# The file is read as an indented tree, the patch's branches set, and written back (other patches and their values stay as they are).
function global:GF-Rpcs3Patch($p, [bool]$on) {
  $f = Join-Path $global:OasisPayload 'Emulators\RPCS3\config\patch_config.yml'
  $unq = { param($s) $s = $s.Trim(); if ($s.Length -ge 2 -and $s[0] -eq '"' -and $s[-1] -eq '"') { $s.Substring(1, $s.Length - 2) -replace '\\"', '"' -replace '\\\\', '\' } elseif ($s.Length -ge 2 -and $s[0] -eq "'" -and $s[-1] -eq "'") { $s.Substring(1, $s.Length - 2) -replace "''", "'" } else { $s } }
  $qk = { param($k) if ($k -match '^[A-Za-z0-9_.()\- ]+$' -and $k -eq $k.Trim()) { $k } else { '"' + ($k -replace '\\', '\\' -replace '"', '\"') + '"' } }
  $new = { param($key, $lv, $line) $o = @{ key = $key; lv = [int]$lv; line = $line }; $o.kids = [Collections.ArrayList]::new(); $o }   # (lv as a number: "-1" given to a script block comes as text)
  $root = & $new $null -1 $null; $stack = [Collections.ArrayList]::new(); [void]$stack.Add($root)
  if (Test-Path -LiteralPath $f) {
    foreach ($l in [IO.File]::ReadAllLines($f)) {
      if (-not $l.Trim()) { continue }
      $lv = [int][Math]::Floor(($l.Length - $l.TrimStart().Length) / 2); $s = $l.Trim()
      $key = if ($s -match '^"((?:[^"\\]|\\.)*)"\s*:') { & $unq "`"$($Matches[1])`"" } elseif ($s -match "^'((?:[^']|'')*)'\s*:") { & $unq "'$($Matches[1])'" } elseif ($s -match '^([^:]+):') { $Matches[1].Trim() } else { $null }
      while ($stack[$stack.Count - 1].lv -ge $lv) { $stack.RemoveAt($stack.Count - 1) }
      $n = & $new $key $lv $l; [void]$stack[$stack.Count - 1].kids.Add($n); [void]$stack.Add($n)
    }
  }
  $child = { param($node, $key, [switch]$Make) foreach ($k in $node.kids) { if ($k.key -eq $key) { return $k } }; if ($Make) { $lv = $node.lv + 1; $n = & $new $key $lv (('  ' * $lv) + (& $qk $key) + ':'); [void]$node.kids.Add($n); return $n }; $null }
  foreach ($e in @($p.rpcs3)) {
    $path = @($e.hash, $p.name, $e.title, $e.serial, $e.ver)
    if ($on) {
      $n = $root; foreach ($k in $path) { $n = & $child $n $k -Make }
      $en = & $child $n 'Enabled'; if ($en) { $en.line = ('  ' * 5) + 'Enabled: true' } else { [void]$n.kids.Add((& $new 'Enabled' 5 (('  ' * 5) + 'Enabled: true'))) }
    } else {
      $chain = @($root); $n = $root; foreach ($k in $path) { $n = & $child $n $k; if (-not $n) { break }; $chain += $n }
      if (-not $n) { continue }
      $en = & $child $n 'Enabled'; if ($en) { $en.line = ('  ' * 5) + 'Enabled: false' }
      if ($n.kids.Count -le 1) { for ($i = $chain.Count - 1; $i -ge 1; $i--) { [void]$chain[$i - 1].kids.Remove($chain[$i]); if ($chain[$i - 1].kids.Count) { break } } }   # nothing else there: the branch goes
    }
  }
  $out = New-Object Collections.Generic.List[string]
  $emit = { param($node) foreach ($k in $node.kids) { $out.Add($k.line); & $emit $k } }
  & $emit $root
  [void][IO.Directory]::CreateDirectory((Split-Path $f)); [IO.File]::WriteAllText($f, ($out -join "`n"), (New-Object Text.UTF8Encoding $false))   # (as RPCS3 writes it: no line break at the end)
}
# PS2: a .pnach the person downloaded (GameHacking.org...) into the game's cheat file: one cheat per purpose with English / Arabic names,
# added next to what the file already has; then the cheat lists again. Returns what to tell the person.
function global:GF-AddPs2Cheats($g, $file) {
  if (-not ($g.id -and $g.crc)) { return (L 'رقم اللعبة مو معروف للحين: شغّلها مرة وحدة عن طريق Oasis Play، وبعدين أضف الملف.' "The game's ID is not known yet: play it once through Oasis Play, then add the file.") }
  $root = $global:OasisPayload; $lib = Join-Path $root 'Tools\GameLauncher\cheats\CheatLib.ps1'; if (-not (Test-Path $lib)) { return (L 'ما لقيت أدوات الغش.' "Couldn't find the cheat tools.") }
  . $lib
  $txt = try { Read-Utf8 $file } catch { return (L 'ما قدرت أقرا الملف.' "Couldn't read the file.") }
  $groups = [ordered]@{}; $cur = $null
  foreach ($l in ($txt -split "`r?`n")) {
    if ($l -match '^\[(.+)\]\s*$') { $cur = $matches[1].Trim(); continue }
    if ($cur -and $l -match '^\s*patch\s*=') { if (-not $groups.Contains($cur)) { $groups[$cur] = @() }; $groups[$cur] += $l.Trim() }
  }
  if (-not $groups.Count) { return (L 'الملف ما فيه أكواد PCSX2 (سطور patch=). تأكد إنك اخترت الصيغة PCSX2 (.pnach).' 'The file has no PCSX2 codes (patch= lines). Make sure you chose the PCSX2 (.pnach) format.') }
  $dst = Join-Path $root "Emulators\PCSX2\cheats\$($g.id)_$($g.crc).pnach"
  $have = [ordered]@{}; $title = "gametitle=$($g.name) [$($g.id)] [$($g.crc)]"; $cur = $null
  if (Test-Path -LiteralPath $dst) { foreach ($l in ((Read-Utf8 $dst) -split "`r?`n")) { if ($l -match '^gametitle=') { $title = $l; continue }; if ($l -match '^\[(.+)\]\s*$') { $cur = $matches[1]; $have[$cur] = @(); continue }; if ($cur -and $l.Trim() -and $l -notmatch '^\s*//') { $have[$cur] += $l } } }
  $haveCats = @($have.Keys | ForEach-Object { $_ -replace ' / ', '|' })
  $added = @(); $skipped = 0
  foreach ($k in $groups.Keys) { $c = Get-CheatCat (($k -split '\\')[-1]); if (-not $c) { $skipped++; continue }; if ($c -in $haveCats) { continue }; $have[($c -replace '\|', ' / ')] = $groups[$k]; $haveCats += $c; $added += ($c -split '\|')[(L 1 0)] }
  if (-not $added.Count) { return (L "ما انضاف شي: الغش اللي في الملف موجود عندك، أو أنواعه ما نعرفها ($skipped غش)." "Nothing added: the cheats in the file are already here, or their kind is unknown ($skipped cheats).") }
  # (the first line is not the downloaded collection's mark, so the cheat lists keep this file as it is)
  $sb = New-Object Text.StringBuilder; [void]$sb.AppendLine('// tidied: one cheat per purpose (codes added from a downloaded file)'); [void]$sb.AppendLine($title)
  foreach ($k in (Sort-Cats @($have.Keys | ForEach-Object { $_ -replace ' / ', '|' }))) { $n = $k -replace '\|', ' / '; [void]$sb.AppendLine(); [void]$sb.AppendLine("[$n]"); foreach ($l in $have[$n]) { [void]$sb.AppendLine($l) } }
  [void][IO.Directory]::CreateDirectory((Split-Path $dst)); Write-Utf8 $dst $sb.ToString()
  & (Join-Path $root 'Tools\GameLauncher\cheats\Build-CheatMenus.ps1') -Only pcsx2 -Root $root.TrimEnd('\') | Out-Null
  (L "انضاف $($added.Count) غش: $($added -join '، ')." "Added $($added.Count) cheats: $($added -join ', ').") + $(if ($skipped) { (L "`n($skipped غش ما انضاف لأن نوعه ما نعرفه، أو مكرر.)" "`n($skipped cheats not added because their kind is unknown, or they are repeated.)") } else { '' })
}

# ---------- another emulator for one game (Tools\game-emulators.json, read by Launch.ps1): the choices and what moves between them
# each one keeps its saves where the main one does (Update-Emulators "other emulators"), so the saves are there either way
function global:GF-EmuChoices($g) {
  $c = $(if ($g.emu -eq 'lichii') { 'switch' } elseif ($g.emu -eq 'retroarch') { [string]$g.core } else { '' })
  switch ($c) {
    'switch' { @{ main = 'Lichii'; alts = @(@{ id = 'fritchii'; name = 'Fritchii'; up = 'Fritchii'; exe = 'Emulators\Fritchii\fritchii.exe'; size = 75
      note = (L 'نسخة من Lichii متخصصة في زيلدا أوكارينا (سويتش 2): أسرع فيها وفيها إصلاحات لها.' "A Lichii made for Zelda: Ocarina of Time (Switch 2): faster in it, with fixes for it.")
      moves = (L 'ملفات الحفظ، والمودات، والتحديثات والإضافات، والمفاتيح: Fritchii يقرا من نفس مجلدات Lichii.' "Saves, mods, updates and add-ons, and keys: Fritchii reads from Lichii's own folders.")
      stays = (L 'إعدادات اللعبة الخاصة داخل المحاكي، والكاش (يتسوى من جديد أول مرة، وFritchii يجهّز الشيدرات مرة وحدة).' "The game's own settings inside the emulator, and the cache (made again the first time; Fritchii prepares its shaders once).") }) } }
    'ppsspp' { @{ main = 'RetroArch (PPSSPP)'; alts = @(@{ id = 'ppsspp'; name = 'PPSSPP'; up = 'PPSSPP'; exe = 'Emulators\PPSSPP\PPSSPPWindows64.exe'; size = 20
      note = (L 'برنامج PPSSPP نفسه بدل نسخته داخل RetroArch، لو اللعبة فيها مشكلة هناك.' 'The PPSSPP program itself instead of its copy inside RetroArch, if the game has a problem there.')
      moves = (L 'ملفات الحفظ، والغش، وحزم الصور: نفس مجلد PSP.' 'Saves, cheats and texture packs: the same PSP folder.')
      stays = (L 'حفظ الحالة (كل محاكي له حفظ حالته)، وقائمة الغش داخل اللعبة.' 'Save states (each emulator has its own), and the in-game cheat list.') }) } }
    'melondsds' { @{ main = 'RetroArch (melonDS DS)'; alts = @(@{ id = 'melonds'; name = 'melonDS'; up = 'melonDS'; exe = 'Emulators\melonDS\melonDS.exe'; size = 20
      note = (L 'برنامج melonDS نفسه بدل نسخته داخل RetroArch، لو اللعبة فيها مشكلة هناك.' 'The melonDS program itself instead of its copy inside RetroArch, if the game has a problem there.')
      moves = (L 'ملف الحفظ: ينتسخ الأحدث للمحاكي اللي تشغّل فيه، كل مرة تشغّل اللعبة.' 'The save: the newest is copied for the emulator you play with, each time the game starts.')
      stays = (L 'حفظ الحالة (كل محاكي له حفظ حالته)، وقائمة الغش داخل اللعبة.' 'Save states (each emulator has its own), and the in-game cheat list.') }) } }
    'flycast' { @{ main = 'RetroArch (Flycast)'; alts = @(@{ id = 'flycast'; name = 'Flycast'; up = 'Flycast'; exe = 'Emulators\Flycast\flycast.exe'; size = 10
      note = (L 'برنامج Flycast نفسه بدل نسخته داخل RetroArch، لو اللعبة فيها مشكلة هناك.' 'The Flycast program itself instead of its copy inside RetroArch, if the game has a problem there.')
      moves = (L 'بطاقة الذاكرة (VMU) وملفات النظام (BIOS): نفس الملفات.' 'The memory card (VMU) and the BIOS: the same files.')
      stays = (L 'حفظ الحالة (كل محاكي له حفظ حالته)، وقائمة الغش داخل اللعبة، وإعدادات الصورة الخاصة باللعبة.' "Save states (each emulator has its own), the in-game cheat list, and the game's own picture settings.") }) } }
    default { $null }
  }
}
# its messages right to left in Arabic (the emulator names inside them stay in their place); English as usual
function global:GF-EmuMsg($text, $buttons = 'OK') {
  $o = $(if ($global:OasisLang -eq 'en') { [Windows.MessageBoxOptions]::None } else { [Windows.MessageBoxOptions]::RtlReading -bor [Windows.MessageBoxOptions]::RightAlign })
  [Windows.MessageBox]::Show($text, (L 'المحاكي' 'Emulator'), $buttons, 'None', $(if ($buttons -eq 'YesNo') { 'Yes' } else { 'OK' }), $o)
}
function global:GF-GameEmu($g) { $f = Join-Path $global:OasisPayload 'Tools\game-emulators.json'; try { [string](Get-Content $f -Raw -Encoding UTF8 | ConvertFrom-Json).($g.file) } catch { '' } }
function global:GF-SetGameEmu($g, $id) {
  $f = Join-Path $global:OasisPayload 'Tools\game-emulators.json'; $m = [ordered]@{}
  if (Test-Path $f) { try { (Get-Content $f -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $m[$_.Name] = $_.Value } } catch {} }
  # every disc of the game (the same system, name and version) goes with it
  $files = @($g.file); try { $files += @((Get-Content (Join-Path $global:OasisPayload 'Tools\game-files.json') -Raw -Encoding UTF8 | ConvertFrom-Json).games | Where-Object { $_.system -eq $g.system -and $_.name -eq $g.name -and [string]$_.variant -eq [string]$g.variant } | ForEach-Object { $_.file }) } catch {}
  foreach ($f0 in ($files | Select-Object -Unique)) { if ($id) { $m[$f0] = $id } else { $m.Remove($f0) } }
  [IO.File]::WriteAllText($f, ($m | ConvertTo-Json -Depth 2), (New-Object Text.UTF8Encoding $false))
}

# ---------- the game's cover, pictures and info again (get-game-info.ps1), with a name the person writes when the game's own is not found
function global:GF-GameInfo($g, $rel, $reload, $lst) {
  $root = $global:OasisPayload; $sc = Join-Path $root 'Tools\GameLauncher\get-game-info.ps1'; $W = $global:OasisWhite; $Gy = $global:OasisGray
  $saved = ''; try { $saved = [string](Get-Content (Join-Path $root 'Tools\game-names.json') -Raw -Encoding UTF8 | ConvertFrom-Json).("$($g.system)|$([IO.Path]::GetFileName($rel))") } catch {}
  $dlg = New-Object Windows.Window; $dlg.Title = (L 'الغلاف والمعلومات' 'Cover and info'); $dlg.Width = 540; $dlg.SizeToContent = 'Height'; $dlg.ResizeMode = 'NoResize'; $dlg.WindowStartupLocation = 'CenterOwner'
  $dlg.Owner = [Windows.Window]::GetWindow($lst); $dlg.Background = $global:OasisWindow.Background; $dlg.FontFamily = $global:OasisWindow.FontFamily; $dlg.FlowDirection = (L 'RightToLeft' 'LeftToRight'); $dlg.Resources = $global:OasisWindow.Resources
  $sp = New-Object Windows.Controls.StackPanel; $sp.Margin = '22,18,22,18'; $dlg.Content = $sp
  $T = { param($s, $size, $c) $x = New-Object Windows.Controls.TextBlock; $x.Text = $s; $x.FontSize = $size; $x.Foreground = $c; $x.TextWrapping = 'Wrap'; $x.Margin = '0,0,0,8'; [void]$sp.Children.Add($x); $x }
  & $T (L "ينزّل غلاف $($g.name)$([char]0x200F) وصورها ومعلوماتها من جديد." "Downloads $($g.name)'s cover, pictures and info again.") 15 $W | Out-Null
  & $T (L 'لو ما لقاها، أو طلع غلاف لعبة ثانية: اكتب اسمها بالإنجليزي مثل ما ينكتب في المتجر، وجرّب مرة ثانية. الاسم ينحفظ لهاللعبة.' "If it is not found, or another game's cover comes: write its name in English as the store writes it, and try again. The name is kept for this game.") 12 $Gy | Out-Null
  $tb = New-Object Windows.Controls.TextBox; $tb.FontSize = 15; $tb.Padding = '6,4,6,4'; $tb.FlowDirection = 'LeftToRight'; $tb.Background = $global:OasisBox; $tb.Foreground = $W; $tb.Margin = '0,0,0,10'
  $tb.Text = $(if ($saved) { $saved } else { [string]$g.name }); [void]$sp.Children.Add($tb)
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; [void]$sp.Children.Add($row)
  $go = New-Object Windows.Controls.Button; $go.Content = (L 'دوّر ونزّل' 'Look and download'); $go.Padding = '14,6,14,6'; $go.Margin = '0,0,8,0'; $go.IsDefault = $true; [void]$row.Children.Add($go)
  $cl = New-Object Windows.Controls.Button; $cl.Content = (L 'اقفل' 'Close'); $cl.Padding = '14,6,14,6'; $cl.IsCancel = $true; [void]$row.Children.Add($cl)
  $st = & $T '' 13 $Gy; $st.Margin = '0,12,0,0'
  $go.Add_Click({
    $n = $tb.Text.Trim(); $status = Join-Path $env:TEMP "oasis-gameinfo-$PID.txt"; Remove-Item -LiteralPath $status -ErrorAction SilentlyContinue
    $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$sc`"", '-System', $g.system, '-File', "`"$rel`"", '-Status', "`"$status`"")
    if ($n -and $n -ne [string]$g.name) { $a += '-Name', "`"$n`"" } elseif ($saved) { $a += '-Name', '""' }   # a new name / back to the game's own
    $go.IsEnabled = $false; $tb.IsEnabled = $false; $st.Foreground = $Gy; $st.Text = (L 'جاري البحث…' 'Looking…')
    # (a closure made in here only keeps this handler's own variables: everything the timer needs goes in $job)
    $job = @{ go = $go; tb = $tb; st = $st; status = $status; reload = $reload; lst = $lst; file = $g.file; n = $(if ($n) { $n } else { [string]$g.name })
      p = (Start-Process powershell -ArgumentList $a -WindowStyle Hidden -PassThru) }
    $tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromMilliseconds(600); $job.t = $tm
    $tm.Add_Tick({
      $s = ''; try { $s = [IO.File]::ReadAllText($job.status).Trim() } catch {}
      if (-not $job.p.HasExited) { if ($s -and $s -notlike 'result:*') { $job.st.Text = ($s -split '\|')[(L -1 0)] + '…' }; return }
      $job.t.Stop(); $job.go.IsEnabled = $true; $job.tb.IsEnabled = $true; Remove-Item -LiteralPath $job.status -ErrorAction SilentlyContinue
      if ($s -notlike 'result:*') { $job.st.Foreground = $global:OasisAmber; $job.st.Text = (L 'ما قدرت أكمّل. تأكد إن الإنترنت شغّال وجرّب مرة ثانية.' "Couldn't finish. Check that the internet works and try again."); return }
      $r = @{}; foreach ($m in [regex]::Matches($s, '(\w+)=([^ ]*)')) { $r[$m.Groups[1].Value] = $m.Groups[2].Value }; $found = ($s -split 'found=', 2)[1]
      $parts = [ordered]@{ covers = (L 'الغلاف' 'the cover'); screenshots = (L 'صورة اللعب' 'a screenshot'); titlescreens = (L 'شاشة العنوان' 'the title screen'); info = (L 'المعلومات' 'the info') }
      $yes = @($parts.Keys | Where-Object { $r[$_] -eq '1' } | ForEach-Object { $parts[$_] }); $no = @($parts.Keys | Where-Object { $r[$_] -ne '1' } | ForEach-Object { $parts[$_] })
      if (-not $yes.Count) { $job.st.Foreground = $global:OasisAmber; $job.st.Text = (L "ما لقيت شي باسم ""$($job.n)"". اكتب اسمها بشكل ثاني وجرّب." "Nothing found as ""$($job.n)"". Write its name another way and try again."); return }
      $job.st.Foreground = $global:OasisGreen
      $job.st.Text = (L "✓ نزل: $($yes -join '، ')." "✓ Downloaded: $($yes -join ', ').") +
        $(if ($no.Count) { (L "`nما لقيت: $($no -join '، ')." "`nNot found: $($no -join ', ').") }) +
        $(if ($found) { (L "`nلقيتها باسم: $found$([char]0x200E)" "`nFound as: $found") }) +
        $(if ($r.later -eq '1') { (L "`nتبين في قائمة الألعاب بعد ما تقفل ES-DE وتفتحه." "`nIt shows in the game list after ES-DE is closed and opened again.") })
      & $job.reload; foreach ($it in $job.lst.Items) { if ($it.Tag.file -eq $job.file) { $job.lst.SelectedItem = $it; break } }   # the game again, with its new cover
    }.GetNewClosure())
    $tm.Start()
  }.GetNewClosure())
  [void]$dlg.ShowDialog()
}

# "Check the game copy": the game's file against the official lists of good copies (Tools\GameLauncher\check-game.ps1), in the background
$global:GFCheckSystems = @('nes', 'snes', 'n64', 'nds', 'n3ds', 'gb', 'gbc', 'gba', 'genesis', 'megadrive', 'sega32x', 'mastersystem', 'gamegear', 'msx', 'psx', 'ps2', 'psp', 'gc', 'wii', 'saturn', 'segacd', 'dreamcast')
function global:GF-CheckGame($g, $owner) {
  $root = $global:OasisPayload; $sc = Join-Path $root 'Tools\GameLauncher\check-game.ps1'; $W = $global:OasisWhite; $Gy = $global:OasisGray
  $dlg = New-Object Windows.Window; $dlg.Title = (L 'فحص نسخة اللعبة' 'Check the game copy'); $dlg.Width = 560; $dlg.SizeToContent = 'Height'; $dlg.ResizeMode = 'NoResize'; $dlg.WindowStartupLocation = 'CenterOwner'
  $dlg.Owner = [Windows.Window]::GetWindow($owner); $dlg.Background = $global:OasisWindow.Background; $dlg.FontFamily = $global:OasisWindow.FontFamily; $dlg.FlowDirection = (L 'RightToLeft' 'LeftToRight'); $dlg.Resources = $global:OasisWindow.Resources
  $sp = New-Object Windows.Controls.StackPanel; $sp.Margin = '22,18,22,18'; $dlg.Content = $sp
  $T = { param($s, $size, $c) $x = New-Object Windows.Controls.TextBlock; $x.Text = $s; $x.FontSize = $size; $x.Foreground = $c; $x.TextWrapping = 'Wrap'; $x.Margin = '0,0,0,8'; [void]$sp.Children.Add($x); $x }
  & $T "$($g.name)$([char]0x200E)" 18 $W | Out-Null
  & $T (L 'يقارن ملف اللعبة بالقائمة الرسمية للنسخ السليمة (No-Intro للكارتريج، Redump للأقراص). ما يتغيّر شي في اللعبة.' "Compares the game's file with the official list of good copies (No-Intro for cartridges, Redump for discs). Nothing in the game changes.") 14 $W | Out-Null
  $disc = $g.system -in 'psx', 'ps2', 'psp', 'gc', 'wii', 'saturn', 'segacd', 'dreamcast'
  & $T $(if ($disc) { (L 'الأقراص تاخذ من ثواني لدقيقتين (المضغوطة تنفك أول في مجلد مؤقت وتنمسح بعدها). أول مرة لكل جهاز تنزل قائمته من الإنترنت.' 'Discs take from seconds to two minutes (a compressed one is unpacked to a temporary folder first, then deleted). The first time for each system, its list downloads from the internet.') }
    else { (L 'تاخذ ثواني. أول مرة لكل جهاز تنزل قائمته من الإنترنت.' 'It takes seconds. The first time for each system, its list downloads from the internet.') }) 12 $Gy | Out-Null
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; [void]$sp.Children.Add($row)
  $go = New-Object Windows.Controls.Button; $go.Content = (L 'افحص' 'Check'); $go.Padding = '18,6,18,6'; $go.Margin = '0,0,8,0'; $go.IsDefault = $true; [void]$row.Children.Add($go)
  $cl = New-Object Windows.Controls.Button; $cl.Content = (L 'اقفل' 'Close'); $cl.Padding = '14,6,14,6'; $cl.IsCancel = $true; [void]$row.Children.Add($cl)
  $st = & $T '' 15 $Gy; $st.Margin = '0,14,0,0'; $st2 = & $T '' 13 $Gy
  $job = @{ p = $null }
  $go.Add_Click({
    $status = Join-Path $env:TEMP "oasis-check-$PID.txt"; Remove-Item -LiteralPath $status -ErrorAction SilentlyContinue
    $go.IsEnabled = $false; $st.Foreground = $Gy; $st.Text = (L 'جاري الفحص…' 'Checking…'); $st2.Text = ''
    # (a closure made in here only keeps this handler's own variables: everything the timer needs goes in $job)
    $job.status = $status; $job.go = $go; $job.st = $st; $job.st2 = $st2; $job.g = $g
    $job.p = Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$sc`"", '-System', $g.system, '-File', "`"$(Join-Path $root $g.file)`"", '-Status', "`"$status`"" -WindowStyle Hidden -PassThru
    $tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromMilliseconds(500); $job.t = $tm
    $tm.Add_Tick({
      $s = ''; try { $s = [IO.File]::ReadAllText($job.status).Trim() } catch {}
      if (-not $job.p.HasExited) { if ($s -and $s -notlike 'result:*') { $job.st.Text = ($s -split '\|')[(L -1 0)] }; return }
      $job.t.Stop(); $job.go.IsEnabled = $true; Remove-Item -LiteralPath $job.status -ErrorAction SilentlyContinue
      $kind, $detail = (($s -replace '^result:', '') -split '\|', 2); $amber = $global:OasisAmber
      $ok, $main, $more = switch ($kind) {
        'good' { $true, (L '✓ نسخة سليمة: تطابق القائمة الرسمية.' '✓ A good copy: it matches the official list.'), (L "اسمها في القائمة: $detail$([char]0x200E)" "Its name in the list: $detail") }
        'unknown' { $false, (L '✗ ما تطابق القائمة الرسمية.' "✗ It doesn't match the official list."),
          $(if ($job.g.variant) { (L 'هالنسخة مترجمة أو معدّلة، فطبيعي ما تطابق.' "This copy is translated or modded, so it's normal that it doesn't match.") }
            else { (L 'عادي لو النسخة مترجمة أو معدّلة أو فيها باتش. لو اللعبة تشتغل زين فما عليك؛ لو فيها مشاكل (تعلق، تطفي، صوت خربان) جرّب نسخة ثانية منها.' "That's normal for a translated, modded or patched copy. If the game plays well, it's fine; if it has problems (freezes, closes, broken sound), try another copy of it.") }) }
        'format' { $null, (L "ما أقدر أفحص ملفات $detail$([char]0x200E)." "Files of type $detail can't be checked."), (L 'القائمة الرسمية فيها اللعبة قبل الضغط أو التحويل لهالصيغة.' 'The official list has the game before it was compressed or converted to this type.') }
        'nochdman' { $null, (L 'اللعبة مضغوطة (CHD) وما أقدر أفكها على هالجهاز.' "The game is compressed (CHD) and can't be unpacked on this PC."), (L 'ما قدرت أنزّل الأداة اللي تفكها (chdman من MAME). تأكد إن الإنترنت شغّال وجرّب مرة ثانية.' "The tool that unpacks it (MAME's chdman) couldn't be downloaded. Check the internet connection and try again.") }
        'space' { $null, (L "تحتاج $detail جيجا فاضية في القرص C عشان تنفك اللعبة وتتفحص." "It needs $detail GB free on drive C to unpack the game and check it."), '' }
        'nolist' { $null, (L 'ما قدرت أجيب القائمة الرسمية لهالجهاز.' "Couldn't get the official list for this system."), (L 'تأكد إن الإنترنت شغّال وجرّب مرة ثانية.' 'Check that the internet works and try again.') }
        default { $null, (L 'ما قدرت أكمّل الفحص.' "Couldn't finish the check."), "$detail" }
      }
      $job.st.Text = $main; $job.st.Foreground = $(if ($ok -eq $true) { $global:OasisGreen } elseif ($ok -eq $false) { $amber } else { $global:OasisWhite }); $job.st2.Text = $more
    }.GetNewClosure())
    $tm.Start()
  }.GetNewClosure())
  $dlg.Add_Closed({ if ($job.p -and -not $job.p.HasExited) { try { Stop-Process -Id $job.p.Id -Force } catch {} } }.GetNewClosure())   # (closed while it unpacks: stopped; its temporary folder is left in %TEMP%)
  [void]$dlg.ShowDialog()
}

function global:Show-GameFiles([string[]]$Systems, [string]$Title) {   # one emulator's games (its page in the settings): its systems
  $root = $global:OasisPayload; $data = Join-Path $root 'Tools\game-files.json'; $scan = Join-Path $root 'Tools\GameLauncher\game-files.ps1'
  $W = $global:OasisWhite; $Gy = $global:OasisGray; $Bx = $global:OasisBox
  $d = New-Object Windows.Window; $d.Title = $(if ($Title) { (L "ألعاب $Title وملفاتها" "$Title games and their files") } else { (L 'ملفات الألعاب' 'Game files') }); $d.Width = 1000; $d.Height = 720; $d.WindowStartupLocation = 'CenterOwner'; $d.Owner = $global:OasisWindow
  $d.Background = $global:OasisWindow.Background; $d.FontFamily = $global:OasisWindow.FontFamily; $d.FlowDirection = (L 'RightToLeft' 'LeftToRight'); $d.Resources = $global:OasisWindow.Resources
  $dock = New-Object Windows.Controls.DockPanel; $dock.Margin = '20,16,20,16'; $d.Content = $dock
  $top = New-Object Windows.Controls.DockPanel; $top.Margin = '0,0,0,10'; [Windows.Controls.DockPanel]::SetDock($top, 'Top'); [void]$dock.Children.Add($top)
  $rescan = New-Object Windows.Controls.Button; $rescan.Content = (L 'امسح الألعاب من جديد' 'Scan the games again'); $rescan.Padding = '12,5,12,5'; [Windows.Controls.DockPanel]::SetDock($rescan, 'Left'); [void]$top.Children.Add($rescan)
  $upd = New-Object Windows.Controls.Button; $upd.Content = (L 'حدّث أكواد الغش والباتشات' 'Update cheats and patches'); $upd.Padding = '12,5,12,5'; $upd.Margin = '8,0,0,0'; $upd.ToolTip = (L 'آخر أكواد الغش والباتشات من مصدر كل محاكي: أكواد غش RetroArch، أكواد Dolphin، باتشات RPCS3، حزم Cemu' "The newest cheats and patches from each emulator's source: RetroArch cheats, Dolphin codes, RPCS3 patches, Cemu packs"); [Windows.Controls.DockPanel]::SetDock($upd, 'Left'); [void]$top.Children.Add($upd)
  $state = @{ games = @() }
  $search = New-Object Windows.Controls.TextBox; $search.FontSize = 15; $search.Margin = '0,0,12,0'; $search.Background = $Bx; $search.Foreground = $W; $search.Padding = '6,4,6,4'; [void]$top.Children.Add($search)
  $stat = New-Object Windows.Controls.TextBlock; $stat.Foreground = $Gy; $stat.FontSize = 13; $stat.Margin = '0,0,0,6'; [Windows.Controls.DockPanel]::SetDock($stat, 'Top'); [void]$dock.Children.Add($stat)
  $grid = New-Object Windows.Controls.Grid; [void]$dock.Children.Add($grid)
  $list = New-Object Windows.Controls.ListBox; $list.Background = $Bx; $list.Foreground = $W; $list.FontSize = 14; [Windows.Controls.ScrollViewer]::SetHorizontalScrollBarVisibility($list, 'Disabled'); [void]$grid.Children.Add($list)
  $sv = New-Object Windows.Controls.ScrollViewer; $sv.PanningMode = 'VerticalFirst'; $sv.Add_ManipulationBoundaryFeedback({ $_.Handled = $true }); $sv.VerticalScrollBarVisibility = 'Auto'; [void]$grid.Children.Add($sv)
  $det = New-Object Windows.Controls.StackPanel; $sv.Content = $det
  if (Get-Command Add-SlimScroll -ErrorAction SilentlyContinue) { Add-SlimScroll $sv; Add-SlimScroll $list }   # (the same slim scroll bar as the Settings pages)
  # the list beside the game's details
  foreach ($w0 in '360', '*') { $cd = New-Object Windows.Controls.ColumnDefinition; $cd.Width = $w0; $grid.ColumnDefinitions.Add($cd) }
  [Windows.Controls.Grid]::SetColumn($sv, 1); $sv.Margin = '16,0,0,0'

  $load = {
    $list.Items.Clear()
    if (-not (Test-Path $data)) { $stat.Text = (L 'ما انمسحت الألعاب للحين: اضغط "امسح الألعاب من جديد".' 'The games are not scanned yet: press "Scan the games again".'); return }
    $j = Get-Content $data -Raw -Encoding UTF8 | ConvertFrom-Json; $state.games = @($j.games | Where-Object { -not $Systems -or $Systems -contains $_.system } | Sort-Object systemName, name, { [string]$_.variant })
    $stat.Text = (L "$($state.games.Count) لعبة. آخر مسح: $(([datetime]$j.scanned).ToString('d/M/yyyy h:mm'))" "$($state.games.Count) games. Last scan: $(([datetime]$j.scanned).ToString('d/M/yyyy h:mm'))")
    $q = $search.Text.Trim()
    foreach ($g in $state.games) {
      if ($q -and $g.name -notlike "*$q*" -and [string]$g.id -notlike "*$q*" -and $g.systemName -notlike "*$q*") { continue }
      $it = New-Object Windows.Controls.ListBoxItem; $it.Tag = $g
      $row = New-Object Windows.Controls.DockPanel; $c = GF-Img $g.cover 56 56; $c.VerticalAlignment = 'Center'; $c.Margin = '0,2,10,2'; [Windows.Controls.DockPanel]::SetDock($c, 'Left'); [void]$row.Children.Add($c)
      $st = New-Object Windows.Controls.StackPanel; $st.VerticalAlignment = 'Center'; $n = New-Object Windows.Controls.TextBlock; $n.Text = "$($g.name)$([char]0x200E)"; $n.FontSize = 15; $n.TextTrimming = 'CharacterEllipsis'; if ($g.name -notmatch '[؀-ۿ]') { $n.FlowDirection = 'LeftToRight'; $n.TextAlignment = 'Right' }; [void]$st.Children.Add($n)
      $sub = @($(if (@($Systems).Count -gt 1) { $g.systemName }), $g.id, $(if ($g.variant) { L $g.variant $(if ($g.variant -eq (-join [char[]](0x0645, 0x062A, 0x0631, 0x062C, 0x0645, 0x0629))) { 'Translated' } else { 'Modded' }) })) | Where-Object { $_ }; if ($sub) { $s2 = New-Object Windows.Controls.TextBlock; $s2.Text = "$($sub -join ' · ')$([char]0x200E)"; $s2.FontSize = 13; $s2.Foreground = $Gy; $s2.TextTrimming = 'CharacterEllipsis'; [void]$st.Children.Add($s2) }; [void]$row.Children.Add($st); $it.Content = $row
      [void]$list.Items.Add($it)
    }
  }.GetNewClosure()

  $show = {
    $det.Children.Clear(); $g = $list.SelectedItem.Tag; if (-not $g) { return }
    $into = @{ p = $det }
    $T = { param($s, $size = 14, $c = $W, $b = $false, $m = '0,0,0,4') $x = New-Object Windows.Controls.TextBlock; $x.Text = $s; $x.FontSize = $size; $x.Foreground = $c; $x.TextWrapping = 'Wrap'; $x.Margin = $m; if ($b) { $x.FontWeight = 'SemiBold' }; [void]$into.p.Children.Add($x); $x }
    # the cover next to the name and numbers
    $hd = New-Object Windows.Controls.DockPanel; [void]$det.Children.Add($hd)
    $cv = GF-Img $g.cover 150 210; $cv.Margin = '0,0,16,0'; $cv.VerticalAlignment = 'Top'; [Windows.Controls.DockPanel]::SetDock($cv, 'Left'); [void]$hd.Children.Add($cv)
    $info0 = New-Object Windows.Controls.StackPanel; [void]$hd.Children.Add($info0); $into.p = $info0
    & $T "$($g.name)$([char]0x200E)" 22 $W $true '0,0,0,2' | Out-Null
    if ($g.variant) { & $T (L "النسخة $($g.variant)" "Version $(if ($g.variant -eq (-join [char[]](0x0645, 0x062A, 0x0631, 0x062C, 0x0645, 0x0629))) { 'Translated' } else { 'Modded' })") 14 $global:OasisAmber $true '0,0,0,2' | Out-Null }
    & $T "$($g.systemName) — $($g.emu)$(if ($g.core) { " ($($g.core))" })$([char]0x200E)" 13 $Gy | Out-Null
    $idRow = New-Object Windows.Controls.WrapPanel; $idRow.Margin = '0,6,0,6'; [void]$into.p.Children.Add($idRow)   # (it wraps: a long file name pushed the Copy button out of the window)
    $idt = New-Object Windows.Controls.TextBlock; $idt.FontSize = 16; $idt.Foreground = $W; $idt.VerticalAlignment = 'Center'; $idt.TextWrapping = 'Wrap'
    # (a cartridge game has no ID: its files go by the file's name, so the line says "File name")
    $idt.Text = if ($g.id -and $g.file -and $g.id -eq [IO.Path]::GetFileNameWithoutExtension([string]$g.file)) { (L "اسم الملف: $($g.id)$([char]0x200E)" "File name: $($g.id)") } elseif ($g.id) { (L "رقم اللعبة: $($g.id)$(if ($g.crc) { " ($($g.crc))" })$([char]0x200E)" "Game ID: $($g.id)$(if ($g.crc) { " ($($g.crc))" })") } else { (L 'رقم اللعبة: ما انعرف للحين' 'Game ID: not known yet') }; [void]$idRow.Children.Add($idt)
    if ($g.id) { $cp = New-Object Windows.Controls.Button; $cp.Content = (L 'نسخ' 'Copy'); $cp.Padding = '10,2,10,2'; $cp.Margin = '10,0,0,0'; $idv = if ($g.crc) { "$($g.id) $($g.crc)" } else { [string]$g.id }; $cp.Add_Click({ [Windows.Clipboard]::SetText($idv) }.GetNewClosure()); [void]$idRow.Children.Add($cp) }
    $info = @((L "وقت اللعب: $(GF-Time $g.playSeconds)" "Play time: $(GF-Time $g.playSeconds)"), (L "المساحة (ملفات حفظ وحالات وكاش وحزم صور): $(GF-Size $g.size)" "Space (saves, states, cache and texture packs): $(GF-Size $g.size)"))
    if ($g.compat) { $info += (L "حالة التشغيل في RPCS3: $(@{ Playable = 'تشتغل كامل'; Ingame = 'تشتغل بس فيها مشاكل'; Intro = 'توقف عند البداية'; Loadable = 'تفتح بس ما تشتغل'; Nothing = 'ما تشتغل' }[$g.compat])" "Status in RPCS3: $(@{ Playable = 'Plays fully'; Ingame = 'Plays, with problems'; Intro = 'Stops at the start'; Loadable = "Opens but doesn't play"; Nothing = "Doesn't work" }[$g.compat])") }
    if ($g.update) { $info += (L "التحديثات والإضافات: $(([string]$g.update -split '\|')[-1])" "Updates and add-ons: $(([string]$g.update -split '\|')[0])") }
    foreach ($i in $info) { & $T $i 14 $W | Out-Null }
    if ($g.note) { & $T (([string]$g.note -split '\|')[(L -1 0)]) 13 $Gy | Out-Null }
    # games where the touchpad is the game's own map button ("−"): our menu is a quick press of Create there (Launch.ps1 TriggerSelectTap)
    if (($g.emu -eq 'lichii' -and "$($g.name) $($g.file)" -match 'Tears of the Kingdom|Super Mario Odyssey') -or ($g.emu -eq 'cemu' -and "$($g.name) $($g.file)" -match 'Breath of the Wild|U-King')) {
      & $T (L 'زر القائمة في هاللعبة: التاتش باد يصير زر الخريطة (−) حق اللعبة، وقائمة Oasis Play تنفتح بضغطة سريعة على Create (أو Share في بلايستيشن 4). هذا بس في الأيادي اللي فيها تاتش باد.' "The menu button in this game: the touchpad becomes the game's map button (−), and the Oasis Play menu opens with a quick press of Create (or Share on PlayStation 4). Only on controllers with a touchpad.") 13 $global:OasisAmber $false '0,6,0,4' | Out-Null }
    $into.p = $det

    # this game's emulator: the main one, or another for a game with a problem in it (installed the first time it is picked)
    $ch = GF-EmuChoices $g
    if ($ch) {
      & $T (L 'المحاكي' 'Emulator') 17 $W $true '0,12,0,2' | Out-Null
      & $T (L 'لو اللعبة فيها مشكلة في المحاكي الأساسي، جرّب محاكي ثاني لها بس. ملفات الحفظ تبقى نفسها.' 'If the game has a problem in the main emulator, try another one for it alone. The saves stay the same.') 12 $Gy | Out-Null
      $erow = New-Object Windows.Controls.StackPanel; $erow.Orientation = 'Horizontal'; $erow.Margin = '0,4,0,2'; [void]$det.Children.Add($erow)
      $eco = New-Object Windows.Controls.ComboBox; $eco.MinWidth = 260; [void]$eco.Items.Add((L "$($ch.main) (الأساسي)" "$($ch.main) (main)")); foreach ($a in $ch.alts) { [void]$eco.Items.Add($a.name) }
      $cur = GF-GameEmu $g; $ix = 0; for ($i = 0; $i -lt $ch.alts.Count; $i++) { if ($ch.alts[$i].id -eq $cur) { $ix = $i + 1 } }; $eco.SelectedIndex = $ix; [void]$erow.Children.Add($eco)
      $est = New-Object Windows.Controls.TextBlock; $est.FontSize = 14; $est.Margin = '10,0,0,0'; $est.VerticalAlignment = 'Center'; $est.TextWrapping = 'Wrap'; $est.MaxWidth = 300; [void]$erow.Children.Add($est)
      $enote = New-Object Windows.Controls.TextBlock; $enote.FontSize = 13; $enote.Foreground = $Gy; $enote.TextWrapping = 'Wrap'; $enote.Margin = '0,2,0,2'; [void]$det.Children.Add($enote)
      $showNote = { param($i) $enote.Text = $(if ($i -gt 0) { $ch.alts[$i - 1].note } else { '' }); $enote.Visibility = $(if ($i -gt 0) { 'Visible' } else { 'Collapsed' }) }.GetNewClosure()
      & $showNote $ix
      $es = @{ ix = $ix; skip = $false }
      $eco.Add_SelectionChanged({
        if ($es.skip -or $this.SelectedIndex -eq $es.ix) { return }
        $new = $this.SelectedIndex; $co = $this
        # GetNewClosure keeps only this scope's own variables: the game, its box and note come in here first (else the steps after the download see none)
        $g = $g; $es = $es; $est = $est; $ch = $ch; $showNote = $showNote
        $back ={ $es.skip = $true; $co.SelectedIndex = $es.ix; $es.skip = $false }.GetNewClosure()
        if (GF-Busy) { & $back; return }
        $from = $(if ($es.ix -gt 0) { $ch.alts[$es.ix - 1] } else { $null }); $to = $(if ($new -gt 0) { $ch.alts[$new - 1] } else { $null })
        $tname = $(if ($to) { $to.name } else { $ch.main }); $fname = $(if ($from) { $from.name } else { $ch.main })
        $info = $(if ($to) { $to } else { $from })   # what moves between the main one and that other one
        $done = {
          GF-SetGameEmu $g $(if ($to) { $to.id } else { '' }); $es.ix = $new; & $showNote $new
          $est.Text = (L "✓ تشتغل الحين بـ $tname" "✓ It now starts with $tname"); $est.Foreground = $global:OasisGreen
          GF-EmuMsg (L "$($g.name) تشتغل الحين بـ $tname بدل $fname.`n`nينتقل: $($info.moves)`n`nما ينتقل: $($info.stays)$(if (-not $to) { "`nحفظ الحالة اللي سويته في $fname يبقى عنده، ويرجع لك لو رجّعتها له." })" "$($g.name) now starts with $tname instead of $fname.`n`nMoves over: $($info.moves)`n`nDoes not move: $($info.stays)$(if (-not $to) { "`nSave states you made in $fname stay with it, and come back if you switch to it again." })") | Out-Null
        }.GetNewClosure()
        if (-not $to -or (Test-Path -LiteralPath (Join-Path $global:OasisPayload $to.exe))) { & $done; return }
        # not on this PC yet: download it (the emulator updater, the same as its update button), then its settings
        if ((GF-EmuMsg (L "$($to.name) مو موجود على هالجهاز. ينزل الحين (تقريبًا $($to.size) ميجا) ويتركّب، وبعدها يتحدّث لحاله مع الباقي. تكمّل؟" "$($to.name) is not on this PC. It downloads now (about $($to.size) MB) and installs, then it updates by itself with the rest. Go on?") 'YesNo') -ne 'Yes') { & $back; return }
        $root = $global:OasisPayload; $upd = Join-Path $root 'Tools\GameLauncher\updater\Update-Emulators.ps1'
        $ed = Join-Path $root (Split-Path $to.exe); New-Item -ItemType Directory -Force $ed | Out-Null
        if ($to.id -eq 'fritchii') { New-Item -ItemType Directory -Force (Join-Path $ed 'user') | Out-Null }   # its files next to it from the very first start
        if ($to.id -eq 'melonds') { New-Item -ItemType File -Force (Join-Path $ed 'portable') | Out-Null }
        $co.IsEnabled = $false; $est.Foreground = $Gy; $est.Text = (L "جاري تنزيل $($to.name) وتركيبه…" "Downloading and installing $($to.name)…")
        $job = @{ co = $co; est = $est; to = $to; done = $done; back = $back; upd = $upd; root = $root; step = 1
          p = (Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$upd`"", '-Only', $to.up -WindowStyle Hidden -PassThru) }
        $tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromMilliseconds(700); $job.t = $tm
        $tm.Add_Tick({
          if (-not $job.p.HasExited) { return }
          if ($job.step -eq 1 -and (Test-Path -LiteralPath (Join-Path $job.root $job.to.exe))) {   # in: now its settings (saves where the main one keeps them...)
            $job.step = 2; $job.est.Text = (L "جاري ضبط $($job.to.name)…" "Setting up $($job.to.name)…")
            $job.p = Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$($job.upd)`"", '-GuardOnly' -WindowStyle Hidden -PassThru; return }
          $job.t.Stop(); $job.co.IsEnabled = $true
          if ($job.step -eq 2) { & $job.done }
          else { & $job.back; $job.est.Text = (L "✗ ما قدرت أنزّل $($job.to.name). تأكد من الإنترنت وجرّب مرة ثانية." "✗ Couldn't download $($job.to.name). Check the internet and try again."); $job.est.Foreground = $global:OasisAmber }
        }.GetNewClosure())
        $tm.Start()
      }.GetNewClosure())
    }

    $wrap = New-Object Windows.Controls.WrapPanel; $wrap.Margin = '0,10,0,0'; [void]$det.Children.Add($wrap)
    $B = { param($label, $act, $enabled = $true) $b = New-Object Windows.Controls.Button; $b.Content = $label; $b.Padding = '12,6,12,6'; $b.Margin = '0,0,8,8'; $b.IsEnabled = $enabled; $b.Add_Click($act); [void]$wrap.Children.Add($b) }
    $saves = @($g.saves); $states = @($g.states)
    & $B (L 'ملف الحفظ' 'Save') { if ($saves.Count -eq 1) { GF-Open $saves[0] -Select } elseif ($saves.Count) { GF-Open (Split-Path $saves[0]) } }.GetNewClosure() ($saves.Count -gt 0)
    & $B (L 'حفظ الحالة' 'Save states') { $n = $states | Sort-Object { (Get-Item -LiteralPath $_).LastWriteTime } -Descending | Select-Object -First 1; GF-Open $n -Select }.GetNewClosure() ($states.Count -gt 0)
    $texLabel = if ($g.emu -eq 'lichii') { (L 'المودات وحزم الصور' 'Mods and texture packs') } elseif ($g.emu -eq 'cemu') { (L 'حزم الرسوميات' 'Graphic packs') } else { (L 'حزم الصور' 'Texture packs') }
    & $B $texLabel { GF-Open $g.textures }.GetNewClosure() ([bool]$g.textures)
    & $B (L 'ملف الغش' 'Cheat file') {
      $c = $g.cheats
      if ($g.emu -eq 'lichii') { $c = Join-Path $c 'Cheats\cheats'; GF-Open $c; return }   # Lichii: load\<ID>\<name>\cheats\<build id>.txt
      if (-not (Test-Path -LiteralPath $c)) { New-Item -ItemType Directory -Force (Split-Path $c) | Out-Null
        $first = switch ($g.emu) { 'pcsx2' { "gametitle=$($g.name) [$($g.id)] [$($g.crc)]`r`n" } 'dolphin' { "[Gecko]`r`n" } default { '' } }; [IO.File]::WriteAllText($c, $first) }
      GF-Open $c -Select
    }.GetNewClosure() ([bool]$g.cheats)
    & $B (L 'إعدادات اللعبة في المحاكي' "The game's settings in the emulator") { if (Test-Path -LiteralPath $g.settings) { Start-Process notepad.exe "`"$($g.settings)`"" } else { [Windows.MessageBox]::Show((L 'ما فيه إعدادات خاصة لهاللعبة، هي على الإعدادات العامة للمحاكي.' "No settings of its own for this game; it uses the emulator's general settings."), (L 'ملفات الألعاب' 'Game files')) | Out-Null } }.GetNewClosure() ([bool]$g.settings)
    & $B (L 'رجّع إعداداتها للأساسي' 'Reset its settings') { if (GF-Busy) { return }; if ([Windows.MessageBox]::Show((L "ترجّع إعدادات $($g.name) داخل المحاكي لإعداداته العامة؟ الباتشات حقتها تبقى." "Reset $($g.name)'s settings in the emulator to its general settings? Its patches stay."), (L 'ملفات الألعاب' 'Game files'), 'YesNo') -ne 'Yes') { return }; [Windows.MessageBox]::Show((GF-ResetSettings $g), (L 'ملفات الألعاب' 'Game files')) | Out-Null }.GetNewClosure() ([bool]($g.settings -and (Test-Path -LiteralPath $g.settings)))
    $cache = @($g.cache)
    & $B (L 'امسح الكاش' 'Delete the cache') { if (GF-Busy) { return }; if ([Windows.MessageBox]::Show((L "تمسح كاش الرسوميات حق $($g.name)؟ يتسوى من جديد أول ما تلعب (أول دقايق ممكن تقطّع شوي)." "Delete $($g.name)'s graphics cache? It is made again as soon as you play (the first minutes may stutter a little)."), (L 'ملفات الألعاب' 'Game files'), 'YesNo') -ne 'Yes') { return }; foreach ($c in $cache) { GF-Recycle $c }; [Windows.MessageBox]::Show((L 'انمسح الكاش (في سلة المحذوفات).' 'The cache is deleted (in the Recycle Bin).'), (L 'ملفات الألعاب' 'Game files')) | Out-Null }.GetNewClosure() ($cache.Count -gt 0)
    $gname = [IO.Path]::GetFileNameWithoutExtension($g.file)
    & $B (L 'استرجاع ملف حفظ' 'Restore a save') { Show-SaveRestore $gname }.GetNewClosure()
    & $B (L 'الصور' 'Screenshots') { GF-Open $g.screenshots }.GetNewClosure() ([bool]$g.screenshots)
    # the cover, pictures and info again ($load / $list come in here first: the click's closure keeps only this scope's own variables)
    $ld0 = $load; $ls0 = $list; $rel0 = ([string]$g.file -split '\\', 3)[2]
    & $B (L 'الغلاف والمعلومات…' 'Cover and info…') { GF-GameInfo $g $rel0 $ld0 $ls0 }.GetNewClosure() ([bool]$rel0)
    # an Arabic fan translation of this game (ArabicPatch.ps1): its page, and the downloaded patch put on the game as "<game> - AR"
    $ap0 = @(AP-For $g); if ($ap0.Count) { & $B (L 'ترجمة عربية…' 'Arabic translation…') { GF-ArabicPatch $g $ap0 $ls0 }.GetNewClosure() }
    if ($g.system -in $global:GFCheckSystems -and $g.file) { & $B (L 'افحص نسخة اللعبة…' 'Check the game copy…') { GF-CheckGame $g $ls0 }.GetNewClosure() }

    # three kinds, each in its own part:
    #   patches  the same game, better (widescreen, 60 FPS, resolution, fixes): PCSX2 / DuckStation patches, the community's Switch 60 FPS / resolution cheats
    #   cheats   the play itself changes (health, money...): the in-game menu's list, Switch cheat add-ons the list does not cover, GameHacking.org for PS2
    #   mods     content added or changed (button pictures, menus...): the other Switch add-ons
    $cl = GF-Cheats $g; $lst = $list
    $managed = @{}; if ($cl) { foreach ($it in $cl.entry.items) { foreach ($o in $it.opts) { foreach ($c in @($o.codes)) { if ($c) { $managed["$c"] = 1 } } } } }
    $gPatches = @($g.patches | Where-Object { $_ -and $_.name })   # (a game with none is stored as null)
    $modsLeft = @($g.mods | Where-Object { $_ -and $_.name -and -not $managed[$_.name] })
    $patchMods = @($modsLeft | Where-Object { $_.name -like '`[Community`]*' })
    $cheatMods = @($modsLeft | Where-Object { $_.name -notlike '`[Community`]*' -and ($_.name -match '^\[Cheats?\]' -or ($g.emu -eq 'lichii' -and $g.cheats -and (Test-Path -LiteralPath (Join-Path (Join-Path $g.cheats $_.name) 'cheats')))) })
    $otherMods = @($modsLeft | Where-Object { $_ -notin $patchMods -and $_ -notin $cheatMods })
    $modCb = { param($m, $gg)   # a Switch add-on on/off (Lichii's disabled list)
      $cb = New-Object Windows.Controls.CheckBox; $cb.Foreground = $W; $cb.IsChecked = [bool]$m.on; $cb.Margin = '0,2,0,2'
      $cb.Content = $(if ($m.name -like '`[Community`]*') { (L "$([char]0x200E)$($m.name -replace '^\[Community\]\s*', '')$([char]0x200E)   · من المجتمع" "$($m.name -replace '^\[Community\]\s*', '')   · from the community") } else { "$([char]0x200E)$($m.name)$([char]0x200E)" })
      $mn = $m.name; $g = $gg
      $cb.Add_Click({ if (GF-Busy) { $this.IsChecked = -not $this.IsChecked; return }; GF-SetMod $g $mn ([bool]$this.IsChecked); $m.on = [bool]$this.IsChecked }.GetNewClosure()); [void]$det.Children.Add($cb) }

    if ($gPatches.Count -or $patchMods.Count) {
      & $T (L 'الباتشات (تحسينات)' 'Patches (improvements)') 17 $W $true '0,14,0,2' | Out-Null
      & $T (L 'تحسّن اللعبة بدون ما تغيّر اللعب: شاشة عريضة، 60 فريم، دقة أعلى، إصلاحات. تتغيّر من المرة الجاية اللي تشغّل فيها اللعبة.' "They improve the game without changing how it plays: widescreen, 60 fps, higher resolution, fixes. They change from the next time you start the game.") 12 $Gy | Out-Null
      foreach ($p in $gPatches) { $cb = New-Object Windows.Controls.CheckBox; $cb.Content = "$([char]0x200E)$($p.name)$([char]0x200E)"; $cb.Foreground = $W; $cb.IsChecked = [bool]$p.on; $cb.Margin = '0,2,0,2'; $pn = $p.name
        $cb.Add_Click({ if (GF-Busy) { $this.IsChecked = -not $this.IsChecked; return }; GF-SetPatch $g $pn ([bool]$this.IsChecked); $p.on = [bool]$this.IsChecked }.GetNewClosure()); [void]$det.Children.Add($cb) }
      if ($patchMods.Count) { & $T (L 'اللي "من المجتمع" مسوّاة لجهاز السويتش نفسه، وبعضها ممكن ما يشتغل على المحاكي. كلها تبدأ مطفّية.' 'The ones "from the community" are made for the Switch itself, and some may not work on the emulator. They all start off.') 12 $Gy $false '0,4,0,2' | Out-Null; foreach ($m in $patchMods) { & $modCb $m $g } }
    }

    if ($cl -or $cheatMods.Count -or $g.emu -eq 'pcsx2') {
      & $T (L 'الغش' 'Cheats') 17 $W $true '0,14,0,2' | Out-Null
      & $T (L 'يغيّر اللعب نفسه: صحة لا نهائية، فلوس، فتح كل شي... يشتغل من المرة الجاية اللي تشغّل فيها اللعبة، وتقدر تغيّره كمان من قائمة اللعبة وأنت تلعب.' 'They change the game itself: infinite health, money, unlock everything... They work from the next time you start the game, and you can also change them from the in-game menu while you play.') 12 $Gy | Out-Null
      if ($cl) {
        $cs = @{ v = [int[]]@($cl.values) }; $items = @($cl.entry.items)
        for ($i = 0; $i -lt $items.Count; $i++) {
          $it = $items[$i]; $opts = @($it.opts); $ix = $i
          if ($opts.Count -le 2) {
            $cb = New-Object Windows.Controls.CheckBox; $cb.Content = (L $it.ar $(if ($it.en) { $it.en } else { $it.ar })); $cb.Foreground = $W; $cb.Margin = '0,2,0,2'; $cb.IsChecked = ($cs.v[$ix] -gt 0)
            $onCb = { if ($cs.skip -or [int][bool]$this.IsChecked -eq $cs.v[$ix]) { return }; if (GF-Busy) { $cs.skip = $true; $this.IsChecked = -not $this.IsChecked; $cs.skip = $false; return }; $cs.v[$ix] = [int][bool]$this.IsChecked; GF-Cheats $g $cs.v | Out-Null }.GetNewClosure()
            $cb.Add_Checked($onCb); $cb.Add_Unchecked($onCb); [void]$det.Children.Add($cb)
          } else {
            $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; $row.Margin = '0,2,0,2'
            $lb = New-Object Windows.Controls.TextBlock; $lb.Text = (L $it.ar $(if ($it.en) { $it.en } else { $it.ar })); $lb.Foreground = $W; $lb.VerticalAlignment = 'Center'; $lb.Margin = '0,0,10,0'; [void]$row.Children.Add($lb)
            $co = New-Object Windows.Controls.ComboBox; $co.MinWidth = 110; foreach ($o in $opts) { [void]$co.Items.Add((L $o.ar $(if ($o.en) { $o.en } else { $o.ar }))) }; $co.SelectedIndex = $cs.v[$ix]; [void]$row.Children.Add($co)
            $co.Add_SelectionChanged({ if ($this.SelectedIndex -eq $cs.v[$ix]) { return }; if (GF-Busy) { $this.SelectedIndex = $cs.v[$ix]; return }; $cs.v[$ix] = $this.SelectedIndex; GF-Cheats $g $cs.v | Out-Null }.GetNewClosure())
            [void]$det.Children.Add($row)
          }
        }
      } elseif (-not $cheatMods.Count) { & $T (L 'ما فيه غش لهاللعبة للحين.' 'No cheats for this game yet.') 14 $W | Out-Null }
      foreach ($m in $cheatMods) { & $modCb $m $g }
      # PS2: GameHacking.org has many more (its site lets a person download a game's codes for PCSX2; it does not allow programs to fetch them)
      if ($g.emu -eq 'pcsx2') {
        $gh = New-Object Windows.Controls.WrapPanel; $gh.Margin = '0,8,0,0'; [void]$det.Children.Add($gh)
        $b1 = New-Object Windows.Controls.Button; $b1.Content = (L 'دوّر على غش في GameHacking.org' 'Look for cheats on GameHacking.org'); $b1.Padding = '12,6,12,6'; $b1.Margin = '0,0,8,8'; [void]$gh.Children.Add($b1)
        $b1.Add_Click({
          try { [Windows.Clipboard]::SetText($g.name) } catch {}
          Start-Process 'https://gamehacking.org/'
          [Windows.MessageBox]::Show((L "انفتح موقع GameHacking.org، واسم اللعبة منسوخ: الصقه في البحث فوق.`n`n1. اختار نسخة اللعبة اللي رقمها $($g.id)`n2. افتح تبويب Download`n3. الصيغة: PCSX2 (.pnach)، واضغط Download`n`nبعدها ارجع هنا واضغط ""أضف ملف غش""." "GameHacking.org opened, and the game's name is copied: paste it in the search at the top.`n`n1. Choose the version of the game with the ID $($g.id)`n2. Open the Download tab`n3. Format: PCSX2 (.pnach), and press Download`n`nThen come back here and press ""Add a cheat file""."), 'GameHacking.org') | Out-Null
        }.GetNewClosure())
        $b2 = New-Object Windows.Controls.Button; $b2.Content = (L 'أضف ملف غش (.pnach)…' 'Add a cheat file (.pnach)…'); $b2.Padding = '12,6,12,6'; $b2.Margin = '0,0,8,8'; [void]$gh.Children.Add($b2)
        $b2.Add_Click({
          if (GF-Busy) { return }
          $od = New-Object Microsoft.Win32.OpenFileDialog; $od.Filter = 'PCSX2 (*.pnach)|*.pnach|*.*|*.*'; $od.InitialDirectory = (Join-Path $env:USERPROFILE 'Downloads')
          if (-not $od.ShowDialog()) { return }
          [Windows.MessageBox]::Show((GF-AddPs2Cheats $g $od.FileName), (L 'الغش' 'Cheats')) | Out-Null
          $sel = $lst.SelectedItem; $lst.SelectedItem = $null; $lst.SelectedItem = $sel   # show the game again with its new list
        }.GetNewClosure())
      }
    }

    if ($otherMods.Count) {
      & $T (L 'المودات' 'Mods') 17 $W $true '0,14,0,2' | Out-Null
      & $T (L 'تضيف أو تغيّر شي في اللعبة: صور أزرار بلايستيشن، واجهات، شخصيات... تتغيّر من المرة الجاية اللي تشغّل فيها اللعبة.' "They add or change something in the game: PlayStation button pictures, menus, characters... They change from the next time you start the game.") 12 $Gy | Out-Null
      foreach ($m in $otherMods) { & $modCb $m $g }
    }

    # mods and the game's pages on the web: each site searched for this game (its name without "(USA)", "[!]"...), in the browser
    $q = [uri]::EscapeDataString((([string]$g.name -replace '\s*[\(\[][^\)\]]*[\)\]]', '').Trim()))
    & $T (L 'مودات وصفحات اللعبة' "Mods and the game's pages") 17 $W $true '0,14,0,2' | Out-Null
    & $T (L "تنفتح في المتصفح وتدوّر على اللعبة باسمها. كل موقع يشرح كيف تركّب المود$(if ($g.emu -eq 'lichii') { '، وملفاته تحطها في "المودات وحزم الصور" فوق' } elseif ($g.textures) { '، وحزم الصور تحطها في "' + $texLabel + '" فوق' })." "They open in the browser and search for the game by its name. Each site explains how to install the mod$(if ($g.emu -eq 'lichii') { ', and its files go in "Mods and texture packs" above' } elseif ($g.textures) { ', and texture packs go in "' + $texLabel + '" above' }).") 12 $Gy | Out-Null
    $web = New-Object Windows.Controls.WrapPanel; $web.Margin = '0,4,0,0'; [void]$det.Children.Add($web)
    $links = [ordered]@{ 'GameBanana' = "https://gamebanana.com/search?_sSearchString=$q"; 'Nexus Mods' = "https://www.nexusmods.com/search?keyword=$q"; 'PCGamingWiki' = "https://www.pcgamingwiki.com/w/index.php?search=$q" }
    $id = [uri]::EscapeDataString([string]$g.id)
    switch ($g.emu) {   # the emulator's own page for the game: how well it runs, known fixes
      'rpcs3' { if ($g.id) { $links[(L 'صفحتها في موقع RPCS3' 'Its page on the RPCS3 site')] = "https://rpcs3.net/compatibility?g=$id" } }
      'dolphin' { $links[(L 'صفحتها في ويكي Dolphin' 'Its page on the Dolphin wiki')] = $(if ($g.id) { "https://wiki.dolphin-emu.org/index.php?search=$id" } else { "https://wiki.dolphin-emu.org/index.php?search=$q" }) }
      'cemu' { $links[(L 'صفحتها في ويكي Cemu' 'Its page on the Cemu wiki')] = "https://wiki.cemu.info/index.php?search=$q" }
      'pcsx2' { $links[(L 'حالتها في موقع PCSX2' 'Its status on the PCSX2 site')] = "https://pcsx2.net/compat?search=$q" }
    }
    foreach ($k in $links.Keys) { $b = New-Object Windows.Controls.Button; $b.Content = $k; $b.Padding = '12,6,12,6'; $b.Margin = '0,0,8,8'; $u = $links[$k]; $b.ToolTip = $u; $b.Add_Click({ Start-Process $u }.GetNewClosure()); [void]$web.Children.Add($b) }
  }.GetNewClosure()

  $list.Add_SelectionChanged($show)
  $search.Add_TextChanged($load)
  $rescan.Add_Click({
    $rescan.IsEnabled = $false; $stat.Text = (L 'جاري مسح الألعاب…' 'Scanning the games…'); $d.Dispatcher.Invoke([action]{}, 'Render')
    & powershell -NoProfile -ExecutionPolicy Bypass -File $scan -Root $root | Out-Null
    $rescan.IsEnabled = $true; & $load
  }.GetNewClosure())
  # the newest cheats and patches from each emulator's source, then the games and cheat lists again (in the background, progress below the search)
  $uc = Join-Path $root 'Tools\GameLauncher\cheats\Update-Cheats.ps1'; $ucStatus = Join-Path $root 'Tools\cheats-update-status.txt'
  $upd.IsEnabled = (Test-Path $uc)
  $upd.Add_Click({
    if (GF-Busy) { return }
    $upd.IsEnabled = $false; $rescan.IsEnabled = $false; $stat.Text = (L 'جاري تحديث أكواد الغش والباتشات…' 'Updating cheats and patches…')
    Remove-Item -LiteralPath $ucStatus -ErrorAction SilentlyContinue
    # (a closure made in here only keeps this handler's own variables: everything the timer needs goes in $job)
    $job = @{ upd = $upd; rescan = $rescan; stat = $stat; load = $load; status = $ucStatus
      p = (Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$uc`"", '-Online', '-Root', "`"$($root.TrimEnd('\'))`"" -WindowStyle Hidden -PassThru) }
    $tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromMilliseconds(700); $job.t = $tm
    $tm.Add_Tick({
      try { $s = ([IO.File]::ReadAllText($job.status) -split '\|')[(L -1 0)]; if ($s) { $job.stat.Text = (L "جاري تحديث أكواد الغش والباتشات: $s" "Updating cheats and patches: $s") } } catch {}
      if ($job.p.HasExited) { $job.t.Stop(); $job.upd.IsEnabled = $true; $job.rescan.IsEnabled = $true; & $job.load; $job.stat.Text = (L "$($job.stat.Text)   ·   تحدّثت أكواد الغش والباتشات." "$($job.stat.Text)   ·   Cheats and patches are updated.") }
    }.GetNewClosure())
    $tm.Start()
  }.GetNewClosure())
  if (-not (Test-Path $data) -and (Test-Path $scan)) { & powershell -NoProfile -ExecutionPolicy Bypass -File $scan -Root $root | Out-Null }
  & $load
  if ($list.Items.Count) { $list.SelectedIndex = 0 }
  [void]$d.ShowDialog()
}
