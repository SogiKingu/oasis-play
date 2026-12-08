<#
  Saves and save states, kept in one place for every PC. The choice is in Tools\save-sync.json (the setup writes it):
    OneDrive / GoogleDrive / Dropbox
                 through rclone (Tools\cloud-sync.ps1), the same as Linux: the saves stay real folders on this PC;
                 the newer ones come down when the games open, the changed ones go up after each game. Cloud folder: EmuSaves\<name>.
    Folder       a server or network folder (e.g. Unraid \\tower\backup): a BACKUP copy, made after each game
                 (Tools\save-backup.ps1); the saves stay on this PC. At setup, saves already in that folder are copied in.
    None         nothing.
  Use: powershell -ExecutionPolicy Bypass -File setup-save-sync.ps1 [-Provider OneDrive|GoogleDrive|Dropbox|Folder|None] [-Folder <path>]
  - Runs at setup and each time the games open (-Quiet). Emulators and ES-DE must be closed.
  - The old way (before 0.10): save folders were links (junctions) into the OneDrive / Google Drive app's folder. Once this PC is signed in
    through rclone (or another choice is made), each link is taken away (the link only) and its saves are copied back into a real folder;
    the app's folder is left as it is. Not signed in yet: the links stay and keep working.
  Warning: never delete a linked folder with PowerShell (Remove-Item -Recurse): it deletes what is inside the link. "cmd /c rmdir" removes the link only.
#>
param([switch]$Quiet, [ValidateSet('', 'OneDrive', 'GoogleDrive', 'Dropbox', 'Folder', 'None')][string]$Provider = '', [string]$Folder = '')
$ErrorActionPreference = 'Stop'
$tools = $PSScriptRoot
$root = Split-Path $tools -Parent
$log = Join-Path $tools 'save-sync-log.txt'
function Say($m) { Add-Content -LiteralPath $log "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $m" -Encoding UTF8; if (-not $Quiet) { Write-Host $m } }

# the choice: given now (setup) or saved before; this PC's old OneDrive setup counts as OneDrive
$cfgFile = Join-Path $tools 'save-sync.json'; $given = [bool]$Provider
if ($Provider) { [IO.File]::WriteAllText($cfgFile, (@{ provider = $Provider; folder = $Folder } | ConvertTo-Json), (New-Object Text.UTF8Encoding $false)) }
elseif (Test-Path $cfgFile) { $c = Get-Content $cfgFile -Raw | ConvertFrom-Json; $Provider = $c.provider; $Folder = $c.folder }
elseif ($env:OneDrive -and (Test-Path (Join-Path $env:OneDrive 'EmuSaves'))) { $Provider = 'OneDrive' }
else { $Provider = 'None' }

. (Join-Path $tools 'save-folders.ps1')   # $map: save folders
$cloudKinds = 'OneDrive', 'GoogleDrive', 'Dropbox'
$signedIn = $false
if ($Provider -in $cloudKinds) { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'cloud-sync.ps1') -Action SignedIn -Kind $Provider | Out-Null; $signedIn = ($LASTEXITCODE -eq 0) }

# the old links: back to real folders, unless the cloud choice is not signed in yet (then they keep working as before)
$links = @($map.Keys | Where-Object { $it = Get-Item -LiteralPath (Join-Path $root $_) -Force -ErrorAction SilentlyContinue; $it -and ($it.Attributes -band [IO.FileAttributes]::ReparsePoint) })
$needClosed = $links.Count -and ($Provider -notin $cloudKinds -or $signedIn)
if ($needClosed -or $Provider -eq 'Folder') {
  $running = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($root, 'OrdinalIgnoreCase') }
  if ($running) { Say "close these first: $(($running.Name | Select-Object -Unique) -join ', ')"; exit 1 }
}
if ($needClosed) {
  $backup = Join-Path $root "Backup\before-sync\$env:COMPUTERNAME-$(Get-Date -Format 'yyyyMMdd-HHmmss')"; $n = 0
  foreach ($rel in $links) {
    $local = Join-Path $root $rel; $target = @((Get-Item -LiteralPath $local -Force).Target)[0]
    if (-not $target -or -not (Test-Path -LiteralPath $target)) { Say "WARNING: $rel links to '$target', which is not there: left as is"; continue }
    & cmd /c rmdir "$local"   # the link only, never what is inside
    if (Test-Path -LiteralPath $local) { Say "ERROR: could not remove the link $rel"; continue }
    New-Item -ItemType Directory -Force $local | Out-Null
    & robocopy $target $local /E /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null   # (the file times stay: newer wins later)
    if ($LASTEXITCODE -ge 8) {
      $code = $LASTEXITCODE; $bk = Join-Path $backup "$rel-partial"; New-Item -ItemType Directory -Force (Split-Path $bk) | Out-Null; Move-Item -LiteralPath $local $bk
      & cmd /c mklink /J "$local" "$target" | Out-Null; Say "ERROR copying $rel back (robocopy $code): the link is back as it was"; continue
    }
    Say "unlinked: $rel (its saves copied from $target; that folder stays as it is)"; $n++
  }
  Say "old links: $n of $($links.Count) back to real folders"
}
elseif ($links.Count) { Say "save sync: $Provider is not signed in on this PC yet (Settings > Saves): the $($links.Count) old links stay as they are" }

switch ($Provider) {
  'None' { Say 'save sync: off' }
  'Folder' {
    if (-not $Folder -or -not (Test-Path $Folder)) { Say "backup folder not reachable: $Folder"; exit 2 }
    $cloud = Join-Path $Folder 'EmuSaves'; New-Item -ItemType Directory -Force $cloud | Out-Null; $n = 0
    . (Join-Path $tools 'save-conflicts.ps1')   # a save changed here and in the backup folder (another PC): the one replaced is kept
    foreach ($rel in $map.Keys) { $src = Join-Path $cloud $map[$rel]; if (Test-Path $src) { [void](Sync-SaveFolder $rel $src $true); $n++ } }
    Say "save backup: $n folders brought in from $cloud; a copy goes there after each game"
  }
  default {
    if (-not $signedIn) { Say "save sync: $Provider is not signed in on this PC: skipped"; exit 2 }
    # the newer saves from the cloud (another PC played); at setup or after the old links also what this PC has that the cloud does not (the first PC).
    # This PC's first sync with this cloud (a new PC): cloud-sync.ps1 runs FirstSync instead (the cloud's saves win, this PC's are kept aside)
    $fsFile = Join-Path $tools 'cloud-first-sync.txt'; $first = -not ((Test-Path -LiteralPath $fsFile) -and (@(Get-Content -LiteralPath $fsFile) -contains $Provider)); $t0 = Get-Date
    Say $(if ($first) { "first sync with ${Provider}: bringing every save it has (the first time takes a while)" } else { "bringing the newer saves from $Provider" })
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'cloud-sync.ps1') -Action BringIn -Kind $Provider | Out-Null
    $fr = Join-Path $tools 'cloud-first-sync-result.json'; $didFirst = $first -and (Test-Path -LiteralPath $fr) -and (Get-Item -LiteralPath $fr).LastWriteTime -ge $t0
    if ($didFirst) { $f = Get-Content -LiteralPath $fr -Raw | ConvertFrom-Json; Say "first sync with ${Provider}: $($f.down) save files down, $($f.kept) of this PC's kept aside, $($f.up) went up" }
    elseif ($needClosed -or $given) { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'cloud-sync.ps1') -Action Upload -Kind $Provider | Out-Null }
    Say "save sync: $Provider through rclone"
  }
}
