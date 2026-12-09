<#
  After "Switch player" (the ES-DE tile or the game menu, Launch.ps1): ES-DE closes and opens again, so the new player sees their own
  favorites and last played (players.ps1 Switch-EsdeLists; ES-DE reads its lists only when it starts). Runs hidden, on its own:
  it waits for the launcher (-WaitPid) to end, then for ES-DE to show again, closes it like its Quit, swaps the lists and starts it with the same arguments.
  If ES-DE does not close, nothing changes now: the lists follow at the next start of Oasis Play.
#>
param([int]$WaitPid)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path (Split-Path $here -Parent) -Parent
$exe = Join-Path $root 'ES-DE\ES-DE.exe'
$logFile = Join-Path $here 'logs\launcher.log'   # the launcher's log
function Log($m) { try { "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  esde-restart: $m" | Out-File $logFile -Append -Encoding utf8 } catch {} }
try {
  if ($WaitPid) { try { (Get-Process -Id $WaitPid -ErrorAction Stop).WaitForExit(120000) | Out-Null } catch {} }
  . (Join-Path $here 'players.ps1')
  $po = Get-Players $root; $to = $(if (Test-AccountsOn $po) { [string]$po.current } else { 'main' })
  $f = Join-Path $root 'Tools\player-lists.json'; $owner = 'main'
  try { if (Test-Path -LiteralPath $f) { $j = Get-Content -LiteralPath $f -Raw -Encoding UTF8 | ConvertFrom-Json; if ($j.owner) { $owner = [string]$j.owner } } } catch {}
  if ($owner -eq $to) { Log "lists already $to"; return }
  # the game browser open (Oasis Play 0.23 on): it takes the new player's lists itself when the game closes (LibraryWindow)
  $browser = Join-Path $here 'oasis-play.exe'
  if (Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $browser }) { Log "the game browser takes the lists ($to)"; return }
  $es = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe })[0]
  if (-not $es) { [void](Switch-EsdeLists $root $to); Log "ES-DE closed: lists -> $to"; return }
  # ES-DE's own arguments (the screen, no splash...), to start it the same way
  $cmd = [string](Get-CimInstance Win32_Process -Filter "ProcessId = $($es.Id)").CommandLine
  $args2 = $(if ($cmd -match '^\s*"[^"]*"\s*(.*)$') { $Matches[1] } elseif ($cmd -match '^\s*\S+\s*(.*)$') { $Matches[1] } else { '' })
  # ES-DE gets its window back after the game: then close it (like its Quit; its lists were already kept: SaveGamelistsMode always)
  for ($i = 0; $i -lt 50 -and $es.MainWindowHandle -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 200; $es.Refresh() }
  Start-Sleep -Milliseconds 800
  [void]$es.CloseMainWindow()
  if (-not $es.WaitForExit(15000)) { Log 'ES-DE did not close: the lists follow at the next start'; return }
  Start-Sleep -Milliseconds 300
  [void](Switch-EsdeLists $root $to); Log "lists -> $to, ES-DE again: $args2"
  $p = Start-Process $exe -ArgumentList $args2 -WorkingDirectory (Split-Path $exe) -PassThru
  # to the front (Windows does not give a background script's new window the focus): Alt tap + the focused window's thread, like Start-Games.ps1
  Add-Type -Namespace GL -Name Focus2 -MemberDefinition @'
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr p);
[DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
[DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool f);
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte sc, uint f, UIntPtr e);
'@
  for ($i = 0; $i -lt 150; $i++) {
    Start-Sleep -Milliseconds 200; $p.Refresh(); if ($p.HasExited) { break }
    $h = $p.MainWindowHandle; if ($h -eq [IntPtr]::Zero) { continue }
    if ([GL.Focus2]::GetForegroundWindow() -eq $h) { if ($i -gt 20) { break } else { continue } }
    $fg = [GL.Focus2]::GetWindowThreadProcessId([GL.Focus2]::GetForegroundWindow(), [IntPtr]::Zero); $me = [GL.Focus2]::GetCurrentThreadId()
    [GL.Focus2]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [GL.Focus2]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    [void][GL.Focus2]::AttachThreadInput($me, $fg, $true)
    [void][GL.Focus2]::ShowWindow($h, 5); [void][GL.Focus2]::BringWindowToTop($h); [void][GL.Focus2]::SetForegroundWindow($h)
    [void][GL.Focus2]::AttachThreadInput($me, $fg, $false)
  }
} catch { Log "$_" }
