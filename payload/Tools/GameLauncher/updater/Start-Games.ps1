<#
  "Oasis Play" from what still calls this script (Settings' "Install it now": Update-OasisPlay.ps1 -FromLibrary, settings-from-games.ps1,
  an older StartGames.exe or Setup.exe): Oasis Play's own games window (oasis-play.exe library --start). What has to happen before and
  around the games (the newest saves, the emulators' updates and settings guard, a new Oasis Play) runs behind them, in the game browser
  itself (linux\OasisPlay\Library\LibraryJobs.cs). The desktop icon starts it without this script (StartGames.exe).
  (Up to 0.26 this script was the start screen and those steps, and ES-DE for an install from before 0.23: both are gone.)
#>
# -Mode: what the older desktop icons passed (full, kid, kiosk); the game browser has its own lock (a child's account), so it is not used
# -Settings <section> = the games open with Settings shown on that section (after "Install it now" in Settings: Update-OasisPlay.ps1 -FromLibrary)
param([ValidateSet('', 'full', 'kid', 'kiosk')][string]$Mode = '', [ValidatePattern('^[a-z]*$')][string]$Settings = '')
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path (Split-Path (Split-Path $here -Parent) -Parent) -Parent
# OASIS_TIMING=1: how long each step takes, in %TEMP%\oasis-timing.txt (with the game browser's own marks, linux\OasisPlay\Timing.cs)
function TMark($m) { if ($env:OASIS_TIMING -eq '1') { try { $now = [DateTimeOffset]::Now; Add-Content -LiteralPath (Join-Path $env:TEMP 'oasis-timing.txt') ("{0}`t+{1:0} ms`t{2}`t{3}" -f $now.ToUnixTimeMilliseconds(), ([DateTime]::Now - (Get-Process -Id $PID).StartTime).TotalMilliseconds, $PID, "Start-Games.ps1: $m") } catch {} } }
TMark 'running'

$gameBrowser = Join-Path (Split-Path $here -Parent) 'oasis-play.exe'
if (Test-Path -LiteralPath $gameBrowser) {
  $rootArg = $root.TrimEnd('\')   # (a drive's top folder as E: : the game browser adds its \, and no \ swallows the closing quote)
  $la = @('library', '--root', "`"$rootArg`"", '--start') + @(if ($Settings) { '--settings', $Settings })
  if ($env:OASIS_LIB_ARGS) { $la += @($env:OASIS_LIB_ARGS -split ' ' | Where-Object { $_ }) }   # (tests: --offscreen ...)
  Start-Process $gameBrowser -ArgumentList $la -WorkingDirectory (Split-Path $gameBrowser)
  TMark 'game browser started'
  return
}
# the games' program is missing (a broken copy): say how to get it back (the setup again offers "Update and repair")
TMark 'no game browser'
try {
  Add-Type -AssemblyName System.Windows.Forms
  [void][Windows.Forms.MessageBox]::Show("Oasis Play's games program (Tools\GameLauncher\oasis-play.exe) is missing. Open the setup (Setup.exe) again and choose Update and repair.`n`nبرنامج الألعاب حق Oasis Play (oasis-play.exe) مو موجود. افتح برنامج التثبيت (Setup.exe) مرة ثانية واختر التحديث والإصلاح.", 'Oasis Play', 'OK', 'Warning')
} catch {}
