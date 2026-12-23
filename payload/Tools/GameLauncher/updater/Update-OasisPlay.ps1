<#
  Oasis Play updates itself from its releases (github.com/SogiKingu/oasis-play):
  - background (once a day): a newer release than this PC's (Tools\oasis-version.txt) -> downloaded and unpacked into <root>\Updates\oasis-staged
    (the games window does this itself now, linux\OasisPlay\Setup\SelfUpdate.cs; this script stays for Settings > "Check and fix" and older callers)
  - -Install: the new tools go in: Tools (scripts, launcher, updaters) and Tools\Setup (the setup's steps, Setup.exe).
    Saves, emulator settings, game lists and this PC's choices (installed.json, emu-settings.json, save-sync.json) are not touched;
    the settings guard puts the new settings in place when the games open.
  - -Repair (Settings > "Check and fix", repair.ps1): this PC's own version again from its release, put in place at once (missing or broken files).
  - -Now (Settings > "Check for an update"): the same check at once; what happened goes into oasis-now.txt for the window.
  - -InstallNow -After <pid> (Settings > "Install it now"): once Settings (that pid) is closed, the downloaded version goes in,
    "What's new" shows, and the games open again (Start-Games.ps1, as the desktop icon) with Settings shown on Updates.
    -FromLibrary: Settings were a page of the games window (oasis-play.exe, that pid).
  A PC without Tools\oasis-version.txt (not installed from a release, e.g. the PC Oasis Play is made on) is never updated, and neither
  is a developer's copy (Tools\oasis-dev.txt: fed new builds by hand; GitHub is never asked).
#>
param([switch]$Install, [switch]$Force, [switch]$Repair, [switch]$NoNews, [switch]$Now, [switch]$InstallNow, [int]$After, [switch]$FromGames, [switch]$FromLibrary)
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'
$here = $PSScriptRoot
$tools = Split-Path (Split-Path $here -Parent) -Parent
$root = Split-Path $tools -Parent
$verFile = Join-Path $tools 'oasis-version.txt'
$stage = Join-Path $root 'Updates\oasis-staged'
$repo = 'SogiKingu/oasis-play'
$logFile = Join-Path $here 'oasis-update.log'
function Log($m) { $l = "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $m"; Add-Content -LiteralPath $logFile -Value $l -Encoding UTF8; $l }
# -Now: "<state>|<version>" for Settings (looking, downloading|0.19, ready|0.19, newest|0.18.2, offline, failed|0.19)
$nowFile = Join-Path $here 'oasis-now.txt'
function Now($s) { if ($Now) { try { [IO.File]::WriteAllText($nowFile, $s) } catch {} } }
if (-not (Test-Path $verFile)) { Now 'failed|'; return }
$have = (Get-Content $verFile -Raw).Trim()
if (Test-Path (Join-Path $tools 'oasis-dev.txt')) { Now "newest|$have"; return }
if ($Now) { $Force = [switch]$true }

# ---------- Settings > "Install it now": Settings closed first (its files are replaced), then "What's new", then Settings again ----------
if ($InstallNow) {
  if ($After) { try { Wait-Process -Id $After -Timeout 60 -ErrorAction Stop } catch {} }
  if ($FromLibrary) {   # (the games' own start, if it is still finishing: its files are replaced next)
    try { foreach ($sp in @(Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" -ErrorAction Stop | Where-Object { $_.ProcessId -ne $PID -and [string]$_.CommandLine -match 'Start-Games\.ps1' })) { Wait-Process -Id $sp.ProcessId -Timeout 60 -ErrorAction SilentlyContinue } } catch {}
  }
  & powershell -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Install
  try { & powershell -NoProfile -ExecutionPolicy Bypass -STA -File (Join-Path $here 'Show-WhatsNew.ps1') | Out-Null } catch {}
  # the same person who was in Settings: not asked for the code again (the games window reads this, like after a language switch)
  try { [IO.File]::WriteAllText((Join-Path $env:TEMP 'oasis-settings-unlocked.txt'), (Get-Date).ToString('o')) } catch {}
  # the games again, as the desktop icon opens them, with Settings shown on Updates (Library/LibrarySettings.cs); Settings are a page
  # of the games window, also after Settings opened on their own (oasis-play.exe settings; -FromGames: no difference any more)
  Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $here 'Start-Games.ps1')`"", '-Settings', 'updates') -WindowStyle Hidden
  return
}

# ---------- put a downloaded version in place ----------
if ($Install) {
  $ready = Join-Path $stage 'ready.txt'
  if (-not (Test-Path $ready)) { return }
  $ver = (Get-Content $ready -Raw).Trim(); $keep = $false
  try {
    $src = (Get-Content (Join-Path $stage 'dir.txt') -Raw).Trim()
    # program files only: the package's Tools has no user data (Make-Payload.ps1), so everything in it can be replaced
    # (both copies always run, so the tools and the settings window never stay one new and one old; a file in use is named in the log)
    $r1 = robocopy (Join-Path $src 'payload\Tools') $tools /E /R:2 /W:1 /NFL /NDL /NJH /NJS /NP; $c1 = $LASTEXITCODE
    $setup = Join-Path $tools 'Setup'
    $r2 = robocopy (Join-Path $src 'installer') $setup /E /R:2 /W:1 /NFL /NDL /NJH /NJS /NP; $c2 = $LASTEXITCODE
    if ($c1 -ge 8 -or $c2 -ge 8) {
      @($r1) + @($r2) | Where-Object { $_ -match 'ERROR' } | Select-Object -First 5 | ForEach-Object { Log "   $($_.Trim())" | Out-Null }
      $keep = $true; throw "copying the $(if ($c1 -ge 8) { 'tools' } else { 'settings window' }) failed ($c1/$c2): tried again at the next start"
    }
    Set-Content $verFile $ver
    if (-not $NoNews) { Set-Content (Join-Path $tools 'whats-new-show.txt') "$have|$ver" }   # Start-Games shows what is new, once (Show-WhatsNew.ps1); not after a repair
    try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'make-shortcuts.ps1') | Out-Null } catch {}
    Log "Oasis Play $ver installed (was $have)"
  }
  catch { Log "Oasis Play ${ver}: install failed: $($_.Exception.Message)" }
  # a file in use: the downloaded version stays and goes in at the next start (deleted, it came down again only a day later)
  if (-not $keep) { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
  return
}

# ---------- once a day: a newer release? (-Repair: this same version) ----------
$stamp = Join-Path $here 'oasis-checked.txt'
if ($Repair) { $zn = $(try { if ([version]$have -ge [version]'0.15') { "OasisPlay-Windows-$have.zip" } else { "OasisPlay-$have.zip" } } catch { "OasisPlay-$have.zip" })   # (from 0.15 the file says "Windows")
  $rel = [pscustomobject]@{ tag_name = "v$have"; assets = @([pscustomobject]@{ name = $zn; browser_download_url = "https://github.com/$repo/releases/download/v$have/$zn" }) } }   # (its own release's file: no need to ask GitHub's API)
elseif (-not $Force -and (Test-Path $stamp) -and ((Get-Date) - (Get-Item $stamp).LastWriteTime).TotalHours -lt 20) { return }
if (-not $Repair) { Set-Content $stamp (Get-Date -Format s) }
# (a test: $env:OASIS_UPDATE_TAG = 'v0.19' takes that release, also while it is still a pre-release nobody else gets: release.yml)
$relUrl = if ($env:OASIS_UPDATE_TAG -match '^v[\d.]+$') { "https://api.github.com/repos/$repo/releases/tags/$($env:OASIS_UPDATE_TAG)" } else { "https://api.github.com/repos/$repo/releases/latest" }
Now 'looking'
if (-not $Repair) { try { $rel = Invoke-RestMethod $relUrl -Headers @{ 'User-Agent' = 'oasis-play-updater' } -TimeoutSec 20 }
catch { Log "Oasis Play: no answer from GitHub: $($_.Exception.Message)"; Now 'offline'; return } }
$ver = $rel.tag_name.TrimStart('v')
if (-not $Repair) { try { if ([version]$ver -le [version]$have) { Now "newest|$have"; return } } catch { Log "Oasis Play: unreadable version '$ver' / '$have'"; Now "failed|$ver"; return } }
if (-not $Repair -and (Test-Path (Join-Path $stage 'ready.txt')) -and (Get-Content (Join-Path $stage 'ready.txt') -Raw).Trim() -eq $ver) { Now "ready|$ver"; return }
$asset = @($rel.assets | Where-Object name -match '^OasisPlay-Windows-.*\.zip$') + @($rel.assets | Where-Object name -match '^OasisPlay-.*\.zip$') | Select-Object -First 1   # (the full package by name: 0.28.0 and 0.29.0 also carry OasisPlay-Update-<ver>.zip, without Setup.exe)
if (-not $asset) { Log "Oasis Play ${ver}: release has no zip"; Now "failed|$ver"; return }
Now "downloading|$ver"
try {
  if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
  New-Item -ItemType Directory -Force $stage | Out-Null
  $zip = Join-Path $stage 'oasis-play.zip'
  . (Join-Path $here 'web-file.ps1')   # (goes on when the connection drops)
  Get-WebFile $asset.browser_download_url $zip -Headers @{ 'User-Agent' = 'oasis-play-updater' } -Size ([long]$asset.size) -OnRetry { param($m) Log "Oasis Play ${ver}: $m" | Out-Null }
  $files = Join-Path $stage 'files'; Expand-Archive $zip -DestinationPath $files; Remove-Item $zip
  $top = Get-ChildItem $files -Recurse -Filter 'Setup.cmd' | Select-Object -First 1
  if (-not $top -or -not (Test-Path (Join-Path $top.DirectoryName 'payload\Tools'))) { throw 'the zip has no payload\Tools' }
  Set-Content (Join-Path $stage 'dir.txt') $top.DirectoryName
  Set-Content (Join-Path $stage 'ready.txt') $ver
  Log "Oasis Play $ver downloaded: goes in the next time the games open"; Now "ready|$ver"
}
catch { Log "Oasis Play ${ver}: download failed: $($_.Exception.Message)"; Now "failed|$ver"; Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
# a repair: in place now (the same version: no "What's new")
if ($Repair -and (Test-Path (Join-Path $stage 'ready.txt'))) { & $PSCommandPath -Install -NoNews; Log "Oasis Play $ver repaired" }
