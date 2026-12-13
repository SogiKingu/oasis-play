<#
  V-Sync with Frame Unlock, tried on the real emulators: each one starts a game with V-Sync set by the settings guard's own Set-VSync
  (updater\Update-Emulators.ps1), and PresentMon measures its frames (how many a second, and each frame's sync interval: 1 = V-Sync, 0 = none)
  while it plays, then with Frame Unlock on (its key tapped, as the in-game menu does), then with it off again.
  The emulators' settings files are copied to <Root>\Backup first and put back at the end (-Keep leaves them as the test set them).
    dev\vsync-test.ps1 [-Root E:\] [-Only duckstation,pcsx2] [-Off] [-Boot 30] [-Secs 6]     (-Off: V-Sync off, to compare)
  The results: a table here and vsync-test-<time>.txt (with a picture of each step) in -Out.
#>
param([string]$Root = 'E:\', [string[]]$Only, [switch]$Off, [switch]$Keep, [int]$Boot = 30, [int]$Secs = 6, [scriptblock]$Extra, [string]$Out = (Join-Path $env:TEMP 'oasis-vsync-test'))
$ErrorActionPreference = 'Stop'
$R = $Root.TrimEnd('\'); $emuRoot = "$R\Emulators"; $G = "$R\Games"
$pm = Join-Path $PSScriptRoot '..\payload\Tools\GameLauncher\presentmon\PresentMon.exe'
New-Item -ItemType Directory -Force $Out | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'; $report = Join-Path $Out "vsync-test-$stamp.txt"
function Say($m) { $l = "$(Get-Date -Format 'HH:mm:ss')  $m"; Write-Host $l; Add-Content $report $l -Encoding UTF8 }

# ---- the guard's own code: Set-VSync and what it uses
$latin = [Text.Encoding]::GetEncoding(28591)
function Log($m) { Say "  $m" }
$src = Join-Path $PSScriptRoot '..\payload\Tools\GameLauncher\updater\Update-Emulators.ps1'
$ast = [Management.Automation.Language.Parser]::ParseFile((Resolve-Path $src), [ref]$null, [ref]$null)
foreach ($n in 'Edit-Text', 'Set-IniKey', 'Set-QtKey', 'Set-VSync') {
  $f = $ast.FindAll({ param($a) $a -is [Management.Automation.Language.FunctionDefinitionAst] -and $a.Name -eq $n }, $true) | Select-Object -First 1
  if (-not $f) { throw "$n not found in Update-Emulators.ps1" }; . ([scriptblock]::Create($f.Extent.Text))
}

Add-Type @'
using System; using System.Runtime.InteropServices; using System.Threading;
public static class VsT {
  [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  public static uint ForegroundPid() { uint p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p; }
  static int Vk(string k) {
    k = k.Trim().ToLowerInvariant();
    if (k == "space") return 0x20; if (k == "tab") return 0x09; if (k == "ctrl") return 0x11; if (k == "shift") return 0x10;
    if (k.Length > 1 && k[0] == 'f') return 0x70 + int.Parse(k.Substring(1)) - 1;
    return char.ToUpperInvariant(k[0]);
  }
  static void Send(int vk, bool up) { keybd_event((byte)vk, (byte)MapVirtualKey((uint)vk, 0), up ? 2u : 0u, UIntPtr.Zero); }
  public static void Down(string combo) { foreach (var p in combo.Split('+')) Send(Vk(p), false); }
  public static void Up(string combo) { var ps = combo.Split('+'); for (int i = ps.Length - 1; i >= 0; i--) Send(Vk(ps[i]), true); }
  // the same as the in-game menu's Keys2.Tap: down, 70 ms, up
  public static void Tap(string combo) {
    var ps = combo.Split('+'); foreach (var p in ps) Send(Vk(p), false); Thread.Sleep(70);
    for (int i = ps.Length - 1; i >= 0; i--) Send(Vk(ps[i]), true); Thread.Sleep(60);
  }
}
'@
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
[void][VsT]::SetProcessDPIAware()   # (the pictures: the whole screen, not a scaled part of it)

function Shot($name, $procId) {
  if ([VsT]::ForegroundPid() -ne $procId) { Say "  (no picture: the emulator is not in front)"; return }   # (only the game, never the desktop)
  try {
    $b = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $bmp = New-Object Drawing.Bitmap $b.Width, $b.Height
    $g = [Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Location, [Drawing.Point]::Empty, $b.Size)
    $s = New-Object Drawing.Bitmap $bmp, 960, ([int](960 * $b.Height / $b.Width)); $s.Save((Join-Path $Out "$stamp-$name.png"), [Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose(); $s.Dispose()
  } catch { Say "  picture: $_" }
}

# frames of one process for $secs seconds: frames a second (its busiest swap chain), the sync intervals and the present mode
function Measure-Frames($procId) {
  $csv = Join-Path $Out "pm-$([guid]::NewGuid().ToString('N')).csv"
  $a = "--process_id $procId --output_file `"$csv`" --timed $Secs --terminate_after_timed --v1_metrics --no_track_input --no_track_gpu --no_console_stats --session_name OasisVsyncTest --stop_existing_session"
  $p = Start-Process $pm -ArgumentList $a -WindowStyle Hidden -PassThru; [void]$p.WaitForExit(($Secs + 20) * 1000); if (-not $p.HasExited) { $p.Kill() }
  if (-not (Test-Path $csv)) { return @{ fps = 0; sync = 'no frames'; mode = '' } }
  $rows = $null; for ($i = 0; $i -lt 20 -and $null -eq $rows; $i++) { try { $rows = @(Import-Csv $csv) } catch { Start-Sleep -Milliseconds 500 } }   # (PresentMon may still hold it)
  Remove-Item $csv -ErrorAction SilentlyContinue; if ($null -eq $rows) { $rows = @() }
  if (-not $rows.Count) { return @{ fps = 0; sync = 'no frames'; mode = '' } }
  $sc = $rows | Group-Object SwapChainAddress | Sort-Object Count -Descending | Select-Object -First 1
  $t = @($sc.Group | ForEach-Object { [double]$_.TimeInSeconds }); $span = $t[-1] - $t[0]
  $fps = if ($span -gt 0) { [math]::Round(($t.Count - 1) / $span) } else { 0 }
  $sync = ($sc.Group | Group-Object SyncInterval | Sort-Object Count -Descending | ForEach-Object { "$($_.Name):$([math]::Round(100 * $_.Count / $t.Count))%" }) -join ' '
  $mode = ($sc.Group | Group-Object PresentMode | Sort-Object Count -Descending | Select-Object -First 1).Name
  @{ fps = $fps; sync = $sync; mode = $mode }
}

$cases = @(
  @{ id = 'retroarch'; name = 'RetroArch (SNES)'; exe = 'RetroArch\retroarch.exe'; args = @('-L', 'cores\snes9x_libretro.dll', "`"$G\SNES\Donkey Kong Country.SMC`""); ff = 'space'; boot = 12 }
  @{ id = 'duckstation'; name = 'DuckStation (PS1)'; exe = 'DuckStation\duckstation-qt-x64-ReleaseLTCG.exe'; args = @('-batch', '-fullscreen', '--', "`"$G\PS1\Crash Bandicoot (USA).chd`""); ff = 'f12' }
  @{ id = 'pcsx2'; name = 'PCSX2 (PS2)'; exe = 'PCSX2\pcsx2-qt.exe'; args = @('-batch', '-fullscreen', '--', "`"$G\PS2\Crash Nitro Kart (USA).chd`""); ff = 'tab' }
  @{ id = 'dolphin'; name = 'Dolphin (GameCube)'; exe = 'Dolphin\Dolphin.exe'; args = @('-b', '-e', "`"$G\GameCube\Mario Party 5 (USA).rvz`""); ff = 'tab'; hold = $true }   # (Dolphin: only while its key is held)
  @{ id = 'lichii'; name = 'Lichii (Switch)'; exe = 'Lichii\lichii.exe'; args = @('-f', '-g', "`"$G\Switch\Mario Kart 8 Deluxe.nsp`""); ff = 'ctrl+u'; boot = 50 }
  @{ id = 'cemu'; name = 'Cemu (Wii U)'; exe = 'Cemu\Cemu.exe'; args = @('-g', "`"$G\Wii U\The Legend of Zelda The Wind Waker HD\code\cking.rpx`""); ff = ''; boot = 50 }
  @{ id = 'rpcs3'; name = 'RPCS3 (PS3)'; exe = 'RPCS3\rpcs3.exe'; args = @('--no-gui', "`"$emuRoot\RPCS3\dev_hdd0\game\NPUA80139\USRDIR\EBOOT.BIN`""); ff = ''; boot = 50 }
)
if ($Only) { $cases = @($cases | Where-Object { $_.id -in $Only }) }

$running = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$emuRoot\*" })
if ($running.Count) { throw "An emulator is open ($($running[0].ProcessName)): close it first" }

# ---- the settings files: a copy first
$files = 'RetroArch\retroarch.cfg', 'DuckStation\settings.ini', 'PCSX2\inis\PCSX2.ini', 'Dolphin\User\Config\GFX.ini', 'Cemu\settings.xml', 'RPCS3\config\config.yml', 'Lichii\user\config\qt-config.ini'
$bk = "$R\Backup\vsync-test-$stamp"
foreach ($f in $files) { $s = "$emuRoot\$f"; if (Test-Path -LiteralPath $s) { $d = Join-Path $bk $f; New-Item -ItemType Directory -Force (Split-Path $d) | Out-Null; Copy-Item -LiteralPath $s $d } }
Say "settings copied to $bk"

$results = @(); $p = $null
try {
  Say "V-Sync $(if ($Off) { 'OFF' } else { 'ON' }) (Set-VSync from the guard)"; Set-VSync (-not $Off)
  # for the test only (put back at the end): the speed shown on screen, and RetroArch shows every frame while unlocked
  #   (its own setting skips frames then: the game still goes faster, but the frame count would not show it)
  Edit-Text "$emuRoot\RetroArch\retroarch.cfg" { param($t) [regex]::Replace($t, '(?m)^fastforward_frameskip\s*=[^\r\n]*', 'fastforward_frameskip = "false"') }
  Edit-Text "$emuRoot\DuckStation\settings.ini" { param($t) $t = Set-IniKey $t 'Display' 'ShowSpeed' 'true'; Set-IniKey $t 'Display' 'ShowFPS' 'true' }
  Edit-Text "$emuRoot\PCSX2\inis\PCSX2.ini" { param($t) $t = Set-IniKey $t 'EmuCore/GS' 'OsdShowSpeed' 'true'; Set-IniKey $t 'EmuCore/GS' 'OsdShowFPS' 'true' }
  Edit-Text "$emuRoot\Dolphin\User\Config\GFX.ini" { param($t) $t = Set-IniKey $t 'Settings' 'ShowSpeed' 'True'; Set-IniKey $t 'Settings' 'ShowFPS' 'True' }
  if ($Extra) { & $Extra }   # (more settings to try, put back at the end with the rest)
  foreach ($c in $cases) {
    $exe = "$emuRoot\$($c.exe)"; if (-not (Test-Path -LiteralPath $exe)) { Say "$($c.name): not on this PC"; continue }
    Say "---- $($c.name)"
    $p = Start-Process $exe -ArgumentList $c.args -WorkingDirectory (Split-Path $exe) -PassThru
    $wait = $(if ($c.boot) { $c.boot } else { $Boot }); Start-Sleep -Seconds $wait
    if ($p.HasExited) { Say "  closed by itself (exit $($p.ExitCode))"; $results += [pscustomobject]@{ Emulator = $c.name; Normal = 'closed'; Unlock = ''; Back = ''; Verdict = 'did not run' }; continue }
    $r = [ordered]@{ Emulator = $c.name }
    $m0 = Measure-Frames $p.Id; Shot "$($c.id)-1-normal" $p.Id; $r.Normal = "$($m0.fps) fps  sync $($m0.sync)  [$($m0.mode)]"; Say "  normal:  $($r.Normal)"
    if ($c.ff) {
      $fg = [VsT]::ForegroundPid(); if ($fg -ne $p.Id) { Say "  (in front: process $fg, not the emulator $($p.Id))"; $h = $p.MainWindowHandle; if ($h -ne 0) { [void][VsT]::SetForegroundWindow($h); Start-Sleep -Milliseconds 400 } }
      if ($c.hold) { [VsT]::Down($c.ff) } else { [VsT]::Tap($c.ff) }; Start-Sleep -Milliseconds 800
      $m1 = Measure-Frames $p.Id; Shot "$($c.id)-2-unlock" $p.Id; $r.Unlock = "$($m1.fps) fps  sync $($m1.sync)  [$($m1.mode)]"; Say "  unlock:  $($r.Unlock)"
      if ($c.hold) { [VsT]::Up($c.ff) } else { [VsT]::Tap($c.ff) }; Start-Sleep -Milliseconds 800
      $m2 = Measure-Frames $p.Id; Shot "$($c.id)-3-back" $p.Id; $r.Back = "$($m2.fps) fps  sync $($m2.sync)  [$($m2.mode)]"; Say "  back:    $($r.Back)"
      $r.Verdict = $(if ($m1.fps -ge [math]::Max(1, $m0.fps) * 1.5) { 'Frame Unlock speeds up' } else { 'NO speed-up' })
    } else { $r.Unlock = '(no Frame Unlock)'; $r.Back = ''; $r.Verdict = $(if ($m0.fps -gt 0) { 'runs' } else { 'no frames' }) }
    $results += [pscustomobject]$r
    try { Stop-Process -Id $p.Id -Force } catch {}; Start-Sleep -Seconds 3
    Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | ForEach-Object { try { $_.Kill() } catch {} }   # (only this emulator, which this test started)
  }
} finally {
  if ($p -and -not $p.HasExited) { try { Stop-Process -Id $p.Id -Force } catch {} }   # (stopped part way: the emulator this test started is closed too)
  if (-not $Keep) { foreach ($f in $files) { $s = Join-Path $bk $f; if (Test-Path -LiteralPath $s) { Copy-Item -LiteralPath $s "$emuRoot\$f" -Force } }; Say "settings put back from $bk" }
}
$t = $results | Format-Table -AutoSize -Wrap | Out-String -Width 250; Say "`n$t"
