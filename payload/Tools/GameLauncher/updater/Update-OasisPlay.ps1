<#
  Oasis Play updates itself from its releases (github.com/SogiKingu/oasis-play):
  - background (after ES-DE opens, once a day): a newer release than this PC's (Tools\oasis-version.txt) -> downloaded and unpacked into <root>\Updates\oasis-staged
  - -Install (Start-Games, before anything else): the new tools go in: Tools (scripts, launcher, updaters) and Tools\Setup (the settings window).
    Saves, emulator and ES-DE settings, game lists and this PC's choices (installed.json, emu-settings.json, save-sync.json) are not touched;
    the settings guard puts the new settings in place when the games open.
  - -Repair (Settings > "Check and fix", repair.ps1): this PC's own version again from its release, put in place at once (missing or broken files).
  A PC without Tools\oasis-version.txt (not installed from a release, e.g. the PC Oasis Play is made on) is never updated.
#>
param([switch]$Install, [switch]$Force, [switch]$Repair, [switch]$NoNews)
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'
$here = $PSScriptRoot
$tools = Split-Path (Split-Path $here -Parent) -Parent
$root = Split-Path $tools -Parent
$verFile = Join-Path $tools 'oasis-version.txt'
$stage = Join-Path $root 'Updates\oasis-staged'
$repo = 'SogiKingu/oasis-play'
$logFile = Join-Path $here 'oasis-update.log'
function Log($m) { $l = "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $m"; Add-Content -LiteralPath $logFile -Value $l -Encoding UTF8; $l }
if (-not (Test-Path $verFile)) { return }
$have = (Get-Content $verFile -Raw).Trim()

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
if (-not $Repair) { try { $rel = Invoke-RestMethod "https://api.github.com/repos/$repo/releases/latest" -Headers @{ 'User-Agent' = 'oasis-play-updater' } -TimeoutSec 20 }
catch { Log "Oasis Play: no answer from GitHub: $($_.Exception.Message)"; return } }
$ver = $rel.tag_name.TrimStart('v')
if (-not $Repair) { try { if ([version]$ver -le [version]$have) { return } } catch { Log "Oasis Play: unreadable version '$ver' / '$have'"; return } }
if (-not $Repair -and (Test-Path (Join-Path $stage 'ready.txt')) -and (Get-Content (Join-Path $stage 'ready.txt') -Raw).Trim() -eq $ver) { return }
$asset = $rel.assets | Where-Object name -match '^OasisPlay-.*\.zip$' | Select-Object -First 1
if (-not $asset) { Log "Oasis Play ${ver}: release has no zip"; return }
try {
  if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
  New-Item -ItemType Directory -Force $stage | Out-Null
  $zip = Join-Path $stage 'oasis-play.zip'
  Invoke-WebRequest $asset.browser_download_url -OutFile $zip -UseBasicParsing -Headers @{ 'User-Agent' = 'oasis-play-updater' }
  $files = Join-Path $stage 'files'; Expand-Archive $zip -DestinationPath $files; Remove-Item $zip
  $top = Get-ChildItem $files -Recurse -Filter 'Setup.cmd' | Select-Object -First 1
  if (-not $top -or -not (Test-Path (Join-Path $top.DirectoryName 'payload\Tools'))) { throw 'the zip has no payload\Tools' }
  Set-Content (Join-Path $stage 'dir.txt') $top.DirectoryName
  Set-Content (Join-Path $stage 'ready.txt') $ver
  Log "Oasis Play $ver downloaded: goes in the next time the games open"
}
catch { Log "Oasis Play ${ver}: download failed: $($_.Exception.Message)"; Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
# a repair: in place now (the same version: no "What's new")
if ($Repair -and (Test-Path (Join-Path $stage 'ready.txt'))) { & $PSCommandPath -Install -NoNews; Log "Oasis Play $ver repaired" }
