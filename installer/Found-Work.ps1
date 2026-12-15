<#
  "Update and repair" (Found.ps1: the setup on a PC that already has Oasis Play), in its own process so the window stays free:
    Found-Work.ps1 -Root <the installed Oasis Play> -Top <this setup's folder (Setup.exe, payload, installer)> -Status <file>
  1. this setup's program files go in, like an update (Update-OasisPlay.ps1 -Install): payload\Tools -> Tools, installer -> Tools\Setup.
     The package's Tools has no user data (Make-Payload.ps1), so games, saves, players and every choice made in Settings stay as they are.
     Not when this setup is older than the installed Oasis Play: nothing goes back to an older version.
  2. the desktop icons and Windows' Installed apps entry
  3. the checks of Settings > "Check and fix" (repair.ps1), and what is missing put back (emulators, ES-DE, game lists)
  Progress: "English|Arabic" lines in the status file; the last one "FINISHED|<the version now>".
#>
param([string]$Root, [string]$Top, [string]$Status)
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'
function Say($en, $ar) { try { Add-Content -LiteralPath $Status -Value "$en|$ar" -Encoding UTF8 } catch {} }
$tools = Join-Path $Root 'Tools'; $gl = Join-Path $tools 'GameLauncher'
$logFile = Join-Path $gl 'updater\oasis-update.log'
function Log($m) { try { Add-Content -LiteralPath $logFile -Value "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $m" -Encoding UTF8 } catch {} }
$have = try { ([IO.File]::ReadAllText((Join-Path $tools 'oasis-version.txt'))).Trim() } catch { '' }
$new = try { ([IO.File]::ReadAllText((Join-Path $Top 'version.txt'))).Trim() } catch { '' }
$older = $false; try { if ($have -and $new -and [version]$new -lt [version]$have) { $older = $true } } catch {}
$copied = $false

# ---------- 1. the program files
if (-not $older) {
  Say "Copying Oasis Play's files" 'جاري نسخ ملفات Oasis Play'
  try {
    $r1 = robocopy (Join-Path $Top 'payload\Tools') $tools /E /R:2 /W:1 /NFL /NDL /NJH /NJS /NP; $c1 = $LASTEXITCODE
    $r2 = robocopy (Join-Path $Top 'installer') (Join-Path $tools 'Setup') /E /R:2 /W:1 /NFL /NDL /NJH /NJS /NP; $c2 = $LASTEXITCODE
    if ($c1 -ge 8 -or $c2 -ge 8) {
      @($r1) + @($r2) | Where-Object { $_ -match 'ERROR' } | Select-Object -First 5 | ForEach-Object { Log "   $($_.Trim())" }
      throw "a file could not be copied ($c1/$c2): is Oasis Play or a game still open?"
    }
    # (a zip from the browser: Windows marks its files as "from the internet", and PowerShell then asks before every script)
    Get-ChildItem $tools -Recurse -File -ErrorAction SilentlyContinue | Unblock-File -ErrorAction SilentlyContinue
    if ($new) {
      Set-Content (Join-Path $tools 'oasis-version.txt') $new
      if ($have -and $new -ne $have) { Set-Content (Join-Path $tools 'whats-new-show.txt') "$have|$new" }   # the games show what is new, once (Show-WhatsNew.ps1)
    }
    # a downloaded update that is not newer than this one: not put in place over it at the next start
    $stage = Join-Path $Root 'Updates\oasis-staged'; $sr = Join-Path $stage 'ready.txt'
    # (the games' own update keeps the package in Updates\oasis-play\<version>, oasis-staged only points to it: SelfUpdate.cs)
    if ($new -and (Test-Path $sr)) { try { $sv = (Get-Content $sr -Raw).Trim(); if ([version]$sv -le [version]$new) { Remove-Item $stage -Recurse -Force; Remove-Item (Join-Path $Root "Updates\oasis-play\$sv") -Recurse -Force -ErrorAction SilentlyContinue } } catch {} }
    $copied = $true; Log "Oasis Play $(if ($new) { $new } else { '(no version)' }) put in place by the setup (was $have)"
  }
  catch { Log "the setup's update and repair: $($_.Exception.Message)"; Say "Copying failed: $($_.Exception.Message)" "ما ضبط نسخ الملفات: $($_.Exception.Message)" }
}

# ---------- 2. the desktop icons and Installed apps
Say 'Making the desktop icons' 'جاري تجهيز أيقونات سطح المكتب'
try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'make-shortcuts.ps1') | Out-Null } catch {}
try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'uninstall.ps1') -Register -Root $Root | Out-Null } catch {}

# ---------- 3. Check and fix
Say 'Checking everything Oasis Play needs' 'جاري فحص كل شي يحتاجه Oasis Play'
$checks = @(); try { $checks = @(& { . (Join-Path $gl 'repair.ps1'); Get-RepairChecks $Root }) } catch { Log "the setup's check: $($_.Exception.Message)" }
# (the program's own files were just copied: not downloaded again)
$fix = @($checks | Where-Object { -not $_.ok -and $_.fix -and -not ($copied -and $_.id -eq 'program') } | ForEach-Object { $_.fix } | Select-Object -Unique)
if ($fix.Count) {
  Log "the setup's repair: $($fix -join ', ')"
  try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $gl 'repair.ps1') -Fix ($fix -join ',') -Status $Status | Out-Null } catch {}
}
$now = try { ([IO.File]::ReadAllText((Join-Path $tools 'oasis-version.txt'))).Trim() } catch { '' }
Say 'FINISHED' $now
