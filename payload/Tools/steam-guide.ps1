<#
  Steam's "Guide button focuses Steam" off, once for each Steam user on this PC: the PlayStation / Xbox button no longer
  opens Steam over a game (pressed mid-game: Steam came up, and back in the game the touchpad no longer opened the menu).
  Steam keeps the setting in userdata\<user>\config\localconfig.vdf ("Controller_CheckGuideButton" "0" = off; none = on).
  - only once per Steam user (Tools\steam-guide-off.txt lists them): turned back on in Steam, it stays on
  - Steam writes that file itself while it runs: a running Steam is asked to close (steam -shutdown) and started again after,
    but never while a Steam game runs or when Oasis Play itself was started from Steam (then next time)
  - the file as it was: localconfig.vdf.before-oasis-play
  Use: powershell -File steam-guide.ps1 [-TestSteamPath <a copy of a Steam folder>]   (Start-Games.ps1 runs it when Oasis Play opens)
#>
param([string]$TestSteamPath = '')
$ErrorActionPreference = 'Stop'
$tools = $PSScriptRoot
$done = Join-Path $tools 'steam-guide-off.txt'
$key = 'Controller_CheckGuideButton'
$steam = if ($TestSteamPath) { $TestSteamPath } else { (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath }
if (-not $steam -or -not (Test-Path $steam)) { 'Steam is not installed'; exit 0 }
$steam = $steam.Replace('/', '\')
$had = @(if (Test-Path $done) { Get-Content $done | Where-Object { $_ -match '^\d+$' } })
# and Steam Input off for Oasis Play's own Steam shortcut, once per user (steam-input.ps1; Tools\steam-input-off.txt: <user>:<appid>).
# add-to-steam.ps1 does it when it adds the shortcut; this is for a shortcut added before 0.26
. (Join-Path $tools 'steam-input.ps1')
$inDone = Join-Path $tools 'steam-input-off.txt'
$inHad = @(if (Test-Path $inDone) { Get-Content $inDone | Where-Object { $_ -match '^\d+:\d+$' } })

# the Steam users still to do: their setting not off yet, and not done before
$todo = @()
foreach ($u in Get-ChildItem (Join-Path $steam 'userdata') -Directory -ErrorAction SilentlyContinue) {
  if ($u.Name -notmatch '^\d+$' -or $u.Name -eq '0') { continue }
  $f = Join-Path $u.FullName 'config\localconfig.vdf'; if (-not (Test-Path $f)) { continue }
  $t = [IO.File]::ReadAllText($f)
  $g = $had -notcontains $u.Name
  if ($g -and $t -match "(?m)^\s*`"$key`"\s+`"0`"") { $had += $u.Name; $g = $false }   # already off (by the person): nothing to change
  $in = $null; $aid = try { Get-OasisSteamAppId (Join-Path $u.FullName 'config\shortcuts.vdf') } catch { $null }
  if ($aid -and $inHad -notcontains "$($u.Name):$aid") { if ((Set-SteamInputOff $t $aid).text) { $in = $aid } else { $inHad += "$($u.Name):$aid" } }   # (already off, or on by the player)
  if ($g -or $in) { $todo += @{ id = $u.Name; file = $f; guide = $g; input = $in } }
}
function Save-Done { if ($had.Count) { [IO.File]::WriteAllLines($done, [string[]]$had) }; if ($inHad.Count) { [IO.File]::WriteAllLines($inDone, [string[]]$inHad) } }
if (-not $todo.Count) { Save-Done; 'nothing to change'; exit 0 }

# ---------- Steam closed while its file is written
$running = -not $TestSteamPath -and [bool](Get-Process steam -ErrorAction SilentlyContinue)
if ($running) {
  $game = 0; try { $game = [int](Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction Stop).RunningAppID } catch {}
  if ($game -ne 0) { "a Steam game runs ($game): next time"; exit 0 }
  # Oasis Play started from Steam (its library, Big Picture): closing Steam would close us too
  $p = Get-CimInstance Win32_Process -Filter "ProcessId = $PID"
  for ($i = 0; $i -lt 12 -and $p; $i++) {
    if ($p.Name -eq 'steam.exe') { 'started from Steam: next time'; exit 0 }
    $p = Get-CimInstance Win32_Process -Filter "ProcessId = $($p.ParentProcessId)" -ErrorAction SilentlyContinue
  }
  Start-Process (Join-Path $steam 'steam.exe') -ArgumentList '-shutdown'
  for ($i = 0; $i -lt 60 -and (Get-Process steam -ErrorAction SilentlyContinue); $i++) { Start-Sleep 1 }
  if (Get-Process steam -ErrorAction SilentlyContinue) { 'Steam did not close: next time'; exit 0 }
  Start-Sleep 1
}

foreach ($u in $todo) {
  try {
    $b = [IO.File]::ReadAllBytes($u.file); $t = (New-Object Text.UTF8Encoding $false).GetString($b)
    $nl = if ($t -match "`r`n") { "`r`n" } else { "`n" }
    $n = $t; $gOk = $false
    if ($u.guide) {
      if ($t -match "(?m)^\s*`"$key`"\s+`"[^`"]*`"") { $n = [regex]::Replace($t, "(?m)^(\s*`"$key`"\s+)`"[^`"]*`"", "`${1}`"0`"", 1); $gOk = $true }
      else {
        # the first level of "UserLocalConfigStore" { ... }: right after its opening brace
        $m = [regex]::Match($t, '^\s*"UserLocalConfigStore"\s*\r?\n\s*\{\r?\n')
        if ($m.Success) { $n = $t.Substring(0, $m.Length) + "`t`"$key`"`t`t`"0`"$nl" + $t.Substring($m.Length); $gOk = $true } else { "skipped $($u.id): localconfig.vdf not as expected" }
      }
    }
    $iOk = $false; if ($u.input) { $r = Set-SteamInputOff $n $u.input; if ($r.text) { $n = $r.text; $iOk = $true } }
    if ($n -eq $t) { continue }
    if (-not (Test-Path "$($u.file).before-oasis-play")) { Copy-Item $u.file "$($u.file).before-oasis-play" }   # (the file as it was before Oasis Play first changed it)
    [IO.File]::WriteAllBytes($u.file, (New-Object Text.UTF8Encoding $false).GetBytes($n))
    if ($gOk) { $had += $u.id; "Steam user $($u.id): the Guide button no longer opens Steam" }
    if ($iOk) { $inHad += "$($u.id):$($u.input)"; "Steam user $($u.id): Steam Input off for Oasis Play" }
  } catch { "Steam user $($u.id): $_" }
}
Save-Done
if ($running) { Start-Process (Join-Path $steam 'steam.exe') -ArgumentList '-silent' }
