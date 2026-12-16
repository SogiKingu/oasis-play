<#
  The setup on a PC that already has Oasis Play (oasis-play.exe setup: Setup/WinSetup.cs, Setup/SetupFound.cs): its first page says where it is and offers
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
    # every copy on this PC, not only the last one put in: a drive's top folder (E:\) or <drive>\OasisPlay, and the Start menu's icon
    #   (a PC with two copies got the last one updated, not the one with the games)
    try { $sm = Join-Path ([Environment]::GetFolderPath('Programs')) 'Oasis Play.lnk'; if (Test-Path -LiteralPath $sm) { $t = (New-Object -ComObject WScript.Shell).CreateShortcut($sm).TargetPath; if ($t -like '*\Tools\GameLauncher\*') { $roots += Split-Path (Split-Path (Split-Path $t -Parent) -Parent) -Parent } } } catch {}
    try { foreach ($d in [IO.DriveInfo]::GetDrives()) { if ($d.DriveType -in 'Fixed', 'Removable' -and $d.IsReady) { $roots += $d.RootDirectory.FullName; $roots += Join-Path $d.RootDirectory.FullName 'OasisPlay'; $roots += Join-Path $d.RootDirectory.FullName 'Emulation' } } } catch {}   # (<drive>\Emulation: the folder the setup suggests; a copy there with no icon left was not found, and a new install went over it)
  }
  $all = @(); $seen = @{}
  foreach ($r in $roots) {
    if (-not $r -or -not (Test-Path -LiteralPath (Join-Path $r 'Tools\GameLauncher\updater'))) { continue }
    $k = $r.TrimEnd('\').ToLowerInvariant(); if ($seen[$k]) { continue }; $seen[$k] = 1
    $ver = try { ([IO.File]::ReadAllText((Join-Path $r 'Tools\oasis-version.txt'))).Trim() } catch { '' }
    if (-not $ver) { try { foreach ($l in [IO.File]::ReadLines((Join-Path $r 'Tools\GameLauncher\whats-new.md'))) { if ($l -match '^##\s*\[?v?(\d+\.\d+(\.\d+)?)') { $ver = $Matches[1]; break } } } catch {} }   # (a copy not from a release zip: its notes' newest version)
    # how many games (the game lists: quick), to tell the copies apart
    $n = 0; try { foreach ($gl in Get-ChildItem -LiteralPath (Join-Path $r 'ES-DE\ES-DE\gamelists') -Filter gamelist.xml -Recurse -File -ErrorAction Stop) { $n += ([regex]::Matches([IO.File]::ReadAllText($gl.FullName), '<game[ >]')).Count } } catch {}
    $all += @{ root = $r.TrimEnd('\'); ver = $ver; games = $n }
  }
  if (-not $all.Count) { return $null }
  $f = $all[0].Clone(); $f.all = $all; $f
}
# what of Oasis Play is open now (its files cannot be replaced while they run): ES-DE, the launcher, an emulator
function global:Get-OasisRunning([string]$Root) {
  # only Oasis Play's own folders: on a drive's top folder (E:\) everything else on that drive is not ours (another program, a build tool)
  $rs = @('Tools', 'Emulators', 'ES-DE') | ForEach-Object { (Join-Path $Root.TrimEnd('\') $_) + '\' }
  @(Get-CimInstance Win32_Process -Property Name, ExecutablePath -ErrorAction SilentlyContinue | Where-Object { $p = $_.ExecutablePath; $p -and @($rs | Where-Object { $p.StartsWith($_, [StringComparison]::OrdinalIgnoreCase) }).Count } | ForEach-Object { $_.Name -replace '\.exe$' } | Select-Object -Unique)
}
