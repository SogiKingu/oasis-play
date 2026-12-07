<#
  The saves' copy after each game (Launch.ps1, -Since: when the game started) and when the games open (Start-Games.ps1), quiet and in the background,
  as Tools\save-sync.json says:
    OneDrive / GoogleDrive / Dropbox  the changed saves go up to the cloud through rclone (Tools\cloud-sync.ps1)
    Folder  new and changed save files are copied to <folder>\EmuSaves\<name> (a server or network folder, e.g. Unraid)
  Never deletes there. Quiet if the cloud or the folder cannot be reached.
#>
param([string]$Since)
$ErrorActionPreference = 'Continue'
$tools = $PSScriptRoot; $root = Split-Path $tools -Parent
$cfgFile = Join-Path $tools 'save-sync.json'
if (-not (Test-Path $cfgFile)) { return }
$c = Get-Content $cfgFile -Raw | ConvertFrom-Json
if ($c.provider -in 'OneDrive', 'GoogleDrive', 'Dropbox') { $a = @{ Action = 'Upload'; Kind = $c.provider }; if ($Since) { $a.Since = $Since }; & (Join-Path $tools 'cloud-sync.ps1') @a; return }
if ($c.provider -ne 'Folder' -or -not $c.folder -or -not (Test-Path $c.folder)) { return }
. (Join-Path $tools 'save-folders.ps1')
. (Join-Path $tools 'save-conflicts.ps1')   # a save changed here and in the backup folder (another PC): the one replaced is kept
$dest = Join-Path $c.folder 'EmuSaves'
$n = 0
foreach ($rel in $map.Keys) {
  $src = Join-Path $root $rel; if (-not (Test-Path $src)) { continue }
  if ((Sync-SaveFolder $rel (Join-Path $dest $map[$rel]) $false) -lt 8) { $n++ }
}
Add-Content -LiteralPath (Join-Path $tools 'save-sync-log.txt') "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  save backup: $n folders -> $dest" -Encoding UTF8