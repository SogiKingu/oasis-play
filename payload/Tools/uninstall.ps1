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
    if (-not $i.PSIsContainer) { $i.Attributes = 'Normal'; [IO.File]::Delete($p); return }
    if ($script:keep -contains $p.TrimEnd('\')) { return }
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
  foreach ($d in 'Emulators\RPCS3\dev_hdd0', 'Emulators\Lichii\user\nand', 'Emulators\Lichii\user\sdmc', 'Emulators\Lichii\user\load', 'Emulators\Cemu\mlc01') { $own.Add((Join-Path $Root $d)) }
  $sf = Join-Path $Root 'Tools\save-folders.ps1'
  if (Test-Path -LiteralPath $sf) {
    $root = $Root.TrimEnd('\'); $map = $null; $ErrorActionPreference = 'Continue'; try { . $sf } catch {}; $ErrorActionPreference = 'Stop'
    if ($map) { foreach ($k in $map.Keys) { if ($k -like 'Emulators\*') { $own.Add((Join-Path $Root $k)) } } }
  }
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
  Remove-Item -Path $key -Recurse -Force -ErrorAction SilentlyContinue; Note 'Installed apps entry removed'
  $kept
}

if ($Yes) {   # (tests: no window)
  try { $k = Start-Removal $Choice { param($s) Note "step: $s" }; Note "done: $k"; if ($script:failed.Count) { Note "left: $($script:failed.Count)" } } catch { Note "error: $_" }
  return
}

# ---------- the window
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
function B($h) { New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString("#$h")) }
$white = B 'F3F7F7'; $gray = B 'A9C0D8'; $amber = B 'FFB062'
$w = New-Object Windows.Window; $w.Title = (L 'احذف Oasis Play' 'Remove Oasis Play'); $w.Width = 620; $w.SizeToContent = 'Height'; $w.ResizeMode = 'NoResize'; $w.WindowStartupLocation = 'CenterScreen'
$w.Background = B '062024'; $w.FlowDirection = $(if ($global:OasisLang -eq 'en') { 'LeftToRight' } else { 'RightToLeft' })
$fd = Join-Path $PSScriptRoot 'fonts\'; if (-not (Test-Path $fd)) { $fd = Join-Path $Root 'Tools\GameLauncher\fonts\' }; if (Test-Path $fd) { $w.FontFamily = New-Object Windows.Media.FontFamily ([Uri]('file:///' + $fd.Replace('\', '/'))), './#IBM Plex Sans Arabic' }
$ico = Join-Path $Root 'Tools\GameLauncher\icons\oasis-play.ico'; if (Test-Path $ico) { try { $w.Icon = New-Object Windows.Media.Imaging.BitmapImage ([Uri]$ico) } catch {} }
$sp = New-Object Windows.Controls.StackPanel; $sp.Margin = '28,22,28,22'; $w.Content = $sp
function T($s, $size = 15, $brush = $white, $bold = $false, $m = '0,0,0,8') { $t = New-Object Windows.Controls.TextBlock; $t.Text = "$s$([char]0x200E)"; $t.FontSize = $size; $t.Foreground = $brush; $t.TextWrapping = 'Wrap'; $t.Margin = $m; if ($bold) { $t.FontWeight = 'SemiBold' }; [void]$sp.Children.Add($t); $t }
T (L 'احذف Oasis Play' 'Remove Oasis Play') 24 $white $true '0,0,0,6' | Out-Null
T (L "من: $Root" "From: $Root") 14 $gray | Out-Null
function New-HowRadio($text, $what, $on) { $r = New-Object Windows.Controls.RadioButton; $r.GroupName = 'how'; $r.Foreground = $white; $r.FontSize = 16; $r.Margin = '0,10,0,2'; $r.Content = "$text$([char]0x200E)"; $r.IsChecked = $on; [void]$sp.Children.Add($r); T $what 14 $gray $false '26,0,0,4' | Out-Null; $r }
$rKeep = New-HowRadio (L 'احذف البرنامج، وخلّ ألعابي وملفات النظام (BIOS) وملفات الحفظ (موصى به)' 'Remove the program, keep my games, BIOS and saves (recommended)') (L 'قبل الحذف تنحفظ نسخة احتياطية من ملفات حفظ كل اللاعبين في نفس المجلد، وترجّعها بعدين من الإعدادات، قسم "ملفات الحفظ والنسخ الاحتياطية". وتبقى مجلدات الألعاب وملفات النظام (BIOS) والتحديثات زي ما هي، وألعاب PS3 وتحديثات السويتش ووي يو اللي ثبّتها.' 'First a backup of every player''s saves goes into the same folder (Settings › Saves and backup can bring it back). The games, BIOS and updates folders stay as they are, and so do the PS3 games and the Switch and Wii U updates you installed.') $true
$rAll = New-HowRadio (L 'احذف كل شي' 'Remove everything') (L 'البرنامج، والألعاب وملفات النظام (BIOS) وملفات الحفظ اللي داخل مجلد Oasis Play. هذي تروح لسلة المحذوفات وتقدر ترجعها منها. مجلد ألعابك اللي اخترته بنفسك برا مجلد البرنامج ما ينحذف.' 'The program, and the games, BIOS and saves inside the Oasis Play folder. These go to the Recycle Bin, so you can bring them back. A games folder of your own outside it is not removed.') $false
T (L 'وتنشال أيقونات سطح المكتب وإعدادات البرنامج، ويطلع Oasis Play من مكتبة Steam. وملفات الحفظ اللي في السحابة (OneDrive أو Google Drive أو Dropbox) تبقى هناك.' 'The desktop icons, Oasis Play in your Steam library and the program''s settings go too. Saves in your cloud (OneDrive, Google Drive or Dropbox) stay there.') 14 $gray $false '0,12,0,6' | Out-Null
$msg = T '' 15 $amber $true '0,8,0,8'
$bar = New-Object Windows.Controls.DockPanel; $bar.Margin = '0,12,0,0'; $bar.FlowDirection = 'LeftToRight'; [void]$sp.Children.Add($bar)
# the main button where Settings has it: on the left in Arabic (it reads right to left), on the right in English
$go = New-Object Windows.Controls.Button; $go.Content = (L 'احذف' 'Remove'); $go.Width = 150; $go.Height = 40; $go.FontSize = 17; $go.FontWeight = 'SemiBold'; $go.Background = B 'D9534F'; $go.Foreground = [Windows.Media.Brushes]::White; $go.BorderThickness = 0
$no = New-Object Windows.Controls.Button; $no.Content = (L 'إلغاء' 'Cancel'); $no.Width = 120; $no.Height = 40; $no.FontSize = 16; $no.Background = B '1C3256'; $no.Foreground = $white; $no.BorderThickness = 0
if ($global:OasisLang -eq 'en') { [Windows.Controls.DockPanel]::SetDock($go, 'Right'); [void]$bar.Children.Add($go); $no.HorizontalAlignment = 'Left'; [void]$bar.Children.Add($no) }
else { [Windows.Controls.DockPanel]::SetDock($go, 'Left'); [void]$bar.Children.Add($go); $no.HorizontalAlignment = 'Right'; [void]$bar.Children.Add($no) }
$no.Add_Click({ $w.Close() })
$go.Add_Click({
  if ($script:done) { $w.Close(); return }
  $how = $(if ($rAll.IsChecked) { 'all' } else { 'keep' })
  if ($how -eq 'all') {
    $sure = [Windows.MessageBox]::Show((L 'متأكد؟ بتنحذف الألعاب وملفات النظام (BIOS) وملفات الحفظ اللي داخل مجلد Oasis Play (تروح لسلة المحذوفات).' 'Sure? The games, BIOS and saves inside the Oasis Play folder will be removed (to the Recycle Bin).'), (L 'احذف كل شي' 'Remove everything'), 'YesNo', 'Warning')
    if ($sure -ne 'Yes') { return }
  }
  $go.IsEnabled = $false; $no.IsEnabled = $false; $rKeep.IsEnabled = $false; $rAll.IsEnabled = $false
  $say = { param($s) $msg.Text = $s; $w.Dispatcher.Invoke([action]{}, 'Background') }
  try {
    $kept = Start-Removal $how $say
    $msg.Foreground = B '6FE0B0'
    $msg.Text = $(if ($kept) { (L "انحذف Oasis Play. نسخة ملفات حفظك هنا:`n$kept" "Oasis Play is removed. Your saves' backup is here:`n$kept") } else { (L 'انحذف Oasis Play.' 'Oasis Play is removed.') })
    if ($script:failed.Count) { $msg.Foreground = $amber; $msg.Text += (L "`nبعض الملفات ما انحذفت لأنها مفتوحة (أعد تشغيل الجهاز واحذفها بنفسك): $($script:failed[0])" "`nSome files were in use and stayed (restart the PC and delete them by hand): $($script:failed[0])") }
    $script:done = $true; $go.Content = (L 'تم' 'Done'); $go.Background = B '5FE0D2'; $go.Foreground = B '062024'; $go.IsEnabled = $true
  } catch {
    $msg.Text = "$($_.Exception.Message)"; $go.IsEnabled = $true; $no.IsEnabled = $true; $rKeep.IsEnabled = $true; $rAll.IsEnabled = $true
  }
})
if ($Shot) { $w.Add_ContentRendered({ $w.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle, [action]{
  $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]($w.ActualWidth * 1.5)), ([int]($w.ActualHeight * 1.5)), 144, 144, ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($w)
  $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp)); $fs = [IO.File]::Create($Shot); $enc.Save($fs); $fs.Close(); $w.Close() }) | Out-Null }) }
[void]$w.ShowDialog()