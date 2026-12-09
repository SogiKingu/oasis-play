<#
  ES-DE is no longer part of Oasis Play (0.23 on): the "Oasis Play" icon opens Oasis Play's own game browser (Tools\GameLauncher\oasis-play.exe),
  and ES-DE is not downloaded or updated any more. This file stays for the starter of an older Oasis Play (Start-Games.ps1 of 0.22 and before),
  which still calls it once, right after its update put the new files in place:
  - -Install (the old starter, before it would open ES-DE): the new starter takes over. The old one is closed and the new Start-Games.ps1
    runs with the same icon's mode, so the first start after the update opens the game browser too.
  - no switch (the old starter's daily ES-DE update check): nothing.
  The new starter removes ES-DE's program; its data (ES-DE\ES-DE: game lists, favourites, last played, settings, downloaded_media) stays.
#>
param([switch]$Force, [switch]$Install)
if (-not $Install) { return }
$here = $PSScriptRoot
if (-not (Test-Path -LiteralPath (Join-Path (Split-Path $here -Parent) 'oasis-play.exe'))) { return }   # (no game browser: the old starter goes on with ES-DE)
$logFile = Join-Path $here 'oasis-update.log'
try {
  $me = Get-CimInstance Win32_Process -Filter "ProcessId = $PID"
  $old = Get-CimInstance Win32_Process -Filter "ProcessId = $($me.ParentProcessId)"
  if (-not $old -or [string]$old.CommandLine -notmatch 'Start-Games\.ps1') { return }
  $mode = $(if ([string]$old.CommandLine -match '-Mode\s+"?(full|kid|kiosk)\b') { $Matches[1] } else { '' })
  Stop-Process -Id $old.ProcessId -Force
  try { (Get-Process -Id $old.ProcessId -ErrorAction Stop).WaitForExit(10000) | Out-Null } catch {}
  Start-Process powershell -ArgumentList (@('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $here 'Start-Games.ps1')`"") + @(if ($mode) { '-Mode', $mode })) -WindowStyle Hidden
  Add-Content -LiteralPath $logFile -Value "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  the new starter took over from the old one (mode '$mode')" -Encoding UTF8
} catch { try { Add-Content -LiteralPath $logFile -Value "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  starter hand-over: $($_.Exception.Message)" -Encoding UTF8 } catch {} }
