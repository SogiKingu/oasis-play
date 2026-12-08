<#
  ES-DE with our changes, ready-made: GitHub (github.com/SogiKingu/es-de-arabic) builds every new ES-DE release with our
  patches and publishes it as a portable zip. No build tools on any PC.
  - background (after ES-DE opens, once a day): a newer release there than ours -> downloaded and unpacked into E:\Build\esde-staged
  - -Install (Start-Games, ES-DE closed): the staged program goes into E:\ES-DE; settings, game lists, themes and ROM folders are not touched
  The old program is kept in E:\Backup\esde-<version>. The settings guard puts our font back afterwards.
#>
param([switch]$Force, [switch]$Install)
$ErrorActionPreference = 'Continue'
$here = $PSScriptRoot
$root = Split-Path (Split-Path (Split-Path $here -Parent) -Parent) -Parent        # E:\
$stage = Join-Path $root 'Build\esde-staged'; $builtFile = Join-Path $root 'Build\esde-built.txt'; $assetFile = Join-Path $root 'Build\esde-asset.txt'   # asset: the zip's date, so a rebuild of the same version (new fixes) is picked up too
$esde = Join-Path $root 'ES-DE'
$repo = 'SogiKingu/es-de-arabic'
$logFile = Join-Path $here 'esde-update.log'
function Log($m) { $l = "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $m"; Add-Content -LiteralPath $logFile -Value $l -Encoding UTF8; $l }
$programParts = @('ES-DE.exe', 'resources', 'es-pdf-converter', 'licenses', 'LICENSE')   # + every .dll except SDL2.dll (ours stays)

# ---------- put a staged version in place (ES-DE must be closed) ----------
if ($Install) {
  $ready = Join-Path $stage 'ready.txt'
  if (-not (Test-Path $ready)) { return }
  if (Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $esde 'ES-DE.exe') }) { return }
  $tag = (Get-Content $ready -Raw).Trim(); $old = if (Test-Path $builtFile) { (Get-Content $builtFile -Raw).Trim() } else { 'old' }
  $bk = Join-Path $root "Backup\esde-$old"
  if (-not (Test-Path $bk)) {
    New-Item -ItemType Directory -Force $bk | Out-Null
    Copy-Item (Join-Path $esde '*.exe'), (Join-Path $esde '*.dll') $bk; Copy-Item (Join-Path $esde 'resources') $bk -Recurse
  }
  $from = (Get-Content (Join-Path $stage 'dir.txt') -Raw).Trim()
  foreach ($p in $programParts) { $s = Join-Path $from $p; if (Test-Path $s) { Copy-Item $s $esde -Recurse -Force } }
  Get-ChildItem $from -Filter *.dll | Where-Object Name -ne 'SDL2.dll' | Copy-Item -Destination $esde -Force
  Set-Content $builtFile $tag; $af = Join-Path $stage 'asset.txt'; if (Test-Path $af) { Copy-Item $af $assetFile -Force }; Remove-Item $stage -Recurse -Force
  Log "installed ES-DE $tag (old one kept in $bk)"
  return
}

# ---------- once a day: newer ready-made version? ----------
$stamp = Join-Path $here 'esde-checked.txt'
if (-not $Force -and (Test-Path $stamp) -and ((Get-Date) - (Get-Item $stamp).LastWriteTime).TotalHours -lt 20) { return }
Set-Content $stamp (Get-Date -Format s)
$built = if (Test-Path $builtFile) { (Get-Content $builtFile -Raw).Trim() } else { 'v0.0.0' }
try { $rel = Invoke-RestMethod "https://api.github.com/repos/$repo/releases/latest" -Headers @{ 'User-Agent' = 'emu-updater' } }
catch { Log "ES-DE: no answer from GitHub: $($_.Exception.Message)"; return }
$tag = $rel.tag_name
$asset = $rel.assets | Where-Object name -match 'arabic-portable\.zip$' | Select-Object -First 1
if (-not $asset) { Log "ES-DE ${tag}: release has no zip"; return }
$assetStamp = "$tag $($asset.updated_at)"; $haveAsset = if (Test-Path $assetFile) { (Get-Content $assetFile -Raw).Trim() } else { '' }
$newer = [version]$tag.TrimStart('v') -gt [version]$built.TrimStart('v'); $rebuilt = [version]$tag.TrimStart('v') -eq [version]$built.TrimStart('v') -and $haveAsset -ne $assetStamp
if (-not $Force -and -not $newer -and -not $rebuilt) { return }
if ((Test-Path (Join-Path $stage 'asset.txt')) -and (Get-Content (Join-Path $stage 'asset.txt') -Raw).Trim() -eq $assetStamp) { return }
try {
  if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
  New-Item -ItemType Directory -Force $stage | Out-Null
  $zip = Join-Path $stage 'es-de.zip'
  . (Join-Path $here 'web-file.ps1'); Get-WebFile $asset.browser_download_url $zip -Size ([long]$asset.size) -OnRetry { param($m) Log "ES-DE ${tag}: $m" | Out-Null }   # (goes on when the connection drops)
  Expand-Archive $zip -DestinationPath (Join-Path $stage 'files'); Remove-Item $zip
  $exe = Get-ChildItem (Join-Path $stage 'files') -Recurse -Filter 'ES-DE.exe' | Select-Object -First 1
  if (-not $exe) { throw 'ES-DE.exe not in the zip' }
  Set-Content (Join-Path $stage 'dir.txt') $exe.DirectoryName
  Set-Content (Join-Path $stage 'asset.txt') $assetStamp; Set-Content (Join-Path $stage 'ready.txt') $tag
  Log "ES-DE $tag downloaded: goes in the next time the games open"
}
catch { Log "ES-DE ${tag}: download failed: $($_.Exception.Message)"; if (Test-Path $stage) { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue } }