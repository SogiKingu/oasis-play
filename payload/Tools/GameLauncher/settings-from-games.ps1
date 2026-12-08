<#
  The "Settings" tile in the games screen (Launch.ps1 -Emu settings): ES-DE closes, Settings open made for the games screen
  (Install.ps1 -Settings -FromGames: full screen, "Save and back to games"), and when Settings are closed the games open again
  (StartGames.exe, the same as the "Oasis Play" icon: the settings guard and the game lists follow the new choices).
  Runs hidden, on its own: it waits for the launcher (-WaitPid) to end, then for ES-DE to show again, and closes it like its Quit.
  If ES-DE does not close, nothing happens (the games stay open). Settings opened again by themselves (the language switch, an update
  of Oasis Play put in from Settings) are waited for too, so the games open only once Settings are really closed.
  -Exit: the "Exit" tile (Launch.ps1 -Emu exit): only ES-DE closes, like its Quit. "Close" in Settings (a mark in %TEMP%): the games stay closed.
#>
param([int]$WaitPid, [switch]$Exit)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path (Split-Path $here -Parent) -Parent
$exe = Join-Path $root 'ES-DE\ES-DE.exe'
$logFile = Join-Path $here 'logs\launcher.log'   # the launcher's log
$stay = Join-Path $env:TEMP 'oasis-stay-closed.txt'   # written by "Close" in Settings (Install.ps1)
function Log($m) { try { "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  settings-from-games: $m" | Out-File $logFile -Append -Encoding utf8 } catch {} }
# Settings (or the Oasis Play update that opens them again) still running?
function Test-SettingsOpen {
  [bool](Get-CimInstance Win32_Process -Filter "Name = 'powershell.exe'" -ErrorAction SilentlyContinue | Where-Object {
    $c = [string]$_.CommandLine; ($c -match 'Setup\\Install\.ps1' -and $c -match '-Settings') -or ($c -match 'Update-OasisPlay\.ps1' -and $c -match '-InstallNow') })
}
try {
  Remove-Item -LiteralPath $stay -Force -ErrorAction SilentlyContinue   # (an old one)
  if ($WaitPid) { try { (Get-Process -Id $WaitPid -ErrorAction Stop).WaitForExit(120000) | Out-Null } catch {} }
  $es = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe })[0]
  if ($es) {
    # ES-DE gets its window back after the "game": then close it (its lists were already kept: SaveGamelistsMode always)
    for ($i = 0; $i -lt 50 -and $es.MainWindowHandle -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 200; $es.Refresh() }
    Start-Sleep -Milliseconds 800
    [void]$es.CloseMainWindow()
    if (-not $es.WaitForExit(15000)) { Log 'ES-DE did not close: Settings not opened'; return }
  }
  if ($Exit) { Log 'ES-DE closed: exit tile'; return }
  Log 'ES-DE closed: Settings'
  $p = Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $root 'Tools\Setup\Install.ps1')`"", '-Settings', '-FromGames') -WindowStyle Hidden -PassThru
  $p.WaitForExit()
  # Settings opened again by themselves: wait until none has been open for 3 s in a row (at most 3 hours)
  $quiet = 0; $sw = [Diagnostics.Stopwatch]::StartNew()
  while ($quiet -lt 3 -and $sw.Elapsed.TotalHours -lt 3) { Start-Sleep 1; if (Test-SettingsOpen) { $quiet = 0 } else { $quiet++ } }
  if (Test-Path -LiteralPath $stay) { Remove-Item -LiteralPath $stay -Force -ErrorAction SilentlyContinue; Log 'Settings closed with "Close": the games stay closed'; return }
  Log 'Settings closed: the games again'
  Start-Process (Join-Path $here 'StartGames.exe') -WorkingDirectory $here
} catch { Log "$_" }
