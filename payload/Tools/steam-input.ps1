<#
  Steam Input off for Oasis Play's own Steam shortcut only (dot-sourced by add-to-steam.ps1 and steam-guide.ps1).
  Started from Steam with Steam Input on, Steam puts its own copy of the controller in front of the real one: the PlayStation
  button and touchpad were lost, and some players saw two controllers. Off, the controller works as it does from the desktop.
  Steam keeps it in userdata\<user>\config\localconfig.vdf: "UserLocalConfigStore" > "apps" (the top one, not Software's)
  > the shortcut's appid (unsigned) > "UseSteamControllerConfig": "0" off, "1" Steam's default, "2" on. Other games are not touched.
  A "2" (the player turned it on for Oasis Play) is left as it is.
#>

# Oasis Play's appid in a user's shortcuts.vdf (binary VDF): the int32 "appid" of the entry named "Oasis Play", or $null
function Get-OasisSteamAppId([string]$shortcuts) {
  if (-not (Test-Path -LiteralPath $shortcuts)) { return $null }
  $b = [IO.File]::ReadAllBytes($shortcuts); $s = [Text.Encoding]::GetEncoding(28591).GetString($b)   # one char per byte: indexes match
  $m = [regex]::Match($s, "\x01(?i:appname)\x00Oasis Play\x00"); if (-not $m.Success) { return $null }
  $a = $s.LastIndexOf(([string][char]2) + 'appid' + ([string][char]0), $m.Index, [StringComparison]::OrdinalIgnoreCase)
  if ($a -lt 0 -or $m.Index - $a -gt 64) { return $null }   # (appid comes right before the name in the same entry)
  [BitConverter]::ToUInt32($b, $a + 7)
}

# localconfig.vdf text with Steam Input off for that appid: @{ text = <new text or $null>; state = set | off | player | bad }
function Set-SteamInputOff([string]$t, [uint32]$appid) {
  $nl = if ($t -match "`r`n") { "`r`n" } else { "`n" }
  $lines = [Collections.Generic.List[string]]($t -split "\r?\n")
  $key = 'UseSteamControllerConfig'; $id = "`"$appid`""
  # the lines' depth: a "{" line opens, a "}" line closes
  function Close-Of([int]$open) { $d = 0; for ($i = $open; $i -lt $lines.Count; $i++) { $x = $lines[$i].Trim(); if ($x -eq '{') { $d++ } elseif ($x -eq '}') { $d--; if ($d -eq 0) { return $i } } }; -1 }
  $depth = 0; $rootOpen = -1; $appsOpen = -1
  for ($i = 0; $i -lt $lines.Count; $i++) {
    $x = $lines[$i].Trim()
    if ($x -eq '{') { $depth++; if ($depth -eq 1 -and $rootOpen -lt 0) { $rootOpen = $i } }
    elseif ($x -eq '}') { $depth-- }
    elseif ($depth -eq 1 -and $x -eq '"apps"' -and $i + 1 -lt $lines.Count -and $lines[$i + 1].Trim() -eq '{') { $appsOpen = $i + 1; break }
  }
  if ($rootOpen -lt 0) { return @{ text = $null; state = 'bad' } }
  $block = @("`t`t$id", "`t`t{", "`t`t`t`"$key`"`t`t`"0`"", "`t`t}")
  if ($appsOpen -lt 0) { $lines.InsertRange($rootOpen + 1, [string[]](@("`t`"apps`"", "`t{") + $block + @("`t}"))); return @{ text = ($lines -join $nl); state = 'set' } }
  $appsClose = Close-Of $appsOpen; if ($appsClose -lt 0) { return @{ text = $null; state = 'bad' } }
  $d = 0
  for ($i = $appsOpen; $i -lt $appsClose; $i++) {
    $x = $lines[$i].Trim()
    if ($x -eq '{') { $d++; continue } elseif ($x -eq '}') { $d--; continue }
    if ($d -eq 1 -and $x -eq $id -and $lines[$i + 1].Trim() -eq '{') {
      $open = $i + 1; $close = Close-Of $open; $dd = 0
      for ($j = $open; $j -lt $close; $j++) {
        $y = $lines[$j].Trim(); if ($y -eq '{') { $dd++; continue } elseif ($y -eq '}') { $dd--; continue }
        $m = [regex]::Match($y, "^`"$key`"\s+`"([^`"]*)`"$")
        if ($dd -eq 1 -and $m.Success) {
          if ($m.Groups[1].Value -eq '0') { return @{ text = $null; state = 'off' } }
          if ($m.Groups[1].Value -eq '2') { return @{ text = $null; state = 'player' } }
          $lines[$j] = $lines[$j] -replace "`"$key`"(\s+)`"[^`"]*`"", "`"$key`"`$1`"0`""; return @{ text = ($lines -join $nl); state = 'set' }
        }
      }
      $lines.Insert($open + 1, "`t`t`t`"$key`"`t`t`"0`""); return @{ text = ($lines -join $nl); state = 'set' }
    }
  }
  $lines.InsertRange($appsOpen + 1, [string[]]$block); @{ text = ($lines -join $nl); state = 'set' }
}
