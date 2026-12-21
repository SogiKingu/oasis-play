# Shared cheat helpers: categories (one cheat per purpose, English / Arabic),
# reading and writing which cheats are on for each emulator.
# Used by Build-CheatMenus.ps1 (makes the per-game lists) and Launch.ps1 (in-game menu).

$script:CheatRoot = $PSScriptRoot

# purpose -> English | Arabic. First match (in this order) wins.
$script:CheatCats = [ordered]@{
  'invinc|god ?mode|no damage|never die|take no damage|invulnerab|immortal|no hit' = 'Invincible|ما تموت'
  'inf(inite)?\.? ?(health|hp|life|energy|vitality|blood)|max(imum)? (health|hp|life|energy)|health (never|always)|full health|unlimited (health|energy)|infinite hearts' = 'Infinite Health|صحة لا نهائية'
  'lives|extra men|1-?ups?\b' = 'Infinite Lives|أرواح لا نهائية'
  'continue|credits' = 'Infinite Continues|محاولات لا نهائية'
  'inf(inite)?\.? ?(time|timer)|time (stop|freeze|never)|timer|clock|stop time|freeze time' = 'Infinite Time|وقت لا نهائي'
  'grenade|bombs?\b|missiles?|smart bomb|specials?\b' = 'Infinite Bombs|قنابل لا نهائية'
  'inf(inite)?\.? ?(ammo|bullets|rounds|clip|arrows|shots)|no reload|never reload|ammo|bullets|shells|arrows' = 'Infinite Ammo|ذخيرة لا نهائية'
  'inf(inite)?\.? ?(magic|mp|mana|devil trigger|dt|mental|chi|ki)|max (magic|mp)' = 'Infinite Magic|سحر لا نهائي'
  'stamina|endurance|oxygen|air\b' = 'Infinite Stamina|طاقة لا نهائية'
  'money|cash|gold|gil\b|coins|rupee|gilda|red orbs|souls|rings|zenny|\$' = 'Max Money|فلوس كثيرة'
  'one hit kill|1 hit kill|1-hit|ohk|one-hit|instant kill|kill in one' = 'One Hit Kill|ضربة وحدة تقتل'
  'max(imum)? power|full power|power ?ups?|max weapon|weapon level|super weapon' = 'Max Power|قوة كاملة'
  'all weapons|have all weapons|weapons' = 'All Weapons|كل الأسلحة'
  'nitro|boost|turbo' = 'Infinite Nitro|نيترو لا نهائي'
  'wanted|police|cops' = 'Never Wanted|بدون مطاردة'
  'exp(erience)?\b|xp\b|level up|max level' = 'Max Experience|خبرة كاملة'
  'inf(inite)?\.? ?items|item usage|all items|max items|have all items' = 'Infinite Items|أغراض لا نهائية'
  'level select|stage select|round select|start on (level|stage)|debug mode' = 'Level Select|اختيار المرحلة'
  'unlock all|all (levels|stages|cars|characters|missions|costumes|extras|vehicles|tracks)|everything unlocked|have all vehicles|^unlock' = 'Unlock All|فتح كل شي'
  'first[- ]aid|ampoule|med ?kit|healing items|health drinks|herbs?|potions?|rations' = 'Infinite Healing Items|علاج لا نهائي'
  'moon ?jump|jump high|super jump|high jump|mega jump' = 'Super Jump|نطّة عالية'
  'walk through walls|no ?clip' = 'Walk Through Walls|المشي خلال الجدران'
}
$script:CheatSkip = 'enable code|must be on|master code|widescreen|16:9|\bp2\b|player ?2|\b2p\b|p3|p4|player ?[34]|debug menu|crash|test|\(m\)|joker|press|hold|no (lives|health|money|energy)|zero|low |never has|^no |computer|cpu|enemy|enemies|opponent|rival|cheat code|demo'

function Get-CheatCat([string]$name) {
  $n = $name.ToLower()
  if ($n -match $script:CheatSkip) { return $null }
  foreach ($rx in $script:CheatCats.Keys) { if ($n -match $rx) { return $script:CheatCats[$rx] } }
  return $null
}

# same order in every game (health first, unlocks last)
function Sort-Cats($keys) { $order = @($script:CheatCats.Values); @($keys) | Sort-Object { [array]::IndexOf($order, $_) } }

function Read-Utf8([string]$p) { [IO.File]::ReadAllText($p, [Text.Encoding]::UTF8) }
function Write-Utf8([string]$p, [string]$t) { [IO.File]::WriteAllText($p, $t, (New-Object Text.UTF8Encoding $false)) }

# ---- ini helpers for the [Cheats] / [Gecko_Enabled] style sections ----
function Get-IniSectionLines([string]$text, [string]$section) {
  $m = [regex]::Match($text, "(?ms)^\[$([regex]::Escape($section))\]\r?\n(.*?)(?=^\[|\z)")
  if (-not $m.Success) { return @() }
  return @($m.Groups[1].Value -split "`r?`n" | Where-Object { $_.Trim() -ne '' })
}
function Set-IniSectionLines([string]$text, [string]$section, [string[]]$lines) {
  $body = (($lines | Where-Object { $_ }) -join "`r`n")
  $rx = "(?ms)^\[$([regex]::Escape($section))\]\r?\n.*?(?=^\[|\z)"
  if ($lines.Count -eq 0) { return [regex]::Replace($text, $rx, '') }
  $block = "[$section]`r`n$body`r`n`r`n"
  if ([regex]::IsMatch($text, $rx)) { return [regex]::Replace($text, $rx, { param($m) $block }) }
  if ($text -and -not $text.EndsWith("`n")) { $text += "`r`n" }
  return $text + "`r`n" + $block
}

# ---- which cheats are on: returns a HashSet of codes (names) ----
function Get-EnabledCheats($entry) {
  $set = New-Object 'System.Collections.Generic.HashSet[string]'
  $t = $entry.target
  switch ($entry.emu) {
    { $_ -in 'pcsx2', 'duckstation' } {
      $ini = @($t.inis)[0]
      if (Test-Path $ini) { foreach ($l in Get-IniSectionLines (Read-Utf8 $ini) 'Cheats') { if ($l -match '^\s*Enable\s*=\s*(.+?)\s*$') { [void]$set.Add($matches[1]) } } }
    }
    'retroarch' {
      if (Test-Path $t.cht) { foreach ($m in [regex]::Matches((Read-Utf8 $t.cht), '(?m)^cheat(\d+)_enable\s*=\s*"?true')) { [void]$set.Add($m.Groups[1].Value) } }
    }
    'dolphin' {
      if (Test-Path $t.ini) {
        $x = Read-Utf8 $t.ini
        foreach ($l in Get-IniSectionLines $x 'Gecko_Enabled') { [void]$set.Add('G:' + $l.Trim()) }
        foreach ($l in Get-IniSectionLines $x 'ActionReplay_Enabled') { [void]$set.Add('A:' + $l.Trim()) }
      }
    }
    'cemu' {
      $x = Read-Utf8 $t.settings
      $gp = [regex]::Match($x, '(?s)<GraphicPack>.*?</GraphicPack>').Value
      foreach ($m in [regex]::Matches($gp, '(?s)<Entry filename="([^"]+)"([^>]*?)(/>|>(.*?)</Entry>)')) {
        if ($m.Groups[2].Value -match 'disabled="true"') { continue }
        [void]$set.Add($m.Groups[1].Value)
        foreach ($p in [regex]::Matches($m.Groups[4].Value, '(?s)<category>(.*?)</category>\s*<preset>(.*?)</preset>')) { [void]$set.Add("$($m.Groups[1].Value)|$($p.Groups[1].Value)|$($p.Groups[2].Value)") }
      }
    }
    'lichii' {
      $dis = Get-LichiiDisabled $t.config $t.titleId
      foreach ($d in Get-ChildItem $t.load -Directory -ErrorAction SilentlyContinue) { if ($dis -notcontains $d.Name) { [void]$set.Add($d.Name) } }
    }
  }
  return , $set
}

# all codes this menu controls
function Get-ManagedCodes($entry) {
  $all = New-Object 'System.Collections.Generic.HashSet[string]'
  foreach ($it in $entry.items) { foreach ($o in $it.opts) { foreach ($c in @($o.codes)) { if ($c) { [void]$all.Add([string]$c) } } } }
  return , $all
}

# current option index of each item (highest option whose codes are all on; 0 = off)
function Get-CheatValues($entry) {
  $on = Get-EnabledCheats $entry
  $vals = @()
  foreach ($it in $entry.items) {
    $v = 0
    for ($i = 1; $i -lt @($it.opts).Count; $i++) {
      $codes = @(@($it.opts)[$i].codes | Where-Object { $_ })
      if (-not $codes.Count) { continue }
      $hit = @($codes | Where-Object { $on.Contains([string]$_) }).Count
      # all codes on; or, for a bundle without presets, any of them on (it was turned on by hand)
      if ($hit -eq $codes.Count -or ($hit -gt 0 -and -not ($codes -match '\|'))) { $v = $i }
    }
    $vals += $v
  }
  return , $vals
}

# write the chosen option of every item into the emulator's own settings
function Set-CheatValues($entry, [int[]]$vals) {
  $on = Get-EnabledCheats $entry
  $managed = Get-ManagedCodes $entry
  $want = New-Object 'System.Collections.Generic.HashSet[string]'
  # keep what the menu does not control (a Cemu preset belongs to its pack)
  foreach ($c in $on) { if (-not $managed.Contains($c) -and -not ($c -match '\|' -and $managed.Contains(($c -split '\|')[0]))) { [void]$want.Add($c) } }
  for ($i = 0; $i -lt @($entry.items).Count; $i++) { foreach ($c in @(@(@($entry.items)[$i].opts)[$vals[$i]].codes)) { if ($c) { [void]$want.Add([string]$c) } } }
  $t = $entry.target
  switch ($entry.emu) {
    { $_ -in 'pcsx2', 'duckstation' } {
      foreach ($ini in @($t.inis)) {
        $x = if (Test-Path $ini) { Read-Utf8 $ini } else { '' }
        $keep = @(Get-IniSectionLines $x 'Cheats' | Where-Object { $_ -notmatch '^\s*Enable\s*=' })
        if ($entry.emu -eq 'duckstation') { $keep = @($keep | Where-Object { $_ -notmatch '^\s*(EnableCheats|LoadCheatsFromDatabase)\s*=' }) + 'EnableCheats = true' + 'LoadCheatsFromDatabase = false' }
        $lines = $keep + @($want | Sort-Object | ForEach-Object { "Enable = $_" })
        Write-Utf8 $ini (Set-IniSectionLines $x 'Cheats' $lines)
      }
    }
    'retroarch' {
      $x = Read-Utf8 $t.cht
      $x = [regex]::Replace($x, '(?m)^cheat(\d+)_enable\s*=.*$', { param($m) "cheat$($m.Groups[1].Value)_enable = `"$(if ($want.Contains($m.Groups[1].Value)) { 'true' } else { 'false' })`"" })
      Write-Utf8 $t.cht $x
    }
    'dolphin' {
      $x = if (Test-Path $t.ini) { Read-Utf8 $t.ini } else { '' }
      $g = @($want | Where-Object { $_ -like 'G:*' } | ForEach-Object { $_.Substring(2) })
      $a = @($want | Where-Object { $_ -like 'A:*' } | ForEach-Object { $_.Substring(2) })
      $x = Set-IniSectionLines $x 'Gecko_Enabled' $g
      $x = Set-IniSectionLines $x 'ActionReplay_Enabled' $a
      Write-Utf8 $t.ini $x
    }
    'cemu' {
      $x = Read-Utf8 $t.settings
      foreach ($c in $managed) {
        if ($c -match '\|') { continue }
        $path = $c; $isOn = $want.Contains($c)
        $presets = @($want | Where-Object { $_ -like "$path|*" } | ForEach-Object { $p = $_ -split '\|'; "`r`n            <Preset>`r`n                <category>$($p[1])</category>`r`n                <preset>$($p[2])</preset>`r`n            </Preset>" })
        $attr = if ($isOn) { '' } else { ' disabled="true"' }
        $new = if ($presets.Count) { "<Entry filename=`"$path`"$attr>$($presets -join '')`r`n        </Entry>" } else { "<Entry filename=`"$path`"$attr/>" }
        $rx = '(?s)<Entry filename="' + [regex]::Escape($path) + '"[^>]*?(/>|>.*?</Entry>)'
        if ([regex]::IsMatch($x, $rx)) { $x = [regex]::Replace($x, $rx, { param($m) $new }) }
        elseif ($isOn) { $x = $x -replace '</GraphicPack>', "    $new`r`n    </GraphicPack>" }
      }
      Write-Utf8 $t.settings $x
    }
    'lichii' {
      $dis = @(Get-ChildItem $t.load -Directory | Where-Object { -not $want.Contains($_.Name) } | ForEach-Object { $_.Name })
      Set-LichiiDisabled $t.config $t.titleId $dis
    }
  }
}

# ---- Lichii qt-config.ini [DisabledAddOns] ----
function Get-LichiiDisabled([string]$cfg, [string]$titleId) {
  $x = Read-Utf8 $cfg
  $m = [regex]::Match($x, "(?m)^(\d+)\\title_id=$titleId\s*$")
  if (-not $m.Success) { return @() }
  $i = $m.Groups[1].Value
  $size = [regex]::Match($x, "(?m)^$i\\disabled\\size=(\d+)").Groups[1].Value
  $out = @()
  foreach ($d in [regex]::Matches($x, "(?m)^$i\\disabled\\(\d+)\\d=(.*?)\s*$")) { if ([int]$d.Groups[1].Value -le [int]$size) { $out += ($d.Groups[2].Value -replace '^"(.*)"$', '$1') } }   # (Lichii writes a name with % , ' in it between quotes)
  return $out
}
function Set-LichiiDisabled([string]$cfg, [string]$titleId, [string[]]$names) {
  $x = Read-Utf8 $cfg
  $sec = [regex]::Match($x, '(?ms)^\[DisabledAddOns\]\r?\n(.*?)(?=^\[|\z)')
  $body = $sec.Groups[1].Value
  $m = [regex]::Match($body, "(?m)^(\d+)\\title_id=$titleId\s*$")
  if ($m.Success) { $i = $m.Groups[1].Value }
  else {
    $n = [int]([regex]::Match($body, '(?m)^size=(\d+)').Groups[1].Value) + 1; $i = "$n"
    $body = [regex]::Replace($body, '(?m)^size=\d+', "size=$n")
    $body = $body.TrimEnd() + "`r`n$i\title_id\default=false`r`n$i\title_id=$titleId`r`n"
  }
  $lines = @($body -split "`r?`n" | Where-Object { $_ -and $_ -notmatch "^$i\\disabled\\" })
  $lines += "$i\disabled\size=$($names.Count)"
  for ($k = 0; $k -lt $names.Count; $k++) { $lines += "$i\disabled\$($k + 1)\d\default=false"; $lines += "$i\disabled\$($k + 1)\d=$(if ($names[$k] -match '[!#$%^&*|;'',<>?`~=]') { '"' + $names[$k] + '"' } else { $names[$k] })" }
  $x = $x.Substring(0, $sec.Groups[1].Index) + (($lines -join "`r`n") + "`r`n`r`n") + $x.Substring($sec.Groups[1].Index + $sec.Groups[1].Length)
  Write-Utf8 $cfg $x
}

# ---- menu lists (built by Build-CheatMenus.ps1) ----
function Get-CheatMenu([string]$emu, [string]$rom) {
  $f = Join-Path $script:CheatRoot "menus\$emu.json"
  if (-not (Test-Path $f)) { return $null }
  $db = (Read-Utf8 $f) | ConvertFrom-Json
  $keys = @([IO.Path]::GetFileNameWithoutExtension($rom).ToLower(), [IO.Path]::GetFileName($rom).ToLower())
  if ($rom -match '([^\\/]+)[\\/]code[\\/][^\\/]+$') { $keys += $Matches[1].ToLower() }   # a Wii U game in its folder (<game>\code\U-King.rpx): by the folder's name
  foreach ($k in $keys) { $e = $db.$k; if ($e) { return $e } }
  return $null
}
