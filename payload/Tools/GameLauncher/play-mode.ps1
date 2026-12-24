<#
  Play mode: while a game runs, Windows' notifications are quiet and the apps the player picked are closed; both come back when the game closes.
  Dot-sourced by Launch.ps1 (Enter-PlayMode when the game starts, Exit-PlayMode when it closes) and Start-Games.ps1 (Exit-PlayMode: a launcher
  that was stopped halfway left it on). Settings > Playing > Your PC > "While you play" writes Tools\play-mode.json:
    { "quiet": true, "close": [ { "name": "OneDrive", "path": "C:\\...\\OneDrive.exe" } ] }   (no file: quiet on, nothing closed)
  Apps are closed the gentle way only (like their X button, or OneDrive's own /shutdown): an app that asks to save first is left open, never forced.
  What was changed is in Tools\GameLauncher\runtime\play-mode-state.json until it is put back.
  The Home button opens our in-game menu (Tools\menu-button.json, the player's choice in the setup): Windows' "Open Game Bar with this
  button on a controller" is off while playing, so the Xbox button is ours, and back as it was after.
#>
$script:pmTools = Split-Path $PSScriptRoot -Parent   # (this file's own folder, also when dot-sourced)
$script:pmState = Join-Path $script:pmTools 'GameLauncher\runtime\play-mode-state.json'
$script:pmToastKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\PushNotifications'
$script:pmGameBarKey = 'HKCU:\Software\Microsoft\GameBar'
# the button that opens our in-game menu: home (default), sticks (L3+R3), startselect (Select+Start); { "button": "home" }
# Steam open: its Home button opens Steam as well; until the player picks Home in the first-start check (pad-check.txt), L3+R3
# (the touchpad / Share open the menu either way)
function Get-MenuButton {
  $b = $null; try { $b = (Get-Content -LiteralPath (Join-Path $script:pmTools 'menu-button.json') -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json).button } catch {}
  if ($b -in 'sticks', 'startselect') { return $b }
  if (-not (Test-Path -LiteralPath (Join-Path $script:pmTools 'pad-check.txt')) -and (Get-Process steam -ErrorAction SilentlyContinue)) { return 'sticks' }
  'home'
}
# Select+Start held a second closes the game: on unless the player turned it off in the controller check (close-game-off.txt)
# the touchpad / Share open the menu too: on unless turned off in Settings (menu-extra-off.txt)
function Get-MenuExtra { -not (Test-Path -LiteralPath (Join-Path $script:pmTools 'menu-extra-off.txt')) }
# the touchpad / Share was the one pressed in the controller check: saved as sticks with "own": true (an older check: pad-check.txt says picked=share)
function Get-MenuOwn {
  try {
    $j = Get-Content -LiteralPath (Join-Path $script:pmTools 'menu-button.json') -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json
    if ($j.button -ne 'sticks') { return $false }
    if ($null -ne $j.own) { return [bool]$j.own }
    return [bool]((Get-Content -LiteralPath (Join-Path $script:pmTools 'pad-check.txt') -Raw -ErrorAction Stop) -match '^picked=(touch|share)\b')
  } catch { return $false }
}
function Get-CloseCombo { -not (Test-Path -LiteralPath (Join-Path $script:pmTools 'close-game-off.txt')) }
# Select+Start are Oasis Play's alone (the controller check, on unless turned off: startselect-shared.txt), while they do something of ours:
# RetroArch neither closes the game nor opens its own menu with them (EmuDeck's and RetroBat's settings do)
function Get-StartSelectOurs { (-not (Test-Path -LiteralPath (Join-Path $script:pmTools 'startselect-shared.txt'))) -and (((Get-MenuButton) -eq 'startselect') -or (Get-CloseCombo)) }
function Get-PlayModeSettings {
  $c = [pscustomobject]@{ quiet = $true; close = @() }
  try { $j = Get-Content -LiteralPath (Join-Path $script:pmTools 'play-mode.json') -Raw -Encoding UTF8 | ConvertFrom-Json; if ($null -ne $j.quiet) { $c.quiet = [bool]$j.quiet }; $c.close = @($j.close | Where-Object { $_ -and $_.path }) } catch {}
  $c
}
function PM-Log($m) { if (Get-Command Log -ErrorAction SilentlyContinue) { Log "play mode: $m" } }
# Windows' "Get notifications from apps and other senders" (Settings > System > Notifications): off while playing.
# The setting alone is read only when Windows' notification service for this user starts: it is restarted (a second; tested in the
# Windows 11 VM 2026-12-07: a toast still showed with the setting alone, none after the restart, and one again once it was back on).
# (Windows' own Do Not Disturb has no way in for programs: its focus session API is locked to Microsoft's apps)
function Set-Toasts([int]$on) {
  if (-not (Test-Path $script:pmToastKey)) { New-Item -Path $script:pmToastKey -Force | Out-Null }
  Set-ItemProperty -Path $script:pmToastKey -Name 'ToastEnabled' -Value $on -Type DWord
  try { Get-Service 'WpnUserService_*' -ErrorAction Stop | Where-Object Status -eq 'Running' | Restart-Service -Force -ErrorAction Stop } catch { PM-Log "notification service: $($_.Exception.Message)" }
}
function Enter-PlayMode {
  try {
    if (Test-Path -LiteralPath $script:pmState) { return }   # already on (the launcher started again for the same game)
    $c = Get-PlayModeSettings; $st = [ordered]@{ toast = $null; reopen = @(); gamebar = $null }
    # the Xbox button: our menu, not Windows' Game Bar (-1 = the value was not there)
    if ((Get-MenuButton) -eq 'home') {
      try {
        $old = (Get-ItemProperty -Path $script:pmGameBarKey -Name 'UseNexusForGameBarEnabled' -ErrorAction SilentlyContinue).UseNexusForGameBarEnabled
        if ($null -eq $old -or [int]$old -ne 0) {
          if (-not (Test-Path $script:pmGameBarKey)) { New-Item -Path $script:pmGameBarKey -Force | Out-Null }
          Set-ItemProperty -Path $script:pmGameBarKey -Name 'UseNexusForGameBarEnabled' -Value 0 -Type DWord
          $st.gamebar = $(if ($null -eq $old) { -1 } else { [int]$old }); PM-Log 'Game Bar button off'
        }
      } catch { PM-Log "Game Bar: $_" }
    }
    if ($c.quiet) {
      $old = (Get-ItemProperty -Path $script:pmToastKey -Name 'ToastEnabled' -ErrorAction SilentlyContinue).ToastEnabled
      $st.toast = $(if ($null -eq $old) { 1 } else { [int]$old })
      if ($st.toast -ne 0) { Set-Toasts 0; PM-Log 'notifications quiet' } else { $st.toast = $null }   # (already off by the player: left as it is)
    }
    foreach ($a in $c.close) {
      $procs = @(Get-CimInstance Win32_Process -Filter "Name = '$([IO.Path]::GetFileName($a.path) -replace "'", "''")'" -ErrorAction SilentlyContinue | Where-Object { $_.ExecutablePath -eq $a.path })
      if (-not $procs.Count) { continue }
      $cmd = [string]$procs[0].CommandLine
      $closed = $false
      if ($a.path -match '\\OneDrive\.exe$') { try { Start-Process $a.path -ArgumentList '/shutdown' -WindowStyle Hidden; $closed = $true } catch {} }   # (its own way: it finishes what it is syncing)
      else { foreach ($p in $procs) { try { $gp = Get-Process -Id $p.ProcessId -ErrorAction Stop; if ($gp.MainWindowHandle -ne [IntPtr]::Zero) { if ($gp.CloseMainWindow()) { $closed = $true } } } catch {} } }
      if (-not $closed) { PM-Log "$($a.name): no window to close, left open"; continue }
      # it gets up to 5 seconds; one that asks something (unsaved work) keeps its window, and is not opened again after
      # (closed = no window of it left: Edge, Discord, Steam... keep a small part running in the background, that is theirs)
      $win = { @(Get-Process -Id ($procs.ProcessId) -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero }).Count }
      $end = (Get-Date).AddSeconds(5); while ((Get-Date) -lt $end -and (& $win)) { Start-Sleep -Milliseconds 250 }
      if ($a.path -notmatch '\\OneDrive\.exe$' -and (& $win)) { PM-Log "$($a.name): still open (it may be asking something), left open"; continue }
      $st.reopen += [ordered]@{ name = $a.name; path = $a.path; cmd = $cmd }; PM-Log "$($a.name) closed"
    }
    New-Item -ItemType Directory -Force (Split-Path $script:pmState) | Out-Null
    [IO.File]::WriteAllText($script:pmState, ($st | ConvertTo-Json -Depth 3), (New-Object Text.UTF8Encoding $false))
  } catch { PM-Log "$_" }
}
function Exit-PlayMode {
  try {
    if (-not (Test-Path -LiteralPath $script:pmState)) { return }
    $st = Get-Content -LiteralPath $script:pmState -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($null -ne $st.toast) { Set-Toasts ([int]$st.toast); PM-Log 'notifications back' }
    if ($null -ne $st.gamebar) {
      try { if ([int]$st.gamebar -eq -1) { Remove-ItemProperty -Path $script:pmGameBarKey -Name 'UseNexusForGameBarEnabled' -ErrorAction Stop } else { Set-ItemProperty -Path $script:pmGameBarKey -Name 'UseNexusForGameBarEnabled' -Value ([int]$st.gamebar) -Type DWord }; PM-Log 'Game Bar button back' } catch { PM-Log "Game Bar: $_" }
    }
    foreach ($a in @($st.reopen)) {
      if (-not $a -or -not (Test-Path -LiteralPath $a.path)) { continue }
      if (@(Get-CimInstance Win32_Process -Filter "Name = '$([IO.Path]::GetFileName($a.path) -replace "'", "''")'" -ErrorAction SilentlyContinue | Where-Object { $_.ExecutablePath -eq $a.path }).Count) { continue }   # (opened again meanwhile)
      # the same way it was started (its arguments: OneDrive's /background...), minimized
      $args0 = ''; if ($a.cmd -match '^\s*(?:"[^"]+"|\S+)\s*(.*)$') { $args0 = $matches[1].Trim() }
      try { if ($args0) { Start-Process $a.path -ArgumentList $args0 -WindowStyle Minimized } else { Start-Process $a.path -WindowStyle Minimized }; PM-Log "$($a.name) opened again" } catch { PM-Log "$($a.name): $_" }
    }
    Remove-Item -LiteralPath $script:pmState -Force -ErrorAction SilentlyContinue
  } catch { PM-Log "$_" }
}
