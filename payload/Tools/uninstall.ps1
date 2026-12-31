<#
  Removes Oasis Play from this PC: Settings' "Remove Oasis Play" button, or Windows' Installed apps (the entry -Register writes).
  The window asks first:
    - Remove the program only (recommended): a backup of every player's saves goes into the install folder first
      (Settings > Saves and backup > Backup can bring it back); the games, BIOS, players' saves and updates stay.
    - Remove everything: the program and the games, BIOS and saves inside the install folder. A games folder of your own
      outside it is never touched (the links to it are), and these go to the Recycle Bin.
  The program's own files (emulators, ES-DE, Tools) are deleted, not recycled: they come back with the setup.
  Also removed: the desktop icons, the Steam library entry, %LOCALAPPDATA%\EmuLauncher, the firewall rule for playing online at home
  (Windows asks for permission), and the Installed apps entry.
  It runs from a copy in %TEMP% (it deletes its own folder).
    uninstall.ps1 [-Root <folder>]          the window
    uninstall.ps1 -Register [-Root <folder>] the entry in Windows' Installed apps (the setup and the settings guard keep it right)
    uninstall.ps1 -Root <folder> -Choice keep|all -Yes [-Log <file>]   no window (tests)
#>
param([string]$Root, [switch]$Register, [switch]$Relaunched, [ValidateSet('', 'keep', 'all')][string]$Choice = '', [switch]$Yes, [string]$Log, [switch]$SkipPcWide, [string]$Shot)
# (-SkipPcWide, tests on a PC that has Oasis Play for real: %LOCALAPPDATA%\EmuLauncher and the firewall rule are left alone; -Shot <file.png> -Relaunched: a picture of the window, then it closes)
$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path $PSScriptRoot -Parent }
$Root = $Root.TrimEnd('\'); if ($Root -match '^[A-Za-z]:$') { $Root += '\' }
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\OasisPlay'

# ---------- Windows' Installed apps: "Oasis Play", its icon and version, and how to remove it
if ($Register) {
  $ver = try { ([IO.File]::ReadAllText((Join-Path $Root 'Tools\oasis-version.txt'))).Trim() } catch { '' }
  $cmd = "`"$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe`" -NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File `"$(Join-Path $Root 'Tools\uninstall.ps1')`""
  New-Item -Path $key -Force | Out-Null
  $vals = [ordered]@{ DisplayName = 'Oasis Play'; DisplayVersion = $ver; Publisher = 'Oasis Play'; InstallLocation = $Root
    DisplayIcon = (Join-Path $Root 'Tools\GameLauncher\icons\oasis-play.ico'); UninstallString = $cmd; QuietUninstallString = $cmd
    URLInfoAbout = 'https://github.com/SogiKingu/oasis-play' }
  foreach ($k in $vals.Keys) { Set-ItemProperty -Path $key -Name $k -Value $vals[$k] }
  foreach ($k in 'NoModify', 'NoRepair') { Set-ItemProperty -Path $key -Name $k -Value 1 -Type DWord }
  return
}

# ---------- run from a copy: this folder is about to go
if (-not $Relaunched) {
  $tmp = Join-Path $env:TEMP 'oasis-play-uninstall'; New-Item -ItemType Directory -Force $tmp | Out-Null
  Copy-Item $PSCommandPath (Join-Path $tmp 'uninstall.ps1') -Force
  $fonts = Join-Path $Root 'Tools\GameLauncher\fonts'; if (Test-Path $fonts) { Copy-Item $fonts (Join-Path $tmp 'fonts') -Recurse -Force }
  $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $tmp 'uninstall.ps1')`"", '-Root', "`"$($Root.TrimEnd('\'))`"", '-Relaunched')   # (D:\ as D: : a \ before the quote would swallow it)
  if ($Choice) { $a += '-Choice', $Choice }; if ($Yes) { $a += '-Yes' }; if ($Log) { $a += '-Log', "`"$Log`"" }; if ($SkipPcWide) { $a += '-SkipPcWide' }
  $p = Start-Process powershell -ArgumentList $a -PassThru; if ($Yes) { $p.WaitForExit() }
  return
}

$global:OasisLang = try { if (([IO.File]::ReadAllText((Join-Path $Root 'Tools\language.txt'))).Trim() -eq 'en') { 'en' } else { 'ar' } } catch { 'ar' }
function L($ar, $en) { if ($global:OasisLang -eq 'en') { $en } else { $ar } }
function Note($s) { if ($Log) { Add-Content -Path $Log -Value $s -Encoding UTF8 } }

# a folder removed for good, its links (junctions, symbolic links) only unlinked: what they point to is never touched
# (Emulators\Flycast\data is a link into BIOS, Games may hold links to the person's own game folders)
# (a file in use is skipped and named at the end: the rest still goes)
$script:failed = New-Object System.Collections.Generic.List[string]
$script:keep = @()   # folders Remove-Tree leaves where they are (the person's own, inside the emulators' folders), and their parents
function Remove-Tree([string]$p) {
  try {
    $i = Get-Item -LiteralPath $p -Force -ErrorAction SilentlyContinue; if (-not $i) { return }
    if ($i.Attributes -band [IO.FileAttributes]::ReparsePoint) { if ($i.PSIsContainer) { [IO.Directory]::Delete($p, $false) } else { [IO.File]::Delete($p) }; return }
    if ($script:keep -contains $p.TrimEnd('\')) { return }
    if (-not $i.PSIsContainer) { $i.Attributes = 'Normal'; [IO.File]::Delete($p); return }
    $holds = @($script:keep | Where-Object { $_.StartsWith($p.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase) }).Count
    foreach ($c in @([IO.Directory]::EnumerateFileSystemEntries($p))) { Remove-Tree $c }
    if ($holds) { return }   # (a kept folder is inside: this one stays too)
    [IO.Directory]::Delete($p, $false)
  } catch { if ($script:failed.Count -lt 50) { $script:failed.Add($p) }; Note "could not remove: $p ($($_.Exception.Message))" }
}
# the person's own files to the Recycle Bin: first every link inside is unlinked (the Recycle Bin must not take what they point to)
function Unlink-Inside([string]$p) {
  foreach ($c in [IO.Directory]::EnumerateDirectories($p)) {
    $i = Get-Item -LiteralPath $c -Force
    if ($i.Attributes -band [IO.FileAttributes]::ReparsePoint) { [IO.Directory]::Delete($c, $false) } else { Unlink-Inside $c }
  }
}
Add-Type -AssemblyName Microsoft.VisualBasic
function Recycle([string]$p) {
  $i = Get-Item -LiteralPath $p -Force -ErrorAction SilentlyContinue; if (-not $i) { return }
  if ($i.Attributes -band [IO.FileAttributes]::ReparsePoint) { [IO.Directory]::Delete($p, $false); return }   # (Games as a link: only the link)
  if ($i.PSIsContainer) { Unlink-Inside $p; [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory($p, 'OnlyErrorDialogs', 'SendToRecycleBin') }
  else { [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteFile($p, 'OnlyErrorDialogs', 'SendToRecycleBin') }
}

# ---------- the work (both choices)
function Start-Removal([string]$how, [scriptblock]$say) {
  # ES-DE or a game still open: nothing is removed
  # (only the program's own folders: installed at the top of a drive (E:\), Steam or anything else from that drive is not ours)
  $mine = @('Emulators', 'ES-DE', 'Tools') | ForEach-Object { (Join-Path $Root $_) + '\' }
  $open = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $pp = try { $_.Path } catch { $null }; $pp -and @($mine | Where-Object { $pp.StartsWith($_, [StringComparison]::OrdinalIgnoreCase) }).Count -and $_.Id -ne $PID })
  if ($open.Count) { throw (L "اقفل Oasis Play والألعاب أول ($(($open | ForEach-Object Name | Sort-Object -Unique) -join '، '))، وبعدها جرّب مرة ثانية." "Close Oasis Play and the games first ($(($open | ForEach-Object Name | Sort-Object -Unique) -join ', ')), then try again.") }
  $kept = ''
  if ($how -eq 'keep') {
    & $say (L 'نسخة احتياطية من ملفات الحفظ…' 'A backup of the saves…')
    $zip = Join-Path $Root ("Oasis Play - saves $(Get-Date -Format 'yyyy-MM-dd HH-mm').zip")
    $bk = Join-Path $Root 'Tools\GameLauncher\backup.ps1'
    if (Test-Path $bk) {
      & powershell -NoProfile -ExecutionPolicy Bypass -File $bk -Make $zip | Out-Null
      if (-not (Test-Path -LiteralPath $zip)) { throw (L 'ما قدرت أسوي النسخة الاحتياطية لملفات الحفظ، فما حذفت شي.' 'The backup of the saves could not be made, so nothing was removed.') }
      $kept = $zip; Note "backup: $zip"
    }
  }
  # Steam: the library entry (only when there is one: removing it closes Steam for a moment)
  $steam = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
  $start = Join-Path $Root 'Tools\GameLauncher\StartGames.exe'
  if ($steam -and (Test-Path (Join-Path $Root 'Tools\add-to-steam.ps1')) -and @(Get-ChildItem (Join-Path $steam 'userdata\*\config\shortcuts.vdf') -ErrorAction SilentlyContinue | Where-Object { [IO.File]::ReadAllText($_.FullName).IndexOf($start, [StringComparison]::OrdinalIgnoreCase) -ge 0 }).Count) {   # (this folder's entry: another Oasis Play on this PC keeps its own)
    & $say (L 'أشيله من Steam…' 'Removing it from Steam…')
    try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $Root 'Tools\add-to-steam.ps1') -Remove | ForEach-Object { Note "steam: $_" } } catch { Note "steam: $_" }
  }
  # the desktop icons this install made (their target in this folder)
  & $say (L 'الأيقونات…' 'The icons…')
  $wsh = New-Object -ComObject WScript.Shell
  foreach ($desk in @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('CommonDesktopDirectory'))) {
    foreach ($n in 'Oasis Play', 'Oasis Play - Settings') {
      $l = Join-Path $desk "$n.lnk"; if (-not (Test-Path -LiteralPath $l)) { continue }
      try { $s = $wsh.CreateShortcut($l); if (($s.TargetPath + ' ' + $s.Arguments).IndexOf((Join-Path $Root 'Tools'), [StringComparison]::OrdinalIgnoreCase) -ge 0) { Remove-Item -LiteralPath $l -Force; Note "icon: $l" } } catch { Note "icon: $_" }
    }
  }
  # this PC's own choices (the level, the frame counter)
  $el = Join-Path $env:LOCALAPPDATA 'EmuLauncher'; if ($SkipPcWide) { Note "kept $el (test)" } elseif (Test-Path $el) { Remove-Tree $el; Note "removed $el" }
  # the person's own things inside the emulators' folders: PS3 games installed from .pkg with their updates, DLC and licenses
  # (RPCS3 dev_hdd0), Switch and Wii U updates and DLC (Lichii nand, Cemu mlc01), Switch mods, and every save folder.
  # "keep": they stay where they are (the setup finds them again); "all": to the Recycle Bin like the games, never deleted for good
  $own = New-Object System.Collections.Generic.List[string]
  foreach ($d in 'Emulators\RPCS3\dev_hdd0', 'Emulators\Lichii\user\nand', 'Emulators\Lichii\user\sdmc', 'Emulators\Lichii\user\load', 'Emulators\Cemu\mlc01', 'Emulators\xemu\hdd', 'Emulators\Xenia\content', 'Emulators\Vita3K\portable\fs') { $own.Add((Join-Path $Root $d)) }
  $sf = Join-Path $Root 'Tools\save-folders.ps1'
  if (Test-Path -LiteralPath $sf) {
    $root = $Root.TrimEnd('\'); $map = $null; $ErrorActionPreference = 'Continue'; try { . $sf } catch {}; $ErrorActionPreference = 'Stop'
    if ($map) { foreach ($k in $map.Keys) { if ($k -like 'Emulators\*') { $own.Add((Join-Path $Root $k)) } } }
  }
  foreach ($f in Get-ChildItem -LiteralPath (Join-Path $Root 'Emulators\RetroArch\saves') -File -Force -ErrorAction SilentlyContinue) { $own.Add($f.FullName) }   # (saves beside the cores' folders, put there by hand or by a RetroArch of before)
  $own = @($own | ForEach-Object { $_.TrimEnd('\') } | Where-Object { Test-Path -LiteralPath $_ } | Sort-Object -Unique)
  if ($how -eq 'keep') { $script:keep = $own; foreach ($o in $own) { Note "kept $o" } }
  else { foreach ($o in $own) { if (Test-Path -LiteralPath $o) { & $say (L 'أودّي ملفات الحفظ والألعاب المثبتة لسلة المحذوفات…' 'Moving the saves and installed games to the Recycle Bin…'); Recycle $o; Note "recycled $o" } } }
  # the program itself
  foreach ($d in 'Emulators', 'ES-DE', 'Tools', 'Build') {   # (Build: an ES-DE update waiting to go in, and its version)
    $p = Join-Path $Root $d; if (-not (Test-Path -LiteralPath $p)) { continue }
    & $say (L "أحذف $d…" "Removing $d…"); Remove-Tree $p; Note "removed $p"
  }
  if ($how -eq 'all') {
    foreach ($d in 'Games', 'BIOS', 'Players', 'Updates', 'Backup', 'Backups') {
      $p = Join-Path $Root $d; if (-not (Test-Path -LiteralPath $p)) { continue }
      & $say (L "أودّي $d لسلة المحذوفات…" "Moving $d to the Recycle Bin…"); Recycle $p; Note "recycled $p"
    }
    foreach ($z in @(Get-ChildItem -LiteralPath $Root -Filter 'Oasis Play - saves *.zip' -File -ErrorAction SilentlyContinue)) { Recycle $z.FullName; Note "recycled $($z.FullName)" }
    # the install folder itself when nothing else is in it (never a whole drive)
    if ($Root -notmatch '^[A-Za-z]:\\$' -and -not @(Get-ChildItem -LiteralPath $Root -Force -ErrorAction SilentlyContinue).Count) { [IO.Directory]::Delete($Root); Note "removed $Root" }
  }
  # the firewall rule for playing online at home (Windows asks for permission: it is a system setting)
  $fw = 'Oasis Play - RetroArch online'
  if ($SkipPcWide) { Note 'firewall rule kept (test)' }
  elseif (Get-NetFirewallRule -DisplayName $fw -ErrorAction SilentlyContinue) {
    & $say (L 'قاعدة الجدار الناري (ويندوز بيطلب إذنك)…' 'The firewall rule (Windows asks for permission)…')
    try { Start-Process powershell -Verb RunAs -WindowStyle Hidden -Wait -ArgumentList '-NoProfile', '-Command', "Remove-NetFirewallRule -DisplayName '$fw'" ; Note 'firewall rule removed' } catch { Note "firewall: $_" }
  }
  # the ones for playing with a friend (PS Vita, and the online programs), of this folder's programs only
  if (-not $SkipPcWide) {
    $mine = @(Get-NetFirewallRule -DisplayName 'Oasis Play *' -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -ne $fw -and "$(($_ | Get-NetFirewallApplicationFilter -ErrorAction SilentlyContinue).Program)".StartsWith($Root.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase) } | ForEach-Object { "'" + $_.Name.Replace("'", "''") + "'" })
    if ($mine.Count) {
      & $say (L 'قواعد الجدار الناري للعب مع أصحابك (ويندوز بيطلب إذنك)…' 'The firewall rules for playing with friends (Windows asks for permission)…')
      try { Start-Process powershell -Verb RunAs -WindowStyle Hidden -Wait -ArgumentList '-NoProfile', '-Command', "Remove-NetFirewallRule -Name $($mine -join ',')"; Note "firewall: $($mine.Count) rules for playing with friends removed" } catch { Note "firewall: $_" }
    }
  }
  Remove-Item -Path $key -Recurse -Force -ErrorAction SilentlyContinue; Note 'Installed apps entry removed'
  $kept
}

if ($Yes) {   # (tests: no window)
  try { $k = Start-Removal $Choice { param($s) Note "step: $s" }; Note "done: $k"; if ($script:failed.Count) { Note "left: $($script:failed.Count)" } } catch { Note "error: $_" }
  return
}

# ---------- the window (the redesign's n4 picture, as Linux Setup/Uninstall.cs: the icon and the title, the two ways as cards, what else goes in a box, the pills in a strip)
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
function B($h) { New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString("#$(Tone $h)")) }
# Settings' look (day / night, the setup's look file), else night
$day = $false; try { $day = ([IO.File]::ReadAllText((Join-Path $env:LOCALAPPDATA 'EmuLauncher\setup-look.txt'))).Trim() -eq 'day' } catch {}
# the theme picked in Settings (linux/OasisPlay/Skin.cs): the desert's colours written here, as they are in it; no file: the desert
$toneMap = @{}; try { foreach ($tl in [IO.File]::ReadAllLines((Join-Path $env:LOCALAPPDATA 'EmuLauncher\theme-map.txt'))) { $tk, $tv = $tl -split '=', 2; $toneMap[$tk] = $tv } } catch {}
function Tone($hex) { $k = $(if ($day) { 'd:' } else { 'n:' }) + $hex.Substring($hex.Length - 6); if ($toneMap[$k]) { $hex.Substring(0, $hex.Length - 6) + $toneMap[$k] } else { $hex } }
function P($night, $light) { if ($day) { B $light } else { B $night } }
$cText = P 'F4F1EC' '1A1D25'; $cText2 = P 'B9B2A8' '565C6A'; $cAcc = P 'FFB062' 'D2711A'; $cOnBg = P '24FFB062' '1AD2711A'; $cLine = P '1FFFFFFF' '1A000000'; $cBox = P '0AFFFFFF' '08000000'
$cGrad = New-Object Windows.Media.LinearGradientBrush; $cGrad.StartPoint = '0,0'; $cGrad.EndPoint = '1,1'; [void]$cGrad.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Tone '#FFC27A'))), 0)); [void]$cGrad.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Tone '#F08A3E'))), 1))   # (the main buttons: the sand gradient, as every screen)
$cRed = P 'E5534B' 'D23F37'; $cWarn = P 'F2B35B' 'B8650F'; $cTeal = P '5FE0D2' '11998A'; $none = [Windows.Media.Brushes]::Transparent
# medium leaning small (0.78 of the drawn sizes, 0.8 for the pickers), but not on a handheld's own screen, 26 cm wide or less (the menu's SmallScreen): there as drawn
if ($null -eq $script:uiK) { $script:uiK = $(if ($env:OASIS_FAKE_SMALL -eq '1' -or $(try { $ms = @(Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBasicDisplayParams -ErrorAction Stop | Where-Object { $_.Active }); $ms.Count -and -not @($ms | Where-Object { $_.MaxHorizontalImageSize -eq 0 -or $_.MaxHorizontalImageSize -gt 26 }).Count } catch { $false })) { 1 } else { 0.78 }) }
$w = New-Object Windows.Window; $w.Title = (L 'احذف Oasis Play' 'Remove Oasis Play'); $w.Width = 860 * $script:uiK; $w.SizeToContent = 'Height'; $w.ResizeMode = 'NoResize'; $w.WindowStartupLocation = 'CenterScreen'
$w.Background = (P '1A1D25' 'FFFFFF'); $w.FlowDirection = $(if ($global:OasisLang -eq 'en') { 'LeftToRight' } else { 'RightToLeft' })
$fd = Join-Path $PSScriptRoot 'fonts\'; if (-not (Test-Path $fd)) { $fd = Join-Path $Root 'Tools\GameLauncher\fonts\' }; if (-not (Test-Path $fd)) { $fd = Join-Path $PSScriptRoot 'GameLauncher\fonts\' }
if (Test-Path $fd) { $w.FontFamily = New-Object Windows.Media.FontFamily ([Uri]('file:///' + $fd.Replace('\', '/'))), './#Oasis Sans' }
$ico = Join-Path $Root 'Tools\GameLauncher\icons\oasis-play.ico'; if (Test-Path $ico) { try { $w.Icon = [Windows.Media.Imaging.BitmapFrame]::Create((New-Object IO.MemoryStream (,[IO.File]::ReadAllBytes($ico)))) } catch {} }   # (read into memory: opened from its file, this window itself kept it from being removed)
$outer = New-Object Windows.Controls.DockPanel; $outer.LayoutTransform = (New-Object Windows.Media.ScaleTransform $script:uiK, $script:uiK); $w.Content = $outer   # (shown at 0.78: medium leaning small, the games screen's size; as Linux Dlg.K)
$sp = New-Object Windows.Controls.StackPanel; $sp.Margin = '40,34,40,24'
$mark = [string][char]$(if ($global:OasisLang -eq 'en') { 0x200E } else { 0x200F })   # (the full stop after an English word stays at an Arabic line's end)
function T($s, $size = 15, $brush = $cText, $weight = 'Normal', $m = '0,0,0,8', $to = $sp) { $t = New-Object Windows.Controls.TextBlock; $t.Text = "$s$mark"; $t.FontSize = $size; $t.Foreground = $brush; $t.TextWrapping = 'Wrap'; $t.Margin = $m; $t.FontWeight = $weight; if ($to) { [void]$to.Children.Add($t) }; $t }
# a 24 x 24 line icon (Linux Dlg.cs Icons)
function Ico($d, $size, $brush) { $p = New-Object Windows.Shapes.Path; $p.Data = [Windows.Media.Geometry]::Parse($d); $p.Stroke = $brush; $p.StrokeThickness = 2; $p.StrokeStartLineCap = 'Round'; $p.StrokeEndLineCap = 'Round'; $p.StrokeLineJoin = 'Round'
  $c = New-Object Windows.Controls.Canvas; $c.Width = 24; $c.Height = 24; [void]$c.Children.Add($p); $v = New-Object Windows.Controls.Viewbox; $v.Width = $size; $v.Height = $size; $v.Child = $c; $v }
$icTrash = 'M4 7 L20 7 M9 7 L9 4 L15 4 L15 7 M6 7 L7 20 L17 20 L18 7 M10 11 L10 16 M14 11 L14 16'; $icShield = 'M12 3 L20 6 L20 11 C20 16 16.5 19.5 12 21 C7.5 19.5 4 16 4 11 L4 6 Z M9 12 L11 14 L15 10'
$head = New-Object Windows.Controls.DockPanel; $head.Margin = '0,0,0,14'; [void]$sp.Children.Add($head)
$tile = New-Object Windows.Controls.Border; $tile.Width = 60; $tile.Height = 60; $tile.CornerRadius = 16; $tile.Background = (P '2EE5534B' '1FD23F37'); $tile.Margin = '0,0,18,0'; $tile.Child = (Ico $icTrash 28 $cRed); [Windows.Controls.DockPanel]::SetDock($tile, 'Left'); [void]$head.Children.Add($tile)
$ht = T (L 'احذف Oasis Play' 'Remove Oasis Play') 34 $cText 'SemiBold' '0' $head; $ht.VerticalAlignment = 'Center'
T (L "من: $([char]0x200E)$Root" "From: $Root") 19 $cText2 'Normal' '0,0,0,16' | Out-Null
# a way as a card: a ring at the start, the title and a line under it
function New-How($text, $what) {
  $ring = New-Object Windows.Controls.Border; $ring.Width = 28; $ring.Height = 28; $ring.CornerRadius = 14; $ring.BorderThickness = 2.5; $ring.VerticalAlignment = 'Center'; $ring.Margin = '0,0,20,0'
  $dot = New-Object Windows.Controls.Border; $dot.Width = 14; $dot.Height = 14; $dot.CornerRadius = 7; $dot.HorizontalAlignment = 'Center'; $dot.VerticalAlignment = 'Center'; $ring.Child = $dot
  $row = New-Object Windows.Controls.DockPanel; [Windows.Controls.DockPanel]::SetDock($ring, 'Left'); [void]$row.Children.Add($ring)
  $st = New-Object Windows.Controls.StackPanel; $st.VerticalAlignment = 'Center'; [void]$row.Children.Add($st)
  T $text 25 $cText 'Medium' '0' $st | Out-Null; T $what 18 $cText2 'Normal' '0,3,0,0' $st | Out-Null
  $b = New-Object Windows.Controls.Border; $b.CornerRadius = 18; $b.Padding = '24,16,24,16'; $b.Margin = '0,0,0,12'; $b.BorderThickness = 1.5; $b.Child = $row; $b.Cursor = 'Hand'; $b.Tag = @{ ring = $ring; dot = $dot }
  [void]$sp.Children.Add($b); $b
}
function Set-How($b, $on) { $b.Background = $(if ($on) { $cOnBg } else { $none }); $b.BorderBrush = $(if ($on) { $cAcc } else { $none }); $b.Tag.ring.BorderBrush = $(if ($on) { $cAcc } else { $cText2 }); $b.Tag.dot.Background = $(if ($on) { $cAcc } else { $none }) }
$rKeep = New-How (L 'احذف البرنامج، وخلّ ألعابي وملفات النظام (BIOS) وملفات الحفظ (موصى به)' 'Remove the program, keep my games, BIOS and saves (recommended)') (L 'تنحفظ نسخة من ملفات الحفظ أول، وتقدر ترجع تثبّته بعدين وتلقى كل شي مكانه.' 'A backup of the saves is made first; install it again later and everything is where it was.')
$rAll = New-How (L 'احذف كل شي' 'Remove everything') (L 'الألعاب وملفات النظام وملفات الحفظ اللي داخل مجلد Oasis Play تروح لسلة المحذوفات، وتقدر ترجّعها منها. مجلد ألعاب اخترته برّا مجلد Oasis Play ما ينلمس.' 'The games, BIOS and saves inside the Oasis Play folder go to the Recycle Bin, so you can bring them back. A games folder of your own outside it is not touched.')
$nb = New-Object Windows.Controls.Border; $nb.CornerRadius = 14; $nb.Background = $cBox; $nb.BorderBrush = $cLine; $nb.BorderThickness = 1; $nb.Padding = '20,14,20,14'; $nb.Margin = '0,8,0,0'; [void]$sp.Children.Add($nb)
$nr = New-Object Windows.Controls.DockPanel; $nb.Child = $nr; $ni = Ico $icShield 20 $cText2; $ni.Margin = '0,2,12,0'; $ni.VerticalAlignment = 'Top'; [Windows.Controls.DockPanel]::SetDock($ni, 'Left'); [void]$nr.Children.Add($ni)
T (L 'في الحالتين تنشال أيقونات سطح المكتب وإعدادات البرنامج، ويطلع Oasis Play من مكتبة Steam. ملفات الحفظ اللي في السحابة تبقى هناك.' 'Either way the desktop icons and the program''s settings go, and Oasis Play leaves your Steam library. Saves in your cloud stay there.') 18 $cText2 'Normal' '0' $nr | Out-Null
$msg = T '' 18 $cWarn 'Medium' '0,14,0,0'; $msg.Visibility = 'Collapsed'
function Say($s, $c = $cWarn) { $msg.Text = "$s$mark"; $msg.Foreground = $c; $msg.Visibility = $(if ($s) { 'Visible' } else { 'Collapsed' }) }
# a round button (the redesign's pills)
function New-Pill($text, $icon, $bg, $fg) {
  $p = New-Object Windows.Controls.StackPanel; $p.Orientation = 'Horizontal'; $p.HorizontalAlignment = 'Center'; $p.VerticalAlignment = 'Center'
  if ($icon) { $i = Ico $icon 20 $fg; $i.Margin = '0,0,10,0'; [void]$p.Children.Add($i) }
  $tt = T $text 20 $fg 'SemiBold' '0' $p; $tt.VerticalAlignment = 'Center'
  $b = New-Object Windows.Controls.Border; $b.Height = 50; $b.MinWidth = 130; $b.CornerRadius = 25; $b.Background = $bg; $b.Padding = '26,0,26,0'; $b.Child = $p; $b.Cursor = 'Hand'; $b.Tag = $tt
  $b.Add_IsEnabledChanged({ $this.Opacity = $(if ($this.IsEnabled) { 1 } else { 0.45 }) }); $b
}
$go = New-Pill (L 'احذف' 'Remove') $icTrash $cRed ([Windows.Media.Brushes]::White)
$no = New-Pill (L 'إلغاء' 'Cancel') '' $cGrad (B '1B1208')
$strip = New-Object Windows.Controls.DockPanel; $strip.Margin = '40,18,40,18'; [Windows.Controls.DockPanel]::SetDock($go, 'Left'); [void]$strip.Children.Add($go); $no.HorizontalAlignment = 'Right'; [void]$strip.Children.Add($no)
$foot = New-Object Windows.Controls.Border; $foot.Background = (P '141820' 'F4F1EC'); $foot.Child = $strip; [Windows.Controls.DockPanel]::SetDock($foot, 'Bottom'); [void]$outer.Children.Add($foot)
# never past the screen's end: the message at the end makes the window taller, so it moves up; taller than the screen, it scrolls and the buttons stay
$scroll = New-Object Windows.Controls.ScrollViewer; $scroll.VerticalScrollBarVisibility = 'Auto'; $scroll.Content = $sp; [void]$outer.Children.Add($scroll)
$w.MaxHeight = [Windows.SystemParameters]::WorkArea.Height
$w.Add_SizeChanged({ $wa = [Windows.SystemParameters]::WorkArea; if ($w.Top + $w.ActualHeight -gt $wa.Bottom) { $w.Top = [Math]::Max($wa.Top, $wa.Bottom - $w.ActualHeight) }; if ($msg.Visibility -eq 'Visible') { $scroll.ScrollToEnd() } })
$script:all = $false; $script:sure = $false; $script:busy = $false
function Pick($a) { if ($script:busy -or $script:done) { return }; $script:all = $a; Set-How $rKeep (-not $a); Set-How $rAll $a; $script:sure = $false; $go.Tag.Text = (L 'احذف' 'Remove'); Say '' }
$rKeep.Add_MouseLeftButtonUp({ Pick $false }); $rAll.Add_MouseLeftButtonUp({ Pick $true }); Pick $false
$w.Add_KeyDown({ if ($_.Key -in 'Up', 'Down') { Pick (-not $script:all) } elseif ($_.Key -eq 'Escape' -and -not $script:busy) { $w.Close() } })
$no.Add_MouseLeftButtonUp({ if ($no.IsEnabled) { $w.Close() } })
$go.Add_MouseLeftButtonUp({
  if (-not $go.IsEnabled) { return }
  if ($script:done) { $w.Close(); return }
  $how = $(if ($script:all) { 'all' } else { 'keep' })
  if ($how -eq 'all' -and -not $script:sure) {   # asked once more, in the window
    $script:sure = $true; $go.Tag.Text = (L 'أكيد، احذف' 'Yes, remove')
    Say (L 'متأكد؟ بتروح الألعاب وملفات النظام (BIOS) وملفات الحفظ اللي داخل مجلد Oasis Play لسلة المحذوفات. اضغط "أكيد، احذف".' 'Sure? The games, BIOS and saves inside the Oasis Play folder go to the Recycle Bin. Press "Yes, remove".'); return
  }
  $script:busy = $true; $go.IsEnabled = $false; $no.IsEnabled = $false; $rKeep.IsEnabled = $false; $rAll.IsEnabled = $false
  $say = { param($s) Say $s $cText2; $w.Dispatcher.Invoke([action]{}, 'Background') }
  try {
    $kept = Start-Removal $how $say
    Say $(if ($kept) { (L "انحذف Oasis Play. نسخة ملفات حفظك هنا:`n$kept" "Oasis Play is removed. Your saves' backup is here:`n$kept") } else { (L 'انحذف Oasis Play.' 'Oasis Play is removed.') }) $cTeal
    if ($script:failed.Count) { Say ($msg.Text + (L "`nبعض الملفات ما انحذفت لأنها مفتوحة (أعد تشغيل الجهاز واحذفها بنفسك): $($script:failed[0])" "`nSome files were in use and stayed (restart the PC and delete them by hand): $($script:failed[0])")) }
    $script:done = $true; $go.Tag.Text = (L 'تم' 'Done'); $go.Background = $cGrad; $go.IsEnabled = $true; $no.Visibility = 'Collapsed'
  } catch {
    Say "$($_.Exception.Message)"; $go.IsEnabled = $true; $no.IsEnabled = $true; $rKeep.IsEnabled = $true; $rAll.IsEnabled = $true
  }
  $script:busy = $false
})
if ($Shot) { $w.Add_ContentRendered({ $w.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle, [action]{
  $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]($w.ActualWidth * 1.5)), ([int]($w.ActualHeight * 1.5)), 144, 144, ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($w)
  $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp)); $fs = [IO.File]::Create($Shot); $enc.Save($fs); $fs.Close(); $w.Close() }) | Out-Null }) }
[void]$w.ShowDialog()