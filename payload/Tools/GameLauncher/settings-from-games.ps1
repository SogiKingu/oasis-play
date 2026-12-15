<#
  The "Settings" tile in ES-DE's games screen (Launch.ps1 -Emu settings; ES-DE is only left on PCs from before 0.23): ES-DE closes and
  Oasis Play's own games open (updater\Start-Games.ps1, as the "Oasis Play" icon) with Settings shown inside them.
  Runs hidden, on its own: it waits for the launcher (-WaitPid) to end, then for ES-DE to show again, and closes it like its Quit.
  If ES-DE does not close, nothing happens (the games stay open).
  -Exit: the "Exit" tile (Launch.ps1 -Emu exit): only ES-DE closes, like its Quit.
#>
param([int]$WaitPid, [switch]$Exit)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path (Split-Path $here -Parent) -Parent
$exe = Join-Path $root 'ES-DE\ES-DE.exe'
$logFile = Join-Path $here 'logs\launcher.log'   # the launcher's log
function Log($m) { try { "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  settings-from-games: $m" | Out-File $logFile -Append -Encoding utf8 } catch {} }
try {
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
  # the games again (as the "Oasis Play" icon opens them), with Settings shown inside them
  Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $here 'updater\Start-Games.ps1')`"", '-Settings', 'home') -WindowStyle Hidden
} catch { Log "$_" }
