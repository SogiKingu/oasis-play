<#
  أيقونة سطح المكتب:
   - "Oasis Play": يفتح شاشة الألعاب حقت Oasis Play (StartGames.exe).
   - (no "Oasis Play - Settings" any more: Settings open from the games screen, as one program; an old one is removed)
  وتشيل الأيقونات القديمة.
#>
param([switch]$IconsOnly)   # -IconsOnly: Settings' "The program's icon": the pictures changed where the icons are, none made again
$ErrorActionPreference = 'Stop'
$tools = $PSScriptRoot
$root = Split-Path $tools -Parent
$exe = Join-Path $tools 'GameLauncher\StartGames.exe'
$wsh = New-Object -ComObject WScript.Shell
$desk = [Environment]::GetFolderPath('Desktop')

function New-Icon($name, $key, $target, $arguments, $workdir, $icon, $desc) {
  $tmp = Join-Path $desk "icon-tmp-$key-$PID.lnk"   # ASCII temp name, then rename (WScript cannot save some names directly); this run's own
  $l = $wsh.CreateShortcut($tmp); $l.TargetPath = $target; $l.Arguments = $arguments; $l.WorkingDirectory = $workdir
  $l.IconLocation = $icon; $l.Description = $desc; $l.WindowStyle = 7; $l.Save()   # 7 = minimized: no console flash
  # replaced in one step, never deleted first: two runs at once (an update put in, then the next one seconds later: StartGames.exe starts
  # this without waiting) shared one temp name, and the second deleted the icon the first had just made, then had nothing to move: no icon
  $final = Join-Path $desk "$name.lnk"
  try { Move-Item -LiteralPath $tmp $final -Force -ErrorAction Stop } catch { Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue }
}
$icons = Join-Path $tools 'GameLauncher\icons'
$setup = Join-Path $tools 'Setup\Install.ps1'; $setupExe = Join-Path $tools 'Setup\Setup.exe'   # (Install.ps1: only to find old shortcuts that pointed to it)
# Windows remembers a picture by its file's name: after an update with new icons the desktop and the taskbar kept the old ones.
# So the icon is a copy named after what is in it (icons\shown\oasis-play-1a2b3c4d.ico): a new picture is a new name.
$shown = Join-Path $icons 'shown'; New-Item -ItemType Directory -Force $shown | Out-Null
function Get-ShownIcon([string]$n) {
  $src = Join-Path $icons "$n.ico"
  try { $f = Join-Path $shown "$n-$((Get-FileHash -LiteralPath $src -Algorithm MD5).Hash.Substring(0, 8).ToLower()).ico"; if (-not (Test-Path -LiteralPath $f)) { Copy-Item -LiteralPath $src $f }; $f } catch { $src }
}
# the night oasis or the day one: Tools\icon-look.txt (Settings, Look: auto | night | day); auto = the look picked in the setup and Settings
$il = 'auto'; try { $il = (Get-Content (Join-Path $tools 'icon-look.txt') -Raw -ErrorAction Stop).Trim() } catch {}
if ($il -notin 'night', 'day') { $il = 'night'; try { if ((Get-Content (Join-Path $env:LOCALAPPDATA 'EmuLauncher\setup-look.txt') -Raw -ErrorAction Stop).Trim() -eq 'day') { $il = 'day' } } catch {} }
$icoName = $(if ($il -eq 'day' -and (Test-Path -LiteralPath (Join-Path $icons 'oasis-play-day.ico'))) { 'oasis-play-day' } else { 'oasis-play' })
$icoPlay = Get-ShownIcon $icoName; $icoSet = $icoPlay   # (Settings: the same picture, as before)
if (-not $IconsOnly) {
New-Icon 'Oasis Play' 'play' $exe 'kiosk' (Split-Path $exe) "$icoPlay,0" 'Oasis Play: play'
# no "Oasis Play - Settings" any more: Settings are in Oasis Play itself (the games screen's Settings tab, as one program)

# old icons
foreach ($old in 'Oasis Play - Settings', 'Oasis Play - Admin', 'Oasis Play - Just Play', 'Emulator Games', 'Emulator Games - Just Play', 'Games', 'Party Mode', (-join [char[]](0x0627, 0x0644, 0x0623, 0x0644, 0x0639, 0x0627, 0x0628)), (-join [char[]](0x0628, 0x0627, 0x0631, 0x062A, 0x064A, 0x0020, 0x0645, 0x0648, 0x062F))) {
  Remove-Item -LiteralPath (Join-Path $desk "$old.lnk") -ErrorAction SilentlyContinue
}
}
# the same pictures where the player put Oasis Play: the taskbar, the Start menu, the desktop (-IconsOnly), and Windows' Installed apps
$pins = @("$env:APPDATA\Microsoft\Internet Explorer\Quick Launch\User Pinned", "$env:APPDATA\Microsoft\Windows\Start Menu\Programs", $(if ($IconsOnly) { $desk })) | Where-Object { Test-Path -LiteralPath $_ }
foreach ($f in @($pins | ForEach-Object { Get-ChildItem -LiteralPath $_ -Recurse -Filter '*.lnk' -ErrorAction SilentlyContinue })) {
  try {
    $s = $wsh.CreateShortcut($f.FullName)
    # an old "Oasis Play - Settings" pinned to the taskbar or the Start menu (PowerShell with Setup\Install.ps1, gone since 0.27): through
    # Setup.exe -Settings now, which opens the games with Settings shown
    if ($s.Arguments.IndexOf($setup, [StringComparison]::OrdinalIgnoreCase) -ge 0 -and (Test-Path -LiteralPath $setupExe)) { $s.TargetPath = $setupExe; $s.Arguments = '-Settings'; $s.WorkingDirectory = Split-Path $setupExe; $s.Save() }
    $want = if ($s.TargetPath -eq $exe) { "$icoPlay,0" } elseif ($s.TargetPath -eq $setupExe -or $s.Arguments.IndexOf($setup, [StringComparison]::OrdinalIgnoreCase) -ge 0) { "$icoSet,0" } else { '' }
    if ($want -and $s.IconLocation -ne $want) { $s.IconLocation = $want; $s.Save() }
  } catch {}
}
$uk = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\OasisPlay'
try { if ((Get-ItemProperty $uk -ErrorAction Stop).InstallLocation.TrimEnd('\') -eq $root.TrimEnd('\')) { Set-ItemProperty $uk DisplayIcon $icoPlay } } catch {}
# the copies of older pictures go: nothing points to them now
Get-ChildItem -LiteralPath $shown -Filter '*.ico' -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notin $icoPlay, $icoSet } | Remove-Item -Force -ErrorAction SilentlyContinue
# Windows draws its icons again now, not at the next sign-in
try { Add-Type -Namespace OasisShell -Name Icons -MemberDefinition '[System.Runtime.InteropServices.DllImport("shell32.dll")] public static extern void SHChangeNotify(int e, uint f, System.IntPtr a, System.IntPtr b);' -ErrorAction Stop; [OasisShell.Icons]::SHChangeNotify(0x08000000, 0, [IntPtr]::Zero, [IntPtr]::Zero) } catch {}
# Steam keeps its own copies of our pictures: the new ones, when Oasis Play is in its library (Steam stays open)
try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'add-to-steam.ps1') -Pictures | Out-Null } catch {}
'desktop icon: Oasis Play'
