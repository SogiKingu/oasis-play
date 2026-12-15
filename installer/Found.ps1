<#
  The setup on a PC that already has Oasis Play (Install.ps1, without -Settings): its first page (FoundPage.ps1) says where it is and offers
  "Update and repair": this setup's program files go in, then everything is checked and what is missing comes back (Found-Work.ps1).
  Games, saves, players and every choice made in Settings stay as they are.
    Find-OasisInstall [-Root <folder>]   -> @{ root; ver } of the Oasis Play on this PC (Windows' Installed apps entry, else the desktop icon), or $null
    Get-OasisRunning <root>              -> what of it is open now
  Linux: the same in the Linux setup (linux/OasisPlay/SetupWindow.cs: an install found in the chosen folder).
#>
function global:Find-OasisInstall([string]$Root) {
  $roots = @()
  if ($Root) { $roots += $Root }
  else {
    try { $k = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\OasisPlay' -ErrorAction Stop; if ($k.InstallLocation) { $roots += [string]$k.InstallLocation } } catch {}
    try {   # (an install from before the Installed apps entry: its desktop icon, <root>\Tools\GameLauncher\StartGames.exe)
      $lnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Oasis Play.lnk'
      if (Test-Path -LiteralPath $lnk) { $t = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk).TargetPath; if ($t -like '*\Tools\GameLauncher\*') { $roots += Split-Path (Split-Path (Split-Path $t -Parent) -Parent) -Parent } }
    } catch {}
  }
  foreach ($r in $roots) {
    if (-not $r -or -not (Test-Path -LiteralPath (Join-Path $r 'Tools\GameLauncher\updater'))) { continue }
    $ver = try { ([IO.File]::ReadAllText((Join-Path $r 'Tools\oasis-version.txt'))).Trim() } catch { '' }
    return @{ root = $r.TrimEnd('\'); ver = $ver }
  }
  $null
}
# what of Oasis Play is open now (its files cannot be replaced while they run): ES-DE, the launcher, an emulator
function global:Get-OasisRunning([string]$Root) {
  $r = $Root.TrimEnd('\') + '\'
  @(Get-CimInstance Win32_Process -Property Name, ExecutablePath -ErrorAction SilentlyContinue | Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($r, [StringComparison]::OrdinalIgnoreCase) } | ForEach-Object { $_.Name -replace '\.exe$' } | Select-Object -Unique)
}
